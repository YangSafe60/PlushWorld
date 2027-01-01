using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using PlushWorld.Audio;
using PlushWorld.Input;
using PlushWorld.Lobby;
using PlushWorld.Maps;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;

namespace PlushWorld.Combat
{
    /// <summary>
    /// Weight-aware physical Grab / Carry / Throw controller for Active Ragdoll plushies.
    /// Computes dynamic forward distance from the grabbed object's real Collider bounds
    /// (playerChestRadius + objectHalfDepth + clearance) at chest/belly height so objects
    /// never clip into the torso or float in front of the face, and dynamically aims both
    /// Active Ragdoll arms/hands around the left and right sides of the held object.
    /// </summary>
    [RequireComponent(typeof(ActiveRagdollController))]
    [RequireComponent(typeof(PlushInputHandler))]
    public class PlayerGrabController : MonoBehaviour
    {
        [Header("Detection")]
        [SerializeField] private LayerMask grabbableLayers = ~0;
        [SerializeField, Min(0.2f)] private float detectRadius = 1.10f;
        [SerializeField, Min(0.1f)] private float detectForwardOffset = 0.62f;

        [Header("Dynamic Carry Framing")]
        [SerializeField, Min(0.1f)] private float playerChestRadius = 0.22f;
        [SerializeField, Min(0.04f)] private float frontClearance = 0.12f;
        [SerializeField, Min(0.04f)] private float heavyExtraClearance = 0.04f;
        [SerializeField] private float chestBaseHeightOffset = 0.0f;

        [Header("Active Ragdoll Arm Hold Assist")]
        [SerializeField, Min(0f)] private float pawHoldSpring = 36f;
        [SerializeField, Min(0f)] private float pawHoldDamper = 5.5f;
        [SerializeField, Min(0f)] private float pawMaxAssistForce = 26f;

        [Header("Throw Physics (Weight-Based)")]
        [SerializeField, Min(1f)] private float lightMassThreshold = 6.0f;
        [SerializeField, Min(1f)] private float lightMinThrowSpeed = 14.0f;
        [SerializeField, Min(1f)] private float lightMaxThrowSpeed = 20.0f;
        [SerializeField, Min(0.5f)] private float heavyMinShoveSpeed = 3.0f;
        [SerializeField, Min(0.5f)] private float heavyMaxShoveSpeed = 5.0f;
        [SerializeField, Range(0.15f, 0.45f)] private float lightThrowUpArc = 0.30f;
        [SerializeField, Min(0.05f)] private float collisionRestoreDelay = 0.25f;
        [SerializeField, Min(0.05f)] private float grabCooldown = 0.22f;

        private ActiveRagdollController _ragdoll;
        private PlushInputHandler _input;
        private PlushLocomotion _locomotion;
        private NetworkBehaviour _networkOwner;

        private Transform _leftHandTip;
        private Transform _rightHandTip;
        private Vector3 _leftArmRestDirChar = Vector3.left;
        private Vector3 _rightArmRestDirChar = Vector3.right;
        private float _cachedChestRadius;

        private readonly Collider[] _overlapBuffer = new Collider[24];
        private readonly List<(Collider playerCol, Collider objCol)> _ignoredPairs = new List<(Collider, Collider)>();

        private GrabbableObject _heldObject;
        private ConfigurableJoint _carryJoint;
        private Rigidbody _anchorBody;

        private Vector3 _heldLocalCenter;
        private float _heldHalfDepth = 0.25f;
        private float _heldHalfWidth = 0.25f;
        private float _heldHalfHeight = 0.25f;

        private bool _grabHeld;
        private bool _forcedTestHold;
        private bool _throwPressed;
        private float _nextGrabAllowedAt;
        private float _lastThrowAt = -10f;

        public bool IsHoldingObject => _heldObject != null && _carryJoint != null;
        public bool RecentlyThrew => (Time.time - _lastThrowAt) < 0.18f;
        public GrabbableObject HeldObject => _heldObject;
        public float CarryMoveSpeedMultiplier => IsHoldingObject ? _heldObject.MoveSpeedMultiplier : 1f;
        public float CurrentCarryForwardDistance => _cachedChestRadius + _heldHalfDepth + frontClearance +
            (_heldObject != null && _heldObject.WeightCategory == WeightCategory.Heavy ? heavyExtraClearance : 0f);

