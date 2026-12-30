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
using PlushWorld.Maps;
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
            "Gira (Girafa)",
            "Bento (Urso)",
            "Dino (Dinossauro)",
            "Pipoca (Coelho)",
            "Tico (Elefante)"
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
            new Vector3(-3.8f, 0.20f,  0.0f),
            new Vector3( 3.8f, 0.20f,  0.0f),
            new Vector3( 0.0f, 0.20f, -3.8f),
            new Vector3( 0.0f, 0.20f,  3.8f),
            new Vector3(-2.7f, 0.20f, -2.7f),
            new Vector3( 2.7f, 0.20f, -2.7f),
            new Vector3( 2.7f, 0.20f,  2.7f),
            new Vector3(-2.7f, 0.20f,  2.7f)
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

        public readonly NetworkVariable<int> VehicleIndex = new NetworkVariable<int>(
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

        // Preserved state when swapping character prefabs live on the server
        private bool _hasPreservedSwapState;
        private int _swapSlot;
        private string _swapName;
        private int _swapColorIndex;
        private int _swapCharacterIndex;
        private int _swapVehicleIndex;
        private int _swapWins;
        private bool _swapReady;
        private Vector3 _swapWorldPos;
        private float _swapYaw;

        public void SetPreservedSwapState(
            int slot,
            string playerName,
            int colorIndex,
            int characterIndex,
            int wins,
            bool isReady,
            Vector3 worldPos,
            float yaw,
            int vehicleIndex = 0)
        {
            _hasPreservedSwapState = true;
            _swapSlot = slot;
            _swapName = playerName;
            _swapColorIndex = colorIndex;
            _swapCharacterIndex = characterIndex;
            _swapVehicleIndex = Mathf.Clamp(vehicleIndex, 0, 1);
            _swapWins = wins;
            _swapReady = isReady;
            _swapWorldPos = worldPos;
            _swapYaw = yaw;
        }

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
                int slot;
                if (_hasPreservedSwapState)
                {
                    slot = _swapSlot;
                    PlayerSlot.Value = slot;
                    ColorIndex.Value = _swapColorIndex;
                    CharacterIndex.Value = _swapCharacterIndex;
                    VehicleIndex.Value = _swapVehicleIndex;
                    Wins.Value = _swapWins;
                    IsReady.Value = _swapReady;
                    PlayerName.Value = string.IsNullOrWhiteSpace(_swapName) ? $"Jogador {slot + 1}" : _swapName;
                }
                else
                {
                    slot = AssignAvailableSlot();
                    PlayerSlot.Value = slot;
                    ColorIndex.Value = slot % PlushTintColors.Length;
                    if (PlayerName.Value.Length == 0)
                    {
                        PlayerName.Value = $"Jogador {slot + 1}";
                    }
                }

                GameObject proxyGo = new GameObject("ServerCameraProxy");
                proxyGo.transform.SetParent(transform, false);
                float initialYaw = _hasPreservedSwapState ? _swapYaw : SpawnYaws[slot % SpawnYaws.Length];
                proxyGo.transform.rotation = Quaternion.Euler(0f, initialYaw, 0f);
                _serverCameraProxy = proxyGo.transform;

                if (_hasPreservedSwapState)
                {
                    Quaternion rot = Quaternion.Euler(0f, _swapYaw, 0f);
                    if (_ragdoll != null) _ragdoll.ResetPoseToSpawn(_swapWorldPos, rot);
                    else transform.SetPositionAndRotation(_swapWorldPos, rot);
                    if (_locomotion != null) _locomotion.ResetLocomotionState(_swapYaw);
                    _hasPreservedSwapState = false;
                }
                else
                {
                    MoveToSlotSpawn(slot);
                }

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
                    SetVehicleIndexRpc(OnlineSessionController.GetSavedVehicleIndex());
                    if (OnlineSessionController.LocalCharacterIndex != CharacterIndex.Value &&
                        OnlineSessionController.LocalCharacterIndex >= 0 &&
                        OnlineSessionController.LocalCharacterIndex < AvailableCharacters.Length)
                    {
                        bool prefabAlreadyMatches = DoesPrefabMatchCharacterIndex(gameObject.name, OnlineSessionController.LocalCharacterIndex);
                        if (!prefabAlreadyMatches)
                        {
                            StartCoroutine(DeferredInitialCharacterSwap(OnlineSessionController.LocalCharacterIndex));
                        }
                        else if (IsServer)
                        {
                            CharacterIndex.Value = OnlineSessionController.LocalCharacterIndex;
                        }
                    }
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

        private static bool DoesPrefabMatchCharacterIndex(string objName, int index)
        {
            if (string.IsNullOrEmpty(objName)) return false;
            return index switch
            {
                0 => objName.IndexOf("Gira", System.StringComparison.OrdinalIgnoreCase) >= 0,
                1 => objName.IndexOf("Bento", System.StringComparison.OrdinalIgnoreCase) >= 0,
                2 => objName.IndexOf("Dino", System.StringComparison.OrdinalIgnoreCase) >= 0,
                3 => objName.IndexOf("Pipoca", System.StringComparison.OrdinalIgnoreCase) >= 0,
                4 => objName.IndexOf("Tico", System.StringComparison.OrdinalIgnoreCase) >= 0,
                _ => false
            };
        }

        private IEnumerator DeferredInitialCharacterSwap(int targetIndex)
        {
            yield return null;
            if (IsSpawned && IsOwner && CharacterIndex.Value != targetIndex)
            {
                SetCharacterIndexRpc(targetIndex);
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
            int targetIdx = ((index % count) + count) % count;

            if (OnlineSessionController.Instance != null && targetIdx != CharacterIndex.Value)
            {
                OnlineSessionController.Instance.ServerSwapPlayerCharacter(this, targetIdx);
                return;
            }

            CharacterIndex.Value = targetIdx;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        public void SetColorIndexRpc(int index)
        {
            int count = PlushTintColors.Length;
            if (count <= 0) return;
            ColorIndex.Value = ((index % count) + count) % count;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        public void SetVehicleIndexRpc(int index)
        {
            VehicleIndex.Value = Mathf.Clamp(index, 0, 1);
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        public void SetReadyRpc(bool ready)
        {
            IsReady.Value = ready;
        }

        [Rpc(SendTo.Server, Delivery = RpcDelivery.Reliable, InvokePermission = RpcInvokePermission.Owner)]
        public void RequestThrowPropRpc(
            ulong propNetworkObjectId,
            Vector3 propWorldPos,
            Vector3 launchVelocity,
            Vector3 angularVelocity,
            float mass,
            bool armProjectileImpact,
            bool isRubberBone)
        {
            Rigidbody targetRb = null;
            GameObject targetGo = null;

            if (propNetworkObjectId != 0 &&
                NetworkManager.Singleton != null &&
                NetworkManager.Singleton.SpawnManager != null &&
                NetworkManager.Singleton.SpawnManager.SpawnedObjects.TryGetValue(propNetworkObjectId, out NetworkObject netObj) &&
                netObj != null)
            {
                targetGo = netObj.gameObject;
                targetRb = netObj.GetComponent<Rigidbody>();
            }
            else
            {
                // Fallback for non-networked scene props (e.g., Lobby boxes/barrels)
                float bestSq = 4.0f;
                foreach (GrabbableObject g in FindObjectsByType<GrabbableObject>(FindObjectsSortMode.None))
                {
                    if (g == null || g.Rb == null || g.Rb.isKinematic) continue;
                    float dSq = (g.transform.position - propWorldPos).sqrMagnitude;
                    if (dSq < bestSq)
                    {
                        bestSq = dSq;
                        targetGo = g.gameObject;
                        targetRb = g.Rb;
                    }
                }
            }

            if (targetRb != null && !targetRb.isKinematic)
            {
                // Clamp velocity server-side against cheating/explosions
                float maxAllowed = mass <= 6.0f ? 24.0f : 6.5f;
                Vector3 clampedVel = Vector3.ClampMagnitude(launchVelocity, maxAllowed);
#if UNITY_6000_0_OR_NEWER
                targetRb.linearVelocity = Vector3.zero;
#else
                targetRb.velocity = Vector3.zero;
#endif
                targetRb.AddForce(clampedVel, ForceMode.VelocityChange);
                targetRb.angularVelocity = Vector3.ClampMagnitude(angularVelocity, 16f);

                if (armProjectileImpact && targetGo != null)
                {
                    ThrownProjectileImpact.Arm(targetGo, transform, mass, 1.5f);
                }
                else if (isRubberBone && PlushWorld.Maps.BackyardDogController.Instance != null)
                {
                    PlushWorld.Maps.BackyardDogController.Instance.RegisterBoneBait(targetRb.position);
                }
            }

            PlayThrowSfxClientRpc(propWorldPos);
        }

        [Rpc(SendTo.ClientsAndHost)]
        public void PlayThrowSfxClientRpc(Vector3 worldPos)
        {
            PlushWorld.Audio.AudioManager.Instance?.PlayThrow(worldPos);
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

            if (!OnlineSessionController.IsInLobbyScene &&
                MapSpawnPointRegistry.Instance != null &&
                MapSpawnPointRegistry.Instance.TryGetSpawn(slot, out _, out Quaternion mapRot))
            {
                return mapRot.eulerAngles.y;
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
            else if (!OnlineSessionController.IsInLobbyScene &&
                     MapSpawnPointRegistry.Instance != null &&
                     MapSpawnPointRegistry.Instance.TryGetSpawn(slot, out Vector3 mapPos, out Quaternion mapRot))
            {
                pos = mapPos;
                rot = mapRot;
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

            if (_locomotion != null)
            {
                _locomotion.ResetLocomotionState(rot.eulerAngles.y);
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
            // Unlock player input immediately on local player spawn
            PlushInputHandler.BlockMouseGameplayInput = false;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            ThirdPersonPlushCamera cam = null;
            if (UnityEngine.Camera.main != null)
            {
                cam = UnityEngine.Camera.main.GetComponent<ThirdPersonPlushCamera>();
                if (cam == null)
                {
                    cam = UnityEngine.Camera.main.gameObject.AddComponent<ThirdPersonPlushCamera>();
                }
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
