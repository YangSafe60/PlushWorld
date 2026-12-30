using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using PlushWorld.Audio;

namespace PlushWorld.UI
{
    public enum PlushBannerType
    {
        Countdown = 0,
        FinalLap = 1,
        Eliminated = 2,
        Victory = 3,
        Info = 4
    }

    /// <summary>
    /// Unified cartoon arcade announcement banner HUD for all PlushWorld scenes
    /// (Lobby, Map_TheClawMachine, Map_BackyardNightmare, Map_PlushCircuit).
    /// Zero dark/red background boxes — crisp bold TextMeshPro typography with thick #2A1B12
    /// outline, drop shadow, thematic vertical color gradients, elastic pop-in bounce (0.6 -> 1.12 -> 1.0),
    /// and smooth fade-out.
    /// </summary>
    [DefaultExecutionOrder(-850)]
    public class PlushBannerHUD : MonoBehaviour
    {
        private static readonly Color OutlineDarkBrown = new Color(0.165f, 0.106f, 0.071f, 1f); // #2A1B12
        private static readonly Color UnderlayShadow = new Color(0.10f, 0.05f, 0.02f, 0.85f);

        public static PlushBannerHUD Instance { get; private set; }

        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private RectTransform _contentRoot;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _subtitleText;
        private Material _titleMatInstance;
        private Material _subtitleMatInstance;

        private string _currentTitle = string.Empty;
        private string _currentSubtitle = string.Empty;
        private PlushBannerType _currentType = PlushBannerType.Countdown;
        private float _animElapsed;
        private float _holdUntilTime = -10f;
        private float _fadeOutElapsed;
        private bool _isShowing;
        private bool _isFadingOut;
        private float _pulseAmp;

        private const float PopInDuration = 0.25f;
        private const float FadeOutDuration = 0.25f;

        public bool IsBannerVisible => _isShowing || _isFadingOut;
        public string CurrentTitle => _currentTitle;
        public string CurrentSubtitle => _currentSubtitle;

        public static PlushBannerHUD EnsureInstance()
        {
            if (Instance != null) return Instance;
            PlushBannerHUD existing = FindFirstObjectByType<PlushBannerHUD>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("PlushWorld_BannerHUD");
            Instance = go.AddComponent<PlushBannerHUD>();
            return Instance;
        }

        /// <summary>
        /// Displays a clean floating cartoon announcement banner with thematic colors, thick outline,
        /// drop shadow, elastic pop-in bounce, and automatic smooth fade-out.
        /// </summary>
        public static void ShowBanner(
            string title,
            string subtitle = null,
            PlushBannerType type = PlushBannerType.Countdown,
            float duration = 2.0f)
        {
            PlushBannerHUD hud = EnsureInstance();
            hud.ShowInternal(title, subtitle, type, duration);
        }

        public static void HideBanner(bool immediate = false)
        {
            if (Instance == null) return;
            Instance.HideInternal(immediate);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildOverlayCanvas();
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (_titleMatInstance != null) Destroy(_titleMatInstance);
            if (_subtitleMatInstance != null) Destroy(_subtitleMatInstance);
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Clear any leftover banner cleanly when transitioning between scenes
            HideInternal(immediate: true);
            TryUpgradeFontFromScene();
        }