        private bool CanReadLocalInput
        {
            get
            {
                if (GetComponent<PhonePlayerInputProvider>() != null) return false;
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && _networkOwner != null)
                {
                    return _networkOwner.IsOwner;
                }
                return _input != null && _input.PlayerIndex == 0;
            }
        }

        public void TriggerRemoteThrow()
        {
            if (IsHoldingObject)
            {
                _throwPressed = true;
            }
        }

        private void Awake()
        {
            _ragdoll = GetComponent<ActiveRagdollController>();
            _input = GetComponent<PlushInputHandler>();
            _locomotion = GetComponent<PlushLocomotion>();
            _networkOwner = GetComponent<NetworkBehaviour>();
            _cachedChestRadius = playerChestRadius;
        }

        private void Start()
        {
            CacheRigMeasurements();
        }

        private void OnDisable()
        {
            ReleaseObject(applyThrow: false);
        }

        private void CacheRigMeasurements()
        {
            if (_ragdoll == null) return;

            if (_ragdoll.TryGetBone(BodyPartType.Chest, out RagdollBone chest) && chest.BoneCollider is CapsuleCollider chestCap)
            {
                _cachedChestRadius = Mathf.Clamp(chestCap.radius + 0.02f, 0.16f, 0.34f);
            }
            else
            {
                _cachedChestRadius = playerChestRadius;
            }

            // Optional LeftHand / RightHand bone lookup (works seamlessly with Gira's LowerArm.L/R and unified Hand_L/R rigs)
            _leftHandTip = FindOptionalHandBone("Hand_L", "LeftHand", "Hand.L");
            _rightHandTip = FindOptionalHandBone("Hand_R", "RightHand", "Hand.R");

            // Cache true Character-Space upper arm rest directions so BOTH T-Pose (Gira) and A-Pose (Bento/Dino/Pipoca/Tico) aim accurately!
            Quaternion invRoot = Quaternion.Inverse(transform.rotation);
            if (_ragdoll.TryGetBone(BodyPartType.UpperArmL, out RagdollBone uL) &&
                _ragdoll.TryGetBone(BodyPartType.LowerArmL, out RagdollBone lL))
            {
                Vector3 dL = invRoot * (lL.transform.position - uL.transform.position);
                if (dL.sqrMagnitude > 1e-4f) _leftArmRestDirChar = dL.normalized;
            }
            if (_ragdoll.TryGetBone(BodyPartType.UpperArmR, out RagdollBone uR) &&
                _ragdoll.TryGetBone(BodyPartType.LowerArmR, out RagdollBone lR))
            {
                Vector3 dR = invRoot * (lR.transform.position - uR.transform.position);
                if (dR.sqrMagnitude > 1e-4f) _rightArmRestDirChar = dR.normalized;
            }
        }

        private Transform FindOptionalHandBone(params string[] candidateNames)
        {
            foreach (Transform tf in GetComponentsInChildren<Transform>(true))
            {
                for (int i = 0; i < candidateNames.Length; i++)
                {
                    if (tf.name == candidateNames[i] || tf.name.EndsWith("." + candidateNames[i]))
                    {
                        return tf;
                    }
                }
            }
            return null;
        }

        public bool IsPartControlled(BodyPartType part)
        {
            if (!IsHoldingObject) return false;

            if (part == BodyPartType.UpperArmL || part == BodyPartType.LowerArmL ||
                part == BodyPartType.UpperArmR || part == BodyPartType.LowerArmR)
            {
                return true;
            }

            if (_heldObject.WeightCategory == WeightCategory.Heavy &&
                (part == BodyPartType.Spine || part == BodyPartType.Chest))
            {
                return true;
            }

            return false;
        }

