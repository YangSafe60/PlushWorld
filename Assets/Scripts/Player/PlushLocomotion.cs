using UnityEngine;
using PlushWorld.Audio;
using PlushWorld.Combat;
using PlushWorld.Core;
using PlushWorld.Input;

namespace PlushWorld.Ragdoll
{
    /// <summary>
    /// Handles camera-relative 8-direction movement, sprinting, jumping with ground verification,
    /// dodge rolling with physics impulse & cooldown, and procedural plushie walking gait.
    /// </summary>
    [RequireComponent(typeof(ActiveRagdollController))]
    [RequireComponent(typeof(PlushInputHandler))]
    public class PlushLocomotion : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private LayerMask groundLayers = ~0;

        private ActiveRagdollController _ragdoll;
        private PlushInputHandler _input;
        private CombatSystem _combat;
        private GrabSystem _grab;
        private PlayerGrabController _playerGrab;
        private readonly RaycastHit[] _groundHits = new RaycastHit[8];

        private float _facingYaw;
        private float _gaitPhase;
        private float _lastGroundedTime = -10f;
        private float _lastJumpPressedTime = -10f;
        private float _suspendStandingUntil = -10f;
        private float _ignoreInputUntil = -10f;

        private float _dodgeEndTime = -10f;
        private float _nextDodgeAllowedTime = -10f;
        private Vector3 _dodgeDirection = Vector3.forward;

        private bool _wasGrounded = true;
        private float _airborneTime;
        private float _nextFootstepTime;

        public bool IsGrounded { get; private set; }
        public float GroundDistance { get; private set; }
        public bool IsDodging => Time.time < _dodgeEndTime;
        public float ExternalSpeedMultiplier { get; set; } = 1f;

        private void Awake()
        {
            _ragdoll = GetComponent<ActiveRagdollController>();
            _input = GetComponent<PlushInputHandler>();
            _combat = GetComponent<CombatSystem>();
            _grab = GetComponent<GrabSystem>();
            _playerGrab = GetComponent<PlayerGrabController>();
        }

        public void SetCameraTransform(Transform camTransform)
        {
            cameraTransform = camTransform;
        }

        public void ResetLocomotionState(float yawDegrees)
        {
            _facingYaw = yawDegrees;
            _gaitPhase = 0f;
            _lastGroundedTime = -10f;
            _lastJumpPressedTime = -10f;
            _suspendStandingUntil = -10f;
            _ignoreInputUntil = Time.time + 0.20f;
            _dodgeEndTime = -10f;
            _nextDodgeAllowedTime = -10f;
            if (_ragdoll != null)
            {
                _ragdoll.SetDesiredFacingYaw(_facingYaw);
            }
        }

        private void OnEnable()
        {
            if (_input != null)
            {
                _input.OnJumpPressed += HandleJumpPressed;
                _input.OnDodgePressed += HandleDodgePressed;
            }
        }

        private void OnDisable()
        {
            if (_input != null)
            {
                _input.OnJumpPressed -= HandleJumpPressed;
                _input.OnDodgePressed -= HandleDodgePressed;
            }
        }

        private void Start()
        {
            if (cameraTransform == null && UnityEngine.Camera.main != null)
            {
                cameraTransform = UnityEngine.Camera.main.transform;
            }

            _facingYaw = transform.eulerAngles.y;
            _ignoreInputUntil = Time.time + 0.20f;
            _ragdoll.SetDesiredFacingYaw(_facingYaw);
        }

        private void HandleJumpPressed()
        {
            if (Time.time < _ignoreInputUntil) return;
            _lastJumpPressedTime = Time.time;
        }

