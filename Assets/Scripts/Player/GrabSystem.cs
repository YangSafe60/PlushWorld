using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using PlushWorld.Health;
using PlushWorld.Input;
using PlushWorld.Ragdoll;

namespace PlushWorld.Combat
{
    /// <summary>
    /// Independent Left/Right hand grabbing (1 hand or 2 hands via holding mouse buttons/triggers),
    /// mouse-up hoisting/lifting, and dynamic lift difficulty (easy on K.O., medium on still,
    /// hard on struggling opponents).
    /// </summary>
    [RequireComponent(typeof(ActiveRagdollController))]
    [RequireComponent(typeof(PlushInputHandler))]
    public class GrabSystem : MonoBehaviour
    {
        private struct LiftProfile
        {
            public float ease;
            public float maxLift;
            public float liftSpeed;
            public float carryMoveSpeedMultiplier;
            public bool isStrugglingPlayer;
        }

        [Header("Grab Settings")]
        [SerializeField] private LayerMask grabLayers = ~0;
        [SerializeField, Min(0.08f)] private float grabRadius = 0.30f;
        [SerializeField, Min(50f)] private float grabBreakForce = 950f;
        [SerializeField, Min(50f)] private float oneHandStruggleBreakForce = 320f;

        [Header("Mouse-Up Lift & Throw")]
        [SerializeField, Min(0.0005f)] private float mouseLiftSensitivity = 0.0065f;
        [SerializeField, Min(0.1f)] private float gamepadLiftSpeed = 1.6f;
        [SerializeField, Min(1f)] private float maxLiftForce = 340f;
        [SerializeField, Min(1f)] private float liftSpring = 260f;
        [SerializeField, Min(0f)] private float liftDamper = 28f;
        [SerializeField, Min(0f)] private float throwForwardImpulse = 8.5f;
        [SerializeField, Min(0f)] private float throwUpwardImpulse = 3.8f;

        private ActiveRagdollController _ragdoll;
        private PlushInputHandler _input;
        private PlushLocomotion _locomotion;
        private CombatSystem _combat;
        private PlayerGrabController _playerGrab;

        private readonly Collider[] _overlapResults = new Collider[16];
        private ConfigurableJoint _leftHandJoint;
        private ConfigurableJoint _rightHandJoint;
        private Rigidbody _leftGrabbedRb;
        private Rigidbody _rightGrabbedRb;

        private bool _grabLeftHeld;
        private bool _grabRightHeld;
        private float _liftInputTarget;
        private float _effectiveLift;
        private bool _useExternalLiftTarget;

        public bool IsGrabbingLeft => _grabLeftHeld && CanUseGrabSystem();
        public bool IsGrabbingRight => _grabRightHeld && CanUseGrabSystem();
        public bool IsGrabbing => IsGrabbingLeft || IsGrabbingRight;
        public bool HasGrabbedTarget => _leftHandJoint != null || _rightHandJoint != null;
        public float EffectiveLift => _effectiveLift;
        public float LocalLiftInputTarget => _liftInputTarget;
        public float CarryMoveSpeedMultiplier { get; private set; } = 1f;

        private void Awake()
        {
            _ragdoll = GetComponent<ActiveRagdollController>();
            _input = GetComponent<PlushInputHandler>();
            _locomotion = GetComponent<PlushLocomotion>();
            _combat = GetComponent<CombatSystem>();
            _playerGrab = GetComponent<PlayerGrabController>();
        }

        private void OnEnable()
        {
            if (_input != null)
            {
                _input.OnGrabLeftChanged += HandleGrabLeftChanged;
                _input.OnGrabRightChanged += HandleGrabRightChanged;
            }
        }

        private void OnDisable()
        {
            if (_input != null)
            {
                _input.OnGrabLeftChanged -= HandleGrabLeftChanged;
                _input.OnGrabRightChanged -= HandleGrabRightChanged;
            }
            ReleaseAll(applyThrow: false);
        }

        public void SetGrabLayers(LayerMask mask)
        {
            grabLayers = mask;
        }

        public void SetExternalLiftTarget(float target)
        {
            _useExternalLiftTarget = true;
            _liftInputTarget = Mathf.Clamp01(target);
        }

        public void ForceRelease()
        {
            _grabLeftHeld = false;
            _grabRightHeld = false;
            ReleaseAll(applyThrow: false);
        }

