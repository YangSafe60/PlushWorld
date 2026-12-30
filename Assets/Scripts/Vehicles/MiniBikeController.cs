using System;
using System.Collections.Generic;
using UnityEngine;
using PlushWorld.Audio;
using PlushWorld.Input;
using PlushWorld.Lobby;

namespace PlushWorld.Vehicles
{
    public enum VehicleKind
    {
        MiniBike = 0,
        Kart = 1
    }

    /// <summary>
    /// Fun, responsive Mario-Kart / Party-Animals-style arcade vehicle physics controller
    /// supporting both Plush_MiniBike (agile wheelie boost) and Plush_Kart (4-wheel stability,
    /// rotating steering wheel, dual exhaust flames, and dual rear drift sparks).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class MiniBikeController : MonoBehaviour
    {
        public static readonly Color DriftColorCharging = new Color(0.86f, 0.90f, 0.95f, 1f);
        public static readonly Color DriftColorTier1Blue = new Color(0.16f, 0.80f, 1.00f, 1f);
        public static readonly Color DriftColorTier2Orange = new Color(1.00f, 0.56f, 0.10f, 1f);
        public static readonly Color DriftColorTier3Purple = new Color(0.82f, 0.24f, 1.00f, 1f);

        [Header("Vehicle Type")]
        [SerializeField] private VehicleKind vehicleKind = VehicleKind.MiniBike;

        [Header("Hierarchy References (Auto-Resolved)")]
        [SerializeField] private Transform visualModelRoot;
        [SerializeField] private Transform steeringPivot;
        [SerializeField] private Transform wheelFront;
        [SerializeField] private Transform wheelRear;
        [SerializeField] private Transform exhaustVfxAnchor;
        [SerializeField] private ParticleSystem exhaustSmokeVfx;
        [SerializeField] private ParticleSystem exhaustBoostVfx;
        [SerializeField] private ParticleSystem driftSparksVfx;

        [Header("Kart 4-Wheel & Dual VFX References (Auto-Resolved)")]
        [SerializeField] private Transform wheelFLPivot;
        [SerializeField] private Transform wheelFRPivot;
        [SerializeField] private Transform wheelFL;
        [SerializeField] private Transform wheelFR;
        [SerializeField] private Transform wheelRL;
        [SerializeField] private Transform wheelRR;
        [SerializeField] private Transform steeringWheelPivot;
        [SerializeField] private ParticleSystem exhaustSmokeVfxRight;
        [SerializeField] private ParticleSystem exhaustBoostVfxRight;
        [SerializeField] private ParticleSystem driftSparksVfxRight;

        [Header("Arcade Driving Tuning")]
        [SerializeField, Min(2f)] private float maxForwardSpeed = 17.5f;
        [SerializeField, Min(1f)] private float maxReverseSpeed = 5.5f;
        [SerializeField, Min(2f)] private float acceleration = 28f;
        [SerializeField, Min(2f)] private float brakeDeceleration = 34f;
        [SerializeField, Min(1f)] private float coastDeceleration = 11f;
        [SerializeField, Min(0.5f)] private float lateralGrip = 15.5f;
        [SerializeField, Min(0.05f)] private float wheelRadius = 0.28f;

        [Header("Steering & Banking")]
        [SerializeField, Range(10f, 45f)] private float maxHandlebarAngle = 32f;
        [SerializeField, Min(30f)] private float turnRateDegPerSec = 148f;
        [SerializeField, Range(0.5f, 1.0f)] private float highSpeedSteerScale = 0.74f;
        [SerializeField, Range(0f, 22f)] private float maxBankAngleDeg = 14f;
        [SerializeField, Min(1f)] private float steerVisualSmooth = 12f;

        [Header("Boost Wheelie (Visual Pivot Around Rear Wheel)")]
        [SerializeField, Range(12f, 28f)] private float wheelieAngleTier1Deg = 19.0f;
        [SerializeField, Range(15f, 28f)] private float wheelieAngleTier2Deg = 22.0f;
        [SerializeField, Range(18f, 28f)] private float wheelieAngleTier3Deg = 24.5f;
        [SerializeField, Min(4f)] private float wheelieRiseSpeed = 16.5f;
        [SerializeField, Min(4f)] private float wheelieDropSpring = 72f;
        [SerializeField, Min(2f)] private float wheelieDropDamper = 11.5f;

        [Header("Mario-Kart Drift & 3-Tier Mini-Turbo")]
        [SerializeField, Min(1f)] private float driftMinStartSpeed = 5.5f;
        [SerializeField, Min(1f)] private float driftMinMaintainSpeed = 4.2f;
        [SerializeField, Range(0.08f, 0.50f)] private float driftHopHeight = 0.25f;
        [SerializeField, Range(18f, 34f)] private float driftBankAngleDeg = 27f;
        [SerializeField, Range(5f, 22f)] private float driftVisualYawKickDeg = 13f;
        [SerializeField, Min(1f)] private float driftLateralGrip = 5.4f;
        [SerializeField, Min(0f)] private float driftOutwardSlideSpeed = 1.55f;
        [SerializeField, Min(10f)] private float driftTurnDegCounterSteer = 22f;
        [SerializeField, Min(20f)] private float driftTurnDegNeutral = 50f;
        [SerializeField, Min(30f)] private float driftTurnDegTighten = 92f;
        [SerializeField, Min(0.2f)] private float tier1ThresholdSec = 1.0f;
        [SerializeField, Min(0.5f)] private float tier2ThresholdSec = 2.2f;
        [SerializeField, Min(1.0f)] private float tier3ThresholdSec = 3.5f;
        [SerializeField, Min(1f)] private float tier1ExtraSpeed = 3.5f;
        [SerializeField, Min(0.2f)] private float tier1Duration = 0.9f;
        [SerializeField, Min(1f)] private float tier2ExtraSpeed = 6.0f;
        [SerializeField, Min(0.2f)] private float tier2Duration = 1.35f;
        [SerializeField, Min(1f)] private float tier3ExtraSpeed = 8.5f;
        [SerializeField, Min(0.2f)] private float tier3Duration = 1.85f;
        [SerializeField, Min(1f)] private float padBoostExtraSpeed = 6.0f;

        [Header("Upright Stabilization & Air Jump Physics")]
        [SerializeField] private Vector3 centerOfMassOffset = new Vector3(0f, 0.25f, 0f);
        [SerializeField, Min(10f)] private float uprightSpring = 540f;
        [SerializeField, Min(2f)] private float uprightDamper = 58f;
        [SerializeField, Range(12f, 45f)] private float maxAllowedTiltDeg = 36f;
        [SerializeField, Min(0.05f)] private float groundedLinearDamping = 0.85f;
        [SerializeField, Range(0f, 0.25f)] private float airLinearDamping = 0.05f;
        [SerializeField, Min(0f)] private float autoRampLipForwardBoost = 3.2f;
        [SerializeField, Min(0f)] private float autoRampLipUpwardBoost = 5.4f;
        [SerializeField, Range(5f, 25f)] private float steepRampSlopeThresholdDeg = 10f;

        [Header("Prop Bumping")]
        [SerializeField, Min(0f)] private float propBumpMultiplier = 1.35f;
        [SerializeField, Min(0f)] private float propBumpUpward = 2.2f;

        [Header("Ground Check")]
        [SerializeField] private LayerMask groundLayers = ~0;

        private Rigidbody _rb;
        private readonly List<Collider> _ownColliders = new List<Collider>();
        private readonly RaycastHit[] _groundHits = new RaycastHit[8];

        private Quaternion _steeringBaseLocalRot = Quaternion.identity;
        private Quaternion _wheelFLPivotBaseRot = Quaternion.identity;
        private Quaternion _wheelFRPivotBaseRot = Quaternion.identity;
        private Quaternion _steeringWheelBaseRot = Quaternion.identity;
        private Vector3 _visualBaseLocalPos = Vector3.zero;
        private Quaternion _visualBaseLocalRot = Quaternion.identity;
        private Vector3 _rearWheelPivotLocal = new Vector3(0f, 0.28f, -0.58f);
        private float _currentSteerAngle;
        private float _currentBankAngle;
        private float _currentDriftYawKick;
        private float _currentWheelieAngle;
        private float _wheelieAngularVel;
        private bool _wasWheelieActive;
        private float _wheelSpinAngle;

        private float _throttleInput;
        private float _steerInput;
        private bool _driftHeld;
        private bool _hasDriver;

        // Drift & Mini-Turbo state
        private bool _isDrifting;
        private int _driftDirection; // -1 = Left, +1 = Right, 0 = None
        private float _driftChargeTime;
        private int _driftTier; // 0 = Charging, 1 = Blue, 2 = Orange, 3 = Purple
        private float _driftHopGraceTimer;
        private float _pendingHopVelocityY;
        private float _pendingForwardImpulse;
        private int _lastReleasedMiniTurboTier;

        // Active boost state (Mini-Turbo or Track Race_BoostPad)
        private float _boostEndTime = -10f;
        private float _activeBoostExtraSpeed;
        private int _activeBoostTier; // 0 = Track Boost Pad, 1..3 = Drift Mini-Turbo Tier
        private float _nextRampLaunchAllowedTime = -10f;

        private bool _isGrounded;
        private bool _wasGrounded;
        private Vector3 _groundNormal = Vector3.up;
        private float _lastGroundSlopeDeg;
        private float _lastClimbForwardSpeed;
        private bool _controlsLocked;

        private AudioSource _engineAudio;
        private AudioSource _driftAudio;
        private float _nextBumpSfxAt;

        public event Action<int> OnMiniTurboReleased;

        public VehicleKind Kind => vehicleKind;
        public bool IsKart => vehicleKind == VehicleKind.Kart;
        public Rigidbody Rb => _rb;

        public void SetVehicleKind(VehicleKind kind)
        {
            vehicleKind = kind;
        }
        public Transform SteeringPivot => steeringPivot;
        public Transform WheelFront => wheelFront;
        public Transform WheelRear => wheelRear;
        public Transform ExhaustVfxAnchor => exhaustVfxAnchor;
        public ParticleSystem DriftSparksVfx => driftSparksVfx;
        public bool IsGrounded => _isGrounded;
        public bool IsBoosting => Time.time < _boostEndTime;
        public bool IsDrifting => _isDrifting;
        public int DriftDirection => _driftDirection;
        public float DriftChargeTime => _driftChargeTime;
        public int DriftTier => _driftTier;
        public float DriftChargeNormalized => tier3ThresholdSec <= 0.01f ? 0f : Mathf.Clamp01(_driftChargeTime / tier3ThresholdSec);
        public int ActiveBoostTier => IsBoosting ? _activeBoostTier : 0;
        public int LastReleasedMiniTurboTier => _lastReleasedMiniTurboTier;
        public bool ControlsLocked
        {
            get => _controlsLocked;
            set
            {
                _controlsLocked = value;
                if (value)
                {
                    _throttleInput = 0f;
                    _steerInput = 0f;
                    _driftHeld = false;
                    if (_isDrifting) EndDrift(releaseMiniTurbo: false);
                }
            }
        }
        public float CurrentForwardSpeed { get; private set; }
        public float SpeedKmh => Mathf.Abs(CurrentForwardSpeed) * 3.6f;
        public float CurrentWheelieAngle => _currentWheelieAngle;
        public bool IsWheelieActive => IsBoosting && _isGrounded;
        public IReadOnlyList<Collider> OwnColliders => _ownColliders;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            ConfigureRigidbody();
            AutoResolveHierarchy();
            CacheOwnColliders();

            if (steeringPivot != null)
            {
                _steeringBaseLocalRot = steeringPivot.localRotation;
            }
            if (wheelFLPivot != null) _wheelFLPivotBaseRot = wheelFLPivot.localRotation;
            if (wheelFRPivot != null) _wheelFRPivotBaseRot = wheelFRPivot.localRotation;
            if (steeringWheelPivot != null) _steeringWheelBaseRot = steeringWheelPivot.localRotation;
            if (visualModelRoot != null)
            {
                _visualBaseLocalPos = visualModelRoot.localPosition;
                _visualBaseLocalRot = visualModelRoot.localRotation;
            }
            if (wheelRear != null)
            {
                _rearWheelPivotLocal = transform.InverseTransformPoint(wheelRear.position);
            }
            else if (wheelRL != null && wheelRR != null)
            {
                Vector3 midRear = (wheelRL.position + wheelRR.position) * 0.5f;
                _rearWheelPivotLocal = transform.InverseTransformPoint(midRear);
            }

            SetupAudioSources();
        }

