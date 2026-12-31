using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI.Mobile
{
    /// <summary>
    /// Reusable Mobile Ergonomics slider binder (Look Sensitivity, Button Size, Button Opacity).
    /// Binds directly to UIControlModeSettings with zero Update() polling and instant live HUD preview!
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIMobileErgonomicsSliders : MonoBehaviour
    {
        [SerializeField] private Slider sensitivitySlider;
        [SerializeField] private TMP_Text sensitivityValueText;

        [SerializeField] private Slider buttonScaleSlider;
        [SerializeField] private TMP_Text buttonScaleValueText;

        [SerializeField] private Slider opacitySlider;
        [SerializeField] private TMP_Text opacityValueText;

        public void Configure(
            Slider sensSlider, TMP_Text sensText,
            Slider scaleSlider, TMP_Text scaleText,
            Slider opSlider, TMP_Text opText)
        {
            sensitivitySlider = sensSlider;
            sensitivityValueText = sensText;
            buttonScaleSlider = scaleSlider;
            buttonScaleValueText = scaleText;
            opacitySlider = opSlider;
            opacityValueText = opText;
        }

        private void OnEnable()
        {
            UIControlModeSettings.MobileTuningChanged -= RefreshFromSettings;
            UIControlModeSettings.MobileTuningChanged += RefreshFromSettings;
            BindListeners();
            RefreshFromSettings();
        }

        private void OnDisable()
        {
            UIControlModeSettings.MobileTuningChanged -= RefreshFromSettings;
            UnbindListeners();
        }

        private void BindListeners()
        {
            UnbindListeners();
            if (sensitivitySlider != null) sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
            if (buttonScaleSlider != null) buttonScaleSlider.onValueChanged.AddListener(OnButtonScaleChanged);
            if (opacitySlider != null) opacitySlider.onValueChanged.AddListener(OnOpacityChanged);
        }

        private void UnbindListeners()
        {
            if (sensitivitySlider != null) sensitivitySlider.onValueChanged.RemoveListener(OnSensitivityChanged);
            if (buttonScaleSlider != null) buttonScaleSlider.onValueChanged.RemoveListener(OnButtonScaleChanged);
            if (opacitySlider != null) opacitySlider.onValueChanged.RemoveListener(OnOpacityChanged);
        }

        public void RefreshFromSettings()
        {
            float sens = UIControlModeSettings.MobileLookSensitivity;
            float scale = UIControlModeSettings.MobileButtonScale;
            float op = UIControlModeSettings.MobileHudOpacity;

            if (sensitivitySlider != null)
            {
                sensitivitySlider.minValue = 0.5f;
                sensitivitySlider.maxValue = 2.0f;
                sensitivitySlider.SetValueWithoutNotify(sens);
            }
            if (sensitivityValueText != null)
                sensitivityValueText.text = $"{Mathf.RoundToInt(sens * 100f)}%";

            if (buttonScaleSlider != null)
            {
                buttonScaleSlider.minValue = 0.8f;
                buttonScaleSlider.maxValue = 1.25f;
                buttonScaleSlider.SetValueWithoutNotify(scale);
            }
            if (buttonScaleValueText != null)
                buttonScaleValueText.text = $"{Mathf.RoundToInt(scale * 100f)}%";

            if (opacitySlider != null)
            {
                opacitySlider.minValue = 0.4f;
                opacitySlider.maxValue = 1.0f;
                opacitySlider.SetValueWithoutNotify(op);
            }
            if (opacityValueText != null)
                opacityValueText.text = $"{Mathf.RoundToInt(op * 100f)}%";
        }

        private void OnSensitivityChanged(float value)
        {
            UIControlModeSettings.SetMobileLookSensitivity(value);
            if (sensitivityValueText != null)
                sensitivityValueText.text = $"{Mathf.RoundToInt(UIControlModeSettings.MobileLookSensitivity * 100f)}%";
        }

        private void OnButtonScaleChanged(float value)
        {
            UIControlModeSettings.SetMobileButtonScale(value);
            if (buttonScaleValueText != null)
                buttonScaleValueText.text = $"{Mathf.RoundToInt(UIControlModeSettings.MobileButtonScale * 100f)}%";
        }

        private void OnOpacityChanged(float value)
        {
            UIControlModeSettings.SetMobileHudOpacity(value);
            if (opacityValueText != null)
                opacityValueText.text = $"{Mathf.RoundToInt(UIControlModeSettings.MobileHudOpacity * 100f)}%";
        }
    }
}
