using UnityEngine;

namespace MangoHeist.UI
{
    /// <summary>
    /// Designer-tunable ScriptableObject controlling CanvasGroup fade + slide/scale transitions.
    /// </summary>
    [CreateAssetMenu(fileName = "UIPanelTransitionConfig", menuName = "MangoHeist/UI/Panel Transition Config")]
    public sealed class UIPanelTransitionConfig : ScriptableObject
    {
        [Header("Durations (Unscaled Seconds)")]
        [Range(0.05f, 0.6f)] public float showDuration = 0.22f;
        [Range(0.05f, 0.5f)] public float hideDuration = 0.16f;

        [Header("Scale Pop")]
        [Range(0.75f, 1.05f)] public float hiddenScale = 0.92f;
        [Range(0f, 2.5f)] public float showOvershoot = 1.15f;

        [Header("Slide Offset (UI Pixels)")]
        public Vector2 slideOffset = new Vector2(0f, -28f);

        [Header("Backdrop Dim")]
        [Range(0f, 0.9f)] public float backdropAlpha = 0.52f;
    }
}