        private void SetupAudioSources()
        {
            AudioSource[] existing = GetComponents<AudioSource>();
            _engineAudio = existing.Length > 0 ? existing[0] : gameObject.AddComponent<AudioSource>();
            ConfigureSpatialLoopSource(_engineAudio, 2.8f, 38f, 0.85f);

            _driftAudio = existing.Length > 1 ? existing[1] : gameObject.AddComponent<AudioSource>();
            ConfigureSpatialLoopSource(_driftAudio, 2.8f, 36f, 0.95f);
        }

        private static void ConfigureSpatialLoopSource(AudioSource src, float minDist, float maxDist, float initPitch)
        {
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 1.0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0.25f;
            src.volume = 0f;
            src.pitch = initPitch;
        }

        private void ConfigureRigidbody()
        {
            _rb.mass = 35f;
#if UNITY_6000_0_OR_NEWER
            _rb.linearDamping = groundedLinearDamping;
            _rb.angularDamping = 4.0f;
#else
            _rb.drag = groundedLinearDamping;
            _rb.angularDrag = 4.0f;
#endif
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.centerOfMass = centerOfMassOffset;
            _rb.maxAngularVelocity = 7.5f;
        }

        public void AutoResolveHierarchy()
        {
            if (visualModelRoot == null) visualModelRoot = FindChildByName(transform, "Bike_VisualModel") ?? FindChildByName(transform, "Kart_VisualModel");
            if (steeringPivot == null) steeringPivot = FindChildByName(transform, "Bike_Steering_Pivot");
            if (wheelFront == null) wheelFront = FindChildByName(transform, "Wheel_Front");
            if (wheelRear == null) wheelRear = FindChildByName(transform, "Wheel_Rear");
            if (exhaustVfxAnchor == null) exhaustVfxAnchor = FindChildByName(transform, "Anchor_Exhaust_VFX") ?? FindChildByName(transform, "Anchor_Exhaust_VFX_L");

            // Kart 4-wheel & steering wheel references
            if (wheelFLPivot == null) wheelFLPivot = FindChildByName(transform, "Wheel_FL_Pivot");
            if (wheelFRPivot == null) wheelFRPivot = FindChildByName(transform, "Wheel_FR_Pivot");
            if (wheelFL == null) wheelFL = FindChildByName(transform, "Wheel_FL");
            if (wheelFR == null) wheelFR = FindChildByName(transform, "Wheel_FR");
            if (wheelRL == null) wheelRL = FindChildByName(transform, "Wheel_RL");
            if (wheelRR == null) wheelRR = FindChildByName(transform, "Wheel_RR");
            if (steeringWheelPivot == null) steeringWheelPivot = FindChildByName(transform, "Kart_SteeringWheel_Pivot");

            if (exhaustVfxAnchor != null)
            {
                if (exhaustSmokeVfx == null)
                {
                    Transform t = exhaustVfxAnchor.Find("Exhaust_SmokeVFX");
                    if (t != null) exhaustSmokeVfx = t.GetComponent<ParticleSystem>();
                }
                if (exhaustBoostVfx == null)
                {
                    Transform t = exhaustVfxAnchor.Find("Exhaust_BoostVFX");
                    if (t != null) exhaustBoostVfx = t.GetComponent<ParticleSystem>();
                }
            }

            Transform rightExhaustAnchor = FindChildByName(transform, "Anchor_Exhaust_VFX_R");
            if (rightExhaustAnchor != null)
            {
                if (exhaustSmokeVfxRight == null)
                {
                    Transform t = rightExhaustAnchor.Find("Exhaust_SmokeVFX");
                    if (t != null) exhaustSmokeVfxRight = t.GetComponent<ParticleSystem>();
                }
                if (exhaustBoostVfxRight == null)
                {
                    Transform t = rightExhaustAnchor.Find("Exhaust_BoostVFX");
                    if (t != null) exhaustBoostVfxRight = t.GetComponent<ParticleSystem>();
                }
            }

            if (driftSparksVfx == null)
            {
                Transform sparksTf = FindChildByName(transform, "Drift_SparksVFX") ?? FindChildByName(transform, "Drift_SparksVFX_L");
                if (sparksTf != null) driftSparksVfx = sparksTf.GetComponent<ParticleSystem>();
            }
            if (driftSparksVfxRight == null)
            {
                Transform sparksTfR = FindChildByName(transform, "Drift_SparksVFX_R");
                if (sparksTfR != null) driftSparksVfxRight = sparksTfR.GetComponent<ParticleSystem>();
            }
        }

