using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using PlushWorld.Camera;
using PlushWorld.Combat;
using PlushWorld.Health;
using PlushWorld.Input;
using PlushWorld.Lobby;
using PlushWorld.Ragdoll;

namespace PlushWorld.Networking
{
    /// <summary>
    /// Handles per-player slot assignment (up to 8 players), character/name/ready sync,
    /// lobby-safe mode (no deaths/wins), scene transitions, full-screen behind-the-back camera ownership,
    /// and client-to-server input RPCs.
    /// </summary>
    [RequireComponent(typeof(ActiveRagdollController))]
    [RequireComponent(typeof(PlushInputHandler))]
    public class NetworkPlushPlayer : NetworkBehaviour
    {
        private const byte ActionJump = 0;
        private const byte ActionDodge = 1;
        private const byte ActionPunchLeft = 2;
        private const byte ActionPunchRight = 3;
        private const byte ActionKick = 4;
        private const byte ActionHeadbutt = 5;

        public const int MaxPlayers = 8;

        public static readonly string[] AvailableCharacters =
        {
            "Gira (Girafa)"
        };

        public static readonly string[] AvailableColorNames =
        {
            "Amarelo",
            "Azul Céu",
            "Menta",
            "Rosa",
            "Pêssego",
            "Lavanda",
            "Ciano",
            "Coral"
        };

        private static readonly Vector3[] SpawnPositions =
        {
            new Vector3(-3.8f, 0.15f,  0.0f),
            new Vector3( 3.8f, 0.15f,  0.0f),
            new Vector3( 0.0f, 0.15f, -3.8f),
            new Vector3( 0.0f, 0.15f,  3.8f),
            new Vector3(-2.7f, 0.15f, -2.7f),
            new Vector3( 2.7f, 0.15f, -2.7f),
            new Vector3( 2.7f, 0.15f,  2.7f),
            new Vector3(-2.7f, 0.15f,  2.7f)
        };

        private static readonly float[] SpawnYaws =
        {
            90f, -90f, 0f, 180f, 45f, -45f, -135f, 135f
        };

        private static readonly Color[] PlushTintColors =
        {
            new Color(1.00f, 1.00f, 1.00f, 1f), // P1 Yellow (original)
            new Color(0.70f, 0.90f, 1.00f, 1f), // P2 Sky Blue
            new Color(0.74f, 1.00f, 0.78f, 1f), // P3 Mint Green
            new Color(1.00f, 0.76f, 0.86f, 1f), // P4 Pink
            new Color(1.00f, 0.82f, 0.62f, 1f), // P5 Peach/Orange
            new Color(0.84f, 0.76f, 1.00f, 1f), // P6 Lavender
            new Color(0.70f, 1.00f, 0.96f, 1f), // P7 Cyan
            new Color(1.00f, 0.72f, 0.72f, 1f)  // P8 Coral Red
        };

        private static readonly Color[] UiColors =
        {
            new Color(0.96f, 0.78f, 0.28f, 1f),
            new Color(0.35f, 0.78f, 0.98f, 1f),
            new Color(0.35f, 0.90f, 0.48f, 1f),
            new Color(0.98f, 0.46f, 0.70f, 1f),
            new Color(0.98f, 0.60f, 0.24f, 1f),
            new Color(0.68f, 0.50f, 0.98f, 1f),
            new Color(0.28f, 0.90f, 0.86f, 1f),
            new Color(0.95f, 0.36f, 0.36f, 1f)
        };

        [SerializeField, Range(15f, 60f)] private float inputSendRateHz = 30f;
        [SerializeField] private float clientMouseLiftSensitivity = 0.0065f;
        [SerializeField] private float clientGamepadLiftSpeed = 1.6f;

