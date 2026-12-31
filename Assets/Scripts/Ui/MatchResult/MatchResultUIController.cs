using System;
using Assets.Scripts.GameManager;
using MangoHeist.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Centralized controller for the four authoritative Match Result panels in GameScene:
/// ThiefVictory, ThiefDefeat, OwnerVictory, OwnerDefeat.
/// Reads ONLY synchronized NetworkMatchState outcome & statistics and the local player's confirmed role.
/// Coordinates BackToLobby (coordinated LobbyScene return) and ExitGame (returns to MenuScene, never quits app).
/// </summary>
[DisallowMultipleComponent]
public sealed class MatchResultUIController : MonoBehaviour
{
    private const string MenuSceneName = "MenuScene";

    [Serializable]
    public sealed class ResultPanelView
    {
        public GameObject root;
        public TMP_Text titleText;
        public TMP_Text messageText;
        public TMP_Text primaryStatText;
        public TMP_Text secondaryStatText;
        public TMP_Text tertiaryStatText;
        public Button backToLobbyButton;
        public Button exitGameButton;
    }

    [Header("Result Panels")]
    [SerializeField] private ResultPanelView thiefVictoryPanel = new();
    [SerializeField] private ResultPanelView thiefDefeatPanel = new();
    [SerializeField] private ResultPanelView ownerVictoryPanel = new();
    [SerializeField] private ResultPanelView ownerDefeatPanel = new();

    [Header("Spectator Coordinator")]
    [SerializeField] private ThiefSpectatorController spectatorController;

    [Header("Discovery")]
    [SerializeField, Min(0.1f)] private float searchInterval = 0.25f;

    private NetworkPlayerRoleState localRoleState;
    private NetworkMatchState matchState;
    private float nextSearchTime;
    private bool resultDisplayed;
    private bool sceneTransitionInProgress;

    private void Awake()
    {
        if (spectatorController == null)
            spectatorController = GetComponent<ThiefSpectatorController>();

        BindPanelButtons(thiefVictoryPanel);
        BindPanelButtons(thiefDefeatPanel);
        BindPanelButtons(ownerVictoryPanel);
        BindPanelButtons(ownerDefeatPanel);

        HideAllResultPanels();
    }

    private void OnEnable()
    {
        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkMatchState.PhaseChanged += HandleMatchPhaseChanged;

        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleChanged;
        NetworkPlayerRoleState.LocalRoleStateChanged += HandleLocalRoleChanged;

        TryResolveReferences();
        EvaluateAndDisplayResult();
    }

    private void OnDisable()
    {
        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleChanged;

        if (resultDisplayed)
            LocalPlayerCameraFollow.SetUICursorOverride(false);
    }

    private void OnDestroy()
    {
        UnbindPanelButtons(thiefVictoryPanel);
        UnbindPanelButtons(thiefDefeatPanel);
        UnbindPanelButtons(ownerVictoryPanel);
        UnbindPanelButtons(ownerDefeatPanel);

        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleChanged;
    }

    private void Update()
    {
        if (resultDisplayed)
            return;

        if (Time.unscaledTime >= nextSearchTime)
        {
            nextSearchTime = Time.unscaledTime + searchInterval;
            TryResolveReferences();
            EvaluateAndDisplayResult();
        }
    }

    private void BindPanelButtons(ResultPanelView panel)
    {
        if (panel == null)
            return;

        if (panel.backToLobbyButton != null)
            panel.backToLobbyButton.onClick.AddListener(OnBackToLobbyClicked);

        if (panel.exitGameButton != null)
            panel.exitGameButton.onClick.AddListener(OnExitGameClicked);
    }

    private void UnbindPanelButtons(ResultPanelView panel)
    {
        if (panel == null)
            return;

        if (panel.backToLobbyButton != null)
            panel.backToLobbyButton.onClick.RemoveListener(OnBackToLobbyClicked);

        if (panel.exitGameButton != null)
            panel.exitGameButton.onClick.RemoveListener(OnExitGameClicked);
    }

