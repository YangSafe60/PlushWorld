using UnityEngine;
using PlushWorld.Vehicles;

namespace PlushWorld.Racing
{
    /// <summary>
    /// Sequential race checkpoint trigger placed at Anchor_Checkpoint_00 (Start/Finish)
    /// through Anchor_Checkpoint_10 along Map_PlushCircuit.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class RaceCheckpoint : MonoBehaviour
    {
        [SerializeField] private int checkpointIndex;

        public int CheckpointIndex => checkpointIndex;
        public Vector3 RespawnPosition => transform.position + Vector3.up * 0.12f;
        public Quaternion RespawnRotation => Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        public void Configure(int index)
        {
            checkpointIndex = index;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other == null || other.isTrigger) return;
            if (RaceManager.Instance == null) return;

            MiniBikeController bike = other.GetComponentInParent<MiniBikeController>();
            if (bike == null)
            {
                // Fallback if a mounted rider bone collider touched the checkpoint trigger first
                var rider = other.GetComponentInParent<PlushWorld.Ragdoll.ActiveRagdollController>();
                if (rider != null)
                {
                    bike = RaceManager.Instance.GetBikeForRider(rider);
                }
            }

            if (bike != null)
            {
                RaceManager.Instance.NotifyCheckpointPassed(bike, checkpointIndex);
            }
        }
    }
}
