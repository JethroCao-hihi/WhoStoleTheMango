using MangoHeist.Auth;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Drives the Bottom-Left Account Pill & Logout button on MenuScene,
    /// plus updates the live Offline Campaign progress badge on the Play Offline button.
    /// Zero Update() polling — refreshes cleanly on OnEnable().
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuAccountBarUI : MonoBehaviour
    {
        private const string PrefUnlockedLevelKey = "MangoOffline_UnlockedLevel";

        [Header("Account Pill UI")]
        [SerializeField] private TMP_Text accountNameText;
        [SerializeField] private TMP_Text accountStatusText;
        [SerializeField] private TMP_Text logoutButtonTooltipText;
        [SerializeField] private Button logoutButton;

        [Header("Offline Progress Subtitle (Optional)")]
        [SerializeField] private TMP_Text offlineSubtitleText;

        [Header("Logout Confirm Modal Text (Optional)")]
        [SerializeField] private TMP_Text logoutModalMessageText;

        [Header("Menu Controller")]
        [SerializeField] private MenuPanelController menuController;

        private void OnEnable()
        {
            if (menuController == null)
                menuController = FindAnyObjectByType<MenuPanelController>();

            if (logoutButton != null)
            {
                logoutButton.onClick.RemoveListener(OnLogoutButtonClicked);
                logoutButton.onClick.AddListener(OnLogoutButtonClicked);
            }

            RefreshAccountDisplay();
            RefreshOfflineProgress();
        }

        private void OnDisable()
        {
            if (logoutButton != null)
                logoutButton.onClick.RemoveListener(OnLogoutButtonClicked);
        }

        public void RefreshAccountDisplay()
        {
            AuthManager auth = FindFirstObjectByType<AuthManager>();
            bool loggedIn = auth != null && auth.IsLoggedIn && auth.CurrentUser != null && !string.IsNullOrEmpty(auth.CurrentUser.username);

            if (loggedIn)
            {
                string user = auth.CurrentUser.username;
                if (accountNameText != null)
                    accountNameText.text = $"<b>{user}</b>";
                if (accountStatusText != null)
                {
                    accountStatusText.text = "Đang hoạt động";
                    accountStatusText.color = new Color(0.56f, 0.94f, 0.42f, 1f);
                }
                if (logoutButtonTooltipText != null)
                    logoutButtonTooltipText.text = "Đăng xuất";
                if (logoutModalMessageText != null)
                    logoutModalMessageText.text = $"Bạn có chắc muốn đăng xuất tài khoản <b><color=#B85500>{user}</color></b>\nvà quay về màn hình Đăng Nhập không?";
            }
            else
            {
                if (accountNameText != null)
                    accountNameText.text = "<b>Chế độ Khách</b>";
                if (accountStatusText != null)
                {
                    accountStatusText.text = "Chơi Offline";
                    accountStatusText.color = new Color(1f, 0.84f, 0.36f, 1f);
                }
                if (logoutButtonTooltipText != null)
                    logoutButtonTooltipText.text = "Đăng nhập";
                if (logoutModalMessageText != null)
                    logoutModalMessageText.text = "Bạn muốn rời chế độ Khách và quay về\nmàn hình <b><color=#B85500>Đăng Nhập Tài Khoản</color></b> không?";
            }
        }

        public void RefreshOfflineProgress()
        {
            if (offlineSubtitleText == null) return;
            int unlocked = Mathf.Clamp(PlayerPrefs.GetInt(PrefUnlockedLevelKey, 1), 1, 10);
            offlineSubtitleText.text = $"Chiến dịch 10 Màn  •  Đã mở {unlocked}/10";
        }

        private void OnLogoutButtonClicked()
        {
            RefreshAccountDisplay();
            if (menuController != null)
                menuController.OpenLogoutConfirmPanel();
        }
    }
}
