#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using PlushWorld.Camera;
using PlushWorld.Lobby;
using PlushWorld.Maps;
using PlushWorld.Networking;

namespace PlushWorld.Editor.SetupModules
{
    /// <summary>
    /// Integrates Assets/Models/Maps/Map_TheClawMachine_Final.fbx into
    /// Assets/Scenes/Maps/Map_TheClawMachine.unity for Unity URP:
    ///   - Zero colliders/rigidbodies on ArcadeHall_Backdrop (100% visual backdrop)
    ///   - 4-slab open-hole floor colliders around Prize_Drop_Chute (never blocks pit!)
    ///   - Solid glass wall, chute wall, railing, coin platform, west mound & conveyor colliders
    ///   - ClawMachineController on Claw_Gantry_XY_Giant w/ Raycast red floor laser reticle
    ///   - PrizeDropKillZone on Anchor_PrizeDropKillZone + MapSpawnPointRegistry on Anchor_PlayerSpawn_01..08
    ///   - ConveyorBelt + ConveyorUVScroll + ConveyorPropSpawner (max 8 active)
    ///   - GrabbableObject (Light/Medium) on loose coins, boxes, cubes & floor plushies
    ///   - Transparent reflective URP glass, 90s carpet texture, HDR Bloom neon materials,
    ///     URP Global Volume (Bloom + Tonemapping), warm interior vs moody arcade lighting,
    ///     and World-Space TextMeshPro signs.
    /// Does NOT touch any of the 5 playable character prefabs/rigs/materials.
    /// </summary>
    internal static class ClawMachineSetupModule
    {
        private const string MapScenePath = "Assets/Scenes/Map_TheClawMachine.unity";
        private const string MapFbxPath = "Assets/Models/Maps/Map_TheClawMachine_Final.fbx";
        private const string CarpetTexPath = "Assets/Textures/ArcadeHall/Arcade_Carpet_90s.png";
        private const string ConveyorStripeTexPath = "Assets/Textures/ConveyorStripes.png";
        private const string GeneratedMatDir = "Assets/Materials/ClawMachineMap";
        private const string BeltPropsPrefabDir = "Assets/Prefabs/Props/LobbyBeltProps";
        private const string VolumeProfilePath = "Assets/Settings/ClawMachine_VolumeProfile.asset";
        private const string FredokaFontPath = "Assets/UI/Fonts/Fredoka-Bold SDF.asset";
        public static void IntegrateClawMachineMenu()
        {
            IntegrateClawMachineInternal();
            Debug.Log("[PlushWorldClawMachineIntegrator] Map_TheClawMachine integration completed cleanly!");
        }

        public static string IntegrateClawMachineInternal()
        {
            EnsureFolder(GeneratedMatDir);
            EnsureFolder("Assets/Settings");

            // 1. Configure FBX & 90s Carpet Texture importers
            ConfigureModelImporter(MapFbxPath);
            ConfigureCarpetTextureImporter(CarpetTexPath);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 2. Open Map_TheClawMachine.unity and ensure it is enabled in Build Settings
            Scene scene = File.Exists(MapScenePath)
                ? EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EnsureSceneInBuildSettings(MapScenePath);

            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 12;
            int grabbableLayer = LayerMask.NameToLayer("Grabbable");
            if (grabbableLayer < 0) grabbableLayer = 13;
            const int ignoreRaycastLayer = 2;

            PhysicsMaterial floorPhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Physics/FactoryFloor_PhysMat.asset");
            PhysicsMaterial conveyorPhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Physics/ConveyorBelt_PhysMat.asset");
            PhysicsMaterial cratePhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Physics/CardboardBox_PhysMat.asset");
            TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FredokaFontPath);

            // 3. Remove legacy geometry / lights / old volume (preserving OnlineMatchManager, SpectatorCameraController, Main Camera)
            RemoveLegacyObjects(scene);

            // 4. Instantiate Map_TheClawMachine_Final.fbx at (0,0,0), Scale = (1,1,1)
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MapFbxPath);
            if (fbxAsset == null)
            {
                throw new FileNotFoundException($"Could not load FBX at {MapFbxPath}");
            }

