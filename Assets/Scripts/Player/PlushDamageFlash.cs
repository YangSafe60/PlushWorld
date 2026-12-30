using UnityEngine;
using PlushWorld.Combat;

namespace PlushWorld.Health
{
    /// <summary>
    /// Flashes the plushie's SkinnedMeshRenderer color briefly when taking damage using MaterialPropertyBlock.
    /// </summary>
    [RequireComponent(typeof(HealthSystem))]
    public class PlushDamageFlash : MonoBehaviour
    {
        [SerializeField] private Color flashColor = new Color(1f, 0.25f, 0.25f, 1f);
        [SerializeField, Min(0.03f)] private float flashDuration = 0.14f;

        private HealthSystem _health;
        private SkinnedMeshRenderer _renderer;
        private MaterialPropertyBlock _propBlock;
        private Color _baseTint = Color.white;
        private float _flashUntil = -10f;
        private bool _isFlashing;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private void Awake()
        {
            _health = GetComponent<HealthSystem>();
            _renderer = GetComponentInChildren<SkinnedMeshRenderer>();
            _propBlock = new MaterialPropertyBlock();

            if (_renderer != null && _renderer.sharedMaterial != null)
            {
                Material mat = _renderer.sharedMaterial;
                if (mat.HasProperty(BaseColorId))
                {
                    _baseTint = mat.GetColor(BaseColorId);
                }
                else if (mat.HasProperty(ColorId))
                {
                    _baseTint = mat.GetColor(ColorId);
                }
            }
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.OnDamaged += HandleDamaged;
                _health.OnRevived += HandleRevived;
            }
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.OnDamaged -= HandleDamaged;
                _health.OnRevived -= HandleRevived;
            }
        }

        public void SetBaseTint(Color tint)
        {
            _baseTint = tint;
            if (!_isFlashing)
            {
                ApplyColor(_baseTint);
            }
        }

        public void TriggerFlash()
        {
            _flashUntil = Time.time + flashDuration;
            _isFlashing = true;
            ApplyColor(flashColor);
        }

        private void HandleDamaged(AttackHitInfo hitInfo, float damage)
        {
            TriggerFlash();
        }

        private void HandleRevived()
        {
            _isFlashing = false;
            ApplyColor(_baseTint);
        }

        private void Update()
        {
            if (!_isFlashing) return;

            if (Time.time >= _flashUntil)
            {
                _isFlashing = false;
                ApplyColor(_baseTint);
            }
        }

        private void ApplyColor(Color color)
        {
            if (_renderer == null || _propBlock == null) return;

            bool isMultiMaterial = _renderer.sharedMaterials != null && _renderer.sharedMaterials.Length > 1;
            if (isMultiMaterial)
            {
                // Preserve authentic multi-material plush colors (eyes, snout, belly, fur) when not flashing
                if (!_isFlashing && color == Color.white)
                {
                    _renderer.SetPropertyBlock(null);
                    return;
                }
                if (!_isFlashing)
                {
                    // Apply tint only to submesh 0 (primary fur) or clear so black eyes & cream belly stay clean
                    _renderer.SetPropertyBlock(null);
                    _renderer.GetPropertyBlock(_propBlock, 0);
                    Color baseMatCol = _renderer.sharedMaterials[0] != null && _renderer.sharedMaterials[0].HasProperty(BaseColorId)
                        ? _renderer.sharedMaterials[0].GetColor(BaseColorId)
                        : Color.white;
                    _propBlock.SetColor(BaseColorId, baseMatCol * color);
                    _renderer.SetPropertyBlock(_propBlock, 0);
                    return;
                }
            }

            _renderer.GetPropertyBlock(_propBlock);
            _propBlock.SetColor(BaseColorId, color);
            _propBlock.SetColor(ColorId, color);
            _renderer.SetPropertyBlock(_propBlock);
        }
    }
}
