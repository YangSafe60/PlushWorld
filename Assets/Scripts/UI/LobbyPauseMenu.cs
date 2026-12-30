using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlushWorld.Audio;
using PlushWorld.Input;
using PlushWorld.Lobby;
using PlushWorld.Networking;

namespace PlushWorld.UI
{
    /// <summary>
    /// Stitched-cardboard PlushWorld Pause Menu toggled exclusively by ESC (or Gamepad Start)
    /// inside LobbyArena. Replaces the old fixed top-left Menu/Copy bar cleanly.
    /// </summary>
    public class LobbyPauseMenu : MonoBehaviour
    {
        public static LobbyPauseMenu Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance._isOpen;

        [Header("PlushWorld Stitched Theme Assets (Auto-Wired by LobbySetupModule)")]
        [SerializeField] private Sprite cardboardPanelSprite;
        [SerializeField] private Sprite ribbonHeaderSprite;
        [SerializeField] private Sprite buttonSprite;
        [SerializeField] private TMP_FontAsset tmpFont;

        private GameObject _overlayCanvas;
        private TMP_Text _sessionSubtitleText;
        private GameObject _returnToLobbyButtonGo;
        private RectTransform _panelRect;
        private bool _isOpen;

        private static readonly Color ColCardboardTint = new Color(1f, 1f, 1f, 1f);
        private static readonly Color ColCardboardFallback = new Color(0.76f, 0.56f, 0.36f, 0.98f);
        private static readonly Color ColGreen = new Color(0.27f, 0.72f, 0.38f, 1f);
        private static readonly Color ColBlue = new Color(0.24f, 0.54f, 0.80f, 1f);
        private static readonly Color ColCoral = new Color(0.87f, 0.35f, 0.28f, 1f);
        private static readonly Color ColDarkBrown = new Color(0.25f, 0.14f, 0.08f, 1f);

        public void ConfigureAssets(
            Sprite cardboardSpr,
            Sprite ribbonSpr,
            Sprite btnSpr,
            TMP_FontAsset fontAsset)
        {
            cardboardPanelSprite = cardboardSpr;
            ribbonHeaderSprite = ribbonSpr;
            buttonSprite = btnSpr;
            tmpFont = fontAsset;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsurePersistentInstance()
        {
            if (Instance != null) return;
            if (FindFirstObjectByType<LobbyPauseMenu>() != null) return;
            GameObject go = new GameObject("PlushWorld_PauseMenu");
            go.AddComponent<LobbyPauseMenu>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // If the newly loaded scene has pre-wired theme sprites, copy them onto the persistent singleton!
                if (cardboardPanelSprite != null)
                {
                    Instance.ConfigureAssets(cardboardPanelSprite, ribbonHeaderSprite, buttonSprite, tmpFont);
                }
                Destroy(gameObject);
                return;
            }
            Instance = this;
            if (transform.parent != null)
            {
                transform.SetParent(null, false);
            }
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                if (_isOpen)
                {
                    PlushInputHandler.BlockMouseGameplayInput = false;
                }
                Instance = null;
            }
        }