        private void CacheOwnColliders()
        {
            _ownColliders.Clear();
            foreach (Collider col in GetComponentsInChildren<Collider>(true))
            {
                if (col != null && !col.isTrigger)
                {
                    _ownColliders.Add(col);
                }
            }
        }

        public void SetDriverState(bool hasDriver)
        {
            _hasDriver = hasDriver;
            if (!hasDriver)
            {
                _throttleInput = 0f;
                _steerInput = 0f;
                _driftHeld = false;
                if (_isDrifting) EndDrift(releaseMiniTurbo: false);
            }
        }

        /// <summary>
        /// Sets live driving inputs. driftHeld is true while holding Shift or Space (no free straight-line boost).
        /// </summary>
        public void SetDriveInput(float throttle, float steer, bool driftHeld)
        {
            if (_controlsLocked)
            {
                _throttleInput = 0f;
                _steerInput = 0f;
                _driftHeld = false;
                return;
            }
            _throttleInput = Mathf.Clamp(throttle, -1f, 1f);
            _steerInput = Mathf.Clamp(steer, -1f, 1f);
            _driftHeld = driftHeld;
        }

        /// <summary>
        /// Triggers an external track Race_BoostPad surge cleanly (independent of Drift Mini-Turbo).
        /// </summary>
        public void ApplyPadBoost(float duration = 1.5f, float burstImpulse = 6.2f)
        {
            if (_rb == null || _controlsLocked) return;

            _boostEndTime = Mathf.Max(_boostEndTime, Time.time + duration);
            _activeBoostExtraSpeed = Mathf.Max(_activeBoostExtraSpeed, padBoostExtraSpeed);
            if (_activeBoostTier == 0) _activeBoostTier = 0;

            Vector3 driveForward = GetSlopeAlignedForward();
            float desiredSpeed = maxForwardSpeed + _activeBoostExtraSpeed;
            float impulse = Mathf.Clamp(desiredSpeed - CurrentForwardSpeed, burstImpulse * 0.55f, Mathf.Max(burstImpulse, padBoostExtraSpeed));
            _rb.AddForce(driveForward * impulse, ForceMode.VelocityChange);

            if (exhaustBoostVfx != null)
            {
                exhaustBoostVfx.Play();
            }
            AudioManager.Instance?.PlayBikeBoost(transform.position);
            InputRebindManager.Instance?.TriggerRumble(0.32f, 0.60f, 0.18f);
        }

        /// <summary>
        /// Launches the mini-bike cleanly off a jump ramp lip with a juicy, controlled Mario-Kart parabolic arc.
        /// </summary>
        public bool ApplyRampLaunch(Vector3 launchDirection, float forwardBoost = 3.2f, float targetUpwardSpeed = 6.5f)
        {
            if (_rb == null || _controlsLocked) return false;
            if (Time.time < _nextRampLaunchAllowedTime) return false;

            _nextRampLaunchAllowedTime = Time.time + 0.78f;

            Vector3 horizDir = Vector3.ProjectOnPlane(launchDirection, Vector3.up);
            if (horizDir.sqrMagnitude < 1e-4f)
            {
                horizDir = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            }
            if (horizDir.sqrMagnitude < 1e-4f) horizDir = Vector3.forward;
            else horizDir.Normalize();

            SetLinearDamping(airLinearDamping);

#if UNITY_6000_0_OR_NEWER
            Vector3 curVel = _rb.linearVelocity;
#else
            Vector3 curVel = _rb.velocity;
#endif
            float upDelta = Mathf.Max(0.8f, targetUpwardSpeed - curVel.y);
            Vector3 launchImpulse = horizDir * forwardBoost + Vector3.up * upDelta;
            _rb.AddForce(launchImpulse, ForceMode.VelocityChange);

            if (exhaustBoostVfx != null)
            {
                exhaustBoostVfx.Play();
            }
            AudioManager.Instance?.PlayBikeBoost(transform.position);
            return true;
        }

        private void SetLinearDamping(float value)
        {
            if (_rb == null) return;
#if UNITY_6000_0_OR_NEWER
            _rb.linearDamping = value;
#else
            _rb.drag = value;
#endif
        }

        private Vector3 GetSlopeAlignedForward()
        {
            Vector3 normal = _isGrounded ? _groundNormal : Vector3.up;
            Vector3 slopeFwd = Vector3.ProjectOnPlane(transform.forward, normal);
            if (slopeFwd.sqrMagnitude < 1e-4f)
            {
                slopeFwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            }
            return slopeFwd.sqrMagnitude > 1e-4f ? slopeFwd.normalized : Vector3.forward;
        }

