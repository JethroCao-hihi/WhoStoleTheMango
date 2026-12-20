using System;
using System.Collections.Generic;
using Assets.Scripts.GameManager;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Controls Thief Spectator Mode when the local Thief dies after the capture countdown expires.
/// - Displays SpectatorMode UI ONLY for the dead local Thief while the match is still Playing.
/// - Switches LocalPlayerCameraFollow into third-person orbit Spectator Mode around any living Thief
///   (Normal, Sprinting, Harvesting, Climbing, Downed, BeingCarried, or Captured while !IsDead).
/// - Excludes permanently dead Thieves, wraps target switching cleanly, and auto-switches on target death.
/// </summary>
[DisallowMultipleComponent]
public sealed class ThiefSpectatorController : MonoBehaviour
{
    [Header("Spectator UI Root")]
    [SerializeField] private GameObject spectatorRoot;

    [Header("Header Texts")]
    [SerializeField] private TMP_Text modeHeaderText;
    [SerializeField] private TMP_Text deadHeadlineText;
    [SerializeField] private TMP_Text deadMessageText;
    [SerializeField] private TMP_Text controlsHintText;

    [Header("Observed Teammate Card")]
    [SerializeField] private GameObject observedTeammateRoot;
    [SerializeField] private TMP_Text observedPlayerNameText;
    [SerializeField] private Graphic[] observedHeartGraphics = Array.Empty<Graphic>();
    [SerializeField] private TMP_Text observedConditionText;
    [SerializeField] private TMP_Text observedDeathCountdownText;

    [Header("Surviving Thieves Summary")]
    [SerializeField] private TMP_Text survivorHeaderText;
    [SerializeField] private TMP_Text survivorCountText;

    [Header("Target Switch Buttons (Optional)")]
    [SerializeField] private Button previousTargetButton;
    [SerializeField] private Button nextTargetButton;

    [Header("Heart Colors")]
    [SerializeField] private Color fullHeartColor = new(0.95f, 0.22f, 0.28f, 1f);
    [SerializeField] private Color emptyHeartColor = new(0.28f, 0.28f, 0.28f, 0.45f);
    [SerializeField] private Color downedHeartColor = new(0.65f, 0.14f, 0.14f, 0.65f);

    [Header("Scan Cadence")]
    [SerializeField, Min(0.1f)] private float searchInterval = 0.25f;

    private readonly List<NetworkPlayerController> livingThieves = new(8);

    private NetworkPlayerController localPlayer;
    private NetworkPlayerRoleState localRoleState;
    private NetworkMatchState matchState;
    private LocalPlayerCameraFollow cameraFollow;

    private int currentTargetPlayerId = -1;
    private NetworkPlayerController currentTarget;
    private bool isSpectating;
    private bool forcedHiddenForMatchResult;
    private float nextSearchTime;
    private bool targetsDirty = true;

    public bool IsSpectating => isSpectating;

    private void Awake()
    {
        if (spectatorRoot == null)
        {
            Transform child = transform.Find("SpectatorMode");
            if (child != null)
                spectatorRoot = child.gameObject;
        }

        if (previousTargetButton != null)
            previousTargetButton.onClick.AddListener(SelectPreviousTarget);

        if (nextTargetButton != null)
            nextTargetButton.onClick.AddListener(SelectNextTarget);

        ApplyStaticTexts();
        SetSpectatorActive(false, force: true);
    }

    private void OnEnable()
    {
        SubscribeEvents();
        targetsDirty = true;
        TryResolveReferences();
        EvaluateSpectatorState(force: true);
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
        if (cameraFollow != null && cameraFollow.IsSpectatorMode)
            cameraFollow.SetSpectatorMode(false, null);
        isSpectating = false;
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();
        if (previousTargetButton != null)
            previousTargetButton.onClick.RemoveListener(SelectPreviousTarget);
        if (nextTargetButton != null)
            nextTargetButton.onClick.RemoveListener(SelectNextTarget);
    }

