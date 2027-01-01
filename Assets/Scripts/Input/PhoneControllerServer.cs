using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using PlushWorld.Lobby;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;

namespace PlushWorld.Input
{
    /// <summary>
    /// Zero-dependency pure C# embedded HTTP + RFC 6455 WebSocket server + mDNS responder
    /// (`plushworld.local` -> LAN IPv4) that lets up to 7 friends join on local Wi-Fi using
    /// their phones as low-latency multi-touch gamepads.
    /// Listens on port 80 by default (direct `http://plushworld.local`) with automatic fallback to 8080.
    /// </summary>
    public class PhoneControllerServer : MonoBehaviour
    {
        public static PhoneControllerServer Instance { get; private set; }

        public const string LocalDomainName = "plushworld.local";
        public const int PrimaryPort = 80;
        public const int FallbackPort = 8080;
        public const int MaxTotalPlayers = 8;
        public const int MaxPhonePartyPlayers = 4;

        private const string WsMagicGuid = "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";

        [Header("Playable Character Prefabs (0:Gira, 1:Bento, 2:Dino, 3:Pipoca, 4:Tico)")]
        [SerializeField] private GameObject[] characterPrefabs = new GameObject[5];

        private static readonly string[] CharacterAccentHex =
        {
            "#F4C430", // Gira
            "#C67C43", // Bento
            "#59B85C", // Dino
            "#F49AC1", // Pipoca
            "#7EA8CE", // Tico
        };

        private TcpListener _tcpListener;
        private Thread _acceptThread;
        private UdpClient _mdnsUdp;
        private Thread _mdnsThread;
        private volatile bool _running;

        private string _webRootPath;
        private int _nextClientId = 1;

        private readonly ConcurrentDictionary<int, PhoneSocketClient> _sockets = new ConcurrentDictionary<int, PhoneSocketClient>();
        private readonly ConcurrentQueue<InboundEvent> _inboundQueue = new ConcurrentQueue<InboundEvent>();
        private readonly Dictionary<int, PhonePlayerInputProvider> _spawnedPlayers = new Dictionary<int, PhonePlayerInputProvider>();

        public bool IsRunning => _running;
        public int ActivePort { get; private set; } = PrimaryPort;
        public string LocalIp { get; private set; } = "127.0.0.1";
        public string DomainUrl => ActivePort == 80 ? $"http://{LocalDomainName}" : $"http://{LocalDomainName}:{ActivePort}";
        public string DirectIpUrl => ActivePort == 80 ? $"http://{LocalIp}" : $"http://{LocalIp}:{ActivePort}";
        public int ConnectedPhoneCount => _spawnedPlayers.Count;
        public static int JoinedPlayerCount => Instance != null ? Instance._spawnedPlayers.Count : 0;
        public int CurrentMaxPlayers => GameSessionConfig.IsPhonePartyMode ? MaxPhonePartyPlayers : MaxTotalPlayers;

        public List<PhonePlayerInputProvider> GetOrderedPhonePlayers()
        {
            List<PhonePlayerInputProvider> list = new List<PhonePlayerInputProvider>(_spawnedPlayers.Count);
            foreach (var kv in _spawnedPlayers)
            {
                if (kv.Value != null) list.Add(kv.Value);
            }
            list.Sort((a, b) => a.ClientId.CompareTo(b.ClientId));
            return list;
        }

        public event Action OnServerStateChanged;

        private sealed class PhoneSocketClient
        {
            public int ClientId;
            public TcpClient Tcp;
            public NetworkStream Stream;
            public readonly object WriteLock = new object();
            public volatile bool Closed;
        }

        private struct InboundEvent
        {
            public int ClientId;
            public string Json;
            public bool IsDisconnect;
        }

        [Serializable]
        private class PhonePacket
        {
            public string type;
            public string name;
            public int characterIndex;
            public int vehicleIndex;
            public float mx;
            public float my;
            public float steer;
            public float accel;
            public float brake;
            public bool grab;
            public bool drift;
            public bool sprint;
            public string action;
        }