    private void TryResolveReferences()
    {
        if (localRoleState == null || !RoleHUDUtility.IsValidNetworkObject(localRoleState) ||
            !localRoleState.Object.HasInputAuthority)
        {
            NetworkPlayerRoleState[] roleStates = FindObjectsByType<NetworkPlayerRoleState>(FindObjectsSortMode.None);
            foreach (NetworkPlayerRoleState candidate in roleStates)
            {
                if (RoleHUDUtility.IsValidNetworkObject(candidate) &&
                    candidate.Object.HasInputAuthority &&
                    candidate.IsRoleConfirmed)
                {
                    localRoleState = candidate;
                    break;
                }
            }
        }

        if (!RoleHUDUtility.IsValidNetworkObject(matchState))
        {
            if (RoleHUDUtility.IsValidNetworkObject(localRoleState))
            {
                matchState = NetworkMatchState.FindForRunner(localRoleState.Runner);
            }
            else
            {
                NetworkMatchState[] states = FindObjectsByType<NetworkMatchState>(FindObjectsSortMode.None);
                foreach (NetworkMatchState candidate in states)
                {
                    if (RoleHUDUtility.IsValidNetworkObject(candidate))
                    {
                        matchState = candidate;
                        break;
                    }
                }
            }
        }
    }

    private void EvaluateAndDisplayResult()
    {
        if (resultDisplayed)
            return;

        if (!RoleHUDUtility.IsValidNetworkObject(matchState) ||
            matchState.Phase != NetworkMatchPhase.Finished ||
            matchState.Outcome == NetworkMatchOutcome.None)
        {
            return;
        }

        if (!RoleHUDUtility.IsValidNetworkObject(localRoleState) || !localRoleState.IsRoleConfirmed)
            return;

        ShowAuthoritativeResult(localRoleState.CurrentRole, matchState);
    }

    private void ShowAuthoritativeResult(NetworkPlayerTeam localRole, NetworkMatchState state)
    {
        resultDisplayed = true;
        sceneTransitionInProgress = false;

        spectatorController?.ForceHideForMatchResult();
        LocalPlayerCameraFollow.SetUICursorOverride(true);
        HideAllResultPanels();

        int mangoGoal = Mathf.Max(1, state.RequiredMangoGoal > 0 ? state.RequiredMangoGoal : NetworkPlayerData.TeamMangoGoal);
        int depositedMangoes = Mathf.Max(0, state.FinalDepositedMangoes);
        int originalThieves = Mathf.Max(1, state.OriginalThiefCount);
        int survivingThieves = Mathf.Clamp(state.FinalSurvivingThieves, 0, originalThieves);
        int eliminatedThieves = Mathf.Clamp(state.FinalEliminatedThieves, 0, originalThieves);
        int capturedThieves = Mathf.Clamp(state.FinalCapturedThieves, 0, originalThieves);

        bool thievesWon = state.Outcome == NetworkMatchOutcome.ThievesWin;
        ResultPanelView activePanel;

        if (localRole == NetworkPlayerTeam.Thief)
        {
            if (thievesWon)
            {
                activePanel = thiefVictoryPanel;
                PopulatePanel(
                    activePanel,
                    title: "THIEF VICTORY",
                    message: "Cả đội đã trốn thoát thành công!",
                    primaryStat: $"{depositedMangoes}/{mangoGoal}",
                    secondaryStat: $"{survivingThieves}/{originalThieves}",
                    tertiaryStat: string.Empty);
            }
            else
            {
                activePanel = thiefDefeatPanel;
                PopulatePanel(
                    activePanel,
                    title: "THIEF DEFEAT",
                    message: "Đội Thief không thể hoàn thành nhiệm vụ!",
                    primaryStat: $"{depositedMangoes}/{mangoGoal}",
                    secondaryStat: $"{survivingThieves}/{originalThieves}",
                    tertiaryStat: $"Bị loại: {eliminatedThieves}");
            }
        }
        else
        {
            if (!thievesWon)
            {
                activePanel = ownerVictoryPanel;
                PopulatePanel(
                    activePanel,
                    title: "OWNER VICTORY",
                    message: "Khu vườn đã được bảo vệ!",
                    primaryStat: $"{capturedThieves}/{originalThieves}",
                    secondaryStat: $"{depositedMangoes}/{mangoGoal}",
                    tertiaryStat: string.Empty);
            }
            else
            {
                activePanel = ownerDefeatPanel;
                PopulatePanel(
                    activePanel,
                    title: "OWNER DEFEAT",
                    message: "Những tên trộm đã trốn thoát!",
                    primaryStat: $"{depositedMangoes}/{mangoGoal}",
                    secondaryStat: string.Empty,
                    tertiaryStat: string.Empty);
            }
        }

        if (activePanel != null && activePanel.root != null)
            activePanel.root.SetActive(true);

        SetButtonsInteractable(true);

        Debug.Log(
            $"[MatchResultUI] Displayed panel for Role={localRole}, Outcome={state.Outcome} | " +
            $"Mangoes={depositedMangoes}/{mangoGoal}, Survivors={survivingThieves}/{originalThieves}, " +
            $"Eliminated={eliminatedThieves}, Captured={capturedThieves}/{originalThieves}.",
            this);
    }

