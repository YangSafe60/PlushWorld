#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using PlushWorld.Camera;
using PlushWorld.Combat;
using PlushWorld.Core;
using PlushWorld.Health;
using PlushWorld.Input;
using PlushWorld.Lobby;
using PlushWorld.Maps;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;
using PlushWorld.UI;

namespace PlushWorld.EditorTools
{
    public static class PlushWorldSetupTool
    {
        private const string FbxPath = "Assets/Models/Gira/Gira.fbx";
        private const string TexturePath = "Assets/Models/Gira/Textures/Textura.jpeg";
        private const string InputActionsPath = "Assets/Input/PlushControls.inputactions";
        private const string UrpRendererPath = "Assets/Settings/PlushURPRenderer.asset";
        private const string UrpAssetPath = "Assets/Settings/PlushURPAsset.asset";

        private const string ConveyorTexPath = "Assets/Textures/ConveyorStripes.png";
        private const string HazardTexPath = "Assets/Textures/HazardStripes.png";
        private const string BlueTileTexPath = "Assets/Textures/BluePlayTile.png";
        private const string ConcreteTileTexPath = "Assets/Textures/ConcreteTile.png";
        private const string BeachBallTexPath = "Assets/Textures/BeachBallStripes.png";
        private const string OnlineArenaPreviewPath = "Assets/Textures/MapPreview_OnlineArena.png";
        private const string ToyBlocksPreviewPath = "Assets/Textures/MapPreview_ToyBlocks.png";
        private const string MapCarouselScreenMatPath = "Assets/Materials/MapCarouselScreen.mat";

        private const string GiraMaterialPath = "Assets/Materials/Gira_URP.mat";
        private const string GiraP2MaterialPath = "Assets/Materials/Gira_P2_URP.mat";
        private const string ArenaMaterialPath = "Assets/Materials/ArenaFloor_URP.mat";
        private const string FactoryFloorMaterialPath = "Assets/Materials/FactoryFloor_URP.mat";
        private const string WarningYellowMaterialPath = "Assets/Materials/WarningYellow_URP.mat";
        private const string IndustrialBlueMaterialPath = "Assets/Materials/IndustrialBlue_URP.mat";
        private const string SafetyOrangeMaterialPath = "Assets/Materials/SafetyOrange_URP.mat";
        private const string HostButtonRedMaterialPath = "Assets/Materials/HostButtonRed_URP.mat";
        private const string DropButtonYellowMaterialPath = "Assets/Materials/DropButtonYellow_URP.mat";
        private const string ConveyorMaterialPath = "Assets/Materials/ConveyorBelt_URP.mat";
        private const string DisplayPlasticMaterialPath = "Assets/Materials/DisplayPlastic_URP.mat";
        private const string EmissiveStripMaterialPath = "Assets/Materials/ShelfLightStrip_URP.mat";
        private const string CardboardMaterialPath = "Assets/Materials/CardboardBox_URP.mat";
        private const string GiantBallMaterialPath = "Assets/Materials/GiantBall_URP.mat";
        private const string FoamCyanMaterialPath = "Assets/Materials/FoamCyan_URP.mat";
        private const string FoamYellowMaterialPath = "Assets/Materials/FoamYellow_URP.mat";
        private const string FoamPinkMaterialPath = "Assets/Materials/FoamPink_URP.mat";
        private const string FoamMintMaterialPath = "Assets/Materials/FoamMint_URP.mat";
        private const string CreamWallMaterialPath = "Assets/Materials/CreamWall_URP.mat";
        private const string CoralTrimMaterialPath = "Assets/Materials/CoralTrim_URP.mat";
        private const string PipeGreyMaterialPath = "Assets/Materials/PipeGrey_URP.mat";
        private const string DarkScreenMaterialPath = "Assets/Materials/DarkScreen_URP.mat";
        private const string BlueTileMaterialPath = "Assets/Materials/BluePlayTile_URP.mat";
        private const string HazardMaterialPath = "Assets/Materials/HazardStripe_URP.mat";
        private const string TrampolineMatPath = "Assets/Materials/TrampolineSurface_URP.mat";
        private const string PurpleAccentMaterialPath = "Assets/Materials/PurpleAccent_URP.mat";
        private const string ObstacleMaterialPath = "Assets/Materials/ArenaObstacle_URP.mat";
        private const string TargetMaterialPath = "Assets/Materials/ArenaTarget_URP.mat";

        private const string PlushStatsPath = "Assets/Config/GiraStats.asset";
        private const string AttacksFolderPath = "Assets/Config/Attacks";
        private const string PlushPhysMatPath = "Assets/Physics/PlushPhysics.asset";
        private const string FactoryFloorPhysMatPath = "Assets/Physics/FactoryFloor_PhysMat.asset";
        private const string ConveyorPhysMatPath = "Assets/Physics/ConveyorBelt_PhysMat.asset";
        private const string FoamPitPhysMatPath = "Assets/Physics/FoamPit_PhysMat.asset";
        private const string CardboardPhysMatPath = "Assets/Physics/CardboardBox_PhysMat.asset";
        private const string GiantBallPhysMatPath = "Assets/Physics/GiantBall_PhysMat.asset";

        private const string PrefabPath = "Assets/Prefabs/Gira_ActiveRagdoll.prefab";
        private const string NetworkGiraPrefabPath = "Assets/Prefabs/NetworkGira_ActiveRagdoll.prefab";
        private const string NetworkCratePrefabPath = "Assets/Prefabs/NetworkPhysicsCrate.prefab";
        private const string NetworkBallPrefabPath = "Assets/Prefabs/NetworkGiantBall.prefab";
        private const string NetworkFoamCubePrefabPath = "Assets/Prefabs/NetworkFoamCube.prefab";
        private const string NetworkPrefabsListPath = "Assets/Config/PlushNetworkPrefabs.asset";

        private const string ScenePath = "Assets/Scenes/TestArena.unity";
        private const string OnlineScenePath = "Assets/Scenes/OnlineArena.unity";
        private const string ToyBlocksScenePath = "Assets/Scenes/OnlineArena_ToyBlocks.unity";
        private const string ClawMachineScenePath = "Assets/Scenes/Maps/Map_TheClawMachine.unity";
        private const string ClawMachinePreviewPath = "Assets/Textures/MapPreview_ClawMachine.png";
        private const string CurvedConveyorTexPath = "Assets/Textures/CurvedConveyor_Arrows.png";
        private const string CurvedConveyorMatPath = "Assets/Materials/ConveyorCurve_URP.mat";
        private const string LobbyScenePath = "Assets/Scenes/LobbyArena.unity";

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

