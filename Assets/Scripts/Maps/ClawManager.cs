using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using PlushWorld.Ragdoll;

namespace PlushWorld.Maps
{
    /// <summary>
    /// Giant 3-prong arcade claw mounted on X/Y ceiling rails inside "A Máquina de Garra".
    /// Cycles through Patrol -> Aim (pulsing shrinking red laser reticle + beeps) -> Fast Drop ->
    /// Grab (attaches player's HipsRb via ConfigurableJoint) -> Lift & Transport -> Drop.
    /// Speeds up progressively as the Survival round advances.
    /// </summary>
    public class ClawManager : MonoBehaviour
    {
        private enum ClawState
        {
            Patrol,
            Aiming,
            Dropping,
            Grabbing,
            Lifting,
            Transporting,
            Releasing
        }

        [Header("Rig References")]
        [SerializeField] private Transform xBridgeTransform;
        [SerializeField] private Transform zTrolleyTransform;
        [SerializeField] private Transform clawHeadTransform;
        [SerializeField] private Transform cableVisualTransform;
        [SerializeField] private Transform[] prongPivots = new Transform[3];
        [SerializeField] private Transform laserReticleTransform;
        [SerializeField] private Renderer laserReticleRenderer;

        [Header("Arena Bounds & Drop Zone")]
        [SerializeField] private Vector2 arenaMinXZ = new Vector2(-9.5f, -9.5f);
        [SerializeField] private Vector2 arenaMaxXZ = new Vector2(9.5f, 9.5f);
        [SerializeField] private Vector3 prizeDropPos = new Vector3(8.5f, 0f, -8.5f);
        [SerializeField] private float ceilingY = 10.2f;
        [SerializeField] private float restClawY = 8.4f;
        [SerializeField] private float grabFloorY = 1.05f;
        [SerializeField] private float grabRadius = 2.15f;

        [Header("Timings & Escalation")]
        [SerializeField] private float basePatrolDuration = 6.5f;
        [SerializeField] private float minPatrolDuration = 3.0f;
        [SerializeField] private float baseAimDuration = 3.0f;
        [SerializeField] private float minAimDuration = 1.5f;
        [SerializeField] private float moveSpeed = 5.5f;
        [SerializeField] private float dropSpeed = 16.0f;
        [SerializeField] private float liftSpeed = 5.8f;
        [SerializeField] private float transportDuration = 4.0f;

        private ClawState _state = ClawState.Patrol;
        private float _stateTimer;
        private float _roundElapsed;
        private Vector3 _targetXZ;
        private Vector3 _dropDestinationXZ;
        private float _currentClawY;
        private float _prongAngle = 28f;
        private float _targetProngAngle = 28f;

        private Rigidbody _grabbedHips;
        private FallDamage _grabbedFallDamage;
        private ConfigurableJoint _grabJoint;
        private Rigidbody _clawHeadRb;
        private AudioSource _audio;
        private AudioClip _beepClip;
        private AudioClip _clunkClip;
        private float _nextBeepAt;

        private bool CanSimulate =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        public void ConfigureReferences(
            Transform xBridge,
            Transform zTrolley,
            Transform clawHead,
            Transform cableVisual,
            Transform[] prongs,
            Transform reticle,
            Renderer reticleRend,
            Vector3 prizeDropWorldPos)
        {
            xBridgeTransform = xBridge;
            zTrolleyTransform = zTrolley;
            clawHeadTransform = clawHead;
            cableVisualTransform = cableVisual;
            prongPivots = prongs;
            laserReticleTransform = reticle;
            laserReticleRenderer = reticleRend;
            prizeDropPos = prizeDropWorldPos;
        }

