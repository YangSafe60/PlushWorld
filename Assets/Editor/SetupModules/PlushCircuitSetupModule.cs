#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using PlushWorld.Camera;
using PlushWorld.Racing;

namespace PlushWorld.Editor.SetupModules
{
    /// <summary>
    /// Integrates Assets/Models/Maps/Map_PlushCircuit_Final.fbx into Assets/Scenes/Map_PlushCircuit.unity
    /// for Unity URP:
    ///   - Smooth non-convex MeshColliders on Track_Road_Mesh, Start/Finish line, Conveyor Shortcut, and Jump Ramps
    ///   - Solid colliders on Track_Curbs, Track_Barriers, Start/Finish Arch, and Plush_Mountain_Cave_Hero
    ///   - Strictly ZERO Colliders / Rigidbodies on exterior Track_Backdrop decoration for high FPS
    ///   - Warm factory sunlight + colorful interior Point Lights inside Plush_Mountain_Cave + URP Bloom Volume
    ///   - BoxCollider triggers for Anchor_Checkpoint_00..10 (RaceCheckpoint) and Anchor_BoostPad_01..06 (RaceBoostPad)
    ///   - Wired RaceManager (8 grid spawns, 2 laps, traffic lights, cardboard HUD, return to Lobby)
    /// Does NOT alter any of the 5 playable character prefabs or Lobby/ClawMachine physics.
    /// </summary>
    internal static class PlushCircuitSetupModule
    {
        public const string MapScenePath = "Assets/Scenes/Map_PlushCircuit.unity";
        private const string MapFbxPath = "Assets/Models/Maps/Map_PlushCircuit_Final.fbx";
        private const string MiniBikePrefabPath = "Assets/Prefabs/Vehicles/Plush_MiniBike.prefab";
        private const string KartPrefabPath = "Assets/Prefabs/Vehicles/Plush_Kart.prefab";
        private const string GiraSoloPrefabPath = "Assets/Prefabs/Characters/NetworkGira_ActiveRagdoll.prefab";
        private const string GiraMatPath = "Assets/Materials/Gira_URP.mat";
        private const string GeneratedMatDir = "Assets/Materials/PlushCircuitMap";
        private const string VolumeProfilePath = "Assets/Settings/PlushCircuit_VolumeProfile.asset";
        private const string FredokaFontPath = "Assets/UI/Fonts/Fredoka-Bold SDF.asset";
        private const string MiniBikePhysMatPath = "Assets/Physics/MiniBike_PhysMat.asset";

        public static string IntegratePlushCircuitInternal()
        {
            EnsureFolder(GeneratedMatDir);
            EnsureFolder("Assets/Settings");
            EnsureFolder("Assets/Scenes");

            // 1. Configure FBX importer (Scale = 1, clean materials, no auto MeshColliders)
            ConfigureModelImporter(MapFbxPath);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 2. Open or create Assets/Scenes/Map_PlushCircuit.unity
            Scene scene = File.Exists(MapScenePath)
                ? EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 12;
            const int ignoreRaycastLayer = 2;

            PhysicsMaterial trackPhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(MiniBikePhysMatPath)
                ?? AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Physics/FactoryFloor_PhysMat.asset");
            TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FredokaFontPath);

            // 3. Remove legacy objects cleanly for strict idempotency
            RemoveLegacyObjects(scene);

            // 4. Instantiate Map_PlushCircuit_Final.fbx at (0,0,0), Scale=(1,1,1)
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MapFbxPath);
            if (fbxAsset == null)
            {
                throw new FileNotFoundException($"Could not load FBX at {MapFbxPath}");
            }

