using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using PlushWorld.UI;

namespace PlushWorld.Editor.SetupModules
{
    /// <summary>
    /// Replaces the old primitive MainMenu backdrop with Menu_Workshop_Final.fbx,
    /// sets up cozy URP workshop lighting + persistent Bloom/DepthOfField Global Volume,
    /// places zero-physics decorative 3D plushies (Hero Gira waving, Bento, ModeSelect Gira,
    /// 5-character turntable on Crate_Pedestal_Hazard + Options Gira holding Prop_Wrench_Cartoon),
    /// generates crisp 9-slice stitched kraft-cardboard UI theme PNGs, and builds all 5 remodeled screens.
    /// NEVER modifies any playable character prefab!
    /// </summary>
    internal static class MainMenuSetupModule
    {
        private const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        private const string WorkshopFbxPath = "Assets/Models/Maps/Menu_Workshop_Final.fbx";
        private const string WrenchFbxPath = "Assets/Models/Props/PlushWorldKit/MenuWorkshop/Prop_Wrench_Cartoon.fbx";
        private const string ThemeDir = "Assets/Textures/UI/MenuTheme";
        private const string MaterialsDir = "Assets/Materials/MenuWorkshop";
        private const string VolumeProfilePath = "Assets/Settings/MenuWorkshop_VolumeProfile.asset";
        private const string FredokaFontPath = "Assets/UI/Fonts/Fredoka-Bold SDF.asset";

        private static readonly string[] PlayablePrefabPaths =
        {
            "Assets/Prefabs/Characters/Gira_ActiveRagdoll.prefab",
            "Assets/Prefabs/Characters/Bento_ActiveRagdoll.prefab",
            "Assets/Prefabs/Characters/Dino_ActiveRagdoll.prefab",
            "Assets/Prefabs/Characters/Pipoca_ActiveRagdoll.prefab",
            "Assets/Prefabs/Characters/Tico_ActiveRagdoll.prefab"
        };

        private static readonly string[] CharacterIconPaths =
        {
            "Assets/Textures/UI/Characters/Icon_Gira.png",
            "Assets/Textures/UI/Characters/Icon_Bento.png",
            "Assets/Textures/UI/Characters/Icon_Dino.png",
            "Assets/Textures/UI/Characters/Icon_Pipoca.png",
            "Assets/Textures/UI/Characters/Icon_Tico.png"
        };

        private static readonly string[] CharacterCardTitles = { "GIRA", "BENTO", "DINO", "PIPOCA", "TICO" };
        private static readonly string[] CharacterCardSubs = { "Girafa", "Urso", "Dinossauro", "Coelho", "Elefante" };

        // Theme palette matching stitched kraft-cardboard + plush toy workshop references
        private static readonly Color ColTextDark = new Color(0.27f, 0.16f, 0.09f, 1f);
        private static readonly Color ColTextWarm = new Color(0.42f, 0.28f, 0.17f, 1f);
        private static readonly Color ColCream = new Color(0.98f, 0.95f, 0.88f, 1f);
        private static readonly Color ColYellow = new Color(0.96f, 0.74f, 0.18f, 1f);
        private static readonly Color ColBlue = new Color(0.24f, 0.54f, 0.78f, 1f);
        private static readonly Color ColPurple = new Color(0.55f, 0.36f, 0.78f, 1f);
        private static readonly Color ColOrange = new Color(0.91f, 0.49f, 0.22f, 1f);
        private static readonly Color ColGreen = new Color(0.28f, 0.70f, 0.34f, 1f);
        private static readonly Color ColBrown = new Color(0.56f, 0.40f, 0.27f, 1f);
        private static readonly Color ColBrownDark = new Color(0.44f, 0.29f, 0.18f, 1f);

        private struct ThemeSprites
        {
            public Sprite logoPlushWorld;
            public Sprite cardboardPanel;
            public Sprite creamPanel;
            public Sprite hangingTag;
            public Sprite button;
            public Sprite softRow;
            public Sprite innerStitchFrame;
            public Sprite iconLan;
            public Sprite iconOnline;
            public Sprite iconLocal;
            public Sprite iconGear;
            public Sprite iconStar;
            public Sprite iconDoor;
            public Sprite iconCheck;
            public Sprite iconAudio;
            public Sprite iconGamepad;
            public Sprite iconMonitor;
            public Sprite iconSparkle;
        }

        public static string IntegrateMainMenuInternal()
        {
            if (EditorApplication.isPlaying)
            {
                throw new InvalidOperationException("Stop Play Mode before running PlushWorldMenuWorkshopIntegrator.");
            }

            // 1. Generate 9-slice stitched cardboard PNG sprites & icons
            ThemeSprites sprites = GenerateAndLoadThemeSprites();

            // 2. Configure FBX import settings & URP materials
            ConfigureModelImporter(WorkshopFbxPath);
            ConfigureModelImporter(WrenchFbxPath);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 3. Open MainMenu scene cleanly
            var scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);

            // Remove old primitive backdrop, lighting, volume, canvas & any previous integration roots
            DestroyIfExists("Menu3D_FactoryBackdrop");
            DestroyIfExists("Menu_Workshop_Final");
            DestroyIfExists("MenuWorkshop_Lighting");
            DestroyIfExists("MenuWorkshop_Characters");
            DestroyIfExists("MenuWorkshop_Systems");
            DestroyIfExists("Key Light");
            DestroyIfExists("GiraRimLight");
            DestroyIfExists("Global Volume (URP)");
            DestroyIfExists("Global Volume (Workshop)");
            DestroyIfExists("Canvas_MainMenu");

            // 4. Instantiate Menu_Workshop_Final.fbx at (0,0,0), Scale (1,1,1)
            GameObject workshopAsset = AssetDatabase.LoadAssetAtPath<GameObject>(WorkshopFbxPath);
            if (workshopAsset == null)
            {
                throw new FileNotFoundException("Missing FBX: " + WorkshopFbxPath);
            }

            GameObject workshopRoot = (GameObject)PrefabUtility.InstantiatePrefab(workshopAsset);
            workshopRoot.name = "Menu_Workshop_Final";
            workshopRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            workshopRoot.transform.localScale = Vector3.one;
            UpgradeSceneMaterialsToURP(workshopRoot);

            // Locate all 9 Anchor_* Empties
            Transform camMain = FindDeep(workshopRoot.transform, "Anchor_Cam_MainMenu");
            Transform camMode = FindDeep(workshopRoot.transform, "Anchor_Cam_ModeSelect");
            Transform camLobbies = FindDeep(workshopRoot.transform, "Anchor_Cam_Lobbies");
            Transform camChars = FindDeep(workshopRoot.transform, "Anchor_Cam_Characters");
            Transform camOptions = FindDeep(workshopRoot.transform, "Anchor_Cam_Options");

            Transform anchorHeroGira = FindDeep(workshopRoot.transform, "Anchor_MenuHero_Gira");
            Transform anchorHeroBear = FindDeep(workshopRoot.transform, "Anchor_MenuHero_Bear");
            Transform anchorModeGira = FindDeep(workshopRoot.transform, "Anchor_ModeSelect_Gira");
            Transform anchorShowcase = FindDeep(workshopRoot.transform, "Anchor_CharacterShowcase");

            // 5. Cozy URP Workshop Lighting + Persistent Global Volume (Bloom + Bokeh DoF + Vignette)
            SetupWorkshopLighting(workshopRoot.transform, anchorHeroGira, anchorModeGira, anchorShowcase);
            Volume globalVolume = SetupWorkshopPostProcessing();

            // 6. Main Camera + Closer Hero MainMenu Framing + MenuCameraController
            GameObject systemsRoot = new GameObject("MenuWorkshop_Systems");

            // Closer, warmer framing of Hero_Platform_Deck so Gira waving & Bento look BIG & expressive on the right!
            GameObject closeMainCamGo = new GameObject("UnityCam_MainMenu_Close");
            closeMainCamGo.transform.SetParent(systemsRoot.transform, false);
            Vector3 heroMid = anchorHeroGira != null && anchorHeroBear != null
                ? Vector3.Lerp(anchorHeroGira.position, anchorHeroBear.position, 0.38f)
                : new Vector3(-2.25f, 0.34f, 1.75f);
            closeMainCamGo.transform.position = new Vector3(0.45f, 1.98f, 6.05f);
            // From +Z looking -Z, +X is LEFT on screen -> gentle +X aim keeps BOTH Bento & Gira 100% clear of the larger left menu panel!
            closeMainCamGo.transform.LookAt(heroMid + new Vector3(0.88f, 0.68f, 0.0f));
            Transform closeCamMain = closeMainCamGo.transform;

            UnityEngine.Camera mainCam = UnityEngine.Camera.main ?? UnityEngine.Object.FindFirstObjectByType<UnityEngine.Camera>();
            if (mainCam == null)
            {
                GameObject camGo = new GameObject("Main Camera", typeof(UnityEngine.Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                mainCam = camGo.GetComponent<UnityEngine.Camera>();
            }
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = new Color(0.11f, 0.08f, 0.06f, 1f);
            mainCam.nearClipPlane = 0.30f;
            mainCam.farClipPlane = 80f;
            mainCam.fieldOfView = 41f;

            var camData = mainCam.GetComponent<UniversalAdditionalCameraData>() ?? mainCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.volumeLayerMask = -1;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            MenuCameraController camCtrl = mainCam.GetComponent<MenuCameraController>() ?? mainCam.gameObject.AddComponent<MenuCameraController>();
            camCtrl.ConfigureReferences(mainCam, closeCamMain, camMode, camLobbies, camChars, camOptions, globalVolume);

            // Snap camera in Edit Mode to closer MainMenu hero framing
            mainCam.transform.SetPositionAndRotation(closeCamMain.position, closeCamMain.rotation);

            // 7. Decorative 3D Plushies (ZERO Physics / ZERO edits to playable prefabs)
            MenuCharacterShowcase showcase = systemsRoot.AddComponent<MenuCharacterShowcase>();
            CharacterRotator rotator = BuildDecorativeCharacters(
                showcase,
                anchorHeroGira, anchorHeroBear, anchorModeGira, anchorShowcase,
                closeCamMain, camMode, camChars, camOptions);

            // 8. Ensure EventSystem + MenuAudio
            EnsureEventSystem();
            AudioSource menuAudio = EnsureMenuAudio();

            // 9. Build Remodeled Stitched-Cardboard Canvas_MainMenu (all 5 screens)
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FredokaFontPath);
            BuildRemodeledCanvas(sprites, font, camCtrl, showcase, rotator, menuAudio);

            EditorUtility.SetDirty(mainCam.gameObject);
            EditorUtility.SetDirty(systemsRoot);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MainMenuScenePath);
            AssetDatabase.SaveAssets();

            return "MainMenu workshop integrated cleanly: Menu_Workshop_Final.fbx, warm URP lighting + Bloom/DoF Volume, 5 decorative plushies + wrench, MenuCameraController, and 5 stitched-cardboard UI screens saved to MainMenu.unity.";
        }

        // =========================================================================
        // 1. PROCEDURAL 9-SLICE STITCHED CARDBOARD UI THEME SPRITE GENERATOR
        // =========================================================================

        private static ThemeSprites GenerateAndLoadThemeSprites()
        {
            if (!Directory.Exists(ThemeDir))
            {
                Directory.CreateDirectory(ThemeDir);
            }

            WritePngIfChanged($"{ThemeDir}/CardboardPanel_9Slice.png", CreateCardboardPanelTexture(256, 256, isCream: false));
            WritePngIfChanged($"{ThemeDir}/CreamPanel_9Slice.png", CreateCardboardPanelTexture(256, 256, isCream: true));
            WritePngIfChanged($"{ThemeDir}/HangingTag_9Slice.png", CreateHangingTagTexture(256, 128));
            WritePngIfChanged($"{ThemeDir}/CartoonButton_9Slice.png", CreatePlushButtonTexture(256, 128));
            WritePngIfChanged($"{ThemeDir}/SoftRow_9Slice.png", CreateSoftRowTexture(128, 64));
            WritePngIfChanged($"{ThemeDir}/InnerStitchFrame_9Slice.png", CreateInnerStitchFrameTexture(128, 128));
            WritePngIfChanged($"{ThemeDir}/ModeIcon_LAN.png", CreateModeIconLan(128));
            WritePngIfChanged($"{ThemeDir}/ModeIcon_Online.png", CreateModeIconOnline(128));
            WritePngIfChanged($"{ThemeDir}/ModeIcon_Local.png", CreateModeIconLocal(128));
            WritePngIfChanged($"{ThemeDir}/Icon_Gear.png", CreateGearIcon(128));
            WritePngIfChanged($"{ThemeDir}/Icon_Star.png", CreateStarIcon(128));
            WritePngIfChanged($"{ThemeDir}/Icon_Door.png", CreateDoorIcon(64));
            WritePngIfChanged($"{ThemeDir}/Icon_Check.png", CreateCheckIcon(64));
            WritePngIfChanged($"{ThemeDir}/Icon_Audio.png", CreateAudioIcon(64));
            WritePngIfChanged($"{ThemeDir}/Icon_Gamepad.png", CreateMiniGamepadIcon(64));
            WritePngIfChanged($"{ThemeDir}/Icon_Monitor.png", CreateMonitorIcon(64));
            WritePngIfChanged($"{ThemeDir}/Icon_Sparkle.png", CreateSparkleIcon(64));

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            ConfigureSpriteImporter($"{ThemeDir}/Logo_PlushWorld.png", Vector4.zero, maxSize: 2048);
            ConfigureSpriteImporter($"{ThemeDir}/CardboardPanel_9Slice.png", new Vector4(52, 52, 52, 52));
            ConfigureSpriteImporter($"{ThemeDir}/CreamPanel_9Slice.png", new Vector4(48, 48, 48, 48));
            ConfigureSpriteImporter($"{ThemeDir}/HangingTag_9Slice.png", new Vector4(36, 36, 36, 36));
            ConfigureSpriteImporter($"{ThemeDir}/CartoonButton_9Slice.png", new Vector4(36, 36, 36, 36));
            ConfigureSpriteImporter($"{ThemeDir}/SoftRow_9Slice.png", new Vector4(20, 20, 20, 20));
            ConfigureSpriteImporter($"{ThemeDir}/InnerStitchFrame_9Slice.png", new Vector4(24, 24, 24, 24));
            ConfigureSpriteImporter($"{ThemeDir}/ModeIcon_LAN.png", Vector4.zero);
            ConfigureSpriteImporter($"{ThemeDir}/ModeIcon_Online.png", Vector4.zero);
            ConfigureSpriteImporter($"{ThemeDir}/ModeIcon_Local.png", Vector4.zero);
            ConfigureSpriteImporter($"{ThemeDir}/Icon_Gear.png", Vector4.zero);
            ConfigureSpriteImporter($"{ThemeDir}/Icon_Star.png", Vector4.zero);
            ConfigureSpriteImporter($"{ThemeDir}/Icon_Door.png", Vector4.zero);
            ConfigureSpriteImporter($"{ThemeDir}/Icon_Check.png", Vector4.zero);
            ConfigureSpriteImporter($"{ThemeDir}/Icon_Audio.png", Vector4.zero);
            ConfigureSpriteImporter($"{ThemeDir}/Icon_Gamepad.png", Vector4.zero);
            ConfigureSpriteImporter($"{ThemeDir}/Icon_Monitor.png", Vector4.zero);
            ConfigureSpriteImporter($"{ThemeDir}/Icon_Sparkle.png", Vector4.zero);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            return new ThemeSprites
            {
                logoPlushWorld = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/Logo_PlushWorld.png"),
                cardboardPanel = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/CardboardPanel_9Slice.png"),
                creamPanel = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/CreamPanel_9Slice.png"),
                hangingTag = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/HangingTag_9Slice.png"),
                button = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/CartoonButton_9Slice.png"),
                softRow = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/SoftRow_9Slice.png"),
                innerStitchFrame = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/InnerStitchFrame_9Slice.png"),
                iconLan = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/ModeIcon_LAN.png"),
                iconOnline = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/ModeIcon_Online.png"),
                iconLocal = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/ModeIcon_Local.png"),
                iconGear = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/Icon_Gear.png"),
                iconStar = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/Icon_Star.png"),
                iconDoor = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/Icon_Door.png"),
                iconCheck = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/Icon_Check.png"),
                iconAudio = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/Icon_Audio.png"),
                iconGamepad = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/Icon_Gamepad.png"),
                iconMonitor = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/Icon_Monitor.png"),
                iconSparkle = AssetDatabase.LoadAssetAtPath<Sprite>($"{ThemeDir}/Icon_Sparkle.png")
            };
        }

