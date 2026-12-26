using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Modern sliding pill toggle switch (BẬT / TẮT) layered cleanly over a standard Unity Toggle.
    /// Smoothly slides the round knob and crossfades emerald green <-> warm dark wood in unscaled time.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Toggle))]
    public sealed class UITogglePillSwitch : MonoBehaviour
    {
        [SerializeField] private Image pillBackground;
        [SerializeField] private RectTransform knobRect;
        [SerializeField] private TMP_Text stateLabel;
        [SerializeField] private float knobTravelX = 28f;
        [SerializeField] private Color onColor = new Color(0.28f, 0.74f, 0.22f, 1f);
        [SerializeField] private Color offColor = new Color(0.36f, 0.22f, 0.12f, 1f);

        private Toggle toggle;
        private float animT;

        private void Awake()
        {
            toggle = GetComponent<Toggle>();
            animT = toggle != null && toggle.isOn ? 1f : 0f;
            ApplyImmediate(animT);
        }

        private void OnEnable()
        {
            if (toggle == null) toggle = GetComponent<Toggle>();
            animT = toggle != null && toggle.isOn ? 1f : 0f;
            ApplyImmediate(animT);
        }

        private void Update()
        {
            if (toggle == null) return;
            float target = toggle.isOn ? 1f : 0f;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            animT = Mathf.Lerp(animT, target, 1f - Mathf.Exp(-15f * dt));
            ApplyImmediate(animT);
        }

        private void ApplyImmediate(float t)
        {
            if (pillBackground != null)
                pillBackground.color = Color.Lerp(offColor, onColor, t);

            if (knobRect != null)
                knobRect.anchoredPosition = new Vector2(Mathf.Lerp(-knobTravelX, knobTravelX, t), 0f);

            if (stateLabel != null)
            {
                bool isOn = t >= 0.5f;
                stateLabel.text = isOn ? "<b>BẬT</b>" : "<b>TẮT</b>";
                stateLabel.alignment = isOn ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight;
            }
        }
    }
}
