using UnityEngine;
using UnityEngine.InputSystem;
using PlushWorld.Combat;
using PlushWorld.Input;
using PlushWorld.Ragdoll;

namespace PlushWorld.Camera
{
    /// <summary>
    /// Per-player third-person behind-the-back camera with split-screen viewport support,
    /// gamepad right-stick / optional mouse orbit, gentle auto-follow behind character facing,
    /// soft wall collision, and hit-impact micro shake.
    /// </summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public class ThirdPersonPlushCamera : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private ActiveRagdollController targetRagdoll;
        [SerializeField] private PlushInputHandler inputHandler;
        [SerializeField] private LayerMask collisionLayers = ~0;

        [Header("Behind-the-Back Framing")]
        [SerializeField, Min(1.5f)] private float distance = 4.6f;
        [SerializeField] private float lookHeightOffset = 0.85f;
        [SerializeField] private float initialPitch = 18f;
        [SerializeField] private float minPitch = 8f;
        [SerializeField] private float maxPitch = 52f;
        [SerializeField] private float followSmoothTime = 0.08f;

        [Header("Orbit & Auto-Follow")]
        [SerializeField] private float gamepadOrbitSensitivity = 140f;
        [SerializeField] private float mouseOrbitSensitivity = 0.22f;
        [SerializeField] private float autoFollowDelay = 0.9f;
        [SerializeField] private float autoFollowSpeed = 1.8f;
        [SerializeField] private float collisionRadius = 0.22f;

        private UnityEngine.Camera _camera;
        private GrabSystem _grabSystem;
        private float _yaw;
        private float _pitch;
        private float _lastManualOrbitTime = -10f;
        private bool _mouseLookLocked;
        private bool _initialized;

        private Vector3 _pivotVelocity;
        private Vector3 _smoothedPivot;

        private float _shakeIntensity;
        private float _shakeEndTime;

        public void ConfigureTarget(ActiveRagdollController ragdoll, PlushInputHandler input, Rect viewportRect, LayerMask environmentMask)
        {
            targetRagdoll = ragdoll;
            inputHandler = input;
            collisionLayers = environmentMask;
            _grabSystem = targetRagdoll != null ? targetRagdoll.GetComponent<GrabSystem>() : null;

            if (_camera == null) _camera = GetComponent<UnityEngine.Camera>();
            if (_camera != null)
            {
                _camera.rect = viewportRect;
            }
        }

        public void AddShake(float intensity, float duration)
        {
            _shakeIntensity = Mathf.Max(_shakeIntensity, intensity);
            _shakeEndTime = Mathf.Max(_shakeEndTime, Time.time + duration);
        }

        public void SnapBehindYaw(float yaw)
        {
            if (targetRagdoll == null) return;

            _yaw = yaw;
            _pitch = Mathf.Clamp(initialPitch, minPitch, maxPitch);
            _pivotVelocity = Vector3.zero;
            Vector3 pivot = GetTargetPivotPosition();
            _smoothedPivot = pivot;
            _initialized = true;
            ApplyCameraTransform(pivot);
        }

        private void Awake()
        {
            _camera = GetComponent<UnityEngine.Camera>();
        }

        private void Start()
        {
            InitializeBehindCharacter();
        }

        private void InitializeBehindCharacter()
        {
            if (targetRagdoll == null) return;

            if (_grabSystem == null)
            {
                _grabSystem = targetRagdoll.GetComponent<GrabSystem>();
            }

            _yaw = targetRagdoll.transform.eulerAngles.y;
            _pitch = Mathf.Clamp(initialPitch, minPitch, maxPitch);

            Vector3 pivot = GetTargetPivotPosition();
            _smoothedPivot = pivot;
            _initialized = true;
            ApplyCameraTransform(pivot);
        }

        private void LateUpdate()
        {
            if (targetRagdoll == null) return;
            if (!_initialized) InitializeBehindCharacter();

            HandleOrbitInput();

            Vector3 rawPivot = GetTargetPivotPosition();
            _smoothedPivot = Vector3.SmoothDamp(_smoothedPivot, rawPivot, ref _pivotVelocity, followSmoothTime);
            ApplyCameraTransform(_smoothedPivot);
        }

        private void HandleOrbitInput()
        {
            bool manualInput = false;
            bool suppressPitchForLift = (_grabSystem != null && _grabSystem.IsGrabbing) ||
                                       (inputHandler != null && inputHandler.IsGrabHeld);

            if (inputHandler != null && inputHandler.LookInput.sqrMagnitude > 0.01f)
            {
                _yaw += inputHandler.LookInput.x * gamepadOrbitSensitivity * Time.deltaTime;
                if (!suppressPitchForLift)
                {
                    _pitch = Mathf.Clamp(_pitch - inputHandler.LookInput.y * gamepadOrbitSensitivity * Time.deltaTime, minPitch, maxPitch);
                }
                manualInput = true;
            }

            // Optional mouse orbit for P1 only (toggle with Tab, or hold Middle Mouse button)
            bool isPlayerOne = inputHandler == null || inputHandler.PlayerIndex == 0;
            if (isPlayerOne && Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
            {
                _mouseLookLocked = !_mouseLookLocked;
                Cursor.lockState = _mouseLookLocked ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !_mouseLookLocked;
            }

            if (isPlayerOne && Mouse.current != null && (_mouseLookLocked || Mouse.current.middleButton.isPressed))
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                if (delta.sqrMagnitude > 0.001f)
                {
                    _yaw += delta.x * mouseOrbitSensitivity;
                    if (!suppressPitchForLift)
                    {
                        _pitch = Mathf.Clamp(_pitch - delta.y * mouseOrbitSensitivity, minPitch, maxPitch);
                    }
                    manualInput = true;
                }
            }

            if (manualInput)
            {
                _lastManualOrbitTime = Time.time;
            }
            else if (Time.time - _lastManualOrbitTime >= autoFollowDelay &&
                     inputHandler != null &&
                     inputHandler.MoveInput.sqrMagnitude > 0.04f)
            {
                // Gently align behind the plushie's facing direction when moving
                _yaw = Mathf.LerpAngle(_yaw, targetRagdoll.CurrentFacingYaw, Time.deltaTime * autoFollowSpeed);
            }
        }

        private Vector3 GetTargetPivotPosition()
        {
            Vector3 basePos = targetRagdoll.HipsRb != null
                ? targetRagdoll.HipsRb.position
                : targetRagdoll.transform.position;
            return basePos + Vector3.up * lookHeightOffset;
        }

        private void ApplyCameraTransform(Vector3 pivot)
        {
            Quaternion orbitRot = Quaternion.Euler(_pitch, _yaw, 0f);
            Vector3 desiredOffset = orbitRot * new Vector3(0f, 0f, -distance);
            Vector3 desiredPos = pivot + desiredOffset;

            Vector3 dir = desiredPos - pivot;
            float targetDist = dir.magnitude;
            if (targetDist > 0.01f &&
                Physics.SphereCast(pivot, collisionRadius, dir.normalized, out RaycastHit hit, targetDist, collisionLayers, QueryTriggerInteraction.Ignore))
            {
                desiredPos = pivot + dir.normalized * Mathf.Max(0.8f, hit.distance - 0.1f);
            }

            if (Time.time < _shakeEndTime)
            {
                desiredPos += Random.insideUnitSphere * _shakeIntensity;
            }
            else
            {
                _shakeIntensity = 0f;
            }

            transform.position = desiredPos;
            transform.LookAt(pivot);
        }
    }
}
