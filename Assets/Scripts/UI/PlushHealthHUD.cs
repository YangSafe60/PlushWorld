using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using PlushWorld.Core;
using PlushWorld.Health;

namespace PlushWorld.UI
{
    /// <summary>
    /// Minimal Gang Beasts / Party Animals style HUD: hides health bars by default (F1 toggles debug bars),
    /// draws a clean split-screen center divider, P1/P2 corner tags, Ring-Out winner banner,
    /// and a toggleable controls footer (H toggles).
    /// </summary>
    public class PlushHealthHUD : MonoBehaviour
    {
        [SerializeField] private ArenaMatchManager matchManager;
        [SerializeField] private bool showDebugHealthBars;
        [SerializeField] private bool showControlsHint = true;

        private GUIStyle _tagStyle;
        private GUIStyle _percentStyle;
        private GUIStyle _bannerStyle;
        private GUIStyle _hintStyle;

        private void Awake()
        {
            if (matchManager == null)
            {
                matchManager = FindFirstObjectByType<ArenaMatchManager>();
            }
        }

        private void Update()
        {
            if (Keyboard.current == null) return;

            if (Keyboard.current.f1Key.wasPressedThisFrame)
            {
                showDebugHealthBars = !showDebugHealthBars;
            }

            if (Keyboard.current.hKey.wasPressedThisFrame)
            {
                showControlsHint = !showControlsHint;
            }
        }

        private void EnsureStyles()
        {
            if (_tagStyle != null) return;

            _tagStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = Color.white }
            };

            _percentStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleRight,
                normal = { textColor = Color.white }
            };

            _bannerStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 28,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(1f, 1f, 1f, 0.92f) }
            };
        }

        private void OnGUI()
        {
            if (matchManager == null) return;
            EnsureStyles();

            IReadOnlyList<HealthSystem> fighters = matchManager.Fighters;
            if (fighters.Count >= 2)
            {
                // 2px split-screen divider
                DrawSolidRect(new Rect(Screen.width * 0.5f - 1f, 0f, 2f, Screen.height), new Color(0.05f, 0.06f, 0.08f, 0.85f));
            }

            if (fighters.Count > 0)
            {
                DrawCornerBadge(fighters[0], xPos: 14f);
            }

            if (fighters.Count > 1)
            {
                float p2X = Screen.width * 0.5f + 14f;
                DrawCornerBadge(fighters[1], xPos: p2X);
            }

            if (matchManager.IsRoundOver && !string.IsNullOrEmpty(matchManager.WinnerText))
            {
                DrawWinnerBanner($"{matchManager.WinnerText}  —  Prima [R] ou Start para reiniciar");
            }

            if (showControlsHint)
            {
                DrawControlsFooter();
            }
        }

        private void DrawCornerBadge(HealthSystem fighter, float xPos)
        {
            if (fighter == null) return;

            float panelW = showDebugHealthBars ? 240f : 126f;
            float panelH = showDebugHealthBars ? 50f : 28f;
            const float marginY = 12f;

            Rect panel = new Rect(xPos, marginY, panelW, panelH);
            DrawSolidRect(panel, new Color(0.07f, 0.08f, 0.11f, 0.72f));

            Rect dot = new Rect(xPos + 8f, marginY + 8f, 12f, 12f);
            DrawSolidRect(dot, fighter.UiColor);

            string labelText = matchManager.IsEliminated(fighter)
                ? $"{fighter.DisplayName} (FORA)"
                : fighter.DisplayName;
            GUI.Label(new Rect(xPos + 26f, marginY + 2f, panelW - 34f, 24f), labelText, _tagStyle);

            if (!showDebugHealthBars) return;

            string pct = fighter.IsKnockedOut ? "K.O." : $"{Mathf.CeilToInt(fighter.CurrentHealth)}%";
            GUI.Label(new Rect(xPos + panelW - 78f, marginY + 2f, 70f, 24f), pct, _percentStyle);

            Rect barBg = new Rect(xPos + 8f, marginY + 28f, panelW - 16f, 13f);
            DrawSolidRect(barBg, new Color(0.18f, 0.18f, 0.20f, 1f));

            float norm = fighter.HealthNormalized;
            if (norm > 0f)
            {
                Rect fill = new Rect(barBg.x + 1f, barBg.y + 1f, (barBg.width - 2f) * norm, barBg.height - 2f);
                DrawSolidRect(fill, EvaluateHealthColor(norm));
            }
        }

        private void DrawWinnerBanner(string text)
        {
            const float w = 720f;
            const float h = 64f;
            Rect rect = new Rect((Screen.width - w) * 0.5f, 84f, w, h);
            DrawSolidRect(rect, new Color(0.06f, 0.07f, 0.10f, 0.88f));
            GUI.Label(rect, text, _bannerStyle);
        }

        private void DrawControlsFooter()
        {
            const float h = 44f;
            Rect bg = new Rect(14f, Screen.height - h - 10f, Screen.width - 28f, h);
            DrawSolidRect(bg, new Color(0.06f, 0.07f, 0.10f, 0.72f));

            string msg =
                "P1: WASD Mover | Shift Correr | Espaço Saltar | Ctrl/C Cambalhota | J/K (ou Clique) Socos | Segurar Rato Esq/Dir Agarrar (1 ou 2 mãos) + Rato Cima Levantar | L/F Pontapé/Cabeçada\n" +
                "P2: Setas (ou Comando) | RShift Correr | Num0/RCtrl Saltar | ./Slash Cambalhota | Num1/2/3/5 (, . ; ') Ataques | Num4/6 (M/N) Agarrar + Num8 (I) Levantar | [F1] Vida | [H] Ocultar | [R] Reiniciar";
            GUI.Label(bg, msg, _hintStyle);
        }

        private static Color EvaluateHealthColor(float normalized)
        {
            if (normalized > 0.5f)
            {
                return Color.Lerp(new Color(0.95f, 0.78f, 0.18f), new Color(0.24f, 0.82f, 0.38f), (normalized - 0.5f) * 2f);
            }
            return Color.Lerp(new Color(0.90f, 0.20f, 0.20f), new Color(0.95f, 0.78f, 0.18f), normalized * 2f);
        }

        private static void DrawSolidRect(Rect rect, Color color)
        {
            Color prev = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = prev;
        }
    }
}