        private void BuildOverlayCanvas()
        {
            GameObject canvasGo = new GameObject("Canvas_PlushBannerHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 120;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Zero background Image — strictly transparent container with CanvasGroup for fade-in/fade-out!
            GameObject rootGo = new GameObject("BannerContent", typeof(RectTransform), typeof(CanvasGroup));
            rootGo.transform.SetParent(canvasGo.transform, false);
            _contentRoot = rootGo.GetComponent<RectTransform>();
            _contentRoot.anchorMin = new Vector2(0.5f, 0.76f);
            _contentRoot.anchorMax = new Vector2(0.5f, 0.76f);
            _contentRoot.pivot = new Vector2(0.5f, 0.5f);
            _contentRoot.anchoredPosition = Vector2.zero;
            _contentRoot.sizeDelta = new Vector2(1500f, 220f);

            _canvasGroup = rootGo.GetComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = false;
            _canvasGroup.blocksRaycasts = false;

            TMP_FontAsset font = ResolveCartoonFont();

            // Main Title TMP (76pt bold uppercase, thick #2A1B12 outline + drop shadow)
            GameObject titleGo = new GameObject("Banner_Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(_contentRoot, false);
            RectTransform trt = titleGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 0.34f);
            trt.anchorMax = new Vector2(1f, 1f);
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;

            _titleText = titleGo.GetComponent<TextMeshProUGUI>();
            _titleText.alignment = TextAlignmentOptions.Center;
            _titleText.fontStyle = FontStyles.Bold | FontStyles.UpperCase;
            _titleText.fontSize = 78f;
            _titleText.enableAutoSizing = true;
            _titleText.fontSizeMin = 44f;
            _titleText.fontSizeMax = 84f;
            _titleText.textWrappingMode = TextWrappingModes.NoWrap;
            _titleText.raycastTarget = false;

            // Optional Subtitle TMP (36pt cream/white with soft dark outline)
            GameObject subGo = new GameObject("Banner_Subtitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            subGo.transform.SetParent(_contentRoot, false);
            RectTransform srt = subGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(1f, 0.38f);
            srt.offsetMin = Vector2.zero;
            srt.offsetMax = Vector2.zero;

            _subtitleText = subGo.GetComponent<TextMeshProUGUI>();
            _subtitleText.alignment = TextAlignmentOptions.Center;
            _subtitleText.fontStyle = FontStyles.Bold;
            _subtitleText.fontSize = 36f;
            _subtitleText.color = new Color(0.99f, 0.96f, 0.89f, 1f);
            _subtitleText.textWrappingMode = TextWrappingModes.NoWrap;
            _subtitleText.raycastTarget = false;

            ApplyFontAndOutlineMaterials(font);
            _contentRoot.gameObject.SetActive(false);
        }

        private TMP_FontAsset ResolveCartoonFont()
        {
            PlushAudioCatalog catalog = AudioManager.Instance != null ? AudioManager.Instance.Catalog : PlushAudioCatalog.LoadDefault();
            if (catalog != null && catalog.bannerFont != null) return catalog.bannerFont;

            TMP_FontAsset res = Resources.Load<TMP_FontAsset>("Fonts/Fredoka-Bold SDF");
            if (res != null) return res;

            foreach (TMP_Text t in FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
            {
                if (t != null && t.font != null && t.font.name.Contains("Fredoka"))
                {
                    return t.font;
                }
            }
            return TMP_Settings.defaultFontAsset;
        }

        private void TryUpgradeFontFromScene()
        {
            if (_titleText == null) return;
            if (_titleText.font != null && _titleText.font.name.Contains("Fredoka")) return;
            TMP_FontAsset font = ResolveCartoonFont();
            if (font != null)
            {
                ApplyFontAndOutlineMaterials(font);
            }
        }

        private void ApplyFontAndOutlineMaterials(TMP_FontAsset font)
        {
            if (font == null || _titleText == null || _subtitleText == null) return;

            _titleText.font = font;
            _subtitleText.font = font;

            if (_titleMatInstance != null) Destroy(_titleMatInstance);
            if (_subtitleMatInstance != null) Destroy(_subtitleMatInstance);

            if (font.material != null)
            {
                _titleMatInstance = new Material(font.material);
                ConfigureCartoonTextMaterial(_titleMatInstance, outlineWidth: 0.26f, shadowOffsetY: -0.55f);
                _titleText.fontSharedMaterial = _titleMatInstance;

                _subtitleMatInstance = new Material(font.material);
                ConfigureCartoonTextMaterial(_subtitleMatInstance, outlineWidth: 0.20f, shadowOffsetY: -0.40f);
                _subtitleText.fontSharedMaterial = _subtitleMatInstance;
            }
        }

        private static void ConfigureCartoonTextMaterial(Material mat, float outlineWidth, float shadowOffsetY)
        {
            mat.EnableKeyword("OUTLINE_ON");
            if (mat.HasProperty(ShaderUtilities.ID_OutlineWidth))
                mat.SetFloat(ShaderUtilities.ID_OutlineWidth, outlineWidth);
            if (mat.HasProperty(ShaderUtilities.ID_OutlineColor))
                mat.SetColor(ShaderUtilities.ID_OutlineColor, OutlineDarkBrown);
            if (mat.HasProperty(ShaderUtilities.ID_FaceDilate))
                mat.SetFloat(ShaderUtilities.ID_FaceDilate, 0.08f);

            mat.EnableKeyword("UNDERLAY_ON");
            if (mat.HasProperty(ShaderUtilities.ID_UnderlayColor))
                mat.SetColor(ShaderUtilities.ID_UnderlayColor, UnderlayShadow);
            if (mat.HasProperty(ShaderUtilities.ID_UnderlayOffsetX))
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.30f);
            if (mat.HasProperty(ShaderUtilities.ID_UnderlayOffsetY))
                mat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, shadowOffsetY);
            if (mat.HasProperty(ShaderUtilities.ID_UnderlaySoftness))
                mat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.20f);
        }

