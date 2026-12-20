using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlushWorld.Networking;

namespace PlushWorld.UI
{
    /// <summary>
    /// Orchestrates all 5 PlushWorld Main Menu screens with smooth elastic transitions,
    /// full Mouse + Keyboard + Gamepad navigation (New Input System),
    /// 3D camera framing between Main Menu and Peluches customization, and Lobby/Arena launches.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        private static readonly Color[] SkinPreviewColors =
        {
            new Color(1.00f, 1.00f, 1.00f, 1f), // Padrão
            new Color(0.70f, 0.90f, 1.00f, 1f), // Azul Céu
            new Color(0.74f, 1.00f, 0.78f, 1f), // Menta
            new Color(1.00f, 0.76f, 0.86f, 1f), // Rosa
            new Color(1.00f, 0.82f, 0.62f, 1f), // Pêssego
            new Color(0.84f, 0.76f, 1.00f, 1f), // Lavanda
            new Color(0.70f, 1.00f, 0.96f, 1f), // Ciano
            new Color(1.00f, 0.72f, 0.72f, 1f)  // Coral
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

        [Header("3D Mascot & Camera")]
        [SerializeField] private MenuPlushMascot mascot;
        [SerializeField] private CharacterRotator characterRotator;
        [SerializeField] private Transform menuCameraTransform;
        [SerializeField] private Vector3 mainCameraPos = new Vector3(-0.35f, 1.95f, -5.85f);
        [SerializeField] private Vector3 mainCameraEuler = new Vector3(7f, 7f, 0f);
        [SerializeField] private Vector3 wardrobeCameraPos = new Vector3(1.15f, 1.95f, -5.05f);
        [SerializeField] private Vector3 wardrobeCameraEuler = new Vector3(6f, 2f, 0f);

        [Header("TMP Labels")]
        [SerializeField] private TMP_Text selectedColorLabel;
        [SerializeField] private TMP_Text topRightPlayerName;

        private Vector3 _targetCamPos;
        private Quaternion _targetCamRot;
        private int _selectedColorIndex;
        private GameObject _activePanel;

        public void ConfigureReferences(
            GameObject mainPanel,
            GameObject modePopup,
            GameObject lobbies,
            GameObject peluches,
            GameObject options,
            MenuPlushMascot plushMascot,
            CharacterRotator rotator,
            Transform camTransform,
            TMP_Text colorLbl,
            TMP_Text playerNameLbl,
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
            mascot = plushMascot;
            characterRotator = rotator;
            menuCameraTransform = camTransform;
            selectedColorLabel = colorLbl;
            topRightPlayerName = playerNameLbl;
            firstMainMenuButton = firstMainBtn;
            firstModeSelectButton = firstModeBtn;
            firstLobbiesButton = firstLobbiesBtn;
            firstPeluchesButton = firstPeluchesBtn;
            firstOptionsButton = firstOptionsBtn;
        }

        private void Awake()
        {
            _selectedColorIndex = Mathf.Clamp(OnlineSessionController.LocalColorIndex, 0, SkinPreviewColors.Length - 1);
            _targetCamPos = mainCameraPos;
            _targetCamRot = Quaternion.Euler(mainCameraEuler);
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (topRightPlayerName != null)
            {
                topRightPlayerName.text = string.IsNullOrWhiteSpace(OnlineSessionController.LocalPlayerName)
                    ? "Player1"
                    : OnlineSessionController.LocalPlayerName;
            }

            ApplyPreviewColor(_selectedColorIndex);
            ShowMainMenu();
        }

        private void Update()
        {
            if (menuCameraTransform != null)
            {
                float dt = Time.unscaledDeltaTime;
                menuCameraTransform.position = Vector3.Lerp(menuCameraTransform.position, _targetCamPos, dt * 5.5f);
                menuCameraTransform.rotation = Quaternion.Slerp(menuCameraTransform.rotation, _targetCamRot, dt * 5.5f);
            }

            // Escape / Gamepad B returns from sub-screens to Main Menu
            if (_activePanel != null && _activePanel != mainMenuPanel)
            {
                bool escPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
                bool bPressed = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
                if (escPressed || bPressed)
                {
                    ShowMainMenu();
                }
            }
        }

        public void ShowMainMenu()
        {
            SetActivePanel(mainMenuPanel, firstMainMenuButton);
            SetCameraTarget(mainCameraPos, mainCameraEuler);
            if (characterRotator != null) characterRotator.SetRotationEnabled(false);
        }

        public void OpenModeSelect()
        {
            SetActivePanel(modeSelectPopup, firstModeSelectButton);
            SetCameraTarget(mainCameraPos, mainCameraEuler);
            if (characterRotator != null) characterRotator.SetRotationEnabled(false);
            if (mascot != null) mascot.TriggerWaveOrJump();
        }

        public void OpenLobbies()
        {
            SetActivePanel(lobbiesPanel, firstLobbiesButton);
            SetCameraTarget(mainCameraPos, mainCameraEuler);
            if (characterRotator != null) characterRotator.SetRotationEnabled(false);
        }

        public void OpenPeluches()
        {
            SetActivePanel(peluchesPanel, firstPeluchesButton);
            SetCameraTarget(wardrobeCameraPos, wardrobeCameraEuler);
            if (characterRotator != null) characterRotator.SetRotationEnabled(true);
            if (mascot != null) mascot.TriggerWaveOrJump();
        }

        public void OpenOptions()
        {
            SetActivePanel(optionsPanel, firstOptionsButton);
            SetCameraTarget(mainCameraPos, mainCameraEuler);
            if (characterRotator != null) characterRotator.SetRotationEnabled(false);
        }

        public void SelectSkinColor(int index)
        {
            _selectedColorIndex = Mathf.Clamp(index, 0, SkinPreviewColors.Length - 1);
            OnlineSessionController.LocalColorIndex = _selectedColorIndex;
            ApplyPreviewColor(_selectedColorIndex);
            if (mascot != null) mascot.TriggerWaveOrJump();
        }

        public void RotatePreviewMascot()
        {
            if (characterRotator != null) characterRotator.RotateStep(45f);
        }

        public void LaunchLanLobby()
        {
            OnlineSessionController.PendingAutoHost = false;
            SceneManager.LoadScene(OnlineSessionController.LobbySceneName);
        }

        public void LaunchLocalSplitScreen()
        {
            OnlineSessionController.PendingAutoHost = false;
            SceneManager.LoadScene("TestArena");
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void ApplyPreviewColor(int index)
        {
            if (mascot != null && index >= 0 && index < SkinPreviewColors.Length)
            {
                mascot.SetTintColor(SkinPreviewColors[index]);
            }

            if (selectedColorLabel != null && index >= 0 && index < NetworkPlushPlayer.AvailableColorNames.Length)
            {
                selectedColorLabel.text = $"Skin: {NetworkPlushPlayer.AvailableColorNames[index]}";
            }
        }

        private void SetCameraTarget(Vector3 pos, Vector3 euler)
        {
            _targetCamPos = pos;
            _targetCamRot = Quaternion.Euler(euler);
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
                float scale = 0.90f + Mathf.Sin(t * Mathf.PI * 0.65f) * 0.115f;
                if (t >= 1f) scale = 1f;
                panel.localScale = Vector3.one * scale;
                yield return null;
            }
            if (panel != null) panel.localScale = Vector3.one;
        }
    }
}
