using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using PlushWorld.Core;
using PlushWorld.Ragdoll;

namespace PlushWorld.Networking
{
    public enum MapCategory
    {
        ArenaCombat,
        Race
    }

    /// <summary>
    /// Persistent session manager placed alongside NetworkManager.
    /// Enforces up to 8 players via ConnectionApproval, prevents duplicate NetworkManagers
    /// when returning to the lobby, and handles Host scene transitions.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class OnlineSessionController : MonoBehaviour
    {
        public const int MaxPlayers = 8;
        public const string LobbySceneName = "Lobby";

        public static readonly (string displayName, string sceneName, MapCategory category, string categoryLabel, string description)[] AvailableMaps =
        {
            (
                "A Máquina de Garra",
                "Map_TheClawMachine",
                MapCategory.ArenaCombat,
                "ARENA / COMBATE",
                "Desvia-te da garra gigante e empurra os rivais para o poço!"
            ),
            (
                "O Pesadelo do Quintal",
                "Map_BackyardNightmare",
                MapCategory.ArenaCombat,
                "ARENA / COMBATE",
                "Sobrevive na mesa de piquenique enquanto o cão gigante tenta apanhar-te!"
            ),
            (
                "Circuito da Fábrica de Peluches",
                "Map_PlushCircuit",
                MapCategory.Race,
                "CORRIDA",
                "2 voltas de mota ou kart com saltos, turbos e a Caverna de Peluche!"
            )
        };

        public const string SelectedVehiclePrefKey = "SelectedVehicle";

        public static OnlineSessionController Instance { get; private set; }
        public static string LocalPlayerName = "Player1";
        public static int LocalColorIndex = 0;
        public static int LocalCharacterIndex = 0;
        public static int LocalVehicleIndex = 0;
        public static bool PendingAutoHost = false;
        public static bool IsInLobbyScene => SceneManager.GetActiveScene().name == LobbySceneName;

        public static int GetSavedVehicleIndex()
        {
            int idx = Mathf.Clamp(PlayerPrefs.GetInt(SelectedVehiclePrefKey, 0), 0, 1);
            LocalVehicleIndex = idx;
            return idx;
        }

        public static void SaveVehicleIndex(int vehicleIndex)
        {
            int clamped = Mathf.Clamp(vehicleIndex, 0, 1);
            LocalVehicleIndex = clamped;
            PlayerPrefs.SetInt(SelectedVehiclePrefKey, clamped);
            PlayerPrefs.Save();
        }

        private readonly Dictionary<ulong, int> _serverClientCharacters = new Dictionary<ulong, int>();
        private NetworkManager _networkManager;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            SessionLaunchConfig.GetSavedPlayerName();
            GetSavedVehicleIndex();

            _networkManager = GetComponent<NetworkManager>();
            if (_networkManager != null)
            {
                _networkManager.NetworkConfig.ConnectionApproval = true;
                _networkManager.ConnectionApprovalCallback = HandleConnectionApproval;
            }
        }

        private void OnApplicationQuit()
        {
            if (_networkManager != null && _networkManager.IsListening)
            {
                _networkManager.Shutdown();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                if (_networkManager != null && _networkManager.ConnectionApprovalCallback == HandleConnectionApproval)
                {
                    _networkManager.ConnectionApprovalCallback = null;
                }
                Instance = null;
            }
        }

        private void HandleConnectionApproval(
            NetworkManager.ConnectionApprovalRequest request,
            NetworkManager.ConnectionApprovalResponse response)
        {
            int currentCount = _networkManager != null ? _networkManager.ConnectedClientsList.Count : 0;
            bool allow = currentCount < MaxPlayers;

            bool isHostPcInPhoneParty = GameSessionConfig.IsPhonePartyMode && request.ClientNetworkId == NetworkManager.ServerClientId;
            response.Approved = allow;
            response.CreatePlayerObject = allow && !isHostPcInPhoneParty;
            response.Pending = false;
            if (!allow)
            {
                response.Reason = $"Sala cheia (máximo {MaxPlayers} jogadores).";
            }
        }

        public int GetServerCharacterIndex(ulong clientId)
        {
            return _serverClientCharacters.TryGetValue(clientId, out int idx) ? idx : 0;
        }