        public readonly NetworkVariable<int> PlayerSlot = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> NetIsKnockedOut = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<float> NetHealth = new NetworkVariable<float>(
            100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> Wins = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<FixedString32Bytes> PlayerName = new NetworkVariable<FixedString32Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> CharacterIndex = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> IsReady = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<int> ColorIndex = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private ActiveRagdollController _ragdoll;
        private NetworkRagdollSync _ragdollSync;
        private PlushInputHandler _input;
        private PlushLocomotion _locomotion;
        private CombatSystem _combat;
        private GrabSystem _grab;
        private HealthSystem _health;
        private PlushDamageFlash _damageFlash;
        private PlushDizzyEffect _dizzyEffect;
        private PlushImpactVFX _impactVfx;

        private Transform _serverCameraProxy;
        private ThirdPersonPlushCamera _ownerCamera;
        private float _inputSendAccumulator;
        private float _clientLiftTarget;
        private Coroutine _boxJumpCoroutine;

        public string DisplayName =>
            PlayerName.Value.Length > 0
                ? PlayerName.Value.ToString()
                : $"Jogador {PlayerSlot.Value + 1}";

        public Color UiColor => UiColors[Mathf.Clamp(ColorIndex.Value, 0, UiColors.Length - 1)];

        private void Awake()
        {
            _ragdoll = GetComponent<ActiveRagdollController>();
            _ragdollSync = GetComponent<NetworkRagdollSync>();
            _input = GetComponent<PlushInputHandler>();
            _locomotion = GetComponent<PlushLocomotion>();
            _combat = GetComponent<CombatSystem>();
            _grab = GetComponent<GrabSystem>();
            _health = GetComponent<HealthSystem>();
            _damageFlash = GetComponent<PlushDamageFlash>();
            _dizzyEffect = GetComponent<PlushDizzyEffect>();
            _impactVfx = GetComponent<PlushImpactVFX>();
        }

        public override void OnNetworkSpawn()
        {
            PlayerSlot.OnValueChanged += HandleSlotChanged;
            NetIsKnockedOut.OnValueChanged += HandleKnockedOutChanged;
            PlayerName.OnValueChanged += HandleNameChanged;
            ColorIndex.OnValueChanged += HandleColorChanged;
            CharacterIndex.OnValueChanged += HandleCharacterChanged;

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnLoadEventCompleted += HandleSceneLoadCompleted;
            }

            if (_impactVfx != null)
            {
                _impactVfx.SetAutoVfxEnabled(false);
            }

            if (IsServer)
            {
                int slot = AssignAvailableSlot();
                PlayerSlot.Value = slot;
                ColorIndex.Value = slot % PlushTintColors.Length;
                if (PlayerName.Value.Length == 0)
                {
                    PlayerName.Value = $"Jogador {slot + 1}";
                }

                GameObject proxyGo = new GameObject("ServerCameraProxy");
                proxyGo.transform.SetParent(transform, false);
                proxyGo.transform.rotation = Quaternion.Euler(0f, SpawnYaws[slot % SpawnYaws.Length], 0f);
                _serverCameraProxy = proxyGo.transform;

                MoveToSlotSpawn(slot);
                UpdateLobbySafetyState();

                if (_locomotion != null && !IsOwner)
                {
                    _locomotion.SetCameraTransform(_serverCameraProxy);
                }

                SubscribeServerGameplayEvents();
            }

            ApplySlotAppearance(PlayerSlot.Value);

            if (IsOwner)
            {
                SetupOwnerCamera();
                _input.SetRemoteControlled(false);

                string desiredName = string.IsNullOrWhiteSpace(OnlineSessionController.LocalPlayerName)
                    ? $"Jogador {PlayerSlot.Value + 1}"
                    : OnlineSessionController.LocalPlayerName.Trim();
                if (desiredName.Length > 18) desiredName = desiredName.Substring(0, 18);
                if (IsNetworkActive)
                {
                    SetPlayerNameRpc(desiredName);
                }

                if (!IsServer)
                {
                    SubscribeClientInputActions();
                }
            }
            else
            {
                _input.SetRemoteControlled(true);
            }

            if (_dizzyEffect != null)
            {
                _dizzyEffect.SetDizzyVisible(NetIsKnockedOut.Value);
            }
        }

        public override void OnNetworkDespawn()
        {
            PlayerSlot.OnValueChanged -= HandleSlotChanged;
            NetIsKnockedOut.OnValueChanged -= HandleKnockedOutChanged;
            PlayerName.OnValueChanged -= HandleNameChanged;
            ColorIndex.OnValueChanged -= HandleColorChanged;
            CharacterIndex.OnValueChanged -= HandleCharacterChanged;

            if (_boxJumpCoroutine != null)
            {
                StopCoroutine(_boxJumpCoroutine);
                _boxJumpCoroutine = null;
            }

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.SceneManager != null)
            {
                NetworkManager.Singleton.SceneManager.OnLoadEventCompleted -= HandleSceneLoadCompleted;
            }