        private void Awake()
        {
            _currentClawY = restClawY;
            if (clawHeadTransform != null)
            {
                _clawHeadRb = clawHeadTransform.GetComponent<Rigidbody>();
                if (_clawHeadRb == null) _clawHeadRb = clawHeadTransform.gameObject.AddComponent<Rigidbody>();
                _clawHeadRb.isKinematic = true;
                _clawHeadRb.useGravity = false;
            }

            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            _audio.spatialBlend = 0.25f;
            _beepClip = CreateToneClip("ClawBeep", 0.08f, 880f);
            _clunkClip = CreateToneClip("ClawClunk", 0.16f, 160f);

            if (laserReticleTransform != null) laserReticleTransform.gameObject.SetActive(false);
            PickNewPatrolTarget();
        }

        private void FixedUpdate()
        {
            if (!CanSimulate) return;

            float dt = Time.fixedDeltaTime;
            _roundElapsed += dt;
            float escalation = Mathf.Clamp01(_roundElapsed / 90f);

            switch (_state)
            {
                case ClawState.Patrol:
                    UpdatePatrol(dt, escalation);
                    break;
                case ClawState.Aiming:
                    UpdateAiming(dt, escalation);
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
                case ClawState.Transporting:
                    UpdateTransporting(dt);
                    break;
                case ClawState.Releasing:
                    UpdateReleasing(dt);
                    break;
            }

            AnimateProngsAndCable(dt);
        }

        private void UpdatePatrol(float dt, float escalation)
        {
            _targetProngAngle = 32f;
            _currentClawY = Mathf.MoveTowards(_currentClawY, restClawY, liftSpeed * dt);
            MoveGantryToward(_targetXZ, moveSpeed * (1f + escalation * 0.45f), dt);

            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                PickTargetPlayer();
                _state = ClawState.Aiming;
                _stateTimer = Mathf.Lerp(baseAimDuration, minAimDuration, escalation);
                _nextBeepAt = 0f;
                if (laserReticleTransform != null) laserReticleTransform.gameObject.SetActive(true);
            }
        }

        private void UpdateAiming(float dt, float escalation)
        {
            float aimTotal = Mathf.Lerp(baseAimDuration, minAimDuration, escalation);
            MoveGantryToward(_targetXZ, moveSpeed * 1.35f, dt);

            _stateTimer -= dt;
            float norm = 1f - Mathf.Clamp01(_stateTimer / Mathf.Max(0.1f, aimTotal));

            // Update shrinking pulsing red laser reticle on floor
            if (laserReticleTransform != null)
            {
                Vector3 headPos = GetCurrentXZ();
                laserReticleTransform.position = new Vector3(headPos.x, 0.06f, headPos.z);
                float pulse = 1f + Mathf.Sin(Time.time * 18f) * 0.08f;
                float s = Mathf.Lerp(3.2f, 1.45f, norm) * pulse;
                laserReticleTransform.localScale = new Vector3(s, 0.02f, s);
            }

            // Accelerating warning beeps
            if (Time.time >= _nextBeepAt)
            {
                if (_audio != null && _beepClip != null)
                {
                    _audio.pitch = Mathf.Lerp(0.95f, 1.65f, norm);
                    _audio.PlayOneShot(_beepClip, 0.45f);
                }
                _nextBeepAt = Time.time + Mathf.Lerp(0.45f, 0.12f, norm);
            }

            if (_stateTimer <= 0f)
            {
                if (laserReticleTransform != null) laserReticleTransform.gameObject.SetActive(false);
                _state = ClawState.Dropping;
            }
        }

