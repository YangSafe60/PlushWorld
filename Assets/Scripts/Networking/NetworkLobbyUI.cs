using System.Collections.Generic;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using PlushWorld.Input;
using PlushWorld.Lobby;

namespace PlushWorld.Networking
{
    /// <summary>
    /// Persistent LAN Lobby & In-Game HUD.
    /// Before connecting: Name + Host/Join panel.
    /// In LobbyArena: interactive sidebar for up to 8 players (player list, character pick, map pick, Ready, Start Match).
    /// In OnlineArena: scoreboard, Ring-Out winner countdown, Return to Lobby (Host), and optional debug health (F1).
    /// </summary>
    public class NetworkLobbyUI : MonoBehaviour
    {
        [SerializeField] private string connectIp = "127.0.0.1";
        [SerializeField] private ushort port = 7777;
        [SerializeField] private bool showDebugHealthBars;
        [SerializeField] private bool showControlsHint = true;

        private string _portText = "7777";
        private string _localLanIp = "127.0.0.1";
        private string _statusMessage = string.Empty;

        private readonly List<Rect> _interactiveUiRects = new List<Rect>();

        private GUIStyle _titleStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _bannerStyle;
        private GUIStyle _hintStyle;

        private void Awake()
        {
            _portText = port.ToString();
            _localLanIp = DetectLocalIpv4Address();
        }

        private void Start()
        {
            if (OnlineSessionController.PendingAutoHost)
            {
                OnlineSessionController.PendingAutoHost = false;
                NetworkManager nm = NetworkManager.Singleton;
                if (nm != null && !nm.IsClient && !nm.IsServer)
                {
                    StartAsHost(nm);
                }
            }
        }

        private void OnDisable()
        {
            PlushInputHandler.BlockMouseGameplayInput = false;
        }

        private void Update()
        {
            if (Keyboard.current != null)
            {
                if (Keyboard.current.f1Key.wasPressedThisFrame)
                {
                    showDebugHealthBars = !showDebugHealthBars;
                }

                if (Keyboard.current.hKey.wasPressedThisFrame)
                {
                    showControlsHint = !showControlsHint;
                }
            }

            UpdateMouseUiBlock();
        }

        private void UpdateMouseUiBlock()
        {
            NetworkManager nm = NetworkManager.Singleton;
            bool connected = nm != null && (nm.IsClient || nm.IsServer);
            if (!connected)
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
            if (_titleStyle != null) return;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 19,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            _sectionStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { textColor = new Color(0.95f, 0.85f, 0.45f, 1f) }
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                normal = { textColor = Color.white }
            };

            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                normal = { textColor = new Color(0.86f, 0.88f, 0.92f, 1f) }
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
            EnsureStyles();
            if (Event.current != null && Event.current.type == EventType.Layout)
            {
                _interactiveUiRects.Clear();
            }

            NetworkManager nm = NetworkManager.Singleton;
            bool connected = nm != null && (nm.IsClient || nm.IsServer);

            if (!connected)
            {
                DrawConnectPanel(nm);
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

            if (showControlsHint)
            {
                DrawControlsFooter(OnlineSessionController.IsInLobbyScene);
            }
        }

        private void RegisterUiRect(Rect rect)
        {
            if (Event.current != null && Event.current.type == EventType.Repaint)
            {
                _interactiveUiRects.Add(rect);
            }
        }

        private void DrawConnectPanel(NetworkManager nm)
        {
            const float w = 370f;
            const float h = 330f;
            Rect panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            RegisterUiRect(panel);
            DrawSolidRect(panel, new Color(0.08f, 0.09f, 0.13f, 0.92f));

            GUILayout.BeginArea(new Rect(panel.x + 20f, panel.y + 16f, w - 40f, h - 32f));
            GUILayout.Label("PlushWorld — Online LAN (Até 8P)", _titleStyle);
            GUILayout.Space(8);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Nome:", _labelStyle, GUILayout.Width(82));
            OnlineSessionController.LocalPlayerName = GUILayout.TextField(OnlineSessionController.LocalPlayerName, 18);
            GUILayout.EndHorizontal();

            GUILayout.Space(4);
            GUILayout.Label($"O teu IP LAN: {_localLanIp}", _smallStyle);
            GUILayout.Space(8);

            if (GUILayout.Button("Criar Sala (Host -> Lobby)", GUILayout.Height(38)))
            {
                StartAsHost(nm);
            }

            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            GUILayout.Label("IP do Host:", _labelStyle, GUILayout.Width(82));
            connectIp = GUILayout.TextField(connectIp, 45);
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Porta:", _labelStyle, GUILayout.Width(82));
            _portText = GUILayout.TextField(_portText, 8, GUILayout.Width(80));
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            if (GUILayout.Button("Entrar na Sala (Client)", GUILayout.Height(36)))
            {
                StartAsClient(nm);
            }

            if (!string.IsNullOrEmpty(_statusMessage))
            {
                GUILayout.Space(6);
                GUILayout.Label(_statusMessage, _labelStyle);
            }

            GUILayout.EndArea();
        }