        private void Update()
        {
            // Active in ALL playable scenes (Lobby, Map_TheClawMachine, Map_PlushCircuit); disabled in MainMenu
            if (SceneManager.GetActiveScene().name == "MainMenu")
            {
                if (_isOpen) ClosePauseMenu(lockCursor: false);
                return;
            }

            bool pausePressed = false;
            if (InputRebindManager.Instance != null && !InputRebindManager.Instance.IsRebinding && InputRebindManager.Instance.PlayerPause != null)
            {
                pausePressed = InputRebindManager.Instance.PlayerPause.WasPressedThisFrame();
            }
            else
            {
                pausePressed = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                               (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
            }
            if (!pausePressed) return;

            // If Vestiário is currently open (or just closed by ESC this exact frame), let it own ESC first!
            if (LobbyWardrobeZone.IsAnyOpen || LobbyWardrobeZone.LastClosedFrame == Time.frameCount)
            {
                return;
            }

            if (_isOpen)
            {
                ClosePauseMenu(lockCursor: true);
            }
            else
            {
                OpenPauseMenu();
            }
        }

        public void OpenPauseMenu()
        {
            EnsureOverlayBuilt();
            if (_overlayCanvas == null) return;

            _isOpen = true;
            _overlayCanvas.SetActive(true);
            RefreshSubtitle();
            RefreshSceneButtons();

            PlushInputHandler.BlockMouseGameplayInput = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            AudioManager.Instance?.PlayUiClick();
        }

        public void ReturnToLobby()
        {
            _isOpen = false;
            if (_overlayCanvas != null)
            {
                _overlayCanvas.SetActive(false);
            }

            AudioManager.Instance?.PlayUiClick();
            PlushInputHandler.BlockMouseGameplayInput = false;

            NetworkManager nm = NetworkManager.Singleton;
            if (nm != null && nm.IsListening && nm.IsServer && OnlineSessionController.Instance != null)
            {
                OnlineSessionController.Instance.ReturnToLobby();
                return;
            }

            SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
        }

        private void RefreshSceneButtons()
        {
            bool inMatchMap = !OnlineSessionController.IsInLobbyScene && SceneManager.GetActiveScene().name != "MainMenu";
            NetworkManager nm = NetworkManager.Singleton;
            bool canReturnToLobby = inMatchMap && (nm == null || !nm.IsListening || nm.IsServer);

            if (_returnToLobbyButtonGo != null)
            {
                _returnToLobbyButtonGo.SetActive(canReturnToLobby);
            }
            if (_panelRect != null)
            {
                _panelRect.sizeDelta = new Vector2(540f, canReturnToLobby ? 446f : 356f);
            }
        }

        public void ClosePauseMenu(bool lockCursor = true)
        {
            _isOpen = false;
            if (_overlayCanvas != null)
            {
                _overlayCanvas.SetActive(false);
            }

            PlushInputHandler.BlockMouseGameplayInput = false;
            if (lockCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            AudioManager.Instance?.PlayUiBack();
        }

        public void ExitToMainMenu()
        {
            _isOpen = false;
            if (_overlayCanvas != null)
            {
                _overlayCanvas.SetActive(false);
            }

            AudioManager.Instance?.PlayUiBack();
            PlushInputHandler.BlockMouseGameplayInput = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (OnlineMultiplayerManager.Instance != null)
            {
                OnlineMultiplayerManager.Instance.LeaveCurrentSessionFireAndForget();
            }

            NetworkManager nm = NetworkManager.Singleton;
            if (nm != null && (nm.IsClient || nm.IsServer || nm.IsListening))
            {
                nm.Shutdown();
            }

            SessionLaunchConfig.PrepareHost();
            SceneManager.LoadScene("MainMenu");
        }

        private void RefreshSubtitle()
        {
            if (_sessionSubtitleText == null) return;
            string info = LobbyReadyBoard.ResolveLocalSessionInfoLabel(out _);
            _sessionSubtitleText.text = info;
        }

        private void EnsureOverlayBuilt()
        {
            if (_overlayCanvas != null) return;

            EnsureEventSystem();

            if (tmpFont == null)
            {
                tmpFont = TMP_Settings.defaultFontAsset;
            }

            _overlayCanvas = new GameObject("LobbyPauseMenu_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _overlayCanvas.transform.SetParent(transform, false);

            Canvas canvas = _overlayCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 160;

            CanvasScaler scaler = _overlayCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Dim fullscreen backdrop
            GameObject dimGo = new GameObject("Backdrop_Dim", typeof(RectTransform), typeof(Image));
            dimGo.transform.SetParent(_overlayCanvas.transform, false);
            RectTransform dimRt = dimGo.GetComponent<RectTransform>();
            dimRt.anchorMin = Vector2.zero;
            dimRt.anchorMax = Vector2.one;
            dimRt.offsetMin = Vector2.zero;
            dimRt.offsetMax = Vector2.zero;
            dimGo.GetComponent<Image>().color = new Color(0.06f, 0.05f, 0.09f, 0.64f);

            // Stitched cardboard center panel
            GameObject panelGo = new GameObject("Pause_CardboardPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            panelGo.transform.SetParent(_overlayCanvas.transform, false);
            RectTransform panelRt = panelGo.GetComponent<RectTransform>();
            _panelRect = panelRt;
            panelRt.anchorMin = panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.sizeDelta = new Vector2(540f, 356f);
            panelRt.anchoredPosition = new Vector2(0f, -10f);

            Image panelImg = panelGo.GetComponent<Image>();
            if (cardboardPanelSprite != null)
            {
                panelImg.sprite = cardboardPanelSprite;
                panelImg.type = Image.Type.Sliced;
                panelImg.color = ColCardboardTint;
            }
            else
            {
                panelImg.color = ColCardboardFallback;
            }

            Shadow panelShadow = panelGo.GetComponent<Shadow>();
            panelShadow.effectColor = new Color(0.08f, 0.05f, 0.03f, 0.52f);
            panelShadow.effectDistance = new Vector2(0f, -10f);

            // Hanging stitched header ribbon ("PAUSA")
            GameObject headerGo = new GameObject("Header_Ribbon", typeof(RectTransform), typeof(Image), typeof(Shadow));
            headerGo.transform.SetParent(panelGo.transform, false);
            RectTransform hrt = headerGo.GetComponent<RectTransform>();
            hrt.anchorMin = hrt.anchorMax = new Vector2(0.5f, 1f);
            hrt.pivot = new Vector2(0.5f, 0.5f);
            hrt.sizeDelta = new Vector2(360f, 84f);
            hrt.anchoredPosition = new Vector2(0f, 6f);

            Image headerImg = headerGo.GetComponent<Image>();
            if (ribbonHeaderSprite != null)
            {
                headerImg.sprite = ribbonHeaderSprite;
                headerImg.type = Image.Type.Sliced;
                headerImg.color = Color.white;
            }
            else
            {
                headerImg.color = new Color(0.97f, 0.92f, 0.80f, 1f);
            }

            Shadow hdrShadow = headerGo.GetComponent<Shadow>();
            hdrShadow.effectColor = new Color(0.14f, 0.08f, 0.04f, 0.35f);
            hdrShadow.effectDistance = new Vector2(0f, -5f);

            CreateLabel(headerGo.transform, "Title_Pause", "PAUSA", 38f, ColDarkBrown, FontStyles.Bold, Vector2.zero, new Vector2(320f, 64f));

            // Clean VerticalLayoutGroup for buttons so CONTINUAR / VOLTAR AO LOBBY / SAIR PARA O MENU stay centered!
            GameObject btnStack = new GameObject("ButtonStack", typeof(RectTransform), typeof(VerticalLayoutGroup));
            btnStack.transform.SetParent(panelGo.transform, false);
            RectTransform stackRt = btnStack.GetComponent<RectTransform>();
            stackRt.anchorMin = new Vector2(0.5f, 0f);
            stackRt.anchorMax = new Vector2(0.5f, 1f);
            stackRt.pivot = new Vector2(0.5f, 0.5f);
            stackRt.sizeDelta = new Vector2(390f, -110f);
            stackRt.anchoredPosition = new Vector2(0f, -20f);

            VerticalLayoutGroup vlg = btnStack.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Subtle session mode/code subtitle (informational only)
            _sessionSubtitleText = CreateLabel(
                btnStack.transform,
                "Session_Subtitle",
                "MODO: LOCAL",
                21f,
                new Color(0.32f, 0.19f, 0.10f, 0.92f),
                FontStyles.Bold,
                Vector2.zero,
                new Vector2(390f, 34f));

            // Button 1: CONTINUAR
            CreatePauseButton(
                btnStack.transform,
                "Btn_Continue",
                "CONTINUAR",
                ColGreen,
                Vector2.zero,
                new Vector2(380f, 74f),
                () => ClosePauseMenu(lockCursor: true));

            // Button 2: VOLTAR AO LOBBY (visible in match maps Map_TheClawMachine & Map_PlushCircuit)
            _returnToLobbyButtonGo = CreatePauseButton(
                btnStack.transform,
                "Btn_ReturnToLobby",
                "VOLTAR AO LOBBY",
                ColBlue,
                Vector2.zero,
                new Vector2(380f, 74f),
                ReturnToLobby);

            // Button 3: SAIR PARA O MENU
            CreatePauseButton(
                btnStack.transform,
                "Btn_ExitToMenu",
                "SAIR PARA O MENU",
                ColCoral,
                Vector2.zero,
                new Vector2(380f, 74f),
                ExitToMainMenu);

            _overlayCanvas.SetActive(false);
        }

        private TMP_Text CreateLabel(
            Transform parent,
            string name,
            string text,
            float fontSize,
            Color color,
            FontStyles style,
            Vector2 anchoredPos,
            Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;

            TMP_Text tmp = go.GetComponent<TMP_Text>();
            if (tmpFont != null) tmp.font = tmpFont;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        private GameObject CreatePauseButton(
            Transform parent,
            string name,
            string label,
            Color bgColor,
            Vector2 anchoredPos,
            Vector2 size,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Shadow), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = size.y;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = anchoredPos;

            Image img = go.GetComponent<Image>();
            if (buttonSprite != null)
            {
                img.sprite = buttonSprite;
                img.type = Image.Type.Sliced;
            }
            img.color = bgColor;

            Shadow shadow = go.GetComponent<Shadow>();
            shadow.effectColor = new Color(0.10f, 0.06f, 0.03f, 0.42f);
            shadow.effectDistance = new Vector2(0f, -5f);

            Button btn = go.GetComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.selectedColor = colors.highlightedColor;
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            RectTransform trt = txtGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(16f, 4f);
            trt.offsetMax = new Vector2(-16f, -4f);

            TMP_Text tmp = txtGo.GetComponent<TMP_Text>();
            if (tmpFont != null) tmp.font = tmpFont;
            tmp.text = label;
            tmp.fontSize = 26f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return go;
        }

        private static void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.hideFlags = HideFlags.None;
        }
    }
}
