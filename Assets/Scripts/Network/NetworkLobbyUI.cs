using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Networking.Transport.Relay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using PlushWorld.Core;
using PlushWorld.Input;
using PlushWorld.Lobby;
using PlushWorld.UI;

namespace PlushWorld.Networking
{
    /// <summary>
    /// Direct-entry Lobby & In-Game HUD (ZERO blocking connection popups!).
    /// Uses a 1-frame Coroutine after entering LobbyArena so NetworkManager & UnityTransport
    /// finish initializing cleanly before calling StartHost() or StartClient() (with automatic
    /// fallback to StartHost() if a Client target does not answer, guaranteeing the player
    /// NEVER gets stuck at LOBBY 0/8!).
    /// </summary>
    public class NetworkLobbyUI : MonoBehaviour
    {
        [SerializeField] private ushort defaultPort = 7777;

        private string _statusMessage = string.Empty;
        private Coroutine _autoStartRoutine;
        private int _lastReportedPlayerCount = -1;
        private int _lastReportedMapIdx = -1;

        private readonly List<Rect> _interactiveUiRects = new List<Rect>();

        private GUIStyle _labelStyle;
        private GUIStyle _bannerStyle;
        private GUIStyle _hintStyle;

        private void Awake()
        {
            SessionLaunchConfig.GetSavedPlayerName();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void Start()
        {
            ScheduleAutoLaunchIfInLobby();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            PlushInputHandler.BlockMouseGameplayInput = false;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "MainMenu")
            {
                EnsureLobbyPauseMenuExists();
            }
            if (scene.name == OnlineSessionController.LobbySceneName)
            {
                ScheduleAutoLaunchIfInLobby();
            }
        }

        private void ScheduleAutoLaunchIfInLobby()
        {
            if (!OnlineSessionController.IsInLobbyScene) return;
            EnsureLobbyPauseMenuExists();
            if (_autoStartRoutine != null)
            {
                StopCoroutine(_autoStartRoutine);
            }
            _autoStartRoutine = StartCoroutine(AutoStartSessionRoutine());
        }

        private static void EnsureLobbyPauseMenuExists()
        {
            if (LobbyPauseMenu.Instance != null) return;
            if (FindFirstObjectByType<LobbyPauseMenu>() != null) return;
            GameObject go = new GameObject("LobbyPauseMenu");
            go.AddComponent<LobbyPauseMenu>();
        }

        private IEnumerator AutoStartSessionRoutine()
        {
            // Wait 1 frame so NetworkManager, UnityTransport & OnlineSessionController finish Awake/Start
            yield return null;

            float waitGuard = 0f;
            while (waitGuard < 2.0f)
            {
                NetworkManager nmCheck = NetworkManager.Singleton;
                if (nmCheck != null && !nmCheck.ShutdownInProgress) break;
                waitGuard += Time.unscaledDeltaTime;
                yield return null;
            }

            NetworkManager nm = NetworkManager.Singleton;
            if (nm == null || !OnlineSessionController.IsInLobbyScene)
            {
                _autoStartRoutine = null;
                yield break;
            }

            // Guarantee PlayerPrefab is always set (fallback from PlushCharacterCatalog if missing)
            EnsurePlayerPrefabAssigned(nm);
            SessionLaunchConfig.GetSavedPlayerName();

            if (!nm.IsListening)
            {
                if (SessionLaunchConfig.TransportMode == SessionTransportMode.Relay)
                {
                    if (SessionLaunchConfig.LaunchMode == SessionLaunchMode.Client)
                    {
                        _statusMessage = $"A ligar à sala online ({SessionLaunchConfig.RelayJoinCode})...";
                        bool ok = StartAsRelayClient(nm);
                        if (ok)
                        {
                            float elapsed = 0f;
                            while (elapsed < 8.0f && nm != null && nm.IsClient && !nm.IsConnectedClient)
                            {
                                elapsed += Time.unscaledDeltaTime;
                                yield return null;
                            }
                            if (nm != null && !nm.IsConnectedClient)
                            {
                                _statusMessage = "Não foi possível ligar ao Host online. Volta ao Menu e tenta novamente.";
                            }
                        }
                    }
                    else
                    {
                        _statusMessage = "A iniciar Host online (Relay)...";
                        StartAsRelayHost(nm);
                    }
                }
                else if (SessionLaunchConfig.LaunchMode == SessionLaunchMode.Client)
                {
                    _statusMessage = $"A ligar em LAN a {SessionLaunchConfig.TargetIp}:{SessionLaunchConfig.TargetPort}...";
                    bool startedClient = StartAsClient(nm, SessionLaunchConfig.TargetIp, SessionLaunchConfig.TargetPort);

                    if (startedClient)
                    {
                        float elapsed = 0f;
                        while (elapsed < 5.0f && nm != null && nm.IsClient && !nm.IsConnectedClient)
                        {
                            elapsed += Time.unscaledDeltaTime;
                            yield return null;
                        }
                        if (nm != null && !nm.IsConnectedClient)
                        {
                            _statusMessage = $"Sem resposta do Host LAN {SessionLaunchConfig.TargetIp}:{SessionLaunchConfig.TargetPort}.";
                        }
                    }
                }
                else
                {
                    // Local / LAN Host (also default fallback if LobbyArena is opened directly in Editor!)
                    StartAsHost(nm, SessionLaunchConfig.TargetPort);
                }
            }

            SessionLaunchConfig.PendingAutoLaunch = false;
            OnlineSessionController.PendingAutoHost = false;
            PlushInputHandler.BlockMouseGameplayInput = false;
            _autoStartRoutine = null;
        }

