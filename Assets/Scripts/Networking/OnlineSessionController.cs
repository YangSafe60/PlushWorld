using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlushWorld.Networking
{
    /// <summary>
    /// Persistent session manager placed alongside NetworkManager.
    /// Enforces up to 8 players via ConnectionApproval, prevents duplicate NetworkManagers
    /// when returning to the lobby, and handles Host scene transitions.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class OnlineSessionController : MonoBehaviour
    {
        public const int MaxPlayers = 8;
        public const string LobbySceneName = "LobbyArena";

        public static readonly (string displayName, string sceneName)[] AvailableMaps =
        {
            ("A Máquina de Garra", "Map_TheClawMachine")
        };

        public static OnlineSessionController Instance { get; private set; }
        public static string LocalPlayerName = "Player1";
        public static int LocalColorIndex = 0;
        public static bool PendingAutoHost = false;
        public static bool IsInLobbyScene => SceneManager.GetActiveScene().name == LobbySceneName;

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

            response.Approved = allow;
            response.CreatePlayerObject = allow;
            response.Pending = false;
            if (!allow)
            {
                response.Reason = $"Sala cheia (máximo {MaxPlayers} jogadores).";
            }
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