        private static readonly BoneSetupConfig[] BoneConfigs =
        {
            new BoneSetupConfig { partType = BodyPartType.Hips,      boneName = "Hips",       parentBoneName = null,         aimChildBoneName = "Spine",      mass = 5.0f,  radius = 0.19f, fallbackLength = 0.14f, useSphere = true,  isStrikeBone = false, swingLimits = Vector3.zero,              springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.Spine,     boneName = "Spine",      parentBoneName = "Hips",       aimChildBoneName = "Chest",      mass = 2.0f,  radius = 0.21f, fallbackLength = 0.16f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-28, 28, 22),  springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.Chest,     boneName = "Chest",      parentBoneName = "Spine",      aimChildBoneName = "Neck",       mass = 1.8f,  radius = 0.20f, fallbackLength = 0.21f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-32, 32, 24),  springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.Neck,      boneName = "Neck",       parentBoneName = "Chest",      aimChildBoneName = "Head",       mass = 0.5f,  radius = 0.12f, fallbackLength = 0.21f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-40, 40, 28),  springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.Head,      boneName = "Head",       parentBoneName = "Neck",       aimChildBoneName = null,         mass = 0.8f,  radius = 0.25f, fallbackLength = 0.42f, useSphere = true,  isStrikeBone = true,  swingLimits = new Vector3(-48, 48, 32),  springMultiplier = 1.15f },
            new BoneSetupConfig { partType = BodyPartType.UpperArmL, boneName = "UpperArm.L", parentBoneName = "Chest",      aimChildBoneName = "LowerArm.L", mass = 0.45f, radius = 0.08f, fallbackLength = 0.16f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-115, 115, 95), springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.LowerArmL, boneName = "LowerArm.L", parentBoneName = "UpperArm.L", aimChildBoneName = null,         mass = 0.40f, radius = 0.08f, fallbackLength = 0.16f, useSphere = false, isStrikeBone = true,  swingLimits = new Vector3(-100, 100, 55), springMultiplier = 0.95f },
            new BoneSetupConfig { partType = BodyPartType.UpperArmR, boneName = "UpperArm.R", parentBoneName = "Chest",      aimChildBoneName = "LowerArm.R", mass = 0.45f, radius = 0.08f, fallbackLength = 0.16f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-115, 115, 95), springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.LowerArmR, boneName = "LowerArm.R", parentBoneName = "UpperArm.R", aimChildBoneName = null,         mass = 0.40f, radius = 0.08f, fallbackLength = 0.16f, useSphere = false, isStrikeBone = true,  swingLimits = new Vector3(-100, 100, 55), springMultiplier = 0.95f },
            new BoneSetupConfig { partType = BodyPartType.UpperLegL, boneName = "UpperLeg.L", parentBoneName = "Hips",       aimChildBoneName = "LowerLeg.L", mass = 1.2f,  radius = 0.10f, fallbackLength = 0.12f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-90, 90, 38),  springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.LowerLegL, boneName = "LowerLeg.L", parentBoneName = "UpperLeg.L", aimChildBoneName = null,         mass = 1.0f,  radius = 0.095f, fallbackLength = 0.11f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-95, 95, 25), springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.UpperLegR, boneName = "UpperLeg.R", parentBoneName = "Hips",       aimChildBoneName = "LowerLeg.R", mass = 1.2f,  radius = 0.10f, fallbackLength = 0.12f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-90, 90, 38),  springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.LowerLegR, boneName = "LowerLeg.R", parentBoneName = "UpperLeg.R", aimChildBoneName = null,         mass = 1.0f,  radius = 0.095f, fallbackLength = 0.11f, useSphere = false, isStrikeBone = true,  swingLimits = new Vector3(-95, 95, 25), springMultiplier = 1.0f },
            new BoneSetupConfig { partType = BodyPartType.Tail,      boneName = "Tail",       parentBoneName = "Hips",       aimChildBoneName = null,         mass = 0.15f, radius = 0.045f, fallbackLength = 0.24f, useSphere = false, isStrikeBone = false, swingLimits = new Vector3(-55, 55, 55), springMultiplier = 1.0f },
        };

        [MenuItem("PlushWorld/Setup Phase 1-4 (Local 2P Split-Screen Arena)")]
        public static void BuildPhase4Menu()
        {
            BuildInternal();
            Debug.Log("[PlushWorldSetupTool] Phase 1-4 local setup completed cleanly!");
        }

        [MenuItem("PlushWorld/Setup Phase 5 (Online Lobby + Arena, Max 8P)")]
        public static void BuildPhase5Menu()
        {
            BuildPhase5Internal();
            Debug.Log("[PlushWorldSetupTool] Phase 5 Plush Factory Lobby & Online Arena setup completed cleanly!");
        }

        public static void BuildPhase1Batch() => BuildPhase4Batch();
        public static void BuildPhase2Batch() => BuildPhase4Batch();
        public static void BuildPhase3Batch() => BuildPhase4Batch();

        public static void BuildPhase4Batch()
        {
            try
            {
                BuildInternal();
                Debug.Log("[PlushWorldSetupTool] Batch Phase 1-4 build SUCCEEDED.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlushWorldSetupTool] Batch Phase 1-4 build FAILED: {ex}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        public static void BuildPhase5Batch()
        {
            try
            {
                BuildPhase5Internal();
                Debug.Log("[PlushWorldSetupTool] Batch Phase 5 build SUCCEEDED.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlushWorldSetupTool] Batch Phase 5 build FAILED: {ex}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        private static void BuildInternal()
        {
            EnsureFolders();
            ConfigurePhysicsSettings();
            EnsureUrpPipeline();
            UpgradeImportedMaterialsToUrp();

            Material giraMat = EnsureUrpMaterial(GiraMaterialPath, TexturePath, Color.white, 0.15f);
            Material giraP2Mat = EnsureUrpMaterial(GiraP2MaterialPath, TexturePath, new Color(0.70f, 0.90f, 1.0f, 1f), 0.15f);
            Material floorMat = EnsureUrpMaterial(ArenaMaterialPath, null, new Color(0.76f, 0.80f, 0.84f, 1f), 0.2f);
            Material obstacleMat = EnsureUrpMaterial(ObstacleMaterialPath, null, new Color(0.92f, 0.58f, 0.30f, 1f), 0.25f);
            Material targetMat = EnsureUrpMaterial(TargetMaterialPath, null, new Color(0.35f, 0.68f, 0.90f, 1f), 0.3f);

            PlushStatsSO stats = EnsurePlushStats();
            AttackDataSO punchLeft = EnsureAttackData("Attack_PunchLeft.asset", AttackType.PunchLeft);
            AttackDataSO punchRight = EnsureAttackData("Attack_PunchRight.asset", AttackType.PunchRight);
            AttackDataSO kick = EnsureAttackData("Attack_Kick.asset", AttackType.Kick);
            AttackDataSO headbutt = EnsureAttackData("Attack_Headbutt.asset", AttackType.Headbutt);
            PhysicsMaterial plushPhysMat = EnsurePhysicsMaterial(PlushPhysMatPath, "PlushPhysics", 0.45f, 0.45f, 0.05f, PhysicsMaterialCombine.Average, PhysicsMaterialCombine.Minimum);

            GameObject prefab = BuildGiraPrefab(giraMat, stats, plushPhysMat, punchLeft, punchRight, kick, headbutt);
            BuildTestArenaScene(prefab, giraP2Mat, floorMat, obstacleMat, targetMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void BuildPhase5Internal()
        {
            EnsureFolders();
            ConfigurePhysicsSettings();
            EnsureUrpPipeline();
            UpgradeImportedMaterialsToUrp();

            Texture2D conveyorTex = EnsureConveyorTexture();
            Texture2D hazardTex = EnsureHazardStripeTexture();
            Texture2D blueTileTex = EnsureTiledFloorTexture(BlueTileTexPath, new Color32(94, 141, 174, 255), new Color32(74, 115, 146, 255));
            Texture2D concreteTileTex = EnsureTiledFloorTexture(ConcreteTileTexPath, new Color32(138, 144, 152, 255), new Color32(115, 121, 128, 255));
            Texture2D beachBallTex = EnsureBeachBallTexture();

            // STRICT RULE: Never alter or add procedural/normal maps to Gira's original material
            Material giraMat = EnsureUrpMaterial(GiraMaterialPath, TexturePath, Color.white, 0.15f);

            Material arenaFloorMat = EnsureUrpMaterial(ArenaMaterialPath, null, new Color(0.68f, 0.72f, 0.76f, 1f), 0.18f);
            Material factoryFloorMat = EnsureUrpMaterial(FactoryFloorMaterialPath, null, new Color(0.51f, 0.54f, 0.57f, 1f), 0.18f);
            Material blueTileMat = EnsureUrpMaterial(BlueTileMaterialPath, null, new Color(0.36f, 0.60f, 0.82f, 1f), 0.18f);

            Material hazardMat = EnsureUrpMaterial(HazardMaterialPath, HazardTexPath, Color.white, 0.18f);
            if (hazardTex != null)
            {
                hazardMat.mainTextureScale = new Vector2(4f, 1f);
                EditorUtility.SetDirty(hazardMat);
            }

            Material yellowMat = EnsureUrpMaterial(WarningYellowMaterialPath, null, new Color(0.91f, 0.67f, 0.18f, 1f), 0.22f);
            Material blueMat = EnsureUrpMaterial(IndustrialBlueMaterialPath, null, new Color(0.20f, 0.41f, 0.61f, 1f), 0.22f);
            Material orangeMat = EnsureUrpMaterial(SafetyOrangeMaterialPath, null, new Color(0.89f, 0.45f, 0.23f, 1f), 0.22f);
            Material creamWallMat = EnsureUrpMaterial(CreamWallMaterialPath, null, new Color(0.87f, 0.84f, 0.78f, 1f), 0.12f);
            Material coralTrimMat = EnsureUrpMaterial(CoralTrimMaterialPath, null, new Color(0.86f, 0.45f, 0.36f, 1f), 0.18f);
            Material pipeGreyMat = EnsureUrpMaterial(PipeGreyMaterialPath, null, new Color(0.44f, 0.46f, 0.50f, 1f), 0.25f);
            Material darkScreenMat = EnsureUrpMaterial(DarkScreenMaterialPath, null, new Color(0.14f, 0.16f, 0.19f, 1f), 0.20f);
            Material trampolineMat = EnsureUrpMaterial(TrampolineMatPath, null, new Color(0.20f, 0.22f, 0.26f, 1f), 0.20f);
            Material purpleMat = EnsureUrpMaterial(PurpleAccentMaterialPath, null, new Color(0.56f, 0.38f, 0.84f, 1f), 0.20f);
            Material hostBtnMat = EnsureUrpMaterial(HostButtonRedMaterialPath, null, new Color(0.88f, 0.18f, 0.18f, 1f), 0.25f, new Color(0.18f, 0.02f, 0.02f, 1f));
            Material dropBtnMat = EnsureUrpMaterial(DropButtonYellowMaterialPath, null, new Color(0.95f, 0.78f, 0.20f, 1f), 0.25f, new Color(0.14f, 0.10f, 0.02f, 1f));
            Material conveyorMat = EnsureUrpMaterial(ConveyorMaterialPath, null, Color.white, 0.18f);
            if (conveyorTex != null)
            {
                if (conveyorMat.HasProperty("_BaseMap")) conveyorMat.SetTexture("_BaseMap", conveyorTex);
                if (conveyorMat.HasProperty("_MainTex")) conveyorMat.SetTexture("_MainTex", conveyorTex);
                conveyorMat.mainTextureScale = new Vector2(1f, 4f);
                EditorUtility.SetDirty(conveyorMat);
            }

            Material plasticMat = EnsureTransparentPlasticMaterial();
            Material emissiveStripMat = EnsureUrpMaterial(EmissiveStripMaterialPath, null, Color.white, 0.15f, new Color(0.95f, 0.88f, 0.72f, 1f));
            Material cardboardMat = EnsureUrpMaterial(CardboardMaterialPath, null, new Color(0.73f, 0.56f, 0.36f, 1f), 0.14f);
            Material ballMat = EnsureUrpMaterial(GiantBallMaterialPath, BeachBallTexPath, Color.white, 0.35f);
            _ = blueTileTex;
            _ = concreteTileTex;
            _ = beachBallTex;
            Material foamCyanMat = EnsureUrpMaterial(FoamCyanMaterialPath, null, new Color(0.38f, 0.82f, 0.88f, 1f), 0.14f);
            Material foamYellowMat = EnsureUrpMaterial(FoamYellowMaterialPath, null, new Color(0.96f, 0.84f, 0.36f, 1f), 0.14f);
            Material foamPinkMat = EnsureUrpMaterial(FoamPinkMaterialPath, null, new Color(0.94f, 0.52f, 0.70f, 1f), 0.14f);
            Material foamMintMat = EnsureUrpMaterial(FoamMintMaterialPath, null, new Color(0.46f, 0.86f, 0.68f, 1f), 0.14f);
            Material obstacleMat = EnsureUrpMaterial(ObstacleMaterialPath, null, new Color(0.89f, 0.56f, 0.32f, 1f), 0.20f);

            PlushStatsSO stats = EnsurePlushStats();
            AttackDataSO punchLeft = EnsureAttackData("Attack_PunchLeft.asset", AttackType.PunchLeft);
            AttackDataSO punchRight = EnsureAttackData("Attack_PunchRight.asset", AttackType.PunchRight);
            AttackDataSO kick = EnsureAttackData("Attack_Kick.asset", AttackType.Kick);
            AttackDataSO headbutt = EnsureAttackData("Attack_Headbutt.asset", AttackType.Headbutt);

            PhysicsMaterial plushPhysMat = EnsurePhysicsMaterial(PlushPhysMatPath, "PlushPhysics", 0.45f, 0.45f, 0.05f, PhysicsMaterialCombine.Average, PhysicsMaterialCombine.Minimum);
            PhysicsMaterial factoryPhysMat = EnsurePhysicsMaterial(FactoryFloorPhysMatPath, "FactoryFloor_PhysMat", 0.55f, 0.55f, 0.0f, PhysicsMaterialCombine.Average, PhysicsMaterialCombine.Minimum);
            PhysicsMaterial conveyorPhysMat = EnsurePhysicsMaterial(ConveyorPhysMatPath, "ConveyorBelt_PhysMat", 0.65f, 0.65f, 0.0f, PhysicsMaterialCombine.Maximum, PhysicsMaterialCombine.Minimum);
            PhysicsMaterial foamPhysMat = EnsurePhysicsMaterial(FoamPitPhysMatPath, "FoamPit_PhysMat", 0.80f, 0.85f, 0.45f, PhysicsMaterialCombine.Maximum, PhysicsMaterialCombine.Maximum);
            PhysicsMaterial cratePhysMat = EnsurePhysicsMaterial(CardboardPhysMatPath, "CardboardBox_PhysMat", 0.50f, 0.55f, 0.08f, PhysicsMaterialCombine.Average, PhysicsMaterialCombine.Average);
            PhysicsMaterial ballPhysMat = EnsurePhysicsMaterial(GiantBallPhysMatPath, "GiantBall_PhysMat", 0.25f, 0.25f, 0.78f, PhysicsMaterialCombine.Minimum, PhysicsMaterialCombine.Maximum);

            GameObject localPrefab = BuildGiraPrefab(giraMat, stats, plushPhysMat, punchLeft, punchRight, kick, headbutt);

            int grabbableLayer = LayerMask.NameToLayer("Grabbable");
            if (grabbableLayer < 0) grabbableLayer = 13;

            GameObject netGiraPrefab = BuildNetworkGiraPrefab(localPrefab);
            GameObject netCratePrefab = BuildNetworkPropPrefab(
                NetworkCratePrefabPath, "NetworkPhysicsCrate", PrimitiveType.Cube,
                new Vector3(0.85f, 0.85f, 0.85f), 2.0f, 0.5f, 0.6f, grabbableLayer, cardboardMat, cratePhysMat,
                "Assets/ImportedAssets/Kenney_Props/cardboardBoxClosed.fbx",
                null,
                null);
            GameObject netBallPrefab = BuildNetworkPropPrefab(NetworkBallPrefabPath, "NetworkGiantBall", PrimitiveType.Sphere, new Vector3(1.3f, 1.3f, 1.3f), 1.8f, 0.25f, 0.2f, grabbableLayer, ballMat, ballPhysMat);
            GameObject netFoamPrefab = BuildNetworkPropPrefab(NetworkFoamCubePrefabPath, "NetworkFoamCube", PrimitiveType.Cube, new Vector3(0.65f, 0.65f, 0.65f), 0.35f, 1.2f, 1.0f, grabbableLayer, foamCyanMat, foamPhysMat);

            NetworkPrefabsList prefabsList = EnsureNetworkPrefabsList(netGiraPrefab, netCratePrefab, netBallPrefab, netFoamPrefab);

            LobbyPalette palette = new LobbyPalette
            {
                gira = giraMat,
                floor = factoryFloorMat,
                blueTile = blueTileMat,
                hazard = hazardMat,
                yellow = yellowMat,
                blue = blueMat,
                orange = orangeMat,
                creamWall = creamWallMat,
                coralTrim = coralTrimMat,
                pipeGrey = pipeGreyMat,
                darkScreen = darkScreenMat,
                trampoline = trampolineMat,
                purple = purpleMat,
                hostBtn = hostBtnMat,
                dropBtn = dropBtnMat,
                conveyor = conveyorMat,
                plastic = plasticMat,
                emissiveStrip = emissiveStripMat,
                cardboard = cardboardMat,
                foamMats = new[] { foamCyanMat, foamYellowMat, foamPinkMat, foamMintMat }
            };

            Texture2D clawMachinePreview = BuildClawMachineArenaScene(netCratePrefab, netFoamPrefab, palette, factoryPhysMat, conveyorPhysMat, foamPhysMat);

            BuildFactoryLobbyScene(
                netGiraPrefab,
                netCratePrefab,
                netBallPrefab,
                netFoamPrefab,
                prefabsList,
                new[] { clawMachinePreview },
                palette,
                factoryPhysMat,
                conveyorPhysMat,
                foamPhysMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void EnsureFolders()
        {
            string[] dirs =
            {
                "Assets/Settings",
                "Assets/Textures",
                "Assets/Materials",
                "Assets/Config",
                AttacksFolderPath,
                "Assets/Physics",
                "Assets/Prefabs",
                "Assets/Prefabs/LobbyPlaceholders",
                "Assets/ImportedAssets",
                "Assets/Scenes"
            };

            foreach (string dir in dirs)
            {
                if (!AssetDatabase.IsValidFolder(dir))
                {
                    string parent = Path.GetDirectoryName(dir)?.Replace('\\', '/');
                    string folderName = Path.GetFileName(dir);
                    if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(folderName))
                    {
                        AssetDatabase.CreateFolder(parent, folderName);
                    }
                }
            }
        }

        private static void ConfigurePhysicsSettings()
        {
            Physics.defaultSolverIterations = 12;
            Physics.defaultSolverVelocityIterations = 4;

            int[] playerLayers = { 8, 9, 10, 11, 14, 15, 16, 17 };
            for (int i = 0; i < playerLayers.Length; i++)
            {
                for (int j = i; j < playerLayers.Length; j++)
                {
                    Physics.IgnoreLayerCollision(playerLayers[i], playerLayers[j], i == j);
                }
            }

            UnityEngine.Object[] dynamicsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset");
            if (dynamicsAssets != null && dynamicsAssets.Length > 0)
            {
                SerializedObject so = new SerializedObject(dynamicsAssets[0]);
                SerializedProperty solverIter = so.FindProperty("m_DefaultSolverIterations");
                if (solverIter != null) solverIter.intValue = 12;
                SerializedProperty velIter = so.FindProperty("m_DefaultSolverVelocityIterations");
                if (velIter != null) velIter.intValue = 4;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(dynamicsAssets[0]);
            }
        }

        private static void EnsureUrpPipeline()
        {
            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UrpRendererPath);
            if (urpAsset == null)
            {
                if (rendererData == null)
                {
                    rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(rendererData, UrpRendererPath);
                }

                urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
                AssetDatabase.CreateAsset(urpAsset, UrpAssetPath);
                AssetDatabase.SaveAssets();
            }

            if (rendererData != null)
            {
                EnsureSsaoRendererFeature(rendererData);
            }

            GraphicsSettings.defaultRenderPipeline = urpAsset;
            int currentQuality = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, applyExpensiveChanges: false);
                QualitySettings.renderPipeline = urpAsset;
            }
            QualitySettings.SetQualityLevel(currentQuality, applyExpensiveChanges: false);
        }

        private static void EnsureSsaoRendererFeature(UniversalRendererData rendererData)
        {
            foreach (ScriptableRendererFeature existing in rendererData.rendererFeatures)
            {
                if (existing is ScreenSpaceAmbientOcclusion)
                {
                    return;
                }
            }

            ScreenSpaceAmbientOcclusion ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
            ssao.name = "ScreenSpaceAmbientOcclusion";

            SerializedObject ssaoSo = new SerializedObject(ssao);
            SerializedProperty settingsProp = ssaoSo.FindProperty("m_Settings");
            if (settingsProp != null)
            {
                SerializedProperty intensity = settingsProp.FindPropertyRelative("Intensity");
                if (intensity != null) intensity.floatValue = 0.45f;
                SerializedProperty radius = settingsProp.FindPropertyRelative("Radius");
                if (radius != null) radius.floatValue = 0.35f;
                SerializedProperty direct = settingsProp.FindPropertyRelative("DirectLightingStrength");
                if (direct != null) direct.floatValue = 0.20f;
            }
            ssaoSo.ApplyModifiedPropertiesWithoutUndo();

            AssetDatabase.AddObjectToAsset(ssao, rendererData);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out _, out long localId);

            SerializedObject dataSo = new SerializedObject(rendererData);
            SerializedProperty featuresProp = dataSo.FindProperty("m_RendererFeatures");
            SerializedProperty mapProp = dataSo.FindProperty("m_RendererFeatureMap");
            if (featuresProp != null && mapProp != null)
            {
                int idx = featuresProp.arraySize;
                featuresProp.InsertArrayElementAtIndex(idx);
                featuresProp.GetArrayElementAtIndex(idx).objectReferenceValue = ssao;
                mapProp.InsertArrayElementAtIndex(idx);
                mapProp.GetArrayElementAtIndex(idx).longValue = localId;
            }
            dataSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ssao);
            EditorUtility.SetDirty(rendererData);
            AssetDatabase.SaveAssets();
        }

        private static void EnsureNormalMapImported(string texPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static void ApplyPbrMaps(Material mat, string diffPath, string normalPath, float bumpScale, Vector2 tiling)
        {
            if (mat == null) return;

            if (!string.IsNullOrEmpty(diffPath))
            {
                Texture2D diff = AssetDatabase.LoadAssetAtPath<Texture2D>(diffPath);
                if (diff != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", diff);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", diff);
                }
            }

            if (!string.IsNullOrEmpty(normalPath))
            {
                EnsureNormalMapImported(normalPath);
                Texture2D norm = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (norm != null && mat.HasProperty("_BumpMap"))
                {
                    mat.SetTexture("_BumpMap", norm);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }

            if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", tiling);
            mat.mainTextureScale = tiling;
            EditorUtility.SetDirty(mat);
        }

        private static void EnsureLobbyPostProcessingVolume()
        {
            const string profilePath = "Assets/Settings/LobbyVolumeProfile.asset";
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.25f);
            bloom.scatter.Override(0.55f);

            if (!profile.TryGet(out ColorAdjustments colorAdj)) colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.active = true;
            colorAdj.postExposure.Override(0f);
            colorAdj.contrast.Override(10f);
            colorAdj.saturation.Override(10f);

            if (!profile.TryGet(out WhiteBalance wb)) wb = profile.Add<WhiteBalance>(true);
            wb.active = true;
            wb.temperature.Override(4f);

            if (!profile.TryGet(out Vignette vig)) vig = profile.Add<Vignette>(true);
            vig.active = true;
            vig.intensity.Override(0.14f);
            vig.smoothness.Override(0.35f);

            EditorUtility.SetDirty(profile);

            GameObject volGo = new GameObject("Global Volume (Lobby URP)");
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        private static void BuildFactoryTrussRoofAndLights(Transform decorParent, int envLayer, PhysicsMaterial floorPhysMat, LobbyPalette p)
        {
            // Fully sealed industrial ceiling slab (zero gaps to skybox, eliminates blue sky/sun leaks on the floor)
            CreateBox("FactoryRoof_Sealed", new Vector3(0f, 9.05f, 0.6f), new Vector3(27.4f, 0.5f, 28.6f), envLayer, p.pipeGrey, floorPhysMat, decorParent);

            // 3 flush frosted ceiling skylight panels mounted underneath the sealed roof
            float[] skylightZs = { -4.6f, 0.0f, 4.6f };
            for (int i = 0; i < skylightZs.Length; i++)
            {
                CreateStaticVisualCube($"RoofSkylightFrame_{i}", new Vector3(0f, 8.76f, skylightZs[i]), new Vector3(6.2f, 0.14f, 2.5f), p.blue, decorParent);
                CreateStaticVisualCube($"RoofSkylight_{i}", new Vector3(0f, 8.68f, skylightZs[i]), new Vector3(5.6f, 0.08f, 2.0f), p.emissiveStrip, decorParent);
            }

            // Simple steel cross trusses + clean central duct
            float[] trussZs = { -9.0f, -3.0f, 3.0f, 9.0f };
            for (int i = 0; i < trussZs.Length; i++)
            {
                CreateStaticVisualCube($"RoofTruss_{i}", new Vector3(0f, 8.35f, trussZs[i]), new Vector3(25.2f, 0.34f, 0.34f), p.blue, decorParent);
            }
            CreateStaticVisualCube("CeilingDuct_Center", new Vector3(-2.0f, 8.10f, 0f), new Vector3(1.6f, 0.65f, 24.0f), p.pipeGrey, decorParent);

            // 4 warm industrial ceiling lights physically mounted to the steel trusses (zero floating bulbs!)
            Vector3[] lampPositions =
            {
                new Vector3(-5.0f, 8.05f, -3.0f),
                new Vector3( 4.5f, 8.05f, -3.0f),
                new Vector3(-4.5f, 8.05f,  3.0f),
                new Vector3( 4.5f, 8.05f,  3.0f)
            };
            for (int i = 0; i < lampPositions.Length; i++)
            {
                Vector3 lp = lampPositions[i];
                // Mounting rod linking fixture directly into the steel roof truss above (Y = 8.35)
                CreateStaticVisualCube($"CeilingLightMount_{i}", new Vector3(lp.x, 8.48f, lp.z), new Vector3(0.10f, 0.70f, 0.10f), p.pipeGrey, decorParent);

                GameObject fixture = InstantiateVisualModel(
                    "Assets/ImportedAssets/Kenney_Props/lampSquareCeiling.fbx",
                    $"CeilingLampFixture_{i}",
                    decorParent,
                    lp,
                    Quaternion.identity,
                    Vector3.one,
                    overrideMat: p.pipeGrey,
                    markStatic: true);
                if (fixture != null)
                {
                    FitVisualModelToBox(fixture, new Vector3(1.1f, 0.30f, 1.1f), uniformScale: true, restOnBottom: false);
                    fixture.transform.position = lp;
                }
                else
                {
                    CreateStaticVisualCube($"CeilingLampHousing_{i}", lp, new Vector3(0.85f, 0.18f, 0.85f), p.pipeGrey, decorParent);
                }

                GameObject ptGo = new GameObject($"CeilingPointLight_{i}");
                ptGo.transform.SetParent(decorParent, false);
                ptGo.transform.position = lp - new Vector3(0f, 0.35f, 0f);
                Light pt = ptGo.AddComponent<Light>();
                pt.type = LightType.Point;
                pt.range = 16f;
                pt.intensity = 2.6f;
                pt.color = new Color(1.00f, 0.92f, 0.81f, 1f);
                pt.shadows = LightShadows.None;
            }
        }

        private static Texture2D EnsureConveyorTexture()
        {
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true);
            Color bg = new Color32(53, 59, 66, 255);
            Color stripe = new Color32(245, 197, 39, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color col = bg;
                    // Side safety rails
                    if (x < 16 || x >= size - 16)
                    {
                        col = stripe;
                    }
                    else
                    {
                        // Forward-pointing chevron along +V
                        int dx = Mathf.Abs(x - size / 2);
                        int band = ((y - dx / 2) % 64 + 64) % 64;
                        if (band < 14 && dx < 96)
                        {
                            col = stripe;
                        }
                    }
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            File.WriteAllBytes(ConveyorTexPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(ConveyorTexPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(ConveyorTexPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(ConveyorTexPath);
        }

        private static Texture2D EnsureHazardStripeTexture()
        {
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true);
            Color yellow = new Color32(236, 188, 52, 255);
            Color dark = new Color32(58, 63, 70, 255);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int band = ((x + y) % 64 + 64) % 64;
                    tex.SetPixel(x, y, band < 32 ? yellow : dark);
                }
            }

            tex.Apply();
            File.WriteAllBytes(HazardTexPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(HazardTexPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(HazardTexPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(HazardTexPath);
        }

        private static Texture2D EnsureTiledFloorTexture(string assetPath, Color32 baseCol, Color32 groutCol)
        {
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool grout = (x < 5 || y < 5 || x >= size - 3 || y >= size - 3);
                    tex.SetPixel(x, y, grout ? groutCol : baseCol);
                }
            }

            tex.Apply();
            File.WriteAllBytes(assetPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Texture2D EnsureBeachBallTexture()
        {
            const int width = 256;
            const int height = 128;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, mipChain: true);
            Color32[] panels =
            {
                new Color32(246, 246, 246, 255),
                new Color32(236, 68, 72, 255),
                new Color32(246, 246, 246, 255),
                new Color32(248, 206, 52, 255),
                new Color32(246, 246, 246, 255),
                new Color32(58, 152, 226, 255)
            };
            Color32 cap = new Color32(250, 220, 75, 255);

            for (int y = 0; y < height; y++)
            {
                bool pole = y < 14 || y >= height - 14;
                for (int x = 0; x < width; x++)
                {
                    if (pole)
                    {
                        tex.SetPixel(x, y, cap);
                    }
                    else
                    {
                        int panel = Mathf.Clamp((x * panels.Length) / width, 0, panels.Length - 1);
                        tex.SetPixel(x, y, panels[panel]);
                    }
                }
            }

            tex.Apply();
            File.WriteAllBytes(BeachBallTexPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(BeachBallTexPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(BeachBallTexPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(BeachBallTexPath);
        }

        private static Material EnsureUrpMaterial(
            string matPath,
            string texturePath,
            Color baseColor,
            float smoothness,
            Color? emissionColor = null)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            mat.enableInstancing = true;

            if (emissionColor.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor.Value);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
            }

            if (!string.IsNullOrEmpty(texturePath))
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", tex); mat.SetTextureScale("_BaseMap", Vector2.one); }
                    if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", tex); mat.SetTextureScale("_MainTex", Vector2.one); }
                }
            }
            else
            {
                if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", null); mat.SetTextureScale("_BaseMap", Vector2.one); }
                if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", null); mat.SetTextureScale("_MainTex", Vector2.one); }
            }

            if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", null);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1f);
            mat.DisableKeyword("_NORMALMAP");

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureUrpUnlitTextureMaterial(string matPath, Texture2D tex)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(unlitShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != unlitShader)
            {
                mat.shader = unlitShader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Texture2D CaptureScenePreviewTexture(string assetPath, Vector3 cameraPos, Vector3 lookTarget)
        {
            const int width = 640;
            const int height = 360;

            GameObject camGo = new GameObject("TempPreviewCaptureCamera");
            UnityEngine.Camera cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 150f;
            cam.transform.position = cameraPos;
            cam.transform.LookAt(lookTarget, Vector3.up);

            RenderTexture rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevActive = RenderTexture.active;
            cam.targetTexture = rt;
            RenderTexture.active = rt;
            cam.Render();

            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();

            cam.targetTexture = null;
            RenderTexture.active = prevActive;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(camGo);

            byte[] png = tex.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(tex);

            string fullPath = Path.GetFullPath(assetPath);
            string dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            File.WriteAllBytes(fullPath, png);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.sRGBTexture = true;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        private static Material EnsureTransparentPlasticMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(DisplayPlasticMaterialPath);
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, DisplayPlasticMaterialPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", new Color(0.85f, 0.94f, 1.0f, 0.14f));
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.88f);
            mat.enableInstancing = true;

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static PlushStatsSO EnsurePlushStats()
        {
            PlushStatsSO stats = AssetDatabase.LoadAssetAtPath<PlushStatsSO>(PlushStatsPath);
            if (stats == null)
            {
                stats = ScriptableObject.CreateInstance<PlushStatsSO>();
                AssetDatabase.CreateAsset(stats, PlushStatsPath);
            }
            stats.ApplyBalancedDefaults();
            EditorUtility.SetDirty(stats);
            return stats;
        }

        private static AttackDataSO EnsureAttackData(string fileName, AttackType type)
        {
            string assetPath = $"{AttacksFolderPath}/{fileName}";
            AttackDataSO data = AssetDatabase.LoadAssetAtPath<AttackDataSO>(assetPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<AttackDataSO>();
                data.ConfigureDefaults(type);
                AssetDatabase.CreateAsset(data, assetPath);
            }
            else
            {
                data.ConfigureDefaults(type);
            }
            EditorUtility.SetDirty(data);
            return data;
        }

        private static PhysicsMaterial EnsurePhysicsMaterial(
            string path,
            string matName,
            float dynamicFriction,
            float staticFriction,
            float bounciness,
            PhysicsMaterialCombine frictionCombine,
            PhysicsMaterialCombine bounceCombine)
        {
            PhysicsMaterial mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (mat == null)
            {
                mat = new PhysicsMaterial(matName);
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.dynamicFriction = dynamicFriction;
            mat.staticFriction = staticFriction;
            mat.bounciness = bounciness;
            mat.frictionCombine = frictionCombine;
            mat.bounceCombine = bounceCombine;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildGiraPrefab(
            Material giraMat,
            PlushStatsSO stats,
            PhysicsMaterial physMat,
            AttackDataSO punchLeft,
            AttackDataSO punchRight,
            AttackDataSO kick,
            AttackDataSO headbutt)
        {
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (fbxAsset == null)
            {
                throw new FileNotFoundException($"Could not load Gira FBX at {FbxPath}");
            }

            int playerLayer = LayerMask.NameToLayer("Player1");
            if (playerLayer < 0) playerLayer = 8;

            GameObject root = new GameObject("Gira_ActiveRagdoll");
            root.layer = playerLayer;

            GameObject modelInstance = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            PrefabUtility.UnpackPrefabInstance(modelInstance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            List<Transform> fbxChildren = new List<Transform>();
            foreach (Transform child in modelInstance.transform)
            {
                fbxChildren.Add(child);
            }
            foreach (Transform child in fbxChildren)
            {
                child.SetParent(root.transform, worldPositionStays: true);
            }
            UnityEngine.Object.DestroyImmediate(modelInstance);

            SetLayerRecursive(root, playerLayer);

            SkinnedMeshRenderer smr = root.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null)
            {
                smr.sharedMaterial = giraMat;
                smr.updateWhenOffscreen = true;
            }

            Dictionary<string, Transform> boneMap = new Dictionary<string, Transform>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                boneMap[t.name] = t;
            }

            Dictionary<string, Rigidbody> rbMap = new Dictionary<string, Rigidbody>();
            List<RagdollBone> ragdollBones = new List<RagdollBone>();
            Rigidbody hipsRb = null;
            ConfigurableJoint hipWorldJoint = null;

            foreach (BoneSetupConfig cfg in BoneConfigs)
            {
                if (!boneMap.TryGetValue(cfg.boneName, out Transform boneTf))
                {
                    throw new InvalidOperationException($"Expected bone '{cfg.boneName}' not found in {FbxPath}");
                }

                AddCalibratedCollider(boneTf, cfg, boneMap, physMat);

                Rigidbody rb = boneTf.gameObject.GetComponent<Rigidbody>();
                if (rb == null) rb = boneTf.gameObject.AddComponent<Rigidbody>();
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

                ConfigurableJoint joint = boneTf.gameObject.GetComponent<ConfigurableJoint>();
                if (joint == null) joint = boneTf.gameObject.AddComponent<ConfigurableJoint>();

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
                        throw new InvalidOperationException($"Parent Rigidbody '{cfg.parentBoneName}' not configured before '{cfg.boneName}'.");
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

                RagdollBone rBone = boneTf.gameObject.GetComponent<RagdollBone>();
                if (rBone == null) rBone = boneTf.gameObject.AddComponent<RagdollBone>();
                rBone.Configure(cfg.partType, cfg.springMultiplier);
                ragdollBones.Add(rBone);

                if (cfg.isStrikeBone && boneTf.gameObject.GetComponent<HitboxDetector>() == null)
                {
                    boneTf.gameObject.AddComponent<HitboxDetector>();
                }
            }

            InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            PlushInputHandler inputHandler = root.AddComponent<PlushInputHandler>();
            inputHandler.ConfigurePlayer(0, inputAsset);
            EditorUtility.SetDirty(inputHandler);

            ActiveRagdollController ragdollCtrl = root.AddComponent<ActiveRagdollController>();
            ragdollCtrl.AssignSetupReferences(stats, hipsRb, hipWorldJoint, ragdollBones.ToArray());
            EditorUtility.SetDirty(ragdollCtrl);

            HealthSystem health = root.AddComponent<HealthSystem>();
            health.ConfigureIdentity("Gira P1", new Color(0.96f, 0.78f, 0.28f, 1f));
            EditorUtility.SetDirty(health);

            root.AddComponent<PlushDamageFlash>();
            root.AddComponent<PlushDizzyEffect>();

            CombatSystem combatSystem = root.AddComponent<CombatSystem>();
            combatSystem.AssignAttackAssets(punchLeft, punchRight, kick, headbutt);
            EditorUtility.SetDirty(combatSystem);

            root.AddComponent<PlushImpactVFX>();

            GrabSystem grabSystem = root.AddComponent<GrabSystem>();
            int grabbableLayer = LayerMask.NameToLayer("Grabbable");
            int grabMask = (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11)
                         | (1 << 14) | (1 << 15) | (1 << 16) | (1 << 17)
                         | (1 << (grabbableLayer >= 0 ? grabbableLayer : 13));
            grabSystem.SetGrabLayers(grabMask);
            EditorUtility.SetDirty(grabSystem);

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

            GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return savedPrefab;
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
                localDir = Vector3.up;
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

        private static GameObject BuildNetworkGiraPrefab(GameObject localPrefab)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(localPrefab);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = "NetworkGira_ActiveRagdoll";

            if (instance.GetComponent<NetworkObject>() == null) instance.AddComponent<NetworkObject>();
            if (instance.GetComponent<NetworkPlushPlayer>() == null) instance.AddComponent<NetworkPlushPlayer>();
            if (instance.GetComponent<NetworkRagdollSync>() == null) instance.AddComponent<NetworkRagdollSync>();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(instance, NetworkGiraPrefabPath);
            UnityEngine.Object.DestroyImmediate(instance);
            return saved;
        }

        private static void UpgradeImportedMaterialsToUrp()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            string[] roots = { "Assets/ImportedAssets", "Assets/Art/ThirdParty" };
            List<string> validRoots = new List<string>();
            foreach (string r in roots)
            {
                if (AssetDatabase.IsValidFolder(r)) validRoots.Add(r);
            }
            if (validRoots.Count == 0) return;

            string[] matGuids = AssetDatabase.FindAssets("t:Material", validRoots.ToArray());
            foreach (string guid in matGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null) continue;
                string sName = mat.shader.name;
                if (sName == "Standard" || sName == "Hidden/InternalErrorShader" || sName.StartsWith("Legacy Shaders/"))
                {
                    Color col = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                    Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                    mat.shader = urpLit;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                    if (mainTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.20f);
                    EditorUtility.SetDirty(mat);
                }
            }
        }

        private static GameObject InstantiateVisualModel(
            string fbxPath,
            string objName,
            Transform parent,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material overrideMat = null,
            bool markStatic = true)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) return null;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.name = objName;
            inst.transform.SetParent(parent, false);
            inst.transform.SetLocalPositionAndRotation(localPos, localRot);
            inst.transform.localScale = localScale;

            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (Rigidbody rb in inst.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);
            foreach (Animator anim in inst.GetComponentsInChildren<Animator>(true)) UnityEngine.Object.DestroyImmediate(anim);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (overrideMat != null)
                {
                    r.sharedMaterial = overrideMat;
                }
                else if (urpLit != null && r.sharedMaterials != null)
                {
                    Material[] mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] != null && mats[i].shader != null &&
                            (mats[i].shader.name == "Standard" || mats[i].shader.name == "Hidden/InternalErrorShader"))
                        {
                            mats[i].shader = urpLit;
                            if (mats[i].HasProperty("_Smoothness")) mats[i].SetFloat("_Smoothness", 0.20f);
                            EditorUtility.SetDirty(mats[i]);
                            changed = true;
                        }
                    }
                    if (changed) r.sharedMaterials = mats;
                }
            }

            if (markStatic)
            {
                foreach (Transform t in inst.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.isStatic = true;
                }
            }

            return inst;
        }

        private static bool TryGetCombinedLocalBounds(Transform root, out Bounds localBounds)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            localBounds = new Bounds();
            Matrix4x4 invRoot = root.worldToLocalMatrix;

            foreach (Renderer r in rends)
            {
                Bounds wb = r.bounds;
                Vector3 c = wb.center;
                Vector3 e = wb.extents;
                for (int ix = -1; ix <= 1; ix += 2)
                {
                    for (int iy = -1; iy <= 1; iy += 2)
                    {
                        for (int iz = -1; iz <= 1; iz += 2)
                        {
                            Vector3 corner = invRoot.MultiplyPoint3x4(c + new Vector3(e.x * ix, e.y * iy, e.z * iz));
                            if (!hasBounds)
                            {
                                localBounds = new Bounds(corner, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                localBounds.Encapsulate(corner);
                            }
                        }
                    }
                }
            }

            return hasBounds;
        }

        private static void FitVisualModelToBox(GameObject inst, Vector3 targetLocalSize, bool uniformScale = true, bool restOnBottom = false)
        {
            if (inst == null) return;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localScale = Vector3.one;

            if (!TryGetCombinedLocalBounds(inst.transform, out Bounds b)) return;
            Vector3 sz = b.size;
            if (sz.x < 0.0001f || sz.y < 0.0001f || sz.z < 0.0001f) return;

            float sx = targetLocalSize.x / sz.x;
            float sy = targetLocalSize.y / sz.y;
            float szScale = targetLocalSize.z / sz.z;

            Vector3 finalScale = uniformScale
                ? Vector3.one * Mathf.Min(sx, Mathf.Min(sy, szScale))
                : new Vector3(sx, sy, szScale);

            inst.transform.localScale = finalScale;

            Vector3 scaledCenter = Vector3.Scale(b.center, finalScale);
            float yOffset = restOnBottom
                ? (-b.min.y * finalScale.y)
                : (-scaledCenter.y);
            inst.transform.localPosition = new Vector3(-scaledCenter.x, yOffset, -scaledCenter.z);
        }

        private static GameObject BuildNetworkPropPrefab(
            string prefabPath,
            string objName,
            PrimitiveType primitive,
            Vector3 scale,
            float mass,
            float linearDamping,
            float angularDamping,
            int layer,
            Material mat,
            PhysicsMaterial physMat,
            string visualFbxPath = null,
            Vector3? visualLocalScale = null,
            Vector3? visualLocalOffset = null)
        {
            GameObject prop = GameObject.CreatePrimitive(primitive);
            prop.name = objName;
            prop.layer = layer;
            prop.transform.localScale = scale;

            MeshRenderer mr = prop.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;

            if (!string.IsNullOrEmpty(visualFbxPath))
            {
                GameObject vis = InstantiateVisualModel(
                    visualFbxPath,
                    "VisualModel",
                    prop.transform,
                    visualLocalOffset ?? Vector3.zero,
                    Quaternion.identity,
                    visualLocalScale ?? Vector3.one,
                    overrideMat: null,
                    markStatic: false);
                if (vis != null)
                {
                    if (!visualLocalScale.HasValue)
                    {
                        FitVisualModelToBox(vis, Vector3.one, uniformScale: false, restOnBottom: false);
                    }
                    if (mr != null) mr.enabled = false;
                }
            }

            Collider col = prop.GetComponent<Collider>();
            if (col != null && physMat != null) col.sharedMaterial = physMat;

            Rigidbody rb = prop.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = linearDamping;
            rb.angularDamping = angularDamping;
#else
            rb.drag = linearDamping;
            rb.angularDrag = angularDamping;
#endif
            prop.AddComponent<NetworkObject>();
            prop.AddComponent<NetworkPropSync>();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(prop, prefabPath);
            UnityEngine.Object.DestroyImmediate(prop);
            return saved;
        }

        private static NetworkPrefabsList EnsureNetworkPrefabsList(params GameObject[] prefabs)
        {
            NetworkPrefabsList list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsListPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, NetworkPrefabsListPath);
            }

            foreach (GameObject prefab in prefabs)
            {
                if (prefab != null && !list.Contains(prefab))
                {
                    list.Add(new NetworkPrefab { Prefab = prefab });
                }
            }

            EditorUtility.SetDirty(list);
            return list;
        }

        private struct LobbyPalette
        {
            public Material gira;
            public Material floor;
            public Material blueTile;
            public Material hazard;
            public Material yellow;
            public Material blue;
            public Material orange;
            public Material creamWall;
            public Material coralTrim;
            public Material pipeGrey;
            public Material darkScreen;
            public Material trampoline;
            public Material purple;
            public Material hostBtn;
            public Material dropBtn;
            public Material conveyor;
            public Material plastic;
            public Material emissiveStrip;
            public Material cardboard;
            public Material[] foamMats;
        }

        private static void BuildFactoryLobbyScene(
            GameObject netGiraPrefab,
            GameObject netCratePrefab,
            GameObject netBallPrefab,
            GameObject netFoamPrefab,
            NetworkPrefabsList prefabsList,
            Texture2D[] mapPreviews,
            LobbyPalette p,
            PhysicsMaterial floorPhysMat,
            PhysicsMaterial conveyorPhysMat,
            PhysicsMaterial foamPhysMat)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 12;
            const int ignoreRaycastLayer = 2;

            ConfigureBrightWarehouseLighting();
            EnsureLobbyPostProcessingVolume();

            GameObject root = new GameObject("FactoryLobby_Root");
            Transform archParent = CreateFolderChild(root.transform, "01_Architecture");
            Transform decorParent = CreateFolderChild(root.transform, "02_FactoryDecor");
            Transform mechParent = CreateFolderChild(root.transform, "03_Mechanisms");
            Transform wallParent = CreateFolderChild(root.transform, "04_ToyStoryWall");
            Transform propsParent = CreateFolderChild(root.transform, "05_DynamicProps");
            Transform spawnsParent = CreateFolderChild(root.transform, "06_SpawnPoints");

            // 1. Continuous solid 25m x 25m industrial concrete factory floor (no recessed foam pit)
            CreateBox("Floor_Main", new Vector3(0f, -0.5f, 0f), new Vector3(25.5f, 1.0f, 25.5f), envLayer, p.floor, floorPhysMat, archParent);

            // Warm Cream Factory Perimeter Walls + Coral Trim + Yellow Pillars + Sconces + Grey Pipes
            BuildIndustrialRoomDecor(archParent, decorParent, envLayer, p, floorPhysMat);

            // Partial barriers leave row 0 cols 1..8 open on the front so players can leap out of their Toy Story boxes
            CreateInvisibleBarrier("DisplayWall_BarrierTop", new Vector3(0f, 5.2f, 12.55f), new Vector3(25.0f, 5.2f, 0.2f), envLayer, floorPhysMat, archParent);
            CreateInvisibleBarrier("DisplayWall_BarrierLeft", new Vector3(-10.2f, 1.25f, 12.55f), new Vector3(3.4f, 2.5f, 0.2f), envLayer, floorPhysMat, archParent);
            CreateInvisibleBarrier("DisplayWall_BarrierRight", new Vector3(10.2f, 1.25f, 12.55f), new Vector3(3.4f, 2.5f, 0.2f), envLayer, floorPhysMat, archParent);

            // 2. Host Control Platform + Central Steel-Blue Play Square + 8 Numbered Ready Pads + 4 Mini Trampolines
            TMP_Text readyBoardLabel = CreateElevatedHostPlatform(archParent, decorParent, envLayer, ignoreRaycastLayer, p, floorPhysMat);
            CreateCenterPlaySquareAndReadyPads(archParent, mechParent, envLayer, ignoreRaycastLayer, p, readyBoardLabel);

            // 3. Southeast Corner Storage Bay + Extra CC0 Factory Props (Pallet Jack, Cargo Trolley, Extinguisher, Electrical Panel, Caution Signs, Generator, Forklift)
            CreateIndustrialLoadingBay(archParent, decorParent, envLayer, p, floorPhysMat);
            CreateFactoryExtraProps(decorParent, envLayer, p, floorPhysMat);

            // 4. West Non-Clipping Conveyors with Corner Module + Wall Tunnel + Industrial Fan + Real 3D Barrels
            CreateWestConveyorAndFan(mechParent, decorParent, envLayer, ignoreRaycastLayer, p, conveyorPhysMat, floorPhysMat);

            // 5. Diegetic Stations: SW Industrial Wardrobe + South Wall Map Carousel + NW Drop Spawner (Crates only)
            CreateWardrobeStation(envLayer, ignoreRaycastLayer, p.creamWall, p.yellow, p.orange, p.blue, floorPhysMat);
            CreateMapSelectorStation(envLayer, ignoreRaycastLayer, p.darkScreen, p.yellow, p.orange, mapPreviews, floorPhysMat);
            CreateDropSpawnerStation(null, envLayer, ignoreRaycastLayer, p.orange, p.dropBtn, p.yellow, new[] { netCratePrefab });

            // Out-of-bounds respawn trigger
            GameObject respawnGo = new GameObject("LobbyRespawnZone");
            respawnGo.layer = ignoreRaycastLayer;
            respawnGo.transform.SetParent(mechParent, false);
            respawnGo.transform.position = new Vector3(0f, -5.5f, 0f);
            BoxCollider respawnCol = respawnGo.AddComponent<BoxCollider>();
            respawnCol.isTrigger = true;
            respawnCol.size = new Vector3(55f, 3f, 55f);
            respawnGo.AddComponent<LobbyRespawnZone>();

            // 6. North Wall: Toy Story Plush Wall (ONLY static intact Gira in every niche + aligned P1..P8 tags) + Gantry Cranes + Sealed Roof
            BuildToyStoryDisplayWall(wallParent, envLayer, p.gira, p.blue, p.orange, p.yellow, p.plastic, p.emissiveStrip, floorPhysMat);
            CreateOverheadGantryCranes(decorParent, envLayer, p);
            BuildFactoryTrussRoofAndLights(decorParent, envLayer, floorPhysMat, p);

            // 7. Dynamic Factory Props (Stackable Cardboard Crates only — zero foam cubes, zero beach balls)
            SpawnInitialFactoryProps(propsParent, netCratePrefab);
            _ = netBallPrefab;
            _ = netFoamPrefab;
            _ = foamPhysMat;

            // 8. Fallback Spawn Markers around center ring
            Vector3[] spawnPositions =
            {
                new Vector3(-3.8f, 0.15f,  0.5f),
                new Vector3( 3.4f, 0.15f,  0.5f),
                new Vector3(-0.2f, 0.15f, -3.1f),
                new Vector3(-0.2f, 0.15f,  4.1f),
                new Vector3(-2.7f, 0.15f, -2.0f),
                new Vector3( 2.3f, 0.15f, -2.0f),
                new Vector3( 2.3f, 0.15f,  3.0f),
                new Vector3(-2.7f, 0.15f,  3.0f)
            };
            float[] spawnYaws = { 90f, -90f, 0f, 180f, 45f, -45f, -135f, 135f };
            for (int i = 0; i < spawnPositions.Length; i++)
            {
                GameObject sp = new GameObject($"Spawn_0{i + 1}");
                sp.transform.SetParent(spawnsParent, false);
                sp.transform.SetPositionAndRotation(spawnPositions[i], Quaternion.Euler(0f, spawnYaws[i], 0f));
            }

            CreateFullScreenOnlineCamera(new Vector3(-8.2f, 11.4f, -13.0f), new Vector3(0.8f, 1.4f, 1.8f));

            // LobbyCoordinator & Persistent NetworkManager
            GameObject coordGo = new GameObject("LobbyCoordinator");
            coordGo.AddComponent<NetworkObject>();
            coordGo.AddComponent<LobbyCoordinator>();

            GameObject nmGo = new GameObject("NetworkManager");
            NetworkManager nm = nmGo.AddComponent<NetworkManager>();
            UnityTransport transport = nmGo.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 7777, "0.0.0.0");

            if (nm.NetworkConfig == null)
            {
                nm.NetworkConfig = new NetworkConfig();
            }
            if (nm.NetworkConfig.Prefabs == null)
            {
                nm.NetworkConfig.Prefabs = new NetworkPrefabs();
            }
            if (nm.NetworkConfig.Prefabs.NetworkPrefabsLists == null)
            {
                nm.NetworkConfig.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList>();
            }

            nm.NetworkConfig.NetworkTransport = transport;
            nm.NetworkConfig.PlayerPrefab = netGiraPrefab;
            nm.NetworkConfig.ConnectionApproval = true;
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(prefabsList);

            nmGo.AddComponent<OnlineSessionController>();
            nmGo.AddComponent<NetworkLobbyUI>();

            EditorUtility.SetDirty(nm);
            EditorUtility.SetDirty(transport);

            FinalizeAndSaveNetworkScene(scene, LobbyScenePath);
        }

        private static void BuildIndustrialRoomDecor(
            Transform archParent,
            Transform decorParent,
            int envLayer,
            LobbyPalette p,
            PhysicsMaterial floorPhysMat)
        {
            // Warm cream factory perimeter walls raised to Y = 9.2m so they seal flush into the roof (zero skybox gaps)
            CreateBox("PerimeterWall_North", new Vector3(0f, 4.6f, 13.95f), new Vector3(26.6f, 9.2f, 0.5f), envLayer, p.creamWall, floorPhysMat, archParent);
            CreateBox("PerimeterWall_NorthCornerW", new Vector3(-12.1f, 4.6f, 13.1f), new Vector3(1.8f, 9.2f, 1.4f), envLayer, p.creamWall, floorPhysMat, archParent);
            CreateBox("PerimeterWall_NorthCornerE", new Vector3(12.1f, 4.6f, 13.1f), new Vector3(1.8f, 9.2f, 1.4f), envLayer, p.creamWall, floorPhysMat, archParent);
            CreateBox("PerimeterWall_South", new Vector3(0f, 4.6f, -12.75f), new Vector3(26.6f, 9.2f, 0.5f), envLayer, p.creamWall, floorPhysMat, archParent);
            CreateBox("PerimeterWall_East", new Vector3(12.75f, 4.6f, 0.6f), new Vector3(0.5f, 9.2f, 27.2f), envLayer, p.creamWall, floorPhysMat, archParent);
            CreateBox("PerimeterWall_West", new Vector3(-12.75f, 4.6f, 0.6f), new Vector3(0.5f, 9.2f, 27.2f), envLayer, p.creamWall, floorPhysMat, archParent);

            // Coral horizontal accent dado band along East, West, South walls
            CreateStaticVisualCube("CoralBand_East", new Vector3(12.46f, 2.35f, 0.2f), new Vector3(0.10f, 0.45f, 25.2f), p.coralTrim, decorParent);
            CreateStaticVisualCube("CoralBand_West", new Vector3(-12.46f, 2.35f, 0.2f), new Vector3(0.10f, 0.45f, 25.2f), p.coralTrim, decorParent);
            CreateStaticVisualCube("CoralBand_South", new Vector3(0f, 2.35f, -12.46f), new Vector3(25.2f, 0.45f, 0.10f), p.coralTrim, decorParent);

            // Mustard-yellow vertical I-beam pillars (with solid colliders, spaced clear of East wall signs) + clean bulkhead sconces
            float[] eastZs = { -9.5f, -3.5f, 0.8f, 10.6f };
            for (int i = 0; i < eastZs.Length; i++)
            {
                float z = eastZs[i];
                CreateBox($"Pillar_East_{i}", new Vector3(12.42f, 4.4f, z), new Vector3(0.38f, 8.8f, 0.58f), envLayer, p.yellow, floorPhysMat, archParent);
                CreateWallSconce(new Vector3(12.16f, 3.1f, z), p.emissiveStrip, p.pipeGrey, decorParent);
            }

            float[] westZs = { -9.5f, -3.5f, 3.5f, 10.0f };
            for (int i = 0; i < westZs.Length; i++)
            {
                float z = westZs[i];
                CreateBox($"Pillar_West_{i}", new Vector3(-12.42f, 4.4f, z), new Vector3(0.38f, 8.8f, 0.58f), envLayer, p.yellow, floorPhysMat, archParent);
                CreateWallSconce(new Vector3(-12.16f, 3.1f, z), p.emissiveStrip, p.pipeGrey, decorParent);
            }

            float[] southXs = { -7.5f, 3.5f };
            for (int i = 0; i < southXs.Length; i++)
            {
                CreateBox($"Pillar_South_{i}", new Vector3(southXs[i], 4.4f, -12.42f), new Vector3(0.58f, 8.8f, 0.38f), envLayer, p.yellow, floorPhysMat, archParent);
                CreateWallSconce(new Vector3(southXs[i], 3.1f, -12.16f), p.emissiveStrip, p.pipeGrey, decorParent);
            }

            // Continuous horizontal overhead pipes around ALL 4 upper walls (Y = 7.45m) + corner elbows
            const float pipeY = 7.45f;
            const float pipeDiam = 0.52f;
            CreatePipeRun("OverheadPipe_East",  new Vector3( 11.95f, pipeY,  0.15f), Vector3.forward, 24.4f, pipeDiam, p.pipeGrey, decorParent);
            CreatePipeRun("OverheadPipe_West",  new Vector3(-11.95f, pipeY,  0.15f), Vector3.forward, 24.4f, pipeDiam, p.pipeGrey, decorParent);
            CreatePipeRun("OverheadPipe_South", new Vector3(  0.00f, pipeY, -11.95f), Vector3.right,  24.0f, pipeDiam, p.pipeGrey, decorParent);
            CreatePipeRun("OverheadPipe_North", new Vector3(  0.00f, pipeY,  12.25f), Vector3.right,  24.0f, pipeDiam, p.pipeGrey, decorParent);

            // Corner elbow joints connecting the 4 continuous wall pipes
            Vector3[] pipeCorners =
            {
                new Vector3( 11.95f, pipeY, -11.95f),
                new Vector3(-11.95f, pipeY, -11.95f),
                new Vector3( 11.95f, pipeY,  12.25f),
                new Vector3(-11.95f, pipeY,  12.25f)
            };
            for (int i = 0; i < pipeCorners.Length; i++)
            {
                GameObject elbow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                elbow.name = $"PipeCornerJoint_{i}";
                elbow.isStatic = true;
                UnityEngine.Object.DestroyImmediate(elbow.GetComponent<Collider>());
                elbow.transform.SetParent(decorParent, false);
                elbow.transform.position = pipeCorners[i];
                elbow.transform.localScale = Vector3.one * (pipeDiam * 1.18f);
                elbow.GetComponent<MeshRenderer>().sharedMaterial = p.pipeGrey;
            }

            // Vertical pipe drop in SE corner matching reference image
            CreatePipeRun("CornerPipe_SE", new Vector3(11.95f, 3.72f, -4.6f), Vector3.up, 7.45f, 0.46f, p.pipeGrey, decorParent);
        }

        private static void CreateWallSconce(Vector3 pos, Material bulbMat, Material capMat, Transform parent)
        {
            // Clean industrial bulkhead sconce (replaces stray V-shaped wall bracket)
            GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bulb.name = "WallSconce";
            bulb.isStatic = true;
            UnityEngine.Object.DestroyImmediate(bulb.GetComponent<Collider>());
            bulb.transform.SetParent(parent, false);
            bulb.transform.position = pos;
            bulb.transform.localScale = new Vector3(0.24f, 0.22f, 0.24f);
            bulb.GetComponent<MeshRenderer>().sharedMaterial = bulbMat;

            GameObject baseCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            baseCap.name = "SconceCapTop";
            baseCap.isStatic = true;
            UnityEngine.Object.DestroyImmediate(baseCap.GetComponent<Collider>());
            baseCap.transform.SetParent(bulb.transform, false);
            baseCap.transform.localPosition = new Vector3(0f, 0.65f, 0f);
            baseCap.transform.localScale = new Vector3(1.15f, 0.22f, 1.15f);
            baseCap.GetComponent<MeshRenderer>().sharedMaterial = capMat;

            GameObject botCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            botCap.name = "SconceCapBottom";
            botCap.isStatic = true;
            UnityEngine.Object.DestroyImmediate(botCap.GetComponent<Collider>());
            botCap.transform.SetParent(bulb.transform, false);
            botCap.transform.localPosition = new Vector3(0f, -0.65f, 0f);
            botCap.transform.localScale = new Vector3(1.15f, 0.22f, 1.15f);
            botCap.GetComponent<MeshRenderer>().sharedMaterial = capMat;
        }

        private static void CreatePipeRun(string objName, Vector3 centerPos, Vector3 axisDir, float totalLength, float diameter, Material mat, Transform parent)
        {
            Vector3 dir = axisDir.normalized;
            Quaternion runRot = Quaternion.FromToRotation(Vector3.up, dir);

            GameObject pipeFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/ThirdParty/Kenney_ConveyorKit/pipe-large-long.fbx");
            if (pipeFbx != null && totalLength >= 2f)
            {
                GameObject runRoot = new GameObject(objName);
                runRoot.isStatic = true;
                runRoot.transform.SetParent(parent, false);
                runRoot.transform.SetPositionAndRotation(centerPos, runRot);

                // Measure native longest axis of pipe-large-long.fbx once so segments ALWAYS align end-to-end along local +Y
                GameObject probe = InstantiateVisualModel(
                    "Assets/Art/ThirdParty/Kenney_ConveyorKit/pipe-large-long.fbx",
                    "PipeProbe",
                    runRoot.transform,
                    Vector3.zero,
                    Quaternion.identity,
                    Vector3.one,
                    overrideMat: mat,
                    markStatic: true);

                Quaternion segAlignRot = Quaternion.identity;
                if (probe != null && TryGetCombinedLocalBounds(probe.transform, out Bounds pb))
                {
                    if (pb.size.x >= pb.size.y && pb.size.x >= pb.size.z)
                        segAlignRot = Quaternion.Euler(0f, 0f, 90f);
                    else if (pb.size.z >= pb.size.y && pb.size.z >= pb.size.x)
                        segAlignRot = Quaternion.Euler(90f, 0f, 0f);
                    else
                        segAlignRot = Quaternion.identity;
                }
                if (probe != null) UnityEngine.Object.DestroyImmediate(probe);

                int segs = Mathf.Max(1, Mathf.RoundToInt(totalLength / 2.2f));
                float step = totalLength / segs;
                float halfLen = totalLength * 0.5f;

                for (int i = 0; i < segs; i++)
                {
                    float yOff = -halfLen + (i + 0.5f) * step;
                    GameObject segPivot = new GameObject($"{objName}_Seg_{i}");
                    segPivot.isStatic = true;
                    segPivot.transform.SetParent(runRoot.transform, false);
                    segPivot.transform.localPosition = new Vector3(0f, yOff, 0f);
                    segPivot.transform.localRotation = Quaternion.identity;

                    GameObject segMesh = InstantiateVisualModel(
                        "Assets/Art/ThirdParty/Kenney_ConveyorKit/pipe-large-long.fbx",
                        "PipeMesh",
                        segPivot.transform,
                        Vector3.zero,
                        segAlignRot,
                        Vector3.one,
                        overrideMat: mat,
                        markStatic: true);

                    if (segMesh != null)
                    {
                        // Fit inside segPivot so pipe length fills step * 1.03f seamlessly along local +Y
                        segMesh.transform.localRotation = segAlignRot;
                        if (TryGetCombinedLocalBounds(segPivot.transform, out Bounds sb) &&
                            sb.size.x > 0.001f && sb.size.y > 0.001f && sb.size.z > 0.001f)
                        {
                            Vector3 fitScale = new Vector3(diameter / sb.size.x, (step * 1.03f) / sb.size.y, diameter / sb.size.z);
                            segPivot.transform.localScale = fitScale;
                            Vector3 centerOffset = Vector3.Scale(sb.center, fitScale);
                            segPivot.transform.localPosition = new Vector3(-centerOffset.x, yOff - centerOffset.y, -centerOffset.z);
                        }
                    }
                }
                return;
            }

            GameObject pipe = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pipe.name = objName;
            pipe.isStatic = true;
            UnityEngine.Object.DestroyImmediate(pipe.GetComponent<Collider>());
            pipe.transform.SetParent(parent, false);
            pipe.transform.SetPositionAndRotation(centerPos, runRot);
            pipe.transform.localScale = new Vector3(diameter, totalLength * 0.5f, diameter);
            pipe.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void CreateCenterPlaySquareAndReadyPads(
            Transform archParent,
            Transform mechParent,
            int envLayer,
            int ignoreRaycastLayer,
            LobbyPalette p,
            TMP_Text readyBoardLabel)
        {
            Vector3 center = new Vector3(-0.4f, 0f, 0.6f);

            // Steel-blue tiled central play square
            CreateDecalLine("BluePlaySquare", new Vector3(center.x, 0.005f, center.z), new Vector3(12.2f, 0.01f, 12.2f), p.blueTile, archParent);

            // Diagonal yellow/black hazard border strips on West, South, East edges of the play square
            CreateDecalLine("HazardStrip_W", new Vector3(center.x - 5.65f, 0.012f, center.z - 0.8f), new Vector3(0.55f, 0.01f, 4.6f), p.hazard, archParent);
            CreateDecalLine("HazardStrip_S", new Vector3(center.x + 1.4f, 0.012f, center.z - 5.65f), new Vector3(4.6f, 0.01f, 0.55f), p.hazard, archParent);
            CreateDecalLine("HazardStrip_N", new Vector3(center.x, 0.012f, center.z + 5.65f), new Vector3(4.6f, 0.01f, 0.55f), p.hazard, archParent);

            // Concentric painted yellow rings (inner r = 1.65, outer r = 3.55)
            CreateFloorRing("CenterRing_Inner", new Vector3(center.x, 0.015f, center.z), 1.55f, 1.72f, p.yellow, archParent);
            CreateFloorRing("CenterRing_Outer", new Vector3(center.x, 0.015f, center.z), 3.45f, 3.65f, p.yellow, archParent);

            // 8 Colorful Numbered Ready Pads (1..8) around the outer ring
            Color[] padColors =
            {
                new Color(0.96f, 0.84f, 0.20f, 1f), // 1 Yellow
                new Color(0.92f, 0.30f, 0.28f, 1f), // 2 Red
                new Color(0.32f, 0.78f, 0.38f, 1f), // 3 Green
                new Color(0.95f, 0.54f, 0.18f, 1f), // 4 Orange
                new Color(0.96f, 0.64f, 0.22f, 1f), // 5 Amber
                new Color(0.32f, 0.52f, 0.90f, 1f), // 6 Blue
                new Color(0.28f, 0.74f, 0.92f, 1f), // 7 Cyan
                new Color(0.72f, 0.42f, 0.86f, 1f)  // 8 Purple
            };

            GameObject readyRoot = new GameObject("LobbyReadyBoard");
            readyRoot.AddComponent<NetworkObject>();

            Transform[] padTransforms = new Transform[8];
            Renderer[] padRenderers = new Renderer[8];

            for (int i = 0; i < 8; i++)
            {
                float angleDeg = -135f + i * 45f;
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 padPos = new Vector3(
                    center.x + Mathf.Cos(rad) * 3.55f,
                    0.02f,
                    center.z + Mathf.Sin(rad) * 3.55f);

                GameObject padHolder = new GameObject($"ReadyPad_{i + 1}");
                padHolder.transform.SetParent(readyRoot.transform, false);
                padHolder.transform.position = padPos;

                // White/grey outer rim disc
                GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rim.name = "Rim";
                UnityEngine.Object.DestroyImmediate(rim.GetComponent<Collider>());
                rim.transform.SetParent(padHolder.transform, false);
                rim.transform.localScale = new Vector3(1.55f, 0.015f, 1.55f);
                rim.GetComponent<MeshRenderer>().sharedMaterial = p.creamWall;

                // Colored inner glowing pad
                Material padMat = EnsureUrpMaterial($"Assets/Materials/ReadyPad_{i + 1}.mat", null, padColors[i], 0.35f);
                GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = "Disc";
                UnityEngine.Object.DestroyImmediate(disc.GetComponent<Collider>());
                disc.transform.SetParent(padHolder.transform, false);
                disc.transform.localPosition = new Vector3(0f, 0.012f, 0f);
                disc.transform.localScale = new Vector3(1.26f, 0.016f, 1.26f);
                MeshRenderer discMr = disc.GetComponent<MeshRenderer>();
                discMr.sharedMaterial = padMat;

                // Flat floor number label (1..8)
                CreateWorldTextLabel(
                    $"Num_{i + 1}",
                    (i + 1).ToString(),
                    new Vector3(0f, 0.04f, 0f),
                    Quaternion.Euler(90f, 0f, 0f),
                    52,
                    0.095f,
                    Color.white,
                    padHolder.transform);

                padTransforms[i] = padHolder.transform;
                padRenderers[i] = discMr;
            }

            LobbyReadyBoard readyBoard = readyRoot.AddComponent<LobbyReadyBoard>();
            readyBoard.Configure(padTransforms, padRenderers, readyBoardLabel);

            // 4 Mini Trampolines around the blue play square (matching reference image!)
            CreateMiniTrampoline("Trampoline_Yellow", new Vector3(center.x - 4.5f, 0f, center.z - 4.3f), p.yellow, p.trampoline, p.pipeGrey, envLayer, ignoreRaycastLayer, mechParent);
            CreateMiniTrampoline("Trampoline_Purple", new Vector3(center.x - 4.6f, 0f, center.z + 4.4f), p.purple, p.trampoline, p.pipeGrey, envLayer, ignoreRaycastLayer, mechParent);
            CreateMiniTrampoline("Trampoline_Orange", new Vector3(center.x + 4.4f, 0f, center.z + 4.6f), p.orange, p.trampoline, p.pipeGrey, envLayer, ignoreRaycastLayer, mechParent);
            CreateMiniTrampoline("Trampoline_Blue", new Vector3(center.x + 4.5f, 0f, center.z - 3.6f), p.blue, p.trampoline, p.pipeGrey, envLayer, ignoreRaycastLayer, mechParent);
        }

        private static void CreateFloorRing(string objName, Vector3 centerPos, float innerR, float outerR, Material mat, Transform parent)
        {
            const int segments = 40;
            GameObject ringRoot = new GameObject(objName);
            ringRoot.isStatic = true;
            ringRoot.transform.SetParent(parent, false);
            ringRoot.transform.position = centerPos;

            float midR = (innerR + outerR) * 0.5f;
            float thickness = Mathf.Max(0.05f, outerR - innerR);
            float segLen = (2f * Mathf.PI * midR) / segments * 1.08f;

            for (int i = 0; i < segments; i++)
            {
                float ang = (i / (float)segments) * Mathf.PI * 2f;
                GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"Seg_{i}";
                seg.isStatic = true;
                UnityEngine.Object.DestroyImmediate(seg.GetComponent<Collider>());
                seg.transform.SetParent(ringRoot.transform, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(ang) * midR, 0f, Mathf.Sin(ang) * midR);
                seg.transform.localRotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f);
                seg.transform.localScale = new Vector3(thickness, 0.01f, segLen);
                seg.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
        }

        private static void CreateMiniTrampoline(
            string objName,
            Vector3 pos,
            Material rimMat,
            Material matSurface,
            Material legMat,
            int envLayer,
            int ignoreRaycastLayer,
            Transform parent)
        {
            GameObject root = new GameObject(objName);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            // Colored padded outer ring
            GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "TrampolineRim";
            rim.layer = envLayer;
            rim.transform.SetParent(root.transform, false);
            rim.transform.localPosition = new Vector3(0f, 0.30f, 0f);
            rim.transform.localScale = new Vector3(2.15f, 0.09f, 2.15f);
            rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;

            // Dark bouncy center mat + optional Kenney Platformer spring visual
            GameObject surface = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            surface.name = "TrampolineMat";
            surface.layer = envLayer;
            surface.transform.SetParent(root.transform, false);
            surface.transform.localPosition = new Vector3(0f, 0.33f, 0f);
            surface.transform.localScale = new Vector3(1.70f, 0.07f, 1.70f);
            surface.GetComponent<MeshRenderer>().sharedMaterial = matSurface;

            InstantiateVisualModel(
                "Assets/ImportedAssets/Kenney_PlatformerKit/spring.fbx",
                "TrampolineSpringVisual",
                root.transform,
                new Vector3(0f, 0.02f, 0f),
                Quaternion.identity,
                new Vector3(1.85f, 0.55f, 1.85f),
                overrideMat: rimMat,
                markStatic: false);

            // 6 short steel legs
            for (int i = 0; i < 6; i++)
            {
                float rad = (i * 60f) * Mathf.Deg2Rad;
                GameObject leg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                leg.name = $"Leg_{i}";
                UnityEngine.Object.DestroyImmediate(leg.GetComponent<Collider>());
                leg.transform.SetParent(root.transform, false);
                leg.transform.localPosition = new Vector3(Mathf.Cos(rad) * 0.92f, 0.14f, Mathf.Sin(rad) * 0.92f);
                leg.transform.localScale = new Vector3(0.08f, 0.14f, 0.08f);
                leg.GetComponent<MeshRenderer>().sharedMaterial = legMat;
            }

            // Bounce trigger above surface
            GameObject trigGo = new GameObject("BounceTrigger");
            trigGo.layer = ignoreRaycastLayer;
            trigGo.transform.SetParent(root.transform, false);
            trigGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            CylinderColliderFallback(trigGo, 0.95f);

            BouncePad pad = trigGo.AddComponent<BouncePad>();
            pad.Configure(surface.transform, 8.2f);

            SavePlaceholderTemplate("Assets/Prefabs/LobbyPlaceholders/PF_Trampoline.prefab", root);
        }

        private static void CylinderColliderFallback(GameObject go, float radius)
        {
            SphereCollider col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = radius;
        }

        private static TMP_Text CreateElevatedHostPlatform(
            Transform archParent,
            Transform decorParent,
            int envLayer,
            int ignoreRaycastLayer,
            LobbyPalette p,
            PhysicsMaterial floorPhysMat)
        {
            // East Elevated Platform matching reference image (X: 7.4..12.2, Z: 0.8..7.6, deck top Y = 1.55)
            Vector3 deckCenter = new Vector3(9.8f, 1.42f, 4.2f);
            CreateBox("HostDeck_Surface", deckCenter, new Vector3(4.8f, 0.26f, 6.8f), envLayer, p.floor, floorPhysMat, archParent);
            CreateBox("HostDeck_TrimY", new Vector3(9.8f, 1.38f, 4.2f), new Vector3(4.95f, 0.18f, 6.95f), envLayer, p.yellow, floorPhysMat, archParent);

            // Solid steel support legs (all with BoxColliders)
            float[] legXs = { 7.65f, 11.95f };
            float[] legZs = { 1.1f, 4.2f, 7.3f };
            for (int ix = 0; ix < legXs.Length; ix++)
            {
                for (int iz = 0; iz < legZs.Length; iz++)
                {
                    CreateBox($"HostLeg_{ix}_{iz}", new Vector3(legXs[ix], 0.68f, legZs[iz]), new Vector3(0.24f, 1.36f, 0.24f), envLayer, p.yellow, floorPhysMat, archParent);
                }
            }

            // Yellow safety railings ONLY along the West edge of the deck (South & North ramp entrances stay 100% unobstructed)
            CreateBox("HostRail_TopW", new Vector3(7.48f, 2.38f, 4.2f), new Vector3(0.12f, 0.10f, 6.8f), envLayer, p.yellow, floorPhysMat, archParent);
            CreateBox("HostRail_MidW", new Vector3(7.48f, 1.96f, 4.2f), new Vector3(0.10f, 0.08f, 6.8f), envLayer, p.yellow, floorPhysMat, archParent);
            for (int i = 0; i < 5; i++)
            {
                float rz = 1.0f + i * 1.6f;
                CreateBox($"HostRailPost_{i}", new Vector3(7.48f, 1.98f, rz), new Vector3(0.12f, 0.90f, 0.12f), envLayer, p.yellow, floorPhysMat, archParent);
            }

            // Wide gentle South entry ramp ONLY (orange North ramp removed so extended conveyor can reach the East wall cleanly!)
            GameObject southRamp = CreateBox("HostRamp_South", new Vector3(9.75f, 0.66f, -1.25f), new Vector3(3.6f, 0.26f, 4.52f), envLayer, p.floor, floorPhysMat, archParent);
            southRamp.transform.rotation = Quaternion.Euler(-20.25f, 0f, 0f);
            GameObject southRailL = CreateBox("HostRampRail_L", new Vector3(7.92f, 1.24f, -1.25f), new Vector3(0.14f, 0.14f, 4.52f), envLayer, p.yellow, floorPhysMat, archParent);
            southRailL.transform.rotation = Quaternion.Euler(-20.25f, 0f, 0f);
            GameObject southRailR = CreateBox("HostRampRail_R", new Vector3(11.58f, 1.24f, -1.25f), new Vector3(0.14f, 0.14f, 4.52f), envLayer, p.yellow, floorPhysMat, archParent);
            southRailR.transform.rotation = Quaternion.Euler(-20.25f, 0f, 0f);

            // Giant Red Start Button (Root NetworkObject on top of the Host Platform, raised clearly above yellow pedestal)
            GameObject hostBtnRoot = new GameObject("LobbyHostButton");
            hostBtnRoot.transform.position = new Vector3(10.0f, 1.55f, 4.2f);
            hostBtnRoot.AddComponent<NetworkObject>();

            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = "HostButton_Pedestal";
            pedestal.layer = envLayer;
            pedestal.transform.SetParent(hostBtnRoot.transform, false);
            pedestal.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            pedestal.transform.localScale = new Vector3(1.75f, 0.24f, 1.75f);
            pedestal.GetComponent<MeshRenderer>().sharedMaterial = p.yellow;
            pedestal.GetComponent<Collider>().sharedMaterial = floorPhysMat;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "HostButton_RedCap";
            cap.layer = envLayer;
            cap.transform.SetParent(hostBtnRoot.transform, false);
            cap.transform.localPosition = new Vector3(0f, 0.68f, 0f);
            cap.transform.localScale = new Vector3(1.38f, 0.22f, 1.38f);
            MeshRenderer capRend = cap.GetComponent<MeshRenderer>();
            capRend.sharedMaterial = p.hostBtn;
            cap.GetComponent<Collider>().sharedMaterial = floorPhysMat;

            GameObject btnModel = InstantiateVisualModel(
                "Assets/ImportedAssets/Kenney_PlatformerKit/button-round.fbx",
                "HostButton_Model",
                cap.transform,
                Vector3.zero,
                Quaternion.identity,
                Vector3.one,
                overrideMat: p.hostBtn,
                markStatic: false);
            if (btnModel != null)
            {
                FitVisualModelToBox(btnModel, new Vector3(1.05f, 1.85f, 1.05f), uniformScale: false, restOnBottom: false);
                capRend.enabled = false;
                Renderer firstModelRend = btnModel.GetComponentInChildren<Renderer>();
                if (firstModelRend != null) capRend = (MeshRenderer)firstModelRend;
            }

            // Warning beacon beside Host Start Button (with solid BoxCollider on base)
            GameObject beaconAnchor = CreateBox("HostStart_BeaconBase", new Vector3(11.35f, 1.65f, 5.65f), new Vector3(0.55f, 0.20f, 0.55f), envLayer, p.yellow, floorPhysMat, archParent);
            InstantiateVisualModel(
                "Assets/Art/ThirdParty/Kenney_ConveyorKit/warning-orange.fbx",
                "HostStart_WarningBeacon",
                beaconAnchor.transform,
                new Vector3(0f, 0.5f, 0f),
                Quaternion.identity,
                new Vector3(1.6f, 4.5f, 1.6f),
                overrideMat: null,
                markStatic: true);

            SphereCollider trig = hostBtnRoot.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.78f, 0f);
            trig.radius = 1.25f;
            hostBtnRoot.layer = ignoreRaycastLayer;

            // Industrial LED Monitor "JOGADORES: 0/8" on East Wall with clean visible frame border & padded TMP text
            CreateIndustrialMonitorPanel("ReadyBoard", new Vector3(12.22f, 5.45f, 4.2f), Quaternion.Euler(0f, 90f, 0f), new Vector2(4.6f, 1.45f), p.yellow, p.darkScreen, decorParent);
            TMP_Text readyLabel = CreateWorldTmpPanelText(
                "ReadyBoard_Text",
                "JOGADORES: 0/8",
                new Vector3(12.00f, 5.45f, 4.2f),
                Quaternion.Euler(0f, 90f, 0f),
                new Vector2(3.95f, 0.98f),
                new Color(1f, 0.84f, 0.2f, 1f),
                2.0f, 6.2f,
                decorParent);

            // Industrial Status Monitor below LED board (clean border + padded auto-sized TMP)
            CreateIndustrialMonitorPanel("StartSign", new Vector3(12.22f, 3.45f, 4.2f), Quaternion.Euler(0f, 90f, 0f), new Vector2(4.2f, 1.45f), p.orange, p.darkScreen, decorParent);
            TMP_Text startLabel = CreateWorldTmpPanelText(
                "StartSign_Text",
                "INICIAR PARTIDA\n(Bate no Botão!)",
                new Vector3(12.00f, 3.45f, 4.2f),
                Quaternion.Euler(0f, 90f, 0f),
                new Vector2(3.55f, 0.98f),
                new Color(1f, 0.92f, 0.76f, 1f),
                1.6f, 4.2f,
                decorParent);

            LobbyHostButton hostBtn = hostBtnRoot.AddComponent<LobbyHostButton>();
            hostBtn.ConfigureReferences(cap.transform, capRend, startLabel, new Vector3(0f, -0.14f, 0f));

            SavePlaceholderTemplate("Assets/Prefabs/LobbyPlaceholders/PF_HostButton.prefab", hostBtnRoot);
            return readyLabel;
        }

        private static void CreateIndustrialMonitorPanel(
            string prefix,
            Vector3 localPos,
            Quaternion localRot,
            Vector2 panelSize,
            Material frameMat,
            Material screenMat,
            Transform parent)
        {
            // Uses LOCAL position & rotation so panels parented to stations NEVER float away to world origin!
            GameObject root = new GameObject($"{prefix}_Monitor");
            root.isStatic = true;
            root.transform.SetParent(parent, false);
            root.transform.SetLocalPositionAndRotation(localPos, localRot);

            // Solid outer industrial frame slightly larger than the dark screen face so a clean colored border is ALWAYS visible
            CreateStaticVisualCube($"{prefix}_OuterFrame", Vector3.zero, new Vector3(panelSize.x, panelSize.y, 0.20f), frameMat, root.transform);
            CreateStaticVisualCube($"{prefix}_ScreenFace", new Vector3(0f, 0f, -0.11f), new Vector3(panelSize.x - 0.36f, panelSize.y - 0.32f, 0.04f), screenMat, root.transform);
        }

        private static void CreateIndustrialLoadingBay(
            Transform archParent,
            Transform decorParent,
            int envLayer,
            LobbyPalette p,
            PhysicsMaterial floorPhysMat)
        {
            // Tidy Southeast Corner Storage Bay tucked against the SE walls (X: +7.4..+12.2, Z: -12.2..-7.2)
            // Leaves a wide 100% unobstructed corridor between the blue central mat and the Host START ramp!
            CreateDecalLine("LoadingBay_FloorPad", new Vector3(9.8f, 0.008f, -9.7f), new Vector3(4.8f, 0.01f, 5.0f), p.darkScreen, archParent);
            CreateDecalLine("LoadingBay_HazardN", new Vector3(9.8f, 0.014f, -7.15f), new Vector3(5.0f, 0.01f, 0.36f), p.hazard, archParent);
            CreateDecalLine("LoadingBay_HazardW", new Vector3(7.35f, 0.014f, -9.7f), new Vector3(0.36f, 0.01f, 5.2f), p.hazard, archParent);

            // 2 Wooden Shipping Pallets tucked neatly against the South & East corner walls (real CC0 Wood_Pallet.fbx!)
            Material palletMat = EnsureUrpMaterial(
                "Assets/Materials/IndustrialWoodPallet_URP.mat",
                "Assets/ImportedAssets/IndustrialDetails/Wood_Pallet/Wood_Pallet_Base_Color.png",
                Color.white,
                0.18f);
            Vector3[] palletPositions =
            {
                new Vector3( 8.9f, 0.11f, -11.0f),
                new Vector3(11.1f, 0.11f, -10.8f)
            };
            for (int i = 0; i < palletPositions.Length; i++)
            {
                GameObject pallet = CreateBox($"ShippingPallet_{i + 1}", palletPositions[i], new Vector3(1.9f, 0.22f, 1.7f), envLayer, p.cardboard, floorPhysMat, archParent);
                MeshRenderer pmr = pallet.GetComponent<MeshRenderer>();
                GameObject vis = InstantiateVisualModel(
                    "Assets/ImportedAssets/IndustrialDetails/Wood_Pallet/Wood_Pallet.fbx",
                    "PalletVisual",
                    pallet.transform,
                    Vector3.zero,
                    Quaternion.identity,
                    Vector3.one,
                    overrideMat: palletMat,
                    markStatic: true);
                if (vis != null)
                {
                    FitVisualModelToBox(vis, Vector3.one, uniformScale: false, restOnBottom: false);
                    if (pmr != null) pmr.enabled = false;
                }
            }

            // 3 Real 3D Industrial Barrels grouped neatly beside the East wall of the storage corner
            CreateFactoryBarrel("LoadingBarrel_Yellow", new Vector3(11.4f, 0.56f, -8.8f), p.yellow,  envLayer, floorPhysMat, decorParent);
            CreateFactoryBarrel("LoadingBarrel_Red",    new Vector3(11.4f, 0.56f, -7.8f), p.hostBtn, envLayer, floorPhysMat, decorParent);
            CreateFactoryBarrel("LoadingBarrel_Blue",   new Vector3(10.5f, 0.56f, -8.3f), p.blue,    envLayer, floorPhysMat, decorParent);
        }

        private static void CreateWestConveyorAndFan(
            Transform mechParent,
            Transform decorParent,
            int envLayer,
            int ignoreRaycastLayer,
            LobbyPalette p,
            PhysicsMaterial conveyorPhysMat,
            PhysicsMaterial floorPhysMat)
        {
            // West Wall Conveyor Tunnel Exit Portal (black/yellow hazard arch at X = -12.35, Z = -2.0 — belt flows INTO this tunnel!)
            CreateStaticVisualCube("ConveyorTunnel_Top", new Vector3(-12.32f, 1.85f, -2.0f), new Vector3(0.45f, 0.40f, 3.4f), p.hazard, decorParent);
            CreateStaticVisualCube("ConveyorTunnel_L", new Vector3(-12.32f, 0.90f, -3.55f), new Vector3(0.45f, 1.80f, 0.35f), p.hazard, decorParent);
            CreateStaticVisualCube("ConveyorTunnel_R", new Vector3(-12.32f, 0.90f, -0.45f), new Vector3(0.45f, 1.80f, 0.35f), p.hazard, decorParent);
            CreateStaticVisualCube("ConveyorTunnel_Dark", new Vector3(-12.42f, 0.90f, -2.0f), new Vector3(0.12f, 1.65f, 2.8f), p.darkScreen, decorParent);

            // East Wall Origin Dispenser Machine near Host Platform (X = 11.85, Z = 9.40, facing West -X!)
            CreateBox("ConveyorOrigin_Housing", new Vector3(11.85f, 1.25f, 9.40f), new Vector3(1.25f, 2.50f, 2.90f), envLayer, p.blue, floorPhysMat, decorParent);
            CreateStaticVisualCube("ConveyorOrigin_TopTrim", new Vector3(11.65f, 2.38f, 9.40f), new Vector3(1.40f, 0.32f, 3.05f), p.hazard, decorParent);
            CreateStaticVisualCube("ConveyorOrigin_DarkMouth", new Vector3(11.18f, 0.95f, 9.40f), new Vector3(0.08f, 1.65f, 2.35f), p.darkScreen, decorParent);
            for (int s = 0; s < 6; s++)
            {
                float sz = 8.45f + s * 0.38f;
                CreateStaticVisualCube($"OriginCurtainStrip_{s}", new Vector3(11.10f, 1.15f, sz), new Vector3(0.04f, 1.35f, 0.28f), p.pipeGrey, decorParent);
            }

            // 1) Extended North Conveyor Run: flows WEST (-X, Euler 0,-90,0) from East Wall Dispenser (X=11.15) to NW Corner (X=-8.20)
            CreateConveyorBelt("Conveyor_NorthRun", new Vector3(1.48f, 0.18f, 9.40f), new Vector3(2.4f, 0.20f, 19.35f), Quaternion.Euler(0f, -90f, 0f), 2.1f, envLayer, ignoreRaycastLayer, p.conveyor, conveyorPhysMat, mechParent, uvTileY: 10.6f);

            // 2) Clean Flush NW 90-degree Corner (LEFT turn: East +X -> South -Z, inner corner at SE, outer arc at NW!)
            Material leftCurveMat = EnsureCurvedConveyorMaterial(isRightTurn: false);
            Material rightCurveMat = EnsureCurvedConveyorMaterial(isRightTurn: true);

            GameObject nwCorner = CreateBox("Conveyor_NWCorner", new Vector3(-9.4f, 0.18f, 9.40f), new Vector3(2.4f, 0.20f, 2.4f), envLayer, leftCurveMat, conveyorPhysMat, mechParent);
            nwCorner.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            GameObject nwTrigGo = new GameObject("Conveyor_NWCorner_Trigger");
            nwTrigGo.layer = ignoreRaycastLayer;
            nwTrigGo.transform.SetParent(nwCorner.transform, false);
            nwTrigGo.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            BoxCollider nwTrig = nwTrigGo.AddComponent<BoxCollider>();
            nwTrig.isTrigger = true;
            nwTrig.size = new Vector3(0.95f, 2.2f, 0.95f);
            nwTrigGo.AddComponent<ConveyorBelt>().Configure(new Vector3(0.85f, 0f, -0.52f), 2.1f, null, Vector2.zero);

            // 3) Main West Conveyor running SOUTH (-Z, Euler 0,180,0) from NW Corner (Z = 8.20) toward SW Corner (Z = -0.80)
            CreateConveyorBelt("Conveyor_WestMain", new Vector3(-9.4f, 0.18f, 3.70f), new Vector3(2.4f, 0.20f, 9.00f), Quaternion.Euler(0f, 180f, 0f), 2.1f, envLayer, ignoreRaycastLayer, p.conveyor, conveyorPhysMat, mechParent, uvTileY: 5.0f);

            // 4) Clean Flush SW 90-degree Corner (RIGHT turn: North +Z -> West -X, inner corner at NW, outer arc at SE!)
            GameObject cornerBelt = CreateBox("Conveyor_WestCorner", new Vector3(-9.4f, 0.18f, -2.0f), new Vector3(2.4f, 0.20f, 2.4f), envLayer, rightCurveMat, conveyorPhysMat, mechParent);
            cornerBelt.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            GameObject cornerTrigGo = new GameObject("Conveyor_WestCorner_Trigger");
            cornerTrigGo.layer = ignoreRaycastLayer;
            cornerTrigGo.transform.SetParent(cornerBelt.transform, false);
            cornerTrigGo.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            BoxCollider cornerTrig = cornerTrigGo.AddComponent<BoxCollider>();
            cornerTrig.isTrigger = true;
            cornerTrig.size = new Vector3(0.95f, 2.2f, 0.95f);
            ConveyorBelt cornerScript = cornerTrigGo.AddComponent<ConveyorBelt>();
            cornerScript.Configure(new Vector3(0.52f, 0f, -0.85f), 2.1f, null, Vector2.zero);

            // 5) Exit Feeder Conveyor running WEST (-X, Euler 0,-90,0) straight INTO the dark tunnel hole under the fan!
            CreateConveyorBelt("Conveyor_WestFeeder", new Vector3(-11.45f, 0.18f, -2.0f), new Vector3(2.4f, 0.20f, 1.70f), Quaternion.Euler(0f, -90f, 0f), 2.1f, envLayer, ignoreRaycastLayer, p.conveyor, conveyorPhysMat, mechParent, uvTileY: 1.0f);

            // Large Circular Industrial Wall Fan above the West tunnel blowing East (+X) with Stretched Wind Streaks
            CreateIndustrialFan(mechParent, envLayer, ignoreRaycastLayer, p.pipeGrey, p.yellow, floorPhysMat);

            // Real 3D Industrial Barrels beside the West wall (zero primitive cylinders!)
            CreateFactoryBarrel("Barrel_Blue_1",   new Vector3(-11.4f, 0.56f,  1.8f), p.blue,    envLayer, floorPhysMat, decorParent);
            CreateFactoryBarrel("Barrel_Yellow_1", new Vector3(-11.4f, 0.56f,  3.0f), p.yellow,  envLayer, floorPhysMat, decorParent);
            CreateFactoryBarrel("Barrel_Red_1",    new Vector3(-11.4f, 0.56f,  4.2f), p.hostBtn, envLayer, floorPhysMat, decorParent);
        }

        private static void SavePlaceholderTemplate(string prefabPath, GameObject sourceObj)
        {
            if (sourceObj == null) return;
            PrefabUtility.SaveAsPrefabAsset(sourceObj, prefabPath);
        }

        private static void CreateFactoryBarrel(string objName, Vector3 pos, Material mat, int envLayer, PhysicsMaterial physMat, Transform parent)
        {
            GameObject barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            barrel.name = objName;
            barrel.layer = envLayer;
            barrel.transform.SetParent(parent, false);
            barrel.transform.position = pos;
            barrel.transform.localScale = new Vector3(0.84f, 0.56f, 0.84f);
            barrel.GetComponent<Collider>().sharedMaterial = physMat;

            MeshRenderer mr = barrel.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            // Use detailed CC0 Industrial Barrels (Water_Barrel for blue, ExplosiveBarrel tinted cleanly for yellow/red)
            bool isBlue = objName.ToLowerInvariant().Contains("blue");
            string fbxPath = isBlue
                ? "Assets/ImportedAssets/IndustrialDetails/Water_Barrel/Water_Barrel.fbx"
                : "Assets/ImportedAssets/IndustrialDetails/ExplosiveBarrel/ExplosiveBarrel.fbx";
            string texPath = isBlue
                ? "Assets/ImportedAssets/IndustrialDetails/Water_Barrel/Water_Barrel_Base_Color.png"
                : "Assets/ImportedAssets/IndustrialDetails/ExplosiveBarrel/ExplosiveBarrel_Base_Color.png";

            Color tint = Color.white;
            string matSuffix = "Red";
            if (isBlue)
            {
                tint = new Color(0.75f, 0.88f, 1.0f, 1f);
                matSuffix = "Blue";
            }
            else if (objName.ToLowerInvariant().Contains("yellow"))
            {
                tint = new Color(1.0f, 0.86f, 0.36f, 1f);
                matSuffix = "Yellow";
            }

            Material detailedBarrelMat = EnsureUrpMaterial($"Assets/Materials/IndustrialBarrel_{matSuffix}_URP.mat", texPath, tint, 0.28f);

            GameObject vis = InstantiateVisualModel(
                fbxPath,
                "BarrelVisual",
                barrel.transform,
                Vector3.zero,
                Quaternion.identity,
                Vector3.one,
                overrideMat: detailedBarrelMat,
                markStatic: true);
            if (vis != null)
            {
                FitVisualModelToBox(vis, new Vector3(1.04f, 2.0f, 1.04f), uniformScale: false, restOnBottom: false);
                mr.enabled = false;
            }
        }

        private static void CreateOverheadGantryCranes(Transform decorParent, int envLayer, LobbyPalette p)
        {
            // Overhead gantry rail spanning above the Toy Story plush wall
            CreateStaticVisualCube("GantryRail_Beam", new Vector3(0f, 8.05f, 10.6f), new Vector3(24.2f, 0.36f, 0.44f), p.yellow, decorParent);

            // 2 Toy Story-style 3-Prong Mechanical Claws physically anchored to moving trolleys on the yellow rail (NON-static so trolley & cable never detach!)
            float[] clawXs = { -5.0f, 4.2f };
            for (int i = 0; i < clawXs.Length; i++)
            {
                GameObject trolley = new GameObject($"ToyStoryClaw_Trolley_{i + 1}");
                trolley.transform.SetParent(decorParent, false);
                trolley.transform.position = new Vector3(clawXs[i], 8.05f, 10.6f);

                // Yellow wheeled gantry trolley straddling the yellow rail (NOT static!)
                GameObject tBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tBody.name = "TrolleyBody";
                UnityEngine.Object.DestroyImmediate(tBody.GetComponent<Collider>());
                tBody.transform.SetParent(trolley.transform, false);
                tBody.transform.localPosition = Vector3.zero;
                tBody.transform.localScale = new Vector3(1.18f, 0.48f, 0.66f);
                tBody.GetComponent<MeshRenderer>().sharedMaterial = p.yellow;

                GameObject tMotor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tMotor.name = "TrolleyMotor";
                UnityEngine.Object.DestroyImmediate(tMotor.GetComponent<Collider>());
                tMotor.transform.SetParent(trolley.transform, false);
                tMotor.transform.localPosition = new Vector3(0f, -0.32f, 0f);
                tMotor.transform.localScale = new Vector3(0.56f, 0.28f, 0.52f);
                tMotor.GetComponent<MeshRenderer>().sharedMaterial = p.pipeGrey;

                // Pendulum pivot anchored INSIDE TrolleyMotor so top of cable is ALWAYS physically attached to the trolley!
                GameObject pendulum = new GameObject("ClawPendulum");
                pendulum.transform.SetParent(trolley.transform, false);
                pendulum.transform.localPosition = new Vector3(0f, -0.30f, 0f);

                // Vertical steel cable extending seamlessly from inside the motor (0) down to the claw head (-1.95)
                GameObject cable = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                cable.name = "ClawCable";
                UnityEngine.Object.DestroyImmediate(cable.GetComponent<Collider>());
                cable.transform.SetParent(pendulum.transform, false);
                cable.transform.localPosition = new Vector3(0f, -0.95f, 0f);
                cable.transform.localScale = new Vector3(0.08f, 0.98f, 0.08f);
                cable.GetComponent<MeshRenderer>().sharedMaterial = p.darkScreen;

                // Metallic cylindrical claw servo head + yellow collar
                GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                head.name = "ClawHead";
                UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
                head.transform.SetParent(pendulum.transform, false);
                head.transform.localPosition = new Vector3(0f, -2.02f, 0f);
                head.transform.localScale = new Vector3(0.58f, 0.24f, 0.58f);
                head.GetComponent<MeshRenderer>().sharedMaterial = p.pipeGrey;

                GameObject collar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                collar.name = "ClawCollar";
                UnityEngine.Object.DestroyImmediate(collar.GetComponent<Collider>());
                collar.transform.SetParent(pendulum.transform, false);
                collar.transform.localPosition = new Vector3(0f, -1.84f, 0f);
                collar.transform.localScale = new Vector3(0.66f, 0.08f, 0.66f);
                collar.GetComponent<MeshRenderer>().sharedMaterial = p.yellow;

                // 3 Articulated Curved Metallic Prongs spaced 120° apart (classic Toy Story claw silhouette!)
                for (int k = 0; k < 3; k++)
                {
                    GameObject prongPivot = new GameObject($"ClawProng_{k}");
                    prongPivot.transform.SetParent(pendulum.transform, false);
                    prongPivot.transform.localPosition = new Vector3(0f, -2.20f, 0f);
                    prongPivot.transform.localRotation = Quaternion.Euler(0f, k * 120f, 0f);

                    // Upper angled arm spreading outward
                    GameObject upper = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    upper.name = "UpperArm";
                    UnityEngine.Object.DestroyImmediate(upper.GetComponent<Collider>());
                    upper.transform.SetParent(prongPivot.transform, false);
                    upper.transform.localPosition = new Vector3(0.32f, -0.26f, 0f);
                    upper.transform.localRotation = Quaternion.Euler(0f, 0f, 38f);
                    upper.transform.localScale = new Vector3(0.11f, 0.68f, 0.14f);
                    upper.GetComponent<MeshRenderer>().sharedMaterial = p.pipeGrey;

                    // Lower curved hook angling back inward
                    GameObject lower = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    lower.name = "LowerHook";
                    UnityEngine.Object.DestroyImmediate(lower.GetComponent<Collider>());
                    lower.transform.SetParent(prongPivot.transform, false);
                    lower.transform.localPosition = new Vector3(0.38f, -0.76f, 0f);
                    lower.transform.localRotation = Quaternion.Euler(0f, 0f, -28f);
                    lower.transform.localScale = new Vector3(0.10f, 0.58f, 0.12f);
                    lower.GetComponent<MeshRenderer>().sharedMaterial = p.pipeGrey;
                }

                LobbyClawMotion motion = trolley.AddComponent<LobbyClawMotion>();
                motion.Configure(pendulum.transform, 2.4f, 0.32f, i * 2.1f);
            }
            _ = envLayer;
        }

        private static void CreateConveyorBelt(
            string beltName,
            Vector3 pos,
            Vector3 scale,
            Quaternion rot,
            float speed,
            int envLayer,
            int ignoreRaycastLayer,
            Material beltMat,
            PhysicsMaterial beltPhysMat,
            Transform parent,
            float uvTileY = 4f)
        {
            GameObject belt = GameObject.CreatePrimitive(PrimitiveType.Cube);
            belt.name = beltName;
            belt.layer = envLayer;
            belt.transform.SetParent(parent, false);
            belt.transform.SetPositionAndRotation(pos, rot);
            belt.transform.localScale = scale;

            // Give each belt segment proportional chevron UV tiling so short entry & long main belts match cleanly!
            Material segMat = new Material(beltMat);
            segMat.mainTextureScale = new Vector2(1f, uvTileY);
            if (segMat.HasProperty("_BaseMap")) segMat.SetTextureScale("_BaseMap", new Vector2(1f, uvTileY));
            string segMatPath = $"Assets/Materials/Conveyor_{beltName}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(segMatPath) != null) AssetDatabase.DeleteAsset(segMatPath);
            AssetDatabase.CreateAsset(segMat, segMatPath);

            MeshRenderer mr = belt.GetComponent<MeshRenderer>();
            mr.sharedMaterial = segMat;
            Collider col = belt.GetComponent<Collider>();
            col.sharedMaterial = beltPhysMat;

            // Attach Kenney ConveyorKit side-bar rails visually (zero colliders; keeps ConveyorBelt physics intact)
            if (AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/ThirdParty/Kenney_ConveyorKit/conveyor-bars-sides.fbx") != null)
            {
                int tiles = Mathf.Max(1, Mathf.RoundToInt(scale.z / 2.6f));
                for (int t = 0; t < tiles; t++)
                {
                    float localZ = -0.5f + ((t + 0.5f) / tiles);
                    InstantiateVisualModel(
                        "Assets/Art/ThirdParty/Kenney_ConveyorKit/conveyor-bars-sides.fbx",
                        $"{beltName}_Rail_{t}",
                        belt.transform,
                        new Vector3(0f, -0.35f, localZ),
                        Quaternion.identity,
                        new Vector3(1.02f / Mathf.Max(0.1f, scale.x) * 2.2f, 1.0f / Mathf.Max(0.1f, scale.y) * 0.25f, 1.0f / tiles * 1.1f),
                        overrideMat: null,
                        markStatic: true);
                }
            }

            GameObject triggerGo = new GameObject($"{beltName}_Trigger");
            triggerGo.layer = ignoreRaycastLayer;
            triggerGo.transform.SetParent(belt.transform, false);
            triggerGo.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            BoxCollider trig = triggerGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = new Vector3(0.98f, 2.2f, 0.98f);

            ConveyorBelt script = triggerGo.AddComponent<ConveyorBelt>();
            // +1 UV scroll moves the chevron texture forward along local +Z, 100% synced with arrow tip & physics push!
            script.Configure(Vector3.forward, speed, mr, new Vector2(0f, 1f));

            SavePlaceholderTemplate("Assets/Prefabs/LobbyPlaceholders/PF_ConveyorBelt.prefab", belt);
        }

        private static void CreateIndustrialFan(
            Transform parent,
            int envLayer,
            int ignoreRaycastLayer,
            Material housingMat,
            Material bladeMat,
            PhysicsMaterial floorPhysMat)
        {
            GameObject fanRoot = new GameObject("IndustrialFan");
            fanRoot.transform.SetParent(parent, false);
            fanRoot.transform.SetPositionAndRotation(new Vector3(-12.20f, 3.35f, -2.0f), Quaternion.Euler(0f, 90f, 0f));

            // Solid outer hitbox collider covering housing & safety grille so players never clip into blades
            GameObject fanColliderGo = new GameObject("FanSolidCollider");
            fanColliderGo.layer = envLayer;
            fanColliderGo.transform.SetParent(fanRoot.transform, false);
            fanColliderGo.transform.localPosition = new Vector3(0f, 0f, 0.35f);
            BoxCollider solidCol = fanColliderGo.AddComponent<BoxCollider>();
            solidCol.size = new Vector3(3.4f, 3.4f, 0.85f);
            solidCol.sharedMaterial = floorPhysMat;

            // Dark recessed interior backing
            GameObject recess = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            recess.name = "FanRecessBack";
            recess.isStatic = true;
            UnityEngine.Object.DestroyImmediate(recess.GetComponent<Collider>());
            recess.transform.SetParent(fanRoot.transform, false);
            recess.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            recess.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            recess.transform.localScale = new Vector3(3.15f, 0.06f, 3.15f);
            Material darkMat = AssetDatabase.LoadAssetAtPath<Material>(DarkScreenMaterialPath) ?? housingMat;
            recess.GetComponent<MeshRenderer>().sharedMaterial = darkMat;

            // 12-segment hollow circular industrial duct rim (open front, deep industrial shroud)
            const int rimSegs = 12;
            const float rimRadius = 1.62f;
            for (int i = 0; i < rimSegs; i++)
            {
                float a = (i / (float)rimSegs) * Mathf.PI * 2f;
                GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"FanRim_{i:00}";
                seg.isStatic = true;
                UnityEngine.Object.DestroyImmediate(seg.GetComponent<Collider>());
                seg.transform.SetParent(fanRoot.transform, false);
                seg.transform.localPosition = new Vector3(Mathf.Cos(a) * rimRadius, Mathf.Sin(a) * rimRadius, 0.38f);
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                seg.transform.localScale = new Vector3(0.24f, 0.94f, 0.72f);
                seg.GetComponent<MeshRenderer>().sharedMaterial = housingMat;
            }

            // Rotating blades pivot with central motor hub + 6 pitched yellow industrial blades
            GameObject bladesPivot = new GameObject("FanBladesPivot");
            bladesPivot.transform.SetParent(fanRoot.transform, false);
            bladesPivot.transform.localPosition = new Vector3(0f, 0f, 0.34f);

            GameObject hub = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            hub.name = "FanMotorHub";
            UnityEngine.Object.DestroyImmediate(hub.GetComponent<Collider>());
            hub.transform.SetParent(bladesPivot.transform, false);
            hub.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            hub.transform.localScale = new Vector3(0.68f, 0.18f, 0.68f);
            hub.GetComponent<MeshRenderer>().sharedMaterial = bladeMat;

            const int bladeCount = 6;
            for (int i = 0; i < bladeCount; i++)
            {
                GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blade.name = $"FanBlade_{i}";
                blade.layer = ignoreRaycastLayer;
                UnityEngine.Object.DestroyImmediate(blade.GetComponent<Collider>());
                blade.transform.SetParent(bladesPivot.transform, false);
                float angle = i * (360f / bladeCount);
                blade.transform.localRotation = Quaternion.Euler(0f, 0f, angle) * Quaternion.Euler(0f, 24f, 0f);
                blade.transform.localPosition = Quaternion.Euler(0f, 0f, angle) * new Vector3(0f, 0.85f, 0f);
                blade.transform.localScale = new Vector3(0.42f, 1.18f, 0.06f);
                blade.GetComponent<MeshRenderer>().sharedMaterial = bladeMat;
            }

            // Front protective metal safety grille (4 crossbars + 2 concentric rings facing the arena)
            for (int i = 0; i < 4; i++)
            {
                GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = $"FanGrilleBar_{i}";
                bar.isStatic = true;
                UnityEngine.Object.DestroyImmediate(bar.GetComponent<Collider>());
                bar.transform.SetParent(fanRoot.transform, false);
                bar.transform.localPosition = new Vector3(0f, 0f, 0.72f);
                bar.transform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
                bar.transform.localScale = new Vector3(3.15f, 0.06f, 0.05f);
                bar.GetComponent<MeshRenderer>().sharedMaterial = housingMat;
            }
            float[] ringRadii = { 0.65f, 1.18f };
            for (int r = 0; r < ringRadii.Length; r++)
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = (i / 12f) * Mathf.PI * 2f;
                    GameObject rSeg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    rSeg.name = $"FanGrilleRing_{r}_{i:00}";
                    rSeg.isStatic = true;
                    UnityEngine.Object.DestroyImmediate(rSeg.GetComponent<Collider>());
                    rSeg.transform.SetParent(fanRoot.transform, false);
                    rSeg.transform.localPosition = new Vector3(Mathf.Cos(a) * ringRadii[r], Mathf.Sin(a) * ringRadii[r], 0.72f);
                    rSeg.transform.localRotation = Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg);
                    rSeg.transform.localScale = new Vector3(0.05f, ringRadii[r] * 0.56f, 0.05f);
                    rSeg.GetComponent<MeshRenderer>().sharedMaterial = housingMat;
                }
            }

            GameObject windZone = new GameObject("VentForceZone");
            windZone.layer = ignoreRaycastLayer;
            windZone.transform.SetParent(fanRoot.transform, false);
            windZone.transform.localPosition = new Vector3(0f, 0f, 5.0f);
            BoxCollider windCol = windZone.AddComponent<BoxCollider>();
            windCol.isTrigger = true;
            windCol.size = new Vector3(3.8f, 3.2f, 9.0f);

            VentForceZone vent = windZone.AddComponent<VentForceZone>();
            vent.ConfigureVisuals(bladesPivot.transform, bladesPivot.transform);

            SavePlaceholderTemplate("Assets/Prefabs/LobbyPlaceholders/PF_IndustrialFan.prefab", fanRoot);
        }

        private static void CreateDropSpawnerStation(
            Transform parent,
            int envLayer,
            int ignoreRaycastLayer,
            Material baseMat,
            Material capMat,
            Material chuteMat,
            GameObject[] spawnPrefabs)
        {
            GameObject dropRoot = new GameObject("DropSpawnerStation");
            if (parent != null)
            {
                dropRoot.transform.SetParent(parent, false);
            }
            dropRoot.transform.position = new Vector3(-4.8f, 0f, 6.8f);
            dropRoot.AddComponent<NetworkObject>();

            GameObject basePedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            basePedestal.name = "DropButton_Base";
            basePedestal.layer = envLayer;
            basePedestal.transform.SetParent(dropRoot.transform, false);
            basePedestal.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            basePedestal.transform.localScale = new Vector3(1.5f, 0.06f, 1.5f);
            basePedestal.GetComponent<MeshRenderer>().sharedMaterial = baseMat;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "DropButton_Cap";
            cap.layer = envLayer;
            cap.transform.SetParent(dropRoot.transform, false);
            cap.transform.localPosition = new Vector3(0f, 0.16f, 0f);
            cap.transform.localScale = new Vector3(1.25f, 0.06f, 1.25f);
            cap.GetComponent<MeshRenderer>().sharedMaterial = capMat;

            SphereCollider trig = dropRoot.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.25f, 0f);
            trig.radius = 0.78f;
            dropRoot.layer = ignoreRaycastLayer;

            // Invisible drop spawn point (removed ugly floating yellow ceiling cylinder!)
            GameObject spawnPoint = new GameObject("ChuteSpawnPoint");
            spawnPoint.transform.SetParent(dropRoot.transform, false);
            spawnPoint.transform.position = new Vector3(-4.8f, 5.5f, 7.2f);

            DropSpawnerButton spawner = dropRoot.AddComponent<DropSpawnerButton>();
            spawner.ConfigureReferences(cap.transform, spawnPoint.transform, spawnPrefabs);
        }

        private static void CreateFactoryExtraProps(
            Transform decorParent,
            int envLayer,
            LobbyPalette p,
            PhysicsMaterial floorPhysMat)
        {
            // 1. Pallet Jack (Porta-Paletes) parked neatly beside the SE Loading Bay (Forklift removed as requested!)
            PlaceDetailedFactoryProp(
                "Factory_PalletJack",
                "Assets/ImportedAssets/FactoryExtras/PalletTruck/PalletTruck.fbx",
                "Assets/ImportedAssets/FactoryExtras/PalletTruck/PalletTruck_Base_Color.png",
                new Vector3(7.6f, 0.58f, -8.2f),
                Quaternion.Euler(0f, 125f, 0f),
                new Vector3(0.85f, 1.15f, 1.65f),
                envLayer, floorPhysMat, decorParent);

            // 2. Platform Cargo Trolley parked along the South wall (east of Map Selector)
            PlaceDetailedFactoryProp(
                "Factory_CargoTrolley",
                "Assets/ImportedAssets/FactoryExtras/Platform_Trolley/Platform_Trolley.fbx",
                "Assets/ImportedAssets/FactoryExtras/Platform_Trolley/Platform_Trolley_Base_Color.png",
                new Vector3(4.1f, 0.50f, -11.2f),
                Quaternion.Euler(0f, -18f, 0f),
                new Vector3(1.15f, 1.00f, 1.75f),
                envLayer, floorPhysMat, decorParent);

            // 3. Fire Extinguisher mounted against the yellow East pillar
            PlaceDetailedFactoryProp(
                "Factory_FireExtinguisher",
                "Assets/ImportedAssets/FactoryExtras/Fire_Extinguisher/Fire_extinguisher.fbx",
                "Assets/ImportedAssets/FactoryExtras/Fire_Extinguisher/Fire_extinguisher_Base_Color.png",
                new Vector3(11.98f, 0.42f, 0.80f),
                Quaternion.Euler(0f, -90f, 0f),
                new Vector3(0.32f, 0.84f, 0.32f),
                envLayer, floorPhysMat, decorParent);

            // 4. Electrical Control Panel mounted on East wall near Host START ramp
            PlaceDetailedFactoryProp(
                "Factory_ElectricalBox",
                "Assets/ImportedAssets/FactoryExtras/ElectricalBox/ElectricalBox.fbx",
                "Assets/ImportedAssets/FactoryExtras/ElectricalBox/ElectricalBox_Base_Color.png",
                new Vector3(12.28f, 1.85f, -2.9f),
                Quaternion.Euler(0f, -90f, 0f),
                new Vector3(0.75f, 1.10f, 0.36f),
                envLayer, floorPhysMat, decorParent);

            // 5. Yellow Caution Wet-Floor Signs beside Conveyor & Loading Bay
            PlaceDetailedFactoryProp(
                "Factory_CautionSign_1",
                "Assets/ImportedAssets/FactoryExtras/CautionSign_WetFloor/Caution_Sign.fbx",
                "Assets/ImportedAssets/FactoryExtras/CautionSign_WetFloor/Caution_Sign_Base_Color.png",
                new Vector3(-7.4f, 0.36f, -1.3f),
                Quaternion.Euler(0f, 35f, 0f),
                new Vector3(0.45f, 0.72f, 0.45f),
                envLayer, floorPhysMat, decorParent);
            PlaceDetailedFactoryProp(
                "Factory_CautionSign_2",
                "Assets/ImportedAssets/FactoryExtras/CautionSign_WetFloor/Caution_Sign.fbx",
                "Assets/ImportedAssets/FactoryExtras/CautionSign_WetFloor/Caution_Sign_Base_Color.png",
                new Vector3(6.8f, 0.36f, -7.2f),
                Quaternion.Euler(0f, -40f, 0f),
                new Vector3(0.45f, 0.72f, 0.45f),
                envLayer, floorPhysMat, decorParent);

            // 6. Industrial Generator tucked in the NW corner
            PlaceDetailedFactoryProp(
                "Factory_Generator",
                "Assets/ImportedAssets/FactoryExtras/Generator/Generator.fbx",
                "Assets/ImportedAssets/FactoryExtras/Generator/Generator_Base_Color.png",
                new Vector3(-11.4f, 0.55f, 6.8f),
                Quaternion.Euler(0f, 90f, 0f),
                new Vector3(1.15f, 1.10f, 1.60f),
                envLayer, floorPhysMat, decorParent);

            _ = p;
        }

        private static void PlaceDetailedFactoryProp(
            string objName,
            string fbxPath,
            string baseColorTexPath,
            Vector3 worldPos,
            Quaternion worldRot,
            Vector3 colliderSize,
            int envLayer,
            PhysicsMaterial physMat,
            Transform parent)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath) == null) return;

            GameObject colBox = CreateBox(objName, worldPos, colliderSize, envLayer, null, physMat, parent);
            colBox.transform.rotation = worldRot;
            Material propMat = EnsureUrpMaterial($"Assets/Materials/{objName}_URP.mat", baseColorTexPath, Color.white, 0.24f);

            GameObject vis = InstantiateVisualModel(
                fbxPath,
                $"{objName}_Visual",
                colBox.transform,
                Vector3.zero,
                Quaternion.identity,
                Vector3.one,
                overrideMat: propMat,
                markStatic: true);
            if (vis != null)
            {
                FitVisualModelToBox(vis, Vector3.one, uniformScale: false, restOnBottom: false);
                colBox.GetComponent<MeshRenderer>().enabled = false;
            }
        }

        private static void CreateInvisibleBarrier(
            string objName,
            Vector3 pos,
            Vector3 size,
            int envLayer,
            PhysicsMaterial physMat,
            Transform parent)
        {
            GameObject go = new GameObject(objName);
            go.layer = envLayer;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.size = size;
            col.sharedMaterial = physMat;
        }

        private static TMP_Text CreateWorldTmpPanelText(
            string objName,
            string text,
            Vector3 localPos,
            Quaternion localRot,
            Vector2 boxSize,
            Color color,
            float minFontSize,
            float maxFontSize,
            Transform parent)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, localRot);

            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            TMP_FontAsset cartoonFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/Fredoka-Bold SDF.asset");
            if (cartoonFont != null) tmp.font = cartoonFont;
            tmp.text = text;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = minFontSize;
            tmp.fontSizeMax = maxFontSize;
            tmp.enableWordWrapping = true;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.margin = new Vector4(0.14f, 0.08f, 0.14f, 0.08f);
            tmp.rectTransform.sizeDelta = boxSize;
            return tmp;
        }

        private static TextMesh CreateWorldTextLabel(
            string objName,
            string text,
            Vector3 localPos,
            Quaternion localRot,
            int fontSize,
            float charSize,
            Color color,
            Transform parent)
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(localPos, localRot);

            TextMesh tm = go.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
            {
                tm.font = font;
                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                if (mr != null && font.material != null)
                {
                    mr.sharedMaterial = font.material;
                }
            }

            tm.text = text;
            tm.fontSize = fontSize;
            tm.characterSize = charSize;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;
            return tm;
        }

        private static void CreateWallStartButton(
            int envLayer,
            int ignoreRaycastLayer,
            Material plateMat,
            Material redBtnMat)
        {
            // Placed on South Wall facing +Z into the lobby
            GameObject root = new GameObject("LobbyHostButton");
            root.transform.SetPositionAndRotation(new Vector3(-1.5f, 1.35f, -12.35f), Quaternion.identity);
            root.AddComponent<NetworkObject>();

            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "WallButton_Plate";
            plate.layer = envLayer;
            plate.transform.SetParent(root.transform, false);
            plate.transform.localScale = new Vector3(2.8f, 2.5f, 0.25f);
            plate.GetComponent<MeshRenderer>().sharedMaterial = plateMat;

            GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cap.name = "WallButton_RedCap";
            cap.layer = envLayer;
            cap.transform.SetParent(root.transform, false);
            cap.transform.localPosition = new Vector3(0f, -0.05f, 0.28f);
            cap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            cap.transform.localScale = new Vector3(1.55f, 0.22f, 1.55f);
            MeshRenderer capRend = cap.GetComponent<MeshRenderer>();
            capRend.sharedMaterial = redBtnMat;

            SphereCollider trig = root.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, -0.05f, 0.55f);
            trig.radius = 1.15f;
            root.layer = ignoreRaycastLayer;

            TMP_Text wallLabel = CreateWorldTmpPanelText(
                "WallStartLabel",
                "INICIAR PARTIDA\n(Bate no Botão!)",
                new Vector3(0f, 1.85f, 0.20f),
                Quaternion.Euler(0f, 180f, 0f),
                new Vector2(3.4f, 1.0f),
                Color.white,
                1.8f, 4.8f,
                root.transform);

            LobbyHostButton hostBtn = root.AddComponent<LobbyHostButton>();
            hostBtn.ConfigureReferences(cap.transform, capRend, wallLabel, new Vector3(0f, 0f, -0.18f));
        }

        private static void CreateWardrobeStation(
            int envLayer,
            int ignoreRaycastLayer,
            Material wallMat,
            Material trimMat,
            Material charBtnMat,
            Material colorBtnMat,
            PhysicsMaterial floorPhysMat)
        {
            // Southwest Corner Industrial Lockers Block + Delimited Floor Trigger Zone that opens the Peluches Menu!
            GameObject root = new GameObject("LobbyWardrobeStation");
            root.transform.SetPositionAndRotation(new Vector3(-9.5f, 0f, -9.8f), Quaternion.Euler(0f, 45f, 0f));

            Material darkMat = AssetDatabase.LoadAssetAtPath<Material>(DarkScreenMaterialPath) ?? wallMat;
            Material pipeMat = AssetDatabase.LoadAssetAtPath<Material>(PipeGreyMaterialPath) ?? wallMat;
            Material glowMat = AssetDatabase.LoadAssetAtPath<Material>(EmissiveStripMaterialPath) ?? trimMat;

            // 3 Detailed CC0 Industrial Metal Lockers (doors, handles, vents) aligned side by side against the corner wall
            Material lockerDetailMat = EnsureUrpMaterial(
                "Assets/Materials/IndustrialLocker_URP.mat",
                "Assets/ImportedAssets/IndustrialDetails/Locker/Locker_Base_Color.png",
                Color.white,
                0.26f);
            float[] lockerXs = { -1.22f, 0f, 1.22f };
            for (int i = 0; i < lockerXs.Length; i++)
            {
                GameObject lockerCol = CreateBox($"IndustrialLocker_{i + 1}", new Vector3(lockerXs[i], 1.30f, -0.75f), new Vector3(1.16f, 2.60f, 0.86f), envLayer, colorBtnMat, floorPhysMat, root.transform, true);
                GameObject lockerVis = InstantiateVisualModel(
                    "Assets/ImportedAssets/IndustrialDetails/Locker/Locker.fbx",
                    $"LockerModel_{i + 1}",
                    lockerCol.transform,
                    Vector3.zero,
                    Quaternion.Euler(0f, 90f, 0f),
                    Vector3.one,
                    overrideMat: lockerDetailMat,
                    markStatic: true);
                if (lockerVis != null)
                {
                    FitVisualModelToBox(lockerVis, Vector3.one, uniformScale: false, restOnBottom: false);
                    lockerCol.GetComponent<MeshRenderer>().enabled = false;
                }
            }

            // Clean fixed "VESTIÁRIO" industrial header mounted directly on top of the lockers (local space — zero floating!)
            CreateIndustrialMonitorPanel("WardrobeSignPanel", new Vector3(0f, 3.18f, -0.68f), Quaternion.Euler(0f, 180f, 0f), new Vector2(3.6f, 0.92f), trimMat, darkMat, root.transform);
            CreateWorldTmpPanelText(
                "WardrobeSignTitle",
                "VESTIÁRIO",
                new Vector3(0f, 3.18f, -0.52f),
                Quaternion.Euler(0f, 180f, 0f),
                new Vector2(3.1f, 0.60f),
                new Color(1f, 0.88f, 0.34f, 1f),
                2.0f, 5.2f,
                root.transform);

            // Dedicated warm illumination over the lockers
            GameObject lightGo = new GameObject("WardrobeLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 3.35f, 0.85f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 5.5f;
            l.intensity = 1.6f;
            l.color = new Color(1f, 0.93f, 0.80f, 1f);
            l.shadows = LightShadows.None;

            // Clearly delimited rectangular floor activation zone in front of the lockers (mat + glowing border)
            CreateStaticVisualCube("WardrobeZone_Mat", new Vector3(0f, 0.015f, 1.05f), new Vector3(3.6f, 0.03f, 2.1f), darkMat, root.transform);
            CreateStaticVisualCube("WardrobeZone_BorderF", new Vector3(0f, 0.032f, 2.06f), new Vector3(3.72f, 0.02f, 0.12f), glowMat, root.transform);
            CreateStaticVisualCube("WardrobeZone_BorderB", new Vector3(0f, 0.032f, 0.04f), new Vector3(3.72f, 0.02f, 0.12f), glowMat, root.transform);
            CreateStaticVisualCube("WardrobeZone_BorderL", new Vector3(-1.80f, 0.032f, 1.05f), new Vector3(0.12f, 0.02f, 2.14f), glowMat, root.transform);
            CreateStaticVisualCube("WardrobeZone_BorderR", new Vector3( 1.80f, 0.032f, 1.05f), new Vector3(0.12f, 0.02f, 2.14f), glowMat, root.transform);

            CreateWorldTmpPanelText(
                "WardrobeZone_FloorHint",
                "ENTRAR PARA TROCAR SKIN",
                new Vector3(0f, 0.05f, 1.05f),
                Quaternion.Euler(90f, 180f, 0f),
                new Vector2(3.2f, 0.75f),
                new Color(1f, 0.92f, 0.64f, 1f),
                1.4f, 3.0f,
                root.transform);

            // BoxCollider Trigger Zone -> opens Menu de Peluches when the local player steps in!
            GameObject triggerGo = new GameObject("WardrobeTriggerZone");
            triggerGo.layer = ignoreRaycastLayer;
            triggerGo.transform.SetParent(root.transform, false);
            triggerGo.transform.localPosition = new Vector3(0f, 1.1f, 1.05f);
            BoxCollider trigCol = triggerGo.AddComponent<BoxCollider>();
            trigCol.isTrigger = true;
            trigCol.size = new Vector3(3.4f, 2.2f, 1.9f);

            LobbyWardrobeZone zone = triggerGo.AddComponent<LobbyWardrobeZone>();
            zone.ConfigureAssets(
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/UI_Panel_CardboardFrame.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/UI_Panel_CreamStitched.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/UI_Button_StitchedWhite.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Icons/Icon_Gira.png"),
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/Fredoka-Bold SDF.asset"));
            _ = charBtnMat;
        }

        private static void CreateMapSelectorStation(
            int envLayer,
            int ignoreRaycastLayer,
            Material boardMat,
            Material frameMat,
            Material btnMat,
            Texture2D[] mapPreviews,
            PhysicsMaterial floorPhysMat)
        {
            // Placed on South Wall facing North (+Z local) into the lobby.
            // Player facing South sees +X on LEFT ("<") and -X on RIGHT (">").
            GameObject root = new GameObject("LobbyMapSelectorStation");
            root.transform.SetPositionAndRotation(new Vector3(-1.6f, 0f, -12.35f), Quaternion.identity);
            root.AddComponent<NetworkObject>();

            Material blueMat = AssetDatabase.LoadAssetAtPath<Material>(IndustrialBlueMaterialPath) ?? frameMat;

            // Enlarged solid yellow industrial frame wrapping BOTH the preview image AND the map name bar with uniform border!
            CreateBox("MapPanel_Frame", new Vector3(0f, 2.30f, 0f), new Vector3(5.35f, 3.95f, 0.28f), envLayer, frameMat, floorPhysMat, root.transform, true);
            CreateStaticVisualCube("MapPanel_InnerRecess", new Vector3(0f, 2.30f, 0.14f), new Vector3(4.85f, 3.45f, 0.04f), boardMat, root.transform);

            // Screen Quad showing real map preview texture (neatly inside upper part of frame)
            Texture2D initialPreview = mapPreviews != null && mapPreviews.Length > 0 ? mapPreviews[0] : null;
            Material screenMat = EnsureUrpUnlitTextureMaterial(MapCarouselScreenMatPath, initialPreview);

            GameObject screenQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screenQuad.name = "MapPanel_PreviewScreen";
            UnityEngine.Object.DestroyImmediate(screenQuad.GetComponent<Collider>());
            screenQuad.transform.SetParent(root.transform, false);
            screenQuad.transform.localPosition = new Vector3(0f, 2.75f, 0.19f);
            screenQuad.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            screenQuad.transform.localScale = new Vector3(4.45f, 2.32f, 1f);
            MeshRenderer screenRend = screenQuad.GetComponent<MeshRenderer>();
            screenRend.sharedMaterial = screenMat;
            screenRend.shadowCastingMode = ShadowCastingMode.Off;
            screenRend.receiveShadows = false;

            // Map Name & Carousel Dot Bar neatly inside lower part of the yellow frame (ONLY "A Máquina de Garra"!)
            TMP_Text mapLabel = CreateWorldTmpPanelText(
                "MapSelectorDisplay",
                "A MÁQUINA DE GARRA\n●  (1/1)",
                new Vector3(0f, 1.08f, 0.20f),
                Quaternion.Euler(0f, 180f, 0f),
                new Vector2(4.40f, 0.72f),
                Color.white,
                1.6f, 4.0f,
                root.transform);

            // Left ("<") at +3.35f and Right (">") at -3.35f with icons clearly IN FRONT of the button face (+0.58f)
            Transform[] caps = new Transform[2];
            LobbyTriggerRelay[] relays = new LobbyTriggerRelay[2];
            string[] sym = { "<", ">" };
            float[] xs = { 3.35f, -3.35f };

            for (int i = 0; i < 2; i++)
            {
                CreateBox($"MapBtn_{i}_Console", new Vector3(xs[i], 0.95f, 0.08f), new Vector3(1.12f, 1.90f, 0.42f), envLayer, blueMat, floorPhysMat, root.transform, true);

                GameObject cap = CreateBox($"MapBtn_{i}_Cap", new Vector3(xs[i], 1.12f, 0.34f), new Vector3(0.86f, 0.86f, 0.24f), envLayer, btnMat, floorPhysMat, root.transform, true);
                GameObject btnVis = InstantiateVisualModel(
                    "Assets/Art/ThirdParty/Kenney_ConveyorKit/button-floor-square.fbx",
                    $"MapBtn_{i}_Model",
                    cap.transform,
                    Vector3.zero,
                    Quaternion.Euler(90f, 0f, 0f),
                    Vector3.one,
                    overrideMat: btnMat,
                    markStatic: false);
                if (btnVis != null)
                {
                    FitVisualModelToBox(btnVis, Vector3.one, uniformScale: false, restOnBottom: false);
                    cap.GetComponent<MeshRenderer>().enabled = false;
                }

                GameObject trigGo = new GameObject($"MapBtn_{i}_Trigger");
                trigGo.layer = ignoreRaycastLayer;
                trigGo.transform.SetParent(root.transform, false);
                trigGo.transform.localPosition = new Vector3(xs[i], 1.12f, 0.78f);
                BoxCollider trig = trigGo.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.size = new Vector3(1.35f, 2.1f, 1.5f);

                LobbyTriggerRelay relay = trigGo.AddComponent<LobbyTriggerRelay>();
                relay.Configure(i);

                // Measure actual front-most Z AND vertical center Y of the button model so "<" / ">" sit dead-center on the button face!
                float frontLocalZ = 0.46f;
                float centerLocalY = 1.12f;
                Bounds capWorld = new Bounds(cap.transform.position, Vector3.zero);
                bool anyR = false;
                foreach (Renderer rr in cap.GetComponentsInChildren<Renderer>(true))
                {
                    if (!rr.enabled) continue;
                    if (!anyR) { capWorld = rr.bounds; anyR = true; }
                    else capWorld.Encapsulate(rr.bounds);
                }
                if (anyR)
                {
                    Vector3 localFrontCenter = root.transform.InverseTransformPoint(new Vector3(capWorld.center.x, capWorld.center.y, capWorld.max.z));
                    frontLocalZ = localFrontCenter.z;
                    centerLocalY = localFrontCenter.y;
                }

                // Clean unscaled label positioned +0.06m in front of the visible brown button surface, dead-center in X & Y!
                CreateWorldTmpPanelText(
                    $"MapBtn_{i}_Label",
                    sym[i],
                    new Vector3(xs[i], centerLocalY, frontLocalZ + 0.06f),
                    Quaternion.Euler(0f, 180f, 0f),
                    new Vector2(0.76f, 0.76f),
                    Color.white,
                    3.5f, 7.2f,
                    root.transform);

                caps[i] = cap.transform;
                relays[i] = relay;
            }

            LobbyMapSelectorStation selector = root.AddComponent<LobbyMapSelectorStation>();
            selector.ConfigureReferences(caps, relays, mapLabel, screenRend, mapPreviews, new Vector3(0f, 0f, -0.14f));
        }

        private static void BuildToyStoryDisplayWall(
            Transform parent,
            int envLayer,
            Material giraMat,
            Material blueMat,
            Material orangeMat,
            Material yellowMat,
            Material plasticMat,
            Material emissiveStripMat,
            PhysicsMaterial floorPhysMat)
        {
            Mesh giraMesh = ExtractGiraMesh();

            GameObject backPanel = CreateBox("ShelfFrame_Back", new Vector3(0f, 4.0f, 13.7f), new Vector3(23.0f, 7.6f, 0.3f), envLayer, blueMat, null, parent);

            Color[] pastelColors =
            {
                new Color(0.98f, 0.86f, 0.42f, 1f),
                new Color(0.56f, 0.82f, 0.96f, 1f),
                new Color(0.62f, 0.92f, 0.70f, 1f),
                new Color(0.98f, 0.68f, 0.76f, 1f),
                new Color(0.82f, 0.72f, 0.98f, 1f)
            };

            Material[] backingMats = new Material[pastelColors.Length];
            Material[] extraPlushMats = new Material[pastelColors.Length];
            for (int c = 0; c < pastelColors.Length; c++)
            {
                backingMats[c] = EnsureUrpMaterial($"Assets/Materials/ShelfBack_{c}.mat", null, pastelColors[c], 0.14f);
                extraPlushMats[c] = EnsureUrpMaterial($"Assets/Materials/ToyPlushTint_{c}.mat", null, pastelColors[c], 0.15f);
            }

            float[] shelfHeights = { 1.45f, 3.25f, 5.05f, 6.85f };
            const int cols = 10;
            const float boxW = 2.0f;
            const float boxH = 1.65f;
            const float boxD = 1.1f;
            const float startX = -9.9f;
            const float stepX = 2.2f;
            const float wallZ = 13.05f;

            // Blue vertical steel rack uprights positioned strictly BETWEEN box bays (exact multiples of stepX=2.2 so P1..P8 are never cut!)
            float[] uprightXs = { -11.0f, -6.6f, -2.2f, 2.2f, 6.6f, 11.0f };
            for (int u = 0; u < uprightXs.Length; u++)
            {
                CreateStaticVisualCube($"ShelfUpright_{u}", new Vector3(uprightXs[u], 4.2f, wallZ - 0.50f), new Vector3(0.20f, 7.8f, 0.22f), blueMat, parent);
            }

            // Shelf horizontal yellow ledges + warm emissive light strips (row 0 is deeper & uses floorPhysMat for player spawns)
            for (int r = 0; r < shelfHeights.Length; r++)
            {
                float ledgeY = shelfHeights[r] - boxH * 0.5f - 0.08f;
                float depth = r == 0 ? boxD + 0.45f : boxD + 0.25f;
                float zPos = r == 0 ? wallZ - 0.10f : wallZ;
                CreateBox($"ShelfLedge_{r}", new Vector3(0f, ledgeY, zPos), new Vector3(22.8f, 0.16f, depth), envLayer, yellowMat, r == 0 ? floorPhysMat : null, parent);

                GameObject strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = $"ShelfLightStrip_{r}";
                UnityEngine.Object.DestroyImmediate(strip.GetComponent<Collider>());
                strip.transform.SetParent(parent, false);
                strip.transform.position = new Vector3(0f, shelfHeights[r] + boxH * 0.5f - 0.05f, wallZ - 0.25f);
                strip.transform.localScale = new Vector3(22.0f, 0.06f, 0.08f);
                strip.GetComponent<MeshRenderer>().sharedMaterial = emissiveStripMat;
            }

            Transform[] playerSpawns = new Transform[8];
            GameObject[] playerFigurines = new GameObject[8];
            Transform[] playerDoorPivots = new Transform[8];

            // 30 Toy Story Framed Boxes
            GameObject gridRoot = CreateFolderChild(parent, "DisplayBoxes_Grid").gameObject;
            for (int r = 0; r < shelfHeights.Length; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int idx = r * cols + c;
                    float bx = startX + c * stepX;
                    float by = shelfHeights[r];
                    bool isPlayerSlotBox = (r == 0 && c >= 1 && c <= 8);
                    int playerSlot = c - 1;

                    GameObject boxRoot = new GameObject($"DisplayBox_{idx:00}");
                    boxRoot.transform.SetParent(gridRoot.transform, false);
                    boxRoot.transform.position = new Vector3(bx, by, wallZ);

                    CreateStaticVisualCube("Back", new Vector3(0f, 0f, boxD * 0.45f), new Vector3(boxW, boxH, 0.08f), backingMats[idx % backingMats.Length], boxRoot.transform);
                    CreateStaticVisualCube("SideL", new Vector3(-boxW * 0.47f, 0f, 0f), new Vector3(0.1f, boxH, boxD), yellowMat, boxRoot.transform);
                    CreateStaticVisualCube("SideR", new Vector3(boxW * 0.47f, 0f, 0f), new Vector3(0.1f, boxH, boxD), yellowMat, boxRoot.transform);
                    CreateStaticVisualCube("Top", new Vector3(0f, boxH * 0.47f, 0f), new Vector3(boxW, 0.1f, boxD), orangeMat, boxRoot.transform);

                    // ONLY original intact static Gira in every shelf niche (zero off-theme farm/monster animals!)
                    GameObject figPivot = null;
                    if (giraMesh != null)
                    {
                        figPivot = new GameObject("StaticPlushFigurine");
                        figPivot.isStatic = !isPlayerSlotBox;
                        figPivot.transform.SetParent(boxRoot.transform, false);
                        float yaw = isPlayerSlotBox ? 180f : (180f + ((idx % 3) - 1) * 14f);
                        figPivot.transform.localPosition = new Vector3(0f, -boxH * 0.44f, 0.05f);
                        figPivot.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                        figPivot.transform.localScale = Vector3.one * 0.90f;

                        GameObject figMeshGo = new GameObject("GiraMesh");
                        figMeshGo.isStatic = !isPlayerSlotBox;
                        figMeshGo.transform.SetParent(figPivot.transform, false);
                        figMeshGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                        figMeshGo.AddComponent<MeshFilter>().sharedMesh = giraMesh;
                        MeshRenderer figMr = figMeshGo.AddComponent<MeshRenderer>();
                        figMr.sharedMaterial = giraMat;
                    }

                    // Bottom-hinged plastic front Quad (swings outward on player spawn boxes)
                    float glassSizeX = boxW - 0.16f;
                    float glassSizeY = boxH - 0.16f;
                    GameObject doorPivot = new GameObject("PlasticDoorPivot");
                    doorPivot.transform.SetParent(boxRoot.transform, false);
                    doorPivot.transform.localPosition = new Vector3(0f, -glassSizeY * 0.5f, -boxD * 0.48f);

                    GameObject glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    glass.name = "PlasticFront";
                    glass.layer = envLayer;
                    UnityEngine.Object.DestroyImmediate(glass.GetComponent<Collider>());
                    glass.transform.SetParent(doorPivot.transform, false);
                    glass.transform.localPosition = new Vector3(0f, glassSizeY * 0.5f, 0f);
                    glass.transform.localScale = new Vector3(glassSizeX, glassSizeY, 1f);
                    MeshRenderer glassMr = glass.GetComponent<MeshRenderer>();
                    glassMr.sharedMaterial = plasticMat;
                    glassMr.shadowCastingMode = ShadowCastingMode.Off;
                    glassMr.receiveShadows = false;

                    // Solid BoxCollider on the front plastic door so NO player or crate can walk into closed player boxes!
                    // (Swings open automatically with doorPivot when a player spawns and leaps out, then seals shut again.)
                    BoxCollider glassCol = glass.AddComponent<BoxCollider>();
                    glassCol.isTrigger = false;
                    glassCol.size = new Vector3(1.0f, 1.0f, 0.16f);
                    glassCol.sharedMaterial = floorPhysMat;

                    if (isPlayerSlotBox)
                    {
                        GameObject spawnPt = new GameObject($"BoxSpawnPoint_P{playerSlot + 1}");
                        spawnPt.transform.SetParent(boxRoot.transform, false);
                        spawnPt.transform.localPosition = new Vector3(0f, -0.68f, 0.05f);
                        spawnPt.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

                        Material tagBgMat = AssetDatabase.LoadAssetAtPath<Material>(DarkScreenMaterialPath) ?? blueMat;
                        CreateStaticVisualCube($"BoxTagPlate_P{playerSlot + 1}", new Vector3(0f, boxH * 0.47f, -boxD * 0.54f), new Vector3(0.66f, 0.30f, 0.04f), tagBgMat, boxRoot.transform);
                        CreateWorldTmpPanelText(
                            $"BoxTag_P{playerSlot + 1}",
                            $"P{playerSlot + 1}",
                            new Vector3(0f, boxH * 0.47f, -boxD * 0.58f),
                            Quaternion.identity,
                            new Vector2(0.58f, 0.26f),
                            Color.white,
                            1.4f, 3.2f,
                            boxRoot.transform);

                        playerSpawns[playerSlot] = spawnPt.transform;
                        playerFigurines[playerSlot] = figPivot;
                        playerDoorPivots[playerSlot] = doorPivot.transform;
                    }
                }
            }

            // Root NetworkObject managing the 8 Toy Story spawn boxes
            GameObject boxMgrGo = new GameObject("LobbySpawnBoxManager");
            boxMgrGo.AddComponent<NetworkObject>();
            LobbySpawnBoxManager boxMgr = boxMgrGo.AddComponent<LobbySpawnBoxManager>();
            boxMgr.Configure(playerSpawns, playerFigurines, playerDoorPivots);

            // 3 wide Spot Lights illuminating the display wall
            float[] spotXs = { -7.5f, 0f, 7.5f };
            for (int i = 0; i < spotXs.Length; i++)
            {
                GameObject spotGo = new GameObject($"WallSpotLight_{i}");
                spotGo.transform.SetParent(parent, false);
                spotGo.transform.position = new Vector3(spotXs[i], 7.4f, 8.8f);
                spotGo.transform.LookAt(new Vector3(spotXs[i], 3.8f, wallZ));
                Light spot = spotGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.spotAngle = 78f;
                spot.range = 14f;
                spot.intensity = 5.5f;
                spot.color = new Color(1f, 0.94f, 0.85f, 1f);
                spot.shadows = LightShadows.None;
            }

            SavePlaceholderTemplate("Assets/Prefabs/LobbyPlaceholders/PF_PlushShelf.prefab", parent.gameObject);
            _ = backPanel;
        }

        private static List<string> GetDisplayPlushFbxPaths()
        {
            List<string> paths = new List<string>();
            const string animalsDir = "Assets/ImportedAssets/Quaternius_Plushies";
            if (!AssetDatabase.IsValidFolder(animalsDir)) return paths;

            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { animalsDir });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.ToLowerInvariant().Contains("skeleton")) continue;
                paths.Add(path);
            }
            paths.Sort(StringComparer.OrdinalIgnoreCase);
            return paths;
        }

        private static Mesh ExtractGiraMesh()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(FbxPath);
            foreach (UnityEngine.Object obj in assets)
            {
                if (obj is Mesh m) return m;
            }
            return null;
        }

        private static void CreateStaticVisualCube(string objName, Vector3 localPos, Vector3 localScale, Material mat, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = objName;
            go.isStatic = true;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void SpawnInitialFactoryProps(
            Transform parent,
            GameObject netCratePrefab)
        {
            // 10 Realistic-Scale (0.85m, Mass=2) Stackable Cardboard Crates neatly on SE corner pallets & beside West conveyors
            Vector3[] cratePositions =
            {
                // West Conveyor shipping stacks
                new Vector3(-7.4f, 0.44f, -3.9f),
                new Vector3(-7.4f, 1.32f, -3.9f),
                new Vector3(-8.4f, 0.44f, -4.3f),
                new Vector3(-7.5f, 0.44f,  7.2f),
                new Vector3(-7.5f, 1.32f,  7.2f),
                new Vector3(-10.8f, 0.44f,  9.6f),
                // Southeast Corner Storage Bay pallet stacks (resting cleanly on corner pallets at Y=0.22 -> center Y=0.66 / 1.54)
                new Vector3( 8.5f, 0.66f, -11.0f),
                new Vector3( 9.4f, 0.66f, -11.0f),
                new Vector3( 8.9f, 1.54f, -11.0f),
                new Vector3(11.0f, 0.66f, -10.8f)
            };
            if (netCratePrefab != null)
            {
                SavePlaceholderTemplate("Assets/Prefabs/LobbyPlaceholders/PF_CardboardBox.prefab", netCratePrefab);
            }
            for (int i = 0; i < cratePositions.Length; i++)
            {
                GameObject crate = (GameObject)PrefabUtility.InstantiatePrefab(netCratePrefab);
                crate.name = $"CardboardCrate_{i + 1:00}";
                crate.transform.SetParent(parent, true);
                crate.transform.SetPositionAndRotation(cratePositions[i], Quaternion.Euler(0f, (i % 3) * 10f - 8f, 0f));
            }
        }

        private static void ConfigureBrightWarehouseLighting()
        {
            CreateDirectionalLight();
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.56f, 0.55f, 0.54f, 1f);
        }

        private static Material EnsureCurvedConveyorMaterial(bool isRightTurn)
        {
            const int size = 256;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color32 bg = new Color32(53, 59, 66, 255);
            Color32 yellow = new Color32(245, 197, 39, 255);

            // Unity Cube +Y face: u=0 is -X, v=0 is -Z. Inner corner is at (0,0), outer arc spans from (1,0) to (0,1).
            // Matches straight belt yellow side rails (6.25% width on outer & inner edge) + 3 curved directional chevrons!
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = x / (float)(size - 1);
                    float ny = y / (float)(size - 1);
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx); // 0 (+X) .. PI/2 (+Z)

                    Color32 col = bg;
                    if (r >= 0.935f && r <= 1.04f || r <= 0.08f)
                    {
                        col = yellow;
                    }
                    else if (r > 0.16f && r < 0.86f)
                    {
                        float radialOffset = Mathf.Abs(r - 0.52f);
                        float dirAng = isRightTurn ? (Mathf.PI * 0.5f - ang) : ang;
                        float phase = (dirAng * 6.0f / Mathf.PI) - radialOffset * 1.15f;
                        float frac = phase - Mathf.Floor(phase);
                        if (frac > 0.18f && frac < 0.34f)
                        {
                            col = yellow;
                        }
                    }

                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            string suffix = isRightTurn ? "Right" : "Left";
            string texPath = $"Assets/Textures/CurvedConveyor_{suffix}.png";
            string matPath = $"Assets/Materials/ConveyorCurve_{suffix}_URP.mat";
            File.WriteAllBytes(Path.GetFullPath(texPath), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);

            return EnsureUrpMaterial(matPath, texPath, Color.white, 0.18f);
        }

        private static Texture2D BuildClawMachineArenaScene(
            GameObject netCratePrefab,
            GameObject netFoamPrefab,
            LobbyPalette p,
            PhysicsMaterial floorPhysMat,
            PhysicsMaterial conveyorPhysMat,
            PhysicsMaterial foamPhysMat)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes/Maps"))
            {
                AssetDatabase.CreateFolder("Assets/Scenes", "Maps");
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 12;
            const int ignoreRaycastLayer = 2;

            // Warm arcade interior lighting + URP Post-Processing
            GameObject keyLightGo = new GameObject("ArcadeKeyLight");
            Light key = keyLightGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 0.95f;
            key.color = new Color(1.00f, 0.94f, 0.84f, 1f);
            key.shadows = LightShadows.Soft;
            keyLightGo.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.52f, 0.50f, 0.54f, 1f);
            EnsureLobbyPostProcessingVolume();

            GameObject root = new GameObject("ClawMachine_Root");
            Transform floorParent = CreateFolderChild(root.transform, "01_ArcadeFloorAndPrizeDrop");
            Transform glassParent = CreateFolderChild(root.transform, "02_GlassWallsAndFrame");
            Transform ceilingParent = CreateFolderChild(root.transform, "03_GantryAndGiantClaw");
            Transform propsParent = CreateFolderChild(root.transform, "04_CoinsBlocksAndConveyor");
            Transform exteriorParent = CreateFolderChild(root.transform, "05_ArcadeHallExterior");
            Transform spawnsParent = CreateFolderChild(root.transform, "06_SpawnPoints");

            Material redMat = EnsureUrpMaterial("Assets/Materials/ArcadeRed_URP.mat", null, new Color(0.88f, 0.24f, 0.26f, 1f), 0.18f);
            Material greenMat = EnsureUrpMaterial("Assets/Materials/ArcadeGreen_URP.mat", null, new Color(0.28f, 0.74f, 0.42f, 1f), 0.18f);
            Material goldMat = EnsureUrpMaterial("Assets/Materials/ArcadeGoldCoin_URP.mat", null, new Color(0.98f, 0.78f, 0.18f, 1f), 0.48f);
            Material laserMat = EnsureUrpMaterial("Assets/Materials/ClawLaserRed_URP.mat", null, new Color(1f, 0.14f, 0.14f, 0.85f), 0.1f, new Color(1.6f, 0.12f, 0.12f, 1f));
            Material neonPinkMat = EnsureUrpMaterial("Assets/Materials/ArcadeNeonPink_URP.mat", null, new Color(1f, 0.32f, 0.72f, 1f), 0.2f, new Color(1.2f, 0.25f, 0.65f, 1f));
            Material neonCyanMat = EnsureUrpMaterial("Assets/Materials/ArcadeNeonCyan_URP.mat", null, new Color(0.22f, 0.90f, 1f, 1f), 0.2f, new Color(0.20f, 0.85f, 1.2f, 1f));

            // 1. Patchwork Arcade Floor (22m x 22m, with recessed 5.5m x 5.5m PRIZE DROP pit in SE corner X: +5.5..+11.0, Z: -11.0..-5.5)
            CreateBox("Floor_West", new Vector3(-2.75f, -0.5f, 0f), new Vector3(16.5f, 1.0f, 22.0f), envLayer, p.floor, floorPhysMat, floorParent);
            CreateBox("Floor_EastNorth", new Vector3(8.25f, -0.5f, 2.75f), new Vector3(5.5f, 1.0f, 16.5f), envLayer, p.floor, floorPhysMat, floorParent);

            Material[] patchMats = { p.blueTile, redMat, greenMat, p.yellow };
            for (int gx = 0; gx < 4; gx++)
            {
                for (int gz = 0; gz < 4; gz++)
                {
                    if (gx == 3 && gz == 0) continue; // SE Prize Drop Pit!
                    float px = -8.25f + gx * 5.5f;
                    float pz = -8.25f + gz * 5.5f;
                    CreateDecalLine($"PatchTile_{gx}_{gz}", new Vector3(px, 0.01f, pz), new Vector3(5.38f, 0.015f, 5.38f), patchMats[(gx + gz) % patchMats.Length], floorParent);
                }
            }

            // SE PRIZE DROP / SAÍDA Pit (4 extended opaque black walls + pure Unlit black bottom — ZERO void ever visible!)
            Material pitchBlackMat = EnsureUrpUnlitColorMaterial("Assets/Materials/PrizeDropBlack_Unlit.mat", Color.black);
            CreateBox("PrizeDrop_WallW", new Vector3(5.35f, -3.5f, -8.25f), new Vector3(0.32f, 7.2f, 5.9f), envLayer, pitchBlackMat, floorPhysMat, floorParent);
            CreateBox("PrizeDrop_WallN", new Vector3(8.25f, -3.5f, -5.35f), new Vector3(5.9f, 7.2f, 0.32f), envLayer, pitchBlackMat, floorPhysMat, floorParent);
            CreateBox("PrizeDrop_WallE", new Vector3(11.15f, -3.5f, -8.25f), new Vector3(0.32f, 7.2f, 5.9f), envLayer, pitchBlackMat, floorPhysMat, floorParent);
            CreateBox("PrizeDrop_WallS", new Vector3(8.25f, -3.5f, -11.15f), new Vector3(5.9f, 7.2f, 0.32f), envLayer, pitchBlackMat, floorPhysMat, floorParent);
            CreateBox("PrizeDrop_Bottom", new Vector3(8.25f, -6.9f, -8.25f), new Vector3(6.4f, 0.4f, 6.4f), envLayer, pitchBlackMat, floorPhysMat, floorParent);
            CreateDecalLine("PrizeDrop_HazardW", new Vector3(5.25f, 0.02f, -8.25f), new Vector3(0.45f, 0.02f, 5.9f), p.hazard, floorParent);
            CreateDecalLine("PrizeDrop_HazardN", new Vector3(8.25f, 0.02f, -5.25f), new Vector3(5.9f, 0.02f, 0.45f), p.hazard, floorParent);
            // Partial low guard rail along half the North edge
            CreateBox("PrizeDrop_GuardRail", new Vector3(6.8f, 0.45f, -5.35f), new Vector3(2.8f, 0.14f, 0.14f), envLayer, p.yellow, floorPhysMat, floorParent);
            CreateBox("PrizeDrop_GuardPost1", new Vector3(5.5f, 0.24f, -5.35f), new Vector3(0.14f, 0.48f, 0.14f), envLayer, p.yellow, floorPhysMat, floorParent);
            CreateBox("PrizeDrop_GuardPost2", new Vector3(8.1f, 0.24f, -5.35f), new Vector3(0.14f, 0.48f, 0.14f), envLayer, p.yellow, floorPhysMat, floorParent);

            CreateIndustrialMonitorPanel("PrizeDropSign", new Vector3(8.25f, 1.55f, -5.15f), Quaternion.Euler(0f, 0f, 0f), new Vector2(3.6f, 0.92f), p.yellow, p.darkScreen, floorParent);
            CreateWorldTmpPanelText("PrizeDropText", "PRIZE DROP / SAÍDA", new Vector3(8.25f, 1.55f, -5.30f), Quaternion.Euler(0f, 0f, 0f), new Vector2(3.15f, 0.62f), new Color(1f, 0.85f, 0.2f, 1f), 1.6f, 3.6f, floorParent);

            // Raised immediate trigger so SpectatorCamera takes over the instant the player drops into the chute!
            GameObject killZone = new GameObject("PrizeDrop_KillZone");
            killZone.layer = ignoreRaycastLayer;
            killZone.transform.SetParent(floorParent, false);
            killZone.transform.position = new Vector3(8.25f, -1.1f, -8.25f);
            BoxCollider kzCol = killZone.AddComponent<BoxCollider>();
            kzCol.isTrigger = true;
            kzCol.size = new Vector3(5.3f, 2.4f, 5.3f);
            killZone.AddComponent<PrizeDropKillZone>();

            // 2. 4 Giant Transparent Glass Walls + Yellow/Blue Arcade Corner Frames (solid BoxColliders!)
            CreateBox("GlassWall_North", new Vector3(0f, 5.5f, 11.1f), new Vector3(22.4f, 11.0f, 0.22f), envLayer, p.plastic, floorPhysMat, glassParent);
            CreateBox("GlassWall_South", new Vector3(0f, 5.5f, -11.1f), new Vector3(22.4f, 11.0f, 0.22f), envLayer, p.plastic, floorPhysMat, glassParent);
            CreateBox("GlassWall_East", new Vector3(11.1f, 5.5f, 0f), new Vector3(0.22f, 11.0f, 22.4f), envLayer, p.plastic, floorPhysMat, glassParent);
            CreateBox("GlassWall_West", new Vector3(-11.1f, 5.5f, 0f), new Vector3(0.22f, 11.0f, 22.4f), envLayer, p.plastic, floorPhysMat, glassParent);

            Vector2[] cornerXZs = { new Vector2(-11.1f, -11.1f), new Vector2(11.1f, -11.1f), new Vector2(-11.1f, 11.1f), new Vector2(11.1f, 11.1f) };
            for (int i = 0; i < cornerXZs.Length; i++)
            {
                CreateBox($"ArcadeCornerPost_{i}", new Vector3(cornerXZs[i].x, 5.5f, cornerXZs[i].y), new Vector3(0.85f, 11.6f, 0.85f), envLayer, i % 2 == 0 ? p.yellow : p.blue, floorPhysMat, glassParent);
            }
            // Top & bottom arcade frame rails + Top Marquee "PLUSH WORLD — A MÁQUINA DE GARRA"
            CreateStaticVisualCube("ArcadeTopFrame_N", new Vector3(0f, 11.0f, 11.1f), new Vector3(22.8f, 0.85f, 0.75f), p.blue, glassParent);
            CreateStaticVisualCube("ArcadeTopFrame_S", new Vector3(0f, 11.0f, -11.1f), new Vector3(22.8f, 0.85f, 0.75f), p.blue, glassParent);
            CreateStaticVisualCube("ArcadeTopFrame_E", new Vector3(11.1f, 11.0f, 0f), new Vector3(0.75f, 0.85f, 22.8f), p.blue, glassParent);
            CreateStaticVisualCube("ArcadeTopFrame_W", new Vector3(-11.1f, 11.0f, 0f), new Vector3(0.75f, 0.85f, 22.8f), p.blue, glassParent);

            CreateIndustrialMonitorPanel("ArcadeMarquee", new Vector3(0f, 11.2f, 10.65f), Quaternion.identity, new Vector2(12.5f, 1.45f), p.yellow, p.darkScreen, glassParent);
            CreateWorldTmpPanelText("ArcadeMarquee_Text", "PLUSH WORLD — A MÁQUINA DE GARRA", new Vector3(0f, 11.2f, 10.48f), Quaternion.identity, new Vector2(11.6f, 1.05f), new Color(1f, 0.86f, 0.24f, 1f), 2.5f, 6.2f, glassParent);

            // 3. Ceiling X/Y Gantry Rails + Giant 3-Prong Mechanical Claw (ClawManager.cs!)
            CreateStaticVisualCube("CeilingRail_North", new Vector3(0f, 10.35f, 10.2f), new Vector3(21.6f, 0.34f, 0.34f), p.yellow, ceilingParent);
            CreateStaticVisualCube("CeilingRail_South", new Vector3(0f, 10.35f, -10.2f), new Vector3(21.6f, 0.34f, 0.34f), p.yellow, ceilingParent);

            GameObject xBridge = new GameObject("ClawGantry_XBridge");
            xBridge.transform.SetParent(ceilingParent, false);
            xBridge.transform.position = new Vector3(0f, 10.2f, 0f);
            GameObject bridgeBeam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(bridgeBeam.GetComponent<Collider>());
            bridgeBeam.transform.SetParent(xBridge.transform, false);
            bridgeBeam.transform.localScale = new Vector3(0.45f, 0.38f, 21.0f);
            bridgeBeam.GetComponent<MeshRenderer>().sharedMaterial = p.yellow;

            GameObject zTrolley = new GameObject("ClawGantry_ZTrolley");
            zTrolley.transform.SetParent(ceilingParent, false);
            zTrolley.transform.position = new Vector3(0f, 10.15f, 0f);
            GameObject tCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(tCube.GetComponent<Collider>());
            tCube.transform.SetParent(zTrolley.transform, false);
            tCube.transform.localScale = new Vector3(1.2f, 0.55f, 1.2f);
            tCube.GetComponent<MeshRenderer>().sharedMaterial = p.pipeGrey;

            GameObject cableVis = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cableVis.name = "GiantClaw_Cable";
            UnityEngine.Object.DestroyImmediate(cableVis.GetComponent<Collider>());
            cableVis.transform.SetParent(ceilingParent, false);
            cableVis.GetComponent<MeshRenderer>().sharedMaterial = p.darkScreen;

            GameObject clawHead = new GameObject("GiantClaw_Head");
            clawHead.transform.SetParent(ceilingParent, false);
            clawHead.transform.position = new Vector3(0f, 8.4f, 0f);
            GameObject headCyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(headCyl.GetComponent<Collider>());
            headCyl.transform.SetParent(clawHead.transform, false);
            headCyl.transform.localScale = new Vector3(1.15f, 0.45f, 1.15f);
            headCyl.GetComponent<MeshRenderer>().sharedMaterial = p.pipeGrey;
            GameObject collarCyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            UnityEngine.Object.DestroyImmediate(collarCyl.GetComponent<Collider>());
            collarCyl.transform.SetParent(clawHead.transform, false);
            collarCyl.transform.localPosition = new Vector3(0f, 0.32f, 0f);
            collarCyl.transform.localScale = new Vector3(1.30f, 0.14f, 1.30f);
            collarCyl.GetComponent<MeshRenderer>().sharedMaterial = p.yellow;

            Transform[] prongPivots = new Transform[3];
            for (int k = 0; k < 3; k++)
            {
                GameObject pp = new GameObject($"GiantClaw_Prong_{k}");
                pp.transform.SetParent(clawHead.transform, false);
                pp.transform.localPosition = new Vector3(0f, -0.35f, 0f);
                pp.transform.localRotation = Quaternion.Euler(0f, k * 120f, 28f);

                GameObject upper = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(upper.GetComponent<Collider>());
                upper.transform.SetParent(pp.transform, false);
                upper.transform.localPosition = new Vector3(0.45f, -0.55f, 0f);
                upper.transform.localRotation = Quaternion.Euler(0f, 0f, 24f);
                upper.transform.localScale = new Vector3(0.20f, 1.25f, 0.24f);
                upper.GetComponent<MeshRenderer>().sharedMaterial = p.pipeGrey;

                GameObject lower = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(lower.GetComponent<Collider>());
                lower.transform.SetParent(pp.transform, false);
                lower.transform.localPosition = new Vector3(0.55f, -1.48f, 0f);
                lower.transform.localRotation = Quaternion.Euler(0f, 0f, -32f);
                lower.transform.localScale = new Vector3(0.18f, 1.05f, 0.20f);
                lower.GetComponent<MeshRenderer>().sharedMaterial = p.pipeGrey;

                prongPivots[k] = pp.transform;
            }

            // Red pulsing laser reticle projected on floor
            GameObject reticle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            reticle.name = "ClawLaserReticle";
            UnityEngine.Object.DestroyImmediate(reticle.GetComponent<Collider>());
            reticle.transform.SetParent(ceilingParent, false);
            reticle.transform.localScale = new Vector3(2.4f, 0.02f, 2.4f);
            MeshRenderer reticleMr = reticle.GetComponent<MeshRenderer>();
            reticleMr.sharedMaterial = laserMat;

            ClawManager clawMgr = ceilingParent.gameObject.AddComponent<ClawManager>();
            clawMgr.ConfigureReferences(xBridge.transform, zTrolley.transform, clawHead.transform, cableVis.transform, prongPivots, reticle.transform, reticleMr, new Vector3(8.25f, 0f, -8.25f));

            // 4. Obstacles & Platforms (NO TRAMPOLINS!): Giant Golden Arcade Coins + Soft Foam Blocks + Crates + NW Plush Pile + North Conveyor
            (Vector3 pos, float r, float h)[] coinStacks =
            {
                (new Vector3(-3.2f, 0.22f, -2.5f), 2.8f, 0.44f),
                (new Vector3(-3.2f, 0.66f, -2.5f), 2.4f, 0.44f),
                (new Vector3( 2.8f, 0.22f,  2.2f), 3.0f, 0.44f),
                (new Vector3( 2.8f, 0.66f,  2.2f), 2.5f, 0.44f),
                (new Vector3( 2.8f, 1.10f,  2.2f), 2.0f, 0.44f),
                (new Vector3(-4.5f, 0.22f,  3.2f), 2.5f, 0.44f)
            };
            for (int i = 0; i < coinStacks.Length; i++)
            {
                GameObject coin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                coin.name = $"GiantArcadeCoin_{i + 1}";
                coin.layer = envLayer;
                coin.isStatic = true;
                coin.transform.SetParent(propsParent, false);
                coin.transform.position = coinStacks[i].pos;
                coin.transform.localScale = new Vector3(coinStacks[i].r, coinStacks[i].h * 0.5f, coinStacks[i].r);
                coin.GetComponent<MeshRenderer>().sharedMaterial = goldMat;
                coin.GetComponent<Collider>().sharedMaterial = floorPhysMat;
            }

            // Stackable light physics foam blocks & crates
            Vector3[] blockPos =
            {
                new Vector3(-0.5f, 0.35f, -5.5f), new Vector3( 0.4f, 0.35f, -5.5f), new Vector3( 0.0f, 1.05f, -5.5f),
                new Vector3( 6.8f, 0.35f,  4.5f), new Vector3( 7.6f, 0.35f,  4.5f), new Vector3(-6.2f, 0.35f, -5.8f)
            };
            for (int i = 0; i < blockPos.Length; i++)
            {
                GameObject blk = (GameObject)PrefabUtility.InstantiatePrefab(netFoamPrefab);
                blk.name = $"ArcadeFoamBlock_{i + 1}";
                blk.transform.SetParent(propsParent, true);
                blk.transform.position = blockPos[i];
                blk.GetComponent<MeshRenderer>().sharedMaterial = p.foamMats[i % p.foamMats.Length];
            }

            // NW Corner Decorative Plush & Box Pile (smooth collider + static Giras)
            CreateBox("NW_PlushPile_Base", new Vector3(-8.4f, 0.55f, 8.2f), new Vector3(4.2f, 1.1f, 3.6f), envLayer, p.purple, foamPhysMat, propsParent);
            Mesh giraMesh = ExtractGiraMesh();
            if (giraMesh != null)
            {
                Vector3[] pileOffsets = { new Vector3(-9.2f, 1.12f, 8.6f), new Vector3(-7.6f, 1.12f, 8.4f), new Vector3(-8.4f, 1.12f, 7.2f) };
                for (int i = 0; i < pileOffsets.Length; i++)
                {
                    GameObject fig = new GameObject($"DecorPlush_{i + 1}");
                    fig.isStatic = true;
                    fig.transform.SetParent(propsParent, false);
                    fig.transform.SetPositionAndRotation(pileOffsets[i], Quaternion.Euler(-90f, 135f + i * 28f, 0f));
                    fig.transform.localScale = Vector3.one * 0.95f;
                    fig.AddComponent<MeshFilter>().sharedMesh = giraMesh;
                    fig.AddComponent<MeshRenderer>().sharedMaterial = p.gira;
                }
            }

            // North Wall Industrial Conveyor Belt moving crates into a blue chute with black strip curtains
            CreateConveyorBelt("ArcadeConveyor_North", new Vector3(0.8f, 0.18f, 8.6f), new Vector3(2.2f, 0.20f, 11.0f), Quaternion.Euler(0f, 90f, 0f), 2.2f, envLayer, ignoreRaycastLayer, p.conveyor, conveyorPhysMat, propsParent, uvTileY: 6.0f);
            CreateBox("ArcadeChute_Housing", new Vector3(7.4f, 1.15f, 8.6f), new Vector3(1.5f, 2.3f, 2.8f), envLayer, p.blue, floorPhysMat, propsParent);
            CreateStaticVisualCube("ArcadeChute_Mouth", new Vector3(6.62f, 0.90f, 8.6f), new Vector3(0.08f, 1.6f, 2.2f), p.darkScreen, propsParent);
            for (int s = 0; s < 5; s++)
            {
                CreateStaticVisualCube($"ArcadeChuteStrip_{s}", new Vector3(6.55f, 1.05f, 7.8f + s * 0.4f), new Vector3(0.04f, 1.3f, 0.26f), p.pipeGrey, propsParent);
            }
            for (int c = 0; c < 3; c++)
            {
                GameObject crate = (GameObject)PrefabUtility.InstantiatePrefab(netCratePrefab);
                crate.name = $"ArcadeConveyorCrate_{c + 1}";
                crate.transform.SetParent(propsParent, true);
                crate.transform.position = new Vector3(-2.5f + c * 2.4f, 0.85f, 8.6f);
            }

            // 5. Seamless 360-degree Arcade Hall Exterior Panorama Box outside the glass walls (4 Unlit Quads + Dark Ceiling & Carpet — ZERO Skybox!)
            CreateArcadeExteriorWall("ArcadeWall_Front", "Assets/Textures/ArcadeExterior/Arcade_Front.jpg", new Vector3(0f, 6.0f,  20.0f), Quaternion.identity, new Vector2(40.2f, 22.5f), exteriorParent);
            CreateArcadeExteriorWall("ArcadeWall_Back",  "Assets/Textures/ArcadeExterior/Arcade_Back.jpg",  new Vector3(0f, 6.0f, -20.0f), Quaternion.Euler(0f, 180f, 0f), new Vector2(40.2f, 22.5f), exteriorParent);
            CreateArcadeExteriorWall("ArcadeWall_Left",  "Assets/Textures/ArcadeExterior/Arcade_Left.jpg",  new Vector3(-20.0f, 6.0f, 0f), Quaternion.Euler(0f, -90f, 0f), new Vector2(40.2f, 22.5f), exteriorParent);
            CreateArcadeExteriorWall("ArcadeWall_Right", "Assets/Textures/ArcadeExterior/Arcade_Right.jpg", new Vector3( 20.0f, 6.0f, 0f), Quaternion.Euler(0f,  90f, 0f), new Vector2(40.2f, 22.5f), exteriorParent);

            Material extCeilMat = EnsureUrpUnlitColorMaterial("Assets/Materials/ArcadeExtCeiling_Unlit.mat", new Color(0.11f, 0.10f, 0.16f, 1f));
            Material extFloorMat = EnsureUrpUnlitColorMaterial("Assets/Materials/ArcadeExtFloor_Unlit.mat", new Color(0.13f, 0.11f, 0.20f, 1f));
            CreateStaticVisualCube("ExteriorCeiling_Sealed", new Vector3(0f, 17.2f, 0f), new Vector3(42f, 0.5f, 42f), extCeilMat, exteriorParent);
            CreateStaticVisualCube("ExteriorFloor_Sealed",   new Vector3(0f, -5.2f, 0f), new Vector3(42f, 0.5f, 42f), extFloorMat, exteriorParent);

            // SpectatorCameraController present in scene for immediate camera switch on Prize Drop elimination
            new GameObject("SpectatorCameraController").AddComponent<SpectatorCameraController>();
            _ = neonPinkMat;
            _ = neonCyanMat;

            // 6. 8 Spawn Points + Survival OnlineMatchManager + Camera
            Vector3[] spawns =
            {
                new Vector3(-7.0f, 0.2f, -1.5f), new Vector3(-2.5f, 0.2f,  6.2f),
                new Vector3( 2.5f, 0.2f, -3.5f), new Vector3( 6.8f, 0.2f,  1.2f),
                new Vector3(-6.2f, 0.2f, -7.5f), new Vector3( 0.0f, 0.2f,  0.0f),
                new Vector3( 4.2f, 0.2f,  5.5f), new Vector3(-1.5f, 0.2f, -8.0f)
            };
            for (int i = 0; i < spawns.Length; i++)
            {
                GameObject sp = new GameObject($"Spawn_0{i + 1}");
                sp.transform.SetParent(spawnsParent, false);
                sp.transform.SetPositionAndRotation(spawns[i], Quaternion.Euler(0f, i * 45f, 0f));
            }

            GameObject matchGo = new GameObject("OnlineMatchManager");
            matchGo.AddComponent<NetworkObject>();
            matchGo.AddComponent<OnlineMatchManager>();

            CreateFullScreenOnlineCamera(new Vector3(-8.5f, 10.2f, -14.5f), new Vector3(0.5f, 1.5f, 0.5f));
            Texture2D previewTex = CaptureScenePreviewTexture(ClawMachinePreviewPath, new Vector3(-8.5f, 9.8f, -13.5f), new Vector3(0.5f, 1.8f, 0.5f));
            FinalizeAndSaveNetworkScene(scene, ClawMachineScenePath);
            return previewTex;
        }

        private static Material EnsureUrpUnlitColorMaterial(string matPath, Color color)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(s);
                AssetDatabase.CreateAsset(m, matPath);
            }
            else if (s != null && m.shader != s)
            {
                m.shader = s;
            }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void CreateArcadeExteriorWall(string objName, string texturePath, Vector3 pos, Quaternion rot, Vector2 size, Transform parent)
        {
            TextureImporter imp = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (imp != null && imp.wrapMode != TextureWrapMode.Clamp)
            {
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            Material mat = EnsureUrpUnlitTextureMaterial($"Assets/Materials/{objName}_Unlit.mat", tex);

            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = objName;
            quad.isStatic = true;
            UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.SetPositionAndRotation(pos, rot);
            quad.transform.localScale = new Vector3(size.x, size.y, 1f);
            MeshRenderer mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Texture2D BuildOnlineArenaScene(
            GameObject netCratePrefab,
            Material floorMat,
            Material obstacleMat,
            PhysicsMaterial floorPhysMat)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 12;

            ConfigureBrightWarehouseLighting();
            EnsureLobbyPostProcessingVolume();

            CreateBox("ArenaFloor", new Vector3(0f, -0.5f, 0f), new Vector3(16f, 1f, 16f), envLayer, floorMat, floorPhysMat, null);
            CreateBox("Wall_North", new Vector3(0f, 0.55f, 8.25f), new Vector3(16f, 1.1f, 0.5f), envLayer, obstacleMat, floorPhysMat, null);
            CreateBox("Wall_South", new Vector3(0f, 0.55f, -8.25f), new Vector3(16f, 1.1f, 0.5f), envLayer, obstacleMat, floorPhysMat, null);
            CreateBox("Step_Low", new Vector3(-1.3f, 0.125f, 4.5f), new Vector3(2.2f, 0.25f, 2.2f), envLayer, obstacleMat, floorPhysMat, null);
            CreateBox("Step_Medium", new Vector3(1.3f, 0.25f, 4.5f), new Vector3(2.2f, 0.50f, 2.2f), envLayer, obstacleMat, floorPhysMat, null);

            Vector3[] cratePositions =
            {
                new Vector3(-3.8f, 0.4f, -2.5f),
                new Vector3( 0.0f, 0.4f, -2.8f),
                new Vector3( 3.8f, 0.4f, -2.5f)
            };
            if (netCratePrefab != null)
            {
                SavePlaceholderTemplate("Assets/Prefabs/LobbyPlaceholders/PF_CardboardBox.prefab", netCratePrefab);
            }
            for (int i = 0; i < cratePositions.Length; i++)
            {
                GameObject crate = (GameObject)PrefabUtility.InstantiatePrefab(netCratePrefab);
                crate.name = $"NetworkPhysicsCrate_0{i + 1}";
                crate.transform.position = cratePositions[i];
            }

            CreateFullScreenOnlineCamera();

            GameObject gmGo = new GameObject("OnlineGameManager");
            gmGo.AddComponent<NetworkObject>();
            gmGo.AddComponent<OnlineMatchManager>();

            Texture2D previewTex = CaptureScenePreviewTexture(
                OnlineArenaPreviewPath,
                new Vector3(0f, 11.0f, -14.5f),
                new Vector3(0f, 0.3f, 0f));

            FinalizeAndSaveNetworkScene(scene, OnlineScenePath);
            return previewTex;
        }

        private static Texture2D BuildToyBlocksArenaScene(
            GameObject netCratePrefab,
            GameObject netBallPrefab,
            Material blueMat,
            Material yellowMat,
            Material orangeMat,
            Material pinkMat,
            Material cyanMat,
            PhysicsMaterial floorPhysMat)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 12;

            ConfigureBrightWarehouseLighting();
            EnsureLobbyPostProcessingVolume();

            CreateBox("BlocksFloor_Center", new Vector3(0f, -0.5f, 0f), new Vector3(13f, 1f, 13f), envLayer, blueMat, floorPhysMat, null);
            CreateBox("CenterPodium", new Vector3(0f, 0.22f, 0f), new Vector3(4.6f, 0.44f, 4.6f), envLayer, yellowMat, floorPhysMat, null);

            CreateBox("CornerBlock_NE", new Vector3( 5.4f, 0.7f,  5.4f), new Vector3(1.8f, 1.4f, 1.8f), envLayer, pinkMat, floorPhysMat, null);
            CreateBox("CornerBlock_NW", new Vector3(-5.4f, 0.7f,  5.4f), new Vector3(1.8f, 1.4f, 1.8f), envLayer, cyanMat, floorPhysMat, null);
            CreateBox("CornerBlock_SE", new Vector3( 5.4f, 0.7f, -5.4f), new Vector3(1.8f, 1.4f, 1.8f), envLayer, orangeMat, floorPhysMat, null);
            CreateBox("CornerBlock_SW", new Vector3(-5.4f, 0.7f, -5.4f), new Vector3(1.8f, 1.4f, 1.8f), envLayer, yellowMat, floorPhysMat, null);

            CreateBox("SideBridge_W", new Vector3(-8.5f, -0.5f, 0f), new Vector3(4.2f, 1f, 4.2f), envLayer, cyanMat, floorPhysMat, null);
            CreateBox("SideBridge_E", new Vector3( 8.5f, -0.5f, 0f), new Vector3(4.2f, 1f, 4.2f), envLayer, pinkMat, floorPhysMat, null);

            Vector3[] ballPositions =
            {
                new Vector3(-2.8f, 1.2f,  2.8f),
                new Vector3( 2.8f, 1.2f, -2.8f)
            };
            for (int i = 0; i < ballPositions.Length; i++)
            {
                GameObject ball = (GameObject)PrefabUtility.InstantiatePrefab(netBallPrefab);
                ball.name = $"ToyBlocksBall_0{i + 1}";
                ball.transform.position = ballPositions[i];
            }

            Vector3[] cratePositions =
            {
                new Vector3(-2.8f, 0.5f, -2.8f),
                new Vector3( 2.8f, 0.5f,  2.8f)
            };
            if (netCratePrefab != null)
            {
                SavePlaceholderTemplate("Assets/Prefabs/LobbyPlaceholders/PF_CardboardBox.prefab", netCratePrefab);
            }
            for (int i = 0; i < cratePositions.Length; i++)
            {
                GameObject crate = (GameObject)PrefabUtility.InstantiatePrefab(netCratePrefab);
                crate.name = $"ToyBlocksCrate_0{i + 1}";
                crate.transform.position = cratePositions[i];
            }

            CreateFullScreenOnlineCamera();

            GameObject gmGo = new GameObject("OnlineGameManager");
            gmGo.AddComponent<NetworkObject>();
            gmGo.AddComponent<OnlineMatchManager>();

            Texture2D previewTex = CaptureScenePreviewTexture(
                ToyBlocksPreviewPath,
                new Vector3(0f, 12.5f, -15.5f),
                new Vector3(0f, 0.4f, 0f));

            FinalizeAndSaveNetworkScene(scene, ToyBlocksScenePath);
            return previewTex;
        }

        private static void BuildTestArenaScene(
            GameObject giraPrefab,
            Material giraP2Mat,
            Material floorMat,
            Material obstacleMat,
            Material targetMat)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int p1Layer = LayerMask.NameToLayer("Player1");
            if (p1Layer < 0) p1Layer = 8;
            int p2Layer = LayerMask.NameToLayer("Player2");
            if (p2Layer < 0) p2Layer = 9;
            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 12;
            int grabbableLayer = LayerMask.NameToLayer("Grabbable");
            if (grabbableLayer < 0) grabbableLayer = 13;

            int envMask = (1 << 0) | (1 << envLayer);
            InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);

            ConfigureBrightWarehouseLighting();
            EnsureLobbyPostProcessingVolume();

            CreateArenaBox("ArenaFloor", new Vector3(0f, -0.5f, 0f), new Vector3(16f, 1f, 16f), envLayer, floorMat);
            CreateArenaBox("Wall_North", new Vector3(0f, 0.55f, 8.25f), new Vector3(16f, 1.1f, 0.5f), envLayer, obstacleMat);
            CreateArenaBox("Wall_South", new Vector3(0f, 0.55f, -8.25f), new Vector3(16f, 1.1f, 0.5f), envLayer, obstacleMat);
            CreateArenaBox("Step_Low", new Vector3(-1.3f, 0.125f, 4.5f), new Vector3(2.2f, 0.25f, 2.2f), envLayer, obstacleMat);
            CreateArenaBox("Step_Medium", new Vector3(1.3f, 0.25f, 4.5f), new Vector3(2.2f, 0.50f, 2.2f), envLayer, obstacleMat);
            CreatePhysicsTarget("PhysicsCrate_01", PrimitiveType.Cube, new Vector3(-3.8f, 0.4f, -2.5f), new Vector3(0.7f, 0.7f, 0.7f), 1.5f, grabbableLayer, targetMat);
            CreatePhysicsTarget("PhysicsCrate_02", PrimitiveType.Cube, new Vector3(0.0f, 0.4f, -2.8f), new Vector3(0.7f, 0.7f, 0.7f), 1.5f, grabbableLayer, targetMat);
            CreatePhysicsTarget("PhysicsCrate_03", PrimitiveType.Cube, new Vector3(3.8f, 0.4f, -2.5f), new Vector3(0.7f, 0.7f, 0.7f), 1.5f, grabbableLayer, targetMat);

            GameObject p1 = (GameObject)PrefabUtility.InstantiatePrefab(giraPrefab);
            p1.name = "Gira_P1";
            p1.transform.SetPositionAndRotation(new Vector3(-2.0f, 0.05f, 0f), Quaternion.Euler(0f, 90f, 0f));
            SetLayerRecursive(p1, p1Layer);
            if (p1.TryGetComponent(out PlushInputHandler p1Input)) { p1Input.ConfigurePlayer(0, inputAsset); EditorUtility.SetDirty(p1Input); }
            if (p1.TryGetComponent(out HealthSystem p1Health)) { p1Health.ConfigureIdentity("Gira P1", new Color(0.96f, 0.78f, 0.28f, 1f)); EditorUtility.SetDirty(p1Health); }

            GameObject p2 = (GameObject)PrefabUtility.InstantiatePrefab(giraPrefab);
            p2.name = "Gira_P2";
            p2.transform.SetPositionAndRotation(new Vector3(2.0f, 0.05f, 0f), Quaternion.Euler(0f, -90f, 0f));
            SetLayerRecursive(p2, p2Layer);
            SkinnedMeshRenderer p2Smr = p2.GetComponentInChildren<SkinnedMeshRenderer>();
            if (p2Smr != null && giraP2Mat != null) p2Smr.sharedMaterial = giraP2Mat;
            if (p2.TryGetComponent(out PlushInputHandler p2Input)) { p2Input.ConfigurePlayer(1, inputAsset); EditorUtility.SetDirty(p2Input); }
            if (p2.TryGetComponent(out HealthSystem p2Health)) { p2Health.ConfigureIdentity("Gira P2", new Color(0.35f, 0.78f, 0.98f, 1f)); EditorUtility.SetDirty(p2Health); }

            ThirdPersonPlushCamera camP1 = CreatePlayerCamera("Camera_P1", p1, p1Input, new Rect(0f, 0f, 0.5f, 1f), envMask, true);
            ThirdPersonPlushCamera camP2 = CreatePlayerCamera("Camera_P2", p2, p2Input, new Rect(0.5f, 0f, 0.5f, 1f), envMask, false);

            if (p1.TryGetComponent(out PlushLocomotion p1Loco)) { p1Loco.SetCameraTransform(camP1.transform); EditorUtility.SetDirty(p1Loco); }
            if (p1.TryGetComponent(out PlushImpactVFX p1Vfx)) { p1Vfx.AssignCamera(camP1); EditorUtility.SetDirty(p1Vfx); }
            if (p2.TryGetComponent(out PlushLocomotion p2Loco)) { p2Loco.SetCameraTransform(camP2.transform); EditorUtility.SetDirty(p2Loco); }
            if (p2.TryGetComponent(out PlushImpactVFX p2Vfx)) { p2Vfx.AssignCamera(camP2); EditorUtility.SetDirty(p2Vfx); }

            GameObject gmGo = new GameObject("GameManager");
            ArenaMatchManager matchMgr = gmGo.AddComponent<ArenaMatchManager>();
            PlushHealthHUD hud = gmGo.AddComponent<PlushHealthHUD>();
            SerializedObject hudSo = new SerializedObject(hud);
            SerializedProperty mgrProp = hudSo.FindProperty("matchManager");
            if (mgrProp != null) { mgrProp.objectReferenceValue = matchMgr; hudSo.ApplyModifiedPropertiesWithoutUndo(); }

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterBuildScenes();
        }

        private static Transform CreateFolderChild(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static void CreateDirectionalLight()
        {
            GameObject lightGo = new GameObject("Directional Light");
            Light light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.85f;
            light.color = new Color(1.00f, 0.949f, 0.863f, 1f); // #FFF2DC
            light.shadows = LightShadows.Soft;
            light.shadowBias = 0.02f;
            light.shadowNormalBias = 0.25f;
            lightGo.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
        }

        private static void CreateFullScreenOnlineCamera(Vector3? customPos = null, Vector3? customLookAt = null)
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            UnityEngine.Camera cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 58f;
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            camGo.AddComponent<AudioListener>();
            UniversalAdditionalCameraData urpCamData = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.renderPostProcessing = true;
            camGo.AddComponent<ThirdPersonPlushCamera>();
            camGo.transform.position = customPos ?? new Vector3(0f, 8.5f, -14.5f);
            camGo.transform.LookAt(customLookAt ?? new Vector3(0f, 1.0f, 0f));
        }

        private static void FinalizeAndSaveNetworkScene(Scene scene, string scenePath)
        {
            // First save assigns valid scene path + GlobalObjectId; registering ensures buildIndex >= 0.
            EditorSceneManager.SaveScene(scene, scenePath);
            RegisterBuildScenes();

            MethodInfo onValidate = typeof(NetworkObject).GetMethod(
                "OnValidate",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

            NetworkObject[] netObjects = UnityEngine.Object.FindObjectsByType<NetworkObject>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

            foreach (NetworkObject no in netObjects)
            {
                if (no == null) continue;
                onValidate?.Invoke(no, null);
                EditorUtility.SetDirty(no);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static void RegisterBuildScenes()
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
            if (File.Exists("Assets/Scenes/MainMenu.unity")) scenes.Add(new EditorBuildSettingsScene("Assets/Scenes/MainMenu.unity", true));
            if (File.Exists(LobbyScenePath)) scenes.Add(new EditorBuildSettingsScene(LobbyScenePath, true));
            if (File.Exists(ClawMachineScenePath)) scenes.Add(new EditorBuildSettingsScene(ClawMachineScenePath, true));
            if (File.Exists(ScenePath)) scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static ThirdPersonPlushCamera CreatePlayerCamera(
            string camName,
            GameObject playerRoot,
            PlushInputHandler inputHandler,
            Rect viewportRect,
            int envMask,
            bool isMainCamera)
        {
            GameObject camGo = new GameObject(camName);
            if (isMainCamera) camGo.tag = "MainCamera";

            UnityEngine.Camera cam = camGo.AddComponent<UnityEngine.Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 58f;
            cam.rect = viewportRect;
            if (isMainCamera) camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UniversalAdditionalCameraData>();

            ActiveRagdollController ragdoll = playerRoot.GetComponent<ActiveRagdollController>();
            ThirdPersonPlushCamera tpCam = camGo.AddComponent<ThirdPersonPlushCamera>();
            tpCam.ConfigureTarget(ragdoll, inputHandler, viewportRect, envMask);

            Vector3 pivot = playerRoot.transform.position + Vector3.up * 0.85f;
            Quaternion orbit = Quaternion.Euler(18f, playerRoot.transform.eulerAngles.y, 0f);
            camGo.transform.position = pivot + orbit * new Vector3(0f, 0f, -4.6f);
            camGo.transform.LookAt(pivot);

            EditorUtility.SetDirty(tpCam);
            return tpCam;
        }

        private static GameObject CreateBox(
            string objName,
            Vector3 pos,
            Vector3 scale,
            int layer,
            Material mat,
            PhysicsMaterial physMat,
            Transform parent,
            bool useLocal = false)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = objName;
            box.layer = layer;
            if (parent != null) box.transform.SetParent(parent, false);
            if (useLocal)
            {
                box.transform.localPosition = pos;
            }
            else
            {
                box.transform.position = pos;
            }
            box.transform.localScale = scale;
            MeshRenderer mr = box.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;
            Collider col = box.GetComponent<Collider>();
            if (col != null && physMat != null) col.sharedMaterial = physMat;
            return box;
        }

        private static void CreateDecalLine(string objName, Vector3 pos, Vector3 scale, Material mat, Transform parent)
        {
            GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = objName;
            line.isStatic = true;
            UnityEngine.Object.DestroyImmediate(line.GetComponent<Collider>());
            line.transform.SetParent(parent, false);
            line.transform.position = pos;
            line.transform.localScale = scale;
            line.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static GameObject CreateArenaBox(string objName, Vector3 pos, Vector3 scale, int layer, Material mat)
        {
            return CreateBox(objName, pos, scale, layer, mat, null, null);
        }

        private static GameObject CreatePhysicsTarget(
            string objName,
            PrimitiveType primitive,
            Vector3 pos,
            Vector3 scale,
            float mass,
            int layer,
            Material mat)
        {
            GameObject target = GameObject.CreatePrimitive(primitive);
            target.name = objName;
            target.layer = layer;
            target.transform.position = pos;
            target.transform.localScale = scale;

            MeshRenderer mr = target.GetComponent<MeshRenderer>();
            if (mr != null && mat != null) mr.sharedMaterial = mat;

            Rigidbody rb = target.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = 0.4f;
            rb.angularDamping = 0.6f;
#else
            rb.drag = 0.4f;
            rb.angularDrag = 0.6f;
#endif
            return target;
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursive(child.gameObject, layer);
            }
        }
    }
}
#endif
