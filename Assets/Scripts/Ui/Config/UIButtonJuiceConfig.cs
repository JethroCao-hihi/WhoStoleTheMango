using UnityEngine;

namespace MangoHeist.UI
{
    /// <summary>
    /// Designer-tunable ScriptableObject controlling button hover, press, and release feel.
    /// Shared across all buttons so tweaking juice updates the entire menu consistently.
    /// </summary>
    [CreateAssetMenu(fileName = "UIButtonJuiceConfig", menuName = "MangoHeist/UI/Button Juice Config")]
    public sealed class UIButtonJuiceConfig : ScriptableObject
    {
        [Header("Scale Targets")]
        [Min(0.5f)] public float hoverScale = 1.06f;
        [Min(0.5f)] public float pressScale = 0.92f;

        [Header("Durations (Unscaled Seconds)")]
        [Range(0.03f, 0.4f)] public float hoverDuration = 0.14f;
        [Range(0.02f, 0.25f)] public float pressDuration = 0.07f;
        [Range(0.05f, 0.45f)] public float releaseDuration = 0.20f;
        [Range(0.03f, 0.4f)] public float exitDuration = 0.14f;

        [Header("Elastic Overshoot (EaseOutBack)")]
        [Range(0f, 3.5f)] public float hoverOvershoot = 1.35f;
        [Range(0f, 4.5f)] public float releaseOvershoot = 2.1f;

        [Header("Highlight Tint")]
        public Color normalTint = Color.white;
        public Color hoverTint = new Color(1.06f, 1.06f, 1.06f, 1f);
        public Color pressTint = new Color(0.88f, 0.88f, 0.88f, 1f);
        public Color disabledTint = new Color(0.7f, 0.7f, 0.7f, 0.85f);
    }
}