        public bool IsPartControlled(BodyPartType part)
        {
            if (!CanUseGrabSystem()) return false;
            if (_playerGrab != null && _playerGrab.IsHoldingObject) return false;

            if (IsGrabbingLeft && (part == BodyPartType.UpperArmL || part == BodyPartType.LowerArmL))
            {
                return true;
            }

            if (IsGrabbingRight && (part == BodyPartType.UpperArmR || part == BodyPartType.LowerArmR))
            {
                return true;
            }

            if (HasGrabbedTarget && _effectiveLift > 0.25f &&
                (part == BodyPartType.Spine || part == BodyPartType.Chest))
            {
                return true;
            }

            return false;
        }

        private void HandleGrabLeftChanged(bool held)
        {
            _grabLeftHeld = held;
            if (!held)
            {
                ReleaseHand(isLeft: true, applyThrowIfLastHand: true);
            }
        }

        private void HandleGrabRightChanged(bool held)
        {
            _grabRightHeld = held;
            if (!held)
            {
                ReleaseHand(isLeft: false, applyThrowIfLastHand: true);
            }
        }

        private bool CanUseGrabSystem()
        {
            if (_ragdoll == null || _ragdoll.CurrentState != RagdollState.Active) return false;
            if (_locomotion != null && _locomotion.IsDodging) return false;
            return true;
        }

        private void Update()
        {
            if (_useExternalLiftTarget)
            {
                if (!IsGrabbing) _liftInputTarget = 0f;
                return;
            }

            if (!IsGrabbing)
            {
                _liftInputTarget = Mathf.MoveTowards(_liftInputTarget, 0f, Time.deltaTime * 4f);
                return;
            }

            if (_input != null && _input.PlayerIndex == 0 && Mouse.current != null)
            {
                float deltaY = Mouse.current.delta.ReadValue().y;
                if (Mathf.Abs(deltaY) > 0.01f)
                {
                    _liftInputTarget = Mathf.Clamp01(_liftInputTarget + deltaY * mouseLiftSensitivity);
                }
            }

            if (_input != null && Mathf.Abs(_input.LookInput.y) > 0.15f)
            {
                _liftInputTarget = Mathf.Clamp01(_liftInputTarget + _input.LookInput.y * gamepadLiftSpeed * Time.deltaTime);
            }

            if (_input != null && _input.IsLiftKeyHeld)
            {
                _liftInputTarget = Mathf.Clamp01(_liftInputTarget + gamepadLiftSpeed * Time.deltaTime);
            }
        }

        private void FixedUpdate()
        {
            if (!CanUseGrabSystem())
            {
                if (HasGrabbedTarget)
                {
                    ReleaseAll(applyThrow: false);
                }
                _effectiveLift = 0f;
                CarryMoveSpeedMultiplier = 1f;
                return;
            }

            if (_leftHandJoint == null) _leftGrabbedRb = null;
            if (_rightHandJoint == null) _rightGrabbedRb = null;

            bool leftAttacking = _combat != null && (_combat.IsPartControlled(BodyPartType.UpperArmL) || _combat.IsPartControlled(BodyPartType.LowerArmL));
            bool rightAttacking = _combat != null && (_combat.IsPartControlled(BodyPartType.UpperArmR) || _combat.IsPartControlled(BodyPartType.LowerArmR));

            if (_grabLeftHeld && !leftAttacking && _leftHandJoint == null)
            {
                TryAttachHand(BodyPartType.LowerArmL, ref _leftHandJoint, ref _leftGrabbedRb);
            }

            if (_grabRightHeld && !rightAttacking && _rightHandJoint == null)
            {
                TryAttachHand(BodyPartType.LowerArmR, ref _rightHandJoint, ref _rightGrabbedRb);
            }

            UpdateLiftAndDifficulty();
            DriveGrabPose(leftAttacking, rightAttacking);
            ApplyPhysicalLiftForces();
        }