        private void Update()
        {
            if (!CanOperate())
            {
                _grabHeld = false;
                _throwPressed = false;
                return;
            }

            bool eHeld = false;
            bool fPressed = false;
            bool rmbPressed = false;

            if (CanReadLocalInput)
            {
                InputRebindManager mgr = InputRebindManager.Instance;
                if (mgr != null && !mgr.IsRebinding)
                {
                    if (!PlushInputHandler.BlockMouseGameplayInput)
                    {
                        if (mgr.PlayerGrab != null && mgr.PlayerGrab.IsPressed()) eHeld = true;
                        if (IsHoldingObject && mgr.PlayerPunch != null && mgr.PlayerPunch.WasPressedThisFrame()) fPressed = true;
                    }
                    if (mgr.PlayerInteract != null && mgr.PlayerInteract.IsPressed()) eHeld = true;
                }
                else
                {
                    if (Keyboard.current != null)
                    {
                        eHeld = Keyboard.current.eKey.isPressed;
                        fPressed = Keyboard.current.fKey.wasPressedThisFrame;
                    }
                    if (Mouse.current != null && !PlushInputHandler.BlockMouseGameplayInput)
                    {
                        rmbPressed = Mouse.current.leftButton.wasPressedThisFrame;
                    }
                    if (Gamepad.current != null)
                    {
                        if (Gamepad.current.buttonWest.wasPressedThisFrame || Gamepad.current.rightTrigger.wasPressedThisFrame)
                        {
                            fPressed = true;
                        }
                    }
                }
            }

            bool inputGrabHeld = (_input != null && _input.IsGrabHeld) || eHeld;
            _grabHeld = inputGrabHeld || _forcedTestHold;

            if (IsHoldingObject && (fPressed || rmbPressed))
            {
                _throwPressed = true;
            }
        }

        private void FixedUpdate()
        {
            if (!CanOperate())
            {
                if (IsHoldingObject)
                {
                    ReleaseObject(applyThrow: false);
                }
                return;
            }

            // Detect broken joint (e.g., object snagged hard on wall)
            if (_heldObject != null && _carryJoint == null)
            {
                CleanupReleasedState(_heldObject, restoreCollisionsDelayed: true);
                _heldObject = null;
                RestoreNormalArmPose();
            }

            if (IsHoldingObject)
            {
                if (_throwPressed)
                {
                    _throwPressed = false;
                    ReleaseObject(applyThrow: true);
                    return;
                }

                if (!_grabHeld)
                {
                    ReleaseObject(applyThrow: false);
                    return;
                }

                UpdateCarryAnchorAndEffort();
                DriveCarryPose();
            }
            else
            {
                _throwPressed = false;
                if (_grabHeld && Time.time >= _nextGrabAllowedAt)
                {
                    TryGrabNearestObject();
                }
            }
        }

        private bool CanOperate()
        {
            if (_ragdoll == null || _ragdoll.CurrentState != RagdollState.Active) return false;
            if (_locomotion != null && _locomotion.IsDodging) return false;
            return _ragdoll.HipsRb != null;
        }

        private Rigidbody ResolveAnchorBody()
        {
            if (_ragdoll.TryGetBone(BodyPartType.Chest, out RagdollBone chest) && chest.Rb != null)
            {
                return chest.Rb;
            }
            return _ragdoll.HipsRb;
        }

