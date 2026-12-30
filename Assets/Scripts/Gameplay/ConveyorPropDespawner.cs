using UnityEngine;
using PlushWorld.Ragdoll;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Trigger placed at the entrance and interior of the conveyor exit tunnel that immediately
    /// destroys/recycles any ungrabbed conveyor prop or GrabbableObject (never players) and
    /// decrements the ConveyorPropSpawner active counter so objects never accumulate infinitely.
    /// </summary>
    public class ConveyorPropDespawner : MonoBehaviour
    {
        [SerializeField] private ConveyorPropSpawner linkedSpawner;

        public void Configure(ConveyorPropSpawner spawner)
        {
            linkedSpawner = spawner;
        }

        private void OnTriggerEnter(Collider other)
        {
            TryRecycle(other);
        }

        private void OnTriggerStay(Collider other)
        {
            TryRecycle(other);
        }

        private void TryRecycle(Collider other)
        {
            if (other == null) return;

            // Never destroy players / Active Ragdolls
            if (other.GetComponentInParent<ActiveRagdollController>() != null) return;

            // Check ConveyorSpawnedProp first
            ConveyorSpawnedProp spawnedProp = other.GetComponentInParent<ConveyorSpawnedProp>();
            GrabbableObject grabbable = other.GetComponentInParent<GrabbableObject>();

            if (spawnedProp == null && grabbable == null) return;

            // Skip any object currently being held by a player
            if (grabbable != null && grabbable.IsCurrentlyGrabbed) return;

            if (spawnedProp != null)
            {
                if (spawnedProp.IsDespawning) return;
                if (linkedSpawner != null)
                {
                    linkedSpawner.NotifyDespawned(spawnedProp);
                }
                spawnedProp.Despawn();
                return;
            }

            // Any other ungrabbed GrabbableObject pushed into the exit chute is also cleaned up cleanly
            if (grabbable != null)
            {
                if (linkedSpawner != null)
                {
                    linkedSpawner.NotifyExternalPropDestroyed(grabbable.gameObject);
                }
                Destroy(grabbable.gameObject);
            }
        }
    }
}
