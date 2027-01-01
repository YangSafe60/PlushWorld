using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using PlushWorld.Audio;
using PlushWorld.Camera;
using PlushWorld.Combat;
using PlushWorld.Input;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;

namespace PlushWorld.Vehicles
{
    /// <summary>
    /// Handles proximity detection, world-space prompt UI, smooth Active Ragdoll mounting,
    /// handlebar-tracking arm/leg posing, camera handover, and safe dismounting for Plush_MiniBike
    /// WITHOUT modifying any character prefab or on-foot physics.
    /// </summary>
    [RequireComponent(typeof(MiniBikeController))]
    public class BikeRiderHandler : MonoBehaviour
    {
        [Header("Bike Anchors (Auto-Resolved)")]
        [SerializeField] private Transform anchorSeat;
        [SerializeField] private Transform anchorHandL;
        [SerializeField] private Transform anchorHandR;
        [SerializeField] private Transform anchorFootL;
        [SerializeField] private Transform anchorFootR;
        [SerializeField] private GameObject promptRoot;
        [SerializeField] private TMP_Text promptLabel;

        [Header("Interaction")]
        [SerializeField, Min(0.8f)] private float interactRadius = 2.1f;
        [SerializeField, Min(0.1f)] private float mountToggleCooldown = 0.28f;
        [SerializeField, Min(0.05f)] private float collisionRestoreDelay = 0.30f;

        [Header("Seated Active Ragdoll Tuning")]
        [SerializeField] private Vector3 seatHipsOffset = new Vector3(0f, 0.04f, 0.04f);
        [SerializeField, Min(100f)] private float seatJointSpring = 5400f;
        [SerializeField, Min(10f)] private float seatJointDamper = 320f;
        [SerializeField, Min(0f)] private float pawGripSpring = 64f;
        [SerializeField, Min(0f)] private float pawGripDamper = 7.5f;
        [SerializeField, Min(0f)] private float pawMaxForce = 40f;

        [Header("Camera Follow While Riding")]
        [SerializeField] private float rideCameraExtraDistance = 1.45f;
        [SerializeField] private float rideCameraHeightOffset = 1.15f;

        [Header("Dismount Safety")]
        [SerializeField, Min(0.5f)] private float dismountSideOffset = 1.15f;
        [SerializeField] private float dismountOutwardSpeed = 2.0f;
        [SerializeField] private float dismountUpwardSpeed = 1.7f;

        private MiniBikeController _bike;
        private readonly HashSet<ActiveRagdollController> _nearbyCandidates = new HashSet<ActiveRagdollController>();
        private readonly List<(Collider riderCol, Collider bikeCol)> _ignoredPairs = new List<(Collider, Collider)>();

        private ActiveRagdollController _rider;
        private PlushLocomotion _riderLocomotion;
        private PlayerGrabController _riderPlayerGrab;
        private GrabSystem _riderGrabSystem;
        private CombatSystem _riderCombat;
        private PlushInputHandler _riderInput;
        private ThirdPersonPlushCamera _riderCamera;

        private bool _prevLocomotionEnabled;
        private bool _prevPlayerGrabEnabled;
        private bool _prevGrabSystemEnabled;
        private bool _prevCombatEnabled;

        private ConfigurableJoint _seatJoint;
        private Transform _riderLeftHandTip;
        private Transform _riderRightHandTip;
        private Vector3 _riderLeftArmRestDir = Vector3.left;
        private Vector3 _riderRightArmRestDir = Vector3.right;
        private float _nextToggleAllowedTime = -10f;
        private bool _allowDismount = true;
        private bool _hidePromptInRaceMode;

        public bool IsMounted => _rider != null;
        public ActiveRagdollController CurrentRider => _rider;
        public bool AllowDismount
        {
            get => _allowDismount;
            set => _allowDismount = value;
        }

        public void SetRaceMode(bool raceMode)
        {
            _allowDismount = !raceMode;
            _hidePromptInRaceMode = raceMode;
            if (raceMode)
            {
                SetPromptVisible(false, null);
            }
        }

        /// <summary>
        /// Re-seats the mounted Active Ragdoll cleanly onto Anchor_Seat after a checkpoint respawn.
        /// </summary>
        public void SnapMountedRiderToSeat()
        {
            if (_rider == null || _rider.HipsRb == null) return;
            if (_seatJoint != null)
            {
                Destroy(_seatJoint);
                _seatJoint = null;
            }

            Vector3 seatPos = GetSeatTargetWorldPos();
            Quaternion bikeYawRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Vector3 rootSpawnPos = seatPos - Vector3.up * 0.21f;
            _rider.ResetPoseToSpawn(rootSpawnPos, bikeYawRot);
            _rider.SetStandingSuspended(true);
            _rider.SetHeadAssistSuspended(false);
            _rider.SetTemporaryUprightScale(0.75f);
            _rider.SetDesiredFacingYaw(transform.eulerAngles.y);

            CreateSeatJoint();
            DriveSeatedRiderPose();
        }

        private void Awake()
        {
            _bike = GetComponent<MiniBikeController>();
            AutoResolveAnchors();
            SetPromptVisible(false, null);
            if (_bike != null)
            {
                _bike.OnMiniTurboReleased += HandleMiniTurboReleased;
            }
        }

        private void OnDestroy()
        {
            if (_bike != null)
            {
                _bike.OnMiniTurboReleased -= HandleMiniTurboReleased;
            }
        }

