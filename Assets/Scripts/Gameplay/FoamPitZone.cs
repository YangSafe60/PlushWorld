using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Safe cushioned foam pit trigger zone that gives falling plushies and toys
    /// a soft bounce, buoyant damping, and temporary Rigidbody linearDamping while
    /// wading through the foam pit.
    /// </summary>
    public class FoamPitZone : MonoBehaviour
    {
        [Header("Foam Cushion Physics")]
        [SerializeField, Min(0f)] private float entryBounceVelocity = 3.2f;
        [SerializeField, Min(0f)] private float minFallSpeedForBounce = 2.4f;
        [SerializeField, Min(0f)] private float upwardBuoyancy = 5.5f;
        [SerializeField, Min(0f)] private float horizontalDrag = 2.2f;
        [SerializeField, Min(0f)] private float verticalDrag = 3.2f;
        [SerializeField, Min(0f)] private float extraLinearDrag = 1.6f;

        private readonly Dictionary<Rigidbody, float> _originalDrags = new Dictionary<Rigidbody, float>();

        private bool CanSimulatePhysics =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        private void OnTriggerEnter(Collider other)
        {
            if (!CanSimulatePhysics) return;

            Rigidbody rb = other.attachedRigidbody;
            if (rb == null || rb.isKinematic) return;

            if (!_originalDrags.ContainsKey(rb))
            {
#if UNITY_6000_0_OR_NEWER
                _originalDrags[rb] = rb.linearDamping;
                rb.linearDamping = rb.linearDamping + extraLinearDrag;
#else
                _originalDrags[rb] = rb.drag;
                rb.drag = rb.drag + extraLinearDrag;
#endif
            }

#if UNITY_6000_0_OR_NEWER
            Vector3 vel = rb.linearVelocity;
#else
            Vector3 vel = rb.velocity;
#endif
            if (vel.y < -minFallSpeedForBounce)
            {
                rb.AddForce(Vector3.up * entryBounceVelocity, ForceMode.VelocityChange);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (!CanSimulatePhysics) return;

            Rigidbody rb = other.attachedRigidbody;
            if (rb == null) return;

            if (_originalDrags.TryGetValue(rb, out float origDrag))
            {
#if UNITY_6000_0_OR_NEWER
                rb.linearDamping = origDrag;
#else
                rb.drag = origDrag;
#endif
                _originalDrags.Remove(rb);
            }
        }

        private void OnDisable()
        {
            foreach (KeyValuePair<Rigidbody, float> kvp in _originalDrags)
            {
                if (kvp.Key == null) continue;
#if UNITY_6000_0_OR_NEWER
                kvp.Key.linearDamping = kvp.Value;
#else
                kvp.Key.drag = kvp.Value;
#endif
            }
            _originalDrags.Clear();
        }

        private void OnTriggerStay(Collider other)
        {
            if (!CanSimulatePhysics) return;

            Rigidbody rb = other.attachedRigidbody;
            if (rb == null || rb.isKinematic) return;

#if UNITY_6000_0_OR_NEWER
            Vector3 vel = rb.linearVelocity;
#else
            Vector3 vel = rb.velocity;
#endif
            Vector3 damping = new Vector3(
                -vel.x * horizontalDrag,
                vel.y < 0f ? -vel.y * verticalDrag : 0f,
                -vel.z * horizontalDrag);

            rb.AddForce(Vector3.up * upwardBuoyancy + damping, ForceMode.Acceleration);
        }
    }
}