    private void Update()
    {
        if (forcedHiddenForMatchResult)
        {
            if (isSpectating)
                SetSpectatorActive(false, force: true);
            return;
        }

        if (Time.unscaledTime >= nextSearchTime)
        {
            nextSearchTime = Time.unscaledTime + searchInterval;
            TryResolveReferences();
            targetsDirty = true;
        }

        EvaluateSpectatorState(force: false);

        if (!isSpectating)
            return;

        HandleTargetSwitchInput();

        if (targetsDirty)
        {
            targetsDirty = false;
            RefreshLivingTargetsAndCamera();
        }

        RefreshObservedTargetLiveUI();
    }

    public void ForceHideForMatchResult()
    {
        forcedHiddenForMatchResult = true;
        SetSpectatorActive(false, force: true);
    }

    public void ClearMatchResultHideOverride()
    {
        forcedHiddenForMatchResult = false;
        targetsDirty = true;
        EvaluateSpectatorState(force: true);
    }

    public void SelectNextTarget()
    {
        SwitchTargetByOffset(+1);
    }

    public void SelectPreviousTarget()
    {
        SwitchTargetByOffset(-1);
    }

    private void SubscribeEvents()
    {
        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleChanged;
        NetworkPlayerRoleState.LocalRoleStateChanged += HandleLocalRoleChanged;

        NetworkPlayerRoleState.LocalRoleStateDespawned -= HandleLocalRoleDespawned;
        NetworkPlayerRoleState.LocalRoleStateDespawned += HandleLocalRoleDespawned;

        NetworkPlayerController.AnyPlayerHudStateChanged -= HandleAnyPlayerStateChanged;
        NetworkPlayerController.AnyPlayerHudStateChanged += HandleAnyPlayerStateChanged;

        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkMatchState.PhaseChanged += HandleMatchPhaseChanged;

        NetworkMatchState.ThiefEliminated -= HandleThiefEliminated;
        NetworkMatchState.ThiefEliminated += HandleThiefEliminated;
    }

    private void UnsubscribeEvents()
    {
        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleChanged;
        NetworkPlayerRoleState.LocalRoleStateDespawned -= HandleLocalRoleDespawned;
        NetworkPlayerController.AnyPlayerHudStateChanged -= HandleAnyPlayerStateChanged;
        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkMatchState.ThiefEliminated -= HandleThiefEliminated;
    }

    private void TryResolveReferences()
    {
        if (!RoleHUDUtility.IsValidLocalRolePlayer(localPlayer, localRoleState, NetworkPlayerTeam.Thief))
        {
            RoleHUDUtility.TryFindLocalPlayerForRole(
                NetworkPlayerTeam.Thief,
                out localPlayer,
                out localRoleState);
        }

        if (!RoleHUDUtility.IsValidNetworkObject(matchState) && RoleHUDUtility.IsValidNetworkObject(localPlayer))
            matchState = NetworkMatchState.FindForRunner(localPlayer.Runner);

        if (cameraFollow == null)
            cameraFollow = FindAnyObjectByType<LocalPlayerCameraFollow>();
    }

    private void EvaluateSpectatorState(bool force)
    {
        bool matchIsPlaying = RoleHUDUtility.IsValidNetworkObject(matchState) &&
                              matchState.Phase == NetworkMatchPhase.Playing;

        bool shouldSpectate = !forcedHiddenForMatchResult &&
                              matchIsPlaying &&
                              RoleHUDUtility.IsValidLocalRolePlayer(localPlayer, localRoleState, NetworkPlayerTeam.Thief) &&
                              localPlayer.IsDead;

        if (force || shouldSpectate != isSpectating)
            SetSpectatorActive(shouldSpectate, force);
    }

    private void SetSpectatorActive(bool active, bool force)
    {
        bool changed = active != isSpectating;
        isSpectating = active;

        if (spectatorRoot != null && (force || spectatorRoot.activeSelf != active))
            spectatorRoot.SetActive(active);

        if (active)
        {
            ApplyStaticTexts();
            targetsDirty = true;
            RefreshLivingTargetsAndCamera();
            RefreshObservedTargetLiveUI();
        }
        else if (changed || force)
        {
            currentTarget = null;
            currentTargetPlayerId = -1;
            if (cameraFollow != null && cameraFollow.IsSpectatorMode)
                cameraFollow.SetSpectatorMode(false, null);
        }
    }

