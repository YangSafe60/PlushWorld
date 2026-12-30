using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlushWorld.Audio;
using PlushWorld.Networking;

namespace PlushWorld.UI
{
    /// <summary>
    /// Orchestrates all 5 PlushWorld Main Menu screens with smooth 3D workshop camera
    /// transitions (`MenuCameraController`), live 5-character pedestal showcase
    /// (`MenuCharacterShowcase`), Mouse + Keyboard + Gamepad navigation, and Lobby/Arena launches.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        private static readonly Color[] SkinPreviewColors =
        {
            new Color(1.00f, 1.00f, 1.00f, 1f),
            new Color(0.70f, 0.90f, 1.00f, 1f),
            new Color(0.74f, 1.00f, 0.78f, 1f),
            new Color(1.00f, 0.76f, 0.86f, 1f),
            new Color(1.00f, 0.82f, 0.62f, 1f),
            new Color(0.84f, 0.76f, 1.00f, 1f),
            new Color(0.70f, 1.00f, 0.96f, 1f),
            new Color(1.00f, 0.72f, 0.72f, 1f)
        };

        private static readonly string[] CharacterShortNames =
        {
            "Gira (Girafa)",
            "Bento (Urso)",
            "Dino (Dinossauro)",
            "Pipoca (Coelho)",
            "Tico (Elefante)"
        };

        [Header("Panels")]
        [SerializeField] private GameObject mainMenuPanel;
        [SerializeField] private GameObject modeSelectPopup;
        [SerializeField] private GameObject lobbiesPanel;
        [SerializeField] private GameObject peluchesPanel;
        [SerializeField] private GameObject optionsPanel;

        [Header("First Selected Buttons (Keyboard / Gamepad)")]
        [SerializeField] private GameObject firstMainMenuButton;
        [SerializeField] private GameObject firstModeSelectButton;
        [SerializeField] private GameObject firstLobbiesButton;
        [SerializeField] private GameObject firstPeluchesButton;
        [SerializeField] private GameObject firstOptionsButton;

        [Header("3D Workshop Camera & Character Showcase")]
        [SerializeField] private MenuCameraController cameraController;
        [SerializeField] private MenuCharacterShowcase characterShowcase;
        [SerializeField] private CharacterRotator characterRotator;

        [Header("TMP Labels & Character Cards")]
        [SerializeField] private TMP_Text selectedColorLabel;
        [SerializeField] private TMP_Text topRightPlayerName;
        [SerializeField] private Image[] characterCardBackgrounds;

        private int _selectedColorIndex;
        private int _selectedCharacterIndex;
        private GameObject _activePanel;

        public void ConfigureWorkshopReferences(
            GameObject mainPanel,
            GameObject modePopup,
            GameObject lobbies,
            GameObject peluches,
            GameObject options,
            MenuCameraController camCtrl,
            MenuCharacterShowcase showcase,
            CharacterRotator rotator,
            TMP_Text selectedCharLbl,
            TMP_Text playerNameLbl,
            Image[] charCardBgs,
            GameObject firstMainBtn = null,
            GameObject firstModeBtn = null,
            GameObject firstLobbiesBtn = null,
            GameObject firstPeluchesBtn = null,
            GameObject firstOptionsBtn = null)
        {
            mainMenuPanel = mainPanel;
            modeSelectPopup = modePopup;
            lobbiesPanel = lobbies;
            peluchesPanel = peluches;
            optionsPanel = options;
            cameraController = camCtrl;
            characterShowcase = showcase;
            characterRotator = rotator;
            selectedColorLabel = selectedCharLbl;
            topRightPlayerName = playerNameLbl;
            characterCardBackgrounds = charCardBgs;
            firstMainMenuButton = firstMainBtn;
            firstModeSelectButton = firstModeBtn;
            firstLobbiesButton = firstLobbiesBtn;
            firstPeluchesButton = firstPeluchesBtn;
            firstOptionsButton = firstOptionsBtn;
        }

        private void Awake()
        {
            _selectedColorIndex = Mathf.Clamp(OnlineSessionController.LocalColorIndex, 0, SkinPreviewColors.Length - 1);
            _selectedCharacterIndex = Mathf.Clamp(OnlineSessionController.LocalCharacterIndex, 0, CharacterShortNames.Length - 1);
            SessionLaunchConfig.GetSavedPlayerName();
        }

