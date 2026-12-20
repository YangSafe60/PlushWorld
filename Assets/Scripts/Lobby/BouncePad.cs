using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using PlushWorld.Ragdoll;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Trampoline bounce pad for the lobby. Launches ragdolls and loose props upward
    /// (server/offline only) and plays a local squish animation on the trampoline mat.
    /// </summary>
    public class BouncePad : MonoBehaviour
    {
        [SerializeField] private float bounceSpeed = 8f;
        [SerializeField] private float perBodyCooldown = 0.45f;
        [SerializeField] private Transform surfaceVisual;
        [SerializeField] private float squishAmount = 0.6f;
        [SerializeField] private float squishRecoverSpeed = 6f;

        private readonly Dictionary<Object, float> _nextAllowedAt = new Dictionary<Object, float>();
        private Vector3 _surfaceRestScale = Vector3.one;
        private float _squish;

        private static bool CanSimulate =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        public void Configure(Transform surface, float speed)
        {
            surfaceVisual = surface;
            bounceSpeed = speed;
        }

        private void Awake()
        {
            if (surfaceVisual != null)
            {
                _surfaceRestScale = surfaceVisual.localScale;
            }
        }

        private void OnTriggerEnter(Collider other) => TryBounce(other);

        private void OnTriggerStay(Collider other) => TryBounce(other);

        private void TryBounce(Collider other)
        {
            if (other == null) return;

            ActiveRagdollController ragdoll = other.GetComponentInParent<ActiveRagdollController>();
            Object key;
            if (ragdoll != null)
            {
                key = ragdoll;
            }
            else if (other.attachedRigidbody != null && !other.attachedRigidbody.isKinematic)
            {
                key = other.attachedRigidbody;
            }
            else
            {
                return;
            }

            if (_nextAllowedAt.TryGetValue(key, out float allowedAt) && Time.time < allowedAt) return;
            _nextAllowedAt[key] = Time.time + perBodyCooldown;
            _squish = 1f;

            if (!CanSimulate) return;

            if (ragdoll != null)
            {
                IReadOnlyList<Rigidbody> bodies = ragdoll.GetAllRigidbodies();
                for (int i = 0; i < bodies.Count; i++)
                {
                    ApplyUpwardVelocity(bodies[i]);
                }
            }
            else
            {
                ApplyUpwardVelocity(other.attachedRigidbody);
            }
        }

        private void ApplyUpwardVelocity(Rigidbody rb)
        {
            if (rb == null || rb.isKinematic) return;
#if UNITY_6000_0_OR_NEWER
            Vector3 v = rb.linearVelocity;
            v.y = Mathf.Max(v.y, bounceSpeed);
            rb.linearVelocity = v;
#else
            Vector3 v = rb.velocity;
            v.y = Mathf.Max(v.y, bounceSpeed);
            rb.velocity = v;
#endif
        }

        private void Update()
        {
            if (surfaceVisual == null) return;

            _squish = Mathf.MoveTowards(_squish, 0f, Time.deltaTime * squishRecoverSpeed);
            float squeeze = 1f - _squish * squishAmount;
            surfaceVisual.localScale = new Vector3(
                _surfaceRestScale.x * (1f + _squish * 0.04f),
                _surfaceRestScale.y * squeeze,
                _surfaceRestScale.z * (1f + _squish * 0.04f));
        }
    }
}