        private void UpdateLiftAndDifficulty()
        {
            Rigidbody primaryTarget = _leftGrabbedRb != null ? _leftGrabbedRb : _rightGrabbedRb;
            if (primaryTarget == null)
            {
                _effectiveLift = Mathf.MoveTowards(_effectiveLift, _grabLeftHeld || _grabRightHeld ? _liftInputTarget * 0.65f : 0f, Time.fixedDeltaTime * 3.5f);
                CarryMoveSpeedMultiplier = 1f;
                return;
            }

            int handCount = 0;
            if (_leftHandJoint != null && _leftGrabbedRb == primaryTarget) handCount++;
            if (_rightHandJoint != null && _rightGrabbedRb == primaryTarget) handCount++;
            handCount = Mathf.Max(1, handCount);

            LiftProfile profile = EvaluateLiftProfile(primaryTarget, handCount);
            CarryMoveSpeedMultiplier = profile.carryMoveSpeedMultiplier;

            float handMultiplier = handCount >= 2 ? 1.0f : 0.52f;
            float allowedTarget = _liftInputTarget * profile.maxLift;
            _effectiveLift = Mathf.MoveTowards(_effectiveLift, allowedTarget, profile.liftSpeed * handMultiplier * Time.fixedDeltaTime);

            // Adjust break force when an awake opponent struggles against a 1-hand grab
            float desiredBreakForce = (handCount == 1 && profile.isStrugglingPlayer)
                ? oneHandStruggleBreakForce
                : grabBreakForce;

            if (_leftHandJoint != null) _leftHandJoint.breakForce = desiredBreakForce;
            if (_rightHandJoint != null) _rightHandJoint.breakForce = desiredBreakForce;
        }

        private LiftProfile EvaluateLiftProfile(Rigidbody targetRb, int handCount)
        {
            ActiveRagdollController otherRagdoll = targetRb.GetComponentInParent<ActiveRagdollController>();
            if (otherRagdoll != null)
            {
                HealthSystem targetHealth = otherRagdoll.GetComponent<HealthSystem>();
                if (targetHealth != null && targetHealth.IsKnockedOut)
                {
                    return new LiftProfile
                    {
                        ease = 1.0f,
                        maxLift = handCount >= 2 ? 1.0f : 0.72f,
                        liftSpeed = 2.6f,
                        carryMoveSpeedMultiplier = 0.78f,
                        isStrugglingPlayer = false
                    };
                }

                PlushInputHandler targetInput = otherRagdoll.GetComponent<PlushInputHandler>();
                CombatSystem targetCombat = otherRagdoll.GetComponent<CombatSystem>();
                bool hasInput = targetInput != null && targetInput.MoveInput.sqrMagnitude >= 0.02f;
                bool isAttacking = targetCombat != null && targetCombat.IsAttacking;
#if UNITY_6000_0_OR_NEWER
                Vector3 vel = otherRagdoll.HipsRb != null ? otherRagdoll.HipsRb.linearVelocity : targetRb.linearVelocity;
#else
                Vector3 vel = otherRagdoll.HipsRb != null ? otherRagdoll.HipsRb.velocity : targetRb.velocity;
#endif
                float horizSpeed = new Vector2(vel.x, vel.z).magnitude;
                bool isStill = !hasInput && !isAttacking && horizSpeed < 0.85f;

                if (isStill)
                {
                    return new LiftProfile
                    {
                        ease = 0.62f,
                        maxLift = handCount >= 2 ? 0.90f : 0.42f,
                        liftSpeed = 1.35f,
                        carryMoveSpeedMultiplier = 0.70f,
                        isStrugglingPlayer = false
                    };
                }

                return new LiftProfile
                {
                    ease = 0.24f,
                    maxLift = handCount >= 2 ? 0.45f : 0.15f,
                    liftSpeed = 0.65f,
                    carryMoveSpeedMultiplier = 0.62f,
                    isStrugglingPlayer = true
                };
            }

            // Grabbable prop (crate)
            float propEase = Mathf.Clamp(2.5f / Mathf.Max(0.5f, targetRb.mass), 0.4f, 1.15f);
            return new LiftProfile
            {
                ease = propEase,
                maxLift = handCount >= 2 ? 1.0f : 0.80f,
                liftSpeed = 2.2f,
                carryMoveSpeedMultiplier = 0.88f,
                isStrugglingPlayer = false
            };
        }

        private void DriveGrabPose(bool leftAttacking, bool rightAttacking)
        {
            // Yield full arm & torso pose control to PlayerGrabController while carrying a GrabbableObject
            if (_playerGrab != null && _playerGrab.IsHoldingObject) return;

            float t = _effectiveLift;

            if (IsGrabbingLeft && !leftAttacking)
            {
                Quaternion upperL = Quaternion.Slerp(Quaternion.Euler(0f, 72f, 12f), Quaternion.Euler(-78f, 30f, -50f), t);
                Quaternion lowerL = Quaternion.Slerp(Quaternion.Euler(0f, 18f, 0f), Quaternion.Euler(-22f, 10f, 0f), t);
                _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmL, upperL);
                _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmL, lowerL);
            }

