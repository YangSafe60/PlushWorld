using UnityEngine;
using PlushWorld.Audio;
using PlushWorld.Ragdoll;

namespace PlushWorld.Maps
{
    /// <summary>
    /// Trigger zone inside the giant Dog Bowl water surface (Bowl_Water_Surface).
    /// Entering the water does NOT kill — it applies the "Encharcado" (Soaked) state for 5s:
    /// - ~30% movement speed reduction
    /// - Slight mass increase (+25% on Hips)
    /// - Dripping water droplet ParticleSystem falling from the plushie.
    /// </summary>
    public class WaterBowlSoakZone : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float soakDuration = 5.0f;
        [SerializeField, Range(0.4f, 0.95f)] private float soakedSpeedMultiplier = 0.70f;
        [SerializeField, Range(1.0f, 1.6f)] private float soakedMassMultiplier = 1.25f;

        private float _lastSplashSfxTime = -10f;

        private void OnTriggerEnter(Collider other)
        {
            if (other == null) return;
            ActiveRagdollController ragdoll = other.GetComponentInParent<ActiveRagdollController>();
            if (ragdoll == null) return;

            PlushSoakedEffect soaked = ragdoll.GetComponent<PlushSoakedEffect>();
            if (soaked == null)
            {
                soaked = ragdoll.gameObject.AddComponent<PlushSoakedEffect>();
            }
            soaked.ApplySoak(soakDuration, soakedSpeedMultiplier, soakedMassMultiplier);

            if (Time.time - _lastSplashSfxTime > 0.35f)
            {
                _lastSplashSfxTime = Time.time;
                AudioManager.Instance?.PlayWaterSplash(other.transform.position);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (other == null) return;
            ActiveRagdollController ragdoll = other.GetComponentInParent<ActiveRagdollController>();
            if (ragdoll == null) return;

            PlushSoakedEffect soaked = ragdoll.GetComponent<PlushSoakedEffect>();
            if (soaked != null && soaked.RemainingTime < soakDuration * 0.85f)
            {
                soaked.ApplySoak(soakDuration, soakedSpeedMultiplier, soakedMassMultiplier);
            }
        }
    }

    /// <summary>
    /// Runtime status effect attached to any plushie that enters the giant Dog Bowl water.
    /// Cleans itself up completely after 5 seconds without modifying base character prefabs.
    /// </summary>
    public class PlushSoakedEffect : MonoBehaviour
    {
        private ActiveRagdollController _ragdoll;
        private PlushLocomotion _locomotion;
        private ParticleSystem _dripPs;
        private float _originalHipsMass = -1f;
        private float _soakedUntil = -10f;
        private bool _isActive;

        public bool IsSoaked => _isActive && Time.time < _soakedUntil;
        public float RemainingTime => Mathf.Max(0f, _soakedUntil - Time.time);

        private void Awake()
        {
            _ragdoll = GetComponent<ActiveRagdollController>();
            _locomotion = GetComponent<PlushLocomotion>();
        }

        public void ApplySoak(float duration, float speedMult, float massMult)
        {
            _soakedUntil = Time.time + Mathf.Max(0.5f, duration);

            if (!_isActive)
            {
                _isActive = true;
                if (_locomotion != null)
                {
                    _locomotion.ExternalSpeedMultiplier = speedMult;
                }
                if (_ragdoll != null && _ragdoll.HipsRb != null)
                {
                    _originalHipsMass = _ragdoll.HipsRb.mass;
                    _ragdoll.HipsRb.mass = _originalHipsMass * massMult;
                }
                EnsureDripParticles();
                if (_dripPs != null && !_dripPs.isPlaying)
                {
                    _dripPs.Play();
                }
            }
        }

        private void Update()
        {
            if (!_isActive) return;

            if (_dripPs != null && _ragdoll != null && _ragdoll.HipsRb != null)
            {
                _dripPs.transform.position = _ragdoll.HipsRb.position + Vector3.up * 0.25f;
            }

            if (Time.time >= _soakedUntil)
            {
                ClearSoak();
            }
        }

        private void OnDisable()
        {
            if (_isActive) ClearSoak();
        }

        private void ClearSoak()
        {
            _isActive = false;
            if (_locomotion != null)
            {
                _locomotion.ExternalSpeedMultiplier = 1f;
            }
            if (_ragdoll != null && _ragdoll.HipsRb != null && _originalHipsMass > 0f)
            {
                _ragdoll.HipsRb.mass = _originalHipsMass;
            }
            if (_dripPs != null)
            {
                _dripPs.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void EnsureDripParticles()
        {
            if (_dripPs != null) return;
            GameObject go = new GameObject("SoakedDrip_VFX");
            go.transform.SetParent(transform, false);
            _dripPs = go.AddComponent<ParticleSystem>();
            var main = _dripPs.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.40f, 0.70f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.28f, 0.78f, 1.0f, 0.90f),
                new Color(0.65f, 0.92f, 1.0f, 0.75f));
            main.gravityModifier = 1.4f;
            main.maxParticles = 60;

            var emission = _dripPs.emission;
            emission.rateOverTime = 24f;

            var shape = _dripPs.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.34f;

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (sh != null)
            {
                Material m = new Material(sh);
                m.SetColor("_BaseColor", new Color(0.35f, 0.82f, 1f, 0.9f));
                psr.sharedMaterial = m;
            }
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
}
