#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PlushWorld.Editor
{
    /// <summary>
    /// Unified idempotent master setup entry point for the complete PlushWorld game.
    /// Exposes the single menu item: PlushWorld > Setup Complete Game.
    ///
    /// Executes sequentially:
    ///   1. Characters (5 playable plushies: Gira, Bento, Dino, Pipoca, Tico + Vestiário icons)
    ///   2. MainMenu scene (Menu_Workshop_Final.fbx, URP lighting/volume, cameras, 3D showcase, 5 UI screens, UGS/LAN Lobbys, 3-tab Options w/ Keybinds & Gamepad)
    ///   3. Lobby scene (Lobby_Factory_Final.fbx, colliders, fan, conveyor, claws, foam pit, shelf, grab, stations, single Plush_MiniBike + single Plush_Kart, Wall Code/Mode board, ESC Pause Menu)
    ///   4. Map_TheClawMachine scene (Map_TheClawMachine_Final.fbx, open chute, ClawMachineController, PrizeDropKillZone)
    ///   5. Map_BackyardNightmare scene (Map_BackyardNightmare_Final.fbx, 24x12m table, Dog V3 AI, 5 props, MudKillZone, WaterBowlSoakZone, PlushBannerHUD)
    ///   6. Map_PlushCircuit scene (Map_PlushCircuit_Final.fbx, 2-lap race, F1 grid, Plush_MiniBike & Plush_Kart, checkpoints, boost pads, PlushBannerHUD)
    ///   6. Build Settings (registers strictly 0: MainMenu, 1: LobbyArena, 2: Map_TheClawMachine, 3: Map_PlushCircuit)
    /// </summary>
    public static class PlushWorldCompleteSetup
    {
        public const string MainMenuScenePath = "Assets/Scenes/MainMenu.unity";
        public const string LobbyScenePath = "Assets/Scenes/Lobby.unity";
        public const string ClawMachineScenePath = "Assets/Scenes/Map_TheClawMachine.unity";
        public const string BackyardNightmareScenePath = "Assets/Scenes/Map_BackyardNightmare.unity";
        public const string PlushCircuitScenePath = "Assets/Scenes/Map_PlushCircuit.unity";

        [MenuItem("PlushWorld/Setup Complete Game")]
        public static void SetupCompleteGameMenu()
        {
            string report = SetupCompleteGameInternal();
            Debug.Log("[PlushWorldCompleteSetup] " + report);
        }

        public static string SetupCompleteGameInternal()
        {
            if (EditorApplication.isPlaying)
            {
                throw new InvalidOperationException("Stop Play Mode before running PlushWorld > Setup Complete Game.");
            }

            try
            {
                EditorUtility.DisplayProgressBar("PlushWorld Complete Setup", "1/6 Validando os 5 personagens jogáveis e ícones...", 0.10f);
                SetupModules.CharactersSetupModule.IntegrateAllCharacters();

                EditorUtility.DisplayProgressBar("PlushWorld Complete Setup", "2/6 Configurando cena MainMenu (Oficina 3D + UI)...", 0.26f);
                SetupModules.MainMenuSetupModule.IntegrateMainMenuInternal();

                EditorUtility.DisplayProgressBar("PlushWorld Complete Setup", "3/6 Configurando cena LobbyArena (Fábrica + Mota + Seletor)...", 0.44f);
                SetupModules.LobbySetupModule.IntegrateLobbyInternal();

                EditorUtility.DisplayProgressBar("PlushWorld Complete Setup", "4/8 Configurando cena Map_TheClawMachine (Garra + Arcada)...", 0.50f);
                SetupModules.ClawMachineSetupModule.IntegrateClawMachineInternal();

                EditorUtility.DisplayProgressBar("PlushWorld Complete Setup", "5/8 Configurando cena Map_BackyardNightmare (Pesadelo do Quintal)...", 0.65f);
                SetupModules.BackyardNightmareSetupModule.IntegrateBackyardNightmareInternal();

                EditorUtility.DisplayProgressBar("PlushWorld Complete Setup", "6/8 Configurando cena Map_PlushCircuit (Corrida 2 Voltas)...", 0.78f);
                SetupModules.PlushCircuitSetupModule.IntegratePlushCircuitInternal();

                EditorUtility.DisplayProgressBar("PlushWorld Complete Setup", "7/8 Configurando sistema de Áudio & Catálogo SFX...", 0.88f);
                SetupModules.AudioSetupModule.IntegrateAudioSystemInternal();

                EditorUtility.DisplayProgressBar("PlushWorld Complete Setup", "8/8 Atualizando Build Settings (5 cenas finais)...", 0.96f);
                ConfigureFinalBuildSettings();

                // Leave MainMenu open cleanly
                if (File.Exists(MainMenuScenePath))
                {
                    EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);
                }
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                return "Setup Complete Game concluído com sucesso! (5 personagens, MainMenu, LobbyArena, Map_TheClawMachine, Map_PlushCircuit e Build Settings 0..3 configurados de forma idempotente.)";
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        public static void ConfigureFinalBuildSettings()
        {
            string[] orderedFinalScenes =
            {
                MainMenuScenePath,
                LobbyScenePath,
                ClawMachineScenePath,
                BackyardNightmareScenePath,
                PlushCircuitScenePath
            };

            var scenes = new EditorBuildSettingsScene[orderedFinalScenes.Length];
            for (int i = 0; i < orderedFinalScenes.Length; i++)
            {
                if (!File.Exists(orderedFinalScenes[i]))
                {
                    throw new FileNotFoundException($"Cena final obrigatória não encontrada: {orderedFinalScenes[i]}");
                }
                scenes[i] = new EditorBuildSettingsScene(orderedFinalScenes[i], true);
            }

            EditorBuildSettings.scenes = scenes;
        }
    }
}
#endif
