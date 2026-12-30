using Unity.Netcode;
using UnityEngine;
using PlushWorld.Audio;
using PlushWorld.Input;
using PlushWorld.Lobby;
using PlushWorld.Ragdoll;

namespace PlushWorld.Maps
{
    /// <summary>
    /// Gameplay controller for the giant 2-axis arcade claw (`Claw_Gantry_XY_Giant`)
    /// inside "A Máquina de Garra" (`Map_TheClawMachine`).
    ///
    /// Hierarchy:
    ///   Claw_Gantry_XY_Giant
    ///     └── Gantry_Bridge_Y (slides along arena depth / Unity Z)
    ///           └── Gantry_Trolley_X (slides along arena width / Unity X)
    ///                 ├── Claw_Cable (top pivot; scales along cable length axis)
    ///                 └── Claw_Head_Giant (kinematic RB; moves vertically)
    ///                       ├── Anchor_ClawLaserOrigin (raycasts floor laser reticle)
    ///                       └── Claw_Prong_1 / 2 / 3 (hinged prongs open/close)
    ///
    /// Loop: Chasing (3-5s) -> Telegraph (0.8s flash + beep) -> Dropping ->
    ///       Grabbing -> Lifting -> Carrying (to Prize Drop; player can wiggle/jump
    ///       to break free!) -> Releasing -> Chasing.
    /// </summary>
    public class ClawMachineController : MonoBehaviour
    {
        public enum ClawState
        {
            Idle,
            Chasing,
            Telegraph,
            Dropping,
            Grabbing,
            Lifting,
            Carrying,
            Releasing
        }

        [Header("Gantry & Claw Hierarchy")]
        [SerializeField] private Transform gantryRoot;
        [SerializeField] private Transform gantryBridgeY;
        [SerializeField] private Transform gantryTrolleyX;
        [SerializeField] private Transform clawCable;
        [SerializeField] private Transform clawHeadGiant;
        [SerializeField] private Transform anchorLaserOrigin;
        [SerializeField] private Transform[] clawProngs = new Transform[3];

        [Header("Floor Laser Reticle")]
        [SerializeField] private Transform laserReticleTransform;
        [SerializeField] private Renderer laserReticleRenderer;
        [SerializeField] private Transform laserBeamTransform;
        [SerializeField] private Renderer laserBeamRenderer;
        [SerializeField] private LayerMask laserRaycastMask = ~0;

        [Header("Arena Limits & Prize Drop")]
        [SerializeField] private Vector2 arenaMinXZ = new Vector2(-8.2f, -7.2f);
        [SerializeField] private Vector2 arenaMaxXZ = new Vector2(8.2f, 7.2f);
        [SerializeField] private Vector3 prizeDropWorldPos = new Vector3(-6.43f, 0f, 6.0f);
        [SerializeField] private float restCableLength = 1.25f;
        [SerializeField] private float baseCableMeshLength = 1.25f;
        [SerializeField] private float cableTopLocalZ = -0.48f;
        [SerializeField] private float grabHeadWorldY = 2.40f;
        [SerializeField] private float grabRadius = 1.95f;

        [Header("Cycle Timings & Speeds")]
        [SerializeField] private float idleCooldownDuration = 2.5f;
        [SerializeField] private float minChaseDuration = 2.0f;
        [SerializeField] private float maxChaseDuration = 3.5f;
        [SerializeField] private float lockOnDistanceXZ = 0.50f;
        [SerializeField] private float telegraphDuration = 1.2f;
        [SerializeField] private float chaseSpeed = 3.0f;
        [SerializeField] private float carrySpeed = 3.2f;
        [SerializeField] private float dropSpeed = 6.5f;
        [SerializeField] private float liftSpeed = 4.5f;
        [SerializeField] private float grabCloseHoldDuration = 0.40f;
        [SerializeField] private float maxCarryDuration = 6.0f;
        [SerializeField] private float dropArrivalRadius = 0.65f;
        [SerializeField] private float releaseHoldDuration = 0.65f;
        [SerializeField] private float releaseDownwardPush = 2.4f;

        [Header("Prong Angles (Degrees)")]
        [SerializeField] private float prongOpenAngle = 26f;
        [SerializeField] private float prongClosedAngle = -14f;

        [Header("Player Escape Struggle")]
        [SerializeField] private float struggleEscapeThreshold = 1.0f;
        [SerializeField] private float struggleMoveGain = 0.45f;
        [SerializeField] private float struggleJumpGain = 0.22f; // ~5 jump presses breaks free cleanly!
        [SerializeField] private float struggleDecayPerSec = 0.08f;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private ClawState _state = ClawState.Idle;
        private float _stateTimer;
        private float _chaseElapsed;
        private float _currentCableLength;
        private float _currentProngAngle;
        private float _targetProngAngle;

