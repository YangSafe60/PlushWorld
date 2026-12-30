using System.Text;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Wall-mounted map carousel in LobbyArena showing the selected map's preview image,
    /// map name, and carousel indicator, flanked by physical previous/next buttons.
    /// </summary>
    public class LobbyMapSelectorStation : NetworkBehaviour
    {
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        [SerializeField] private Transform[] buttonCaps = new Transform[2];
        [SerializeField] private LobbyTriggerRelay[] buttonRelays = new LobbyTriggerRelay[2];
        [SerializeField] private TMP_Text mapDisplayText;
        [SerializeField] private Image categoryBadgeBg;
        [SerializeField] private TMP_Text categoryBadgeText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private Renderer screenRenderer;
        [SerializeField] private RawImage screenRawImage;
        [SerializeField] private Texture2D[] mapPreviewTextures;
        [SerializeField] private bool allowAnyPlayerInTestMode = true;
        [SerializeField] private Vector3 depressedLocalOffset = new Vector3(0f, 0f, -0.14f);
        [SerializeField] private float springReturnSpeed = 7f;
        [SerializeField] private float pressCooldown = 0.65f;

        private Vector3[] _restPositions;
        private float[] _nextAllowedAt;
        private Material _runtimeScreenMat;
        private Vector3 _screenRestScale = Vector3.one;
        private int _lastDisplayedMapIndex = -1;
        private float _screenPopTimer;

        private bool IsNetworkActive =>
            IsSpawned && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        private bool CanSimulate =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        public void ConfigureReferences(
            Transform[] caps,
            LobbyTriggerRelay[] relays,
            TMP_Text displayLabel,
            Renderer screenRend,
            Texture2D[] previews,
            Vector3 pushOffset,
            RawImage rawImage = null,
            Image badgeBg = null,
            TMP_Text badgeLabel = null,
            TMP_Text descLabel = null)
        {
            buttonCaps = caps;
            buttonRelays = relays;
            mapDisplayText = displayLabel;
            screenRenderer = screenRend;
            screenRawImage = rawImage;
            mapPreviewTextures = previews;
            depressedLocalOffset = pushOffset;
            categoryBadgeBg = badgeBg;
            categoryBadgeText = badgeLabel;
            descriptionText = descLabel;
        }

        private void Awake()
        {
            int count = buttonCaps != null ? buttonCaps.Length : 2;
            _restPositions = new Vector3[count];
            _nextAllowedAt = new float[count];

            for (int i = 0; i < count; i++)
            {
                if (buttonCaps != null && i < buttonCaps.Length && buttonCaps[i] != null)
                {
                    _restPositions[i] = buttonCaps[i].localPosition;
                }
            }

            if (screenRenderer != null)
            {
                _runtimeScreenMat = screenRenderer.material;
                _screenRestScale = screenRenderer.transform.localScale;
            }

            if (buttonRelays != null)
            {
                for (int i = 0; i < buttonRelays.Length; i++)
                {
                    if (buttonRelays[i] != null)
                    {
                        buttonRelays[i].Triggered += HandleButtonTriggered;
                    }
                }
            }
        }

        public override void OnDestroy()
        {
            if (buttonRelays != null)
            {
                for (int i = 0; i < buttonRelays.Length; i++)
                {
                    if (buttonRelays[i] != null)
                    {
                        buttonRelays[i].Triggered -= HandleButtonTriggered;
                    }
                }
            }

            if (_runtimeScreenMat != null)
            {
                Destroy(_runtimeScreenMat);
                _runtimeScreenMat = null;
            }

            base.OnDestroy();
        }

        private void HandleButtonTriggered(int buttonIndex, Collider other)
        {
            if (!CanSimulate || other == null) return;
            if (_nextAllowedAt == null || buttonIndex < 0 || buttonIndex >= _nextAllowedAt.Length) return;
            if (Time.time < _nextAllowedAt[buttonIndex]) return;

            NetworkPlushPlayer player = other.GetComponentInParent<NetworkPlushPlayer>();
            ActiveRagdollController ragdoll = other.GetComponentInParent<ActiveRagdollController>();
            if (player == null && ragdoll == null) return;

            if (!allowAnyPlayerInTestMode && player != null && player.OwnerClientId != NetworkManager.ServerClientId)
            {
                return;
            }

            _nextAllowedAt[buttonIndex] = Time.time + pressCooldown;

            LobbyCoordinator coordinator = FindFirstObjectByType<LobbyCoordinator>();
            if (coordinator != null)
            {
                int delta = buttonIndex == 0 ? -1 : 1;
                coordinator.SetSelectedMap(coordinator.SelectedMapIndex.Value + delta);
            }

            if (IsNetworkActive && IsServer)
            {
                AnimateButtonRpc(buttonIndex);
            }
            else
            {
                DepressButtonLocal(buttonIndex);
            }
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Reliable)]
        private void AnimateButtonRpc(int buttonIndex)
        {
            DepressButtonLocal(buttonIndex);
        }

        private void DepressButtonLocal(int buttonIndex)
        {
            _screenPopTimer = 0.22f;
            if (buttonCaps == null || _restPositions == null) return;
            if (buttonIndex < 0 || buttonIndex >= buttonCaps.Length || buttonCaps[buttonIndex] == null) return;
            buttonCaps[buttonIndex].localPosition = _restPositions[buttonIndex] + depressedLocalOffset;
        }

        private void Update()
        {
            if (buttonCaps != null && _restPositions != null)
            {
                int count = Mathf.Min(buttonCaps.Length, _restPositions.Length);
                for (int i = 0; i < count; i++)
                {
                    if (buttonCaps[i] == null) continue;
                    buttonCaps[i].localPosition = Vector3.Lerp(
                        buttonCaps[i].localPosition,
                        _restPositions[i],
                        Time.deltaTime * springReturnSpeed);
                }
            }

            if (screenRenderer != null)
            {
                if (_screenPopTimer > 0f)
                {
                    _screenPopTimer = Mathf.Max(0f, _screenPopTimer - Time.deltaTime);
                    float pulse = Mathf.Sin((_screenPopTimer / 0.22f) * Mathf.PI) * 0.06f;
                    screenRenderer.transform.localScale = new Vector3(
                        _screenRestScale.x * (1f - pulse),
                        _screenRestScale.y * (1f + pulse * 0.5f),
                        _screenRestScale.z);
                }
                else
                {
                    screenRenderer.transform.localScale = Vector3.Lerp(
                        screenRenderer.transform.localScale,
                        _screenRestScale,
                        Time.deltaTime * 12f);
                }
            }

            UpdateCarouselDisplay();
        }

        private void UpdateCarouselDisplay()
        {
            int totalMaps = OnlineSessionController.AvailableMaps.Length;
            LobbyCoordinator coordinator = FindFirstObjectByType<LobbyCoordinator>();
            int mapIdx = coordinator != null ? coordinator.SelectedMapIndex.Value : 0;
            int safeIdx = totalMaps > 0 ? Mathf.Clamp(mapIdx, 0, totalMaps - 1) : 0;

            if (safeIdx == _lastDisplayedMapIndex) return;
            _lastDisplayedMapIndex = safeIdx;

            if (mapPreviewTextures != null && safeIdx < mapPreviewTextures.Length && mapPreviewTextures[safeIdx] != null)
            {
                Texture2D preview = mapPreviewTextures[safeIdx];
                if (screenRawImage != null) screenRawImage.texture = preview;
                if (_runtimeScreenMat != null)
                {
                    if (_runtimeScreenMat.HasProperty(BaseMapId)) _runtimeScreenMat.SetTexture(BaseMapId, preview);
                    if (_runtimeScreenMat.HasProperty(MainTexId)) _runtimeScreenMat.SetTexture(MainTexId, preview);
                }
            }

            if (totalMaps > 0)
            {
                var mapInfo = OnlineSessionController.AvailableMaps[safeIdx];

                if (categoryBadgeText != null)
                {
                    categoryBadgeText.text = mapInfo.categoryLabel;
                }
                if (categoryBadgeBg != null)
                {
                    categoryBadgeBg.color = mapInfo.category == MapCategory.Race
                        ? new Color(0.08f, 0.62f, 0.72f, 0.96f)  // Racing Teal/Cyan badge
                        : new Color(0.86f, 0.31f, 0.25f, 0.96f); // Arena / Combat Coral badge
                }
                if (descriptionText != null)
                {
                    descriptionText.text = mapInfo.description;
                }
            }

            if (mapDisplayText != null)
            {
                string mapName = totalMaps > 0
                    ? OnlineSessionController.AvailableMaps[safeIdx].displayName
                    : "Arena de Teste";

                int displayTotal = Mathf.Max(1, totalMaps);
                StringBuilder dots = new StringBuilder();
                for (int i = 0; i < displayTotal; i++)
                {
                    if (i > 0) dots.Append(' ');
                    dots.Append(i == safeIdx ? '●' : '○');
                }

                mapDisplayText.text = $"{mapName.ToUpperInvariant()}\n{dots}  ({safeIdx + 1}/{displayTotal})";
            }
        }
    }
}