        private static void EnsurePlayerPrefabAssigned(NetworkManager nm)
        {
            if (nm == null || nm.NetworkConfig == null) return;

            PlushCharacterCatalog catalog = PlushCharacterCatalog.LoadDefault();
            if (catalog != null && catalog.Count > 0)
            {
                int idx = Mathf.Clamp(OnlineSessionController.LocalCharacterIndex, 0, catalog.Count - 1);
                var entry = catalog.GetEntry(idx);
                if (entry != null && entry.networkPrefab != null)
                {
                    nm.NetworkConfig.PlayerPrefab = entry.networkPrefab;
                    return;
                }
            }

            if (nm.NetworkConfig.PlayerPrefab == null && catalog != null && catalog.Count > 0)
            {
                var fallback = catalog.GetEntry(0);
                if (fallback != null && fallback.networkPrefab != null)
                {
                    nm.NetworkConfig.PlayerPrefab = fallback.networkPrefab;
                }
            }
        }

        private void Update()
        {
            UpdateMouseUiBlock();
        }

        private void UpdateMouseUiBlock()
        {
            if (LobbyPauseMenu.IsOpen || LobbyWardrobeZone.IsAnyOpen)
            {
                PlushInputHandler.BlockMouseGameplayInput = true;
                return;
            }

            if (Mouse.current == null)
            {
                PlushInputHandler.BlockMouseGameplayInput = false;
                return;
            }

            Vector2 mouseScreen = Mouse.current.position.ReadValue();
            Vector2 guiPos = new Vector2(mouseScreen.x, Screen.height - mouseScreen.y);

            bool overUi = false;
            for (int i = 0; i < _interactiveUiRects.Count; i++)
            {
                if (_interactiveUiRects[i].Contains(guiPos))
                {
                    overUi = true;
                    break;
                }
            }

            PlushInputHandler.BlockMouseGameplayInput = overUi;
        }

        private void EnsureStyles()
        {
            if (_labelStyle != null) return;

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                normal = { textColor = Color.white }
            };