            if (IsGrabbingRight && !rightAttacking)
            {
                Quaternion upperR = Quaternion.Slerp(Quaternion.Euler(0f, -72f, -12f), Quaternion.Euler(-78f, -30f, 50f), t);
                Quaternion lowerR = Quaternion.Slerp(Quaternion.Euler(0f, -18f, 0f), Quaternion.Euler(-22f, -10f, 0f), t);
                _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmR, upperR);
                _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmR, lowerR);
            }

            if (HasGrabbedTarget && t > 0.25f)
            {
                float backLean = -10f * t;
                _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Spine, Quaternion.Euler(backLean * 0.5f, 0f, 0f));
                _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.Euler(backLean * 0.5f, 0f, 0f));
            }
        }

        private void ApplyPhysicalLiftForces()
        {
            if (_ragdoll.HipsRb == null) return;

            Rigidbody primaryTarget = _leftGrabbedRb != null ? _leftGrabbedRb : _rightGrabbedRb;
            if (primaryTarget == null || primaryTarget.isKinematic) return;

            int handCount = 0;
            if (_leftHandJoint != null && _leftGrabbedRb == primaryTarget) handCount++;
            if (_rightHandJoint != null && _rightGrabbedRb == primaryTarget) handCount++;
            handCount = Mathf.Max(1, handCount);

            LiftProfile profile = EvaluateLiftProfile(primaryTarget, handCount);
            float handMultiplier = handCount >= 2 ? 1.0f : 0.52f;
            float maxForce = maxLiftForce * handMultiplier * profile.ease;

            float desiredY = _ragdoll.HipsRb.position.y + Mathf.Lerp(0.35f, 1.30f, _effectiveLift);

            ActiveRagdollController otherRagdoll = primaryTarget.GetComponentInParent<ActiveRagdollController>();
            if (otherRagdoll != null && otherRagdoll.HipsRb != null)
            {
                Rigidbody targetHips = otherRagdoll.HipsRb;
                float heightError = desiredY - targetHips.position.y;
#if UNITY_6000_0_OR_NEWER
                float targetVy = targetHips.linearVelocity.y;
#else
                float targetVy = targetHips.velocity.y;
#endif
                float liftForce = Mathf.Clamp((heightError * liftSpring) - (targetVy * liftDamper), -30f, maxForce);
                if (liftForce > 0f)
                {
                    targetHips.AddForce(Vector3.up * (liftForce * 0.65f), ForceMode.Force);
                    if (otherRagdoll.TryGetBone(BodyPartType.Chest, out RagdollBone targetChest) && targetChest.Rb != null)
                    {
                        targetChest.Rb.AddForce(Vector3.up * (liftForce * 0.35f), ForceMode.Force);
                    }
                    // Counter-weight on grabber so carrying feels heavy
                    _ragdoll.HipsRb.AddForce(Vector3.down * (liftForce * 0.22f), ForceMode.Force);
                }

                if (profile.isStrugglingPlayer)
                {
                    targetHips.AddForce(Vector3.down * 35f, ForceMode.Force);
                }
            }
            else
            {
                float heightError = desiredY - primaryTarget.position.y;
#if UNITY_6000_0_OR_NEWER
                float targetVy = primaryTarget.linearVelocity.y;
#else
                float targetVy = primaryTarget.velocity.y;
#endif
                float liftForce = Mathf.Clamp((heightError * liftSpring) - (targetVy * liftDamper), -20f, maxForce);
                if (liftForce > 0f)
                {
                    primaryTarget.AddForce(Vector3.up * liftForce, ForceMode.Force);
                }
            }
        }

        private void TryAttachHand(BodyPartType handPart, ref ConfigurableJoint handJoint, ref Rigidbody grabbedRb)
        {
            if (!_ragdoll.TryGetBone(handPart, out RagdollBone handBone) || handBone.Rb == null) return;

            Vector3 pawPos = GetPawWorldPosition(handBone);
            int count = Physics.OverlapSphereNonAlloc(pawPos, grabRadius, _overlapResults, grabLayers, QueryTriggerInteraction.Ignore);

            Rigidbody bestRb = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider col = _overlapResults[i];
                if (col == null || _ragdoll.ContainsOwnCollider(col)) continue;

                Rigidbody rb = col.attachedRigidbody;
                if (rb == null || rb.isKinematic) continue;
                // Weight-based GrabbableObjects are handled cleanly by PlayerGrabController when present
                if (GetComponent<PlayerGrabController>() != null && col.GetComponentInParent<PlushWorld.Lobby.GrabbableObject>() != null) continue;

                Vector3 closest = col.ClosestPoint(pawPos);
                float dSq = (closest - pawPos).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    bestRb = rb;
                }
            }

            if (bestRb == null) return;

            ConfigurableJoint joint = handBone.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = bestRb;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = handBone.transform.InverseTransformPoint(pawPos);
            joint.connectedAnchor = bestRb.transform.InverseTransformPoint(pawPos);

            joint.xMotion = ConfigurableJointMotion.Locked;
            joint.yMotion = ConfigurableJointMotion.Locked;
            joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = ConfigurableJointMotion.Free;
            joint.angularYMotion = ConfigurableJointMotion.Free;
            joint.angularZMotion = ConfigurableJointMotion.Free;

            joint.breakForce = grabBreakForce;
            joint.enableCollision = false;
            joint.enablePreprocessing = false;
            joint.projectionMode = JointProjectionMode.PositionAndRotation;
            joint.projectionDistance = 0.08f;

            handJoint = joint;
            grabbedRb = bestRb;
        }

        private static Vector3 GetPawWorldPosition(RagdollBone handBone)
        {
            if (handBone.BoneCollider is CapsuleCollider cc)
            {
                return handBone.transform.TransformPoint(cc.center * 1.6f);
            }
            return handBone.transform.position;
        }

        private void ReleaseHand(bool isLeft, bool applyThrowIfLastHand)
        {
            Rigidbody releasedRb = isLeft ? _leftGrabbedRb : _rightGrabbedRb;
            Rigidbody otherHandRb = isLeft ? _rightGrabbedRb : _leftGrabbedRb;

            if (isLeft)
            {
                if (_leftHandJoint != null)
                {
                    Destroy(_leftHandJoint);
                    _leftHandJoint = null;
                }
                _leftGrabbedRb = null;
            }
            else
            {
                if (_rightHandJoint != null)
                {
                    Destroy(_rightHandJoint);
                    _rightHandJoint = null;
                }
                _rightGrabbedRb = null;
            }

            if (applyThrowIfLastHand && releasedRb != null && releasedRb != otherHandRb)
            {
                ApplyThrowImpulse(releasedRb);
            }
        }

        private void ReleaseAll(bool applyThrow)
        {
            HashSet<Rigidbody> releasedBodies = null;
            if (applyThrow)
            {
                releasedBodies = new HashSet<Rigidbody>();
                if (_leftGrabbedRb != null) releasedBodies.Add(_leftGrabbedRb);
                if (_rightGrabbedRb != null) releasedBodies.Add(_rightGrabbedRb);
            }

            if (_leftHandJoint != null)
            {
                Destroy(_leftHandJoint);
                _leftHandJoint = null;
            }
            if (_rightHandJoint != null)
            {
                Destroy(_rightHandJoint);
                _rightHandJoint = null;
            }

            _leftGrabbedRb = null;
            _rightGrabbedRb = null;

            if (applyThrow && releasedBodies != null)
            {
                foreach (Rigidbody rb in releasedBodies)
                {
                    ApplyThrowImpulse(rb);
                }
            }

            _liftInputTarget = 0f;
            _effectiveLift = 0f;
            CarryMoveSpeedMultiplier = 1f;
        }

        private void ApplyThrowImpulse(Rigidbody rb)
        {
            if (rb == null || rb.isKinematic || _ragdoll == null) return;

            float liftBonus = 1f + _effectiveLift * 0.55f;
            Vector3 throwImpulse = (_ragdoll.ForwardDirection * throwForwardImpulse + Vector3.up * throwUpwardImpulse) * liftBonus;

            ActiveRagdollController otherRagdoll = rb.GetComponentInParent<ActiveRagdollController>();
            if (otherRagdoll != null && otherRagdoll != _ragdoll)
            {
                otherRagdoll.AddVelocityChangeToAllBones(throwImpulse * 0.75f, clearNegativeVerticalVelocity: true);
            }
            else
            {
                rb.AddForce(throwImpulse, ForceMode.Impulse);
            }
        }
    }
}
