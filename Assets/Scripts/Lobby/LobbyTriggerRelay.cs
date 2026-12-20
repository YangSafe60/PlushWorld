using System;
using UnityEngine;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Forwards trigger and collision hits from a physical lobby button collider to a station controller.
    /// </summary>
    public class LobbyTriggerRelay : MonoBehaviour
    {
        [SerializeField] private int buttonIndex;

        public event Action<int, Collider> Triggered;

        public void Configure(int index)
        {
            buttonIndex = index;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other != null)
            {
                Triggered?.Invoke(buttonIndex, other);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision != null && collision.collider != null)
            {
                Triggered?.Invoke(buttonIndex, collision.collider);
            }
        }
    }
}