            _bannerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 1f, 1f, 0.92f) }
            };
        }

        private void OnGUI()
        {
            // Never draw Lobby/Match HUD while inside MainMenu!
            if (SceneManager.GetActiveScene().name == "MainMenu") return;

            EnsureStyles();
            if (Event.current != null && Event.current.type == EventType.Layout)
            {
                _interactiveUiRects.Clear();
            }

            NetworkManager nm = NetworkManager.Singleton;
            // Only treat as connected once Server is live OR Client handshake completed!
            bool connected = nm != null && (nm.IsServer || nm.IsConnectedClient);

            if (!connected)
            {
                DrawConnectingBar(nm);
                return;
            }

            List<NetworkPlushPlayer> players = new List<NetworkPlushPlayer>(FindObjectsByType<NetworkPlushPlayer>(FindObjectsSortMode.None));
            players.Sort((a, b) => a.PlayerSlot.Value.CompareTo(b.PlayerSlot.Value));

            if (OnlineSessionController.IsInLobbyScene)
            {
                DrawPlayableLobbyUI(nm, players);
            }
            else
            {
                DrawMatchArenaHUD(nm, players);
            }
        }

        private void RegisterUiRect(Rect rect)
        {
            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                _interactiveUiRects.Add(rect);
            }
        }

        private void DrawConnectingBar(NetworkManager nm)
        {
            string msg = string.IsNullOrEmpty(_statusMessage)
                ? "A iniciar sessão no Lobby..."
                : _statusMessage;
            PlushBannerHUD.ShowBanner("A LIGAR...", msg, PlushBannerType.Info, 0.6f);
        }

        private void DrawPlayableLobbyUI(NetworkManager nm, List<NetworkPlushPlayer> players)
        {
            LobbyCoordinator coordinator = FindFirstObjectByType<LobbyCoordinator>();
            LobbyHostButton hostButton = FindFirstObjectByType<LobbyHostButton>();

            // Keep UGS Lobby & LAN Broadcast metadata (map + player count) up-to-date while hosting!
            if (nm.IsServer && OnlineMultiplayerManager.Instance != null)
            {
                int mapIdx = coordinator != null ? coordinator.SelectedMapIndex.Value : 0;
                if (players.Count != _lastReportedPlayerCount || mapIdx != _lastReportedMapIdx)
                {
                    _lastReportedPlayerCount = players.Count;
                    _lastReportedMapIdx = mapIdx;
                    int safeIdx = OnlineSessionController.AvailableMaps.Length > 0
                        ? Mathf.Clamp(mapIdx, 0, OnlineSessionController.AvailableMaps.Length - 1)
                        : 0;
                    string mapTitle = OnlineSessionController.AvailableMaps.Length > 0
                        ? OnlineSessionController.AvailableMaps[safeIdx].displayName
                        : "A Máquina de Garra";
                    OnlineMultiplayerManager.Instance.NotifyHostRoomStateUpdated(mapTitle, Mathf.Max(1, players.Count));
                }
            }

            if (hostButton != null && hostButton.IsCountdownActive.Value)
            {
                int mapIdxActive = coordinator != null ? coordinator.SelectedMapIndex.Value : 0;
                string activeMapName = OnlineSessionController.AvailableMaps[Mathf.Clamp(mapIdxActive, 0, OnlineSessionController.AvailableMaps.Length - 1)].displayName;
                int secs = Mathf.Max(1, Mathf.CeilToInt(hostButton.CountdownRemaining.Value));
                PlushBannerHUD.ShowBanner(
                    $"A INICIAR {activeMapName.ToUpperInvariant()}",
                    $"em {secs}...",
                    PlushBannerType.Countdown,
                    1.25f);
            }

            // Note: Top-left dark Lobby bar, COPIAR button, and fixed Menu button are intentionally removed.
            // Session code/mode (CÓDIGO: XXXXXX / MODO: LAN / MODO: LOCAL) is displayed live on the Lobby wall board,
            // and the stitched-cardboard Pause Menu is opened exclusively via ESC (LobbyPauseMenu).
        }

        private void DrawMatchArenaHUD(NetworkManager nm, List<NetworkPlushPlayer> players)
        {
            // Keep screen 100% clean during gameplay (no top-left HOST bar, no top-right wins box, no controls footer).
            // Pause / Return to Lobby / Exit to Menu are accessed exclusively via ESC (LobbyPauseMenu).
            OnlineMatchManager matchManager = FindFirstObjectByType<OnlineMatchManager>();
            if (matchManager != null && matchManager.IsRoundOver.Value)
            {
                string winner = matchManager.WinnerMessage.Value.ToString();
                int secondsLeft = Mathf.Max(1, Mathf.CeilToInt(matchManager.RestartCountdown.Value));
                string upper = winner.ToUpperInvariant();
                PlushBannerType bType = upper.Contains("VENCEU") || upper.Contains("VENCEDOR")
                    ? PlushBannerType.Victory
                    : (upper.Contains("EMPATE") ? PlushBannerType.Countdown : PlushBannerType.Eliminated);
                PlushBannerHUD.ShowBanner(winner, $"A voltar ao Lobby em {secondsLeft}...", bType, 1.25f);
            }
        }

        private void ReturnToMainMenu(NetworkManager nm)
        {
            if (_autoStartRoutine != null)
            {
                StopCoroutine(_autoStartRoutine);
                _autoStartRoutine = null;
            }

            if (OnlineMultiplayerManager.Instance != null)
            {
                OnlineMultiplayerManager.Instance.LeaveCurrentSessionFireAndForget();
            }

            if (nm != null && (nm.IsClient || nm.IsServer || nm.IsListening))
            {
                nm.Shutdown();
            }

            _statusMessage = string.Empty;
            SessionLaunchConfig.PrepareHost(defaultPort);
            SceneManager.LoadScene("MainMenu");
        }

        private bool StartAsRelayHost(NetworkManager nm)
        {
            if (nm == null || SessionLaunchConfig.PendingHostAllocation == null)
            {
                _statusMessage = "Alocação Relay em falta!";
                return false;
            }

            if (nm.TryGetComponent(out UnityTransport transport))
            {
                RelayServerData relayData = new RelayServerData(SessionLaunchConfig.PendingHostAllocation, "dtls");
                transport.SetRelayServerData(relayData);
            }

            bool ok = nm.StartHost();
            _statusMessage = ok ? string.Empty : "Falha ao iniciar Host via Relay.";
            return ok;
        }

        private bool StartAsRelayClient(NetworkManager nm)
        {
            if (nm == null || SessionLaunchConfig.PendingJoinAllocation == null)
            {
                _statusMessage = "Alocação Relay de entrada em falta!";
                return false;
            }

            if (nm.TryGetComponent(out UnityTransport transport))
            {
                RelayServerData relayData = new RelayServerData(SessionLaunchConfig.PendingJoinAllocation, "dtls");
                transport.SetRelayServerData(relayData);
            }

            bool ok = nm.StartClient();
            if (!ok)
            {
                _statusMessage = "Falha ao ligar via Relay.";
            }
            return ok;
        }

        private bool StartAsHost(NetworkManager nm, ushort chosenPort)
        {
            if (nm == null)
            {
                _statusMessage = "NetworkManager em falta na cena!";
                return false;
            }

            ushort p = chosenPort > 0 ? chosenPort : defaultPort;
            if (nm.TryGetComponent(out UnityTransport transport))
            {
                transport.SetConnectionData("127.0.0.1", p, "0.0.0.0");
            }

            bool ok = nm.StartHost();
            _statusMessage = ok ? string.Empty : "Falha ao iniciar Host (porta ocupada?).";
            return ok;
        }

        private bool StartAsClient(NetworkManager nm, string targetIp, ushort chosenPort)
        {
            if (nm == null)
            {
                _statusMessage = "NetworkManager em falta na cena!";
                return false;
            }

            ushort p = chosenPort > 0 ? chosenPort : defaultPort;
            string ip = string.IsNullOrWhiteSpace(targetIp) ? "127.0.0.1" : targetIp.Trim();
            if (nm.TryGetComponent(out UnityTransport transport))
            {
                transport.SetConnectionData(ip, p);
            }

            bool ok = nm.StartClient();
            if (!ok)
            {
                _statusMessage = $"Falha ao ligar a {ip}:{p}.";
            }
            return ok;
        }

        private static void DrawSolidRect(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }
}
