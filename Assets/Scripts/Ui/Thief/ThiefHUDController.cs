using System.Collections.Generic;
using Assets.Scripts.GameManager;
using UnityEngine;

/// <summary>
/// Root coordinator for all Thief-specific HUD modules.
/// Reads ONLY synchronized gameplay state and the local Thief player (HasInputAuthority).
/// Never modifies authoritative gameplay values or toggles OwnerHUD.
/// </summary>
[DisallowMultipleComponent]
public sealed class ThiefHUDController : MonoBehaviour
{
    [Header("Thief HUD Modules")]
    [SerializeField] private ThiefPlayerInfoUI playerInfoUI;
    [SerializeField] private ThiefInventoryUI inventoryUI;
    [SerializeField] private ThiefTeammatePanelUI teammatePanelUI;
    [SerializeField] private ThiefNotificationUI notificationUI;
    [SerializeField] private ThiefInteractionUI interactionUI;

    [Header("Refresh Intervals")]
    [SerializeField, Min(0.1f)] private float bindingSearchInterval = 0.25f;
    [SerializeField, Min(0.1f)] private float rosterRefreshInterval = 0.5f;
    [SerializeField, Min(1f)] private float captureDeadlineWarningThreshold = 15f;

    private readonly List<NetworkPlayerController> cachedTeammates = new(4);
    private readonly HashSet<int> announcedCaptureDeadlines = new();

    private NetworkPlayerController localPlayer;
    private NetworkPlayerRoleState localRoleState;
    private NetworkPlayerData localPlayerData;
    private NetworkMatchState matchState;

    private bool playerHealthDirty = true;
    private bool inventoryDirty = true;
    private bool teammatesDirty = true;
    private float nextBindSearchTime;
    private float nextRosterRefreshTime;

    private void Awake()
    {
        ResolveModuleReferences();
    }

    private void OnEnable()
    {
        SubscribeEvents();
        playerHealthDirty = true;
        inventoryDirty = true;
        teammatesDirty = true;
        TryBindLocalThief(forceSearch: true);
        RefreshAllImmediate();
    }

    private void OnDisable()
    {
        UnsubscribeEvents();
        ClearLocalBinding();
        notificationUI?.ClearAll();
        interactionUI?.HidePrompt(force: true);
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();
    }

    private void Update()
    {
        notificationUI?.TickNotifications();

        if (!RoleHUDUtility.IsValidLocalRolePlayer(localPlayer, localRoleState, NetworkPlayerTeam.Thief))
        {
            if (localPlayer != null || localRoleState != null)
            {
                ClearLocalBinding();
                playerInfoUI?.ResetDisplay();
                inventoryUI?.ResetDisplay();
                teammatePanelUI?.HideAllSlots();
                interactionUI?.HidePrompt(force: true);
            }

            if (Time.unscaledTime >= nextBindSearchTime)
            {
                nextBindSearchTime = Time.unscaledTime + bindingSearchInterval;
                if (TryBindLocalThief(forceSearch: true))
                    RefreshAllImmediate();
            }

            return;
        }

        if (!RoleHUDUtility.IsValidNetworkObject(matchState) && Time.unscaledTime >= nextBindSearchTime)
        {
            nextBindSearchTime = Time.unscaledTime + bindingSearchInterval;
            matchState = NetworkMatchState.FindForRunner(localPlayer.Runner);
        }

        // Smooth local stamina and interaction progress updates.
        playerInfoUI?.UpdateStamina(localPlayer.Stamina, localPlayer.MaxStaminaForHUD);

        bool isPlaying = RoleHUDUtility.IsValidNetworkObject(matchState) &&
                         matchState.Phase == NetworkMatchPhase.Playing;
        interactionUI?.UpdateInteraction(localPlayer, localPlayerData, cachedTeammates, isPlaying);

        if (Time.unscaledTime >= nextRosterRefreshTime)
        {
            nextRosterRefreshTime = Time.unscaledTime + rosterRefreshInterval;
            teammatesDirty = true;
            inventoryDirty = true;
            playerHealthDirty = true;
        }

        if (playerHealthDirty)
        {
            playerHealthDirty = false;
            RefreshLocalHealth();
        }

        if (inventoryDirty)
        {
            inventoryDirty = false;
            RefreshInventory();
        }

        if (teammatesDirty)
        {
            teammatesDirty = false;
            RefreshTeammates();
        }
    }