        private void ShowInternal(string title, string subtitle, PlushBannerType type, float duration)
        {
            if (_contentRoot == null || _titleText == null) return;
            TryUpgradeFontFromScene();

            string safeTitle = title ?? string.Empty;
            string safeSub = subtitle ?? string.Empty;
            bool sameTitleAndType = _isShowing && !_isFadingOut && _currentTitle == safeTitle && _currentType == type;
            bool subtitleChanged = safeSub != _currentSubtitle;

            _currentTitle = safeTitle;
            _currentSubtitle = safeSub;
            _currentType = type;

            _titleText.text = safeTitle;
            ApplyThemeColors(type);

            bool hasSub = !string.IsNullOrWhiteSpace(safeSub);
            _subtitleText.gameObject.SetActive(hasSub);
            if (hasSub) _subtitleText.text = safeSub;

            _contentRoot.gameObject.SetActive(true);
            _isShowing = true;
            _isFadingOut = false;
            _fadeOutElapsed = 0f;
            _holdUntilTime = Time.unscaledTime + Mathf.Max(0.25f, duration);
            _pulseAmp = type == PlushBannerType.FinalLap ? 0.045f : 0f;

            if (!sameTitleAndType)
            {
                // Full juicy bounce pop-in (0.60 -> 1.12 -> 1.00)
                _animElapsed = 0f;
                _contentRoot.localScale = Vector3.one * 0.60f;
                _canvasGroup.alpha = 0f;
            }
            else if (subtitleChanged)
            {
                // Crisp subtle tick bounce when countdown subtitle ticks (3 -> 2 -> 1)
                _animElapsed = PopInDuration * 0.55f;
            }
        }

        private void HideInternal(bool immediate)
        {
            if (_contentRoot == null) return;
            if (immediate)
            {
                _isShowing = false;
                _isFadingOut = false;
                _canvasGroup.alpha = 0f;
                _contentRoot.gameObject.SetActive(false);
            }
            else if (_isShowing)
            {
                _isShowing = false;
                _isFadingOut = true;
                _fadeOutElapsed = 0f;
            }
        }

