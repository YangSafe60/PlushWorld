using System;
using System.Collections.Generic;
using UnityEngine;
using PlushWorld.Audio;
using PlushWorld.Core;
using PlushWorld.Health;
using PlushWorld.Input;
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
            if (collision == null || collision.collider == null) return;
            if (IsOwnCollider(collision.collider)) return;

            float impactSpeed = collision.relativeVelocity.magnitude;
            if (impactSpeed < Mathf.Min(_activeAttack.minImpactSpeed, 1.2f)) return;

            ContactPoint contact = collision.contactCount > 0 ? collision.GetContact(0) : default;
            Vector3 hitPoint = collision.contactCount > 0 ? contact.point : collision.collider.ClosestPoint(transform.position);
            Vector3 hitNormal = collision.contactCount > 0 ? contact.normal : -_strikeDirection;

            TryDeliverStrikeHit(collision.collider, collision.rigidbody, hitPoint, hitNormal, impactSpeed);
        }

        /// <summary>
        /// Allows CombatSystem to perform an active-window OverlapSphere melee sweep so fast
        /// punches/kicks/headbutts NEVER miss between physics sub-steps.
        /// </summary>
        public bool TryDeliverStrikeHit(Collider hitCollider, Rigidbody hitRb, Vector3 hitPoint, Vector3 hitNormal, float impactSpeed)
        {
            if (!_isActive || _activeAttack == null || hitCollider == null) return false;
            if (IsOwnCollider(hitCollider)) return false;

            GameObject attackerRoot = _ownerRagdoll != null ? _ownerRagdoll.gameObject : transform.root.gameObject;
            GameObject targetRoot = ResolveTargetRoot(hitCollider, hitRb);
            if (targetRoot == null || targetRoot == attackerRoot || targetRoot.transform.root == attackerRoot.transform.root)
            {
                return false;
            }

            int targetId = targetRoot.GetInstanceID();
            if (!_hitTargetIds.Add(targetId)) return false;

            ActiveRagdollController targetRagdoll = targetRoot.GetComponent<ActiveRagdollController>();
            Vector3 flatDir = _strikeDirection;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 1e-4f) flatDir = (targetRoot.transform.position - attackerRoot.transform.position);
            flatDir.y = 0f;
            flatDir = flatDir.sqrMagnitude > 1e-4f ? flatDir.normalized : Vector3.forward;

            // 1. Crisp VelocityChange knockback on the target's main torso/hips (or hit Rigidbody for props)
            if (targetRagdoll != null && targetRagdoll.HipsRb != null && !targetRagdoll.HipsRb.isKinematic)
            {
                float kbForward = Mathf.Clamp(_activeAttack.knockbackImpulse * 0.42f, 4.5f, 10.5f);
                float kbUp = Mathf.Clamp(_activeAttack.upwardKnockback * 0.35f, 1.8f, 4.2f);
                targetRagdoll.HipsRb.AddForce(flatDir * kbForward + Vector3.up * kbUp, ForceMode.VelocityChange);

                // Apply brief stagger/ragdoll state even in Lobby where HP damage may be disabled!
                if (targetRagdoll.CurrentState == RagdollState.Active)
                {
                    targetRagdoll.SetState(RagdollState.Staggered);
                    targetRagdoll.StartCoroutine(RecoverFromBriefStagger(targetRagdoll, 0.55f));
                }
            }
            else if (hitRb != null && !hitRb.isKinematic)
            {
                Vector3 impulse = flatDir * _activeAttack.knockbackImpulse + Vector3.up * _activeAttack.upwardKnockback;
                hitRb.AddForceAtPosition(impulse, hitPoint, ForceMode.Impulse);
            }

            AttackHitInfo hitInfo = new AttackHitInfo
            {
                attackInstanceId = _activeAttackInstanceId,
                attackerRoot = attackerRoot,
                targetRoot = targetRoot,
                hitCollider = hitCollider,
                hitRigidbody = hitRb,
                attackData = _activeAttack,
                hitPoint = hitPoint,
                hitNormal = hitNormal,
                impactSpeed = Mathf.Max(impactSpeed, _activeAttack.minImpactSpeed)
            };

            // 2. Apply HealthSystem damage/knockout when active in combat arenas
            HealthSystem targetHealth = targetRoot.GetComponent<HealthSystem>() ?? targetRoot.GetComponentInParent<HealthSystem>();
            if (targetHealth != null)
            {
                targetHealth.TryApplyDamage(hitInfo);
            }

            // 3. Impact SFX + WebSocket haptic vibration for both victim & attacker phones!
            AudioManager.Instance?.PlayPunchHit(hitPoint);
            if (targetRagdoll != null)
            {
                AudioManager.Instance?.PlayPlushSqueak(hitPoint);
                if (targetRagdoll.TryGetComponent(out PhonePlayerInputProvider victimPhone))
                {
                    victimPhone.SendVibrate(70);
                }
            }
            if (attackerRoot != null && attackerRoot.TryGetComponent(out PhonePlayerInputProvider attackerPhone))
            {
                attackerPhone.SendVibrate(35);
            }

            _onHitCallback?.Invoke(hitInfo);
            return true;
        }

        private bool IsOwnCollider(Collider col)
        {
            if (col == null) return true;
            if (_ownerRagdoll != null && _ownerRagdoll.ContainsOwnCollider(col)) return true;
            Transform ownRoot = _ownerRagdoll != null ? _ownerRagdoll.transform.root : transform.root;
            return col.transform.root == ownRoot;
        }

        private static System.Collections.IEnumerator RecoverFromBriefStagger(ActiveRagdollController target, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (target != null && target.CurrentState == RagdollState.Staggered)
            {
                target.SetState(RagdollState.Active);
            }
        }

        private static GameObject ResolveTargetRoot(Collider col, Rigidbody rb)
        {
            if (rb != null)
            {
                ActiveRagdollController targetRagdoll = rb.GetComponentInParent<ActiveRagdollController>();
                if (targetRagdoll != null) return targetRagdoll.gameObject;
                return rb.gameObject;
            }
            if (col != null)
            {
                ActiveRagdollController targetRagdoll = col.GetComponentInParent<ActiveRagdollController>();
                if (targetRagdoll != null) return targetRagdoll.gameObject;
                return col.gameObject;
            }
            return null;
        }
    }
}
