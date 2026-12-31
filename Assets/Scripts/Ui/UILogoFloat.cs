using UnityEngine;

namespace MangoHeist.UI
{
    /// <summary>
    /// Gentle idle floating & playful tilt for the Main Menu game logo.
    /// Uses Time.unscaledTime so the motion stays smooth regardless of Time.timeScale.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UILogoFloat : MonoBehaviour
    {
        [Header("Float Motion")]
        [SerializeField, Range(0f, 20f)] private float verticalAmplitude = 7f;
        [SerializeField, Range(0.2f, 4f)] private float floatFrequency = 1.6f;

        [Header("Playful Tilt & Breathing")]
        [SerializeField, Range(0f, 5f)] private float tiltDegrees = 1.4f;
        [SerializeField, Range(0f, 0.06f)] private float scalePulse = 0.018f;

        private RectTransform rectTransform;
        private Vector2 baseAnchoredPos;
        private Vector3 baseScale = Vector3.one;
        private bool cached;

        private void Awake()
        {
            CacheBase();
        }

        private void OnEnable()
        {
            CacheBase();
        }

        private void OnDisable()
        {
            if (cached && rectTransform != null)
            {
                rectTransform.anchoredPosition = baseAnchoredPos;
                rectTransform.localRotation = Quaternion.identity;
                rectTransform.localScale = baseScale;
            }
        }

        private void Update()
        {
            if (!cached || rectTransform == null)
                return;

            float t = Time.unscaledTime * floatFrequency;
            float yOffset = Mathf.Sin(t) * verticalAmplitude;
            float zAngle = Mathf.Sin(t * 0.7f) * tiltDegrees;
            float s = 1f + Mathf.Sin(t * 0.85f) * scalePulse;

            rectTransform.anchoredPosition = baseAnchoredPos + new Vector2(0f, yOffset);
            rectTransform.localRotation = Quaternion.Euler(0f, 0f, zAngle);
            rectTransform.localScale = baseScale * s;
        }

        private void CacheBase()
        {
            if (rectTransform == null)
                rectTransform = GetComponent<RectTransform>();

            if (!cached && rectTransform != null)
            {
                baseAnchoredPos = rectTransform.anchoredPosition;
                baseScale = rectTransform.localScale;
                if (baseScale.sqrMagnitude < 0.001f)
                    baseScale = Vector3.one;
                cached = true;
            }
        }
    }
}