        private void TryGrabNearestObject()
        {
            Rigidbody body = ResolveAnchorBody();
            if (body == null) return;

            Vector3 forward = _ragdoll.ForwardDirection;
            Vector3 probeCenter = body.position + forward * detectForwardOffset + Vector3.up * 0.04f;

            int hitCount = Physics.OverlapSphereNonAlloc(
                probeCenter,
                detectRadius,
                _overlapBuffer,
                grabbableLayers,
                QueryTriggerInteraction.Ignore);

            GrabbableObject best = null;
            float bestDistSq = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _overlapBuffer[i];
                if (col == null || _ragdoll.ContainsOwnCollider(col)) continue;

                GrabbableObject grabbable = col.GetComponentInParent<GrabbableObject>();
                if (grabbable == null || grabbable.IsCurrentlyGrabbed) continue;
                if (grabbable.Rb == null || grabbable.Rb.isKinematic) continue;

                Vector3 closest = col.ClosestPoint(probeCenter);
                float dSq = (closest - probeCenter).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = grabbable;
                }
            }

            if (best == null) return;

            AttachGrabbable(body, best);
        }

        /// <summary>
        /// Public helper for programmatic tests or interactions to grab a specific GrabbableObject cleanly.
        /// </summary>
        public bool ForceGrabObject(GrabbableObject target, bool holdUntilReleased = false)
        {
            if (target == null || target.IsCurrentlyGrabbed || target.Rb == null || target.Rb.isKinematic) return false;
            Rigidbody body = ResolveAnchorBody();
            if (body == null) return false;
            if (IsHoldingObject) ReleaseObject(applyThrow: false);
            _forcedTestHold = holdUntilReleased;
            _grabHeld = true;
            AttachGrabbable(body, target);
            return IsHoldingObject;
        }

        private void ComputeGrabbedGeometry(GrabbableObject target)
        {
            Collider[] cols = target.Colliders;
            Bounds worldBounds = new Bounds(target.transform.position, Vector3.one * 0.35f);
            bool hasBounds = false;

            // Prefer primary BoxCollider local center/extents directly so object yaw never inflates depth!
            if (target.TryGetComponent(out BoxCollider primaryBox) && !primaryBox.isTrigger)
            {
                _heldLocalCenter = primaryBox.center;
                Vector3 lossy = target.transform.lossyScale;
                Vector3 scaledHalf = new Vector3(
                    Mathf.Abs(primaryBox.size.x * lossy.x) * 0.5f,
                    Mathf.Abs(primaryBox.size.y * lossy.y) * 0.5f,
                    Mathf.Abs(primaryBox.size.z * lossy.z) * 0.5f);

                // Project local box axes onto world horizontal vs vertical so Blender 270-deg X rotation is handled cleanly
                Vector3 ax = target.transform.TransformDirection(Vector3.right) * scaledHalf.x;
                Vector3 ay = target.transform.TransformDirection(Vector3.up) * scaledHalf.y;
                Vector3 az = target.transform.TransformDirection(Vector3.forward) * scaledHalf.z;

                float vertHalf = Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y);
                float horizX = Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x);
                float horizZ = Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z);
                float horizRadius = Mathf.Sqrt(horizX * horizX + horizZ * horizZ) * 0.72f;

                _heldHalfHeight = Mathf.Clamp(vertHalf, 0.12f, 0.70f);
                _heldHalfDepth = Mathf.Clamp(horizRadius, 0.14f, 0.52f);
                _heldHalfWidth = Mathf.Clamp(horizRadius, 0.14f, 0.48f);
                return;
            }

            if (cols != null)
            {
                for (int i = 0; i < cols.Length; i++)
                {
                    Collider c = cols[i];
                    if (c == null || c.isTrigger) continue;
                    if (!hasBounds) { worldBounds = c.bounds; hasBounds = true; }
                    else worldBounds.Encapsulate(c.bounds);
                }
            }

            _heldLocalCenter = target.transform.InverseTransformPoint(worldBounds.center);
            _heldHalfHeight = Mathf.Clamp(worldBounds.extents.y, 0.12f, 0.70f);
            float hExt = Mathf.Max(worldBounds.extents.x, worldBounds.extents.z);
            _heldHalfDepth = Mathf.Clamp(hExt, 0.14f, 0.52f);
            _heldHalfWidth = Mathf.Clamp(hExt, 0.14f, 0.48f);
        }

        private void AttachGrabbable(Rigidbody anchorRb, GrabbableObject target)
        {
            if (_cachedChestRadius <= 0.05f) CacheRigMeasurements();

            _anchorBody = anchorRb;
            _heldObject = target;
            _heldObject.SetGrabbedState(true, transform);

            ComputeGrabbedGeometry(target);

            // Prevent ragdoll physics explosions by ignoring collisions between player bones and held prop
            SetSelfCollisionIgnored(target, ignore: true);

            // Calculate safe forward carry anchor in anchorRb local space (never clips torso, never floats in face)
            Vector3 desiredWorldAnchor = ComputeDesiredCarryWorldPosition(anchorRb, target);

            ConfigurableJoint joint = anchorRb.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = target.Rb;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = anchorRb.transform.InverseTransformPoint(desiredWorldAnchor);
            // Connect to the object's true geometric collider center (not bottom pivot!)
            joint.connectedAnchor = _heldLocalCenter;

            // Soft horizontal X/Z cage prevents heavy barrels/boxes from lagging backward into Gira's torso,
            // while keeping Y free so heavy props can naturally sag slightly under gravity without snapping the joint!
            joint.xMotion = ConfigurableJointMotion.Limited;
            joint.yMotion = ConfigurableJointMotion.Free;
            joint.zMotion = ConfigurableJointMotion.Limited;
            joint.linearLimit = new SoftJointLimit
            {
                limit = target.WeightCategory == WeightCategory.Heavy ? 0.24f : 0.18f,
                contactDistance = 0.05f
            };
            joint.linearLimitSpring = new SoftJointLimitSpring
            {
                spring = 260f,
                damper = 32f
            };

            joint.angularXMotion = ConfigurableJointMotion.Free;
            joint.angularYMotion = ConfigurableJointMotion.Free;
            joint.angularZMotion = ConfigurableJointMotion.Free;

            JointDrive horizDrive = new JointDrive
            {
                positionSpring = target.JointPositionSpring,
                positionDamper = target.JointPositionDamper,
                maximumForce = target.JointMaxHorizontalForce
            };
            JointDrive vertDrive = new JointDrive
            {
                positionSpring = target.JointPositionSpring * (target.WeightCategory == WeightCategory.Heavy ? 0.72f : 1.0f),
                positionDamper = target.JointPositionDamper,
                maximumForce = target.JointMaxVerticalForce
            };

            joint.xDrive = horizDrive;
            joint.yDrive = vertDrive;
            joint.zDrive = horizDrive;

            // Pure angular damper (zero spring!) so held props never spin wildly AND heavy Blender-rotated
            // barrels never torque or twist Gira's lightweight Chest bone upside-down!
            JointDrive slerpDrive = new JointDrive
            {
                positionSpring = 0f,
                positionDamper = target.WeightCategory == WeightCategory.Heavy ? 6f : 3.5f,
                maximumForce = 14f
            };
            joint.rotationDriveMode = RotationDriveMode.Slerp;
            joint.slerpDrive = slerpDrive;

            // Keep breakForce high enough that heavy barrels & boxes never snap on initial hoist or floor drag
            joint.breakForce = Mathf.Max(target.JointBreakForce, 12000f);
            // Scale reaction impulse fed back into Gira's lightweight Chest bone so heavy 13.5kg barrels
            // never flip or launch the ragdoll backwards while still conveying genuine physical heft!
            joint.massScale = target.WeightCategory == WeightCategory.Heavy
                ? 0.08f
                : (target.WeightCategory == WeightCategory.Medium ? 0.25f : 0.55f);
            joint.connectedMassScale = 1.0f;
            joint.enableCollision = false;
            joint.enablePreprocessing = false;

            _carryJoint = joint;
            AudioManager.Instance?.PlayGrab(target.transform.position);
        }

        private Vector3 ComputeDesiredCarryWorldPosition(Rigidbody anchorRb, GrabbableObject target)
        {
            Vector3 forward = _ragdoll.ForwardDirection;
            float clearance = frontClearance + (target.WeightCategory == WeightCategory.Heavy ? heavyExtraClearance : 0f);
            float forwardDist = _cachedChestRadius + _heldHalfDepth + clearance;

            // Chest/belly height: never floating in front of Gira's face, and bottom stays above floor
            float desiredY = anchorRb.position.y + chestBaseHeightOffset + target.LiftHeightOffset;
            float maxChestCeilingY = anchorRb.position.y + 0.16f;
            float minSafeFloorY = (_ragdoll.HipsRb != null ? _ragdoll.HipsRb.position.y - 0.12f : 0.10f) + _heldHalfHeight;
            desiredY = Mathf.Clamp(desiredY, minSafeFloorY, Mathf.Max(minSafeFloorY, maxChestCeilingY));

            Vector3 basePos = new Vector3(anchorRb.position.x, desiredY, anchorRb.position.z);
            return basePos + forward * forwardDist;
        }

        private void UpdateCarryAnchorAndEffort()
        {
            if (_carryJoint == null || _anchorBody == null || _heldObject == null) return;

            // Keep joint anchor smoothly tracking the character's forward facing direction & dynamic bounds distance
            Vector3 desiredWorldPos = ComputeDesiredCarryWorldPosition(_anchorBody, _heldObject);
            _carryJoint.anchor = _anchorBody.transform.InverseTransformPoint(desiredWorldPos);

            // Physical counter-weight on player for Heavy & Medium objects so weight is genuinely felt
            if (_heldObject.WeightCategory == WeightCategory.Heavy)
            {
                _ragdoll.HipsRb.AddForce(Vector3.down * 38f, ForceMode.Force);
            }
            else if (_heldObject.WeightCategory == WeightCategory.Medium)
            {
                _ragdoll.HipsRb.AddForce(Vector3.down * 12f, ForceMode.Force);
            }
        }

        private void DriveCarryPose()
        {
            if (_heldObject == null || _ragdoll == null) return;

            Quaternion charFacing = Quaternion.Euler(0f, _ragdoll.CurrentFacingYaw, 0f);
            Quaternion invCharFacing = Quaternion.Inverse(charFacing);
            Vector3 forward = charFacing * Vector3.forward;
            Vector3 right = charFacing * Vector3.right;

            Vector3 objCenterWorld = _heldObject.transform.TransformPoint(_heldLocalCenter);
            float sideGripOffset = Mathf.Clamp(_heldHalfWidth * 0.85f, 0.14f, 0.34f);

            // Slightly lower grip on heavy barrels, slightly centered on plushies/boxes
            float gripVerticalBias = _heldObject.WeightCategory == WeightCategory.Heavy ? -0.06f : 0f;
            Vector3 leftGripWorld = objCenterWorld - right * sideGripOffset + Vector3.up * gripVerticalBias;
            Vector3 rightGripWorld = objCenterWorld + right * sideGripOffset + Vector3.up * gripVerticalBias;

            // Drive Left Arm from its true Character-Space rest direction (T-Pose on Gira, A-Pose on new characters)
            if (_ragdoll.TryGetBone(BodyPartType.UpperArmL, out RagdollBone upperL))
            {
                Vector3 dirWorldL = leftGripWorld - upperL.transform.position;
                Vector3 dirCharL = invCharFacing * (dirWorldL.sqrMagnitude > 1e-4f ? dirWorldL.normalized : forward);
                dirCharL.z = Mathf.Max(dirCharL.z, 0.55f);
                dirCharL.y = Mathf.Clamp(dirCharL.y, -0.45f, 0.45f);
                dirCharL.Normalize();

                Quaternion upperRotL = Quaternion.FromToRotation(_leftArmRestDirChar, dirCharL);
                _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmL, upperRotL);
                // Forearm wraps gently inward (+Y yaw) around the left side of the held object
                _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmL, Quaternion.Euler(0f, 32f, 0f));
            }

            // Drive Right Arm from its true Character-Space rest direction
            if (_ragdoll.TryGetBone(BodyPartType.UpperArmR, out RagdollBone upperR))
            {
                Vector3 dirWorldR = rightGripWorld - upperR.transform.position;
                Vector3 dirCharR = invCharFacing * (dirWorldR.sqrMagnitude > 1e-4f ? dirWorldR.normalized : forward);
                dirCharR.z = Mathf.Max(dirCharR.z, 0.55f);
                dirCharR.y = Mathf.Clamp(dirCharR.y, -0.45f, 0.45f);
                dirCharR.Normalize();

                Quaternion upperRotR = Quaternion.FromToRotation(_rightArmRestDirChar, dirCharR);
                _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmR, upperRotR);
                // Forearm wraps gently inward (-Y yaw) around the right side of the held object
                _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmR, Quaternion.Euler(0f, -32f, 0f));
            }

            // Gentle spring assist pulling both hands/paws cleanly onto the left & right sides of the held object
            ApplyPawHoldAssist(BodyPartType.LowerArmL, _leftHandTip, leftGripWorld);
            ApplyPawHoldAssist(BodyPartType.LowerArmR, _rightHandTip, rightGripWorld);

            // Subtle strained torso lean for Heavy barrels
            if (_heldObject.WeightCategory == WeightCategory.Heavy)
            {
                _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Spine, Quaternion.Euler(12f, 0f, 0f));
                _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.Euler(10f, 0f, 0f));
            }
        }

        private void ApplyPawHoldAssist(BodyPartType lowerArmPart, Transform optionalHandBone, Vector3 targetGripWorld)
        {
            if (pawHoldSpring <= 0f || !_ragdoll.TryGetBone(lowerArmPart, out RagdollBone lowerBone) || lowerBone.Rb == null)
            {
                return;
            }

            Vector3 pawPos;
            if (optionalHandBone != null)
            {
                pawPos = optionalHandBone.position;
            }
            else if (lowerBone.BoneCollider is CapsuleCollider cap)
            {
                pawPos = lowerBone.transform.TransformPoint(cap.center * 1.7f);
            }
            else
            {
                pawPos = lowerBone.transform.position;
            }

            Vector3 posErr = targetGripWorld - pawPos;
#if UNITY_6000_0_OR_NEWER
            Vector3 relVel = lowerBone.Rb.linearVelocity - (_heldObject.Rb != null ? _heldObject.Rb.linearVelocity : Vector3.zero);
#else
            Vector3 relVel = lowerBone.Rb.velocity - (_heldObject.Rb != null ? _heldObject.Rb.velocity : Vector3.zero);
#endif
            Vector3 force = Vector3.ClampMagnitude(posErr * pawHoldSpring - relVel * pawHoldDamper, pawMaxAssistForce);
            lowerBone.Rb.AddForceAtPosition(force, pawPos, ForceMode.Force);
        }

        private void RestoreNormalArmPose()
        {
            if (_ragdoll == null || _ragdoll.CurrentState != RagdollState.Active) return;

            float drop = _ragdoll.Stats != null ? _ragdoll.Stats.idleArmDropAngle : 52f;
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmL, Quaternion.Euler(0f, 0f, drop));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmR, Quaternion.Euler(0f, 0f, -drop));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmL, Quaternion.Euler(-12f, 0f, 12f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmR, Quaternion.Euler(-12f, 0f, -12f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Spine, Quaternion.identity);
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.identity);
        }

        public void ReleaseObject(bool applyThrow)
        {
            if (_carryJoint != null)
            {
                Destroy(_carryJoint);
                _carryJoint = null;
            }

            GrabbableObject released = _heldObject;
            _heldObject = null;
            _anchorBody = null;
            _forcedTestHold = false;
            _nextGrabAllowedAt = Time.time + grabCooldown;

            // Immediately restore normal arm targets when dropping or throwing
            RestoreNormalArmPose();

            if (released == null) return;

            CleanupReleasedState(released, restoreCollisionsDelayed: true);

            if (applyThrow && released.Rb != null && !released.Rb.isKinematic)
            {
                _lastThrowAt = Time.time;
                ExecuteWeightBasedThrow(released);
            }
        }

        private Vector3 ResolveThrowDirection()
        {
            Vector3 forward = _ragdoll != null ? _ragdoll.ForwardDirection : transform.forward;
            if (CanReadLocalInput && UnityEngine.Camera.main != null)
            {
                Vector3 camFwd = UnityEngine.Camera.main.transform.forward;
                camFwd.y = Mathf.Clamp(camFwd.y, -0.10f, 0.25f);
                if (camFwd.sqrMagnitude > 0.01f)
                {
                    forward = camFwd.normalized;
                }
            }
            forward.y = 0f;
            if (forward.sqrMagnitude < 1e-4f) forward = transform.forward;
            return forward.normalized;
        }

        private void ExecuteWeightBasedThrow(GrabbableObject released)
        {
            Rigidbody rb = released.Rb;
            float mass = Mathf.Max(0.1f, rb.mass);
            bool isLight = mass <= lightMassThreshold;
            bool isRubberBone = released.gameObject.name.IndexOf("RubberBone", System.StringComparison.OrdinalIgnoreCase) >= 0;

            Vector3 dir = ResolveThrowDirection();
            Vector3 launchVel;
            Vector3 angularVel;

            if (isLight)
            {
                // Light props (mass <= 6.0): strong, crisp projectile throw (14-20 m/s scaled inversely by mass) + playful air spin
                float t = Mathf.InverseLerp(0.5f, lightMassThreshold, mass);
                float speed = Mathf.Lerp(lightMaxThrowSpeed, lightMinThrowSpeed, t);
                Vector3 arcDir = (dir + Vector3.up * lightThrowUpArc).normalized;
                launchVel = arcDir * speed;
                angularVel = new Vector3(
                    Random.Range(-7.5f, 7.5f),
                    Random.Range(-5.5f, 5.5f),
                    Random.Range(-7.5f, 7.5f));
            }
            else
            {
                // Medium / Heavy props (mass > 6.0): short shove/drop (3-5 m/s) — preserves weight, never flies across the map
                float t = Mathf.InverseLerp(lightMassThreshold, 18.0f, mass);
                float speed = Mathf.Lerp(heavyMaxShoveSpeed, heavyMinShoveSpeed, t);
                Vector3 shoveDir = (dir + Vector3.up * 0.16f).normalized;
                launchVel = shoveDir * speed;
                angularVel = Vector3.Cross(Vector3.up, dir) * 1.4f;
            }

            // Visual juice: snappy forward arm follow-through impulse on Active Ragdoll forearms
            ApplyThrowArmFollowThrough(dir, isLight ? 4.8f : 2.6f);

            // Multiplayer Server-Authoritative sync via NetworkPlushPlayer.RequestThrowPropRpc
            NetworkPlushPlayer netPlayer = GetComponent<NetworkPlushPlayer>();
            bool isNetListening = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
            bool isRemoteClient = isNetListening && netPlayer != null && netPlayer.IsSpawned && !netPlayer.IsServer;

            if (isRemoteClient)
            {
                NetworkObject propNet = released.GetComponent<NetworkObject>();
                ulong propNetId = (propNet != null && propNet.IsSpawned) ? propNet.NetworkObjectId : 0UL;
                netPlayer.RequestThrowPropRpc(
                    propNetId,
                    released.transform.position,
                    launchVel,
                    angularVel,
                    mass,
                    isLight,
                    isRubberBone);
            }
            else
            {
                // Host or Solo/Offline: apply VelocityChange directly + arm ThrownProjectileImpact + notify clients for SFX
#if UNITY_6000_0_OR_NEWER
                rb.linearVelocity = Vector3.zero;
#else
                rb.velocity = Vector3.zero;
#endif
                rb.AddForce(launchVel, ForceMode.VelocityChange);
                rb.angularVelocity = angularVel;

                if (isLight)
                {
                    ThrownProjectileImpact.Arm(released.gameObject, transform, mass, 1.5f);
                }
                else if (isRubberBone && BackyardDogController.Instance != null)
                {
                    BackyardDogController.Instance.RegisterBoneBait(released.transform.position);
                }

                if (isNetListening && netPlayer != null && netPlayer.IsSpawned && netPlayer.IsServer)
                {
                    netPlayer.PlayThrowSfxClientRpc(released.transform.position);
                }
                else
                {
                    AudioManager.Instance?.PlayThrow(released.transform.position);
                }
            }
        }

        private void ApplyThrowArmFollowThrough(Vector3 dir, float strength)
        {
            if (_ragdoll == null) return;
            Vector3 impulse = (dir + Vector3.up * 0.25f).normalized * strength;
            if (_ragdoll.TryGetBone(BodyPartType.LowerArmL, out RagdollBone armL) && armL.Rb != null)
            {
                armL.Rb.AddForce(impulse, ForceMode.VelocityChange);
            }
            if (_ragdoll.TryGetBone(BodyPartType.LowerArmR, out RagdollBone armR) && armR.Rb != null)
            {
                armR.Rb.AddForce(impulse, ForceMode.VelocityChange);
            }
        }

        private void CleanupReleasedState(GrabbableObject target, bool restoreCollisionsDelayed)
        {
            target.SetGrabbedState(false);

            if (_ignoredPairs.Count > 0)
            {
                List<(Collider, Collider)> snapshot = new List<(Collider, Collider)>(_ignoredPairs);
                _ignoredPairs.Clear();

                if (restoreCollisionsDelayed && isActiveAndEnabled)
                {
                    StartCoroutine(RestoreCollisionsAfterDelay(snapshot, collisionRestoreDelay));
                }
                else
                {
                    RestorePairsImmediate(snapshot);
                }
            }
        }

        private void SetSelfCollisionIgnored(GrabbableObject target, bool ignore)
        {
            if (_ragdoll == null || target == null) return;
            IReadOnlyList<Collider> playerCols = _ragdoll.GetAllColliders();
            Collider[] objCols = target.Colliders;
            if (playerCols == null || objCols == null) return;

            for (int i = 0; i < playerCols.Count; i++)
            {
                Collider pCol = playerCols[i];
                if (pCol == null) continue;
                for (int j = 0; j < objCols.Length; j++)
                {
                    Collider oCol = objCols[j];
                    if (oCol == null || oCol.isTrigger) continue;
                    Physics.IgnoreCollision(pCol, oCol, ignore);
                    if (ignore)
                    {
                        _ignoredPairs.Add((pCol, oCol));
                    }
                }
            }
        }

        private static IEnumerator RestoreCollisionsAfterDelay(List<(Collider playerCol, Collider objCol)> pairs, float delay)
        {
            yield return new WaitForSeconds(delay);
            RestorePairsImmediate(pairs);
        }

        private static void RestorePairsImmediate(List<(Collider playerCol, Collider objCol)> pairs)
        {
            for (int i = 0; i < pairs.Count; i++)
            {
                if (pairs[i].playerCol != null && pairs[i].objCol != null)
                {
                    Physics.IgnoreCollision(pairs[i].playerCol, pairs[i].objCol, false);
                }
            }
        }
    }
}
