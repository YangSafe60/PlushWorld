using TMPro;
using Unity.Netcode;
using UnityEngine;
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
        [SerializeField] private float padRadius = 0.85f;
        [SerializeField] private float padHeight = 2.4f;
        [SerializeField] private float checkInterval = 0.2f;

        public readonly NetworkVariable<int> OccupiedMask = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> ReadyCount = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> PlayerCount = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private Material[] _padMats;
        private Color[] _padBaseColors;
        private float _nextCheckAt;
        private float _pulse;

        private bool IsNetworkActive =>
            IsSpawned && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        public void Configure(Transform[] padTransforms, Renderer[] renderers, TMP_Text text)
        {
            pads = padTransforms;
            padRenderers = renderers;
            boardText = text;
        }

        private void Awake()
        {
            int count = padRenderers != null ? padRenderers.Length : 0;
            _padMats = new Material[count];
            _padBaseColors = new Color[count];

            for (int i = 0; i < count; i++)
            {
                if (padRenderers[i] == null) continue;
                Material m = padRenderers[i].material;
                _padMats[i] = m;
                _padBaseColors[i] = m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white;
                m.EnableKeyword("_EMISSION");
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
            NetworkPlushPlayer[] players = FindObjectsByType<NetworkPlushPlayer>(FindObjectsSortMode.None);
            int total = 0;

            for (int p = 0; p < players.Length; p++)
            {
                NetworkPlushPlayer player = players[p];
                if (player == null || !player.IsSpawned) continue;
                total++;
            }

            // Light pads 1..N sequentially based strictly on how many players are in the Lobby (NOT by standing on pads!)
            int clamped = Mathf.Clamp(total, 0, 8);
            int mask = clamped > 0 ? ((1 << clamped) - 1) : 0;

            if (OccupiedMask.Value != mask) OccupiedMask.Value = mask;
            if (ReadyCount.Value != clamped) ReadyCount.Value = clamped;
            if (PlayerCount.Value != total) PlayerCount.Value = total;
        }

        private void RefreshVisuals()
        {
            int activePlayers = PlayerCount.Value;
            if (!IsNetworkActive)
            {
                // Offline/local fallback: count active ragdoll players in scene
                activePlayers = FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None).Length;
            }
            int litCount = Mathf.Clamp(activePlayers, 0, 8);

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

            if (boardText != null)
            {
                string txt = $"JOGADORES: {litCount}/8";
                if (boardText.text != txt) boardText.text = txt;
                boardText.color = litCount > 0
                    ? new Color(0.35f, 1f, 0.45f, 1f)
                    : new Color(1f, 0.84f, 0.2f, 1f);
            }
        }
    }
}