        /// <summary>
        /// Cleanly resets the bike (and any mounted rider) upright onto a safe checkpoint position.
        /// </summary>
        public void ResetToCheckpoint(Vector3 worldPos, Quaternion worldRot)
        {
            if (_rb == null) return;

            if (_isDrifting) EndDrift(releaseMiniTurbo: false);
            _boostEndTime = -10f;
            _activeBoostExtraSpeed = 0f;
            _activeBoostTier = 0;

#if UNITY_6000_0_OR_NEWER
            _rb.linearVelocity = Vector3.zero;
#else
            _rb.velocity = Vector3.zero;
#endif
            _rb.angularVelocity = Vector3.zero;
            transform.SetPositionAndRotation(worldPos, worldRot);
            _rb.position = worldPos;
            _rb.rotation = worldRot;
            _currentSteerAngle = 0f;
            _currentBankAngle = 0f;
            _currentDriftYawKick = 0f;
            CurrentForwardSpeed = 0f;
            Physics.SyncTransforms();

            BikeRiderHandler rider = GetComponent<BikeRiderHandler>();
            if (rider != null && rider.IsMounted)
            {
                rider.SnapMountedRiderToSeat();
            }
        }

        /// <summary>
        /// Customizes the primary Mat_Bike_Paint fairing color per player cleanly at runtime.
        /// </summary>
        public void SetPaintColor(Color color)
        {
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] != null && (mats[i].name.Contains("Mat_Bike_Paint") || mats[i].name.Contains("Mat_Kart_Paint")))
                    {
                        if (mats[i].HasProperty("_BaseColor")) mats[i].SetColor("_BaseColor", color);
                        if (mats[i].HasProperty("_Color")) mats[i].SetColor("_Color", color);
                    }
                }
            }
        }

        public static Color GetDriftTierColor(int tier)
        {
            switch (tier)
            {
                case 1: return DriftColorTier1Blue;
                case 2: return DriftColorTier2Orange;
                case 3: return DriftColorTier3Purple;
                default: return DriftColorCharging;
            }
        }

        private void Update()
        {
            UpdateVisualSteeringAndWheels();
            UpdateExhaustParticles();
            UpdateDriftSparksParticles();
            UpdateEngineAndDriftAudio();
        }

        private void UpdateEngineAndDriftAudio()
        {
            AudioManager am = AudioManager.Instance;
            float sfxScale = am != null ? am.EffectiveSfxVolume : 0.85f;

            // 1. Engine putt-putt loop
            if (_engineAudio != null)
            {
                if (_engineAudio.clip == null && am != null && am.Catalog != null)
                {
                    _engineAudio.clip = (IsKart && am.Catalog.kartEngineLoop != null)
                        ? am.Catalog.kartEngineLoop
                        : am.Catalog.bikeEngineLoop;
                }
                if (_engineAudio.clip != null)
                {
                    if (_hasDriver)
                    {
                        if (!_engineAudio.isPlaying) _engineAudio.Play();

                        float speedNorm = Mathf.Clamp01(Mathf.Abs(CurrentForwardSpeed) / Mathf.Max(1f, maxForwardSpeed));
                        float boostBonus = IsBoosting ? 0.30f : 0f;
                        float driftBonus = _isDrifting ? 0.14f : 0f;
                        float throttleBonus = (!_controlsLocked && Mathf.Abs(_throttleInput) > 0.1f) ? 0.12f : 0f;
                        float targetPitch = Mathf.Clamp(0.85f + speedNorm * 0.85f + boostBonus + driftBonus + throttleBonus, 0.85f, 1.98f);
                        float targetVol = Mathf.Lerp(0.24f, 0.68f, Mathf.Clamp01(speedNorm + throttleBonus + boostBonus)) * sfxScale;

                        _engineAudio.pitch = Mathf.Lerp(_engineAudio.pitch, targetPitch, Time.deltaTime * 8f);
                        _engineAudio.volume = Mathf.Lerp(_engineAudio.volume, targetVol, Time.deltaTime * 8f);
                    }
                    else
                    {
                        _engineAudio.volume = Mathf.Lerp(_engineAudio.volume, 0f, Time.deltaTime * 10f);
                        if (_engineAudio.isPlaying && _engineAudio.volume < 0.01f)
                        {
                            _engineAudio.Stop();
                        }
                    }
                }
            }

            // 2. Mario-Kart Drift Tire-Skid & Sparks Loop
            if (_driftAudio != null)
            {
                if (_driftAudio.clip == null && am != null && am.Catalog != null)
                {
                    _driftAudio.clip = am.Catalog.bikeDriftLoop;
                }
                if (_driftAudio.clip != null)
                {
                    bool driftSoundActive = _hasDriver && _isDrifting && (_isGrounded || _driftHopGraceTimer > 0f);
                    if (driftSoundActive)
                    {
                        if (!_driftAudio.isPlaying) _driftAudio.Play();
                        float tierPitch = _driftTier >= 3 ? 1.34f : (_driftTier == 2 ? 1.18f : (_driftTier == 1 ? 1.06f : 0.94f));
                        float targetVol = (0.42f + _driftTier * 0.08f) * sfxScale;
                        _driftAudio.pitch = Mathf.Lerp(_driftAudio.pitch, tierPitch, Time.deltaTime * 10f);
                        _driftAudio.volume = Mathf.Lerp(_driftAudio.volume, targetVol, Time.deltaTime * 12f);
                    }
                    else
                    {
                        _driftAudio.volume = Mathf.Lerp(_driftAudio.volume, 0f, Time.deltaTime * 16f);
                        if (_driftAudio.isPlaying && _driftAudio.volume < 0.01f)
                        {
                            _driftAudio.Stop();
                        }
                    }
                }
            }
        }

        private void FixedUpdate()
        {
            if (_rb == null) return;

            if (!IsBoosting)
            {
                _activeBoostExtraSpeed = 0f;
                _activeBoostTier = 0;
            }

            _wasGrounded = _isGrounded;
            CheckGround();

            // Dynamic air drag: crisp control on ground (~0.85), near-zero drag in mid-air (0.05) for real parabolic jump arcs!
            SetLinearDamping(_isGrounded ? groundedLinearDamping : airLinearDamping);

            Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 1e-4f) flatForward = Vector3.forward;
            else flatForward.Normalize();

            Vector3 slopeForward = GetSlopeAlignedForward();
            Vector3 surfaceRight = Vector3.Cross(_isGrounded ? _groundNormal : Vector3.up, slopeForward);
            if (surfaceRight.sqrMagnitude < 1e-4f) surfaceRight = Vector3.Cross(Vector3.up, flatForward);
            surfaceRight.Normalize();

#if UNITY_6000_0_OR_NEWER
            Vector3 vel = _rb.linearVelocity;
#else
            Vector3 vel = _rb.velocity;
