using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using PlushWorld.Ragdoll;

namespace PlushWorld.Networking
{
    /// <summary>
    /// Server-authoritative Ring-Out referee for OnlineArena.
    /// Awards round wins, runs an automatic countdown timer when 1 survivor remains,
    /// and cleanly respawns all fighters and crates for the next round.
    /// </summary>
    public class OnlineMatchManager : NetworkBehaviour
    {
        [SerializeField] private float ringOutY = -6.0f;
        [SerializeField, Min(1f)] private float roundRestartDelay = 4.0f;
        [SerializeField] private bool returnToLobbyOnRoundEnd = false;

        public void ConfigureMatchFlow(float ringOutHeight, float restartDelay, bool returnToLobby)
        {
            ringOutY = ringOutHeight;
            roundRestartDelay = Mathf.Max(1f, restartDelay);
            returnToLobbyOnRoundEnd = returnToLobby;
        }

        public readonly NetworkVariable<bool> IsRoundOver = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<FixedString64Bytes> WinnerMessage = new NetworkVariable<FixedString64Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<float> RestartCountdown = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public event Action OnRoundEnded;

        private readonly HashSet<ulong> _eliminatedClients = new HashSet<ulong>();

        private void Update()
        {
            if (!IsSpawned || !IsServer) return;

            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                RestartOnlineRound();
                return;
            }

            if (IsRoundOver.Value)
            {
                RestartCountdown.Value = Mathf.Max(0f, RestartCountdown.Value - Time.deltaTime);
                if (RestartCountdown.Value <= 0f)
                {
                    if (returnToLobbyOnRoundEnd)
                    {
                        _eliminatedClients.Clear();
                        IsRoundOver.Value = false;
                        WinnerMessage.Value = default;
                        RestartCountdown.Value = 0f;
                        if (OnlineSessionController.Instance != null)
                        {
                            OnlineSessionController.Instance.ReturnToLobby();
                        }
                        else if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer)
                        {
                            NetworkManager.Singleton.SceneManager.LoadScene(OnlineSessionController.LobbySceneName, LoadSceneMode.Single);
                        }
                    }
                    else
                    {
                        RestartOnlineRound();
                    }
                }
            }
            else
            {
                CheckRingOuts();
            }
        }

        private void CheckRingOuts()
        {
            if (NetworkManager.Singleton == null) return;

            var clients = NetworkManager.Singleton.ConnectedClientsList;
            if (clients.Count == 0) return;

            bool anyNewElimination = false;
            int aliveCount = 0;
            NetworkPlushPlayer lastAlive = null;

            foreach (NetworkClient client in clients)
            {
                if (client.PlayerObject == null) continue;
                if (!client.PlayerObject.TryGetComponent(out NetworkPlushPlayer player)) continue;

                if (_eliminatedClients.Contains(client.ClientId)) continue;

                float y = player.TryGetComponent(out ActiveRagdollController ragdoll) && ragdoll.HipsRb != null
                    ? ragdoll.HipsRb.position.y
                    : player.transform.position.y;

                if (y < ringOutY)
                {
                    _eliminatedClients.Add(client.ClientId);
                    anyNewElimination = true;
                }
                else
                {
                    aliveCount++;
                    lastAlive = player;
                }
            }

            if (!anyNewElimination) return;

            if (clients.Count == 1 && aliveCount == 0)
            {
                IsRoundOver.Value = true;
                WinnerMessage.Value = "ELIMINADO!";
                RestartCountdown.Value = roundRestartDelay;
                OnRoundEnded?.Invoke();
            }
            else if (clients.Count >= 2 && aliveCount <= 1)
            {
                if (aliveCount == 1 && lastAlive != null)
                {
                    lastAlive.Wins.Value++;
                    WinnerMessage.Value = $"{lastAlive.DisplayName} VENCEU A RONDA!";
                }
                else
                {
                    WinnerMessage.Value = "EMPATE!";
                }

                IsRoundOver.Value = true;
                RestartCountdown.Value = roundRestartDelay;
                OnRoundEnded?.Invoke();
            }
        }

        public void EliminatePlayer(NetworkPlushPlayer player)
        {
            if (player == null) return;

            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)
            {
                // Offline single-player fallback: respawn after falling into Prize Drop
                player.RespawnAtSlot();
                return;
            }

            if (!IsServer || IsRoundOver.Value) return;
            if (_eliminatedClients.Contains(player.OwnerClientId)) return;

            _eliminatedClients.Add(player.OwnerClientId);

            var clients = NetworkManager.Singleton.ConnectedClientsList;
            int aliveCount = 0;
            NetworkPlushPlayer lastAlive = null;
            foreach (NetworkClient client in clients)
            {
                if (client.PlayerObject == null) continue;
                if (!client.PlayerObject.TryGetComponent(out NetworkPlushPlayer p)) continue;
                if (_eliminatedClients.Contains(client.ClientId)) continue;
                aliveCount++;
                lastAlive = p;
            }

            if (clients.Count == 1 && aliveCount == 0)
            {
                IsRoundOver.Value = true;
                WinnerMessage.Value = "ELIMINADO!";
                RestartCountdown.Value = roundRestartDelay;
                OnRoundEnded?.Invoke();
            }
            else if (clients.Count >= 2 && aliveCount <= 1)
            {
                if (aliveCount == 1 && lastAlive != null)
                {
                    lastAlive.Wins.Value++;
                    WinnerMessage.Value = $"{lastAlive.DisplayName} VENCEU A RONDA!";
                }
                else
                {
                    WinnerMessage.Value = "EMPATE!";
                }
                IsRoundOver.Value = true;
                RestartCountdown.Value = roundRestartDelay;
                OnRoundEnded?.Invoke();
            }
        }

        public void RestartOnlineRound()
        {
            if (!IsServer || NetworkManager.Singleton == null) return;

            _eliminatedClients.Clear();
            IsRoundOver.Value = false;
            WinnerMessage.Value = default;
            RestartCountdown.Value = 0f;

            foreach (NetworkClient client in NetworkManager.Singleton.ConnectedClientsList)
            {
                if (client.PlayerObject != null && client.PlayerObject.TryGetComponent(out NetworkPlushPlayer player))
                {
                    player.RespawnAtSlot();
                }
            }

            NetworkPropSync[] props = FindObjectsByType<NetworkPropSync>(FindObjectsSortMode.None);
            foreach (NetworkPropSync prop in props)
            {
                prop.ResetToInitialTransform();
            }
        }
    }
}