        public static PhoneControllerServer EnsureRunning()
        {
            if (Instance != null)
            {
                if (!Instance.IsRunning) Instance.StartServer();
                return Instance;
            }

            GameObject go = new GameObject("PhoneControllerServer");
            DontDestroyOnLoad(go);
            PhoneControllerServer srv = go.AddComponent<PhoneControllerServer>();
            srv.StartServer();
            return srv;
        }

        public void ConfigureCharacterPrefabs(GameObject[] prefabs)
        {
            if (prefabs != null && prefabs.Length > 0)
            {
                characterPrefabs = prefabs;
            }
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
            _webRootPath = Path.Combine(Application.streamingAssetsPath, "PhoneController");
            SceneManager.sceneLoaded += HandleSceneLoaded;
            if (GetComponent<PhonePartyTvController>() == null)
            {
                gameObject.AddComponent<PhonePartyTvController>();
            }
            if (GetComponent<PlushWorld.Camera.SplitScreenCameraManager>() == null)
            {
                gameObject.AddComponent<PlushWorld.Camera.SplitScreenCameraManager>();
            }
        }

        private void Start()
        {
            if (!_running)
            {
                StartServer();
            }
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            StopServer();
            if (Instance == this) Instance = null;
        }

        private void OnApplicationQuit()
        {
            StopServer();
        }

        public void StartServer()
        {
            if (_running) return;

            LocalIp = ResolveLocalLanIpv4();
            _webRootPath = Path.Combine(Application.streamingAssetsPath, "PhoneController");

            // 1. Bind HTTP + WebSocket TcpListener on port 80, fallback to 8080
            if (!TryStartTcpOnPort(PrimaryPort))
            {
                if (!TryStartTcpOnPort(FallbackPort))
                {
                    Debug.LogError("[PhoneControllerServer] Failed to bind both port 80 and 8080.");
                    return;
                }
            }

            _running = true;

            _acceptThread = new Thread(AcceptLoop)
            {
                IsBackground = true,
                Name = "PlushWorld_PhoneAccept"
            };
            _acceptThread.Start();

            // 2. Start mDNS responder (`plushworld.local` -> LocalIp) on 224.0.0.251:5353
            StartMdnsResponder();

            Debug.Log($"[PhoneControllerServer] Servidor ATIVO em 0.0.0.0:{ActivePort} | IP Direto (QR Code): {DirectIpUrl} | mDNS: {DomainUrl}");
            OnServerStateChanged?.Invoke();
        }

        public void StopServer()
        {
            _running = false;

            try { _tcpListener?.Stop(); } catch { }
            _tcpListener = null;

            try { _mdnsUdp?.Close(); } catch { }
            _mdnsUdp = null;

            foreach (var kv in _sockets)
            {
                CloseClientSocket(kv.Value);
            }
            _sockets.Clear();
        }

        private bool TryStartTcpOnPort(int port)
        {
            try
            {
                // Mandatory IPAddress.Any (0.0.0.0) so Wi-Fi/LAN phones can always connect (never Loopback!)
                TcpListener listener = new TcpListener(IPAddress.Any, port);
                listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                listener.Start();
                _tcpListener = listener;
                ActivePort = port;
                return true;
            }
            catch (SocketException ex)
            {
                Debug.LogWarning($"[PhoneControllerServer] Porta {port} indisponível ({ex.SocketErrorCode}); a tentar fallback...");
                return false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PhoneControllerServer] Porta {port} falhou ({ex.Message}); a tentar fallback...");
                return false;
            }
        }

        // -------------------------------------------------------------------
        // Main Thread Update & Scene Transitions
        // -------------------------------------------------------------------