        private void HandleDodgePressed()
        {
            if (Time.time < _ignoreInputUntil) return;
            if (_ragdoll == null || _ragdoll.Stats == null || _ragdoll.HipsRb == null) return;
            if (_ragdoll.CurrentState != RagdollState.Active) return;
            if (IsDodging || Time.time < _nextDodgeAllowedTime) return;
            if (_combat != null && _combat.IsAttacking) return;

            PlushStatsSO stats = _ragdoll.Stats;
            Vector3 moveDir = GetCameraRelativeMoveDirection(_input.MoveInput);
            _dodgeDirection = moveDir.sqrMagnitude > 0.01f ? moveDir : _ragdoll.ForwardDirection;

            _facingYaw = Mathf.Atan2(_dodgeDirection.x, _dodgeDirection.z) * Mathf.Rad2Deg;
            _ragdoll.SetDesiredFacingYaw(_facingYaw);

            _dodgeEndTime = Time.time + stats.dodgeDuration;
            _nextDodgeAllowedTime = Time.time + stats.dodgeCooldown;
            _suspendStandingUntil = Mathf.Max(_suspendStandingUntil, _dodgeEndTime);

            Vector3 launchVel = _dodgeDirection * stats.dodgeImpulse + Vector3.up * stats.dodgeUpwardHop;
            _ragdoll.AddVelocityChangeToAllBones(launchVel, clearNegativeVerticalVelocity: true);
            AudioManager.Instance?.PlayRoll(_ragdoll.HipsRb.position);

            // Forward somersault spin axis = Cross(Up, Forward) = Character Right
            Vector3 spinAxis = Vector3.Cross(Vector3.up, _dodgeDirection).normalized;
            _ragdoll.HipsRb.AddTorque(spinAxis * stats.dodgeSpinTorque, ForceMode.VelocityChange);
            if (_ragdoll.TryGetBone(BodyPartType.Chest, out RagdollBone chest) && chest.Rb != null)
            {
                chest.Rb.AddTorque(spinAxis * (stats.dodgeSpinTorque * 0.7f), ForceMode.VelocityChange);
            }
        }

        private void FixedUpdate()
        {
            if (_ragdoll == null || _ragdoll.Stats == null || _ragdoll.HipsRb == null) return;

            CheckGround();

            // Landing thump SFX when touching down after genuine airtime
            if (IsGrounded)
            {
                if (!_wasGrounded && _airborneTime > 0.18f)
                {
                    AudioManager.Instance?.PlayLand(_ragdoll.HipsRb.position);
                }
                _airborneTime = 0f;
            }
            else
            {
                _airborneTime += Time.fixedDeltaTime;
            }
            _wasGrounded = IsGrounded;

            bool canAct = _ragdoll.CurrentState == RagdollState.Active;
            bool dodging = IsDodging;
            bool combatSuspendsHeadAssist = _combat != null && _combat.SuspendsHeadAssist;

            if (_ragdoll.IsSpawnSettling)
            {
                return;
            }

            _ragdoll.SetStandingSuspended(Time.time < _suspendStandingUntil || dodging);
            _ragdoll.SetHeadAssistSuspended(dodging || combatSuspendsHeadAssist);
            _ragdoll.SetTemporaryUprightScale(dodging ? 0.08f : 1f);

            _ragdoll.ApplyStandingForce(IsGrounded, GroundDistance);
            _ragdoll.ApplyUprightAssist();

            if (!canAct || Time.time < _ignoreInputUntil) return;

            if (dodging)
            {
                ApplyDodgeCurlPose();
                return;
            }

            Vector3 moveDir = GetCameraRelativeMoveDirection(_input.MoveInput);
            float moveMagnitude = Mathf.Clamp01(_input.MoveInput.magnitude);

            ApplyHorizontalMovement(moveDir, moveMagnitude);
            TryExecuteJump();
            UpdateFacing(moveDir, moveMagnitude);
            UpdateProceduralGait(moveMagnitude);
        }

        private void CheckGround()
        {
            PlushStatsSO stats = _ragdoll.Stats;
            Vector3 origin = _ragdoll.HipsRb.position + Vector3.up * 0.05f;
            float maxDist = stats.groundCheckDistance + 0.05f;

            int hitCount = Physics.SphereCastNonAlloc(
                origin,
                stats.groundCheckRadius,
                Vector3.down,
                _groundHits,
                maxDist,
                groundLayers,
                QueryTriggerInteraction.Ignore);

            bool foundGround = false;
            float closestDist = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _groundHits[i];
                if (hit.collider == null || _ragdoll.ContainsOwnCollider(hit.collider)) continue;

                float distFromHips = Mathf.Max(0f, (hit.distance - 0.05f) + stats.groundCheckRadius * 0.5f);
                if (distFromHips < closestDist)
                {
                    closestDist = distFromHips;
                    foundGround = true;
                }
            }

            IsGrounded = foundGround;
            GroundDistance = foundGround ? closestDist : stats.targetHipHeight;

