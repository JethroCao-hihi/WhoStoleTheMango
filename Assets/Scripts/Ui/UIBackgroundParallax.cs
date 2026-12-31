using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Gentle 2D Mouse Parallax + ambient breathing drift for full-screen background artwork (e.g. LoginScene).
    /// Also envelopes the parent Canvas while preserving the artwork's native aspect ratio so 21:9 phones and 4:3 tablets
    /// never stretch or show edge gaps!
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
        [SerializeField] private bool preserveSpriteAspect = true;

        private RectTransform rectTransform;
        private RectTransform parentRect;
        private Image targetImage;
        private Vector2 baseAnchoredPos;
        private Vector3 baseScale = Vector3.one;
        private Vector2 smoothedNorm;
        private Vector2 lastParentSize = new Vector2(-1f, -1f);
        private bool cached;

        private void Awake() => CacheBase();

        private void OnEnable()
        {
            CacheBase();
            lastParentSize = new Vector2(-1f, -1f);
            ApplyAspectEnvelopeIfNeeded();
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

        private void OnRectTransformDimensionsChange()
        {
            ApplyAspectEnvelopeIfNeeded();
        }

        private void Update()
        {
            if (!cached || rectTransform == null)
                return;

            ApplyAspectEnvelopeIfNeeded();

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

        private void ApplyAspectEnvelopeIfNeeded()
        {
            if (!preserveSpriteAspect || rectTransform == null) return;
            if (parentRect == null) parentRect = rectTransform.parent as RectTransform;
            if (parentRect == null) return;

            Vector2 pSize = parentRect.rect.size;
            if (pSize.x <= 1f || pSize.y <= 1f) return;
            if (Mathf.Abs(pSize.x - lastParentSize.x) < 0.5f && Mathf.Abs(pSize.y - lastParentSize.y) < 0.5f)
                return;

            lastParentSize = pSize;

            float spriteAspect = 16f / 9f;
            if (targetImage == null) targetImage = GetComponent<Image>();
            if (targetImage != null && targetImage.sprite != null && targetImage.sprite.rect.height > 0f)
                spriteAspect = targetImage.sprite.rect.width / targetImage.sprite.rect.height;

            float parentAspect = pSize.x / pSize.y;
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.pivot = new Vector2(0.5f, 0.5f);

            if (parentAspect > spriteAspect)
            {
                // Wider than art (e.g. 20:9 iPhone Landscape): match width, expand height so art never stretches!
                float targetH = pSize.x / spriteAspect;
                rectTransform.sizeDelta = new Vector2(0f, Mathf.Max(0f, targetH - pSize.y));
            }
            else
            {
                // Taller/narrower than art (e.g. 4:3 iPad or Portrait): match height, expand width!
                float targetW = pSize.y * spriteAspect;
                rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, targetW - pSize.x), 0f);
            }
        }

        private void CacheBase()
        {
            if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
            if (parentRect == null && rectTransform != null) parentRect = rectTransform.parent as RectTransform;
            if (targetImage == null) targetImage = GetComponent<Image>();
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