        private void DrawPlayableLobbyUI(NetworkManager nm, List<NetworkPlushPlayer> players)
        {
            LobbyCoordinator coordinator = FindFirstObjectByType<LobbyCoordinator>();
            LobbyHostButton hostButton = FindFirstObjectByType<LobbyHostButton>();

            if (hostButton != null && hostButton.IsCountdownActive.Value)
            {
                int mapIdxActive = coordinator != null ? coordinator.SelectedMapIndex.Value : 0;
                string activeMapName = OnlineSessionController.AvailableMaps[Mathf.Clamp(mapIdxActive, 0, OnlineSessionController.AvailableMaps.Length - 1)].displayName;
                int secs = Mathf.Max(1, Mathf.CeilToInt(hostButton.CountdownRemaining.Value));
                const float bw = 520f;
                const float bh = 62f;
                Rect banner = new Rect((Screen.width - bw) * 0.5f, 24f, bw, bh);
                DrawSolidRect(banner, new Color(0.85f, 0.14f, 0.14f, 0.90f));
                GUI.Label(banner, $"A INICIAR {activeMapName.ToUpperInvariant()} EM {secs}...", _bannerStyle);
            }

            Rect topBar = new Rect(14f, 12f, 380f, 34f);
            RegisterUiRect(topBar);
            DrawSolidRect(topBar, new Color(0.07f, 0.08f, 0.12f, 0.80f));
            GUI.Label(
                new Rect(24f, 17f, 276f, 24f),
                $"LOBBY {players.Count}/{OnlineSessionController.MaxPlayers} | IP: {_localLanIp}:{ParsePort()}",
                _labelStyle);

            if (GUI.Button(new Rect(306f, 16f, 78f, 26f), "Sair"))
            {
                nm.Shutdown();
                _statusMessage = string.Empty;
            }
        }

