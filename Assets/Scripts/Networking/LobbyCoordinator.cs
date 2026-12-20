using Unity.Netcode;
using UnityEngine;

namespace PlushWorld.Networking
{
    /// <summary>
    /// Scene NetworkObject in LobbyArena that replicates the Host's selected map
    /// and triggers transitioning all connected players into the match.
    /// </summary>
    public class LobbyCoordinator : NetworkBehaviour
    {
        public readonly NetworkVariable<int> SelectedMapIndex = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private bool CanActAsServer =>
            IsServer || (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer);

        public void SetSelectedMap(int index)
        {
            if (!CanActAsServer) return;
            int count = OnlineSessionController.AvailableMaps.Length;
            if (count <= 0) return;
            SelectedMapIndex.Value = ((index % count) + count) % count;
        }

        public void StartMatch()
        {
            if (!CanActAsServer || OnlineSessionController.Instance == null) return;
            OnlineSessionController.Instance.StartMatch(SelectedMapIndex.Value);
        }
    }
}
