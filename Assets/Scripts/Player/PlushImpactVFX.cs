using UnityEngine;
using PlushWorld.Camera;

namespace PlushWorld.Combat
{
    /// <summary>
    /// Spawns a procedural cartoon spark burst on combat impacts and triggers micro camera shake.
    /// </summary>
    [RequireComponent(typeof(CombatSystem))]
    public class PlushImpactVFX : MonoBehaviour
    {
        [SerializeField] private ThirdPersonPlushCamera ownerCamera;
        [SerializeField] private Color sparkColor = new Color(1f, 0.88f, 0.30f, 1f);
        [SerializeField] private float shakeIntensity = 0.12f;
        [SerializeField] private float shakeDuration = 0.12f;

        private CombatSystem _combat;
        private Material _particleMaterial;
        private bool _autoVfxEnabled = true;

        private void Awake()
        {
            _combat = GetComponent<CombatSystem>();
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                         ?? Shader.Find("Universal Render Pipeline/Unlit")
                         ?? Shader.Find("Particles/Standard Unlit");
            if (shader != null)
            {
                _particleMaterial = new Material(shader);
                if (_particleMaterial.HasProperty("_BaseColor")) _particleMaterial.SetColor("_BaseColor", sparkColor);
                if (_particleMaterial.HasProperty("_Color")) _particleMaterial.SetColor("_Color", sparkColor);
            }
        }

        private void OnEnable()
        {
            if (_combat != null)
            {
                _combat.OnAttackLanded += HandleAttackLanded;
            }
        }

        private void OnDisable()
        {
            if (_combat != null)
            {
                _combat.OnAttackLanded -= HandleAttackLanded;
            }
        }

        private void OnDestroy()
        {
            if (_particleMaterial != null)
            {
                Destroy(_particleMaterial);
            }
        }

        public void AssignCamera(ThirdPersonPlushCamera cam)
        {
            ownerCamera = cam;
        }

        public void SetAutoVfxEnabled(bool enabled)
        {
            _autoVfxEnabled = enabled;
        }

        public void TriggerImpactEffect(Vector3 hitPoint, bool applyShake)
        {
            SpawnHitBurst(hitPoint);

            if (applyShake && ownerCamera != null)
            {
                ownerCamera.AddShake(shakeIntensity, shakeDuration);
            }
        }

        private void HandleAttackLanded(AttackHitInfo hitInfo)
        {
            if (!_autoVfxEnabled) return;
            TriggerImpactEffect(hitInfo.hitPoint, applyShake: true);
        }

        private void SpawnHitBurst(Vector3 position)
        {
            GameObject vfxGo = new GameObject("HitBurstVFX");
            vfxGo.transform.position = position;

            ParticleSystem ps = vfxGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.25f;
            main.loop = false;
            main.startLifetime = 0.25f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.8f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = sparkColor;
            main.gravityModifier = 0.6f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.06f;

            ParticleSystemRenderer psr = vfxGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null && _particleMaterial != null)
            {
                psr.sharedMaterial = _particleMaterial;
            }

            ps.Play();
            Destroy(vfxGo, 0.8f);
        }
    }
}
