#if UNITY_EDITOR
using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlushWorld.Audio;

namespace PlushWorld.Editor.SetupModules
{
    /// <summary>
    /// Configures optimal Unity AudioImporter settings on all 27 PlushWorld SFX WAV files,
    /// builds/populates Resources/PlushAudioCatalog.asset, and attaches UIButtonSound
    /// to menu buttons across MainMenu cleanly and idempotently.
    /// </summary>
    internal static class AudioSetupModule
    {
        private const string SfxRoot = "Assets/Audio/SFX";
        private const string CatalogAssetPath = "Assets/Resources/PlushAudioCatalog.asset";

        public static string IntegrateAudioSystemInternal()
        {
            EnsureFolder("Assets/Resources");
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Configure clean AudioImporter settings for all WAVs in Assets/Audio/SFX
            string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { SfxRoot });
            int configuredCount = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
                if (importer == null) continue;

                bool changed = false;
                if (!importer.forceToMono)
                {
                    importer.forceToMono = true;
                    changed = true;
                }

                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                // DecompressOnLoad + PCM guarantees zero stutter on rapid SFX & zero Vorbis loop-boundary clicks!
                if (settings.loadType != AudioClipLoadType.DecompressOnLoad)
                {
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    changed = true;
                }
                if (settings.compressionFormat != AudioCompressionFormat.PCM)
                {
                    settings.compressionFormat = AudioCompressionFormat.PCM;
                    changed = true;
                }

                if (changed)
                {
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                }
                configuredCount++;
            }

            // 2. Create or update Assets/Resources/PlushAudioCatalog.asset
            PlushAudioCatalog catalog = AssetDatabase.LoadAssetAtPath<PlushAudioCatalog>(CatalogAssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<PlushAudioCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
            }

            catalog.footsteps = new[]
            {
                LoadClip("Player/sfx_footstep_01.wav"),
                LoadClip("Player/sfx_footstep_02.wav"),
                LoadClip("Player/sfx_footstep_03.wav"),
            };
            catalog.jump = LoadClip("Player/sfx_jump.wav");
            catalog.land = LoadClip("Player/sfx_land.wav");
            catalog.roll = LoadClip("Player/sfx_roll.wav");
            catalog.punchSwing = LoadClip("Player/sfx_punch_swing.wav");
            catalog.punchHit = LoadClip("Player/sfx_punch_hit.wav");
            catalog.grab = LoadClip("Player/sfx_grab.wav");
            catalog.throwSfx = LoadClip("Player/sfx_throw.wav");
            catalog.koEliminated = LoadClip("Player/sfx_ko_eliminated.wav");

            catalog.bikeEngineLoop = LoadClip("Vehicles/sfx_bike_engine_loop.wav");
            catalog.kartEngineLoop = LoadClip("Vehicles/sfx_kart_engine_loop.wav");
            catalog.bikeBoost = LoadClip("Vehicles/sfx_bike_boost.wav");
            catalog.bikeBump = LoadClip("Vehicles/sfx_bike_bump.wav");
            catalog.bikeMount = LoadClip("Vehicles/sfx_bike_mount.wav");
            catalog.bikeDriftLoop = LoadClip("Vehicles/sfx_bike_drift_loop.wav");
            catalog.bikeDriftTier = LoadClip("Vehicles/sfx_bike_drift_tier.wav");

            catalog.clawMoveLoop = LoadClip("Gameplay/sfx_claw_move_loop.wav");
            catalog.clawTelegraph = LoadClip("Gameplay/sfx_claw_telegraph.wav");
            catalog.clawDropGrab = LoadClip("Gameplay/sfx_claw_drop_grab.wav");
            catalog.raceCountdownBeep = LoadClip("Gameplay/sfx_race_countdown_beep.wav");
            catalog.raceGo = LoadClip("Gameplay/sfx_race_go.wav");
            catalog.raceBoostPad = LoadClip("Gameplay/sfx_race_boostpad.wav");
            catalog.raceLap = LoadClip("Gameplay/sfx_race_lap.wav");
            catalog.raceFinish = LoadClip("Gameplay/sfx_race_finish.wav");

            catalog.dogSniff = LoadClip("Gameplay/sfx_dog_sniff.wav");
            catalog.dogBarkShort = LoadClip("Gameplay/sfx_dog_bark_short.wav");
            catalog.dogGrowlBarkWind = LoadClip("Gameplay/sfx_dog_growl_bark_wind.wav");
            catalog.dogPawSlam = LoadClip("Gameplay/sfx_dog_paw_slam.wav");
            catalog.dogChomp = LoadClip("Gameplay/sfx_dog_chomp.wav");
            catalog.plushSqueak = LoadClip("Gameplay/sfx_plush_squeak.wav");
            catalog.mudSplash = LoadClip("Gameplay/sfx_mud_splash.wav");
            catalog.waterSplash = LoadClip("Gameplay/sfx_water_splash.wav");

            catalog.uiHover = LoadClip("UI/sfx_ui_hover.wav");
            catalog.uiClick = LoadClip("UI/sfx_ui_click.wav");
            catalog.uiBack = LoadClip("UI/sfx_ui_back.wav");
            catalog.uiEquip = LoadClip("UI/sfx_ui_equip.wav");
            catalog.bannerFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/UI/Fonts/Fredoka-Bold SDF.asset");

            EditorUtility.SetDirty(catalog);

            // 3. Attach UIButtonSound cleanly to all MainMenu buttons
            int wiredButtons = WireUiButtonSoundsInScene(PlushWorldCompleteSetup.MainMenuScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return $"AudioSystem integrated OK | clipsConfigured={configuredCount}, catalogWired=true, mainMenuButtonsWired={wiredButtons}";
        }

        private static int WireUiButtonSoundsInScene(string scenePath)
        {
            if (!File.Exists(scenePath)) return 0;

            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int count = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Button btn in root.GetComponentsInChildren<Button>(true))
                {
                    UIButtonSound sound = btn.GetComponent<UIButtonSound>();
                    if (sound == null) sound = btn.gameObject.AddComponent<UIButtonSound>();

                    string n = btn.gameObject.name;
                    UiSoundKind kind = UiSoundKind.Normal;
                    if (n.IndexOf("Back", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Voltar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Quit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Sair", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        kind = UiSoundKind.Back;
                    }
                    else if (n.IndexOf("Confirm", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             n.IndexOf("Equip", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             n.IndexOf("CharCard", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        kind = UiSoundKind.Equip;
                    }

                    sound.Configure(kind, enableHover: true);
                    count++;
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            return count;
        }

        private static AudioClip LoadClip(string relPath)
        {
            string full = $"{SfxRoot}/{relPath}";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(full);
            if (clip == null)
            {
                Debug.LogWarning($"[AudioSetupModule] Missing AudioClip at {full}");
            }
            return clip;
        }

        private static void EnsureFolder(string assetDir)
        {
            string full = Path.GetFullPath(assetDir);
            if (!Directory.Exists(full)) Directory.CreateDirectory(full);
        }
    }
}
#endif
