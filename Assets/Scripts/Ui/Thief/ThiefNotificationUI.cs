using System.Collections.Generic;
using Assets.Scripts.GameManager;
using TMPro;
using UnityEngine;

/// <summary>
/// Manages Thief notifications with separate channels for teammate danger warnings
/// (WarningText) and team milestone/rescue/escape updates (ActionNotification).
/// </summary>
[DisallowMultipleComponent]
public sealed class ThiefNotificationUI : MonoBehaviour
{
    [Header("Notification Texts")]
    [SerializeField] private TMP_Text warningText;
    [SerializeField] private TMP_Text actionNotificationText;

    [Header("Optional Banner Containers (Auto-toggled with text)")]
    [SerializeField] private GameObject warningBannerRoot;
    [SerializeField] private GameObject actionBannerRoot;

    [Header("Display Durations")]
    [SerializeField, Min(0.5f)] private float warningDisplayDuration = 4.5f;
    [SerializeField, Min(0.5f)] private float actionDisplayDuration = 5f;
    [SerializeField, Min(0.25f)] private float duplicateWarningCooldown = 3f;

    private readonly Dictionary<string, float> lastWarningTimeByKey = new();

    private float warningExpireTime;
    private float actionExpireTime;
    private bool warningVisible;
    private bool actionVisible;

    private void Awake()
    {
        if (warningText == null)
            Debug.LogWarning("[ThiefHUD] ThiefNotificationUI: warningText is not assigned.", this);
        if (actionNotificationText == null)
            Debug.LogWarning("[ThiefHUD] ThiefNotificationUI: actionNotificationText is not assigned.", this);

        ClearAll();
    }

    public void TickNotifications()
    {
        float now = Time.unscaledTime;

        if (warningVisible && now >= warningExpireTime)
            HideWarning();

        if (actionVisible && now >= actionExpireTime)
            HideAction();
    }

    public void ShowTeammateCapturedWarning(int capturedPlayerId, string treeName, bool isLocalPlayer)
    {
        string nameLabel = isLocalPlayer ? "Bạn" : RoleHUDUtility.FormatPlayerName(capturedPlayerId);
        string location = string.IsNullOrWhiteSpace(treeName) ? "lên cây" : $"tại {treeName.Trim()}";
        ShowWarning($"Cảnh báo: {nameLabel} đã bị trói {location}!", $"captured:{capturedPlayerId}");
    }

    public void ShowCaptureDeadlineWarning(int capturedPlayerId, float remainingSeconds)
    {
        string nameLabel = RoleHUDUtility.FormatPlayerName(capturedPlayerId);
        string formatted = RoleHUDUtility.FormatMinutesSeconds(remainingSeconds);
        ShowWarning($"Nguy cấp: {nameLabel} sắp hết thời gian ({formatted})!", $"deadline:{capturedPlayerId}", 5f);
    }

    public void ShowTeammateRescuedAction(int rescuerPlayerId, int rescuedPlayerId)
    {
        string rescuerName = RoleHUDUtility.FormatPlayerName(rescuerPlayerId);
        string rescuedName = RoleHUDUtility.FormatPlayerName(rescuedPlayerId);
        ShowAction($"{rescuerName} đã giải cứu {rescuedName}!");
    }

    public void ShowTeamMangoGoalReachedAction(int totalDeposited, int goal)
    {
        ShowAction($"Đội đã nộp đủ {totalDeposited}/{goal} quả xoài!", 6f);
    }

    public void ShowEscapeExitAvailableAction(string exitLocationDescription)
    {
        string message = string.IsNullOrWhiteSpace(exitLocationDescription)
            ? "Lối thoát đã mở! Hãy nhanh chóng thoát ra!"
            : $"Lối thoát đã mở tại {exitLocationDescription.Trim()}!";
        ShowAction(message, 7f);
    }

    public void ShowMatchOutcomeAction(NetworkMatchPhase phase, NetworkMatchOutcome outcome)
    {
        if (phase == NetworkMatchPhase.Finished)
        {
            if (outcome == NetworkMatchOutcome.ThievesWin)
                ShowAction("Đội trộm đã chiến thắng!", 8f);
            else if (outcome == NetworkMatchOutcome.OrchardOwnerWins)
                ShowAction("Hết giờ! Chủ vườn đã chiến thắng!", 8f);
        }
        else if (phase == NetworkMatchPhase.Aborted)
        {
            ShowAction("Trận đấu đã kết thúc sớm.", 6f);
        }
    }

    public void ShowWarning(string message, string deduplicationKey = null, float durationOverride = -1f)
    {
        if (warningText == null || string.IsNullOrWhiteSpace(message))
            return;

        float now = Time.unscaledTime;
        string key = string.IsNullOrEmpty(deduplicationKey) ? message : deduplicationKey;
        if (lastWarningTimeByKey.TryGetValue(key, out float lastShownTime) &&
            now - lastShownTime < duplicateWarningCooldown)
        {
            return;
        }

        lastWarningTimeByKey[key] = now;
        warningText.text = message;
        if (warningBannerRoot != null && !warningBannerRoot.activeSelf)
            warningBannerRoot.SetActive(true);
        if (!warningText.gameObject.activeSelf)
            warningText.gameObject.SetActive(true);
        GameAudioManager.Play2D(GameSoundId.UiNotify);

        warningVisible = true;
        warningExpireTime = now + (durationOverride > 0f ? durationOverride : warningDisplayDuration);
    }

    public void ShowAction(string message, float durationOverride = -1f)
    {
        if (actionNotificationText == null || string.IsNullOrWhiteSpace(message))
            return;

        actionNotificationText.text = message;
        if (actionBannerRoot != null && !actionBannerRoot.activeSelf)
            actionBannerRoot.SetActive(true);
        if (!actionNotificationText.gameObject.activeSelf)
            actionNotificationText.gameObject.SetActive(true);
        GameAudioManager.Play2D(GameSoundId.UiNotify, 0.8f);

        actionVisible = true;
        actionExpireTime = Time.unscaledTime + (durationOverride > 0f ? durationOverride : actionDisplayDuration);
    }

    public void ClearAll()
    {
        lastWarningTimeByKey.Clear();
        HideWarning();
        HideAction();
    }

    private void HideWarning()
    {
        warningVisible = false;
        warningExpireTime = 0f;
        if (warningText != null)
        {
            warningText.text = string.Empty;
            warningText.gameObject.SetActive(false);
        }
        if (warningBannerRoot != null)
            warningBannerRoot.SetActive(false);
    }

    private void HideAction()
    {
        actionVisible = false;
        actionExpireTime = 0f;
        if (actionNotificationText != null)
        {
            actionNotificationText.text = string.Empty;
            actionNotificationText.gameObject.SetActive(false);
        }
        if (actionBannerRoot != null)
            actionBannerRoot.SetActive(false);
    }
}
