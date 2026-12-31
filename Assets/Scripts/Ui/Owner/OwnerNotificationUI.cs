using System.Collections.Generic;
using Assets.Scripts.GameManager;
using TMPro;
using UnityEngine;

/// <summary>
/// Manages OrchardOwner notifications with separate channels for urgent warnings
/// (WarningText) and gameplay/time updates (ActionNotification).
/// </summary>
[DisallowMultipleComponent]
public sealed class OwnerNotificationUI : MonoBehaviour
{
    [Header("Notification Texts")]
    [SerializeField] private TMP_Text warningText;
    [SerializeField] private TMP_Text actionNotificationText;

    [Header("Optional Banner Containers (Auto-toggled with text)")]
    [SerializeField] private GameObject warningBannerRoot;
    [SerializeField] private GameObject actionBannerRoot;

    [Header("Display Durations")]
    [SerializeField, Min(0.5f)] private float warningDisplayDuration = 4f;
    [SerializeField, Min(0.5f)] private float actionDisplayDuration = 4.5f;
    [SerializeField, Min(0.25f)] private float duplicateWarningCooldown = 2.5f;

    private readonly Dictionary<string, float> lastWarningTimeByKey = new();

    private float warningExpireTime;
    private float actionExpireTime;
    private bool warningVisible;
    private bool actionVisible;

    private void Awake()
    {
        if (warningText == null)
            Debug.LogWarning("[OwnerHUD] OwnerNotificationUI: warningText is not assigned.", this);
        if (actionNotificationText == null)
            Debug.LogWarning("[OwnerHUD] OwnerNotificationUI: actionNotificationText is not assigned.", this);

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

    public void ShowTreeHarvestWarning(string treeName)
    {
        string displayTree = string.IsNullOrWhiteSpace(treeName) ? "cây xoài" : treeName.Trim();
        ShowWarning($"Cảnh báo: {displayTree} đang bị trộm hái xoài!", $"harvest:{displayTree}");
    }

    public void ShowTrapAlarmWarning(float distanceMeters, string compassDirection = null)
    {
        string distPart = distanceMeters >= 0f ? $" (cách {Mathf.CeilToInt(distanceMeters)}m" : string.Empty;
        if (!string.IsNullOrWhiteSpace(distPart))
            distPart += !string.IsNullOrWhiteSpace(compassDirection) ? $", hướng {compassDirection})" : ")";

        ShowWarning($"BÁO ĐỘNG BẪY: Trộm vừa lại gần bẫy cảm biến{distPart}!", "trap_alarm", 4.5f);
    }

    public void ShowThiefRescuedWarning(int rescuerPlayerId, int rescuedPlayerId)
    {
        string rescuedName = RoleHUDUtility.FormatPlayerName(rescuedPlayerId);
        ShowWarning($"Cảnh báo: {rescuedName} vừa được đồng đội giải cứu!", $"rescue:{rescuedPlayerId}");
    }

    public void ShowThiefCapturedAction(int capturedPlayerId, string treeName)
    {
        string capturedName = RoleHUDUtility.FormatPlayerName(capturedPlayerId);
        string message = string.IsNullOrWhiteSpace(treeName)
            ? $"Đã trói {capturedName} lên cây."
            : $"Đã trói {capturedName} tại {treeName.Trim()}.";
        ShowAction(message);
    }

    public void ShowTeamMangoGoalWarning(int depositedCount, int goal)
    {
        ShowWarning($"Cảnh báo: Đội trộm đã nộp đủ {depositedCount}/{goal} quả xoài!", "mango_goal");
    }

    public void ShowRemainingTimeMilestone(int milestoneSeconds)
    {
        string formatted = RoleHUDUtility.FormatMinutesSeconds(milestoneSeconds);
        ShowAction($"Thời gian còn lại: {formatted}");
    }

    public void ShowMatchPhaseAction(NetworkMatchPhase phase, NetworkMatchOutcome outcome)
    {
        switch (phase)
        {
            case NetworkMatchPhase.Preparing:
                ShowAction("Chuẩn bị trận đấu: Trộm đang chọn thẻ nâng cấp...", 6f);
                break;
            case NetworkMatchPhase.Playing:
                ShowAction("Trận đấu bắt đầu! Hãy bảo vệ vườn xoài!");
                break;
            case NetworkMatchPhase.Finished:
                if (outcome == NetworkMatchOutcome.OrchardOwnerWins)
                    ShowAction("Hết giờ! Chủ vườn chiến thắng!", 8f);
                else if (outcome == NetworkMatchOutcome.ThievesWin)
                    ShowAction("Đội trộm đã chiến thắng!", 8f);
                else
                    ShowAction("Trận đấu đã kết thúc.", 6f);
                break;
            case NetworkMatchPhase.Aborted:
                ShowAction("Trận đấu đã kết thúc sớm.", 6f);
                break;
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