        private void OnEnable()
        {
            SessionLaunchConfig.OnPlayerNameChanged += RefreshPlayerNameBadge;
            if (OnlineMultiplayerManager.Instance != null)
            {
                OnlineMultiplayerManager.Instance.OnOnlineStatusChanged += HandleOnlineStatusChanged;
            }
        }

        private void OnDisable()
        {
            SessionLaunchConfig.OnPlayerNameChanged -= RefreshPlayerNameBadge;
            if (OnlineMultiplayerManager.Instance != null)
            {
                OnlineMultiplayerManager.Instance.OnOnlineStatusChanged -= HandleOnlineStatusChanged;
            }
        }

        private void HandleOnlineStatusChanged(bool isOnline)
        {
            RefreshPlayerNameBadge(SessionLaunchConfig.GetSavedPlayerName());
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            RefreshPlayerNameBadge(SessionLaunchConfig.GetSavedPlayerName());

            if (characterShowcase != null)
            {
                characterShowcase.ShowCharacterOnPedestal(_selectedCharacterIndex, triggerBounce: false);
            }
            UpdateCharacterCardVisuals(_selectedCharacterIndex);
            ShowMainMenu();
            if (cameraController != null) cameraController.SetView(MenuScreenView.MainMenu, immediate: true);
        }

        public void RefreshPlayerNameBadge(string playerName)
        {
            if (topRightPlayerName != null)
            {
                string safe = SessionLaunchConfig.SanitizePlayerName(playerName);
                OnlineMultiplayerManager mgr = OnlineMultiplayerManager.Instance;
                string statusLabel = mgr == null
                    ? "Offline"
                    : (mgr.IsOnlineReady ? "Online" : (mgr.IsInitializing ? "A ligar..." : "Offline"));
                topRightPlayerName.text = $"● {safe}  |  {statusLabel}";
            }
        }

        private void Update()
        {
            // Escape / Gamepad B returns from sub-screens to Main Menu (unless currently listening for a keybind!)
            if (_activePanel != null && _activePanel != mainMenuPanel)
            {
                if (PlushWorld.Input.InputRebindManager.Instance != null && PlushWorld.Input.InputRebindManager.Instance.IsRebinding)
                {
                    return;
                }
                bool escPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
                bool bPressed = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
                if (escPressed || bPressed)
                {
                    AudioManager.Instance?.PlayUiBack();
                    ShowMainMenu();
                }
            }
        }

        public void ShowMainMenu()
        {
            SetActivePanel(mainMenuPanel, firstMainMenuButton);
            if (cameraController != null) cameraController.SetView(MenuScreenView.MainMenu);
            if (characterShowcase != null) characterShowcase.SetActiveScreen(MenuScreenView.MainMenu);
            if (characterRotator != null) characterRotator.SetRotationEnabled(false);
        }

        public void OpenModeSelect()
        {
            SetActivePanel(modeSelectPopup, firstModeSelectButton);
            if (cameraController != null) cameraController.SetView(MenuScreenView.ModeSelect);
            if (characterShowcase != null)
            {
                characterShowcase.SetActiveScreen(MenuScreenView.ModeSelect);
                characterShowcase.TriggerHeroBounce();
            }
            if (characterRotator != null) characterRotator.SetRotationEnabled(false);
        }

        public void OpenLobbies()
        {
            SetActivePanel(lobbiesPanel, firstLobbiesButton);
            if (cameraController != null) cameraController.SetView(MenuScreenView.Lobbies);
            if (characterShowcase != null) characterShowcase.SetActiveScreen(MenuScreenView.Lobbies);
            if (characterRotator != null) characterRotator.SetRotationEnabled(false);
        }

        public void OpenPeluches()
        {
            SetActivePanel(peluchesPanel, firstPeluchesButton);
            if (cameraController != null) cameraController.SetView(MenuScreenView.Characters);
            if (characterShowcase != null)
            {
                characterShowcase.SetActiveScreen(MenuScreenView.Characters);
                characterShowcase.ShowCharacterOnPedestal(_selectedCharacterIndex, triggerBounce: true);
            }
            if (characterRotator != null) characterRotator.SetRotationEnabled(true);
            UpdateCharacterCardVisuals(_selectedCharacterIndex);
        }

