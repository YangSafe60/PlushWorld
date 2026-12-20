using TMPro;
using Unity.Netcode;
using UnityEngine;
using PlushWorld.Networking;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// In-world dressing room / wardrobe booth in LobbyArena.
    /// Physical pads let players cycle their character and plush tint color directly in the map.
    /// </summary>
    public class LobbyWardrobeStation : NetworkBehaviour
    {
        [SerializeField] private Transform[] buttonCaps = new Transform[2];
        [SerializeField] private LobbyTriggerRelay[] buttonRelays = new LobbyTriggerRelay[2];
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Vector3 depressedLocalOffset = new Vector3(0f, -0.10f, 0f);
        [SerializeField] private float springReturnSpeed = 7f;
        [SerializeField] private float pressCooldown = 0.65f;

        private Vector3[] _restPositions;
        private float[] _nextAllowedAt;

        private bool IsNetworkActive =>
            IsSpawned && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        private bool CanSimulate =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        public void ConfigureReferences(Transform[] caps, LobbyTriggerRelay[] relays, TMP_Text label)
        {
            buttonCaps = caps;
            buttonRelays = relays;
            statusText = label;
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
            base.OnDestroy();
        }

        private void HandleButtonTriggered(int buttonIndex, Collider other)
        {
            if (!CanSimulate || other == null) return;
            if (_nextAllowedAt == null || buttonIndex < 0 || buttonIndex >= _nextAllowedAt.Length) return;
            if (Time.time < _nextAllowedAt[buttonIndex]) return;

            NetworkPlushPlayer player = other.GetComponentInParent<NetworkPlushPlayer>();
            if (player == null) return;

            _nextAllowedAt[buttonIndex] = Time.time + pressCooldown;

            if (buttonIndex == 0)
            {
                player.ServerCycleCharacter(1);
            }
            else if (buttonIndex == 1)
            {
                player.ServerCycleColor(1);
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

            if (statusText != null)
            {
                NetworkPlushPlayer localPlayer = FindLocalOwnerPlayer();
                if (localPlayer != null)
                {
                    int charIdx = Mathf.Clamp(localPlayer.CharacterIndex.Value, 0, NetworkPlushPlayer.AvailableCharacters.Length - 1);
                    int colIdx = Mathf.Clamp(localPlayer.ColorIndex.Value, 0, NetworkPlushPlayer.AvailableColorNames.Length - 1);
                    string charName = NetworkPlushPlayer.AvailableCharacters[charIdx];
                    string colName = NetworkPlushPlayer.AvailableColorNames[colIdx];
                    statusText.text = $"VESTIÁRIO\n{charName}\nCor: {colName}";
                }
                else
                {
                    statusText.text = "VESTIÁRIO\nPisa ou bate para\ntrocar visual!";
                }
            }
        }

        private static NetworkPlushPlayer FindLocalOwnerPlayer()
        {
            NetworkPlushPlayer[] players = FindObjectsByType<NetworkPlushPlayer>(FindObjectsSortMode.None);
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] != null && players[i].IsOwner)
                {
                    return players[i];
                }
            }
            return null;
        }
    }
}
