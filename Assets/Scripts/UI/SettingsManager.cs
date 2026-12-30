using TMPro;
using UnityEngine;
using UnityEngine.UI;
using PlushWorld.Audio;
using PlushWorld.Networking;

namespace PlushWorld.UI
{
    /// <summary>
    /// Saves and applies PlushWorld settings cleanly separated across 5 tabs
    /// (Geral, Áudio, Controlos, Vídeo, Física) via PlayerPrefs.
    /// </summary>
    public class SettingsManager : MonoBehaviour
    {
        private const string KeyLanguage = "PW_Language";
        private const string KeyShowHints = "PW_ShowHints";
        private const string KeyCamSens = "PW_CamSens";
        private const string KeyMasterVol = "PW_MasterVol";
        private const string KeyMusicVol = "PW_MusicVol";
        private const string KeySfxVol = "PW_SfxVol";
        private const string KeyFullscreen = "PW_Fullscreen";
        private const string KeyResolution = "PW_ResIndex";
        private const string KeyQuality = "PW_Quality";
        private const string KeyFpsIndex = "PW_FpsIndex";
        private const string KeyVSync = "PW_VSync";
        private const string KeyPhysicsMode = "PW_PhysicsMode";

        private static readonly string[] LanguageLabels = { "Português (PT)", "English (EN)" };
        private static readonly (int w, int h, string label)[] ResolutionOptions =
        {
            (1920, 1080, "1920 x 1080 (16:9)"),
            (1600,  900, "1600 x 900 (16:9)"),
            (1280,  720, "1280 x 720 (16:9)"),
            (2560, 1440, "2560 x 1440 (16:9)")
        };
        private static readonly int[] FpsOptions = { 60, 120, 144, -1 };
        private static readonly string[] FpsLabels = { "60 FPS", "120 FPS", "144 FPS", "Ilimitado" };
        private static readonly string[] QualityLabels = { "Baixo", "Médio", "Alto" };
        private static readonly string[] PhysicsLabels = { "Leve (8 it.)", "Estável (12 it.)", "Ultra (16 it.)" };

        [Header("Geral")]
        [SerializeField] private TMP_InputField playerNameInput;
        [SerializeField] private TMP_Text languageValueText;
        [SerializeField] private Toggle showHintsToggle;
        [SerializeField] private Slider cameraSensSlider;
        [SerializeField] private TMP_Text cameraSensValue;