        private void DrawMatchArenaHUD(NetworkManager nm, List<NetworkPlushPlayer> players)
        {
            float barW = nm.IsServer ? 450f : 330f;
            Rect topBar = new Rect(14f, 12f, barW, 34f);
            RegisterUiRect(topBar);
            DrawSolidRect(topBar, new Color(0.07f, 0.08f, 0.11f, 0.80f));

            string role = nm.IsHost ? "HOST" : "CLIENT";
            GUI.Label(new Rect(24f, 17f, 200f, 24f), $"{role} | Jogadores: {players.Count}/{OnlineSessionController.MaxPlayers}", _labelStyle);

            if (nm.IsServer)
            {
                if (GUI.Button(new Rect(236f, 16f, 124f, 26f), "Voltar ao Lobby") && OnlineSessionController.Instance != null)
                {
                    OnlineSessionController.Instance.ReturnToLobby();
                }
                if (GUI.Button(new Rect(368f, 16f, 88f, 26f), "Desligar"))
                {
                    nm.Shutdown();
                    _statusMessage = string.Empty;
                }
            }
            else if (GUI.Button(new Rect(248f, 16f, 88f, 26f), "Desligar"))
            {
                nm.Shutdown();
                _statusMessage = string.Empty;
            }

            // Live Scoreboard (top-right)
            if (players.Count > 0)
            {
                const float sbW = 200f;
                float sbH = 12f + players.Count * 24f;
                Rect sbRect = new Rect(Screen.width - sbW - 14f, 12f, sbW, sbH);
                DrawSolidRect(sbRect, new Color(0.07f, 0.08f, 0.11f, 0.78f));

                float sy = 18f;
                foreach (NetworkPlushPlayer p in players)
                {
                    DrawSolidRect(new Rect(sbRect.x + 10f, sy + 4f, 10f, 10f), p.UiColor);
                    GUI.Label(new Rect(sbRect.x + 26f, sy - 1f, sbW - 34f, 22f), $"{p.DisplayName}: {p.Wins.Value} vit.", _labelStyle);
                    sy += 24f;
                }
            }

            if (showDebugHealthBars)
            {
                float y = 54f;
                foreach (NetworkPlushPlayer p in players)
                {
                    Rect barPanel = new Rect(14f, y, 220f, 28f);
                    DrawSolidRect(barPanel, new Color(0.07f, 0.08f, 0.11f, 0.75f));
                    string txt = p.NetIsKnockedOut.Value ? $"{p.DisplayName}: K.O." : $"{p.DisplayName}: {Mathf.CeilToInt(p.NetHealth.Value)}%";
                    GUI.Label(new Rect(22f, y + 3f, 204f, 22f), txt, _labelStyle);
                    y += 32f;
                }
            }

            OnlineMatchManager matchManager = FindFirstObjectByType<OnlineMatchManager>();
            if (matchManager != null && matchManager.IsRoundOver.Value)
            {
                string winner = matchManager.WinnerMessage.Value.ToString();
                int secondsLeft = Mathf.Max(1, Mathf.CeilToInt(matchManager.RestartCountdown.Value));
                const float bw = 560f;
                const float bh = 86f;
                Rect banner = new Rect((Screen.width - bw) * 0.5f, 82f, bw, bh);
                DrawSolidRect(banner, new Color(0.06f, 0.07f, 0.10f, 0.88f));
                GUI.Label(banner, $"{winner}\nNova ronda em {secondsLeft}...", _bannerStyle);
            }
        }

        private void DrawControlsFooter(bool isLobby)
        {
            const float fh = 42f;
            Rect bg = new Rect(14f, Screen.height - fh - 10f, Screen.width - 28f, fh);
            DrawSolidRect(bg, new Color(0.06f, 0.07f, 0.10f, 0.72f));
            string extra = isLobby
                ? "LOBBY INTERATIVO | Pisos 1-8 Pronto | Vestiário (SO) | Carrossel Mapas (Sul) | Plataforma START (Este) | [H] Ocultar"
                : "J/K Socos | L Pontapé | F Cabeçada | Tab Câmara | [F1] Debug Vida | [H] Ocultar | [R] Reinício Rápido (Host)";
            GUI.Label(
                bg,
                $"WASD Mover | Shift Correr | Espaço Saltar | Ctrl/C Cambalhota | Clique Esq/Dir Soco (rápido) ou Agarrar (manter) + Rato Cima Levantar\n{extra}",
                _hintStyle);
        }

        private static NetworkPlushPlayer FindLocalPlayer(List<NetworkPlushPlayer> players)
        {
            foreach (NetworkPlushPlayer p in players)
            {
                if (p != null && p.IsOwner) return p;
            }
            return null;
        }

        private void StartAsHost(NetworkManager nm)
        {
            if (nm == null)
            {
                _statusMessage = "NetworkManager em falta na cena!";
                return;
            }

            ushort chosenPort = ParsePort();
            if (nm.TryGetComponent(out UnityTransport transport))
            {
                transport.SetConnectionData("127.0.0.1", chosenPort, "0.0.0.0");
            }

            if (!nm.StartHost())
            {
                _statusMessage = "Falha ao iniciar Host (porta ocupada?).";
            }
        }

        private void StartAsClient(NetworkManager nm)
        {
            if (nm == null)
            {
                _statusMessage = "NetworkManager em falta na cena!";
                return;
            }

            ushort chosenPort = ParsePort();
            string targetIp = string.IsNullOrWhiteSpace(connectIp) ? "127.0.0.1" : connectIp.Trim();
            if (nm.TryGetComponent(out UnityTransport transport))
            {
                transport.SetConnectionData(targetIp, chosenPort);
            }

            if (!nm.StartClient())
            {
                _statusMessage = "Falha ao ligar ao servidor.";
            }
        }

        private ushort ParsePort()
        {
            return ushort.TryParse(_portText, out ushort parsed) && parsed > 0 ? parsed : port;
        }

        private static string DetectLocalIpv4Address()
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

        private static void DrawSolidRect(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }
}
