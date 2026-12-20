using UnityEngine;

namespace PlushWorld.UI
{
    /// <summary>
    /// Animates the 3D Gira plush mascot standing on the wooden crate in the Main Menu:
    /// gentle idle breathing/sway, joyful hop + wobble when hovering "PELUCHES",
    /// and live skin/color tint previewing.
    /// </summary>
    public class MenuPlushMascot : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField] private Renderer plushRenderer;
        [SerializeField] private float idleBobHeight = 0.035f;
        [SerializeField] private float idleBobSpeed = 2.2f;
        [SerializeField] private float idleSwayAngle = 3.2f;
        [SerializeField] private float hopHeight = 0.42f;
        [SerializeField] private float hopDuration = 0.55f;

        private Vector3 _baseLocalPos;
        private Vector3 _baseLocalScale;
        private Quaternion _baseLocalRot;
        private Material _runtimeMat;
        private float _hopTimer;
        private float _waveSpin;

        public void Configure(Renderer rend)
        {
            plushRenderer = rend;
        }

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
            _baseLocalScale = transform.localScale;
            _baseLocalRot = transform.localRotation;

            if (plushRenderer == null)
            {
                plushRenderer = GetComponentInChildren<Renderer>();
            }
            if (plushRenderer != null)
            {
                _runtimeMat = plushRenderer.material;
            }
        }

        private void OnDestroy()
        {
            if (_runtimeMat != null)
            {
                Destroy(_runtimeMat);
            }
        }

        public void TriggerWaveOrJump()
        {
            _hopTimer = hopDuration;
            _waveSpin = 18f;
        }

        public void SetTintColor(Color tint)
        {
            if (_runtimeMat == null) return;
            if (_runtimeMat.HasProperty(BaseColorId)) _runtimeMat.SetColor(BaseColorId, tint);
            if (_runtimeMat.HasProperty(ColorId)) _runtimeMat.SetColor(ColorId, tint);
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            float bobY = Mathf.Sin(t * idleBobSpeed) * idleBobHeight;
            float swayZ = Mathf.Sin(t * idleBobSpeed * 0.75f) * idleSwayAngle;
            float stretchY = 1f + Mathf.Sin(t * idleBobSpeed * 2f) * 0.015f;

            if (_hopTimer > 0f)
            {
                _hopTimer = Mathf.Max(0f, _hopTimer - dt);
                float norm = 1f - (_hopTimer / Mathf.Max(0.01f, hopDuration));
                float arc = Mathf.Sin(norm * Mathf.PI);
                bobY += arc * hopHeight;
                swayZ += Mathf.Sin(norm * Mathf.PI * 3f) * _waveSpin * (1f - norm);
                stretchY += arc * 0.08f;
            }

            transform.localPosition = _baseLocalPos + new Vector3(0f, bobY, 0f);
            transform.localRotation = _baseLocalRot * Quaternion.Euler(0f, 0f, swayZ);
            transform.localScale = new Vector3(
                _baseLocalScale.x / Mathf.Sqrt(stretchY),
                _baseLocalScale.y * stretchY,
                _baseLocalScale.z / Mathf.Sqrt(stretchY));
        }
    }
}
