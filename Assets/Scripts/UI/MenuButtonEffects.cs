using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using PlushWorld.Audio;

namespace PlushWorld.UI
{
    /// <summary>
    /// Tactile fabric/cardboard hover & click animations for PlushWorld menu buttons:
    /// elastic scale, Z-axis wobble, stitch highlight fade, selection indicator, procedural/clip SFX,
    /// and UnityEvents to trigger 3D mascot reactions (e.g. Gira waving on "PELUCHES").
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class MenuButtonEffects : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler,
        ISelectHandler, IDeselectHandler
    {
        [Header("Escala e Balanço (Tecido)")]
        [SerializeField] private float hoverScale = 1.06f;
        [SerializeField] private float pressScale = 0.95f;
        [SerializeField] private float scaleSmoothSpeed = 14f;
        [SerializeField] private float wobbleAngle = 2.6f;
        [SerializeField] private float wobbleFrequency = 14f;
        [SerializeField] private float wobbleDamping = 7f;

        [Header("Cor e Costuras")]
        [SerializeField] private Graphic targetGraphic;
        [SerializeField] private Color hoverTint = new Color(1.08f, 1.08f, 1.08f, 1f);
        [SerializeField] private CanvasGroup stitchHighlight;
        [SerializeField] private GameObject selectionIndicator;

        [Header("Áudio")]
        [SerializeField] private AudioSource audioSource;
        [SerializeField] private AudioClip hoverPopClip;
        [SerializeField] private AudioClip clickClip;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.65f;

        [Header("Eventos")]
        public UnityEvent onHighlightEnter = new UnityEvent();
        public UnityEvent onHighlightExit = new UnityEvent();

        private static AudioClip _fallbackPopClip;
        private static AudioClip _fallbackClickClip;

        private RectTransform _rect;
        private Vector3 _baseScale;
        private Color _baseColor = Color.white;
        private bool _isHovered;
        private bool _isSelected;
        private bool _isPressed;
        private float _wobbleTimer;
        private float _wobbleAmplitude;

        private bool IsHighlighted => _isHovered || _isSelected;

        public void ConfigureReferences(
            Graphic graphic,
            CanvasGroup stitchGroup,
            GameObject indicator,
            AudioSource source,
            AudioClip hoverClip = null,
            AudioClip clickAudioClip = null,
            float customHoverScale = -1f,
            float customWobbleAngle = -1f)
        {
            targetGraphic = graphic;
            stitchHighlight = stitchGroup;
            selectionIndicator = indicator;
            audioSource = source;
            if (hoverClip != null) hoverPopClip = hoverClip;
            if (clickAudioClip != null) clickClip = clickAudioClip;
            if (customHoverScale > 0f) hoverScale = customHoverScale;
            if (customWobbleAngle >= 0f) wobbleAngle = customWobbleAngle;
        }

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            _baseScale = _rect.localScale;
            if (targetGraphic == null) targetGraphic = GetComponent<Graphic>();
            if (targetGraphic != null) _baseColor = targetGraphic.color;

            if (stitchHighlight != null) stitchHighlight.alpha = 0f;
            if (selectionIndicator != null) selectionIndicator.SetActive(false);

            EnsureFallbackClips();
        }

