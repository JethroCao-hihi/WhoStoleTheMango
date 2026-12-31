using System;
using System.Collections.Generic;
using Assets.Scripts.GameManager;
using TMPro;
using UnityEngine;

/// <summary>
/// Root coordinator for all OrchardOwner-specific HUD modules.
/// Reads ONLY synchronized gameplay state and the local OrchardOwner player (HasInputAuthority).
/// Never modifies authoritative gameplay values or toggles ThiefHUD.
/// </summary>
[DisallowMultipleComponent]
public sealed class OwnerHUDController : MonoBehaviour
{
    [Serializable]
    public sealed class ThiefTrackSlot
    {
        public GameObject root;
        public TMP_Text nameText;
        public TMP_Text stateText;
    }

    private static readonly int[] RemainingTimeMilestones = { 300, 180, 60, 30 };

    [Header("Owner HUD Modules")]
    [SerializeField] private OwnerGardenInfoUI gardenInfoUI;
    [SerializeField] private OwnerNotificationUI notificationUI;
    [SerializeField] private OwnerAbilityUI abilityUI;

    [Header("Thief Tracking Panel (Optional)")]
    [SerializeField] private ThiefTrackSlot[] thiefTrackingSlots = Array.Empty<ThiefTrackSlot>();

    [Header("Refresh Intervals")]
    [SerializeField, Min(0.1f)] private float bindingSearchInterval = 0.25f;
    [SerializeField, Min(0.1f)] private float rosterRefreshInterval = 0.5f;

    private readonly List<NetworkPlayerController> cachedThieves = new(8);
    private readonly HashSet<int> announcedTimeMilestones = new();

    private NetworkPlayerController localPlayer;
    private NetworkPlayerRoleState localRoleState;
    private NetworkGardenOwner localGardenOwner;
    private NetworkMatchState matchState;

    private bool mangoProgressDirty = true;
    private bool thiefRosterDirty = true;
    private float nextBindSearchTime;
    private float nextRosterRefreshTime;
    private NetworkMatchPhase lastAnnouncedPhase = NetworkMatchPhase.NotStarted;
    private bool hasAnnouncedPhase;

    private void Awake()
    {
        ResolveModuleReferences();
        ClearTrackingSlots();
    }

    private void OnEnable()
    {
        SubscribeEvents();
        mangoProgressDirty = true;
        thiefRosterDirty = true;
        TryBindLocalOwner(forceSearch: true);
        RefreshAllImmediate();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
        ClearLocalBinding();
        notificationUI?.ClearAll();
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();
    }

    private void Update()
    {
        notificationUI?.TickNotifications();

        if (!RoleHUDUtility.IsValidLocalRolePlayer(localPlayer, localRoleState, NetworkPlayerTeam.OrchardOwner))
        {
            if (localPlayer != null || localRoleState != null)
            {
                ClearLocalBinding();
                gardenInfoUI?.ResetDisplay();
                abilityUI?.UpdateAbilities(null);
                ClearTrackingSlots();
            }

            if (Time.unscaledTime >= nextBindSearchTime)
            {
                nextBindSearchTime = Time.unscaledTime + bindingSearchInterval;
                if (TryBindLocalOwner(forceSearch: true))
                    RefreshAllImmediate();
            }

            return;
        }

        if (!RoleHUDUtility.IsValidNetworkObject(matchState) && Time.unscaledTime >= nextBindSearchTime)
        {
            nextBindSearchTime = Time.unscaledTime + bindingSearchInterval;
            matchState = NetworkMatchState.FindForRunner(localPlayer.Runner);
        }

        // Smooth per-frame UI updates for local cooldowns and authoritative timer.
        abilityUI?.UpdateAbilities(localGardenOwner);
        gardenInfoUI?.UpdateTimer(matchState);
        CheckRemainingTimeMilestones();

        if (Time.unscaledTime >= nextRosterRefreshTime)
        {
            nextRosterRefreshTime = Time.unscaledTime + rosterRefreshInterval;
            thiefRosterDirty = true;
            mangoProgressDirty = true;
        }

        if (mangoProgressDirty)
        {
            mangoProgressDirty = false;
            RefreshMangoProgress();
        }

        if (thiefRosterDirty)
        {
            thiefRosterDirty = false;
            RefreshThiefRosterAndCounts();
        }
    }

