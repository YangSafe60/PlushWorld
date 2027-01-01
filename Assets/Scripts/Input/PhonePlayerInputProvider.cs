using UnityEngine;
using PlushWorld.Combat;
using PlushWorld.Ragdoll;
using PlushWorld.UI;

namespace PlushWorld.Input
{
    /// <summary>
    /// Bridges incoming WebSocket controls from PhoneControllerServer into a local
    /// Active Ragdoll player's PlushInputHandler, PlayerGrabController, and mounted
    /// MiniBikeController/BikeRiderHandler without interfering with Player 1's Keyboard/Gamepad.
    /// Automatically notifies the phone whenever control mode switches between "foot" and "vehicle".
    /// </summary>
    [DisallowMultipleComponent]
    public class PhonePlayerInputProvider : MonoBehaviour
    {
        private PhoneControllerServer _server;
        private PlushInputHandler _input;
        private PlayerGrabController _grab;
        private ActiveRagdollController _ragdoll;
        private PlayerNametag _nametag;

        private bool _interactQueued;
        private bool _respawnQueued;

        public int ClientId { get; private set; }
        public int PlayerSlot { get; private set; }
        public string DisplayName { get; private set; } = "Peluche";
        public int CharacterIndex { get; private set; }
        public int PreferredVehicleIndex { get; private set; }
        public string AccentColorHex { get; private set; } = "#F4C430";
        public string CurrentMode { get; private set; } = "foot";

        // Continuous vehicle axes
        public float VehicleSteer { get; private set; }
        public float VehicleThrottle { get; private set; }
        public bool VehicleDriftHeld { get; private set; }
        public bool GrabHeld { get; private set; }

        public void Initialize(
            PhoneControllerServer server,
            int clientId,
            int slot,
            string displayName,
            int charIndex,
            int vehicleIndex,
            string accentHex)
        {
            _server = server;
            ClientId = clientId;
            PlayerSlot = slot;
            DisplayName = displayName;
            CharacterIndex = charIndex;
            PreferredVehicleIndex = vehicleIndex;
            AccentColorHex = accentHex;
            CurrentMode = "foot";

            _input = GetComponent<PlushInputHandler>();
            _grab = GetComponent<PlayerGrabController>();
            _ragdoll = GetComponent<ActiveRagdollController>();

            if (_input != null)
            {
                _input.ConfigurePlayer(slot, null);
                _input.SetRemoteControlled(true);
            }

            _nametag = GetComponent<PlayerNametag>() ?? gameObject.AddComponent<PlayerNametag>();
            _nametag.Initialize(DisplayName);
        }

        public void UpdateProfile(string displayName, int charIndex, int vehicleIndex)
        {
            DisplayName = displayName;
            CharacterIndex = Mathf.Clamp(charIndex, 0, 4);
            PreferredVehicleIndex = Mathf.Clamp(vehicleIndex, 0, 1);
            if (_nametag != null)
            {
                _nametag.SetDisplayName(DisplayName);
            }
        }

        public void ApplyContinuousInput(
            Vector2 move,
            bool grab,
            bool sprint,
            float steer,
            float throttle,
            bool drift)
        {
            GrabHeld = grab;
            VehicleSteer = Mathf.Clamp(steer, -1f, 1f);
            VehicleThrottle = Mathf.Clamp(throttle, -1f, 1f);
            VehicleDriftHeld = drift;

            if (_input != null)
            {
                _input.ApplyRemoteState(move, Vector2.zero, sprint, grab, grab, false);
            }
        }

        public void TriggerDiscreteAction(string action)
        {
            if (string.IsNullOrEmpty(action)) return;

            switch (action)
            {
                case "jump":
                    _input?.TriggerRemoteJump();
                    break;

                case "roll":
                    _input?.TriggerRemoteDodge();
                    break;

                case "kick":
                    _input?.TriggerRemoteKick();
                    break;

                case "headbutt":
                    _input?.TriggerRemoteHeadbutt();
                    break;

                case "punch":
                    if (_grab != null && _grab.IsHoldingObject)
                    {
                        _grab.TriggerRemoteThrow();
                    }
                    else
                    {
                        _input?.TriggerRemotePunchLeft();
                    }
                    break;

                case "interact":
                    _interactQueued = true;
                    break;

                case "respawn":
                    _respawnQueued = true;
                    break;
            }
        }

        public bool ConsumeInteractPressed()
        {
            if (!_interactQueued) return false;
            _interactQueued = false;
            return true;
        }

        public bool ConsumeRespawnPressed()
        {
            if (!_respawnQueued) return false;
            _respawnQueued = false;
            return true;
        }

        public void SetControlMode(string mode)
        {
            string normalized = mode == "vehicle" ? "vehicle" : "foot";
            if (CurrentMode == normalized) return;
            CurrentMode = normalized;
            _server?.SendStateToPhone(ClientId, CurrentMode, AccentColorHex, 30);
        }

        public void SendVibrate(int milliseconds)
        {
            _server?.SendVibrateToPhone(ClientId, milliseconds);
        }
    }
}
