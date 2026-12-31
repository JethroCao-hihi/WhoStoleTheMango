using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays contextual interaction hints and action progress for the local Thief.
/// Matches the real key bindings from PhotonLobbyManager / NetworkPlayerInput:
/// E (Interact: climb/climb down/pickup dropped mango), F (Harvest), R (Rescue), Q (Drop mango).
/// Read-only display; never triggers gameplay actions.
/// </summary>
[DisallowMultipleComponent]
public sealed class ThiefInteractionUI : MonoBehaviour
{
    private const string InteractKey = "E";
    private const string HarvestKey = "F";
    private const string RescueKey = "R";

    [Header("Interaction Visual Elements")]
    [SerializeField] private GameObject promptContainerRoot;
    [SerializeField] private GameObject keyBadgeRoot;
    [SerializeField] private TMP_Text keyBadgeText;
    [SerializeField] private TMP_Text primaryActionText;
    [SerializeField] private TMP_Text secondaryHintText;
    [SerializeField] private Slider progressSlider;

    [Header("Scan Cadence")]
    [SerializeField, Min(0.05f)] private float targetScanInterval = 0.15f;

    private MangoTree[] cachedTrees;
    private float nextTargetScanTime;

    private bool cachedHasCapturedTeammate;
    private bool cachedHasDroppedMango;
    private bool cachedHasClimbableTree;
    private bool cachedHasHarvestableMango;

    private string lastKey;
    private string lastPrimary;
    private string lastSecondary;
    private bool lastShowPrompt;
    private bool lastShowProgress;
    private float lastProgressValue = -1f;
    private bool initialized;

    private void Awake()
    {
        if (progressSlider != null)
        {
            progressSlider.minValue = 0f;
            progressSlider.maxValue = 1f;
            progressSlider.wholeNumbers = false;
            progressSlider.interactable = false;
        }

        if (keyBadgeText == null)
            Debug.LogWarning("[ThiefHUD] ThiefInteractionUI: keyBadgeText is not assigned.", this);
        if (primaryActionText == null)
            Debug.LogWarning("[ThiefHUD] ThiefInteractionUI: primaryActionText is not assigned.", this);

        HidePrompt(force: true);
    }

    public void UpdateInteraction(
        NetworkPlayerController localThief,
        NetworkPlayerData localData,
        IReadOnlyList<NetworkPlayerController> cachedTeammates,
        bool isPlayingPhase)
    {
        if (!isPlayingPhase ||
            !RoleHUDUtility.IsValidNetworkObject(localThief) ||
            !localThief.IsThief ||
            localThief.IsCaptured ||
            localThief.IsBeingCarried ||
            localThief.IsDowned ||
            localThief.IsClimbingForHUD)
        {
            HidePrompt(force: false);
            return;
        }

        if (localThief.IsRescuing)
        {
            ApplyPrompt(
                RescueKey,
                "Đang giải cứu đồng đội...",
                string.Empty,
                showProgress: true,
                progress: localThief.InteractionProgress);
            return;
        }

        if (localThief.IsHarvestingForHUD)
        {
            ApplyPrompt(
                HarvestKey,
                "Đang hái xoài...",
                string.Empty,
                showProgress: true,
                progress: localThief.HarvestProgress);
            return;
        }

        if (Time.unscaledTime >= nextTargetScanTime)
        {
            nextTargetScanTime = Time.unscaledTime + targetScanInterval;
            ScanNearbyTargets(localThief, cachedTeammates);
        }

        int carriedMangoes = localData != null && RoleHUDUtility.IsValidNetworkObject(localData)
            ? localData.MangoCount
            : 0;
        bool hasBagSpace = carriedMangoes < NetworkPlayerData.MaxMangoCount;

        if (localThief.IsOnTreeForHUD)
        {
            if (cachedHasHarvestableMango && hasBagSpace)
            {
                ApplyPrompt(HarvestKey, "Hái xoài", $"[{InteractKey}] Leo xuống", false, 0f);
                return;
            }

            string bagFullHint = cachedHasHarvestableMango && !hasBagSpace
                ? "Túi đầy ([Q] thả 1 quả)"
                : string.Empty;
            ApplyPrompt(InteractKey, "Leo xuống", bagFullHint, false, 0f);
            return;
        }

        if (cachedHasCapturedTeammate)
        {
            ApplyPrompt(RescueKey, "Giữ để giải cứu đồng đội", string.Empty, false, 0f);
            return;
        }

        if (cachedHasDroppedMango && hasBagSpace)
        {
            ApplyPrompt(InteractKey, "Nhặt xoài rơi", string.Empty, false, 0f);
            return;
        }

        if (cachedHasClimbableTree)
        {
            string secondary = cachedHasHarvestableMango && hasBagSpace
                ? $"[{HarvestKey}] Hái xoài"
                : string.Empty;
            ApplyPrompt(InteractKey, "Leo cây xoài", secondary, false, 0f);
            return;
        }

        if (cachedHasHarvestableMango)
        {
            if (hasBagSpace)
                ApplyPrompt(HarvestKey, "Hái xoài", string.Empty, false, 0f);
            else
                ApplyPrompt("Q", "Túi xoài đã đầy - Thả xoài", string.Empty, false, 0f);
            return;
        }

        HidePrompt(force: false);
    }

