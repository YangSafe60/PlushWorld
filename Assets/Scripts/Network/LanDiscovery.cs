using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace PlushWorld.Networking
{
    /// <summary>
    /// Zero-config LAN room discovery over UDP Broadcast (default port 47777).
    /// Works completely offline on local Wi-Fi / Ethernet networks without opening router ports.
    /// Hosts broadcast a compact room beacon every 1s; clients listen asynchronously and
    /// display discovered rooms with the blue "LAN" tag in the Lobbys / Salas browser.
    /// </summary>
    public class LanDiscovery : MonoBehaviour
    {
        public const int DefaultBroadcastPort = 47777;
        private const string PacketHeader = "PLUSHWORLD_LAN";
        private const float BroadcastIntervalSeconds = 1.0f;
        private const float RoomExpireSeconds = 4.2f;

        public struct LanRoomInfo
        {
            public string RoomKey;
            public string RoomName;
            public string HostName;
            public string MapName;
            public string GameMode;
            public int CurrentPlayers;
            public int MaxPlayers;
            public string HostIp;
            public ushort GamePort;
            public float LastSeenTime;
        }

        [SerializeField] private int broadcastPort = DefaultBroadcastPort;

        private UdpClient _broadcastSender;
        private UdpClient _listenerClient;
        private bool _isBroadcasting;
        private bool _isListening;
        private float _nextBroadcastAt;

        private string _hostRoomName = "Sala LAN";
        private string _hostPlayerName = "Player1";
        private string _hostMapName = "A Máquina de Garra";
        private string _hostGameMode = "Fábrica Livre";
        private int _hostCurrentPlayers = 1;
        private int _hostMaxPlayers = OnlineSessionController.MaxPlayers;
        private ushort _hostGamePort = SessionLaunchConfig.DefaultPort;

        private readonly ConcurrentQueue<(string ip, string payload)> _incomingQueue = new ConcurrentQueue<(string, string)>();
        private readonly Dictionary<string, LanRoomInfo> _discoveredByKey = new Dictionary<string, LanRoomInfo>();
        private readonly List<LanRoomInfo> _discoveredCache = new List<LanRoomInfo>();
        private readonly List<string> _expiredKeys = new List<string>();

        public bool IsBroadcasting => _isBroadcasting;
        public bool IsListening => _isListening;
        public IReadOnlyList<LanRoomInfo> DiscoveredRooms => _discoveredCache;

        public event Action OnDiscoveredRoomsChanged;

        private void OnDestroy()
        {
            StopBroadcasting();
            StopListening();
        }

        private void OnApplicationQuit()
        {
            StopBroadcasting();
            StopListening();
        }

        public void StartBroadcasting(
            string roomName,
            string hostName,
            string mapName,
            string gameMode,
            int currentPlayers,
            int maxPlayers,
            ushort gamePort)
        {
            UpdateBroadcastMetadata(roomName, hostName, mapName, gameMode, currentPlayers, maxPlayers, gamePort);

            if (_isBroadcasting && _broadcastSender != null) return;

            try
            {
                _broadcastSender = new UdpClient();
                _broadcastSender.EnableBroadcast = true;
                _isBroadcasting = true;
                _nextBroadcastAt = 0f;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LanDiscovery] Não foi possível iniciar broadcast LAN: {ex.Message}");
                StopBroadcasting();
            }
        }

        public void UpdateBroadcastMetadata(
            string roomName,
            string hostName,
            string mapName,
            string gameMode,
            int currentPlayers,
            int maxPlayers,
            ushort gamePort)
        {
            _hostRoomName = SanitizeField(string.IsNullOrWhiteSpace(roomName) ? $"Sala de {hostName}" : roomName);
            _hostPlayerName = SanitizeField(string.IsNullOrWhiteSpace(hostName) ? "Host" : hostName);
            _hostMapName = SanitizeField(string.IsNullOrWhiteSpace(mapName) ? "A Máquina de Garra" : mapName);
            _hostGameMode = SanitizeField(string.IsNullOrWhiteSpace(gameMode) ? "Lobby" : gameMode);
            _hostCurrentPlayers = Mathf.Clamp(currentPlayers, 1, Mathf.Max(1, maxPlayers));
            _hostMaxPlayers = Mathf.Clamp(maxPlayers, 2, OnlineSessionController.MaxPlayers);
            _hostGamePort = gamePort > 0 ? gamePort : SessionLaunchConfig.DefaultPort;
        }

        public void StopBroadcasting()
        {
            _isBroadcasting = false;
            if (_broadcastSender != null)
            {
                try { _broadcastSender.Close(); } catch { }
                try { _broadcastSender.Dispose(); } catch { }
                _broadcastSender = null;
            }
        }

        public void StartListening()
        {
            if (_isListening && _listenerClient != null) return;

            try
            {
                _listenerClient = new UdpClient();
                _listenerClient.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listenerClient.ExclusiveAddressUse = false;
                _listenerClient.Client.Bind(new IPEndPoint(IPAddress.Any, broadcastPort));
                _listenerClient.EnableBroadcast = true;
                _isListening = true;
                _listenerClient.BeginReceive(HandleUdpReceive, _listenerClient);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[LanDiscovery] Não foi possível escutar salas LAN na porta {broadcastPort}: {ex.Message}");
                StopListening();
            }
        }

        public void StopListening()
        {
            _isListening = false;
            if (_listenerClient != null)
            {
                try { _listenerClient.Close(); } catch { }
                try { _listenerClient.Dispose(); } catch { }
                _listenerClient = null;
            }
        }

        public void ClearDiscoveredRooms()
        {
            _discoveredByKey.Clear();
            _discoveredCache.Clear();
            OnDiscoveredRoomsChanged?.Invoke();
        }

        private void Update()
        {
            if (_isBroadcasting && _broadcastSender != null && Time.unscaledTime >= _nextBroadcastAt)
            {
                _nextBroadcastAt = Time.unscaledTime + BroadcastIntervalSeconds;
                SendBroadcastBeacon();
            }

            bool dirty = false;
            while (_incomingQueue.TryDequeue(out var msg))
            {
                if (TryParseBeacon(msg.ip, msg.payload, out LanRoomInfo info))
                {
                    _discoveredByKey[info.RoomKey] = info;
                    dirty = true;
                }
            }

            if (_discoveredByKey.Count > 0)
            {
                _expiredKeys.Clear();
                float now = Time.unscaledTime;
                foreach (var kv in _discoveredByKey)
                {
                    if (now - kv.Value.LastSeenTime > RoomExpireSeconds)
                    {
                        _expiredKeys.Add(kv.Key);
                    }
                }
                for (int i = 0; i < _expiredKeys.Count; i++)
                {
                    _discoveredByKey.Remove(_expiredKeys[i]);
                    dirty = true;
                }
            }

            if (dirty)
            {
                _discoveredCache.Clear();
                foreach (var kv in _discoveredByKey)
                {
                    _discoveredCache.Add(kv.Value);
                }
                OnDiscoveredRoomsChanged?.Invoke();
            }
        }

        private void SendBroadcastBeacon()
        {
            if (_broadcastSender == null) return;
            string packet = $"{PacketHeader}|1|{_hostRoomName}|{_hostPlayerName}|{_hostMapName}|{_hostGameMode}|{_hostCurrentPlayers}|{_hostMaxPlayers}|{_hostGamePort}";
            byte[] bytes = Encoding.UTF8.GetBytes(packet);

            try
            {
                _broadcastSender.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Broadcast, broadcastPort));
            }
            catch
            {
                // Ignore transient network interface errors
            }
        }

        private void HandleUdpReceive(IAsyncResult ar)
        {
            UdpClient client = ar.AsyncState as UdpClient;
            if (client == null || !_isListening) return;

            try
            {
                IPEndPoint remoteEp = new IPEndPoint(IPAddress.Any, 0);
                byte[] data = client.EndReceive(ar, ref remoteEp);
                if (data != null && data.Length > 0 && remoteEp != null)
                {
                    string payload = Encoding.UTF8.GetString(data);
                    _incomingQueue.Enqueue((remoteEp.Address.ToString(), payload));
                }

                if (_isListening && client == _listenerClient)
                {
                    client.BeginReceive(HandleUdpReceive, client);
                }
            }
            catch (ObjectDisposedException)
            {
                // Closed cleanly
            }
            catch
            {
                if (_isListening && client == _listenerClient)
                {
                    try { client.BeginReceive(HandleUdpReceive, client); } catch { }
                }
            }
        }

        private static bool TryParseBeacon(string senderIp, string payload, out LanRoomInfo info)
        {
            info = default;
            if (string.IsNullOrEmpty(payload)) return false;

            string[] parts = payload.Split('|');
            if (parts.Length < 9 || parts[0] != PacketHeader) return false;
            if (!int.TryParse(parts[6], out int players)) return false;
            if (!int.TryParse(parts[7], out int maxPlayers)) return false;
            if (!ushort.TryParse(parts[8], out ushort port) || port == 0) port = SessionLaunchConfig.DefaultPort;

            string cleanIp = string.IsNullOrWhiteSpace(senderIp) ? "127.0.0.1" : senderIp.Trim();
            info = new LanRoomInfo
            {
                RoomKey = $"{cleanIp}:{port}",
                RoomName = parts[2],
                HostName = parts[3],
                MapName = parts[4],
                GameMode = parts[5],
                CurrentPlayers = Mathf.Clamp(players, 1, Mathf.Max(1, maxPlayers)),
                MaxPlayers = Mathf.Clamp(maxPlayers, 2, OnlineSessionController.MaxPlayers),
                HostIp = cleanIp,
                GamePort = port,
                LastSeenTime = Time.unscaledTime
            };
            return true;
        }

        private static string SanitizeField(string s)
        {
            return (s ?? string.Empty).Replace('|', '/').Replace('\n', ' ').Replace('\r', ' ').Trim();
        }

        public static string DetectLocalIpv4Address()
        {
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    foreach (UnicastIPAddressInformation ip in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            return ip.Address.ToString();
                        }
                    }
                }
            }
            catch
            {
                // Fallback below
            }
            return "127.0.0.1";
        }
    }
}