        private void OnDisable()
        {
            _isHovered = false;
            _isSelected = false;
            _isPressed = false;
            _wobbleAmplitude = 0f;
            if (_rect != null)
            {
                _rect.localScale = _baseScale;
                _rect.localRotation = Quaternion.identity;
            }
            if (targetGraphic != null) targetGraphic.color = _baseColor;
            if (stitchHighlight != null) stitchHighlight.alpha = 0f;
            if (selectionIndicator != null) selectionIndicator.SetActive(false);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            float targetMul = _isPressed ? pressScale : (IsHighlighted ? hoverScale : 1f);
            _rect.localScale = Vector3.Lerp(_rect.localScale, _baseScale * targetMul, dt * scaleSmoothSpeed);

            if (_wobbleAmplitude > 0.02f)
            {
                _wobbleTimer += dt * wobbleFrequency;
                _wobbleAmplitude = Mathf.Lerp(_wobbleAmplitude, 0f, dt * wobbleDamping);
                float angle = Mathf.Sin(_wobbleTimer) * _wobbleAmplitude;
                _rect.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            else
            {
                _rect.localRotation = Quaternion.Lerp(_rect.localRotation, Quaternion.identity, dt * 14f);
            }

            if (targetGraphic != null)
            {
                Color desired = IsHighlighted
                    ? new Color(
                        Mathf.Clamp01(_baseColor.r * hoverTint.r),
                        Mathf.Clamp01(_baseColor.g * hoverTint.g),
                        Mathf.Clamp01(_baseColor.b * hoverTint.b),
                        _baseColor.a)
                    : _baseColor;
                targetGraphic.color = Color.Lerp(targetGraphic.color, desired, dt * 12f);
            }

            if (stitchHighlight != null)
            {
                float targetAlpha = IsHighlighted ? 1f : 0f;
                stitchHighlight.alpha = Mathf.Lerp(stitchHighlight.alpha, targetAlpha, dt * 12f);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            bool wasHighlighted = IsHighlighted;
            _isHovered = true;
            if (!wasHighlighted) TriggerHighlightStart();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            _isPressed = false;
            if (!IsHighlighted) TriggerHighlightEnd();
        }

        public void OnSelect(BaseEventData eventData)
        {
            bool wasHighlighted = IsHighlighted;
            _isSelected = true;
            if (!wasHighlighted) TriggerHighlightStart();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _isSelected = false;
            if (!IsHighlighted) TriggerHighlightEnd();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _isPressed = true;
            _wobbleAmplitude = wobbleAngle * 0.85f;
            _wobbleTimer = 0f;
            if (GetComponent<UIButtonSound>() != null) return; // UIButtonSound handles click SFX cleanly without doubling
            if (AudioManager.Instance != null)
            {
                bool isBack = name.IndexOf("Back", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                              name.IndexOf("Voltar", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                              name.IndexOf("Quit", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (isBack) AudioManager.Instance.PlayUiBack();
                else AudioManager.Instance.PlayUiClick();
            }
            else
            {
                PlayClip(clickClip != null ? clickClip : _fallbackClickClip, 1.0f);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _isPressed = false;
        }

        private void TriggerHighlightStart()
        {
            _wobbleTimer = 0f;
            _wobbleAmplitude = wobbleAngle;
            if (selectionIndicator != null) selectionIndicator.SetActive(true);
            if (GetComponent<UIButtonSound>() == null)
            {
                if (AudioManager.Instance != null) AudioManager.Instance.PlayUiHover();
                else PlayClip(hoverPopClip != null ? hoverPopClip : _fallbackPopClip, Random.Range(0.95f, 1.06f));
            }
            onHighlightEnter?.Invoke();
        }

        private void TriggerHighlightEnd()
        {
            if (selectionIndicator != null) selectionIndicator.SetActive(false);
            onHighlightExit?.Invoke();
        }

        private void PlayClip(AudioClip clip, float pitch)
        {
            if (clip == null) return;
            if (audioSource == null)
            {
                audioSource = FindFirstObjectByType<AudioSource>();
            }
            if (audioSource == null) return;

            float sfxMul = PlayerPrefs.GetFloat("PW_SfxVol", 0.85f);
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, sfxVolume * sfxMul);
        }

        private static void EnsureFallbackClips()
        {
            if (_fallbackPopClip == null)
            {
                _fallbackPopClip = CreateSoftToneClip("UI_SoftPop", 0.065f, 440f, 680f);
            }
            if (_fallbackClickClip == null)
            {
                _fallbackClickClip = CreateSoftToneClip("UI_TactileClick", 0.055f, 520f, 300f);
            }
        }

        private static AudioClip CreateSoftToneClip(string clipName, float duration, float startHz, float endHz)
        {
            const int sampleRate = 22050;
            int samples = Mathf.Max(64, Mathf.RoundToInt(sampleRate * duration));
            float[] data = new float[samples];
            float phase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)samples;
                float env = Mathf.Sin(t * Mathf.PI) * (1f - t * 0.45f);
                float freq = Mathf.Lerp(startHz, endHz, t);
                phase += (2f * Mathf.PI * freq) / sampleRate;
                data[i] = Mathf.Sin(phase) * env * 0.35f;
            }
            AudioClip clip = AudioClip.Create(clipName, samples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