        private Vector3 _targetXZ;
        private Transform _chasedTarget;
        private Vector3[] _prongHingeAxes = new Vector3[3];
        private Quaternion[] _prongRestRotations = new Quaternion[3];

        private Rigidbody _clawHeadRb;
        private Rigidbody _grabbedRb;
        private ActiveRagdollController _grabbedPlayer;
        private PlushInputHandler _grabbedInput;
        private GrabbableObject _grabbedProp;
        private FallDamage _grabbedFallDamage;
        private ConfigurableJoint _grabJoint;

        private float _struggleMeter;
        private Vector2 _lastStruggleMove;
        private float _jumpCooldown;

        private AudioSource _audio;
        private AudioSource _moveLoopAudio;
        private AudioClip _telegraphBeepClip;
        private AudioClip _clunkClip;
        private float _nextBeepAt;
        private bool _telegraphSfxPlayed;

        private Material _reticleRuntimeMat;
        private Material _beamRuntimeMat;

        public ClawState CurrentState => _state;
        public bool HasGrabbedTarget => _grabbedRb != null;

        private bool CanSimulate =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        public void ConfigureReferences(
            Transform root,
            Transform bridgeY,
            Transform trolleyX,
            Transform cable,
            Transform head,
            Transform laserOrigin,
            Transform[] prongs,
            Transform reticle,
            Renderer reticleRenderer,
            Transform beam,
            Renderer beamRenderer,
            Vector3 dropPos,
            LayerMask floorMask)
        {
            gantryRoot = root;
            gantryBridgeY = bridgeY;
            gantryTrolleyX = trolleyX;
            clawCable = cable;
            clawHeadGiant = head;
            anchorLaserOrigin = laserOrigin;
            clawProngs = prongs;
            laserReticleTransform = reticle;
            laserReticleRenderer = reticleRenderer;
            laserBeamTransform = beam;
            laserBeamRenderer = beamRenderer;
            prizeDropWorldPos = dropPos;
            laserRaycastMask = floorMask;
        }

        private void Awake()
        {
            if (gantryRoot == null) gantryRoot = transform;
            _currentCableLength = restCableLength;
            _currentProngAngle = prongOpenAngle;
            _targetProngAngle = prongOpenAngle;

            CacheProngHingeAxes();

            if (clawHeadGiant != null)
            {
                _clawHeadRb = clawHeadGiant.GetComponent<Rigidbody>();
                if (_clawHeadRb == null) _clawHeadRb = clawHeadGiant.gameObject.AddComponent<Rigidbody>();
                _clawHeadRb.isKinematic = true;
                _clawHeadRb.useGravity = false;
                _clawHeadRb.interpolation = RigidbodyInterpolation.Interpolate;
            }

            if (laserReticleRenderer != null) _reticleRuntimeMat = laserReticleRenderer.material;
            if (laserBeamRenderer != null) _beamRuntimeMat = laserBeamRenderer.material;

            _audio = GetComponent<AudioSource>();
            if (_audio == null) _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0.35f;
            _telegraphBeepClip = CreateToneClip("ClawTelegraphBeep", 0.08f, 920f);
            _clunkClip = CreateToneClip("ClawMechanicalClunk", 0.14f, 155f);

            GameObject loopHost = clawHeadGiant != null ? clawHeadGiant.gameObject : gameObject;
            _moveLoopAudio = loopHost.AddComponent<AudioSource>();
            _moveLoopAudio.playOnAwake = false;
            _moveLoopAudio.loop = true;
            _moveLoopAudio.spatialBlend = 1.0f;
            _moveLoopAudio.rolloffMode = AudioRolloffMode.Logarithmic;
            _moveLoopAudio.minDistance = 4f;
            _moveLoopAudio.maxDistance = 45f;
            _moveLoopAudio.volume = 0f;

            EnterIdle(1.4f);
        }

        private void OnDestroy()
        {
            ReleaseGrabbedTarget(armFallDamage: false);
            if (_reticleRuntimeMat != null) Destroy(_reticleRuntimeMat);
            if (_beamRuntimeMat != null) Destroy(_beamRuntimeMat);
        }