    private void ResolveModuleReferences()
    {
        if (playerInfoUI == null)
            playerInfoUI = GetComponentInChildren<ThiefPlayerInfoUI>(true);
        if (inventoryUI == null)
            inventoryUI = GetComponentInChildren<ThiefInventoryUI>(true);
        if (teammatePanelUI == null)
            teammatePanelUI = GetComponentInChildren<ThiefTeammatePanelUI>(true);
        if (notificationUI == null)
            notificationUI = GetComponentInChildren<ThiefNotificationUI>(true);
        if (interactionUI == null)
            interactionUI = GetComponentInChildren<ThiefInteractionUI>(true);

        if (playerInfoUI == null)
            Debug.LogWarning("[ThiefHUD] ThiefHUDController: playerInfoUI is not assigned.", this);
        if (inventoryUI == null)
            Debug.LogWarning("[ThiefHUD] ThiefHUDController: inventoryUI is not assigned.", this);
        if (teammatePanelUI == null)
            Debug.LogWarning("[ThiefHUD] ThiefHUDController: teammatePanelUI is not assigned.", this);
        if (notificationUI == null)
            Debug.LogWarning("[ThiefHUD] ThiefHUDController: notificationUI is not assigned.", this);
        if (interactionUI == null)
            Debug.LogWarning("[ThiefHUD] ThiefHUDController: interactionUI is not assigned.", this);
    }

    private void SubscribeEvents()
    {
        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleStateChanged;
        NetworkPlayerRoleState.LocalRoleStateChanged += HandleLocalRoleStateChanged;

        NetworkPlayerRoleState.LocalRoleStateDespawned -= HandleLocalRoleStateDespawned;
        NetworkPlayerRoleState.LocalRoleStateDespawned += HandleLocalRoleStateDespawned;

        ThiefCardUpgrade.LocalCardSelectionChanged -= HandleLocalCardSelectionChanged;
        ThiefCardUpgrade.LocalCardSelectionChanged += HandleLocalCardSelectionChanged;

        NetworkPlayerData.AnyInventoryChanged -= HandleAnyInventoryChanged;
        NetworkPlayerData.AnyInventoryChanged += HandleAnyInventoryChanged;

        NetworkPlayerController.AnyPlayerHudStateChanged -= HandleAnyPlayerHudStateChanged;
        NetworkPlayerController.AnyPlayerHudStateChanged += HandleAnyPlayerHudStateChanged;

        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkMatchState.PhaseChanged += HandleMatchPhaseChanged;

        NetworkMatchState.ThiefCaptured -= HandleThiefCaptured;
        NetworkMatchState.ThiefCaptured += HandleThiefCaptured;

        NetworkMatchState.ThiefRescued -= HandleThiefRescued;
        NetworkMatchState.ThiefRescued += HandleThiefRescued;

        NetworkMatchState.TeamMangoGoalReached -= HandleTeamMangoGoalReached;
        NetworkMatchState.TeamMangoGoalReached += HandleTeamMangoGoalReached;

        NetworkMatchState.EscapeExitAvailable -= HandleEscapeExitAvailable;
        NetworkMatchState.EscapeExitAvailable += HandleEscapeExitAvailable;
    }

    private void UnsubscribeEvents()
    {
        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleStateChanged;
        NetworkPlayerRoleState.LocalRoleStateDespawned -= HandleLocalRoleStateDespawned;
        ThiefCardUpgrade.LocalCardSelectionChanged -= HandleLocalCardSelectionChanged;
        NetworkPlayerData.AnyInventoryChanged -= HandleAnyInventoryChanged;
        NetworkPlayerController.AnyPlayerHudStateChanged -= HandleAnyPlayerHudStateChanged;
        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkMatchState.ThiefCaptured -= HandleThiefCaptured;
        NetworkMatchState.ThiefRescued -= HandleThiefRescued;
        NetworkMatchState.TeamMangoGoalReached -= HandleTeamMangoGoalReached;
        NetworkMatchState.EscapeExitAvailable -= HandleEscapeExitAvailable;
    }

