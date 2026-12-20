using TMPro;
using Unity.Netcode;
using UnityEngine;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Giant red physical button on the Host Control Tower.
    /// Punching, kicking, headbutting, or jumping on it starts a synced match countdown.
    /// </summary>
    public class LobbyHostButton : NetworkBehaviour
    {
        [Header("Button Setup")]
        [SerializeField] private Transform buttonCap;
        [SerializeField] private Renderer capRenderer;
        [SerializeField] private bool allowAnyPlayerInTestMode = true;
        [SerializeField, Min(1f)] private float countdownDuration = 3.0f;
        [SerializeField, Min(0.3f)] private float pressCooldown = 1.2f;

        [Header("Visual Feedback")]
        [SerializeField] private Vector3 depressedLocalOffset = new Vector3(0f, 0f, -0.16f);
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private float springReturnSpeed = 7f;
        [SerializeField] private Color idleColor = new Color(0.92f, 0.16f, 0.16f, 1f);
        [SerializeField] private Color activeColor = new Color(0.25f, 0.95f, 0.35f, 1f);

        public readonly NetworkVariable<bool> IsCountdownActive = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<float> CountdownRemaining = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Vector3 _capRestLocalPos;
        private Material _runtimeCapMat;
        private float _nextPressAllowedAt;

        private bool CanSimulatePhysics =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        public void ConfigureReferences(Transform cap, Renderer capRend, TMP_Text label = null, Vector3? pushOffset = null)
        {
            buttonCap = cap;
            capRenderer = capRend;
            statusLabel = label;
            if (pushOffset.HasValue)
            {
                depressedLocalOffset = pushOffset.Value;
            }
        }

        private void Awake()
        {
            if (buttonCap != null)
            {
                _capRestLocalPos = buttonCap.localPosition;
            }
            if (capRenderer != null)
            {
                _runtimeCapMat = capRenderer.material;
            }
        }

        public override void OnDestroy()
        {
            if (_runtimeCapMat != null)
            {
                Destroy(_runtimeCapMat);
            }
            base.OnDestroy();
        }

        private void Update()
        {
            if (buttonCap != null)
            {
                buttonCap.localPosition = Vector3.Lerp(buttonCap.localPosition, _capRestLocalPos, Time.deltaTime * springReturnSpeed);
            }

            if (_runtimeCapMat != null)
            {
                Color c = IsCountdownActive.Value ? activeColor : idleColor;
                if (_runtimeCapMat.HasProperty(BaseColorId)) _runtimeCapMat.SetColor(BaseColorId, c);
                if (_runtimeCapMat.HasProperty(ColorId)) _runtimeCapMat.SetColor(ColorId, c);
            }

            if (statusLabel != null)
            {
                if (IsCountdownActive.Value)
                {
                    LobbyCoordinator coordinator = FindFirstObjectByType<LobbyCoordinator>();
                    int mapIdx = coordinator != null ? coordinator.SelectedMapIndex.Value : 0;
                    int safeIdx = OnlineSessionController.AvailableMaps.Length > 0
                        ? Mathf.Clamp(mapIdx, 0, OnlineSessionController.AvailableMaps.Length - 1)
                        : 0;
                    string activeMapName = OnlineSessionController.AvailableMaps.Length > 0
                        ? OnlineSessionController.AvailableMaps[safeIdx].displayName
                        : "Arena de Teste";
                    int secs = Mathf.Max(1, Mathf.CeilToInt(CountdownRemaining.Value));
                    statusLabel.text = $"A INICIAR: {secs}...\n{activeMapName}";
                }
                else
                {
                    statusLabel.text = "INICIAR PARTIDA\n(Bate no Botão!)";
                }
            }

            if (!IsSpawned || !IsServer || NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening || !IsCountdownActive.Value) return;

            CountdownRemaining.Value = Mathf.Max(0f, CountdownRemaining.Value - Time.deltaTime);
            if (CountdownRemaining.Value <= 0f)
            {
                IsCountdownActive.Value = false;
                LobbyCoordinator coordinator = FindFirstObjectByType<LobbyCoordinator>();
                if (coordinator != null)
                {
                    coordinator.StartMatch();
                }
                else if (OnlineSessionController.Instance != null)
                {
                    OnlineSessionController.Instance.StartMatch(0);
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            TryPress(other);
        }

        private void OnCollisionEnter(Collision collision)
        {
            TryPress(collision.collider);
        }

        private void TryPress(Collider other)
        {
            if (!CanSimulatePhysics || other == null) return;
            if (Time.time < _nextPressAllowedAt) return;

            ActiveRagdollController playerRagdoll = other.GetComponentInParent<ActiveRagdollController>();
            if (playerRagdoll == null) return;

            if (!allowAnyPlayerInTestMode && playerRagdoll.TryGetComponent(out NetworkPlushPlayer netPlayer))
            {
                if (netPlayer.OwnerClientId != NetworkManager.ServerClientId) return;
            }

            _nextPressAllowedAt = Time.time + pressCooldown;

            if (IsSpawned && IsServer && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
            {
                if (IsCountdownActive.Value)
                {
                    // Pressing again cancels the countdown safely
                    IsCountdownActive.Value = false;
                    CountdownRemaining.Value = 0f;
                }
                else
                {
                    IsCountdownActive.Value = true;
                    CountdownRemaining.Value = countdownDuration;
                }

                AnimatePressRpc();
            }
            else
            {
                DepressCapLocal();
            }
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void AnimatePressRpc()
        {
            DepressCapLocal();
        }

        private void DepressCapLocal()
        {
            if (buttonCap != null)
            {
                buttonCap.localPosition = _capRestLocalPos + depressedLocalOffset;
            }
        }
    }
}
