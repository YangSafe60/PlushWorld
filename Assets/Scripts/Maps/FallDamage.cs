using Unity.Netcode;
using UnityEngine;
using PlushWorld.Health;
using PlushWorld.Ragdoll;

namespace PlushWorld.Maps
{
    /// <summary>
    /// Tracks high falls (especially after being dropped by the Giant Claw) on an Active Ragdoll player.
    /// Impacts from > 4m deal proportional fall damage (40–70 HP) and trigger a 2.5s Ragdoll Stun/KO + cotton burst.
    /// </summary>
    public class FallDamage : MonoBehaviour
    {
        [SerializeField] private float minFallHeight = 4.0f;
        [SerializeField] private float minImpactSpeed = 8.0f;
        [SerializeField] private float minFallDamage = 40f;
        [SerializeField] private float maxFallDamage = 70f;
        [SerializeField] private float stunDuration = 2.5f;

        private ActiveRagdollController _ragdoll;
        private HealthSystem _health;
        private bool _isArmedByClaw;
        private float _peakY;
        private float _prevVerticalSpeed;
        private float _lastFallDamageAt = -10f;

        private bool CanSimulate =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        private void Awake()
        {
            _ragdoll = GetComponent<ActiveRagdollController>();
            _health = GetComponent<HealthSystem>();
        }

        public void ArmClawDrop(float dropStartY)
        {
            _isArmedByClaw = true;
            _peakY = dropStartY;
        }

        private void FixedUpdate()
        {
            if (!CanSimulate || _ragdoll == null || _ragdoll.HipsRb == null || _health == null) return;

            Rigidbody hips = _ragdoll.HipsRb;
            float y = hips.position.y;
#if UNITY_6000_0_OR_NEWER
            float vy = hips.linearVelocity.y;
#else
            float vy = hips.velocity.y;
#endif

            if (y > _peakY && vy > -0.5f)
            {
                _peakY = y;
            }

            // Detect sudden vertical deceleration (landing impact after high fall)
            bool impacted = _prevVerticalSpeed <= -minImpactSpeed && vy > _prevVerticalSpeed * 0.45f;
            if (impacted && Time.time - _lastFallDamageAt > 1.2f)
            {
                float fallHeight = _peakY - y;
                if (fallHeight >= minFallHeight || (_isArmedByClaw && fallHeight >= 3.0f))
                {
                    float t = Mathf.Clamp01((fallHeight - minFallHeight) / 5.0f);
                    float dmg = Mathf.Lerp(minFallDamage, maxFallDamage, t);
                    _health.ApplyEnvironmentalDamage(dmg, stunDuration);
                    SpawnCottonBurst(hips.position);
                    _lastFallDamageAt = Time.time;
                }

                _isArmedByClaw = false;
                _peakY = y;
            }
            else if (Mathf.Abs(vy) < 0.35f && y < 2.0f && !_isArmedByClaw)
            {
                _peakY = y;
            }

            _prevVerticalSpeed = vy;
        }

        private static void SpawnCottonBurst(Vector3 pos)
        {
            GameObject go = new GameObject("FallCottonBurst");
            go.transform.position = pos;
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.45f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.startColor = new Color(1f, 0.98f, 0.92f, 0.92f);
            main.gravityModifier = 0.6f;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;

            ps.Play();
            Destroy(go, 1.8f);
        }
    }
}