    private bool TryBindLocalThief(bool forceSearch)
    {
        if (!forceSearch && RoleHUDUtility.IsValidLocalRolePlayer(localPlayer, localRoleState, NetworkPlayerTeam.Thief))
            return true;

        if (!RoleHUDUtility.TryFindLocalPlayerForRole(NetworkPlayerTeam.Thief, out NetworkPlayerController foundPlayer, out NetworkPlayerRoleState foundRole))
            return false;

        BindLocalThief(foundPlayer, foundRole);
        return true;
    }

    private void BindLocalThief(NetworkPlayerController player, NetworkPlayerRoleState roleState)
    {
        localPlayer = player;
        localRoleState = roleState;
        localPlayerData = player != null ? player.GetComponent<NetworkPlayerData>() : null;
        matchState = player != null ? NetworkMatchState.FindForRunner(player.Runner) : null;

        if (localPlayerData == null)
            Debug.LogWarning("[ThiefHUD] Local Thief player is missing NetworkPlayerData component.", this);

        playerInfoUI?.SetPlayerName(RoleHUDUtility.FormatPlayerName(localPlayer));
        playerHealthDirty = true;
        inventoryDirty = true;
        teammatesDirty = true;
    }

    private void ClearLocalBinding()
    {
        localPlayer = null;
        localRoleState = null;
        localPlayerData = null;
        matchState = null;
        cachedTeammates.Clear();
        announcedCaptureDeadlines.Clear();
    }

    private void RefreshAllImmediate()
    {
        if (!RoleHUDUtility.IsValidLocalRolePlayer(localPlayer, localRoleState, NetworkPlayerTeam.Thief))
            return;

        playerInfoUI?.SetPlayerName(RoleHUDUtility.FormatPlayerName(localPlayer));
        playerInfoUI?.UpdateStamina(localPlayer.Stamina, localPlayer.MaxStaminaForHUD);
        RefreshLocalHealth();
        RefreshInventory();
        RefreshTeammates();
    }

    private void RefreshLocalHealth()
    {
        if (!RoleHUDUtility.IsValidNetworkObject(localPlayer))
            return;

        playerInfoUI?.UpdateHealth(
            localPlayer.CurrentHeartsForHUD,
            localPlayer.MaxHeartsForHUD,
            localPlayer.IsDowned,
            localPlayer.IsCaptured);
    }

    private void RefreshInventory()
    {
        if (!RoleHUDUtility.IsValidNetworkObject(localPlayer))
            return;

        int carried = localPlayerData != null && RoleHUDUtility.IsValidNetworkObject(localPlayerData)
            ? localPlayerData.MangoCount
            : 0;

        RoleHUDUtility.CollectTeamMangoTotals(localPlayer.Runner, out _, out int teamDeposited);
        inventoryUI?.UpdateInventory(
            carried,
            NetworkPlayerData.MaxMangoCount,
            teamDeposited,
            NetworkPlayerData.TeamMangoGoal);
    }

    private void RefreshTeammates()
    {
        if (!RoleHUDUtility.IsValidNetworkObject(localPlayer))
            return;

        RoleHUDUtility.CollectConfirmedPlayersByRole(
            localPlayer.Runner,
            NetworkPlayerTeam.Thief,
            cachedTeammates,
            excludePlayerId: localPlayer.PlayerIdForHUD);

        teammatePanelUI?.UpdateTeammates(cachedTeammates);
        CheckTeammateCaptureDeadlines();
    }

