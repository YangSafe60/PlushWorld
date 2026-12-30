using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlushWorld.UI
{
    public enum MenuScreenView
    {
        MainMenu = 0,
        ModeSelect = 1,
        Lobbies = 2,
        Characters = 3,
        Options = 4
    }

    /// <summary>
    /// Smoothly glides the Main Menu camera between the 5 workshop camera anchors,
    /// adapting FOV and cinematic URP Bokeh Depth of Field focus distance per screen
    /// so foreground plushies & UI pop cleanly against the warmly blurred workshop background.
    /// </summary>
    public class MenuCameraController : MonoBehaviour
    {
        [Header("Camera & Anchors")]
        [SerializeField] private UnityEngine.Camera targetCamera;
        [SerializeField] private Transform anchorMainMenu;
        [SerializeField] private Transform anchorModeSelect;
        [SerializeField] private Transform anchorLobbies;
        [SerializeField] private Transform anchorCharacters;
        [SerializeField] private Transform anchorOptions;

        [Header("Transition Tuning")]
        [SerializeField, Min(0.05f)] private float positionSmoothTime = 0.42f;
        [SerializeField, Min(1f)] private float rotationLerpSpeed = 6.5f;
        [SerializeField, Min(1f)] private float fovLerpSpeed = 6.0f;
        [SerializeField] private float mouseParallaxStrength = 0.045f;

        [Header("Per-Screen FOV")]
        [SerializeField] private float fovMainMenu = 41f;
        [SerializeField] private float fovModeSelect = 43f;
        [SerializeField] private float fovLobbies = 46f;
        [SerializeField] private float fovCharacters = 40f;
        [SerializeField] private float fovOptions = 39f;

        [Header("Cinematic URP Bokeh Depth of Field")]
        [SerializeField] private Volume postProcessVolume;
        [SerializeField] private float focusMainMenu = 4.65f;
        [SerializeField] private float focusModeSelect = 5.40f;
        [SerializeField] private float focusLobbies = 2.60f;
        [SerializeField] private float focusCharacters = 5.95f;
        [SerializeField] private float focusOptions = 5.35f;
        [SerializeField] private float apertureDefault = 4.0f;
        [SerializeField] private float apertureLobbies = 2.6f;

        private Vector3 _targetPos;
        private Quaternion _targetRot = Quaternion.identity;
        private float _targetFov = 41f;
        private float _targetFocusDist = 4.65f;
        private float _targetAperture = 4.0f;
        private Vector3 _posVelocity;
        private DepthOfField _dof;
        private MenuScreenView _currentView = MenuScreenView.MainMenu;

        public MenuScreenView CurrentView => _currentView;

        public void ConfigureReferences(
            UnityEngine.Camera cam,
            Transform mainAnchor,
            Transform modeAnchor,
            Transform lobbiesAnchor,
            Transform charsAnchor,
            Transform optionsAnchor,
            Volume volume)
        {
            targetCamera = cam;
            anchorMainMenu = mainAnchor;
            anchorModeSelect = modeAnchor;
            anchorLobbies = lobbiesAnchor;
            anchorCharacters = charsAnchor;
            anchorOptions = optionsAnchor;
            postProcessVolume = volume;
        }

        private void Awake()
        {
            if (targetCamera == null) targetCamera = GetComponent<UnityEngine.Camera>() ?? UnityEngine.Camera.main;
            if (postProcessVolume != null && postProcessVolume.profile != null)
            {
                postProcessVolume.profile.TryGet(out _dof);
            }
            SetView(MenuScreenView.MainMenu, immediate: true);
        }

        public void SetView(MenuScreenView view, bool immediate = false)
        {
            _currentView = view;
            Transform anchor = GetAnchor(view);
            if (anchor != null)
            {
                _targetPos = anchor.position;
                // Blender camera Empties look down -Z -> flip forward to -anchor.forward;
                // Unity-created anchors (prefixed "UnityCam_") already look down +Z!
                bool isUnityNative = anchor.name.StartsWith("UnityCam_", System.StringComparison.Ordinal);
                Vector3 lookDir = isUnityNative ? anchor.forward : -anchor.forward;
                Vector3 upDir = anchor.up.sqrMagnitude > 0.01f ? anchor.up : Vector3.up;
                if (lookDir.sqrMagnitude > 0.001f)
                {
                    _targetRot = Quaternion.LookRotation(lookDir.normalized, upDir.normalized);
                }
            }

            switch (view)
            {
                case MenuScreenView.MainMenu:
                    _targetFov = fovMainMenu;
                    _targetFocusDist = focusMainMenu;
                    _targetAperture = apertureDefault;
                    break;
                case MenuScreenView.ModeSelect:
                    _targetFov = fovModeSelect;
                    _targetFocusDist = focusModeSelect;
                    _targetAperture = apertureDefault;
                    break;
                case MenuScreenView.Lobbies:
                    _targetFov = fovLobbies;
                    _targetFocusDist = focusLobbies;
                    _targetAperture = apertureLobbies;
                    break;
                case MenuScreenView.Characters:
                    _targetFov = fovCharacters;
                    _targetFocusDist = focusCharacters;
                    _targetAperture = apertureDefault;
                    break;
                case MenuScreenView.Options:
                    _targetFov = fovOptions;
                    _targetFocusDist = focusOptions;
                    _targetAperture = apertureDefault;
                    break;
            }

            if (immediate && targetCamera != null)
            {
                _posVelocity = Vector3.zero;
                targetCamera.transform.SetPositionAndRotation(_targetPos, _targetRot);
                targetCamera.fieldOfView = _targetFov;
                ApplyDofImmediate();
            }
        }

        private Transform GetAnchor(MenuScreenView view)
        {
            return view switch
            {
                MenuScreenView.MainMenu => anchorMainMenu,
                MenuScreenView.ModeSelect => anchorModeSelect != null ? anchorModeSelect : anchorMainMenu,
                MenuScreenView.Lobbies => anchorLobbies != null ? anchorLobbies : anchorMainMenu,
                MenuScreenView.Characters => anchorCharacters != null ? anchorCharacters : anchorMainMenu,
                MenuScreenView.Options => anchorOptions != null ? anchorOptions : anchorCharacters,
                _ => anchorMainMenu
            };
        }

        private void Update()
        {
            if (targetCamera == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

            // Subtle cozy mouse parallax so the 3D workshop feels alive
            Vector3 parallax = Vector3.zero;
            if (mouseParallaxStrength > 0f && Mouse.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 mp = Mouse.current.position.ReadValue();
                float nx = Mathf.Clamp((mp.x / Screen.width) * 2f - 1f, -1f, 1f);
                float ny = Mathf.Clamp((mp.y / Screen.height) * 2f - 1f, -1f, 1f);
                parallax = (_targetRot * new Vector3(nx, ny * 0.5f, 0f)) * mouseParallaxStrength;
            }

            Vector3 desiredPos = _targetPos + parallax;
            targetCamera.transform.position = Vector3.SmoothDamp(
                targetCamera.transform.position,
                desiredPos,
                ref _posVelocity,
                positionSmoothTime,
                Mathf.Infinity,
                dt);

            targetCamera.transform.rotation = Quaternion.Slerp(
                targetCamera.transform.rotation,
                _targetRot,
                1f - Mathf.Exp(-rotationLerpSpeed * dt));

            targetCamera.fieldOfView = Mathf.Lerp(
                targetCamera.fieldOfView,
                _targetFov,
                1f - Mathf.Exp(-fovLerpSpeed * dt));

            if (_dof != null && _dof.active)
            {
                _dof.focusDistance.value = Mathf.Lerp(_dof.focusDistance.value, _targetFocusDist, dt * 4.5f);
                _dof.aperture.value = Mathf.Lerp(_dof.aperture.value, _targetAperture, dt * 4.5f);
            }
        }

        private void ApplyDofImmediate()
        {
            if (_dof == null) return;
            _dof.focusDistance.value = _targetFocusDist;
            _dof.aperture.value = _targetAperture;
        }
    }
}
