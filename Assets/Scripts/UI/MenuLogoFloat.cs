using UnityEngine;

namespace PlushWorld.UI
{
    /// <summary>
    /// Gentle plush breathing scale (1.00 -> 1.03) and soft vertical float animation
    /// for the main Menu Logo_PlushWorld image.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class MenuLogoFloat : MonoBehaviour
    {
        [SerializeField] private float scaleAmplitude = 0.015f;
        [SerializeField] private float floatAmplitudePx = 4.5f;
        [SerializeField] private float frequency = 1.85f;

        private RectTransform _rect;
        private Vector2 _baseAnchoredPos;
        private Vector3 _baseScale;

        private void Awake()
        {
            _rect = GetComponent<RectTransform>();
            _baseAnchoredPos = _rect.anchoredPosition;
            _baseScale = _rect.localScale;
        }

        private void Update()
        {
            float t = Time.unscaledTime * frequency;
            // Smooth 1.00 .. 1.03 breathing scale
            float s = 1.0f + (Mathf.Sin(t) * 0.5f + 0.5f) * (scaleAmplitude * 2f);
            float dy = Mathf.Sin(t * 0.85f + 0.4f) * floatAmplitudePx;

            _rect.localScale = _baseScale * s;
            _rect.anchoredPosition = _baseAnchoredPos + new Vector2(0f, dy);
        }
    }
}