            if (IsServer)
            {
                UnsubscribeServerGameplayEvents();
            }

            if (IsOwner && !IsServer)
            {
                UnsubscribeClientInputActions();
            }
        }

        private void HandleSceneLoadCompleted(
            string sceneName,
            LoadSceneMode loadSceneMode,
            List<ulong> clientsCompleted,
            List<ulong> clientsTimedOut)
        {
            if (IsServer)
            {
                UpdateLobbySafetyState();
                if (OnlineSessionController.IsInLobbyScene)
                {
                    Wins.Value = 0;
                    IsReady.Value = false;
                }
                RespawnAtSlot();
            }

            if (IsOwner)
            {
                SetupOwnerCamera();
            }
        }

        private void UpdateLobbySafetyState()
        {
            if (_health != null)
            {
                _health.SetDamageEnabled(true);
                _health.SetQuickLobbyWakeup(OnlineSessionController.IsInLobbyScene);
            }
        }

        public void RespawnAtSlot()
        {
            if (!IsServer) return;

            int slot = Mathf.Clamp(PlayerSlot.Value, 0, SpawnYaws.Length - 1);
            float spawnYaw = GetCurrentSlotYaw(slot);

            if (_grab != null) _grab.ForceRelease();
            if (_combat != null) _combat.ForceCancelAttack();

            MoveToSlotSpawn(slot);

            if (_locomotion != null) _locomotion.ResetLocomotionState(spawnYaw);

            if (_health != null)
            {
                _health.Revive();
                NetHealth.Value = _health.CurrentHealth;
                NetIsKnockedOut.Value = false;
            }

            if (_serverCameraProxy != null)
            {
                _serverCameraProxy.rotation = Quaternion.Euler(0f, spawnYaw, 0f);
            }

            if (_ragdollSync != null)
            {
                _ragdollSync.ForceImmediateSnapshot();
            }

            if (IsNetworkActive)
            {
                SnapCameraBehindRpc(spawnYaw);
            }
        }

