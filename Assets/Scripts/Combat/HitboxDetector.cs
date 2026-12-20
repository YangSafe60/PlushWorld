using System;
using System.Collections.Generic;
using UnityEngine;
using PlushWorld.Core;
using PlushWorld.Health;
using PlushWorld.Ragdoll;

namespace PlushWorld.Combat
{
    public struct AttackHitInfo
    {
        public int attackInstanceId;
        public GameObject attackerRoot;
        public GameObject targetRoot;
        public Collider hitCollider;
        public Rigidbody hitRigidbody;
        public AttackDataSO attackData;
        public Vector3 hitPoint;
        public Vector3 hitNormal;
        public float impactSpeed;
    }

    /// <summary>
    /// Attached to striking bones (LowerArm.L, LowerArm.R, LowerLeg.R, Head).
    /// Detects valid high-velocity impacts during an attack's active window, prevents multi-hits
    /// on the same target per swing, applies knockback impulse, deals health damage, and emits AttackHitInfo.
    /// </summary>
    public class HitboxDetector : MonoBehaviour
    {
        private ActiveRagdollController _ownerRagdoll;
        private readonly HashSet<int> _hitTargetIds = new HashSet<int>();

        private AttackDataSO _activeAttack;
        private int _activeAttackInstanceId;
        private Vector3 _strikeDirection;
        private Action<AttackHitInfo> _onHitCallback;
        private bool _isActive;

        public void Initialize(ActiveRagdollController owner)
        {
            _ownerRagdoll = owner;
        }

        public void BeginActiveWindow(AttackDataSO attack, int attackInstanceId, Vector3 strikeDir, Action<AttackHitInfo> onHitCallback)
        {
            _activeAttack = attack;
            _activeAttackInstanceId = attackInstanceId;
            _strikeDirection = strikeDir.sqrMagnitude > 1e-4f ? strikeDir.normalized : Vector3.forward;
            _onHitCallback = onHitCallback;
            _hitTargetIds.Clear();
            _isActive = attack != null;
        }

        public void EndActiveWindow()
        {
            _isActive = false;
            _activeAttack = null;
            _activeAttackInstanceId = 0;
            _onHitCallback = null;
            _hitTargetIds.Clear();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!_isActive || _activeAttack == null) return;
            if (_ownerRagdoll != null && _ownerRagdoll.ContainsOwnCollider(collision.collider)) return;

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < _activeAttack.minImpactSpeed) return;

            GameObject targetRoot = ResolveTargetRoot(collision);
            int targetId = targetRoot.GetInstanceID();
            if (!_hitTargetIds.Add(targetId)) return;

            ContactPoint contact = collision.GetContact(0);
            Rigidbody hitRb = collision.rigidbody;
            if (hitRb != null && !hitRb.isKinematic)
            {
                Vector3 impulse = _strikeDirection * _activeAttack.knockbackImpulse + Vector3.up * _activeAttack.upwardKnockback;
                hitRb.AddForceAtPosition(impulse, contact.point, ForceMode.Impulse);
            }

            AttackHitInfo hitInfo = new AttackHitInfo
            {
                attackInstanceId = _activeAttackInstanceId,
                attackerRoot = _ownerRagdoll != null ? _ownerRagdoll.gameObject : transform.root.gameObject,
                targetRoot = targetRoot,
                hitCollider = collision.collider,
                hitRigidbody = hitRb,
                attackData = _activeAttack,
                hitPoint = contact.point,
                hitNormal = contact.normal,
                impactSpeed = impactSpeed
            };

            HealthSystem targetHealth = targetRoot.GetComponent<HealthSystem>();
            if (targetHealth == null)
            {
                targetHealth = targetRoot.GetComponentInParent<HealthSystem>();
            }
            if (targetHealth != null)
            {
                targetHealth.TryApplyDamage(hitInfo);
            }

            _onHitCallback?.Invoke(hitInfo);
        }

        private static GameObject ResolveTargetRoot(Collision collision)
        {
            if (collision.rigidbody != null)
            {
                ActiveRagdollController targetRagdoll = collision.rigidbody.GetComponentInParent<ActiveRagdollController>();
                return targetRagdoll != null ? targetRagdoll.gameObject : collision.rigidbody.gameObject;
            }

            return collision.collider.gameObject;
        }
    }
}
