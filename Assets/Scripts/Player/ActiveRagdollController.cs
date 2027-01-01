using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using PlushWorld.Core;

namespace PlushWorld.Ragdoll
{
    public enum RagdollState
    {
        Active,
        Staggered,
        KnockedOut
    }

    /// <summary>
    /// Controls all ConfigurableJoints on a plushie character, handles self-collision exclusion,
    /// world-space upright stabilization, character-space bone posing, and Active/Staggered/KnockedOut states.
    /// </summary>
    public class ActiveRagdollController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private PlushStatsSO stats;
        [SerializeField] private Rigidbody hipsRb;
        [SerializeField] private ConfigurableJoint hipWorldJoint;
        [SerializeField] private RagdollBone[] bones;

        private readonly Dictionary<BodyPartType, RagdollBone> _boneLookup = new Dictionary<BodyPartType, RagdollBone>();
        private readonly List<Collider> _allColliders = new List<Collider>();
        private readonly List<Rigidbody> _allRigidbodies = new List<Rigidbody>();
        private readonly List<RagdollBone> _bonesByDepth = new List<RagdollBone>();

        private Transform _armatureTransform;
        private Vector3 _armatureInitialLocalPos;
        private Quaternion _armatureInitialLocalRot = Quaternion.identity;
        private Quaternion _hipsStartWorldRotation = Quaternion.identity;
        private float _initialRootYaw;
        private float _desiredFacingYaw;
        private float _globalSpringScale = 1f;
        private float _temporaryUprightScale = 1f;
        private bool _standingForceSuspended;
        private bool _headAssistSuspended;
        private bool _isSpawnSettling;
        private Coroutine _spawnSettleCoroutine;

        public PlushStatsSO Stats => stats;
        public Rigidbody HipsRb => hipsRb;
        public RagdollState CurrentState { get; private set; } = RagdollState.Active;
        public bool IsSpawnSettling => _isSpawnSettling;
        public float CurrentFacingYaw => _desiredFacingYaw;
        public Vector3 ForwardDirection => Quaternion.Euler(0f, _desiredFacingYaw, 0f) * Vector3.forward;
        public Vector3 RightDirection => Quaternion.Euler(0f, _desiredFacingYaw, 0f) * Vector3.right;

        private static bool _playerLayerCollisionsEnsured;

        private void Awake()
        {
            EnsurePlayerVsPlayerLayerCollisions();
            InitializeBones();
            IgnoreInternalCollisions();
            ApplyJointDrives();
        }

        /// <summary>
        /// Guarantees that all Player layers (8..11: Player1..Player4, plus this object's layer)
        /// physically collide with each other (including same-layer collisions for 5..8 players
        /// and Phone Party guests), while IgnoreInternalCollisions() excludes only same-ragdoll limbs.
        /// </summary>
        private void EnsurePlayerVsPlayerLayerCollisions()
        {
            if (!_playerLayerCollisionsEnsured)
            {
                _playerLayerCollisionsEnsured = true;
                for (int a = 8; a <= 11; a++)
                {
                    for (int b = a; b <= 11; b++)
                    {
                        Physics.IgnoreLayerCollision(a, b, false);
                    }
                }
            }
            int ownLayer = gameObject.layer;
            if (ownLayer >= 8 && ownLayer <= 11)
            {
                Physics.IgnoreLayerCollision(ownLayer, ownLayer, false);
            }
        }

        public void AssignSetupReferences(PlushStatsSO plushStats, Rigidbody hipsRigidbody, ConfigurableJoint uprightJoint, RagdollBone[] ragdollBones)
        {
            stats = plushStats;
            hipsRb = hipsRigidbody;
            hipWorldJoint = uprightJoint;
            bones = ragdollBones;
        }

        private void InitializeBones()
        {
            if (bones == null || bones.Length == 0)
            {
                bones = GetComponentsInChildren<RagdollBone>();
            }

            _boneLookup.Clear();
            _allColliders.Clear();
            _allRigidbodies.Clear();
            _bonesByDepth.Clear();

            foreach (RagdollBone bone in bones)
            {
                if (bone == null) continue;
                bone.CacheComponents();
                bone.CacheCharacterSpaceRest(transform);
                _boneLookup[bone.PartType] = bone;
                _bonesByDepth.Add(bone);

                if (bone.BoneCollider != null) _allColliders.Add(bone.BoneCollider);
                if (bone.Rb != null) _allRigidbodies.Add(bone.Rb);
            }

            _bonesByDepth.Sort((a, b) => GetTransformDepth(a.transform).CompareTo(GetTransformDepth(b.transform)));

            if (hipsRb == null && TryGetBone(BodyPartType.Hips, out RagdollBone hipsBone))
            {
                hipsRb = hipsBone.Rb;
                if (hipWorldJoint == null) hipWorldJoint = hipsBone.Joint;
            }

            if (hipsRb != null)
            {
                _armatureTransform = hipsRb.transform.parent;
                if (_armatureTransform != null && _armatureTransform != transform)
                {
                    _armatureInitialLocalPos = _armatureTransform.localPosition;
                    _armatureInitialLocalRot = _armatureTransform.localRotation;
                }
                _hipsStartWorldRotation = hipsRb.transform.rotation;
                _initialRootYaw = transform.eulerAngles.y;
                _desiredFacingYaw = _initialRootYaw;
            }
        }

