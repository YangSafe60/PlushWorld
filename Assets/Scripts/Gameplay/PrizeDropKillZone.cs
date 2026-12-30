using Unity.Netcode;
using UnityEngine;
using PlushWorld.Audio;
using PlushWorld.Camera;
using PlushWorld.Lobby;
using PlushWorld.Networking;

namespace PlushWorld.Maps
{
    /// <summary>
    /// Instant elimination trigger inside the "PRIZE DROP / SAÍDA" chute of "A Máquina de Garra".
    /// - Players falling in: switches local camera to Spectator mode and notifies OnlineMatchManager.
    /// - Loose physics props / GrabbableObjects falling in: immediately destroys & cleans them up.
    /// </summary>
    public class PrizeDropKillZone : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            if (other == null) return;

            // 1. Check if a player entered the Prize Drop pit
            NetworkPlushPlayer player = other.GetComponentInParent<NetworkPlushPlayer>();
            if (player != null)
            {
                AudioManager.Instance?.PlayKoEliminated(other.transform.position);
                bool isLocalPlayer = NetworkManager.Singleton == null
                                  || !NetworkManager.Singleton.IsListening
                                  || player.IsOwner;
                if (isLocalPlayer)
                {
                    SpectatorCameraController.BeginSpectating(player);
                }

                OnlineMatchManager matchMgr = FindFirstObjectByType<OnlineMatchManager>();
                if (matchMgr != null)
                {
                    matchMgr.EliminatePlayer(player);
                }
                return;
            }

            // 2. Any non-player prop / GrabbableObject / belt prop falling into the chute -> destroy immediately!
            ConveyorSpawnedProp beltProp = other.GetComponentInParent<ConveyorSpawnedProp>();
            if (beltProp != null)
            {
                if (!beltProp.IsDespawning)
                {
                    beltProp.Despawn();
                }
                return;
            }

            GrabbableObject grabbable = other.GetComponentInParent<GrabbableObject>();
            if (grabbable != null && !grabbable.IsCurrentlyGrabbed)
            {
                Destroy(grabbable.gameObject);
                return;
            }

            Rigidbody rb = other.attachedRigidbody;
            if (rb != null && !rb.isKinematic && rb.GetComponentInParent<PlushWorld.Ragdoll.ActiveRagdollController>() == null)
            {
                Destroy(rb.gameObject);
            }
        }
    }
}
