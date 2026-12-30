using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using PlushWorld.Audio;
using PlushWorld.Input;

namespace PlushWorld.UI
{
    /// <summary>
    /// Interactive stitched-cardboard "CONTROLOS" rebind panel inside Options:
    ///   - Camera sensitivity slider (Mouse + Right Stick)
    ///   - Scrollable grouped list (A PÉ + MOTA) with independent Keyboard/Mouse & Gamepad rebind buttons
    ///   - "Prime uma tecla..." / "Prime um botão..." live listening with ESC cancel & conflict swap
    ///   - "REPOR PADRÕES" button restoring all defaults in 1 click.
    /// </summary>
    public class ControlsRebindUI : MonoBehaviour
    {
        [Header("Stitched Theme References (Auto-Wired by MainMenuSetupModule)")]
        [SerializeField] private Transform listContentRoot;
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private TMP_Text sensitivityValueText;
        [SerializeField] private TMP_Text deviceStatusText;
        [SerializeField] private TMP_Text feedbackText;
        [SerializeField] private Button resetDefaultsButton;
        [SerializeField] private Sprite rowSprite;
        [SerializeField] private Sprite buttonSprite;
        [SerializeField] private TMP_FontAsset tmpFont;

        private struct RowBindingEntry
        {
            public RebindableActionInfo Info;
            public TMP_Text KbLabel;
            public TMP_Text PadLabel;
            public Image KbBg;
            public Image PadBg;
        }

        private readonly List<RowBindingEntry> _rows = new List<RowBindingEntry>();
        private bool _built;

        private static readonly Color ColRowCream = new Color(0.98f, 0.94f, 0.85f, 0.98f);
        private static readonly Color ColHeaderBg = new Color(0.36f, 0.23f, 0.14f, 0.96f);
        private static readonly Color ColKbBtn = new Color(0.92f, 0.72f, 0.24f, 1f);
        private static readonly Color ColPadBtn = new Color(0.24f, 0.56f, 0.86f, 1f);
        private static readonly Color ColListening = new Color(0.92f, 0.36f, 0.26f, 1f);
        private static readonly Color ColTextDark = new Color(0.24f, 0.14f, 0.08f, 1f);

        public void ConfigureReferences(
            Transform contentRoot,
            Slider sensSlider,
            TMP_Text sensValue,
            TMP_Text devStatus,
            TMP_Text feedback,
            Button resetBtn,
            Sprite softRowSpr,
            Sprite btnSpr,
            TMP_FontAsset fontAsset)
        {
            listContentRoot = contentRoot;
            sensitivitySlider = sensSlider;
            sensitivityValueText = sensValue;
            deviceStatusText = devStatus;
            feedbackText = feedback;
            resetDefaultsButton = resetBtn;
            rowSprite = softRowSpr;
            buttonSprite = btnSpr;
            tmpFont = fontAsset;
        }

        private void Awake()
        {
            if (sensitivitySlider != null)
            {
                sensitivitySlider.minValue = 0.35f;
                sensitivitySlider.maxValue = 2.50f;
                sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
            }

            if (resetDefaultsButton != null)
            {
                resetDefaultsButton.onClick.AddListener(OnResetDefaultsClicked);
            }
        }

        private void OnEnable()
        {
            EnsureRowsBuilt();
            SubscribeManager();
            RefreshAllVisuals();
        }

        private void OnDisable()
        {
            if (InputRebindManager.Instance != null)
            {
                InputRebindManager.Instance.CancelActiveRebind();
                InputRebindManager.Instance.OnBindingsChanged -= RefreshAllVisuals;
                InputRebindManager.Instance.OnDeviceSchemeChanged -= HandleDeviceChanged;
            }
        }

        private void SubscribeManager()
        {
            if (InputRebindManager.Instance == null) return;
            InputRebindManager.Instance.OnBindingsChanged -= RefreshAllVisuals;
            InputRebindManager.Instance.OnBindingsChanged += RefreshAllVisuals;
            InputRebindManager.Instance.OnDeviceSchemeChanged -= HandleDeviceChanged;
            InputRebindManager.Instance.OnDeviceSchemeChanged += HandleDeviceChanged;
        }

        private void HandleDeviceChanged(bool usingGamepad)
        {
            RefreshDeviceStatus();
        }

        private void OnSensitivityChanged(float value)
        {
            if (InputRebindManager.Instance != null)
            {
                InputRebindManager.Instance.CameraSensitivity = value;
            }
            if (sensitivityValueText != null)
            {
                sensitivityValueText.text = $"{Mathf.RoundToInt(value * 100f)}%";
            }
        }

