using UnityEngine;
using UnityEngine.InputSystem;

namespace PlushWorld.UI
{
    /// <summary>
    /// Allows smooth mouse-drag and button rotation of the 3D plush turntable in the Peluches screen.
    /// </summary>
    public class CharacterRotator : MonoBehaviour
    {
        [SerializeField] private float dragSensitivity = 0.42f;
        [SerializeField] private float damping = 8f;
        [SerializeField] private float defaultYaw = 158f;

        private bool _rotationEnabled;
        private float _targetYaw;
        private float _currentYaw;

        public void SetRotationEnabled(bool enabled)
        {
            _rotationEnabled = enabled;
            if (!enabled)
            {
                _targetYaw = defaultYaw;
            }
        }

        public void RotateStep(float degrees)
        {
            _targetYaw += degrees;
        }

        public void ResetRotation()
        {
            _targetYaw = defaultYaw;
        }

        private void Awake()
        {
            defaultYaw = transform.localEulerAngles.y;
            _targetYaw = defaultYaw;
            _currentYaw = defaultYaw;
        }

        private void Update()
        {
            if (_rotationEnabled && Mouse.current != null && Mouse.current.leftButton.isPressed)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                _targetYaw -= delta.x * dragSensitivity;
            }

            _currentYaw = Mathf.LerpAngle(_currentYaw, _targetYaw, Time.unscaledDeltaTime * damping);
            Vector3 euler = transform.localEulerAngles;
            euler.y = _currentYaw;
            transform.localEulerAngles = euler;
        }
    }
}