        private void ApplyThemeColors(PlushBannerType type)
        {
            _titleText.enableVertexGradient = true;
            switch (type)
            {
                case PlushBannerType.Countdown:
                    // Warm golden yellow (#FFD447) -> rich orange (#FF9F1C)
                    _titleText.color = Color.white;
                    _titleText.colorGradient = new VertexGradient(
                        new Color(1.00f, 0.88f, 0.32f, 1f),
                        new Color(1.00f, 0.88f, 0.32f, 1f),
                        new Color(1.00f, 0.62f, 0.11f, 1f),
                        new Color(1.00f, 0.62f, 0.11f, 1f));
                    break;

                case PlushBannerType.FinalLap:
                    // Bright gold -> fiery orange-red
                    _titleText.color = Color.white;
                    _titleText.colorGradient = new VertexGradient(
                        new Color(1.00f, 0.92f, 0.30f, 1f),
                        new Color(1.00f, 0.92f, 0.30f, 1f),
                        new Color(1.00f, 0.45f, 0.10f, 1f),
                        new Color(1.00f, 0.45f, 0.10f, 1f));
                    break;

                case PlushBannerType.Eliminated:
                    // Vibrant coral red (#FF4D4D) — text only, zero dark box!
                    _titleText.color = Color.white;
                    _titleText.colorGradient = new VertexGradient(
                        new Color(1.00f, 0.42f, 0.40f, 1f),
                        new Color(1.00f, 0.42f, 0.40f, 1f),
                        new Color(0.92f, 0.18f, 0.20f, 1f),
                        new Color(0.92f, 0.18f, 0.20f, 1f));
                    break;

                case PlushBannerType.Victory:
                    // Festive mint green (#4ADE80 -> #16C76E)
                    _titleText.color = Color.white;
                    _titleText.colorGradient = new VertexGradient(
                        new Color(0.45f, 0.98f, 0.62f, 1f),
                        new Color(0.45f, 0.98f, 0.62f, 1f),
                        new Color(0.14f, 0.80f, 0.44f, 1f),
                        new Color(0.14f, 0.80f, 0.44f, 1f));
                    break;

                default:
                    _titleText.color = Color.white;
                    _titleText.colorGradient = new VertexGradient(
                        new Color(1.00f, 0.98f, 0.92f, 1f),
                        new Color(1.00f, 0.98f, 0.92f, 1f),
                        new Color(0.98f, 0.86f, 0.62f, 1f),
                        new Color(0.98f, 0.86f, 0.62f, 1f));
                    break;
            }
        }

        private void Update()
        {
            if (!_isShowing && !_isFadingOut) return;
            float dt = Time.unscaledDeltaTime;

            if (_isShowing)
            {
                _animElapsed += dt;
                float scale;
                if (_animElapsed < PopInDuration)
                {
                    float t = _animElapsed / PopInDuration;
                    // Smooth 2-stage overshoot: 0.60 -> 1.12 (at t=0.62) -> 1.00 (at t=1.0)
                    if (t < 0.62f)
                    {
                        float u = t / 0.62f;
                        scale = Mathf.Lerp(0.60f, 1.12f, 1f - (1f - u) * (1f - u));
                    }
                    else
                    {
                        float u = (t - 0.62f) / 0.38f;
                        scale = Mathf.Lerp(1.12f, 1.00f, u * u * (3f - 2f * u));
                    }
                    _canvasGroup.alpha = Mathf.Clamp01(_animElapsed / 0.12f);
                }
                else
                {
                    scale = 1.0f + (_pulseAmp > 0f ? Mathf.Sin((_animElapsed - PopInDuration) * 8.5f) * _pulseAmp : 0f);
                    _canvasGroup.alpha = 1f;
                }

                _contentRoot.localScale = Vector3.one * scale;

                if (Time.unscaledTime >= _holdUntilTime)
                {
                    _isShowing = false;
                    _isFadingOut = true;
                    _fadeOutElapsed = 0f;
                }
            }
            else if (_isFadingOut)
            {
                _fadeOutElapsed += dt;
                float u = Mathf.Clamp01(_fadeOutElapsed / FadeOutDuration);
                _canvasGroup.alpha = 1f - u;
                _contentRoot.localScale = Vector3.one * Mathf.Lerp(1.0f, 0.92f, u);

                if (u >= 1f)
                {
                    _isFadingOut = false;
                    _contentRoot.gameObject.SetActive(false);
                }
            }
        }
    }
}