        private void UpdateDropping(float dt)
        {
            _targetProngAngle = 36f;
            _currentClawY = Mathf.MoveTowards(_currentClawY, grabFloorY, dropSpeed * dt);
            ApplyClawTransform();

            if (_currentClawY <= grabFloorY + 0.05f)
            {
                _state = ClawState.Grabbing;
                _stateTimer = 0.45f;
                _targetProngAngle = -8f;
                TryGrabNearestPlayer();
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
            _currentClawY = Mathf.MoveTowards(_currentClawY, restClawY, liftSpeed * dt);
            ApplyClawTransform();

            if (_currentClawY >= restClawY - 0.05f)
            {
                if (_grabbedHips != null)
                {
                    // 70% carry toward Prize Drop pit, 30% carry toward arena center to drop for heavy fall damage!
                    _dropDestinationXZ = Random.value < 0.72f
                        ? new Vector3(prizeDropPos.x, 0f, prizeDropPos.z)
                        : new Vector3(Random.Range(-3.5f, 3.5f), 0f, Random.Range(-3.5f, 3.5f));
                    _state = ClawState.Transporting;
                    _stateTimer = transportDuration;
                }
                else
                {
                    ReturnToPatrol();
                }
            }
        }

        private void UpdateTransporting(float dt)
        {
            MoveGantryToward(_dropDestinationXZ, moveSpeed * 1.15f, dt);
            _stateTimer -= dt;

            Vector3 cur = GetCurrentXZ();
            float dist = Vector2.Distance(new Vector2(cur.x, cur.z), new Vector2(_dropDestinationXZ.x, _dropDestinationXZ.z));
            if (dist < 0.65f || _stateTimer <= 0f)
            {
                ReleaseGrabbedPlayer();
                _state = ClawState.Releasing;
                _stateTimer = 0.75f;
            }
        }

        private void UpdateReleasing(float dt)
        {
            _targetProngAngle = 34f;
            _stateTimer -= dt;
            if (_stateTimer <= 0f)
            {
                ReturnToPatrol();
            }
        }

        private void TryGrabNearestPlayer()
        {
            Vector3 clawPos = clawHeadTransform != null ? clawHeadTransform.position : transform.position;
            ActiveRagdollController[] players = FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None);

            ActiveRagdollController best = null;
            float bestDist = grabRadius;
            for (int i = 0; i < players.Length; i++)
            {
                ActiveRagdollController p = players[i];
                if (p == null || p.HipsRb == null) continue;
                float d = Vector3.Distance(new Vector3(p.HipsRb.position.x, clawPos.y, p.HipsRb.position.z), clawPos);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                }
            }

            if (_audio != null && _clunkClip != null)
            {
                _audio.pitch = best != null ? 1.15f : 0.75f;
                _audio.PlayOneShot(_clunkClip, 0.55f);
            }

            if (best == null || _clawHeadRb == null) return;

            _grabbedHips = best.HipsRb;
            _grabbedFallDamage = best.GetComponent<FallDamage>();
            if (_grabbedFallDamage == null) _grabbedFallDamage = best.gameObject.AddComponent<FallDamage>();

