#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using PlushWorld.Combat;
using PlushWorld.Core;
using PlushWorld.Health;
using PlushWorld.Input;
using PlushWorld.Lobby;
using PlushWorld.Maps;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;

namespace PlushWorld.Editor.SetupModules
{
    /// <summary>
    /// Integrates the 4 Gira-parity sculpted & fur-baked plushie characters (Bento_Bear,
    /// Dino_Rex, Pipoca_Bunny, Tico_Elephant) and all 5 uniform 512x512 transparent Vestiário
    /// icons (including Gira!) into Unity (URP), replicating Gira's exact 14-bone T-Pose
    /// Active Ragdoll, GiraStats.asset, physics, combat, grab, fall damage & networking
    /// WITHOUT altering Gira's existing prefabs or materials.
    /// </summary>
    internal static class CharactersSetupModule
    {
        private const string CharactersModelDir = "Assets/Models/Characters";
        private const string CharactersTexDir = "Assets/Models/Characters/Textures";
        private const string CharactersPrefabDir = "Assets/Prefabs/Characters";
        private const string CharactersMatDir = "Assets/Materials/Characters";
        private const string CharacterIconsDir = "Assets/Textures/UI/Characters";
        private const string ResourcesDir = "Assets/Resources";

        private const string GiraLocalPrefabPath = "Assets/Prefabs/Characters/Gira_ActiveRagdoll.prefab";
        private const string GiraNetPrefabPath = "Assets/Prefabs/Characters/NetworkGira_ActiveRagdoll.prefab";

        private const string GiraStatsPath = "Assets/Config/GiraStats.asset";
        private const string PlushPhysMatPath = "Assets/Physics/PlushPhysics.asset";
        private const string InputActionsPath = "Assets/Input/PlushControls.inputactions";
        private const string AttacksDir = "Assets/Config/Attacks";
        private const string NetworkPrefabsListPath = "Assets/Config/PlushNetworkPrefabs.asset";
        private const string CatalogAssetPath = "Assets/Resources/PlushCharacterCatalog.asset";
        private const string LobbyScenePath = "Assets/Scenes/Lobby.unity";

        private struct CharacterSpec
        {
            public string id;
            public string displayName;
            public string speciesLabel;
            public string fbxFileName;
            public string furTexFileName;
            public Color uiAccentColor;
            public Color identityUiColor;
            public string[] secondaryBoneNames;
        }

        private static readonly CharacterSpec[] NewCharacters =
        {
            new CharacterSpec
            {
                id = "bento",
                displayName = "Bento",
                speciesLabel = "Urso",
                fbxFileName = "Bento_Bear.fbx",
                furTexFileName = "Tex_Bento_Fur.png",
                uiAccentColor = new Color(0.88f, 0.70f, 0.54f, 1f),
                identityUiColor = new Color(0.76f, 0.48f, 0.28f, 1f),
                secondaryBoneNames = new[] { "Ear_L_01", "Ear_R_01" }
            },
            new CharacterSpec
            {
                id = "dino",
                displayName = "Dino",
                speciesLabel = "Dinossauro",
                fbxFileName = "Dino_Rex.fbx",
                furTexFileName = "Tex_Dino_Fur.png",
                uiAccentColor = new Color(0.60f, 0.86f, 0.60f, 1f),
                identityUiColor = new Color(0.32f, 0.68f, 0.34f, 1f),
                secondaryBoneNames = new[] { "Tail_02", "Tail_03" }
            },
            new CharacterSpec
            {
                id = "pipoca",
                displayName = "Pipoca",
                speciesLabel = "Coelho",
                fbxFileName = "Pipoca_Bunny.fbx",
                furTexFileName = "Tex_Pipoca_Fur.png",
                uiAccentColor = new Color(0.97f, 0.80f, 0.86f, 1f),
                identityUiColor = new Color(0.95f, 0.56f, 0.70f, 1f),
                secondaryBoneNames = new[] { "Ear_L_01", "Ear_L_02", "Ear_R_01", "Ear_R_02" }
            },
            new CharacterSpec
            {
                id = "tico",
                displayName = "Tico",
                speciesLabel = "Elefante",
                fbxFileName = "Tico_Elephant.fbx",
                furTexFileName = "Tex_Tico_Fur.png",
                uiAccentColor = new Color(0.70f, 0.80f, 0.91f, 1f),
                identityUiColor = new Color(0.46f, 0.60f, 0.78f, 1f),
                secondaryBoneNames = new[] { "Ear_L_01", "Ear_L_02", "Ear_R_01", "Ear_R_02", "Trunk_01", "Trunk_02", "Tail_02" }
            }
        };