    private void ResolveModuleReferences()
    {
        if (gardenInfoUI == null)
            gardenInfoUI = GetComponentInChildren<OwnerGardenInfoUI>(true);
        if (notificationUI == null)
            notificationUI = GetComponentInChildren<OwnerNotificationUI>(true);
        if (abilityUI == null)
            abilityUI = GetComponentInChildren<OwnerAbilityUI>(true);

        if (gardenInfoUI == null)
            Debug.LogWarning("[OwnerHUD] OwnerHUDController: gardenInfoUI is not assigned.", this);
        if (notificationUI == null)
            Debug.LogWarning("[OwnerHUD] OwnerHUDController: notificationUI is not assigned.", this);
        if (abilityUI == null)
            Debug.LogWarning("[OwnerHUD] OwnerHUDController: abilityUI is not assigned.", this);
    }

    private void SubscribeEvents()
    {
        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleStateChanged;
        NetworkPlayerRoleState.LocalRoleStateChanged += HandleLocalRoleStateChanged;

        NetworkPlayerRoleState.LocalRoleStateDespawned -= HandleLocalRoleStateDespawned;
        NetworkPlayerRoleState.LocalRoleStateDespawned += HandleLocalRoleStateDespawned;

        NetworkPlayerData.AnyInventoryChanged -= HandleAnyInventoryChanged;
        NetworkPlayerData.AnyInventoryChanged += HandleAnyInventoryChanged;

        NetworkPlayerController.AnyPlayerHudStateChanged -= HandleAnyPlayerHudStateChanged;
        NetworkPlayerController.AnyPlayerHudStateChanged += HandleAnyPlayerHudStateChanged;

        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkMatchState.PhaseChanged += HandleMatchPhaseChanged;

        NetworkMatchState.TreeHarvestStarted -= HandleTreeHarvestStarted;
        NetworkMatchState.TreeHarvestStarted += HandleTreeHarvestStarted;

        NetworkMatchState.ThiefCaptured -= HandleThiefCaptured;
        NetworkMatchState.ThiefCaptured += HandleThiefCaptured;

        NetworkMatchState.ThiefRescued -= HandleThiefRescued;
        NetworkMatchState.ThiefRescued += HandleThiefRescued;

        NetworkMatchState.TeamMangoGoalReached -= HandleTeamMangoGoalReached;
        NetworkMatchState.TeamMangoGoalReached += HandleTeamMangoGoalReached;

        NetworkMatchState.TrapAlarmTriggered -= HandleTrapAlarmTriggered;
        NetworkMatchState.TrapAlarmTriggered += HandleTrapAlarmTriggered;
    }

    private void UnsubscribeEvents()
    {
        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleStateChanged;
        NetworkPlayerRoleState.LocalRoleStateDespawned -= HandleLocalRoleStateDespawned;
        NetworkPlayerData.AnyInventoryChanged -= HandleAnyInventoryChanged;
        NetworkPlayerController.AnyPlayerHudStateChanged -= HandleAnyPlayerHudStateChanged;
        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkMatchState.TreeHarvestStarted -= HandleTreeHarvestStarted;
        NetworkMatchState.ThiefCaptured -= HandleThiefCaptured;
        NetworkMatchState.ThiefRescued -= HandleThiefRescued;
        NetworkMatchState.TeamMangoGoalReached -= HandleTeamMangoGoalReached;
        NetworkMatchState.TrapAlarmTriggered -= HandleTrapAlarmTriggered;
    }

    private bool TryBindLocalOwner(bool forceSearch)
    {
        if (!forceSearch && RoleHUDUtility.IsValidLocalRolePlayer(localPlayer, localRoleState, NetworkPlayerTeam.OrchardOwner))
            return true;

        if (!RoleHUDUtility.TryFindLocalPlayerForRole(NetworkPlayerTeam.OrchardOwner, out NetworkPlayerController foundPlayer, out NetworkPlayerRoleState foundRole))
            return false;

        BindLocalOwner(foundPlayer, foundRole);
        return true;
    }

    private void BindLocalOwner(NetworkPlayerController player, NetworkPlayerRoleState roleState)
    {
        localPlayer = player;
        localRoleState = roleState;
        localGardenOwner = player != null ? player.GetComponent<NetworkGardenOwner>() : null;
        matchState = player != null ? NetworkMatchState.FindForRunner(player.Runner) : null;

        if (localGardenOwner == null)
            Debug.LogWarning("[OwnerHUD] Local OrchardOwner player is missing NetworkGardenOwner component.", this);

        gardenInfoUI?.SetOwnerName(RoleHUDUtility.FormatPlayerName(localPlayer));
        mangoProgressDirty = true;
        thiefRosterDirty = true;
    }

