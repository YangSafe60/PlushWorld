using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using PlushWorld.Health;
using PlushWorld.Input;
using PlushWorld.Ragdoll;

namespace PlushWorld.Core
{
    /// <summary>
    /// Tracks local fighters for Ring-Out eliminations (temporary knockouts recover automatically)
    /// and restarts the arena cleanly when pressing R or Gamepad Start.
    /// </summary>
    public class ArenaMatchManager : MonoBehaviour
    {
        [SerializeField] private float ringOutY = -6.0f;

        private readonly List<HealthSystem> _fighters = new List<HealthSystem>();
        private readonly HashSet<HealthSystem> _eliminated = new HashSet<HealthSystem>();

        public IReadOnlyList<HealthSystem> Fighters => _fighters;
        public bool IsRoundOver { get; private set; }
        public string WinnerText { get; private set; } = string.Empty;

        private void Start()
        {
            RegisterFighters();
        }

        private void Update()
        {
            bool restartPressed = Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
            if (!restartPressed)
            {
                foreach (Gamepad gp in Gamepad.all)
                {
                    if (gp != null && gp.startButton.wasPressedThisFrame)
                    {
                        restartPressed = true;
                        break;
                    }
                }
            }

            if (restartPressed)
            {
                RestartRound();
                return;
            }

            if (!IsRoundOver)
            {
                CheckRingOuts();
            }
        }

        public void RegisterFighters()
        {
            _fighters.Clear();
            _eliminated.Clear();
            IsRoundOver = false;
            WinnerText = string.Empty;

            HealthSystem[] found = FindObjectsByType<HealthSystem>(FindObjectsSortMode.None);
            _fighters.AddRange(found);
            _fighters.Sort((a, b) =>
            {
                int idxA = a.TryGetComponent(out PlushInputHandler ia) ? ia.PlayerIndex : 99;
                int idxB = b.TryGetComponent(out PlushInputHandler ib) ? ib.PlayerIndex : 99;
                return idxA.CompareTo(idxB);
            });
        }

        public bool IsEliminated(HealthSystem fighter) => fighter != null && _eliminated.Contains(fighter);

        private void CheckRingOuts()
        {
            if (_fighters.Count == 0) return;

            bool anyChanged = false;
            foreach (HealthSystem fighter in _fighters)
            {
                if (fighter == null || _eliminated.Contains(fighter)) continue;

                float y = fighter.TryGetComponent(out ActiveRagdollController ragdoll) && ragdoll.HipsRb != null
                    ? ragdoll.HipsRb.position.y
                    : fighter.transform.position.y;

                if (y < ringOutY)
                {
                    _eliminated.Add(fighter);
                    anyChanged = true;
                }
            }

            if (anyChanged)
            {
                EvaluateRoundState();
            }
        }

        private void EvaluateRoundState()
        {
            if (_fighters.Count == 1)
            {
                if (_eliminated.Contains(_fighters[0]))
                {
                    IsRoundOver = true;
                    WinnerText = $"{_fighters[0].DisplayName} CAIU (RING-OUT)!";
                }
                return;
            }

            int remaining = 0;
            HealthSystem lastStanding = null;
            foreach (HealthSystem fighter in _fighters)
            {
                if (fighter != null && !_eliminated.Contains(fighter))
                {
                    remaining++;
                    lastStanding = fighter;
                }
            }

            if (remaining <= 1)
            {
                IsRoundOver = true;
                WinnerText = remaining == 1 && lastStanding != null
                    ? $"{lastStanding.DisplayName} VENCEU (RING-OUT)!"
                    : "EMPATE (DUPLO RING-OUT)!";
            }
        }

        public void RestartRound()
        {
            Scene current = SceneManager.GetActiveScene();
            SceneManager.LoadScene(current.buildIndex);
        }
    }
}