    public void HidePrompt(bool force = true)
    {
        if (!force && initialized && !lastShowPrompt && !lastShowProgress)
            return;

        initialized = true;
        lastShowPrompt = false;
        lastShowProgress = false;
        lastKey = null;
        lastPrimary = null;
        lastSecondary = null;
        lastProgressValue = -1f;

        if (promptContainerRoot != null)
            promptContainerRoot.SetActive(false);

        if (keyBadgeRoot != null)
            keyBadgeRoot.SetActive(false);

        if (primaryActionText != null)
        {
            primaryActionText.text = string.Empty;
            primaryActionText.gameObject.SetActive(false);
        }

        if (secondaryHintText != null)
        {
            secondaryHintText.text = string.Empty;
            secondaryHintText.gameObject.SetActive(false);
        }

        if (progressSlider != null)
        {
            progressSlider.value = 0f;
            progressSlider.gameObject.SetActive(false);
        }
    }

    private void ApplyPrompt(
        string keyLabel,
        string primaryLabel,
        string secondaryLabel,
        bool showProgress,
        float progress)
    {
        bool showSecondary = !string.IsNullOrEmpty(secondaryLabel);

        if (!initialized || !lastShowPrompt)
        {
            if (promptContainerRoot != null)
                promptContainerRoot.SetActive(true);
            if (keyBadgeRoot != null)
                keyBadgeRoot.SetActive(true);
            if (primaryActionText != null)
                primaryActionText.gameObject.SetActive(true);
        }

        if (keyBadgeText != null && (!initialized || lastKey != keyLabel))
        {
            lastKey = keyLabel;
            keyBadgeText.text = keyLabel;
        }

        if (primaryActionText != null && (!initialized || lastPrimary != primaryLabel))
        {
            lastPrimary = primaryLabel;
            primaryActionText.text = primaryLabel;
        }

        if (secondaryHintText != null && (!initialized || lastSecondary != secondaryLabel))
        {
            lastSecondary = secondaryLabel;
            secondaryHintText.text = secondaryLabel;
            secondaryHintText.gameObject.SetActive(showSecondary);
        }

        if (progressSlider != null)
        {
            if (!initialized || lastShowProgress != showProgress)
                progressSlider.gameObject.SetActive(showProgress);

            if (showProgress)
            {
                float clamped = Mathf.Clamp01(progress);
                if (!initialized || !Mathf.Approximately(lastProgressValue, clamped))
                {
                    lastProgressValue = clamped;
                    progressSlider.value = clamped;
                }
            }
        }

        initialized = true;
        lastShowPrompt = true;
        lastShowProgress = showProgress;
    }

    private void ScanNearbyTargets(
        NetworkPlayerController localThief,
        IReadOnlyList<NetworkPlayerController> cachedTeammates)
    {
        Vector3 position = localThief.transform.position;

        cachedHasCapturedTeammate = false;
        cachedHasDroppedMango = false;
        cachedHasClimbableTree = false;
        cachedHasHarvestableMango = false;

        // 1. Captured teammates in rescue radius (uses already cached teammate list).
        if (!localThief.IsOnTreeForHUD && cachedTeammates != null)
        {
            float rescueRadiusSqr = localThief.RescueRadius * localThief.RescueRadius;
            for (int i = 0; i < cachedTeammates.Count; i++)
            {
                NetworkPlayerController teammate = cachedTeammates[i];
                if (!RoleHUDUtility.IsValidNetworkObject(teammate) || !teammate.IsCaptured)
                    continue;

                if ((teammate.transform.position - position).sqrMagnitude <= rescueRadiusSqr)
                {
                    cachedHasCapturedTeammate = true;
                    break;
                }
            }
        }

        // 2. Climbable trees in horizontal climb radius (cached once since trees are static scene objects).
        if (!localThief.IsOnTreeForHUD)
        {
            if (cachedTrees == null || cachedTrees.Length == 0)
                cachedTrees = FindObjectsByType<MangoTree>(FindObjectsSortMode.None);

            float climbRadiusSqr = localThief.ClimbInteractRadius * localThief.ClimbInteractRadius;
            for (int i = 0; i < cachedTrees.Length; i++)
            {
                MangoTree tree = cachedTrees[i];
                if (tree == null || !tree.HasClimbPoints)
                    continue;

                Vector3 diff = position - tree.ClimbStartPoint.position;
                diff.y = 0f;
                if (diff.sqrMagnitude <= climbRadiusSqr)
                {
                    cachedHasClimbableTree = true;
                    break;
                }
            }
        }

        // 3. Nearby mangoes (tree harvestable vs dropped pickup).
        float harvestRadiusSqr = localThief.HarvestRadius * localThief.HarvestRadius;
        float pickupRadiusSqr = localThief.DroppedMangoPickupRadius * localThief.DroppedMangoPickupRadius;
        NetworkMango[] mangoes = FindObjectsByType<NetworkMango>(FindObjectsSortMode.None);

        for (int i = 0; i < mangoes.Length; i++)
        {
            NetworkMango mango = mangoes[i];
            if (mango == null || !mango.CanBeCollected)
                continue;

            float distSqr = (mango.transform.position - position).sqrMagnitude;
            NetworkDroppedMangoMarker droppedMarker = mango.GetComponent<NetworkDroppedMangoMarker>();
            bool isDropped = droppedMarker != null && droppedMarker.IsDropped;

            if (isDropped)
            {
                if (!localThief.IsOnTreeForHUD &&
                    !droppedMarker.IsAnimatingDrop &&
                    distSqr <= pickupRadiusSqr)
                {
                    cachedHasDroppedMango = true;
                }
            }
            else if (distSqr <= harvestRadiusSqr)
            {
                cachedHasHarvestableMango = true;
            }

            if (cachedHasHarvestableMango && (localThief.IsOnTreeForHUD || cachedHasDroppedMango))
                break;
        }
    }
}