    private void ClearLocalBinding()
    {
        localPlayer = null;
        localRoleState = null;
        localGardenOwner = null;
        matchState = null;
        cachedThieves.Clear();
        announcedTimeMilestones.Clear();
        hasAnnouncedPhase = false;
    }

    private void RefreshAllImmediate()
    {
        if (!RoleHUDUtility.IsValidLocalRolePlayer(localPlayer, localRoleState, NetworkPlayerTeam.OrchardOwner))
            return;

        gardenInfoUI?.SetOwnerName(RoleHUDUtility.FormatPlayerName(localPlayer));
        gardenInfoUI?.UpdateTimer(matchState);
        abilityUI?.UpdateAbilities(localGardenOwner);
        RefreshMangoProgress();
        RefreshThiefRosterAndCounts();

        if (RoleHUDUtility.IsValidNetworkObject(matchState))
            AnnouncePhaseIfChanged(matchState);
    }

    private void RefreshMangoProgress()
    {
        if (localPlayer == null || !RoleHUDUtility.IsValidNetworkObject(localPlayer))
            return;

        RoleHUDUtility.CollectTeamMangoTotals(localPlayer.Runner, out int totalHarvested, out _);
        gardenInfoUI?.UpdateMangoProgress(totalHarvested, NetworkPlayerData.TeamMangoGoal);
    }

    private void RefreshThiefRosterAndCounts()
    {
        if (localPlayer == null || !RoleHUDUtility.IsValidNetworkObject(localPlayer))
            return;

        RoleHUDUtility.CollectConfirmedPlayersByRole(
            localPlayer.Runner,
            NetworkPlayerTeam.Thief,
            cachedThieves);

        int capturedCount = 0;
        int remainingCount = 0;

        for (int i = 0; i < cachedThieves.Count; i++)
        {
            NetworkPlayerController thief = cachedThieves[i];
            if (thief == null || !RoleHUDUtility.IsValidNetworkObject(thief))
                continue;

            // Downed or BeingCarried players are NOT counted as Captured; Captured or Dead are out of action.
            if (thief.IsCaptured || thief.IsDead)
                capturedCount++;
            else
                remainingCount++;
        }

        gardenInfoUI?.UpdateThiefCount(capturedCount, remainingCount);
        UpdateThiefTrackingSlots();
    }

    private void UpdateThiefTrackingSlots()
    {
        if (thiefTrackingSlots == null || thiefTrackingSlots.Length == 0)
            return;

        for (int i = 0; i < thiefTrackingSlots.Length; i++)
        {
            ThiefTrackSlot slot = thiefTrackingSlots[i];
            if (slot == null)
                continue;

            if (i < cachedThieves.Count)
            {
                NetworkPlayerController thief = cachedThieves[i];
                if (slot.root != null && !slot.root.activeSelf)
                    slot.root.SetActive(true);

                if (slot.nameText != null)
                    slot.nameText.text = RoleHUDUtility.FormatPlayerName(thief);

                if (slot.stateText != null)
                    slot.stateText.text = RoleHUDUtility.FormatThiefCondition(thief);
            }
            else if (slot.root != null && slot.root.activeSelf)
            {
                slot.root.SetActive(false);
            }
        }
    }

    private void ClearTrackingSlots()
    {
        if (thiefTrackingSlots == null)
            return;

        for (int i = 0; i < thiefTrackingSlots.Length; i++)
        {
            ThiefTrackSlot slot = thiefTrackingSlots[i];
            if (slot != null && slot.root != null)
                slot.root.SetActive(false);
        }
    }

    private void CheckRemainingTimeMilestones()
    {
        if (notificationUI == null || !RoleHUDUtility.IsValidNetworkObject(matchState))
            return;

        if (matchState.Phase != NetworkMatchPhase.Playing)
            return;

        float remaining = matchState.PlayingTimeRemaining;
        if (remaining <= 0f)
            return;

        for (int i = 0; i < RemainingTimeMilestones.Length; i++)
        {
            int milestone = RemainingTimeMilestones[i];
            if (remaining <= milestone && remaining > milestone - 2f && announcedTimeMilestones.Add(milestone))
                notificationUI.ShowRemainingTimeMilestone(milestone);
        }
    }