            GameObject mapRoot = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, scene);
            mapRoot.name = "Map_TheClawMachine_Final";
            mapRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mapRoot.transform.localScale = Vector3.one;

            // Strip any stray colliders/rigidbodies imported anywhere in the FBX first
            foreach (Collider c in mapRoot.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (Rigidbody rb in mapRoot.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);

            // 5. Upgrade all FBX materials to crisp URP/Lit (Transparent reflective glass, 90s carpet, HDR Bloom neons)
            UpgradeMapMaterialsToUrp(mapRoot);

            // 6. Optimize ArcadeHall_Backdrop (strictly 0 colliders, 0 rigidbodies, no shadow casting for high FPS!)
            Transform backdropRoot = FindDescendant(mapRoot.transform, "ArcadeHall_Backdrop");
            int backdropMeshCount = 0;
            if (backdropRoot != null)
            {
                foreach (Collider c in backdropRoot.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (Rigidbody rb in backdropRoot.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);
                foreach (Renderer r in backdropRoot.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    backdropMeshCount++;
                }
            }

            // Runtime systems container
            GameObject systemsRoot = new GameObject("ClawMachine_Systems");
            Transform colRoot = CreateChild(systemsRoot.transform, "01_Colliders");
            Transform mechRoot = CreateChild(systemsRoot.transform, "02_Mechanisms");
            Transform uiRoot = CreateChild(systemsRoot.transform, "03_WorldUI");
            Transform lightRoot = CreateChild(systemsRoot.transform, "04_Lighting");

            // 7. Arena Colliders (4-slab open-hole floor, 4 glass walls, chute walls, railings, coin platforms, west mound)
            SetupArenaColliders(mapRoot, colRoot, envLayer, floorPhys);

            // 8. Spawn Points Registry (Anchor_PlayerSpawn_01..08)
            int spawnCount = SetupPlayerSpawnRegistry(mapRoot, mechRoot);

            // 9. Giant Claw Machine Controller + Raycast Red Floor Laser Reticle
            SetupGiantClawController(mapRoot, mechRoot, envLayer, grabbableLayer);

            // 10. Prize Drop Kill Zone (Anchor_PrizeDropKillZone) & OnlineMatchManager return-to-lobby flow
            SetupPrizeDropKillZoneAndMatchManager(scene, mapRoot, ignoreRaycastLayer);

            // 11. Conveyor Belt + UV Scroll + ConveyorPropSpawner (max 8 active FoamCube & Plush_Prop_*)
            SetupConveyorSystem(mapRoot, colRoot, mechRoot, envLayer, grabbableLayer, ignoreRaycastLayer, conveyorPhys, cratePhys);

            // 12. Grabbable Physics Props (Coins, Boxes, Foam Cubes, Floor Plushies)
            int grabbableCount = SetupGrabbableArenaProps(mapRoot, grabbableLayer, cratePhys);

            // 13. World-Space TextMeshPro Signs (Sign_ClawHeader, Sign_PrizeDrop_Neon + Exterior Neon labels)
            SetupWorldSignage(mapRoot, uiRoot, fontAsset);

            // 14. Lighting, URP Bloom Global Volume, & Camera Post-Processing
            SetupLightingAndPostProcessing(scene, lightRoot);

            // 15. Verify zero colliders on ArcadeHall_Backdrop
            int backdropColliders = backdropRoot != null ? backdropRoot.GetComponentsInChildren<Collider>(true).Length : 0;
            int backdropRbs = backdropRoot != null ? backdropRoot.GetComponentsInChildren<Rigidbody>(true).Length : 0;

            // 16. Save Scene & Assets cleanly
            FinalizeNetworkScene(scene, MapScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return $"Map_TheClawMachine integrated OK | spawns={spawnCount}, grabbables={grabbableCount}, backdropMeshes={backdropMeshCount}, backdropColliders={backdropColliders}, backdropRbs={backdropRbs}";
        }

        // -------------------------------------------------------------------
        // Importers & Scene Housekeeping
        // -------------------------------------------------------------------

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
            if (changed) importer.SaveAndReimport();
        }

        private static void ConfigureCarpetTextureImporter(string texPath)
        {
            TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (ti == null) return;

            bool changed = false;
            if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; changed = true; }
            if (ti.anisoLevel < 8) { ti.anisoLevel = 8; changed = true; }
            if (!ti.sRGBTexture) { ti.sRGBTexture = true; changed = true; }
            if (ti.maxTextureSize < 1024) { ti.maxTextureSize = 1024; changed = true; }
            if (changed) ti.SaveAndReimport();
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].path, scenePath, StringComparison.OrdinalIgnoreCase))
                {
                    if (!list[i].enabled)
                    {
                        list[i].enabled = true;
                        EditorBuildSettings.scenes = list.ToArray();
                    }
                    return;
                }
            }
            list.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static void RemoveLegacyObjects(Scene scene)
        {
            HashSet<string> removeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "ClawMachine_Root",
                "Map_TheClawMachine_Final",
                "ClawMachine_Systems",
                "ArcadeKeyLight",
                "Directional Light",
                "Global Volume (Lobby URP)",
                "Global Volume (ClawMachine URP)",
                "Global Volume",
            };

            List<GameObject> toDelete = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (removeNames.Contains(root.name)) toDelete.Add(root);
            }
            foreach (GameObject go in toDelete)
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // -------------------------------------------------------------------
        // URP Materials Upgrade (Glass, 90s Carpet, HDR Bloom Emissives)
        // -------------------------------------------------------------------

        private static void UpgradeMapMaterialsToUrp(GameObject root)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            Texture2D carpetTex = AssetDatabase.LoadAssetAtPath<Texture2D>(CarpetTexPath);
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
                        urpMat = GetOrCreateUrpMaterial(src, cleanName, urpLit, carpetTex);
                        cache[cleanName] = urpMat;
                    }
                    updated[i] = urpMat;
                    if (updated[i] != src) replaced = true;
                }

                if (replaced) r.sharedMaterials = updated;

                // Glass panes must not cast or receive harsh opaque shadows so the Arcade Hall stays crisp!
                if (r.gameObject.name.Contains("Glass"))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
        }

        private static Material GetOrCreateUrpMaterial(Material src, string cleanName, Shader urpLit, Texture2D carpetTex)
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

            bool isGlass = cleanName.Contains("ClawGlass") || cleanName.Contains("ClearPlastic");
            bool isCarpet = cleanName.Contains("ArcadeCarpet90s");

            if (isGlass)
            {
                // Transparent URP/Lit glass: Alpha 0.14 + Smoothness 0.85 for subtle reflection while showing Arcade Hall clearly!
                baseCol = new Color(0.76f, 0.92f, 1.0f, 0.14f);
                smoothness = 0.85f;
                metallic = 0.05f;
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

            if (isCarpet && carpetTex != null)
            {
                baseCol = Color.white;
                smoothness = 0.12f;
                metallic = 0f;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", carpetTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", carpetTex);
            }

            mat.SetColor("_BaseColor", baseCol);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", Mathf.Clamp(smoothness, 0.10f, 0.90f));

            // Configure strong HDR Emissive values for URP Bloom on neons, screens, glowing strips, & laser lens!
            if (TryGetEmissiveSpec(cleanName, out Color emCol, out float emIntensity))
            {
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                mat.SetColor("_EmissionColor", emCol * emIntensity);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static bool TryGetEmissiveSpec(string matName, out Color color, out float intensity)
        {
            color = Color.black;
            intensity = 0f;

            if (matName.Contains("ClawLaserRed")) { color = Hex("#FF2A3E"); intensity = 4.2f; return true; }
            if (matName.Contains("GlowYellowStrip")) { color = Hex("#FFD644"); intensity = 3.0f; return true; }
            if (matName.Contains("GlowWarm")) { color = Hex("#FFE6A8"); intensity = 2.4f; return true; }
            if (matName.Contains("NeonCyan")) { color = Hex("#38DFFF"); intensity = 3.4f; return true; }
            if (matName.Contains("NeonPink")) { color = Hex("#FF47AD"); intensity = 3.4f; return true; }
            if (matName.Contains("NeonPurple")) { color = Hex("#A64DFF"); intensity = 3.2f; return true; }
            if (matName.Contains("NeonGreen")) { color = Hex("#34EB74"); intensity = 3.4f; return true; }
            if (matName.Contains("NeonYellow")) { color = Hex("#FFD426"); intensity = 3.4f; return true; }
            if (matName.Contains("NeonOrange")) { color = Hex("#FF6E1E"); intensity = 3.4f; return true; }
            if (matName.Contains("NeonBlue")) { color = Hex("#3394FF"); intensity = 3.4f; return true; }
            if (matName.Contains("ArcadeScreenGlow")) { color = Hex("#66C8FF"); intensity = 2.1f; return true; }
            if (matName.Contains("ArcadeScreenWarm")) { color = Hex("#FFC247"); intensity = 2.1f; return true; }
            if (matName.Contains("ArcadeScreenPink")) { color = Hex("#FF66C8"); intensity = 2.1f; return true; }
            if (matName.Contains("ArcadeScreenGreen")) { color = Hex("#4CF59A"); intensity = 2.1f; return true; }
            if (matName.Contains("ArcadeStripePink")) { color = Hex("#E870B5"); intensity = 0.65f; return true; }
            if (matName.Contains("ArcadeStripeWhite")) { color = Color.white; intensity = 0.50f; return true; }
            if (matName.Contains("ArcadeStripeCoral")) { color = Hex("#EB7258"); intensity = 0.65f; return true; }
            return false;
        }

        // -------------------------------------------------------------------
        // Arena Colliders (Open-Hole Floor, Glass Walls, Chute, Platforms, Mound)
        // -------------------------------------------------------------------

        private static void SetupArenaColliders(
            GameObject mapRoot,
            Transform colRoot,
            int envLayer,
            PhysicsMaterial floorPhys)
        {
            // 1. OPEN-HOLE FLOOR: 4 smooth BoxColliders strictly framing Prize_Drop_Chute
            //    Actual cutout in Unity world coords: X in [-8.571, -4.286], Z in [+4.500, +7.500], Floor top Y = 0.0
            const float floorMinX = -10.2f;
            const float floorMaxX = 10.2f;
            const float floorMinZ = -9.2f;
            const float floorMaxZ = 9.2f;
            const float holeMinX = -8.571f;
            const float holeMaxX = -4.286f;
            const float holeMinZ = 4.500f;
            const float holeMaxZ = 7.500f;
            const float slabThick = 1.0f;
            const float slabCenterY = -0.50f;

            // Slab East of hole (main arena): X in [holeMaxX, floorMaxX], Z in [floorMinZ, floorMaxZ]
            CreateBoxFromMinMax("Floor_MainEast", holeMaxX, floorMaxX, slabCenterY - slabThick * 0.5f, 0f, floorMinZ, floorMaxZ, colRoot, envLayer, floorPhys);
            // Slab West of hole: X in [floorMinX, holeMinX], Z in [floorMinZ, floorMaxZ]
            CreateBoxFromMinMax("Floor_StripWest", floorMinX, holeMinX, slabCenterY - slabThick * 0.5f, 0f, floorMinZ, floorMaxZ, colRoot, envLayer, floorPhys);
            // Slab North of hole: X in [holeMinX, holeMaxX], Z in [floorMinZ, holeMinZ]
            CreateBoxFromMinMax("Floor_StripNorth", holeMinX, holeMaxX, slabCenterY - slabThick * 0.5f, 0f, floorMinZ, holeMinZ, colRoot, envLayer, floorPhys);
            // Slab South of hole: X in [holeMinX, holeMaxX], Z in [holeMaxZ, floorMaxZ]
            CreateBoxFromMinMax("Floor_StripSouth", holeMinX, holeMaxX, slabCenterY - slabThick * 0.5f, 0f, holeMaxZ, floorMaxZ, colRoot, envLayer, floorPhys);

            // 2. FOUR SOLID PERIMETER GLASS & FRAME WALLS + TOP CONTAINMENT CAP
            CreateSolidBox("Wall_East_Collider", new Vector3(10.35f, 4.6f, 0f), new Vector3(0.75f, 9.6f, 19.2f), colRoot, envLayer, floorPhys);
            CreateSolidBox("Wall_West_Collider", new Vector3(-10.35f, 4.6f, 0f), new Vector3(0.75f, 9.6f, 19.2f), colRoot, envLayer, floorPhys);
            CreateSolidBox("Wall_North_Collider", new Vector3(0f, 4.6f, -9.35f), new Vector3(21.2f, 9.6f, 0.75f), colRoot, envLayer, floorPhys);
            CreateSolidBox("Wall_South_Collider", new Vector3(0f, 4.6f, 9.35f), new Vector3(21.2f, 9.6f, 0.75f), colRoot, envLayer, floorPhys);
            CreateSolidBox("Roof_ContainmentCap", new Vector3(0f, 9.55f, 0f), new Vector3(21.2f, 0.60f, 19.2f), colRoot, envLayer, floorPhys);

            // 3. PRIZE DROP CHUTE: 4 interior pit walls (Y = -4.2..+0.05) + pit bottom + 3 yellow railings!
            const float pitDepth = 4.25f;
            const float pitWallT = 0.40f;
            float holeCx = (holeMinX + holeMaxX) * 0.5f;
            float holeCz = (holeMinZ + holeMaxZ) * 0.5f;
            float holeW = holeMaxX - holeMinX;
            float holeD = holeMaxZ - holeMinZ;

            CreateSolidBox("Chute_Wall_West", new Vector3(holeMinX - pitWallT * 0.5f, -pitDepth * 0.5f, holeCz), new Vector3(pitWallT, pitDepth, holeD + pitWallT * 2f), colRoot, envLayer, floorPhys);
            CreateSolidBox("Chute_Wall_East", new Vector3(holeMaxX + pitWallT * 0.5f, -pitDepth * 0.5f, holeCz), new Vector3(pitWallT, pitDepth, holeD + pitWallT * 2f), colRoot, envLayer, floorPhys);
            CreateSolidBox("Chute_Wall_North", new Vector3(holeCx, -pitDepth * 0.5f, holeMinZ - pitWallT * 0.5f), new Vector3(holeW, pitDepth, pitWallT), colRoot, envLayer, floorPhys);
            CreateSolidBox("Chute_Wall_South", new Vector3(holeCx, -pitDepth * 0.5f, holeMaxZ + pitWallT * 0.5f), new Vector3(holeW, pitDepth, pitWallT), colRoot, envLayer, floorPhys);
            CreateSolidBox("Chute_Bottom", new Vector3(holeCx, -4.25f, holeCz), new Vector3(holeW + 1.0f, 0.50f, holeD + 1.0f), colRoot, envLayer, floorPhys);

            // 3 Yellow Chute Guardrails (North edge of pit)
            foreach (Transform rail in FindAllByPrefix(mapRoot.transform, "Railing_Yellow_Chute_"))
            {
                Bounds rb = GetHierarchyBounds(rail.gameObject);
                if (rb.size.sqrMagnitude > 0.001f)
                {
                    CreateSolidBox($"{rail.name}_Collider", rb.center, new Vector3(rb.size.x, rb.size.y, Mathf.Max(0.16f, rb.size.z)), colRoot, envLayer, floorPhys);
                }
            }

            // 4. OBSTACLES: Coin_Platform_Raised_01..03 (clean static MeshCollider + smooth walkable deck!)
            foreach (Transform coinPlat in FindAllByPrefix(mapRoot.transform, "Coin_Platform_Raised_"))
            {
                coinPlat.gameObject.layer = envLayer;
                MeshCollider mc = coinPlat.gameObject.AddComponent<MeshCollider>();
                mc.convex = false;
                if (floorPhys != null) mc.sharedMaterial = floorPhys;
            }

            // 5. OBSTACLES: West Wall Foam & Cushion Mound (solid climbable obstacles!)
            foreach (Transform tf in mapRoot.GetComponentsInChildren<Transform>(true))
            {
                if (tf.name.StartsWith("WestMound_Block_") || tf.name.StartsWith("WestMound_Cushion_"))
                {
                    tf.gameObject.layer = envLayer;
                    BoxCollider bc = tf.gameObject.AddComponent<BoxCollider>();
                    if (floorPhys != null) bc.sharedMaterial = floorPhys;
                }
                else if (tf.name.StartsWith("WestMound_Plush_"))
                {
                    // Floor-level plushies 13 & 16 become GrabbableObjects; elevated mound plushies get soft static colliders
                    if (tf.name == "WestMound_Plush_13" || tf.name == "WestMound_Plush_16") continue;
                    tf.gameObject.layer = envLayer;
                    BoxCollider bc = tf.gameObject.AddComponent<BoxCollider>();
                    if (floorPhys != null) bc.sharedMaterial = floorPhys;
                }
            }
        }

        // -------------------------------------------------------------------
        // Player Spawn Points (Anchor_PlayerSpawn_01..08)
        // -------------------------------------------------------------------

        private static int SetupPlayerSpawnRegistry(GameObject mapRoot, Transform mechRoot)
        {
            List<Transform> spawns = FindAllByPrefix(mapRoot.transform, "Anchor_PlayerSpawn_");
            spawns.Sort((a, b) => string.CompareOrdinal(a.name, b.name));

            Vector3 center = Vector3.zero;
            for (int i = 0; i < spawns.Count; i++) center += spawns[i].position;
            if (spawns.Count > 0) center /= spawns.Count;

            GameObject regGo = new GameObject("MapSpawnPointRegistry");
            regGo.transform.SetParent(mechRoot, false);
            MapSpawnPointRegistry reg = regGo.AddComponent<MapSpawnPointRegistry>();
            reg.Configure(spawns.ToArray(), center, 0.12f);
            return spawns.Count;
        }

        // -------------------------------------------------------------------
        // Giant Claw Machine Controller + Raycast Red Floor Laser Reticle
        // -------------------------------------------------------------------

        private static void SetupGiantClawController(
            GameObject mapRoot,
            Transform mechRoot,
            int envLayer,
            int grabbableLayer)
        {
            Transform gantryRoot = FindDescendant(mapRoot.transform, "Claw_Gantry_XY_Giant");
            if (gantryRoot == null)
            {
                Debug.LogError("[ClawMachineIntegrator] Claw_Gantry_XY_Giant not found in FBX!");
                return;
            }

            Transform bridgeY = FindDescendant(gantryRoot, "Gantry_Bridge_Y");
            Transform trolleyX = FindDescendant(gantryRoot, "Gantry_Trolley_X");
            Transform cable = FindDescendant(gantryRoot, "Claw_Cable");
            Transform head = FindDescendant(gantryRoot, "Claw_Head_Giant");
            Transform laserOrigin = FindDescendant(gantryRoot, "Anchor_ClawLaserOrigin");
            Transform chute = FindDescendant(mapRoot.transform, "Prize_Drop_Chute");

            List<Transform> prongsList = new List<Transform>();
            if (head != null)
            {
                foreach (Transform ch in head)
                {
                    if (ch.name.Contains("Claw_Prong_")) prongsList.Add(ch);
                }
                prongsList.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            }

            // Create Glowing Emissive Red Floor Laser Reticle + Subtle Vertical Laser Beam
            Material reticleMat = EnsureLaserMaterial($"{GeneratedMatDir}/Mat_ClawLaserReticle.mat", 0.62f, 4.5f);
            Material beamMat = EnsureLaserMaterial($"{GeneratedMatDir}/Mat_ClawLaserBeam.mat", 0.25f, 3.2f);

            GameObject reticleGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            reticleGo.name = "ClawLaser_FloorReticle";
            reticleGo.transform.SetParent(mechRoot, false);
            reticleGo.transform.localScale = new Vector3(2.8f, 0.015f, 2.8f);
            UnityEngine.Object.DestroyImmediate(reticleGo.GetComponent<Collider>());
            Renderer reticleRend = reticleGo.GetComponent<Renderer>();
            reticleRend.sharedMaterial = reticleMat;
            reticleRend.shadowCastingMode = ShadowCastingMode.Off;
            reticleRend.receiveShadows = false;

            GameObject beamGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beamGo.name = "ClawLaser_VerticalBeam";
            beamGo.transform.SetParent(mechRoot, false);
            beamGo.transform.localScale = new Vector3(0.08f, 2.5f, 0.08f);
            UnityEngine.Object.DestroyImmediate(beamGo.GetComponent<Collider>());
            Renderer beamRend = beamGo.GetComponent<Renderer>();
            beamRend.sharedMaterial = beamMat;
            beamRend.shadowCastingMode = ShadowCastingMode.Off;
            beamRend.receiveShadows = false;

            Vector3 dropPos = chute != null ? new Vector3(chute.position.x, 0f, chute.position.z) : new Vector3(-6.43f, 0f, 6.0f);
            LayerMask floorMask = (1 << 0) | (1 << envLayer) | (1 << grabbableLayer);

            ClawMachineController ctrl = gantryRoot.GetComponent<ClawMachineController>();
            if (ctrl == null) ctrl = gantryRoot.gameObject.AddComponent<ClawMachineController>();
            ctrl.ConfigureReferences(
                gantryRoot,
                bridgeY,
                trolleyX,
                cable,
                head,
                laserOrigin,
                prongsList.ToArray(),
                reticleGo.transform,
                reticleRend,
                beamGo.transform,
                beamRend,
                dropPos,
                floorMask);
        }

        private static Material EnsureLaserMaterial(string path, float alpha, float emissionStrength)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (urpLit != null)
            {
                mat.shader = urpLit;
            }

            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3050;
            mat.SetColor("_BaseColor", new Color(1.0f, 0.14f, 0.20f, alpha));
            mat.SetFloat("_Smoothness", 0.2f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(1.0f, 0.12f, 0.18f, 1f) * emissionStrength);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // -------------------------------------------------------------------
        // Prize Drop Kill Zone & OnlineMatchManager
        // -------------------------------------------------------------------

        private static void SetupPrizeDropKillZoneAndMatchManager(Scene scene, GameObject mapRoot, int ignoreRaycastLayer)
        {
            Transform killAnchor = FindDescendant(mapRoot.transform, "Anchor_PrizeDropKillZone");
            if (killAnchor != null)
            {
                killAnchor.gameObject.layer = ignoreRaycastLayer;
                BoxCollider trig = killAnchor.GetComponent<BoxCollider>();
                if (trig == null) trig = killAnchor.gameObject.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                // Anchor sits inside Prize_Drop_Chute (Blender Z-up -> local X=width 4.1, local Y=depth 2.8, local Z=height 2.0)
                trig.center = Vector3.zero;
                trig.size = new Vector3(4.15f, 2.85f, 2.20f);

                if (killAnchor.GetComponent<PrizeDropKillZone>() == null)
                {
                    killAnchor.gameObject.AddComponent<PrizeDropKillZone>();
                }
            }

            // Ensure OnlineMatchManager is present and configured to return to Lobby on round end!
            OnlineMatchManager matchMgr = UnityEngine.Object.FindFirstObjectByType<OnlineMatchManager>();
            if (matchMgr == null)
            {
                GameObject go = new GameObject("OnlineMatchManager");
                go.AddComponent<NetworkObject>();
                matchMgr = go.AddComponent<OnlineMatchManager>();
            }
            matchMgr.ConfigureMatchFlow(ringOutHeight: -2.6f, restartDelay: 4.0f, returnToLobby: true);

            // Ensure SpectatorCameraController exists
            if (UnityEngine.Object.FindFirstObjectByType<SpectatorCameraController>() == null)
            {
                GameObject specGo = new GameObject("SpectatorCameraController");
                specGo.AddComponent<SpectatorCameraController>();
            }
        }

        // -------------------------------------------------------------------
        // Conveyor Belt + UV Scroll + ConveyorPropSpawner (max 8 active)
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
            List<Transform> straights = FindAllByPrefix(mapRoot.transform, "Conveyor_Straight_");
            Transform tunnel = FindDescendant(mapRoot.transform, "Conveyor_Tunnel_East");
            Transform spawnerAnchor = FindDescendant(mapRoot.transform, "Anchor_ConveyorSpawner");

            // Create crisp striped rubber conveyor belt material for UV scrolling
            Material beltScrollMat = EnsureConveyorScrollMaterial();

            Bounds beltCombined = new Bounds();
            bool hasBounds = false;

            for (int i = 0; i < straights.Count; i++)
            {
                Transform seg = straights[i];
                Bounds b = GetHierarchyBounds(seg.gameObject);
                if (!hasBounds) { beltCombined = b; hasBounds = true; }
                else beltCombined.Encapsulate(b);

                // Replace rubber material slot with striped scrolling material + add ConveyorUVScroll
                Renderer rend = seg.GetComponent<Renderer>();
                if (rend != null && beltScrollMat != null)
                {
                    Material[] mats = rend.sharedMaterials;
                    int rubberSlot = -1;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] != null && mats[m].name.Contains("RubberDark"))
                        {
                            mats[m] = beltScrollMat;
                            rubberSlot = m;
                            break;
                        }
                    }
                    if (rubberSlot >= 0)
                    {
                        rend.sharedMaterials = mats;
                        ConveyorUVScroll scroller = seg.GetComponent<ConveyorUVScroll>();
                        if (scroller == null) scroller = seg.gameObject.AddComponent<ConveyorUVScroll>();
                        scroller.Configure(rend, rubberSlot, new Vector2(0f, -1f), 1.85f, 0.55f);
                    }
                }
            }

            if (hasBounds)
            {
                // Solid walkable belt deck (top at Y = 0.56)
                CreateSolidBox(
                    "Conveyor_Deck_Collider",
                    new Vector3(beltCombined.center.x, 0.28f, beltCombined.center.z),
                    new Vector3(beltCombined.size.x, 0.56f, 1.44f),
                    colRoot, envLayer, conveyorPhys);

                // Yellow side curbs (keep props cleanly guided until they drop off the +X end into the arena!)
                CreateSolidBox(
                    "Conveyor_SideRail_North",
                    new Vector3(beltCombined.center.x, 0.60f, beltCombined.center.z - 0.78f),
                    new Vector3(beltCombined.size.x, 0.36f, 0.16f),
                    colRoot, envLayer, conveyorPhys);
                CreateSolidBox(
                    "Conveyor_SideRail_South",
                    new Vector3(beltCombined.center.x, 0.60f, beltCombined.center.z + 0.78f),
                    new Vector3(beltCombined.size.x, 0.36f, 0.16f),
                    colRoot, envLayer, conveyorPhys);

                // Trigger zone pushing Rigidbodies cleanly in World +X toward the center-right arena!
                GameObject trigGo = new GameObject("Conveyor_PushTrigger");
                trigGo.transform.SetParent(mechRoot, false);
                trigGo.transform.position = new Vector3(beltCombined.center.x + 0.15f, 0.78f, beltCombined.center.z);
                trigGo.layer = ignoreRaycastLayer;
                BoxCollider bc = trigGo.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(beltCombined.size.x + 0.4f, 0.48f, 1.38f);
                ConveyorBelt belt = trigGo.AddComponent<ConveyorBelt>();
                belt.Configure(Vector3.right, 1.85f, null, Vector2.zero);
            }

            // Tunnel housing colliders (left/right walls + roof so mouth stays open for spawning props!)
            if (tunnel != null)
            {
                Bounds tb = GetHierarchyBounds(tunnel.gameObject);
                CreateSolidBox("Conveyor_Tunnel_Roof", new Vector3(tb.center.x, tb.max.y - 0.18f, tb.center.z), new Vector3(tb.size.x, 0.36f, tb.size.z), colRoot, envLayer, floorPhys: null);
                CreateSolidBox("Conveyor_Tunnel_NorthWall", new Vector3(tb.center.x, tb.center.y, tb.min.z + 0.14f), new Vector3(tb.size.x, tb.size.y, 0.28f), colRoot, envLayer, floorPhys: null);
                CreateSolidBox("Conveyor_Tunnel_SouthWall", new Vector3(tb.center.x, tb.center.y, tb.max.z - 0.14f), new Vector3(tb.size.x, tb.size.y, 0.28f), colRoot, envLayer, floorPhys: null);
            }

            // Wire ConveyorPropSpawner at Anchor_ConveyorSpawner (max 8 active FoamCube & Plush_Prop_*)
            if (spawnerAnchor != null)
            {
                GameObject foamPrefab = EnsureFoamCubeBeltPrefab(grabbableLayer, cratePhys);
                List<GameObject> pool = new List<GameObject>();
                if (foamPrefab != null) pool.Add(foamPrefab);

                string[] prefabNames = { "BeltProp_PlushBear.prefab", "BeltProp_PlushBunny.prefab", "BeltProp_PlushDino.prefab" };
                foreach (string pn in prefabNames)
                {
                    GameObject pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{BeltPropsPrefabDir}/{pn}");
                    if (pf != null) pool.Add(pf);
                }

                ConveyorPropSpawner spawner = spawnerAnchor.GetComponent<ConveyorPropSpawner>();
                if (spawner == null) spawner = spawnerAnchor.gameObject.AddComponent<ConveyorPropSpawner>();
                spawner.Configure(
                    pool.ToArray(),
                    spawnerAnchor,
                    new Vector3(1.55f, 0f, 0f),
                    minInterval: 3.5f,
                    maxInterval: 5.2f,
                    maxActive: 8);
            }
        }

        private static GameObject EnsureFoamCubeBeltPrefab(int grabbableLayer, PhysicsMaterial phys)
        {
            string prefabPath = $"{BeltPropsPrefabDir}/BeltProp_FoamCube.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null) return existing;

            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Props/PlushWorldKit/Props/FoamCube_Soft.fbx");
            if (fbx == null) return null;

            EnsureFolder(BeltPropsPrefabDir);
            GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            PrefabUtility.UnpackPrefabInstance(temp, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            temp.name = "BeltProp_FoamCube";
            temp.layer = grabbableLayer;

            foreach (Collider c in temp.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            BoxCollider bc = temp.AddComponent<BoxCollider>();
            if (phys != null) bc.sharedMaterial = phys;

            Rigidbody rb = temp.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.useGravity = true;

            GrabbableObject grab = temp.AddComponent<GrabbableObject>();
            grab.ApplyWeightPreset(WeightCategory.Light, 1.0f);

            temp.AddComponent<ConveyorSpawnedProp>();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
            UnityEngine.Object.DestroyImmediate(temp);
            return saved;
        }

        private static Material EnsureConveyorScrollMaterial()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            string path = $"{GeneratedMatDir}/Mat_ClawConveyorBelt.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (urpLit != null)
            {
                mat.shader = urpLit;
            }

            Texture2D stripeTex = AssetDatabase.LoadAssetAtPath<Texture2D>(ConveyorStripeTexPath);
            mat.SetColor("_BaseColor", new Color(0.24f, 0.27f, 0.32f, 1f));
            mat.SetFloat("_Smoothness", 0.25f);
            mat.SetFloat("_Metallic", 0.05f);
            if (stripeTex != null)
            {
                if (mat.HasProperty("_BaseMap"))
                {
                    mat.SetTexture("_BaseMap", stripeTex);
                    mat.SetTextureScale("_BaseMap", new Vector2(1f, 3.0f));
                }
                if (mat.HasProperty("_MainTex"))
                {
                    mat.SetTexture("_MainTex", stripeTex);
                    mat.SetTextureScale("_MainTex", new Vector2(1f, 3.0f));
                }
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // -------------------------------------------------------------------
        // Grabbable Physics Props (Coins, Cardboard Boxes, Foam Cubes, Floor Plushies)
        // -------------------------------------------------------------------

        private static int SetupGrabbableArenaProps(GameObject mapRoot, int grabbableLayer, PhysicsMaterial cratePhys)
        {
            int count = 0;
            foreach (Transform tf in mapRoot.GetComponentsInChildren<Transform>(true))
            {
                WeightCategory cat;
                float customMass;
                bool isBeltProp = false;

                if (tf.name.StartsWith("CoinStack_Coin_"))
                {
                    cat = WeightCategory.Light;
                    customMass = 1.4f;
                }
                else if (tf.name.StartsWith("Arena_FoamCube_") || tf.name.StartsWith("Conveyor_FoamCube_") || tf.name == "Conveyor_EndCube_1")
                {
                    cat = WeightCategory.Light;
                    customMass = 1.0f;
                    isBeltProp = tf.name.StartsWith("Conveyor_FoamCube_");
                }
                else if (tf.name.StartsWith("Arena_CardboardBox_") || tf.name == "Conveyor_EndBlock_1")
                {
                    cat = WeightCategory.Medium;
                    customMass = 4.5f;
                }
                else if (tf.name == "WestMound_Plush_13" || tf.name == "WestMound_Plush_16")
                {
                    cat = WeightCategory.Light;
                    customMass = 1.2f;
                }
                else
                {
                    continue;
                }

                tf.gameObject.layer = grabbableLayer;

                BoxCollider bc = tf.GetComponent<BoxCollider>();
                if (bc == null) bc = tf.gameObject.AddComponent<BoxCollider>();
                if (cratePhys != null) bc.sharedMaterial = cratePhys;

                Rigidbody rb = tf.GetComponent<Rigidbody>();
                if (rb == null) rb = tf.gameObject.AddComponent<Rigidbody>();
                rb.isKinematic = false;
                rb.useGravity = true;

                GrabbableObject grab = tf.GetComponent<GrabbableObject>();
                if (grab == null) grab = tf.gameObject.AddComponent<GrabbableObject>();
                grab.ApplyWeightPreset(cat, customMass);

                if (isBeltProp && tf.GetComponent<ConveyorSpawnedProp>() == null)
                {
                    tf.gameObject.AddComponent<ConveyorSpawnedProp>();
                }
                count++;
            }
            return count;
        }

        // -------------------------------------------------------------------
        // World-Space TextMeshPro Signage (Interior + Exterior Arcade Neons)
        // -------------------------------------------------------------------

        private static void SetupWorldSignage(GameObject mapRoot, Transform uiRoot, TMP_FontAsset fontAsset)
        {
            // 1. Sign_ClawHeader ("PLUSH WORLD" / "A MÁQUINA DE GARRA") — sits at (0, 8.60, -8.92), faces +Z
            Transform header = FindDescendant(mapRoot.transform, "Sign_ClawHeader");
            if (header != null)
            {
                Bounds hb = GetHierarchyBounds(header.gameObject);
                // Front face toward arena (+Z -> max.z + 0.03), text faces +Z so Quaternion.Euler(0, 180, 0) looks into arena!
                // Wait: Unity TMP renders readable text facing -localZ (forward = +Z faces away from camera on +Z).
                // Camera inside arena is at +Z looking toward -Z (North wall), so TMP forward must be -Z -> Euler(0, 180, 0)!
                Quaternion faceArenaFromNorth = Quaternion.Euler(0f, 180f, 0f);
                CreateWorldTmp(
                    "TMP_ClawHeader_Title",
                    "PLUSH WORLD",
                    new Vector3(hb.center.x, hb.center.y + 0.34f, hb.max.z + 0.03f),
                    faceArenaFromNorth,
                    new Vector2(4.70f, 0.90f),
                    Hex("#D95638"),
                    3.0f, 6.2f,
                    uiRoot, fontAsset);

                CreateWorldTmp(
                    "TMP_ClawHeader_Subtitle",
                    "A MÁQUINA DE GARRA",
                    new Vector3(hb.center.x, hb.min.y + 0.27f, hb.max.z + 0.03f),
                    faceArenaFromNorth,
                    new Vector2(3.25f, 0.40f),
                    Hex("#2D5680"),
                    1.8f, 3.0f,
                    uiRoot, fontAsset);
            }

            // 2. Sign_PrizeDrop_Neon ("PRIZE DROP / SAÍDA") — sits at (-9.92, 1.42, 6.00), faces +X into arena!
            Transform prizeSign = FindDescendant(mapRoot.transform, "Sign_PrizeDrop_Neon");
            if (prizeSign != null)
            {
                Bounds pb = GetHierarchyBounds(prizeSign.gameObject);
                // Reader is on +X side looking toward -X -> TMP forward must be -X -> Euler(0, -90, 0)!
                CreateWorldTmp(
                    "TMP_PrizeDrop_Neon",
                    "PRIZE DROP\n<size=72%><color=#78F2FF>/ SAÍDA</color></size>",
                    new Vector3(pb.max.x + 0.03f, pb.center.y, pb.center.z),
                    Quaternion.Euler(0f, -90f, 0f),
                    new Vector2(2.65f, 0.92f),
                    Color.white,
                    2.0f, 3.8f,
                    uiRoot, fontAsset);
            }

            // 3. Exterior Arcade Hall Neon Signs (visible through the 4 glass walls!)
            (string objName, string text, Color color)[] extNeons =
            {
                ("Neon_Sign_PRIZES_PREMIOS", "PRIZES / PRÉMIOS", Hex("#FFE866")),
                ("Neon_Sign_PLAY_East", "PLAY", Hex("#E4A8FF")),
                ("Neon_Sign_TOKENS", "TOKENS", Hex("#7AFFA6")),
                ("Neon_Sign_TICKETS_East", "TICKETS", Hex("#3D2200")),
                ("Neon_Sign_WIN", "WIN!", Hex("#1E2850")),
                ("Neon_Sign_HIGH_SCORE", "HIGH SCORE", Hex("#7DF0FF")),
                ("Neon_Sign_PLAY_North", "PLAY", Hex("#E4A8FF")),
                ("Neon_Sign_SPEED", "SPEED", Hex("#FFBE66")),
                ("Neon_Sign_SHOOT", "SHOOT", Hex("#85C8FF")),
                ("Neon_Sign_WELCOME_TO_THE_ARCADE", "<size=52%>WELCOME TO THE</size>\n<color=#FF9944>ARCADE</color>", Hex("#8AF2FF")),
                ("Neon_Sign_SNACKS", "SNACKS", Hex("#FF99D6")),
                ("Neon_Sign_PINBALL_ALLEY", "PINBALL ALLEY", Hex("#E4A8FF")),
                ("Neon_Sign_EXIT_SAIDA", "EXIT / SAÍDA", Hex("#7AFFA6")),
                ("Neon_Sign_HOOPS", "HOOPS", Hex("#7AFFA6")),
                ("Neon_Sign_TICKETS_West", "TICKETS", Hex("#3D2200")),
                ("Neon_Sign_SKEE_BALL", "SKEE-BALL", Hex("#85C8FF")),
            };

            foreach (var (objName, text, col) in extNeons)
            {
                Transform tf = FindDescendant(mapRoot.transform, objName);
                if (tf == null) continue;
                Bounds b = GetHierarchyBounds(tf.gameObject);

                // Determine inward-facing direction toward arena center (0, b.center.y, 0)
                Vector3 toCenter = new Vector3(-b.center.x, 0f, -b.center.z);
                Vector3 inward;
                float width;
                if (Mathf.Abs(b.center.x) > Mathf.Abs(b.center.z))
                {
                    inward = new Vector3(Mathf.Sign(toCenter.x), 0f, 0f);
                    width = b.size.z * 0.84f;
                }
                else
                {
                    inward = new Vector3(0f, 0f, Mathf.Sign(toCenter.z));
                    width = b.size.x * 0.84f;
                }

                Vector3 facePos = b.center + inward * ((Mathf.Abs(inward.x) > 0.5f ? b.extents.x : b.extents.z) + 0.04f);
                // TMP readable front is -forward, so set forward = -inward!
                Quaternion faceRot = Quaternion.LookRotation(-inward, Vector3.up);
                CreateWorldTmp(
                    $"TMP_{objName}",
                    text,
                    facePos,
                    faceRot,
                    new Vector2(Mathf.Max(2.2f, width), Mathf.Max(0.85f, b.size.y * 0.72f)),
                    col,
                    2.0f, 5.2f,
                    uiRoot, fontAsset);
            }
        }

        // -------------------------------------------------------------------
        // Lighting, URP Bloom Volume, & Camera Post-Processing
        // -------------------------------------------------------------------

        private static void SetupLightingAndPostProcessing(Scene scene, Transform lightRoot)
        {
            // Moody darker purple ambient so exterior Arcade Hall feels atmospheric while Claw Machine pops!
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.26f, 0.48f);
            RenderSettings.ambientEquatorColor = new Color(0.24f, 0.19f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.11f, 0.22f);
            RenderSettings.fog = false;

            // 1. Warm Key Directional Light (illuminating the Claw Machine interior cleanly)
            GameObject dirGo = new GameObject("ClawMachine_KeySun");
            dirGo.transform.SetParent(lightRoot, false);
            dirGo.transform.rotation = Quaternion.Euler(52f, -35f, 0f);
            Light dir = dirGo.AddComponent<Light>();
            dir.type = LightType.Directional;
            dir.color = new Color(1.0f, 0.96f, 0.88f);
            dir.intensity = 1.25f;
            dir.shadows = LightShadows.Soft;
            dir.shadowStrength = 0.55f;

            // 2. Bright Warm Overhead Interior Lights (inside the 20m x 18m Claw Machine)
            AddPointLight("Claw_Interior_TopCenter", new Vector3(0f, 8.2f, 0f), new Color(1.0f, 0.96f, 0.88f), 32f, 24f, LightShadows.None, lightRoot);
            AddPointLight("Claw_Interior_EastFill", new Vector3(5.5f, 6.2f, -2.0f), new Color(1.0f, 0.94f, 0.86f), 14f, 16f, LightShadows.None, lightRoot);
            AddPointLight("Claw_Interior_WestFill", new Vector3(-5.5f, 6.2f, 2.5f), new Color(0.92f, 0.95f, 1.0f), 14f, 16f, LightShadows.None, lightRoot);

            // 3. Moody Colored Neon Accent Lights outside in the Arcade Hall (4 sides)
            AddPointLight("Arcade_Glow_EastPrizes", new Vector3(-20.5f, 6.5f, 0f), new Color(1.0f, 0.55f, 0.86f), 26f, 30f, LightShadows.None, lightRoot);
            AddPointLight("Arcade_Glow_NorthAction", new Vector3(0f, 6.5f, -18.5f), new Color(0.62f, 0.52f, 1.0f), 24f, 30f, LightShadows.None, lightRoot);
            AddPointLight("Arcade_Glow_WestGames", new Vector3(20.5f, 6.5f, 0f), new Color(0.45f, 0.82f, 1.0f), 24f, 30f, LightShadows.None, lightRoot);
            AddPointLight("Arcade_Glow_SouthEntry", new Vector3(0f, 6.5f, 18.5f), new Color(0.75f, 0.56f, 1.0f), 22f, 30f, LightShadows.None, lightRoot);

            // 4. URP Global Volume with Bloom + Neutral Tonemapping + Vibrant ColorAdjustments
            //    (Persisting every VolumeComponent sub-asset via AssetDatabase.AddObjectToAsset!)
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile != null)
            {
                AssetDatabase.DeleteAsset(VolumeProfilePath);
            }
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumeProfilePath);

            Bloom bloom = profile.Add<Bloom>(true);
            AssetDatabase.AddObjectToAsset(bloom, profile);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.85f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.90f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.65f;
            bloom.highQualityFiltering.overrideState = true;
            bloom.highQualityFiltering.value = true;

            Tonemapping tonemapping = profile.Add<Tonemapping>(true);
            AssetDatabase.AddObjectToAsset(tonemapping, profile);
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.Neutral;

            ColorAdjustments colorAdj = profile.Add<ColorAdjustments>(true);
            AssetDatabase.AddObjectToAsset(colorAdj, profile);
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = 14f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 8f;

            EditorUtility.SetDirty(bloom);
            EditorUtility.SetDirty(tonemapping);
            EditorUtility.SetDirty(colorAdj);
            EditorUtility.SetDirty(profile);

            GameObject volGo = new GameObject("Global Volume (ClawMachine URP)");
            volGo.layer = 0; // Default layer -> included in Camera volumeLayerMask
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;

            // 5. Ensure Main Camera has URP Post-Processing enabled & HDR active
            UnityEngine.Camera mainCam = UnityEngine.Camera.main ?? UnityEngine.Object.FindFirstObjectByType<UnityEngine.Camera>();
            if (mainCam != null)
            {
                mainCam.backgroundColor = Hex("#1C1530");
                UniversalAdditionalCameraData camData = mainCam.GetComponent<UniversalAdditionalCameraData>();
                if (camData == null) camData = mainCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
                camData.volumeLayerMask = ~0;
                EditorUtility.SetDirty(camData);
            }

            if (UniversalRenderPipeline.asset != null && !UniversalRenderPipeline.asset.supportsHDR)
            {
                UniversalRenderPipeline.asset.supportsHDR = true;
                EditorUtility.SetDirty(UniversalRenderPipeline.asset);
            }
        }

        private static void AddPointLight(string name, Vector3 pos, Color col, float intensity, float range, LightShadows shadows, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows;
        }

        // -------------------------------------------------------------------
        // Helpers
        // -------------------------------------------------------------------

        private static void EnsureFolder(string assetPath)
        {
            string[] parts = assetPath.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{cur}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(cur, parts[i]);
                cur = next;
            }
        }

        private static Transform CreateChild(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject CreateSolidBox(string name, Vector3 center, Vector3 size, Transform parent, int layer, PhysicsMaterial floorPhys)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.layer = layer;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
            if (floorPhys != null) bc.sharedMaterial = floorPhys;
            return go;
        }

        private static void CreateBoxFromMinMax(string name, float minX, float maxX, float minY, float maxY, float minZ, float maxZ, Transform parent, int layer, PhysicsMaterial phys)
        {
            Vector3 center = new Vector3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
            Vector3 size = new Vector3(Mathf.Abs(maxX - minX), Mathf.Abs(maxY - minY), Mathf.Abs(maxZ - minZ));
            CreateSolidBox(name, center, size, parent, layer, phys);
        }

        private static Bounds GetHierarchyBounds(GameObject go)
        {
            Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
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

        private static List<Transform> FindAllByPrefix(Transform root, string prefix)
        {
            List<Transform> list = new List<Transform>();
            foreach (Transform tf in root.GetComponentsInChildren<Transform>(true))
            {
                if (tf.name.StartsWith(prefix)) list.Add(tf);
            }
            return list;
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
            tmp.rectTransform.sizeDelta = rectSize;
            return tmp;
        }

        private static string SanitizeMatName(string raw)
        {
            string s = string.IsNullOrEmpty(raw) ? "Mat_Default" : raw.Replace(" (Instance)", "").Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        private static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
        }

        private static void FinalizeNetworkScene(Scene scene, string scenePath)
        {
            uint hashSeed = 204729u;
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

