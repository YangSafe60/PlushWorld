using Unity.Netcode;
using UnityEngine;
using PlushWorld.Camera;
using PlushWorld.Networking;

namespace PlushWorld.Maps
{
    /// <summary>
    /// Instant elimination trigger inside the "PRIZE DROP / SAÍDA" chute of "A Máquina de Garra".
    /// Immediately switches the local player's camera to Spectator mode (alive player or aerial center view)
    /// so the camera never falls into the pit, and notifies OnlineMatchManager to eliminate the player.
    /// </summary>
    public class PrizeDropKillZone : MonoBehaviour
    {
        private void OnTriggerEnter(Collider other)
        {
            NetworkPlushPlayer player = other.GetComponentInParent<NetworkPlushPlayer>();
            if (player == null) return;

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
        }
    }
}