        private void Update()
        {
            while (_inboundQueue.TryDequeue(out InboundEvent evt))
            {
                if (evt.IsDisconnect)
                {
                    HandlePhoneDisconnect(evt.ClientId);
                }
                else if (!string.IsNullOrEmpty(evt.Json))
                {
                    HandlePhoneMessage(evt.ClientId, evt.Json);
                }
            }
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            string sname = scene.name;
            bool isRace = sname.IndexOf("PlushCircuit", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isMenu = sname.IndexOf("MainMenu", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isMenu)
            {
                // Reset Phone Party Mode flag on returning to MainMenu so it NEVER leaks into Solo/Online/LAN!
                GameSessionConfig.IsPhonePartyMode = false;
                List<int> ids = new List<int>(_spawnedPlayers.Keys);
                for (int i = 0; i < ids.Count; i++) DespawnPhonePlayer(ids[i]);
                return;
            }

            // Reposition active phone players cleanly onto the new map's spawn points!
            int slot = 1;
            foreach (var kv in _spawnedPlayers)
            {
                PhonePlayerInputProvider provider = kv.Value;
                if (provider == null) continue;

                if (!isRace)
                {
                    Vector3 spawnPos = FindSafeSpawnPosition(slot);
                    ActiveRagdollController rag = provider.GetComponent<ActiveRagdollController>();
                    if (rag != null)
                    {
                        rag.SetStandingSuspended(false);
                        rag.ResetPoseToSpawn(spawnPos, Quaternion.identity);
                    }
                    else
                    {
                        provider.transform.position = spawnPos;
                    }
                    provider.SetControlMode("foot");
                }
                slot++;
            }
        }

        private void HandlePhoneMessage(int clientId, string json)
        {
            PhonePacket pkt;
            try
            {
                pkt = JsonUtility.FromJson<PhonePacket>(json);
            }
            catch
            {
                return;
            }
            if (pkt == null || string.IsNullOrEmpty(pkt.type)) return;

            switch (pkt.type)
            {
                case "join":
                    HandlePhoneJoin(clientId, pkt);
                    break;

                case "input":
                    if (_spawnedPlayers.TryGetValue(clientId, out PhonePlayerInputProvider pIn) && pIn != null)
                    {
                        float mx = Mathf.Clamp(pkt.mx, -1f, 1f);
                        float my = Mathf.Clamp(pkt.my, -1f, 1f);
                        // Support both v2.0 unified 360 joystick (mx=steer, my=throttle) and legacy steer/accel/brake fields
                        float steerVal = Mathf.Abs(pkt.steer) > 0.001f ? Mathf.Clamp(pkt.steer, -1f, 1f) : mx;
                        float throttleVal = (pkt.accel > 0.001f || pkt.brake > 0.001f)
                            ? Mathf.Clamp(pkt.accel - pkt.brake, -1f, 1f)
                            : my;
                        pIn.ApplyContinuousInput(
                            new Vector2(mx, my),
                            pkt.grab,
                            pkt.sprint,
                            steerVal,
                            throttleVal,
                            pkt.drift);
                    }
                    break;

                case "action":
                    if (_spawnedPlayers.TryGetValue(clientId, out PhonePlayerInputProvider pAct) && pAct != null)
                    {
                        pAct.TriggerDiscreteAction(pkt.action);
                    }
                    break;
            }
        }

        private void HandlePhoneJoin(int clientId, PhonePacket pkt)
        {
            // Already spawned? Update name/prefs and re-confirm
            if (_spawnedPlayers.TryGetValue(clientId, out PhonePlayerInputProvider existing) && existing != null)
            {
                string safeName = SanitizeName(pkt.name);
                existing.UpdateProfile(safeName, pkt.characterIndex, pkt.vehicleIndex);
                SendJoinedConfirmation(clientId, existing);
                return;
            }

            int maxAllowed = CurrentMaxPlayers;
            int activePlayers = GameSessionConfig.IsPhonePartyMode
                ? _spawnedPlayers.Count
                : FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None).Length;
            if (activePlayers >= maxAllowed)
            {
                string errMsg = GameSessionConfig.IsPhonePartyMode
                    ? "Sala cheia (Máx. 4 jogadores)"
                    : "Lobby cheio (8/8 jogadores).";
                SendJson(clientId, $"{{\"type\":\"error\",\"message\":\"{errMsg}\"}}");
                return;
            }

            string playerName = SanitizeName(pkt.name);
            int charIdx = Mathf.Clamp(pkt.characterIndex, 0, 4);
            int vehIdx = Mathf.Clamp(pkt.vehicleIndex, 0, 1);

            GameObject prefab = ResolveCharacterPrefab(charIdx);
            if (prefab == null)
            {
                SendJson(clientId, "{\"type\":\"error\",\"message\":\"Prefab de personagem indisponivel.\"}");
                Debug.LogError("[PhoneControllerServer] No character prefab available for phone player spawn!");
                return;
            }

            int slot = GameSessionConfig.IsPhonePartyMode
                ? Mathf.Clamp(_spawnedPlayers.Count, 0, MaxPhonePartyPlayers - 1)
                : Mathf.Clamp(activePlayers, 1, MaxTotalPlayers - 1);
            Vector3 spawnPos = FindSafeSpawnPosition(slot);
            GameObject guestGo = Instantiate(prefab, spawnPos, Quaternion.identity);
            guestGo.name = $"PhonePlayer_{clientId}_{playerName}";
            DontDestroyOnLoad(guestGo);

            // Strip NetworkBehaviour/NetworkObject on local phone guests so NGO never errors on unspawned NetObjects
            foreach (NetworkBehaviour nb in guestGo.GetComponentsInChildren<NetworkBehaviour>(true))
            {
                Destroy(nb);
            }
            NetworkObject netObj = guestGo.GetComponent<NetworkObject>();
            if (netObj != null) Destroy(netObj);

            // Disable local physical keyboard/gamepad polling on PlushInputHandler -> drive purely via PhonePlayerInputProvider
            PlushInputHandler inputHandler = guestGo.GetComponent<PlushInputHandler>();
            if (inputHandler != null)
            {
                inputHandler.ConfigurePlayer(slot, null);
                inputHandler.SetRemoteControlled(true);
            }

            PhonePlayerInputProvider provider = guestGo.GetComponent<PhonePlayerInputProvider>() ?? guestGo.AddComponent<PhonePlayerInputProvider>();
            string accent = CharacterAccentHex[charIdx % CharacterAccentHex.Length];
            provider.Initialize(this, clientId, slot, playerName, charIdx, vehIdx, accent);

            // Zero physics velocities on frame 1 so the guest never pops sideways
            ActiveRagdollController ragdoll = guestGo.GetComponent<ActiveRagdollController>();
            if (ragdoll != null)
            {
                ragdoll.ResetPoseToSpawn(spawnPos, Quaternion.identity);
            }

            _spawnedPlayers[clientId] = provider;
            SendJoinedConfirmation(clientId, provider);
            Debug.Log($"[PhoneControllerServer] Phone client #{clientId} joined as '{playerName}' (char={charIdx}, veh={vehIdx}, slot={slot}).");
            OnServerStateChanged?.Invoke();
        }

