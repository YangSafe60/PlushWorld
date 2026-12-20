#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using PlushWorld.UI;

namespace PlushWorld.EditorTools
{
    /// <summary>
    /// Generates the complete "PlushWorld" Main Menu scene (Assets/Scenes/MainMenu.unity)
    /// with Fredoka-Bold TMP font (Portuguese accents), crisp 9-sliced stitched cardboard/fabric sprites,
    /// Kenney Game Icons & Interface Sounds, URP Bokeh Depth of Field, and 3D Factory backdrop with Gira mascot.
    /// </summary>
    public static class PlushWorldMenuBuilder
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        private const string UiSpritesFolder = "Assets/UI/Sprites";
        private const string UiFontsFolder = "Assets/UI/Fonts";
        private const string UiIconsFolder = "Assets/UI/Imported/Kenney_GameIcons";
        private const string CreamPanelSpritePath = "Assets/UI/Sprites/UI_Panel_CreamStitched.png";
        private const string CardboardFrameSpritePath = "Assets/UI/Sprites/UI_Panel_CardboardFrame.png";
        private const string StitchedBtnSpritePath = "Assets/UI/Sprites/UI_Button_StitchedWhite.png";
        private const string BadgePillSpritePath = "Assets/UI/Sprites/UI_Badge_Pill.png";
        private const string LogoSpritePath = "Assets/UI/Sprites/Logo_PlushWorld.png";
        private const string GiraIconPath = "Assets/UI/Icons/Icon_Gira.png";
        private const string StitchGlowTexPath = "Assets/UI/Sprites/UI_StitchGlow.png";
        private const string FredokaTtfPath = "Assets/UI/Fonts/Fredoka-Bold.ttf";
        private const string BalooTtfPath = "Assets/UI/Fonts/Baloo2.ttf";
        private const string TmpFontAssetPath = "Assets/UI/Fonts/Fredoka-Bold SDF.asset";
        private const string VolumeProfilePath = "Assets/Settings/MainMenuVolumeProfile.asset";
        private const string FbxPath = "Assets/Models/Gira/Gira.fbx";
        private const string GiraMatPath = "Assets/Materials/Gira_URP.mat";
        private const string HoverSfxPath = "Assets/UI/Imported/Kenney_InterfaceSounds/rollover2.ogg";
        private const string ClickSfxPath = "Assets/UI/Imported/Kenney_InterfaceSounds/click1.ogg";
        private const string CagedLightFbxPath = "Assets/Art/ThirdParty/PolyHaven_FactoryProps/caged_hanging_light/caged_hanging_light_1k.fbx";

        private static Font _uiFont;
        private static TMP_FontAsset _tmpFont;
        private static Sprite _creamPanelSprite;
        private static Sprite _cardboardFrameSprite;
        private static Sprite _btnSprite;
        private static Sprite _stitchGlowSprite;
        private static Sprite _pillSprite;
        private static AudioSource _uiAudio;
        private static AudioClip _hoverSfx;
        private static AudioClip _clickSfx;

        [MenuItem("PlushWorld/Setup Main Menu (\"PlushWorld\" UI & 3D Scene)")]
        public static void BuildMainMenuScene()
        {
            EnsureUiFolders();
            _uiFont = AssetDatabase.LoadAssetAtPath<Font>(FredokaTtfPath)
                ?? AssetDatabase.LoadAssetAtPath<Font>(BalooTtfPath)
                ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _tmpFont = EnsureCartoonTmpFont();

            _hoverSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(HoverSfxPath)
                ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Art/ThirdParty/Kenney_UIAudio/rollover2.ogg");
            _clickSfx = AssetDatabase.LoadAssetAtPath<AudioClip>(ClickSfxPath)
                ?? AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Art/ThirdParty/Kenney_UIAudio/click1.ogg");

            // Configure all 4 crisp 9-slice UI sprites with exact Sprite Borders
            _creamPanelSprite = Configure9SliceSprite(CreamPanelSpritePath, new Vector4(48f, 48f, 48f, 48f));
            _cardboardFrameSprite = Configure9SliceSprite(CardboardFrameSpritePath, new Vector4(56f, 56f, 56f, 56f));
            _btnSprite = Configure9SliceSprite(StitchedBtnSpritePath, new Vector4(40f, 36f, 40f, 36f));
            _pillSprite = Configure9SliceSprite(BadgePillSpritePath, new Vector4(28f, 20f, 28f, 20f));
            _stitchGlowSprite = EnsureStitchOverlaySprite(StitchGlowTexPath, 128, 24);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Lighting & URP Post-Processing (with subtle Bokeh Depth of Field)
            ConfigureWarmFactoryLighting();
            CreatePostProcessingVolume();

            // 2. 3D Factory Backdrop + Wooden Crate + 3D Gira Mascot (Gira untouched!)
            (MenuPlushMascot mascot, CharacterRotator rotator) = Build3DFactoryMenuBackdrop();

            // 3. Camera + AudioSource (solid warm fallback color, zero skybox white blowout)
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            UnityEngine.Camera cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.24f, 0.20f, 0.17f, 1f);
            cam.fieldOfView = 42f;
            camGo.AddComponent<AudioListener>();
            UniversalAdditionalCameraData urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            camGo.transform.SetPositionAndRotation(new Vector3(-0.35f, 1.95f, -5.85f), Quaternion.Euler(7f, 7f, 0f));

            GameObject audioGo = new GameObject("MenuAudio");
            _uiAudio = audioGo.AddComponent<AudioSource>();
            _uiAudio.playOnAwake = false;

            // 4. EventSystem with New Input System UI Module (Mouse + Keyboard + Gamepad)
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // 5. Canvas (Screen Space - Overlay, 1920x1080)
            GameObject canvasGo = new GameObject("Canvas_MainMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            MainMenuController controller = canvasGo.AddComponent<MainMenuController>();

            // 6. Top-Right Online / Ping / Profile Bar (TMP + Pills)
            TMP_Text playerNameLabel = BuildTopRightStatusBar(canvasGo.transform);

            // 7. Build all 5 screens (Main Menu + Select Mode fully upgraded with TMP + Kenney Icons + 9-Slice)
            (GameObject mainMenuPanel, GameObject firstMainBtn) = BuildMainMenuCard(canvasGo.transform, controller, mascot);
            (GameObject modeSelectPopup, GameObject firstModeBtn) = BuildModeSelectPopup(canvasGo.transform, controller);
            GameObject lobbiesPanel = BuildLobbiesPanel(canvasGo.transform, controller);
            (GameObject peluchesPanel, TMP_Text selectedColorLabel) = BuildPeluchesPanel(canvasGo.transform, controller);
            GameObject optionsPanel = BuildOptionsPanel(canvasGo.transform, controller);

            controller.ConfigureReferences(
                mainMenuPanel,
                modeSelectPopup,
                lobbiesPanel,
                peluchesPanel,
                optionsPanel,
                mascot,
                rotator,
                camGo.transform,
                selectedColorLabel,
                playerNameLabel,
                firstMainBtn,
                firstModeBtn);

            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            RegisterMainMenuInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[PlushWorldMenuBuilder] Main Menu scene 'PlushWorld' built cleanly with TMP Fredoka-Bold, 9-Slice sprites, Kenney Icons & URP DoF!");
        }

