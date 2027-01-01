#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlushWorld.Combat;
using PlushWorld.Lobby;
using PlushWorld.Networking;
using PlushWorld.Racing;
using PlushWorld.UI;
using PlushWorld.Vehicles;

namespace PlushWorld.Editor.SetupModules
{
    /// <summary>
    /// Replaces the legacy geometry in Assets/Scenes/LobbyArena.unity with the new
    /// Blender-exported Assets/Models/Maps/Lobby_Factory_Final.fbx, sets up clean
    /// Active Ragdoll-friendly BoxColliders, wires all mechanical animations,
    /// hybrid foam pit physics, world-space TextMeshPro signage, and existing
    /// multiplayer/lobby controllers — WITHOUT touching Gira's prefab, rig, scripts,
    /// or materials.
    /// </summary>
    internal static class LobbySetupModule
    {
        private const string LobbyScenePath = "Assets/Scenes/Lobby.unity";
        private const string LobbyFbxPath = "Assets/Models/Maps/Lobby_Factory_Final.fbx";
        private const string PropsKitDir = "Assets/Models/Props/PlushWorldKit/Props";
        private const string FactoryPropsKitDir = "Assets/Models/Props/PlushWorldKit/Factory_Props";
        private const string BeltPropsPrefabDir = "Assets/Prefabs/Props/LobbyBeltProps";
        private const string GeneratedMatDir = "Assets/Materials/LobbyFactoryKit";

        private const string GiraFbxPath = "Assets/Models/Characters/Gira.fbx";
        private const string GiraMatPath = "Assets/Materials/Gira_URP.mat";
        private const string ClawPreviewTexPath = "Assets/Textures/UI/MapPreviews/MapPreview_TheClawMachine.png";
        private const string BackyardPreviewTexPath = "Assets/Textures/UI/MapPreviews/MapPreview_BackyardNightmare.png";
        private const string CircuitPreviewTexPath = "Assets/Textures/UI/MapPreviews/MapPreview_PlushCircuit.png";
        private const string ConveyorStripeTexPath = "Assets/Textures/ConveyorStripes.png";
        private const string FredokaFontPath = "Assets/UI/Fonts/Fredoka-Bold SDF.asset";
        private const string ShelfDecorMeshDir = "Assets/Models/Props/ShelfDecor";
        private const string MiniBikeFbxPath = "Assets/Models/Vehicles/Plush_MiniBike.fbx";
        private const string MiniBikePrefabPath = "Assets/Prefabs/Vehicles/Plush_MiniBike.prefab";
        private const string KartFbxPath = "Assets/Models/Vehicles/Plush_Kart.fbx";
        private const string KartPrefabPath = "Assets/Prefabs/Vehicles/Plush_Kart.prefab";
        private const string MiniBikeMatDir = "Assets/Materials/Vehicles";
        private const string MiniBikePhysMatPath = "Assets/Physics/MiniBike_PhysMat.asset";
        public static void ReplaceShelfPlushiesOnlyMenu()
        {
            string report = ReplaceShelfPlushiesInOpenOrLobbyScene();
            Debug.Log($"[PlushWorldLobbyFbxIntegrator] {report}");
        }

        public static string ReplaceShelfPlushiesInOpenOrLobbyScene()
        {
            Scene scene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
            GameObject mapRoot = GameObject.Find("Lobby_Factory_Final");
            GameObject systemsRoot = GameObject.Find("LobbyFactory_Systems");
            if (mapRoot == null || systemsRoot == null)
            {
                throw new InvalidOperationException("Lobby_Factory_Final or LobbyFactory_Systems not found in LobbyArena.unity!");
            }

            Transform shelfPlushRoot = systemsRoot.transform.Find("04_ShelfDecorPlushies");
            if (shelfPlushRoot == null)
            {
                shelfPlushRoot = CreateChild(systemsRoot.transform, "04_ShelfDecorPlushies");
            }
            else
            {
                for (int i = shelfPlushRoot.childCount - 1; i >= 0; i--)
                {
                    UnityEngine.Object.DestroyImmediate(shelfPlushRoot.GetChild(i).gameObject);
                }
            }

            string summary = PopulateShelfDisplayBoxes(mapRoot, shelfPlushRoot);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, LobbyScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return summary;
        }
        public static void IntegrateLobbyMenu()
        {
            IntegrateLobbyInternal();
            Debug.Log("[PlushWorldLobbyFbxIntegrator] Lobby integration completed cleanly!");
        }

        public static void IntegrateLobbyBatch()
        {
            try
            {
                IntegrateLobbyInternal();
                Debug.Log("[PlushWorldLobbyFbxIntegrator] Batch Lobby integration SUCCEEDED.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PlushWorldLobbyFbxIntegrator] Batch Lobby integration FAILED:\n{ex}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        internal static void IntegrateLobbyInternal()
        {
            EnsureUrpForwardPlusAndShadows();
            EnsureFolder(GeneratedMatDir);
            EnsureFolder(BeltPropsPrefabDir);

            // 1. Configure FBX importers (Scale = 1, clean URP materials, no auto MeshColliders)
            ConfigureModelImporter(LobbyFbxPath);
            ConfigureModelImporter($"{PropsKitDir}/FoamCube_Soft.fbx");
            ConfigureModelImporter($"{PropsKitDir}/Plush_Prop_Bear.fbx");
            ConfigureModelImporter($"{PropsKitDir}/Plush_Prop_Bunny.fbx");
            ConfigureModelImporter($"{PropsKitDir}/Plush_Prop_Dino.fbx");
            ConfigureModelImporter($"{PropsKitDir}/Plush_Cushion.fbx");
            ConfigureModelImporter($"{FactoryPropsKitDir}/Box_Cardboard_Closed.fbx");
            ConfigureModelImporter($"{FactoryPropsKitDir}/Box_Cardboard_Open.fbx");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 2. Open existing LobbyArena.unity preserving NetworkManager, LobbyCoordinator, Volume, etc.
            Scene scene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);

            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 12;
            int grabbableLayer = LayerMask.NameToLayer("Grabbable");
            if (grabbableLayer < 0) grabbableLayer = 13;
            const int ignoreRaycastLayer = 2;

            PhysicsMaterial floorPhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Physics/FactoryFloor_PhysMat.asset");
            PhysicsMaterial conveyorPhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Physics/ConveyorBelt_PhysMat.asset");
            PhysicsMaterial foamPhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Physics/FoamPit_PhysMat.asset");
            PhysicsMaterial cratePhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Physics/CardboardBox_PhysMat.asset");
            TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FredokaFontPath);

            // 3. Remove legacy Lobby geometry & old station objects (keeping NetworkManager, LobbyCoordinator, Main Camera, Global Volume)
            RemoveOldLobbyObjects(scene);

            // 4. Instantiate Lobby_Factory_Final.fbx at (0,0,0) with Scale = (1,1,1)
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(LobbyFbxPath);
            if (fbxAsset == null)
            {
                throw new FileNotFoundException($"Could not load FBX at {LobbyFbxPath}");
            }

            GameObject mapRoot = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, scene);
            mapRoot.name = "Lobby_Factory_Final";
            mapRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mapRoot.transform.localScale = Vector3.one;

            // Upgrade FBX materials cleanly for URP (transparent glass, emissive glow, crisp Lit shading)
            UpgradeLobbyFbxMaterialsToUrp(mapRoot);

            // Safety check: strip any collider accidentally imported on FBX meshes
            foreach (Collider col in mapRoot.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(col);
            }

            // Runtime systems root (colliders, triggers, spawns, dynamic cubes, UI)
            GameObject runtimeRoot = new GameObject("LobbyFactory_Systems");
            Transform colRoot = CreateChild(runtimeRoot.transform, "01_Colliders");
            Transform mechRoot = CreateChild(runtimeRoot.transform, "02_Mechanisms");
            Transform uiRoot = CreateChild(runtimeRoot.transform, "03_WorldUI");
            Transform shelfPlushRoot = CreateChild(runtimeRoot.transform, "04_ShelfDecorPlushies");
            Transform spawnsRoot = CreateChild(runtimeRoot.transform, "Anchor_PlayerSpawns");

            // Measure key structural zones directly from the real Unity FBX transforms/bounds
            Bounds floorBounds = ComputeGroupBounds(mapRoot, n => n.StartsWith("FloorTile_"));
            Bounds arenaBounds = ComputeGroupBounds(mapRoot, n => n == "Lobby_CentralArena_Paint");
            Bounds shelfBounds = ComputeGroupBounds(mapRoot, n => n.StartsWith("PlushShelf_Col_"));

            Debug.Log($"[LobbyIntegrator] FloorBounds={floorBounds}, ArenaBounds={arenaBounds}, ShelfBounds={shelfBounds}");

            // 5. Base Colliders (Floor, 4 Walls w/ Drag Portal Opening, Closed Roof, Pillars, Shelf Front Barrier)
            SetupBaseArchitectureColliders(mapRoot, colRoot, floorBounds, shelfBounds, envLayer, floorPhys);

            // 5b. Drag Strip Hall Colliders, Jump Ramp, Boost Pads & Portal Sign ("TEST TRACK • DRAG STRIP")
            Bounds dragBounds = SetupDragStripZone(
                mapRoot, colRoot, mechRoot, uiRoot, envLayer, ignoreRaycastLayer, floorPhys, fontAsset);

            // 6. Player Spawn Points in safe center arena + wire LobbySpawnBoxManager
            SetupPlayerSpawns(spawnsRoot, arenaBounds, floorBounds.max.y);

            // 7. Out-of-bounds respawn trigger safety net (expanded to include Drag Strip)
            Bounds totalFloorBounds = floorBounds;
            if (dragBounds.size.sqrMagnitude > 0.1f) totalFloorBounds.Encapsulate(dragBounds);
            SetupRespawnZone(mechRoot, totalFloorBounds, ignoreRaycastLayer);

            // 8. East Host START Platform (smooth inclined ramp collider + railings + Button_Start_Cap + Sign_Ready + SessionInfo + Sign_Start)
            TMP_Text readySignLabel = SetupEastStartPlatform(
                mapRoot, colRoot, uiRoot, envLayer, ignoreRaycastLayer, floorPhys, fontAsset, out TMP_Text sessionInfoLabel);

            // 9. 8 Numbered Floor Pads (1..8 TMP + LobbyReadyBoard sequential emission + Wall Session Code/Mode)
            SetupNumberedFloorPadsAndReadyBoard(mapRoot, uiRoot, readySignLabel, sessionInfoLabel, fontAsset);

            // 10. Giant Wall Fan (LobbyFanSpinner + gentle VentForceZone)
            SetupWallFan(mapRoot, mechRoot, ignoreRaycastLayer);

            // 11. Closed West Conveyor Belt System (ConveyorBelt + ConveyorUVScroll + ConveyorPropSpawner + Despawner)
            SetupConveyorSystem(
                mapRoot, colRoot, mechRoot, envLayer, grabbableLayer, ignoreRaycastLayer,
                conveyorPhys, cratePhys);

            // 12. Overhead Ambient Claws (Claw_Left & Claw_Right patrolling Overhead_Crane_Yellow)
            SetupAmbientClaws(mapRoot);

            // 13. Foam Pit (intact single-mesh base + sunken floor collider + drag trigger + 22 loose non-grabbable physics cubes!)
            Transform foamCubesRoot = CreateChild(runtimeRoot.transform, "05_FoamPitPhysicsCubes");
            SetupFoamPit(
                mapRoot, colRoot, mechRoot, foamCubesRoot, envLayer,
                ignoreRaycastLayer, floorPhys, foamPhys);

            // 13b. Wire Weight-Based GrabbableObject Props (Boxes = Medium, Barrels = Heavy) & PlayerGrabController on Gira Prefabs
            SetupLobbyGrabbableFloorProps(mapRoot, grabbableLayer, cratePhys);
            EnsurePlayerGrabControllerOnPlayerPrefabs();

            // 14. North Plushie Shelf decorative plushies inside all Anchor_PlushInside_* boxes
            PopulateShelfDisplayBoxes(mapRoot, shelfPlushRoot);

            // 15. South Wall: MapSelector_Station ("A Máquina de Garra" + < / > buttons)
            SetupMapSelectorStation(mapRoot, colRoot, uiRoot, envLayer, ignoreRaycastLayer, floorPhys, fontAsset);

            // 16. South Wall: Vestiario_Station ("VESTIÁRIO" + "ENTRAR PARA TROCAR SKIN" + Anchor_VestiarioTrigger)
            SetupVestiarioStation(mapRoot, colRoot, uiRoot, envLayer, ignoreRaycastLayer, floorPhys, fontAsset);

            // 16a. Stitched-cardboard ESC Pause Menu (CONTINUAR / SAIR PARA O MENU)
            SetupLobbyPauseMenu(uiRoot, fontAsset);

            // 16a-2. Diegetic Phone Controller QR Code Wall Panel (`plushworld.local` + LAN IP QR Code)
            SetupLobbyPhoneQrBoard(mapRoot, uiRoot, fontAsset);

            // 16b. Build/Update Plush_MiniBike Prefab and place EXACTLY ONE bike in a free open corner of the Lobby
            SetupLobbyMiniBike(scene, mapRoot, floorBounds, arenaBounds, shelfBounds, fontAsset, ignoreRaycastLayer);

            // 17. Bright clean URP Warehouse Lighting (Lobby + Drag Strip lamps, Forward+ rock-solid) & Hero Camera framing
            SetupBrightFactoryLighting(runtimeRoot.transform, mapRoot, floorBounds, shelfBounds);
            UpdateLobbyCamera(arenaBounds);

            // Ensure NetworkManager has PlayerPrefab, ConnectionApproval, OnlineSessionController & NetworkLobbyUI!
            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            if (nm != null)
            {
                GameObject giraNetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/NetworkGira_ActiveRagdoll.prefab");
                if (giraNetPrefab != null && nm.NetworkConfig != null)
                {
                    nm.NetworkConfig.PlayerPrefab = giraNetPrefab;
                    nm.NetworkConfig.ConnectionApproval = true;
                }
                if (nm.GetComponent<OnlineSessionController>() == null) nm.gameObject.AddComponent<OnlineSessionController>();
                if (nm.GetComponent<NetworkLobbyUI>() == null) nm.gameObject.AddComponent<NetworkLobbyUI>();
                EditorUtility.SetDirty(nm.gameObject);
            }

            // 18. Finalize Scene NetworkObject GlobalObjectIdHashes & Save
            FinalizeNetworkScene(scene, LobbyScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // -------------------------------------------------------------------
        // Cleanup & Material Helpers
        // -------------------------------------------------------------------

        private static void RemoveOldLobbyObjects(Scene scene)
        {
            HashSet<string> removeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "FactoryLobby_Root",
                "LobbyWardrobeStation",
                "LobbyMapSelectorStation",
                "LobbyHostButton",
                "LobbyReadyBoard",
                "LobbySpawnBoxManager",
                "LobbyPauseMenu",
                "DropSpawnerStation",
                "Lobby_Factory_Final",
                "LobbyFactory_Systems",
                "Plush_MiniBike",
                "Directional Light",
                "Lobby_KeyLight",
                "Lobby_FillLight",
            };

            List<GameObject> toDelete = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (removeNames.Contains(root.name) ||
                    root.name.StartsWith("WallSpotLight", StringComparison.OrdinalIgnoreCase) ||
                    root.name.StartsWith("LobbyLight", StringComparison.OrdinalIgnoreCase))
                {
                    toDelete.Add(root);
                }
            }

            foreach (GameObject go in toDelete)
            {
                Debug.Log($"[LobbyIntegrator] Removing legacy object: {go.name}");
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void ConfigureModelImporter(string assetPath)
        {
            ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (importer == null) return;

            bool changed = false;
            if (Mathf.Abs(importer.globalScale - 1f) > 1e-4f) { importer.globalScale = 1f; changed = true; }
            if (!importer.useFileScale) { importer.useFileScale = true; changed = true; }
            if (importer.addCollider) { importer.addCollider = false; changed = true; }
            if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                changed = true;
            }
            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static void UpgradeLobbyFbxMaterialsToUrp(GameObject root)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            Dictionary<string, Material> cache = new Dictionary<string, Material>();

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;

                bool replaced = false;
                Material[] updated = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    Material src = shared[i];
                    if (src == null) continue;

                    string cleanName = SanitizeMatName(src.name);
                    if (!cache.TryGetValue(cleanName, out Material urpMat))
                    {
                        urpMat = GetOrCreateUrpCopy(src, cleanName, urpLit);
                        cache[cleanName] = urpMat;
                    }
                    updated[i] = urpMat;
                    if (updated[i] != src) replaced = true;
                }

                if (replaced)
                {
                    r.sharedMaterials = updated;
                }

                // Clear plastic glass panes should not cast harsh shadows
                if (r.gameObject.name.Contains("DisplayBox_Glass"))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
        }

        private static Material GetOrCreateUrpCopy(Material src, string cleanName, Shader urpLit)
        {
            string matPath = $"{GeneratedMatDir}/{cleanName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            Color baseCol = src.HasProperty("_BaseColor")
                ? src.GetColor("_BaseColor")
                : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);

            float metallic = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f;
            float smoothness = src.HasProperty("_Smoothness") ? src.GetFloat("_Smoothness") : 0.42f;
            if (src.HasProperty("_Glossiness")) smoothness = src.GetFloat("_Glossiness");

            // Special material presets matching our Blender URP palette cleanly
            bool isGlass = cleanName.Contains("ClearPlastic");
            bool isGlow = cleanName.Contains("GlowWarm") || cleanName.Contains("SignGlowWarm");
            bool isDragEmissive = cleanName.Contains("BoostCyan") || cleanName.Contains("BoostYellow")
                || cleanName.Contains("BeaconOrange") || cleanName.Contains("XmasRed")
                || cleanName.Contains("XmasAmber") || cleanName.Contains("XmasGreen");

            if (isGlass)
            {
                baseCol = new Color(0.88f, 0.96f, 1.0f, 0.22f);
                smoothness = 0.85f;
                metallic = 0f;
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
            }
            else
            {
                baseCol.a = 1f;
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_ZWrite", 1f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 2000;
            }

            mat.SetColor("_BaseColor", baseCol);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", Mathf.Clamp(smoothness, 0.15f, 0.88f));

