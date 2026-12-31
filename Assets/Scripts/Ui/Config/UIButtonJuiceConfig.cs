using UnityEngine;

namespace MangoHeist.UI
{
    /// <summary>
    /// Designer-tunable ScriptableObject controlling button hover, press, and release feel.
    /// Shared across all buttons so tweaking juice updates the entire UI consistently.
    /// </summary>
    [CreateAssetMenu(fileName = "UIButtonJuiceConfig", menuName = "MangoHeist/UI/Button Juice Config")]
    public sealed class UIButtonJuiceConfig : ScriptableObject
    {
        [Header("Scale Targets")]
        [Min(0.5f)] public float hoverScale = 1.06f;
        [Min(0.5f)] public float pressScale = 0.92f;

        [Header("Squash, Stretch & Physical Press Dip (v2)")]
        [Range(0.85f, 1.2f)] public float pressSquashX = 1.045f;
        [Range(0.75f, 1.05f)] public float pressSquashY = 0.915f;
        [Range(-10f, 0f)] public float pressOffsetY = -3.5f;
        public bool enableTouchRipple = true;

        [Header("Durations (Unscaled Seconds)")]
        [Range(0.03f, 0.4f)] public float hoverDuration = 0.14f;
        [Range(0.02f, 0.25f)] public float pressDuration = 0.065f;
        [Range(0.05f, 0.45f)] public float releaseDuration = 0.21f;
        [Range(0.03f, 0.4f)] public float exitDuration = 0.14f;

        [Header("Elastic Overshoot (EaseOutBack)")]
        [Range(0f, 3.5f)] public float hoverOvershoot = 1.35f;
        [Range(0f, 4.5f)] public float releaseOvershoot = 2.2f;

        [Header("Highlight Tint")]
        public Color normalTint = Color.white;
        public Color hoverTint = new Color(1.07f, 1.07f, 1.07f, 1f);
        public Color pressTint = new Color(0.88f, 0.88f, 0.88f, 1f);
        public Color disabledTint = new Color(0.66f, 0.64f, 0.62f, 0.72f);
    }
}