    private void HandleTargetSwitchInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        // Dead Thief's gameplay input is disabled, so A/LeftArrow/1 and D/RightArrow/2 are conflict-free.
        bool prevPressed = keyboard.leftArrowKey.wasPressedThisFrame ||
                           keyboard.aKey.wasPressedThisFrame ||
                           keyboard.digit1Key.wasPressedThisFrame;

        bool nextPressed = keyboard.rightArrowKey.wasPressedThisFrame ||
                           keyboard.dKey.wasPressedThisFrame ||
                           keyboard.digit2Key.wasPressedThisFrame;

        if (prevPressed)
            SwitchTargetByOffset(-1);
        else if (nextPressed)
            SwitchTargetByOffset(+1);
    }

    private void SwitchTargetByOffset(int offset)
    {
        if (!isSpectating)
            return;

        RebuildLivingThiefList();
        if (livingThieves.Count == 0)
        {
            AttachCameraToTarget(null);
            return;
        }

        int currentIndex = FindTargetIndexById(currentTargetPlayerId);
        int nextIndex;
        if (currentIndex < 0)
            nextIndex = 0;
        else
            nextIndex = (currentIndex + offset % livingThieves.Count + livingThieves.Count) % livingThieves.Count;

        AttachCameraToTarget(livingThieves[nextIndex]);
        RefreshObservedTargetLiveUI();
    }

    private void RefreshLivingTargetsAndCamera()
    {
        RebuildLivingThiefList();

        int originalCount = ResolveOriginalThiefCount();
        if (survivorCountText != null)
            survivorCountText.text = $"{livingThieves.Count}/{originalCount}";

        bool hasMultipleTargets = livingThieves.Count > 1;
        if (previousTargetButton != null)
            previousTargetButton.interactable = hasMultipleTargets;
        if (nextTargetButton != null)
            nextTargetButton.interactable = hasMultipleTargets;

        if (livingThieves.Count == 0)
        {
            AttachCameraToTarget(null);
            return;
        }

        int currentIndex = FindTargetIndexById(currentTargetPlayerId);
        if (currentIndex >= 0)
            AttachCameraToTarget(livingThieves[currentIndex]);
        else
            AttachCameraToTarget(livingThieves[0]);
    }

    private void RebuildLivingThiefList()
    {
        livingThieves.Clear();

        if (!RoleHUDUtility.IsValidNetworkObject(localPlayer))
            return;

        int localId = localPlayer.PlayerIdForHUD;
        RoleHUDUtility.CollectConfirmedPlayersByRole(
            localPlayer.Runner,
            NetworkPlayerTeam.Thief,
            livingThieves,
            excludePlayerId: localId);

        // Remove ONLY permanently dead Thieves. Downed, Captured (alive), Climbing, Harvesting, etc. remain valid!
        for (int i = livingThieves.Count - 1; i >= 0; i--)
        {
            NetworkPlayerController candidate = livingThieves[i];
            if (candidate == null || !RoleHUDUtility.IsValidNetworkObject(candidate) || candidate.IsDead)
                livingThieves.RemoveAt(i);
        }
    }

    private int ResolveOriginalThiefCount()
    {
        if (RoleHUDUtility.IsValidNetworkObject(matchState) && matchState.OriginalThiefCount > 0)
            return Mathf.Max(matchState.OriginalThiefCount, livingThieves.Count);

        return Mathf.Max(1, livingThieves.Count + 1);
    }

    private int FindTargetIndexById(int playerId)
    {
        if (playerId < 0)
            return -1;

        for (int i = 0; i < livingThieves.Count; i++)
        {
            if (livingThieves[i] != null && livingThieves[i].PlayerIdForHUD == playerId)
                return i;
        }

        return -1;
    }

    private void AttachCameraToTarget(NetworkPlayerController newTarget)
    {
        currentTarget = newTarget;
        currentTargetPlayerId = newTarget != null ? newTarget.PlayerIdForHUD : -1;

        if (cameraFollow == null)
            cameraFollow = FindAnyObjectByType<LocalPlayerCameraFollow>();

        if (cameraFollow != null)
            cameraFollow.SetSpectatorMode(true, newTarget != null ? newTarget.transform : null);
    }

    private void RefreshObservedTargetLiveUI()
    {
        if (currentTarget == null || !RoleHUDUtility.IsValidNetworkObject(currentTarget) || currentTarget.IsDead)
        {
            if (observedTeammateRoot != null && observedTeammateRoot.activeSelf)
                observedTeammateRoot.SetActive(false);

            if (observedPlayerNameText != null)
                observedPlayerNameText.text = "Không còn đồng đội nào sống sót...";

            if (observedConditionText != null)
            {
                observedConditionText.text = "Đang chờ kết thúc trận đấu";
                observedConditionText.gameObject.SetActive(true);
            }

            if (observedDeathCountdownText != null)
                observedDeathCountdownText.gameObject.SetActive(false);

            return;
        }

        if (observedTeammateRoot != null && !observedTeammateRoot.activeSelf)
            observedTeammateRoot.SetActive(true);

        if (observedPlayerNameText != null)
            observedPlayerNameText.text = $"Đang quan sát: {RoleHUDUtility.FormatPlayerName(currentTarget)}";

        if (observedHeartGraphics != null)
        {
            int maxHearts = Mathf.Max(0, currentTarget.MaxHeartsForHUD);
            bool disabled = currentTarget.IsDowned || currentTarget.IsCaptured || currentTarget.IsBeingCarried;
            int currentHearts = disabled ? 0 : Mathf.Clamp(currentTarget.CurrentHeartsForHUD, 0, maxHearts);

            for (int i = 0; i < observedHeartGraphics.Length; i++)
            {
                Graphic heart = observedHeartGraphics[i];
                if (heart == null) continue;

                bool show = i < maxHearts;
                if (heart.gameObject.activeSelf != show)
                    heart.gameObject.SetActive(show);

                if (show)
                    heart.color = disabled ? downedHeartColor : (i < currentHearts ? fullHeartColor : emptyHeartColor);
            }
        }

        if (observedConditionText != null)
        {
            if (!observedConditionText.gameObject.activeSelf)
                observedConditionText.gameObject.SetActive(true);
            observedConditionText.text = RoleHUDUtility.FormatThiefCondition(currentTarget);
        }

        if (observedDeathCountdownText != null)
        {
            bool showTimer = currentTarget.IsCaptured && currentTarget.HasCaptureDeathTimer;
            if (observedDeathCountdownText.gameObject.activeSelf != showTimer)
                observedDeathCountdownText.gameObject.SetActive(showTimer);

            if (showTimer)
                observedDeathCountdownText.text = RoleHUDUtility.FormatMinutesSeconds(currentTarget.CaptureDeathTimeRemaining);
        }
    }

    private void ApplyStaticTexts()
    {
        if (modeHeaderText != null)
            modeHeaderText.text = "SPECTATOR MODE";
        if (deadHeadlineText != null)
            deadHeadlineText.text = "YOU ARE DEAD";
        if (deadMessageText != null)
            deadMessageText.text = "Bạn đã bị bắt và không thể tiếp tục tham gia trận đấu.";
        if (survivorHeaderText != null)
            survivorHeaderText.text = "Đồng đội còn sống sót";
        if (controlsHintText != null)
            controlsHintText.text = "[A / ← / 1] Đồng đội trước   |   [D / → / 2] Đồng đội tiếp   |   [Chuột] Xoay camera";
    }

    private void HandleLocalRoleChanged(NetworkPlayerRoleState _)
    {
        targetsDirty = true;
        TryResolveReferences();
        EvaluateSpectatorState(force: false);
    }

    private void HandleLocalRoleDespawned(NetworkPlayerRoleState roleState)
    {
        if (roleState != null && roleState == localRoleState)
        {
            localPlayer = null;
            localRoleState = null;
            SetSpectatorActive(false, force: true);
        }
    }

    private void HandleAnyPlayerStateChanged(NetworkPlayerController _)
    {
        targetsDirty = true;
        EvaluateSpectatorState(force: false);
    }

    private void HandleMatchPhaseChanged(NetworkMatchState state)
    {
        if (state != null)
            matchState = state;

        targetsDirty = true;
        EvaluateSpectatorState(force: false);
    }

    private void HandleThiefEliminated(NetworkMatchState state, int eliminatedPlayerId)
    {
        targetsDirty = true;
        if (isSpectating && eliminatedPlayerId == currentTargetPlayerId)
            RefreshLivingTargetsAndCamera();
    }
}
