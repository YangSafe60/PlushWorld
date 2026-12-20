using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using PlushWorld.Networking;
using PlushWorld.UI;

namespace PlushWorld.Lobby
{
    /// <summary>
    /// Floor trigger zone in front of the Industrial Wardrobe lockers in LobbyArena.
    /// When the local player steps into the zone, it opens the PlushWorld Peluches customization menu.
    /// Requires exiting the zone (plus a short cooldown) before re-opening so it never loops.
    /// </summary>
    public class LobbyWardrobeZone : MonoBehaviour
    {
        private static readonly Color[] SwatchColors =
        {
            new Color(0.98f, 0.82f, 0.28f, 1f),
            new Color(0.45f, 0.78f, 0.98f, 1f),
            new Color(0.48f, 0.90f, 0.62f, 1f),
            new Color(0.98f, 0.58f, 0.76f, 1f),
            new Color(0.98f, 0.66f, 0.36f, 1f),
            new Color(0.72f, 0.56f, 0.98f, 1f),
            new Color(0.38f, 0.88f, 0.86f, 1f),
            new Color(0.96f, 0.46f, 0.46f, 1f)
        };

        private static readonly string[] SwatchNames =
        {
            "Amarelo", "Azul Céu", "Menta", "Rosa", "Pêssego", "Lavanda", "Ciano", "Coral"
        };

        [Header("UI Assets")]
        [SerializeField] private Sprite cardboardFrameSprite;
        [SerializeField] private Sprite creamPanelSprite;
        [SerializeField] private Sprite buttonSprite;
        [SerializeField] private Sprite giraPortraitSprite;
        [SerializeField] private TMP_FontAsset tmpFont;
        [SerializeField] private float reopenCooldown = 1.0f;

        private GameObject _overlayCanvas;
        private TMP_Text _selectedSkinLabel;
        private NetworkPlushPlayer _activeLocalPlayer;
        private bool _isOpen;
        private bool _playerInsideZone;
        private bool _mustExitBeforeReopen;
        private float _cooldownUntil;

        public void ConfigureAssets(
            Sprite frameSpr,
            Sprite creamSpr,
            Sprite btnSpr,
            Sprite giraPortrait,
            TMP_FontAsset fontAsset)
        {
            cardboardFrameSprite = frameSpr;
            creamPanelSprite = creamSpr;
            buttonSprite = btnSpr;
            giraPortraitSprite = giraPortrait;
            tmpFont = fontAsset;
        }

        private void Update()
        {
            if (!_isOpen) return;

            bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool bBtn = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
            if (esc || bBtn)
            {
                CloseWardrobeMenu();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            NetworkPlushPlayer player = other.GetComponentInParent<NetworkPlushPlayer>();
            if (player == null) return;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && !player.IsOwner) return;

            _playerInsideZone = true;
            if (_isOpen || _mustExitBeforeReopen || Time.unscaledTime < _cooldownUntil) return;

            _activeLocalPlayer = player;
            OpenWardrobeMenu();
        }

        private void OnTriggerExit(Collider other)
        {
            NetworkPlushPlayer player = other.GetComponentInParent<NetworkPlushPlayer>();
            if (player == null) return;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && !player.IsOwner) return;

            _playerInsideZone = false;
            _mustExitBeforeReopen = false;
        }