            if (isGlow)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.92f, 0.68f, 1f) * 2.2f);
            }
            else if (isDragEmissive)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", baseCol * 2.4f);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static string SanitizeMatName(string raw)
        {
            string s = string.IsNullOrEmpty(raw) ? "Mat_Default" : raw.Replace(" (Instance)", "").Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        // -------------------------------------------------------------------
        // 5. Base Colliders (Active Ragdoll Friendly!)
        // -------------------------------------------------------------------

        private static void SetupBaseArchitectureColliders(
            GameObject mapRoot,
            Transform colRoot,
            Bounds floorBounds,
            Bounds shelfBounds,
            int envLayer,
            PhysicsMaterial floorPhys)
        {
            // Continuous smooth main floor collider (zero tile seams to snag Active Ragdolls)
            CreateSolidBoxCollider(
                "Floor_MainCollider",
                new Vector3(floorBounds.center.x, floorBounds.max.y - 0.50f, floorBounds.center.z),
                new Vector3(floorBounds.size.x + 2.0f, 1.0f, floorBounds.size.z + 2.0f),
                colRoot, envLayer, floorPhys);

            // 4 Perimeter Walls (West wall is split cleanly around the Drag Strip portal opening!)
            AddBoundsCollider("Wall_North_Collider", ComputeGroupBounds(mapRoot, n => n.StartsWith("Wall_North_")), colRoot, envLayer, floorPhys);
            AddBoundsCollider("Wall_South_Collider", ComputeGroupBounds(mapRoot, n => n.StartsWith("Wall_South_")), colRoot, envLayer, floorPhys);
            AddBoundsCollider("Wall_East_Collider", ComputeGroupBounds(mapRoot, n => n.StartsWith("Wall_East_")), colRoot, envLayer, floorPhys);

            bool hasDragPortal = FindDescendant(mapRoot.transform, "Anchor_DragPortal") != null;
            if (hasDragPortal)
            {
                // Solid main West wall section (segments 1..5, away from portal)
                AddBoundsCollider(
                    "Wall_West_Main_Collider",
                    ComputeGroupBounds(mapRoot, n =>
                        (n.StartsWith("Wall_West_Low_") || n.StartsWith("Wall_West_High_")) &&
                        !n.Contains("PortalSplit")),
                    colRoot, envLayer, floorPhys);
                // Flanking stubs & overhead lintel around the 6.5m x 5.0m open portal
                AddBoundsCollider("Wall_West_PortalLeft_Collider", ComputeGroupBounds(mapRoot, n => n.StartsWith("Wall_West_PortalSplit_Left")), colRoot, envLayer, floorPhys);
                AddBoundsCollider("Wall_West_PortalRight_Collider", ComputeGroupBounds(mapRoot, n => n.StartsWith("Wall_West_PortalSplit_Right")), colRoot, envLayer, floorPhys);
                AddBoundsCollider("Wall_West_PortalLintel_Collider", ComputeGroupBounds(mapRoot, n => n.StartsWith("Wall_West_PortalSplit_Lintel")), colRoot, envLayer, floorPhys);
            }
            else
            {
                AddBoundsCollider("Wall_West_Collider", ComputeGroupBounds(mapRoot, n => n.StartsWith("Wall_West_")), colRoot, envLayer, floorPhys);
            }

            // Closed Roof ceiling collider
            Bounds roofBounds = ComputeGroupBounds(mapRoot, n => n.StartsWith("RoofPanel_") || n.StartsWith("Lobby_Skylight_"));
            if (roofBounds.size.sqrMagnitude > 0.1f)
            {
                CreateSolidBoxCollider(
                    "Roof_ClosedCollider",
                    new Vector3(roofBounds.center.x, roofBounds.min.y + 0.35f, roofBounds.center.z),
                    new Vector3(floorBounds.size.x + 2.0f, 0.70f, floorBounds.size.z + 2.0f),
                    colRoot, envLayer, floorPhys);
            }

            // Yellow Structural Pillars (one tall BoxCollider per pillar base)
            foreach (Transform tf in FindAllByPrefix(mapRoot.transform, "Pillar_"))
            {
                if (!tf.name.EndsWith("_Bot")) continue;
                Bounds b = GetHierarchyBounds(tf.gameObject);
                if (b.size.sqrMagnitude < 0.01f) continue;
                CreateSolidBoxCollider(
                    $"{tf.name}_Collider",
                    new Vector3(b.center.x, floorBounds.max.y + 4.25f, b.center.z),
                    new Vector3(b.size.x, 8.5f, b.size.z),
                    colRoot, envLayer, floorPhys);
            }

            // Solid flat front barrier on North Plushie Shelf (`Anchor_ShelfFrontCollider`)
            if (shelfBounds.size.sqrMagnitude > 0.1f)
            {
                GameObject anchor = CreateSolidBoxCollider(
                    "Anchor_ShelfFrontCollider",
                    shelfBounds.center,
                    new Vector3(shelfBounds.size.x + 0.10f, shelfBounds.size.y + 0.10f, shelfBounds.size.z + 0.06f),
                    colRoot, envLayer, floorPhys);
                anchor.name = "Anchor_ShelfFrontCollider";
            }

            // Note: Loose Barrels (Heavy) and Cardboard Boxes (Medium) receive dynamic Rigidbody + GrabbableObject
            // in SetupLobbyGrabbableFloorProps instead of static colliders!
        }

        // -------------------------------------------------------------------
        // 5b. URP Forward+ Persistence & Lobby Drag Strip Zone
        // -------------------------------------------------------------------

        private static void EnsureUrpForwardPlusAndShadows()
        {
            const string rendererPath = "Assets/Settings/PlushURPRenderer.asset";
            const string pipelinePath = "Assets/Settings/PlushURPAsset.asset";

            UnityEngine.Object rendererAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(rendererPath);
            if (rendererAsset != null)
            {
                SerializedObject rso = new SerializedObject(rendererAsset);
                SerializedProperty modeProp = rso.FindProperty("m_RenderingMode");
                if (modeProp != null && modeProp.intValue != 2) // 2 = RenderingMode.ForwardPlus
                {
                    modeProp.intValue = 2;
                    rso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(rendererAsset);
                    Debug.Log("[LobbyIntegrator] Switched PlushURPRenderer to Forward+ (RenderingMode = 2).");
                }
            }

            UnityEngine.Object pipelineAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(pipelinePath);
            if (pipelineAsset != null)
            {
                SerializedObject pso = new SerializedObject(pipelineAsset);
                bool changed = false;
                SerializedProperty limitProp = pso.FindProperty("m_AdditionalLightsPerObjectLimit");
                if (limitProp != null && limitProp.intValue < 8)
                {
                    limitProp.intValue = 8;
                    changed = true;
                }
                SerializedProperty shadowDistProp = pso.FindProperty("m_ShadowDistance");
                if (shadowDistProp != null && shadowDistProp.floatValue < 70f)
                {
                    shadowDistProp.floatValue = 75f;
                    changed = true;
                }
                if (changed)
                {
                    pso.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(pipelineAsset);
                    Debug.Log("[LobbyIntegrator] Updated PlushURPAsset: AdditionalLightsPerObjectLimit=8, ShadowDistance=75m.");
                }
            }
        }

        private static Bounds SetupDragStripZone(
            GameObject mapRoot,
            Transform colRoot,
            Transform mechRoot,
            Transform uiRoot,
            int envLayer,
            int ignoreRaycastLayer,
            PhysicsMaterial floorPhys,
            TMP_FontAsset fontAsset)
        {
            Transform floorTf = FindDescendant(mapRoot.transform, "DragStrip_Floor_Asphalt");
            if (floorTf == null)
            {
                return new Bounds(Vector3.zero, Vector3.zero);
            }

            Transform dragColRoot = CreateChild(colRoot, "DragStrip_Colliders");

            // 1. Single continuous flush floor collider (zero lip/step at portal threshold!)
            Bounds dragFloorB = GetHierarchyBounds(floorTf.gameObject);
            CreateSolidBoxCollider(
                "DragStrip_Floor_Collider",
                new Vector3(dragFloorB.center.x, dragFloorB.max.y - 0.50f, dragFloorB.center.z),
                new Vector3(dragFloorB.size.x + 1.0f, 1.0f, dragFloorB.size.z + 1.0f),
                dragColRoot, envLayer, floorPhys);

            // 2. Solid BoxColliders for Drag Strip walls, bulkheads, turnaround walls, roof, portal frame posts & end bumpers
            string[] exactColliderPrefixes =
            {
                "DragStrip_Wall_",
                "DragStrip_Bulkhead_",
                "DragStrip_TurnWing_",
                "DragStrip_TurnWall_",
                "DragStrip_Roof_",
                "DragStrip_EndBumper_",
                "DragPortal_Post_",
                "DragPortal_Header",
            };

            foreach (Renderer r in mapRoot.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name;
                // Strictly ZERO colliders on visual decals & backdrop decor!
                if (n.StartsWith("Decal_") || n.StartsWith("Backdrop_") || n.StartsWith("DragStrip_Curb_"))
                    continue;
                if (n.Contains("_Trim") || n.Contains("Stripe") || n.Contains("Beacon") || n.Contains("Shutter"))
                    continue;

                bool match = false;
                for (int i = 0; i < exactColliderPrefixes.Length; i++)
                {
                    if (n.StartsWith(exactColliderPrefixes[i])) { match = true; break; }
                }
                if (!match) continue;

                Bounds b = r.bounds;
                if (b.size.sqrMagnitude < 0.01f) continue;
                CreateSolidBoxCollider($"{n}_Col", b.center, b.size, dragColRoot, envLayer, floorPhys);
            }

            // 3. Turnaround Central Island smooth Capsule collider
            Transform islandTf = FindDescendant(mapRoot.transform, "DragStrip_TurnIsland_Pad");
            if (islandTf != null)
            {
                Bounds ib = GetHierarchyBounds(islandTf.gameObject);
                GameObject islandColGo = new GameObject("DragStrip_TurnIsland_Col");
                islandColGo.layer = envLayer;
                islandColGo.isStatic = true;
                islandColGo.transform.SetParent(dragColRoot, false);
                islandColGo.transform.position = ib.center;
                CapsuleCollider cap = islandColGo.AddComponent<CapsuleCollider>();
                cap.radius = Mathf.Max(ib.extents.x, ib.extents.z);
                cap.height = Mathf.Max(ib.size.y, cap.radius * 2f);
                cap.sharedMaterial = floorPhys;
            }

            // 4. Smooth non-convex MeshCollider on optional DragStrip_JumpRamp
            Transform rampTf = FindDescendant(mapRoot.transform, "DragStrip_JumpRamp");
            if (rampTf != null)
            {
                MeshFilter mf = rampTf.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    rampTf.gameObject.layer = envLayer;
                    MeshCollider mc = rampTf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = false;
                    mc.sharedMaterial = floorPhys;
                }
            }

            // 5. Wire 2 RaceBoostPad triggers on Anchor_DragBoostPad_01..02
            for (int i = 1; i <= 2; i++)
            {
                Transform padAnchor = FindDescendant(mapRoot.transform, $"Anchor_DragBoostPad_{i:00}");
                if (padAnchor == null) continue;

                GameObject padGo = new GameObject($"DragStrip_BoostPad_{i:00}");
                padGo.layer = ignoreRaycastLayer;
                padGo.transform.SetParent(mechRoot, false);
                padGo.transform.position = padAnchor.position + Vector3.up * 0.65f;
                BoxCollider trig = padGo.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.size = new Vector3(4.8f, 1.5f, 2.7f);
                padGo.AddComponent<RaceBoostPad>();
            }

            // 6. Glowing World-Space TMP Sign "TEST TRACK • DRAG STRIP" above the portal facing into the Lobby
            Transform signAnchor = FindDescendant(mapRoot.transform, "Anchor_DragStripSign");
            if (signAnchor != null)
            {
                Vector3 toCenter = new Vector3(-signAnchor.position.x, 0f, 0f).normalized;
                Quaternion signRot = Quaternion.LookRotation(-toCenter, Vector3.up);
                CreateWorldTmp(
                    "DragStrip_Sign_Text",
                    "TEST TRACK • DRAG STRIP",
                    signAnchor.position + toCenter * 0.04f,
                    signRot,
                    new Vector2(4.10f, 0.58f),
                    new Color(0.14f, 0.12f, 0.10f, 1f),
                    1.6f, 3.6f,
                    uiRoot,
                    fontAsset);
            }

            Debug.Log($"[LobbyIntegrator] Drag Strip wired cleanly: floorBounds={dragFloorB}");
            return dragFloorB;
        }

        // -------------------------------------------------------------------
        // 6. Center Arena Player Spawns + LobbySpawnBoxManager
        // -------------------------------------------------------------------

        private static void SetupPlayerSpawns(Transform spawnsRoot, Bounds arenaBounds, float floorY)
        {
            // Spawn slightly above the clear central arena floor (Y + 0.20m) so colliders never penetrate on frame 1
            Vector3 center = new Vector3(arenaBounds.center.x, floorY + 0.20f, arenaBounds.center.z);
            const float spawnRadius = 2.85f;
            Transform[] spawnPoints = new Transform[8];

            for (int i = 0; i < 8; i++)
            {
                float rad = (i * 45f) * Mathf.Deg2Rad;
                Vector3 pos = center + new Vector3(Mathf.Cos(rad) * spawnRadius, 0f, Mathf.Sin(rad) * spawnRadius);
                Vector3 lookDir = (center - pos);
                lookDir.y = 0f;
                Quaternion rot = lookDir.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(lookDir.normalized, Vector3.up) : Quaternion.identity;

                GameObject sp = new GameObject($"Spawn_0{i + 1}");
                sp.transform.SetParent(spawnsRoot, false);
                sp.transform.SetPositionAndRotation(pos, rot);
                spawnPoints[i] = sp.transform;
            }

            GameObject boxMgrGo = new GameObject("LobbySpawnBoxManager");
            boxMgrGo.AddComponent<NetworkObject>();
            LobbySpawnBoxManager mgr = boxMgrGo.AddComponent<LobbySpawnBoxManager>();
            mgr.Configure(spawnPoints, new GameObject[8], new Transform[8]);
        }

        private static void SetupRespawnZone(Transform mechRoot, Bounds floorBounds, int ignoreRaycastLayer)
        {
            GameObject respawnGo = new GameObject("LobbyRespawnZone");
            respawnGo.layer = ignoreRaycastLayer;
            respawnGo.transform.SetParent(mechRoot, false);
            respawnGo.transform.position = new Vector3(floorBounds.center.x, floorBounds.min.y - 5.5f, floorBounds.center.z);
            BoxCollider col = respawnGo.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(floorBounds.size.x + 35f, 3.0f, floorBounds.size.z + 35f);
            respawnGo.AddComponent<LobbyRespawnZone>();
        }

        // -------------------------------------------------------------------
        // 8. East START Platform (Smooth Ramp Collider, Railings, Button, Signs)
        // -------------------------------------------------------------------

        private static TMP_Text SetupEastStartPlatform(
            GameObject mapRoot,
            Transform colRoot,
            Transform uiRoot,
            int envLayer,
            int ignoreRaycastLayer,
            PhysicsMaterial floorPhys,
            TMP_FontAsset fontAsset,
            out TMP_Text sessionInfoLabel)
        {
            sessionInfoLabel = null;
            Transform platRoot = FindDescendant(mapRoot.transform, "StartPlatform_Complete");
            if (platRoot == null)
            {
                Debug.LogWarning("[LobbyIntegrator] StartPlatform_Complete not found in FBX!");
                return null;
            }

            // Compute platform world orientation & exact deck/ramp dimensions from StartPlatform_Complete's local space!
            // In Blender StartPlatform_Complete:
            //   Deck: X in [-1.7..+1.7], Y in [-3.8..+3.8], Z in [0..1.4]
            //   Ramp: X in [-1.45..+0.75] (cx=-0.35, w=2.2), Y in [-8.0..-3.8] (rises Z: 0.08 -> 1.40)
            // Find world positions of key corners via TransformPoint using Blender->Unity mapping verified by Button_Base!
            Transform btnBase = FindDescendantContaining(platRoot, "Button_Base");
            Transform btnCap = FindDescendantContaining(platRoot, "Button_Start_Cap");

            // Measure overall bounds of StartPlatform_Structure to derive exact world axes reliably
            Transform structTf = FindDescendant(platRoot, "StartPlatform_Structure");
            Bounds platBounds = GetHierarchyBounds(structTf != null ? structTf.gameObject : platRoot.gameObject);
            Vector3 btnWorld = btnBase != null ? btnBase.position : platRoot.position + Vector3.up * 1.4f;
            float deckTopY = btnBase != null ? btnBase.position.y : 1.40f;

            // Main Stage Deck Solid BoxCollider (3.4m wide in X, 7.6m long in Z, top flush at deckTopY!)
            // Determine whether the ramp extends along +Z or -Z in Unity from overall bounds vs platRoot.position
            Vector3 pPos = platRoot.position;
            float rampDirZ = (platBounds.center.z - pPos.z) >= 0f ? 1f : -1f; // Direction from stage center toward ramp foot
            float arenaDirX = pPos.x > 0f ? -1f : 1f;                         // Direction from East stage toward arena center

            // Deck spans Z in [pPos.z - 3.8, pPos.z + 3.8], X in [pPos.x - 1.7, pPos.x + 1.7]
            CreateSolidBoxCollider(
                "StartPlatform_DeckCollider",
                new Vector3(pPos.x, deckTopY * 0.5f, pPos.z),
                new Vector3(3.40f, deckTopY, 7.60f),
                colRoot, envLayer, floorPhys);

            // Smooth Flat Inclined Ramp BoxCollider (`Anchor_HostRampCollider`) — zero snagging for Active Ragdolls!
            // Ramp runs 4.20m from edge (pPos.z + rampDirZ * 3.80) to foot (pPos.z + rampDirZ * 8.00)
            float rampCenterZ = pPos.z + rampDirZ * (3.80f + 2.10f);
            float rampCenterX = pPos.x + arenaDirX * 0.35f;
            float rise = deckTopY - 0.06f;
            float run = 4.20f;
            float slopeLen = Mathf.Sqrt(run * run + rise * rise) + 0.16f;
            float slopeDeg = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            float rampThickness = 0.24f;

            GameObject rampColGo = new GameObject("Anchor_HostRampCollider");
            rampColGo.layer = envLayer;
            rampColGo.transform.SetParent(colRoot, false);
            // Offset perpendicular downward by half thickness so the TOP face matches the exact visual ramp surface!
            Vector3 rampUpNormal = Quaternion.Euler(rampDirZ > 0f ? slopeDeg : -slopeDeg, 0f, 0f) * Vector3.up;
            Vector3 rampSurfaceMid = new Vector3(rampCenterX, 0.06f + rise * 0.5f, rampCenterZ);
            rampColGo.transform.position = rampSurfaceMid - rampUpNormal * (rampThickness * 0.5f);
            rampColGo.transform.rotation = Quaternion.Euler(rampDirZ > 0f ? slopeDeg : -slopeDeg, 0f, 0f);
            BoxCollider rampCol = rampColGo.AddComponent<BoxCollider>();
            rampCol.size = new Vector3(2.08f, rampThickness, slopeLen);
            rampCol.sharedMaterial = floorPhys;

            // Sloped ramp railing colliders (left & right curbs)
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject rRail = new GameObject(side < 0 ? "HostRamp_RailL_Col" : "HostRamp_RailR_Col");
                rRail.layer = envLayer;
                rRail.transform.SetParent(colRoot, false);
                Vector3 railMid = rampSurfaceMid + new Vector3(side * 1.06f, 0.56f, 0f);
                rRail.transform.position = railMid;
                rRail.transform.rotation = rampColGo.transform.rotation;
                BoxCollider rc = rRail.AddComponent<BoxCollider>();
                rc.size = new Vector3(0.16f, 1.08f, slopeLen);
                rc.sharedMaterial = floorPhys;
            }

            // Upper deck safety railing colliders (arena side, back short side, and wall-side stub next to ramp opening)
            CreateSolidBoxCollider(
                "HostDeck_RailArena_Col",
                new Vector3(pPos.x + arenaDirX * 1.62f, deckTopY + 0.54f, pPos.z),
                new Vector3(0.18f, 1.08f, 7.60f),
                colRoot, envLayer, floorPhys);
            CreateSolidBoxCollider(
                "HostDeck_RailBack_Col",
                new Vector3(pPos.x, deckTopY + 0.54f, pPos.z - rampDirZ * 3.72f),
                new Vector3(3.40f, 1.08f, 0.18f),
                colRoot, envLayer, floorPhys);
            CreateSolidBoxCollider(
                "HostDeck_RailStub_Col",
                new Vector3(pPos.x - arenaDirX * 1.22f, deckTopY + 0.54f, pPos.z + rampDirZ * 3.72f),
                new Vector3(0.96f, 1.08f, 0.18f),
                colRoot, envLayer, floorPhys);

            // Wire Wall Signage: Sign_Ready ("READY: 0 / 8" + Session Code/Mode line) & Sign_Start ("START")
            TMP_Text readyLabel = null;
            Transform signReady = FindDescendant(mapRoot.transform, "Sign_Ready");
            if (signReady != null)
            {
                Bounds sb = GetHierarchyBounds(signReady.gameObject);
                float faceX = sb.center.x + arenaDirX * (sb.extents.x + 0.03f);
                Quaternion faceRot = Quaternion.LookRotation(-Vector3.right * arenaDirX, Vector3.up);

                // Upper row: player counter ("READY: 0 / 8")
                Vector3 readyPos = new Vector3(faceX, sb.center.y + 0.16f, sb.center.z);
                readyLabel = CreateWorldTmp(
                    "Sign_Ready_Text", "READY: 0 / 8", readyPos, faceRot,
                    new Vector2(3.05f, 0.46f), new Color(1f, 0.88f, 0.28f, 1f),
                    2.0f, 4.0f, uiRoot, fontAsset);

                // Lower row: live session info ("CÓDIGO: XXXXXX" / "MODO: LAN" / "MODO: LOCAL")
                Vector3 sessionPos = new Vector3(faceX, sb.center.y - 0.21f, sb.center.z);
                sessionInfoLabel = CreateWorldTmp(
                    "Sign_SessionInfo_Text", "MODO: LOCAL", sessionPos, faceRot,
                    new Vector2(3.05f, 0.36f), new Color(0.42f, 0.94f, 1.00f, 1f),
                    1.5f, 3.0f, uiRoot, fontAsset);
            }

            TMP_Text startLabel = null;
            Transform signStart = FindDescendant(mapRoot.transform, "Sign_Start");
            if (signStart != null)
            {
                Bounds sb = GetHierarchyBounds(signStart.gameObject);
                Vector3 facePos = new Vector3(sb.center.x + arenaDirX * (sb.extents.x + 0.03f), sb.center.y, sb.center.z);
                Quaternion faceRot = Quaternion.LookRotation(-Vector3.right * arenaDirX, Vector3.up);
                startLabel = CreateWorldTmp(
                    "Sign_Start_Text", "START", facePos, faceRot,
                    new Vector2(1.15f, 0.95f), new Color(0.88f, 0.34f, 0.14f, 1f),
                    2.0f, 4.2f, uiRoot, fontAsset);
            }

            // Wire Giant START Button (`LobbyHostButton` NetworkObject) -> depresses `Button_Start_Cap` along world Y down!
            GameObject hostBtnGo = new GameObject("LobbyHostButton");
            hostBtnGo.layer = ignoreRaycastLayer;
            hostBtnGo.transform.position = btnWorld + Vector3.up * 0.28f;
            hostBtnGo.AddComponent<NetworkObject>();

            // Solid base collider so players can step onto base
            CreateSolidBoxCollider("ButtonStart_BaseCol", btnWorld + Vector3.up * 0.18f, new Vector3(1.45f, 0.36f, 1.45f), colRoot, envLayer, floorPhys);

            SphereCollider trig = hostBtnGo.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.radius = 1.15f;
            trig.center = new Vector3(0f, 0.25f, 0f);

            Renderer capRend = btnCap != null ? btnCap.GetComponentInChildren<Renderer>(true) : null;
            // Convert world Vector3.down * 0.14 into btnCap.parent's local space (accounts for Blender 270-deg X rot!)
            Vector3 localDownOffset = btnCap != null && btnCap.parent != null
                ? btnCap.parent.InverseTransformVector(Vector3.down * 0.14f)
                : new Vector3(0f, -0.14f, 0f);

            LobbyHostButton hostBtn = hostBtnGo.AddComponent<LobbyHostButton>();
            hostBtn.ConfigureReferences(btnCap, capRend, null, localDownOffset);
            Debug.Log($"[LobbyIntegrator] START button wired: base={(btnBase != null ? btnBase.name : "NULL")}, cap={(btnCap != null ? btnCap.name : "NULL")}, localDown={localDownOffset}");
            _ = startLabel;

            return readyLabel;
        }

        // -------------------------------------------------------------------
        // 9. Numbered Floor Pads 1-8 + LobbyReadyBoard
        // -------------------------------------------------------------------

        private static void SetupNumberedFloorPadsAndReadyBoard(
            GameObject mapRoot,
            Transform uiRoot,
            TMP_Text readySignLabel,
            TMP_Text sessionInfoLabel,
            TMP_FontAsset fontAsset)
        {
            Transform[] padTfs = new Transform[8];
            Renderer[] padRends = new Renderer[8];

            for (int i = 0; i < 8; i++)
            {
                string padName = $"FloorPad_{i + 1:00}";
                Transform tf = FindDescendant(mapRoot.transform, padName);
                if (tf == null)
                {
                    Debug.LogWarning($"[LobbyIntegrator] {padName} not found!");
                    continue;
                }

                padTfs[i] = tf;
                padRends[i] = tf.GetComponentInChildren<Renderer>(true);

                Bounds pb = GetHierarchyBounds(tf.gameObject);
                // Place crisp World-Space number "1".."8" cleanly centered on top of the circular disc
                Vector3 discCenter = new Vector3(tf.position.x, pb.max.y + 0.015f, tf.position.z);
                TMP_Text numTmp = CreateWorldTmp(
                    $"FloorPad_Num_{i + 1}",
                    (i + 1).ToString(),
                    discCenter,
                    Quaternion.Euler(90f, 0f, 0f),
                    new Vector2(1.15f, 1.15f),
                    new Color(0.16f, 0.22f, 0.30f, 1f),
                    3.2f, 7.6f,
                    uiRoot,
                    fontAsset);
                _ = numTmp;
            }

            GameObject boardGo = new GameObject("LobbyReadyBoard");
            boardGo.AddComponent<NetworkObject>();
            LobbyReadyBoard board = boardGo.AddComponent<LobbyReadyBoard>();
            board.Configure(padTfs, padRends, readySignLabel, sessionInfoLabel);
        }

        // -------------------------------------------------------------------
        // 10. Giant Wall Fan (`LobbyFanSpinner` + gentle `VentForceZone`)
        // -------------------------------------------------------------------

        private static void SetupWallFan(GameObject mapRoot, Transform mechRoot, int ignoreRaycastLayer)
        {
            Transform fanRoot = FindDescendant(mapRoot.transform, "West_Wall_Fan");
            if (fanRoot == null)
            {
                Debug.LogWarning("[LobbyIntegrator] West_Wall_Fan not found!");
                return;
            }

            Transform blades = FindDescendant(fanRoot, "Fan_Blades");
            if (blades != null)
            {
                // Auto-detect spin axis: thinnest local mesh extent axis is the shaft axis!
                Vector3 spinAxis = Vector3.forward;
                MeshFilter mf = blades.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    Vector3 sz = mf.sharedMesh.bounds.size;
                    if (sz.x <= sz.y && sz.x <= sz.z) spinAxis = Vector3.right;
                    else if (sz.y <= sz.x && sz.y <= sz.z) spinAxis = Vector3.up;
                    else spinAxis = Vector3.forward;
                }

                LobbyFanSpinner spinner = blades.gameObject.AddComponent<LobbyFanSpinner>();
                spinner.Configure(blades, spinAxis, 220f);
            }

            // Gentle optional VentForceZone right in front of the fan (blowing toward arena center)
            Bounds fb = GetHierarchyBounds(fanRoot.gameObject);
            Vector3 blowDir = fb.center.x < 0f ? Vector3.right : Vector3.left;

            GameObject ventGo = new GameObject("WestFan_VentForceZone");
            ventGo.layer = ignoreRaycastLayer;
            ventGo.transform.SetParent(mechRoot, false);
            ventGo.transform.position = fb.center + blowDir * 3.4f;
            ventGo.transform.rotation = Quaternion.LookRotation(blowDir, Vector3.up);

            BoxCollider trig = ventGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.size = new Vector3(2.6f, 2.8f, 6.2f);

            VentForceZone vent = ventGo.AddComponent<VentForceZone>();
            // Spin handled by LobbyFanSpinner on Fan_Blades; set gentle breeze acceleration
            SetPrivateField(vent, "localWindDirection", Vector3.forward);
            SetPrivateField(vent, "maxWindAcceleration", 8.5f);
            SetPrivateField(vent, "upwardLift", 1.8f);
            SetPrivateField(vent, "windRange", 6.5f);
            SetPrivateField(vent, "bladeSpinSpeed", 0f);

            GameObject emitOrigin = new GameObject("WindEmitterOrigin");
            emitOrigin.transform.SetParent(ventGo.transform, false);
            emitOrigin.transform.localPosition = new Vector3(0f, 0f, -2.9f);
            vent.ConfigureVisuals(null, emitOrigin.transform);
        }

        // -------------------------------------------------------------------
        // 11. Closed West Conveyor Belt System + UV Scroll + Prop Spawner
        // -------------------------------------------------------------------

        private static void SetupConveyorSystem(
            GameObject mapRoot,
            Transform colRoot,
            Transform mechRoot,
            int envLayer,
            int grabbableLayer,
            int ignoreRaycastLayer,
            PhysicsMaterial conveyorPhys,
            PhysicsMaterial cratePhys)
        {
            const float beltSpeed = 1.45f;
            Texture2D cleanRibsTex = EnsureCleanConveyorRubberTexture();
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");

            // Clean matte dark-grey rubber (#262A30, Roughness 0.75 -> Smoothness 0.25) with clean ribs for straight runs
            Material straightBeltMat = null;
            Material curveBeltMat = null;
            if (urpLit != null)
            {
                string straightMatPath = $"{GeneratedMatDir}/Mat_ConveyorRubber_Clean.mat";
                straightBeltMat = AssetDatabase.LoadAssetAtPath<Material>(straightMatPath);
                if (straightBeltMat == null)
                {
                    straightBeltMat = new Material(urpLit);
                    AssetDatabase.CreateAsset(straightBeltMat, straightMatPath);
                }
                straightBeltMat.SetColor("_BaseColor", Color.white);
                straightBeltMat.SetFloat("_Metallic", 0f);
                straightBeltMat.SetFloat("_Smoothness", 0.25f);
                if (cleanRibsTex != null)
                {
                    straightBeltMat.SetTexture("_BaseMap", cleanRibsTex);
                    straightBeltMat.mainTextureScale = new Vector2(1f, 3f);
                }
                EditorUtility.SetDirty(straightBeltMat);

                // Solid matte dark rubber (#262A30) on curved segments -> ZERO UV stretching/distortion!
                string curveMatPath = $"{GeneratedMatDir}/Mat_ConveyorRubber_Curve.mat";
                curveBeltMat = AssetDatabase.LoadAssetAtPath<Material>(curveMatPath);
                if (curveBeltMat == null)
                {
                    curveBeltMat = new Material(urpLit);
                    AssetDatabase.CreateAsset(curveBeltMat, curveMatPath);
                }
                curveBeltMat.SetTexture("_BaseMap", null);
                curveBeltMat.SetColor("_BaseColor", new Color(0.149f, 0.165f, 0.188f, 1f)); // #262A30
                curveBeltMat.SetFloat("_Metallic", 0f);
                curveBeltMat.SetFloat("_Smoothness", 0.25f);
                EditorUtility.SetDirty(curveBeltMat);
            }

            string[] orderedNames =
            {
                "West_Conveyor_Out",
                "West_Conveyor_Curve_Top",
                "West_Conveyor_Run_1",
                "West_Conveyor_Run_2",
                "West_Conveyor_Run_3",
                "West_Conveyor_Run_4",
                "West_Conveyor_Curve_Bot",
                "West_Conveyor_In",
            };

            List<Transform> segments = new List<Transform>();
            foreach (string segName in orderedNames)
            {
                Transform tf = FindDescendant(mapRoot.transform, segName);
                if (tf != null) segments.Add(tf);
            }

            Transform tunnelIn = FindDescendant(mapRoot.transform, "West_Conveyor_Tunnel_In");
            Transform tunnelOut = FindDescendant(mapRoot.transform, "West_Conveyor_Tunnel_Out");

            // Solid colliders on both conveyor tunnels (top hood + outer side posts, center belt open!)
            foreach (Transform tun in new[] { tunnelIn, tunnelOut })
            {
                if (tun == null) continue;
                Bounds tb = GetHierarchyBounds(tun.gameObject);
                CreateSolidBoxCollider($"{tun.name}_TopCol", new Vector3(tb.center.x, tb.max.y - 0.25f, tb.center.z), new Vector3(tb.size.x, 0.50f, tb.size.z), colRoot, envLayer, conveyorPhys);
                CreateSolidBoxCollider($"{tun.name}_SideN", new Vector3(tb.center.x, tb.center.y, tb.max.z - 0.14f), new Vector3(tb.size.x, tb.size.y, 0.28f), colRoot, envLayer, conveyorPhys);
                CreateSolidBoxCollider($"{tun.name}_SideS", new Vector3(tb.center.x, tb.center.y, tb.min.z + 0.14f), new Vector3(tb.size.x, tb.size.y, 0.28f), colRoot, envLayer, conveyorPhys);
            }

            Vector3 firstPushDir = Vector3.left;
            for (int i = 0; i < segments.Count; i++)
            {
                Transform seg = segments[i];
                Bounds b = GetHierarchyBounds(seg.gameObject);
                bool isCurve = seg.name.Contains("Curve");

                // Compute exact travel vector along the path
                Vector3 pushWorld;
                if (i == 0 && segments.Count > 1)
                {
                    pushWorld = (segments[1].position - seg.position);
                }
                else if (i == segments.Count - 1 && tunnelOut != null)
                {
                    pushWorld = (tunnelOut.position - seg.position);
                }
                else if (i > 0 && i < segments.Count - 1)
                {
                    Vector3 vIn = (seg.position - segments[i - 1].position).normalized;
                    Vector3 vOut = (segments[i + 1].position - seg.position).normalized;
                    pushWorld = (vIn + vOut);
                }
                else
                {
                    pushWorld = Vector3.left;
                }
                pushWorld.y = 0f;
                pushWorld = pushWorld.sqrMagnitude > 1e-4f ? pushWorld.normalized : Vector3.left;
                if (i == 0) firstPushDir = pushWorld;

                // 1. Solid deck BoxCollider up to belt top (Y = 0.56m)
                float beltTopY = 0.56f;
                CreateSolidBoxCollider(
                    $"{seg.name}_SolidCol",
                    new Vector3(b.center.x, beltTopY * 0.5f, b.center.z),
                    new Vector3(b.size.x - 0.02f, beltTopY, b.size.z - 0.02f),
                    colRoot, envLayer, conveyorPhys);

                // 2. Invisible side guard rail BoxColliders (height 0.65m) keeping props safely on the belt!
                float guardH = 0.65f;
                float guardY = beltTopY + guardH * 0.5f;
                if (!isCurve)
                {
                    Vector3 sidePerp = Vector3.Cross(Vector3.up, pushWorld).normalized;
                    bool alongX = Mathf.Abs(pushWorld.x) > Mathf.Abs(pushWorld.z);
                    float segLen = alongX ? b.size.x : b.size.z;
                    float halfW = (alongX ? b.size.z : b.size.x) * 0.5f - 0.07f;
                    Vector3 railSize = alongX ? new Vector3(segLen + 0.04f, guardH, 0.14f) : new Vector3(0.14f, guardH, segLen + 0.04f);

                    for (int sgn = -1; sgn <= 1; sgn += 2)
                    {
                        CreateSolidBoxCollider($"{seg.name}_Guide_{sgn}", new Vector3(b.center.x, guardY, b.center.z) + sidePerp * (sgn * halfW), railSize, colRoot, envLayer, conveyorPhys);
                    }
                }
                else
                {
                    // Exact circular arc center & polygonal inner/outer guide rails for 90-deg curves!
                    Vector3 prevDir = i > 0 ? (seg.position - segments[i - 1].position) : Vector3.left;
                    Vector3 nextDir = i < segments.Count - 1 ? (segments[i + 1].position - seg.position) : Vector3.forward;
                    prevDir.y = 0f; nextDir.y = 0f;
                    prevDir.Normalize(); nextDir.Normalize();

                    // Curve center sits at seg.position - prevDir*1.5 + nextDir*1.5? Wait: verify against live coords!
                    // Curve_Top at (12.0, -4.5): prevDir=(-1,0,0), nextDir=(0,0,+1) -> center = (13.5, 0, -3.0) = seg - prevDir*1.5 + nextDir*1.5!
                    // Curve_Bot at (12.0, +6.5): prevDir=(0,0,+1), nextDir=(+1,0,0) -> center = (13.5, 0, +5.0) = seg - prevDir*1.5 + nextDir*1.5!
                    Vector3 arcCenter = new Vector3(seg.position.x, 0f, seg.position.z) - prevDir * 1.50f + nextDir * 1.50f;
                    bool isClockwise = Vector3.Cross(prevDir, nextDir).y > 0f;

                    // Outer & inner polygonal guard walls (4 chord segments each around the 90-deg arc)
                    Vector3 rStart = (-nextDir).normalized; // Vector from arcCenter to entry midpoint
                    for (int k = 0; k < 4; k++)
                    {
                        float t = (k + 0.5f) / 4.0f;
                        float angDeg = (isClockwise ? 90f : -90f) * t;
                        Vector3 radial = Quaternion.Euler(0f, angDeg, 0f) * rStart;
                        Vector3 tang = Vector3.Cross(Vector3.up, radial).normalized;
                        Quaternion chordRot = Quaternion.LookRotation(tang, Vector3.up);

                        // Outer wall at R = 2.34m (generous 1.52m curve channel so wide boxes never wedge!)
                        GameObject outerG = new GameObject($"{seg.name}_OuterGuide_{k}");
                        outerG.layer = envLayer;
                        outerG.isStatic = true;
                        outerG.transform.SetParent(colRoot, false);
                        outerG.transform.SetPositionAndRotation(arcCenter + radial * 2.34f + Vector3.up * guardY, chordRot);
                        BoxCollider obc = outerG.AddComponent<BoxCollider>();
                        obc.size = new Vector3(0.14f, guardH, 0.98f);
                        obc.sharedMaterial = conveyorPhys;

                        // Inner wall at R = 0.66m
                        GameObject innerG = new GameObject($"{seg.name}_InnerGuide_{k}");
                        innerG.layer = envLayer;
                        innerG.isStatic = true;
                        innerG.transform.SetParent(colRoot, false);
                        innerG.transform.SetPositionAndRotation(arcCenter + radial * 0.66f + Vector3.up * guardY, chordRot);
                        BoxCollider ibc = innerG.AddComponent<BoxCollider>();
                        ibc.size = new Vector3(0.14f, guardH, 0.38f);
                        ibc.sharedMaterial = conveyorPhys;
                    }

                    // Configure ConveyorBelt with exact arc-tangential force!
                    GameObject cTrigGo = new GameObject($"{seg.name}_BeltForce");
                    cTrigGo.layer = ignoreRaycastLayer;
                    cTrigGo.transform.SetParent(mechRoot, false);
                    cTrigGo.transform.position = new Vector3(b.center.x, beltTopY + 0.24f, b.center.z);
                    BoxCollider cTrigCol = cTrigGo.AddComponent<BoxCollider>();
                    cTrigCol.isTrigger = true;
                    cTrigCol.size = new Vector3(b.size.x, 0.54f, b.size.z);

                    ConveyorBelt cBelt = cTrigGo.AddComponent<ConveyorBelt>();
                    cBelt.ConfigureCurve(arcCenter, 1.50f, isClockwise, beltSpeed);
                }

                // 3. Straight ConveyorBelt trigger
                if (!isCurve)
                {
                    GameObject trigGo = new GameObject($"{seg.name}_BeltForce");
                    trigGo.layer = ignoreRaycastLayer;
                    trigGo.transform.SetParent(mechRoot, false);
                    trigGo.transform.position = new Vector3(b.center.x, beltTopY + 0.24f, b.center.z);
                    BoxCollider trigCol = trigGo.AddComponent<BoxCollider>();
                    trigCol.isTrigger = true;
                    trigCol.size = new Vector3(b.size.x, 0.54f, b.size.z);

                    ConveyorBelt belt = trigGo.AddComponent<ConveyorBelt>();
                    belt.Configure(pushWorld, beltSpeed, null, Vector2.up);
                }

                // 4. Apply clean rubber material + UV scroll on straight runs (clean matte rubber on curves!)
                Renderer segRend = seg.GetComponentInChildren<Renderer>(true);
                if (segRend != null && straightBeltMat != null && curveBeltMat != null)
                {
                    Material[] mats = segRend.sharedMaterials;
                    int rubberSlot = -1;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] != null && mats[m].name.Contains("Rubber"))
                        {
                            rubberSlot = m;
                            mats[m] = isCurve ? curveBeltMat : straightBeltMat;
                            break;
                        }
                    }
                    if (rubberSlot >= 0)
                    {
                        segRend.sharedMaterials = mats;
                        if (!isCurve)
                        {
                            // Determine UV scroll sign along local belt Y axis (box-projected top face uses (X, Y) UVs!)
                            ConveyorUVScroll uvScroll = segRend.gameObject.AddComponent<ConveyorUVScroll>();
                            uvScroll.Configure(segRend, rubberSlot, new Vector2(0f, -1f), beltSpeed, 0.65f);
                        }
                    }
                }
            }

            // Build lightweight Rigidbody + GrabbableObject prefabs with elevated angularDamping so plushies don't roll off!
            GameObject[] beltPrefabs = BuildConveyorPropPrefabs(grabbableLayer, cratePhys);

            // Attach ConveyorPropSpawner dead-center inside Entry Tunnel (`West_Conveyor_Tunnel_In`)
            ConveyorPropSpawner spawner = null;
            if (tunnelIn != null)
            {
                Bounds inB = GetHierarchyBounds(tunnelIn.gameObject);
                GameObject spawnerGo = new GameObject("ConveyorPropSpawner");
                spawnerGo.transform.SetParent(mechRoot, false);
                spawnerGo.transform.position = new Vector3(inB.center.x, 0.90f, inB.center.z) + firstPushDir * 0.35f;
                spawnerGo.transform.rotation = Quaternion.LookRotation(firstPushDir, Vector3.up);

                spawner = spawnerGo.AddComponent<ConveyorPropSpawner>();
                spawner.Configure(beltPrefabs, spawnerGo.transform, firstPushDir * (beltSpeed * 0.75f), 3.4f, 5.0f, 8);
                SetPrivateField(spawner, "lateralJitter", 0.06f);
            }

            // Attach generously sized ConveyorPropDespawner trigger across entrance & interior of Exit Tunnel (`West_Conveyor_Tunnel_Out`)
            if (tunnelOut != null)
            {
                Bounds outB = GetHierarchyBounds(tunnelOut.gameObject);
                GameObject despawnGo = new GameObject("ConveyorPropDespawner");
                despawnGo.layer = ignoreRaycastLayer;
                despawnGo.transform.SetParent(mechRoot, false);
                // Shift slightly toward belt entry mouth so props disappear smoothly right as they enter the chute
                despawnGo.transform.position = new Vector3(outB.center.x - 0.15f, 1.05f, outB.center.z);
                BoxCollider dCol = despawnGo.AddComponent<BoxCollider>();
                dCol.isTrigger = true;
                dCol.size = new Vector3(outB.size.x + 0.55f, 1.85f, outB.size.z * 0.92f);
                ConveyorPropDespawner despawner = despawnGo.AddComponent<ConveyorPropDespawner>();
                despawner.Configure(spawner);
            }

            // Make the conveyor & floor plushies/boxes inside FBX weight-aware GrabbableObjects!
            foreach (Transform tf in mapRoot.GetComponentsInChildren<Transform>(true))
            {
                if (tf.name.StartsWith("Conveyor_Plush_") || tf.name.StartsWith("Conveyor_Box_") || tf.name.StartsWith("Floor_Plush_"))
                {
                    bool isBox = tf.name.Contains("Box");
                    WeightCategory cat = isBox ? WeightCategory.Medium : WeightCategory.Light;
                    float mass = isBox ? 4.8f : (tf.name.Contains("Cushion") ? 1.0f : 1.3f);
                    ConfigureGrabbablePropObject(tf.gameObject, cat, mass, grabbableLayer, cratePhys);
                    if (tf.TryGetComponent(out Rigidbody rb))
                    {
#if UNITY_6000_0_OR_NEWER
                        rb.angularDamping = 2.4f;
#else
                        rb.angularDrag = 2.4f;
#endif
                    }

                    if (tf.name.StartsWith("Conveyor_"))
                    {
                        tf.gameObject.AddComponent<ConveyorSpawnedProp>();
                    }
                }
            }
        }

        private static Texture2D EnsureCleanConveyorRubberTexture()
        {
            const string texPath = "Assets/Textures/ConveyorRubberRibs.png";
            const int w = 256;
            const int h = 256;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

            Color32 baseRubber = new Color32(38, 42, 48, 255);    // #262A30
            Color32 ribLight = new Color32(58, 64, 74, 255);      // Clean subtle rubber bar
            Color32 ribGroove = new Color32(28, 31, 36, 255);     // Crisp recess edge
            Color32 edgeTrim = new Color32(48, 53, 60, 255);

            for (int y = 0; y < h; y++)
            {
                int band = y % 64;
                for (int x = 0; x < w; x++)
                {
                    Color32 c = baseRubber;
                    if (x < 10 || x >= w - 10)
                    {
                        c = edgeTrim;
                    }
                    else if (band >= 24 && band <= 34)
                    {
                        c = ribLight;
                    }
                    else if (band == 23 || band == 35)
                    {
                        c = ribGroove;
                    }
                    tex.SetPixel(x, y, c);
                }
            }
            tex.Apply();
            File.WriteAllBytes(Path.GetFullPath(texPath), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (ti != null)
            {
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Bilinear;
                ti.anisoLevel = 4;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        }

        private static GameObject[] BuildConveyorPropPrefabs(int grabbableLayer, PhysicsMaterial physMat)
        {
            (string fbx, string prefabName, WeightCategory cat, float mass)[] specs =
            {
                ($"{PropsKitDir}/Plush_Prop_Bear.fbx", "BeltProp_PlushBear", WeightCategory.Light, 1.3f),
                ($"{PropsKitDir}/Plush_Prop_Bunny.fbx", "BeltProp_PlushBunny", WeightCategory.Light, 1.2f),
                ($"{PropsKitDir}/Plush_Prop_Dino.fbx", "BeltProp_PlushDino", WeightCategory.Light, 1.4f),
                ($"{PropsKitDir}/Plush_Cushion.fbx", "BeltProp_PlushCushion", WeightCategory.Light, 1.0f),
                ($"{FactoryPropsKitDir}/Box_Cardboard_Closed.fbx", "BeltProp_CardboardBox", WeightCategory.Medium, 5.0f),
                ($"{FactoryPropsKitDir}/Box_Cardboard_Open.fbx", "BeltProp_CardboardBoxOpen", WeightCategory.Medium, 4.5f),
            };

            List<GameObject> prefabs = new List<GameObject>();
            foreach (var spec in specs)
            {
                GameObject srcFbx = AssetDatabase.LoadAssetAtPath<GameObject>(spec.fbx);
                if (srcFbx == null) continue;

                GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(srcFbx);
                temp.name = spec.prefabName;
                temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                temp.transform.localScale = Vector3.one;
                UpgradeLobbyFbxMaterialsToUrp(temp);

                foreach (Collider existing in temp.GetComponentsInChildren<Collider>(true))
                {
                    UnityEngine.Object.DestroyImmediate(existing);
                }

                ConfigureGrabbablePropObject(temp, spec.cat, spec.mass, grabbableLayer, physMat);
                if (temp.TryGetComponent(out Rigidbody beltRb))
                {
#if UNITY_6000_0_OR_NEWER
                    beltRb.angularDamping = 2.4f;
#else
                    beltRb.angularDrag = 2.4f;
#endif
                }

                string prefabPath = $"{BeltPropsPrefabDir}/{spec.prefabName}.prefab";
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
                UnityEngine.Object.DestroyImmediate(temp);
                if (saved != null) prefabs.Add(saved);
            }

            return prefabs.ToArray();
        }

        private static void SetupLobbyGrabbableFloorProps(GameObject mapRoot, int grabbableLayer, PhysicsMaterial physMat)
        {
            int boxCount = 0;
            int barrelCount = 0;

            foreach (Transform tf in mapRoot.GetComponentsInChildren<Transform>(true))
            {
                string n = tf.name;
                if (n.StartsWith("West_Floor_Box") || n.StartsWith("East_Ramp_Box"))
                {
                    float mass = n.Contains("Open") ? 4.5f : 5.2f;
                    ConfigureGrabbablePropObject(tf.gameObject, WeightCategory.Medium, mass, grabbableLayer, physMat);
                    boxCount++;
                }
                else if (n.StartsWith("West_Barrel_"))
                {
                    ConfigureGrabbablePropObject(tf.gameObject, WeightCategory.Heavy, 13.5f, grabbableLayer, physMat);
                    barrelCount++;
                }
            }

            Debug.Log($"[LobbyIntegrator] Configured GrabbableObject props: {boxCount} Medium boxes, {barrelCount} Heavy barrels (FoamPit untouched, 0 grabbable foam cubes).");
        }

        private static void ConfigureGrabbablePropObject(
            GameObject go,
            WeightCategory category,
            float mass,
            int grabbableLayer,
            PhysicsMaterial physMat)
        {
            // Compute TIGHT local mesh bounds (avoids world-AABB yaw inflation on rotated Blender props!)
            Bounds localB = ComputeLocalMeshBounds(go);
            if (localB.size.sqrMagnitude < 0.005f) return;

            go.isStatic = false;
            go.layer = grabbableLayer;

            foreach (Collider existing in go.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(existing);
            }

            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = localB.center;
            Vector3 colSize = Vector3.Max(localB.size * 0.92f, Vector3.one * 0.22f);
            // Open cardboard box flaps stick out wide at the top — trim collider to the main box body so it glides around 90-deg conveyor curves!
            if (go.name.Contains("Box") || go.name.Contains("BeltProp_") || go.name.StartsWith("Conveyor_"))
            {
                colSize.x = Mathf.Min(colSize.x, 0.78f);
                colSize.y = Mathf.Min(colSize.y, 0.78f);
                colSize.z = Mathf.Min(colSize.z, 0.78f);
            }
            bc.size = colSize;
            bc.sharedMaterial = physMat;

            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

            GrabbableObject grabbable = go.GetComponent<GrabbableObject>();
            if (grabbable == null) grabbable = go.AddComponent<GrabbableObject>();
            grabbable.ApplyWeightPreset(category, mass);
        }

        private static void EnsurePlayerGrabControllerOnPlayerPrefabs()
        {
            // STRICT RULE: Never alter Gira's mesh, rig, bones, or materials — ONLY add PlayerGrabController if missing!
            string[] prefabPaths =
            {
                "Assets/Prefabs/Characters/Gira_ActiveRagdoll.prefab",
                "Assets/Prefabs/Characters/NetworkGira_ActiveRagdoll.prefab",
            };

            foreach (string path in prefabPaths)
            {
                if (!File.Exists(Path.GetFullPath(path))) continue;
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                if (contents == null) continue;

                if (contents.GetComponent<PlayerGrabController>() == null)
                {
                    contents.AddComponent<PlayerGrabController>();
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    Debug.Log($"[LobbyIntegrator] Added PlayerGrabController to {path} (mesh/rig/materials untouched).");
                }

                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // -------------------------------------------------------------------
        // 12. Overhead Ambient Claws (`LobbyAmbientClaw`)
        // -------------------------------------------------------------------

        private static void SetupAmbientClaws(GameObject mapRoot)
        {
            (string name, float range, float speed, float phase)[] claws =
            {
                ("Claw_Left", 2.4f, 0.28f, 0.0f),
                ("Claw_Right", 2.4f, 0.31f, Mathf.PI),
            };

            foreach (var cfg in claws)
            {
                Transform clawRoot = FindDescendant(mapRoot.transform, cfg.name);
                if (clawRoot == null) continue;

                Transform head = FindDescendantContaining(clawRoot, "Claw_Head");
                Transform p1 = FindDescendantContaining(clawRoot, "Claw_Prong_1");
                Transform p2 = FindDescendantContaining(clawRoot, "Claw_Prong_2");
                Transform p3 = FindDescendantContaining(clawRoot, "Claw_Prong_3");

                // Patrol along the yellow crane's X axis in clawRoot's parent local space
                Vector3 localAxis = clawRoot.parent != null
                    ? clawRoot.parent.InverseTransformDirection(Vector3.right).normalized
                    : Vector3.right;

                LobbyAmbientClaw comp = clawRoot.gameObject.AddComponent<LobbyAmbientClaw>();
                comp.Configure(head, new[] { p1, p2, p3 }, localAxis, cfg.range, cfg.speed, cfg.phase, 0.30f, 22f);
            }
        }

        // -------------------------------------------------------------------
        // 13. Foam Pit (Intact Single-Mesh Base + Upright Wall/Slide Colliders + Sunken Floor + Drag Trigger + 22 Loose Non-Grabbable Cubes)
        // -------------------------------------------------------------------

        private static void SetupFoamPit(
            GameObject mapRoot,
            Transform colRoot,
            Transform mechRoot,
            Transform foamCubesRoot,
            int envLayer,
            int ignoreRaycastLayer,
            PhysicsMaterial floorPhys,
            PhysicsMaterial foamPhys)
        {
            Transform pitRoot = FindDescendant(mapRoot.transform, "FoamPit_Complete");
            if (pitRoot == null)
            {
                Debug.LogWarning("[LobbyIntegrator] FoamPit_Complete not found!");
                return;
            }

            Transform pitFrame = FindDescendant(pitRoot, "FoamPit_Frame");
            Transform pitCubes = FindDescendant(pitRoot, "FoamPit_Cubes");

            // STRICT RULE: Keep FoamPit_Cubes as an intact single mesh with ZERO colliders and ZERO GrabbableObject!
            if (pitCubes != null)
            {
                foreach (Collider c in pitCubes.GetComponentsInChildren<Collider>(true))
                {
                    UnityEngine.Object.DestroyImmediate(c);
                }
                foreach (GrabbableObject g in pitCubes.GetComponentsInChildren<GrabbableObject>(true))
                {
                    UnityEngine.Object.DestroyImmediate(g);
                }
            }

            Bounds cubesBounds = pitCubes != null ? GetHierarchyBounds(pitCubes.gameObject) : GetHierarchyBounds(pitRoot.gameObject);
            Bounds frameBounds = pitFrame != null ? GetHierarchyBounds(pitFrame.gameObject) : cubesBounds;

            // CRITICAL: Use ONLY horizontal Y yaw (NEVER copy Blender's 270-deg X tilt from pitRoot.rotation!)
            Quaternion uprightYaw = Quaternion.Euler(0f, pitRoot.eulerAngles.y, 0f);
            GameObject pitColGroup = new GameObject("FoamPit_Colliders");
            pitColGroup.transform.SetParent(colRoot, false);
            pitColGroup.transform.SetPositionAndRotation(pitRoot.position, uprightYaw);

            float pitW = 8.0f;
            float pitD = 5.2f;
            float pitH = 0.92f;
            float wallT = 0.62f;

            // 1. Sunken flat floor BoxCollider ~0.40m below the top cube surface so players sink waist-deep!
            float topSurfaceY = cubesBounds.max.y;
            float sunkenTopY = Mathf.Max(0.18f, topSurfaceY - 0.40f);
            CreateLocalSolidBox("FoamPit_SunkenFloorCollider", new Vector3(0f, sunkenTopY * 0.5f, 0f), new Vector3(pitW - wallT * 1.5f, sunkenTopY, pitD - wallT * 1.5f), pitColGroup.transform, envLayer, foamPhys);

            // 2. Determine which local Z side has the beige slide (in Blender +Y -> Unity -Z, confirmed by frameBounds!)
            Vector3 toFrameCenterLocal = pitColGroup.transform.InverseTransformPoint(frameBounds.center);
            float slideSignZ = toFrameCenterLocal.z < 0f ? -1f : 1f;

            // 4 Solid upright gym-mat cushion wall colliders (tall enough to cleanly contain loose cubes & block walk-through!)
            CreateLocalSolidBox("FoamPit_WallBack", new Vector3(0f, pitH * 0.5f, -slideSignZ * (pitD * 0.5f - wallT * 0.5f)), new Vector3(pitW, pitH, wallT), pitColGroup.transform, envLayer, foamPhys);
            CreateLocalSolidBox("FoamPit_WallLeft", new Vector3(-pitW * 0.5f + wallT * 0.5f, pitH * 0.5f, 0f), new Vector3(wallT, pitH, pitD), pitColGroup.transform, envLayer, foamPhys);
            CreateLocalSolidBox("FoamPit_WallRight", new Vector3(pitW * 0.5f - wallT * 0.5f, pitH * 0.5f, 0f), new Vector3(wallT, pitH, pitD), pitColGroup.transform, envLayer, foamPhys);
            CreateLocalSolidBox("FoamPit_WallSlideL", new Vector3(-2.55f, pitH * 0.5f, slideSignZ * (pitD * 0.5f - wallT * 0.5f)), new Vector3(2.90f, pitH, wallT), pitColGroup.transform, envLayer, foamPhys);
            CreateLocalSolidBox("FoamPit_WallSlideR", new Vector3(2.55f, pitH * 0.5f, slideSignZ * (pitD * 0.5f - wallT * 0.5f)), new Vector3(2.90f, pitH, wallT), pitColGroup.transform, envLayer, foamPhys);

            // Smooth sloped colliders on the beige entrance slide (outer climb + top bolster + inner slide into cubes!)
            float crestZ = slideSignZ * (pitD * 0.5f - wallT * 0.5f);
            CreateLocalSolidBox("FoamPit_SlideCrest", new Vector3(0f, pitH - 0.16f, crestZ), new Vector3(2.08f, 0.34f, 0.58f), pitColGroup.transform, envLayer, floorPhys);
            CreateLocalSlopedBox("FoamPit_SlideOuter", new Vector3(0f, pitH * 0.48f, crestZ + slideSignZ * 0.68f), Quaternion.Euler(slideSignZ * 34f, 0f, 0f), new Vector3(2.08f, 0.32f, 1.58f), pitColGroup.transform, envLayer, floorPhys);
            CreateLocalSlopedBox("FoamPit_SlideInner", new Vector3(0f, pitH * 0.48f, crestZ - slideSignZ * 0.68f), Quaternion.Euler(-slideSignZ * 34f, 0f, 0f), new Vector3(2.08f, 0.32f, 1.58f), pitColGroup.transform, envLayer, floorPhys);

            // 3. FoamPit Resistance Trigger Zone (`FoamPitZone` cushions & increases linearDamping) — uprightYaw!
            GameObject dragZone = new GameObject("FoamPit_ResistanceTrigger");
            dragZone.layer = ignoreRaycastLayer;
            dragZone.transform.SetParent(mechRoot, false);
            dragZone.transform.SetPositionAndRotation(pitRoot.position + Vector3.up * 0.65f, uprightYaw);
            BoxCollider dragCol = dragZone.AddComponent<BoxCollider>();
            dragCol.isTrigger = true;
            dragCol.size = new Vector3(pitW - wallT * 1.9f, 1.25f, pitD - wallT * 1.9f);
            dragZone.AddComponent<FoamPitZone>();

            // 4. Spawn 22 loose NON-GRABBABLE physical `FoamCube_Soft` cubes (mass 0.2, drag 1.5, NO GrabbableObject!)
            GameObject cubeFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropsKitDir}/FoamCube_Soft.fbx");
            if (cubeFbx != null)
            {
                string[] pastelMatNames = { "Mat_PastelPink", "Mat_PastelBlue", "Mat_PastelYellow", "Mat_PastelGreen", "Mat_PastelPurple" };
                List<Material> pastelMats = new List<Material>();
                foreach (string mn in pastelMatNames)
                {
                    Material m = AssetDatabase.LoadAssetAtPath<Material>($"{GeneratedMatDir}/{mn}.mat");
                    if (m != null) pastelMats.Add(m);
                }

                System.Random rng = new System.Random(2026);
                for (int i = 0; i < 22; i++)
                {
                    float lx = (float)(rng.NextDouble() * 5.6 - 2.8);
                    float lz = (float)(rng.NextDouble() * 3.0 - 1.5);
                    if (Mathf.Abs(lx) < 1.15f && lz * slideSignZ > 0.6f) lz -= slideSignZ * 1.0f;

                    Vector3 worldPos = pitColGroup.transform.TransformPoint(new Vector3(lx, sunkenTopY + 0.32f + (float)rng.NextDouble() * 0.35f, lz));
                    Quaternion worldRot = Quaternion.Euler(
                        (float)(rng.NextDouble() * 24.0 - 12.0),
                        (float)(rng.NextDouble() * 360.0),
                        (float)(rng.NextDouble() * 24.0 - 12.0));

                    GameObject cube = (GameObject)PrefabUtility.InstantiatePrefab(cubeFbx);
                    cube.name = $"FoamCube_Soft_{i + 1:00}";
                    cube.layer = 0; // Default physics prop layer (NOT Grabbable, NO GrabbableObject!)
                    cube.transform.SetParent(foamCubesRoot, false);
                    cube.transform.SetPositionAndRotation(worldPos, worldRot);
                    cube.transform.localScale = Vector3.one;

                    Renderer cr = cube.GetComponentInChildren<Renderer>(true);
                    if (cr != null && pastelMats.Count > 0) cr.sharedMaterial = pastelMats[i % pastelMats.Count];

                    BoxCollider bc = cube.AddComponent<BoxCollider>();
                    bc.center = new Vector3(0f, 0.225f, 0f);
                    bc.size = new Vector3(0.43f, 0.43f, 0.43f);
                    bc.sharedMaterial = foamPhys;

                    Rigidbody rb = cube.AddComponent<Rigidbody>();
                    rb.mass = 0.20f;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
#if UNITY_6000_0_OR_NEWER
                    rb.linearDamping = 1.5f;
                    rb.angularDamping = 1.4f;
#else
                    rb.drag = 1.5f;
                    rb.angularDrag = 1.4f;
#endif
                }
            }
        }

        // -------------------------------------------------------------------
        // -------------------------------------------------------------------
        // 14. North Plushie Shelf: 5 Playable Characters (Gira, Bento, Dino, Pipoca, Tico)
        //     Baked Static Decorative Meshes (Arms Lowered ~56 deg, Standing Upright, Zero Physics)
        // -------------------------------------------------------------------

        private struct ShelfPlushTemplate
        {
            public string Name;
            public Mesh BakedMesh;
            public Material[] Materials;
            public Bounds LocalBounds;
        }

        private static ShelfPlushTemplate[] BuildPosedShelfCharacterTemplates()
        {
            EnsureFolder(ShelfDecorMeshDir);

            PlushWorld.Core.PlushCharacterCatalog catalog = PlushWorld.Core.PlushCharacterCatalog.LoadDefault();
            if (catalog == null || catalog.Count == 0)
            {
                throw new InvalidOperationException("PlushCharacterCatalog not found in Resources!");
            }

            List<ShelfPlushTemplate> templates = new List<ShelfPlushTemplate>();

            for (int i = 0; i < catalog.Count; i++)
            {
                PlushWorld.Core.PlushCharacterCatalog.CharacterEntry entry = catalog.GetEntry(i);
                if (entry == null || entry.networkPrefab == null) continue;

                // Instantiate a temporary disposable copy (NEVER modifies the original player prefab!)
                GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(entry.networkPrefab);
                temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                temp.transform.localScale = Vector3.one;

                try
                {
                    // Lower both arms ~56 deg down along the body (verified dynamically so arms ALWAYS drop down!)
                    LowerArmBone(temp.transform, "UpperArm.L", "LowerArm.L", 56f, 10f);
                    LowerArmBone(temp.transform, "UpperArm.R", "LowerArm.R", 56f, 10f);

                    SkinnedMeshRenderer smr = temp.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (smr == null) continue;

                    Mesh rawBaked = new Mesh();
                    smr.BakeMesh(rawBaked, true);

                    // Transform baked vertices into temp's clean upright root space (feet at Y=0, facing +Z)
                    Vector3[] verts = rawBaked.vertices;
                    Vector3[] norms = rawBaked.normals;
                    Matrix4x4 smrToRoot = temp.transform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        verts[v] = smrToRoot.MultiplyPoint3x4(verts[v]);
                        if (norms != null && v < norms.Length)
                        {
                            norms[v] = smrToRoot.MultiplyVector(norms[v]).normalized;
                        }
                    }

                    // Shift feet so min.y == 0.0 and center X == 0.0 for deterministic box seating
                    float minY = float.MaxValue, minX = float.MaxValue, maxX = float.MinValue;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        if (verts[v].y < minY) minY = verts[v].y;
                        if (verts[v].x < minX) minX = verts[v].x;
                        if (verts[v].x > maxX) maxX = verts[v].x;
                    }
                    float cx = (minX + maxX) * 0.5f;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        verts[v] = new Vector3(verts[v].x - cx, verts[v].y - minY, verts[v].z);
                    }

                    rawBaked.vertices = verts;
                    if (norms != null && norms.Length == verts.Length) rawBaked.normals = norms;
                    else rawBaked.RecalculateNormals();
                    rawBaked.RecalculateBounds();

                    string cleanChar = SanitizeMatName(entry.displayName);
                    string meshPath = $"{ShelfDecorMeshDir}/ShelfDecor_{cleanChar}.asset";
                    Mesh existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if (existingMesh != null)
                    {
                        AssetDatabase.DeleteAsset(meshPath);
                    }
                    rawBaked.name = $"ShelfDecor_{cleanChar}";
                    AssetDatabase.CreateAsset(rawBaked, meshPath);

                    templates.Add(new ShelfPlushTemplate
                    {
                        Name = cleanChar,
                        BakedMesh = rawBaked,
                        Materials = smr.sharedMaterials,
                        LocalBounds = rawBaked.bounds,
                    });
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(temp);
                }
            }

            AssetDatabase.SaveAssets();
            return templates.ToArray();
        }

        private static void LowerArmBone(Transform root, string upperName, string lowerName, float upperDropDeg, float elbowInwardDeg)
        {
            Transform upper = FindDescendant(root, upperName);
            Transform lower = FindDescendant(root, lowerName);
            if (upper == null || lower == null) return;

            float yBefore = lower.position.y;
            Quaternion origRot = upper.rotation;

            // Rotate around world forward (+Z) and verify dynamically that the elbow moves DOWN (-Y)!
            upper.Rotate(Vector3.forward, upperDropDeg, Space.World);
            if (lower.position.y > yBefore)
            {
                upper.rotation = origRot;
                upper.Rotate(Vector3.forward, -upperDropDeg, Space.World);
            }

            // Slight natural forward tuck (~8 deg) so paws relax gently forward
            float sideSign = upper.position.x >= 0f ? 1f : -1f;
            upper.Rotate(Vector3.up, -sideSign * 8f, Space.World);

            // Subtle relaxed elbow bend inward
            lower.Rotate(Vector3.up, -sideSign * elbowInwardDeg, Space.World);
        }

        private static string PopulateShelfDisplayBoxes(GameObject mapRoot, Transform shelfPlushRoot)
        {
            ShelfPlushTemplate[] templates = BuildPosedShelfCharacterTemplates();
            if (templates == null || templates.Length == 0)
            {
                throw new InvalidOperationException("Failed to build posed shelf character templates.");
            }

            // Collect the 48 Plush_DisplayBox roots (PlushBox_C01_R1 .. PlushBox_C12_R4)
            List<(Transform boxTf, int col, int row)> boxes = new List<(Transform, int, int)>();
            foreach (Transform tf in mapRoot.GetComponentsInChildren<Transform>(true))
            {
                if (!tf.name.StartsWith("PlushBox_") || tf.name.Contains("DisplayBox") || tf.name.Contains("Anchor_")) continue;

                int colIdx = 0;
                int rowIdx = 0;
                string[] parts = tf.name.Split('_');
                foreach (string part in parts)
                {
                    if (part.StartsWith("C") && int.TryParse(part.Substring(1), out int c)) colIdx = c - 1;
                    else if (part.StartsWith("R") && int.TryParse(part.Substring(1), out int r)) rowIdx = r - 1;
                }
                boxes.Add((tf, colIdx, rowIdx));
            }
            boxes.Sort((a, b) => a.row != b.row ? a.row.CompareTo(b.row) : a.col.CompareTo(b.col));

            int count = 0;
            int[] perCharCounts = new int[templates.Length];

            for (int i = 0; i < boxes.Count; i++)
            {
                var (boxTf, colIdx, rowIdx) = boxes[i];
                Transform bodyTf = FindDescendantContaining(boxTf, "DisplayBox_Body");
                Transform glassTf = FindDescendantContaining(boxTf, "DisplayBox_Glass");
                Transform anchorTf = FindDescendantContaining(boxTf, "Anchor_PlushInside");
                Bounds bodyB = GetHierarchyBounds(bodyTf != null ? bodyTf.gameObject : boxTf.gameObject);

                // Evenly alternating 5-character pattern across 12 cols x 4 rows (zero identical horizontal/vertical neighbors!)
                int charIdx = ((colIdx + rowIdx * 2) % templates.Length + templates.Length) % templates.Length;
                ShelfPlushTemplate tpl = templates[charIdx];
                perCharCounts[charIdx]++;

                // Interior box window faces toward Lobby center (+Z from North wall at Z=-13.36)
                Vector3 toArena = new Vector3(0f, 0f, -bodyB.center.z);
                Vector3 frontDir = toArena.sqrMagnitude > 1e-4f ? toArena.normalized : Vector3.forward;
                Quaternion frontRot = Quaternion.LookRotation(frontDir, Vector3.up);
                float subtleYaw = ((colIdx * 7 + rowIdx * 11) % 5 - 2) * 3.5f;

                // Compute exact uniform scale so head/horns/ears, lowered arms, and tail fit comfortably inside box!
                // Box interior opening: ~0.70m wide x 0.94m tall x 0.56m deep (behind DisplayBox_Glass)
                float sx = 0.66f / Mathf.Max(0.1f, tpl.LocalBounds.size.x);
                float sy = 0.90f / Mathf.Max(0.1f, tpl.LocalBounds.size.y);
                float sz = 0.56f / Mathf.Max(0.1f, tpl.LocalBounds.size.z);
                float uniformScale = Mathf.Clamp(Mathf.Min(sx, Mathf.Min(sy, sz)), 0.54f, 0.70f);

                // Create pure 100% static decorative GameObject (ZERO Rigidbodies, Joints, Colliders, Animators, Scripts!)
                GameObject inst = new GameObject($"ShelfPlush_{tpl.Name}_C{colIdx + 1:02d}_R{rowIdx + 1}");
                inst.isStatic = true;
                inst.transform.SetParent(shelfPlushRoot, false);
                inst.transform.localScale = Vector3.one * uniformScale;
                inst.transform.rotation = frontRot * Quaternion.Euler(0f, subtleYaw, 0f);
                inst.transform.position = anchorTf != null ? anchorTf.position : bodyB.center;

                MeshFilter mf = inst.AddComponent<MeshFilter>();
                mf.sharedMesh = tpl.BakedMesh;
                MeshRenderer mr = inst.AddComponent<MeshRenderer>();
                mr.sharedMaterials = tpl.Materials;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;

                // Seat feet flush on interior base floor AND center cleanly behind front glass pane!
                Bounds pb = mr.bounds;
                float floorY = anchorTf != null ? anchorTf.position.y : (bodyB.min.y + 0.068f);
                float targetZ = bodyB.center.z - frontDir.z * 0.03f;

                if (glassTf != null)
                {
                    Bounds gb = GetHierarchyBounds(glassTf.gameObject);
                    float maxAllowedFrontZ = gb.center.z - frontDir.z * 0.045f;
                    float curFrontZ = frontDir.z > 0f ? pb.max.z : pb.min.z;
                    float excess = (curFrontZ - maxAllowedFrontZ) * frontDir.z;
                    if (excess > 0f)
                    {
                        targetZ -= frontDir.z * excess;
                    }
                }

                // Also ensure tail never pokes out the back wall of DisplayBox_Body
                float minBackZ = frontDir.z > 0f ? (bodyB.min.z + 0.065f) : (bodyB.max.z - 0.065f);
                float projectedBackZ = (frontDir.z > 0f ? pb.min.z : pb.max.z) + (targetZ - pb.center.z);
                if (frontDir.z > 0f && projectedBackZ < minBackZ)
                {
                    targetZ += (minBackZ - projectedBackZ);
                }

                Vector3 delta = new Vector3(bodyB.center.x - pb.center.x, floorY - pb.min.y, targetZ - pb.center.z);
                inst.transform.position += delta;
                count++;
            }

            string dist = "";
            for (int k = 0; k < templates.Length; k++)
            {
                dist += $"{templates[k].Name}={perCharCounts[k]} ";
            }
            string msg = $"Populated {count} static posed playable plushies across 48 boxes: {dist.Trim()}";
            Debug.Log($"[LobbyIntegrator] {msg}");
            return msg;
        }

        // -------------------------------------------------------------------
        // 15. South Wall: MapSelector_Station (World-Space Canvas Preview + < / > Buttons)
        // -------------------------------------------------------------------

        private static void SetupMapSelectorStation(
            GameObject mapRoot,
            Transform colRoot,
            Transform uiRoot,
            int envLayer,
            int ignoreRaycastLayer,
            PhysicsMaterial floorPhys,
            TMP_FontAsset fontAsset)
        {
            Transform stationTf = FindDescendant(mapRoot.transform, "MapSelector_Station");
            if (stationTf == null)
            {
                Debug.LogWarning("[LobbyIntegrator] MapSelector_Station not found!");
                return;
            }

            Transform frameTf = FindDescendant(stationTf, "MapSelector_Frame");
            Transform screenTf = FindDescendant(stationTf, "MapSelector_Screen");
            Transform btnLeftTf = FindDescendant(stationTf, "MapSelector_BtnLeft");
            Transform btnRightTf = FindDescendant(stationTf, "MapSelector_BtnRight");

            Vector3 inwardDir = stationTf.position.z < 0f ? Vector3.forward : Vector3.back;
            Quaternion textRot = Quaternion.LookRotation(-inwardDir, Vector3.up);

            if (frameTf != null)
            {
                Bounds fb = GetHierarchyBounds(frameTf.gameObject);
                CreateSolidBoxCollider("MapSelector_FrameCol", fb.center, fb.size, colRoot, envLayer, floorPhys);
            }

            // World-Space Canvas right in front of MapSelector_Screen displaying Preview + Category Badge + Description!
            Texture2D clawTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ClawPreviewTexPath);
            Texture2D backyardTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BackyardPreviewTexPath);
            Texture2D circuitTex = AssetDatabase.LoadAssetAtPath<Texture2D>(CircuitPreviewTexPath);
            RawImage previewRawImg = null;
            Image categoryBadgeBg = null;
            TMP_Text categoryBadgeLabel = null;
            TMP_Text descLabel = null;
            if (screenTf != null)
            {
                Bounds sb = GetHierarchyBounds(screenTf.gameObject);

                GameObject canvasGo = new GameObject("MapSelector_WorldCanvas", typeof(RectTransform), typeof(Canvas));
                canvasGo.transform.SetParent(uiRoot, false);
                canvasGo.transform.position = sb.center + inwardDir * (sb.extents.z + 0.045f);
                canvasGo.transform.rotation = textRot;

                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                RectTransform crt = canvasGo.GetComponent<RectTransform>();
                crt.sizeDelta = new Vector2(640f, 380f);
                float sx = (sb.size.x * 0.94f) / 640f;
                float sy = (sb.size.y * 0.92f) / 380f;
                crt.localScale = new Vector3(sx, sy, 0.01f);

                // Preview Image filling screen cleanly
                GameObject imgGo = new GameObject("MapPreview_Image", typeof(RectTransform), typeof(RawImage));
                imgGo.transform.SetParent(canvasGo.transform, false);
                RectTransform irt = imgGo.GetComponent<RectTransform>();
                irt.anchorMin = Vector2.zero;
                irt.anchorMax = Vector2.one;
                irt.offsetMin = Vector2.zero;
                irt.offsetMax = Vector2.zero;
                previewRawImg = imgGo.GetComponent<RawImage>();
                previewRawImg.texture = clawTex;
                previewRawImg.color = Color.white;

                // Top-Left Vivid Category Badge ("ARENA / COMBATE" vs "CORRIDA")
                GameObject badgeGo = new GameObject("Category_Badge", typeof(RectTransform), typeof(Image));
                badgeGo.transform.SetParent(canvasGo.transform, false);
                RectTransform brt = badgeGo.GetComponent<RectTransform>();
                brt.anchorMin = new Vector2(0f, 1f);
                brt.anchorMax = new Vector2(0f, 1f);
                brt.pivot = new Vector2(0f, 1f);
                brt.anchoredPosition = new Vector2(16f, -14f);
                brt.sizeDelta = new Vector2(268f, 48f);
                categoryBadgeBg = badgeGo.GetComponent<Image>();
                categoryBadgeBg.color = new Color(0.86f, 0.31f, 0.25f, 0.96f);

                GameObject badgeTxtGo = new GameObject("Category_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                badgeTxtGo.transform.SetParent(badgeGo.transform, false);
                RectTransform btrt = badgeTxtGo.GetComponent<RectTransform>();
                btrt.anchorMin = Vector2.zero;
                btrt.anchorMax = Vector2.one;
                btrt.offsetMin = new Vector2(10f, 4f);
                btrt.offsetMax = new Vector2(-10f, -4f);
                TextMeshProUGUI bTmp = badgeTxtGo.GetComponent<TextMeshProUGUI>();
                if (fontAsset != null) bTmp.font = fontAsset;
                bTmp.text = "ARENA / COMBATE";
                bTmp.color = Color.white;
                bTmp.fontStyle = FontStyles.Bold;
                bTmp.alignment = TextAlignmentOptions.Center;
                bTmp.enableAutoSizing = true;
                bTmp.fontSizeMin = 16f;
                bTmp.fontSizeMax = 26f;
                categoryBadgeLabel = bTmp;

                // Bottom Sleek Description Overlay Bar
                GameObject descBgGo = new GameObject("MapDesc_Bar", typeof(RectTransform), typeof(Image));
                descBgGo.transform.SetParent(canvasGo.transform, false);
                RectTransform drt = descBgGo.GetComponent<RectTransform>();
                drt.anchorMin = new Vector2(0f, 0f);
                drt.anchorMax = new Vector2(1f, 0f);
                drt.pivot = new Vector2(0.5f, 0f);
                drt.anchoredPosition = Vector2.zero;
                drt.sizeDelta = new Vector2(0f, 54f);
                descBgGo.GetComponent<Image>().color = new Color(0.08f, 0.11f, 0.16f, 0.80f);

                GameObject descTxtGo = new GameObject("MapDesc_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                descTxtGo.transform.SetParent(descBgGo.transform, false);
                RectTransform dtrt = descTxtGo.GetComponent<RectTransform>();
                dtrt.anchorMin = Vector2.zero;
                dtrt.anchorMax = Vector2.one;
                dtrt.offsetMin = new Vector2(16f, 4f);
                dtrt.offsetMax = new Vector2(-16f, -4f);
                TextMeshProUGUI dTmp = descTxtGo.GetComponent<TextMeshProUGUI>();
                if (fontAsset != null) dTmp.font = fontAsset;
                dTmp.text = OnlineSessionController.AvailableMaps[0].description;
                dTmp.color = new Color(1.0f, 0.97f, 0.90f, 1f);
                dTmp.fontStyle = FontStyles.Bold;
                dTmp.alignment = TextAlignmentOptions.Center;
                dTmp.enableAutoSizing = true;
                dTmp.fontSizeMin = 14f;
                dTmp.fontSizeMax = 21f;
                descLabel = dTmp;
            }

            // Caption TextMeshPro bar cleanly centered on lower cream caption plaque (Y ~ 0.94m)
            Bounds stB = GetHierarchyBounds(frameTf != null ? frameTf.gameObject : stationTf.gameObject);
            Vector3 captionPos = new Vector3(stationTf.position.x, 0.94f, stB.center.z + inwardDir.z * (stB.extents.z + 0.03f));
            TMP_Text mapDisplayLabel = CreateWorldTmp(
                "MapSelector_CaptionText",
                "A MÁQUINA DE GARRA\n● ○  (1/2)",
                captionPos,
                textRot,
                new Vector2(3.10f, 0.38f),
                new Color(0.14f, 0.20f, 0.28f, 1f),
                1.1f, 2.3f,
                uiRoot,
                fontAsset);

            Transform[] caps = new Transform[2];
            LobbyTriggerRelay[] relays = new LobbyTriggerRelay[2];
            (Transform tf, string sym, int idx)[] btnSpecs =
            {
                (btnLeftTf, "<", 0),
                (btnRightTf, ">", 1),
            };

            GameObject netStationGo = new GameObject("LobbyMapSelectorStation");
            netStationGo.transform.SetPositionAndRotation(stationTf.position, Quaternion.Euler(0f, stationTf.eulerAngles.y, 0f));
            netStationGo.AddComponent<NetworkObject>();

            foreach (var bSpec in btnSpecs)
            {
                if (bSpec.tf == null) continue;
                Bounds bb = GetHierarchyBounds(bSpec.tf.gameObject);
                CreateSolidBoxCollider($"{bSpec.tf.name}_Col", bb.center, bb.size, colRoot, envLayer, floorPhys);

                GameObject trigGo = new GameObject($"{bSpec.tf.name}_Trigger");
                trigGo.layer = ignoreRaycastLayer;
                trigGo.transform.SetParent(netStationGo.transform, false);
                trigGo.transform.position = new Vector3(bb.center.x, 1.46f, bb.center.z) + inwardDir * (bb.extents.z + 0.30f);
                BoxCollider tc = trigGo.AddComponent<BoxCollider>();
                tc.isTrigger = true;
                tc.size = new Vector3(1.15f, 1.95f, 1.05f);

                LobbyTriggerRelay relay = trigGo.AddComponent<LobbyTriggerRelay>();
                relay.Configure(bSpec.idx);

                Vector3 faceWorld = new Vector3(bb.center.x, 1.46f, bb.center.z) + inwardDir * (bb.extents.z + 0.03f);
                CreateWorldTmp(
                    $"{bSpec.tf.name}_Icon",
                    bSpec.sym,
                    faceWorld,
                    textRot,
                    new Vector2(0.42f, 0.42f),
                    new Color(0.84f, 0.26f, 0.16f, 1f),
                    2.4f, 4.8f,
                    bSpec.tf,
                    fontAsset);

                caps[bSpec.idx] = bSpec.tf;
                relays[bSpec.idx] = relay;
            }

            Vector3 localPushOffset = btnLeftTf != null && btnLeftTf.parent != null
                ? btnLeftTf.parent.InverseTransformVector(-inwardDir * 0.10f)
                : new Vector3(0f, 0f, -0.10f);

            LobbyMapSelectorStation selector = netStationGo.AddComponent<LobbyMapSelectorStation>();
            selector.ConfigureReferences(
                caps,
                relays,
                mapDisplayLabel,
                null,
                new[] { clawTex, backyardTex, circuitTex },
                localPushOffset,
                previewRawImg,
                categoryBadgeBg,
                categoryBadgeLabel,
                descLabel);
        }

        // -------------------------------------------------------------------
        // 16. South Wall: Vestiario_Station ("VESTIÁRIO" + Lockers + Sign Collider + Anchor_VestiarioTrigger)
        // -------------------------------------------------------------------

        private static void SetupVestiarioStation(
            GameObject mapRoot,
            Transform colRoot,
            Transform uiRoot,
            int envLayer,
            int ignoreRaycastLayer,
            PhysicsMaterial floorPhys,
            TMP_FontAsset fontAsset)
        {
            Transform vestRoot = FindDescendant(mapRoot.transform, "Vestiario_Station");
            if (vestRoot == null)
            {
                Debug.LogWarning("[LobbyIntegrator] Vestiario_Station not found!");
                return;
            }

            Vector3 inwardDir = vestRoot.position.z < 0f ? Vector3.forward : Vector3.back;
            Quaternion textRot = Quaternion.LookRotation(-inwardDir, Vector3.up);

            // Solid BoxColliders on ALL 3 industrial lockers
            for (int i = 1; i <= 3; i++)
            {
                Transform ltf = FindDescendant(vestRoot, $"Vestiario_Locker_{i}");
                if (ltf == null) continue;
                Bounds lb = GetHierarchyBounds(ltf.gameObject);
                CreateSolidBoxCollider($"Vestiario_Locker_{i}_Col", lb.center, lb.size, colRoot, envLayer, floorPhys);
            }

            // Solid BoxCollider + Overhead "VESTIÁRIO" World-Space TMP perfectly centered inside the blue inner plaque!
            Transform signTf = FindDescendant(vestRoot, "Vestiario_Sign_Frame");
            if (signTf != null)
            {
                Bounds sb = GetHierarchyBounds(signTf.gameObject);
                CreateSolidBoxCollider("Vestiario_Sign_Col", sb.center, sb.size, colRoot, envLayer, floorPhys);

                // Measure the exact inner blue panel (Mat_IndustrialBlue submesh) so metal brackets below never skew Y!
                Bounds bluePanelB = GetSubmeshWorldBoundsByMaterialName(signTf.gameObject, "IndustrialBlue", sb);
                Vector3 facePos = new Vector3(
                    bluePanelB.center.x,
                    bluePanelB.center.y,
                    bluePanelB.center.z + inwardDir.z * (bluePanelB.extents.z + 0.018f));

                TMP_Text vestTmp = CreateWorldTmp(
                    "Vestiario_Sign_Text",
                    "VESTIÁRIO",
                    facePos,
                    textRot,
                    new Vector2(bluePanelB.size.x * 0.86f, bluePanelB.size.y * 0.74f),
                    new Color(1f, 0.92f, 0.36f, 1f),
                    1.4f, 3.2f,
                    uiRoot,
                    fontAsset);
                vestTmp.horizontalAlignment = HorizontalAlignmentOptions.Center;
                vestTmp.verticalAlignment = VerticalAlignmentOptions.Middle;
                vestTmp.margin = Vector4.zero;
                vestTmp.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }

            // Floor Zone Hint "ENTRAR PARA TROCAR SKIN" on Vestiario_FloorZone
            Transform zoneTf = FindDescendant(vestRoot, "Vestiario_FloorZone");
            Bounds zb = zoneTf != null ? GetHierarchyBounds(zoneTf.gameObject) : new Bounds(vestRoot.position + inwardDir * 1.35f, new Vector3(3.0f, 0.05f, 1.75f));

            CreateWorldTmp(
                "Vestiario_FloorHint_Text",
                "ENTRAR PARA TROCAR SKIN",
                new Vector3(zb.center.x, zb.max.y + 0.02f, zb.center.z),
                Quaternion.Euler(90f, inwardDir.z > 0f ? 180f : 0f, 0f),
                new Vector2(2.65f, 0.72f),
                Color.white,
                1.4f, 2.8f,
                uiRoot,
                fontAsset);

            // 2.2m tall Trigger at Anchor_VestiarioTrigger -> opens Peluches/Skins Menu!
            Transform anchor = FindDescendant(vestRoot, "Anchor_VestiarioTrigger");
            Vector3 triggerPos = anchor != null ? anchor.position : zb.center;

            GameObject trigGo = new GameObject("Vestiario_TriggerZone");
            trigGo.layer = ignoreRaycastLayer;
            trigGo.transform.SetParent(uiRoot, false);
            trigGo.transform.position = new Vector3(triggerPos.x, 1.15f, triggerPos.z);

            BoxCollider tc = trigGo.AddComponent<BoxCollider>();
            tc.isTrigger = true;
            tc.size = new Vector3(2.90f, 2.30f, 1.75f);

            LobbyWardrobeZone zone = trigGo.AddComponent<LobbyWardrobeZone>();
            zone.ConfigureAssets(
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/UI_Panel_CardboardFrame.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/UI_Panel_CreamStitched.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/UI_Button_StitchedWhite.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Textures/UI/Characters/Icon_Gira.png"),
                fontAsset);
        }

        private static void SetupLobbyPauseMenu(Transform uiRoot, TMP_FontAsset fontAsset)
        {
            GameObject pauseGo = new GameObject("LobbyPauseMenu");
            pauseGo.transform.SetParent(uiRoot, false);
            LobbyPauseMenu pauseMenu = pauseGo.AddComponent<LobbyPauseMenu>();
            pauseMenu.ConfigureAssets(
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Textures/UI/MenuTheme/CardboardPanel_9Slice.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Textures/UI/MenuTheme/HangingTag_9Slice.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Textures/UI/MenuTheme/CartoonButton_9Slice.png"),
                fontAsset);
        }

        private static void SetupLobbyPhoneQrBoard(GameObject mapRoot, Transform uiRoot, TMP_FontAsset fontAsset)
        {
            // Diegetic wall panel on the South wall right beside Vestiário (zero HUD clutter!)
            Transform vestRoot = FindDescendant(mapRoot.transform, "Vestiario_Station");
            Vector3 boardPos = vestRoot != null
                ? new Vector3(vestRoot.position.x - 4.4f, 2.35f, vestRoot.position.z - Mathf.Sign(vestRoot.position.z) * 0.28f)
                : new Vector3(6.2f, 2.35f, 13.45f);
            Vector3 inwardDir = boardPos.z > 0f ? Vector3.back : Vector3.forward;
            Quaternion boardRot = Quaternion.LookRotation(-inwardDir, Vector3.up);

            GameObject boardGo = new GameObject("LobbyPhoneQrPanel", typeof(RectTransform), typeof(Canvas));
            boardGo.transform.SetParent(uiRoot, false);
            boardGo.transform.SetPositionAndRotation(boardPos, boardRot);

            Canvas canvas = boardGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;

            RectTransform rt = boardGo.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(420f, 520f);
            rt.localScale = Vector3.one * 0.0046f;

            // Warm stitched cardboard frame background
            GameObject bgGo = new GameObject("Panel_Bg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(boardGo.transform, false);
            RectTransform bgrt = bgGo.GetComponent<RectTransform>();
            bgrt.anchorMin = Vector2.zero;
            bgrt.anchorMax = Vector2.one;
            bgrt.offsetMin = Vector2.zero;
            bgrt.offsetMax = Vector2.zero;
            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(0.96f, 0.91f, 0.82f, 1f);

            // Dark wooden border
            Outline ol = bgGo.AddComponent<Outline>();
            ol.effectColor = new Color(0.24f, 0.16f, 0.10f, 1f);
            ol.effectDistance = new Vector2(8f, -8f);

            // Header bar
            GameObject hdrGo = new GameObject("Header", typeof(RectTransform), typeof(Image));
            hdrGo.transform.SetParent(bgGo.transform, false);
            RectTransform hrt = hdrGo.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.sizeDelta = new Vector2(0f, 68f);
            hdrGo.GetComponent<Image>().color = new Color(0.18f, 0.48f, 0.76f, 1f);

            CreateBoardTmp("Header_Text", "JOGAR NO TELEMÓVEL", hdrGo.transform, Vector2.zero, new Vector2(390f, 54f), Color.white, 26f, fontAsset);

            // QR Code RawImage centered
            GameObject qrGo = new GameObject("QR_RawImage", typeof(RectTransform), typeof(RawImage));
            qrGo.transform.SetParent(bgGo.transform, false);
            RectTransform qrt = qrGo.GetComponent<RectTransform>();
            qrt.anchorMin = new Vector2(0.5f, 0.5f);
            qrt.anchorMax = new Vector2(0.5f, 0.5f);
            qrt.anchoredPosition = new Vector2(0f, 22f);
            qrt.sizeDelta = new Vector2(260f, 260f);
            RawImage qrRaw = qrGo.GetComponent<RawImage>();
            qrRaw.color = Color.white;

            // Domain URL (`plushworld.local`), Direct IP & Phone Count
            TMP_Text domainTmp = CreateBoardTmp("Domain_Text", "plushworld.local", bgGo.transform, new Vector2(0f, -142f), new Vector2(390f, 44f), new Color(0.16f, 0.10f, 0.06f, 1f), 32f, fontAsset);
            TMP_Text ipTmp = CreateBoardTmp("Ip_Text", "http://192.168.x.x", bgGo.transform, new Vector2(0f, -182f), new Vector2(390f, 30f), new Color(0.35f, 0.25f, 0.18f, 1f), 20f, fontAsset);
            TMP_Text countTmp = CreateBoardTmp("Count_Text", "TELEMÓVEIS: 0", bgGo.transform, new Vector2(0f, -218f), new Vector2(390f, 34f), new Color(0.18f, 0.52f, 0.24f, 1f), 22f, fontAsset);

            // Wire the 5 playable character prefabs cleanly for local phone guest spawning
            GameObject[] charPrefabs =
            {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/NetworkGira_ActiveRagdoll.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Bento_Bear.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Dino_Rex.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Pipoca_Bunny.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Characters/Tico_Elephant.prefab"),
            };

            LobbyPhoneQrPanel qrPanel = boardGo.AddComponent<LobbyPhoneQrPanel>();
            qrPanel.Configure(qrRaw, domainTmp, ipTmp, countTmp, charPrefabs);
        }

        private static TMP_Text CreateBoardTmp(
            string name,
            string text,
            Transform parent,
            Vector2 anchoredPos,
            Vector2 size,
            Color color,
            float fontSize,
            TMP_FontAsset fontAsset)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (fontAsset != null) tmp.font = fontAsset;
            tmp.text = text;
            tmp.color = color;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        // -------------------------------------------------------------------
        // 16b. Plush_MiniBike Prefab Builder + Single Parked Lobby Instance
        // -------------------------------------------------------------------

        internal static GameObject BuildOrUpdateMiniBikePrefab(TMP_FontAsset fontAsset, int ignoreRaycastLayer)
        {
            if (!File.Exists(MiniBikeFbxPath))
            {
                Debug.LogWarning($"[LobbyIntegrator] MiniBike FBX not found at {MiniBikeFbxPath}; skipping vehicle setup.");
                return null;
            }

            EnsureFolder("Assets/Prefabs/Vehicles");
            EnsureFolder(MiniBikeMatDir);
            EnsureFolder("Assets/Physics");

            ConfigureModelImporter(MiniBikeFbxPath);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MiniBikeFbxPath);
            if (fbxAsset == null)
            {
                Debug.LogError($"[LobbyIntegrator] Failed to load FBX asset at {MiniBikeFbxPath}.");
                return null;
            }

            // 1. Arcade Zero-Friction PhysicsMaterial so rounded capsules/wheels NEVER catch on mesh edges or ramp transitions!
            PhysicsMaterial bikePhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(MiniBikePhysMatPath);
            if (bikePhys == null)
            {
                bikePhys = new PhysicsMaterial("MiniBike_PhysMat");
                AssetDatabase.CreateAsset(bikePhys, MiniBikePhysMatPath);
            }
            bikePhys.dynamicFriction = 0.0f;
            bikePhys.staticFriction = 0.0f;
            bikePhys.bounciness = 0.02f;
            bikePhys.frictionCombine = PhysicsMaterialCombine.Minimum;
            bikePhys.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(bikePhys);

            // 2. Soft circular URP Particle material for exhaust smoke & boost flame
            Material exhaustParticleMat = EnsureExhaustParticleMaterial();

            // 3. Assemble clean Y-up / Z-forward Unity root wrapping the FBX model upright (-90° X)
            GameObject tempRoot = new GameObject("Plush_MiniBike");
            try
            {
                tempRoot.layer = 0; // Default layer collides cleanly with Environment, Grabbable, and Players
                tempRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                tempRoot.transform.localScale = Vector3.one;

                GameObject visualModel = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                PrefabUtility.UnpackPrefabInstance(visualModel, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                visualModel.name = "Bike_VisualModel";
                visualModel.transform.SetParent(tempRoot.transform, false);
                visualModel.transform.localPosition = Vector3.zero;
                visualModel.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                visualModel.transform.localScale = Vector3.one;

                // Strip any stray colliders from imported meshes
                foreach (Collider col in tempRoot.GetComponentsInChildren<Collider>(true))
                {
                    UnityEngine.Object.DestroyImmediate(col);
                }

                // Upgrade all bike materials to crisp URP Lit (transparent windshield, emissive lights, customizable Mat_Bike_Paint)
                UpgradeMiniBikeMaterialsToUrp(tempRoot);

                // Arcade-stable Rigidbody on root
                Rigidbody rb = tempRoot.AddComponent<Rigidbody>();
                rb.mass = 35f;
#if UNITY_6000_0_OR_NEWER
                rb.linearDamping = 0.85f;
                rb.angularDamping = 4.0f;
#else
                rb.drag = 0.85f;
                rb.angularDrag = 4.0f;
#endif
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.centerOfMass = new Vector3(0f, 0.25f, 0f);

                // Rounded zero-friction underside colliders (Horizontal CapsuleCollider + upper Capsule + Wheel Spheres)
                // -> ZERO sharp lower box corners so the mini-bike glides smoothly over track seams and curved ramps!
                GameObject colContainer = new GameObject("Bike_Colliders");
                colContainer.layer = 0;
                colContainer.transform.SetParent(tempRoot.transform, false);

                CapsuleCollider bellyCapsule = colContainer.AddComponent<CapsuleCollider>();
                bellyCapsule.direction = 2; // Z-axis (horizontal along bike length)
                bellyCapsule.center = new Vector3(0f, 0.34f, 0.0f);
                bellyCapsule.radius = 0.28f;
                bellyCapsule.height = 1.62f;
                bellyCapsule.sharedMaterial = bikePhys;

                GameObject upperColGo = new GameObject("BodyUpper_Capsule");
                upperColGo.layer = 0;
                upperColGo.transform.SetParent(colContainer.transform, false);
                CapsuleCollider upperCapsule = upperColGo.AddComponent<CapsuleCollider>();
                upperCapsule.direction = 2;
                upperCapsule.center = new Vector3(0f, 0.68f, -0.04f);
                upperCapsule.radius = 0.26f;
                upperCapsule.height = 1.24f;
                upperCapsule.sharedMaterial = bikePhys;

                Transform wheelFrontTf = FindDescendant(tempRoot.transform, "Wheel_Front");
                Transform wheelRearTf = FindDescendant(tempRoot.transform, "Wheel_Rear");

                Vector3 wfLocal = wheelFrontTf != null
                    ? tempRoot.transform.InverseTransformPoint(wheelFrontTf.position)
                    : new Vector3(0f, 0.28f, 0.58f);
                Vector3 wrLocal = wheelRearTf != null
                    ? tempRoot.transform.InverseTransformPoint(wheelRearTf.position)
                    : new Vector3(0f, 0.28f, -0.58f);

                GameObject wfColGo = new GameObject("WheelFront_Collider");
                wfColGo.layer = 0;
                wfColGo.transform.SetParent(colContainer.transform, false);
                wfColGo.transform.localPosition = wfLocal;
                SphereCollider wfSphere = wfColGo.AddComponent<SphereCollider>();
                wfSphere.radius = 0.28f;
                wfSphere.sharedMaterial = bikePhys;

                GameObject wrColGo = new GameObject("WheelRear_Collider");
                wrColGo.layer = 0;
                wrColGo.transform.SetParent(colContainer.transform, false);
                wrColGo.transform.localPosition = wrLocal;
                SphereCollider wrSphere = wrColGo.AddComponent<SphereCollider>();
                wrSphere.radius = 0.28f;
                wrSphere.sharedMaterial = bikePhys;

                // Interaction Trigger Sphere (1.85m radius, IgnoreRaycast layer so cameras & ground casts ignore it)
                GameObject triggerGo = new GameObject("InteractionTrigger");
                triggerGo.layer = ignoreRaycastLayer;
                triggerGo.transform.SetParent(tempRoot.transform, false);
                SphereCollider trigSphere = triggerGo.AddComponent<SphereCollider>();
                trigSphere.isTrigger = true;
                trigSphere.radius = 1.85f;
                trigSphere.center = new Vector3(0f, 0.55f, 0f);

                // Discreet World-Space Billboard Prompt ("[E] / [F] Montar na Mota")
                (GameObject promptRoot, TMP_Text promptLabel) = CreateBikePromptWorldCanvas(tempRoot.transform, fontAsset);

                // Exhaust Smoke + Boost Flame ParticleSystems under Anchor_Exhaust_VFX
                Transform exhaustAnchor = FindDescendant(tempRoot.transform, "Anchor_Exhaust_VFX");
                if (exhaustAnchor != null)
                {
                    Quaternion backwardTailRot = Quaternion.LookRotation(new Vector3(0f, 0.24f, -0.97f), Vector3.up);
                    CreateExhaustSmokeParticles(exhaustAnchor, backwardTailRot, exhaustParticleMat);
                    CreateExhaustBoostParticles(exhaustAnchor, backwardTailRot, exhaustParticleMat);
                }

                // Mario-Kart Rear-Wheel Drift Sparks ParticleSystem (base of Wheel_Rear, color shifts Grey -> Blue -> Orange -> Purple!)
                Vector3 rearSparkLocalPos = new Vector3(wrLocal.x, Mathf.Max(0.06f, wrLocal.y - 0.20f), wrLocal.z - 0.08f);
                CreateDriftSparksParticles(tempRoot.transform, rearSparkLocalPos, exhaustParticleMat);

                // Attach MiniBikeController & BikeRiderHandler and wire all references
                MiniBikeController bikeCtrl = tempRoot.AddComponent<MiniBikeController>();
                bikeCtrl.AutoResolveHierarchy();

                BikeRiderHandler riderHandler = tempRoot.AddComponent<BikeRiderHandler>();
                riderHandler.AutoResolveAnchors();
                riderHandler.AssignPromptUi(promptRoot, promptLabel);

                // Save clean Prefab asset
                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, MiniBikePrefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[LobbyIntegrator] Saved Plush_MiniBike prefab -> {MiniBikePrefabPath}");
                return savedPrefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempRoot);
            }
        }

        internal static GameObject BuildOrUpdateKartPrefab(TMP_FontAsset fontAsset, int ignoreRaycastLayer)
        {
            if (!File.Exists(KartFbxPath))
            {
                Debug.LogWarning($"[LobbyIntegrator] Kart FBX not found at {KartFbxPath}; skipping Plush_Kart setup.");
                return null;
            }

            EnsureFolder("Assets/Prefabs/Vehicles");
            EnsureFolder(MiniBikeMatDir);
            EnsureFolder("Assets/Physics");

            ConfigureModelImporter(KartFbxPath);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(KartFbxPath);
            if (fbxAsset == null)
            {
                Debug.LogError($"[LobbyIntegrator] Failed to load FBX asset at {KartFbxPath}.");
                return null;
            }

            PhysicsMaterial bikePhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(MiniBikePhysMatPath);
            if (bikePhys == null)
            {
                bikePhys = new PhysicsMaterial("MiniBike_PhysMat");
                AssetDatabase.CreateAsset(bikePhys, MiniBikePhysMatPath);
                bikePhys.dynamicFriction = 0.0f;
                bikePhys.staticFriction = 0.0f;
                bikePhys.bounciness = 0.02f;
                bikePhys.frictionCombine = PhysicsMaterialCombine.Minimum;
                bikePhys.bounceCombine = PhysicsMaterialCombine.Minimum;
                EditorUtility.SetDirty(bikePhys);
            }

            Material exhaustParticleMat = EnsureExhaustParticleMaterial();

            GameObject tempRoot = new GameObject("Plush_Kart");
            try
            {
                tempRoot.layer = 0;
                tempRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                tempRoot.transform.localScale = Vector3.one;

                GameObject visualModel = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                PrefabUtility.UnpackPrefabInstance(visualModel, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                visualModel.name = "Kart_VisualModel";
                visualModel.transform.SetParent(tempRoot.transform, false);
                visualModel.transform.localPosition = Vector3.zero;
                visualModel.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                visualModel.transform.localScale = Vector3.one;

                foreach (Collider col in tempRoot.GetComponentsInChildren<Collider>(true))
                {
                    UnityEngine.Object.DestroyImmediate(col);
                }

                UpgradeMiniBikeMaterialsToUrp(tempRoot);

                Rigidbody rb = tempRoot.AddComponent<Rigidbody>();
                rb.mass = 40f;
#if UNITY_6000_0_OR_NEWER
                rb.linearDamping = 0.85f;
                rb.angularDamping = 4.5f;
#else
                rb.drag = 0.85f;
                rb.angularDrag = 4.5f;
#endif
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.centerOfMass = new Vector3(0f, 0.20f, 0f);

                // Smooth zero-friction 4-wheel sphere colliders + rounded chassis capsules (zero sharp edges!)
                GameObject colContainer = new GameObject("Kart_Colliders");
                colContainer.layer = 0;
                colContainer.transform.SetParent(tempRoot.transform, false);

                BoxCollider chassisBox = colContainer.AddComponent<BoxCollider>();
                chassisBox.center = new Vector3(0f, 0.42f, 0.02f);
                chassisBox.size = new Vector3(0.96f, 0.36f, 1.56f);
                chassisBox.sharedMaterial = bikePhys;

                string[] wheelNames = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
                Vector3[] wheelFallbacks =
                {
                    new Vector3(-0.48f, 0.23f,  0.54f),
                    new Vector3( 0.48f, 0.23f,  0.54f),
                    new Vector3(-0.52f, 0.27f, -0.56f),
                    new Vector3( 0.52f, 0.27f, -0.56f),
                };
                float[] wheelRadii = { 0.23f, 0.23f, 0.27f, 0.27f };
                Vector3 rlLocal = wheelFallbacks[2];
                Vector3 rrLocal = wheelFallbacks[3];

                for (int i = 0; i < 4; i++)
                {
                    Transform wTf = FindDescendant(tempRoot.transform, wheelNames[i]);
                    Vector3 wLocal = wTf != null
                        ? tempRoot.transform.InverseTransformPoint(wTf.position)
                        : wheelFallbacks[i];
                    if (i == 2) rlLocal = wLocal;
                    if (i == 3) rrLocal = wLocal;

                    GameObject wColGo = new GameObject($"{wheelNames[i]}_Collider");
                    wColGo.layer = 0;
                    wColGo.transform.SetParent(colContainer.transform, false);
                    wColGo.transform.localPosition = wLocal;
                    SphereCollider sc = wColGo.AddComponent<SphereCollider>();
                    sc.radius = wheelRadii[i];
                    sc.sharedMaterial = bikePhys;
                }

                // Interaction Trigger Sphere
                GameObject triggerGo = new GameObject("InteractionTrigger");
                triggerGo.layer = ignoreRaycastLayer;
                triggerGo.transform.SetParent(tempRoot.transform, false);
                SphereCollider trigSphere = triggerGo.AddComponent<SphereCollider>();
                trigSphere.isTrigger = true;
                trigSphere.radius = 2.0f;
                trigSphere.center = new Vector3(0f, 0.55f, 0f);

                // Dual Exhaust Smoke + Boost Flame VFX under Anchor_Exhaust_VFX_L and Anchor_Exhaust_VFX_R
                Quaternion backwardTailRot = Quaternion.LookRotation(new Vector3(0f, 0.22f, -0.97f), Vector3.up);
                Transform exL = FindDescendant(tempRoot.transform, "Anchor_Exhaust_VFX_L");
                if (exL != null)
                {
                    CreateExhaustSmokeParticles(exL, backwardTailRot, exhaustParticleMat);
                    CreateExhaustBoostParticles(exL, backwardTailRot, exhaustParticleMat);
                }
                Transform exR = FindDescendant(tempRoot.transform, "Anchor_Exhaust_VFX_R");
                if (exR != null)
                {
                    CreateExhaustSmokeParticles(exR, backwardTailRot, exhaustParticleMat);
                    CreateExhaustBoostParticles(exR, backwardTailRot, exhaustParticleMat);
                }

                // Dual Rear-Wheel Drift Sparks VFX behind Wheel_RL & Wheel_RR
                Vector3 sparkLPos = new Vector3(rlLocal.x, Mathf.Max(0.06f, rlLocal.y - 0.19f), rlLocal.z - 0.08f);
                Vector3 sparkRPos = new Vector3(rrLocal.x, Mathf.Max(0.06f, rrLocal.y - 0.19f), rrLocal.z - 0.08f);
                CreateDriftSparksParticles(tempRoot.transform, sparkLPos, exhaustParticleMat, "Drift_SparksVFX_L");
                CreateDriftSparksParticles(tempRoot.transform, sparkRPos, exhaustParticleMat, "Drift_SparksVFX_R");

                // Attach generalized MiniBikeController configured for Kart mode
                MiniBikeController kartCtrl = tempRoot.AddComponent<MiniBikeController>();
                kartCtrl.SetVehicleKind(VehicleKind.Kart);
                kartCtrl.AutoResolveHierarchy();

                SerializedObject so = new SerializedObject(kartCtrl);
                so.FindProperty("vehicleKind").enumValueIndex = (int)VehicleKind.Kart;
                so.FindProperty("centerOfMassOffset").vector3Value = new Vector3(0f, 0.20f, 0f);
                so.FindProperty("lateralGrip").floatValue = 18.0f;
                so.FindProperty("driftLateralGrip").floatValue = 6.2f;
                so.FindProperty("maxBankAngleDeg").floatValue = 5.5f;
                so.FindProperty("driftBankAngleDeg").floatValue = 10.5f;
                so.FindProperty("acceleration").floatValue = 25.5f;
                so.FindProperty("maxForwardSpeed").floatValue = 17.5f;
                so.ApplyModifiedPropertiesWithoutUndo();

                BikeRiderHandler riderHandler = tempRoot.AddComponent<BikeRiderHandler>();
                riderHandler.AutoResolveAnchors();

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, KartPrefabPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[LobbyIntegrator] Saved Plush_Kart prefab -> {KartPrefabPath}");
                return savedPrefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempRoot);
            }
        }

        private static void SetupLobbyMiniBike(
            Scene scene,
            GameObject mapRoot,
            Bounds floorBounds,
            Bounds arenaBounds,
            Bounds shelfBounds,
            TMP_FontAsset fontAsset,
            int ignoreRaycastLayer)
        {
            // Keep Plush_MiniBike & Plush_Kart prefabs built & up-to-date for Map_PlushCircuit!
            BuildOrUpdateMiniBikePrefab(fontAsset, ignoreRaycastLayer);
            BuildOrUpdateKartPrefab(fontAsset, ignoreRaycastLayer);

            // Remove any vehicle instances from the Lobby scene (vehicles belong exclusively to Map_PlushCircuit)
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MiniBikeController existing in root.GetComponentsInChildren<MiniBikeController>(true))
                {
                    if (existing != null)
                    {
                        UnityEngine.Object.DestroyImmediate(existing.gameObject);
                    }
                }
            }
            _ = mapRoot; _ = floorBounds; _ = arenaBounds; _ = shelfBounds;
            Debug.Log("[LobbyIntegrator] Vehicles kept out of Lobby (MiniBike & Kart prefabs preserved for Map_PlushCircuit).");
        }

        private static void UpgradeMiniBikeMaterialsToUrp(GameObject bikeRoot)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            Dictionary<string, Material> cache = new Dictionary<string, Material>();
            foreach (Renderer r in bikeRoot.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;

                Material[] updated = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    Material src = shared[i];
                    if (src == null) continue;

                    string cleanName = SanitizeMatName(src.name);
                    if (!cache.TryGetValue(cleanName, out Material urpMat))
                    {
                        urpMat = GetOrCreateMiniBikeUrpMaterial(src, cleanName, urpLit);
                        cache[cleanName] = urpMat;
                    }
                    updated[i] = urpMat;
                }
                r.sharedMaterials = updated;
            }
        }

        private static Material GetOrCreateMiniBikeUrpMaterial(Material src, string cleanName, Shader urpLit)
        {
            string matPath = $"{MiniBikeMatDir}/{cleanName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != urpLit)
            {
                mat.shader = urpLit;
            }

            Color baseCol = src.HasProperty("_BaseColor")
                ? src.GetColor("_BaseColor")
                : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
            float metallic = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f;
            float smoothness = src.HasProperty("_Smoothness") ? src.GetFloat("_Smoothness") : 0.45f;

            // Exact PlushWorld cartoon URP material presets for Plush_MiniBike
            bool isVisor = cleanName.Contains("Windshield");
            bool isHeadlight = cleanName.Contains("HeadlightGlow");
            bool isBlinker = cleanName.Contains("BlinkerAmber");
            bool isTaillight = cleanName.Contains("TaillightGlow");
            bool isDial = cleanName.Contains("SpeedoDial");

            if (cleanName.Contains("Mat_Bike_Paint"))
            {
                baseCol = new Color(0.95f, 0.71f, 0.22f, 1f);
                metallic = 0.08f;
                smoothness = 0.68f;
            }
            else if (cleanName.Contains("Mat_Kart_Paint"))
            {
                baseCol = new Color(0.22f, 0.54f, 0.88f, 1f);
                metallic = 0.08f;
                smoothness = 0.68f;
            }
            else if (cleanName.Contains("Bumper"))
            {
                baseCol = new Color(0.18f, 0.20f, 0.24f, 1f);
                metallic = 0f;
                smoothness = 0.26f;
            }
            else if (cleanName.Contains("Chrome"))
            {
                baseCol = new Color(0.84f, 0.87f, 0.90f, 1f);
                metallic = 0.85f;
                smoothness = 0.78f;
            }
            else if (cleanName.Contains("MetalDark"))
            {
                baseCol = new Color(0.23f, 0.26f, 0.30f, 1f);
                metallic = 0.65f;
                smoothness = 0.55f;
            }
            else if (cleanName.Contains("Rubber"))
            {
                baseCol = new Color(0.14f, 0.15f, 0.18f, 1f);
                metallic = 0f;
                smoothness = 0.20f;
            }
            else if (cleanName.Contains("Seat"))
            {
                baseCol = new Color(0.49f, 0.29f, 0.16f, 1f);
                metallic = 0f;
                smoothness = 0.22f;
            }
            else if (cleanName.Contains("RimAccent"))
            {
                baseCol = new Color(0.88f, 0.33f, 0.26f, 1f);
                metallic = 0.20f;
                smoothness = 0.62f;
            }
            else if (cleanName.Contains("SpringCoral"))
            {
                baseCol = new Color(0.91f, 0.41f, 0.29f, 1f);
                metallic = 0.18f;
                smoothness = 0.60f;
            }
            else if (cleanName.Contains("AccentCream"))
            {
                baseCol = new Color(0.98f, 0.95f, 0.88f, 1f);
                metallic = 0f;
                smoothness = 0.55f;
            }

            if (isVisor)
            {
                baseCol = new Color(0.62f, 0.85f, 0.97f, 0.38f);
                metallic = 0.05f;
                smoothness = 0.88f;
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
            }
            else
            {
                baseCol.a = 1f;
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_ZWrite", 1f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 2000;
            }

            mat.SetColor("_BaseColor", baseCol);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", Mathf.Clamp(smoothness, 0.15f, 0.92f));

            if (isHeadlight)
            {
                mat.SetColor("_BaseColor", new Color(1.0f, 0.96f, 0.78f, 1f));
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.91f, 0.64f, 1f) * 2.6f);
            }
            else if (isBlinker)
            {
                mat.SetColor("_BaseColor", new Color(1.0f, 0.69f, 0.18f, 1f));
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.62f, 0.12f, 1f) * 2.0f);
            }
            else if (isTaillight)
            {
                mat.SetColor("_BaseColor", new Color(1.0f, 0.20f, 0.20f, 1f));
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.15f, 0.15f, 1f) * 2.8f);
            }
            else if (isDial)
            {
                mat.SetColor("_BaseColor", new Color(0.96f, 0.94f, 0.89f, 1f));
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1.0f, 0.97f, 0.88f, 1f) * 0.45f);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureExhaustParticleMaterial()
        {
            string texPath = $"{MiniBikeMatDir}/Tex_Bike_SoftCircle.png";
            Texture2D circleTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (circleTex == null)
            {
                const int sz = 64;
                Texture2D t = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
                float half = (sz - 1) * 0.5f;
                for (int y = 0; y < sz; y++)
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.35f, 1.0f, d));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
                t.Apply();
                File.WriteAllBytes(Path.GetFullPath(texPath), t.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
                if (ti != null)
                {
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.SaveAndReimport();
                }
                circleTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            }

            string matPath = $"{MiniBikeMatDir}/Mat_Bike_ExhaustParticle.mat";
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(particleShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (particleShader != null)
            {
                mat.shader = particleShader;
            }

            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (circleTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", circleTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", circleTex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CreateExhaustSmokeParticles(Transform exhaustAnchor, Quaternion worldEmissionRot, Material particleMat)
        {
            GameObject go = new GameObject("Exhaust_SmokeVFX");
            go.transform.SetParent(exhaustAnchor, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.rotation = worldEmissionRot;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.80f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.92f, 0.93f, 0.95f, 0.72f),
                new Color(0.75f, 0.78f, 0.82f, 0.55f));
            main.gravityModifier = -0.18f;
            main.maxParticles = 90;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 16f;
            shape.radius = 0.045f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.55f, 1.35f),
                new Keyframe(1f, 1.95f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var colOverLifetime = ps.colorOverLifetime;
            colOverLifetime.enabled = true;
            Gradient fadeGrad = new Gradient();
            fadeGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.85f, 0.87f, 0.90f), 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.45f, 0.55f), new GradientAlphaKey(0f, 1f) });
            colOverLifetime.color = new ParticleSystem.MinMaxGradient(fadeGrad);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = particleMat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void CreateExhaustBoostParticles(Transform exhaustAnchor, Quaternion worldEmissionRot, Material particleMat)
        {
            GameObject go = new GameObject("Exhaust_BoostVFX");
            go.transform.SetParent(exhaustAnchor, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.rotation = worldEmissionRot;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.8f, 6.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.86f, 0.25f, 1f),
                new Color(1.0f, 0.40f, 0.08f, 1f));
            main.maxParticles = 120;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.04f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve boostSize = new AnimationCurve(
                new Keyframe(0f, 1.15f),
                new Keyframe(0.5f, 0.80f),
                new Keyframe(1f, 0.05f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, boostSize);

            var colOverLifetime = ps.colorOverLifetime;
            colOverLifetime.enabled = true;
            Gradient flameGrad = new Gradient();
            flameGrad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.0f, 0.94f, 0.45f), 0f),
                    new GradientColorKey(new Color(1.0f, 0.45f, 0.10f), 0.55f),
                    new GradientColorKey(new Color(0.90f, 0.18f, 0.05f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0.85f, 0.6f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLifetime.color = new ParticleSystem.MinMaxGradient(flameGrad);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = particleMat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void CreateDriftSparksParticles(Transform bikeRoot, Vector3 localPos, Material particleMat, string objName = "Drift_SparksVFX")
        {
            GameObject go = new GameObject(objName);
            go.transform.SetParent(bikeRoot, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 0.38f, -0.92f), Vector3.up);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 5.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.86f, 0.90f, 0.95f, 1f),
                Color.white);
            main.gravityModifier = 0.65f;
            main.maxParticles = 180;

            var emission = ps.emission;
            emission.rateOverTime = 0f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 0.14f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve sparkSize = new AnimationCurve(
                new Keyframe(0f, 1.25f),
                new Keyframe(0.55f, 0.72f),
                new Keyframe(1f, 0.0f));
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, sparkSize);

            var colOverLifetime = ps.colorOverLifetime;
            colOverLifetime.enabled = true;
            Gradient alphaFade = new Gradient();
            alphaFade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colOverLifetime.color = new ParticleSystem.MinMaxGradient(alphaFade);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = particleMat;
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.velocityScale = 0.06f;
            psr.lengthScale = 1.6f;
            psr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static (GameObject root, TMP_Text label) CreateBikePromptWorldCanvas(Transform parent, TMP_FontAsset fontAsset)
        {
            GameObject canvasGo = new GameObject("BikePrompt_WorldCanvas", typeof(RectTransform), typeof(Canvas));
            canvasGo.transform.SetParent(parent, false);
            canvasGo.transform.localPosition = new Vector3(0f, 1.72f, 0f);
            canvasGo.transform.localRotation = Quaternion.identity;

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 25;

            RectTransform crt = canvasGo.GetComponent<RectTransform>();
            crt.sizeDelta = new Vector2(760f, 82f);
            crt.localScale = Vector3.one * 0.0030f;

            // Warm dark rounded pill background
            GameObject bgGo = new GameObject("Prompt_Bg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(canvasGo.transform, false);
            RectTransform brt = bgGo.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(0.11f, 0.13f, 0.18f, 0.86f);
            bgImg.raycastTarget = false;

            // Subtle warm yellow top accent border
            GameObject barGo = new GameObject("Prompt_Accent", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(bgGo.transform, false);
            RectTransform art = barGo.GetComponent<RectTransform>();
            art.anchorMin = new Vector2(0f, 0f);
            art.anchorMax = new Vector2(1f, 0f);
            art.pivot = new Vector2(0.5f, 0f);
            art.sizeDelta = new Vector2(0f, 7f);
            Image barImg = barGo.GetComponent<Image>();
            barImg.color = new Color(0.95f, 0.71f, 0.22f, 1f);
            barImg.raycastTarget = false;

            // Crisp bold label
            GameObject txtGo = new GameObject("Prompt_Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(bgGo.transform, false);
            RectTransform trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(18f, 8f);
            trt.offsetMax = new Vector2(-18f, -6f);

            TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
            if (fontAsset != null) tmp.font = fontAsset;
            tmp.text = "[E] / [F] Montar na Mota";
            tmp.color = new Color(1.0f, 0.97f, 0.90f, 1f);
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 20f;
            tmp.fontSizeMax = 34f;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;

            canvasGo.SetActive(false);
            return (canvasGo, tmp);
        }

        // -------------------------------------------------------------------
        // 17. Bright Clean URP Indoor Factory Lighting & Camera
        // -------------------------------------------------------------------

        private static void SetupBrightFactoryLighting(Transform parent, GameObject mapRoot, Bounds floorBounds, Bounds shelfBounds)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.76f, 0.80f, 0.86f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.68f, 0.66f, 0.62f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.48f, 0.52f, 1f);
            RenderSettings.fog = false;

            Transform lightsRoot = CreateChild(parent, "06_FactoryLighting");

            // Soft warm key directional light (ONLY real-time shadow caster in Lobby for rock-solid lighting!)
            GameObject sunGo = new GameObject("Lobby_KeySun");
            sunGo.transform.SetParent(lightsRoot, false);
            sunGo.transform.rotation = Quaternion.Euler(52f, -32f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.96f, 0.88f, 1f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.35f;

            // Warm interior factory overhead fill lights (LightShadows.None, uniform range/intensity under URP Forward+)
            (string name, Vector3 pos, float range, float intensity, Color col)[] pointLights =
            {
                ("LobbyLight_CenterW", new Vector3(-6.5f, 6.2f, 1.5f), 24f, 20f, new Color(1.0f, 0.95f, 0.86f)),
                ("LobbyLight_CenterE", new Vector3( 6.5f, 6.2f, 1.5f), 24f, 20f, new Color(1.0f, 0.95f, 0.86f)),
                ("LobbyLight_NorthShelf", new Vector3(shelfBounds.center.x, 5.6f, shelfBounds.center.z - Mathf.Sign(shelfBounds.center.z) * 4.2f), 22f, 18f, new Color(1.0f, 0.97f, 0.90f)),
                ("LobbyLight_SouthStations", new Vector3(-4.0f, 5.6f, -Mathf.Sign(shelfBounds.center.z) * 8.5f), 22f, 17f, new Color(0.96f, 0.97f, 1.0f)),
                ("LobbyLight_FoamPit", new Vector3(10.0f, 5.4f, -Mathf.Sign(shelfBounds.center.z) * 8.5f), 20f, 16f, new Color(1.0f, 0.95f, 0.85f)),
            };

            foreach (var pl in pointLights)
            {
                GameObject lGo = new GameObject(pl.name);
                lGo.transform.SetParent(lightsRoot, false);
                lGo.transform.position = pl.pos;
                Light l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = pl.range;
                l.intensity = pl.intensity;
                l.color = pl.col;
                l.shadows = LightShadows.None;
            }

            // Drag Strip overhead warm factory fill lamps (strictly LightShadows.None, uniform 24m range under Forward+)
            for (int i = 1; i <= 6; i++)
            {
                Transform lampAnchor = FindDescendant(mapRoot.transform, $"Anchor_DragLamp_{i:00}");
                if (lampAnchor == null) continue;
                GameObject lGo = new GameObject($"DragStrip_Lamp_{i:00}");
                lGo.transform.SetParent(lightsRoot, false);
                lGo.transform.position = lampAnchor.position;
                Light l = lGo.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 24f;
                l.intensity = 20f;
                l.color = new Color(1.0f, 0.95f, 0.86f);
                l.shadows = LightShadows.None;
            }
            _ = floorBounds;
        }

        private static void UpdateLobbyCamera(Bounds arenaBounds)
        {
            UnityEngine.Camera mainCam = UnityEngine.Camera.main;
            if (mainCam == null)
            {
                mainCam = UnityEngine.Object.FindFirstObjectByType<UnityEngine.Camera>();
            }
            if (mainCam != null)
            {
                Vector3 target = new Vector3(arenaBounds.center.x, 1.8f, arenaBounds.center.z + 2.0f);
                mainCam.transform.position = new Vector3(arenaBounds.center.x - 2.0f, 7.2f, arenaBounds.center.z - 12.0f);
                mainCam.transform.LookAt(target, Vector3.up);
                mainCam.fieldOfView = 56f;
                mainCam.nearClipPlane = 0.30f;
                mainCam.farClipPlane = 220f;
            }
        }

        // -------------------------------------------------------------------
        // Utility Helpers
        // -------------------------------------------------------------------

        private static void EnsureFolder(string assetDir)
        {
            string full = Path.GetFullPath(assetDir);
            if (!Directory.Exists(full)) Directory.CreateDirectory(full);
        }

        private static Transform CreateChild(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject CreateSolidBoxCollider(
            string name,
            Vector3 worldCenter,
            Vector3 size,
            Transform parent,
            int layer,
            PhysicsMaterial physMat)
        {
            GameObject go = new GameObject(name);
            go.layer = layer;
            go.isStatic = true;
            go.transform.SetParent(parent, false);
            go.transform.position = worldCenter;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = Vector3.Max(size, Vector3.one * 0.05f);
            bc.sharedMaterial = physMat;
            return go;
        }

        private static void CreateLocalSolidBox(string name, Vector3 localPos, Vector3 size, Transform parent, int layer, PhysicsMaterial physMat)
        {
            GameObject go = new GameObject(name);
            go.layer = layer;
            go.isStatic = true;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            bc.sharedMaterial = physMat;
        }

        private static void CreateLocalSlopedBox(string name, Vector3 localPos, Quaternion localRot, Vector3 size, Transform parent, int layer, PhysicsMaterial physMat)
        {
            GameObject go = new GameObject(name);
            go.layer = layer;
            go.isStatic = true;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            bc.sharedMaterial = physMat;
        }

        private static void AddBoundsCollider(string name, Bounds b, Transform parent, int layer, PhysicsMaterial physMat)
        {
            if (b.size.sqrMagnitude < 0.01f) return;
            CreateSolidBoxCollider(name, b.center, b.size, parent, layer, physMat);
        }

        private static Bounds ComputeGroupBounds(GameObject root, Func<string, bool> predicate)
        {
            Bounds total = new Bounds(Vector3.zero, Vector3.zero);
            bool any = false;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!predicate(r.gameObject.name)) continue;
                if (!any) { total = r.bounds; any = true; }
                else total.Encapsulate(r.bounds);
            }
            return total;
        }

        private static Bounds GetHierarchyBounds(GameObject go)
        {
            Bounds total = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { total = r.bounds; any = true; }
                else total.Encapsulate(r.bounds);
            }
            return total;
        }

        private static Bounds ComputeLocalMeshBounds(GameObject root)
        {
            Bounds localB = new Bounds(Vector3.zero, Vector3.zero);
            bool any = false;
            foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 min = mb.min;
                Vector3 max = mb.max;
                for (int ix = 0; ix < 2; ix++)
                for (int iy = 0; iy < 2; iy++)
                for (int iz = 0; iz < 2; iz++)
                {
                    Vector3 cornerLocalChild = new Vector3(ix == 0 ? min.x : max.x, iy == 0 ? min.y : max.y, iz == 0 ? min.z : max.z);
                    Vector3 cornerRoot = root.transform.InverseTransformPoint(mf.transform.TransformPoint(cornerLocalChild));
                    if (!any) { localB = new Bounds(cornerRoot, Vector3.zero); any = true; }
                    else localB.Encapsulate(cornerRoot);
                }
            }
            return localB;
        }

        private static Bounds GetSubmeshWorldBoundsByMaterialName(GameObject go, string matSubstr, Bounds fallback)
        {
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                MeshRenderer mr = mf.GetComponent<MeshRenderer>();
                if (mf.sharedMesh == null || mr == null) continue;
                Mesh mesh = mf.sharedMesh;
                Material[] mats = mr.sharedMaterials;
                Vector3[] verts = mesh.vertices;
                for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                {
                    if (mats[s] == null || !mats[s].name.Contains(matSubstr)) continue;
                    int[] tris = mesh.GetTriangles(s);
                    if (tris == null || tris.Length == 0) continue;
                    Bounds sb = new Bounds(mf.transform.TransformPoint(verts[tris[0]]), Vector3.zero);
                    for (int k = 1; k < tris.Length; k++)
                    {
                        sb.Encapsulate(mf.transform.TransformPoint(verts[tris[k]]));
                    }
                    return sb;
                }
            }
            return fallback;
        }

        private static Transform FindDescendant(Transform root, string exactName)
        {
            Transform fallback = null;
            string dotPrefix = exactName + ".";
            foreach (Transform tf in root.GetComponentsInChildren<Transform>(true))
            {
                if (tf.name == exactName) return tf;
                if (fallback == null && tf.name.StartsWith(dotPrefix)) fallback = tf;
            }
            return fallback;
        }

        private static Transform FindDescendantContaining(Transform root, string substr)
        {
            foreach (Transform tf in root.GetComponentsInChildren<Transform>(true))
            {
                if (tf.name.Contains(substr)) return tf;
            }
            return null;
        }

        private static List<Transform> FindAllByPrefix(Transform root, string prefix)
        {
            List<Transform> list = new List<Transform>();
            foreach (Transform tf in root.GetComponentsInChildren<Transform>(true))
            {
                if (tf.name.StartsWith(prefix)) list.Add(tf);
            }
            return list;
        }

        private static Mesh LoadFirstMeshFromFbx(string fbxPath)
        {
            UnityEngine.Object[] objs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (objs == null) return null;
            foreach (UnityEngine.Object o in objs)
            {
                if (o is Mesh m && !m.name.StartsWith("__preview")) return m;
            }
            return null;
        }

        private static Material EnsureUnlitPreviewMaterial(string path, Texture2D tex)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(unlit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (unlit != null)
            {
                mat.shader = unlit;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static TMP_Text CreateWorldTmp(
            string name,
            string text,
            Vector3 worldPos,
            Quaternion worldRot,
            Vector2 rectSize,
            Color color,
            float fontSizeMin,
            float fontSizeMax,
            Transform parent,
            TMP_FontAsset fontAsset)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, worldRot);

            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            if (fontAsset != null) tmp.font = fontAsset;
            tmp.text = text;
            tmp.color = color;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = fontSizeMin;
            tmp.fontSizeMax = fontSizeMax;
            tmp.textWrappingMode = TextWrappingModes.Normal;

            RectTransform rt = tmp.rectTransform;
            rt.sizeDelta = rectSize;
            return tmp;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            FieldInfo fi = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            if (fi != null) fi.SetValue(target, value);
        }

        private static void FinalizeNetworkScene(Scene scene, string scenePath)
        {
            // Assign deterministic unique GlobalObjectIdHashes to scene NetworkObjects so Netcode never collides
            uint hashSeed = 104729u;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (NetworkObject no in root.GetComponentsInChildren<NetworkObject>(true))
                {
                    SerializedObject so = new SerializedObject(no);
                    SerializedProperty hashProp = so.FindProperty("GlobalObjectIdHash");
                    if (hashProp != null && hashProp.uintValue == 0)
                    {
                        hashProp.uintValue = hashSeed;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                    hashSeed += 7919u;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
        }
    }
}
#endif