#endif
            float forwardSpeed = _isGrounded ? Vector3.Dot(vel, slopeForward) : Vector3.Dot(vel, flatForward);
            float lateralSpeed = Vector3.Dot(vel, surfaceRight);
            CurrentForwardSpeed = forwardSpeed;

            // Track climbing slope while grounded so cresting any steep ramp produces a crisp arcade leap
            if (_isGrounded)
            {
                float uphillDeg = Mathf.Asin(Mathf.Clamp(slopeForward.y, -1f, 1f)) * Mathf.Rad2Deg;
                _lastGroundSlopeDeg = uphillDeg;
                _lastClimbForwardSpeed = forwardSpeed;
            }
            else if (_wasGrounded && _lastGroundSlopeDeg >= steepRampSlopeThresholdDeg && _lastClimbForwardSpeed > 4.5f)
            {
                ApplyRampLaunch(flatForward, autoRampLipForwardBoost, autoRampLipUpwardBoost);
            }

            // Mario-Kart Drift State Machine (No free straight-line boost!)
            UpdateDriftState(forwardSpeed);

            if (_isGrounded || (_isDrifting && _driftHopGraceTimer > 0f))
            {
                ApplyArcadeDrive(slopeForward, surfaceRight, forwardSpeed, lateralSpeed);
                ApplyArcadeSteering(forwardSpeed);
            }

            // Apply queued hop / Mini-Turbo impulses AFTER ApplyArcadeDrive so linearVelocity assignment never erases them!
            if (_pendingHopVelocityY > 0f || _pendingForwardImpulse > 0f)
            {
#if UNITY_6000_0_OR_NEWER
                Vector3 v = _rb.linearVelocity;
                if (_pendingForwardImpulse > 0f)
                {
                    v += slopeForward * _pendingForwardImpulse;
                    _pendingForwardImpulse = 0f;
                }
                if (_pendingHopVelocityY > 0f)
                {
                    v.y = Mathf.Max(v.y, _pendingHopVelocityY);
                    _pendingHopVelocityY = 0f;
                }
                _rb.linearVelocity = v;
#else
                Vector3 v = _rb.velocity;
                if (_pendingForwardImpulse > 0f)
                {
                    v += slopeForward * _pendingForwardImpulse;
                    _pendingForwardImpulse = 0f;
                }
                if (_pendingHopVelocityY > 0f)
                {
                    v.y = Mathf.Max(v.y, _pendingHopVelocityY);
                    _pendingHopVelocityY = 0f;
                }
                _rb.velocity = v;
#endif
            }

            ApplyUprightAndBankStabilization(forwardSpeed);
        }

        private void UpdateDriftState(float forwardSpeed)
        {
            if (_driftHopGraceTimer > 0f)
            {
                _driftHopGraceTimer = Mathf.Max(0f, _driftHopGraceTimer - Time.fixedDeltaTime);
            }

            if (!_isDrifting)
            {
                // Start Drift ONLY when holding Shift/Space + steering left/right above minimum speed (> 4 m/s) while grounded!
                if (_hasDriver && !_controlsLocked && _isGrounded && _driftHeld &&
                    forwardSpeed > driftMinStartSpeed && Mathf.Abs(_steerInput) > 0.12f)
                {
                    StartDrift(_steerInput > 0f ? 1 : -1);
                }
                return;
            }

            // Cancel drift cleanly without boost if driver gone, controls locked, or slowed down too much
            if (!_hasDriver || _controlsLocked)
            {
                EndDrift(releaseMiniTurbo: false);
                return;
            }

            if (_driftHopGraceTimer <= 0f && forwardSpeed < driftMinMaintainSpeed)
            {
                EndDrift(releaseMiniTurbo: false);
                return;
            }

            // Releasing Shift / Space finishes drift & fires earned Mini-Turbo (if >= Tier 1)!
            if (!_driftHeld)
            {
                EndDrift(releaseMiniTurbo: true);
                return;
            }

            // Charge drift while tires are sliding (or during initial hop transition)
            if (_isGrounded || _driftHopGraceTimer > 0f)
            {
                float sameDirSteer = _steerInput * _driftDirection; // +1 into curve, -1 counter-steer
                float chargeRate = sameDirSteer > 0.20f ? 1.30f : (sameDirSteer < -0.20f ? 0.80f : 1.00f);
                _driftChargeTime += Time.fixedDeltaTime * chargeRate;

                int newTier = 0;
                if (_driftChargeTime >= tier3ThresholdSec) newTier = 3;
                else if (_driftChargeTime >= tier2ThresholdSec) newTier = 2;
                else if (_driftChargeTime >= tier1ThresholdSec) newTier = 1;

                if (newTier > _driftTier)
                {
                    _driftTier = newTier;
                    AudioManager.Instance?.PlayBikeDriftTier(transform.position, _driftTier);
                    if (driftSparksVfx != null)
                    {
                        var main = driftSparksVfx.main;
                        main.startColor = GetDriftTierColor(_driftTier);
                        driftSparksVfx.Emit(14);
                    }
                }
            }
        }

        private void StartDrift(int direction)
        {
            _isDrifting = true;
            _driftDirection = direction;
            _driftChargeTime = 0f;
            _driftTier = 0;
            _driftHopGraceTimer = 0.38f;

            // Crisp Mario-Kart vertical hop (~0.25m apex height: vy = sqrt(2 * g * h) ≈ 2.22 m/s)
            _pendingHopVelocityY = Mathf.Sqrt(2f * Mathf.Abs(Physics.gravity.y) * Mathf.Max(0.05f, driftHopHeight));
        }

        private void EndDrift(bool releaseMiniTurbo)
        {
            int earnedTier = _driftTier;
            _isDrifting = false;
            _driftDirection = 0;
            _driftChargeTime = 0f;
            _driftTier = 0;
            _driftHopGraceTimer = 0f;

            if (!releaseMiniTurbo || earnedTier <= 0 || _rb == null)
            {
                return;
            }

            float extraSpeed;
            float duration;
            switch (earnedTier)
            {
                case 3:
                    extraSpeed = tier3ExtraSpeed;
                    duration = tier3Duration;
                    break;
                case 2:
                    extraSpeed = tier2ExtraSpeed;
                    duration = tier2Duration;
                    break;
                default:
                    extraSpeed = tier1ExtraSpeed;
                    duration = tier1Duration;
                    break;
            }

            _lastReleasedMiniTurboTier = earnedTier;
            _activeBoostTier = earnedTier;
            _activeBoostExtraSpeed = Mathf.Max(_activeBoostExtraSpeed, extraSpeed);
            _boostEndTime = Mathf.Max(_boostEndTime, Time.time + duration);

            // Queue instant joyful Mini-Turbo surge forward along the current road slope (applied after ApplyArcadeDrive!)
            float desiredSpeed = maxForwardSpeed + extraSpeed;
            _pendingForwardImpulse = Mathf.Clamp(desiredSpeed - CurrentForwardSpeed, extraSpeed * 0.50f, extraSpeed);

            if (exhaustBoostVfx != null)
            {
                exhaustBoostVfx.Play();
            }
            AudioManager.Instance?.PlayBikeBoost(transform.position);
            InputRebindManager.Instance?.TriggerRumble(0.28f + earnedTier * 0.10f, 0.55f + earnedTier * 0.12f, 0.16f);
            OnMiniTurboReleased?.Invoke(earnedTier);
        }

        private void ApplyArcadeDrive(Vector3 slopeForward, Vector3 surfaceRight, float forwardSpeed, float lateralSpeed)
        {
            bool boosting = IsBoosting;
            float effectiveThrottle = (_hasDriver && !_controlsLocked) ? _throttleInput : 0f;
            if (boosting && !_controlsLocked && effectiveThrottle >= -0.1f)
            {
                effectiveThrottle = 1f;
            }

            float topFwd = maxForwardSpeed + (boosting ? _activeBoostExtraSpeed : 0f);
            float targetForwardSpeed = 0f;
            float rate = coastDeceleration;

            if (Mathf.Abs(effectiveThrottle) > 0.04f)
            {
                if (effectiveThrottle > 0f)
                {
                    targetForwardSpeed = effectiveThrottle * topFwd;
                    rate = forwardSpeed < -0.5f ? brakeDeceleration : (boosting ? acceleration * 1.55f : acceleration);
                }
                else
                {
                    targetForwardSpeed = effectiveThrottle * maxReverseSpeed;
                    rate = forwardSpeed > 0.5f ? brakeDeceleration : acceleration * 0.85f;
                }
            }
            else if (!_hasDriver || _controlsLocked)
            {
                rate = brakeDeceleration * 0.85f;
            }

            float newForward = Mathf.MoveTowards(forwardSpeed, targetForwardSpeed, rate * Time.fixedDeltaTime);

            // During drift, soften lateral grip slightly and introduce gentle outward slide for tactile Mario-Kart cornering
            float activeGrip = _isDrifting ? driftLateralGrip : lateralGrip;
            float targetLateral = _isDrifting ? (-_driftDirection * driftOutwardSlideSpeed) : 0f;
            float newLateral = Mathf.Lerp(lateralSpeed, targetLateral, Mathf.Clamp01(activeGrip * Time.fixedDeltaTime));

#if UNITY_6000_0_OR_NEWER
            Vector3 cur = _rb.linearVelocity;
            float normalSpeed = Vector3.Dot(cur, _groundNormal);
            Vector3 next = slopeForward * newForward + surfaceRight * newLateral + _groundNormal * normalSpeed;
            _rb.linearVelocity = next;
#else
            Vector3 cur = _rb.velocity;
            float normalSpeed = Vector3.Dot(cur, _groundNormal);
            Vector3 next = slopeForward * newForward + surfaceRight * newLateral + _groundNormal * normalSpeed;
            _rb.velocity = next;
#endif
        }

        private void ApplyArcadeSteering(float forwardSpeed)
        {
            if (!_hasDriver)
            {
                Vector3 av = _rb.angularVelocity;
                av.y = Mathf.Lerp(av.y, 0f, Time.fixedDeltaTime * 10f);
                _rb.angularVelocity = av;
                return;
            }

            float absSpeed = Mathf.Abs(forwardSpeed);
            float speedFactor = Mathf.Lerp(0.45f, 1.0f, Mathf.Clamp01(absSpeed / 4.2f));

            if (_isDrifting)
            {
                // Locked to _driftDirection: counter-steering opens a wide graceful arc (~20°/s),
                // neutral hugs sweeping corners (~48°/s), steering into the drift carves tight bends (~90°/s)!
                float sameDir = _steerInput * _driftDirection; // -1 (counter-steer) .. +1 (tighten)
                float degPerSec = sameDir >= 0f
                    ? Mathf.Lerp(driftTurnDegNeutral, driftTurnDegTighten, sameDir)
                    : Mathf.Lerp(driftTurnDegNeutral, driftTurnDegCounterSteer, -sameDir);

                float driftYawRad = (_driftDirection * degPerSec * speedFactor) * Mathf.Deg2Rad;
                Vector3 driftAv = _rb.angularVelocity;
                driftAv.y = Mathf.Lerp(driftAv.y, driftYawRad, Time.fixedDeltaTime * 12f);
                _rb.angularVelocity = driftAv;
                return;
            }

            if (Mathf.Abs(_steerInput) < 0.02f)
            {
                Vector3 av = _rb.angularVelocity;
                av.y = Mathf.Lerp(av.y, 0f, Time.fixedDeltaTime * 10f);
                _rb.angularVelocity = av;
                return;
            }

            float reverseSign = forwardSpeed < -0.35f ? -1f : 1f;
            float highSpeedTaper = Mathf.Lerp(1.0f, highSpeedSteerScale, Mathf.InverseLerp(12f, 25f, absSpeed));
            float yawRateRad = (_steerInput * reverseSign * turnRateDegPerSec * speedFactor * highSpeedTaper) * Mathf.Deg2Rad;

            Vector3 angVel = _rb.angularVelocity;
            angVel.y = Mathf.Lerp(angVel.y, yawRateRad, Time.fixedDeltaTime * 14f);
            _rb.angularVelocity = angVel;
        }

        private void ApplyUprightAndBankStabilization(float forwardSpeed)
        {
            float speedBankFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 5.5f);
            float reverseSign = forwardSpeed < -0.35f ? -1f : 1f;

            float targetBank;
            if (!_hasDriver || (!_isGrounded && _driftHopGraceTimer <= 0f))
            {
                targetBank = 0f;
            }
            else if (_isDrifting)
            {
                // Deep juicy 25°–30° inward drift lean (slightly modulated by tightening vs counter-steering!)
                float sameDir = _steerInput * _driftDirection;
                float leanDeg = Mathf.Clamp(driftBankAngleDeg + sameDir * 3.0f, 24f, 30f);
                targetBank = -_driftDirection * leanDeg;
            }
            else
            {
                targetBank = -_steerInput * reverseSign * maxBankAngleDeg * speedBankFactor;
            }

            _currentBankAngle = Mathf.Lerp(_currentBankAngle, targetBank, Time.fixedDeltaTime * (_isGrounded ? 9f : 6f));

            Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 1e-4f) flatForward = Vector3.forward;
            else flatForward.Normalize();

            float targetPitch = 0f;
            if (_isGrounded)
            {
                Vector3 slopeFwd = Vector3.ProjectOnPlane(flatForward, _groundNormal).normalized;
                float slopePitchDeg = -Mathf.Asin(Mathf.Clamp(slopeFwd.y, -1f, 1f)) * Mathf.Rad2Deg;
                // Keep main Rigidbody flat to road slope during boost — visual wheelie handles the nose lift safely!
                targetPitch = Mathf.Clamp(slopePitchDeg, -26f, 22f);
            }
            else
            {
#if UNITY_6000_0_OR_NEWER
                float vy = _rb.linearVelocity.y;
#else
                float vy = _rb.velocity.y;
#endif
                targetPitch = vy > 1.0f ? Mathf.Clamp(-vy * 1.4f, -10f, 0f) : 0f;
            }

            Quaternion uprightYaw = Quaternion.LookRotation(flatForward, Vector3.up);
            Quaternion targetRot = uprightYaw * Quaternion.Euler(targetPitch, 0f, _currentBankAngle);

            Quaternion delta = targetRot * Quaternion.Inverse(_rb.rotation);
            delta.ToAngleAxis(out float angleDeg, out Vector3 axis);
            if (angleDeg > 180f) angleDeg -= 360f;

            if (Mathf.Abs(angleDeg) > 0.05f && axis.sqrMagnitude > 1e-5f)
            {
                float springScale = _isGrounded ? 1.0f : 0.75f;
                Vector3 torqueWorld = axis.normalized * (angleDeg * Mathf.Deg2Rad * uprightSpring * springScale);
                Vector3 localAngVel = transform.InverseTransformDirection(_rb.angularVelocity);
                Vector3 dampLocal = new Vector3(localAngVel.x, 0f, localAngVel.z) * uprightDamper;
                Vector3 localTorque = transform.InverseTransformDirection(torqueWorld) - dampLocal;
                localTorque.y = 0f;
                _rb.AddRelativeTorque(localTorque, ForceMode.Force);
            }

            float maxTilt = _isGrounded ? maxAllowedTiltDeg : (_driftHopGraceTimer > 0f ? maxAllowedTiltDeg : 22f);
            float tiltAngle = Vector3.Angle(transform.up, _isGrounded ? _groundNormal : Vector3.up);
            if (tiltAngle > maxTilt)
            {
                Quaternion clampedRot = Quaternion.Slerp(_rb.rotation, targetRot, 0.45f);
                _rb.MoveRotation(clampedRot);
            }
        }

        private void CheckGround()
        {
            Vector3 frontProbe = transform.TransformPoint(new Vector3(0f, 0.42f, 0.56f));
            Vector3 midProbe = transform.TransformPoint(new Vector3(0f, 0.42f, 0.0f));
            Vector3 rearProbe = transform.TransformPoint(new Vector3(0f, 0.42f, -0.56f));

            bool hitFront = ProbeDown(frontProbe, 0.64f, out Vector3 nFront);
            bool hitMid = ProbeDown(midProbe, 0.64f, out Vector3 nMid);
            bool hitRear = ProbeDown(rearProbe, 0.64f, out Vector3 nRear);

            _isGrounded = hitFront || hitMid || hitRear;
            if (_isGrounded)
            {
                Vector3 sumNormal = Vector3.zero;
                if (hitFront) sumNormal += nFront;
                if (hitMid) sumNormal += nMid;
                if (hitRear) sumNormal += nRear;
                if (sumNormal.sqrMagnitude > 1e-4f)
                {
                    Vector3 targetNormal = sumNormal.normalized;
                    if (targetNormal.y < 0.45f) targetNormal = Vector3.up;
                    _groundNormal = Vector3.Slerp(_groundNormal, targetNormal, 0.55f).normalized;
                }
            }
            else
            {
                _groundNormal = Vector3.Slerp(_groundNormal, Vector3.up, 0.25f).normalized;
            }
        }

        private bool ProbeDown(Vector3 origin, float maxDist, out Vector3 hitNormal)
        {
            hitNormal = Vector3.up;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits, maxDist, groundLayers, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                Collider col = _groundHits[i].collider;
                if (col == null) continue;
                if (IsOwnOrRiderCollider(col)) continue;
                if (_groundHits[i].distance < bestDist)
                {
                    bestDist = _groundHits[i].distance;
                    hitNormal = _groundHits[i].normal;
                    found = true;
                }
            }
            return found;
        }

        private bool IsOwnOrRiderCollider(Collider col)
        {
            for (int i = 0; i < _ownColliders.Count; i++)
            {
                if (_ownColliders[i] == col) return true;
            }
            BikeRiderHandler riderHandler = GetComponent<BikeRiderHandler>();
            if (riderHandler != null && riderHandler.ContainsRiderCollider(col))
            {
                return true;
            }
            return false;
        }

        private void UpdateVisualSteeringAndWheels()
        {
            float visualSteerInput = _isDrifting
                ? Mathf.Clamp(_driftDirection * 0.65f + _steerInput * 0.45f, -1f, 1f)
                : _steerInput;
            float targetSteer = _hasDriver ? (visualSteerInput * maxHandlebarAngle) : 0f;
            _currentSteerAngle = Mathf.Lerp(_currentSteerAngle, targetSteer, Time.deltaTime * steerVisualSmooth);

            if (steeringPivot != null)
            {
                steeringPivot.localRotation = _steeringBaseLocalRot * Quaternion.AngleAxis(_currentSteerAngle, Vector3.forward);
            }

            // Kart steering: front wheel pivots steer ±30° around local Z (Blender up -> Unity Y) & steering wheel spins ±75°!
            if (IsKart)
            {
                float kartFrontWheelDeg = Mathf.Clamp(_currentSteerAngle, -30f, 30f);
                Quaternion frontSteerRot = Quaternion.AngleAxis(kartFrontWheelDeg, Vector3.forward);
                if (wheelFLPivot != null) wheelFLPivot.localRotation = _wheelFLPivotBaseRot * frontSteerRot;
                if (wheelFRPivot != null) wheelFRPivot.localRotation = _wheelFRPivotBaseRot * frontSteerRot;

                if (steeringWheelPivot != null)
                {
                    float wheelSpinDeg = Mathf.Clamp((_currentSteerAngle / Mathf.Max(1f, maxHandlebarAngle)) * 75f, -75f, 75f);
                    steeringWheelPivot.localRotation = _steeringWheelBaseRot * Quaternion.AngleAxis(-wheelSpinDeg, Vector3.forward);
                }
            }

            // Visually kick the rear tail outward during a drift (and snap back smoothly on release!)
            float targetYawKick = _isDrifting ? (_driftDirection * driftVisualYawKickDeg) : 0f;
            _currentDriftYawKick = Mathf.Lerp(_currentDriftYawKick, targetYawKick, Time.deltaTime * 10f);

            // Safe visual wheelie (MiniBike only) OR subtle rear acceleration squat/vibration (Kart)!
            UpdateVisualWheelie();

            if (visualModelRoot != null)
            {
                Quaternion driftYawRot = Quaternion.AngleAxis(_currentDriftYawKick, Vector3.up);
                Quaternion wheeliePitchRot = Quaternion.AngleAxis(-_currentWheelieAngle, Vector3.right);
                Quaternion combinedDelta = driftYawRot * wheeliePitchRot;

                Vector3 pivotOffset = _visualBaseLocalPos - _rearWheelPivotLocal;
                visualModelRoot.localPosition = _rearWheelPivotLocal + combinedDelta * pivotOffset;
                visualModelRoot.localRotation = combinedDelta * _visualBaseLocalRot;
            }

            // Spin all wheels around local X proportional to real forward velocity
            float angularDegPerSec = (CurrentForwardSpeed / Mathf.Max(0.08f, wheelRadius)) * Mathf.Rad2Deg;
            _wheelSpinAngle = (_wheelSpinAngle + angularDegPerSec * Time.deltaTime) % 360f;
            Quaternion spinRot = Quaternion.Euler(_wheelSpinAngle, 0f, 0f);

            if (wheelFront != null) wheelFront.localRotation = spinRot;
            if (wheelRear != null) wheelRear.localRotation = spinRot;
            if (wheelFL != null) wheelFL.localRotation = spinRot;
            if (wheelFR != null) wheelFR.localRotation = spinRot;
            if (wheelRL != null) wheelRL.localRotation = spinRot;
            if (wheelRR != null) wheelRR.localRotation = spinRot;
        }

        private void UpdateVisualWheelie()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            bool boostGrounded = IsBoosting && _isGrounded;

            // Kart does NOT pop a full wheelie — instead gives a subtle planted rear squat (-3.5 deg) & lively engine buzz!
            if (IsKart)
            {
                float targetSquat = boostGrounded ? (3.4f + Mathf.Sin(Time.time * 28f) * 0.65f) : 0f;
                _currentWheelieAngle = Mathf.Lerp(_currentWheelieAngle, targetSquat, 1f - Mathf.Exp(-14f * dt));
                _wheelieAngularVel = 0f;
                _wasWheelieActive = false;
                return;
            }

            if (boostGrounded)
            {
                float targetDeg = _activeBoostTier >= 3
                    ? wheelieAngleTier3Deg
                    : (_activeBoostTier == 1 ? wheelieAngleTier1Deg : wheelieAngleTier2Deg);
                // Subtle energetic engine flutter while holding the wheelie
                targetDeg += Mathf.Sin(Time.time * 22f) * 0.9f;

                // Fast snappy rise (~0.15s) right as boost kicks in
                _currentWheelieAngle = Mathf.Lerp(_currentWheelieAngle, targetDeg, 1f - Mathf.Exp(-wheelieRiseSpeed * dt));
                _wheelieAngularVel = 0f;
                _wasWheelieActive = true;
            }
            else
            {
                // On boost end, give a light downward kick so the front wheel lands with a tactile fork-spring bounce!
                if (_wasWheelieActive)
                {
                    _wheelieAngularVel = Mathf.Min(_wheelieAngularVel, -38f);
                    _wasWheelieActive = false;
                }

                // Spring-damper back to 0° allowing a small -3.0° fork compression dip on touchdown
                float springAccel = -_currentWheelieAngle * wheelieDropSpring - _wheelieAngularVel * wheelieDropDamper;
                _wheelieAngularVel += springAccel * dt;
                _currentWheelieAngle = Mathf.Clamp(_currentWheelieAngle + _wheelieAngularVel * dt, -3.5f, 28f);

                if (Mathf.Abs(_currentWheelieAngle) < 0.05f && Mathf.Abs(_wheelieAngularVel) < 0.25f)
                {
                    _currentWheelieAngle = 0f;
                    _wheelieAngularVel = 0f;
                }
            }
        }

        private void UpdateExhaustParticles()
        {
            UpdateSingleSmokeSystem(exhaustSmokeVfx);
            UpdateSingleSmokeSystem(exhaustSmokeVfxRight);
            UpdateSingleBoostSystem(exhaustBoostVfx);
            UpdateSingleBoostSystem(exhaustBoostVfxRight);
        }

        private void UpdateSingleSmokeSystem(ParticleSystem ps)
        {
            if (ps == null) return;
            var emission = ps.emission;
            bool accelerating = _hasDriver && (Mathf.Abs(_throttleInput) > 0.1f || Mathf.Abs(CurrentForwardSpeed) > 1.2f);
            emission.rateOverTime = IsBoosting ? 46f : (_isDrifting ? 28f : (accelerating ? 20f : (_hasDriver ? 5f : 0f)));
            if (_hasDriver && !ps.isPlaying) ps.Play();
            else if (!_hasDriver && ps.isPlaying && ps.particleCount == 0) ps.Stop();
        }

        private void UpdateSingleBoostSystem(ParticleSystem ps)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.rateOverTime = IsBoosting ? 72f : 0f;
            if (IsBoosting)
            {
                var main = ps.main;
                if (_activeBoostTier == 3)
                    main.startColor = new ParticleSystem.MinMaxGradient(DriftColorTier3Purple, new Color(1.0f, 0.55f, 1.0f, 1f));
                else if (_activeBoostTier == 1)
                    main.startColor = new ParticleSystem.MinMaxGradient(DriftColorTier1Blue, new Color(0.75f, 0.96f, 1.0f, 1f));
                else
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.86f, 0.25f, 1f), new Color(1.0f, 0.40f, 0.08f, 1f));

                if (!ps.isPlaying) ps.Play();
            }
            else if (ps.isPlaying)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        private void UpdateDriftSparksParticles()
        {
            UpdateSingleDriftSparks(driftSparksVfx);
            UpdateSingleDriftSparks(driftSparksVfxRight);
        }

        private void UpdateSingleDriftSparks(ParticleSystem ps)
        {
            if (ps == null) return;

            bool emitSparks = _hasDriver && _isDrifting && (_isGrounded || _driftHopGraceTimer > 0f);
            var emission = ps.emission;

            if (emitSparks)
            {
                Color tierColor = GetDriftTierColor(_driftTier);
                var main = ps.main;
                main.startColor = new ParticleSystem.MinMaxGradient(tierColor, Color.Lerp(tierColor, Color.white, 0.45f));
                main.startSize = _driftTier >= 3
                    ? new ParticleSystem.MinMaxCurve(0.14f, 0.28f)
                    : (_driftTier == 2
                        ? new ParticleSystem.MinMaxCurve(0.11f, 0.22f)
                        : (_driftTier == 1
                            ? new ParticleSystem.MinMaxCurve(0.09f, 0.18f)
                            : new ParticleSystem.MinMaxCurve(0.06f, 0.12f)));

                emission.rateOverTime = _driftTier >= 3 ? 110f : (_driftTier == 2 ? 75f : (_driftTier == 1 ? 50f : 26f));

                if (!ps.isPlaying) ps.Play();
            }
            else
            {
                emission.rateOverTime = 0f;
                if (ps.isPlaying)
                {
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            float impactSpeed = collision.relativeVelocity.magnitude;
            if (collision.contactCount > 0)
            {
                Vector3 hitNormal = collision.GetContact(0).normal;

                // Cancel drift WITHOUT boost on heavy frontal wall hit!
                if (_isDrifting && impactSpeed > 5.0f && Mathf.Abs(hitNormal.y) < 0.55f &&
                    Vector3.Dot(-hitNormal, transform.forward) > 0.50f)
                {
                    EndDrift(releaseMiniTurbo: false);
                }

                if (impactSpeed > 2.4f && Time.time >= _nextBumpSfxAt)
                {
                    if (Mathf.Abs(hitNormal.y) < 0.72f || impactSpeed > 5.5f)
                    {
                        _nextBumpSfxAt = Time.time + 0.22f;
                        float strength = Mathf.Clamp01((impactSpeed - 2.2f) / 10f);
                        AudioManager.Instance?.PlayBikeBump(collision.GetContact(0).point, strength);
                        if (_hasDriver && strength > 0.25f)
                        {
                            InputRebindManager.Instance?.TriggerRumble(0.38f * strength, 0.22f * strength, 0.10f);
                        }
                    }
                }
            }

            if (collision.rigidbody == null || collision.rigidbody.isKinematic) return;
            if (Mathf.Abs(CurrentForwardSpeed) < 1.2f) return;

            GrabbableObject grabbable = collision.collider.GetComponentInParent<GrabbableObject>();
            if (grabbable == null || grabbable.IsCurrentlyGrabbed) return;

            Vector3 pushDir = (collision.transform.position - transform.position);
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 1e-4f) pushDir = transform.forward;
            else pushDir.Normalize();

            float speedFactor = Mathf.Clamp(Mathf.Abs(CurrentForwardSpeed) * 0.55f, 1.5f, 8.5f);
            Vector3 impulse = (pushDir * speedFactor * propBumpMultiplier) + Vector3.up * propBumpUpward;
            collision.rigidbody.AddForce(impulse, ForceMode.VelocityChange);
        }

        private static Transform FindChildByName(Transform root, string exactName)
        {
            foreach (Transform tf in root.GetComponentsInChildren<Transform>(true))
            {
                if (tf.name == exactName) return tf;
            }
            return null;
        }
    }
}