    private static void PopulatePanel(
        ResultPanelView panel,
        string title,
        string message,
        string primaryStat,
        string secondaryStat,
        string tertiaryStat)
    {
        if (panel == null)
            return;

        if (panel.titleText != null)
            panel.titleText.text = title;

        if (panel.messageText != null)
            panel.messageText.text = message;

        if (panel.primaryStatText != null)
            panel.primaryStatText.text = primaryStat;

        if (panel.secondaryStatText != null)
            panel.secondaryStatText.text = secondaryStat;

        if (panel.tertiaryStatText != null)
        {
            bool hasTertiary = !string.IsNullOrEmpty(tertiaryStat);
            panel.tertiaryStatText.gameObject.SetActive(hasTertiary);
            panel.tertiaryStatText.text = tertiaryStat;
        }
    }

    private void HideAllResultPanels()
    {
        if (thiefVictoryPanel.root != null) thiefVictoryPanel.root.SetActive(false);
        if (thiefDefeatPanel.root != null) thiefDefeatPanel.root.SetActive(false);
        if (ownerVictoryPanel.root != null) ownerVictoryPanel.root.SetActive(false);
        if (ownerDefeatPanel.root != null) ownerDefeatPanel.root.SetActive(false);
    }

    private void SetButtonsInteractable(bool interactable)
    {
        SetPanelButtonsInteractable(thiefVictoryPanel, interactable);
        SetPanelButtonsInteractable(thiefDefeatPanel, interactable);
        SetPanelButtonsInteractable(ownerVictoryPanel, interactable);
        SetPanelButtonsInteractable(ownerDefeatPanel, interactable);
    }

    private static void SetPanelButtonsInteractable(ResultPanelView panel, bool interactable)
    {
        if (panel == null)
            return;

        if (panel.backToLobbyButton != null)
            panel.backToLobbyButton.interactable = interactable;

        if (panel.exitGameButton != null)
            panel.exitGameButton.interactable = interactable;
    }

    private void OnBackToLobbyClicked()
    {
        if (sceneTransitionInProgress)
            return;

        sceneTransitionInProgress = true;
        SetButtonsInteractable(false);
        LocalPlayerCameraFollow.SetUICursorOverride(false);

        PhotonLobbyManager lobbyManager = PhotonLobbyManager.Existing;
        if (lobbyManager != null && lobbyManager.IsInRoom)
        {
            lobbyManager.RequestReturnToLobbyAfterMatch();
            return;
        }

        if (RoleHUDUtility.IsValidNetworkObject(matchState))
        {
            matchState.RequestReturnToLobbyFromAnyClient();
            return;
        }

        Debug.LogWarning("[MatchResultUI] No active PhotonLobbyManager session found for BackToLobby; returning to MenuScene.", this);
        SceneManager.LoadScene(MenuSceneName);
    }

    private void OnExitGameClicked()
    {
        if (sceneTransitionInProgress)
            return;

        // IMPORTANT: ExitGame returns the player to MenuScene; it must NEVER call Application.Quit().
        sceneTransitionInProgress = true;
        SetButtonsInteractable(false);
        LocalPlayerCameraFollow.SetUICursorOverride(false);

        PhotonLobbyManager lobbyManager = PhotonLobbyManager.Existing;
        if (lobbyManager != null)
        {
            _ = lobbyManager.LeaveAndReturnToMenuAsync();
            return;
        }

        SceneManager.LoadScene(MenuSceneName);
    }

    private void HandleMatchPhaseChanged(NetworkMatchState state)
    {
        if (state != null)
            matchState = state;

        TryResolveReferences();
        EvaluateAndDisplayResult();
    }

    private void HandleLocalRoleChanged(NetworkPlayerRoleState roleState)
    {
        if (RoleHUDUtility.IsValidNetworkObject(roleState) && roleState.Object.HasInputAuthority)
            localRoleState = roleState;

        EvaluateAndDisplayResult();
    }
}