        private struct BoneSetupConfig
        {
            public BodyPartType partType;
            public string boneName;
            public string parentBoneName;
            public string aimChildBoneName;
            public float mass;
            public float radius;
            public float fallbackLength;
            public bool useSphere;
            public bool isStrikeBone;
            public Vector3 swingLimits;
            public float springMultiplier;
        }

        // EXACT 14-bone Gira_Armature mapping, masses, colliders, swing limits & springs (100% parity with Gira!)
        private static readonly BoneSetupConfig[] GiraExactBoneConfigs =
        {
            new BoneSetupConfig { partType = BodyPartType.Hips,      boneName = "Hips",       parentBoneName = null,         aimChildBoneName = "Spine",      mass = 5.0f,  radius = 0.19f, fallbackLength = 0.14f, useSphere = true,  isStrikeBone = false, swingLimits = Vector3.zero,              springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.Spine,     boneName = "Spine",      parentBoneName = "Hips",       aimChildBoneName = "Chest",      mass = 2.0f,  radius = 0.21f, fallbackLength = 0.16f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-28, 28, 22),  springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.Chest,     boneName = "Chest",      parentBoneName = "Spine",      aimChildBoneName = "Neck",       mass = 1.8f,  radius = 0.20f, fallbackLength = 0.21f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-32, 32, 24),  springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.Neck,      boneName = "Neck",       parentBoneName = "Chest",      aimChildBoneName = "Head",       mass = 0.5f,  radius = 0.12f, fallbackLength = 0.10f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-40, 40, 28),  springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.Head,      boneName = "Head",       parentBoneName = "Neck",       aimChildBoneName = null,         mass = 0.8f,  radius = 0.24f, fallbackLength = 0.42f, useSphere = true,  isStrikeBone = true,  swingLimits = new Vector3(-48, 48, 32),  springMultiplier = 1.15f },
            new BoneSetupConfig { partType = BodyPartType.UpperArmL, boneName = "UpperArm.L", parentBoneName = "Chest",      aimChildBoneName = "LowerArm.L", mass = 0.45f, radius = 0.08f, fallbackLength = 0.16f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-115, 115, 95), springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.LowerArmL, boneName = "LowerArm.L", parentBoneName = "UpperArm.L", aimChildBoneName = null,         mass = 0.40f, radius = 0.08f, fallbackLength = 0.16f, useSphere = false, isStrikeBone = true,  swingLimits = new Vector3(-100, 100, 55), springMultiplier = 0.95f },
            new BoneSetupConfig { partType = BodyPartType.UpperArmR, boneName = "UpperArm.R", parentBoneName = "Chest",      aimChildBoneName = "LowerArm.R", mass = 0.45f, radius = 0.08f, fallbackLength = 0.16f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-115, 115, 95), springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.LowerArmR, boneName = "LowerArm.R", parentBoneName = "UpperArm.R", aimChildBoneName = null,         mass = 0.40f, radius = 0.08f, fallbackLength = 0.16f, useSphere = false, isStrikeBone = true,  swingLimits = new Vector3(-100, 100, 55), springMultiplier = 0.95f },
            new BoneSetupConfig { partType = BodyPartType.UpperLegL, boneName = "UpperLeg.L", parentBoneName = "Hips",       aimChildBoneName = "LowerLeg.L", mass = 1.2f,  radius = 0.10f, fallbackLength = 0.12f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-90, 90, 38),  springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.LowerLegL, boneName = "LowerLeg.L", parentBoneName = "UpperLeg.L", aimChildBoneName = null,         mass = 1.0f,  radius = 0.095f,fallbackLength = 0.11f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-95, 95, 25),  springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.UpperLegR, boneName = "UpperLeg.R", parentBoneName = "Hips",       aimChildBoneName = "LowerLeg.R", mass = 1.2f,  radius = 0.10f, fallbackLength = 0.12f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-90, 90, 38),  springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.LowerLegR, boneName = "LowerLeg.R", parentBoneName = "UpperLeg.R", aimChildBoneName = null,         mass = 1.0f,  radius = 0.095f,fallbackLength = 0.11f, useSphere = false, isStrikeBone = true,  swingLimits = new Vector3(-95, 95, 25),  springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.Tail,      boneName = "Tail",       parentBoneName = "Hips",       aimChildBoneName = "Tail_02",    mass = 0.15f, radius = 0.045f,fallbackLength = 0.16f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-55, 55, 55),  springMultiplier = 1.0f },
        };

        public static void IntegrateAllCharacters()
        {
            EnsureFolder(CharactersPrefabDir);
            EnsureFolder(CharactersMatDir);
            EnsureFolder(CharacterIconsDir);
            EnsureFolder(ResourcesDir);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Configure ALL 5 transparent 512x512 character icons as Sprite (2D and UI) with Alpha Is Transparency!
            Sprite giraSprite   = ConfigureCharacterIconSprite($"{CharacterIconsDir}/Icon_Gira.png");
            Sprite bentoSprite  = ConfigureCharacterIconSprite($"{CharacterIconsDir}/Icon_Bento.png");
            Sprite dinoSprite   = ConfigureCharacterIconSprite($"{CharacterIconsDir}/Icon_Dino.png");
            Sprite pipocaSprite = ConfigureCharacterIconSprite($"{CharacterIconsDir}/Icon_Pipoca.png");
            Sprite ticoSprite   = ConfigureCharacterIconSprite($"{CharacterIconsDir}/Icon_Tico.png");

            Dictionary<string, Sprite> iconMap = new Dictionary<string, Sprite>
            {
                { "gira", giraSprite },
                { "bento", bentoSprite },
                { "dino", dinoSprite },
                { "pipoca", pipocaSprite },
                { "tico", ticoSprite },
            };

            // Reuse GiraStats.asset DIRECTLY since all 4 new animals share Gira's exact T-Pose & Hips height!
            PlushStatsSO giraStats = AssetDatabase.LoadAssetAtPath<PlushStatsSO>(GiraStatsPath);
            PhysicsMaterial plushPhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(PlushPhysMatPath);
            InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            AttackDataSO punchLeft = AssetDatabase.LoadAssetAtPath<AttackDataSO>($"{AttacksDir}/Attack_PunchLeft.asset");
            AttackDataSO punchRight = AssetDatabase.LoadAssetAtPath<AttackDataSO>($"{AttacksDir}/Attack_PunchRight.asset");
            AttackDataSO kick = AssetDatabase.LoadAssetAtPath<AttackDataSO>($"{AttacksDir}/Attack_Kick.asset");
            AttackDataSO headbutt = AssetDatabase.LoadAssetAtPath<AttackDataSO>($"{AttacksDir}/Attack_Headbutt.asset");

            GameObject giraLocal = AssetDatabase.LoadAssetAtPath<GameObject>(GiraLocalPrefabPath);
            GameObject giraNet = AssetDatabase.LoadAssetAtPath<GameObject>(GiraNetPrefabPath);

            List<PlushCharacterCatalog.CharacterEntry> catalogEntries = new List<PlushCharacterCatalog.CharacterEntry>
            {
                new PlushCharacterCatalog.CharacterEntry
                {
                    id = "gira",
                    displayName = "Gira",
                    speciesLabel = "Girafa",
                    cardAccentColor = new Color(1.00f, 0.86f, 0.42f, 1f),
                    portraitSprite = giraSprite,
                    localPrefab = giraLocal,
                    networkPrefab = giraNet
                }
            };

            List<GameObject> newNetworkPrefabs = new List<GameObject>();

            foreach (CharacterSpec spec in NewCharacters)
            {
                string fbxPath = $"{CharactersModelDir}/{spec.fbxFileName}";
                string texPath = $"{CharactersTexDir}/{spec.furTexFileName}";
                ConfigureFbxImporterLikeGira(fbxPath);
                Material urpFurMat = EnsureGiraParityFurMaterial(spec.displayName, texPath);

                GameObject localPrefab = BuildPlayableCharacterPrefab(
                    spec, fbxPath, urpFurMat, giraStats, plushPhys, inputAsset, punchLeft, punchRight, kick, headbutt);
                GameObject netPrefab = BuildNetworkCharacterPrefab(spec, localPrefab);

                catalogEntries.Add(new PlushCharacterCatalog.CharacterEntry
                {
                    id = spec.id,
                    displayName = spec.displayName,
                    speciesLabel = spec.speciesLabel,
                    cardAccentColor = spec.uiAccentColor,
                    portraitSprite = iconMap[spec.id],
                    localPrefab = localPrefab,
                    networkPrefab = netPrefab
                });

                if (netPrefab != null) newNetworkPrefabs.Add(netPrefab);
            }

            SaveCharacterCatalog(catalogEntries.ToArray());
            RegisterNetworkPrefabs(newNetworkPrefabs);
            UpdateLobbyWardrobeGiraIconFallback(giraSprite);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            PlushCharacterCatalog.ClearCache();

            Debug.Log("[CharacterIntegrator] Updated all 4 Gira-parity characters (baked plush fur + T-Pose + GiraStats) and all 5 uniform 512x512 transparent Vestiário icons! Gira prefab untouched.");
        }

        private static Sprite ConfigureCharacterIconSprite(string pngPath)
        {
            if (!File.Exists(Path.GetFullPath(pngPath)))
            {
                Debug.LogWarning($"[CharacterIntegrator] Icon PNG missing at {pngPath}");
                return null;
            }

            AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter ti = AssetImporter.GetAtPath(pngPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(pngPath);
        }

        private static void ConfigureFbxImporterLikeGira(string fbxPath)
        {
            ModelImporter imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (imp == null)
            {
                throw new FileNotFoundException($"Character FBX not found at {fbxPath}");
            }

            bool dirty = false;
            if (imp.animationType != ModelImporterAnimationType.Generic) { imp.animationType = ModelImporterAnimationType.Generic; dirty = true; }
            if (!Mathf.Approximately(imp.globalScale, 1f)) { imp.globalScale = 1f; dirty = true; }
            if (!imp.useFileScale) { imp.useFileScale = true; dirty = true; }
            if (imp.materialImportMode != ModelImporterMaterialImportMode.ImportViaMaterialDescription)
            {
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                dirty = true;
            }
            // Smooth calculated normals (60 deg) + Standard 4-bone skin weights -> ZERO broken creases in armpits/belly!
            if (imp.importNormals != ModelImporterNormals.Calculate) { imp.importNormals = ModelImporterNormals.Calculate; dirty = true; }
            if (!Mathf.Approximately(imp.normalSmoothingAngle, 60f)) { imp.normalSmoothingAngle = 60f; dirty = true; }
            if (imp.skinWeights != ModelImporterSkinWeights.Standard) { imp.skinWeights = ModelImporterSkinWeights.Standard; dirty = true; }
            if (imp.importCameras) { imp.importCameras = false; dirty = true; }
            if (imp.importLights) { imp.importLights = false; dirty = true; }

            if (dirty) imp.SaveAndReimport();
        }

        private static Material EnsureGiraParityFurMaterial(string charName, string furTexPath)
        {
            AssetDatabase.ImportAsset(furTexPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter ti = AssetImporter.GetAtPath(furTexPath) as TextureImporter;
            if (ti != null)
            {
                ti.sRGBTexture = true;
                ti.maxTextureSize = 2048;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Bilinear;
                ti.anisoLevel = 4;
                ti.SaveAndReimport();
            }

            Texture2D furTex = AssetDatabase.LoadAssetAtPath<Texture2D>(furTexPath);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            string matPath = $"{CharactersMatDir}/{charName}_URP.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            // Ultra-soft matte plush fleece settings (matching Gira, ZERO plastic glare!)
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", furTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", furTex);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 0f);
            mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 0f);
            mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
            mat.DisableKeyword("_NORMALMAP");
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildPlayableCharacterPrefab(
            CharacterSpec spec,
            string fbxPath,
            Material urpFurMat,
            PlushStatsSO stats,
            PhysicsMaterial physMat,
            InputActionAsset inputAsset,
            AttackDataSO punchLeft,
            AttackDataSO punchRight,
            AttackDataSO kick,
            AttackDataSO headbutt)
        {
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null)
            {
                throw new FileNotFoundException($"Could not load FBX asset at {fbxPath}");
            }

            int playerLayer = LayerMask.NameToLayer("Player1");
            if (playerLayer < 0) playerLayer = 8;

            GameObject root = new GameObject($"{spec.displayName}_ActiveRagdoll");
            root.layer = playerLayer;

            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            PrefabUtility.UnpackPrefabInstance(modelInstance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            List<Transform> fbxChildren = new List<Transform>();
            foreach (Transform child in modelInstance.transform) fbxChildren.Add(child);
            foreach (Transform child in fbxChildren) child.SetParent(root.transform, worldPositionStays: true);
            UnityEngine.Object.DestroyImmediate(modelInstance);

            SetLayerRecursive(root, playerLayer);

            SkinnedMeshRenderer smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null)
            {
                smr.sharedMaterial = urpFurMat;
                smr.updateWhenOffscreen = true;
            }

            Dictionary<string, Transform> boneMap = new Dictionary<string, Transform>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!boneMap.ContainsKey(t.name)) boneMap[t.name] = t;
            }

            Dictionary<string, Rigidbody> rbMap = new Dictionary<string, Rigidbody>();
            List<RagdollBone> ragdollBones = new List<RagdollBone>();
            Rigidbody hipsRb = null;
            ConfigurableJoint hipWorldJoint = null;

            foreach (BoneSetupConfig cfg in GiraExactBoneConfigs)
            {
                if (!boneMap.TryGetValue(cfg.boneName, out Transform boneTf))
                {
                    Debug.LogWarning($"[CharacterIntegrator] Expected Gira-parity bone '{cfg.boneName}' not found on {spec.displayName}.");
                    continue;
                }

                AddCalibratedCollider(boneTf, cfg, boneMap, physMat);

                Rigidbody rb = boneTf.gameObject.AddComponent<Rigidbody>();
                rb.mass = cfg.mass;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = cfg.isStrikeBone
                    ? CollisionDetectionMode.Continuous
                    : CollisionDetectionMode.Discrete;
#if UNITY_6000_0_OR_NEWER
                rb.linearDamping = cfg.partType == BodyPartType.Hips ? 0.5f : 0.25f;
                rb.angularDamping = cfg.partType == BodyPartType.Hips ? 1.5f : 1.0f;
#else
                rb.drag = cfg.partType == BodyPartType.Hips ? 0.5f : 0.25f;
                rb.angularDrag = cfg.partType == BodyPartType.Hips ? 1.5f : 1.0f;
#endif
                rbMap[cfg.boneName] = rb;

                ConfigurableJoint joint = boneTf.gameObject.AddComponent<ConfigurableJoint>();
                if (cfg.partType == BodyPartType.Hips)
                {
                    joint.connectedBody = null;
                    joint.configuredInWorldSpace = true;
                    joint.xMotion = ConfigurableJointMotion.Free;
                    joint.yMotion = ConfigurableJointMotion.Free;
                    joint.zMotion = ConfigurableJointMotion.Free;
                    joint.angularXMotion = ConfigurableJointMotion.Free;
                    joint.angularYMotion = ConfigurableJointMotion.Free;
                    joint.angularZMotion = ConfigurableJointMotion.Free;
                    joint.rotationDriveMode = RotationDriveMode.Slerp;
                    joint.enablePreprocessing = false;

                    hipsRb = rb;
                    hipWorldJoint = joint;
                }
                else
                {
                    if (!rbMap.TryGetValue(cfg.parentBoneName, out Rigidbody parentRb))
                    {
                        throw new InvalidOperationException($"Parent Rigidbody '{cfg.parentBoneName}' missing before '{cfg.boneName}' on {spec.displayName}.");
                    }

                    joint.connectedBody = parentRb;
                    joint.configuredInWorldSpace = false;
                    joint.xMotion = ConfigurableJointMotion.Locked;
                    joint.yMotion = ConfigurableJointMotion.Locked;
                    joint.zMotion = ConfigurableJointMotion.Locked;
                    joint.angularXMotion = ConfigurableJointMotion.Limited;
                    joint.angularYMotion = ConfigurableJointMotion.Limited;
                    joint.angularZMotion = ConfigurableJointMotion.Limited;

                    joint.lowAngularXLimit = new SoftJointLimit { limit = cfg.swingLimits.x };
                    joint.highAngularXLimit = new SoftJointLimit { limit = cfg.swingLimits.y };
                    joint.angularYLimit = new SoftJointLimit { limit = cfg.swingLimits.z };
                    joint.angularZLimit = new SoftJointLimit { limit = cfg.swingLimits.z };

                    joint.rotationDriveMode = RotationDriveMode.Slerp;
                    joint.enablePreprocessing = false;
                    joint.projectionMode = JointProjectionMode.PositionAndRotation;
                    joint.projectionDistance = 0.05f;
                    joint.projectionAngle = 5f;
                }

                RagdollBone rBone = boneTf.gameObject.AddComponent<RagdollBone>();
                rBone.Configure(cfg.partType, cfg.springMultiplier);
                ragdollBones.Add(rBone);

                if (cfg.isStrikeBone)
                {
                    boneTf.gameObject.AddComponent<HitboxDetector>();
                }
            }

            // Secondary bones (floppy ears, elephant trunk, dino tail tip): lightweight spring jiggle, ZERO colliders!
            if (spec.secondaryBoneNames != null && spec.secondaryBoneNames.Length > 0)
            {
                List<PlushSecondaryBoneJiggle.SecondaryBoneSpec> jiggleSpecs = new List<PlushSecondaryBoneJiggle.SecondaryBoneSpec>();
                foreach (string sbName in spec.secondaryBoneNames)
                {
                    if (!boneMap.TryGetValue(sbName, out Transform sbTf)) continue;
                    bool isTip = sbName.EndsWith("02") || sbName.EndsWith("03");
                    jiggleSpecs.Add(new PlushSecondaryBoneJiggle.SecondaryBoneSpec
                    {
                        bone = sbTf,
                        stiffness = isTip ? 11f : 16f,
                        damping = isTip ? 4.5f : 6.0f,
                        inertiaGain = isTip ? 2.4f : 1.6f,
                        maxAngleDegrees = isTip ? 28f : 18f
                    });
                }

                if (jiggleSpecs.Count > 0)
                {
                    PlushSecondaryBoneJiggle jiggle = root.AddComponent<PlushSecondaryBoneJiggle>();
                    jiggle.Configure(jiggleSpecs.ToArray());
                }
            }

            PlushInputHandler inputHandler = root.AddComponent<PlushInputHandler>();
            inputHandler.ConfigurePlayer(0, inputAsset);

            ActiveRagdollController ragdollCtrl = root.AddComponent<ActiveRagdollController>();
            ragdollCtrl.AssignSetupReferences(stats, hipsRb, hipWorldJoint, ragdollBones.ToArray());

            HealthSystem health = root.AddComponent<HealthSystem>();
            health.ConfigureIdentity($"{spec.displayName} P1", spec.identityUiColor);

            root.AddComponent<PlushDamageFlash>();
            root.AddComponent<PlushDizzyEffect>();

            CombatSystem combatSystem = root.AddComponent<CombatSystem>();
            combatSystem.AssignAttackAssets(punchLeft, punchRight, kick, headbutt);

            root.AddComponent<PlushImpactVFX>();

            GrabSystem grabSystem = root.AddComponent<GrabSystem>();
            int grabbableLayer = LayerMask.NameToLayer("Grabbable");
            int grabMask = (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11)
                         | (1 << 14) | (1 << 15) | (1 << 16) | (1 << 17)
                         | (1 << (grabbableLayer >= 0 ? grabbableLayer : 13));
            grabSystem.SetGrabLayers(grabMask);

            PlushLocomotion locomotion = root.AddComponent<PlushLocomotion>();
            int envLayer = LayerMask.NameToLayer("Environment");
            int defaultLayer = LayerMask.NameToLayer("Default");
            int groundMask = (1 << (defaultLayer >= 0 ? defaultLayer : 0))
                           | (envLayer >= 0 ? (1 << envLayer) : 0)
                           | (grabbableLayer >= 0 ? (1 << grabbableLayer) : 0);

            SerializedObject locoSo = new SerializedObject(locomotion);
            SerializedProperty maskProp = locoSo.FindProperty("groundLayers");
            if (maskProp != null)
            {
                maskProp.intValue = groundMask;
                locoSo.ApplyModifiedPropertiesWithoutUndo();
            }

            root.AddComponent<PlayerGrabController>();
            root.AddComponent<FallDamage>();

            string localPath = $"{CharactersPrefabDir}/{spec.displayName}_ActiveRagdoll.prefab";
            GameObject savedLocal = PrefabUtility.SaveAsPrefabAsset(root, localPath);
            UnityEngine.Object.DestroyImmediate(root);
            return savedLocal;
        }

        private static GameObject BuildNetworkCharacterPrefab(CharacterSpec spec, GameObject localPrefab)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(localPrefab);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = $"Network{spec.displayName}_ActiveRagdoll";

            if (instance.GetComponent<NetworkObject>() == null) instance.AddComponent<NetworkObject>();
            if (instance.GetComponent<NetworkPlushPlayer>() == null) instance.AddComponent<NetworkPlushPlayer>();
            if (instance.GetComponent<NetworkRagdollSync>() == null) instance.AddComponent<NetworkRagdollSync>();

            string netPath = $"{CharactersPrefabDir}/Network{spec.displayName}_ActiveRagdoll.prefab";
            GameObject savedNet = PrefabUtility.SaveAsPrefabAsset(instance, netPath);
            UnityEngine.Object.DestroyImmediate(instance);
            return savedNet;
        }

        private static void UpdateLobbyWardrobeGiraIconFallback(Sprite newTransparentGiraIcon)
        {
            if (newTransparentGiraIcon == null) return;
            Scene active = SceneManager.GetActiveScene();
            if (active.path != LobbyScenePath) return;

            LobbyWardrobeZone zone = UnityEngine.Object.FindFirstObjectByType<LobbyWardrobeZone>();
            if (zone != null)
            {
                SerializedObject so = new SerializedObject(zone);
                SerializedProperty prop = so.FindProperty("giraPortraitSprite");
                if (prop != null)
                {
                    prop.objectReferenceValue = newTransparentGiraIcon;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(zone);
                    EditorSceneManager.MarkSceneDirty(active);
                    EditorSceneManager.SaveScene(active, LobbyScenePath);
                }
            }
        }

        private static void SaveCharacterCatalog(PlushCharacterCatalog.CharacterEntry[] entries)
        {
            PlushCharacterCatalog catalog = AssetDatabase.LoadAssetAtPath<PlushCharacterCatalog>(CatalogAssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<PlushCharacterCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
            }

            catalog.SetEntries(entries);
            EditorUtility.SetDirty(catalog);
        }

        private static void RegisterNetworkPrefabs(List<GameObject> newNetPrefabs)
        {
            NetworkPrefabsList list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsListPath);
            if (list == null) return;

            foreach (GameObject prefab in newNetPrefabs)
            {
                if (prefab == null) continue;
                bool exists = false;
                foreach (NetworkPrefab existing in list.PrefabList)
                {
                    if (existing != null && existing.Prefab == prefab)
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                {
                    list.Add(new NetworkPrefab { Prefab = prefab });
                }
            }

            EditorUtility.SetDirty(list);
        }

        private static Collider AddCalibratedCollider(
            Transform boneTf,
            BoneSetupConfig cfg,
            Dictionary<string, Transform> boneMap,
            PhysicsMaterial physMat)
        {
            Vector3 localDir = Vector3.up;
            float length = cfg.fallbackLength;

            if (!string.IsNullOrEmpty(cfg.aimChildBoneName) && boneMap.TryGetValue(cfg.aimChildBoneName, out Transform childTf))
            {
                Vector3 deltaLocal = boneTf.InverseTransformPoint(childTf.position);
                if (deltaLocal.sqrMagnitude > 1e-5f)
                {
                    length = deltaLocal.magnitude;
                    localDir = deltaLocal.normalized;
                }
            }
            else if (cfg.partType == BodyPartType.Head)
            {
                localDir = boneTf.InverseTransformDirection(Vector3.up);
                length = cfg.fallbackLength;
            }
            else if (!string.IsNullOrEmpty(cfg.parentBoneName) && boneMap.TryGetValue(cfg.parentBoneName, out Transform parentTf))
            {
                Vector3 fromParent = boneTf.position - parentTf.position;
                Vector3 deltaLocal = boneTf.InverseTransformDirection(fromParent);
                if (deltaLocal.sqrMagnitude > 1e-5f)
                {
                    localDir = deltaLocal.normalized;
                }
            }

            if (cfg.useSphere)
            {
                SphereCollider sc = boneTf.gameObject.AddComponent<SphereCollider>();
                sc.radius = cfg.radius;
                sc.center = cfg.partType == BodyPartType.Head
                    ? localDir * (cfg.radius * 0.85f)
                    : localDir * (length * 0.35f);
                sc.sharedMaterial = physMat;
                return sc;
            }

            CapsuleCollider cc = boneTf.gameObject.AddComponent<CapsuleCollider>();
            cc.radius = cfg.radius;
            cc.height = Mathf.Max(cfg.radius * 2f + 0.02f, length + cfg.radius * 0.8f);
            cc.direction = GetClosestAxisIndex(localDir);
            cc.center = localDir * (length * 0.5f);
            cc.sharedMaterial = physMat;
            return cc;
        }

        private static int GetClosestAxisIndex(Vector3 localDir)
        {
            float ax = Mathf.Abs(localDir.x);
            float ay = Mathf.Abs(localDir.y);
            float az = Mathf.Abs(localDir.z);
            if (ax >= ay && ax >= az) return 0;
            if (ay >= ax && ay >= az) return 1;
            return 2;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursive(child.gameObject, layer);
            }
        }

        private static void EnsureFolder(string dir)
        {
            if (AssetDatabase.IsValidFolder(dir)) return;
            string parent = Path.GetDirectoryName(dir)?.Replace('\\', '/');
            string name = Path.GetFileName(dir);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            {
                EnsureFolder(parent);
            }
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
            {
                AssetDatabase.CreateFolder(parent, name);
            }
        }
    }
}
#endif