    private void CheckTeammateCaptureDeadlines()
    {
        if (notificationUI == null)
            return;

        for (int i = 0; i < cachedTeammates.Count; i++)
        {
            NetworkPlayerController teammate = cachedTeammates[i];
            if (!RoleHUDUtility.IsValidNetworkObject(teammate))
                continue;

            int teammateId = teammate.PlayerIdForHUD;
            if (!teammate.IsCaptured || !teammate.HasCaptureDeathTimer)
            {
                announcedCaptureDeadlines.Remove(teammateId);
                continue;
            }

            float remaining = teammate.CaptureDeathTimeRemaining;
            if (remaining > 0f &&
                remaining <= captureDeadlineWarningThreshold &&
                announcedCaptureDeadlines.Add(teammateId))
            {
                notificationUI.ShowCaptureDeadlineWarning(teammateId, remaining);
            }
        }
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

        if (!roleState.IsRoleConfirmed || roleState.CurrentRole != NetworkPlayerTeam.Thief)
        {
            ClearLocalBinding();
            return;
        }

        NetworkPlayerController controller = roleState.GetComponent<NetworkPlayerController>();
        if (RoleHUDUtility.IsValidNetworkObject(controller))
        {
            BindLocalThief(controller, roleState);
            RefreshAllImmediate();
        }
    }

    private void HandleLocalRoleStateDespawned(NetworkPlayerRoleState roleState)
    {
        if (roleState != null && roleState == localRoleState)
        {
            ClearLocalBinding();
            playerInfoUI?.ResetDisplay();
            inventoryUI?.ResetDisplay();
            teammatePanelUI?.HideAllSlots();
            interactionUI?.HidePrompt(force: true);
        }
    }

    private void HandleLocalCardSelectionChanged(ThiefCardUpgrade upgrade)
    {
        if (upgrade != null && localPlayer != null && upgrade.gameObject == localPlayer.gameObject)
            playerHealthDirty = true;
    }

    private void HandleAnyInventoryChanged(NetworkPlayerData data)
    {
        if (data != null && IsSameRunner(data.Runner))
            inventoryDirty = true;
    }

    private void HandleAnyPlayerHudStateChanged(NetworkPlayerController player)
    {
        if (player == null || !RoleHUDUtility.IsValidNetworkObject(localPlayer))
            return;

        if (player.Runner != localPlayer.Runner)
            return;

        if (player == localPlayer)
            playerHealthDirty = true;
        else
            teammatesDirty = true;
    }

    private void HandleMatchPhaseChanged(NetworkMatchState state)
    {
        if (state == null || !IsSameRunner(state.Runner))
            return;

        matchState = state;
        notificationUI?.ShowMatchOutcomeAction(state.Phase, state.Outcome);
    }

    private void HandleThiefCaptured(NetworkMatchState state, int capturedPlayerId, string treeName)
    {
        if (state == null || !IsSameRunner(state.Runner))
            return;

        teammatesDirty = true;
        bool isLocal = localPlayer != null && capturedPlayerId == localPlayer.PlayerIdForHUD;
        if (isLocal)
            playerHealthDirty = true;

        notificationUI?.ShowTeammateCapturedWarning(capturedPlayerId, treeName, isLocal);
    }

    private void HandleThiefRescued(NetworkMatchState state, int rescuerPlayerId, int rescuedPlayerId)
    {
        if (state == null || !IsSameRunner(state.Runner))
            return;

        announcedCaptureDeadlines.Remove(rescuedPlayerId);
        teammatesDirty = true;
        if (localPlayer != null && rescuedPlayerId == localPlayer.PlayerIdForHUD)
            playerHealthDirty = true;

        notificationUI?.ShowTeammateRescuedAction(rescuerPlayerId, rescuedPlayerId);
    }

    private void HandleTeamMangoGoalReached(NetworkMatchState state, int totalDeposited, int goal)
    {
        if (state == null || !IsSameRunner(state.Runner))
            return;

        inventoryDirty = true;
        notificationUI?.ShowTeamMangoGoalReachedAction(totalDeposited, goal);
    }

    private void HandleEscapeExitAvailable(NetworkMatchState state, string exitLocationDescription)
    {
        if (state == null || !IsSameRunner(state.Runner))
            return;

        notificationUI?.ShowEscapeExitAvailableAction(exitLocationDescription);
    }
}
