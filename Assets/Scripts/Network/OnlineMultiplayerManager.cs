using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UgsLobby = Unity.Services.Lobbies.Models.Lobby;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlushWorld.Networking
{
    public struct DiscoveredRoomEntry
    {
        public string Id;
        public string RoomName;
        public string HostName;
        public string GameMode;
        public string MapName;
        public int CurrentPlayers;
        public int MaxPlayers;
        public bool IsPrivate;
        public bool IsLan;
        public string Tag;
        public string RelayJoinCode;
        public string HostIp;
        public ushort HostPort;
    }

    /// <summary>
    /// Persistent singleton (DontDestroyOnLoad) managing free P2P internet multiplayer via
    /// Unity Gaming Services (Core + Anonymous Auth + Lobby + Relay DTLS) AND zero-config
    /// local network discovery via LanDiscovery (UDP Broadcast on port 47777).
    /// </summary>
    [DefaultExecutionOrder(-950)]
    public class OnlineMultiplayerManager : MonoBehaviour
    {
        public const string KeyJoinCode = "JoinCode";
        public const string KeyMapName = "MapName";
        public const string KeyGameMode = "GameMode";
        public const string KeyHostName = "HostName";
        private const float LobbyHeartbeatIntervalSec = 15.0f;

        public static OnlineMultiplayerManager Instance { get; private set; }

        private LanDiscovery _lanDiscovery;
        private UgsLobby _currentLobby;
        private Coroutine _heartbeatCoroutine;
        private bool _isInitializing;
        private bool _isOnlineReady;
        private string _lastError = string.Empty;
        private float _nextLobbyUpdateAllowedAt;

        public bool IsOnlineReady => _isOnlineReady;
        public bool IsInitializing => _isInitializing;
        public string LastError => _lastError;
        public string PlayerId => _isOnlineReady && AuthenticationService.Instance.IsSignedIn
            ? AuthenticationService.Instance.PlayerId
            : string.Empty;
        public UgsLobby CurrentLobby => _currentLobby;
        public string CurrentRelayJoinCode { get; private set; } = string.Empty;
        public bool IsHostingOnlineLobby => _currentLobby != null &&
            !string.IsNullOrEmpty(PlayerId) &&
            _currentLobby.HostId == PlayerId;
        public LanDiscovery Lan => _lanDiscovery;

        public event Action<bool> OnOnlineStatusChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("PlushWorld_OnlineMultiplayerManager");
            go.AddComponent<OnlineMultiplayerManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            _lanDiscovery = GetComponent<LanDiscovery>();
            if (_lanDiscovery == null)
            {
                _lanDiscovery = gameObject.AddComponent<LanDiscovery>();
            }
        }

        private void Start()
        {
            _ = InitializeServicesAsync();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                StopHeartbeat();
                _lanDiscovery?.StopBroadcasting();
                _lanDiscovery?.StopListening();
                Instance = null;
            }
        }

        private void OnApplicationQuit()
        {
            _lanDiscovery?.StopBroadcasting();
            _lanDiscovery?.StopListening();
            LeaveCurrentSessionFireAndForget();
        }

        /// <summary>
        /// Initializes Unity Services and performs silent Anonymous Sign-In (no account/password prompt).
        /// Gracefully degrades to Offline (LAN-only) if no internet or UGS services are unavailable.
        /// </summary>
        public async Task<bool> InitializeServicesAsync()
        {
            if (_isOnlineReady && UnityServices.State == ServicesInitializationState.Initialized &&
                AuthenticationService.Instance.IsSignedIn)
            {
                return true;
            }

            if (_isInitializing)
            {
                float guard = 0f;
                while (_isInitializing && guard < 8f)
                {
                    await Task.Delay(80);
                    guard += 0.08f;
                }
                return _isOnlineReady;
            }

            _isInitializing = true;
            _lastError = string.Empty;
            OnOnlineStatusChanged?.Invoke(false);

            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                {
                    await UnityServices.InitializeAsync();
                }

                if (!AuthenticationService.Instance.IsSignedIn)
                {
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                }

                _isOnlineReady = AuthenticationService.Instance.IsSignedIn;
                _isInitializing = false;
                OnOnlineStatusChanged?.Invoke(_isOnlineReady);
                return _isOnlineReady;
            }
            catch (Exception ex)
            {
                _isOnlineReady = false;
                _isInitializing = false;
                _lastError = ex.Message;
                Debug.LogWarning($"[OnlineMultiplayerManager] Modo Offline/LAN (UGS indisponível): {ex.Message}");
                OnOnlineStatusChanged?.Invoke(false);
                return false;
            }
        }

        /// <summary>
        /// Creates a real P2P Unity Relay allocation + public/private UGS Lobby, starts the 15s
        /// heartbeat, prepares Relay Host transport data, and loads LobbyArena directly.
        /// </summary>
        public async Task<(bool success, string message)> CreateOnlineRoomAsync(
            string roomName = null,
            bool isPrivate = false,
            string mapName = null,
            string gameMode = "Fábrica Livre")
        {
            bool ready = await InitializeServicesAsync();
            if (!ready)
            {
                return (false, "Sem ligação ao Unity Cloud. Usa o modo Rede Local (LAN) ou verifica a internet.");
            }

            await LeaveCurrentSessionAsync();

            string hostName = SessionLaunchConfig.GetSavedPlayerName();
            string finalRoomName = string.IsNullOrWhiteSpace(roomName) ? $"Sala de {hostName}" : roomName.Trim();
            string finalMap = string.IsNullOrWhiteSpace(mapName)
                ? (OnlineSessionController.AvailableMaps.Length > 0 ? OnlineSessionController.AvailableMaps[0].displayName : "A Máquina de Garra")
                : mapName.Trim();

            try
            {
                Allocation allocation = await RelayService.Instance.CreateAllocationAsync(OnlineSessionController.MaxPlayers - 1);
                string joinCode = await RelayService.Instance.GetJoinCodeAsync(allocation.AllocationId);

                CreateLobbyOptions options = new CreateLobbyOptions
                {
                    IsPrivate = isPrivate,
                    Data = new Dictionary<string, DataObject>
                    {
                        { KeyJoinCode, new DataObject(DataObject.VisibilityOptions.Public, joinCode) },
                        { KeyMapName, new DataObject(DataObject.VisibilityOptions.Public, finalMap) },
                        { KeyGameMode, new DataObject(DataObject.VisibilityOptions.Public, gameMode) },
                        { KeyHostName, new DataObject(DataObject.VisibilityOptions.Public, hostName) },
                    }
                };

                _currentLobby = await LobbyService.Instance.CreateLobbyAsync(finalRoomName, OnlineSessionController.MaxPlayers, options);
                CurrentRelayJoinCode = joinCode;
                StartHeartbeat();

                // Also broadcast on LAN? No — keep Online rooms tagged PÚBLICA/PRIVADA via UGS so no duplicates appear on the same PC!
                _lanDiscovery?.StopBroadcasting();
                _lanDiscovery?.StopListening();

                SessionLaunchConfig.PrepareRelayHost(allocation, joinCode, finalRoomName);
                SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
                return (true, joinCode);
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
                Debug.LogWarning($"[OnlineMultiplayerManager] Erro ao criar sala online: {ex.Message}");
                return (false, $"Erro ao criar sala online: {ex.Message}");
            }
        }

        /// <summary>
        /// Queries real active rooms from UGS Lobby + merges live UDP Broadcast LAN rooms.
        /// Contains strictly ZERO mock/hardcoded rooms.
        /// </summary>
        public async Task<List<DiscoveredRoomEntry>> QueryAllRealRoomsAsync(
            string searchQuery,
            bool hideFull,
            bool hidePrivate)
        {
            List<DiscoveredRoomEntry> results = new List<DiscoveredRoomEntry>();
            string queryLower = string.IsNullOrWhiteSpace(searchQuery) ? string.Empty : searchQuery.Trim().ToLowerInvariant();

            // 1. Real UGS Online Lobbies
            if (await InitializeServicesAsync())
            {
                try
                {
                    QueryLobbiesOptions qOpts = new QueryLobbiesOptions
                    {
                        Count = 25,
                        Filters = new List<QueryFilter>()
                    };
                    if (hideFull)
                    {
                        qOpts.Filters.Add(new QueryFilter(QueryFilter.FieldOptions.AvailableSlots, "0", QueryFilter.OpOptions.GT));
                    }

                    QueryResponse response = await LobbyService.Instance.QueryLobbiesAsync(qOpts);
                    if (response != null && response.Results != null)
                    {
                        for (int i = 0; i < response.Results.Count; i++)
                        {
                            UgsLobby lb = response.Results[i];
                            if (lb == null) continue;
                            if (hidePrivate && lb.IsPrivate) continue;

                            int currentPlayers = lb.Players != null ? lb.Players.Count : Mathf.Max(1, lb.MaxPlayers - lb.AvailableSlots);
                            if (hideFull && currentPlayers >= lb.MaxPlayers) continue;

                            string mapName = ReadLobbyData(lb, KeyMapName, "A Máquina de Garra");
                            string gameMode = ReadLobbyData(lb, KeyGameMode, "Fábrica Livre");
                            string hostName = ReadLobbyData(lb, KeyHostName, "Host");
                            string joinCode = ReadLobbyData(lb, KeyJoinCode, string.Empty);

                            if (!MatchesSearch(lb.Name, mapName, hostName, queryLower)) continue;

                            results.Add(new DiscoveredRoomEntry
                            {
                                Id = lb.Id,
                                RoomName = lb.Name,
                                HostName = hostName,
                                GameMode = gameMode,
                                MapName = mapName,
                                CurrentPlayers = currentPlayers,
                                MaxPlayers = lb.MaxPlayers,
                                IsPrivate = lb.IsPrivate,
                                IsLan = false,
                                Tag = lb.IsPrivate ? "PRIVADA" : "PÚBLICA",
                                RelayJoinCode = joinCode,
                                HostIp = string.Empty,
                                HostPort = SessionLaunchConfig.DefaultPort
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    _lastError = ex.Message;
                    Debug.LogWarning($"[OnlineMultiplayerManager] Falha ao consultar salas UGS: {ex.Message}");
                }
            }

            // 2. Real LAN Rooms discovered via UDP Broadcast (port 47777)
            if (_lanDiscovery != null)
            {
                IReadOnlyList<LanDiscovery.LanRoomInfo> lanRooms = _lanDiscovery.DiscoveredRooms;
                for (int i = 0; i < lanRooms.Count; i++)
                {
                    LanDiscovery.LanRoomInfo lr = lanRooms[i];
                    if (hideFull && lr.CurrentPlayers >= lr.MaxPlayers) continue;
                    if (!MatchesSearch(lr.RoomName, lr.MapName, lr.HostName, queryLower)) continue;

                    results.Add(new DiscoveredRoomEntry
                    {
                        Id = lr.RoomKey,
                        RoomName = lr.RoomName,
                        HostName = lr.HostName,
                        GameMode = lr.GameMode,
                        MapName = lr.MapName,
                        CurrentPlayers = lr.CurrentPlayers,
                        MaxPlayers = lr.MaxPlayers,
                        IsPrivate = false,
                        IsLan = true,
                        Tag = "LAN",
                        RelayJoinCode = string.Empty,
                        HostIp = lr.HostIp,
                        HostPort = lr.GamePort
                    });
                }
            }

            return results;
        }

        /// <summary>
        /// Joins a real room from the browser list (either UGS Lobby + Relay OR direct LAN IP).
        /// </summary>
        public async Task<(bool success, string message)> JoinRoomAsync(DiscoveredRoomEntry room)
        {
            if (room.IsLan)
            {
                await LeaveCurrentSessionAsync();
                _lanDiscovery?.StopListening();
                SessionLaunchConfig.PrepareLanClient(room.HostIp, room.HostPort, room.RoomName);
                SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
                return (true, string.Empty);
            }

            bool ready = await InitializeServicesAsync();
            if (!ready)
            {
                return (false, "Serviços online indisponíveis.");
            }

            await LeaveCurrentSessionAsync();

            try
            {
                _currentLobby = await LobbyService.Instance.JoinLobbyByIdAsync(room.Id);
                string joinCode = ReadLobbyData(_currentLobby, KeyJoinCode, room.RelayJoinCode);
                if (string.IsNullOrWhiteSpace(joinCode))
                {
                    await LeaveCurrentSessionAsync();
                    return (false, "A sala não possui um código Relay válido.");
                }

                JoinAllocation joinAlloc = await RelayService.Instance.JoinAllocationAsync(joinCode);
                CurrentRelayJoinCode = joinCode;
                _lanDiscovery?.StopListening();

                SessionLaunchConfig.PrepareRelayClient(joinAlloc, joinCode, _currentLobby.Name);
                SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
                return (true, joinCode);
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
                await LeaveCurrentSessionAsync();
                return (false, $"Não foi possível entrar na sala: {ex.Message}");
            }
        }

        /// <summary>
        /// Joins directly using a 6-character Relay Join Code (or UGS Lobby Code, or LAN IP:Port fallback).
        /// </summary>
        public async Task<(bool success, string message)> JoinByCodeAsync(string rawCode)
        {
            if (string.IsNullOrWhiteSpace(rawCode))
            {
                return (false, "Introduz um código de sala válido (ex: X7K9P2).");
            }

            string trimmed = rawCode.Trim();

            // Convenience: if player typed a direct LAN IP (e.g. 192.168.1.50 or 192.168.1.50:7777), join via LAN!
            if (trimmed.Contains(".") || trimmed.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            {
                await LeaveCurrentSessionAsync();
                _lanDiscovery?.StopListening();
                SessionLaunchConfig.PrepareLanClient(trimmed, SessionLaunchConfig.DefaultPort, $"LAN {trimmed}");
                SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
                return (true, trimmed);
            }

            bool ready = await InitializeServicesAsync();
            if (!ready)
            {
                return (false, "Sem ligação ao Unity Cloud para validar o código.");
            }

            await LeaveCurrentSessionAsync();
            string code = trimmed.ToUpperInvariant();

            try
            {
                string relayCode = code;
                string roomLabel = $"Sala {code}";

                // Try UGS Lobby code first; if not a Lobby code, use directly as Relay JoinCode!
                try
                {
                    _currentLobby = await LobbyService.Instance.JoinLobbyByCodeAsync(code);
                    if (_currentLobby != null)
                    {
                        roomLabel = _currentLobby.Name;
                        string storedRelay = ReadLobbyData(_currentLobby, KeyJoinCode, string.Empty);
                        if (!string.IsNullOrWhiteSpace(storedRelay))
                        {
                            relayCode = storedRelay;
                        }
                    }
                }
                catch
                {
                    _currentLobby = null;
                }

                JoinAllocation joinAlloc = await RelayService.Instance.JoinAllocationAsync(relayCode);
                CurrentRelayJoinCode = relayCode;
                _lanDiscovery?.StopListening();

                SessionLaunchConfig.PrepareRelayClient(joinAlloc, relayCode, roomLabel);
                SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
                return (true, relayCode);
            }
            catch (Exception ex)
            {
                _lastError = ex.Message;
                await LeaveCurrentSessionAsync();
                return (false, $"Código inválido ou sala expirada ({code}).");
            }
        }

        /// <summary>
        /// Starts hosting a real LAN room with UDP Broadcast on port 47777 and enters LobbyArena.
        /// </summary>
        public void StartLanHostAndEnterLobby(string roomName = null)
        {
            LeaveCurrentSessionFireAndForget();

            string hostName = SessionLaunchConfig.GetSavedPlayerName();
            string finalRoom = string.IsNullOrWhiteSpace(roomName) ? $"LAN de {hostName}" : roomName.Trim();
            string defaultMap = OnlineSessionController.AvailableMaps.Length > 0
                ? OnlineSessionController.AvailableMaps[0].displayName
                : "A Máquina de Garra";

            CurrentRelayJoinCode = string.Empty;
            _lanDiscovery?.StopListening();
            _lanDiscovery?.StartBroadcasting(
                finalRoom,
                hostName,
                defaultMap,
                "Fábrica Livre",
                1,
                OnlineSessionController.MaxPlayers,
                SessionLaunchConfig.DefaultPort);

            SessionLaunchConfig.PrepareLanHost(SessionLaunchConfig.DefaultPort, finalRoom);
            SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
        }

        /// <summary>
        /// Updates the live map name and player count advertised to both LAN UDP beacons and UGS Lobby.
        /// </summary>
        public void NotifyHostRoomStateUpdated(string mapName, int playerCount)
        {
            string hostName = SessionLaunchConfig.GetSavedPlayerName();
            if (_lanDiscovery != null && _lanDiscovery.IsBroadcasting)
            {
                _lanDiscovery.UpdateBroadcastMetadata(
                    string.IsNullOrEmpty(SessionLaunchConfig.SelectedRoomLabel) ? $"LAN de {hostName}" : SessionLaunchConfig.SelectedRoomLabel,
                    hostName,
                    mapName,
                    "Fábrica Livre",
                    playerCount,
                    OnlineSessionController.MaxPlayers,
                    SessionLaunchConfig.TargetPort);
            }

            if (IsHostingOnlineLobby && Time.unscaledTime >= _nextLobbyUpdateAllowedAt)
            {
                _nextLobbyUpdateAllowedAt = Time.unscaledTime + 3.0f;
                _ = UpdateOnlineLobbyMapAsync(mapName);
            }
        }

        private async Task UpdateOnlineLobbyMapAsync(string mapName)
        {
            if (_currentLobby == null) return;
            try
            {
                _currentLobby = await LobbyService.Instance.UpdateLobbyAsync(_currentLobby.Id, new UpdateLobbyOptions
                {
                    Data = new Dictionary<string, DataObject>
                    {
                        { KeyMapName, new DataObject(DataObject.VisibilityOptions.Public, mapName) }
                    }
                });
            }
            catch
            {
                // Ignore rate-limit or teardown race
            }
        }

        public void LeaveCurrentSessionFireAndForget()
        {
            _ = LeaveCurrentSessionAsync();
        }

        public async Task LeaveCurrentSessionAsync()
        {
            StopHeartbeat();
            _lanDiscovery?.StopBroadcasting();
            CurrentRelayJoinCode = string.Empty;
            SessionLaunchConfig.ClearRelayAllocations();

            UgsLobby lobbyToLeave = _currentLobby;
            _currentLobby = null;

            if (lobbyToLeave == null || !_isOnlineReady || !AuthenticationService.Instance.IsSignedIn)
            {
                return;
            }

            try
            {
                if (lobbyToLeave.HostId == AuthenticationService.Instance.PlayerId)
                {
                    await LobbyService.Instance.DeleteLobbyAsync(lobbyToLeave.Id);
                }
                else
                {
                    await LobbyService.Instance.RemovePlayerAsync(lobbyToLeave.Id, AuthenticationService.Instance.PlayerId);
                }
            }
            catch
            {
                // Lobby may already be closed/expired
            }
        }

        private void StartHeartbeat()
        {
            StopHeartbeat();
            _heartbeatCoroutine = StartCoroutine(HeartbeatRoutine());
        }

        private void StopHeartbeat()
        {
            if (_heartbeatCoroutine != null)
            {
                StopCoroutine(_heartbeatCoroutine);
                _heartbeatCoroutine = null;
            }
        }

        private IEnumerator HeartbeatRoutine()
        {
            WaitForSecondsRealtime wait = new WaitForSecondsRealtime(LobbyHeartbeatIntervalSec);
            while (_currentLobby != null && IsHostingOnlineLobby)
            {
                yield return wait;
                if (_currentLobby == null || !IsHostingOnlineLobby) yield break;
                _ = SendHeartbeatSafeAsync(_currentLobby.Id);
            }
        }

        private static async Task SendHeartbeatSafeAsync(string lobbyId)
        {
            try
            {
                await LobbyService.Instance.SendHeartbeatPingAsync(lobbyId);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[OnlineMultiplayerManager] Heartbeat falhou: {ex.Message}");
            }
        }

        private static string ReadLobbyData(UgsLobby lobby, string key, string fallback)
        {
            if (lobby?.Data != null && lobby.Data.TryGetValue(key, out DataObject data) && !string.IsNullOrEmpty(data.Value))
            {
                return data.Value;
            }
            return fallback;
        }

        private static bool MatchesSearch(string roomName, string mapName, string hostName, string queryLower)
        {
            if (string.IsNullOrEmpty(queryLower)) return true;
            return (!string.IsNullOrEmpty(roomName) && roomName.ToLowerInvariant().Contains(queryLower)) ||
                   (!string.IsNullOrEmpty(mapName) && mapName.ToLowerInvariant().Contains(queryLower)) ||
                   (!string.IsNullOrEmpty(hostName) && hostName.ToLowerInvariant().Contains(queryLower));
        }
    }
}