            _grabJoint = _grabbedHips.gameObject.AddComponent<ConfigurableJoint>();
            _grabJoint.connectedBody = _clawHeadRb;
            _grabJoint.autoConfigureConnectedAnchor = false;
            _grabJoint.anchor = Vector3.zero;
            _grabJoint.connectedAnchor = new Vector3(0f, -0.75f, 0f);
            _grabJoint.xMotion = ConfigurableJointMotion.Locked;
            _grabJoint.yMotion = ConfigurableJointMotion.Locked;
            _grabJoint.zMotion = ConfigurableJointMotion.Locked;
            _grabJoint.angularXMotion = ConfigurableJointMotion.Free;
            _grabJoint.angularYMotion = ConfigurableJointMotion.Free;
            _grabJoint.angularZMotion = ConfigurableJointMotion.Free;
        }

        private void ReleaseGrabbedPlayer()
        {
            if (_grabJoint != null)
            {
                Destroy(_grabJoint);
                _grabJoint = null;
            }

            if (_grabbedFallDamage != null && _grabbedHips != null)
            {
                _grabbedFallDamage.ArmClawDrop(_grabbedHips.position.y);
            }

            _grabbedHips = null;
            _grabbedFallDamage = null;
        }

        private void ReturnToPatrol()
        {
            float escalation = Mathf.Clamp01(_roundElapsed / 90f);
            _state = ClawState.Patrol;
            _stateTimer = Mathf.Lerp(basePatrolDuration, minPatrolDuration, escalation);
            PickNewPatrolTarget();
        }

        private void PickNewPatrolTarget()
        {
            _targetXZ = new Vector3(
                Random.Range(arenaMinXZ.x + 1.5f, arenaMaxXZ.x - 1.5f),
                0f,
                Random.Range(arenaMinXZ.y + 1.5f, arenaMaxXZ.y - 1.5f));
            _stateTimer = Random.Range(4.5f, basePatrolDuration);
        }

        private void PickTargetPlayer()
        {
            ActiveRagdollController[] players = FindObjectsByType<ActiveRagdollController>(FindObjectsSortMode.None);
            ActiveRagdollController chosen = null;
            float lowestSpeed = float.MaxValue;

            for (int i = 0; i < players.Length; i++)
            {
                ActiveRagdollController p = players[i];
                if (p == null || p.HipsRb == null) continue;
                Vector3 pos = p.HipsRb.position;
                if (pos.y < -1.0f) continue;

                // Prioritize stationary players (lowest horizontal speed)
#if UNITY_6000_0_OR_NEWER
                float spd = new Vector2(p.HipsRb.linearVelocity.x, p.HipsRb.linearVelocity.z).magnitude;
#else
                float spd = new Vector2(p.HipsRb.velocity.x, p.HipsRb.velocity.z).magnitude;
#endif
                if (spd < lowestSpeed)
                {
                    lowestSpeed = spd;
                    chosen = p;
                }
            }

            if (chosen != null && chosen.HipsRb != null)
            {
                Vector3 p = chosen.HipsRb.position;
                _targetXZ = new Vector3(
                    Mathf.Clamp(p.x, arenaMinXZ.x, arenaMaxXZ.x),
                    0f,
                    Mathf.Clamp(p.z, arenaMinXZ.y, arenaMaxXZ.y));
            }
            else
            {
                PickNewPatrolTarget();
            }
        }

        private Vector3 GetCurrentXZ()
        {
            float x = xBridgeTransform != null ? xBridgeTransform.position.x : transform.position.x;
            float z = zTrolleyTransform != null ? zTrolleyTransform.position.z : transform.position.z;
            return new Vector3(x, 0f, z);
        }

        private void MoveGantryToward(Vector3 targetXZ, float speed, float dt)
        {
            Vector3 cur = GetCurrentXZ();
            Vector3 next = Vector3.MoveTowards(cur, targetXZ, speed * dt);

            if (xBridgeTransform != null)
            {
                Vector3 bp = xBridgeTransform.position;
                xBridgeTransform.position = new Vector3(next.x, bp.y, bp.z);
            }
            if (zTrolleyTransform != null)
            {
                Vector3 tp = zTrolleyTransform.position;
                zTrolleyTransform.position = new Vector3(next.x, tp.y, next.z);
            }

            ApplyClawTransform();
        }

        private void ApplyClawTransform()
        {
            Vector3 cur = GetCurrentXZ();
            if (clawHeadTransform != null)
            {
                Vector3 targetPos = new Vector3(cur.x, _currentClawY, cur.z);
                if (_clawHeadRb != null) _clawHeadRb.MovePosition(targetPos);
                else clawHeadTransform.position = targetPos;
            }
        }

        private void AnimateProngsAndCable(float dt)
        {
            _prongAngle = Mathf.Lerp(_prongAngle, _targetProngAngle, dt * 10f);
            if (prongPivots != null)
            {
                for (int i = 0; i < prongPivots.Length; i++)
                {
                    if (prongPivots[i] == null) continue;
                    prongPivots[i].localRotation = Quaternion.Euler(0f, i * 120f, _prongAngle);
                }
            }

            if (cableVisualTransform != null && clawHeadTransform != null)
            {
                float topY = ceilingY;
                float botY = clawHeadTransform.position.y;
                float len = Mathf.Max(0.2f, topY - botY);
                cableVisualTransform.position = new Vector3(clawHeadTransform.position.x, botY + len * 0.5f, clawHeadTransform.position.z);
                cableVisualTransform.localScale = new Vector3(0.12f, len * 0.5f, 0.12f);
            }
        }

        private static AudioClip CreateToneClip(string name, float duration, float freq)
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
            AudioClip clip = AudioClip.Create(name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