        private void CacheProngHingeAxes()
        {
            if (clawProngs == null) return;
            _prongHingeAxes = new Vector3[clawProngs.Length];
            _prongRestRotations = new Quaternion[clawProngs.Length];

            for (int i = 0; i < clawProngs.Length; i++)
            {
                Transform p = clawProngs[i];
                if (p == null) continue;
                _prongRestRotations[i] = p.localRotation;

                // In Claw_Head_Giant local space (Blender Z-up mapped to local +Z):
                // Prong hinge sits at radial (lx, ly, -0.58) and hangs along local -Z.
                // Cross(radial, Vector3.forward) gives the exact horizontal tangent axis
                // where +angle opens the prong outward and -angle closes it inward!
                Vector3 radial = new Vector3(p.localPosition.x, p.localPosition.y, 0f);
                if (radial.sqrMagnitude > 1e-4f)
                {
                    _prongHingeAxes[i] = Vector3.Cross(radial.normalized, Vector3.forward).normalized;
                }
                else
                {
                    _prongHingeAxes[i] = Vector3.right;
                }
            }
        }

        private void FixedUpdate()
        {
            if (!CanSimulate) return;

            float dt = Time.fixedDeltaTime;
            switch (_state)
            {
                case ClawState.Idle:
                    UpdateIdle(dt);
                    break;
                case ClawState.Chasing:
                    UpdateChasing(dt);
                    break;
                case ClawState.Telegraph:
                    UpdateTelegraph(dt);
                    break;
                case ClawState.Dropping:
                    UpdateDropping(dt);
                    break;
                case ClawState.Grabbing:
                    UpdateGrabbing(dt);
                    break;
                case ClawState.Lifting:
                    UpdateLifting(dt);
                    break;
                case ClawState.Carrying:
                    UpdateCarrying(dt);
                    break;
                case ClawState.Releasing:
                    UpdateReleasing(dt);
                    break;
            }

            ApplyCableAndHeadLocal();
            AnimateProngs(dt);
        }

        private void LateUpdate()
        {
            UpdateFloorLaserReticle();
            UpdateClawMoveLoopAudio();
        }

        private void UpdateClawMoveLoopAudio()
        {
            if (_moveLoopAudio == null) return;
            AudioManager am = AudioManager.Instance;
            if (_moveLoopAudio.clip == null && am != null && am.Catalog != null)
            {
                _moveLoopAudio.clip = am.Catalog.clawMoveLoop;
            }
            if (_moveLoopAudio.clip == null) return;

            bool moving = _state == ClawState.Chasing || _state == ClawState.Lifting || _state == ClawState.Carrying;
            float sfxScale = am != null ? am.EffectiveSfxVolume : 0.85f;
            float targetVol = moving ? (0.42f * sfxScale) : 0f;

            if (moving && !_moveLoopAudio.isPlaying) _moveLoopAudio.Play();
            _moveLoopAudio.volume = Mathf.Lerp(_moveLoopAudio.volume, targetVol, Time.deltaTime * 6f);
            _moveLoopAudio.pitch = _state == ClawState.Carrying ? 1.12f : (_state == ClawState.Lifting ? 0.94f : 1.0f);
            if (!moving && _moveLoopAudio.isPlaying && _moveLoopAudio.volume < 0.01f)
            {
                _moveLoopAudio.Stop();
            }
        }

        // -------------------------------------------------------------------
        // State Machine
        // -------------------------------------------------------------------

        private void EnterIdle(float duration = -1f)
        {
            _state = ClawState.Idle;
            _stateTimer = duration > 0f ? duration : idleCooldownDuration;
            _targetProngAngle = prongOpenAngle;
            _chasedTarget = null;
        }

        private void UpdateIdle(float dt)
        {
            // Rest cleanly at top with open prongs — zero gantry motion during cooldown!
            _currentCableLength = Mathf.MoveTowards(_currentCableLength, restCableLength, liftSpeed * dt);
            _targetProngAngle = prongOpenAngle;
            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                EnterChasing();
            }
        }

        private void EnterChasing()
        {
            _state = ClawState.Chasing;
            _stateTimer = Random.Range(minChaseDuration, maxChaseDuration);
            _chaseElapsed = 0f;
            _targetProngAngle = prongOpenAngle;
            PickChaseTarget();
        }