        public void OnResetDefaultsClicked()
        {
            if (InputRebindManager.Instance != null)
            {
                InputRebindManager.Instance.ResetAllBindingsToDefaults();
            }
            AudioManager.Instance?.PlayUiClick();
            RefreshAllVisuals();
            SetFeedback("Controlos repostos para os padrões de fábrica!");
        }

        private void EnsureRowsBuilt()
        {
            if (_built || listContentRoot == null) return;
            _built = true;

            if (tmpFont == null) tmpFont = TMP_Settings.defaultFontAsset;

            for (int i = listContentRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(listContentRoot.GetChild(i).gameObject);
            }
            _rows.Clear();

            string currentCategory = string.Empty;
            for (int i = 0; i < InputRebindManager.RebindableActions.Length; i++)
            {
                RebindableActionInfo info = InputRebindManager.RebindableActions[i];
                if (info.Category != currentCategory)
                {
                    currentCategory = info.Category;
                    BuildCategoryHeader(currentCategory);
                }

                BuildActionRow(info);
            }
        }

        private void BuildCategoryHeader(string title)
        {
            GameObject go = new GameObject($"Header_{title}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(listContentRoot, false);
            go.GetComponent<LayoutElement>().preferredHeight = 36f;

            Image img = go.GetComponent<Image>();
            if (rowSprite != null)
            {
                img.sprite = rowSprite;
                img.type = Image.Type.Sliced;
            }
            img.color = ColHeaderBg;

            HorizontalLayoutGroup hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(16, 16, 2, 2);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            CreateText(go.transform, "CatTitle", title, 16f, FontStyles.Bold, new Color(1.00f, 0.88f, 0.45f, 1f), TextAlignmentOptions.MidlineLeft, 340f);
            CreateText(go.transform, "ColKb", "TECLADO / RATO", 14f, FontStyles.Bold, new Color(0.95f, 0.91f, 0.82f, 0.95f), TextAlignmentOptions.Center, 190f);
            CreateText(go.transform, "ColPad", "COMANDO", 14f, FontStyles.Bold, new Color(0.75f, 0.90f, 1.00f, 0.95f), TextAlignmentOptions.Center, 175f);
        }

        private void BuildActionRow(RebindableActionInfo info)
        {
            GameObject row = new GameObject($"RebindRow_{info.MapName}_{info.ActionName}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            row.transform.SetParent(listContentRoot, false);
            row.GetComponent<LayoutElement>().preferredHeight = 48f;

            Image bg = row.GetComponent<Image>();
            if (rowSprite != null)
            {
                bg.sprite = rowSprite;
                bg.type = Image.Type.Sliced;
            }
            bg.color = ColRowCream;

            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(16, 12, 5, 5);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;

            CreateText(row.transform, "ActionLabel", info.DisplayLabel, 18f, FontStyles.Bold, ColTextDark, TextAlignmentOptions.MidlineLeft, 340f);

            (Button kbBtn, Image kbImg, TMP_Text kbTxt) = CreateBindButton(row.transform, "Btn_KB", ColKbBtn, ColTextDark, 190f);
            (Button padBtn, Image padImg, TMP_Text padTxt) = CreateBindButton(row.transform, "Btn_PAD", ColPadBtn, Color.white, 175f);

            int rowIdx = _rows.Count;
            _rows.Add(new RowBindingEntry
            {
                Info = info,
                KbLabel = kbTxt,
                PadLabel = padTxt,
                KbBg = kbImg,
                PadBg = padImg
            });

            kbBtn.onClick.AddListener(() => BeginRebind(rowIdx, isGamepad: false));
            padBtn.onClick.AddListener(() => BeginRebind(rowIdx, isGamepad: true));
        }

        private void BeginRebind(int rowIdx, bool isGamepad)
        {
            if (rowIdx < 0 || rowIdx >= _rows.Count) return;
            InputRebindManager mgr = InputRebindManager.Instance;
            if (mgr == null) return;

            AudioManager.Instance?.PlayUiClick();
            RefreshAllVisuals();

            RowBindingEntry entry = _rows[rowIdx];
            TMP_Text targetLbl = isGamepad ? entry.PadLabel : entry.KbLabel;
            Image targetBg = isGamepad ? entry.PadBg : entry.KbBg;

            if (targetLbl != null) targetLbl.text = isGamepad ? "Prime um botão..." : "Prime uma tecla...";
            if (targetBg != null) targetBg.color = ColListening;
            SetFeedback(isGamepad
                ? $"A aguardar botão do comando para '{entry.Info.DisplayLabel}' (ESC cancela)..."
                : $"A aguardar tecla/rato para '{entry.Info.DisplayLabel}' (ESC cancela)...");

            int bindingIdx = isGamepad ? entry.Info.GamepadBindingIndex : entry.Info.KeyboardBindingIndex;
            mgr.StartInteractiveRebind(
                entry.Info.MapName,
                entry.Info.ActionName,
                bindingIdx,
                isGamepad,
                onCompleted: conflictNote =>
                {
                    AudioManager.Instance?.PlayUiEquip();
                    RefreshAllVisuals();
                    string msg = string.IsNullOrEmpty(conflictNote)
                        ? $"'{entry.Info.DisplayLabel}' atualizado!"
                        : $"'{entry.Info.DisplayLabel}' atualizado ({conflictNote})";
                    SetFeedback(msg);
                },
                onCancelled: () =>
                {
                    AudioManager.Instance?.PlayUiBack();
                    RefreshAllVisuals();
                    SetFeedback("Alteração cancelada.");
                });
        }

        public void RefreshAllVisuals()
        {
            InputRebindManager mgr = InputRebindManager.Instance;
            if (sensitivitySlider != null && mgr != null)
            {
                sensitivitySlider.SetValueWithoutNotify(mgr.CameraSensitivity);
                if (sensitivityValueText != null)
                {
                    sensitivityValueText.text = $"{Mathf.RoundToInt(mgr.CameraSensitivity * 100f)}%";
                }
            }

            for (int i = 0; i < _rows.Count; i++)
            {
                RowBindingEntry r = _rows[i];
                if (r.KbLabel != null)
                {
                    r.KbLabel.text = mgr != null
                        ? mgr.GetBindingDisplayString(r.Info.MapName, r.Info.ActionName, forceGamepad: false)
                        : "---";
                }
                if (r.PadLabel != null)
                {
                    r.PadLabel.text = mgr != null
                        ? mgr.GetBindingDisplayString(r.Info.MapName, r.Info.ActionName, forceGamepad: true)
                        : "---";
                }
                if (r.KbBg != null) r.KbBg.color = ColKbBtn;
                if (r.PadBg != null) r.PadBg.color = ColPadBtn;
            }

            RefreshDeviceStatus();
        }

        private void RefreshDeviceStatus()
        {
            if (deviceStatusText == null) return;
            InputRebindManager mgr = InputRebindManager.Instance;
            bool padConnected = UnityEngine.InputSystem.Gamepad.current != null;
            if (mgr != null && mgr.IsUsingGamepad && padConnected)
            {
                string brand = mgr.IsPlayStationGamepad ? "PlayStation" : "Xbox / PC";
                deviceStatusText.text = $"● Comando ativo ({brand})";
                deviceStatusText.color = new Color(0.32f, 0.86f, 0.44f, 1f);
            }
            else if (padConnected)
            {
                deviceStatusText.text = "● Teclado / Rato  (Comando pronto)";
                deviceStatusText.color = new Color(0.95f, 0.84f, 0.36f, 1f);
            }
            else
            {
                deviceStatusText.text = "● Teclado / Rato";
                deviceStatusText.color = new Color(0.95f, 0.90f, 0.80f, 0.92f);
            }
        }

        private void SetFeedback(string message)
        {
            if (feedbackText != null)
            {
                feedbackText.text = message;
            }
        }

        private TMP_Text CreateText(
            Transform parent, string name, string text, float size, FontStyles style, Color color,
            TextAlignmentOptions align, float width)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            if (width >= 300f) le.flexibleWidth = 1f;

            TMP_Text tmp = go.GetComponent<TMP_Text>();
            if (tmpFont != null) tmp.font = tmpFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            return tmp;
        }

        private (Button btn, Image img, TMP_Text label) CreateBindButton(
            Transform parent, string name, Color bgColor, Color textColor, float width)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 36f;

            Image img = go.GetComponent<Image>();
            if (buttonSprite != null)
            {
                img.sprite = buttonSprite;
                img.type = Image.Type.Sliced;
            }
            img.color = bgColor;

            Button btn = go.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            cb.selectedColor = cb.highlightedColor;
            btn.colors = cb;

            GameObject tgo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tgo.transform.SetParent(go.transform, false);
            RectTransform rt = tgo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(8f, 2f);
            rt.offsetMax = new Vector2(-8f, -2f);

            TMP_Text tmp = tgo.GetComponent<TMP_Text>();
            if (tmpFont != null) tmp.font = tmpFont;
            tmp.text = "---";
            tmp.fontSize = 15f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = textColor;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 11f;
            tmp.fontSizeMax = 16f;

            return (btn, img, tmp);
        }
    }
}