        /// <summary>
        /// Server-authoritative live character swap. Replaces the client's NetworkObject PlayerObject
        /// with the chosen animal prefab from PlushCharacterCatalog while preserving slot, name, color,
        /// wins, ready state, world position, and facing yaw across all clients and scene transitions
        /// (including loading Map_TheClawMachine).
        /// </summary>
        public NetworkPlushPlayer ServerSwapPlayerCharacter(NetworkPlushPlayer currentPlayer, int characterIndex)
        {
            if (_networkManager == null || !_networkManager.IsServer || currentPlayer == null) return null;

            PlushCharacterCatalog catalog = PlushCharacterCatalog.LoadDefault();
            if (catalog == null || catalog.Count == 0)
            {
                Debug.LogWarning("[OnlineSessionController] PlushCharacterCatalog not found in Resources.");
                return currentPlayer;
            }

            int count = catalog.Count;
            int targetIdx = ((characterIndex % count) + count) % count;
            ulong ownerId = currentPlayer.OwnerClientId;
            _serverClientCharacters[ownerId] = targetIdx;

            if (currentPlayer.CharacterIndex.Value == targetIdx)
            {
                return currentPlayer;
            }

            PlushCharacterCatalog.CharacterEntry entry = catalog.GetEntry(targetIdx);
            if (entry == null || entry.networkPrefab == null)
            {
                Debug.LogWarning($"[OnlineSessionController] Missing networkPrefab for character index {targetIdx}.");
                return currentPlayer;
            }

            // Capture live state & position so the player swaps seamlessly in place in front of the Vestiário
            int preservedSlot = currentPlayer.PlayerSlot.Value;
            string preservedName = currentPlayer.DisplayName;
            int preservedColor = currentPlayer.ColorIndex.Value;
            int preservedWins = currentPlayer.Wins.Value;
            bool preservedReady = currentPlayer.IsReady.Value;
            int preservedVehicle = currentPlayer.VehicleIndex.Value;

            Vector3 spawnPos = currentPlayer.transform.position;
            float spawnYaw = currentPlayer.transform.eulerAngles.y;
            if (currentPlayer.TryGetComponent(out ActiveRagdollController oldRagdoll))
            {
                spawnYaw = oldRagdoll.CurrentFacingYaw;
                if (oldRagdoll.HipsRb != null)
                {
                    Vector3 hp = oldRagdoll.HipsRb.position;
                    spawnPos = new Vector3(hp.x, Mathf.Max(0.10f, hp.y - 0.20f), hp.z);
                }
            }

            // Despawn old player object before spawning replacement as PlayerObject
            NetworkObject oldNetObj = currentPlayer.NetworkObject;
            if (oldNetObj != null && oldNetObj.IsSpawned)
            {
                oldNetObj.Despawn(destroy: true);
            }
            else
            {
                Destroy(currentPlayer.gameObject);
            }

            GameObject newGo = Instantiate(entry.networkPrefab, spawnPos, Quaternion.Euler(0f, spawnYaw, 0f));
            NetworkPlushPlayer newPlayer = newGo.GetComponent<NetworkPlushPlayer>();
            NetworkObject newNetObj = newGo.GetComponent<NetworkObject>();
            if (newPlayer != null)
            {
                newPlayer.SetPreservedSwapState(
                    preservedSlot,
                    preservedName,
                    preservedColor,
                    targetIdx,
                    preservedWins,
                    preservedReady,
                    spawnPos,
                    spawnYaw,
                    preservedVehicle);
            }

            if (newNetObj != null)
            {
                newNetObj.SpawnAsPlayerObject(ownerId, destroyWithScene: false);
            }

            return newPlayer;
        }

        public void StartMatch(int mapIndex)
        {
            if (_networkManager == null || !_networkManager.IsServer) return;
            if (AvailableMaps.Length == 0) return;

            int idx = Mathf.Clamp(mapIndex, 0, AvailableMaps.Length - 1);
            string targetScene = AvailableMaps[idx].sceneName;
            _networkManager.SceneManager.LoadScene(targetScene, LoadSceneMode.Single);
        }

        public void ReturnToLobby()
        {
            if (_networkManager == null || !_networkManager.IsServer) return;
            _networkManager.SceneManager.LoadScene(LobbySceneName, LoadSceneMode.Single);
        }
    }
}