        private void UpdateChasing(float dt)
        {
            _currentCableLength = Mathf.MoveTowards(_currentCableLength, restCableLength, liftSpeed * dt);
            _chaseElapsed += dt;

            if (_chasedTarget != null)
            {
                Vector3 tp = _chasedTarget.position;
                if (tp.y > -0.8f)
                {
                    _targetXZ = ClampToArena(tp);
                }
                else
                {
                    PickChaseTarget();
                }
            }

            MoveGantryTowardWorldXZ(_targetXZ, chaseSpeed, dt);

            Vector3 cur = GetGantryWorldXZ();
            float horizDist = Vector2.Distance(new Vector2(cur.x, cur.z), new Vector2(_targetXZ.x, _targetXZ.z));

            _stateTimer -= dt;
            // Lock on as soon as we're directly above the target (after brief travel) OR max chase duration expires!
            bool lockedDirectlyAbove = _chaseElapsed >= 0.75f && horizDist <= lockOnDistanceXZ;
            if (_stateTimer <= 0f || lockedDirectlyAbove)
            {
                // Freeze XZ completely during Telegraph!
                _targetXZ = cur;
                _state = ClawState.Telegraph;
                _stateTimer = telegraphDuration;
                _nextBeepAt = 0f;
                _telegraphSfxPlayed = false;
            }
        }

        private void UpdateTelegraph(float dt)
        {
            // Completely stationary in XZ for telegraphDuration (1.2s) so players have fair time to dodge!
            _targetProngAngle = prongOpenAngle + 6f;
            _stateTimer -= dt;

            if (!_telegraphSfxPlayed)
            {
                _telegraphSfxPlayed = true;
                Vector3 headPos = clawHeadGiant != null ? clawHeadGiant.position : transform.position;
                if (AudioManager.Instance != null && AudioManager.Instance.Catalog != null && AudioManager.Instance.Catalog.clawTelegraph != null)
                {
                    AudioManager.Instance.PlayClawTelegraph(headPos);
                }
                else if (_audio != null && _telegraphBeepClip != null)
                {
                    _audio.PlayOneShot(_telegraphBeepClip, 0.50f);
                }
            }

            if (_stateTimer <= 0f)
            {
                _state = ClawState.Dropping;
                Vector3 headPos = clawHeadGiant != null ? clawHeadGiant.position : transform.position;
                AudioManager.Instance?.PlayClawDropGrab(headPos);
            }
        }

        private void UpdateDropping(float dt)
        {
            _targetProngAngle = prongOpenAngle + 8f;

            float cableTopWorldY = clawCable != null ? clawCable.position.y : (gantryRoot.position.y - 0.48f);
            float maxDropLength = Mathf.Max(restCableLength, cableTopWorldY - grabHeadWorldY);
            _currentCableLength = Mathf.MoveTowards(_currentCableLength, maxDropLength, dropSpeed * dt);

            if (_currentCableLength >= maxDropLength - 0.04f)
            {
                _state = ClawState.Grabbing;
                _stateTimer = grabCloseHoldDuration;
                _targetProngAngle = prongClosedAngle;
                TryCaptureTarget();
            }
        }

