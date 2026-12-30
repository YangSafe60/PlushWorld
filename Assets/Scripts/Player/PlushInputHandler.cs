using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlushWorld.Input
{
    /// <summary>
    /// Instantiates a per-player InputActionAsset (Gameplay for P1, GameplayP2 for P2),
    /// scopes Keyboard/Mouse/Gamepad devices cleanly, and distinguishes quick mouse tap (punch)
    /// from hold-to-grab for independent left and right hands.
    /// </summary>
    public class PlushInputHandler : MonoBehaviour
    {
        [Header("Player Input Configuration")]
        [SerializeField, Min(0)] private int playerIndex = 0;
        [SerializeField] private InputActionAsset actionsAsset;
        [SerializeField, Min(0.05f)] private float mouseHoldThreshold = 0.14f;

        private InputActionAsset _runtimeAsset;
        private InputActionMap _activeMap;

        private InputAction _moveAction;
        private InputAction _sprintAction;
        private InputAction _jumpAction;
        private InputAction _dodgeAction;
        private InputAction _punchLeftAction;
        private InputAction _punchRightAction;
        private InputAction _kickAction;
        private InputAction _headbuttAction;
        private InputAction _grabLeftAction;
        private InputAction _grabRightAction;
        private InputAction _liftUpAction;
        private InputAction _lookAction;

        private bool _leftMousePending;
        private float _leftMouseDownTime;
        private bool _rightMousePending;
        private float _rightMouseDownTime;
        private bool _isRemoteControlled;

        public static bool BlockMouseGameplayInput { get; set; }

        public int PlayerIndex => playerIndex;
        public Vector2 MoveInput { get; private set; }
        public Vector2 LookInput { get; private set; }
        public bool IsSprinting { get; private set; }
        public bool IsGrabLeftHeld { get; private set; }
        public bool IsGrabRightHeld { get; private set; }
        public bool IsGrabHeld => IsGrabLeftHeld || IsGrabRightHeld;
        public bool IsLiftKeyHeld { get; private set; }

        public event Action OnJumpPressed;
        public event Action OnDodgePressed;
        public event Action OnPunchLeftPressed;
        public event Action OnPunchRightPressed;
        public event Action OnKickPressed;
        public event Action OnHeadbuttPressed;
        public event Action<bool> OnGrabLeftChanged;
        public event Action<bool> OnGrabRightChanged;
        public event Action<bool> OnGrabChanged;

        public void ConfigurePlayer(int index, InputActionAsset asset)
        {
            playerIndex = Mathf.Max(0, index);
            if (asset != null)
            {
                actionsAsset = asset;
            }
        }

        public void SetRemoteControlled(bool remote)
        {
            _isRemoteControlled = remote;
            if (remote)
            {
                _leftMousePending = false;
                _rightMousePending = false;
                _activeMap?.Disable();
            }
            else if (isActiveAndEnabled)
            {
                ResolveActions();
                ConfigureDevices();
            }
        }

        public void ApplyRemoteState(Vector2 move, Vector2 look, bool sprint, bool grabLeft, bool grabRight, bool liftKey)
        {
            MoveInput = move;
            LookInput = look;
            IsSprinting = sprint;
            IsLiftKeyHeld = liftKey;
            SetGrabLeft(grabLeft);
            SetGrabRight(grabRight);
        }

        public void TriggerRemoteJump() => OnJumpPressed?.Invoke();
        public void TriggerRemoteDodge() => OnDodgePressed?.Invoke();
        public void TriggerRemotePunchLeft() => OnPunchLeftPressed?.Invoke();
        public void TriggerRemotePunchRight() => OnPunchRightPressed?.Invoke();
        public void TriggerRemoteKick() => OnKickPressed?.Invoke();
        public void TriggerRemoteHeadbutt() => OnHeadbuttPressed?.Invoke();

        private void Awake()
        {
            ResolveActions();
        }

        private void OnEnable()
        {
            if (!_isRemoteControlled)
            {
                ResolveActions();
                ConfigureDevices();
            }
            Subscribe();
            InputSystem.onDeviceChange += HandleDeviceChange;
        }

        private void OnDisable()
        {
            InputSystem.onDeviceChange -= HandleDeviceChange;
            Unsubscribe();
            _activeMap?.Disable();

            MoveInput = Vector2.zero;
            LookInput = Vector2.zero;
            IsSprinting = false;
            IsLiftKeyHeld = false;
            _leftMousePending = false;
            _rightMousePending = false;
            SetGrabLeft(false);
            SetGrabRight(false);
        }

        private void OnDestroy()
        {
            if (_runtimeAsset != null)
            {
                _runtimeAsset.Disable();
                Destroy(_runtimeAsset);
                _runtimeAsset = null;
            }
        }

        private void Update()
        {
            if (_isRemoteControlled) return;

            float now = Time.unscaledTime;

            if (_leftMousePending && (now - _leftMouseDownTime) >= mouseHoldThreshold)
            {
                _leftMousePending = false;
                SetGrabLeft(true);
            }

            if (_rightMousePending && (now - _rightMouseDownTime) >= mouseHoldThreshold)
            {
                _rightMousePending = false;
                SetGrabRight(true);
            }

            // Sync live rebindable actions from InputRebindManager for Player 1 (Keyboard/Mouse + Gamepad)
            if (playerIndex == 0 && InputRebindManager.Instance != null && !InputRebindManager.Instance.IsRebinding)
            {
                PollUnifiedRebindManager(InputRebindManager.Instance);
            }
        }

        private void PollUnifiedRebindManager(InputRebindManager mgr)
        {
            if (mgr.PlayerMove != null)
            {
                Vector2 v = mgr.PlayerMove.ReadValue<Vector2>();
                if (v.sqrMagnitude > 0.001f || MoveInput.sqrMagnitude > 0.001f)
                {
                    MoveInput = Vector2.ClampMagnitude(v, 1f);
                }
            }

            if (mgr.PlayerLook != null && mgr.IsUsingGamepad)
            {
                LookInput = mgr.PlayerLook.ReadValue<Vector2>();
            }

            if (mgr.PlayerSprint != null)
            {
                IsSprinting = mgr.PlayerSprint.IsPressed();
            }

            if (mgr.PlayerJump != null && mgr.PlayerJump.WasPressedThisFrame())
            {
                OnJumpPressed?.Invoke();
            }

            if (mgr.PlayerRoll != null && mgr.PlayerRoll.WasPressedThisFrame())
            {
                OnDodgePressed?.Invoke();
            }

            if (!BlockMouseGameplayInput)
            {
                if (mgr.PlayerPunch != null && mgr.PlayerPunch.WasPressedThisFrame())
                {
                    OnPunchLeftPressed?.Invoke();
                }

                if (mgr.PlayerGrab != null)
                {
                    bool grabNow = mgr.PlayerGrab.IsPressed();
                    if (grabNow != IsGrabRightHeld)
                    {
                        SetGrabRight(grabNow);
                    }
                }
            }
        }

        private void HandleDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added ||
                change == InputDeviceChange.Removed ||
                change == InputDeviceChange.Reconnected ||
                change == InputDeviceChange.Disconnected)
            {
                ConfigureDevices();
            }
        }

        private void ResolveActions()
        {
            if (_runtimeAsset == null)
            {
                if (actionsAsset == null)
                {
                    Debug.LogError($"[{nameof(PlushInputHandler)}] No InputActionAsset assigned on '{name}'.", this);
                    return;
                }
                _runtimeAsset = Instantiate(actionsAsset);
            }

            if (_activeMap == null)
            {
                string mapName = playerIndex == 1 ? "GameplayP2" : "Gameplay";
                _activeMap = _runtimeAsset.FindActionMap(mapName, throwIfNotFound: false)
                             ?? _runtimeAsset.FindActionMap("Gameplay", throwIfNotFound: false);

                if (_activeMap == null)
                {
                    Debug.LogError($"[{nameof(PlushInputHandler)}] ActionMap '{mapName}' not found.", this);
                    return;
                }

                _moveAction = _activeMap.FindAction("Move");
                _sprintAction = _activeMap.FindAction("Sprint");
                _jumpAction = _activeMap.FindAction("Jump");
                _dodgeAction = _activeMap.FindAction("Dodge");
                _punchLeftAction = _activeMap.FindAction("PunchLeft");
                _punchRightAction = _activeMap.FindAction("PunchRight");
                _kickAction = _activeMap.FindAction("Kick");
                _headbuttAction = _activeMap.FindAction("Headbutt");
                _grabLeftAction = _activeMap.FindAction("GrabLeft");
                _grabRightAction = _activeMap.FindAction("GrabRight");
                _liftUpAction = _activeMap.FindAction("LiftUp");
                _lookAction = _activeMap.FindAction("Look");
            }

            if (!_isRemoteControlled)
            {
                _activeMap.Enable();
            }
        }

        private void ConfigureDevices()
        {
            if (_runtimeAsset == null || _isRemoteControlled) return;

            int totalPlayers = FindObjectsByType<PlushInputHandler>(FindObjectsSortMode.None).Length;
            List<InputDevice> devices = new List<InputDevice>();

            if (Keyboard.current != null)
            {
                devices.Add(Keyboard.current);
            }

            if (playerIndex == 0 && Mouse.current != null)
            {
                devices.Add(Mouse.current);
            }

            int gamepadCount = Gamepad.all.Count;
            if (gamepadCount >= 2 && playerIndex < gamepadCount)
            {
                devices.Add(Gamepad.all[playerIndex]);
            }
            else if (gamepadCount == 1)
            {
                if ((totalPlayers > 1 && playerIndex == 1) || (totalPlayers <= 1 && playerIndex == 0))
                {
                    devices.Add(Gamepad.all[0]);
                }
            }

            _runtimeAsset.devices = devices.ToArray();
        }

        private void Subscribe()
        {
            // For Player 1, InputRebindManager owns rebindable Jump/Dodge/Punch/Grab/Sprint/Move so there are zero double triggers
            bool managedByRebind = playerIndex == 0 && InputRebindManager.Instance != null;
            if (managedByRebind)
            {
                if (_kickAction != null) _kickAction.performed += HandleKick;
                if (_headbuttAction != null) _headbuttAction.performed += HandleHeadbutt;
                if (_liftUpAction != null)
                {
                    _liftUpAction.performed += HandleLiftUp;
                    _liftUpAction.canceled += HandleLiftUp;
                }
                return;
            }

            if (_moveAction != null)
            {
                _moveAction.performed += HandleMove;
                _moveAction.canceled += HandleMove;
            }

            if (_sprintAction != null)
            {
                _sprintAction.performed += HandleSprint;
                _sprintAction.canceled += HandleSprint;
            }

            if (_jumpAction != null) _jumpAction.performed += HandleJump;
            if (_dodgeAction != null) _dodgeAction.performed += HandleDodge;
            if (_punchLeftAction != null) _punchLeftAction.performed += HandlePunchLeft;
            if (_punchRightAction != null) _punchRightAction.performed += HandlePunchRight;
            if (_kickAction != null) _kickAction.performed += HandleKick;
            if (_headbuttAction != null) _headbuttAction.performed += HandleHeadbutt;

            if (_grabLeftAction != null)
            {
                _grabLeftAction.started += HandleGrabLeftStarted;
                _grabLeftAction.canceled += HandleGrabLeftCanceled;
            }

            if (_grabRightAction != null)
            {
                _grabRightAction.started += HandleGrabRightStarted;
                _grabRightAction.canceled += HandleGrabRightCanceled;
            }

            if (_liftUpAction != null)
            {
                _liftUpAction.performed += HandleLiftUp;
                _liftUpAction.canceled += HandleLiftUp;
            }

            if (_lookAction != null)
            {
                _lookAction.performed += HandleLook;
                _lookAction.canceled += HandleLook;
            }
        }

        private void Unsubscribe()
        {
            // For Player 1, InputRebindManager owns rebindable Jump/Dodge/Punch/Grab/Sprint/Move so there are zero double triggers
            bool managedByRebind = playerIndex == 0 && InputRebindManager.Instance != null;
            if (managedByRebind)
            {
                if (_kickAction != null) _kickAction.performed += HandleKick;
                if (_headbuttAction != null) _headbuttAction.performed += HandleHeadbutt;
                if (_liftUpAction != null)
                {
                    _liftUpAction.performed += HandleLiftUp;
                    _liftUpAction.canceled += HandleLiftUp;
                }
                return;
            }

            if (_moveAction != null)
            {
                _moveAction.performed -= HandleMove;
                _moveAction.canceled -= HandleMove;
            }

            if (_sprintAction != null)
            {
                _sprintAction.performed -= HandleSprint;
                _sprintAction.canceled -= HandleSprint;
            }

            if (_jumpAction != null) _jumpAction.performed -= HandleJump;
            if (_dodgeAction != null) _dodgeAction.performed -= HandleDodge;
            if (_punchLeftAction != null) _punchLeftAction.performed -= HandlePunchLeft;
            if (_punchRightAction != null) _punchRightAction.performed -= HandlePunchRight;
            if (_kickAction != null) _kickAction.performed -= HandleKick;
            if (_headbuttAction != null) _headbuttAction.performed -= HandleHeadbutt;

            if (_grabLeftAction != null)
            {
                _grabLeftAction.started -= HandleGrabLeftStarted;
                _grabLeftAction.canceled -= HandleGrabLeftCanceled;
            }

            if (_grabRightAction != null)
            {
                _grabRightAction.started -= HandleGrabRightStarted;
                _grabRightAction.canceled -= HandleGrabRightCanceled;
            }

            if (_liftUpAction != null)
            {
                _liftUpAction.performed -= HandleLiftUp;
                _liftUpAction.canceled -= HandleLiftUp;
            }

            if (_lookAction != null)
            {
                _lookAction.performed -= HandleLook;
                _lookAction.canceled -= HandleLook;
            }
        }

        private void HandleMove(InputAction.CallbackContext ctx) => MoveInput = ctx.ReadValue<Vector2>();
        private void HandleLook(InputAction.CallbackContext ctx) => LookInput = ctx.ReadValue<Vector2>();
        private void HandleSprint(InputAction.CallbackContext ctx) => IsSprinting = ctx.ReadValueAsButton();
        private void HandleLiftUp(InputAction.CallbackContext ctx) => IsLiftKeyHeld = ctx.ReadValueAsButton();
        private void HandleJump(InputAction.CallbackContext ctx) => OnJumpPressed?.Invoke();
        private void HandleDodge(InputAction.CallbackContext ctx) => OnDodgePressed?.Invoke();
        private void HandlePunchLeft(InputAction.CallbackContext ctx) => OnPunchLeftPressed?.Invoke();
        private void HandlePunchRight(InputAction.CallbackContext ctx) => OnPunchRightPressed?.Invoke();
        private void HandleKick(InputAction.CallbackContext ctx) => OnKickPressed?.Invoke();
        private void HandleHeadbutt(InputAction.CallbackContext ctx) => OnHeadbuttPressed?.Invoke();

        private void HandleGrabLeftStarted(InputAction.CallbackContext ctx)
        {
            if (ctx.control != null && ctx.control.device is Mouse)
            {
                if (BlockMouseGameplayInput) return;
                _leftMousePending = true;
                _leftMouseDownTime = Time.unscaledTime;
                return;
            }

            _leftMousePending = false;
            SetGrabLeft(true);
        }

        private void HandleGrabLeftCanceled(InputAction.CallbackContext ctx)
        {
            if (_leftMousePending)
            {
                _leftMousePending = false;
                OnPunchLeftPressed?.Invoke();
                return;
            }

            SetGrabLeft(false);
        }

        private void HandleGrabRightStarted(InputAction.CallbackContext ctx)
        {
            if (ctx.control != null && ctx.control.device is Mouse)
            {
                if (BlockMouseGameplayInput) return;
                _rightMousePending = true;
                _rightMouseDownTime = Time.unscaledTime;
                return;
            }

            _rightMousePending = false;
            SetGrabRight(true);
        }

        private void HandleGrabRightCanceled(InputAction.CallbackContext ctx)
        {
            if (_rightMousePending)
            {
                _rightMousePending = false;
                OnPunchRightPressed?.Invoke();
                return;
            }

            SetGrabRight(false);
        }

        private void SetGrabLeft(bool held)
        {
            if (IsGrabLeftHeld == held) return;
            bool wasAny = IsGrabHeld;
            IsGrabLeftHeld = held;
            OnGrabLeftChanged?.Invoke(held);
            if (wasAny != IsGrabHeld)
            {
                OnGrabChanged?.Invoke(IsGrabHeld);
            }
        }

        private void SetGrabRight(bool held)
        {
            if (IsGrabRightHeld == held) return;
            bool wasAny = IsGrabHeld;
            IsGrabRightHeld = held;
            OnGrabRightChanged?.Invoke(held);
            if (wasAny != IsGrabHeld)
            {
                OnGrabChanged?.Invoke(IsGrabHeld);
            }
        }
    }
}