        private void HandleMiniTurboReleased(int tier)
        {
            if (_rider != null && _rider.TryGetComponent(out PhonePlayerInputProvider phone))
            {
                phone.SendVibrate(tier >= 3 ? 75 : (tier == 2 ? 55 : 35));
            }
            if (_riderCamera != null)
            {
                float shakeAmp = tier >= 3 ? 0.11f : (tier == 2 ? 0.08f : 0.05f);
                _riderCamera.AddShake(shakeAmp, 0.22f);
                _riderCamera.SetDynamicBoostFov(true);
            }
        }

        public void AutoResolveAnchors()
        {
            if (anchorSeat == null) anchorSeat = FindDescendant(transform, "Anchor_Seat");
            if (anchorHandL == null) anchorHandL = FindDescendant(transform, "Anchor_Hand_L");
            if (anchorHandR == null) anchorHandR = FindDescendant(transform, "Anchor_Hand_R");
            if (anchorFootL == null) anchorFootL = FindDescendant(transform, "Anchor_Foot_L");
            if (anchorFootR == null) anchorFootR = FindDescendant(transform, "Anchor_Foot_R");

            // Ensure L/R anchors match Unity local -X (Left) / +X (Right) so arms never cross after FBX import
            if (anchorHandL != null && anchorHandR != null &&
                transform.InverseTransformPoint(anchorHandL.position).x > transform.InverseTransformPoint(anchorHandR.position).x)
            {
                (anchorHandL, anchorHandR) = (anchorHandR, anchorHandL);
            }
            if (anchorFootL != null && anchorFootR != null &&
                transform.InverseTransformPoint(anchorFootL.position).x > transform.InverseTransformPoint(anchorFootR.position).x)
            {
                (anchorFootL, anchorFootR) = (anchorFootR, anchorFootL);
            }

            if (promptRoot == null)
            {
                Transform p = FindDescendant(transform, "BikePrompt_WorldCanvas");
                if (p != null) promptRoot = p.gameObject;
            }
            if (promptLabel == null && promptRoot != null)
            {
                promptLabel = promptRoot.GetComponentInChildren<TMP_Text>(true);
            }
        }

        public void AssignPromptUi(GameObject root, TMP_Text label)
        {
            promptRoot = root;
            promptLabel = label;
            SetPromptVisible(false, null);
        }

        public bool ContainsRiderCollider(Collider col)
        {
            return _rider != null && _rider.ContainsOwnCollider(col);
        }

        private void OnDisable()
        {
            if (IsMounted)
            {
                Dismount();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null || other.isTrigger) return;
            ActiveRagdollController ragdoll = other.GetComponentInParent<ActiveRagdollController>();
            if (ragdoll != null)
            {
                _nearbyCandidates.Add(ragdoll);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other == null || other.isTrigger) return;
            ActiveRagdollController ragdoll = other.GetComponentInParent<ActiveRagdollController>();
            if (ragdoll != null && ragdoll != _rider)
            {
                // Verify player hips really left the interaction sphere (limbs exit frequently)
                if (ragdoll.HipsRb == null ||
                    Vector3.Distance(ragdoll.HipsRb.position, transform.position) > interactRadius + 0.35f)
                {
                    _nearbyCandidates.Remove(ragdoll);
                }
            }
        }

        private void Update()
        {
            UpdateBillboardPrompt();

            if (IsMounted)
            {
                if (_rider == null || !_rider.gameObject.activeInHierarchy)
                {
                    ForceCleanupMountedState();
                    return;
                }

                HandleDrivingInput();
                return;
            }

            // Check if any nearby Phone Controller guest pressed INTERAGIR
            if (Time.time >= _nextToggleAllowedTime)
            {
                foreach (ActiveRagdollController cand in _nearbyCandidates)
                {
                    if (cand != null && cand.TryGetComponent(out PhonePlayerInputProvider phone) && phone.ConsumeInteractPressed())
                    {
                        Mount(cand);
                        return;
                    }
                }
            }

            ActiveRagdollController localCandidate = FindNearestLocalCandidate();
            bool canMount = localCandidate != null && !PlushInputHandler.BlockMouseGameplayInput;
            SetPromptVisible(false, null);

            if (canMount && Time.time >= _nextToggleAllowedTime && IsInteractPressedThisFrame())
            {
                Mount(localCandidate);
            }
        }

        private void FixedUpdate()
        {
            if (!IsMounted) return;
            if (_rider == null || _rider.HipsRb == null)
            {
                ForceCleanupMountedState();
                return;
            }

            // On non-server Clients, NetworkRagdollSync streams the server-simulated rider Hips;
            // keep the visual bike cleanly anchored underneath the synced rider without local physics fighting.
            if (!IsServerAuthoritativeSimulation())
            {
                if (_bike != null && _bike.Rb != null && !_bike.Rb.isKinematic)
                {
                    _bike.Rb.isKinematic = true;
                }

                Vector3 seatLocal = anchorSeat != null
                    ? transform.InverseTransformPoint(anchorSeat.position) + seatHipsOffset
                    : new Vector3(0f, 0.58f, 0f) + seatHipsOffset;
                Vector3 fwd = _rider.HipsRb.transform.forward;
                fwd.y = 0f;
                Quaternion targetRot = fwd.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(fwd.normalized, Vector3.up)
                    : transform.rotation;
                Vector3 targetPos = _rider.HipsRb.position - (targetRot * seatLocal);
                transform.position = Vector3.Lerp(transform.position, targetPos, Mathf.Clamp01(Time.fixedDeltaTime * 24f));
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(Time.fixedDeltaTime * 18f));
                return;
            }