        private void SendJoinedConfirmation(int clientId, PhonePlayerInputProvider provider)
        {
            string mode = provider.CurrentMode;
            string json = $"{{\"type\":\"joined\",\"slot\":{provider.PlayerSlot},\"mode\":\"{mode}\",\"color\":\"{provider.AccentColorHex}\",\"name\":\"{EscapeJson(provider.DisplayName)}\"}}";
            SendJson(clientId, json);
        }

        private void HandlePhoneDisconnect(int clientId)
        {
            if (_sockets.TryRemove(clientId, out PhoneSocketClient sock))
            {
                CloseClientSocket(sock);
            }
            DespawnPhonePlayer(clientId);
        }

        private void DespawnPhonePlayer(int clientId)
        {
            if (_spawnedPlayers.TryGetValue(clientId, out PhonePlayerInputProvider provider))
            {
                _spawnedPlayers.Remove(clientId);
                if (provider != null)
                {
                    Destroy(provider.gameObject);
                }
                Debug.Log($"[PhoneControllerServer] Phone client #{clientId} disconnected & cleaned up.");
                OnServerStateChanged?.Invoke();
            }
        }

        public void SendStateToPhone(int clientId, string mode, string colorHex, int vibrateMs = 0)
        {
            string vibPart = vibrateMs > 0 ? $",\"vibrate\":{vibrateMs}" : "";
            string json = $"{{\"type\":\"state\",\"mode\":\"{mode}\",\"color\":\"{colorHex}\"{vibPart}}}";
            SendJson(clientId, json);
        }

        public void SendVibrateToPhone(int clientId, int vibrateMs)
        {
            if (vibrateMs <= 0) return;
            SendJson(clientId, $"{{\"type\":\"state\",\"vibrate\":{vibrateMs}}}");
        }