        private static int GetTransformDepth(Transform t)
        {
            int depth = 0;
            while (t != null && t.parent != null)
            {
                depth++;
                t = t.parent;
            }
            return depth;
        }

        private void IgnoreInternalCollisions()
        {
            // Ignore collisions strictly between colliders belonging to THIS player instance (transform.root)
            Collider[] ownCols = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < ownCols.Length; i++)
            {
                if (ownCols[i] == null) continue;
                for (int j = i + 1; j < ownCols.Length; j++)
                {
                    if (ownCols[j] != null)
                    {
                        Physics.IgnoreCollision(ownCols[i], ownCols[j], true);
                    }
                }
            }
        }

        public bool TryGetBone(BodyPartType part, out RagdollBone bone)
        {
            return _boneLookup.TryGetValue(part, out bone) && bone != null;
        }

        public bool ContainsOwnCollider(Collider col)
        {
            return col != null && _allColliders.Contains(col);
        }

        public IReadOnlyList<Rigidbody> GetAllRigidbodies() => _allRigidbodies;
        public IReadOnlyList<Collider> GetAllColliders() => _allColliders;

        public void SetStandingSuspended(bool suspended)
        {
            if (suspended && _spawnSettleCoroutine != null)
            {
                StopCoroutine(_spawnSettleCoroutine);
                _spawnSettleCoroutine = null;
                _isSpawnSettling = false;
            }
            _standingForceSuspended = suspended;
        }

        public void SetHeadAssistSuspended(bool suspended)
        {
            _headAssistSuspended = suspended;
        }

        public void SetTemporaryUprightScale(float scale)
        {
            float clamped = Mathf.Clamp01(scale);
            if (Mathf.Approximately(_temporaryUprightScale, clamped)) return;
            _temporaryUprightScale = clamped;
            ApplyHipJointDrive();
        }

        public void SetDesiredFacingYaw(float yawDegrees)
        {
            _desiredFacingYaw = yawDegrees;
            if (hipWorldJoint == null || CurrentState == RagdollState.KnockedOut) return;

            float yawDelta = Mathf.DeltaAngle(_initialRootYaw, _desiredFacingYaw);
            Quaternion targetWorldRot = Quaternion.Euler(0f, yawDelta, 0f) * _hipsStartWorldRotation;
            hipWorldJoint.SetTargetRotationWorld(targetWorldRot, _hipsStartWorldRotation);
        }

        public void ResetPoseToSpawn(Vector3 spawnPosition, Quaternion spawnRotation)
        {
            foreach (Rigidbody rb in _allRigidbodies)
            {
                if (rb == null) continue;
                if (!rb.isKinematic)
                {
#if UNITY_6000_0_OR_NEWER
                    rb.linearVelocity = Vector3.zero;
#else
                    rb.velocity = Vector3.zero;
#endif
                    rb.angularVelocity = Vector3.zero;
                }
                rb.isKinematic = true;
            }

            transform.SetPositionAndRotation(spawnPosition, spawnRotation);

            if (_armatureTransform != null && _armatureTransform != transform)
            {
                _armatureTransform.SetLocalPositionAndRotation(_armatureInitialLocalPos, _armatureInitialLocalRot);
            }

            foreach (RagdollBone bone in _bonesByDepth)
            {
                if (bone == null) continue;
                bone.transform.SetLocalPositionAndRotation(bone.InitialLocalPosition, bone.InitialLocalRotation);
                if (bone.Joint != null && bone.Joint != hipWorldJoint)
                {
                    bone.Joint.targetRotation = Quaternion.identity;
                }
            }

            Physics.SyncTransforms();

            foreach (Rigidbody rb in _allRigidbodies)
            {
                if (rb == null) continue;
                rb.isKinematic = false;
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = Vector3.zero;
#else
                rb.velocity = Vector3.zero;
#endif
                rb.angularVelocity = Vector3.zero;
            }

            _standingForceSuspended = false;
            _headAssistSuspended = false;
            _temporaryUprightScale = 1f;
            _desiredFacingYaw = spawnRotation.eulerAngles.y;
            SetState(RagdollState.Active);
            SetDesiredFacingYaw(_desiredFacingYaw);

            // Soften initial joint/upright impulses and zero residual physics velocities for ~0.15s
            if (isActiveAndEnabled)
            {
                if (_spawnSettleCoroutine != null)
                {
                    StopCoroutine(_spawnSettleCoroutine);
                }
                _spawnSettleCoroutine = StartCoroutine(SpawnSettleRoutine(0.15f));
            }
        }

        private void ZeroAllBodyVelocities()
        {
            foreach (Rigidbody rb in _allRigidbodies)
            {
                if (rb == null || rb.isKinematic) continue;
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = Vector3.zero;
#else
                rb.velocity = Vector3.zero;
#endif
                rb.angularVelocity = Vector3.zero;
            }
        }

        private IEnumerator SpawnSettleRoutine(float settleDuration)
        {
            _isSpawnSettling = true;
            _standingForceSuspended = true;
            _headAssistSuspended = true;
            SetTemporaryUprightScale(0.20f);
            ZeroAllBodyVelocities();

            // First physics step: clear any contact depenetration spike
            yield return new WaitForFixedUpdate();
            ZeroAllBodyVelocities();

            float elapsed = 0f;
            while (elapsed < settleDuration)
            {
                elapsed += Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
            }

            _isSpawnSettling = false;
            _standingForceSuspended = false;
            _headAssistSuspended = false;
            SetTemporaryUprightScale(1f);
            _spawnSettleCoroutine = null;
        }

        /// <summary>
        /// Applies an instantaneous velocity boost to every dynamic bone (used for leaping out of spawn boxes).
        /// </summary>
        public void LaunchWithVelocity(Vector3 velocity)
        {
            foreach (Rigidbody rb in _allRigidbodies)
            {
                if (rb == null || rb.isKinematic) continue;
                rb.AddForce(velocity, ForceMode.VelocityChange);
            }
        }

        public void SetBoneTargetOffset(BodyPartType part, Quaternion localOffset)
        {
            if (CurrentState == RagdollState.KnockedOut) return;
            if (!TryGetBone(part, out RagdollBone bone)) return;
            if (bone.Joint == null || bone.Joint == hipWorldJoint) return;

            bone.Joint.SetTargetRotationLocal(bone.InitialLocalRotation * localOffset, bone.InitialLocalRotation);
        }

        /// <summary>
        /// Drives a bone's targetRotation using a rotation delta expressed in Unity Character Space
        /// (+X Right, +Y Up, +Z Forward), independent of Blender's exported bone roll.
        /// </summary>
        public void SetBoneTargetCharacterSpace(BodyPartType part, Quaternion characterSpaceDelta)
        {
            if (CurrentState == RagdollState.KnockedOut) return;
            if (!TryGetBone(part, out RagdollBone bone)) return;
            if (bone.Joint == null || bone.Joint == hipWorldJoint) return;

            Quaternion targetLocalRot =
                Quaternion.Inverse(bone.ParentRestRotationInCharacterSpace) *
                characterSpaceDelta *
                bone.RestRotationInCharacterSpace;

            bone.Joint.SetTargetRotationLocal(targetLocalRot, bone.InitialLocalRotation);
        }

        public void AddVelocityChangeToAllBones(Vector3 deltaVelocity, bool clearNegativeVerticalVelocity = false)
        {
            foreach (Rigidbody rb in _allRigidbodies)
            {
                if (rb == null) continue;
                if (clearNegativeVerticalVelocity)
                {
#if UNITY_6000_0_OR_NEWER
                    Vector3 v = rb.linearVelocity;
                    if (v.y < 0f) rb.linearVelocity = new Vector3(v.x, 0f, v.z);
#else
                    Vector3 v = rb.velocity;
                    if (v.y < 0f) rb.velocity = new Vector3(v.x, 0f, v.z);
#endif
                }
                rb.AddForce(deltaVelocity, ForceMode.VelocityChange);
            }
        }

        public void SetState(RagdollState newState)
        {
            if (CurrentState == newState) return;
            CurrentState = newState;

            _globalSpringScale = newState switch
            {
                RagdollState.Active => 1f,
                RagdollState.Staggered => 0.25f,
                RagdollState.KnockedOut => 0f,
                _ => 1f
            };

            ApplyJointDrives();
        }

        public void ApplyStandingForce(bool isGrounded, float groundDistance)
        {
            if (stats == null || hipsRb == null) return;
            if (CurrentState != RagdollState.Active || _standingForceSuspended || !isGrounded) return;

            float heightError = stats.targetHipHeight - groundDistance;
#if UNITY_6000_0_OR_NEWER
            float verticalVelocity = hipsRb.linearVelocity.y;
#else
            float verticalVelocity = hipsRb.velocity.y;
#endif
            float liftForce = (heightError * stats.hipHeightSpring) - (verticalVelocity * stats.hipHeightDamper);
            liftForce = Mathf.Clamp(liftForce, -160f, 720f);
            hipsRb.AddForce(Vector3.up * liftForce, ForceMode.Force);
        }

        public void ApplyUprightAssist()
        {
            if (stats == null || CurrentState != RagdollState.Active || _headAssistSuspended) return;

            float gravityMag = Physics.gravity.magnitude;

            if (TryGetBone(BodyPartType.Head, out RagdollBone head) && head.Rb != null)
            {
                head.Rb.AddForce(Vector3.up * (head.Rb.mass * gravityMag * stats.headUpwardAssist), ForceMode.Force);
                ApplyBoneUprightTorque(head, stats.headUprightTorque);
            }

            if (TryGetBone(BodyPartType.Chest, out RagdollBone chest) && chest.Rb != null)
            {
                chest.Rb.AddForce(Vector3.up * (chest.Rb.mass * gravityMag * stats.chestUpwardAssist), ForceMode.Force);
                ApplyBoneUprightTorque(chest, stats.headUprightTorque * 0.65f);
            }
        }

        private static void ApplyBoneUprightTorque(RagdollBone bone, float torqueStrength)
        {
            if (torqueStrength <= 0f || bone.Rb == null) return;

            // Compute this bone's rest-pose "Character Up" direction in current world space
            Vector3 currentCharUp = bone.transform.rotation * Quaternion.Inverse(bone.RestRotationInCharacterSpace) * Vector3.up;
            Vector3 torqueAxis = Vector3.Cross(currentCharUp, Vector3.up);
            bone.Rb.AddTorque(torqueAxis * torqueStrength, ForceMode.Force);
        }

        public void ApplyJointDrives()
        {
            if (stats == null) return;
            ApplyHipJointDrive();

            foreach (RagdollBone bone in _boneLookup.Values)
            {
                if (bone == null || bone.Joint == null || bone.Joint == hipWorldJoint) continue;

                GetBaseDriveForPart(bone.PartType, out float baseSpring, out float baseDamper);
                float scale = _globalSpringScale * bone.SpringMultiplier;

                JointDrive drive = bone.Joint.slerpDrive;
                drive.positionSpring = baseSpring * scale;
                drive.positionDamper = baseDamper * scale;
                drive.maximumForce = float.MaxValue;
                bone.Joint.slerpDrive = drive;
            }
        }

        private void ApplyHipJointDrive()
        {
            if (hipWorldJoint == null || stats == null) return;

            float stateScale = CurrentState == RagdollState.Staggered ? 0.2f : _globalSpringScale;
            float scale = stateScale * _temporaryUprightScale;

            JointDrive hipDrive = hipWorldJoint.slerpDrive;
            hipDrive.positionSpring = stats.uprightSpring * scale;
            hipDrive.positionDamper = stats.uprightDamper * scale;
            hipDrive.maximumForce = float.MaxValue;
            hipWorldJoint.slerpDrive = hipDrive;
        }

        private void GetBaseDriveForPart(BodyPartType part, out float spring, out float damper)
        {
            switch (part)
            {
                case BodyPartType.Spine:
                case BodyPartType.Chest:
                    spring = stats.spineSpring;
                    damper = stats.spineDamper;
                    break;
                case BodyPartType.Neck:
                case BodyPartType.Head:
                    spring = stats.neckHeadSpring;
                    damper = stats.neckHeadDamper;
                    break;
                case BodyPartType.UpperArmL:
                case BodyPartType.LowerArmL:
                case BodyPartType.UpperArmR:
                case BodyPartType.LowerArmR:
                    spring = stats.armSpring;
                    damper = stats.armDamper;
                    break;
                case BodyPartType.UpperLegL:
                case BodyPartType.LowerLegL:
                case BodyPartType.UpperLegR:
                case BodyPartType.LowerLegR:
                    spring = stats.legSpring;
                    damper = stats.legDamper;
                    break;
                case BodyPartType.Tail:
                    spring = stats.tailSpring;
                    damper = stats.tailDamper;
                    break;
                default:
                    spring = stats.spineSpring;
                    damper = stats.spineDamper;
                    break;
            }
        }
    }
}
