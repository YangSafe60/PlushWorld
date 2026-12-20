using UnityEngine;
using PlushWorld.Ragdoll;

namespace PlushWorld.Health
{
    /// <summary>
    /// Spawns 3 procedural golden orbiting stars above the plushie's head while unconscious,
    /// giving clear visual feedback without needing an on-screen health bar.
    /// </summary>
    [RequireComponent(typeof(HealthSystem))]
    public class PlushDizzyEffect : MonoBehaviour
    {
        [SerializeField] private float orbitRadius = 0.28f;
        [SerializeField] private float orbitSpeed = 240f;
        [SerializeField] private float heightAboveHead = 0.62f;
        [SerializeField] private float starSize = 0.065f;

        private HealthSystem _health;
        private ActiveRagdollController _ragdoll;
        private Transform _headTransform;
        private GameObject _orbitPivot;
        private Material _starMaterial;

        private void Awake()
        {
            _health = GetComponent<HealthSystem>();
            _ragdoll = GetComponent<ActiveRagdollController>();
            BuildStars();
        }

        private void Start()
        {
            if (_ragdoll != null && _ragdoll.TryGetBone(BodyPartType.Head, out RagdollBone head))
            {
                _headTransform = head.transform;
            }
            SetVisible(_health != null && _health.IsKnockedOut);
        }

        private void OnEnable()
        {
            if (_health != null)
            {
                _health.OnKnockedOut += HandleKnockedOut;
                _health.OnRevived += HandleRevived;
            }
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.OnKnockedOut -= HandleKnockedOut;
                _health.OnRevived -= HandleRevived;
            }
        }

        private void OnDestroy()
        {
            if (_orbitPivot != null) Destroy(_orbitPivot);
            if (_starMaterial != null) Destroy(_starMaterial);
        }

        private void BuildStars()
        {
            _orbitPivot = new GameObject("DizzyStarsPivot");
            _orbitPivot.transform.SetParent(transform, false);

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            _starMaterial = new Material(shader);
            Color starColor = new Color(1f, 0.88f, 0.18f, 1f);
            if (_starMaterial.HasProperty("_BaseColor")) _starMaterial.SetColor("_BaseColor", starColor);
            if (_starMaterial.HasProperty("_Color")) _starMaterial.SetColor("_Color", starColor);

            const int count = 3;
            for (int i = 0; i < count; i++)
            {
                GameObject star = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                star.name = $"DizzyStar_{i}";
                Collider col = star.GetComponent<Collider>();
                if (col != null) Destroy(col);

                float angle = i * Mathf.PI * 2f / count;
                star.transform.SetParent(_orbitPivot.transform, false);
                star.transform.localPosition = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * orbitRadius;
                star.transform.localScale = Vector3.one * starSize;

                MeshRenderer mr = star.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = _starMaterial;
            }

            _orbitPivot.SetActive(false);
        }

        public void SetDizzyVisible(bool visible) => SetVisible(visible);

        private void HandleKnockedOut() => SetVisible(true);
        private void HandleRevived() => SetVisible(false);

        private void SetVisible(bool visible)
        {
            if (_orbitPivot != null)
            {
                _orbitPivot.SetActive(visible);
            }
        }

        private void LateUpdate()
        {
            if (_orbitPivot == null || !_orbitPivot.activeSelf) return;

            Transform anchor = _headTransform != null ? _headTransform : transform;
            _orbitPivot.transform.position = anchor.position + Vector3.up * heightAboveHead;
            _orbitPivot.transform.Rotate(Vector3.up, orbitSpeed * Time.deltaTime, Space.World);
        }
    }
}