            if (IsGrounded)
            {
                _lastGroundedTime = Time.time;
            }
        }

        private Vector3 GetCameraRelativeMoveDirection(Vector2 rawInput)
        {
            if (rawInput.sqrMagnitude < 0.001f) return Vector3.zero;

            Vector3 camForward = Vector3.forward;
            Vector3 camRight = Vector3.right;

            if (cameraTransform != null)
            {
                camForward = cameraTransform.forward;
                camForward.y = 0f;
                if (camForward.sqrMagnitude > 1e-4f) camForward.Normalize();
                else camForward = Vector3.forward;

                camRight = cameraTransform.right;
                camRight.y = 0f;
                if (camRight.sqrMagnitude > 1e-4f) camRight.Normalize();
                else camRight = Vector3.right;
            }

            Vector3 dir = camForward * rawInput.y + camRight * rawInput.x;
            return dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.zero;
        }

        private void ApplyHorizontalMovement(Vector3 moveDir, float moveMagnitude)
        {
            PlushStatsSO stats = _ragdoll.Stats;
            Rigidbody rb = _ragdoll.HipsRb;

            float baseTopSpeed = _input.IsSprinting ? stats.runSpeed : stats.walkSpeed;
            float carryMult = _grab != null ? _grab.CarryMoveSpeedMultiplier : 1f;
            if (_playerGrab != null && _playerGrab.IsHoldingObject)
            {
                carryMult = Mathf.Min(carryMult, _playerGrab.CarryMoveSpeedMultiplier);
            }
            float topSpeed = baseTopSpeed * carryMult * Mathf.Clamp(ExternalSpeedMultiplier, 0.25f, 2.0f);
            Vector3 targetHorizontalVel = moveDir * (topSpeed * moveMagnitude);

#if UNITY_6000_0_OR_NEWER
            Vector3 currentVel = rb.linearVelocity;
#else
            Vector3 currentVel = rb.velocity;
#endif
            Vector3 currentHorizontalVel = new Vector3(currentVel.x, 0f, currentVel.z);

            float accel = stats.groundAcceleration * (IsGrounded ? 1f : stats.airControlMultiplier);
            Vector3 velError = targetHorizontalVel - currentHorizontalVel;
            Vector3 desiredForce = Vector3.ClampMagnitude(velError * accel, accel * topSpeed);

            rb.AddForce(desiredForce, ForceMode.Acceleration);
        }

        private void TryExecuteJump()
        {
            PlushStatsSO stats = _ragdoll.Stats;
            bool bufferedJump = (Time.time - _lastJumpPressedTime) <= stats.jumpBufferTime;
            bool withinCoyote = (Time.time - _lastGroundedTime) <= stats.coyoteTime;

            if (!bufferedJump || !withinCoyote) return;

            _lastJumpPressedTime = -10f;
            _lastGroundedTime = -10f;
            _suspendStandingUntil = Time.time + stats.jumpSuspendStandingTime;

            _ragdoll.AddVelocityChangeToAllBones(Vector3.up * stats.jumpImpulse, clearNegativeVerticalVelocity: true);
            AudioManager.Instance?.PlayJump(_ragdoll.HipsRb.position);
        }

        private void UpdateFacing(Vector3 moveDir, float moveMagnitude)
        {
            if (moveMagnitude > 0.05f && moveDir.sqrMagnitude > 0.001f)
            {
                float targetYaw = Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg;
                _facingYaw = Mathf.MoveTowardsAngle(_facingYaw, targetYaw, _ragdoll.Stats.turnSpeed * 60f * Time.fixedDeltaTime);
            }

            _ragdoll.SetDesiredFacingYaw(_facingYaw);
        }

        private void ApplyDodgeCurlPose()
        {
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Spine, Quaternion.Euler(26f, 0f, 0f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.Euler(28f, 0f, 0f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Neck, Quaternion.Euler(28f, 0f, 0f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.Head, Quaternion.Euler(32f, 0f, 0f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmL, Quaternion.Euler(-45f, 0f, 55f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperArmR, Quaternion.Euler(-45f, 0f, -55f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmL, Quaternion.Euler(-40f, 0f, 0f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerArmR, Quaternion.Euler(-40f, 0f, 0f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperLegL, Quaternion.Euler(-65f, 0f, 0f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.UpperLegR, Quaternion.Euler(-65f, 0f, 0f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerLegL, Quaternion.Euler(75f, 0f, 0f));
            _ragdoll.SetBoneTargetCharacterSpace(BodyPartType.LowerLegR, Quaternion.Euler(75f, 0f, 0f));
        }

        private void SetPoseIfNotControlled(BodyPartType part, Quaternion charSpaceDelta)
        {
            if (_combat != null && _combat.IsPartControlled(part)) return;
            if (_grab != null && _grab.IsPartControlled(part)) return;
            if (_playerGrab != null && _playerGrab.IsPartControlled(part)) return;
            _ragdoll.SetBoneTargetCharacterSpace(part, charSpaceDelta);
        }

        private void UpdateProceduralGait(float moveMagnitude)
        {
            PlushStatsSO stats = _ragdoll.Stats;
            float speedFactor = _input.IsSprinting ? 1.35f : 1f;

            if (moveMagnitude > 0.05f && IsGrounded)
            {
                _gaitPhase += Time.fixedDeltaTime * stats.strideFrequency * speedFactor * Mathf.PI * 2f;

                if (moveMagnitude > 0.16f && Time.time >= _nextFootstepTime)
                {
                    float stepInterval = _input.IsSprinting ? 0.25f : 0.37f;
                    _nextFootstepTime = Time.time + stepInterval;
                    AudioManager.Instance?.PlayFootstep(_ragdoll.HipsRb.position, _input.IsSprinting);
                }
            }
            else
            {
                _gaitPhase = Mathf.Lerp(_gaitPhase, Mathf.Round(_gaitPhase / Mathf.PI) * Mathf.PI, Time.fixedDeltaTime * 8f);
            }

            float swing = Mathf.Sin(_gaitPhase) * moveMagnitude;
            float stepLiftL = Mathf.Max(0f, Mathf.Sin(_gaitPhase)) * moveMagnitude;
            float stepLiftR = Mathf.Max(0f, -Mathf.Sin(_gaitPhase)) * moveMagnitude;

            // Drop arms from T-pose down toward plush sides (+Z drops Left arm, -Z drops Right arm)
            float armDrop = stats.idleArmDropAngle;
            float armSwing = swing * stats.armSwingAngle;

            SetPoseIfNotControlled(BodyPartType.UpperArmL, Quaternion.Euler(armSwing, 0f, armDrop));
            SetPoseIfNotControlled(BodyPartType.UpperArmR, Quaternion.Euler(-armSwing, 0f, -armDrop));
            SetPoseIfNotControlled(BodyPartType.LowerArmL, Quaternion.Euler(-12f - Mathf.Max(0f, -armSwing * 0.35f), 0f, 12f));
            SetPoseIfNotControlled(BodyPartType.LowerArmR, Quaternion.Euler(-12f - Mathf.Max(0f, armSwing * 0.35f), 0f, -12f));

            // Alternating legs (-X swings leg forward, +X bends knee backward)
            float legSwing = swing * stats.legSwingAngle;
            SetPoseIfNotControlled(BodyPartType.UpperLegL, Quaternion.Euler(-legSwing, 0f, 0f));
            SetPoseIfNotControlled(BodyPartType.UpperLegR, Quaternion.Euler(legSwing, 0f, 0f));
            SetPoseIfNotControlled(BodyPartType.LowerLegL, Quaternion.Euler(stepLiftL * 42f, 0f, 0f));
            SetPoseIfNotControlled(BodyPartType.LowerLegR, Quaternion.Euler(stepLiftR * 42f, 0f, 0f));

            // Subtle plush waddle and upright torso counter-balance
            float waddle = Mathf.Cos(_gaitPhase) * stats.waddleRollAngle * moveMagnitude;
            float leanForward = moveMagnitude * (_input.IsSprinting ? 8f : 4f);
            SetPoseIfNotControlled(BodyPartType.Spine, Quaternion.Euler(leanForward * 0.5f, 0f, waddle * 0.5f));
            SetPoseIfNotControlled(BodyPartType.Chest, Quaternion.Euler(leanForward * 0.5f, 0f, waddle * 0.5f));
            SetPoseIfNotControlled(BodyPartType.Neck, Quaternion.Euler(-leanForward * 0.4f, 0f, 0f));
            SetPoseIfNotControlled(BodyPartType.Head, Quaternion.Euler(-leanForward * 0.4f, 0f, -waddle * 0.4f));
        }
    }
}
