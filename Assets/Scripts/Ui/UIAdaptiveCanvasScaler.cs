using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Responsive Expand-mode CanvasScaler helper (works seamlessly in PC, Mobile, Edit Mode, and Unity Device Simulator):
    /// - Uses CanvasScaler.ScreenMatchMode.Expand against 1920x1080:
    ///   * Landscape >= 16:9 (PC, Ultrawide, 19.5:9 / 20:9 phones) -> matches Height (1080u) so modals/HUD never squish.
    ///   * Narrower < 16:9 (iPad 4:3, split windows, Portrait) -> matches Width (1920u) so nothing clips horizontally.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasScaler))]
    public sealed class UIAdaptiveCanvasScaler : MonoBehaviour
    {
        [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);

        private CanvasScaler scaler;
        private int lastW = -1;
        private int lastH = -1;

        private void Awake()
        {
            scaler = GetComponent<CanvasScaler>();
            ApplyIfChanged();
        }

        private void OnEnable()
        {
            if (scaler == null) scaler = GetComponent<CanvasScaler>();
            lastW = -1;
            ApplyIfChanged();
        }

        private void Update()
        {
            if (Screen.width != lastW || Screen.height != lastH)
                ApplyIfChanged();
        }

        private void OnRectTransformDimensionsChange()
        {
            ApplyIfChanged();
        }

        public void ApplyIfChanged()
        {
            if (scaler == null) return;
            int w = Screen.width;
            int h = Screen.height;
            if (w <= 0 || h <= 0) return;

            lastW = w;
            lastH = h;

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }
    }
}