        private void OpenWardrobeMenu()
        {
            EnsureOverlayBuilt();
            if (_overlayCanvas == null) return;

            _isOpen = true;
            _overlayCanvas.SetActive(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            int currentCol = _activeLocalPlayer != null
                ? Mathf.Clamp(_activeLocalPlayer.ColorIndex.Value, 0, SwatchNames.Length - 1)
                : Mathf.Clamp(OnlineSessionController.LocalColorIndex, 0, SwatchNames.Length - 1);
            UpdateSelectedLabel(currentCol);
        }

        public void CloseWardrobeMenu()
        {
            _isOpen = false;
            if (_overlayCanvas != null) _overlayCanvas.SetActive(false);

            _mustExitBeforeReopen = _playerInsideZone;
            _cooldownUntil = Time.unscaledTime + reopenCooldown;

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void SelectColor(int idx)
        {
            idx = Mathf.Clamp(idx, 0, SwatchNames.Length - 1);
            OnlineSessionController.LocalColorIndex = idx;
            UpdateSelectedLabel(idx);

            if (_activeLocalPlayer != null)
            {
                if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening && _activeLocalPlayer.IsSpawned)
                {
                    _activeLocalPlayer.SetColorIndexRpc(idx);
                }
                else
                {
                    _activeLocalPlayer.ServerCycleColor(0);
                }
            }
        }

        private void UpdateSelectedLabel(int idx)
        {
            if (_selectedSkinLabel != null)
            {
                _selectedSkinLabel.text = $"Skin Atual: {SwatchNames[Mathf.Clamp(idx, 0, SwatchNames.Length - 1)]}";
            }
        }

        private void EnsureOverlayBuilt()
        {
            if (_overlayCanvas != null) return;

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem_Wardrobe");
                es.AddComponent<EventSystem>();
                es.AddComponent<InputSystemUIInputModule>();
            }

            _overlayCanvas = new GameObject("Canvas_LobbyPeluchesMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = _overlayCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler = _overlayCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Subtle dim backdrop
            GameObject dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dim.transform.SetParent(_overlayCanvas.transform, false);
            RectTransform drt = dim.GetComponent<RectTransform>();
            drt.anchorMin = Vector2.zero;
            drt.anchorMax = Vector2.one;
            drt.offsetMin = Vector2.zero;
            drt.offsetMax = Vector2.zero;
            dim.GetComponent<Image>().color = new Color(0.10f, 0.08f, 0.06f, 0.55f);

            // Outer Cardboard Frame + Inner Cream Stitched Panel
            GameObject frame = new GameObject("WardrobePanel", typeof(RectTransform), typeof(Image));
            frame.transform.SetParent(_overlayCanvas.transform, false);
            RectTransform frt = frame.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0.5f, 0.5f);
            frt.anchorMax = new Vector2(0.5f, 0.5f);
            frt.sizeDelta = new Vector2(920f, 620f);
            Image fImg = frame.GetComponent<Image>();
            fImg.sprite = cardboardFrameSprite != null ? cardboardFrameSprite : creamPanelSprite;
            fImg.type = fImg.sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            fImg.color = fImg.sprite != null ? Color.white : new Color(0.71f, 0.54f, 0.36f, 1f);

            GameObject inner = new GameObject("InnerCream", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(frame.transform, false);
            RectTransform irt = inner.GetComponent<RectTransform>();
            irt.anchorMin = Vector2.zero;
            irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(18f, 18f);
            irt.offsetMax = new Vector2(-18f, -18f);
            Image iImg = inner.GetComponent<Image>();
            iImg.sprite = creamPanelSprite;
            iImg.type = creamPanelSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            iImg.color = creamPanelSprite != null ? Color.white : new Color(0.96f, 0.94f, 0.89f, 1f);

            CreateTmp(inner.transform, "Title", "VESTIÁRIO — PELUCHES", 36f, new Color(0.35f, 0.20f, 0.10f, 1f), TextAlignmentOptions.Top, new Vector2(0f, 0f), new Vector2(0f, -24f));

            // Left: Gira Portrait Card
            GameObject giraCard = new GameObject("GiraCard", typeof(RectTransform), typeof(Image));
            giraCard.transform.SetParent(inner.transform, false);
            RectTransform grt = giraCard.GetComponent<RectTransform>();
            grt.anchorMin = new Vector2(0f, 0.5f);
            grt.anchorMax = new Vector2(0f, 0.5f);
            grt.pivot = new Vector2(0f, 0.5f);
            grt.anchoredPosition = new Vector2(46f, 10f);
            grt.sizeDelta = new Vector2(260f, 320f);
            Image gcImg = giraCard.GetComponent<Image>();
            gcImg.sprite = buttonSprite;
            gcImg.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            gcImg.color = new Color(1.00f, 0.84f, 0.34f, 1f);

            if (giraPortraitSprite != null)
            {
                GameObject pGo = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
                pGo.transform.SetParent(giraCard.transform, false);
                RectTransform prt = pGo.GetComponent<RectTransform>();
                prt.anchorMin = new Vector2(0.5f, 1f);
                prt.anchorMax = new Vector2(0.5f, 1f);
                prt.pivot = new Vector2(0.5f, 1f);
                prt.anchoredPosition = new Vector2(0f, -24f);
                prt.sizeDelta = new Vector2(200f, 200f);
                Image pImg = pGo.GetComponent<Image>();
                pImg.sprite = giraPortraitSprite;
                pImg.preserveAspect = true;
            }
            CreateTmp(giraCard.transform, "GiraName", "Gira (Girafa)", 24f, new Color(0.30f, 0.17f, 0.08f, 1f), TextAlignmentOptions.Bottom, new Vector2(10f, 24f), new Vector2(-10f, -10f));

            // Right: Skin/Color Grid
            _selectedSkinLabel = CreateTmp(inner.transform, "SelectedSkin", "Skin Atual: Amarelo", 22f, new Color(0.42f, 0.26f, 0.14f, 1f), TextAlignmentOptions.TopLeft, new Vector2(346f, 0f), new Vector2(-36f, -94f));

            GameObject gridGo = new GameObject("ColorGrid", typeof(RectTransform), typeof(GridLayoutGroup));
            gridGo.transform.SetParent(inner.transform, false);
            RectTransform swrt = gridGo.GetComponent<RectTransform>();
            swrt.anchorMin = Vector2.zero;
            swrt.anchorMax = Vector2.one;
            swrt.offsetMin = new Vector2(346f, 118f);
            swrt.offsetMax = new Vector2(-42f, -138f);
            GridLayoutGroup grid = gridGo.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(230f, 70f);
            grid.spacing = new Vector2(16f, 14f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;

            for (int i = 0; i < SwatchColors.Length; i++)
            {
                int idx = i;
                GameObject sw = new GameObject($"Color_{SwatchNames[i]}", typeof(RectTransform), typeof(Image), typeof(Button));
                sw.transform.SetParent(gridGo.transform, false);
                Image sImg = sw.GetComponent<Image>();
                sImg.sprite = buttonSprite;
                sImg.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
                sImg.color = SwatchColors[i];
                Button sBtn = sw.GetComponent<Button>();
                sBtn.onClick.AddListener(() => SelectColor(idx));
                sw.AddComponent<MenuButtonEffects>().ConfigureReferences(sImg, null, null, null);
                CreateTmp(sw.transform, "Lbl", SwatchNames[i], 20f, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero);
            }

            // Confirm & Close Button
            GameObject confirmGo = new GameObject("Btn_Confirm", typeof(RectTransform), typeof(Image), typeof(Button));
            confirmGo.transform.SetParent(inner.transform, false);
            RectTransform crt = confirmGo.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(1f, 0f);
            crt.anchorMax = new Vector2(1f, 0f);
            crt.pivot = new Vector2(1f, 0f);
            crt.anchoredPosition = new Vector2(-42f, 28f);
            crt.sizeDelta = new Vector2(300f, 62f);
            Image cImg = confirmGo.GetComponent<Image>();
            cImg.sprite = buttonSprite;
            cImg.type = buttonSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            cImg.color = new Color(0.30f, 0.76f, 0.32f, 1f);
            confirmGo.GetComponent<Button>().onClick.AddListener(CloseWardrobeMenu);
            confirmGo.AddComponent<MenuButtonEffects>().ConfigureReferences(cImg, null, null, null);
            CreateTmp(confirmGo.transform, "Lbl", "CONFIRMAR E VOLTAR", 20f, Color.white, TextAlignmentOptions.Center, Vector2.zero, Vector2.zero);

            _overlayCanvas.SetActive(false);
        }

        private TMP_Text CreateTmp(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions align, Vector2 offMin, Vector2 offMax)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            if (tmpFont != null) t.font = tmpFont;
            t.text = text;
            t.fontSize = size;
            t.fontStyle = FontStyles.Bold;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            return t;
        }
    }
}
