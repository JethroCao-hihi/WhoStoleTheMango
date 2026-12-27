using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI.Mobile
{
    /// <summary>
    /// Reusable segmented [ CỐ ĐỊNH ] | [ LINH HOẠT ] switcher for Mobile Joystick mode.
    /// Automatically disables UIButtonJuice tint overwrite so active/inactive segment colors stay 100% accurate.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIJoystickModeSwitcher : MonoBehaviour
    {
        [Header("Buttons & Visuals")]
        [SerializeField] private Button fixedButton;
        [SerializeField] private Button floatingButton;
        [SerializeField] private Image fixedBackground;
        [SerializeField] private Image floatingBackground;
        [SerializeField] private TMP_Text fixedLabel;
        [SerializeField] private TMP_Text floatingLabel;

        [Header("Theme Colors")]
        [SerializeField] private Color activeFixedBgColor = new Color(0.24f, 0.72f, 0.34f, 1f);
        [SerializeField] private Color activeFloatingBgColor = new Color(0.92f, 0.62f, 0.14f, 1f);
        [SerializeField] private Color inactiveBgColor = new Color(0.16f, 0.11f, 0.08f, 0.85f);
        [SerializeField] private Color activeTextColor = Color.white;
        [SerializeField] private Color inactiveTextColor = new Color(0.84f, 0.78f, 0.68f, 0.88f);

        public void Configure(
            Button fixedBtn, Button floatBtn,
            Image fixedBg, Image floatBg,
            TMP_Text fixedTxt, TMP_Text floatTxt)
        {
            fixedButton = fixedBtn;
            floatingButton = floatBtn;
            fixedBackground = fixedBg;
            floatingBackground = floatBg;
            fixedLabel = fixedTxt;
            floatingLabel = floatTxt;
        }

        private void Awake()
        {
            DisableJuiceTintOverwrite(fixedButton);
            DisableJuiceTintOverwrite(floatingButton);
        }

        private void OnEnable()
        {
            DisableJuiceTintOverwrite(fixedButton);
            DisableJuiceTintOverwrite(floatingButton);

            if (fixedButton != null)
            {
                fixedButton.onClick.RemoveListener(SelectFixed);
                fixedButton.onClick.AddListener(SelectFixed);
            }
            if (floatingButton != null)
            {
                floatingButton.onClick.RemoveListener(SelectFloating);
                floatingButton.onClick.AddListener(SelectFloating);
            }

            UIControlModeSettings.JoystickModeChanged -= HandleModeChanged;
            UIControlModeSettings.JoystickModeChanged += HandleModeChanged;
            RefreshVisuals(UIControlModeSettings.JoystickMode);
        }

        private void OnDisable()
        {
            if (fixedButton != null) fixedButton.onClick.RemoveListener(SelectFixed);
            if (floatingButton != null) floatingButton.onClick.RemoveListener(SelectFloating);
            UIControlModeSettings.JoystickModeChanged -= HandleModeChanged;
        }

        public void SelectFixed()
        {
            if (UIControlModeSettings.JoystickMode != MobileJoystickMode.Fixed)
                UIAudioPlayer.PlayGlobal(UISoundType.Click);
            UIControlModeSettings.SetJoystickMode(MobileJoystickMode.Fixed);
            RefreshVisuals(UIControlModeSettings.JoystickMode);
        }

        public void SelectFloating()
        {
            if (UIControlModeSettings.JoystickMode != MobileJoystickMode.Floating)
                UIAudioPlayer.PlayGlobal(UISoundType.Click);
            UIControlModeSettings.SetJoystickMode(MobileJoystickMode.Floating);
            RefreshVisuals(UIControlModeSettings.JoystickMode);
        }

        private void HandleModeChanged(MobileJoystickMode mode)
        {
            RefreshVisuals(mode);
        }

        private void RefreshVisuals(MobileJoystickMode mode)
        {
            bool isFloating = mode == MobileJoystickMode.Floating;

            if (fixedBackground != null) fixedBackground.color = isFloating ? inactiveBgColor : activeFixedBgColor;
            if (floatingBackground != null) floatingBackground.color = isFloating ? activeFloatingBgColor : inactiveBgColor;

            if (fixedLabel != null) fixedLabel.color = isFloating ? inactiveTextColor : activeTextColor;
            if (floatingLabel != null) floatingLabel.color = isFloating ? activeTextColor : inactiveTextColor;
        }

        private static void DisableJuiceTintOverwrite(Button btn)
        {
            if (btn == null) return;
            UIButtonJuice juice = btn.GetComponent<UIButtonJuice>();
            if (juice != null)
                juice.SetAnimateTint(false);
        }
    }
}
