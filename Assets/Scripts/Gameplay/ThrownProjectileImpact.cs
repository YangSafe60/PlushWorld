using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using PlushWorld.Audio;
using PlushWorld.Combat;
using PlushWorld.Health;
using PlushWorld.Input;
using PlushWorld.Maps;
using PlushWorld.Ragdoll;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Lightweight temporary projectile impact handler activated for ~1.5s after a player
    /// throws an object. Triggers knockback + brief stun on hit players, rescues players
    /// caught in the Giant Dog's mouth on nose hit (Map_BackyardNightmare), and updates
    /// RubberBone bait priority on landing. Auto-disables when expired (zero idle overhead).
    /// </summary>
    [DisallowMultipleComponent]
    public class ThrownProjectileImpact : MonoBehaviour
    {
        private const float MinImpactSpeed = 5.0f;

        private Rigidbody _rb;
        private Transform _throwerRoot;
        private float _mass = 1.2f;
        private float _expiresAt;
        private bool _isRubberBone;
        private bool _boneBaitNotified;
        private bool _rescuedDogThisThrow;
        private readonly HashSet<int> _hitPlayers = new HashSet<int>();

        public bool IsArmed => enabled && Time.time <= _expiresAt;

        public static ThrownProjectileImpact Arm(
            GameObject target,
            Transform throwerRoot,
            float mass,
            float activeDuration = 1.5f)
        {
            if (target == null) return null;
            ThrownProjectileImpact impact = target.GetComponent<ThrownProjectileImpact>();
            if (impact == null)
            {
                impact = target.AddComponent<ThrownProjectileImpact>();
            }
            impact.Activate(throwerRoot, mass, activeDuration);
            return impact;
        }

        private void Activate(Transform throwerRoot, float mass, float activeDuration)
        {
            if (_rb == null) _rb = GetComponent<Rigidbody>();
            _throwerRoot = throwerRoot;
            _mass = Mathf.Max(0.1f, mass);
            _expiresAt = Time.time + Mathf.Max(0.4f, activeDuration);
            _isRubberBone = gameObject.name.IndexOf("RubberBone", System.StringComparison.OrdinalIgnoreCase) >= 0;
            _boneBaitNotified = false;
            _rescuedDogThisThrow = false;
            _hitPlayers.Clear();
            enabled = true;

            if (_isRubberBone && BackyardDogController.Instance != null)
            {
                BackyardDogController.Instance.RegisterBoneBait(transform.position);
            }
        }

        private void FixedUpdate()
        {
            if (Time.time > _expiresAt)
            {
                if (_isRubberBone && !_boneBaitNotified && BackyardDogController.Instance != null)
                {
                    BackyardDogController.Instance.RegisterBoneBait(transform.position);
                    _boneBaitNotified = true;
                }
                enabled = false;
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!enabled || collision == null || collision.collider == null) return;

            if (_isRubberBone && !_boneBaitNotified && BackyardDogController.Instance != null)
            {
                BackyardDogController.Instance.RegisterBoneBait(transform.position);
                _boneBaitNotified = true;
            }

            if (Time.time > _expiresAt)
            {
                enabled = false;
                return;
            }

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (_rb != null)
            {
#if UNITY_6000_0_OR_NEWER
                impactSpeed = Mathf.Max(impactSpeed, _rb.linearVelocity.magnitude);
#else
                impactSpeed = Mathf.Max(impactSpeed, _rb.velocity.magnitude);
#endif
            }

            if (impactSpeed < MinImpactSpeed) return;

            Vector3 hitPoint = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            Collider hitCol = collision.collider;

            // 1. Check Giant Dog Head / Snout hit in Map_BackyardNightmare -> immediate mouth rescue!
            if (!_rescuedDogThisThrow && IsDogHeadCollider(hitCol))
            {
                if (BackyardDogController.Instance != null)
                {
                    _rescuedDogThisThrow = true;
                    BackyardDogController.Instance.NotifyNoseHitByProjectile(hitPoint);
                    AudioManager.Instance?.PlayPunchHit(hitPoint);
                    AudioManager.Instance?.PlayPlushSqueak(hitPoint);
                }
                return;
            }

            // 2. Check another Player ActiveRagdoll hit -> knockback + brief stun (0.6s - 1.0s proportional to mass)
            ActiveRagdollController targetRagdoll = hitCol.GetComponentInParent<ActiveRagdollController>();
            if (targetRagdoll == null) return;
            if (_throwerRoot != null && (targetRagdoll.transform == _throwerRoot || targetRagdoll.transform.IsChildOf(_throwerRoot)))
            {
                return;
            }

            int pid = targetRagdoll.GetInstanceID();
            if (!_hitPlayers.Add(pid)) return;

            // Server-authoritative physics in multiplayer; direct in solo/offline
            bool canApplyPhysics = NetworkManager.Singleton == null
                || !NetworkManager.Singleton.IsListening
                || NetworkManager.Singleton.IsServer;

            if (canApplyPhysics)
            {
                Vector3 pushDir = (targetRagdoll.HipsRb != null
                    ? (targetRagdoll.HipsRb.position - transform.position)
                    : (targetRagdoll.transform.position - transform.position));
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 1e-4f) pushDir = transform.forward;
                pushDir.Normalize();

                float massT = Mathf.InverseLerp(0.5f, 6.0f, _mass);
                float knockbackVel = Mathf.Lerp(4.2f, 7.8f, massT);
                Vector3 knockVec = pushDir * knockbackVel + Vector3.up * Mathf.Lerp(1.6f, 2.8f, massT);

                if (targetRagdoll.HipsRb != null)
                {
                    targetRagdoll.HipsRb.AddForce(knockVec, ForceMode.VelocityChange);
                }

                float stunDuration = Mathf.Lerp(0.60f, 1.00f, massT);
                HealthSystem health = targetRagdoll.GetComponent<HealthSystem>();
                if (health != null)
                {
                    health.ApplyEnvironmentalDamage(Mathf.Lerp(6f, 14f, massT), stunDuration);
                }
            }

            AudioManager.Instance?.PlayPunchHit(hitPoint);
            AudioManager.Instance?.PlayPlushSqueak(hitPoint);

            // Haptic feedback for hit & thrower phones
            if (targetRagdoll.TryGetComponent(out PhonePlayerInputProvider victimPhone))
            {
                victimPhone.SendVibrate(65);
            }
            if (_throwerRoot != null && _throwerRoot.TryGetComponent(out PhonePlayerInputProvider throwerPhone))
            {
                throwerPhone.SendVibrate(30);
            }
        }

        private static bool IsDogHeadCollider(Collider col)
        {
            Transform t = col.transform;
            while (t != null)
            {
                string n = t.name;
                if (n.IndexOf("Backyard_DogHead", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Dog_Head", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Dog_Snout", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Dog_Jaw", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("Dog_Nose", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
                t = t.parent;
            }
            return false;
        }
    }
}