        private void UpdateGrabbing(float dt)
        {
            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                _state = ClawState.Lifting;
            }
        }

        private void UpdateLifting(float dt)
        {
            _currentCableLength = Mathf.MoveTowards(_currentCableLength, restCableLength, liftSpeed * dt);
            CheckPlayerEscapeStruggle(dt);

            if (_currentCableLength <= restCableLength + 0.04f)
            {
                if (_grabbedRb != null)
                {
                    _state = ClawState.Carrying;
                    _stateTimer = maxCarryDuration;
                }
                else
                {
                    // Missed grab -> rest cleanly for 2.5s cooldown!
                    EnterIdle();
                }
            }
        }

        private void UpdateCarrying(float dt)
        {
            if (_grabbedRb == null)
            {
                EnterIdle();
                return;
            }

            CheckPlayerEscapeStruggle(dt);
            if (_grabbedRb == null)
            {
                _state = ClawState.Releasing;
                _stateTimer = 0.50f;
                _targetProngAngle = prongOpenAngle + 14f;
                return;
            }

            MoveGantryTowardWorldXZ(prizeDropWorldPos, carrySpeed, dt);
            _stateTimer -= dt;

            Vector3 cur = GetGantryWorldXZ();
            float dist = Vector2.Distance(new Vector2(cur.x, cur.z), new Vector2(prizeDropWorldPos.x, prizeDropWorldPos.z));
            if (dist <= dropArrivalRadius || _stateTimer <= 0f)
            {
                // GUARANTEED RELEASE over Prize_Drop_Chute (or 6s safety timeout)!
                ReleaseGrabbedTarget(armFallDamage: true, pushDownIntoChute: true);
                _state = ClawState.Releasing;
                _stateTimer = releaseHoldDuration;
                _targetProngAngle = prongOpenAngle + 14f;
                PlayClunk(0.85f);
            }
        }

        private void UpdateReleasing(float dt)
        {
            // Safety guard: ensure nothing can remain attached during Releasing
            if (_grabbedRb != null || _grabJoint != null)
            {
                ReleaseGrabbedTarget(armFallDamage: true, pushDownIntoChute: true);
            }

            _targetProngAngle = prongOpenAngle + 10f;
            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                EnterIdle();
            }
        }

        // -------------------------------------------------------------------
        // Target Selection, Capture, & Player Escape Wiggle
        // -------------------------------------------------------------------

        private void PickChaseTarget()
        {
            _chasedTarget = null;
            Vector3 cur = GetGantryWorldXZ();
            ActiveRagdollController[] players = FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None);

            float bestDist = float.MaxValue;
            ActiveRagdollController nearest = null;
            for (int i = 0; i < players.Length; i++)
            {
                ActiveRagdollController p = players[i];
                if (p == null || p.HipsRb == null) continue;
                Vector3 pos = p.HipsRb.position;
                if (pos.y < -0.8f) continue;

                // Skip players already falling deep in the pit
                float d = Vector2.Distance(new Vector2(cur.x, cur.z), new Vector2(pos.x, pos.z));
                if (d < bestDist)
                {
                    bestDist = d;
                    nearest = p;
                }
            }

            if (nearest != null && nearest.HipsRb != null)
            {
                _chasedTarget = nearest.HipsRb.transform;
                _targetXZ = ClampToArena(nearest.HipsRb.position);
                return;
            }

            // Fallback: random point inside safe arena bounds (away from Prize Drop pit)
            for (int attempt = 0; attempt < 6; attempt++)
            {
                Vector3 cand = new Vector3(
                    Random.Range(arenaMinXZ.x + 1.0f, arenaMaxXZ.x - 1.0f),
                    0f,
                    Random.Range(arenaMinXZ.y + 1.0f, arenaMaxXZ.y - 1.0f));
                if (Vector2.Distance(new Vector2(cand.x, cand.z), new Vector2(prizeDropWorldPos.x, prizeDropWorldPos.z)) > 3.2f)
                {
                    _targetXZ = cand;
                    return;
                }
            }
            _targetXZ = Vector3.zero;
        }

        private void TryCaptureTarget()
        {
            Vector3 basketCenter = anchorLaserOrigin != null
                ? anchorLaserOrigin.position + Vector3.down * 0.72f
                : (clawHeadGiant != null ? clawHeadGiant.position + Vector3.down * 1.45f : transform.position);

            // 1. Prioritize ActiveRagdoll players inside the claw basket
            ActiveRagdollController[] players = FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None);
            ActiveRagdollController bestPlayer = null;
            float bestPlayerDist = grabRadius;

            for (int i = 0; i < players.Length; i++)
            {
                ActiveRagdollController p = players[i];
                if (p == null || p.HipsRb == null) continue;
                Vector3 pos = p.HipsRb.position;
                if (pos.y < -0.5f) continue;

                float horiz = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(basketCenter.x, basketCenter.z));
                float vert = Mathf.Abs(pos.y - basketCenter.y);
                if (horiz < bestPlayerDist && vert < 2.1f)
                {
                    bestPlayerDist = horiz;
                    bestPlayer = p;
                }
            }

            if (bestPlayer != null && _clawHeadRb != null)
            {
                AttachRigidbody(bestPlayer.HipsRb, bestPlayer, null);
                PlayClunk(1.20f);
                return;
            }

            // 2. Otherwise grab a nearby GrabbableObject prop (coin, box, plushie, foam cube)
            GrabbableObject[] props = FindObjectsByType<GrabbableObject>(FindObjectsSortMode.None);
            GrabbableObject bestProp = null;
            float bestPropDist = grabRadius * 0.92f;

            for (int i = 0; i < props.Length; i++)
            {
                GrabbableObject g = props[i];
                if (g == null || g.Rb == null || g.Rb.isKinematic || g.IsCurrentlyGrabbed) continue;
                Vector3 pos = g.Rb.worldCenterOfMass;
                if (pos.y < -0.5f) continue;

                float horiz = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(basketCenter.x, basketCenter.z));
                float vert = Mathf.Abs(pos.y - basketCenter.y);
                if (horiz < bestPropDist && vert < 1.8f)
                {
                    bestPropDist = horiz;
                    bestProp = g;
                }
            }

            if (bestProp != null && _clawHeadRb != null)
            {
                AttachRigidbody(bestProp.Rb, null, bestProp);
                PlayClunk(1.05f);
                return;
            }

            PlayClunk(0.72f);
        }

        private void AttachRigidbody(Rigidbody targetRb, ActiveRagdollController player, GrabbableObject prop)
        {
            ReleaseGrabbedTarget(armFallDamage: false);

            _grabbedRb = targetRb;
            _grabbedPlayer = player;
            _grabbedInput = player != null ? player.GetComponent<PlushInputHandler>() : null;
            _grabbedProp = prop;
            _struggleMeter = 0f;
            _lastStruggleMove = Vector2.zero;
            _jumpCooldown = 0f;

            if (_grabbedProp != null)
            {
                _grabbedProp.SetGrabbedState(true, clawHeadGiant);
            }

            if (_grabbedPlayer != null)
            {
                _grabbedFallDamage = _grabbedPlayer.GetComponent<FallDamage>();
                if (_grabbedFallDamage == null) _grabbedFallDamage = _grabbedPlayer.gameObject.AddComponent<FallDamage>();
            }

            _grabJoint = targetRb.gameObject.AddComponent<ConfigurableJoint>();
            _grabJoint.connectedBody = _clawHeadRb;
            _grabJoint.autoConfigureConnectedAnchor = false;
            _grabJoint.anchor = Vector3.zero;
            // In Claw_Head_Giant local space (local -Z is world DOWN): -1.45 sits snugly inside the 3 closed prongs!
            _grabJoint.connectedAnchor = new Vector3(0f, 0f, -1.45f);

            _grabJoint.xMotion = ConfigurableJointMotion.Limited;
            _grabJoint.yMotion = ConfigurableJointMotion.Limited;
            _grabJoint.zMotion = ConfigurableJointMotion.Limited;

            SoftJointLimit limit = new SoftJointLimit { limit = 0.14f, bounciness = 0f };
            _grabJoint.linearLimit = limit;

            JointDrive drive = new JointDrive
            {
                positionSpring = 1400f,
                positionDamper = 90f,
                maximumForce = 2800f
            };
            _grabJoint.xDrive = drive;
            _grabJoint.yDrive = drive;
            _grabJoint.zDrive = drive;
            _grabJoint.angularXMotion = ConfigurableJointMotion.Free;
            _grabJoint.angularYMotion = ConfigurableJointMotion.Free;
            _grabJoint.angularZMotion = ConfigurableJointMotion.Free;
        }

        private void CheckPlayerEscapeStruggle(float dt)
        {
            if (_grabbedPlayer == null || _grabbedRb == null) return;

            _jumpCooldown = Mathf.Max(0f, _jumpCooldown - dt);
            _struggleMeter = Mathf.Max(0f, _struggleMeter - struggleDecayPerSec * dt);

            if (_grabbedInput != null)
            {
                Vector2 move = _grabbedInput.MoveInput;
                float deltaMove = (move - _lastStruggleMove).magnitude;
                if (deltaMove > 0.35f)
                {
                    _struggleMeter += struggleMoveGain * Mathf.Clamp01(deltaMove) * dt * 6f;
                    // Apply playful physical wiggle impulse while dangling in the claw
                    _grabbedRb.AddForce(new Vector3(move.x, 0.25f, move.y) * 90f, ForceMode.Impulse);
                }
                _lastStruggleMove = move;

                if (_grabbedInput.IsSprinting && _jumpCooldown <= 0f)
                {
                    _struggleMeter += struggleJumpGain * 0.5f;
                    _jumpCooldown = 0.35f;
                }
            }

            bool jumpPressed =
                (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame) ||
                (UnityEngine.InputSystem.Gamepad.current != null && UnityEngine.InputSystem.Gamepad.current.buttonSouth.wasPressedThisFrame);

            if (jumpPressed && _jumpCooldown <= 0f)
            {
                _struggleMeter += struggleJumpGain;
                _jumpCooldown = 0.22f;
                _grabbedRb.AddForce(Vector3.up * 110f + Random.insideUnitSphere * 45f, ForceMode.Impulse);
            }

            if (_struggleMeter >= struggleEscapeThreshold)
            {
                Rigidbody escapedRb = _grabbedRb;
                ReleaseGrabbedTarget(armFallDamage: false, pushDownIntoChute: false);
                if (escapedRb != null)
                {
                    escapedRb.AddForce(Vector3.up * 5.0f + Random.insideUnitSphere * 3.0f, ForceMode.VelocityChange);
                }
                PlayClunk(1.45f);
            }
        }

        private void ReleaseGrabbedTarget(bool armFallDamage, bool pushDownIntoChute = false)
        {
            Rigidbody releasedRb = _grabbedRb;

            // Immediately decouple & unlock the joint on the SAME physics tick before Destroy()
            if (_grabJoint != null)
            {
                _grabJoint.connectedBody = null;
                _grabJoint.xMotion = ConfigurableJointMotion.Free;
                _grabJoint.yMotion = ConfigurableJointMotion.Free;
                _grabJoint.zMotion = ConfigurableJointMotion.Free;
                _grabJoint.xDrive = default;
                _grabJoint.yDrive = default;
                _grabJoint.zDrive = default;
                Destroy(_grabJoint);
                _grabJoint = null;
            }

            // Safety sweep: destroy any stray ConfigurableJoint still pointing to _clawHeadRb
            if (releasedRb != null && _clawHeadRb != null)
            {
                ConfigurableJoint[] joints = releasedRb.GetComponents<ConfigurableJoint>();
                for (int i = 0; i < joints.Length; i++)
                {
                    if (joints[i] != null && joints[i].connectedBody == _clawHeadRb)
                    {
                        joints[i].connectedBody = null;
                        Destroy(joints[i]);
                    }
                }
            }

            if (_grabbedProp != null)
            {
                _grabbedProp.SetGrabbedState(false);
                _grabbedProp = null;
            }

            if (armFallDamage && _grabbedFallDamage != null && releasedRb != null)
            {
                _grabbedFallDamage.ArmClawDrop(releasedRb.position.y);
            }

            // Guarantee clean downward drop into Prize_Drop_Chute without snagging on prongs
            if (pushDownIntoChute && releasedRb != null)
            {
                releasedRb.WakeUp();
                Vector3 vel = releasedRb.linearVelocity;
                if (vel.y > 0f) vel.y = 0f;
                releasedRb.linearVelocity = vel;
                releasedRb.AddForce(Vector3.down * releaseDownwardPush, ForceMode.VelocityChange);
            }

            _grabbedRb = null;
            _grabbedPlayer = null;
            _grabbedInput = null;
            _grabbedFallDamage = null;
            _struggleMeter = 0f;
        }

        // -------------------------------------------------------------------
        // Gantry Motion, Cable Stretch, Prongs & Floor Laser Projection
        // -------------------------------------------------------------------

        private Vector3 ClampToArena(Vector3 worldPos)
        {
            return new Vector3(
                Mathf.Clamp(worldPos.x, arenaMinXZ.x, arenaMaxXZ.x),
                0f,
                Mathf.Clamp(worldPos.z, arenaMinXZ.y, arenaMaxXZ.y));
        }

        private Vector3 GetGantryWorldXZ()
        {
            if (gantryTrolleyX != null)
            {
                Vector3 p = gantryTrolleyX.position;
                return new Vector3(p.x, 0f, p.z);
            }
            return new Vector3(transform.position.x, 0f, transform.position.z);
        }

        private void MoveGantryTowardWorldXZ(Vector3 targetWorldXZ, float speed, float dt)
        {
            if (gantryRoot == null || gantryBridgeY == null || gantryTrolleyX == null) return;

            Vector3 cur = GetGantryWorldXZ();
            Vector3 next = Vector3.MoveTowards(cur, new Vector3(targetWorldXZ.x, 0f, targetWorldXZ.z), speed * dt);

            // Convert desired world XZ into gantryRoot's local space so Blender's -90 X rotation is handled cleanly!
            Vector3 desiredWorldAtRail = new Vector3(next.x, gantryRoot.position.y, next.z);
            Vector3 localInRoot = gantryRoot.InverseTransformPoint(desiredWorldAtRail);

            // Gantry_Bridge_Y slides along its local Y (world Z); Gantry_Trolley_X slides along its local X (world X)
            Vector3 bLocal = gantryBridgeY.localPosition;
            gantryBridgeY.localPosition = new Vector3(bLocal.x, localInRoot.y, bLocal.z);

            Vector3 tLocal = gantryTrolleyX.localPosition;
            gantryTrolleyX.localPosition = new Vector3(localInRoot.x, tLocal.y, tLocal.z);
        }

        private void ApplyCableAndHeadLocal()
        {
            if (clawCable != null)
            {
                float scaleZ = Mathf.Max(0.15f, _currentCableLength / Mathf.Max(0.1f, baseCableMeshLength));
                clawCable.localScale = new Vector3(1f, 1f, scaleZ);
            }

            if (clawHeadGiant != null)
            {
                Vector3 desiredLocal = new Vector3(0f, 0f, cableTopLocalZ - _currentCableLength);
                if (clawHeadGiant.parent != null && _clawHeadRb != null && Application.isPlaying)
                {
                    Vector3 desiredWorld = clawHeadGiant.parent.TransformPoint(desiredLocal);
                    _clawHeadRb.MovePosition(desiredWorld);
                }
                else
                {
                    clawHeadGiant.localPosition = desiredLocal;
                }
            }
        }

        private void AnimateProngs(float dt)
        {
            _currentProngAngle = Mathf.Lerp(_currentProngAngle, _targetProngAngle, dt * 11f);
            if (clawProngs == null) return;

            for (int i = 0; i < clawProngs.Length; i++)
            {
                Transform p = clawProngs[i];
                if (p == null) continue;
                Vector3 axis = i < _prongHingeAxes.Length ? _prongHingeAxes[i] : Vector3.right;
                Quaternion rest = i < _prongRestRotations.Length ? _prongRestRotations[i] : Quaternion.identity;
                p.localRotation = rest * Quaternion.AngleAxis(_currentProngAngle, axis);
            }
        }

        private void UpdateFloorLaserReticle()
        {
            if (anchorLaserOrigin == null) return;

            Vector3 origin = anchorLaserOrigin.position;
            bool showLaser = _state == ClawState.Chasing || _state == ClawState.Telegraph || _state == ClawState.Dropping;

            if (laserReticleTransform != null) laserReticleTransform.gameObject.SetActive(showLaser);
            if (laserBeamTransform != null) laserBeamTransform.gameObject.SetActive(showLaser);
            if (!showLaser) return;

            float hitY = 0.03f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 14f, laserRaycastMask, QueryTriggerInteraction.Ignore))
            {
                hitY = hit.point.y + 0.035f;
            }

            bool isTelegraph = _state == ClawState.Telegraph;
            float flash = isTelegraph ? (0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 24f))) : 0.85f;
            float pulseScale = isTelegraph
                ? Mathf.Lerp(1.15f, 0.85f, 1f - Mathf.Clamp01(_stateTimer / Mathf.Max(0.1f, telegraphDuration))) * (1f + 0.08f * Mathf.Sin(Time.time * 28f))
                : 1.0f + 0.03f * Mathf.Sin(Time.time * 5f);

            if (laserReticleTransform != null)
            {
                laserReticleTransform.position = new Vector3(origin.x, hitY, origin.z);
                laserReticleTransform.rotation = Quaternion.Euler(0f, Time.time * (isTelegraph ? 120f : 35f), 0f);
                float diameter = grabRadius * 1.45f * pulseScale;
                laserReticleTransform.localScale = new Vector3(diameter, 0.015f, diameter);
            }

            if (laserBeamTransform != null)
            {
                float beamHeight = Mathf.Max(0.1f, origin.y - hitY);
                laserBeamTransform.position = new Vector3(origin.x, hitY + beamHeight * 0.5f, origin.z);
                laserBeamTransform.rotation = Quaternion.identity;
                float bw = isTelegraph ? 0.14f : 0.07f;
                laserBeamTransform.localScale = new Vector3(bw, beamHeight * 0.5f, bw);
            }

            float emStrength = isTelegraph ? Mathf.Lerp(3.0f, 7.5f, flash) : 2.6f;
            Color emCol = new Color(1.0f, 0.14f, 0.18f, 1f) * emStrength;
            if (_reticleRuntimeMat != null)
            {
                if (_reticleRuntimeMat.HasProperty(EmissionColorId)) _reticleRuntimeMat.SetColor(EmissionColorId, emCol);
                if (_reticleRuntimeMat.HasProperty(BaseColorId)) _reticleRuntimeMat.SetColor(BaseColorId, new Color(1f, 0.18f, 0.22f, isTelegraph ? 0.78f : 0.48f));
            }
            if (_beamRuntimeMat != null)
            {
                if (_beamRuntimeMat.HasProperty(EmissionColorId)) _beamRuntimeMat.SetColor(EmissionColorId, emCol * 0.8f);
                if (_beamRuntimeMat.HasProperty(BaseColorId)) _beamRuntimeMat.SetColor(BaseColorId, new Color(1f, 0.18f, 0.22f, isTelegraph ? 0.45f : 0.20f));
            }
        }

        private void PlayClunk(float pitch)
        {
            if (_audio == null || _clunkClip == null) return;
            _audio.pitch = pitch;
            _audio.PlayOneShot(_clunkClip, 0.55f);
        }

        private static AudioClip CreateToneClip(string clipName, float duration, float freq)
        {
            const int sr = 22050;
            int samples = Mathf.Max(64, Mathf.RoundToInt(sr * duration));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(t * Mathf.PI);
                data[i] = Mathf.Sin(2f * Mathf.PI * freq * t * duration) * env * 0.35f;
            }
            AudioClip clip = AudioClip.Create(clipName, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