        [Header("Áudio")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private TMP_Text masterVolumeValue;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private TMP_Text musicVolumeValue;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private TMP_Text sfxVolumeValue;

        [Header("Vídeo")]
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private TMP_Text resolutionValueText;
        [SerializeField] private TMP_Text qualityValueText;
        [SerializeField] private TMP_Text fpsValueText;
        [SerializeField] private Toggle vsyncToggle;

        [Header("Física")]
        [SerializeField] private TMP_Text physicsValueText;

        [Header("Feedback & Tabs")]
        [SerializeField] private TMP_Text feedbackText;
        [SerializeField] private GameObject[] tabContainers;
        [SerializeField] private Image[] tabButtonImages;

        private int _languageIndex;
        private int _resolutionIndex;
        private int _qualityIndex = 1;
        private int _fpsIndex;
        private int _physicsIndex = 1;
        private float _feedbackClearAt;
        private float _nextSfxPreviewAt;

        public void ConfigureReferences(
            TMP_Text langVal, Toggle hintsTog, Slider camSensSl, TMP_Text camSensVal,
            Slider masterSl, TMP_Text masterVal,
            Slider musicSl, TMP_Text musicVal,
            Slider sfxSl, TMP_Text sfxVal,
            Toggle fsTog, TMP_Text resVal, TMP_Text qualVal, TMP_Text fpsVal, Toggle vsTog,
            TMP_Text physVal,
            TMP_Text feedback,
            GameObject[] tabs, Image[] tabImgs,
            TMP_InputField nameInput = null)
        {
            playerNameInput = nameInput;
            languageValueText = langVal;
            showHintsToggle = hintsTog;
            cameraSensSlider = camSensSl;
            cameraSensValue = camSensVal;

            masterVolumeSlider = masterSl;
            masterVolumeValue = masterVal;
            musicVolumeSlider = musicSl;
            musicVolumeValue = musicVal;
            sfxVolumeSlider = sfxSl;
            sfxVolumeValue = sfxVal;

            fullscreenToggle = fsTog;
            resolutionValueText = resVal;
            qualityValueText = qualVal;
            fpsValueText = fpsVal;
            vsyncToggle = vsTog;

            physicsValueText = physVal;
            feedbackText = feedback;
            tabContainers = tabs;
            tabButtonImages = tabImgs;
        }

        private void Awake()
        {
            LoadAndApply();
            BindListeners();
            SelectTab(0);
        }

        private void Update()
        {
            if (feedbackText != null && _feedbackClearAt > 0f && Time.unscaledTime >= _feedbackClearAt)
            {
                feedbackText.text = string.Empty;
                _feedbackClearAt = 0f;
            }
        }

        private void BindListeners()
        {
            if (playerNameInput != null)
            {
                playerNameInput.onEndEdit.AddListener(OnPlayerNameEdited);
            }
            if (cameraSensSlider != null) cameraSensSlider.onValueChanged.AddListener(OnCamSensChanged);
            if (masterVolumeSlider != null) masterVolumeSlider.onValueChanged.AddListener(OnMasterChanged);
            if (musicVolumeSlider != null) musicVolumeSlider.onValueChanged.AddListener(OnMusicChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.AddListener(OnSfxChanged);
        }

        private void OnPlayerNameEdited(string rawName)
        {
            string saved = SessionLaunchConfig.SavePlayerName(rawName, saveToDisk: true);
            if (playerNameInput != null && playerNameInput.text != saved)
            {
                playerNameInput.SetTextWithoutNotify(saved);
            }
        }

        public void SelectTab(int index)
        {
            if (tabContainers != null)
            {
                for (int i = 0; i < tabContainers.Length; i++)
                {
                    if (tabContainers[i] != null) tabContainers[i].SetActive(i == index);
                }
            }

            if (tabButtonImages != null)
            {
                for (int i = 0; i < tabButtonImages.Length; i++)
                {
                    if (tabButtonImages[i] == null) continue;
                    tabButtonImages[i].color = i == index
                        ? new Color(1.00f, 0.78f, 0.24f, 1f)
                        : new Color(0.56f, 0.42f, 0.30f, 1f);
                }
            }
        }

        public void CycleLanguage(int delta)
        {
            _languageIndex = ((_languageIndex + delta) % LanguageLabels.Length + LanguageLabels.Length) % LanguageLabels.Length;
            RefreshCycleLabels();
        }

        public void CycleResolution(int delta)
        {
            _resolutionIndex = ((_resolutionIndex + delta) % ResolutionOptions.Length + ResolutionOptions.Length) % ResolutionOptions.Length;
            RefreshCycleLabels();
        }

        public void CycleQuality(int delta)
        {
            _qualityIndex = ((_qualityIndex + delta) % QualityLabels.Length + QualityLabels.Length) % QualityLabels.Length;
            RefreshCycleLabels();
        }

        public void CycleFps(int delta)
        {
            _fpsIndex = ((_fpsIndex + delta) % FpsLabels.Length + FpsLabels.Length) % FpsLabels.Length;
            RefreshCycleLabels();
        }

        public void CyclePhysics(int delta)
        {
            _physicsIndex = ((_physicsIndex + delta) % PhysicsLabels.Length + PhysicsLabels.Length) % PhysicsLabels.Length;
            RefreshCycleLabels();
        }

        public void ResetToDefaults()
        {
            if (playerNameInput != null) playerNameInput.SetTextWithoutNotify(SessionLaunchConfig.DefaultPlayerName);
            SessionLaunchConfig.SavePlayerName(SessionLaunchConfig.DefaultPlayerName, saveToDisk: false);
            _languageIndex = 0;
            if (showHintsToggle != null) showHintsToggle.isOn = true;
            if (cameraSensSlider != null) cameraSensSlider.value = 0.50f;
            if (masterVolumeSlider != null) masterVolumeSlider.value = 0.80f;
            if (musicVolumeSlider != null) musicVolumeSlider.value = 0.65f;
            if (sfxVolumeSlider != null) sfxVolumeSlider.value = 0.85f;
            if (fullscreenToggle != null) fullscreenToggle.isOn = true;
            _resolutionIndex = 0;
            _qualityIndex = 1;
            _fpsIndex = 0;
            if (vsyncToggle != null) vsyncToggle.isOn = true;
            _physicsIndex = 1;

            PlushWorld.Input.InputRebindManager.Instance?.ResetAllBindingsToDefaults();
            RefreshAllLabels();
            SaveAndApply();
            ShowFeedback("Predefinições restauradas!");
        }

        public void SaveAndApply()
        {
            string playerName = playerNameInput != null
                ? SessionLaunchConfig.SavePlayerName(playerNameInput.text, saveToDisk: false)
                : SessionLaunchConfig.GetSavedPlayerName();
            if (playerNameInput != null && playerNameInput.text != playerName)
            {
                playerNameInput.SetTextWithoutNotify(playerName);
            }

            bool hints = showHintsToggle == null || showHintsToggle.isOn;
            float camSens = cameraSensSlider != null ? cameraSensSlider.value : 0.50f;
            float master = masterVolumeSlider != null ? masterVolumeSlider.value : 0.80f;
            float music = musicVolumeSlider != null ? musicVolumeSlider.value : 0.65f;
            float sfx = sfxVolumeSlider != null ? sfxVolumeSlider.value : 0.85f;
            bool fs = fullscreenToggle == null || fullscreenToggle.isOn;
            bool vsync = vsyncToggle == null || vsyncToggle.isOn;

            PlayerPrefs.SetInt(KeyLanguage, _languageIndex);
            PlayerPrefs.SetInt(KeyShowHints, hints ? 1 : 0);
            PlayerPrefs.SetFloat(KeyCamSens, camSens);
            PlayerPrefs.SetFloat(KeyMasterVol, master);
            PlayerPrefs.SetFloat(KeyMusicVol, music);
            PlayerPrefs.SetFloat(KeySfxVol, sfx);
            PlayerPrefs.SetInt(KeyFullscreen, fs ? 1 : 0);
            PlayerPrefs.SetInt(KeyResolution, _resolutionIndex);
            PlayerPrefs.SetInt(KeyQuality, _qualityIndex);
            PlayerPrefs.SetInt(KeyFpsIndex, _fpsIndex);
            PlayerPrefs.SetInt(KeyVSync, vsync ? 1 : 0);
            PlayerPrefs.SetInt(KeyPhysicsMode, _physicsIndex);
            PlayerPrefs.Save();

            ApplyRuntimeSettings(master, music, sfx, fs, vsync);
            ShowFeedback("Alterações guardadas!");
        }

        public void LoadAndApply()
        {
            string savedName = SessionLaunchConfig.GetSavedPlayerName();
            if (playerNameInput != null) playerNameInput.SetTextWithoutNotify(savedName);

            _languageIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyLanguage, 0), 0, LanguageLabels.Length - 1);
            bool hints = PlayerPrefs.GetInt(KeyShowHints, 1) == 1;
            float camSens = PlayerPrefs.GetFloat(KeyCamSens, 0.50f);
            float master = PlayerPrefs.GetFloat(KeyMasterVol, 0.80f);
            float music = PlayerPrefs.GetFloat(KeyMusicVol, 0.65f);
            float sfx = PlayerPrefs.GetFloat(KeySfxVol, 0.85f);
            bool fs = PlayerPrefs.GetInt(KeyFullscreen, 1) == 1;
            _resolutionIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyResolution, 0), 0, ResolutionOptions.Length - 1);
            _qualityIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, 1), 0, QualityLabels.Length - 1);
            _fpsIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyFpsIndex, 0), 0, FpsLabels.Length - 1);
            bool vsync = PlayerPrefs.GetInt(KeyVSync, 1) == 1;
            _physicsIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyPhysicsMode, 1), 0, PhysicsLabels.Length - 1);

            if (showHintsToggle != null) showHintsToggle.SetIsOnWithoutNotify(hints);
            if (cameraSensSlider != null) cameraSensSlider.SetValueWithoutNotify(camSens);
            if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(master);
            if (musicVolumeSlider != null) musicVolumeSlider.SetValueWithoutNotify(music);
            if (sfxVolumeSlider != null) sfxVolumeSlider.SetValueWithoutNotify(sfx);
            if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(fs);
            if (vsyncToggle != null) vsyncToggle.SetIsOnWithoutNotify(vsync);

            RefreshAllLabels();
            ApplyRuntimeSettings(master, music, sfx, fs, vsync);
        }

        private void ApplyRuntimeSettings(float masterVol, float musicVol, float sfxVol, bool fullscreen, bool vsync)
        {
            AudioListener.volume = Mathf.Clamp01(masterVol);
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.SetMasterVolume(masterVol);
                AudioManager.Instance.SetMusicVolume(musicVol);
                AudioManager.Instance.SetSfxVolume(sfxVol);
            }
            var res = ResolutionOptions[_resolutionIndex];
            Screen.SetResolution(res.w, res.h, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            QualitySettings.vSyncCount = vsync ? 1 : 0;
            Application.targetFrameRate = FpsOptions[_fpsIndex];

            if (QualitySettings.names.Length > 0)
            {
                int mappedQuality = Mathf.Clamp(
                    Mathf.RoundToInt((_qualityIndex / (float)(QualityLabels.Length - 1)) * (QualitySettings.names.Length - 1)),
                    0,
                    QualitySettings.names.Length - 1);
                QualitySettings.SetQualityLevel(mappedQuality, applyExpensiveChanges: true);
            }

            Physics.defaultSolverIterations = _physicsIndex == 0 ? 8 : (_physicsIndex == 1 ? 12 : 16);
        }

        private void OnCamSensChanged(float val)
        {
            if (cameraSensValue != null) cameraSensValue.text = $"{Mathf.RoundToInt(val * 100f)}%";
        }

        private void OnMasterChanged(float val)
        {
            PlayerPrefs.SetFloat(KeyMasterVol, val);
            AudioListener.volume = val;
            AudioManager.Instance?.SetMasterVolume(val);
            if (masterVolumeValue != null) masterVolumeValue.text = $"{Mathf.RoundToInt(val * 100f)}%";
            PlaySliderPreviewClick();
        }

        private void OnMusicChanged(float val)
        {
            PlayerPrefs.SetFloat(KeyMusicVol, val);
            AudioManager.Instance?.SetMusicVolume(val);
            if (musicVolumeValue != null) musicVolumeValue.text = $"{Mathf.RoundToInt(val * 100f)}%";
        }

        private void OnSfxChanged(float val)
        {
            PlayerPrefs.SetFloat(KeySfxVol, val);
            AudioManager.Instance?.SetSfxVolume(val);
            if (sfxVolumeValue != null) sfxVolumeValue.text = $"{Mathf.RoundToInt(val * 100f)}%";
            PlaySliderPreviewClick();
        }

        private void PlaySliderPreviewClick()
        {
            if (Time.unscaledTime < _nextSfxPreviewAt) return;
            _nextSfxPreviewAt = Time.unscaledTime + 0.16f;
            AudioManager.Instance?.PlayUiClick();
        }

        private void RefreshAllLabels()
        {
            if (cameraSensSlider != null && cameraSensValue != null)
                cameraSensValue.text = $"{Mathf.RoundToInt(cameraSensSlider.value * 100f)}%";
            if (masterVolumeSlider != null && masterVolumeValue != null)
                masterVolumeValue.text = $"{Mathf.RoundToInt(masterVolumeSlider.value * 100f)}%";
            if (musicVolumeSlider != null && musicVolumeValue != null)
                musicVolumeValue.text = $"{Mathf.RoundToInt(musicVolumeSlider.value * 100f)}%";
            if (sfxVolumeSlider != null && sfxVolumeValue != null)
                sfxVolumeValue.text = $"{Mathf.RoundToInt(sfxVolumeSlider.value * 100f)}%";
            RefreshCycleLabels();
        }

        private void RefreshCycleLabels()
        {
            if (languageValueText != null) languageValueText.text = LanguageLabels[_languageIndex];
            if (resolutionValueText != null) resolutionValueText.text = ResolutionOptions[_resolutionIndex].label;
            if (qualityValueText != null) qualityValueText.text = QualityLabels[_qualityIndex];
            if (fpsValueText != null) fpsValueText.text = FpsLabels[_fpsIndex];
            if (physicsValueText != null) physicsValueText.text = PhysicsLabels[_physicsIndex];
        }

        private void ShowFeedback(string msg)
        {
            if (feedbackText == null) return;
            feedbackText.text = msg;
            _feedbackClearAt = Time.unscaledTime + 2.6f;
        }
    }
}