    private void AnnouncePhaseIfChanged(NetworkMatchState state)
    {
        if (state == null || !RoleHUDUtility.IsValidNetworkObject(state))
            return;

        if (hasAnnouncedPhase && state.Phase == lastAnnouncedPhase)
            return;

        hasAnnouncedPhase = true;
        lastAnnouncedPhase = state.Phase;

        if (state.Phase == NetworkMatchPhase.Playing)
            announcedTimeMilestones.Clear();

        notificationUI?.ShowMatchPhaseAction(state.Phase, state.Outcome);
    }

    private bool IsSameRunner(Fusion.NetworkRunner runner)
    {
        return runner != null &&
               RoleHUDUtility.IsValidNetworkObject(localPlayer) &&
               localPlayer.Runner == runner;
    }

    private void HandleLocalRoleStateChanged(NetworkPlayerRoleState roleState)
    {
        if (!RoleHUDUtility.IsValidNetworkObject(roleState) || !roleState.Object.HasInputAuthority)
            return;

        if (!roleState.IsRoleConfirmed || roleState.CurrentRole != NetworkPlayerTeam.OrchardOwner)
        {
            ClearLocalBinding();
            return;
        }

        NetworkPlayerController controller = roleState.GetComponent<NetworkPlayerController>();
        if (RoleHUDUtility.IsValidNetworkObject(controller))
        {
            BindLocalOwner(controller, roleState);
            RefreshAllImmediate();
        }
    }

    private void HandleLocalRoleStateDespawned(NetworkPlayerRoleState roleState)
    {
        if (roleState != null && roleState == localRoleState)
        {
            ClearLocalBinding();
            gardenInfoUI?.ResetDisplay();
            abilityUI?.UpdateAbilities(null);
            ClearTrackingSlots();
        }
    }

    private void HandleAnyInventoryChanged(NetworkPlayerData data)
    {
        if (data != null && IsSameRunner(data.Runner))
            mangoProgressDirty = true;
    }

    private void HandleAnyPlayerHudStateChanged(NetworkPlayerController player)
    {
        if (player == null || !RoleHUDUtility.IsValidNetworkObject(localPlayer))
            return;

        if (player.Runner == localPlayer.Runner)
            thiefRosterDirty = true;
    }

    private void HandleMatchPhaseChanged(NetworkMatchState state)
    {
        if (state == null || !IsSameRunner(state.Runner))
            return;

        matchState = state;
        gardenInfoUI?.UpdateTimer(matchState);
        AnnouncePhaseIfChanged(matchState);
    }

    private void HandleTreeHarvestStarted(NetworkMatchState state, string treeName)
    {
        if (state == null || !IsSameRunner(state.Runner))
            return;

        notificationUI?.ShowTreeHarvestWarning(treeName);
    }

    private void HandleThiefCaptured(NetworkMatchState state, int capturedPlayerId, string treeName)
    {
        if (state == null || !IsSameRunner(state.Runner))
            return;

        thiefRosterDirty = true;
        notificationUI?.ShowThiefCapturedAction(capturedPlayerId, treeName);
    }

    private void HandleThiefRescued(NetworkMatchState state, int rescuerPlayerId, int rescuedPlayerId)
    {
        if (state == null || !IsSameRunner(state.Runner))
            return;

        thiefRosterDirty = true;
        notificationUI?.ShowThiefRescuedWarning(rescuerPlayerId, rescuedPlayerId);
    }

    private void HandleTeamMangoGoalReached(NetworkMatchState state, int totalDeposited, int goal)
    {
        if (state == null || !IsSameRunner(state.Runner))
            return;

        mangoProgressDirty = true;
        notificationUI?.ShowTeamMangoGoalWarning(totalDeposited, goal);
    }

    private void HandleTrapAlarmTriggered(NetworkMatchState state, Vector3 alarmPosition)
    {
        if (state == null || !IsSameRunner(state.Runner))
            return;

        float dist = -1f;
        string direction = null;
        if (localPlayer != null && RoleHUDUtility.IsValidNetworkObject(localPlayer))
        {
            Vector3 delta = alarmPosition - localPlayer.transform.position;
            delta.y = 0f;
            dist = delta.magnitude;
            if (dist > 0.5f)
            {
                float angle = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                if (angle < 0f) angle += 360f;
                string[] dirs = { "Bắc", "Đông Bắc", "Đông", "Đông Nam", "Nam", "Tây Nam", "Tây", "Tây Bắc" };
                int idx = Mathf.RoundToInt(angle / 45f) % 8;
                direction = dirs[idx];
            }
        }

        notificationUI?.ShowTrapAlarmWarning(dist, direction);
    }
}
