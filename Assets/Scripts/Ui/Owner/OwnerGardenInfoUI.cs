using Assets.Scripts.GameManager;
using MangoHeist.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays OrchardOwner match overview: harvested mango progress, captured vs remaining thieves,
/// authoritative match timer, and optional local Owner display name.
/// </summary>
[DisallowMultipleComponent]
public sealed class OwnerGardenInfoUI : MonoBehaviour
{
    [Header("Mango Progress")]
    [SerializeField] private TMP_Text mangoProgressText;
    [SerializeField] private Slider mangoProgressSlider;

    [Header("Thief Count")]
    [SerializeField] private TMP_Text thiefCountText;

    [Header("Match Timer")]
    [SerializeField] private TMP_Text timerText;

    [Header("Owner Identity (Optional)")]
    [SerializeField] private TMP_Text ownerNameText;

    private int lastHarvested = -1;
    private int lastRequired = -1;
    private int lastCaptured = -1;
    private int lastRemaining = -1;
    private string lastTimerString;
    private string lastOwnerName;

    private void Awake()
    {
        ConfigureSlider();
        ValidateReferences();
    }

    private void ConfigureSlider()
    {
        if (mangoProgressSlider == null)
            return;

        mangoProgressSlider.minValue = 0f;
        mangoProgressSlider.maxValue = 1f;
        mangoProgressSlider.wholeNumbers = false;
        mangoProgressSlider.interactable = false;
    }

    private void ValidateReferences()
    {
        if (mangoProgressText == null)
            Debug.LogWarning("[OwnerHUD] OwnerGardenInfoUI: mangoProgressText is not assigned.", this);
        if (mangoProgressSlider == null)
            Debug.LogWarning("[OwnerHUD] OwnerGardenInfoUI: mangoProgressSlider is not assigned.", this);
        if (thiefCountText == null)
            Debug.LogWarning("[OwnerHUD] OwnerGardenInfoUI: thiefCountText is not assigned.", this);
        if (timerText == null)
            Debug.LogWarning("[OwnerHUD] OwnerGardenInfoUI: timerText is not assigned.", this);
    }

    public void SetOwnerName(string displayName)
    {
        if (ownerNameText == null || displayName == lastOwnerName)
            return;

        lastOwnerName = displayName;
        ownerNameText.text = displayName;
    }

    public void UpdateMangoProgress(int harvestedMangoes, int requiredMangoes)
    {
        int safeTarget = Mathf.Max(1, requiredMangoes);
        int safeHarvested = Mathf.Max(0, harvestedMangoes);

        if (safeHarvested == lastHarvested && safeTarget == lastRequired)
            return;

        lastHarvested = safeHarvested;
        lastRequired = safeTarget;

        if (mangoProgressText != null)
            mangoProgressText.text = $"{safeHarvested} / {safeTarget}";

        if (mangoProgressSlider != null)
            mangoProgressSlider.value = Mathf.Clamp01((float)safeHarvested / safeTarget);
    }

    public void UpdateThiefCount(int capturedCount, int remainingCount)
    {
        int safeCaptured = Mathf.Max(0, capturedCount);
        int safeRemaining = Mathf.Max(0, remainingCount);

        if (safeCaptured == lastCaptured && safeRemaining == lastRemaining)
            return;

        lastCaptured = safeCaptured;
        lastRemaining = safeRemaining;

        if (thiefCountText != null)
            thiefCountText.text = $"{safeCaptured} - {safeRemaining}";
    }

    public void UpdateTimer(NetworkMatchState matchState)
    {
        if (timerText == null)
            return;

        string formatted;
        bool isUrgent = false;
        if (matchState == null || !RoleHUDUtility.IsValidNetworkObject(matchState))
        {
            formatted = "00:00";
        }
        else
        {
            switch (matchState.Phase)
            {
                case NetworkMatchPhase.Preparing:
                    formatted = RoleHUDUtility.FormatMinutesSeconds(matchState.PreparingTimeRemaining);
                    break;
                case NetworkMatchPhase.Playing:
                    formatted = RoleHUDUtility.FormatMinutesSeconds(matchState.PlayingTimeRemaining);
                    isUrgent = matchState.PlayingTimeRemaining > 0f && matchState.PlayingTimeRemaining <= 30f;
                    break;
                case NetworkMatchPhase.Finished:
                    formatted = "00:00";
                    break;
                case NetworkMatchPhase.Aborted:
                    formatted = "--:--";
                    break;
                default:
                    formatted = "00:00";
                    break;
            }
        }

        UIHudPulseFeedback.GetOrAdd(timerText.gameObject)?.SetUrgentPulse(isUrgent, new Color(1f, 0.36f, 0.32f, 1f));

        if (formatted == lastTimerString)
            return;

        lastTimerString = formatted;
        timerText.text = formatted;
    }

    public void ResetDisplay()
    {
        lastHarvested = -1;
        lastRequired = -1;
        lastCaptured = -1;
        lastRemaining = -1;
        lastTimerString = null;
        lastOwnerName = null;

        UpdateMangoProgress(0, NetworkPlayerData.TeamMangoGoal);
        UpdateThiefCount(0, 0);
        UpdateTimer(null);
    }
}