        private GameObject ResolveCharacterPrefab(int charIdx)
        {
            if (characterPrefabs != null && charIdx >= 0 && charIdx < characterPrefabs.Length && characterPrefabs[charIdx] != null)
            {
                return characterPrefabs[charIdx];
            }

            // Fallback: borrow registered character prefabs from NetworkManager's NetworkPrefabsList!
            string[] expectedNames = { "Gira", "Bento", "Dino", "Pipoca", "Tico" };
            string want = expectedNames[Mathf.Clamp(charIdx, 0, expectedNames.Length - 1)];
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.NetworkConfig != null)
            {
                foreach (NetworkPrefab np in NetworkManager.Singleton.NetworkConfig.Prefabs.Prefabs)
                {
                    if (np.Prefab != null && np.Prefab.name.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return np.Prefab;
                    }
                }
                if (NetworkManager.Singleton.NetworkConfig.PlayerPrefab != null)
                {
                    return NetworkManager.Singleton.NetworkConfig.PlayerPrefab;
                }
            }
            return null;
        }

        private static Vector3 FindSafeSpawnPosition(int slot)
        {
            if (LobbySpawnBoxManager.Instance != null &&
                LobbySpawnBoxManager.Instance.TryGetBoxSpawn(slot % 8, out Vector3 boxPos, out _))
            {
                return boxPos + Vector3.up * 0.20f;
            }
            float angle = (slot * 45f) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(angle) * 2.8f, 0.35f, Mathf.Sin(angle) * 2.8f);
        }

        private static string SanitizeName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Peluche";
            string trimmed = raw.Trim();
            if (trimmed.Length > 14) trimmed = trimmed.Substring(0, 14);
            return trimmed;
        }

        private static string EscapeJson(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        // -------------------------------------------------------------------
        // Background TCP Accept & HTTP / RFC 6455 WebSocket Handling
        // -------------------------------------------------------------------

        private void AcceptLoop()
        {
            while (_running && _tcpListener != null)
            {
                try
                {
                    TcpClient tcp = _tcpListener.AcceptTcpClient();
                    tcp.NoDelay = true;
                    ThreadPool.QueueUserWorkItem(_ => HandleTcpConnection(tcp));
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private void HandleTcpConnection(TcpClient tcp)
        {
            try
            {
                NetworkStream stream = tcp.GetStream();
                stream.ReadTimeout = 10000;

                string headerBlock = ReadHttpHeaders(stream);
                if (string.IsNullOrEmpty(headerBlock))
                {
                    tcp.Close();
                    return;
                }

                string[] lines = headerBlock.Split(new[] { "\r\n" }, StringSplitOptions.None);
                if (lines.Length == 0)
                {
                    tcp.Close();
                    return;
                }

                string[] reqParts = lines[0].Split(' ');
                string path = reqParts.Length >= 2 ? reqParts[1] : "/";

                Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 1; i < lines.Length; i++)
                {
                    int colon = lines[i].IndexOf(':');
                    if (colon > 0)
                    {
                        headers[lines[i].Substring(0, colon).Trim()] = lines[i].Substring(colon + 1).Trim();
                    }
                }

                // Check for WebSocket Upgrade (RFC 6455)
                if (headers.TryGetValue("Upgrade", out string upg) &&
                    upg.Equals("websocket", StringComparison.OrdinalIgnoreCase) &&
                    headers.TryGetValue("Sec-WebSocket-Key", out string wsKey))
                {
                    HandleWebSocketSession(tcp, stream, wsKey);
                    return;
                }

                // Otherwise serve static Web App files from StreamingAssets/PhoneController/
                ServeHttpFile(stream, path);
                tcp.Close();
            }
            catch
            {
                try { tcp.Close(); } catch { }
            }
        }

        private static string ReadHttpHeaders(NetworkStream stream)
        {
            byte[] buf = new byte[4096];
            int total = 0;
            while (total < buf.Length)
            {
                int read = stream.Read(buf, total, buf.Length - total);
                if (read <= 0) break;
                total += read;
                string s = Encoding.UTF8.GetString(buf, 0, total);
                int idx = s.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                if (idx >= 0) return s.Substring(0, idx);
            }
            return null;
        }

        private void ServeHttpFile(NetworkStream stream, string rawPath)
        {
            string cleanPath = rawPath.Split('?')[0].TrimStart('/');
            if (string.IsNullOrEmpty(cleanPath)) cleanPath = "index.html";
            cleanPath = cleanPath.Replace("..", "").Replace('\\', '/');

            string fullPath = Path.Combine(_webRootPath, cleanPath);
            if (!File.Exists(fullPath))
            {
                byte[] notFound = Encoding.UTF8.GetBytes("404 Not Found");
                string hdr404 = $"HTTP/1.1 404 Not Found\r\nContent-Type: text/plain\r\nContent-Length: {notFound.Length}\r\nConnection: close\r\n\r\n";
                byte[] hBytes = Encoding.ASCII.GetBytes(hdr404);
                stream.Write(hBytes, 0, hBytes.Length);
                stream.Write(notFound, 0, notFound.Length);
                return;
            }

            byte[] body = File.ReadAllBytes(fullPath);
            string mime = GetMimeType(fullPath);
            string header =
                $"HTTP/1.1 200 OK\r\n" +
                $"Content-Type: {mime}\r\n" +
                $"Content-Length: {body.Length}\r\n" +
                $"Cache-Control: no-store, no-cache, must-revalidate, max-age=0\r\n" +
                $"Pragma: no-cache\r\n" +
                $"Expires: 0\r\n" +
                $"Connection: close\r\n\r\n";
            byte[] hdrBytes = Encoding.ASCII.GetBytes(header);
            stream.Write(hdrBytes, 0, hdrBytes.Length);
            stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        private static string GetMimeType(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            switch (ext)
            {
                case ".html": return "text/html; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".js": return "application/javascript; charset=utf-8";
                case ".png": return "image/png";
                case ".svg": return "image/svg+xml";
                case ".json": return "application/json";
                default: return "application/octet-stream";
            }
        }

        private void HandleWebSocketSession(TcpClient tcp, NetworkStream stream, string wsKey)
        {
            // RFC 6455 handshake response
            string acceptHash;
            using (SHA1 sha1 = SHA1.Create())
            {
                byte[] hash = sha1.ComputeHash(Encoding.ASCII.GetBytes(wsKey + WsMagicGuid));
                acceptHash = Convert.ToBase64String(hash);
            }

            string response =
                "HTTP/1.1 101 Switching Protocols\r\n" +
                "Upgrade: websocket\r\n" +
                "Connection: Upgrade\r\n" +
                $"Sec-WebSocket-Accept: {acceptHash}\r\n\r\n";
            byte[] respBytes = Encoding.ASCII.GetBytes(response);
            stream.Write(respBytes, 0, respBytes.Length);
            stream.Flush();
            stream.ReadTimeout = Timeout.Infinite;

            int clientId = Interlocked.Increment(ref _nextClientId);
            PhoneSocketClient client = new PhoneSocketClient
            {
                ClientId = clientId,
                Tcp = tcp,
                Stream = stream
            };
            _sockets[clientId] = client;

            try
            {
                while (_running && !client.Closed && tcp.Connected)
                {
                    if (!ReadWsFrame(stream, out int opcode, out byte[] payload))
                    {
                        break;
                    }

                    if (opcode == 0x8) // Close
                    {
                        break;
                    }
                    else if (opcode == 0x9) // Ping -> Pong
                    {
                        SendWsRaw(client, 0xA, payload);
                    }
                    else if (opcode == 0x1 && payload != null) // Text frame
                    {
                        string text = Encoding.UTF8.GetString(payload);
                        _inboundQueue.Enqueue(new InboundEvent { ClientId = clientId, Json = text });
                    }
                }
            }
            catch
            {
                // Client dropped connection
            }
            finally
            {
                CloseClientSocket(client);
                _inboundQueue.Enqueue(new InboundEvent { ClientId = clientId, IsDisconnect = true });
            }
        }

        private static bool ReadWsFrame(NetworkStream stream, out int opcode, out byte[] payload)
        {
            opcode = 0;
            payload = null;

            byte[] hdr = new byte[2];
            if (!ReadExact(stream, hdr, 2)) return false;

            opcode = hdr[0] & 0x0F;
            bool masked = (hdr[1] & 0x80) != 0;
            long len = hdr[1] & 0x7F;

            if (len == 126)
            {
                byte[] ext = new byte[2];
                if (!ReadExact(stream, ext, 2)) return false;
                len = (ext[0] << 8) | ext[1];
            }
            else if (len == 127)
            {
                byte[] ext = new byte[8];
                if (!ReadExact(stream, ext, 8)) return false;
                len = 0;
                for (int i = 0; i < 8; i++) len = (len << 8) | ext[i];
            }

            if (len < 0 || len > 65536) return false;

            byte[] maskKey = null;
            if (masked)
            {
                maskKey = new byte[4];
                if (!ReadExact(stream, maskKey, 4)) return false;
            }

            payload = new byte[len];
            if (len > 0 && !ReadExact(stream, payload, (int)len)) return false;

            if (masked && maskKey != null)
            {
                for (int i = 0; i < payload.Length; i++)
                {
                    payload[i] ^= maskKey[i & 3];
                }
            }
            return true;
        }

        private static bool ReadExact(NetworkStream stream, byte[] buffer, int count)
        {
            int offset = 0;
            while (offset < count)
            {
                int r = stream.Read(buffer, offset, count - offset);
                if (r <= 0) return false;
                offset += r;
            }
            return true;
        }

        private void SendJson(int clientId, string json)
        {
            if (!_sockets.TryGetValue(clientId, out PhoneSocketClient client) || client.Closed) return;
            byte[] payload = Encoding.UTF8.GetBytes(json);
            SendWsRaw(client, 0x1, payload);
        }

        private static void SendWsRaw(PhoneSocketClient client, byte opcode, byte[] payload)
        {
            if (client == null || client.Closed || client.Stream == null) return;
            int len = payload != null ? payload.Length : 0;

            byte[] frame;
            int offset;
            if (len < 126)
            {
                frame = new byte[2 + len];
                frame[0] = (byte)(0x80 | opcode);
                frame[1] = (byte)len;
                offset = 2;
            }
            else
            {
                frame = new byte[4 + len];
                frame[0] = (byte)(0x80 | opcode);
                frame[1] = 126;
                frame[2] = (byte)((len >> 8) & 0xFF);
                frame[3] = (byte)(len & 0xFF);
                offset = 4;
            }

            if (len > 0) Buffer.BlockCopy(payload, 0, frame, offset, len);

            lock (client.WriteLock)
            {
                if (client.Closed) return;
                try
                {
                    client.Stream.Write(frame, 0, frame.Length);
                    client.Stream.Flush();
                }
                catch
                {
                    CloseClientSocket(client);
                }
            }
        }

        private static void CloseClientSocket(PhoneSocketClient client)
        {
            if (client == null || client.Closed) return;
            client.Closed = true;
            try { client.Stream?.Close(); } catch { }
            try { client.Tcp?.Close(); } catch { }
        }

        // -------------------------------------------------------------------
        // Pure C# mDNS Responder (`plushworld.local` -> LocalIp on 224.0.0.251:5353)
        // -------------------------------------------------------------------

        private void StartMdnsResponder()
        {
            try
            {
                _mdnsUdp = new UdpClient();
                _mdnsUdp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _mdnsUdp.ExclusiveAddressUse = false;
                _mdnsUdp.Client.Bind(new IPEndPoint(IPAddress.Any, 5353));
                _mdnsUdp.JoinMulticastGroup(IPAddress.Parse("224.0.0.251"));

                _mdnsThread = new Thread(MdnsListenLoop)
                {
                    IsBackground = true,
                    Name = "PlushWorld_mDNS"
                };
                _mdnsThread.Start();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PhoneControllerServer] mDNS responder could not bind 5353 ({ex.Message}). QR Code direct IP still works.");
            }
        }

        private void MdnsListenLoop()
        {
            IPEndPoint multicastTarget = new IPEndPoint(IPAddress.Parse("224.0.0.251"), 5353);
            byte[] ipBytes = IPAddress.TryParse(LocalIp, out IPAddress parsed) ? parsed.GetAddressBytes() : new byte[] { 127, 0, 0, 1 };

            while (_running && _mdnsUdp != null)
            {
                try
                {
                    IPEndPoint sender = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = _mdnsUdp.Receive(ref sender);
                    if (data == null || data.Length < 12) continue;

                    // Standard query (QR bit == 0)
                    if ((data[2] & 0x80) != 0) continue;
                    int qdCount = (data[4] << 8) | data[5];
                    if (qdCount <= 0) continue;

                    int pos = 12;
                    for (int q = 0; q < qdCount && pos < data.Length; q++)
                    {
                        string qName = ReadDnsName(data, ref pos);
                        if (pos + 4 > data.Length) break;
                        int qType = (data[pos] << 8) | data[pos + 1];
                        pos += 4; // skip qType + qClass

                        if (qName.Equals(LocalDomainName, StringComparison.OrdinalIgnoreCase) && (qType == 1 || qType == 255))
                        {
                            byte[] resp = BuildMdnsAResponse(LocalDomainName, ipBytes);
                            _mdnsUdp.Send(resp, resp.Length, multicastTarget);
                            break;
                        }
                    }
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private static string ReadDnsName(byte[] packet, ref int offset)
        {
            StringBuilder sb = new StringBuilder();
            int safety = 0;
            while (offset < packet.Length && safety++ < 32)
            {
                byte len = packet[offset++];
                if (len == 0) break;
                if ((len & 0xC0) == 0xC0)
                {
                    // Compression pointer — skip second byte and stop
                    if (offset < packet.Length) offset++;
                    break;
                }
                if (offset + len > packet.Length) break;
                if (sb.Length > 0) sb.Append('.');
                sb.Append(Encoding.ASCII.GetString(packet, offset, len));
                offset += len;
            }
            return sb.ToString();
        }

        private static byte[] BuildMdnsAResponse(string domain, byte[] ipv4Bytes)
        {
            List<byte> pkt = new List<byte>(64)
            {
                0x00, 0x00, // Transaction ID = 0 (mDNS)
                0x84, 0x00, // Flags: Response + Authoritative Answer
                0x00, 0x00, // QDCOUNT = 0
                0x00, 0x01, // ANCOUNT = 1
                0x00, 0x00, // NSCOUNT = 0
                0x00, 0x00  // ARCOUNT = 0
            };

            foreach (string label in domain.Split('.'))
            {
                byte[] lb = Encoding.ASCII.GetBytes(label);
                pkt.Add((byte)lb.Length);
                pkt.AddRange(lb);
            }
            pkt.Add(0x00); // Root label

            pkt.Add(0x00); pkt.Add(0x01); // Type A
            pkt.Add(0x80); pkt.Add(0x01); // Class IN + Cache Flush
            pkt.Add(0x00); pkt.Add(0x00); pkt.Add(0x00); pkt.Add(0x78); // TTL = 120s
            pkt.Add(0x00); pkt.Add(0x04); // RDLENGTH = 4
            pkt.AddRange(ipv4Bytes);
            return pkt.ToArray();
        }

        public static string ResolveLocalLanIpv4()
        {
            // 1. Primary infallible method: UDP route probe to 8.8.8.8:65530 always picks the real
            //    Wi-Fi / Ethernet adapter connected to the router (ignoring WSL, Docker, VPN, Loopback!).
            try
            {
                using (Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
                {
                    s.Connect("8.8.8.8", 65530);
                    if (s.LocalEndPoint is IPEndPoint ep)
                    {
                        string ip = ep.Address.ToString();
                        if (!string.IsNullOrEmpty(ip) && !IPAddress.IsLoopback(ep.Address) && !ip.StartsWith("169.254."))
                        {
                            return ip;
                        }
                    }
                }
            }
            catch { }

            // 2. Fallback: active non-virtual NetworkInterface with a gateway
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    string desc = (ni.Description + " " + ni.Name).ToLowerInvariant();
                    if (desc.Contains("wsl") || desc.Contains("vethernet") || desc.Contains("docker") || desc.Contains("virtual"))
                        continue;

                    IPInterfaceProperties props = ni.GetIPProperties();
                    if (props.GatewayAddresses == null || props.GatewayAddresses.Count == 0) continue;

                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !IPAddress.IsLoopback(ua.Address))
                        {
                            string ip = ua.Address.ToString();
                            if (!ip.StartsWith("169.254.")) return ip;
                        }
                    }
                }
            }
            catch { }

            return "127.0.0.1";
        }
    }
}
