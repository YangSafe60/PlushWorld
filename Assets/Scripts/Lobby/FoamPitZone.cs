using Unity.Netcode;
using UnityEngine;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Safe cushioned foam pit trigger zone that gives falling plushies and toys
    /// a soft bounce and buoyant damping instead of harming them.
    /// </summary>
    public class FoamPitZone : MonoBehaviour
    {
        [Header("Foam Cushion Physics")]
        [SerializeField, Min(0f)] private float entryBounceVelocity = 3.8f;
        [SerializeField, Min(0f)] private float minFallSpeedForBounce = 2.2f;
        [SerializeField, Min(0f)] private float upwardBuoyancy = 11.2f;
        [SerializeField, Min(0f)] private float horizontalDrag = 2.0f;
        [SerializeField, Min(0f)] private float verticalDrag = 3.4f;

        private bool CanSimulatePhysics =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        private void OnTriggerEnter(Collider other)
        {
            if (!CanSimulatePhysics) return;

            Rigidbody rb = other.attachedRigidbody;
            if (rb == null || rb.isKinematic) return;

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