        [Rpc(SendTo.Owner, Delivery = RpcDelivery.Reliable)]
        private void SnapCameraBehindRpc(float spawnYaw)
        {
            if (_ownerCamera != null)
            {
                _ownerCamera.SnapBehindYaw(spawnYaw);
            }
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        public void SetPlayerNameRpc(FixedString32Bytes newName)
        {
            string clean = newName.ToString().Trim();
            if (string.IsNullOrEmpty(clean))
            {
                clean = $"Jogador {PlayerSlot.Value + 1}";
            }
            if (clean.Length > 18) clean = clean.Substring(0, 18);
            PlayerName.Value = clean;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        public void SetCharacterIndexRpc(int index)
        {
            int count = AvailableCharacters.Length;
            if (count <= 0) return;
            CharacterIndex.Value = ((index % count) + count) % count;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        public void SetColorIndexRpc(int index)
        {
            int count = PlushTintColors.Length;
            if (count <= 0) return;
            ColorIndex.Value = ((index % count) + count) % count;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        public void SetReadyRpc(bool ready)
        {
            IsReady.Value = ready;
        }

        public void ServerCycleCharacter(int delta)
        {
            if (!IsServer) return;
            int count = AvailableCharacters.Length;
            if (count <= 0) return;
            CharacterIndex.Value = ((CharacterIndex.Value + delta) % count + count) % count;
        }

        public void ServerCycleColor(int delta)
        {
            if (!IsServer) return;
            int count = PlushTintColors.Length;
            if (count <= 0) return;
            ColorIndex.Value = ((ColorIndex.Value + delta) % count + count) % count;
        }

        private int AssignAvailableSlot()
        {
            bool[] used = new bool[MaxPlayers];
            if (NetworkManager.Singleton != null)
            {
                foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
                {
                    if (client.PlayerObject == null || client.PlayerObject == NetworkObject) continue;
                    if (client.PlayerObject.TryGetComponent(out NetworkPlushPlayer other))
                    {
                        int s = other.PlayerSlot.Value;
                        if (s >= 0 && s < used.Length) used[s] = true;
                    }
                }
            }

            for (int i = 0; i < used.Length; i++)
            {
                if (!used[i]) return i;
            }
            return (int)(OwnerClientId % MaxPlayers);
        }

        private float GetCurrentSlotYaw(int slot)
        {
            if (OnlineSessionController.IsInLobbyScene &&
                LobbySpawnBoxManager.Instance != null &&
                LobbySpawnBoxManager.Instance.TryGetBoxSpawn(slot, out _, out Quaternion boxRot))
            {
                return boxRot.eulerAngles.y;
            }

            int idx = Mathf.Clamp(slot, 0, SpawnYaws.Length - 1);
            return SpawnYaws[idx];
        }

        private void MoveToSlotSpawn(int slot)
        {
            if (_boxJumpCoroutine != null)
            {
                StopCoroutine(_boxJumpCoroutine);
                _boxJumpCoroutine = null;
            }

            Vector3 boxPos = default;
            Quaternion boxRot = Quaternion.identity;
            bool useLobbyBox =
                OnlineSessionController.IsInLobbyScene &&
                LobbySpawnBoxManager.Instance != null &&
                LobbySpawnBoxManager.Instance.TryGetBoxSpawn(slot, out boxPos, out boxRot);

            Vector3 pos;
            Quaternion rot;
            if (useLobbyBox)
            {
                pos = boxPos;
                rot = boxRot;
            }
            else
            {
                int idx = Mathf.Clamp(slot, 0, SpawnPositions.Length - 1);
                pos = SpawnPositions[idx];
                rot = Quaternion.Euler(0f, SpawnYaws[idx], 0f);
            }

            if (_serverCameraProxy != null)
            {
                _serverCameraProxy.rotation = Quaternion.Euler(0f, rot.eulerAngles.y, 0f);
            }

            if (_ragdoll != null)
            {
                _ragdoll.ResetPoseToSpawn(pos, rot);
            }
            else
            {
                transform.SetPositionAndRotation(pos, rot);
            }

            if (useLobbyBox && IsSpawned && IsServer)
            {
                _boxJumpCoroutine = StartCoroutine(PopOutOfBoxRoutine(slot));
            }
        }

        private IEnumerator PopOutOfBoxRoutine(int slot)
        {
            yield return new WaitForSeconds(0.55f);
            _boxJumpCoroutine = null;

            if (!IsSpawned || !IsServer || !OnlineSessionController.IsInLobbyScene) yield break;

            if (LobbySpawnBoxManager.Instance != null)
            {
                LobbySpawnBoxManager.Instance.TriggerBoxPop(slot);
            }

            if (_ragdoll != null)
            {
                _ragdoll.LaunchWithVelocity(new Vector3(0f, 3.2f, -4.3f));
            }
        }

        private void HandleSlotChanged(int previous, int current) => ApplySlotAppearance(current);

        private void HandleColorChanged(int previous, int current) => ApplyVisualColor();

        private void HandleCharacterChanged(int previous, int current)
        {
            // Reserved for future multi-character mesh swapping.
        }

        private void HandleNameChanged(FixedString32Bytes previous, FixedString32Bytes current)
        {
            if (_health != null)
            {
                _health.ConfigureIdentity(DisplayName, UiColor);
            }
        }

        private void HandleKnockedOutChanged(bool previous, bool current)
        {
            if (_dizzyEffect != null)
            {
                _dizzyEffect.SetDizzyVisible(current);
            }
        }

        private void ApplySlotAppearance(int slot)
        {
            int idx = Mathf.Clamp(slot, 0, MaxPlayers - 1);
            int layer = GetLayerForSlot(idx);
            SetLayerRecursive(gameObject, layer);
            ApplyVisualColor();
        }

        private void ApplyVisualColor()
        {
            int colorIdx = Mathf.Clamp(ColorIndex.Value, 0, PlushTintColors.Length - 1);
            Color tint = PlushTintColors[colorIdx];
            Color uiCol = UiColors[colorIdx];

            if (_damageFlash != null)
            {
                _damageFlash.SetBaseTint(tint);
            }
            if (_health != null)
            {
                _health.ConfigureIdentity(DisplayName, uiCol);
            }
        }

        private static int GetLayerForSlot(int slot)
        {
            if (slot < 4) return 8 + slot;      // Player1..Player4
            return 14 + (slot - 4);             // Player5..Player8
        }

        private void SetupOwnerCamera()
        {
            ThirdPersonPlushCamera cam = null;
            if (UnityEngine.Camera.main != null)
            {
                cam = UnityEngine.Camera.main.GetComponent<ThirdPersonPlushCamera>();
            }
            if (cam == null)
            {
                cam = FindFirstObjectByType<ThirdPersonPlushCamera>();
            }

            if (cam != null)
            {
                _ownerCamera = cam;
                int envLayer = LayerMask.NameToLayer("Environment");
                int envMask = (1 << 0) | (envLayer >= 0 ? (1 << envLayer) : 0);
                cam.ConfigureTarget(_ragdoll, _input, new Rect(0f, 0f, 1f, 1f), envMask);
                cam.SnapBehindYaw(GetCurrentSlotYaw(PlayerSlot.Value));

                if (IsServer && _locomotion != null)
                {
                    _locomotion.SetCameraTransform(cam.transform);
                }

                if (_impactVfx != null)
                {
                    _impactVfx.AssignCamera(cam);
                }
            }
        }

        private void SubscribeServerGameplayEvents()
        {
            if (_health != null)
            {
                _health.OnHealthChanged += HandleServerHealthChanged;
                _health.OnDamaged += HandleServerDamaged;
                _health.OnKnockedOut += HandleServerKnockedOut;
                _health.OnRevived += HandleServerRevived;
            }

            if (_combat != null)
            {
                _combat.OnAttackLanded += HandleServerAttackLanded;
            }
        }

        private void UnsubscribeServerGameplayEvents()
        {
            if (_health != null)
            {
                _health.OnHealthChanged -= HandleServerHealthChanged;
                _health.OnDamaged -= HandleServerDamaged;
                _health.OnKnockedOut -= HandleServerKnockedOut;
                _health.OnRevived -= HandleServerRevived;
            }

            if (_combat != null)
            {
                _combat.OnAttackLanded -= HandleServerAttackLanded;
            }
        }

        private void HandleServerHealthChanged(float current, float max) => NetHealth.Value = current;
        private void HandleServerKnockedOut() => NetIsKnockedOut.Value = true;
        private void HandleServerRevived() => NetIsKnockedOut.Value = false;
        private bool IsNetworkActive =>
            IsSpawned && NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;

        private void HandleServerDamaged(AttackHitInfo hitInfo, float dmg)
        {
            if (IsNetworkActive) PlayDamageFlashRpc();
        }

        private void HandleServerAttackLanded(AttackHitInfo hitInfo)
        {
            if (IsNetworkActive) SpawnImpactVfxRpc(hitInfo.hitPoint, OwnerClientId);
        }

        private void SubscribeClientInputActions()
        {
            if (_input == null) return;
            _input.OnJumpPressed += OnClientJump;
            _input.OnDodgePressed += OnClientDodge;
            _input.OnPunchLeftPressed += OnClientPunchLeft;
            _input.OnPunchRightPressed += OnClientPunchRight;
            _input.OnKickPressed += OnClientKick;
            _input.OnHeadbuttPressed += OnClientHeadbutt;
        }

        private void UnsubscribeClientInputActions()
        {
            if (_input == null) return;
            _input.OnJumpPressed -= OnClientJump;
            _input.OnDodgePressed -= OnClientDodge;
            _input.OnPunchLeftPressed -= OnClientPunchLeft;
            _input.OnPunchRightPressed -= OnClientPunchRight;
            _input.OnKickPressed -= OnClientKick;
            _input.OnHeadbuttPressed -= OnClientHeadbutt;
        }

        private void SendActionRpc(byte action)
        {
            if (IsNetworkActive) TriggerActionRpc(action);
        }

        private void OnClientJump() => SendActionRpc(ActionJump);
        private void OnClientDodge() => SendActionRpc(ActionDodge);
        private void OnClientPunchLeft() => SendActionRpc(ActionPunchLeft);
        private void OnClientPunchRight() => SendActionRpc(ActionPunchRight);
        private void OnClientKick() => SendActionRpc(ActionKick);
        private void OnClientHeadbutt() => SendActionRpc(ActionHeadbutt);

        private void Update()
        {
            if (!IsNetworkActive) return;

            // Lobby-safe rescue if a player somehow clips out of bounds
            if (IsServer && OnlineSessionController.IsInLobbyScene && _ragdoll != null && _ragdoll.HipsRb != null)
            {
                if (_ragdoll.HipsRb.position.y < -4f)
                {
                    RespawnAtSlot();
                }
            }

            if (!IsOwner || IsServer || _input == null) return;

            UpdateClientLiftTarget();

            _inputSendAccumulator += Time.deltaTime;
            float interval = 1f / Mathf.Max(1f, inputSendRateHz);
            if (_inputSendAccumulator < interval) return;
            _inputSendAccumulator -= interval;

            float camYaw = _ownerCamera != null ? _ownerCamera.transform.eulerAngles.y : transform.eulerAngles.y;
            SubmitInputRpc(
                _input.MoveInput,
                camYaw,
                _input.IsSprinting,
                _input.IsGrabLeftHeld,
                _input.IsGrabRightHeld,
                _clientLiftTarget);
        }

        private void UpdateClientLiftTarget()
        {
            if (!_input.IsGrabHeld)
            {
                _clientLiftTarget = Mathf.MoveTowards(_clientLiftTarget, 0f, Time.deltaTime * 4f);
                return;
            }

            if (Mouse.current != null)
            {
                float dy = Mouse.current.delta.ReadValue().y;
                if (Mathf.Abs(dy) > 0.01f)
                {
                    _clientLiftTarget = Mathf.Clamp01(_clientLiftTarget + dy * clientMouseLiftSensitivity);
                }
            }

            if (Mathf.Abs(_input.LookInput.y) > 0.15f)
            {
                _clientLiftTarget = Mathf.Clamp01(_clientLiftTarget + _input.LookInput.y * clientGamepadLiftSpeed * Time.deltaTime);
            }
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable, InvokePermission = RpcInvokePermission.Owner)]
        private void SubmitInputRpc(
            Vector2 move,
            float cameraYaw,
            bool sprint,
            bool grabLeft,
            bool grabRight,
            float liftTarget)
        {
            if (_serverCameraProxy != null)
            {
                _serverCameraProxy.rotation = Quaternion.Euler(0f, cameraYaw, 0f);
            }

            _input.ApplyRemoteState(move, Vector2.zero, sprint, grabLeft, grabRight, liftKey: false);

            if (_grab != null)
            {
                _grab.SetExternalLiftTarget(liftTarget);
            }
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        private void TriggerActionRpc(byte actionCode)
        {
            switch (actionCode)
            {
                case ActionJump: _input.TriggerRemoteJump(); break;
                case ActionDodge: _input.TriggerRemoteDodge(); break;
                case ActionPunchLeft: _input.TriggerRemotePunchLeft(); break;
                case ActionPunchRight: _input.TriggerRemotePunchRight(); break;
                case ActionKick: _input.TriggerRemoteKick(); break;
                case ActionHeadbutt: _input.TriggerRemoteHeadbutt(); break;
            }
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Reliable)]
        private void PlayDamageFlashRpc()
        {
            if (_damageFlash != null)
            {
                _damageFlash.TriggerFlash();
            }
        }

        [Rpc(SendTo.ClientsAndHost, Delivery = RpcDelivery.Unreliable)]
        private void SpawnImpactVfxRpc(Vector3 hitPoint, ulong attackerClientId)
        {
            if (_impactVfx != null)
            {
                bool isLocalAttacker = NetworkManager.Singleton != null &&
                                       NetworkManager.Singleton.LocalClientId == attackerClientId;
                _impactVfx.TriggerImpactEffect(hitPoint, applyShake: isLocalAttacker);
            }
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
            {
                SetLayerRecursive(child.gameObject, layer);
            }
        }
    }
}
