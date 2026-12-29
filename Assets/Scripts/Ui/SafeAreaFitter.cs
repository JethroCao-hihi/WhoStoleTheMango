using UnityEngine;

namespace MangoHeist.UI
{
    /// <summary>
    /// Insets critical UI to Screen.safeArea for notched mobile devices and ultrawide displays.
    /// Recomputes only when screen dimensions, orientation, or safeArea actually change.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform rectTransform;
        private Rect lastSafeArea = new Rect(-1f, -1f, -1f, -1f);
        private Vector2Int lastScreenSize = new Vector2Int(-1, -1);
        private ScreenOrientation lastOrientation = ScreenOrientation.AutoRotation;

        private void Awake()
        {
            rectTransform = GetComponent<RectTransform>();
            ApplySafeAreaIfChanged();
        }

        private void OnEnable()
        {
            if (rectTransform == null)
                rectTransform = GetComponent<RectTransform>();
            lastScreenSize = new Vector2Int(-1, -1);
            ApplySafeAreaIfChanged();
        }

        private void Update()
        {
            // Fast 2-field check so Unity Device Simulator rotations & Safe Area toggle update on the exact frame!
            if (Screen.width != lastScreenSize.x || Screen.height != lastScreenSize.y || Screen.safeArea != lastSafeArea)
                ApplySafeAreaIfChanged();
        }

        private void OnRectTransformDimensionsChange()
        {
            ApplySafeAreaIfChanged();
        }

        public void ApplySafeAreaIfChanged()
        {
            if (rectTransform == null)
                return;

            int w = Screen.width;
            int h = Screen.height;
            if (w <= 0 || h <= 0)
                return;

            Rect safe = Screen.safeArea;
            ScreenOrientation orientation = Screen.orientation;

            if (safe == lastSafeArea &&
                lastScreenSize.x == w &&
                lastScreenSize.y == h &&
                orientation == lastOrientation)
            {
                return;
            }

            lastSafeArea = safe;
            lastScreenSize = new Vector2Int(w, h);
            lastOrientation = orientation;

            Vector2 anchorMin = safe.position;
            Vector2 anchorMax = safe.position + safe.size;

            anchorMin.x = Mathf.Clamp01(anchorMin.x / w);
            anchorMin.y = Mathf.Clamp01(anchorMin.y / h);
            anchorMax.x = Mathf.Clamp01(anchorMax.x / w);
            anchorMax.y = Mathf.Clamp01(anchorMax.y / h);

            rectTransform.anchorMin = anchorMin;
            rectTransform.anchorMax = anchorMax;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }
    }
}
