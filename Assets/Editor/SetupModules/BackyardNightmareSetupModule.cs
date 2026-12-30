#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using Unity.Netcode.Components;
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
    /// Integrates Assets/Models/Maps/Map_BackyardNightmare_Final.fbx, the 2 articulated Dog FBX
    /// assets (Backyard_DogHead.fbx, Backyard_DogPaw.fbx), and the 5 interactive physics props
    /// into Assets/Scenes/Map_BackyardNightmare.unity for Unity URP:
    ///   - Golden Hour late-afternoon lighting + URP Bloom/ToneMapping Global Volume
    ///   - Table_Tilt_Root grouping tabletop, lateral benches, dog bowl & picnic basket for Sudden Death tilting
    ///   - Precise solid colliders on Arena_Gameplay, ZERO colliders on Backyard_Backdrop & Track_VisualDecals
    ///   - Networked GrabbableObject prefabs in Assets/Prefabs/Props/ (TupperwareLid, RubberBone, Kibble, KetchupBottle, PlasticCup)
    ///   - Server-authoritative BackyardDogController + BackyardMudKillZone + WaterBowlSoakZone
    ///   - Clean 16:9 MapPreview_BackyardNightmare.png capture for the Lobby Map Selector
    /// </summary>
    internal static class BackyardNightmareSetupModule
    {
        public const string MapScenePath = "Assets/Scenes/Map_BackyardNightmare.unity";
        public const string PreviewTexPath = "Assets/Textures/UI/MapPreviews/MapPreview_BackyardNightmare.png";

        private const string MapFbxPath = "Assets/Models/Maps/Map_BackyardNightmare_Final.fbx";
        private const string DogHeadFbxPath = "Assets/Models/Props/Backyard_DogHead.fbx";
        private const string DogPawFbxPath = "Assets/Models/Props/Backyard_DogPaw.fbx";
        private const string GinghamTexPath = "Assets/Textures/Props/Tex_PicnicGingham.png";
        private const string GeneratedMatDir = "Assets/Materials/BackyardNightmare";
        private const string PropsPrefabDir = "Assets/Prefabs/Props";
        private const string VolumeProfilePath = "Assets/Settings/BackyardNightmare_VolumeProfile.asset";

        public static string IntegrateBackyardNightmareInternal()
        {
            EnsureFolder(GeneratedMatDir);
            EnsureFolder(PropsPrefabDir);
            EnsureFolder("Assets/Settings");
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Textures/UI/MapPreviews");

            // 1. Configure FBX importers (Scale = 1, clean materials, no auto colliders)
            string[] fbxPaths =
            {
                MapFbxPath,
                DogHeadFbxPath,
                DogPawFbxPath,
                "Assets/Models/Props/Prop_TupperwareLid.fbx",
                "Assets/Models/Props/Prop_RubberBone.fbx",
                "Assets/Models/Props/Prop_Kibble.fbx",
                "Assets/Models/Props/Prop_KetchupBottle.fbx",
                "Assets/Models/Props/Prop_PlasticCup.fbx",
            };
            foreach (string p in fbxPaths) ConfigureModelImporter(p);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 2. Build/Update the 5 networked GrabbableObject prop prefabs in Assets/Prefabs/Props/
            int envLayer = LayerMask.NameToLayer("Environment");
            if (envLayer < 0) envLayer = 12;
            int grabbableLayer = LayerMask.NameToLayer("Grabbable");
            if (grabbableLayer < 0) grabbableLayer = 13;
            const int ignoreRaycastLayer = 2;

            PhysicsMaterial floorPhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Physics/FactoryFloor_PhysMat.asset");
            PhysicsMaterial propPhys = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>("Assets/Physics/CardboardBox_PhysMat.asset");

            Dictionary<BackyardPropKind, GameObject> propPrefabs = BuildBackyardPropPrefabs(grabbableLayer, propPhys);

            // 3. Open or create Assets/Scenes/Map_BackyardNightmare.unity
            Scene scene = File.Exists(MapScenePath)
                ? EditorSceneManager.OpenScene(MapScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            RemoveLegacyObjects(scene);

            // 4. Instantiate Map_BackyardNightmare_Final.fbx at (0,0,0), Scale = (1,1,1)
            GameObject mapFbx = AssetDatabase.LoadAssetAtPath<GameObject>(MapFbxPath);
            if (mapFbx == null) throw new FileNotFoundException($"Could not load FBX at {MapFbxPath}");

            GameObject mapRoot = (GameObject)PrefabUtility.InstantiatePrefab(mapFbx, scene);
            mapRoot.name = "Map_BackyardNightmare_Final";
            mapRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mapRoot.transform.localScale = Vector3.one;
            PrefabUtility.UnpackPrefabInstance(mapRoot, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            foreach (Collider c in mapRoot.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (Rigidbody rb in mapRoot.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.DestroyImmediate(rb);

            // 5. Upgrade all materials cleanly to URP/Lit (Gingham tablecloth, translucent blue water, glossy mud, wood)
            UpgradeBackyardMaterialsToUrp(mapRoot);

            // 6. Create Table_Tilt_Root at picnic table center (0, 1.5, 0) and reparent tabletop, benches, bowl, basket & tablecloth
            GameObject tableTiltGo = new GameObject("Table_Tilt_Root");
            tableTiltGo.transform.SetParent(mapRoot.transform, false);
            tableTiltGo.transform.position = new Vector3(0f, 1.5f, 0f);
            tableTiltGo.transform.rotation = Quaternion.identity;

            string[] tiltableNames =
            {
                "PicnicTable_Main",
                "PicnicTable_Bench_North",
                "PicnicTable_Bench_South",
                "Prop_DogBowl",
                "Prop_PicnicBasket",
                "PicnicTable_Tablecloth",
                "Bowl_Water_Surface"
            };
            foreach (string tn in tiltableNames)
            {
                Transform tf = FindDescendant(mapRoot.transform, tn);
                if (tf != null) tf.SetParent(tableTiltGo.transform, true);
            }

            // 7. Colliders:
            //    - Solid MeshColliders on PicnicTable_Main, Benches, Prop_DogBowl, Prop_PicnicBasket
            //    - ZERO colliders on Backyard_Backdrop & PicnicTable_Tablecloth
            //    - Trigger collider + WaterBowlSoakZone on Bowl_Water_Surface
            int solidColliderCount = 0;
            string[] solidArenaNames = { "PicnicTable_Main", "PicnicTable_Bench_North", "PicnicTable_Bench_South", "Prop_DogBowl", "Prop_PicnicBasket" };
            foreach (string sn in solidArenaNames)
            {
                Transform tf = FindDescendant(mapRoot.transform, sn);
                if (tf == null) continue;
                foreach (MeshFilter mf in tf.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    mf.gameObject.layer = envLayer;
                    MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = false;
                    mc.sharedMaterial = floorPhys;
                    solidColliderCount++;
                }
            }

            // WaterBowlSoakZone trigger on Bowl_Water_Surface
            Transform waterTf = FindDescendant(mapRoot.transform, "Bowl_Water_Surface");
            if (waterTf != null)
            {
                waterTf.gameObject.layer = ignoreRaycastLayer;
                BoxCollider waterTrig = waterTf.gameObject.AddComponent<BoxCollider>();
                waterTrig.isTrigger = true;
                waterTrig.size = new Vector3(2.2f, 0.75f, 2.2f);
                waterTrig.center = new Vector3(0f, 0.10f, 0f);
                waterTf.gameObject.AddComponent<WaterBowlSoakZone>();
            }

            // Disable shadow casting & ensure strictly 0 colliders on Backyard_Backdrop
            int backdropMeshCount = 0;
            string[] backdropNames = { "Backyard_GrassGround", "Backyard_MudPuddle", "Backyard_Fence", "Backyard_Doghouse", "Backyard_GardenHose", "Backyard_FoliageAndFlowers" };
            foreach (string bn in backdropNames)
            {
                Transform btf = FindDescendant(mapRoot.transform, bn);
                if (btf == null) continue;
                foreach (Collider c in btf.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                foreach (Renderer r in btf.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    backdropMeshCount++;
                }
            }

            // 8. Runtime Systems container
            GameObject systemsRoot = new GameObject("BackyardNightmare_Systems");
            Transform mechRoot = CreateChild(systemsRoot.transform, "01_Mechanisms");
            Transform propsRoot = CreateChild(systemsRoot.transform, "02_InteractiveProps");
            Transform lightRoot = CreateChild(systemsRoot.transform, "03_Lighting");

            // 9. Spawn Points Registry (Anchor_PlayerSpawn_01..08)
            int spawnCount = SetupPlayerSpawnRegistry(mapRoot, mechRoot);

            // 10. Mud Kill Zone (Anchor_MudKillZone) + OnlineMatchManager + SpectatorCameraController
            SetupMudKillZoneAndMatchManager(scene, mapRoot, ignoreRaycastLayer);

            // 11. Instantiate Giant Dog Head & Paw + BackyardDogController
            SetupGiantDogController(mapRoot, mechRoot, tableTiltGo.transform);

            // 12. Spawn all 5 interactive props at Anchor_PropSpawn_* (including 9 kibbles near the bowl!)
            int spawnedProps = SpawnInitialPropsOnTable(mapRoot, propsRoot, propPrefabs);

            // 13. Golden Hour Late-Afternoon Lighting + URP Post-Processing Volume
            SetupGoldenHourLighting(scene, lightRoot);

            // 14. Frame Main Camera overlooking the picnic table & capture 16:9 MapPreview_BackyardNightmare.png
            SetupMainCamera(scene);
            CaptureMapPreviewPng(scene, PreviewTexPath);

            // 15. Save scene cleanly
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MapScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            return $"Map_BackyardNightmare integrated OK | solidCols={solidColliderCount}, spawns={spawnCount}, props={spawnedProps}, backdropMeshes={backdropMeshCount}, preview={PreviewTexPath}";
        }

        private static Dictionary<BackyardPropKind, GameObject> BuildBackyardPropPrefabs(int grabbableLayer, PhysicsMaterial propPhys)
        {
            var result = new Dictionary<BackyardPropKind, GameObject>();

            var specs = new (BackyardPropKind kind, string fbxName, WeightCategory weight, float mass, bool isSphere, bool customCom, Vector3 com)[]
            {
                (BackyardPropKind.TupperwareLid, "Prop_TupperwareLid", WeightCategory.Light,  1.5f, false, false, Vector3.zero),
                (BackyardPropKind.RubberBone,    "Prop_RubberBone",    WeightCategory.Heavy, 18.0f, false, false, Vector3.zero),
                (BackyardPropKind.Kibble,        "Prop_Kibble",        WeightCategory.Light,  0.5f, true,  false, Vector3.zero),
                (BackyardPropKind.KetchupBottle, "Prop_KetchupBottle", WeightCategory.Medium, 5.0f, false, true,  new Vector3(0f, 0.14f, 0f)),
                (BackyardPropKind.PlasticCup,    "Prop_PlasticCup",    WeightCategory.Medium, 4.0f, false, true,  new Vector3(0f, 0.10f, 0f)),
            };

            foreach (var s in specs)
            {
                string fbxPath = $"Assets/Models/Props/{s.fbxName}.fbx";
                string prefabPath = $"{PropsPrefabDir}/{s.fbxName}.prefab";
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbx == null)
                {
                    Debug.LogWarning($"[BackyardSetup] Missing prop FBX: {fbxPath}");
                    continue;
                }

                GameObject temp = new GameObject(s.fbxName);
                temp.layer = grabbableLayer;
                temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                temp.transform.localScale = Vector3.one;

                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                visual.name = "Visual";
                visual.transform.SetParent(temp.transform, false);

                foreach (Transform t in temp.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = grabbableLayer;
                foreach (Collider c in temp.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                UpgradeBackyardMaterialsToUrp(temp);

                // Clean primitive collider directly on root (satisfies GrabbableObject [RequireComponent(Collider)] & rock-solid Ragdoll physics!)
                if (s.isSphere)
                {
                    SphereCollider sc = temp.AddComponent<SphereCollider>();
                    sc.radius = 0.18f;
                    sc.sharedMaterial = propPhys;
                }
                else
                {
                    BoxCollider bc = temp.AddComponent<BoxCollider>();
                    Renderer rend = temp.GetComponentInChildren<Renderer>(true);
                    if (rend != null)
                    {
                        Bounds wb = rend.bounds;
                        bc.center = temp.transform.InverseTransformPoint(wb.center);
                        bc.size = wb.size;
                    }
                    bc.sharedMaterial = propPhys;
                }

                Rigidbody rb = temp.AddComponent<Rigidbody>();
                rb.mass = s.mass;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

                GrabbableObject grabbable = temp.AddComponent<GrabbableObject>();
                grabbable.ApplyWeightPreset(s.weight, s.mass);

                BackyardPropBehavior behav = temp.AddComponent<BackyardPropBehavior>();
                behav.Configure(s.kind, s.customCom, s.com);

                // Network sync components for Online (UGS Relay) & LAN
                temp.AddComponent<NetworkObject>();
                temp.AddComponent<NetworkTransform>();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
                UnityEngine.Object.DestroyImmediate(temp);
                result[s.kind] = saved;
            }

            return result;
        }

        private static int SpawnInitialPropsOnTable(GameObject mapRoot, Transform propsRoot, Dictionary<BackyardPropKind, GameObject> prefabs)
        {
            int count = 0;
            foreach (Transform t in mapRoot.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Anchor_PropSpawn_")) continue;

                BackyardPropKind kind;
                if (t.name.Contains("Bone")) kind = BackyardPropKind.RubberBone;
                else if (t.name.Contains("Lid")) kind = BackyardPropKind.TupperwareLid;
                else if (t.name.Contains("Ketchup")) kind = BackyardPropKind.KetchupBottle;
                else if (t.name.Contains("Cup")) kind = BackyardPropKind.PlasticCup;
                else if (t.name.Contains("Kibble")) kind = BackyardPropKind.Kibble;
                else continue;

                if (!prefabs.TryGetValue(kind, out GameObject pref) || pref == null) continue;
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pref);
                inst.name = $"{pref.name}_{count + 1:D2}";
                inst.transform.SetParent(propsRoot, false);
                inst.transform.SetPositionAndRotation(t.position, Quaternion.Euler(0f, (count * 47f) % 360f, 0f));
                count++;
            }

            // Scatter 4 extra kibbles near the Dog Bowl on the 24x12m tabletop so 9 kibbles total roll around!
            if (prefabs.TryGetValue(BackyardPropKind.Kibble, out GameObject kibblePref) && kibblePref != null)
            {
                Vector3[] extraKibbles =
                {
                    new Vector3(-6.2f, 3.12f,  0.6f),
                    new Vector3(-7.4f, 3.12f,  2.4f),
                    new Vector3(-7.0f, 3.12f, -2.6f),
                    new Vector3(-5.8f, 3.12f, -0.8f),
                };
                for (int i = 0; i < extraKibbles.Length; i++)
                {
                    GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(kibblePref);
                    inst.name = $"Prop_Kibble_Extra_{i + 1:D2}";
                    inst.transform.SetParent(propsRoot, false);
                    inst.transform.SetPositionAndRotation(extraKibbles[i], Quaternion.Euler(0f, i * 75f, 0f));
                    count++;
                }
            }

            return count;
        }

        private static void SetupGiantDogController(GameObject mapRoot, Transform mechRoot, Transform tableTiltRoot)
        {
            Transform watchPos = FindDescendant(mapRoot.transform, "Anchor_DogWatchPos");
            Transform lungeL = FindDescendant(mapRoot.transform, "Anchor_DogLunge_Left");
            Transform lungeC = FindDescendant(mapRoot.transform, "Anchor_DogLunge_Center");
            Transform lungeR = FindDescendant(mapRoot.transform, "Anchor_DogLunge_Right");

            GameObject dogCtrlGo = new GameObject("BackyardDog_Controller");
            dogCtrlGo.transform.SetParent(mechRoot, false);
            dogCtrlGo.AddComponent<NetworkObject>();

            Transform headRoot = null;
            GameObject headFbx = AssetDatabase.LoadAssetAtPath<GameObject>(DogHeadFbxPath);
            if (headFbx != null)
            {
                GameObject headWrapper = new GameObject("Backyard_DogHead");
                headWrapper.transform.SetParent(dogCtrlGo.transform, false);
                headWrapper.transform.position = watchPos != null
                    ? new Vector3(watchPos.position.x, 0f, watchPos.position.z)
                    : new Vector3(0f, 0f, -12.6f);
                Vector3 toTable = new Vector3(0f, 3.0f, 0f) - headWrapper.transform.position;
                toTable.y = 0f;
                headWrapper.transform.rotation = toTable.sqrMagnitude > 0.01f
                    ? Quaternion.LookRotation(toTable.normalized, Vector3.up)
                    : Quaternion.identity;

                GameObject headInst = (GameObject)PrefabUtility.InstantiatePrefab(headFbx);
                PrefabUtility.UnpackPrefabInstance(headInst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                headInst.name = "DogHead_Model";
                headInst.transform.SetParent(headWrapper.transform, false);
                headInst.transform.localPosition = Vector3.zero;
                headInst.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                headInst.transform.localScale = Vector3.one;

                foreach (Collider c in headWrapper.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                UpgradeBackyardMaterialsToUrp(headWrapper);
                headRoot = headWrapper.transform;
            }

            Transform pawRoot = null;
            GameObject pawFbx = AssetDatabase.LoadAssetAtPath<GameObject>(DogPawFbxPath);
            if (pawFbx != null)
            {
                GameObject pawWrapper = new GameObject("Backyard_DogPaw");
                pawWrapper.transform.SetParent(dogCtrlGo.transform, false);
                pawWrapper.transform.position = new Vector3(0f, 16f, -10f);

                GameObject pawInst = (GameObject)PrefabUtility.InstantiatePrefab(pawFbx);
                PrefabUtility.UnpackPrefabInstance(pawInst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                pawInst.name = "DogPaw_Model";
                pawInst.transform.SetParent(pawWrapper.transform, false);
                pawInst.transform.localPosition = Vector3.zero;
                pawInst.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                pawInst.transform.localScale = Vector3.one;

                foreach (Collider c in pawWrapper.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                UpgradeBackyardMaterialsToUrp(pawWrapper);
                pawRoot = pawWrapper.transform;
            }

            BackyardDogController ctrl = dogCtrlGo.AddComponent<BackyardDogController>();
            ctrl.ConfigureReferences(headRoot, pawRoot, tableTiltRoot, watchPos, lungeL, lungeC, lungeR);
        }

        private static int SetupPlayerSpawnRegistry(GameObject mapRoot, Transform mechRoot)
        {
            List<Transform> spawns = new List<Transform>();
            for (int i = 1; i <= 8; i++)
            {
                Transform a = FindDescendant(mapRoot.transform, $"Anchor_PlayerSpawn_{i:D2}");
                if (a == null) continue;
                GameObject sp = new GameObject($"PlayerSpawn_{i:D2}");
                sp.transform.SetParent(mechRoot, false);
                Vector3 toCenter = new Vector3(-a.position.x, 0f, -a.position.z);
                Quaternion rot = toCenter.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCenter.normalized, Vector3.up) : Quaternion.identity;
                sp.transform.SetPositionAndRotation(a.position, rot);
                spawns.Add(sp.transform);
            }

            GameObject regGo = new GameObject("MapSpawnPointRegistry");
            regGo.transform.SetParent(mechRoot, false);
            MapSpawnPointRegistry reg = regGo.AddComponent<MapSpawnPointRegistry>();
            reg.Configure(spawns.ToArray(), new Vector3(0f, 3.2f, 0f), 0.12f);
            return spawns.Count;
        }

        private static void SetupMudKillZoneAndMatchManager(Scene scene, GameObject mapRoot, int ignoreRaycastLayer)
        {
            Transform mudAnchor = FindDescendant(mapRoot.transform, "Anchor_MudKillZone");
            Vector3 mudPos = mudAnchor != null ? mudAnchor.position : new Vector3(0f, 0.15f, 0f);

            GameObject kzGo = new GameObject("Backyard_MudKillZone");
            kzGo.layer = ignoreRaycastLayer;
            kzGo.transform.position = mudPos;
            BoxCollider bc = kzGo.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            // Wide kill zone covering the entire expanded backyard floor beneath the 24x12m table & benches
            bc.size = new Vector3(68f, 1.2f, 58f);
            bc.center = new Vector3(0f, -0.35f, 0f);
            kzGo.AddComponent<BackyardMudKillZone>();

            OnlineMatchManager matchMgr = UnityEngine.Object.FindFirstObjectByType<OnlineMatchManager>();
            if (matchMgr == null)
            {
                GameObject mmGo = new GameObject("OnlineMatchManager");
                mmGo.AddComponent<NetworkObject>();
                matchMgr = mmGo.AddComponent<OnlineMatchManager>();
            }
            else if (matchMgr.GetComponent<NetworkObject>() == null)
            {
                matchMgr.gameObject.AddComponent<NetworkObject>();
            }
            matchMgr.ConfigureMatchFlow(-4.0f, 3.0f, returnToLobby: true);
            if (UnityEngine.Object.FindFirstObjectByType<SpectatorCameraController>() == null)
            {
                GameObject specGo = new GameObject("SpectatorCameraController");
                specGo.AddComponent<SpectatorCameraController>();
            }
        }

        private static void SetupGoldenHourLighting(Scene scene, Transform lightRoot)
        {
            // Warm late-afternoon Golden Hour Directional Sun
            GameObject sunGo = new GameObject("GoldenHour_Sun");
            sunGo.transform.SetParent(lightRoot, false);
            sunGo.transform.rotation = Quaternion.Euler(28f, -38f, 0f);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.00f, 0.84f, 0.58f, 1f);
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.65f;

            // Soft sky fill from opposite direction
            GameObject fillGo = new GameObject("GoldenHour_SkyFill");
            fillGo.transform.SetParent(lightRoot, false);
            fillGo.transform.rotation = Quaternion.Euler(42f, 145f, 0f);
            Light fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.62f, 0.78f, 1.00f, 1f);
            fill.intensity = 0.48f;
            fill.shadows = LightShadows.None;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.68f, 0.78f, 0.96f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.98f, 0.78f, 0.58f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.48f, 0.32f, 1f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.96f, 0.82f, 0.66f, 1f);
            RenderSettings.fogStartDistance = 42f;
            RenderSettings.fogEndDistance = 115f;

            // Subtle URP Post-Processing Volume (Bloom + ACES Tonemapping + Warm Color Adjustments)
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }
            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.28f);

            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.active = true;
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out ColorAdjustments colAdj)) colAdj = profile.Add<ColorAdjustments>(true);
            colAdj.active = true;
            colAdj.postExposure.Override(0.08f);
            colAdj.saturation.Override(10f);

            EditorUtility.SetDirty(profile);

            GameObject volGo = new GameObject("GlobalVolume_GoldenHour");
            volGo.transform.SetParent(lightRoot, false);
            Volume vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.profile = profile;
        }

        private static void SetupMainCamera(Scene scene)
        {
            UnityEngine.Camera cam = UnityEngine.Camera.main ?? UnityEngine.Object.FindFirstObjectByType<UnityEngine.Camera>();
            if (cam == null)
            {
                GameObject camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                cam = camGo.AddComponent<UnityEngine.Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.95f, 0.78f, 0.56f, 1f);
            cam.fieldOfView = 46f;
            cam.nearClipPlane = 0.30f;
            // Frame cleanly from the South/front (+Z) looking North (-Z) across the 24x12m table toward the grounded Giant Dog & Doghouse!
            cam.transform.position = new Vector3(17.5f, 13.8f, 21.5f);
            cam.transform.LookAt(new Vector3(-0.5f, 3.6f, -1.8f));

            UniversalAdditionalCameraData urpCam = cam.GetComponent<UniversalAdditionalCameraData>() ?? cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
        }

        private static void CaptureMapPreviewPng(Scene scene, string outAssetPath)
        {
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null) return;

            const int w = 1280;
            const int h = 720;
            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = cam.targetTexture;
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.GetFullPath(outAssetPath), tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }

            AssetDatabase.ImportAsset(outAssetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter ti = AssetImporter.GetAtPath(outAssetPath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
        }

        private static void UpgradeBackyardMaterialsToUrp(GameObject root)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            Texture2D ginghamTex = AssetDatabase.LoadAssetAtPath<Texture2D>(GinghamTexPath);
            Dictionary<string, Material> cache = new Dictionary<string, Material>();

            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] shared = r.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;

                Material[] updated = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    Material src = shared[i];
                    if (src == null) continue;
                    string cleanName = src.name.Replace(" (Instance)", "").Trim();
                    if (!cache.TryGetValue(cleanName, out Material urpMat))
                    {
                        string matPath = $"{GeneratedMatDir}/{cleanName}.mat";
                        urpMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        if (urpMat == null)
                        {
                            urpMat = new Material(urpLit);
                            AssetDatabase.CreateAsset(urpMat, matPath);
                        }
                        else if (urpMat.shader != urpLit)
                        {
                            urpMat.shader = urpLit;
                        }

                        Color col = src.HasProperty("_BaseColor")
                            ? src.GetColor("_BaseColor")
                            : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                        float met = src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f;
                        float smooth = src.HasProperty("_Smoothness") ? src.GetFloat("_Smoothness") : 0.42f;

                        bool isWater = cleanName.Contains("Water");
                        bool isTablecloth = cleanName.Contains("Tablecloth");
                        bool isMud = cleanName.Contains("MudPuddle");

                        if (isTablecloth && ginghamTex != null)
                        {
                            col = Color.white;
                            urpMat.SetTexture("_BaseMap", ginghamTex);
                            urpMat.SetTextureScale("_BaseMap", new Vector2(3.5f, 3.5f));
                            smooth = 0.20f;
                        }
                        else if (isWater)
                        {
                            col = new Color(0.22f, 0.74f, 0.97f, 0.72f);
                            smooth = 0.88f;
                            urpMat.SetFloat("_Surface", 1f);
                            urpMat.SetFloat("_Blend", 0f);
                            urpMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                            urpMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                            urpMat.SetFloat("_ZWrite", 0f);
                            urpMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                            urpMat.renderQueue = 3000;
                        }
                        else
                        {
                            col.a = 1f;
                            urpMat.SetFloat("_Surface", 0f);
                            urpMat.SetFloat("_ZWrite", 1f);
                            urpMat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                            urpMat.renderQueue = 2000;
                            if (isMud) smooth = 0.72f;
                        }

                        urpMat.SetColor("_BaseColor", col);
                        urpMat.SetFloat("_Metallic", met);
                        urpMat.SetFloat("_Smoothness", Mathf.Clamp(smooth, 0.14f, 0.92f));
                        EditorUtility.SetDirty(urpMat);
                        cache[cleanName] = urpMat;
                    }
                    updated[i] = urpMat;
                }
                r.sharedMaterials = updated;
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
            if (changed) importer.SaveAndReimport();
        }

        private static void RemoveLegacyObjects(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.GetComponent<UnityEngine.Camera>() != null) continue;
                if (root.GetComponent<OnlineMatchManager>() != null) continue;
                if (root.GetComponent<SpectatorCameraController>() != null) continue;
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Transform CreateChild(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Transform FindDescendant(Transform root, string targetName)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == targetName) return t;
            }
            return null;
        }

        private static void EnsureFolder(string assetFolder)
        {
            string full = Path.GetFullPath(assetFolder);
            if (!Directory.Exists(full)) Directory.CreateDirectory(full);
        }
    }
}
#endif
