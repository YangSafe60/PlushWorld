using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using PlushWorld.Networking;
using PlushWorld.Ragdoll;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Out-of-bounds safety trigger below the factory lobby that quickly rescues fallen players
    /// (~1.2s) and resets fallen dynamic props with zero death/score penalties.
    /// </summary>
    public class LobbyRespawnZone : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float playerRespawnDelay = 1.2f;

        private readonly HashSet<int> _pendingPlayerIds = new HashSet<int>();

        private bool CanSimulatePhysics =>
            NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsListening ||
            NetworkManager.Singleton.IsServer;

        private void OnTriggerEnter(Collider other)
        {
            if (!CanSimulatePhysics || other == null) return;

            NetworkPlushPlayer netPlayer = other.GetComponentInParent<NetworkPlushPlayer>();
            if (netPlayer != null)
            {
                int id = netPlayer.GetInstanceID();
                if (_pendingPlayerIds.Add(id))
                {
                    StartCoroutine(RespawnPlayerDelayed(netPlayer, id));
                }
                return;
            }

            ActiveRagdollController localRagdoll = other.GetComponentInParent<ActiveRagdollController>();
            if (localRagdoll != null)
            {
                int id = localRagdoll.GetInstanceID();
                if (_pendingPlayerIds.Add(id))
                {
                    StartCoroutine(RespawnLocalRagdollDelayed(localRagdoll, id));
                }
                return;
            }

            NetworkPropSync prop = other.GetComponentInParent<NetworkPropSync>();
            if (prop != null)
            {
                prop.ResetToInitialTransform();
            }
        }

        private IEnumerator RespawnPlayerDelayed(NetworkPlushPlayer player, int id)
        {
            yield return new WaitForSeconds(playerRespawnDelay);
            _pendingPlayerIds.Remove(id);

            if (player != null && player.IsSpawned)
            {
                player.RespawnAtSlot();
            }
        }

        private IEnumerator RespawnLocalRagdollDelayed(ActiveRagdollController ragdoll, int id)
        {
            yield return new WaitForSeconds(playerRespawnDelay);
            _pendingPlayerIds.Remove(id);

            if (ragdoll != null)
            {
                ragdoll.ResetPoseToSpawn(new Vector3(0f, 0.25f, 0f), Quaternion.identity);
            }
        }
    }
}