            GameObject mapRoot = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, scene);
            mapRoot.name = "Map_PlushCircuit_Final";
            mapRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mapRoot.transform.localScale = Vector3.one;

            // Strip any accidentally imported colliders / rigidbodies first
            foreach (Collider c in mapRoot.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (Rigidbody rb in mapRoot.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);

            // 5. Upgrade all track materials cleanly to URP/Lit (HDR Bloom emissives + Gira statue fur material!)
            UpgradeCircuitMaterialsToUrp(mapRoot);

            // 6. Configure optimized colliders + zero-friction PM_SlideWall on barriers & ramp sides!
            //    - Track_Gameplay meshes -> smooth non-convex MeshColliders (road, ramps, curbs, barriers, arch)
            //    - *_VisualRails & Track_VisualDecals -> STRICTLY ZERO Colliders (100% visual!)
            //    - Plush_Mountain_Cave_Hero -> solid MeshCollider w/ PM_SlideWall
            //    - All other Track_Backdrop -> STRICTLY ZERO Colliders/Rigidbodies + no shadow casting for high FPS!
            const string slideWallPath = "Assets/Physics/PM_SlideWall.asset";
            PhysicsMaterial slideWallPhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(slideWallPath);
            if (slideWallPhys == null)
            {
                slideWallPhys = new PhysicsMaterial("PM_SlideWall");
                AssetDatabase.CreateAsset(slideWallPhys, slideWallPath);
            }
            slideWallPhys.dynamicFriction = 0f;
            slideWallPhys.staticFriction = 0f;
            slideWallPhys.bounciness = 0.05f;
            slideWallPhys.frictionCombine = PhysicsMaterialCombine.Minimum;
            slideWallPhys.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(slideWallPhys);

            int gameplayColliderCount = 0;
            Transform gameplayRoot = FindDescendant(mapRoot.transform, "Track_Gameplay");
            if (gameplayRoot != null)
            {
                foreach (MeshFilter mf in gameplayRoot.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    if (mf.gameObject.name.Contains("_VisualRails") || mf.gameObject.name.Contains("_VisualChevrons"))
                        continue;

                    mf.gameObject.layer = envLayer;
                    MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = false;
                    bool useSlideWall = mf.gameObject.name.Contains("Barrier") ||
                                        mf.gameObject.name.Contains("Curb") ||
                                        mf.gameObject.name.Contains("Ramp");
                    mc.sharedMaterial = useSlideWall ? slideWallPhys : trackPhys;
                    gameplayColliderCount++;
                }
            }

            int decalMeshCount = 0;
            Transform decalsRoot = FindDescendant(mapRoot.transform, "Track_VisualDecals");
            if (decalsRoot != null)
            {
                // STRICT RULE: ZERO Colliders / Rigidbodies on Track_VisualDecals (ramp chevrons, boost pads, dashes, start decal)!
                foreach (Collider c in decalsRoot.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (Renderer r in decalsRoot.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    decalMeshCount++;
                }
            }

            int backdropMeshCount = 0;
            Transform backdropRoot = FindDescendant(mapRoot.transform, "Track_Backdrop");
            if (backdropRoot != null)
            {
                foreach (Transform child in backdropRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (child == backdropRoot) continue;
                    // Cave shell needs solid collision so bikes stay safely inside the mountain tunnel
                    if (child.name == "Plush_Mountain_Cave_Hero")
                    {
                        MeshFilter caveMf = child.GetComponent<MeshFilter>();
                        if (caveMf != null && caveMf.sharedMesh != null)
                        {
                            child.gameObject.layer = envLayer;
                            MeshCollider caveMc = child.gameObject.AddComponent<MeshCollider>();
                            caveMc.sharedMesh = caveMf.sharedMesh;
                            caveMc.convex = false;
                            caveMc.sharedMaterial = slideWallPhys;
                            gameplayColliderCount++;
                        }
                        continue;
                    }

                    Renderer r = child.GetComponent<Renderer>();
                    if (r != null)
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        backdropMeshCount++;
                    }
                }
            }

            // 7. Create Runtime Race Systems root (GridSpawns, Checkpoints, Boost Pads, Jump Ramps, Cave Lights, RaceManager)
            GameObject systemsRoot = new GameObject("PlushCircuit_Systems");
            Transform spawnRoot = CreateChild(systemsRoot.transform, "00_GridSpawns");
            Transform cpRoot = CreateChild(systemsRoot.transform, "01_Checkpoints");
            Transform boostRoot = CreateChild(systemsRoot.transform, "02_BoostPads");
            Transform jumpRampRoot = CreateChild(systemsRoot.transform, "03_JumpRamps");
            Transform lightRoot = CreateChild(systemsRoot.transform, "04_Lighting");

            // Helper: Blender track anchors map track forward onto Unity (-anchor.up) in horizontal plane!
            static Quaternion GetTrackForwardRotation(Transform anchor)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(-anchor.up, Vector3.up);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(anchor.forward, Vector3.up);
                if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
                return Quaternion.LookRotation(fwd.normalized, Vector3.up);
            }

            // 8. Wire Anchor_GridSpawn_01..08 as clean Unity Y-up / Z-forward Transforms
            Transform[] gridSpawns = new Transform[8];
            for (int i = 0; i < 8; i++)
            {
                Transform a = FindDescendant(mapRoot.transform, $"Anchor_GridSpawn_{i + 1:D2}");
                if (a == null) continue;
                GameObject spGo = new GameObject($"GridSpawn_{i + 1:D2}");
                spGo.transform.SetParent(spawnRoot, false);
                spGo.transform.SetPositionAndRotation(a.position, GetTrackForwardRotation(a));
                gridSpawns[i] = spGo.transform;
            }

            // 9. Wire Anchor_Checkpoint_00..14 with wide Trigger BoxColliders covering entire 12.6m road width
            List<RaceCheckpoint> orderedCheckpoints = new List<RaceCheckpoint>();
            for (int i = 0; i <= 14; i++)
            {
                Transform anchor = FindDescendant(mapRoot.transform, $"Anchor_Checkpoint_{i:D2}");
                if (anchor == null) continue;

                GameObject cpGo = new GameObject($"Checkpoint_{i:D2}");
                cpGo.layer = ignoreRaycastLayer;
                cpGo.transform.SetParent(cpRoot, false);
                cpGo.transform.SetPositionAndRotation(anchor.position, GetTrackForwardRotation(anchor));

                BoxCollider bc = cpGo.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                // Wide enough to catch the full 12.6m road width & high jumps, while keeping height clean around the crossover!
                bc.size = new Vector3(17.5f, 4.4f, 3.6f);
                bc.center = new Vector3(0f, 1.8f, 0f);

                RaceCheckpoint cp = cpGo.AddComponent<RaceCheckpoint>();
                cp.Configure(i);
                orderedCheckpoints.Add(cp);
            }

            // 10. Wire Anchor_BoostPad_01..06 with Trigger BoxColliders + RaceBoostPad
            int boostPadCount = 0;
            for (int i = 1; i <= 6; i++)
            {
                Transform anchor = FindDescendant(mapRoot.transform, $"Anchor_BoostPad_{i:D2}");
                if (anchor == null) continue;

                GameObject bpGo = new GameObject($"BoostPad_Trigger_{i:D2}");
                bpGo.layer = ignoreRaycastLayer;
                bpGo.transform.SetParent(boostRoot, false);
                bpGo.transform.SetPositionAndRotation(anchor.position, GetTrackForwardRotation(anchor));

                BoxCollider bc = bpGo.AddComponent<BoxCollider>();
                bc.isTrigger = true;
                bc.size = new Vector3(6.4f, 3.2f, 6.4f);
                bc.center = new Vector3(0f, 0.8f, 0f);

                bpGo.AddComponent<RaceBoostPad>();
                boostPadCount++;
            }

            // 10b. Wire Anchor_RampLaunch_01..03 with arcade Mario-Kart Jump Ramp launch triggers!
            int jumpRampCount = 0;
            for (int i = 1; i <= 3; i++)
            {
                Transform anchor = FindDescendant(mapRoot.transform, $"Anchor_RampLaunch_{i:D2}");
                if (anchor == null) continue;

                GameObject jrGo = new GameObject($"JumpRamp_Launch_{i:D2}");
                jrGo.layer = ignoreRaycastLayer;
                jrGo.transform.SetParent(jumpRampRoot, false);
                jrGo.transform.SetPositionAndRotation(anchor.position, GetTrackForwardRotation(anchor));

                BoxCollider jbc = jrGo.AddComponent<BoxCollider>();
                jbc.isTrigger = true;
                jbc.size = new Vector3(10.5f, 3.8f, 4.4f);
                jbc.center = new Vector3(0f, 0.9f, 0f);

                RaceJumpRamp jr = jrGo.AddComponent<RaceJumpRamp>();
                // All 3 smooth zero-bump ramps (#1 East, #2 Grand Crossover Jump, #3 SW Downhill) get juicy Mario-Kart flight arcs!
                if (i == 2) jr.Configure(4.0f, 6.8f); // Grand Mario Circuit 2 Crossover Jump!
                else jr.Configure(3.2f, 6.2f);
                jumpRampCount++;
            }

            // 11. Warm Factory Sunlight + Cozy Cave Interior Point Lights + URP Bloom Global Volume
            SetupLightingAndVolume(scene, lightRoot, orderedCheckpoints);

            // 12. Wire RaceManager component
            Transform archTf = FindDescendant(mapRoot.transform, "Race_StartFinish_Arch");
            Renderer archRenderer = archTf != null ? archTf.GetComponentInChildren<Renderer>(true) : null;

            GameObject bikePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MiniBikePrefabPath);
            GameObject kartPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KartPrefabPath)
                ?? LobbySetupModule.BuildOrUpdateKartPrefab(fontAsset, ignoreRaycastLayer);
            GameObject soloGiraPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GiraSoloPrefabPath);
            Sprite cardboardSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/UI_Panel_CardboardFrame.png");
            Sprite creamSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Sprites/UI_Panel_CreamStitched.png");

            RaceManager raceMgr = systemsRoot.AddComponent<RaceManager>();
            raceMgr.ConfigureTrackReferences(
                bikePrefab,
                soloGiraPrefab,
                gridSpawns,
                orderedCheckpoints.ToArray(),
                archRenderer,
                fontAsset,
                cardboardSprite,
                creamSprite,
                kartPrefab);

            // 13. Frame Main Camera cleanly overlooking the Start/Finish straight & Plush Mountain Cave
            SetupRaceMainCamera(scene, gridSpawns, orderedCheckpoints);

            // 14. Save scene cleanly
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MapScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            int nonCaveBackdropCols = 0;
            if (backdropRoot != null)
            {
                foreach (Collider c in backdropRoot.GetComponentsInChildren<Collider>(true))
                {
                    if (c.gameObject.name != "Plush_Mountain_Cave_Hero") nonCaveBackdropCols++;
                }
            }

            int decalsCols = decalsRoot != null ? decalsRoot.GetComponentsInChildren<Collider>(true).Length : 0;
            return $"Map_PlushCircuit integrated OK | gameplayCols={gameplayColliderCount}, checkpoints={orderedCheckpoints.Count}, boostPads={boostPadCount}, jumpRamps={jumpRampCount}, decalMeshes={decalMeshCount}, decalCols={decalsCols}, backdropMeshes={backdropMeshCount}, backdropExtraCols={nonCaveBackdropCols}";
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
            if (changed) importer.SaveAndReimport();
        }

        private static void RemoveLegacyObjects(Scene scene)
        {
            HashSet<string> removeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Map_PlushCircuit_Final",
                "PlushCircuit_Systems",
                "Directional Light",
                "Global Volume",
                "Global Volume (PlushCircuit URP)",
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

        private static void UpgradeCircuitMaterialsToUrp(GameObject root)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            Material giraUrpMat = AssetDatabase.LoadAssetAtPath<Material>(GiraMatPath);
            Dictionary<string, Material> cache = new Dictionary<string, Material>();

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                // Apply authentic fur-textured Gira_URP material directly to the Giant Gira Mascot Statue!
                if (r.gameObject.name.Contains("Giant_Gira_Statue") && giraUrpMat != null)
                {
                    Material[] gMats = new Material[r.sharedMaterials.Length];
                    for (int k = 0; k < gMats.Length; k++) gMats[k] = giraUrpMat;
                    r.sharedMaterials = gMats;
                    continue;
                }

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
                        urpMat = GetOrCreateUrpCopy(src, cleanName, urpLit);
                        cache[cleanName] = urpMat;
                    }
                    updated[i] = urpMat;
                }
                r.sharedMaterials = updated;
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
            baseCol.a = 1f;
            float metallic = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f;
            float smoothness = src.HasProperty("_Smoothness") ? src.GetFloat("_Smoothness") : 0.38f;
            if (src.HasProperty("_Glossiness")) smoothness = src.GetFloat("_Glossiness");

            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_ZWrite", 1f);
            mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetColor("_BaseColor", baseCol);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", Mathf.Clamp(smoothness, 0.14f, 0.85f));
            mat.renderQueue = 2000;

            // Vivid HDR Bloom emissives for Boost Pads, Traffic Lights, Cave Crystals & String Lights!
            if (cleanName.Contains("Boost_CyanGlow"))
            {
                ApplyEmission(mat, new Color(0.18f, 0.88f, 1.0f, 1f), 3.6f);
            }
            else if (cleanName.Contains("Boost_YellowGlow"))
            {
                ApplyEmission(mat, new Color(1.0f, 0.86f, 0.20f, 1f), 3.4f);
            }
            else if (cleanName.Contains("GlowWarm"))
            {
                ApplyEmission(mat, new Color(1.0f, 0.90f, 0.62f, 1f), 3.2f);
            }
            else if (cleanName.Contains("GlowRed"))
            {
                ApplyEmission(mat, new Color(1.0f, 0.22f, 0.18f, 1f), 3.6f);
            }
            else if (cleanName.Contains("GlowGreen"))
            {
                ApplyEmission(mat, new Color(0.22f, 0.94f, 0.36f, 1f), 3.6f);
            }
            else if (cleanName.Contains("CaveGlow_Pink"))
            {
                ApplyEmission(mat, new Color(1.0f, 0.42f, 0.78f, 1f), 3.4f);
            }
            else if (cleanName.Contains("CaveGlow_Purple"))
            {
                ApplyEmission(mat, new Color(0.68f, 0.44f, 1.0f, 1f), 3.2f);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ApplyEmission(Material mat, Color col, float intensity)
        {
            mat.SetColor("_BaseColor", col);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", col * intensity);
        }

        private static void SetupLightingAndVolume(Scene scene, Transform lightRoot, List<RaceCheckpoint> checkpoints)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.76f, 0.84f, 0.94f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.70f, 0.68f, 0.64f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.46f, 0.48f, 0.54f, 1f);
            RenderSettings.fog = false;

            // Warm cheerful factory sunlight
            GameObject sunGo = new GameObject("PlushCircuit_KeySun");
            sunGo.transform.SetParent(lightRoot, false);
            sunGo.transform.rotation = Quaternion.Euler(48f, -34f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.95f, 0.86f, 1f);
            sun.intensity = 1.40f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.42f;

            // Magical warm + pastel Point Lights inside the Plush Mountain Cave (Checkpoints 03 -> 04 -> 05)!
            Color[] caveLightColors =
            {
                new Color(1.0f, 0.88f, 0.64f, 1f),
                new Color(0.45f, 0.90f, 1.0f, 1f),
                new Color(1.0f, 0.68f, 0.86f, 1f),
                new Color(1.0f, 0.90f, 0.66f, 1f),
                new Color(0.76f, 0.64f, 1.0f, 1f),
            };

            if (checkpoints.Count >= 12)
            {
                // Curved NW Plush Mountain Cave spans roughly checkpoints 08 -> 09 -> 10 in the 15-CP figure-8 layout!
                Vector3 pIn = checkpoints[8].transform.position;
                Vector3 pMid = checkpoints[9].transform.position;
                Vector3 pOut = checkpoints[10].transform.position;
                Vector3[] cavePts =
                {
                    pIn + Vector3.up * 4.6f,
                    Vector3.Lerp(pIn, pMid, 0.5f) + Vector3.up * 5.0f,
                    pMid + Vector3.up * 5.4f,
                    Vector3.Lerp(pMid, pOut, 0.5f) + Vector3.up * 5.0f,
                    pOut + Vector3.up * 4.6f,
                };

                for (int i = 0; i < cavePts.Length; i++)
                {
                    GameObject lGo = new GameObject($"CaveInterior_Light_{i + 1}");
                    lGo.transform.SetParent(lightRoot, false);
                    lGo.transform.position = cavePts[i];
                    Light pt = lGo.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = caveLightColors[i % caveLightColors.Length];
                    pt.range = 34f;
                    pt.intensity = 34f;
                    pt.shadows = LightShadows.None;
                }
            }

            // URP Global Volume with Bloom + ACES Tonemapping
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 0.85f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.55f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.65f;

            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;
            EditorUtility.SetDirty(profile);

            GameObject volGo = new GameObject("Global Volume (PlushCircuit URP)");
            volGo.transform.SetParent(lightRoot, false);
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
            _ = scene;
        }

        private static void SetupRaceMainCamera(Scene scene, Transform[] gridSpawns, List<RaceCheckpoint> checkpoints)
        {
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null) cam = UnityEngine.Object.FindFirstObjectByType<UnityEngine.Camera>();
            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera", typeof(UnityEngine.Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                cam = camGo.GetComponent<UnityEngine.Camera>();
            }

            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.35f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.64f, 0.78f, 0.94f, 1f);

            UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (camData == null) camData = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            if (cam.GetComponent<ThirdPersonPlushCamera>() == null)
            {
                cam.gameObject.AddComponent<ThirdPersonPlushCamera>();
            }

            // Hero framing showing Start/Finish arch, track, and Plush Mountain Cave in background!
            if (checkpoints.Count > 0)
            {
                Transform startCp = checkpoints[0].transform;
                cam.transform.position = startCp.position - startCp.forward * 17f + Vector3.up * 5.2f;
                cam.transform.LookAt(startCp.position + startCp.forward * 8f + Vector3.up * 2.4f, Vector3.up);
            }
            _ = scene;
            _ = gridSpawns;
        }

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

        private static Transform FindDescendant(Transform root, string exactName)
        {
            foreach (Transform tf in root.GetComponentsInChildren<Transform>(true))
            {
                if (tf.name == exactName) return tf;
            }
            return null;
        }

        private static string SanitizeMatName(string raw)
        {
            string s = string.IsNullOrEmpty(raw) ? "Mat_Default" : raw.Replace(" (Instance)", "").Trim();
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }
    }
}
#endif
