using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using PlushWorld.Audio;
using PlushWorld.Lobby;
using PlushWorld.Ragdoll;

namespace PlushWorld.Maps
{
    public enum BackyardPropKind
    {
        TupperwareLid = 0,
        RubberBone = 1,
        Kibble = 2,
        KetchupBottle = 3,
        PlasticCup = 4
    }

    /// <summary>
    /// Specialized physics behaviors for the 5 interactive props on Map_BackyardNightmare:
    /// - RubberBone: heavy obstacle that attracts the Giant Dog's next attack when moved/thrown.
    /// - Kibble: rolling nuggets that apply a playful sideways slip/trip impulse when stepped on at speed.
    /// - TupperwareLid: lightweight disc that bonks/nudges rivals when thrown fast.
    /// - KetchupBottle & PlasticCup: tall props with mid center of mass so they topple dramatically.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(GrabbableObject))]
    public class BackyardPropBehavior : MonoBehaviour
    {
        [SerializeField] private BackyardPropKind propKind = BackyardPropKind.TupperwareLid;
        [SerializeField] private Vector3 customCenterOfMass = Vector3.zero;
        [SerializeField] private bool useCustomCenterOfMass = false;

        private Rigidbody _rb;
        private GrabbableObject _grabbable;
        private Vector3 _lastBoneAlertPos;
        private float _nextBoneAlertTime;
        private bool _wasGrabbedLastFrame;
        private readonly Dictionary<int, float> _playerCooldowns = new Dictionary<int, float>();

        public BackyardPropKind Kind => propKind;

        public void Configure(BackyardPropKind kind, bool customCom = false, Vector3 com = default)
        {
            propKind = kind;
            useCustomCenterOfMass = customCom;
            customCenterOfMass = com;
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _grabbable = GetComponent<GrabbableObject>();
            _lastBoneAlertPos = transform.position;
            if (useCustomCenterOfMass && _rb != null)
            {
                _rb.centerOfMass = customCenterOfMass;
            }
        }

        private void FixedUpdate()
        {
            if (propKind != BackyardPropKind.RubberBone || _rb == null) return;
            if (!IsServerAuthoritative()) return;

            bool grabbed = _grabbable != null && _grabbable.IsCurrentlyGrabbed;
#if UNITY_6000_0_OR_NEWER
            float speed = _rb.linearVelocity.magnitude;
#else
            float speed = _rb.velocity.magnitude;
#endif
            bool justReleased = _wasGrabbedLastFrame && !grabbed;
            _wasGrabbedLastFrame = grabbed;

            if (Time.time >= _nextBoneAlertTime &&
                (justReleased || (speed > 1.8f && Vector3.Distance(transform.position, _lastBoneAlertPos) > 0.45f)))
            {
                _lastBoneAlertPos = transform.position;
                _nextBoneAlertTime = Time.time + 1.25f;
                BackyardDogController.Instance?.RegisterBoneBait(transform.position);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null || collision.collider == null) return;
            if (!IsServerAuthoritative()) return;

            ActiveRagdollController ragdoll = collision.collider.GetComponentInParent<ActiveRagdollController>();
            if (ragdoll == null || ragdoll.HipsRb == null) return;

            int pid = ragdoll.GetInstanceID();
            if (_playerCooldowns.TryGetValue(pid, out float readyAt) && Time.time < readyAt) return;

            if (propKind == BackyardPropKind.Kibble)
            {
#if UNITY_6000_0_OR_NEWER
                Vector3 playerVel = ragdoll.HipsRb.linearVelocity;
#else
                Vector3 playerVel = ragdoll.HipsRb.velocity;
#endif
                Vector3 horizVel = new Vector3(playerVel.x, 0f, playerVel.z);
                if (horizVel.magnitude >= 2.0f)
                {
                    // Playful lateral slip/trip when sprinting over kibble!
                    Vector3 sideDir = Vector3.Cross(Vector3.up, horizVel.normalized);
                    if (Random.value > 0.5f) sideDir = -sideDir;
                    ragdoll.HipsRb.AddForce((sideDir * 2.8f + Vector3.up * 1.1f), ForceMode.VelocityChange);
                    _playerCooldowns[pid] = Time.time + 0.65f;
                }
            }
            else if (propKind == BackyardPropKind.TupperwareLid && _rb != null && (_grabbable == null || !_grabbable.IsCurrentlyGrabbed))
            {
#if UNITY_6000_0_OR_NEWER
                Vector3 lidVel = _rb.linearVelocity;
#else
                Vector3 lidVel = _rb.velocity;
#endif
                if (lidVel.magnitude >= 4.2f)
                {
                    Vector3 pushDir = lidVel.normalized;
                    ragdoll.HipsRb.AddForce((pushDir * 4.4f + Vector3.up * 1.6f), ForceMode.VelocityChange);
                    AudioManager.Instance?.PlayPunchHit(collision.GetContact(0).point);
                    _playerCooldowns[pid] = Time.time + 0.75f;
                }
            }
        }

        private static bool IsServerAuthoritative()
        {
            return NetworkManager.Singleton == null
                || !NetworkManager.Singleton.IsListening
                || NetworkManager.Singleton.IsServer;
        }
    }
}
