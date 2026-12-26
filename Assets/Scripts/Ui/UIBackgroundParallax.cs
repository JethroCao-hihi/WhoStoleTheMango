using UnityEngine;
using UnityEngine.InputSystem;

namespace MangoHeist.UI
{
    /// <summary>
    /// Gentle 2D Mouse Parallax + ambient breathing drift for full-screen background artwork (e.g. LoginScene).
    /// Applies a slight overscan scale so edges never expose gaps while shifting opposite the cursor.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIBackgroundParallax : MonoBehaviour
    {
        [SerializeField] private Vector2 maxOffsetPixels = new Vector2(16f, 10f);
        [SerializeField, Range(1f, 1.12f)] private float overscanScale = 1.045f;
        [SerializeField, Range(1f, 12f)] private float smoothSpeed = 4.5f;
        [SerializeField, Range(0f, 6f)] private float breathPixels = 3.5f;
        [SerializeField, Range(0.1f, 1.5f)] private float breathFrequency = 0.45f;

        private RectTransform rectTransform;
        private Vector2 baseAnchoredPos;
        private Vector3 baseScale = Vector3.one;
        private Vector2 smoothedNorm;
        private bool cached;

        private void Awake() => CacheBase();

        private void OnEnable()
        {
            CacheBase();
            if (cached && rectTransform != null)
                rectTransform.localScale = baseScale * overscanScale;
        }

        private void OnDisable()
        {
            if (cached && rectTransform != null)
            {
                rectTransform.anchoredPosition = baseAnchoredPos;
                rectTransform.localScale = baseScale;
            }
        }

        private void Update()
        {
            if (!cached || rectTransform == null)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (dt <= 0f) return;

            Vector2 targetNorm = Vector2.zero;
            if (Application.isFocused && Mouse.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 px = Mouse.current.position.ReadValue();
                float nx = Mathf.Clamp((px.x / Screen.width) * 2f - 1f, -1f, 1f);
                float ny = Mathf.Clamp((px.y / Screen.height) * 2f - 1f, -1f, 1f);
                targetNorm = new Vector2(-nx, -ny);
            }

            float k = 1f - Mathf.Exp(-smoothSpeed * dt);
            smoothedNorm = Vector2.Lerp(smoothedNorm, targetNorm, k);

            float t = Time.unscaledTime * breathFrequency;
            Vector2 breath = new Vector2(Mathf.Sin(t * 0.77f), Mathf.Cos(t * 0.63f)) * breathPixels;
            Vector2 offset = new Vector2(smoothedNorm.x * maxOffsetPixels.x, smoothedNorm.y * maxOffsetPixels.y) + breath;

            rectTransform.anchoredPosition = baseAnchoredPos + offset;
        }

        private void CacheBase()
        {
            if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
            if (!cached && rectTransform != null)
            {
                baseAnchoredPos = rectTransform.anchoredPosition;
                baseScale = rectTransform.localScale;
                if (baseScale.sqrMagnitude < 0.001f) baseScale = Vector3.one;
                cached = true;
            }
        }
    }
}