        private static void EnsureUiFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/UI")) AssetDatabase.CreateFolder("Assets", "UI");
            if (!AssetDatabase.IsValidFolder(UiSpritesFolder)) AssetDatabase.CreateFolder("Assets/UI", "Sprites");
            if (!AssetDatabase.IsValidFolder(UiFontsFolder)) AssetDatabase.CreateFolder("Assets/UI", "Fonts");
            if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
            if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");
        }

        private static TMP_FontAsset EnsureCartoonTmpFont()
        {
            TMP_FontAsset existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpFontAssetPath);
            if (existing != null) return existing;

            Font srcFont = AssetDatabase.LoadAssetAtPath<Font>(FredokaTtfPath)
                ?? AssetDatabase.LoadAssetAtPath<Font>(BalooTtfPath);
            if (srcFont == null) return TMP_Settings.defaultFontAsset;

            TMP_FontAsset fontAsset = TMP_FontAsset.CreateFontAsset(
                srcFont,
                72,
                8,
                GlyphRenderMode.SDFAA,
                1024,
                1024,
                AtlasPopulationMode.Dynamic,
                true);

            if (fontAsset == null) return TMP_Settings.defaultFontAsset;

            fontAsset.name = "Fredoka-Bold SDF";
            const string ptCharset =
                "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 " +
                "áàâãéêíóôõúçÁÀÂÃÉÊÍÓÔÕÚÇ!?:.,-+()[]/|%★";
            fontAsset.TryAddCharacters(ptCharset);

            AssetDatabase.CreateAsset(fontAsset, TmpFontAssetPath);
            if (fontAsset.atlasTexture != null)
            {
                fontAsset.atlasTexture.name = "Fredoka-Bold Atlas";
                AssetDatabase.AddObjectToAsset(fontAsset.atlasTexture, fontAsset);
            }
            if (fontAsset.material != null)
            {
                fontAsset.material.name = "Fredoka-Bold Material";
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }
            EditorUtility.SetDirty(fontAsset);
            AssetDatabase.SaveAssets();
            return fontAsset;
        }

        private static Sprite Configure9SliceSprite(string assetPath, Vector4 border)
        {
            if (!File.Exists(Path.GetFullPath(assetPath))) return null;
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                bool needsReimport =
                    imp.textureType != TextureImporterType.Sprite ||
                    imp.spriteImportMode != SpriteImportMode.Single ||
                    imp.spriteBorder != border ||
                    imp.mipmapEnabled;
                if (needsReimport)
                {
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.spriteBorder = border;
                    imp.mipmapEnabled = false;
                    imp.filterMode = FilterMode.Bilinear;
                    imp.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite LoadIconSprite(string fileName)
        {
            string path = $"{UiIconsFolder}/{fileName}";
            if (!File.Exists(Path.GetFullPath(path))) return null;
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null && (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single))
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void ConfigureWarmFactoryLighting()
        {
            GameObject dirGo = new GameObject("Key Light");
            Light key = dirGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 0.85f;
            key.color = new Color(1.00f, 0.93f, 0.82f, 1f);
            key.shadows = LightShadows.Soft;
            dirGo.transform.rotation = Quaternion.Euler(34f, -26f, 0f);

            // Soft warm Rim Light focused behind Gira to separate her from the factory background
            GameObject rimGo = new GameObject("GiraRimLight");
            Light rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Spot;
            rim.spotAngle = 55f;
            rim.range = 10f;
            rim.intensity = 2.4f;
            rim.color = new Color(1.00f, 0.88f, 0.68f, 1f);
            rim.shadows = LightShadows.None;
            rimGo.transform.position = new Vector3(2.8f, 3.4f, 2.6f);
            rimGo.transform.LookAt(new Vector3(1.55f, 1.45f, 0.35f));

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.46f, 0.43f, 0.40f, 1f);
        }

        private static void CreatePostProcessingVolume()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.22f);

            if (!profile.TryGet(out DepthOfField dof)) dof = profile.Add<DepthOfField>(true);
            dof.active = true;
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.focusDistance.Override(6.1f);
            dof.focalLength.Override(48f);
            dof.aperture.Override(6.8f);

            if (!profile.TryGet(out Vignette vig)) vig = profile.Add<Vignette>(true);
            vig.active = true;
            vig.intensity.Override(0.16f);

            EditorUtility.SetDirty(profile);

            GameObject volGo = new GameObject("Global Volume (URP)");
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        private static (MenuPlushMascot, CharacterRotator) Build3DFactoryMenuBackdrop()
        {
            GameObject root = new GameObject("Menu3D_FactoryBackdrop");

            Material floorMat = LoadOrFallbackMat("Assets/Materials/FactoryFloor_URP.mat", new Color(0.48f, 0.50f, 0.54f, 1f));
            Material wallMat = LoadOrFallbackMat("Assets/Materials/CreamWall_URP.mat", new Color(0.84f, 0.78f, 0.70f, 1f));
            Material coralMat = LoadOrFallbackMat("Assets/Materials/CoralTrim_URP.mat", new Color(0.85f, 0.44f, 0.35f, 1f));
            Material yellowMat = LoadOrFallbackMat("Assets/Materials/WarningYellow_URP.mat", new Color(0.92f, 0.68f, 0.20f, 1f));
            Material blueMat = LoadOrFallbackMat("Assets/Materials/IndustrialBlue_URP.mat", new Color(0.22f, 0.44f, 0.64f, 1f));
            Material crateMat = LoadOrFallbackMat("Assets/Materials/CardboardBox_URP.mat", new Color(0.73f, 0.56f, 0.36f, 1f));
            Material pipeMat = LoadOrFallbackMat("Assets/Materials/PipeGrey_URP.mat", new Color(0.42f, 0.44f, 0.48f, 1f));
            Material lampMat = LoadOrFallbackMat("Assets/Materials/ShelfLightStrip_URP.mat", new Color(1.0f, 0.92f, 0.76f, 1f));
            Material giraMat = AssetDatabase.LoadAssetAtPath<Material>(GiraMatPath) ?? crateMat;

            // Fully enclosed warm Factory Room (Floor, Back/Left/Right Walls, Sealed Ceiling — ZERO white void or skybox!)
            CreateBackdropCube("Floor", new Vector3(0f, -0.5f, 1.5f), new Vector3(26f, 1f, 22f), floorMat, root.transform);
            CreateBackdropCube("Ceiling", new Vector3(0f, 6.8f, 1.5f), new Vector3(26f, 0.5f, 22f), pipeMat, root.transform);
            CreateBackdropCube("BackWall", new Vector3(0f, 3.4f, 6.8f), new Vector3(26f, 7.6f, 0.5f), wallMat, root.transform);
            CreateBackdropCube("LeftWall", new Vector3(-9.5f, 3.4f, 1.5f), new Vector3(0.5f, 7.6f, 22f), wallMat, root.transform);
            CreateBackdropCube("RightWall", new Vector3(9.5f, 3.4f, 1.5f), new Vector3(0.5f, 7.6f, 22f), wallMat, root.transform);
            CreateBackdropCube("CoralDado_Back", new Vector3(0f, 2.1f, 6.52f), new Vector3(25f, 0.42f, 0.08f), coralMat, root.transform);

            // Overhead Grey Pipes + Yellow Steel Pillars
            CreateBackdropCube("Pipe_Top", new Vector3(0f, 5.6f, 6.2f), new Vector3(22f, 0.44f, 0.44f), pipeMat, root.transform);
            CreateBackdropCube("Pillar_L", new Vector3(-4.8f, 3.4f, 6.35f), new Vector3(0.50f, 7.2f, 0.50f), yellowMat, root.transform);
            CreateBackdropCube("Pillar_C", new Vector3( 0.4f, 3.4f, 6.35f), new Vector3(0.50f, 7.2f, 0.50f), yellowMat, root.transform);
            CreateBackdropCube("Pillar_R", new Vector3( 5.6f, 3.4f, 6.35f), new Vector3(0.50f, 7.2f, 0.50f), yellowMat, root.transform);

            // Background Factory Conveyor + Shelving + Real 3D Cardboard Crates & Barrels
            for (int c = 0; c < 4; c++)
            {
                PlaceMenuProp("Assets/Art/ThirdParty/Kenney_ConveyorKit/conveyor-bars-sides.fbx", $"BgConveyor_{c}",
                    root.transform, new Vector3(-3.6f + c * 2.2f, 0.35f, 3.8f), Quaternion.Euler(0f, 90f, 0f), new Vector3(2.2f, 0.7f, 1.4f), null);
            }
            PlaceMenuProp("Assets/ImportedAssets/Kenney_Props/cardboardBoxClosed.fbx", "BgCrate_Conv",
                root.transform, new Vector3(-1.6f, 1.05f, 3.8f), Quaternion.Euler(0f, 14f, 0f), new Vector3(0.85f, 0.85f, 0.85f), null);
            PlaceMenuProp("Assets/ImportedAssets/Kenney_Props/cardboardBoxClosed.fbx", "BgCrate_Floor1",
                root.transform, new Vector3(3.6f, 0.45f, 4.6f), Quaternion.Euler(0f, -18f, 0f), new Vector3(0.90f, 0.90f, 0.90f), null);
            PlaceMenuProp("Assets/ImportedAssets/Kenney_Props/cardboardBoxClosed.fbx", "BgCrate_Floor2",
                root.transform, new Vector3(3.6f, 1.32f, 4.6f), Quaternion.Euler(0f, 8f, 0f), new Vector3(0.82f, 0.82f, 0.82f), null);
            PlaceMenuProp("Assets/ImportedAssets/Kenney_PlatformerKit/barrel.fbx", "BgBarrel_Blue",
                root.transform, new Vector3(-3.8f, 0.55f, 5.2f), Quaternion.identity, new Vector3(0.82f, 1.1f, 0.82f), blueMat);
            PlaceMenuProp("Assets/ImportedAssets/Kenney_PlatformerKit/barrel.fbx", "BgBarrel_Yellow",
                root.transform, new Vector3(-2.7f, 0.55f, 5.3f), Quaternion.identity, new Vector3(0.82f, 1.1f, 0.82f), yellowMat);

            // Background Toy Story Shelving Bay on the right
            CreateBackdropCube("BgShelf_Post1", new Vector3(6.2f, 2.6f, 5.4f), new Vector3(0.22f, 5.2f, 0.22f), blueMat, root.transform);
            CreateBackdropCube("BgShelf_Post2", new Vector3(2.6f, 2.6f, 5.4f), new Vector3(0.22f, 5.2f, 0.22f), blueMat, root.transform);
            CreateBackdropCube("BgShelf_Beam1", new Vector3(4.4f, 1.8f, 5.4f), new Vector3(3.8f, 0.18f, 1.1f), yellowMat, root.transform);
            CreateBackdropCube("BgShelf_Beam2", new Vector3(4.4f, 3.4f, 5.4f), new Vector3(3.8f, 0.18f, 1.1f), yellowMat, root.transform);
            PlaceMenuProp("Assets/ImportedAssets/Kenney_Props/cardboardBoxClosed.fbx", "BgShelfBox_1",
                root.transform, new Vector3(3.5f, 2.28f, 5.4f), Quaternion.Euler(0f, 10f, 0f), new Vector3(0.78f, 0.78f, 0.78f), null);
            PlaceMenuProp("Assets/ImportedAssets/Kenney_Props/cardboardBoxClosed.fbx", "BgShelfBox_2",
                root.transform, new Vector3(4.9f, 2.28f, 5.4f), Quaternion.Euler(0f, -12f, 0f), new Vector3(0.78f, 0.78f, 0.78f), null);

            // Balanced Warm Pendant Lamps (attached to ceiling, moderate intensity so nothing burns out!)
            float[] lampXs = { -1.8f, 2.0f };
            for (int i = 0; i < lampXs.Length; i++)
            {
                CreateBackdropCube($"PendantCord_{i}", new Vector3(lampXs[i], 5.65f, 1.0f), new Vector3(0.06f, 2.2f, 0.06f), pipeMat, root.transform);
                PlaceMenuProp("Assets/ImportedAssets/Kenney_Props/lampSquareCeiling.fbx", $"PendantFixture_{i}",
                    root.transform, new Vector3(lampXs[i], 4.55f, 1.0f), Quaternion.identity, new Vector3(0.95f, 0.30f, 0.95f), pipeMat);

                GameObject ptGo = new GameObject($"PendantLight_{i}");
                ptGo.transform.SetParent(root.transform, false);
                ptGo.transform.position = new Vector3(lampXs[i], 4.2f, 1.0f);
                Light pt = ptGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.range = 11f;
                pt.intensity = 2.4f;
                pt.color = new Color(1.00f, 0.90f, 0.74f, 1f);
                pt.shadows = LightShadows.None;
            }

            // Wooden Pallet Stage with Yellow Industrial Border on the Right (where 3D Gira stands!)
            Vector3 stagePos = new Vector3(1.45f, 0.34f, 0.35f);
            GameObject palletModel = PlaceMenuProp("Assets/ImportedAssets/Kenney_PlatformerKit/crate-strong.fbx", "HeroPallet_Wood",
                root.transform, stagePos, Quaternion.identity, new Vector3(2.25f, 0.68f, 2.25f), null);
            if (palletModel == null)
            {
                CreateBackdropCube("HeroPallet_Base", stagePos, new Vector3(2.25f, 0.68f, 2.25f), crateMat, root.transform);
            }
            CreateBackdropCube("HeroPallet_TrimTop", stagePos + new Vector3(0f, 0.34f, 0f), new Vector3(2.38f, 0.12f, 2.38f), yellowMat, root.transform);

            // 2-3 small cardboard boxes around the Hero Pallet
            PlaceMenuProp("Assets/ImportedAssets/Kenney_Props/cardboardBoxClosed.fbx", "StageCrate_L",
                root.transform, new Vector3(-0.15f, 0.36f, 0.85f), Quaternion.Euler(0f, 22f, 0f), new Vector3(0.72f, 0.72f, 0.72f), null);
            PlaceMenuProp("Assets/ImportedAssets/Kenney_Props/cardboardBoxClosed.fbx", "StageCrate_R",
                root.transform, new Vector3(3.15f, 0.34f, 0.55f), Quaternion.Euler(0f, -15f, 0f), new Vector3(0.68f, 0.68f, 0.68f), null);

            // Turntable + Rigged 3D Gira Mascot in Relaxed Idle Pose (arms lowered out of T-pose, materials 100% untouched!)
            GameObject turntable = new GameObject("GiraTurntable");
            turntable.transform.SetParent(root.transform, false);
            turntable.transform.SetPositionAndRotation(new Vector3(1.45f, 0.74f, 0.35f), Quaternion.Euler(0f, 162f, 0f));
            CharacterRotator rotator = turntable.AddComponent<CharacterRotator>();

            GameObject mascotGo = new GameObject("GiraMascot");
            mascotGo.transform.SetParent(turntable.transform, false);
            mascotGo.transform.localPosition = Vector3.zero;
            mascotGo.transform.localScale = Vector3.one * 1.25f;

            Renderer mascotRend = null;
            GameObject giraFbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (giraFbx != null)
            {
                GameObject giraInst = (GameObject)PrefabUtility.InstantiatePrefab(giraFbx);
                giraInst.name = "GiraRiggedModel";
                giraInst.transform.SetParent(mascotGo.transform, false);
                giraInst.transform.localPosition = Vector3.zero;
                giraInst.transform.localRotation = Quaternion.identity;

                foreach (Collider c in giraInst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                foreach (Rigidbody rb in giraInst.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
                foreach (Animator anim in giraInst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(anim);

                // Relax arms downward out of rigid T-pose
                foreach (Transform bone in giraInst.GetComponentsInChildren<Transform>(true))
                {
                    if (bone.name == "UpperArm.L") bone.localRotation *= Quaternion.Euler(0f, 0f, 52f);
                    else if (bone.name == "UpperArm.R") bone.localRotation *= Quaternion.Euler(0f, 0f, -52f);
                    else if (bone.name == "LowerArm.L") bone.localRotation *= Quaternion.Euler(0f, 0f, 12f);
                    else if (bone.name == "LowerArm.R") bone.localRotation *= Quaternion.Euler(0f, 0f, -12f);
                }

                Renderer r = giraInst.GetComponentInChildren<SkinnedMeshRenderer>(true) as Renderer
                          ?? giraInst.GetComponentInChildren<MeshRenderer>(true);
                if (r != null)
                {
                    r.sharedMaterial = giraMat;
                    mascotRend = r;
                }
            }
            else
            {
                GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                fallback.transform.SetParent(mascotGo.transform, false);
                fallback.transform.localPosition = new Vector3(0f, 0.75f, 0f);
                mascotRend = fallback.GetComponent<MeshRenderer>();
                mascotRend.sharedMaterial = yellowMat;
            }

            // Capture crisp 2D portrait icon of Gira's face into Assets/UI/Icons/Icon_Gira.png
            CaptureGiraPortraitIcon(turntable.transform.position + new Vector3(0f, 1.55f, 0f));

            MenuPlushMascot mascot = mascotGo.AddComponent<MenuPlushMascot>();
            mascot.Configure(mascotRend);
            return (mascot, rotator);
        }

        private static GameObject PlaceMenuProp(string fbxPath, string name, Transform parent, Vector3 pos, Quaternion rot, Vector3 targetSize, Material overrideMat)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) return null;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.name = name;
            inst.transform.SetParent(parent, false);
            inst.transform.SetPositionAndRotation(pos, rot);
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Rigidbody rb in inst.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (Animator a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Bounds b = new Bounds(pos, Vector3.zero);
            bool hasBounds = false;
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (overrideMat != null) r.sharedMaterial = overrideMat;
                else if (urpLit != null && r.sharedMaterial != null && r.sharedMaterial.shader.name == "Standard")
                {
                    r.sharedMaterial.shader = urpLit;
                    if (r.sharedMaterial.HasProperty("_Smoothness")) r.sharedMaterial.SetFloat("_Smoothness", 0.2f);
                }
                if (!hasBounds) { b = r.bounds; hasBounds = true; }
                else b.Encapsulate(r.bounds);
            }
            if (hasBounds && b.size.x > 0.001f && b.size.y > 0.001f && b.size.z > 0.001f)
            {
                inst.transform.localScale = new Vector3(
                    targetSize.x / b.size.x,
                    targetSize.y / b.size.y,
                    targetSize.z / b.size.z);
            }
            return inst;
        }

        private static void CaptureGiraPortraitIcon(Vector3 headWorldPos)
        {
            string fullPath = Path.GetFullPath(GiraIconPath);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath));

            const int res = 256;
            RenderTexture rt = new RenderTexture(res, res, 24, RenderTextureFormat.ARGB32);
            GameObject camGo = new GameObject("TempPortraitCam");
            UnityEngine.Camera cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.98f, 0.92f, 0.72f, 1f);
            cam.fieldOfView = 28f;
            cam.targetTexture = rt;
            camGo.transform.position = headWorldPos + new Vector3(-0.35f, 0.10f, -1.65f);
            camGo.transform.LookAt(headWorldPos + new Vector3(0f, -0.05f, 0f));

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            cam.Render();

            Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, res, res), 0, 0);
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());

            RenderTexture.active = prev;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(rt);

            AssetDatabase.ImportAsset(GiraIconPath, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(GiraIconPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
        }

        private static TMP_Text BuildTopRightStatusBar(Transform canvasRoot)
        {
            GameObject bar = new GameObject("TopRight_StatusBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            bar.transform.SetParent(canvasRoot, false);
            RectTransform rt = bar.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-36f, -28f);
            rt.sizeDelta = new Vector2(640f, 58f);

            HorizontalLayoutGroup hlg = bar.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.MiddleRight;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = true;

            CreateStatusPill(bar.transform, "8/8 ONLINE", 185f, new Color(0.16f, 0.18f, 0.22f, 0.90f), Color.white, LoadIconSprite("multiplayer.png"));
            CreateStatusPill(bar.transform, "PING: 24ms", 180f, new Color(0.16f, 0.18f, 0.22f, 0.90f), new Color(0.45f, 0.95f, 0.50f, 1f), LoadIconSprite("barsVertical.png"));
            return CreateStatusPill(bar.transform, "Player1", 230f, new Color(0.96f, 0.94f, 0.89f, 0.98f), new Color(0.26f, 0.16f, 0.09f, 1f), LoadIconSprite("star.png"));
        }

        private static TMP_Text CreateStatusPill(Transform parent, string label, float width, Color bgCol, Color txtCol, Sprite icon = null)
        {
            GameObject pill = new GameObject($"Pill_{label}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            pill.transform.SetParent(parent, false);
            pill.GetComponent<LayoutElement>().preferredWidth = width;
            Image img = pill.GetComponent<Image>();
            img.sprite = _pillSprite;
            img.type = Image.Type.Sliced;
            img.color = bgCol;

            if (icon != null)
            {
                GameObject icoGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icoGo.transform.SetParent(pill.transform, false);
                RectTransform irt = icoGo.GetComponent<RectTransform>();
                irt.anchorMin = new Vector2(0f, 0.5f);
                irt.anchorMax = new Vector2(0f, 0.5f);
                irt.sizeDelta = new Vector2(24f, 24f);
                irt.anchoredPosition = new Vector2(26f, 0f);
                Image icoImg = icoGo.GetComponent<Image>();
                icoImg.sprite = icon;
                icoImg.color = txtCol;
                icoImg.preserveAspect = true;
                icoImg.raycastTarget = false;
            }

            TMP_Text txt = CreateTmpText(pill.transform, "Label", label, 18f, txtCol, TextAlignmentOptions.Center);
            txt.rectTransform.offsetMin = new Vector2(icon != null ? 36f : 12f, 0f);
            txt.rectTransform.offsetMax = new Vector2(-12f, 0f);
            return txt;
        }

        private static (GameObject, GameObject) BuildMainMenuCard(Transform canvasRoot, MainMenuController controller, MenuPlushMascot mascot)
        {
            // Outer Cardboard Frame with yellow metallic corner brackets + Inner Cream Stitched Panel (left-aligned)
            GameObject frame = CreateFramedCardPanel(canvasRoot, "Panel_MainMenu", new Vector2(585f, 880f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(80f, 0f));
            Transform card = frame.transform.Find("InnerCreamPanel") ?? frame.transform;

            // Stylized Stitched PlushWorld Logo Banner at top of card (uses uploaded Logo_PlushWorld.png!)
            GameObject titleArea = new GameObject("Header_Logo", typeof(RectTransform));
            titleArea.transform.SetParent(card, false);
            RectTransform tr = titleArea.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.anchoredPosition = new Vector2(0f, -18f);
            tr.sizeDelta = new Vector2(-24f, 245f);

            Sprite logoSprite = ConfigureSimpleSprite(LogoSpritePath);
            if (logoSprite != null)
            {
                GameObject logoGo = new GameObject("Logo_PlushWorld", typeof(RectTransform), typeof(Image));
                logoGo.transform.SetParent(titleArea.transform, false);
                RectTransform lrt = logoGo.GetComponent<RectTransform>();
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(4f, 4f);
                lrt.offsetMax = new Vector2(-4f, -4f);
                Image lImg = logoGo.GetComponent<Image>();
                lImg.sprite = logoSprite;
                lImg.preserveAspect = true;
                lImg.raycastTarget = false;
            }
            else
            {
                TMP_Text titleText = CreateTmpText(titleArea.transform, "TitleMain", "PLUSH\nWORLD", 78f, new Color(1.00f, 0.78f, 0.24f, 1f), TextAlignmentOptions.Center);
                titleText.outlineWidth = 0.28f;
                titleText.outlineColor = new Color32(84, 44, 18, 255);
            }

            // Main Buttons Stack
            GameObject stack = new GameObject("Buttons_Stack", typeof(RectTransform), typeof(VerticalLayoutGroup));
            stack.transform.SetParent(card, false);
            RectTransform sr = stack.GetComponent<RectTransform>();
            sr.anchorMin = new Vector2(0f, 0f);
            sr.anchorMax = new Vector2(1f, 1f);
            sr.offsetMin = new Vector2(36f, 102f);
            sr.offsetMax = new Vector2(-36f, -276f);

            VerticalLayoutGroup vlg = stack.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 18f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;

            (Button btnJogar, _) = CreateTmpIconButton(stack.transform, "Btn_Jogar", "JOGAR", new Color(1.00f, 0.78f, 0.24f, 1f), 94f, 32f, LoadIconSprite("gamepad.png"));
            UnityEventTools.AddPersistentListener(btnJogar.onClick, controller.OpenModeSelect);

            (Button btnLobbies, _) = CreateTmpIconButton(stack.transform, "Btn_Lobbies", "LOBBYS / SALAS", new Color(0.23f, 0.60f, 0.88f, 1f), 88f, 27f, LoadIconSprite("multiplayer.png"));
            UnityEventTools.AddPersistentListener(btnLobbies.onClick, controller.OpenLobbies);

            (Button btnPeluches, MenuButtonEffects peluchesFx) = CreateTmpIconButton(stack.transform, "Btn_Peluches", "PELUCHES", new Color(0.61f, 0.36f, 0.90f, 1f), 88f, 27f, LoadIconSprite("star.png"));
            UnityEventTools.AddPersistentListener(btnPeluches.onClick, controller.OpenPeluches);
            if (mascot != null)
            {
                if (peluchesFx.onHighlightEnter == null) peluchesFx.onHighlightEnter = new UnityEngine.Events.UnityEvent();
                UnityEventTools.AddPersistentListener(peluchesFx.onHighlightEnter, mascot.TriggerWaveOrJump);
            }

            // Bottom Row: OPÇÕES (half-left) + SAIR (half-right)
            GameObject bottomRow = new GameObject("Row_Bottom", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            bottomRow.transform.SetParent(stack.transform, false);
            bottomRow.GetComponent<LayoutElement>().preferredHeight = 76f;
            HorizontalLayoutGroup rowHlg = bottomRow.GetComponent<HorizontalLayoutGroup>();
            rowHlg.spacing = 14f;
            rowHlg.childControlWidth = true;
            rowHlg.childControlHeight = true;

            (Button btnOpts, _) = CreateTmpIconButton(bottomRow.transform, "Btn_Opcoes", "OPÇÕES", new Color(0.65f, 0.49f, 0.32f, 1f), 76f, 23f, LoadIconSprite("gear.png"));
            UnityEventTools.AddPersistentListener(btnOpts.onClick, controller.OpenOptions);

            (Button btnQuit, _) = CreateTmpIconButton(bottomRow.transform, "Btn_Sair", "SAIR", new Color(0.65f, 0.49f, 0.32f, 1f), 76f, 23f, LoadIconSprite("exitRight.png"));
            UnityEventTools.AddPersistentListener(btnQuit.onClick, controller.QuitGame);

            // Footer raised cleanly ABOVE the bottom dashed stitch line
            TMP_Text footer = CreateTmpText(card, "Footer_Info", "Versão 0.1.0   |   Pressione [A] / [ESPAÇO]", 16f, new Color(0.45f, 0.32f, 0.20f, 0.92f), TextAlignmentOptions.Bottom);
            footer.rectTransform.offsetMin = new Vector2(24f, 36f);
            footer.rectTransform.offsetMax = new Vector2(-24f, -20f);

            return (frame, btnJogar.gameObject);
        }

        private static Sprite ConfigureSimpleSprite(string assetPath)
        {
            if (!File.Exists(Path.GetFullPath(assetPath))) return null;
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null && (imp.textureType != TextureImporterType.Sprite || imp.spriteImportMode != SpriteImportMode.Single))
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static (GameObject, GameObject) BuildModeSelectPopup(Transform canvasRoot, MainMenuController controller)
        {
            GameObject frame = CreateFramedCardPanel(canvasRoot, "Panel_SelectMode", new Vector2(1180f, 720f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-70f, 0f));
            Transform panel = frame.transform.Find("InnerCreamPanel") ?? frame.transform;

            TMP_Text header = CreateTmpText(panel, "Header", "SELECIONAR MODO", 40f, new Color(0.36f, 0.21f, 0.10f, 1f), TextAlignmentOptions.Top);
            header.rectTransform.offsetMax = new Vector2(0f, -28f);

            GameObject row = new GameObject("ModeCards_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(panel, false);
            RectTransform rr = row.GetComponent<RectTransform>();
            rr.anchorMin = Vector2.zero;
            rr.anchorMax = Vector2.one;
            rr.offsetMin = new Vector2(40f, 118f);
            rr.offsetMax = new Vector2(-40f, -104f);
            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;

            Button btnLan = CreateModeCard(
                row.transform, "Card_LAN",
                "REDE LOCAL\n(LAN)",
                "Joga com amigos na mesma rede local no Lobby da Fábrica",
                new Color(0.23f, 0.60f, 0.88f, 1f),
                LoadIconSprite("multiplayer.png"));
            UnityEventTools.AddPersistentListener(btnLan.onClick, controller.LaunchLanLobby);

            Button btnOnline = CreateModeCard(
                row.transform, "Card_Online",
                "ONLINE\nMULTIPLAYER",
                "Lobbies públicos, salas privadas e matchmaking online",
                new Color(1.00f, 0.78f, 0.24f, 1f),
                LoadIconSprite("massiveMultiplayer.png"));
            UnityEventTools.AddPersistentListener(btnOnline.onClick, controller.OpenLobbies);

            Button btnLocal = CreateModeCard(
                row.transform, "Card_Local",
                "LOCAL\n(MESMO PC)",
                "Ecrã partilhado / Comandos no mesmo computador",
                new Color(0.96f, 0.49f, 0.20f, 1f),
                LoadIconSprite("gamepad.png"));
            UnityEventTools.AddPersistentListener(btnLocal.onClick, controller.LaunchLocalSplitScreen);

            (Button btnBack, _) = CreateTmpAnchoredButton(panel, "Btn_Voltar", "VOLTAR", new Color(0.65f, 0.49f, 0.32f, 1f), new Vector2(0f, 0f), new Vector2(210f, 60f), new Vector2(40f, 34f), 22f, LoadIconSprite("return.png"));
            UnityEventTools.AddPersistentListener(btnBack.onClick, controller.ShowMainMenu);

            TMP_Text selectHint = CreateTmpText(panel, "SelectHint", "Pressione [A] / [ENTER] para selecionar", 18f, new Color(0.45f, 0.32f, 0.20f, 0.90f), TextAlignmentOptions.Bottom);
            selectHint.rectTransform.offsetMin = new Vector2(260f, 48f);
            selectHint.rectTransform.offsetMax = new Vector2(-40f, -20f);

            frame.SetActive(false);
            return (frame, btnLan.gameObject);
        }

        private static Button CreateModeCard(Transform parent, string name, string title, string desc, Color color, Sprite icon)
        {
            (Button btn, _) = CreateTmpIconButton(parent, name, string.Empty, color, 440f, 26f, null);

            if (icon != null)
            {
                GameObject icoGo = new GameObject("ModeIcon", typeof(RectTransform), typeof(Image));
                icoGo.transform.SetParent(btn.transform, false);
                RectTransform irt = icoGo.GetComponent<RectTransform>();
                irt.anchorMin = new Vector2(0.5f, 1f);
                irt.anchorMax = new Vector2(0.5f, 1f);
                irt.pivot = new Vector2(0.5f, 1f);
                irt.sizeDelta = new Vector2(108f, 108f);
                irt.anchoredPosition = new Vector2(0f, -42f);
                Image icoImg = icoGo.GetComponent<Image>();
                icoImg.sprite = icon;
                icoImg.color = Color.white;
                icoImg.preserveAspect = true;
                icoImg.raycastTarget = false;
            }

            TMP_Text tTitle = CreateTmpText(btn.transform, "CardTitle", title, 30f, Color.white, TextAlignmentOptions.Center);
            tTitle.rectTransform.anchoredPosition = new Vector2(0f, -6f);
            tTitle.outlineWidth = 0.22f;
            tTitle.outlineColor = new Color32(55, 34, 18, 220);

            // Extra bottom padding so description never hugs the bottom edge
            TMP_Text tDesc = CreateTmpText(btn.transform, "CardDesc", desc, 18f, new Color(0.18f, 0.12f, 0.07f, 0.95f), TextAlignmentOptions.Bottom);
            tDesc.rectTransform.offsetMin = new Vector2(24f, 44f);
            tDesc.rectTransform.offsetMax = new Vector2(-24f, -20f);
            tDesc.enableWordWrapping = true;
            return btn;
        }

        private static GameObject BuildLobbiesPanel(Transform canvasRoot, MainMenuController controller)
        {
            GameObject frame = CreateFramedCardPanel(canvasRoot, "Panel_Lobbies", new Vector2(1280f, 780f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-60f, 0f));
            Transform panel = frame.transform.Find("InnerCreamPanel") ?? frame.transform;
            LobbyListController listCtrl = frame.AddComponent<LobbyListController>();

            TMP_Text header = CreateTmpText(panel, "Header", "LOBBYS / SALAS", 38f, new Color(0.36f, 0.21f, 0.10f, 1f), TextAlignmentOptions.Top);
            header.rectTransform.offsetMax = new Vector2(0f, -22f);

            // Search Input (clean rounded rectangle, not pointy pill)
            InputField searchInput = CreateUiInputField(panel, "Input_Search", "Pesquisar sala ou mapa...", new Vector2(430f, 46f), new Vector2(44f, -88f));

            // Filter toggles with crisp visible checkbox borders
            Toggle hideFull = CreateUiToggle(panel, "Toggle_HideFull", "Ocultar Cheias", false, new Vector2(495f, -92f));
            Toggle hidePriv = CreateUiToggle(panel, "Toggle_HidePriv", "Ocultar Privadas", false, new Vector2(685f, -92f));

            // Top-right action buttons
            (Button btnCreate, _) = CreateTmpAnchoredButton(panel, "Btn_CreateRoom", "+ CRIAR SALA", new Color(1.00f, 0.78f, 0.24f, 1f), new Vector2(1f, 1f), new Vector2(235f, 50f), new Vector2(-44f, -84f), 20f);
            UnityEventTools.AddPersistentListener(btnCreate.onClick, listCtrl.CreateRoomAndEnterLobby);

            (Button btnCode, _) = CreateTmpAnchoredButton(panel, "Btn_JoinCode", "ENTRAR COM IP", new Color(0.23f, 0.60f, 0.88f, 1f), new Vector2(1f, 1f), new Vector2(235f, 44f), new Vector2(-44f, -142f), 17f);
            UnityEventTools.AddPersistentListener(btnCode.onClick, listCtrl.JoinLanLobbyScreen);

            // Column Headers Row directly above the ScrollView
            GameObject colHeader = new GameObject("ColumnHeaders", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
            colHeader.transform.SetParent(panel, false);
            RectTransform chRt = colHeader.GetComponent<RectTransform>();
            chRt.anchorMin = new Vector2(0f, 1f);
            chRt.anchorMax = new Vector2(1f, 1f);
            chRt.pivot = new Vector2(0.5f, 1f);
            chRt.anchoredPosition = new Vector2(0f, -196f);
            chRt.sizeDelta = new Vector2(-88f, 36f);
            colHeader.GetComponent<Image>().color = new Color(0.46f, 0.32f, 0.20f, 0.82f);

            HorizontalLayoutGroup chHlg = colHeader.GetComponent<HorizontalLayoutGroup>();
            chHlg.padding = new RectOffset(24, 16, 4, 4);
            chHlg.spacing = 10f;
            chHlg.childAlignment = TextAnchor.MiddleLeft;
            chHlg.childForceExpandWidth = false;
            chHlg.childForceExpandHeight = true;

            (string label, float w)[] cols =
            {
                ("NOME", 220f), ("MODO", 180f), ("MAPA", 160f),
                ("JOG.", 64f), ("PING", 64f), ("TIPO", 78f), ("AÇÃO", 104f)
            };
            for (int i = 0; i < cols.Length; i++)
            {
                GameObject cGo = new GameObject($"Col_{cols[i].label}", typeof(RectTransform), typeof(LayoutElement));
                cGo.transform.SetParent(colHeader.transform, false);
                cGo.GetComponent<LayoutElement>().preferredWidth = cols[i].w;
                CreateTmpText(cGo.transform, "Txt", cols[i].label, 14f, new Color(1f, 0.94f, 0.82f, 1f), TextAlignmentOptions.MidlineLeft);
            }

            // Scrollable Room List Area (cleanly bounded between column headers & footer)
            GameObject scrollBg = new GameObject("ListBackground", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollBg.transform.SetParent(panel, false);
            RectTransform sbr = scrollBg.GetComponent<RectTransform>();
            sbr.anchorMin = Vector2.zero;
            sbr.anchorMax = Vector2.one;
            sbr.offsetMin = new Vector2(44f, 102f);
            sbr.offsetMax = new Vector2(-44f, -236f);
            scrollBg.GetComponent<Image>().color = new Color(0.46f, 0.32f, 0.20f, 0.35f);

            GameObject content = new GameObject("ListContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(scrollBg.transform, false);
            RectTransform cr = content.GetComponent<RectTransform>();
            cr.anchorMin = new Vector2(0f, 1f);
            cr.anchorMax = new Vector2(1f, 1f);
            cr.pivot = new Vector2(0.5f, 1f);
            cr.offsetMin = new Vector2(10f, 0f);
            cr.offsetMax = new Vector2(-10f, 0f);

            VerticalLayoutGroup cvlg = content.GetComponent<VerticalLayoutGroup>();
            cvlg.spacing = 10f;
            cvlg.padding = new RectOffset(8, 8, 10, 10);
            cvlg.childControlWidth = true;
            cvlg.childControlHeight = true;
            cvlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollBg.GetComponent<ScrollRect>();
            sr.content = cr;
            sr.horizontal = false;
            sr.vertical = true;

            TMP_Text statusLbl = CreateTmpText(panel, "StatusLabel", "6 salas disponíveis", 18f, new Color(0.36f, 0.24f, 0.14f, 1f), TextAlignmentOptions.Bottom);
            statusLbl.rectTransform.offsetMin = new Vector2(20f, 44f);

            (Button btnBack, _) = CreateTmpAnchoredButton(panel, "Btn_Voltar", "VOLTAR", new Color(0.65f, 0.49f, 0.32f, 1f), new Vector2(0f, 0f), new Vector2(190f, 54f), new Vector2(44f, 28f), 20f, LoadIconSprite("return.png"));
            UnityEventTools.AddPersistentListener(btnBack.onClick, controller.ShowMainMenu);

            (Button btnRefresh, _) = CreateTmpAnchoredButton(panel, "Btn_Refresh", "ATUALIZAR", new Color(0.23f, 0.60f, 0.88f, 1f), new Vector2(0f, 0f), new Vector2(200f, 54f), new Vector2(250f, 28f), 19f);
            UnityEventTools.AddPersistentListener(btnRefresh.onClick, listCtrl.RefreshList);

            listCtrl.ConfigureReferences(searchInput, hideFull, hidePriv, content.transform, statusLbl, _pillSprite, _btnSprite, _tmpFont);
            frame.SetActive(false);
            return frame;
        }

        private static (GameObject, TMP_Text) BuildPeluchesPanel(Transform canvasRoot, MainMenuController controller)
        {
            GameObject root = new GameObject("Panel_Peluches", typeof(RectTransform));
            root.transform.SetParent(canvasRoot, false);
            RectTransform rr = root.GetComponent<RectTransform>();
            rr.anchorMin = Vector2.zero;
            rr.anchorMax = Vector2.one;
            rr.offsetMin = Vector2.zero;
            rr.offsetMax = Vector2.zero;

            // Left Character Card — ONLY Gira with her captured 2D portrait icon!
            GameObject leftFrame = CreateFramedCardPanel(root.transform, "Wardrobe_LeftGrid", new Vector2(460f, 620f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(56f, 20f));
            Transform leftCard = leftFrame.transform.Find("InnerCreamPanel") ?? leftFrame.transform;

            TMP_Text header = CreateTmpText(leftCard, "Header", "PELUCHES", 36f, new Color(0.36f, 0.21f, 0.10f, 1f), TextAlignmentOptions.Top);
            header.rectTransform.offsetMax = new Vector2(0f, -24f);

            // Featured Gira Portrait Card
            (Button giraBtn, _) = CreateTmpAnchoredButton(leftCard, "PlushSlot_Gira", string.Empty, new Color(1.00f, 0.84f, 0.34f, 1f), new Vector2(0.5f, 0.5f), new Vector2(250f, 300f), new Vector2(0f, 10f), 22f);
            Sprite giraPortrait = ConfigureSimpleSprite(GiraIconPath);
            if (giraPortrait != null)
            {
                GameObject portFrame = new GameObject("PortraitFrame", typeof(RectTransform), typeof(Image));
                portFrame.transform.SetParent(giraBtn.transform, false);
                RectTransform pfr = portFrame.GetComponent<RectTransform>();
                pfr.anchorMin = new Vector2(0.5f, 1f);
                pfr.anchorMax = new Vector2(0.5f, 1f);
                pfr.pivot = new Vector2(0.5f, 1f);
                pfr.sizeDelta = new Vector2(190f, 190f);
                pfr.anchoredPosition = new Vector2(0f, -24f);
                Image pfImg = portFrame.GetComponent<Image>();
                pfImg.sprite = giraPortrait;
                pfImg.preserveAspect = true;
                pfImg.raycastTarget = false;
            }
            TMP_Text giraName = CreateTmpText(giraBtn.transform, "Name", "Gira", 28f, new Color(0.32f, 0.18f, 0.08f, 1f), TextAlignmentOptions.Bottom);
            giraName.rectTransform.offsetMin = new Vector2(12f, 24f);
            giraName.rectTransform.offsetMax = new Vector2(-12f, -12f);

            TMP_Text moreHint = CreateTmpText(leftCard, "MorePlushHint", "Mais peluches em breve!", 17f, new Color(0.48f, 0.34f, 0.22f, 0.85f), TextAlignmentOptions.Bottom);
            moreHint.rectTransform.offsetMin = new Vector2(20f, 34f);

            // Right Skin / Color Customization Card
            GameObject rightFrame = CreateFramedCardPanel(root.transform, "Wardrobe_RightSkins", new Vector2(400f, 640f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-56f, 20f));
            Transform rightCard = rightFrame.transform.Find("InnerCreamPanel") ?? rightFrame.transform;

            TMP_Text skinHeader = CreateTmpText(rightCard, "SkinHeader", "SKIN / COR", 28f, new Color(0.36f, 0.21f, 0.10f, 1f), TextAlignmentOptions.Top);
            skinHeader.rectTransform.offsetMax = new Vector2(0f, -26f);

            TMP_Text selectedColorLbl = CreateTmpText(rightCard, "SelectedColorLabel", "Skin: Amarelo", 20f, new Color(0.45f, 0.28f, 0.14f, 1f), TextAlignmentOptions.Top);
            selectedColorLbl.rectTransform.offsetMax = new Vector2(0f, -68f);

            GameObject swatchGrid = new GameObject("ColorSwatchGrid", typeof(RectTransform), typeof(GridLayoutGroup));
            swatchGrid.transform.SetParent(rightCard, false);
            RectTransform swr = swatchGrid.GetComponent<RectTransform>();
            swr.anchorMin = Vector2.zero;
            swr.anchorMax = Vector2.one;
            swr.offsetMin = new Vector2(28f, 44f);
            swr.offsetMax = new Vector2(-28f, -112f);

            GridLayoutGroup swGrid = swatchGrid.GetComponent<GridLayoutGroup>();
            swGrid.cellSize = new Vector2(142f, 84f);
            swGrid.spacing = new Vector2(14f, 14f);
            swGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            swGrid.constraintCount = 2;

            Color[] swatchCols =
            {
                new Color(0.98f, 0.82f, 0.28f, 1f),
                new Color(0.45f, 0.78f, 0.98f, 1f),
                new Color(0.48f, 0.90f, 0.62f, 1f),
                new Color(0.98f, 0.58f, 0.76f, 1f),
                new Color(0.98f, 0.66f, 0.36f, 1f),
                new Color(0.72f, 0.56f, 0.98f, 1f),
                new Color(0.38f, 0.88f, 0.86f, 1f),
                new Color(0.96f, 0.46f, 0.46f, 1f)
            };
            string[] swatchNames = { "Amarelo", "Azul Céu", "Menta", "Rosa", "Pêssego", "Lavanda", "Ciano", "Coral" };

            for (int i = 0; i < swatchCols.Length; i++)
            {
                int idx = i;
                (Button swBtn, _) = CreateTmpIconButton(swatchGrid.transform, $"Swatch_{swatchNames[i]}", swatchNames[i], swatchCols[i], 84f, 18f, null);
                UnityEventTools.AddIntPersistentListener(swBtn.onClick, controller.SelectSkinColor, idx);
            }

            // Bottom Action Bar
            (Button btnBack, _) = CreateTmpAnchoredButton(root.transform, "Btn_Voltar", "VOLTAR", new Color(0.65f, 0.49f, 0.32f, 1f), new Vector2(0f, 0f), new Vector2(200f, 60f), new Vector2(56f, 34f), 21f, LoadIconSprite("return.png"));
            UnityEventTools.AddPersistentListener(btnBack.onClick, controller.ShowMainMenu);

            (Button btnRotate, _) = CreateTmpAnchoredButton(root.transform, "Btn_Rotate", "RODAR PERSONAGEM", new Color(0.23f, 0.60f, 0.88f, 1f), new Vector2(0f, 0f), new Vector2(280f, 60f), new Vector2(272f, 34f), 19f);
            UnityEventTools.AddPersistentListener(btnRotate.onClick, controller.RotatePreviewMascot);

            (Button btnConfirm, _) = CreateTmpAnchoredButton(root.transform, "Btn_Confirm", "CONFIRMAR PELUCHE", new Color(0.30f, 0.76f, 0.32f, 1f), new Vector2(1f, 0f), new Vector2(320f, 64f), new Vector2(-56f, 34f), 21f);
            UnityEventTools.AddPersistentListener(btnConfirm.onClick, controller.ShowMainMenu);

            root.SetActive(false);
            return (root, selectedColorLbl);
        }

        private static GameObject BuildOptionsPanel(Transform canvasRoot, MainMenuController controller)
        {
            GameObject frame = CreateFramedCardPanel(canvasRoot, "Panel_Opcoes", new Vector2(1100f, 760f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-90f, 0f));
            Transform panel = frame.transform.Find("InnerCreamPanel") ?? frame.transform;
            SettingsManager settings = frame.AddComponent<SettingsManager>();

            TMP_Text header = CreateTmpText(panel, "Header", "OPÇÕES", 38f, new Color(0.36f, 0.21f, 0.10f, 1f), TextAlignmentOptions.Top);
            header.rectTransform.offsetMax = new Vector2(0f, -20f);

            // 5 Tabs Row
            GameObject tabsRow = new GameObject("TabsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabsRow.transform.SetParent(panel, false);
            RectTransform tr = tabsRow.GetComponent<RectTransform>();
            tr.anchorMin = new Vector2(0f, 1f);
            tr.anchorMax = new Vector2(1f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.anchoredPosition = new Vector2(0f, -78f);
            tr.sizeDelta = new Vector2(-88f, 52f);
            HorizontalLayoutGroup thlg = tabsRow.GetComponent<HorizontalLayoutGroup>();
            thlg.spacing = 10f;
            thlg.childControlWidth = true;
            thlg.childControlHeight = true;

            // Clipped Content Viewport strictly between Tabs (Top=146) and Footer Buttons (Bottom=108) — ZERO overflow!
            GameObject viewport = new GameObject("OptionsViewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(panel, false);
            RectTransform vrt = viewport.GetComponent<RectTransform>();
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = new Vector2(44f, 108f);
            vrt.offsetMax = new Vector2(-44f, -146f);

            string[] tabNames = { "GERAL", "ÁUDIO", "CONTROLOS", "VÍDEO", "FÍSICA" };
            Image[] tabImgs = new Image[tabNames.Length];
            GameObject[] tabBodies = new GameObject[tabNames.Length];

            for (int i = 0; i < tabNames.Length; i++)
            {
                int tabIdx = i;
                (Button tb, _) = CreateTmpIconButton(tabsRow.transform, $"Tab_{tabNames[i]}", tabNames[i], new Color(0.56f, 0.42f, 0.30f, 1f), 50f, 18f, null);
                tabImgs[i] = tb.GetComponent<Image>();
                UnityEventTools.AddIntPersistentListener(tb.onClick, settings.SelectTab, tabIdx);

                GameObject body = new GameObject($"TabBody_{tabNames[i]}", typeof(RectTransform), typeof(VerticalLayoutGroup));
                body.transform.SetParent(viewport.transform, false);
                RectTransform br = body.GetComponent<RectTransform>();
                br.anchorMin = Vector2.zero;
                br.anchorMax = Vector2.one;
                br.offsetMin = new Vector2(6f, 6f);
                br.offsetMax = new Vector2(-6f, -6f);
                VerticalLayoutGroup bvlg = body.GetComponent<VerticalLayoutGroup>();
                bvlg.spacing = 14f;
                bvlg.childControlWidth = true;
                bvlg.childControlHeight = true;
                bvlg.childForceExpandHeight = false;
                tabBodies[i] = body;
            }

            // TAB 0: GERAL (Idioma, Mostrar Dicas, Sensibilidade da Câmara)
            TMP_Text langVal = CreateCycleRow(tabBodies[0].transform, "Idioma", "Português (PT)", settings.CycleLanguage);
            Toggle hintsTog = CreateToggleRow(tabBodies[0].transform, "Mostrar Dicas de Controlos", true);
            (Slider camSensSl, TMP_Text camSensVal) = CreateSliderRow(tabBodies[0].transform, "Sensibilidade da Câmara", 0.50f);

            // TAB 1: ÁUDIO (Volume Geral, Música, SFX)
            (Slider masterSl, TMP_Text masterVal) = CreateSliderRow(tabBodies[1].transform, "Volume Geral", 0.80f);
            (Slider musicSl, TMP_Text musicVal) = CreateSliderRow(tabBodies[1].transform, "Música de Fundo", 0.65f);
            (Slider sfxSl, TMP_Text sfxVal) = CreateSliderRow(tabBodies[1].transform, "Efeitos Sonoros (SFX)", 0.85f);

            // TAB 2: CONTROLOS (2-column Action | Key Badge layout)
            CreateControlBindingRow(tabBodies[2].transform, "Mover", "W A S D  /  Stick Esq.");
            CreateControlBindingRow(tabBodies[2].transform, "Correr", "Shift  /  L3");
            CreateControlBindingRow(tabBodies[2].transform, "Saltar", "Espaço  /  Botão A");
            CreateControlBindingRow(tabBodies[2].transform, "Cambalhota / Esquiva", "Ctrl ou C  /  Botão B");
            CreateControlBindingRow(tabBodies[2].transform, "Soco / Agarrar (Manter)", "Clique Esq/Dir  /  LB / RB");
            CreateControlBindingRow(tabBodies[2].transform, "Levantar Jogador", "Agarrar + Rato Cima");
            CreateControlBindingRow(tabBodies[2].transform, "Pontapé / Cabeçada", "L / F  /  Botão X / Y");

            // TAB 3: VÍDEO (Modo de Janela, Resolução, Qualidade, FPS, V-Sync)
            Toggle fsTog = CreateToggleRow(tabBodies[3].transform, "Ecrã Inteiro", true);
            TMP_Text resVal = CreateCycleRow(tabBodies[3].transform, "Resolução", "1920 x 1080 (16:9)", settings.CycleResolution);
            TMP_Text qualVal = CreateCycleRow(tabBodies[3].transform, "Qualidade Gráfica", "Médio", settings.CycleQuality);
            TMP_Text fpsVal = CreateCycleRow(tabBodies[3].transform, "Limite de FPS", "60 FPS", settings.CycleFps);
            Toggle vsTog = CreateToggleRow(tabBodies[3].transform, "V-Sync", true);

            // TAB 4: FÍSICA (Qualidade Active Ragdoll)
            TMP_Text physVal = CreateCycleRow(tabBodies[4].transform, "Física Active Ragdoll", "Estável (12 it.)", settings.CyclePhysics);
            CreateInfoRow(tabBodies[4].transform, "Mais iterações do solver tornam os braços e o equilíbrio do peluche mais firmes, com ligeiro custo de CPU.");

            TMP_Text feedbackLbl = CreateTmpText(panel, "FeedbackLabel", string.Empty, 18f, new Color(0.18f, 0.58f, 0.22f, 1f), TextAlignmentOptions.Bottom);
            feedbackLbl.rectTransform.offsetMin = new Vector2(20f, 38f);

            (Button btnBack, _) = CreateTmpAnchoredButton(panel, "Btn_Voltar", "VOLTAR", new Color(0.65f, 0.49f, 0.32f, 1f), new Vector2(0f, 0f), new Vector2(185f, 56f), new Vector2(44f, 28f), 20f, LoadIconSprite("return.png"));
            UnityEventTools.AddPersistentListener(btnBack.onClick, controller.ShowMainMenu);

            (Button btnDefault, _) = CreateTmpAnchoredButton(panel, "Btn_Default", "PADRÃO", new Color(0.56f, 0.42f, 0.30f, 1f), new Vector2(0f, 0f), new Vector2(180f, 56f), new Vector2(244f, 28f), 20f);
            UnityEventTools.AddPersistentListener(btnDefault.onClick, settings.ResetToDefaults);

            (Button btnSave, _) = CreateTmpAnchoredButton(panel, "Btn_Save", "GUARDAR ALTERAÇÕES", new Color(0.30f, 0.76f, 0.32f, 1f), new Vector2(1f, 0f), new Vector2(315f, 58f), new Vector2(-44f, 28f), 19f);
            UnityEventTools.AddPersistentListener(btnSave.onClick, settings.SaveAndApply);

            settings.ConfigureReferences(
                langVal, hintsTog, camSensSl, camSensVal,
                masterSl, masterVal,
                musicSl, musicVal,
                sfxSl, sfxVal,
                fsTog, resVal, qualVal, fpsVal, vsTog,
                physVal,
                feedbackLbl,
                tabBodies, tabImgs);

            frame.SetActive(false);
            return frame;
        }

        private static GameObject CreateFramedCardPanel(Transform parent, string name, Vector2 size, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos)
        {
            GameObject frame = new GameObject(name, typeof(RectTransform), typeof(Image));
            frame.transform.SetParent(parent, false);
            RectTransform frt = frame.GetComponent<RectTransform>();
            frt.anchorMin = anchorMin;
            frt.anchorMax = anchorMax;
            frt.pivot = new Vector2(anchorMin.x, anchorMin.y);
            frt.anchoredPosition = anchoredPos;
            frt.sizeDelta = size;

            Image fImg = frame.GetComponent<Image>();
            fImg.sprite = _cardboardFrameSprite ?? _creamPanelSprite;
            fImg.type = Image.Type.Sliced;
            fImg.color = Color.white;

            GameObject inner = new GameObject("InnerCreamPanel", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(frame.transform, false);
            RectTransform irt = inner.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(18f, 18f);
            irt.offsetMax = new Vector2(-18f, -18f);

            Image iImg = inner.GetComponent<Image>();
            iImg.sprite = _creamPanelSprite;
            iImg.type = Image.Type.Sliced;
            iImg.color = Color.white;
            return frame;
        }

        private static GameObject CreateCardPanel(Transform parent, string name, Vector2 size, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos)
        {
            GameObject panel = new GameObject(name, typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(parent, false);
            RectTransform rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMin.x, anchorMin.y);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Image img = panel.GetComponent<Image>();
            img.sprite = _creamPanelSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            return panel;
        }

        private static (Button, MenuButtonEffects) CreateTmpIconButton(
            Transform parent, string name, string label, Color color, float height, float fontSize, Sprite icon)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = height;

            Image img = go.GetComponent<Image>();
            img.sprite = _btnSprite;
            img.type = Image.Type.Sliced;
            img.color = color;

            // Hover stitch highlight overlay
            GameObject stitchGo = new GameObject("StitchGlow", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            stitchGo.transform.SetParent(go.transform, false);
            RectTransform str = stitchGo.GetComponent<RectTransform>();
            str.anchorMin = Vector2.zero;
            str.anchorMax = Vector2.one;
            str.offsetMin = Vector2.zero;
            str.offsetMax = Vector2.zero;
            Image stitchImg = stitchGo.GetComponent<Image>();
            stitchImg.sprite = _stitchGlowSprite;
            stitchImg.type = Image.Type.Sliced;
            stitchImg.raycastTarget = false;
            CanvasGroup stitchCg = stitchGo.GetComponent<CanvasGroup>();
            stitchCg.alpha = 0f;

            // Selection star indicator on right edge
            GameObject starGo = new GameObject("SelectionStar", typeof(RectTransform), typeof(Image));
            starGo.transform.SetParent(go.transform, false);
            RectTransform starRt = starGo.GetComponent<RectTransform>();
            starRt.anchorMin = new Vector2(1f, 0.5f);
            starRt.anchorMax = new Vector2(1f, 0.5f);
            starRt.sizeDelta = new Vector2(28f, 28f);
            starRt.anchoredPosition = new Vector2(-24f, 0f);
            Image starImg = starGo.GetComponent<Image>();
            starImg.sprite = LoadIconSprite("star.png");
            starImg.color = new Color(1f, 0.96f, 0.72f, 1f);
            starImg.preserveAspect = true;
            starImg.raycastTarget = false;
            starGo.SetActive(false);

            if (icon != null)
            {
                GameObject icoGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                icoGo.transform.SetParent(go.transform, false);
                RectTransform irt = icoGo.GetComponent<RectTransform>();
                irt.anchorMin = new Vector2(0f, 0.5f);
                irt.anchorMax = new Vector2(0f, 0.5f);
                float icoSize = Mathf.Clamp(height * 0.44f, 28f, 44f);
                irt.sizeDelta = new Vector2(icoSize, icoSize);
                irt.anchoredPosition = new Vector2(36f, 2f);
                Image icoImg = icoGo.GetComponent<Image>();
                icoImg.sprite = icon;
                icoImg.color = Color.white;
                icoImg.preserveAspect = true;
                icoImg.raycastTarget = false;
            }

            if (!string.IsNullOrEmpty(label))
            {
                TMP_Text txt = CreateTmpText(go.transform, "Label", label, fontSize, Color.white, TextAlignmentOptions.Center);
                txt.outlineWidth = 0.20f;
                txt.outlineColor = new Color32(50, 30, 14, 210);
                if (icon != null)
                {
                    txt.rectTransform.offsetMin = new Vector2(46f, 4f);
                    txt.rectTransform.offsetMax = new Vector2(-20f, 0f);
                }
            }

            MenuButtonEffects fx = go.AddComponent<MenuButtonEffects>();
            fx.ConfigureReferences(img, stitchCg, starGo, _uiAudio, _hoverSfx, _clickSfx);
            return (go.GetComponent<Button>(), fx);
        }

        private static (Button, MenuButtonEffects) CreateTmpAnchoredButton(
            Transform parent, string name, string label, Color color,
            Vector2 anchor, Vector2 size, Vector2 anchoredPos, float fontSize, Sprite icon = null)
        {
            (Button btn, MenuButtonEffects fx) = CreateTmpIconButton(parent, name, label, color, size.y, fontSize, icon);
            RectTransform rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;
            return (btn, fx);
        }

        private static TMP_Text CreateTmpText(Transform parent, string name, string content, float fontSize, Color color, TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            if (_tmpFont != null) t.font = _tmpFont;
            t.text = content;
            t.fontSize = fontSize;
            t.fontStyle = FontStyles.Bold;
            t.color = color;
            t.alignment = alignment;
            t.raycastTarget = false;
            return t;
        }

        private static (Button, MenuButtonEffects) CreateFabricButton(Transform parent, string name, string label, Color color, float height, int fontSize)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = height;

            Image img = go.GetComponent<Image>();
            img.sprite = _btnSprite;
            img.type = Image.Type.Sliced;
            img.color = color;

            // Hover stitch highlight overlay
            GameObject stitchGo = new GameObject("StitchGlow", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            stitchGo.transform.SetParent(go.transform, false);
            RectTransform str = stitchGo.GetComponent<RectTransform>();
            str.anchorMin = Vector2.zero;
            str.anchorMax = Vector2.one;
            str.offsetMin = Vector2.zero;
            str.offsetMax = Vector2.zero;
            Image stitchImg = stitchGo.GetComponent<Image>();
            stitchImg.sprite = _stitchGlowSprite;
            stitchImg.type = Image.Type.Sliced;
            stitchImg.raycastTarget = false;
            CanvasGroup stitchCg = stitchGo.GetComponent<CanvasGroup>();
            stitchCg.alpha = 0f;

            // Selection star indicator on right edge
            GameObject starGo = new GameObject("SelectionStar", typeof(RectTransform), typeof(Text));
            starGo.transform.SetParent(go.transform, false);
            RectTransform starRt = starGo.GetComponent<RectTransform>();
            starRt.anchorMin = new Vector2(1f, 0.5f);
            starRt.anchorMax = new Vector2(1f, 0.5f);
            starRt.sizeDelta = new Vector2(40f, 40f);
            starRt.anchoredPosition = new Vector2(-28f, 0f);
            Text starTxt = starGo.GetComponent<Text>();
            starTxt.font = _uiFont;
            starTxt.text = "✦";
            starTxt.fontSize = 24;
            starTxt.alignment = TextAnchor.MiddleCenter;
            starTxt.color = new Color(1f, 0.96f, 0.72f, 1f);
            starTxt.raycastTarget = false;
            starGo.SetActive(false);

            if (!string.IsNullOrEmpty(label))
            {
                Text txt = CreateUiText(go.transform, "Label", label, fontSize, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                Outline outline = txt.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.20f, 0.12f, 0.06f, 0.65f);
                outline.effectDistance = new Vector2(1.5f, -1.5f);
            }

            MenuButtonEffects fx = go.AddComponent<MenuButtonEffects>();
            fx.ConfigureReferences(img, stitchCg, starGo, _uiAudio, _hoverSfx, _clickSfx);
            return (go.GetComponent<Button>(), fx);
        }

        private static (Button, MenuButtonEffects) CreateAnchoredButton(
            Transform parent, string name, string label, Color color,
            Vector2 anchor, Vector2 size, Vector2 anchoredPos, int fontSize)
        {
            (Button btn, MenuButtonEffects fx) = CreateFabricButton(parent, name, label, color, size.y, fontSize);
            RectTransform rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;
            return (btn, fx);
        }

        private static Text CreateUiText(Transform parent, string name, string content, int fontSize, FontStyle style, Color color, TextAnchor anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Text t = go.GetComponent<Text>();
            t.font = _uiFont;
            t.text = content;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = anchor;
            t.raycastTarget = false;
            return t;
        }

        private static InputField CreateUiInputField(Transform parent, string name, string placeholder, Vector2 size, Vector2 anchoredPos)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;

            // Clean rounded rectangle sprite (not pointy pill)
            Image img = go.GetComponent<Image>();
            img.sprite = _btnSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(0.54f, 0.40f, 0.28f, 0.92f);

            Text ph = CreateUiText(go.transform, "Placeholder", placeholder, 17, FontStyle.Italic, new Color(0.96f, 0.92f, 0.84f, 0.75f), TextAnchor.MiddleLeft);
            ph.rectTransform.offsetMin = new Vector2(18f, 0f);
            Text txt = CreateUiText(go.transform, "Text", string.Empty, 17, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            txt.rectTransform.offsetMin = new Vector2(18f, 0f);
            txt.supportRichText = false;

            InputField field = go.GetComponent<InputField>();
            field.textComponent = txt;
            field.placeholder = ph;
            return field;
        }

        private static Toggle CreateUiToggle(Transform parent, string name, string label, bool defaultOn, Vector2 anchoredPos)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Toggle));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(185f, 38f);
            rt.anchoredPosition = anchoredPos;

            // Visible dark brown border around checkbox
            GameObject boxBorder = new GameObject("BoxBorder", typeof(RectTransform), typeof(Image));
            boxBorder.transform.SetParent(go.transform, false);
            RectTransform bbr = boxBorder.GetComponent<RectTransform>();
            bbr.anchorMin = new Vector2(0f, 0.5f);
            bbr.anchorMax = new Vector2(0f, 0.5f);
            bbr.sizeDelta = new Vector2(30f, 30f);
            bbr.anchoredPosition = new Vector2(15f, 0f);
            boxBorder.GetComponent<Image>().color = new Color(0.42f, 0.28f, 0.16f, 1f);

            GameObject box = new GameObject("Box", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(boxBorder.transform, false);
            RectTransform br = box.GetComponent<RectTransform>();
            br.anchorMin = Vector2.zero;
            br.anchorMax = Vector2.one;
            br.offsetMin = new Vector2(2.5f, 2.5f);
            br.offsetMax = new Vector2(-2.5f, -2.5f);
            box.GetComponent<Image>().color = new Color(0.98f, 0.94f, 0.86f, 1f);

            GameObject check = new GameObject("Check", typeof(RectTransform), typeof(Image));
            check.transform.SetParent(box.transform, false);
            RectTransform chr = check.GetComponent<RectTransform>();
            chr.anchorMin = Vector2.zero;
            chr.anchorMax = Vector2.one;
            chr.offsetMin = new Vector2(4f, 4f);
            chr.offsetMax = new Vector2(-4f, -4f);
            Image checkImg = check.GetComponent<Image>();
            checkImg.color = new Color(0.28f, 0.74f, 0.30f, 1f);

            TMP_Text lbl = CreateTmpText(go.transform, "Label", label, 16f, new Color(0.30f, 0.20f, 0.12f, 1f), TextAlignmentOptions.MidlineLeft);
            lbl.rectTransform.offsetMin = new Vector2(38f, 0f);

            Toggle tog = go.GetComponent<Toggle>();
            tog.targetGraphic = box.GetComponent<Image>();
            tog.graphic = checkImg;
            tog.isOn = defaultOn;
            return tog;
        }

        private static (Slider, TMP_Text) CreateSliderRow(Transform parent, string label, float defaultVal)
        {
            GameObject row = CreateSettingsRowBase(parent, label);

            // Clean fixed-height Slider (16px track + 28x28px handle — NEVER a giant yellow block!)
            GameObject slGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
            slGo.transform.SetParent(row.transform, false);
            LayoutElement sle = slGo.GetComponent<LayoutElement>();
            sle.preferredWidth = 310f;
            sle.preferredHeight = 28f;

            GameObject bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(slGo.transform, false);
            RectTransform bgr = bg.GetComponent<RectTransform>();
            bgr.anchorMin = new Vector2(0f, 0.5f);
            bgr.anchorMax = new Vector2(1f, 0.5f);
            bgr.pivot = new Vector2(0.5f, 0.5f);
            bgr.sizeDelta = new Vector2(0f, 16f);
            bgr.anchoredPosition = Vector2.zero;
            Image bgImg = bg.GetComponent<Image>();
            bgImg.sprite = _pillSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.68f, 0.56f, 0.44f, 1f);

            GameObject fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(slGo.transform, false);
            RectTransform far = fillArea.GetComponent<RectTransform>();
            far.anchorMin = new Vector2(0f, 0.5f);
            far.anchorMax = new Vector2(1f, 0.5f);
            far.pivot = new Vector2(0.5f, 0.5f);
            far.sizeDelta = new Vector2(-12f, 16f);
            far.anchoredPosition = Vector2.zero;

            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(fillArea.transform, false);
            RectTransform fr = fill.GetComponent<RectTransform>();
            fr.anchorMin = new Vector2(0f, 0f);
            fr.anchorMax = new Vector2(0f, 1f);
            fr.pivot = new Vector2(0.5f, 0.5f);
            fr.sizeDelta = new Vector2(10f, 0f);
            Image fillImg = fill.GetComponent<Image>();
            fillImg.sprite = _pillSprite;
            fillImg.type = Image.Type.Sliced;
            fillImg.color = new Color(1.00f, 0.78f, 0.24f, 1f);

            GameObject handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(slGo.transform, false);
            RectTransform har = handleArea.GetComponent<RectTransform>();
            har.anchorMin = new Vector2(0f, 0.5f);
            har.anchorMax = new Vector2(1f, 0.5f);
            har.pivot = new Vector2(0.5f, 0.5f);
            har.sizeDelta = new Vector2(-24f, 28f);
            har.anchoredPosition = Vector2.zero;

            GameObject handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(handleArea.transform, false);
            RectTransform hr = handle.GetComponent<RectTransform>();
            hr.anchorMin = new Vector2(0f, 0.5f);
            hr.anchorMax = new Vector2(0f, 0.5f);
            hr.pivot = new Vector2(0.5f, 0.5f);
            hr.sizeDelta = new Vector2(28f, 28f);
            Image hImg = handle.GetComponent<Image>();
            hImg.sprite = _pillSprite;
            hImg.color = Color.white;

            Slider sl = slGo.GetComponent<Slider>();
            sl.direction = Slider.Direction.LeftToRight;
            sl.fillRect = fr;
            sl.handleRect = hr;
            sl.targetGraphic = hImg;
            sl.minValue = 0f;
            sl.maxValue = 1f;
            sl.value = defaultVal;

            GameObject valGo = new GameObject("Value", typeof(RectTransform), typeof(LayoutElement));
            valGo.transform.SetParent(row.transform, false);
            valGo.GetComponent<LayoutElement>().preferredWidth = 72f;
            TMP_Text valTxt = CreateTmpText(valGo.transform, "Txt", $"{Mathf.RoundToInt(defaultVal * 100f)}%", 18f, new Color(0.30f, 0.20f, 0.12f, 1f), TextAlignmentOptions.MidlineRight);

            return (sl, valTxt);
        }

        private static Toggle CreateToggleRow(Transform parent, string label, bool defaultOn)
        {
            GameObject row = CreateSettingsRowBase(parent, label);
            Toggle tog = CreateUiToggle(row.transform, "Toggle", defaultOn ? "Ligado" : "Desligado", defaultOn, Vector2.zero);
            tog.gameObject.AddComponent<LayoutElement>().preferredWidth = 155f;
            return tog;
        }

        private static TMP_Text CreateCycleRow(Transform parent, string label, string initialValue, UnityEngine.Events.UnityAction<int> cycleAction)
        {
            GameObject row = CreateSettingsRowBase(parent, label);

            (Button prevBtn, _) = CreateTmpIconButton(row.transform, "Prev", "<", new Color(0.72f, 0.54f, 0.34f, 1f), 40f, 18f, null);
            prevBtn.GetComponent<LayoutElement>().preferredWidth = 46f;
            UnityEventTools.AddIntPersistentListener(prevBtn.onClick, cycleAction, -1);

            GameObject valGo = new GameObject("Value", typeof(RectTransform), typeof(LayoutElement));
            valGo.transform.SetParent(row.transform, false);
            valGo.GetComponent<LayoutElement>().preferredWidth = 230f;
            TMP_Text valTxt = CreateTmpText(valGo.transform, "Txt", initialValue, 18f, new Color(0.28f, 0.18f, 0.10f, 1f), TextAlignmentOptions.Center);

            (Button nextBtn, _) = CreateTmpIconButton(row.transform, "Next", ">", new Color(0.72f, 0.54f, 0.34f, 1f), 40f, 18f, null);
            nextBtn.GetComponent<LayoutElement>().preferredWidth = 46f;
            UnityEventTools.AddIntPersistentListener(nextBtn.onClick, cycleAction, 1);

            return valTxt;
        }

        private static void CreateControlBindingRow(Transform parent, string actionName, string keyBinding)
        {
            GameObject row = CreateSettingsRowBase(parent, actionName);

            GameObject badge = new GameObject("KeyBadge", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            badge.transform.SetParent(row.transform, false);
            LayoutElement ble = badge.GetComponent<LayoutElement>();
            ble.preferredWidth = 290f;
            ble.preferredHeight = 36f;
            Image bImg = badge.GetComponent<Image>();
            bImg.sprite = _pillSprite;
            bImg.type = Image.Type.Sliced;
            bImg.color = new Color(0.42f, 0.29f, 0.18f, 0.92f);

            CreateTmpText(badge.transform, "Binding", keyBinding, 16f, new Color(1f, 0.94f, 0.80f, 1f), TextAlignmentOptions.Center);
        }

        private static void CreateInfoRow(Transform parent, string text)
        {
            GameObject go = new GameObject("InfoRow", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 110f;
            Image bg = go.GetComponent<Image>();
            bg.sprite = _pillSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.96f, 0.92f, 0.84f, 0.95f);

            TMP_Text t = CreateTmpText(go.transform, "Info", text, 18f, new Color(0.32f, 0.22f, 0.12f, 1f), TextAlignmentOptions.Center);
            t.rectTransform.offsetMin = new Vector2(24f, 16f);
            t.rectTransform.offsetMax = new Vector2(-24f, -16f);
            t.enableWordWrapping = true;
        }

        private static GameObject CreateSettingsRowBase(Transform parent, string label)
        {
            GameObject row = new GameObject($"Row_{label}", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);
            row.GetComponent<LayoutElement>().preferredHeight = 56f;
            Image bg = row.GetComponent<Image>();
            bg.sprite = _pillSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.97f, 0.93f, 0.85f, 0.96f);

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(22, 22, 8, 8);
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childForceExpandWidth = false;

            GameObject lblGo = new GameObject("Label", typeof(RectTransform), typeof(LayoutElement));
            lblGo.transform.SetParent(row.transform, false);
            LayoutElement le = lblGo.GetComponent<LayoutElement>();
            le.flexibleWidth = 1f;
            CreateTmpText(lblGo.transform, "Txt", label, 19f, new Color(0.28f, 0.18f, 0.10f, 1f), TextAlignmentOptions.MidlineLeft);
            return row;
        }

        private static void CreateBackdropCube(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.isStatic = true;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static Material LoadOrFallbackMat(string path, Color fallbackColor)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material created = new Material(s);
            if (created.HasProperty("_BaseColor")) created.SetColor("_BaseColor", fallbackColor);
            return created;
        }

        private static Mesh LoadGiraMesh()
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(FbxPath);
            if (assets == null) return null;
            foreach (Object obj in assets)
            {
                if (obj is Mesh m) return m;
            }
            return null;
        }

        private static Sprite EnsureRoundedStitchedSprite(
            string assetPath, int size, int cornerRadius, int borderWidth, bool drawStitches,
            Color32 fillCol, Color32 borderCol, Color32 stitchCol)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = cornerRadius;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Max(r - x, x - (size - 1 - r)));
                    float dy = Mathf.Max(0f, Mathf.Max(r - y, y - (size - 1 - r)));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist > r)
                    {
                        tex.SetPixel(x, y, new Color32(0, 0, 0, 0));
                        continue;
                    }

                    bool isOuterBorder = dist > r - borderWidth || x < borderWidth || x >= size - borderWidth || y < borderWidth || y >= size - borderWidth;
                    Color32 col = isOuterBorder ? borderCol : fillCol;

                    if (drawStitches && !isOuterBorder)
                    {
                        int inset = borderWidth + 5;
                        bool onStitchRing =
                            (x == inset || x == size - 1 - inset) && y >= inset && y <= size - 1 - inset ||
                            (y == inset || y == size - 1 - inset) && x >= inset && x <= size - 1 - inset;
                        if (onStitchRing && (((x + y) / 6) % 2 == 0))
                        {
                            col = stitchCol;
                        }
                    }

                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            File.WriteAllBytes(Path.GetFullPath(assetPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                int b = cornerRadius + 4;
                imp.spriteBorder = new Vector4(b, b, b, b);
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static Sprite EnsureStitchOverlaySprite(string assetPath, int size, int cornerRadius)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            int inset = 9;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 glow = new Color32(255, 248, 210, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool onBand =
                        ((x >= inset && x <= inset + 2) || (x >= size - 1 - inset - 2 && x <= size - 1 - inset)) && y >= inset && y <= size - 1 - inset ||
                        ((y >= inset && y <= inset + 2) || (y >= size - 1 - inset - 2 && y <= size - 1 - inset)) && x >= inset && x <= size - 1 - inset;
                    bool dash = ((x + y) / 6) % 2 == 0;
                    tex.SetPixel(x, y, onBand && dash ? glow : clear);
                }
            }

            tex.Apply();
            File.WriteAllBytes(Path.GetFullPath(assetPath), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                int b = cornerRadius + 4;
                imp.spriteBorder = new Vector4(b, b, b, b);
                imp.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void RegisterMainMenuInBuildSettings()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
            string[] orderedPaths =
            {
                MainMenuScenePath,
                "Assets/Scenes/LobbyArena.unity",
                "Assets/Scenes/OnlineArena.unity",
                "Assets/Scenes/OnlineArena_ToyBlocks.unity",
                "Assets/Scenes/TestArena.unity"
            };

            foreach (string path in orderedPaths)
            {
                if (File.Exists(path))
                {
                    scenes.Add(new EditorBuildSettingsScene(path, true));
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
#endif
