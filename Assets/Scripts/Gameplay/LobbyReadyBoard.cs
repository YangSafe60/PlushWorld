using TMPro;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using PlushWorld.Input;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// 8 numbered floor pads around the lobby's central ring plus the "PRONTOS: X/Y" wall board.
    /// A player standing on any pad is marked Ready (server-authoritative); pads glow while occupied.
    /// </summary>
    public class LobbyReadyBoard : NetworkBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Transform[] pads = new Transform[8];
        [SerializeField] private Renderer[] padRenderers = new Renderer[8];
        [SerializeField] private TMP_Text boardText;
        [SerializeField] private TMP_Text sessionInfoText;
        [SerializeField] private string boardLabelFormat = "READY: {0} / 8";
        [SerializeField] private float checkInterval = 0.2f;

        public readonly NetworkVariable<int> OccupiedMask = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> ReadyCount = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> PlayerCount = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<FixedString64Bytes> SessionInfo = new NetworkVariable<FixedString64Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private Material[] _padMats;
        private Color[] _padBaseColors;
        private float _nextCheckAt;
        private float _pulse;

        private bool IsNetworkActive =>
            IsSpawned && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        public void Configure(Transform[] padTransforms, Renderer[] renderers, TMP_Text text, TMP_Text sessionText = null)
        {
            pads = padTransforms;
            padRenderers = renderers;
            boardText = text;
            sessionInfoText = sessionText;
        }

        public static string ResolveLocalSessionInfoLabel(out Color accentColor)
        {
            string joinCode = !string.IsNullOrEmpty(SessionLaunchConfig.RelayJoinCode)
                ? SessionLaunchConfig.RelayJoinCode
                : (OnlineMultiplayerManager.Instance != null ? OnlineMultiplayerManager.Instance.CurrentRelayJoinCode : string.Empty);

            if (SessionLaunchConfig.TransportMode == SessionTransportMode.Relay && !string.IsNullOrEmpty(joinCode))
            {
                accentColor = new Color(0.42f, 0.94f, 1.00f, 1f); // Bright cyan for online Relay code
                return $"CÓDIGO: {joinCode}";
            }

            if (SessionLaunchConfig.TransportMode == SessionTransportMode.Lan)
            {
                accentColor = new Color(0.54f, 0.82f, 1.00f, 1f); // Sky blue for LAN
                return "MODO: LAN";
            }

            accentColor = new Color(1.00f, 0.85f, 0.42f, 1f); // Warm yellow for Local
            return "MODO: LOCAL";
        }

        private void Awake()
        {
            int count = padRenderers != null ? padRenderers.Length : 0;
            _padMats = new Material[count];
            _padBaseColors = new Color[count];

            for (int i = 0; i < count; i++)
            {
                if (padRenderers[i] == null) continue;
                Material[] mats = padRenderers[i].materials;
                Material targetMat = null;
                if (mats != null && mats.Length > 0)
                {
                    // Multi-material FloorPad has rim on slot 0 (Mat_PipeGrey) and pastel center on slot 1
                    targetMat = mats.Length > 1 ? mats[1] : mats[0];
                    for (int s = 0; s < mats.Length; s++)
                    {
                        if (mats[s] != null && !mats[s].name.Contains("PipeGrey") && !mats[s].name.Contains("DarkMetal"))
                        {
                            targetMat = mats[s];
                            break;
                        }
                    }
                }
                if (targetMat == null) continue;
                _padMats[i] = targetMat;
                _padBaseColors[i] = targetMat.HasProperty(BaseColorId) ? targetMat.GetColor(BaseColorId) : Color.white;
                targetMat.EnableKeyword("_EMISSION");
            }
        }

        public override void OnDestroy()
        {
            if (_padMats != null)
            {
                for (int i = 0; i < _padMats.Length; i++)
                {
                    if (_padMats[i] != null)
                    {
                        Destroy(_padMats[i]);
                    }
                }
                _padMats = null;
            }

            base.OnDestroy();
        }

        private void Update()
        {
            if (IsNetworkActive && IsServer && Time.time >= _nextCheckAt)
            {
                _nextCheckAt = Time.time + checkInterval;
                EvaluateServer();
            }

            _pulse += Time.deltaTime * 4f;
            RefreshVisuals();
        }

        private void EvaluateServer()
        {
            int total = 0;
            int maxCap = GameSessionConfig.IsPhonePartyMode ? PhoneControllerServer.MaxPhonePartyPlayers : 8;

            if (GameSessionConfig.IsPhonePartyMode)
            {
                total = PhoneControllerServer.JoinedPlayerCount;
            }
            else
            {
                NetworkPlushPlayer[] players = FindObjectsByType<NetworkPlushPlayer>(FindObjectsSortMode.None);
                for (int p = 0; p < players.Length; p++)
                {
                    NetworkPlushPlayer player = players[p];
                    if (player == null || !player.IsSpawned) continue;
                    total++;
                }
            }

            // Light pads 1..N sequentially based strictly on how many players are in the Lobby
            int clamped = Mathf.Clamp(total, 0, maxCap);
            int mask = clamped > 0 ? ((1 << clamped) - 1) : 0;

            if (OccupiedMask.Value != mask) OccupiedMask.Value = mask;
            if (ReadyCount.Value != clamped) ReadyCount.Value = clamped;
            if (PlayerCount.Value != total) PlayerCount.Value = total;

            string liveSession = GameSessionConfig.IsPhonePartyMode
                ? $"JOGADORES: {clamped} / {maxCap}"
                : ResolveLocalSessionInfoLabel(out _);
            if (SessionInfo.Value.ToString() != liveSession)
            {
                SessionInfo.Value = liveSession;
            }
        }

        private void RefreshVisuals()
        {
            bool isPhoneParty = GameSessionConfig.IsPhonePartyMode;
            int maxCap = isPhoneParty ? PhoneControllerServer.MaxPhonePartyPlayers : 8;
            int activePlayers = isPhoneParty ? PhoneControllerServer.JoinedPlayerCount : PlayerCount.Value;
            if (!isPhoneParty && !IsNetworkActive)
            {
                activePlayers = FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None).Length;
            }
            int litCount = Mathf.Clamp(activePlayers, 0, maxCap);

            if (_padMats != null)
            {
                for (int i = 0; i < _padMats.Length; i++)
                {
                    Material m = _padMats[i];
                    if (m == null) continue;

                    bool lit = i < litCount;
                    Color baseCol = _padBaseColors[i];
                    Color col = lit ? Color.Lerp(baseCol, Color.white, 0.25f) : baseCol * 0.48f;
                    col.a = 1f;
                    if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, col);

                    if (m.HasProperty(EmissionColorId))
                    {
                        Color glow = lit ? baseCol * (0.95f + 0.25f * Mathf.Sin(_pulse)) : Color.black;
                        glow.a = 1f;
                        m.SetColor(EmissionColorId, glow);
                    }
                }
            }

            string localFallbackInfo = isPhoneParty
                ? $"JOGADORES: {litCount} / {maxCap}"
                : ResolveLocalSessionInfoLabel(out Color sessionAccent);
            Color resolvedAccent = isPhoneParty ? new Color(0.42f, 0.94f, 1.00f, 1f) : new Color(1.00f, 0.85f, 0.42f, 1f);
            string resolvedInfo = (!isPhoneParty && IsNetworkActive && SessionInfo.Value.Length > 0)
                ? SessionInfo.Value.ToString()
                : localFallbackInfo;

            if (isPhoneParty)
                resolvedAccent = new Color(0.42f, 0.94f, 1.00f, 1f);
            else if (resolvedInfo.StartsWith("CÓDIGO:"))
                resolvedAccent = new Color(0.42f, 0.94f, 1.00f, 1f);
            else if (resolvedInfo.Contains("LAN"))
                resolvedAccent = new Color(0.54f, 0.82f, 1.00f, 1f);
            else
                resolvedAccent = new Color(1.00f, 0.85f, 0.42f, 1f);

            if (boardText != null)
            {
                string readyLine = isPhoneParty
                    ? $"PRONTOS: {litCount} / {maxCap}"
                    : string.Format(string.IsNullOrEmpty(boardLabelFormat) ? "READY: {0} / 8" : boardLabelFormat, litCount);
                if (sessionInfoText != null)
                {
                    if (boardText.text != readyLine) boardText.text = readyLine;
                }
                else
                {
                    string hex = ColorUtility.ToHtmlStringRGB(resolvedAccent);
                    string combined = $"{readyLine}\n<size=68%><color=#{hex}>{resolvedInfo}</color></size>";
                    if (boardText.text != combined) boardText.text = combined;
                }

                boardText.color = litCount > 0
                    ? new Color(0.35f, 1f, 0.45f, 1f)
                    : new Color(1f, 0.84f, 0.2f, 1f);
            }

            if (sessionInfoText != null)
            {
                if (sessionInfoText.text != resolvedInfo) sessionInfoText.text = resolvedInfo;
                sessionInfoText.color = resolvedAccent;
            }
        }
    }
}
