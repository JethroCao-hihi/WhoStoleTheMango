using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI.Mobile
{
    /// <summary>
    /// Reusable segmented [ PC ] | [ MOBILE ] pill switcher for Menu Options,
    /// Offline Pause Modal, and Online In-Game Quick Settings.
    /// Syncs automatically whenever the mode changes anywhere in the game.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIControlModeSwitcher : MonoBehaviour
    {
        [Header("Buttons & Visuals")]
        [SerializeField] private Button pcButton;
        [SerializeField] private Button mobileButton;
        [SerializeField] private Image pcBackground;
        [SerializeField] private Image mobileBackground;
        [SerializeField] private TMP_Text pcLabel;
        [SerializeField] private TMP_Text mobileLabel;
        [SerializeField] private TMP_Text optionalStatusText;

        [Header("Theme Colors")]
        [SerializeField] private Color activeBgColor = new Color(0.24f, 0.72f, 0.34f, 1f);
        [SerializeField] private Color activeMobileBgColor = new Color(0.92f, 0.62f, 0.14f, 1f);
        [SerializeField] private Color inactiveBgColor = new Color(0.16f, 0.11f, 0.08f, 0.85f);
        [SerializeField] private Color activeTextColor = Color.white;
        [SerializeField] private Color inactiveTextColor = new Color(0.80f, 0.74f, 0.64f, 0.90f);

        public void Configure(
            Button pcBtn, Button mobBtn,
            Image pcBg, Image mobBg,
            TMP_Text pcTxt, TMP_Text mobTxt,
            TMP_Text statusTxt = null)
        {
            pcButton = pcBtn;
            mobileButton = mobBtn;
            pcBackground = pcBg;
            mobileBackground = mobBg;
            pcLabel = pcTxt;
            mobileLabel = mobTxt;
            optionalStatusText = statusTxt;
        }

        private void Awake()
        {
            DisableJuiceTintOverwrite(pcButton);
            DisableJuiceTintOverwrite(mobileButton);
        }

        private void OnEnable()
        {
            DisableJuiceTintOverwrite(pcButton);
            DisableJuiceTintOverwrite(mobileButton);

            if (pcButton != null)
            {
                pcButton.onClick.RemoveListener(SelectPC);
                pcButton.onClick.AddListener(SelectPC);
            }
            if (mobileButton != null)
            {
                mobileButton.onClick.RemoveListener(SelectMobile);
                mobileButton.onClick.AddListener(SelectMobile);
            }

            UIControlModeSettings.ModeChanged -= HandleModeChanged;
            UIControlModeSettings.ModeChanged += HandleModeChanged;
            RefreshVisuals(UIControlModeSettings.CurrentMode);
        }

        private static void DisableJuiceTintOverwrite(Button btn)
        {
            if (btn == null) return;
            UIButtonJuice juice = btn.GetComponent<UIButtonJuice>();
            if (juice != null)
                juice.SetAnimateTint(false);
        }

        private void OnDisable()
        {
            if (pcButton != null) pcButton.onClick.RemoveListener(SelectPC);
            if (mobileButton != null) mobileButton.onClick.RemoveListener(SelectMobile);
            UIControlModeSettings.ModeChanged -= HandleModeChanged;
        }

        public void SelectPC()
        {
            if (UIControlModeSettings.CurrentMode != UIControlPlatformMode.PC)
                UIAudioPlayer.PlayGlobal(UISoundType.Click);
            UIControlModeSettings.SetMode(UIControlPlatformMode.PC);
            RefreshVisuals(UIControlModeSettings.CurrentMode);
        }

        public void SelectMobile()
        {
            if (UIControlModeSettings.CurrentMode != UIControlPlatformMode.Mobile)
                UIAudioPlayer.PlayGlobal(UISoundType.Confirm);
            UIControlModeSettings.SetMode(UIControlPlatformMode.Mobile);
            RefreshVisuals(UIControlModeSettings.CurrentMode);
        }

        private void HandleModeChanged(UIControlPlatformMode mode)
        {
            RefreshVisuals(mode);
        }

        private void RefreshVisuals(UIControlPlatformMode mode)
        {
            bool isMobile = mode == UIControlPlatformMode.Mobile;

            if (pcBackground != null) pcBackground.color = isMobile ? inactiveBgColor : activeBgColor;
            if (mobileBackground != null) mobileBackground.color = isMobile ? activeMobileBgColor : inactiveBgColor;

            if (pcLabel != null) pcLabel.color = isMobile ? inactiveTextColor : activeTextColor;
            if (mobileLabel != null) mobileLabel.color = isMobile ? activeTextColor : inactiveTextColor;

            if (optionalStatusText != null)
            {
                optionalStatusText.text = isMobile
                    ? "Đang bật giao diện cảm ứng (Floating Joystick + Nút Mobile)"
                    : "Đang dùng Chuột & Bàn phím (PC)";
            }
        }
    }
}