            // Safety recovery if seat joint ever broke unexpectedly
            if (_seatJoint == null)
            {
                CreateSeatJoint();
            }
            else if (_bike != null && Mathf.Abs(_bike.CurrentWheelieAngle) > 0.05f)
            {
                // Keep seat joint anchor synced smoothly with Anchor_Seat as Bike_VisualModel tilts into a wheelie!
                _seatJoint.anchor = transform.InverseTransformPoint(GetSeatTargetWorldPos());
            }

            // Keep rider oriented with the bike & actively holding handlebars + feet on pegs
            _rider.SetDesiredFacingYaw(transform.eulerAngles.y);
            _rider.ApplyUprightAssist();
            DriveSeatedRiderPose();
        }

        private bool IsServerAuthoritativeSimulation()
        {
            return NetworkManager.Singleton == null ||
                   !NetworkManager.Singleton.IsListening ||
                   NetworkManager.Singleton.IsServer;
        }

        private bool IsRiderLocalOwner()
        {
            if (_rider == null) return false;
            if (_rider.GetComponent<PhonePlayerInputProvider>() != null) return false;
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening) return true;
            NetworkObject netObj = _rider.GetComponent<NetworkObject>();
            return netObj == null || netObj.IsOwner;
        }

        private void HandleDrivingInput()
        {
            bool isLocalOwner = IsRiderLocalOwner();
            bool isServerAuth = IsServerAuthoritativeSimulation();

            // Keep screen completely clean — no floating key-hint bar above the bike while riding
            SetPromptVisible(false, null);

            if (isLocalOwner && _allowDismount && Time.time >= _nextToggleAllowedTime && IsDismountPressedThisFrame())
            {
                Dismount();
                return;
            }

            if (isLocalOwner && _riderCamera != null)
            {
                _riderCamera.SetDynamicBoostFov(_bike.IsBoosting);
            }

            if (!isServerAuth)
            {
                // Client sends WASD + Shift via NetworkPlushPlayer RPC; Server simulates the bike.
                _bike.SetDriveInput(0f, 0f, false);
                return;
            }

            if (_bike.ControlsLocked)
            {
                _bike.SetDriveInput(0f, 0f, false);
                return;
            }

            // Phone Controller guest driving input (direct from PhonePlayerInputProvider)
            if (_rider != null && _rider.TryGetComponent(out PhonePlayerInputProvider phoneDriver))
            {
                if (_allowDismount && Time.time >= _nextToggleAllowedTime && phoneDriver.ConsumeInteractPressed())
                {
                    Dismount();
                    return;
                }
                if (phoneDriver.ConsumeRespawnPressed() && PlushWorld.Racing.RaceManager.Instance != null)
                {
                    PlushWorld.Racing.RaceManager.Instance.RespawnRacerAtLastCheckpoint(_bike);
                }
                if (_bike.ControlsLocked)
                {
                    _bike.SetDriveInput(0f, 0f, false);
                    return;
                }
                _bike.SetDriveInput(phoneDriver.VehicleThrottle, phoneDriver.VehicleSteer, phoneDriver.VehicleDriftHeld);
                return;
            }

            // Server simulating a remote Client's bike using their networked PlushInputHandler state
            if (!isLocalOwner)
            {
                float remoteThrottle = _riderInput != null ? Mathf.Clamp(_riderInput.MoveInput.y, -1f, 1f) : 0f;
                float remoteSteer = _riderInput != null ? Mathf.Clamp(_riderInput.MoveInput.x, -1f, 1f) : 0f;
                bool remoteDrift = _riderInput != null && _riderInput.IsSprinting;
                _bike.SetDriveInput(remoteThrottle, remoteSteer, remoteDrift);
                return;
            }

            float throttle = 0f;
            float steer = 0f;
            bool driftHeld = false;

            InputRebindManager rebindMgr = InputRebindManager.Instance;
            if (rebindMgr != null && !rebindMgr.IsRebinding)
            {
                float accel = rebindMgr.VehicleAccelerate != null ? rebindMgr.VehicleAccelerate.ReadValue<float>() : 0f;
                float brake = rebindMgr.VehicleBrakeReverse != null ? rebindMgr.VehicleBrakeReverse.ReadValue<float>() : 0f;
                throttle = Mathf.Clamp(accel - brake, -1f, 1f);
                steer = rebindMgr.VehicleSteer != null ? Mathf.Clamp(rebindMgr.VehicleSteer.ReadValue<float>(), -1f, 1f) : 0f;
                driftHeld = rebindMgr.VehicleDrift != null && rebindMgr.VehicleDrift.IsPressed();
            }
            else
            {
                if (Keyboard.current != null)
                {
                    if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) throttle += 1f;
                    if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) throttle -= 1f;
                    if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) steer += 1f;
                    if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) steer -= 1f;
                    if (Keyboard.current.leftShiftKey.isPressed ||
                        Keyboard.current.rightShiftKey.isPressed ||
                        Keyboard.current.spaceKey.isPressed)
                    {
                        driftHeld = true;
                    }
                }

                if (Gamepad.current != null)
                {
                    Vector2 stick = Gamepad.current.leftStick.ReadValue();
                    float rt = Gamepad.current.rightTrigger.ReadValue();
                    float lt = Gamepad.current.leftTrigger.ReadValue();
                    if (Mathf.Abs(rt - lt) > 0.08f) throttle = Mathf.Clamp(rt - lt, -1f, 1f);
                    else if (Mathf.Abs(stick.y) > 0.12f) throttle = stick.y;

                    if (Mathf.Abs(stick.x) > 0.12f) steer = stick.x;
                    if (Gamepad.current.rightShoulder.isPressed ||
                        Gamepad.current.leftShoulder.isPressed ||
                        Gamepad.current.buttonWest.isPressed)
                    {
                        driftHeld = true;
                    }
                }
            }

            _bike.SetDriveInput(throttle, steer, driftHeld);
        }

        public bool Mount(ActiveRagdollController targetRider)
        {
            if (targetRider == null || targetRider.HipsRb == null || IsMounted) return false;
            if (targetRider.CurrentState == RagdollState.KnockedOut) return false;

            _rider = targetRider;
            _riderLocomotion = _rider.GetComponent<PlushLocomotion>();
            _riderPlayerGrab = _rider.GetComponent<PlayerGrabController>();
            _riderGrabSystem = _rider.GetComponent<GrabSystem>();
            _riderCombat = _rider.GetComponent<CombatSystem>();
            _riderInput = _rider.GetComponent<PlushInputHandler>();

            // 1. Cleanly release any held objects / active combat before disabling on-foot scripts
            if (_riderPlayerGrab != null && _riderPlayerGrab.IsHoldingObject)
            {
                _riderPlayerGrab.ReleaseObject(applyThrow: false);
            }
            if (_riderGrabSystem != null) _riderGrabSystem.ForceRelease();
            if (_riderCombat != null) _riderCombat.ForceCancelAttack();

            _prevLocomotionEnabled = _riderLocomotion != null && _riderLocomotion.enabled;
            _prevPlayerGrabEnabled = _riderPlayerGrab != null && _riderPlayerGrab.enabled;
            _prevGrabSystemEnabled = _riderGrabSystem != null && _riderGrabSystem.enabled;
            _prevCombatEnabled = _riderCombat != null && _riderCombat.enabled;

            if (_riderLocomotion != null) _riderLocomotion.enabled = false;
            if (_riderPlayerGrab != null) _riderPlayerGrab.enabled = false;
            if (_riderGrabSystem != null) _riderGrabSystem.enabled = false;
            if (_riderCombat != null) _riderCombat.enabled = false;

            // 2. Ignore collisions between all rider colliders and all solid bike colliders (zero physics explosions!)
            SetRiderBikeCollisionIgnored(_rider, ignore: true);

            // 3. Cache rider rig hand tips & Character-Space rest arm directions
            CacheRiderRigData(_rider);

            // 4. Teleport rider cleanly onto Anchor_Seat & attach joint (Server/Solo physics) OR proxy on Client
            if (IsServerAuthoritativeSimulation())
            {
                Vector3 seatPos = GetSeatTargetWorldPos();
                Quaternion bikeYawRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                Vector3 rootSpawnPos = seatPos - Vector3.up * 0.21f; // Rest Hips sits at +0.21m above character root
                _rider.ResetPoseToSpawn(rootSpawnPos, bikeYawRot);
                _rider.SetStandingSuspended(true);
                _rider.SetHeadAssistSuspended(false);
                _rider.SetTemporaryUprightScale(0.75f);
                _rider.SetDesiredFacingYaw(transform.eulerAngles.y);

                // Match initial bone velocities to current bike velocity
#if UNITY_6000_0_OR_NEWER
                Vector3 bikeVel = _bike.Rb.linearVelocity;
#else
                Vector3 bikeVel = _bike.Rb.velocity;
#endif
                foreach (Rigidbody rb in _rider.GetAllRigidbodies())
                {
                    if (rb == null || rb.isKinematic) continue;
#if UNITY_6000_0_OR_NEWER
                    rb.linearVelocity = bikeVel;
#else
                    rb.velocity = bikeVel;
#endif
                    rb.angularVelocity = Vector3.zero;
                }

                // 5. Connect rider Hips to bike Rigidbody via soft, solid ConfigurableJoint at Anchor_Seat
                CreateSeatJoint();
                DriveSeatedRiderPose();
            }
            else if (_bike != null && _bike.Rb != null)
            {
                _bike.Rb.isKinematic = true;
            }

            // 6. Transfer camera smoothly to follow the bike ONLY for the local player's rider
            if (IsRiderLocalOwner())
            {
                _riderCamera = ResolveLocalCamera();
                if (_riderCamera != null)
                {
                    _riderCamera.SetVehicleTarget(transform, rideCameraExtraDistance, rideCameraHeightOffset);
                }

                // Auto-save chosen race vehicle whenever the local player mounts a vehicle in the Lobby
                if (_bike != null && OnlineSessionController.IsInLobbyScene)
                {
                    int chosenVehicle = (int)_bike.Kind;
                    OnlineSessionController.SaveVehicleIndex(chosenVehicle);
                    if (_rider.TryGetComponent(out NetworkPlushPlayer netPlayer) &&
                        NetworkManager.Singleton != null &&
                        NetworkManager.Singleton.IsListening &&
                        netPlayer.IsSpawned)
                    {
                        netPlayer.SetVehicleIndexRpc(chosenVehicle);
                    }
                }
            }

            _bike.SetDriverState(true);
            _nextToggleAllowedTime = Time.time + mountToggleCooldown;
            if (_rider != null && _rider.TryGetComponent(out PhonePlayerInputProvider phoneMounted))
            {
                phoneMounted.SetControlMode("vehicle");
            }
            if (_rider != null && _rider.TryGetComponent(out PlushWorld.UI.PlayerNametag riderTag))
            {
                riderTag.SetVehicleOverride(transform);
            }
            if (!_hidePromptInRaceMode)
            {
                AudioManager.Instance?.PlayBikeMount(transform.position);
            }
            return true;
        }

        public void Dismount()
        {
            if (!IsMounted) return;

            ActiveRagdollController departingRider = _rider;
            if (departingRider != null && departingRider.TryGetComponent(out PhonePlayerInputProvider phoneDismount))
            {
                phoneDismount.SetControlMode("foot");
            }
            if (departingRider != null && departingRider.TryGetComponent(out PlushWorld.UI.PlayerNametag dismountTag))
            {
                dismountTag.SetVehicleOverride(null);
            }
            List<(Collider, Collider)> ignoredSnapshot = new List<(Collider, Collider)>(_ignoredPairs);
            _ignoredPairs.Clear();

            if (_seatJoint != null)
            {
                Destroy(_seatJoint);
                _seatJoint = null;
            }

            _bike.SetDriverState(false);
            if (_bike.Rb != null && _bike.Rb.isKinematic)
            {
                _bike.Rb.isKinematic = false;
            }
            if (!_hidePromptInRaceMode)
            {
                AudioManager.Instance?.PlayBikeMount(transform.position);
            }

            if (_riderCamera != null)
            {
                _riderCamera.SetDynamicBoostFov(false);
                _riderCamera.ClearVehicleTarget();
                _riderCamera = null;
            }

            if (departingRider != null)
            {
                Vector3 dismountDir;
                Vector3 safePos = FindSafeDismountPosition(out dismountDir);
                float facingYaw = transform.eulerAngles.y;
                Quaternion uprightRot = Quaternion.Euler(0f, facingYaw, 0f);

                departingRider.ResetPoseToSpawn(safePos, uprightRot);
                departingRider.SetStandingSuspended(false);
                departingRider.SetHeadAssistSuspended(false);
                departingRider.SetTemporaryUprightScale(1f);

                // Small cheerful hop outward so the plushie lands cleanly on its feet beside the bike
                Vector3 hopVel = dismountDir * dismountOutwardSpeed + Vector3.up * dismountUpwardSpeed;
                departingRider.LaunchWithVelocity(hopVel);

                if (_riderLocomotion != null)
                {
                    _riderLocomotion.enabled = _prevLocomotionEnabled;
                    _riderLocomotion.ResetLocomotionState(facingYaw);
                }
                if (_riderPlayerGrab != null) _riderPlayerGrab.enabled = _prevPlayerGrabEnabled;
                if (_riderGrabSystem != null) _riderGrabSystem.enabled = _prevGrabSystemEnabled;
                if (_riderCombat != null) _riderCombat.enabled = _prevCombatEnabled;
            }

            // Re-enable bike<->player collisions cleanly after 0.30s once clear of the bike
            if (ignoredSnapshot.Count > 0)
            {
                if (isActiveAndEnabled)
                {
                    StartCoroutine(RestoreCollisionsDelayed(ignoredSnapshot, collisionRestoreDelay));
                }
                else
                {
                    RestoreCollisionsImmediate(ignoredSnapshot);
                }
            }

            _rider = null;
            _riderLocomotion = null;
            _riderPlayerGrab = null;
            _riderGrabSystem = null;
            _riderCombat = null;
            _riderInput = null;
            _riderLeftHandTip = null;
            _riderRightHandTip = null;
            _nextToggleAllowedTime = Time.time + mountToggleCooldown;
            SetPromptVisible(false, null);
        }

        private void ForceCleanupMountedState()
        {
            if (_seatJoint != null)
            {
                Destroy(_seatJoint);
                _seatJoint = null;
            }
            if (_riderCamera != null)
            {
                _riderCamera.SetDynamicBoostFov(false);
                _riderCamera.ClearVehicleTarget();
                _riderCamera = null;
            }
            RestoreCollisionsImmediate(_ignoredPairs);
            _ignoredPairs.Clear();
            _bike.SetDriverState(false);
            if (_bike.Rb != null && _bike.Rb.isKinematic)
            {
                _bike.Rb.isKinematic = false;
            }
            if (!_hidePromptInRaceMode)
            {
                AudioManager.Instance?.PlayBikeMount(transform.position);
            }
            _rider = null;
            SetPromptVisible(false, null);
        }

        private void CreateSeatJoint()
        {
            if (_rider == null || _rider.HipsRb == null || _bike == null || _bike.Rb == null) return;
            if (_seatJoint != null) Destroy(_seatJoint);

            Vector3 seatWorld = GetSeatTargetWorldPos();

            ConfigurableJoint joint = _bike.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = _rider.HipsRb;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = transform.InverseTransformPoint(seatWorld);
            joint.connectedAnchor = Vector3.zero;

            joint.xMotion = ConfigurableJointMotion.Limited;
            joint.yMotion = ConfigurableJointMotion.Limited;
            joint.zMotion = ConfigurableJointMotion.Limited;
            joint.linearLimit = new SoftJointLimit
            {
                limit = 0.08f,
                contactDistance = 0.02f
            };
            joint.linearLimitSpring = new SoftJointLimitSpring
            {
                spring = seatJointSpring,
                damper = seatJointDamper
            };

            JointDrive posDrive = new JointDrive
            {
                positionSpring = seatJointSpring,
                positionDamper = seatJointDamper,
                maximumForce = 9500f
            };
            joint.xDrive = posDrive;
            joint.yDrive = posDrive;
            joint.zDrive = posDrive;

            // Keep angular free so ActiveRagdollController's upright joint & upper body wobble playfully!
            joint.angularXMotion = ConfigurableJointMotion.Free;
            joint.angularYMotion = ConfigurableJointMotion.Free;
            joint.angularZMotion = ConfigurableJointMotion.Free;

            // Light mass feedback into the 35kg bike so plushie wiggles never destabilize driving
            joint.massScale = 0.06f;
            joint.connectedMassScale = 1.0f;
            joint.enableCollision = false;
            joint.enablePreprocessing = false;

            _seatJoint = joint;
        }

        private void DriveSeatedRiderPose()
        {
            if (_rider == null) return;

            Quaternion bikeFacing = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Quaternion invBikeFacing = Quaternion.Inverse(bikeFacing);
            Vector3 forward = bikeFacing * Vector3.forward;

            // Slight sporty forward torso lean (leaning back naturally during a boost wheelie!) & upright head looking ahead
            bool isKart = _bike != null && _bike.IsKart;
            float wheelieLeanBack = _bike != null ? Mathf.Clamp(_bike.CurrentWheelieAngle * 0.55f, -2f, 15f) : 0f;
            float baseTorsoLean = isKart ? 5f : 14f;
            _rider.SetBoneTargetCharacterSpace(BodyPartType.Spine, Quaternion.Euler(baseTorsoLean - wheelieLeanBack, 0f, 0f));
            _rider.SetBoneTargetCharacterSpace(BodyPartType.Chest, Quaternion.Euler(baseTorsoLean - wheelieLeanBack * 0.85f, 0f, 0f));
            _rider.SetBoneTargetCharacterSpace(BodyPartType.Neck, Quaternion.Euler(-baseTorsoLean * 0.85f + wheelieLeanBack * 0.5f, 0f, 0f));
            _rider.SetBoneTargetCharacterSpace(BodyPartType.Head, Quaternion.Euler(-baseTorsoLean + wheelieLeanBack * 0.6f, 0f, 0f));

            // Aim Left & Right arms directly at Anchor_Hand_L / Anchor_Hand_R (so arms turn dynamically with handlebar/steering wheel!)
            Vector3 handLWorld = anchorHandL != null ? anchorHandL.position : transform.TransformPoint(new Vector3(-0.33f, 0.96f, 0.13f));
            Vector3 handRWorld = anchorHandR != null ? anchorHandR.position : transform.TransformPoint(new Vector3(0.33f, 0.96f, 0.13f));

            DriveArmToGrip(BodyPartType.UpperArmL, BodyPartType.LowerArmL, _riderLeftArmRestDir, _riderLeftHandTip, handLWorld, invBikeFacing, forward, isLeft: true);
            DriveArmToGrip(BodyPartType.UpperArmR, BodyPartType.LowerArmR, _riderRightArmRestDir, _riderRightHandTip, handRWorld, invBikeFacing, forward, isLeft: false);

            // Legs: Kart sits tucked forward in the bucket-seat footwell; MiniBike splays outward onto foot pegs!
            if (isKart)
            {
                _rider.SetBoneTargetCharacterSpace(BodyPartType.UpperLegL, Quaternion.Euler(-68f, -6f, -8f));
                _rider.SetBoneTargetCharacterSpace(BodyPartType.UpperLegR, Quaternion.Euler(-68f, 6f, 8f));
                _rider.SetBoneTargetCharacterSpace(BodyPartType.LowerLegL, Quaternion.Euler(28f, 0f, 0f));
                _rider.SetBoneTargetCharacterSpace(BodyPartType.LowerLegR, Quaternion.Euler(28f, 0f, 0f));
            }
            else
            {
                _rider.SetBoneTargetCharacterSpace(BodyPartType.UpperLegL, Quaternion.Euler(-26f, -14f, -32f));
                _rider.SetBoneTargetCharacterSpace(BodyPartType.UpperLegR, Quaternion.Euler(-26f, 14f, 32f));
                _rider.SetBoneTargetCharacterSpace(BodyPartType.LowerLegL, Quaternion.Euler(24f, 0f, 0f));
                _rider.SetBoneTargetCharacterSpace(BodyPartType.LowerLegR, Quaternion.Euler(24f, 0f, 0f));
            }
        }

        private void DriveArmToGrip(
            BodyPartType upperPart,
            BodyPartType lowerPart,
            Vector3 restDirChar,
            Transform optionalHandTip,
            Vector3 gripWorld,
            Quaternion invBikeFacing,
            Vector3 fallbackForward,
            bool isLeft)
        {
            if (_rider.TryGetBone(upperPart, out RagdollBone upperBone))
            {
                Vector3 dirWorld = gripWorld - upperBone.transform.position;
                Vector3 dirChar = invBikeFacing * (dirWorld.sqrMagnitude > 1e-4f ? dirWorld.normalized : fallbackForward);
                dirChar.z = Mathf.Max(dirChar.z, 0.45f);
                dirChar.Normalize();

                Quaternion upperRot = Quaternion.FromToRotation(restDirChar, dirChar);
                _rider.SetBoneTargetCharacterSpace(upperPart, upperRot);
                _rider.SetBoneTargetCharacterSpace(lowerPart, Quaternion.Euler(-10f, isLeft ? 16f : -16f, 0f));
            }

            // Gentle spring pull on paw toward Anchor_Hand_L/R so paws visually track steering turns cleanly!
            if (pawGripSpring <= 0f || !_rider.TryGetBone(lowerPart, out RagdollBone lowerBone) || lowerBone.Rb == null)
            {
                return;
            }

            Vector3 pawPos;
            if (optionalHandTip != null)
            {
                pawPos = optionalHandTip.position;
            }
            else if (lowerBone.BoneCollider is CapsuleCollider cap)
            {
                pawPos = lowerBone.transform.TransformPoint(cap.center * 1.65f);
            }
            else
            {
                pawPos = lowerBone.transform.position;
            }

            Vector3 posErr = gripWorld - pawPos;
#if UNITY_6000_0_OR_NEWER
            Vector3 bikeVel = _bike.Rb != null ? _bike.Rb.linearVelocity : Vector3.zero;
            Vector3 relVel = lowerBone.Rb.linearVelocity - bikeVel;
#else
            Vector3 bikeVel = _bike.Rb != null ? _bike.Rb.velocity : Vector3.zero;
            Vector3 relVel = lowerBone.Rb.velocity - bikeVel;
#endif
            Vector3 force = Vector3.ClampMagnitude(posErr * pawGripSpring - relVel * pawGripDamper, pawMaxForce);
            lowerBone.Rb.AddForceAtPosition(force, pawPos, ForceMode.Force);
        }

        private Vector3 GetSeatTargetWorldPos()
        {
            if (anchorSeat != null)
            {
                return anchorSeat.position + transform.TransformDirection(seatHipsOffset);
            }
            return transform.TransformPoint(new Vector3(0f, 0.70f, -0.16f));
        }

        private Vector3 FindSafeDismountPosition(out Vector3 chosenSideDir)
        {
            Vector3 leftDir = Vector3.ProjectOnPlane(-transform.right, Vector3.up).normalized;
            if (leftDir.sqrMagnitude < 1e-4f) leftDir = Vector3.left;
            Vector3 rightDir = -leftDir;

            int envLayer = LayerMask.NameToLayer("Environment");
            int checkMask = (1 << 0) | (envLayer >= 0 ? (1 << envLayer) : 0);

            Vector3[] candidateDirs = { leftDir, rightDir, -Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized };
            for (int i = 0; i < candidateDirs.Length; i++)
            {
                Vector3 dir = candidateDirs[i];
                if (dir.sqrMagnitude < 1e-4f) continue;

                Vector3 basePos = transform.position + dir * dismountSideOffset;
                basePos.y = Mathf.Max(transform.position.y + 0.12f, 0.12f);

                bool blocked = Physics.CheckCapsule(
                    basePos + Vector3.up * 0.35f,
                    basePos + Vector3.up * 1.15f,
                    0.32f,
                    checkMask,
                    QueryTriggerInteraction.Ignore);

                if (!blocked)
                {
                    chosenSideDir = dir;
                    return basePos;
                }
            }

            // Fallback: step gently above the seat if tightly wedged between walls
            chosenSideDir = leftDir;
            return transform.position + Vector3.up * 1.15f;
        }

        private void CacheRiderRigData(ActiveRagdollController ragdoll)
        {
            _riderLeftHandTip = FindOptionalHandBone(ragdoll.transform, "Hand_L", "LeftHand", "Hand.L");
            _riderRightHandTip = FindOptionalHandBone(ragdoll.transform, "Hand_R", "RightHand", "Hand.R");

            // All 5 PlushWorld character rigs share the unified T-Pose Character-Space rest pose:
            // Left arm extends along -X (Vector3.left), Right arm extends along +X (Vector3.right).
            // Never sample current live bone positions here (on-foot idle drops arms 52° down!).
            _riderLeftArmRestDir = Vector3.left;
            _riderRightArmRestDir = Vector3.right;
        }

        private ActiveRagdollController FindNearestLocalCandidate()
        {
            ActiveRagdollController best = null;
            float bestDistSq = interactRadius * interactRadius;

            // Prune nulls / far entries from trigger set
            _nearbyCandidates.RemoveWhere(c => c == null || !c.gameObject.activeInHierarchy);

            foreach (ActiveRagdollController candidate in _nearbyCandidates)
            {
                if (!IsLocalControlledPlayer(candidate)) continue;
                Vector3 pos = candidate.HipsRb != null ? candidate.HipsRb.position : candidate.transform.position;
                float dSq = (pos - transform.position).sqrMagnitude;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    best = candidate;
                }
            }

            // Fallback proximity scan so even if player spawned right inside the trigger they are detected cleanly
            if (best == null)
            {
                ActiveRagdollController[] allPlayers = FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None);
                for (int i = 0; i < allPlayers.Length; i++)
                {
                    ActiveRagdollController p = allPlayers[i];
                    if (p == null || !IsLocalControlledPlayer(p)) continue;
                    Vector3 pos = p.HipsRb != null ? p.HipsRb.position : p.transform.position;
                    float dSq = (pos - transform.position).sqrMagnitude;
                    if (dSq <= bestDistSq)
                    {
                        bestDistSq = dSq;
                        best = p;
                    }
                }
            }

            return best;
        }

        private static bool IsLocalControlledPlayer(ActiveRagdollController candidate)
        {
            if (candidate == null) return false;
            NetworkBehaviour nb = candidate.GetComponent<NetworkBehaviour>();
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && nb != null)
            {
                return nb.IsOwner;
            }
            PlushInputHandler input = candidate.GetComponent<PlushInputHandler>();
            return input == null || input.PlayerIndex == 0;
        }

        private static ThirdPersonPlushCamera ResolveLocalCamera()
        {
            if (UnityEngine.Camera.main != null &&
                UnityEngine.Camera.main.TryGetComponent(out ThirdPersonPlushCamera mainCam))
            {
                return mainCam;
            }
            return FindFirstObjectByType<ThirdPersonPlushCamera>();
        }

        private static bool IsInteractPressedThisFrame()
        {
            InputRebindManager mgr = InputRebindManager.Instance;
            if (mgr != null && !mgr.IsRebinding && mgr.PlayerInteract != null)
            {
                return mgr.PlayerInteract.WasPressedThisFrame();
            }
            if (Keyboard.current != null &&
                (Keyboard.current.eKey.wasPressedThisFrame || Keyboard.current.fKey.wasPressedThisFrame))
            {
                return true;
            }
            if (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame)
            {
                return true;
            }
            return false;
        }

        private static bool IsDismountPressedThisFrame()
        {
            InputRebindManager mgr = InputRebindManager.Instance;
            if (mgr != null && !mgr.IsRebinding && mgr.VehicleDismount != null)
            {
                return mgr.VehicleDismount.WasPressedThisFrame();
            }
            if (Keyboard.current != null &&
                (Keyboard.current.eKey.wasPressedThisFrame ||
                 Keyboard.current.fKey.wasPressedThisFrame))
            {
                return true;
            }
            if (Gamepad.current != null &&
                (Gamepad.current.buttonNorth.wasPressedThisFrame || Gamepad.current.buttonEast.wasPressedThisFrame))
            {
                return true;
            }
            return false;
        }

        private void SetPromptVisible(bool visible, string text)
        {
            if (promptRoot != null && promptRoot.activeSelf != visible)
            {
                promptRoot.SetActive(visible);
            }
            if (visible && promptLabel != null && !string.IsNullOrEmpty(text) && promptLabel.text != text)
            {
                promptLabel.text = text;
            }
        }

        private void UpdateBillboardPrompt()
        {
            if (promptRoot == null || !promptRoot.activeSelf) return;
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null) return;

            // Keep prompt floating smoothly upright above the bike/rider facing the camera
            promptRoot.transform.position = transform.position + Vector3.up * (IsMounted ? 2.15f : 1.72f);
            Vector3 toCam = promptRoot.transform.position - cam.transform.position;
            if (toCam.sqrMagnitude > 1e-4f)
            {
                promptRoot.transform.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);
            }
        }

        private void SetRiderBikeCollisionIgnored(ActiveRagdollController rider, bool ignore)
        {
            if (rider == null || _bike == null) return;
            IReadOnlyList<Collider> riderCols = rider.GetAllColliders();
            IReadOnlyList<Collider> bikeCols = _bike.OwnColliders;
            if (riderCols == null || bikeCols == null) return;

            for (int i = 0; i < riderCols.Count; i++)
            {
                Collider rCol = riderCols[i];
                if (rCol == null) continue;
                for (int j = 0; j < bikeCols.Count; j++)
                {
                    Collider bCol = bikeCols[j];
                    if (bCol == null || bCol.isTrigger) continue;
                    Physics.IgnoreCollision(rCol, bCol, ignore);
                    if (ignore)
                    {
                        _ignoredPairs.Add((rCol, bCol));
                    }
                }
            }
        }

        private static IEnumerator RestoreCollisionsDelayed(List<(Collider riderCol, Collider bikeCol)> pairs, float delay)
        {
            yield return new WaitForSeconds(delay);
            RestoreCollisionsImmediate(pairs);
        }

        private static void RestoreCollisionsImmediate(List<(Collider riderCol, Collider bikeCol)> pairs)
        {
            for (int i = 0; i < pairs.Count; i++)
            {
                if (pairs[i].riderCol != null && pairs[i].bikeCol != null)
                {
                    Physics.IgnoreCollision(pairs[i].riderCol, pairs[i].bikeCol, false);
                }
            }
        }

        private static Transform FindDescendant(Transform root, string exactName)
        {
            foreach (Transform tf in root.GetComponentsInChildren<Transform>(true))
            {
                if (tf.name == exactName) return tf;
            }
            return null;
        }

        private static Transform FindOptionalHandBone(Transform root, params string[] names)
        {
            foreach (Transform tf in root.GetComponentsInChildren<Transform>(true))
            {
                for (int i = 0; i < names.Length; i++)
                {
                    if (tf.name == names[i] || tf.name.EndsWith("." + names[i]))
                    {
                        return tf;
                    }
                }
            }
            return null;
        }
    }
}
