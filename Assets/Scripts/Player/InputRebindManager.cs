using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace PlushWorld.Input
{
    public struct RebindableActionInfo
    {
        public string MapName;
        public string ActionName;
        public string DisplayLabel;
        public string Category; // "Player" or "Vehicle"
        public int KeyboardBindingIndex;
        public int GamepadBindingIndex;
    }

    /// <summary>
    /// Persistent singleton (DontDestroyOnLoad) managing unified Keyboard/Mouse + Gamepad
    /// InputActionMaps (Player, Vehicle, UI), interactive keybind rebinding with conflict swap,
    /// PlayerPrefs JSON persistence, camera sensitivity, auto-device prompt detection,
    /// and safe Gamepad rumble feedback.
    /// </summary>
    [DefaultExecutionOrder(-960)]
    public class InputRebindManager : MonoBehaviour
    {
        public const string RebindsPrefKey = "PW_InputRebinds_v1";
        public const string CamSensPrefKey = "PW_CamSens";
        public const string SchemeKeyboardMouse = "KeyboardMouse";
        public const string SchemeGamepad = "Gamepad";

        public static InputRebindManager Instance { get; private set; }

        public static readonly RebindableActionInfo[] RebindableActions =
        {
            // A Pé (Lobby & Map_TheClawMachine)
            new RebindableActionInfo { MapName = "Player", ActionName = "Jump",     DisplayLabel = "Saltar",           Category = "A PÉ (LOBBY & ARENA)", KeyboardBindingIndex = 0, GamepadBindingIndex = 1 },
            new RebindableActionInfo { MapName = "Player", ActionName = "Sprint",   DisplayLabel = "Correr",           Category = "A PÉ (LOBBY & ARENA)", KeyboardBindingIndex = 0, GamepadBindingIndex = 1 },
            new RebindableActionInfo { MapName = "Player", ActionName = "Roll",     DisplayLabel = "Cambalhota",       Category = "A PÉ (LOBBY & ARENA)", KeyboardBindingIndex = 0, GamepadBindingIndex = 2 },
            new RebindableActionInfo { MapName = "Player", ActionName = "Punch",    DisplayLabel = "Soco / Atirar",    Category = "A PÉ (LOBBY & ARENA)", KeyboardBindingIndex = 0, GamepadBindingIndex = 1 },
            new RebindableActionInfo { MapName = "Player", ActionName = "Grab",     DisplayLabel = "Agarrar / Segurar",Category = "A PÉ (LOBBY & ARENA)", KeyboardBindingIndex = 0, GamepadBindingIndex = 1 },
            new RebindableActionInfo { MapName = "Player", ActionName = "Interact", DisplayLabel = "Interagir (Mota)", Category = "A PÉ (LOBBY & ARENA)", KeyboardBindingIndex = 0, GamepadBindingIndex = 2 },
            new RebindableActionInfo { MapName = "Player", ActionName = "Pause",    DisplayLabel = "Pausa / Menu",     Category = "A PÉ (LOBBY & ARENA)", KeyboardBindingIndex = 0, GamepadBindingIndex = 1 },

            // Mota (MiniBike & Map_PlushCircuit)
            new RebindableActionInfo { MapName = "Vehicle", ActionName = "Accelerate",   DisplayLabel = "Acelerar",           Category = "MOTA (CORRIDA)", KeyboardBindingIndex = 0, GamepadBindingIndex = 2 },
            new RebindableActionInfo { MapName = "Vehicle", ActionName = "BrakeReverse", DisplayLabel = "Travão / Ré",        Category = "MOTA (CORRIDA)", KeyboardBindingIndex = 0, GamepadBindingIndex = 2 },
            new RebindableActionInfo { MapName = "Vehicle", ActionName = "Drift",        DisplayLabel = "Drift / Mini-Turbo", Category = "MOTA (CORRIDA)", KeyboardBindingIndex = 0, GamepadBindingIndex = 2 },
            new RebindableActionInfo { MapName = "Vehicle", ActionName = "RespawnTrack", DisplayLabel = "Repor na Pista",     Category = "MOTA (CORRIDA)", KeyboardBindingIndex = 0, GamepadBindingIndex = 1 },
            new RebindableActionInfo { MapName = "Vehicle", ActionName = "Dismount",     DisplayLabel = "Desmontar Mota",     Category = "MOTA (CORRIDA)", KeyboardBindingIndex = 0, GamepadBindingIndex = 2 },
        };

        private InputActionAsset _asset;
        private InputActionMap _playerMap;
        private InputActionMap _vehicleMap;

        // Player Map Actions
        public InputAction PlayerMove { get; private set; }
        public InputAction PlayerLook { get; private set; }
        public InputAction PlayerJump { get; private set; }
        public InputAction PlayerSprint { get; private set; }
        public InputAction PlayerRoll { get; private set; }
        public InputAction PlayerPunch { get; private set; }
        public InputAction PlayerGrab { get; private set; }
        public InputAction PlayerInteract { get; private set; }
        public InputAction PlayerPause { get; private set; }

        // Vehicle Map Actions
        public InputAction VehicleAccelerate { get; private set; }
        public InputAction VehicleBrakeReverse { get; private set; }
        public InputAction VehicleSteer { get; private set; }
        public InputAction VehicleDrift { get; private set; }
        public InputAction VehicleRespawnTrack { get; private set; }
        public InputAction VehicleDismount { get; private set; }

        public InputActionAsset ActionAsset => _asset;
        public bool IsUsingGamepad { get; private set; }
        public bool IsPlayStationGamepad { get; private set; }
        public bool IsRebinding => _activeRebindOp != null;

        private float _cameraSensitivity = 1.0f;
        public float CameraSensitivity
        {
            get => _cameraSensitivity;
            set
            {
                float clamped = Mathf.Clamp(value, 0.35f, 2.50f);
                if (!Mathf.Approximately(_cameraSensitivity, clamped))
                {
                    _cameraSensitivity = clamped;
                    PlayerPrefs.SetFloat(CamSensPrefKey, _cameraSensitivity);
                    PlayerPrefs.Save();
                }
            }
        }

        public static float CameraSensitivityMultiplier =>
            Instance != null ? Instance.CameraSensitivity : PlayerPrefs.GetFloat(CamSensPrefKey, 1.0f);

        public event Action OnBindingsChanged;
        public event Action<bool> OnDeviceSchemeChanged;

        private InputActionRebindingExtensions.RebindingOperation _activeRebindOp;
        private float _rumbleStopAt = -1f;
        private bool _rumbleActive;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            GameObject go = new GameObject("PlushWorld_InputRebindManager");
            go.AddComponent<InputRebindManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            _cameraSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(CamSensPrefKey, 1.0f), 0.35f, 2.50f);
            BuildDefaultActionAsset();
            LoadSavedBindingOverrides();
            EnableAllMaps();

            InputSystem.onEvent += HandleInputSystemEvent;
            UpdateGamepadBrand();
        }

        private void OnDisable()
        {
            StopRumbleImmediate();
        }

        private void OnDestroy()
        {
            StopRumbleImmediate();
            CancelActiveRebind();
            InputSystem.onEvent -= HandleInputSystemEvent;

            if (_asset != null)
            {
                _asset.Disable();
                Destroy(_asset);
                _asset = null;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void OnApplicationQuit()
        {
            StopRumbleImmediate();
        }

        private void Update()
        {
            if (_rumbleActive && Time.unscaledTime >= _rumbleStopAt)
            {
                StopRumbleImmediate();
            }
        }

        private void BuildDefaultActionAsset()
        {
            _asset = ScriptableObject.CreateInstance<InputActionAsset>();
            _asset.name = "PlushWorldInput";

            // =================================================================
            // 1. PLAYER ACTION MAP (A Pé — Lobby & Map_TheClawMachine)
            // =================================================================
            _playerMap = new InputActionMap("Player");

            PlayerMove = _playerMap.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            PlayerMove.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w", groups: SchemeKeyboardMouse)
                .With("Down", "<Keyboard>/s", groups: SchemeKeyboardMouse)
                .With("Left", "<Keyboard>/a", groups: SchemeKeyboardMouse)
                .With("Right", "<Keyboard>/d", groups: SchemeKeyboardMouse);
            PlayerMove.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow", groups: SchemeKeyboardMouse)
                .With("Down", "<Keyboard>/downArrow", groups: SchemeKeyboardMouse)
                .With("Left", "<Keyboard>/leftArrow", groups: SchemeKeyboardMouse)
                .With("Right", "<Keyboard>/rightArrow", groups: SchemeKeyboardMouse);
            PlayerMove.AddBinding("<Gamepad>/leftStick", groups: SchemeGamepad);

            PlayerLook = _playerMap.AddAction("Look", InputActionType.Value, expectedControlLayout: "Vector2");
            PlayerLook.AddBinding("<Mouse>/delta", groups: SchemeKeyboardMouse);
            PlayerLook.AddBinding("<Gamepad>/rightStick", groups: SchemeGamepad);

            // Index 0 = Keyboard/Mouse, Index 1 = Gamepad
            PlayerJump = _playerMap.AddAction("Jump", InputActionType.Button);
            PlayerJump.AddBinding("<Keyboard>/space", groups: SchemeKeyboardMouse);
            PlayerJump.AddBinding("<Gamepad>/buttonSouth", groups: SchemeGamepad);

            PlayerSprint = _playerMap.AddAction("Sprint", InputActionType.Button);
            PlayerSprint.AddBinding("<Keyboard>/leftShift", groups: SchemeKeyboardMouse);
            PlayerSprint.AddBinding("<Gamepad>/leftStickPress", groups: SchemeGamepad);
            PlayerSprint.AddBinding("<Gamepad>/leftShoulder", groups: SchemeGamepad);

            PlayerRoll = _playerMap.AddAction("Roll", InputActionType.Button);
            PlayerRoll.AddBinding("<Keyboard>/leftCtrl", groups: SchemeKeyboardMouse);
            PlayerRoll.AddBinding("<Keyboard>/c", groups: SchemeKeyboardMouse);
            PlayerRoll.AddBinding("<Gamepad>/buttonEast", groups: SchemeGamepad);

            PlayerPunch = _playerMap.AddAction("Punch", InputActionType.Button);
            PlayerPunch.AddBinding("<Mouse>/leftButton", groups: SchemeKeyboardMouse);
            PlayerPunch.AddBinding("<Gamepad>/buttonWest", groups: SchemeGamepad);
            PlayerPunch.AddBinding("<Gamepad>/rightTrigger", groups: SchemeGamepad);

            PlayerGrab = _playerMap.AddAction("Grab", InputActionType.Button);
            PlayerGrab.AddBinding("<Mouse>/rightButton", groups: SchemeKeyboardMouse);
            PlayerGrab.AddBinding("<Gamepad>/rightShoulder", groups: SchemeGamepad);
            PlayerGrab.AddBinding("<Gamepad>/leftTrigger", groups: SchemeGamepad);

            PlayerInteract = _playerMap.AddAction("Interact", InputActionType.Button);
            PlayerInteract.AddBinding("<Keyboard>/e", groups: SchemeKeyboardMouse);
            PlayerInteract.AddBinding("<Keyboard>/f", groups: SchemeKeyboardMouse);
            PlayerInteract.AddBinding("<Gamepad>/buttonNorth", groups: SchemeGamepad);

            PlayerPause = _playerMap.AddAction("Pause", InputActionType.Button);
            PlayerPause.AddBinding("<Keyboard>/escape", groups: SchemeKeyboardMouse);
            PlayerPause.AddBinding("<Gamepad>/start", groups: SchemeGamepad);

            _asset.AddActionMap(_playerMap);

            // =================================================================
            // 2. VEHICLE ACTION MAP (Mota — MiniBikeController & Map_PlushCircuit)
            // =================================================================
            _vehicleMap = new InputActionMap("Vehicle");

            VehicleAccelerate = _vehicleMap.AddAction("Accelerate", InputActionType.Value, expectedControlLayout: "Axis");
            VehicleAccelerate.AddBinding("<Keyboard>/w", groups: SchemeKeyboardMouse);
            VehicleAccelerate.AddBinding("<Keyboard>/upArrow", groups: SchemeKeyboardMouse);
            VehicleAccelerate.AddBinding("<Gamepad>/rightTrigger", groups: SchemeGamepad);

            VehicleBrakeReverse = _vehicleMap.AddAction("BrakeReverse", InputActionType.Value, expectedControlLayout: "Axis");
            VehicleBrakeReverse.AddBinding("<Keyboard>/s", groups: SchemeKeyboardMouse);
            VehicleBrakeReverse.AddBinding("<Keyboard>/downArrow", groups: SchemeKeyboardMouse);
            VehicleBrakeReverse.AddBinding("<Gamepad>/leftTrigger", groups: SchemeGamepad);

            VehicleSteer = _vehicleMap.AddAction("Steer", InputActionType.Value, expectedControlLayout: "Axis");
            VehicleSteer.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/a", groups: SchemeKeyboardMouse)
                .With("Positive", "<Keyboard>/d", groups: SchemeKeyboardMouse);
            VehicleSteer.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/leftArrow", groups: SchemeKeyboardMouse)
                .With("Positive", "<Keyboard>/rightArrow", groups: SchemeKeyboardMouse);
            VehicleSteer.AddBinding("<Gamepad>/leftStick/x", groups: SchemeGamepad);

            VehicleDrift = _vehicleMap.AddAction("Drift", InputActionType.Button);
            VehicleDrift.AddBinding("<Keyboard>/leftShift", groups: SchemeKeyboardMouse);
            VehicleDrift.AddBinding("<Keyboard>/space", groups: SchemeKeyboardMouse);
            VehicleDrift.AddBinding("<Gamepad>/rightShoulder", groups: SchemeGamepad);
            VehicleDrift.AddBinding("<Gamepad>/buttonSouth", groups: SchemeGamepad);

            VehicleRespawnTrack = _vehicleMap.AddAction("RespawnTrack", InputActionType.Button);
            VehicleRespawnTrack.AddBinding("<Keyboard>/r", groups: SchemeKeyboardMouse);
            VehicleRespawnTrack.AddBinding("<Gamepad>/buttonNorth", groups: SchemeGamepad);

            VehicleDismount = _vehicleMap.AddAction("Dismount", InputActionType.Button);
            VehicleDismount.AddBinding("<Keyboard>/e", groups: SchemeKeyboardMouse);
            VehicleDismount.AddBinding("<Keyboard>/f", groups: SchemeKeyboardMouse);
            VehicleDismount.AddBinding("<Gamepad>/buttonEast", groups: SchemeGamepad);

            _asset.AddActionMap(_vehicleMap);
        }

        private void EnableAllMaps()
        {
            _playerMap?.Enable();
            _vehicleMap?.Enable();
        }

        public InputAction FindAction(string mapName, string actionName)
        {
            if (_asset == null) return null;
            InputActionMap map = _asset.FindActionMap(mapName, throwIfNotFound: false);
            return map?.FindAction(actionName, throwIfNotFound: false);
        }

        public void SaveBindingOverrides()
        {
            if (_asset == null) return;
            string json = _asset.SaveBindingOverridesAsJson();
            PlayerPrefs.SetString(RebindsPrefKey, json);
            PlayerPrefs.Save();
        }

        public void LoadSavedBindingOverrides()
        {
            if (_asset == null) return;
            string json = PlayerPrefs.GetString(RebindsPrefKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    _asset.LoadBindingOverridesFromJson(json);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[InputRebindManager] Overrides inválidos ignorados: {ex.Message}");
                }
            }
        }

        public void ResetAllBindingsToDefaults()
        {
            CancelActiveRebind();
            if (_asset != null)
            {
                _asset.RemoveAllBindingOverrides();
            }
            PlayerPrefs.DeleteKey(RebindsPrefKey);
            CameraSensitivity = 1.0f;
            PlayerPrefs.Save();
            OnBindingsChanged?.Invoke();
        }

        /// <summary>
        /// Programmatically applies a binding override (also used for automated verification and conflict swaps).
        /// </summary>
        public bool ApplyBindingOverrideDirect(string mapName, string actionName, int bindingIndex, string newPath, out string conflictNote)
        {
            conflictNote = string.Empty;
            InputAction action = FindAction(mapName, actionName);
            if (action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count) return false;

            string previousPath = action.bindings[bindingIndex].effectivePath;
            bool isGamepadGroup = action.bindings[bindingIndex].groups != null &&
                                  action.bindings[bindingIndex].groups.Contains(SchemeGamepad);

            conflictNote = ResolveOrSwapConflict(mapName, actionName, bindingIndex, newPath, previousPath, isGamepadGroup);

            action.ApplyBindingOverride(bindingIndex, newPath);
            SaveBindingOverrides();
            OnBindingsChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Starts Unity Input System PerformInteractiveRebinding for a single Keyboard/Mouse or Gamepad slot.
        /// Pressing ESC cancels cleanly without modifying bindings.
        /// </summary>
        public void StartInteractiveRebind(
            string mapName,
            string actionName,
            int bindingIndex,
            bool isGamepadSlot,
            Action<string> onCompleted,
            Action onCancelled)
        {
            CancelActiveRebind();

            InputAction action = FindAction(mapName, actionName);
            if (action == null || bindingIndex < 0 || bindingIndex >= action.bindings.Count)
            {
                onCancelled?.Invoke();
                return;
            }

            string previousPath = action.bindings[bindingIndex].effectivePath;
            action.Disable();

            var op = action.PerformInteractiveRebinding(bindingIndex)
                .WithCancelingThrough("<Keyboard>/escape")
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Mouse>/scroll")
                .WithControlsExcluding("<Pointer>/position")
                .WithControlsExcluding("<Pointer>/delta");

            if (isGamepadSlot)
            {
                op.WithControlsHavingToMatchPath("<Gamepad>");
                op.WithControlsExcluding("<Gamepad>/leftStick");
                op.WithControlsExcluding("<Gamepad>/rightStick");
            }
            else
            {
                op.WithControlsExcluding("<Gamepad>");
            }

            op.OnMatchWaitForAnother(0.08f);

            op.OnComplete(operation =>
            {
                string newPath = action.bindings[bindingIndex].effectivePath;
                string conflictNote = ResolveOrSwapConflict(mapName, actionName, bindingIndex, newPath, previousPath, isGamepadSlot);

                operation.Dispose();
                _activeRebindOp = null;
                action.Enable();

                SaveBindingOverrides();
                OnBindingsChanged?.Invoke();
                onCompleted?.Invoke(conflictNote);
            });

            op.OnCancel(operation =>
            {
                operation.Dispose();
                _activeRebindOp = null;
                action.Enable();
                onCancelled?.Invoke();
            });

            _activeRebindOp = op;
            op.Start();
        }

        public void CancelActiveRebind()
        {
            if (_activeRebindOp != null)
            {
                _activeRebindOp.Cancel();
                _activeRebindOp?.Dispose();
                _activeRebindOp = null;
            }
        }

        private string ResolveOrSwapConflict(
            string mapName,
            string targetActionName,
            int targetBindingIdx,
            string newPath,
            string previousPath,
            bool isGamepadSlot)
        {
            if (string.IsNullOrEmpty(newPath)) return string.Empty;

            for (int i = 0; i < RebindableActions.Length; i++)
            {
                RebindableActionInfo info = RebindableActions[i];
                if (!string.Equals(info.MapName, mapName, StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(info.ActionName, targetActionName, StringComparison.OrdinalIgnoreCase)) continue;

                int otherIdx = isGamepadSlot ? info.GamepadBindingIndex : info.KeyboardBindingIndex;
                InputAction otherAction = FindAction(info.MapName, info.ActionName);
                if (otherAction == null || otherIdx < 0 || otherIdx >= otherAction.bindings.Count) continue;

                string otherPath = otherAction.bindings[otherIdx].effectivePath;
                if (string.Equals(otherPath, newPath, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(previousPath))
                    {
                        otherAction.ApplyBindingOverride(otherIdx, previousPath);
                        return $"Trocado com '{info.DisplayLabel}'!";
                    }
                }
            }

            return string.Empty;
        }

        /// <summary>
        /// Returns a clean, short localized key/button label for HUD prompts and the Options UI.
        /// If forceGamepad is null, automatically reflects the last used input device!
        /// </summary>
        public string GetBindingDisplayString(string mapName, string actionName, bool? forceGamepad = null)
        {
            bool usePad = forceGamepad ?? IsUsingGamepad;
            int idx = -1;
            for (int i = 0; i < RebindableActions.Length; i++)
            {
                if (RebindableActions[i].MapName == mapName && RebindableActions[i].ActionName == actionName)
                {
                    idx = usePad ? RebindableActions[i].GamepadBindingIndex : RebindableActions[i].KeyboardBindingIndex;
                    break;
                }
            }

            InputAction action = FindAction(mapName, actionName);
            if (action == null) return "?";
            if (idx < 0 || idx >= action.bindings.Count) idx = 0;

            string path = action.bindings[idx].effectivePath ?? string.Empty;
            return FormatPrettyControlLabel(path, usePad, IsPlayStationGamepad);
        }

        public static string FormatPrettyControlLabel(string controlPath, bool isGamepad, bool isPlayStation)
        {
            if (string.IsNullOrEmpty(controlPath)) return "---";
            string lower = controlPath.ToLowerInvariant();

            if (isGamepad)
            {
                if (lower.Contains("buttonsouth")) return isPlayStation ? "✕" : "A";
                if (lower.Contains("buttoneast")) return isPlayStation ? "○" : "B";
                if (lower.Contains("buttonwest")) return isPlayStation ? "□" : "X";
                if (lower.Contains("buttonnorth")) return isPlayStation ? "△" : "Y";
                if (lower.Contains("rightshoulder")) return isPlayStation ? "R1" : "RB";
                if (lower.Contains("leftshoulder")) return isPlayStation ? "L1" : "LB";
                if (lower.Contains("righttrigger")) return isPlayStation ? "R2" : "RT";
                if (lower.Contains("lefttrigger")) return isPlayStation ? "L2" : "LT";
                if (lower.Contains("leftstickpress")) return "L3";
                if (lower.Contains("rightstickpress")) return "R3";
                if (lower.Contains("start")) return isPlayStation ? "OPTIONS" : "START";
                if (lower.Contains("select")) return isPlayStation ? "SHARE" : "BACK";
                if (lower.Contains("dpad/up")) return "D-UP";
                if (lower.Contains("dpad/down")) return "D-DOWN";
                if (lower.Contains("dpad/left")) return "D-LEFT";
                if (lower.Contains("dpad/right")) return "D-RIGHT";
            }

            if (lower.Contains("<mouse>/leftbutton")) return "RATO ESQ";
            if (lower.Contains("<mouse>/rightbutton")) return "RATO DIR";
            if (lower.Contains("<mouse>/middlebutton")) return "RATO MEIO";
            if (lower.Contains("/space")) return "ESPAÇO";
            if (lower.Contains("/leftshift")) return "SHIFT";
            if (lower.Contains("/rightshift")) return "R-SHIFT";
            if (lower.Contains("/leftctrl")) return "CTRL";
            if (lower.Contains("/rightctrl")) return "R-CTRL";
            if (lower.Contains("/escape")) return "ESC";
            if (lower.Contains("/tab")) return "TAB";
            if (lower.Contains("/enter")) return "ENTER";
            if (lower.Contains("/uparrow")) return "↑";
            if (lower.Contains("/downarrow")) return "↓";
            if (lower.Contains("/leftarrow")) return "←";
            if (lower.Contains("/rightarrow")) return "→";

            string human = InputControlPath.ToHumanReadableString(
                controlPath,
                InputControlPath.HumanReadableStringOptions.OmitDevice);
            return string.IsNullOrWhiteSpace(human) ? controlPath : human.ToUpperInvariant();
        }

        /// <summary>
        /// Triggers a safe, short gamepad rumble pulse (auto-stops on timer, OnDisable, and OnApplicationQuit).
        /// </summary>
        public void TriggerRumble(float lowFrequency, float highFrequency, float duration = 0.14f)
        {
            if (!IsUsingGamepad || Gamepad.current == null) return;
            Gamepad.current.SetMotorSpeeds(Mathf.Clamp01(lowFrequency), Mathf.Clamp01(highFrequency));
            _rumbleActive = true;
            _rumbleStopAt = Mathf.Max(_rumbleStopAt, Time.unscaledTime + Mathf.Clamp(duration, 0.03f, 0.45f));
        }

        public void StopRumbleImmediate()
        {
            _rumbleActive = false;
            _rumbleStopAt = -1f;
            if (Gamepad.current != null)
            {
                try { Gamepad.current.SetMotorSpeeds(0f, 0f); } catch { /* ignore teardown */ }
            }
        }

        private void HandleInputSystemEvent(InputEventPtr eventPtr, InputDevice device)
        {
            if (device == null || !eventPtr.IsA<StateEvent>() && !eventPtr.IsA<DeltaStateEvent>()) return;

            if (device is Gamepad pad)
            {
                // Ignore tiny stick drift noise; switch to Gamepad only on real button/stick input
                bool realInput =
                    pad.leftStick.ReadValue().sqrMagnitude > 0.16f ||
                    pad.rightStick.ReadValue().sqrMagnitude > 0.16f ||
                    pad.rightTrigger.ReadValue() > 0.25f ||
                    pad.leftTrigger.ReadValue() > 0.25f ||
                    pad.buttonSouth.isPressed || pad.buttonEast.isPressed ||
                    pad.buttonWest.isPressed || pad.buttonNorth.isPressed ||
                    pad.startButton.isPressed || pad.rightShoulder.isPressed ||
                    pad.leftShoulder.isPressed || pad.dpad.ReadValue().sqrMagnitude > 0.2f;

                if (realInput)
                {
                    SetDeviceScheme(true, pad);
                }
            }
            else if (device is Keyboard kb)
            {
                if (kb.anyKey.isPressed)
                {
                    SetDeviceScheme(false, null);
                }
            }
            else if (device is Mouse m)
            {
                if (m.leftButton.isPressed || m.rightButton.isPressed || m.delta.ReadValue().sqrMagnitude > 16f)
                {
                    SetDeviceScheme(false, null);
                }
            }
        }

        private void SetDeviceScheme(bool gamepad, Gamepad pad)
        {
            if (gamepad && pad != null)
            {
                string desc = $"{pad.displayName} {pad.description.manufacturer} {pad.description.product}".ToLowerInvariant();
                IsPlayStationGamepad = desc.Contains("dualshock") || desc.Contains("dualsense") || desc.Contains("playstation") || desc.Contains("sony");
            }

            if (IsUsingGamepad == gamepad) return;
            IsUsingGamepad = gamepad;
            OnDeviceSchemeChanged?.Invoke(IsUsingGamepad);
        }

        private void UpdateGamepadBrand()
        {
            if (Gamepad.current != null)
            {
                string desc = $"{Gamepad.current.displayName} {Gamepad.current.description.manufacturer} {Gamepad.current.description.product}".ToLowerInvariant();
                IsPlayStationGamepad = desc.Contains("dualshock") || desc.Contains("dualsense") || desc.Contains("playstation") || desc.Contains("sony");
            }
        }
    }
}