        public void OpenOptions()
        {
            SetActivePanel(optionsPanel, firstOptionsButton);
            if (cameraController != null) cameraController.SetView(MenuScreenView.Options);
            if (characterShowcase != null)
            {
                characterShowcase.SetActiveScreen(MenuScreenView.Options);
                characterShowcase.ShowOptionsWrenchGira();
            }
            if (characterRotator != null)
            {
                characterRotator.SetRotationEnabled(false);
                characterRotator.ResetRotation();
            }
        }

        public void SelectCharacter(int index)
        {
            _selectedCharacterIndex = Mathf.Clamp(index, 0, CharacterShortNames.Length - 1);
            OnlineSessionController.LocalCharacterIndex = _selectedCharacterIndex;
            if (characterShowcase != null)
            {
                characterShowcase.ShowCharacterOnPedestal(_selectedCharacterIndex, triggerBounce: true);
            }
            UpdateCharacterCardVisuals(_selectedCharacterIndex);
            AudioManager.Instance?.PlayUiEquip();
        }

        public void ConfirmSelectedCharacter()
        {
            OnlineSessionController.LocalCharacterIndex = _selectedCharacterIndex;
            if (selectedColorLabel != null)
            {
                selectedColorLabel.text = $"Equipado: {CharacterShortNames[_selectedCharacterIndex]}!";
            }
            if (characterShowcase != null) characterShowcase.TriggerHeroBounce();
            AudioManager.Instance?.PlayUiEquip();
        }

        public void SelectSkinColor(int index)
        {
            _selectedColorIndex = Mathf.Clamp(index, 0, SkinPreviewColors.Length - 1);
            OnlineSessionController.LocalColorIndex = _selectedColorIndex;
            if (characterShowcase != null) characterShowcase.TriggerHeroBounce();
        }

        public void RotatePreviewMascot()
        {
            if (characterRotator != null) characterRotator.RotateStep(45f);
        }

        public void LaunchLanLobby()
        {
            if (OnlineMultiplayerManager.Instance != null)
            {
                OnlineMultiplayerManager.Instance.StartLanHostAndEnterLobby();
            }
            else
            {
                SessionLaunchConfig.PrepareLanHost();
                SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
            }
        }

        public void LaunchOnlineMultiplayer()
        {
            OpenLobbies();
        }

        public void LaunchLocalSplitScreen()
        {
            SessionLaunchConfig.PrepareHost();
            SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void UpdateCharacterCardVisuals(int selectedIdx)
        {
            if (characterCardBackgrounds != null)
            {
                for (int i = 0; i < characterCardBackgrounds.Length; i++)
                {
                    if (characterCardBackgrounds[i] == null) continue;
                    characterCardBackgrounds[i].color = i == selectedIdx
                        ? new Color(1.00f, 0.87f, 0.42f, 1f)   // Warm golden stitched highlight
                        : new Color(0.98f, 0.95f, 0.88f, 1f);  // Quilted cream
                }
            }

            if (selectedColorLabel != null && selectedIdx >= 0 && selectedIdx < CharacterShortNames.Length)
            {
                selectedColorLabel.text = $"Selecionado: {CharacterShortNames[selectedIdx]}";
            }
        }

        private void SetActivePanel(GameObject target, GameObject firstSelected)
        {
            _activePanel = target;
            GameObject[] all = { mainMenuPanel, modeSelectPopup, lobbiesPanel, peluchesPanel, optionsPanel };
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null) continue;
                bool active = all[i] == target;
                all[i].SetActive(active);
                if (active)
                {
                    StartCoroutine(AnimatePanelPopIn(all[i].transform));
                }
            }

            if (firstSelected != null && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
                EventSystem.current.SetSelectedGameObject(firstSelected);
            }
        }

        private static IEnumerator AnimatePanelPopIn(Transform panel)
        {
            if (panel == null) yield break;
            float elapsed = 0f;
            const float duration = 0.22f;
            while (elapsed < duration && panel != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float scale = 0.92f + Mathf.Sin(t * Mathf.PI * 0.65f) * 0.095f;
                if (t >= 1f) scale = 1f;
                panel.localScale = Vector3.one * scale;
                yield return null;
            }
            if (panel != null) panel.localScale = Vector3.one;
        }
    }
}