        private static void WritePngIfChanged(string path, Texture2D tex)
        {
            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);
            File.WriteAllBytes(path, png);
        }

        private static void ConfigureSpriteImporter(string assetPath, Vector4 border, int maxSize = 1024)
        {
            TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (ti == null) return;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.spriteBorder = border;
            ti.maxTextureSize = maxSize;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }

        private static float RoundedBoxSdf(Vector2 p, Vector2 halfSize, float radius)
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - (halfSize - new Vector2(radius, radius));
            return Mathf.Sqrt(Mathf.Max(q.x, 0f) * Mathf.Max(q.x, 0f) + Mathf.Max(q.y, 0f) * Mathf.Max(q.y, 0f))
                   + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
        }

        private static Texture2D CreateCardboardPanelTexture(int w, int h, bool isCream)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color baseTop = isCream ? new Color(0.99f, 0.96f, 0.89f, 1f) : new Color(0.81f, 0.63f, 0.45f, 1f);
            Color baseBot = isCream ? new Color(0.95f, 0.90f, 0.80f, 1f) : new Color(0.75f, 0.56f, 0.39f, 1f);
            Color borderCol = isCream ? new Color(0.64f, 0.45f, 0.28f, 1f) : new Color(0.44f, 0.27f, 0.14f, 1f);
            Color stitchCol = isCream ? new Color(0.68f, 0.50f, 0.33f, 0.85f) : new Color(0.96f, 0.89f, 0.76f, 0.88f);
            Color bracketYellow = new Color(0.97f, 0.76f, 0.20f, 1f);
            Color bracketHi = new Color(1.00f, 0.90f, 0.54f, 1f);
            Color bracketEdge = new Color(0.55f, 0.36f, 0.11f, 1f);
            Color rivetCol = new Color(0.32f, 0.22f, 0.12f, 1f);

            Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 halfSize = new Vector2(w * 0.5f - 8f, h * 0.5f - 8f);
            float radius = 26f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - center;
                    float d = RoundedBoxSdf(p, halfSize, radius);

                    Color col = new Color(0f, 0f, 0f, 0f);
                    // Subtle drop shadow underneath
                    float ds = RoundedBoxSdf(p + new Vector2(0f, 4f), halfSize, radius);
                    if (ds < 4f && d > 0f)
                    {
                        float sa = Mathf.Clamp01((4f - ds) / 6f) * 0.28f;
                        col = new Color(0.18f, 0.10f, 0.04f, sa);
                    }

                    if (d <= 1.5f)
                    {
                        float alpha = Mathf.Clamp01(0.75f - d);
                        float ty = y / (float)h;
                        Color fill = Color.Lerp(baseBot, baseTop, ty);

                        // Subtle kraft paper / plush fabric grain
                        float grain = (Mathf.PerlinNoise(x * 0.07f, y * 0.24f) - 0.5f) * (isCream ? 0.025f : 0.055f);
                        fill.r = Mathf.Clamp01(fill.r + grain);
                        fill.g = Mathf.Clamp01(fill.g + grain * 0.9f);
                        fill.b = Mathf.Clamp01(fill.b + grain * 0.7f);

                        // Inner bevel highlight near top and bottom
                        if (d > -10f && d < -5f && p.y > 0f) fill = Color.Lerp(fill, Color.white, 0.14f);
                        if (d > -10f && d < -5f && p.y < 0f) fill = Color.Lerp(fill, borderCol, 0.16f);

                        // Crisp outer border
                        if (d > -5.5f)
                        {
                            float bt = Mathf.Clamp01((d + 5.5f) / 1.5f);
                            fill = Color.Lerp(fill, borderCol, bt);
                        }

                        // Interior dashed stitch line (inset ~17px)
                        float dStitch = RoundedBoxSdf(p, halfSize - new Vector2(16f, 16f), Mathf.Max(8f, radius - 14f));
                        if (Mathf.Abs(dStitch) < 1.8f)
                        {
                            float perim = Mathf.Abs(p.x) > Mathf.Abs(p.y) ? (y + 1000f) : (x + 1000f);
                            if ((perim % 18f) < 10.5f)
                            {
                                fill = Color.Lerp(fill, stitchCol, stitchCol.a);
                            }
                        }

                        // 4 Chunky Yellow Metallic Corner Brackets with dark rivets
                        Vector2 ap = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
                        Vector2 cornerOut = halfSize + new Vector2(2f, 2f);
                        float armLen = isCream ? 32f : 38f;
                        float armThick = isCream ? 13f : 15f;
                        bool inCornerBox = ap.x > cornerOut.x - armLen && ap.y > cornerOut.y - armLen;
                        if (inCornerBox)
                        {
                            bool onLShape = (ap.x > cornerOut.x - armThick) || (ap.y > cornerOut.y - armThick);
                            float dCorner = RoundedBoxSdf(p, cornerOut, radius + 1f);
                            if (onLShape && dCorner <= 1.2f)
                            {
                                bool innerEdge = (ap.x < cornerOut.x - armThick + 2.8f && ap.y < cornerOut.y - armThick + 2.8f)
                                    || (ap.x < cornerOut.x - armLen + 2.8f)
                                    || (ap.y < cornerOut.y - armLen + 2.8f)
                                    || (dCorner > -2.8f);

                                Color bCol = bracketYellow;
                                if (ap.y > cornerOut.y - armThick + 3f && p.y > 0f) bCol = Color.Lerp(bracketYellow, bracketHi, 0.35f);
                                if (innerEdge) bCol = bracketEdge;

                                // Two cute rivets per bracket
                                Vector2 r1 = new Vector2(cornerOut.x - armThick * 0.52f, cornerOut.y - armLen + 8.5f);
                                Vector2 r2 = new Vector2(cornerOut.x - armLen + 8.5f, cornerOut.y - armThick * 0.52f);
                                float distR = Mathf.Min(Vector2.Distance(ap, r1), Vector2.Distance(ap, r2));
                                if (distR < 3.4f)
                                {
                                    bCol = distR < 1.5f ? Color.Lerp(rivetCol, Color.white, 0.35f) : rivetCol;
                                }

                                fill = bCol;
                                alpha = Mathf.Max(alpha, Mathf.Clamp01(0.75f - dCorner));
                            }
                        }

                        fill.a = alpha;
                        col = fill;
                    }

                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return tex;
        }

        private static Texture2D CreateHangingTagTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 halfSize = new Vector2(w * 0.5f - 6f, h * 0.5f - 8f);
            Color fillTop = new Color(1.00f, 0.97f, 0.90f, 1f);
            Color fillBot = new Color(0.95f, 0.89f, 0.77f, 1f);
            Color borderCol = new Color(0.48f, 0.31f, 0.17f, 1f);
            Color stitchCol = new Color(0.72f, 0.53f, 0.34f, 0.85f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - center;
                    float d = RoundedBoxSdf(p, halfSize, 22f);
                    Color col = Color.clear;

                    float ds = RoundedBoxSdf(p + new Vector2(0f, 5f), halfSize, 22f);
                    if (ds < 3f && d > 0f)
                    {
                        col = new Color(0.18f, 0.10f, 0.04f, Mathf.Clamp01((3f - ds) / 5f) * 0.32f);
                    }

                    if (d <= 1.2f)
                    {
                        Color f = Color.Lerp(fillBot, fillTop, y / (float)h);
                        if (d > -4.8f) f = Color.Lerp(f, borderCol, Mathf.Clamp01((d + 4.8f) / 1.4f));
                        float dSt = RoundedBoxSdf(p, halfSize - new Vector2(12f, 11f), 13f);
                        if (Mathf.Abs(dSt) < 1.5f)
                        {
                            float perim = Mathf.Abs(p.x) > Mathf.Abs(p.y) ? y : x;
                            if ((perim % 14f) < 8f) f = Color.Lerp(f, stitchCol, stitchCol.a);
                        }
                        f.a = Mathf.Clamp01(0.75f - d);
                        col = f;
                    }
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreatePlushButtonTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 halfSize = new Vector2(w * 0.5f - 6f, h * 0.5f - 6f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - center;
                    float d = RoundedBoxSdf(p, halfSize, 24f);
                    Color col = Color.clear;

                    if (d <= 1.2f)
                    {
                        float ty = y / (float)h;
                        // Richer 3D tactile cushioned button bevel!
                        float lum = Mathf.Lerp(0.84f, 1.00f, Mathf.SmoothStep(0.18f, 0.85f, ty));
                        if (y < 20) lum *= 0.66f;
                        if (y > h - 24 && d < -5f) lum = Mathf.Min(1f, lum + 0.12f);
                        if (d > -4.4f) lum *= 0.50f;

                        float dSt = RoundedBoxSdf(p - new Vector2(0f, 4f), halfSize - new Vector2(12f, 16f), 14f);
                        if (Mathf.Abs(dSt) < 1.35f)
                        {
                            float perim = Mathf.Abs(p.x) > Mathf.Abs(p.y) ? y : x;
                            if ((perim % 14f) < 7.5f) lum = Mathf.Min(1f, lum + 0.16f);
                        }

                        col = new Color(lum, lum, lum, Mathf.Clamp01(0.75f - d));
                    }
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateSoftRowTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 halfSize = new Vector2(w * 0.5f - 3f, h * 0.5f - 3f);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - center;
                    float d = RoundedBoxSdf(p, halfSize, 14f);
                    Color col = Color.clear;
                    if (d <= 1.2f)
                    {
                        float lum = Mathf.Lerp(0.92f, 1.00f, y / (float)h);
                        if (y < 6) lum *= 0.86f;
                        if (d > -2.5f) lum *= 0.74f;
                        col = new Color(lum, lum, lum, Mathf.Clamp01(0.75f - d));
                    }
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateInnerStitchFrameTexture(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 halfSize = new Vector2(w * 0.5f - 4f, h * 0.5f - 4f);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - center;
                    float d = RoundedBoxSdf(p, halfSize, 16f);
                    Color col = Color.clear;
                    if (d <= 1.0f)
                    {
                        col = new Color(1f, 1f, 1f, 0.16f * Mathf.Clamp01(0.75f - d));
                        float dSt = RoundedBoxSdf(p, halfSize - new Vector2(6f, 6f), 11f);
                        if (Mathf.Abs(dSt) < 1.5f)
                        {
                            float perim = Mathf.Abs(p.x) > Mathf.Abs(p.y) ? y : x;
                            if ((perim % 12f) < 7f) col = new Color(1f, 1f, 1f, 0.60f);
                        }
                    }
                    tex.SetPixel(x, y, col);
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateDoorIcon(int s)
        {
            Texture2D tex = NewClearTex(s);
            DrawRoundedRect(tex, s * 0.42f, s * 0.5f, s * 0.44f, s * 0.68f, 5f, Color.white);
            DrawRoundedRect(tex, s * 0.42f, s * 0.5f, s * 0.28f, s * 0.52f, 3f, Color.clear);
            DrawRoundedRect(tex, s * 0.66f, s * 0.5f, s * 0.30f, s * 0.12f, 3f, Color.white);
            DrawCircle(tex, s * 0.78f, s * 0.5f, s * 0.10f, Color.white);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateCheckIcon(int s)
        {
            Texture2D tex = NewClearTex(s);
            for (int i = 0; i <= 18; i++)
            {
                float t = i / 18f;
                DrawCircle(tex, Mathf.Lerp(s * 0.20f, s * 0.42f, t), Mathf.Lerp(s * 0.48f, s * 0.26f, t), 4.8f, Color.white);
            }
            for (int i = 0; i <= 26; i++)
            {
                float t = i / 26f;
                DrawCircle(tex, Mathf.Lerp(s * 0.42f, s * 0.80f, t), Mathf.Lerp(s * 0.26f, s * 0.72f, t), 4.8f, Color.white);
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateAudioIcon(int s)
        {
            Texture2D tex = NewClearTex(s);
            DrawRoundedRect(tex, s * 0.28f, s * 0.5f, s * 0.22f, s * 0.28f, 4f, Color.white);
            DrawCircle(tex, s * 0.44f, s * 0.5f, s * 0.18f, Color.white);
            DrawArc(tex, s * 0.52f, s * 0.5f, s * 0.18f, 4.5f, 315f, 360f, Color.white);
            DrawArc(tex, s * 0.52f, s * 0.5f, s * 0.18f, 4.5f, 0f, 45f, Color.white);
            DrawArc(tex, s * 0.52f, s * 0.5f, s * 0.30f, 4.5f, 320f, 360f, Color.white);
            DrawArc(tex, s * 0.52f, s * 0.5f, s * 0.30f, 4.5f, 0f, 40f, Color.white);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateMiniGamepadIcon(int s)
        {
            Texture2D tex = NewClearTex(s);
            DrawCircle(tex, s * 0.30f, s * 0.44f, s * 0.18f, Color.white);
            DrawCircle(tex, s * 0.70f, s * 0.44f, s * 0.18f, Color.white);
            DrawRoundedRect(tex, s * 0.50f, s * 0.52f, s * 0.44f, s * 0.26f, 8f, Color.white);
            DrawCircle(tex, s * 0.30f, s * 0.50f, 4f, Color.clear);
            DrawCircle(tex, s * 0.66f, s * 0.54f, 3.5f, Color.clear);
            DrawCircle(tex, s * 0.74f, s * 0.46f, 3.5f, Color.clear);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateMonitorIcon(int s)
        {
            Texture2D tex = NewClearTex(s);
            DrawRoundedRect(tex, s * 0.5f, s * 0.58f, s * 0.72f, s * 0.50f, 7f, Color.white);
            DrawRoundedRect(tex, s * 0.5f, s * 0.58f, s * 0.56f, s * 0.34f, 3f, Color.clear);
            DrawRoundedRect(tex, s * 0.5f, s * 0.28f, s * 0.16f, s * 0.16f, 2f, Color.white);
            DrawRoundedRect(tex, s * 0.5f, s * 0.20f, s * 0.40f, s * 0.08f, 3f, Color.white);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateSparkleIcon(int s)
        {
            Texture2D tex = NewClearTex(s);
            DrawRoundedRect(tex, s * 0.5f, s * 0.5f, s * 0.16f, s * 0.72f, 5f, Color.white);
            DrawRoundedRect(tex, s * 0.5f, s * 0.5f, s * 0.72f, s * 0.16f, 5f, Color.white);
            DrawCircle(tex, s * 0.5f, s * 0.5f, s * 0.18f, Color.white);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateModeIconLan(int s)
        {
            Texture2D tex = NewClearTex(s);
            Color cream = new Color(0.99f, 0.96f, 0.89f, 1f);
            Color navy = new Color(0.15f, 0.34f, 0.54f, 1f);
            Color cyan = new Color(0.45f, 0.86f, 1.00f, 1f);
            Color yellow = new Color(1.00f, 0.84f, 0.25f, 1f);

            // Cute chunky monitor + Wi-Fi arcs
            DrawRoundedRect(tex, s * 0.5f, s * 0.34f, s * 0.62f, s * 0.34f, 12f, navy);
            DrawRoundedRect(tex, s * 0.5f, s * 0.34f, s * 0.52f, s * 0.24f, 8f, cyan);
            // Status LEDs
            DrawCircle(tex, s * 0.34f, s * 0.34f, 5.5f, yellow);
            DrawCircle(tex, s * 0.46f, s * 0.34f, 5.5f, new Color(0.35f, 0.92f, 0.45f, 1f));
            DrawCircle(tex, s * 0.58f, s * 0.34f, 5.5f, cream);
            // Two little antennas + signal arcs
            DrawRoundedRect(tex, s * 0.32f, s * 0.58f, 8f, 24f, 4f, navy);
            DrawRoundedRect(tex, s * 0.68f, s * 0.58f, 8f, 24f, 4f, navy);
            DrawCircle(tex, s * 0.32f, s * 0.68f, 6f, yellow);
            DrawCircle(tex, s * 0.68f, s * 0.68f, 6f, yellow);
            DrawArc(tex, s * 0.5f, s * 0.52f, 22f, 6f, 40f, 140f, cream);
            DrawArc(tex, s * 0.5f, s * 0.52f, 36f, 6f, 44f, 136f, yellow);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateModeIconOnline(int s)
        {
            Texture2D tex = NewClearTex(s);
            Color ocean = new Color(0.22f, 0.64f, 0.94f, 1f);
            Color land = new Color(0.46f, 0.84f, 0.40f, 1f);
            Color rim = new Color(0.14f, 0.32f, 0.52f, 1f);
            Color star = new Color(1.00f, 0.92f, 0.36f, 1f);

            float c = s * 0.5f;
            DrawCircle(tex, c, c, s * 0.39f, rim);
            DrawCircle(tex, c, c, s * 0.35f, ocean);
            // Cute cartoon continents
            DrawCircle(tex, c - 14f, c + 12f, 16f, land);
            DrawCircle(tex, c - 4f, c + 2f, 12f, land);
            DrawCircle(tex, c + 18f, c - 10f, 15f, land);
            DrawCircle(tex, c + 10f, c - 20f, 10f, land);
            // Gloss highlight
            DrawCircle(tex, c - 18f, c + 20f, 7f, new Color(1f, 1f, 1f, 0.45f));
            // Orbital dots
            DrawCircle(tex, c + 38f, c + 28f, 7f, star);
            DrawCircle(tex, c - 40f, c - 24f, 5.5f, Color.white);
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateModeIconLocal(int s)
        {
            Texture2D tex = NewClearTex(s);
            Color body = new Color(0.99f, 0.95f, 0.87f, 1f);
            Color outline = new Color(0.42f, 0.24f, 0.12f, 1f);
            Color dpad = new Color(0.32f, 0.24f, 0.20f, 1f);

            float c = s * 0.5f;
            // Chunky cartoon gamepad silhouette
            DrawCircle(tex, c - 28f, c - 4f, 26f, outline);
            DrawCircle(tex, c + 28f, c - 4f, 26f, outline);
            DrawRoundedRect(tex, c, c + 4f, 64f, 40f, 16f, outline);

            DrawCircle(tex, c - 28f, c - 4f, 21f, body);
            DrawCircle(tex, c + 28f, c - 4f, 21f, body);
            DrawRoundedRect(tex, c, c + 4f, 56f, 32f, 13f, body);

            // D-pad on left
            DrawRoundedRect(tex, c - 25f, c + 2f, 22f, 8f, 3f, dpad);
            DrawRoundedRect(tex, c - 25f, c + 2f, 8f, 22f, 3f, dpad);
            // 4 colorful buttons on right
            DrawCircle(tex, c + 25f, c + 12f, 5.5f, new Color(0.95f, 0.78f, 0.20f, 1f));
            DrawCircle(tex, c + 25f, c - 8f, 5.5f, new Color(0.30f, 0.78f, 0.36f, 1f));
            DrawCircle(tex, c + 15f, c + 2f, 5.5f, new Color(0.28f, 0.58f, 0.92f, 1f));
            DrawCircle(tex, c + 35f, c + 2f, 5.5f, new Color(0.92f, 0.34f, 0.32f, 1f));
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateGearIcon(int s)
        {
            Texture2D tex = NewClearTex(s);
            Color edge = new Color(0.45f, 0.28f, 0.12f, 1f);
            Color gold = new Color(0.97f, 0.76f, 0.22f, 1f);
            float c = s * 0.5f;
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI * 0.25f;
                Vector2 p = new Vector2(c + Mathf.Cos(ang) * 36f, c + Mathf.Sin(ang) * 36f);
                DrawCircle(tex, p.x, p.y, 13f, edge);
            }
            DrawCircle(tex, c, c, 36f, edge);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI * 0.25f;
                Vector2 p = new Vector2(c + Mathf.Cos(ang) * 36f, c + Mathf.Sin(ang) * 36f);
                DrawCircle(tex, p.x, p.y, 9.5f, gold);
            }
            DrawCircle(tex, c, c, 31f, gold);
            DrawCircle(tex, c, c, 15f, edge);
            DrawCircle(tex, c, c, 11f, new Color(0f, 0f, 0f, 0f));
            tex.Apply();
            return tex;
        }

        private static Texture2D CreateStarIcon(int s)
        {
            Texture2D tex = NewClearTex(s);
            Color gold = new Color(1.00f, 0.82f, 0.22f, 1f);
            Color rim = new Color(0.58f, 0.36f, 0.10f, 1f);
            float c = s * 0.5f;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    Vector2 p = new Vector2(x - c, y - c);
                    float r = p.magnitude;
                    float ang = Mathf.Atan2(p.y, p.x) + Mathf.PI * 0.5f;
                    float wave = Mathf.Cos(ang * 5f);
                    float rad = Mathf.Lerp(24f, 50f, (wave + 1f) * 0.5f);
                    if (r <= rad + 3f)
                    {
                        Color col = r > rad - 3.5f ? rim : gold;
                        col.a = Mathf.Clamp01((rad + 3f - r) * 0.8f);
                        tex.SetPixel(x, y, col);
                    }
                }
            }
            tex.Apply();
            return tex;
        }

        private static Texture2D NewClearTex(int s)
        {
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            Color[] clear = new Color[s * s];
            tex.SetPixels(clear);
            return tex;
        }

        private static void DrawCircle(Texture2D tex, float cx, float cy, float r, Color col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 2));
            int x1 = Mathf.Min(tex.width - 1, Mathf.CeilToInt(cx + r + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 2));
            int y1 = Mathf.Min(tex.height - 1, Mathf.CeilToInt(cy + r + 2));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r;
                    if (d <= 1.2f)
                    {
                        float a = Mathf.Clamp01(0.75f - d);
                        if (col.a <= 0.001f)
                        {
                            Color cur = tex.GetPixel(x, y);
                            cur.a *= (1f - a);
                            tex.SetPixel(x, y, cur);
                        }
                        else
                        {
                            Color dst = tex.GetPixel(x, y);
                            float srcA = col.a * a;
                            tex.SetPixel(x, y, Color.Lerp(dst, new Color(col.r, col.g, col.b, 1f), srcA));
                        }
                    }
                }
            }
        }

        private static void DrawRoundedRect(Texture2D tex, float cx, float cy, float w, float h, float r, Color col)
        {
            Vector2 half = new Vector2(w * 0.5f, h * 0.5f);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - half.x - 2));
            int x1 = Mathf.Min(tex.width - 1, Mathf.CeilToInt(cx + half.x + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - half.y - 2));
            int y1 = Mathf.Min(tex.height - 1, Mathf.CeilToInt(cy + half.y + 2));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = RoundedBoxSdf(new Vector2(x - cx, y - cy), half, r);
                    if (d <= 1.2f)
                    {
                        float a = Mathf.Clamp01(0.75f - d) * col.a;
                        Color dst = tex.GetPixel(x, y);
                        tex.SetPixel(x, y, Color.Lerp(dst, new Color(col.r, col.g, col.b, 1f), a));
                    }
                }
            }
        }

        private static void DrawArc(Texture2D tex, float cx, float cy, float radius, float thickness, float startDeg, float endDeg, Color col)
        {
            for (int y = 0; y < tex.height; y++)
            {
                for (int x = 0; x < tex.width; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (Mathf.Abs(dist - radius) > thickness * 0.5f + 1.5f) continue;
                    float deg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (deg < 0f) deg += 360f;
                    if (deg >= startDeg && deg <= endDeg)
                    {
                        float d = Mathf.Abs(dist - radius) - thickness * 0.5f;
                        float a = Mathf.Clamp01(0.75f - d) * col.a;
                        Color dst = tex.GetPixel(x, y);
                        tex.SetPixel(x, y, Color.Lerp(dst, new Color(col.r, col.g, col.b, 1f), a));
                    }
                }
            }
        }

        // =========================================================================
        // 2. FBX IMPORT, URP MATERIALS, COZY LIGHTING & PERSISTENT GLOBAL VOLUME
        // =========================================================================

        private static void ConfigureModelImporter(string assetPath)
        {
            ModelImporter mi = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (mi == null) return;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.addCollider = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.SaveAndReimport();
        }

        private static void UpgradeSceneMaterialsToURP(GameObject root)
        {
            if (!Directory.Exists(MaterialsDir))
            {
                Directory.CreateDirectory(MaterialsDir);
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            Dictionary<string, Material> cache = new Dictionary<string, Material>();
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in renderers)
            {
                Material[] mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material src = mats[i];
                    if (src == null) continue;
                    string safeName = src.name.Replace(" (Instance)", "").Trim();
                    if (!cache.TryGetValue(safeName, out Material urpMat))
                    {
                        string matPath = $"{MaterialsDir}/{safeName}.mat";
                        urpMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (urpMat == null)
                        {
                            urpMat = new Material(urpLit) { name = safeName };
                            AssetDatabase.CreateAsset(urpMat, matPath);
                        }
                        else if (urpMat.shader != urpLit)
                        {
                            urpMat.shader = urpLit;
                        }

                        Color baseCol = src.HasProperty("_BaseColor")
                            ? src.GetColor("_BaseColor")
                            : (src.HasProperty("_Color") ? src.color : Color.white);
                        urpMat.SetColor("_BaseColor", baseCol);

                        float metallic = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f;
                        float smoothness = src.HasProperty("_Smoothness")
                            ? src.GetFloat("_Smoothness")
                            : (src.HasProperty("_Glossiness") ? src.GetFloat("_Glossiness") : 0.38f);
                        urpMat.SetFloat("_Metallic", metallic);
                        urpMat.SetFloat("_Smoothness", Mathf.Clamp(smoothness, 0.18f, 0.58f));

                        if (safeName.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            urpMat.EnableKeyword("_EMISSION");
                            urpMat.SetColor("_EmissionColor", new Color(1.0f, 0.85f, 0.52f) * 2.4f);
                        }
                        else if (safeName.IndexOf("Glass", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            urpMat.SetFloat("_Surface", 1f);
                            urpMat.SetFloat("_Blend", 0f);
                            urpMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                            urpMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                            urpMat.SetInt("_ZWrite", 0);
                            urpMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                            urpMat.SetOverrideTag("RenderType", "Transparent");
                            urpMat.SetColor("_BaseColor", new Color(0.84f, 0.94f, 1.0f, 0.14f));
                            urpMat.SetFloat("_Smoothness", 0.78f);
                            urpMat.renderQueue = (int)RenderQueue.Transparent;
                        }

                        EditorUtility.SetDirty(urpMat);
                        cache[safeName] = urpMat;
                    }
                    mats[i] = urpMat;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        private static void SetupWorkshopLighting(Transform workshopRoot, Transform anchorHeroGira, Transform anchorModeGira, Transform anchorShowcase)
        {
            GameObject lightRoot = new GameObject("MenuWorkshop_Lighting");

            // Warmer, moodier workshop ambient so background shelves never wash out or compete with foreground UI/plushies!
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.38f, 0.33f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.35f, 0.28f, 0.22f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.13f, 0.10f, 1f);

            // Soft warm directional key (reduced so hero spotlights carve dramatic cozy depth!)
            GameObject dirGo = new GameObject("Workshop_DirectionalKey", typeof(Light));
            dirGo.transform.SetParent(lightRoot.transform, false);
            dirGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            Light dir = dirGo.GetComponent<Light>();
            dir.type = LightType.Directional;
            dir.color = new Color(1.00f, 0.89f, 0.74f, 1f);
            dir.intensity = 0.55f;
            dir.shadows = LightShadows.Soft;
            dir.shadowStrength = 0.55f;

            // Gentle warm amber Point pools under hanging WorkshopLamp_* fixtures
            int lampCount = 0;
            foreach (Transform t in workshopRoot.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("WorkshopLamp_", StringComparison.OrdinalIgnoreCase)) continue;
                lampCount++;
                GameObject pGo = new GameObject($"LampLight_{lampCount:00}", typeof(Light));
                pGo.transform.SetParent(lightRoot.transform, false);
                pGo.transform.position = t.position + new Vector3(0f, -0.55f, 0f);
                Light pt = pGo.GetComponent<Light>();
                pt.type = LightType.Point;
                pt.color = new Color(1.00f, 0.80f, 0.52f, 1f);
                pt.range = 11.5f;
                pt.intensity = 5.5f;
                pt.shadows = LightShadows.None;
            }

            // Strong warm Hero Spotlight onto Hero_Platform_Deck (Gira & Bento!)
            Vector3 heroCenter = anchorHeroGira != null ? anchorHeroGira.position + new Vector3(0.55f, 0.75f, -0.45f) : new Vector3(-2.15f, 1.05f, 1.65f);
            GameObject heroSpot = new GameObject("HeroDeck_HeroSpotlight", typeof(Light));
            heroSpot.transform.SetParent(lightRoot.transform, false);
            heroSpot.transform.position = heroCenter + new Vector3(1.25f, 3.65f, 2.35f);
            heroSpot.transform.LookAt(heroCenter);
            Light hs = heroSpot.GetComponent<Light>();
            hs.type = LightType.Spot;
            hs.color = new Color(1.00f, 0.91f, 0.74f, 1f);
            hs.intensity = 46f;
            hs.range = 12f;
            hs.spotAngle = 48f;
            hs.innerSpotAngle = 24f;
            hs.shadows = LightShadows.Soft;
            hs.shadowStrength = 0.52f;

            // Warm Hero Spotlight onto ModeSelect Workbench (Gira & Bento)
            Vector3 modePos = anchorModeGira != null ? anchorModeGira.position + new Vector3(0f, 0.72f, 0f) : new Vector3(3.65f, 1.58f, 0.05f);
            GameObject modeSpot = new GameObject("Workbench_HeroSpotlight", typeof(Light));
            modeSpot.transform.SetParent(lightRoot.transform, false);
            modeSpot.transform.position = modePos + new Vector3(1.0f, 3.4f, 1.8f);
            modeSpot.transform.LookAt(modePos);
            Light ms = modeSpot.GetComponent<Light>();
            ms.type = LightType.Spot;
            ms.color = new Color(1.00f, 0.90f, 0.74f, 1f);
            ms.intensity = 38f;
            ms.range = 11f;
            ms.spotAngle = 48f;
            ms.innerSpotAngle = 22f;
            ms.shadows = LightShadows.None;

            // Strong warm Golden Spotlight onto Crate_Pedestal_Hazard (Peluches & Options!)
            Vector3 pedestalTop = anchorShowcase != null ? anchorShowcase.position : new Vector3(-7.60f, 1.06f, -1.80f);
            GameObject spotGo = new GameObject("Pedestal_HeroSpotlight", typeof(Light));
            spotGo.transform.SetParent(lightRoot.transform, false);
            spotGo.transform.position = pedestalTop + new Vector3(1.1f, 3.85f, 1.85f);
            spotGo.transform.LookAt(pedestalTop + new Vector3(0f, 0.72f, 0f));
            Light spot = spotGo.GetComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = new Color(1.00f, 0.91f, 0.74f, 1f);
            spot.intensity = 48f;
            spot.range = 11.5f;
            spot.spotAngle = 44f;
            spot.innerSpotAngle = 22f;
            spot.shadows = LightShadows.Soft;
            spot.shadowStrength = 0.52f;
        }

        private static Volume SetupWorkshopPostProcessing()
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath) != null)
            {
                AssetDatabase.DeleteAsset(VolumeProfilePath);
            }

            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "MenuWorkshop_VolumeProfile";
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            // Warm subtle Bloom for pendant lamps
            Bloom bloom = ScriptableObject.CreateInstance<Bloom>();
            bloom.name = "Bloom";
            bloom.active = true;
            bloom.threshold.Override(0.90f);
            bloom.intensity.Override(0.48f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1.00f, 0.90f, 0.72f, 1f));
            AssetDatabase.AddObjectToAsset(bloom, profile);
            profile.components.Add(bloom);

            // Neutral Tonemapping
            Tonemapping tone = ScriptableObject.CreateInstance<Tonemapping>();
            tone.name = "Tonemapping";
            tone.active = true;
            tone.mode.Override(TonemappingMode.Neutral);
            AssetDatabase.AddObjectToAsset(tone, profile);
            profile.components.Add(tone);

            // Cozy Warm Color Grading (gentle contrast, warmer tones, not oversaturated)
            ColorAdjustments ca = ScriptableObject.CreateInstance<ColorAdjustments>();
            ca.name = "ColorAdjustments";
            ca.active = true;
            ca.postExposure.Override(0.05f);
            ca.contrast.Override(8f);
            ca.saturation.Override(4f);
            AssetDatabase.AddObjectToAsset(ca, profile);
            profile.components.Add(ca);

            // Cinematic URP Bokeh Depth of Field (sharp foreground plushies, softly blurred workshop background!)
            DepthOfField dof = ScriptableObject.CreateInstance<DepthOfField>();
            dof.name = "DepthOfField";
            dof.active = true;
            dof.mode.Override(DepthOfFieldMode.Bokeh);
            dof.focusDistance.Override(4.65f);
            dof.focalLength.Override(54f);
            dof.aperture.Override(4.0f);
            dof.bladeCount.Override(6);
            AssetDatabase.AddObjectToAsset(dof, profile);
            profile.components.Add(dof);

            // Subtle cozy dark-warm Vignette framing the workshop edges
            Vignette vig = ScriptableObject.CreateInstance<Vignette>();
            vig.name = "Vignette";
            vig.active = true;
            vig.color.Override(new Color(0.14f, 0.08f, 0.04f, 1f));
            vig.intensity.Override(0.24f);
            vig.smoothness.Override(0.45f);
            AssetDatabase.AddObjectToAsset(vig, profile);
            profile.components.Add(vig);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            GameObject volGo = new GameObject("Global Volume (Workshop)", typeof(Volume));
            Volume vol = volGo.GetComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 10f;
            vol.weight = 1f;
            vol.sharedProfile = profile;
            return vol;
        }

        // =========================================================================
        // 3. ZERO-PHYSICS DECORATIVE 3D CHARACTERS (NEVER TOUCH PLAYABLE PREFABS!)
        // =========================================================================

        private static CharacterRotator BuildDecorativeCharacters(
            MenuCharacterShowcase showcase,
            Transform anchorHeroGira,
            Transform anchorHeroBear,
            Transform anchorModeGira,
            Transform anchorShowcase,
            Transform camMain,
            Transform camMode,
            Transform camChars,
            Transform camOptions)
        {
            GameObject charsRoot = new GameObject("MenuWorkshop_Characters");

            Vector3 camMainPos = camMain != null ? camMain.position : new Vector3(1.45f, 2.55f, 7.85f);
            Vector3 camModePos = camMode != null ? camMode.position : new Vector3(5.85f, 2.30f, 5.85f);
            Vector3 camCharsPos = camChars != null ? camChars.position : new Vector3(-4.85f, 2.40f, 3.95f);

            // 1. Hero Gira waving on Hero_Platform_Deck
            Vector3 heroGiraPos = anchorHeroGira != null ? anchorHeroGira.position : new Vector3(-2.75f, 0.34f, 2.15f);
            GameObject heroGira = SpawnCleanDecorCharacter(0, "Decor_Hero_Gira", charsRoot.transform, heroGiraPos, camMainPos, waveRightArm: true, out Transform heroGiraWaveArm);

            // 2. Hero Bento standing next to Gira
            Vector3 heroBearPos = anchorHeroBear != null ? anchorHeroBear.position : new Vector3(-1.45f, 0.34f, 1.15f);
            GameObject heroBear = SpawnCleanDecorCharacter(1, "Decor_Hero_Bento", charsRoot.transform, heroBearPos, camMainPos, waveRightArm: false, out _);

            // 3. Mode Select Gira & Bento on Workbench_Pallet_Table (shifted toward right side of ModeSelect view!)
            Vector3 baseModePos = anchorModeGira != null ? anchorModeGira.position : new Vector3(3.65f, 0.86f, 0.05f);
            Vector3 modeCamRight = Vector3.Cross(Vector3.up, (baseModePos - camModePos).normalized);
            modeCamRight.y = 0f;
            if (modeCamRight.sqrMagnitude > 0.001f) modeCamRight.Normalize();

            Vector3 modeGiraPos = baseModePos + modeCamRight * 0.55f + new Vector3(0f, 0f, 0.15f);
            GameObject modeGira = SpawnCleanDecorCharacter(0, "Decor_ModeSelect_Gira", charsRoot.transform, modeGiraPos, camModePos, waveRightArm: true, out _);

            Vector3 modeBearPos = baseModePos + modeCamRight * 1.18f + new Vector3(0f, 0f, -0.10f);
            GameObject modeBear = SpawnCleanDecorCharacter(1, "Decor_ModeSelect_Bento", charsRoot.transform, modeBearPos, camModePos, waveRightArm: false, out _);

            // 4. Pedestal Showcase Turntable on Crate_Pedestal_Hazard (all 5 characters + Options Wrench Gira)
            Vector3 pedPos = anchorShowcase != null ? anchorShowcase.position : new Vector3(-7.60f, 1.06f, -1.80f);
            GameObject turntableGo = new GameObject("Showcase_Turntable");
            turntableGo.transform.SetParent(charsRoot.transform, false);
            turntableGo.transform.position = pedPos;
            Vector3 toCharsCam = camCharsPos - pedPos;
            toCharsCam.y = 0f;
            float pedestalYaw = toCharsCam.sqrMagnitude > 0.01f
                ? Quaternion.LookRotation(toCharsCam.normalized, Vector3.up).eulerAngles.y
                : 35f;
            turntableGo.transform.rotation = Quaternion.Euler(0f, pedestalYaw, 0f);
            CharacterRotator rotator = turntableGo.AddComponent<CharacterRotator>();

            GameObject[] showcaseChars = new GameObject[5];
            for (int i = 0; i < 5; i++)
            {
                showcaseChars[i] = SpawnCleanDecorCharacter(i, $"Showcase_{CharacterCardTitles[i]}", turntableGo.transform, pedPos, camCharsPos, waveRightArm: false, out _);
                showcaseChars[i].transform.localRotation = Quaternion.identity;
                showcaseChars[i].SetActive(i == 0);
            }

            // 5. Options Gira holding Prop_Wrench_Cartoon on the same pedestal
            GameObject optGira = SpawnCleanDecorCharacter(0, "Showcase_Options_WrenchGira", turntableGo.transform, pedPos, camOptions != null ? camOptions.position : camCharsPos, waveRightArm: false, out _);
            optGira.transform.localRotation = Quaternion.identity;
            Transform optWrenchArm = AttachWrenchToGira(optGira.transform);
            optGira.SetActive(false);

            // Default visibility in Edit Mode matches MainMenu (ZERO duplicate giraffes visible!)
            modeGira.SetActive(false);
            modeBear.SetActive(false);
            turntableGo.SetActive(false);

            showcase.ConfigureReferences(
                heroGira.transform,
                heroGiraWaveArm,
                heroBear.transform,
                modeGira.transform,
                turntableGo.transform,
                showcaseChars,
                optGira,
                optWrenchArm,
                modeBear.transform);

            return rotator;
        }

        private static GameObject SpawnCleanDecorCharacter(
            int charIndex,
            string instanceName,
            Transform parent,
            Vector3 floorAnchorPos,
            Vector3 lookAtCamPos,
            bool waveRightArm,
            out Transform waveArmBone)
        {
            waveArmBone = null;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayablePrefabPaths[charIndex]);
            if (prefab == null)
            {
                throw new FileNotFoundException("Missing character prefab: " + PlayablePrefabPaths[charIndex]);
            }

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = instanceName;
            inst.transform.SetParent(parent, false);
            inst.transform.position = floorAnchorPos;
            inst.transform.localScale = Vector3.one;

            // Face cleanly toward camera upright (NEVER copy Blender empty X=270!)
            Vector3 toCam = lookAtCamPos - floorAnchorPos;
            toCam.y = 0f;
            if (toCam.sqrMagnitude > 0.001f)
            {
                inst.transform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
            }

            // Strip ALL gameplay, physics, joint, network & animator components IN STRICT DEPENDENCY ORDER
            // Destroy MonoBehaviours in reverse order over multiple passes so [RequireComponent] leaves go first (ZERO console errors!)
            for (int pass = 0; pass < 6; pass++)
            {
                MonoBehaviour[] mbs = inst.GetComponentsInChildren<MonoBehaviour>(true);
                if (mbs.Length == 0) break;
                for (int i = mbs.Length - 1; i >= 0; i--)
                {
                    if (mbs[i] != null) UnityEngine.Object.DestroyImmediate(mbs[i]);
                }
            }
            foreach (Animator anim in inst.GetComponentsInChildren<Animator>(true))
            {
                if (anim != null) UnityEngine.Object.DestroyImmediate(anim);
            }
            foreach (AudioSource aud in inst.GetComponentsInChildren<AudioSource>(true))
            {
                if (aud != null) UnityEngine.Object.DestroyImmediate(aud);
            }
            foreach (Joint j in inst.GetComponentsInChildren<Joint>(true))
            {
                if (j != null) UnityEngine.Object.DestroyImmediate(j);
            }
            foreach (Rigidbody rb in inst.GetComponentsInChildren<Rigidbody>(true))
            {
                if (rb != null) UnityEngine.Object.DestroyImmediate(rb);
            }
            foreach (Collider col in inst.GetComponentsInChildren<Collider>(true))
            {
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
            foreach (SkinnedMeshRenderer smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
            }

            // Pose UpperArm.L and UpperArm.R cleanly
            Transform armL = FindBone(inst.transform, "UpperArm.L", "Arm_L");
            Transform lowerL = FindBone(inst.transform, "LowerArm.L", "Forearm_L");
            Transform armR = FindBone(inst.transform, "UpperArm.R", "Arm_R");
            Transform lowerR = FindBone(inst.transform, "LowerArm.R", "Forearm_R");

            if (armL != null && lowerL != null)
            {
                PoseArmVertical(armL, lowerL, inst.transform.forward, raiseUp: false, angleDeg: 52f);
            }
            if (armR != null && lowerR != null)
            {
                PoseArmVertical(armR, lowerR, inst.transform.forward, raiseUp: waveRightArm, angleDeg: waveRightArm ? 46f : 52f);
                if (waveRightArm) waveArmBone = armR;
            }

            // Snap feet precisely to floorAnchorPos.y using baked SkinnedMeshRenderer bounds
            float minY = ComputeRendererMinY(inst);
            if (!float.IsInfinity(minY))
            {
                float dy = floorAnchorPos.y - minY;
                inst.transform.position += new Vector3(0f, dy, 0f);
            }

            return inst;
        }

        private static void PoseArmVertical(Transform upperArm, Transform lowerArm, Vector3 charForward, bool raiseUp, float angleDeg)
        {
            float yBefore = lowerArm.position.y;
            Quaternion startRot = upperArm.rotation;

            upperArm.Rotate(charForward, angleDeg, Space.World);
            bool movedUp = lowerArm.position.y > yBefore;
            if (movedUp != raiseUp)
            {
                upperArm.rotation = startRot;
                upperArm.Rotate(charForward, -angleDeg, Space.World);
            }
        }

        private static Transform AttachWrenchToGira(Transform giraRoot)
        {
            Transform armR = FindBone(giraRoot, "UpperArm.R", "Arm_R");
            Transform lowerR = FindBone(giraRoot, "LowerArm.R", "Forearm_R");
            Transform handR = FindBone(giraRoot, "Hand.R", "Hand_R");
            if (armR != null && lowerR != null)
            {
                // Raise right arm outward & slightly forward so Gira holds the wrench cleanly in front!
                PoseArmVertical(armR, lowerR, giraRoot.forward, raiseUp: true, angleDeg: 22f);
                armR.Rotate(Vector3.up, -28f, Space.World);
            }

            GameObject wrenchAsset = AssetDatabase.LoadAssetAtPath<GameObject>(WrenchFbxPath);
            if (wrenchAsset != null && (handR != null || lowerR != null || armR != null))
            {
                Transform handParent = handR != null ? handR : (lowerR != null ? lowerR : armR);
                GameObject wrench = (GameObject)PrefabUtility.InstantiatePrefab(wrenchAsset);
                PrefabUtility.UnpackPrefabInstance(wrench, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                wrench.name = "Prop_Wrench_Held";
                wrench.transform.SetParent(handParent, false);
                // Nest handle snugly INSIDE Gira's paw (zero floating gap!)
                wrench.transform.localPosition = handR != null
                    ? new Vector3(0f, 0.02f, 0.01f)
                    : new Vector3(0.01f, 0.095f, 0.015f);
                wrench.transform.localRotation = Quaternion.Euler(8f, 18f, -64f);
                wrench.transform.localScale = Vector3.one * 0.86f;
                UpgradeSceneMaterialsToURP(wrench);
                foreach (Collider c in wrench.GetComponentsInChildren<Collider>(true))
                {
                    UnityEngine.Object.DestroyImmediate(c);
                }
            }

            return armR;
        }

        private static float ComputeRendererMinY(GameObject root)
        {
            float minY = float.PositiveInfinity;
            foreach (SkinnedMeshRenderer smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh baked = new Mesh();
                smr.BakeMesh(baked);
                foreach (Vector3 v in baked.vertices)
                {
                    Vector3 wp = smr.transform.TransformPoint(v);
                    if (wp.y < minY) minY = wp.y;
                }
                UnityEngine.Object.DestroyImmediate(baked);
            }
            return minY;
        }

        private static Transform FindBone(Transform root, params string[] names)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                foreach (string n in names)
                {
                    if (string.Equals(t.name, n, StringComparison.OrdinalIgnoreCase)) return t;
                }
            }
            return null;
        }

        // =========================================================================
        // 4. REMODELED STITCHED-CARDBOARD CANVAS (ALL 5 SCREENS)
        // =========================================================================

        private static void BuildRemodeledCanvas(
            ThemeSprites sp,
            TMP_FontAsset font,
            MenuCameraController camCtrl,
            MenuCharacterShowcase showcase,
            CharacterRotator rotator,
            AudioSource audioSource)
        {
            GameObject canvasGo = new GameObject("Canvas_MainMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            MainMenuController menuCtrl = canvasGo.AddComponent<MainMenuController>();
            LobbyListController lobbyCtrl = canvasGo.AddComponent<LobbyListController>();
            SettingsManager settingsMgr = canvasGo.AddComponent<SettingsManager>();

            // Discrete Top-Right Player Status Pill (always visible in MainMenu)
            TMP_Text topRightPlayerLabel = BuildTopRightBadge(canvasGo.transform, sp, font);

            // Screen 1: Main Menu (left-aligned, leaving Gira & Bento clear on the right)
            GameObject mainPanel = BuildMainMenuScreen(canvasGo.transform, sp, font, menuCtrl, audioSource, out GameObject firstMainBtn);

            // Screen 2: Select Mode (centered cardboard panel, 3 large stitched cards)
            GameObject modePanel = BuildModeSelectScreen(canvasGo.transform, sp, font, menuCtrl, audioSource, out GameObject firstModeBtn);

            // Screen 3: Lobbies / Rooms browser
            GameObject lobbiesPanel = BuildLobbiesScreen(canvasGo.transform, sp, font, menuCtrl, lobbyCtrl, audioSource, out GameObject firstLobbiesBtn);

            // Screen 4: Peluches (left panel + right 3D turntable showcase)
            GameObject peluchesPanel = BuildPeluchesScreen(canvasGo.transform, sp, font, menuCtrl, audioSource, out TMP_Text selectedCharLbl, out Image[] charCardBgs, out GameObject firstPeluchesBtn);

            // Screen 5: Options (left panel + right Gira holding wrench)
            GameObject optionsPanel = BuildOptionsScreen(canvasGo.transform, sp, font, menuCtrl, settingsMgr, audioSource, out GameObject firstOptionsBtn);

            menuCtrl.ConfigureWorkshopReferences(
                mainPanel,
                modePanel,
                lobbiesPanel,
                peluchesPanel,
                optionsPanel,
                camCtrl,
                showcase,
                rotator,
                selectedCharLbl,
                topRightPlayerLabel,
                charCardBgs,
                firstMainBtn,
                firstModeBtn,
                firstLobbiesBtn,
                firstPeluchesBtn,
                firstOptionsBtn);

            // Default active state in Edit Mode: MainMenu visible, sub-screens hidden
            mainPanel.SetActive(true);
            modePanel.SetActive(false);
            lobbiesPanel.SetActive(false);
            peluchesPanel.SetActive(false);
            optionsPanel.SetActive(false);
        }

        private static TMP_Text BuildTopRightBadge(Transform canvasRoot, ThemeSprites sp, TMP_FontAsset font)
        {
            GameObject badge = CreateSlicedPanel("TopRight_PlayerStatus", canvasRoot, sp.softRow, ColCream, new Vector2(280f, 52f));
            RectTransform rt = badge.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-34f, -26f);

            TMP_Text lbl = CreateTmp("PlayerStatusLabel", badge.transform, font, "● Player1  |  Online", 20f, FontStyles.Bold, ColTextDark, TextAlignmentOptions.Center);
            StretchFull(lbl.rectTransform, 14f, 14f, 4f, 4f);
            return lbl;
        }

        // ---------------- SCREEN 1: MAIN MENU ----------------
        private static GameObject BuildMainMenuScreen(
            Transform parent, ThemeSprites sp, TMP_FontAsset font, MainMenuController ctrl, AudioSource sfx, out GameObject firstBtn)
        {
            GameObject root = CreateFullScreenContainer("Panel_MainMenu", parent);

            // Left column anchor occupying ~1/3 of screen width while leaving Bento & Gira 100% visible on the right!
            GameObject leftCol = new GameObject("LeftMenuColumn", typeof(RectTransform));
            leftCol.transform.SetParent(root.transform, false);
            RectTransform lrt = leftCol.GetComponent<RectTransform>();
            lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 0.5f);
            lrt.pivot = new Vector2(0f, 0.5f);
            lrt.sizeDelta = new Vector2(630f, 960f);
            lrt.anchoredPosition = new Vector2(56f, 0f);

            // Stitched Kraft Cardboard vertical menu card (+28% width, +17% height) with soft drop shadow
            GameObject card = CreateSlicedPanel("MainMenu_StitchedCard", leftCol.transform, sp.cardboardPanel, Color.white, new Vector2(600f, 638f));
            RectTransform crt = card.GetComponent<RectTransform>();
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0f);
            crt.pivot = new Vector2(0.5f, 0f);
            crt.anchoredPosition = new Vector2(0f, 34f);
            AddPanelDropShadow(card);

            // Inner quilted cream bed with generous spacing and top margin for overlapping Logo_PlushWorld
            GameObject inner = CreateSlicedPanel("InnerCreamBed", card.transform, sp.creamPanel, Color.white, Vector2.zero);
            StretchFull(inner.GetComponent<RectTransform>(), 22f, 22f, 22f, 22f);

            VerticalLayoutGroup vlg = inner.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(34, 34, 62, 32);
            vlg.spacing = 20f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            Button btnPlay = CreatePlushButton("Btn_Jogar", inner.transform, sp.button, font, "JOGAR", ColYellow, ColTextDark, 122f, 44f, sfx, ctrl.OpenModeSelect);
            CreatePlushButton("Btn_Lobbies", inner.transform, sp.button, font, "LOBBY / SALAS", ColBlue, Color.white, 106f, 34f, sfx, ctrl.OpenLobbies);
            CreatePlushButton("Btn_Peluches", inner.transform, sp.button, font, "PELUCHES", ColPurple, Color.white, 106f, 34f, sfx, ctrl.OpenPeluches);

            // Split bottom row: OPÇÕES (gear icon) | SAIR (door icon)
            GameObject bottomRow = new GameObject("Row_OptionsQuit", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            bottomRow.transform.SetParent(inner.transform, false);
            bottomRow.GetComponent<LayoutElement>().preferredHeight = 94f;
            HorizontalLayoutGroup hlg = bottomRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 18f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            CreatePlushButton("Btn_Opcoes", bottomRow.transform, sp.button, font, "OPÇÕES", ColBrown, Color.white, 92f, 28f, sfx, ctrl.OpenOptions, sp.iconGear);
            CreatePlushButton("Btn_Sair", bottomRow.transform, sp.button, font, "SAIR", new Color(0.68f, 0.44f, 0.31f, 1f), Color.white, 92f, 28f, sfx, ctrl.QuitGame, sp.iconDoor);

            // Scaled PlushWorld Sprite Logo (+18%) overlapping harmoniously over the top of the larger button panel!
            GameObject logoGo = new GameObject("Logo_PlushWorld", typeof(RectTransform), typeof(Image), typeof(Shadow), typeof(MenuLogoFloat));
            logoGo.transform.SetParent(leftCol.transform, false);
            RectTransform logoRt = logoGo.GetComponent<RectTransform>();
            logoRt.anchorMin = logoRt.anchorMax = new Vector2(0.5f, 1f);
            logoRt.pivot = new Vector2(0.5f, 0.5f);
            logoRt.sizeDelta = new Vector2(660f, 372f);
            logoRt.anchoredPosition = new Vector2(0f, -172f);
            Image logoImg = logoGo.GetComponent<Image>();
            logoImg.sprite = sp.logoPlushWorld;
            logoImg.preserveAspect = true;
            logoImg.raycastTarget = false;
            Shadow logoShadow = logoGo.GetComponent<Shadow>();
            logoShadow.effectColor = new Color(0.14f, 0.07f, 0.02f, 0.48f);
            logoShadow.effectDistance = new Vector2(0f, -9f);

            firstBtn = btnPlay.gameObject;
            return root;
        }

        // ---------------- SCREEN 2: SELECT MODE ----------------
        private static GameObject BuildModeSelectScreen(
            Transform parent, ThemeSprites sp, TMP_FontAsset font, MainMenuController ctrl, AudioSource sfx, out GameObject firstBtn)
        {
            GameObject root = CreateFullScreenContainer("Panel_ModeSelect", parent);

            // Warm quilted cream panel (#FAF2E1) with cardboard rim & 4 yellow bolted corner brackets (matches reference!)
            GameObject board = CreateSlicedPanel("ModeSelect_Cardboard", root.transform, sp.creamPanel, Color.white, new Vector2(1180f, 665f));
            RectTransform brt = board.GetComponent<RectTransform>();
            brt.anchoredPosition = new Vector2(-105f, -22f);
            AddPanelDropShadow(board);

            // Integrated stitched cream header with stars (no hanging cords on Select Mode!)
            BuildHangingHeader(board.transform, sp, font, "SELECIONAR MODO", null, null, 540f, 84f, showCords: false);

            // 3 Large Stitched Cards side-by-side (identical height via HorizontalLayoutGroup)
            GameObject cardsRow = new GameObject("ModeCards_Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            cardsRow.transform.SetParent(board.transform, false);
            RectTransform rrt = cardsRow.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0f, 0f);
            rrt.anchorMax = new Vector2(1f, 1f);
            rrt.offsetMin = new Vector2(46f, 114f);
            rrt.offsetMax = new Vector2(-46f, -72f);

            HorizontalLayoutGroup hlg = cardsRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 26f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            Button bLan = CreateModeCard(cardsRow.transform, sp, font, "Card_LAN", "REDE LOCAL (LAN)",
                "Joga com amigos na mesma rede local", ColBlue, Color.white, sp.iconLan, sfx, ctrl.LaunchLanLobby);

            CreateModeCard(cardsRow.transform, sp, font, "Card_Online", "ONLINE MULTIPLAYER",
                "Lobbies públicos, salas privadas e matchmaking online", ColYellow, ColTextDark, sp.iconOnline, sfx, ctrl.LaunchOnlineMultiplayer);

            CreateModeCard(cardsRow.transform, sp, font, "Card_Local", "LOCAL (MESMO PC)",
                "Ecrã partilhado / Comando no mesmo computador", ColOrange, Color.white, sp.iconLocal, sfx, ctrl.LaunchLocalSplitScreen);

            // Bottom bar: VOLTAR (left) + centered control hint on warm soft pill
            Button btnBack = CreatePlushButton("Btn_Back", board.transform, sp.button, font, "← VOLTAR", ColCream, ColTextDark, 62f, 22f, sfx, ctrl.ShowMainMenu);
            RectTransform backRt = btnBack.GetComponent<RectTransform>();
            backRt.anchorMin = backRt.anchorMax = new Vector2(0f, 0f);
            backRt.pivot = new Vector2(0f, 0f);
            backRt.sizeDelta = new Vector2(210f, 62f);
            backRt.anchoredPosition = new Vector2(46f, 32f);

            GameObject hintPill = CreateSlicedPanel("ControlHintPill", board.transform, sp.softRow, new Color(0.92f, 0.86f, 0.75f, 1f), new Vector2(540f, 44f));
            RectTransform hprt = hintPill.GetComponent<RectTransform>();
            hprt.anchorMin = hprt.anchorMax = new Vector2(0.5f, 0f);
            hprt.pivot = new Vector2(0.5f, 0f);
            hprt.anchoredPosition = new Vector2(60f, 40f);
            TMP_Text hint = CreateTmp("ControlHint", hintPill.transform, font, "Pressione [A] / [ENTER] para selecionar", 20f, FontStyles.Bold, ColTextWarm, TextAlignmentOptions.Center);
            StretchFull(hint.rectTransform);

            firstBtn = bLan.gameObject;
            return root;
        }

        private static Button CreateModeCard(
            Transform parent, ThemeSprites sp, TMP_FontAsset font, string name,
            string title, string desc, Color cardColor, Color textColor, Sprite icon, AudioSource sfx, UnityAction onClick)
        {
            GameObject cardGo = CreateSlicedPanel(name, parent, sp.button, cardColor, Vector2.zero);
            Button btn = cardGo.AddComponent<Button>();
            UnityEventTools.AddPersistentListener(btn.onClick, onClick);
            MenuButtonEffects fx = cardGo.AddComponent<MenuButtonEffects>();
            // Gentle 1.03x hover/selection scale so all 3 cards stay aligned with identical height!
            fx.ConfigureReferences(cardGo.GetComponent<Image>(), null, null, sfx, null, null, customHoverScale: 1.03f, customWobbleAngle: 1.1f);

            // Color-integrated stitched inner frame (NO rigid white square box behind icon!)
            GameObject innerFrame = CreateSlicedPanel("StitchedInnerFrame", cardGo.transform, sp.innerStitchFrame, Color.white, Vector2.zero);
            RectTransform ifrt = innerFrame.GetComponent<RectTransform>();
            ifrt.anchorMin = new Vector2(0f, 0.44f);
            ifrt.anchorMax = new Vector2(1f, 1f);
            ifrt.offsetMin = new Vector2(22f, 0f);
            ifrt.offsetMax = new Vector2(-22f, -24f);

            GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(Shadow));
            iconGo.transform.SetParent(innerFrame.transform, false);
            RectTransform irt = iconGo.GetComponent<RectTransform>();
            StretchFull(irt, 18f, 18f, 14f, 14f);
            Image img = iconGo.GetComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            Shadow icSh = iconGo.GetComponent<Shadow>();
            icSh.effectColor = new Color(0.12f, 0.06f, 0.02f, 0.34f);
            icSh.effectDistance = new Vector2(0f, -5f);

            TMP_Text titleTxt = CreateTmp("Title", cardGo.transform, font, title, 28f, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            titleTxt.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            titleTxt.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            titleTxt.rectTransform.sizeDelta = new Vector2(-34f, 64f);
            titleTxt.rectTransform.anchoredPosition = new Vector2(0f, -56f);
            if (textColor == Color.white)
            {
                titleTxt.outlineWidth = 0.16f;
                titleTxt.outlineColor = new Color32(45, 24, 10, 220);
            }
            else
            {
                Shadow ts = titleTxt.gameObject.AddComponent<Shadow>();
                ts.effectColor = new Color(1f, 0.96f, 0.80f, 0.55f);
                ts.effectDistance = new Vector2(0f, -2f);
            }

            TMP_Text descTxt = CreateTmp("Description", cardGo.transform, font, desc, 19f, FontStyles.Bold,
                textColor == Color.white ? new Color(1f, 0.98f, 0.94f, 0.96f) : new Color(0.30f, 0.18f, 0.09f, 0.95f), TextAlignmentOptions.Center);
            descTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
            descTxt.rectTransform.anchorMax = new Vector2(1f, 0f);
            descTxt.rectTransform.pivot = new Vector2(0.5f, 0f);
            descTxt.rectTransform.sizeDelta = new Vector2(-42f, 94f);
            descTxt.rectTransform.anchoredPosition = new Vector2(0f, 24f);

            return btn;
        }

        // ---------------- SCREEN 3: LOBBYS / SALAS ----------------
        private static GameObject BuildLobbiesScreen(
            Transform parent, ThemeSprites sp, TMP_FontAsset font, MainMenuController ctrl, LobbyListController lobbyCtrl, AudioSource sfx, out GameObject firstBtn)
        {
            GameObject root = CreateFullScreenContainer("Panel_Lobbies", parent);

            GameObject board = CreateSlicedPanel("Lobbies_Cardboard", root.transform, sp.cardboardPanel, Color.white, new Vector2(1420f, 760f));
            RectTransform brt = board.GetComponent<RectTransform>();
            brt.anchoredPosition = new Vector2(0f, -30f);
            AddPanelDropShadow(board);

            BuildHangingHeader(board.transform, sp, font, "LOBBYS / SALAS", "PROCURAR OU CRIAR SALA", null, 540f, 102f);

            // Top Toolbar: Search + Hide Full + Hide Private (left) | + CRIAR SALA + ENTRAR COM CÓDIGO (right)
            GameObject topBar = new GameObject("TopToolbar", typeof(RectTransform));
            topBar.transform.SetParent(board.transform, false);
            RectTransform tbrt = topBar.GetComponent<RectTransform>();
            tbrt.anchorMin = new Vector2(0f, 1f);
            tbrt.anchorMax = new Vector2(1f, 1f);
            tbrt.pivot = new Vector2(0.5f, 1f);
            tbrt.offsetMin = new Vector2(44f, -128f);
            tbrt.offsetMax = new Vector2(-44f, -66f);

            InputField searchInput = CreateSearchInput(topBar.transform, sp.softRow, new Vector2(0f, 0f), new Vector2(310f, 52f));
            Toggle togFull = CreateLabeledToggle(topBar.transform, sp.softRow, font, "Ocultar Cheias", new Vector2(328f, 0f), 190f, false);
            Toggle togPriv = CreateLabeledToggle(topBar.transform, sp.softRow, font, "Ocultar Privadas", new Vector2(530f, 0f), 205f, false);

            Button btnCreate = CreatePlushButton("Btn_CreateRoom", topBar.transform, sp.button, font, "+ CRIAR SALA", ColYellow, ColTextDark, 56f, 20f, sfx, lobbyCtrl.CreateRoomAndEnterLobby);
            RectTransform crRt = btnCreate.GetComponent<RectTransform>();
            crRt.anchorMin = crRt.anchorMax = new Vector2(1f, 0.5f);
            crRt.pivot = new Vector2(1f, 0.5f);
            crRt.sizeDelta = new Vector2(215f, 56f);
            crRt.anchoredPosition = new Vector2(-260f, 0f);

            Button btnCode = CreatePlushButton("Btn_JoinCode", topBar.transform, sp.button, font, "ENTRAR COM CÓDIGO", ColBlue, Color.white, 56f, 17f, sfx, lobbyCtrl.OpenJoinByCodePopup);
            btnCode.GetComponentInChildren<TMP_Text>().textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform cdRt = btnCode.GetComponent<RectTransform>();
            cdRt.anchorMin = cdRt.anchorMax = new Vector2(1f, 0.5f);
            cdRt.pivot = new Vector2(1f, 0.5f);
            cdRt.sizeDelta = new Vector2(246f, 56f);
            cdRt.anchoredPosition = new Vector2(0f, 0f);

            // Brown stitched table header bar (column widths match LobbyListController 1:1!)
            GameObject headerBar = CreateSlicedPanel("TableHeader", board.transform, sp.softRow, ColBrownDark, Vector2.zero);
            RectTransform hbrt = headerBar.GetComponent<RectTransform>();
            hbrt.anchorMin = new Vector2(0f, 1f);
            hbrt.anchorMax = new Vector2(1f, 1f);
            hbrt.offsetMin = new Vector2(44f, -184f);
            hbrt.offsetMax = new Vector2(-44f, -138f);

            HorizontalLayoutGroup hhlg = headerBar.AddComponent<HorizontalLayoutGroup>();
            hhlg.padding = new RectOffset(36, 30, 4, 4);
            hhlg.spacing = 12f;
            hhlg.childAlignment = TextAnchor.MiddleLeft;
            hhlg.childControlWidth = true;
            hhlg.childControlHeight = true;
            hhlg.childForceExpandWidth = false;
            hhlg.childForceExpandHeight = true;

            CreateHeaderCell(headerBar.transform, font, "SALA", 298f, TextAlignmentOptions.MidlineLeft);
            CreateHeaderCell(headerBar.transform, font, "MODO", 212f, TextAlignmentOptions.MidlineLeft);
            CreateHeaderCell(headerBar.transform, font, "MAPA", 214f, TextAlignmentOptions.MidlineLeft);
            CreateHeaderCell(headerBar.transform, font, "JOGADORES", 126f, TextAlignmentOptions.Center);
            CreateHeaderCell(headerBar.transform, font, "PING", 86f, TextAlignmentOptions.Center);
            CreateHeaderCell(headerBar.transform, font, "TAG", 112f, TextAlignmentOptions.Center);
            CreateHeaderCell(headerBar.transform, font, "AÇÃO", 132f, TextAlignmentOptions.Center);

            // Scrollable list body
            GameObject listFrame = CreateSlicedPanel("RoomsList_Bg", board.transform, sp.softRow, new Color(0.35f, 0.23f, 0.14f, 0.45f), Vector2.zero);
            RectTransform lfrt = listFrame.GetComponent<RectTransform>();
            lfrt.anchorMin = new Vector2(0f, 0f);
            lfrt.anchorMax = new Vector2(1f, 1f);
            lfrt.offsetMin = new Vector2(44f, 108f);
            lfrt.offsetMax = new Vector2(-44f, -192f);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(listFrame.transform, false);
            StretchFull(viewport.GetComponent<RectTransform>(), 8f, 8f, 8f, 8f);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform crt = content.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(0f, 360f);

            VerticalLayoutGroup cvlg = content.GetComponent<VerticalLayoutGroup>();
            cvlg.spacing = 10f;
            cvlg.padding = new RectOffset(6, 6, 4, 4);
            cvlg.childControlWidth = true;
            cvlg.childControlHeight = false;
            cvlg.childForceExpandWidth = true;
            cvlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = listFrame.AddComponent<ScrollRect>();
            sr.viewport = viewport.GetComponent<RectTransform>();
            sr.content = crt;
            sr.horizontal = false;
            sr.vertical = true;

            // Footer: < Página 1 / X > | status | ATUALIZAR | VOLTAR | ENTRAR NA SALA SELECIONADA
            GameObject footer = new GameObject("Footer", typeof(RectTransform));
            footer.transform.SetParent(board.transform, false);
            RectTransform frt = footer.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 0f);
            frt.pivot = new Vector2(0.5f, 0f);
            frt.offsetMin = new Vector2(44f, 26f);
            frt.offsetMax = new Vector2(-44f, 92f);

            Button btnPrev = CreatePlushButton("Btn_PrevPage", footer.transform, sp.button, font, "<", ColCream, ColTextDark, 54f, 24f, sfx, null);
            UnityEventTools.AddIntPersistentListener(btnPrev.onClick, lobbyCtrl.ChangePage, -1);
            RectTransform prt = btnPrev.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0f, 0.5f);
            prt.pivot = new Vector2(0f, 0.5f);
            prt.sizeDelta = new Vector2(54f, 54f);
            prt.anchoredPosition = Vector2.zero;

            TMP_Text pageLbl = CreateTmp("PageLabel", footer.transform, font, "Página 1 / 2", 20f, FontStyles.Bold, ColCream, TextAlignmentOptions.Center);
            pageLbl.rectTransform.anchorMin = pageLbl.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            pageLbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            pageLbl.rectTransform.sizeDelta = new Vector2(148f, 44f);
            pageLbl.rectTransform.anchoredPosition = new Vector2(58f, 0f);

            Button btnNext = CreatePlushButton("Btn_NextPage", footer.transform, sp.button, font, ">", ColCream, ColTextDark, 54f, 24f, sfx, null);
            UnityEventTools.AddIntPersistentListener(btnNext.onClick, lobbyCtrl.ChangePage, 1);
            RectTransform nrt = btnNext.GetComponent<RectTransform>();
            nrt.anchorMin = nrt.anchorMax = new Vector2(0f, 0.5f);
            nrt.pivot = new Vector2(0f, 0.5f);
            nrt.sizeDelta = new Vector2(54f, 54f);
            nrt.anchoredPosition = new Vector2(210f, 0f);

            TMP_Text statusLbl = CreateTmp("StatusLabel", footer.transform, font, "A procurar salas...", 19f, FontStyles.Normal, ColCream, TextAlignmentOptions.MidlineLeft);
            statusLbl.rectTransform.anchorMin = statusLbl.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            statusLbl.rectTransform.pivot = new Vector2(0f, 0.5f);
            statusLbl.rectTransform.sizeDelta = new Vector2(260f, 44f);
            statusLbl.rectTransform.anchoredPosition = new Vector2(282f, 0f);

            Button btnRefresh = CreatePlushButton("Btn_Refresh", footer.transform, sp.button, font, "ATUALIZAR", ColBrown, Color.white, 56f, 19f, sfx, lobbyCtrl.RefreshList);
            RectTransform rfrt = btnRefresh.GetComponent<RectTransform>();
            rfrt.anchorMin = rfrt.anchorMax = new Vector2(1f, 0.5f);
            rfrt.pivot = new Vector2(1f, 0.5f);
            rfrt.sizeDelta = new Vector2(168f, 56f);
            rfrt.anchoredPosition = new Vector2(-552f, 0f);

            Button btnBack = CreatePlushButton("Btn_Back", footer.transform, sp.button, font, "VOLTAR", ColCream, ColTextDark, 56f, 20f, sfx, ctrl.ShowMainMenu);
            RectTransform bkRt = btnBack.GetComponent<RectTransform>();
            bkRt.anchorMin = bkRt.anchorMax = new Vector2(1f, 0.5f);
            bkRt.pivot = new Vector2(1f, 0.5f);
            bkRt.sizeDelta = new Vector2(156f, 56f);
            bkRt.anchoredPosition = new Vector2(-378f, 0f);

            Button btnJoinSel = CreatePlushButton("Btn_JoinSelected", footer.transform, sp.button, font, "ENTRAR NA SALA SELECIONADA", ColGreen, Color.white, 58f, 18f, sfx, lobbyCtrl.JoinSelectedRoom);
            btnJoinSel.GetComponentInChildren<TMP_Text>().textWrappingMode = TextWrappingModes.NoWrap;
            RectTransform jsRt = btnJoinSel.GetComponent<RectTransform>();
            jsRt.anchorMin = jsRt.anchorMax = new Vector2(1f, 0.5f);
            jsRt.pivot = new Vector2(1f, 0.5f);
            jsRt.sizeDelta = new Vector2(364f, 58f);
            jsRt.anchoredPosition = Vector2.zero;

            lobbyCtrl.ConfigureReferences(searchInput, togFull, togPriv, content.transform, statusLbl, sp.softRow, sp.button, font, pageLbl, sp.cardboardPanel);

            // Stitched Cardboard "ENTRAR COM CÓDIGO" Modal Popup (hidden until user clicks ENTRAR COM CÓDIGO)
            GameObject joinPopup = BuildJoinByCodePopup(root.transform, sp, font, lobbyCtrl, sfx);
            joinPopup.SetActive(false);

            firstBtn = btnCreate.gameObject;
            return root;
        }

        private static GameObject BuildJoinByCodePopup(
            Transform parent, ThemeSprites sp, TMP_FontAsset font, LobbyListController lobbyCtrl, AudioSource sfx)
        {
            GameObject backdrop = new GameObject("Popup_JoinByCode", typeof(RectTransform), typeof(Image));
            backdrop.transform.SetParent(parent, false);
            StretchFull(backdrop.GetComponent<RectTransform>());
            backdrop.GetComponent<Image>().color = new Color(0.08f, 0.06f, 0.05f, 0.72f);

            GameObject card = CreateSlicedPanel("JoinCode_Cardboard", backdrop.transform, sp.cardboardPanel, Color.white, new Vector2(580f, 340f));
            AddPanelDropShadow(card);

            TMP_Text title = CreateTmp("Title", card.transform, font, "ENTRAR COM CÓDIGO", 30f, FontStyles.Bold, ColTextDark, TextAlignmentOptions.Center);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(1f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.sizeDelta = new Vector2(-48f, 52f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -26f);

            GameObject inputBox = CreateSlicedPanel("CodeInputBox", card.transform, sp.softRow, ColCream, new Vector2(440f, 64f));
            inputBox.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 22f);

            GameObject textArea = new GameObject("TextArea", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(inputBox.transform, false);
            StretchFull(textArea.GetComponent<RectTransform>(), 18f, 18f, 6f, 6f);

            TMP_Text placeholder = CreateTmp("Placeholder", textArea.transform, font, "Ex: X7K9P2 ou IP LAN", 22f, FontStyles.Italic, new Color(0.52f, 0.40f, 0.28f, 0.75f), TextAlignmentOptions.Center);
            StretchFull(placeholder.rectTransform);

            TMP_Text inputText = CreateTmp("Text", textArea.transform, font, "", 28f, FontStyles.Bold, ColTextDark, TextAlignmentOptions.Center);
            StretchFull(inputText.rectTransform);

            TMP_InputField codeField = inputBox.AddComponent<TMP_InputField>();
            codeField.textViewport = textArea.GetComponent<RectTransform>();
            codeField.textComponent = inputText;
            codeField.placeholder = placeholder;
            codeField.characterLimit = 24;

            TMP_Text feedback = CreateTmp("Feedback", card.transform, font, "Cola o código da sala (6 caracteres)", 18f, FontStyles.Normal, ColTextWarm, TextAlignmentOptions.Center);
            feedback.rectTransform.sizeDelta = new Vector2(500f, 36f);
            feedback.rectTransform.anchoredPosition = new Vector2(0f, -38f);

            Button btnCancel = CreatePlushButton("Btn_CancelCode", card.transform, sp.button, font, "CANCELAR", ColCream, ColTextDark, 56f, 20f, sfx, lobbyCtrl.CloseJoinByCodePopup);
            RectTransform cnRt = btnCancel.GetComponent<RectTransform>();
            cnRt.sizeDelta = new Vector2(204f, 56f);
            cnRt.anchoredPosition = new Vector2(-114f, -108f);

            Button btnConfirm = CreatePlushButton("Btn_ConfirmCode", card.transform, sp.button, font, "LIGAR", ColGreen, Color.white, 56f, 21f, sfx, lobbyCtrl.ConfirmJoinByCode);
            RectTransform cfRt = btnConfirm.GetComponent<RectTransform>();
            cfRt.sizeDelta = new Vector2(204f, 56f);
            cfRt.anchoredPosition = new Vector2(114f, -108f);

            lobbyCtrl.ConfigureJoinCodePopup(backdrop, codeField, feedback, btnConfirm);
            return backdrop;
        }

        // ---------------- SCREEN 4: PELUCHES ----------------
        private static GameObject BuildPeluchesScreen(
            Transform parent, ThemeSprites sp, TMP_FontAsset font, MainMenuController ctrl, AudioSource sfx,
            out TMP_Text selectedCharLbl, out Image[] charCardBgs, out GameObject firstBtn)
        {
            GameObject root = CreateFullScreenContainer("Panel_Peluches", parent);

            // Left-aligned stitched cardboard panel so Crate_Pedestal_Hazard shines clearly on the right!
            GameObject board = CreateSlicedPanel("Peluches_Cardboard", root.transform, sp.cardboardPanel, Color.white, new Vector2(930f, 760f));
            RectTransform brt = board.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0f, 0.5f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.anchoredPosition = new Vector2(64f, -24f);
            AddPanelDropShadow(board);

            BuildHangingHeader(board.transform, sp, font, "PELUCHES", "PERSONALIZA O TEU LUTADOR", null, 560f, 102f);

            // 5 Stitched Character Cards (Row 1: Gira, Bento, Dino | Row 2 centered: Pipoca, Tico)
            charCardBgs = new Image[5];
            firstBtn = null;

            GameObject gridHost = new GameObject("CharacterGrid", typeof(RectTransform));
            gridHost.transform.SetParent(board.transform, false);
            RectTransform grt = gridHost.GetComponent<RectTransform>();
            grt.anchorMin = new Vector2(0f, 0f);
            grt.anchorMax = new Vector2(1f, 1f);
            grt.offsetMin = new Vector2(44f, 178f);
            grt.offsetMax = new Vector2(-44f, -74f);

            Vector2[] cardPositions =
            {
                new Vector2(-280f,  122f), // Gira
                new Vector2(   0f,  122f), // Bento
                new Vector2( 280f,  122f), // Dino
                new Vector2(-145f, -122f), // Pipoca
                new Vector2( 145f, -122f)  // Tico
            };

            for (int i = 0; i < 5; i++)
            {
                Sprite charIcon = AssetDatabase.LoadAssetAtPath<Sprite>(CharacterIconPaths[i]);
                GameObject card = CreateSlicedPanel($"CharCard_{CharacterCardTitles[i]}", gridHost.transform, sp.creamPanel, ColCream, new Vector2(256f, 224f));
                card.GetComponent<RectTransform>().anchoredPosition = cardPositions[i];

                // Put selection highlight tint on the card Image (do NOT let MenuButtonEffects overwrite its color!)
                Image bgImg = card.GetComponent<Image>();
                charCardBgs[i] = bgImg;

                Button btn = card.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                UnityEventTools.AddIntPersistentListener(btn.onClick, ctrl.SelectCharacter, i);

                // Masked upper portrait window filling ~70% of card height cleanly with zero wasted margin!
                GameObject portMask = new GameObject("PortraitMask", typeof(RectTransform), typeof(RectMask2D));
                portMask.transform.SetParent(card.transform, false);
                RectTransform pmrt = portMask.GetComponent<RectTransform>();
                pmrt.anchorMin = new Vector2(0f, 0f);
                pmrt.anchorMax = new Vector2(1f, 1f);
                pmrt.offsetMin = new Vector2(16f, 74f);
                pmrt.offsetMax = new Vector2(-16f, -14f);

                GameObject iconGo = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(portMask.transform, false);
                RectTransform irt = iconGo.GetComponent<RectTransform>();
                StretchFull(irt);
                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = charIcon;
                iconImg.preserveAspect = true;
                iconImg.rectTransform.localScale = new Vector3(1.30f, 1.30f, 1f);

                MenuButtonEffects fx = card.AddComponent<MenuButtonEffects>();
                fx.ConfigureReferences(iconImg, null, null, sfx, null, null, customHoverScale: 1.04f, customWobbleAngle: 1.6f);

                TMP_Text nameLbl = CreateTmp("Name", card.transform, font, CharacterCardTitles[i], 22f, FontStyles.Bold, ColTextDark, TextAlignmentOptions.Center);
                nameLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                nameLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
                nameLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
                nameLbl.rectTransform.sizeDelta = new Vector2(-30f, 28f);
                nameLbl.rectTransform.anchoredPosition = new Vector2(0f, 46f);

                TMP_Text subLbl = CreateTmp("Sub", card.transform, font, CharacterCardSubs[i], 15f, FontStyles.Bold, ColTextWarm, TextAlignmentOptions.Center);
                subLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
                subLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
                subLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
                subLbl.rectTransform.sizeDelta = new Vector2(-30f, 20f);
                subLbl.rectTransform.anchoredPosition = new Vector2(0f, 26f);

                if (i == 0) firstBtn = btn.gameObject;
            }

            // Selected character status strip
            GameObject infoBar = CreateSlicedPanel("SelectedCharStrip", board.transform, sp.softRow, ColCream, Vector2.zero);
            RectTransform ibrt = infoBar.GetComponent<RectTransform>();
            ibrt.anchorMin = new Vector2(0f, 0f);
            ibrt.anchorMax = new Vector2(1f, 0f);
            ibrt.pivot = new Vector2(0.5f, 0f);
            ibrt.offsetMin = new Vector2(44f, 108f);
            ibrt.offsetMax = new Vector2(-44f, 160f);

            selectedCharLbl = CreateTmp("SelectedCharLabel", infoBar.transform, font, "Selecionado: Gira (Girafa)", 23f, FontStyles.Bold, ColTextDark, TextAlignmentOptions.MidlineLeft);
            StretchFull(selectedCharLbl.rectTransform, 20f, 220f, 4f, 4f);

            Button btnRot = CreatePlushButton("Btn_Rotate", infoBar.transform, sp.button, font, "RODAR 45°", ColBlue, Color.white, 42f, 18f, sfx, ctrl.RotatePreviewMascot);
            RectTransform rbrt = btnRot.GetComponent<RectTransform>();
            rbrt.anchorMin = rbrt.anchorMax = new Vector2(1f, 0.5f);
            rbrt.pivot = new Vector2(1f, 0.5f);
            rbrt.sizeDelta = new Vector2(150f, 42f);
            rbrt.anchoredPosition = new Vector2(-10f, 0f);

            // Bottom buttons: VOLTAR | CONFIRMAR / EQUIPAR
            Button btnBack = CreatePlushButton("Btn_Back", board.transform, sp.button, font, "← VOLTAR", ColCream, ColTextDark, 64f, 22f, sfx, ctrl.ShowMainMenu);
            RectTransform bkRt = btnBack.GetComponent<RectTransform>();
            bkRt.anchorMin = bkRt.anchorMax = new Vector2(0f, 0f);
            bkRt.pivot = new Vector2(0f, 0f);
            bkRt.sizeDelta = new Vector2(210f, 64f);
            bkRt.anchoredPosition = new Vector2(44f, 28f);

            Button btnConfirm = CreatePlushButton("Btn_Confirm", board.transform, sp.button, font, "CONFIRMAR / EQUIPAR", ColGreen, Color.white, 64f, 23f, sfx, ctrl.ConfirmSelectedCharacter, sp.iconCheck);
            RectTransform cfRt = btnConfirm.GetComponent<RectTransform>();
            cfRt.anchorMin = cfRt.anchorMax = new Vector2(1f, 0f);
            cfRt.pivot = new Vector2(1f, 0f);
            cfRt.sizeDelta = new Vector2(360f, 64f);
            cfRt.anchoredPosition = new Vector2(-44f, 28f);

            // Floating right-bottom turntable hint under the 3D pedestal
            GameObject dragHint = CreateSlicedPanel("TurntableDragHint", root.transform, sp.softRow, new Color(0.20f, 0.14f, 0.09f, 0.78f), new Vector2(390f, 44f));
            RectTransform dhrt = dragHint.GetComponent<RectTransform>();
            dhrt.anchorMin = dhrt.anchorMax = new Vector2(1f, 0f);
            dhrt.pivot = new Vector2(1f, 0f);
            dhrt.anchoredPosition = new Vector2(-130f, 44f);
            TMP_Text dhTxt = CreateTmp("HintText", dragHint.transform, font, "↔ Arrasta com o rato para rodar", 18f, FontStyles.Bold, ColCream, TextAlignmentOptions.Center);
            StretchFull(dhTxt.rectTransform);

            return root;
        }

        // ---------------- SCREEN 5: OPTIONS ----------------
        private static GameObject BuildOptionsScreen(
            Transform parent, ThemeSprites sp, TMP_FontAsset font, MainMenuController ctrl, SettingsManager sm, AudioSource sfx, out GameObject firstBtn)
        {
            GameObject root = CreateFullScreenContainer("Panel_Options", parent);

            // Left-aligned stitched cardboard panel so Gira holding her cartoon wrench shines on the right!
            GameObject board = CreateSlicedPanel("Options_Cardboard", root.transform, sp.cardboardPanel, Color.white, new Vector2(960f, 770f));
            RectTransform brt = board.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = new Vector2(0f, 0.5f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.anchoredPosition = new Vector2(64f, -24f);
            AddPanelDropShadow(board);

            BuildHangingHeader(board.transform, sp, font, "OPÇÕES", null, sp.iconGear, 380f, 84f);

            // 3 Stitched Top Tabs cleanly centered & distributed: GERAL / ÁUDIO | CONTROLOS | VÍDEO
            string[] tabTitles = { "GERAL / ÁUDIO", "CONTROLOS", "VÍDEO" };
            Sprite[] tabIcons = { sp.iconAudio, sp.iconGamepad, sp.iconMonitor };
            GameObject tabsRow = new GameObject("TabsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabsRow.transform.SetParent(board.transform, false);
            RectTransform trt = tabsRow.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 1f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.offsetMin = new Vector2(44f, -124f);
            trt.offsetMax = new Vector2(-44f, -66f);

            HorizontalLayoutGroup thlg = tabsRow.GetComponent<HorizontalLayoutGroup>();
            thlg.spacing = 16f;
            thlg.childControlWidth = true;
            thlg.childControlHeight = true;
            thlg.childForceExpandWidth = true;
            thlg.childForceExpandHeight = true;

            Image[] tabImgs = new Image[3];
            GameObject[] tabPanels = new GameObject[3];
            firstBtn = null;

            for (int i = 0; i < 3; i++)
            {
                GameObject tabGo = CreateSlicedPanel($"Tab_{i}", tabsRow.transform, sp.button, i == 0 ? ColYellow : ColBrown, Vector2.zero);
                tabImgs[i] = tabGo.GetComponent<Image>();
                Button tb = tabGo.AddComponent<Button>();
                tb.transition = Selectable.Transition.None;
                UnityEventTools.AddIntPersistentListener(tb.onClick, sm.SelectTab, i);

                // Small left icon inside each tab
                GameObject icoGo = new GameObject("TabIcon", typeof(RectTransform), typeof(Image));
                icoGo.transform.SetParent(tabGo.transform, false);
                RectTransform irt = icoGo.GetComponent<RectTransform>();
                irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
                irt.pivot = new Vector2(0f, 0.5f);
                irt.sizeDelta = new Vector2(24f, 24f);
                irt.anchoredPosition = new Vector2(14f, 2f);
                Image iimg = icoGo.GetComponent<Image>();
                iimg.sprite = tabIcons[i];
                iimg.preserveAspect = true;
                iimg.color = Color.white;

                TMP_Text tl = CreateTmp("Label", tabGo.transform, font, tabTitles[i], 17f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                tl.textWrappingMode = TextWrappingModes.NoWrap;
                StretchFull(tl.rectTransform, 36f, 10f, 2f, 6f);
                tl.outlineWidth = 0.14f;
                tl.outlineColor = new Color32(62, 34, 14, 220);

                if (i == 0) firstBtn = tabGo;
            }

            // Tab Content Host
            GameObject tabHost = new GameObject("TabsContentHost", typeof(RectTransform));
            tabHost.transform.SetParent(board.transform, false);
            RectTransform hrt = tabHost.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 0f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.offsetMin = new Vector2(44f, 124f);
            hrt.offsetMax = new Vector2(-44f, -138f);

            // Tab 0: GERAL / ÁUDIO (clean rows without Language selector)
            tabPanels[0] = CreateTabContainer("TabContent_GeralAudio", tabHost.transform, spacing: 12f);
            TMP_InputField nameInput = CreateTextInputRow(tabPanels[0].transform, sp, font, "Nome do Jogador", "Player1", 16, 66f);
            Slider camSl = CreateSliderRow(tabPanels[0].transform, sp, font, "Sensibilidade da Câmara", 0.50f, out TMP_Text camVal, 66f);
            Slider masterSl = CreateSliderRow(tabPanels[0].transform, sp, font, "Volume Geral", 0.80f, out TMP_Text masterVal, 66f);
            Slider musicSl = CreateSliderRow(tabPanels[0].transform, sp, font, "Volume da Música", 0.65f, out TMP_Text musicVal, 66f);
            Slider sfxSl = CreateSliderRow(tabPanels[0].transform, sp, font, "Volume de Efeitos (SFX)", 0.85f, out TMP_Text sfxVal, 66f);

            // Shared feedback label (wired to both SettingsManager & ControlsRebindUI)
            TMP_Text feedbackLbl = CreateTmp("FeedbackLabel", board.transform, font, "", 19f, FontStyles.Bold, new Color(1.00f, 0.94f, 0.56f, 1f), TextAlignmentOptions.Center);
            feedbackLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            feedbackLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
            feedbackLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
            feedbackLbl.rectTransform.sizeDelta = new Vector2(-88f, 28f);
            feedbackLbl.rectTransform.anchoredPosition = new Vector2(0f, 92f);

            // Tab 1: CONTROLOS (Interactive Stitched-Cardboard Keybind Rebinding + Sensitivity + Gamepad Support)
            tabPanels[1] = BuildControlsRebindTab(tabHost.transform, sp, font, feedbackLbl, sfx);
            tabPanels[1].SetActive(false);

            // Tab 2: VÍDEO
            tabPanels[2] = CreateTabContainer("TabContent_Video", tabHost.transform);
            Toggle fsTog = CreateToggleRow(tabPanels[2].transform, sp, font, "Ecrã Inteiro (Fullscreen)", true);
            TMP_Text resVal = CreateCycleRow(tabPanels[2].transform, sp, font, "Resolução", "1920 x 1080 (16:9)", sfx, null, sm.CycleResolution);
            TMP_Text qualVal = CreateCycleRow(tabPanels[2].transform, sp, font, "Qualidade Gráfica (URP)", "Médio", sfx, null, sm.CycleQuality);
            TMP_Text fpsVal = CreateCycleRow(tabPanels[2].transform, sp, font, "Limite de FPS", "60 FPS", sfx, null, sm.CycleFps);
            Toggle vsTog = CreateToggleRow(tabPanels[2].transform, sp, font, "Sincronização Vertical (V-Sync)", true);
            tabPanels[2].SetActive(false);

            // Footer Buttons (REPOR PADRÃO | VOLTAR | GUARDAR ALTERAÇÕES)
            Button btnReset = CreatePlushButton("Btn_Reset", board.transform, sp.button, font, "REPOR PADRÃO", ColBrown, Color.white, 60f, 19f, sfx, sm.ResetToDefaults);
            RectTransform rsRt = btnReset.GetComponent<RectTransform>();
            rsRt.anchorMin = rsRt.anchorMax = new Vector2(0f, 0f);
            rsRt.pivot = new Vector2(0f, 0f);
            rsRt.sizeDelta = new Vector2(226f, 60f);
            rsRt.anchoredPosition = new Vector2(44f, 26f);

            Button btnBack = CreatePlushButton("Btn_Back", board.transform, sp.button, font, "← VOLTAR", ColCream, ColTextDark, 60f, 20f, sfx, ctrl.ShowMainMenu);
            RectTransform bkRt = btnBack.GetComponent<RectTransform>();
            bkRt.anchorMin = bkRt.anchorMax = new Vector2(0f, 0f);
            bkRt.pivot = new Vector2(0f, 0f);
            bkRt.sizeDelta = new Vector2(180f, 60f);
            bkRt.anchoredPosition = new Vector2(286f, 26f);

            Button btnSave = CreatePlushButton("Btn_Save", board.transform, sp.button, font, "GUARDAR ALTERAÇÕES", ColGreen, Color.white, 62f, 21f, sfx, sm.SaveAndApply, sp.iconCheck);
            RectTransform svRt = btnSave.GetComponent<RectTransform>();
            svRt.anchorMin = svRt.anchorMax = new Vector2(1f, 0f);
            svRt.pivot = new Vector2(1f, 0f);
            svRt.sizeDelta = new Vector2(330f, 62f);
            svRt.anchoredPosition = new Vector2(-44f, 26f);

            sm.ConfigureReferences(
                null, null, camSl, camVal,
                masterSl, masterVal, musicSl, musicVal, sfxSl, sfxVal,
                fsTog, resVal, qualVal, fpsVal, vsTog,
                null, feedbackLbl, tabPanels, tabImgs, nameInput);

            return root;
        }

        private static GameObject BuildControlsRebindTab(
            Transform parent, ThemeSprites sp, TMP_FontAsset font, TMP_Text sharedFeedback, AudioSource sfx)
        {
            GameObject tab = new GameObject("TabContent_Controlos", typeof(RectTransform));
            tab.transform.SetParent(parent, false);
            RectTransform trt = tab.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            // Top bar: Camera Sensitivity Slider + Live Active Device badge
            GameObject topBar = new GameObject("Controls_TopBar", typeof(RectTransform));
            topBar.transform.SetParent(tab.transform, false);
            RectTransform topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.offsetMin = new Vector2(0f, -58f);
            topRt.offsetMax = new Vector2(0f, 0f);

            HorizontalLayoutGroup topHlg = topBar.AddComponent<HorizontalLayoutGroup>();
            topHlg.spacing = 10f;
            topHlg.childAlignment = TextAnchor.MiddleLeft;
            topHlg.childControlWidth = true;
            topHlg.childControlHeight = true;
            topHlg.childForceExpandWidth = false;

            Slider sensSlider = CreateSliderRow(topBar.transform, sp, font, "Sensibilidade Câmara", 1.0f, out TMP_Text sensVal, 54f);
            sensSlider.minValue = 0.35f;
            sensSlider.maxValue = 2.50f;
            sensSlider.value = 1.0f;
            sensSlider.transform.parent.gameObject.GetComponent<LayoutElement>().flexibleWidth = 1f;

            GameObject devBadge = CreateSlicedPanel("DeviceStatus_Badge", topBar.transform, sp.softRow, ColBrownDark, Vector2.zero);
            LayoutElement devLe = devBadge.AddComponent<LayoutElement>();
            devLe.preferredWidth = 240f;
            devLe.preferredHeight = 54f;
            TMP_Text devStatus = CreateTmp("DeviceStatus", devBadge.transform, font, "● Teclado / Rato", 15f, FontStyles.Bold, new Color(0.98f, 0.94f, 0.85f, 1f), TextAlignmentOptions.Center);
            devStatus.rectTransform.anchorMin = Vector2.zero;
            devStatus.rectTransform.anchorMax = Vector2.one;
            devStatus.rectTransform.offsetMin = new Vector2(8f, 2f);
            devStatus.rectTransform.offsetMax = new Vector2(-8f, -2f);

            // ScrollView for rebindable A Pé & Mota actions
            GameObject scrollGo = new GameObject("Controls_ScrollView", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(tab.transform, false);
            RectTransform scRt = scrollGo.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0f, 0f);
            scRt.anchorMax = new Vector2(1f, 1f);
            scRt.offsetMin = new Vector2(0f, 52f);
            scRt.offsetMax = new Vector2(0f, -62f);
            scrollGo.GetComponent<Image>().color = new Color(0.22f, 0.14f, 0.09f, 0.22f);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(scrollGo.transform, false);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(6f, 6f);
            vpRt.offsetMax = new Vector2(-6f, -6f);
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.02f);
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform cRt = content.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.offsetMin = Vector2.zero;
            cRt.offsetMax = Vector2.zero;

            VerticalLayoutGroup cvlg = content.GetComponent<VerticalLayoutGroup>();
            cvlg.spacing = 6f;
            cvlg.padding = new RectOffset(2, 2, 2, 6);
            cvlg.childControlWidth = true;
            cvlg.childControlHeight = true;
            cvlg.childForceExpandWidth = true;
            cvlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
            sr.viewport = vpRt;
            sr.content = cRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 36f;

            // Bottom row inside Controlos tab: hint + REPOR PADRÕES button
            GameObject bottomRow = new GameObject("Controls_BottomBar", typeof(RectTransform));
            bottomRow.transform.SetParent(tab.transform, false);
            RectTransform botRt = bottomRow.GetComponent<RectTransform>();
            botRt.anchorMin = new Vector2(0f, 0f);
            botRt.anchorMax = new Vector2(1f, 0f);
            botRt.pivot = new Vector2(0.5f, 0f);
            botRt.offsetMin = new Vector2(0f, 0f);
            botRt.offsetMax = new Vector2(0f, 46f);

            TMP_Text tip = CreateTmp("Tip_Controlos", bottomRow.transform, font, "Clica numa tecla ou botão de comando para reatribuir (ESC cancela).", 15f, FontStyles.Normal, new Color(0.98f, 0.94f, 0.85f, 0.92f), TextAlignmentOptions.MidlineLeft);
            tip.rectTransform.anchorMin = new Vector2(0f, 0f);
            tip.rectTransform.anchorMax = new Vector2(1f, 1f);
            tip.rectTransform.offsetMin = new Vector2(6f, 0f);
            tip.rectTransform.offsetMax = new Vector2(-240f, 0f);

            ControlsRebindUI rebindUi = tab.AddComponent<ControlsRebindUI>();
            Button btnResetKeys = CreatePlushButton("Btn_ResetKeybinds", bottomRow.transform, sp.button, font, "REPOR PADRÕES", ColOrange, Color.white, 44f, 16f, sfx, rebindUi.OnResetDefaultsClicked);
            RectTransform rkRt = btnResetKeys.GetComponent<RectTransform>();
            rkRt.anchorMin = rkRt.anchorMax = new Vector2(1f, 0.5f);
            rkRt.pivot = new Vector2(1f, 0.5f);
            rkRt.sizeDelta = new Vector2(220f, 44f);
            rkRt.anchoredPosition = Vector2.zero;

            rebindUi.ConfigureReferences(
                content.transform,
                sensSlider,
                sensVal,
                devStatus,
                sharedFeedback,
                btnResetKeys,
                sp.softRow,
                sp.button,
                font);

            return tab;
        }

        // =========================================================================
        // 5. UI HELPER PRIMITIVES
        // =========================================================================

        private static void BuildHangingHeader(Transform panel, ThemeSprites sp, TMP_FontAsset font, string title, string subtitle, Sprite leftIcon, float width, float height, bool showCords = true)
        {
            // Two full-height vertical hanging cords extending straight to the top of the screen!
            if (showCords)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject cord = new GameObject(side < 0 ? "Cord_L" : "Cord_R", typeof(RectTransform), typeof(Image), typeof(Shadow));
                    cord.transform.SetParent(panel, false);
                    RectTransform crt = cord.GetComponent<RectTransform>();
                    crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 1f);
                    crt.pivot = new Vector2(0.5f, 0f);
                    crt.sizeDelta = new Vector2(9f, 380f);
                    crt.anchoredPosition = new Vector2(side * (width * 0.36f), 26f);
                    cord.GetComponent<Image>().color = new Color(0.46f, 0.30f, 0.16f, 1f);
                    Shadow cs = cord.GetComponent<Shadow>();
                    cs.effectColor = new Color(0.12f, 0.06f, 0.02f, 0.42f);
                    cs.effectDistance = new Vector2(3f, 0f);
                }
            }

            GameObject tag = CreateSlicedPanel("HangingHeaderTag", panel, sp.hangingTag, Color.white, new Vector2(width, height));
            RectTransform rt = tag.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 14f);
            AddPanelDropShadow(tag, 0.34f, -6f);

            // Cute golden stars (or left icon) flanking the header text
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject star = new GameObject(side < 0 ? "Star_L" : "Star_R", typeof(RectTransform), typeof(Image));
                star.transform.SetParent(tag.transform, false);
                RectTransform srt = star.GetComponent<RectTransform>();
                srt.anchorMin = srt.anchorMax = new Vector2(side < 0 ? 0f : 1f, 0.5f);
                srt.sizeDelta = new Vector2(36f, 36f);
                srt.anchoredPosition = new Vector2(side < 0 ? 34f : -34f, 0f);
                Image simg = star.GetComponent<Image>();
                simg.sprite = (side < 0 && leftIcon != null) ? leftIcon : sp.iconStar;
                simg.preserveAspect = true;
            }

            TMP_Text t = CreateTmp("HeaderTitle", tag.transform, font, title, string.IsNullOrEmpty(subtitle) ? 33f : 30f, FontStyles.Bold, ColTextDark, TextAlignmentOptions.Center);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.anchorMin = Vector2.zero;
            t.rectTransform.anchorMax = Vector2.one;
            t.rectTransform.offsetMin = new Vector2(54f, string.IsNullOrEmpty(subtitle) ? 6f : 32f);
            t.rectTransform.offsetMax = new Vector2(-54f, -8f);

            if (!string.IsNullOrEmpty(subtitle))
            {
                TMP_Text sub = CreateTmp("HeaderSubtitle", tag.transform, font, subtitle, 15f, FontStyles.Bold, ColTextWarm, TextAlignmentOptions.Center);
                sub.textWrappingMode = TextWrappingModes.NoWrap;
                sub.rectTransform.anchorMin = new Vector2(0f, 0f);
                sub.rectTransform.anchorMax = new Vector2(1f, 0f);
                sub.rectTransform.pivot = new Vector2(0.5f, 0f);
                sub.rectTransform.sizeDelta = new Vector2(-90f, 24f);
                sub.rectTransform.anchoredPosition = new Vector2(0f, 16f);
            }
        }

        private static void AddPanelDropShadow(GameObject panelGo, float alpha = 0.44f, float offsetY = -12f)
        {
            Shadow sh = panelGo.AddComponent<Shadow>();
            sh.effectColor = new Color(0.10f, 0.05f, 0.02f, alpha);
            sh.effectDistance = new Vector2(0f, offsetY);
        }

        private static GameObject CreateFullScreenContainer(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            return go;
        }

        private static GameObject CreateSlicedPanel(string name, Transform parent, Sprite sprite, Color color, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            img.color = color;
            return go;
        }

        private static Button CreatePlushButton(
            string name, Transform parent, Sprite sprite, TMP_FontAsset font, string label,
            Color bgColor, Color textColor, float prefHeight, float fontSize, AudioSource sfx, UnityAction onClick, Sprite leftIcon = null)
        {
            GameObject go = CreateSlicedPanel(name, parent, sprite, bgColor, new Vector2(240f, prefHeight));
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredHeight = prefHeight;
            Shadow btnSh = go.AddComponent<Shadow>();
            btnSh.effectColor = new Color(0.14f, 0.07f, 0.02f, 0.30f);
            btnSh.effectDistance = new Vector2(0f, -4f);

            Button btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            if (onClick != null) UnityEventTools.AddPersistentListener(btn.onClick, onClick);

            MenuButtonEffects fx = go.AddComponent<MenuButtonEffects>();
            fx.ConfigureReferences(go.GetComponent<Image>(), null, null, sfx);

            float leftPad = 14f;
            if (leftIcon != null)
            {
                GameObject icoGo = new GameObject("LeftIcon", typeof(RectTransform), typeof(Image));
                icoGo.transform.SetParent(go.transform, false);
                RectTransform irt = icoGo.GetComponent<RectTransform>();
                irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
                irt.pivot = new Vector2(0f, 0.5f);
                float iconSz = Mathf.Clamp(prefHeight * 0.40f, 22f, 36f);
                irt.sizeDelta = new Vector2(iconSz, iconSz);
                irt.anchoredPosition = new Vector2(20f, 3f);
                Image iimg = icoGo.GetComponent<Image>();
                iimg.sprite = leftIcon;
                iimg.preserveAspect = true;
                iimg.color = textColor == Color.white ? Color.white : ColTextDark;
                leftPad = iconSz + 26f;
            }

            TMP_Text txt = CreateTmp("Label", go.transform, font, label, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            StretchFull(txt.rectTransform, leftPad, 14f, 8f, 12f);
            if (textColor == Color.white)
            {
                txt.outlineWidth = 0.16f;
                txt.outlineColor = new Color32(48, 26, 12, 220);
            }
            else
            {
                Shadow ts = txt.gameObject.AddComponent<Shadow>();
                ts.effectColor = new Color(1f, 0.96f, 0.80f, 0.55f);
                ts.effectDistance = new Vector2(0f, -2f);
            }
            return btn;
        }

        private static InputField CreateSearchInput(Transform parent, Sprite bgSpr, Vector2 anchoredPos, Vector2 size)
        {
            GameObject go = CreateSlicedPanel("Input_Search", parent, bgSpr, ColCream, size);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = anchoredPos;

            GameObject textGo = new GameObject("Text", typeof(RectTransform), typeof(Text));
            textGo.transform.SetParent(go.transform, false);
            StretchFull(textGo.GetComponent<RectTransform>(), 16f, 14f, 6f, 6f);
            Text txt = textGo.GetComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 20;
            txt.color = ColTextDark;
            txt.alignment = TextAnchor.MiddleLeft;
            txt.supportRichText = false;

            GameObject phGo = new GameObject("Placeholder", typeof(RectTransform), typeof(Text));
            phGo.transform.SetParent(go.transform, false);
            StretchFull(phGo.GetComponent<RectTransform>(), 16f, 14f, 6f, 6f);
            Text ph = phGo.GetComponent<Text>();
            ph.font = txt.font;
            ph.fontSize = 19;
            ph.fontStyle = FontStyle.Italic;
            ph.color = new Color(0.50f, 0.38f, 0.28f, 0.8f);
            ph.alignment = TextAnchor.MiddleLeft;
            ph.text = "Procurar sala ou mapa...";

            InputField input = go.AddComponent<InputField>();
            input.textComponent = txt;
            input.placeholder = ph;
            return input;
        }

        private static Toggle CreateLabeledToggle(Transform parent, Sprite boxSpr, TMP_FontAsset font, string label, Vector2 anchoredPos, float width, bool defaultOn)
        {
            GameObject go = new GameObject($"Toggle_{label}", typeof(RectTransform), typeof(Toggle));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.sizeDelta = new Vector2(width, 44f);
            rt.anchoredPosition = anchoredPos;

            GameObject bg = CreateSlicedPanel("Box", go.transform, boxSpr, ColCream, new Vector2(32f, 32f));
            RectTransform bgrt = bg.GetComponent<RectTransform>();
            bgrt.anchorMin = bgrt.anchorMax = new Vector2(0f, 0.5f);
            bgrt.pivot = new Vector2(0f, 0.5f);
            bgrt.anchoredPosition = Vector2.zero;

            GameObject chk = CreateSlicedPanel("Checkmark", bg.transform, boxSpr, ColGreen, Vector2.zero);
            StretchFull(chk.GetComponent<RectTransform>(), 5f, 5f, 5f, 5f);

            TMP_Text lbl = CreateTmp("Label", go.transform, font, label, 18f, FontStyles.Bold, ColCream, TextAlignmentOptions.MidlineLeft);
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            lbl.rectTransform.offsetMin = new Vector2(40f, 0f);
            lbl.rectTransform.offsetMax = Vector2.zero;

            Toggle tog = go.GetComponent<Toggle>();
            tog.targetGraphic = bg.GetComponent<Image>();
            tog.graphic = chk.GetComponent<Image>();
            tog.isOn = defaultOn;
            return tog;
        }

        private static void CreateHeaderCell(Transform parent, TMP_FontAsset font, string title, float width, TextAlignmentOptions align)
        {
            GameObject go = new GameObject($"Hdr_{title}", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredWidth = width;
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = title;
            t.fontSize = 16f;
            t.enableAutoSizing = true;
            t.fontSizeMin = 12f;
            t.fontSizeMax = 16f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.fontStyle = FontStyles.Bold;
            t.alignment = align;
            t.color = ColCream;
        }

        private static GameObject CreateTabContainer(string name, Transform parent, float spacing = 14f)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            StretchFull(go.GetComponent<RectTransform>());
            VerticalLayoutGroup vlg = go.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = spacing;
            vlg.padding = new RectOffset(0, 0, 4, 4);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            return go;
        }

        private static GameObject CreateSettingsRowBase(Transform parent, Sprite rowSpr, TMP_FontAsset font, string label, float rowHeight = 70f)
        {
            GameObject row = CreateSlicedPanel($"Row_{label}", parent, rowSpr, ColCream, new Vector2(0f, rowHeight));
            row.AddComponent<LayoutElement>().preferredHeight = rowHeight;

            TMP_Text lbl = CreateTmp("Title", row.transform, font, label, rowHeight < 65f ? 21f : 22f, FontStyles.Bold, ColTextDark, TextAlignmentOptions.MidlineLeft);
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(0.48f, 1f);
            lbl.rectTransform.offsetMin = new Vector2(24f, 0f);
            lbl.rectTransform.offsetMax = Vector2.zero;
            return row;
        }

        private static TMP_InputField CreateTextInputRow(Transform parent, ThemeSprites sp, TMP_FontAsset font, string label, string defaultVal, int charLimit, float rowHeight = 62f)
        {
            GameObject row = CreateSettingsRowBase(parent, sp.softRow, font, label, rowHeight);

            // Warm stitched input field box on right side
            GameObject fieldGo = CreateSlicedPanel("Input_PlayerName", row.transform, sp.softRow, new Color(0.92f, 0.86f, 0.75f, 1f), new Vector2(350f, rowHeight - 18f));
            RectTransform frt = fieldGo.GetComponent<RectTransform>();
            frt.anchorMin = frt.anchorMax = new Vector2(1f, 0.5f);
            frt.pivot = new Vector2(1f, 0.5f);
            frt.anchoredPosition = new Vector2(-22f, 0f);

            GameObject textArea = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
            textArea.transform.SetParent(fieldGo.transform, false);
            StretchFull(textArea.GetComponent<RectTransform>(), 14f, 14f, 4f, 4f);

            TMP_Text ph = CreateTmp("Placeholder", textArea.transform, font, defaultVal, 20f, FontStyles.Italic, new Color(0.50f, 0.38f, 0.28f, 0.72f), TextAlignmentOptions.MidlineLeft);
            StretchFull(ph.rectTransform);

            TMP_Text txt = CreateTmp("Text", textArea.transform, font, defaultVal, 21f, FontStyles.Bold, ColTextDark, TextAlignmentOptions.MidlineLeft);
            StretchFull(txt.rectTransform);

            TMP_InputField input = fieldGo.AddComponent<TMP_InputField>();
            input.textViewport = textArea.GetComponent<RectTransform>();
            input.textComponent = txt;
            input.placeholder = ph;
            input.characterLimit = charLimit;
            input.text = defaultVal;
            input.caretColor = ColTextDark;
            input.selectionColor = new Color(0.96f, 0.74f, 0.18f, 0.45f);
            return input;
        }

        private static Slider CreateSliderRow(Transform parent, ThemeSprites sp, TMP_FontAsset font, string label, float defaultVal, out TMP_Text valueLbl, float rowHeight = 70f)
        {
            GameObject row = CreateSettingsRowBase(parent, sp.softRow, font, label, rowHeight);

            GameObject slGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
            slGo.transform.SetParent(row.transform, false);
            RectTransform srt = slGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0.48f, 0.5f);
            srt.anchorMax = new Vector2(0.86f, 0.5f);
            srt.sizeDelta = new Vector2(0f, 24f);
            srt.anchoredPosition = Vector2.zero;

            GameObject bg = CreateSlicedPanel("Background", slGo.transform, sp.softRow, new Color(0.76f, 0.67f, 0.56f, 1f), Vector2.zero);
            StretchFull(bg.GetComponent<RectTransform>());

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(slGo.transform, false);
            StretchFull(fillArea.GetComponent<RectTransform>(), 4f, 4f, 3f, 3f);

            GameObject fill = CreateSlicedPanel("Fill", fillArea.transform, sp.softRow, ColYellow, Vector2.zero);
            StretchFull(fill.GetComponent<RectTransform>());

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(slGo.transform, false);
            StretchFull(handleArea.GetComponent<RectTransform>(), 12f, 12f, 0f, 0f);

            GameObject handle = CreateSlicedPanel("Handle", handleArea.transform, sp.button, ColYellow, new Vector2(32f, 36f));

            Slider sl = slGo.GetComponent<Slider>();
            sl.fillRect = fill.GetComponent<RectTransform>();
            sl.handleRect = handle.GetComponent<RectTransform>();
            sl.targetGraphic = handle.GetComponent<Image>();
            sl.minValue = 0f;
            sl.maxValue = 1f;
            sl.value = defaultVal;

            valueLbl = CreateTmp("PctValue", row.transform, font, $"{Mathf.RoundToInt(defaultVal * 100f)}%", 22f, FontStyles.Bold, ColTextDark, TextAlignmentOptions.Center);
            valueLbl.rectTransform.anchorMin = new Vector2(0.87f, 0f);
            valueLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            valueLbl.rectTransform.offsetMin = Vector2.zero;
            valueLbl.rectTransform.offsetMax = new Vector2(-16f, 0f);
            return sl;
        }

        private static Toggle CreateToggleRow(Transform parent, ThemeSprites sp, TMP_FontAsset font, string label, bool defaultOn, float rowHeight = 70f)
        {
            GameObject row = CreateSettingsRowBase(parent, sp.softRow, font, label, rowHeight);

            GameObject togGo = new GameObject("ToggleSwitch", typeof(RectTransform), typeof(Toggle));
            togGo.transform.SetParent(row.transform, false);
            RectTransform rt = togGo.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(120f, 42f);
            rt.anchoredPosition = new Vector2(-24f, 0f);

            GameObject track = CreateSlicedPanel("Track", togGo.transform, sp.softRow, new Color(0.75f, 0.66f, 0.56f, 1f), Vector2.zero);
            StretchFull(track.GetComponent<RectTransform>());

            GameObject onPill = CreateSlicedPanel("OnPill", track.transform, sp.softRow, ColGreen, Vector2.zero);
            StretchFull(onPill.GetComponent<RectTransform>(), 3f, 3f, 3f, 3f);

            TMP_Text onTxt = CreateTmp("OnLabel", onPill.transform, font, "ATIVADO", 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(onTxt.rectTransform);

            Toggle t = togGo.GetComponent<Toggle>();
            t.targetGraphic = track.GetComponent<Image>();
            t.graphic = onPill.GetComponent<Image>();
            t.isOn = defaultOn;
            return t;
        }

        private static TMP_Text CreateCycleRow(Transform parent, ThemeSprites sp, TMP_FontAsset font, string label, string defaultValue, AudioSource sfx, Action<int> _, UnityAction<int> persistentCycle, float rowHeight = 70f)
        {
            GameObject row = CreateSettingsRowBase(parent, sp.softRow, font, label, rowHeight);

            Button btnL = CreatePlushButton("Btn_Prev", row.transform, sp.button, font, "<", ColYellow, ColTextDark, 44f, 22f, sfx, null);
            UnityEventTools.AddIntPersistentListener(btnL.onClick, persistentCycle, -1);
            RectTransform lrt = btnL.GetComponent<RectTransform>();
            lrt.anchorMin = lrt.anchorMax = new Vector2(1f, 0.5f);
            lrt.pivot = new Vector2(1f, 0.5f);
            lrt.sizeDelta = new Vector2(46f, 44f);
            lrt.anchoredPosition = new Vector2(-326f, 0f);

            TMP_Text val = CreateTmp("CycleValue", row.transform, font, defaultValue, 20f, FontStyles.Bold, ColTextDark, TextAlignmentOptions.Center);
            val.rectTransform.anchorMin = val.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            val.rectTransform.pivot = new Vector2(1f, 0.5f);
            val.rectTransform.sizeDelta = new Vector2(246f, 44f);
            val.rectTransform.anchoredPosition = new Vector2(-74f, 0f);

            Button btnR = CreatePlushButton("Btn_Next", row.transform, sp.button, font, ">", ColYellow, ColTextDark, 44f, 22f, sfx, null);
            UnityEventTools.AddIntPersistentListener(btnR.onClick, persistentCycle, 1);
            RectTransform rrt = btnR.GetComponent<RectTransform>();
            rrt.anchorMin = rrt.anchorMax = new Vector2(1f, 0.5f);
            rrt.pivot = new Vector2(1f, 0.5f);
            rrt.sizeDelta = new Vector2(46f, 44f);
            rrt.anchoredPosition = new Vector2(-22f, 0f);

            return val;
        }

        private static void CreateInfoRow(Transform parent, ThemeSprites sp, TMP_FontAsset font, string label, string bindingText)
        {
            GameObject row = CreateSettingsRowBase(parent, sp.softRow, font, label);
            TMP_Text val = CreateTmp("BindingVal", row.transform, font, bindingText, 20f, FontStyles.Bold, ColBlue, TextAlignmentOptions.MidlineRight);
            val.rectTransform.anchorMin = new Vector2(0.45f, 0f);
            val.rectTransform.anchorMax = new Vector2(1f, 1f);
            val.rectTransform.offsetMin = Vector2.zero;
            val.rectTransform.offsetMax = new Vector2(-24f, 0f);
        }

        private static TMP_Text CreateTmp(string name, Transform parent, TMP_FontAsset font, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = style;
            t.color = color;
            t.alignment = align;
            return t;
        }

        private static void StretchFull(RectTransform rt, float left = 0f, float right = 0f, float bottom = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void EnsureEventSystem()
        {
            EventSystem es = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                GameObject esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                es = esGo.GetComponent<EventSystem>();
            }
            else if (es.GetComponent<InputSystemUIInputModule>() == null)
            {
                var legacy = es.GetComponent<StandaloneInputModule>();
                if (legacy != null) UnityEngine.Object.DestroyImmediate(legacy);
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private static AudioSource EnsureMenuAudio()
        {
            GameObject go = GameObject.Find("MenuAudio");
            if (go == null) go = new GameObject("MenuAudio", typeof(AudioSource));
            AudioSource src = go.GetComponent<AudioSource>() ?? go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            return src;
        }

        private static void DestroyIfExists(string name)
        {
            GameObject go = GameObject.Find(name);
            if (go != null) UnityEngine.Object.DestroyImmediate(go);
        }

        private static Transform FindDeep(Transform root, string exactName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, exactName, StringComparison.Ordinal)) return t;
            }
            return null;
        }
    }
}

