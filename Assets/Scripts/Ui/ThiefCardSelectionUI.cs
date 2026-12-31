
using Assets.Scripts.GameManager;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class ThiefCardSelectionUI : MonoBehaviour
{
    [Header("Card Selection Panel")]
    [SerializeField] private GameObject cardSelectionPanel;

    [Header("Card Buttons")]
    [SerializeField] private Button speedButton;
    [SerializeField] private Button oneHitGuardButton;
    [SerializeField] private Button extraStaminaButton;
    [SerializeField] private Button obstacleVaultButton;

    [Header("Exit Button")]
    [SerializeField] private Button exitButton;

    [Header("Optional Selection Status")]
    [SerializeField] private TMP_Text selectionStatusText;

    [Header("Selected Card Visual")]
    [SerializeField] private Color selectedCardColor = new Color(0.45f, 0.9f, 0.45f, 1f);

    private ThiefCardUpgrade localUpgrade;
    private NetworkMatchState matchState;
    private bool hasClosedPanel;
    private bool cursorOverrideActive;
    private bool hasExternalVisibilityGate;
    private bool externalVisibilityAllowed;

    private float nextPlayerSearchTime;
    private float nextButtonRefreshTime;
    private const float DiscoveryIntervalSeconds = 0.2f;
    private const float ButtonRefreshIntervalSeconds = 0.15f;

    private CursorLockMode previousCursorLockState;
    private bool previousCursorVisible;

    private ColorBlock speedDefaultColors;
    private ColorBlock oneHitGuardDefaultColors;
    private ColorBlock extraStaminaDefaultColors;
    private ColorBlock obstacleVaultDefaultColors;

    private void Awake()
    {
        CacheButtonColors();

        if (cardSelectionPanel == null)
        {
            Debug.LogWarning("[Card UI] cardSelectionPanel is not assigned in the Inspector.", this);
        }
        else if (cardSelectionPanel == gameObject)
        {
            Debug.LogError("[Card UI] cardSelectionPanel must not reference the same GameObject as ThiefCardSelectionUI.", this);
            cardSelectionPanel = null;
        }
        else
        {
            cardSelectionPanel.SetActive(false);
        }
    }

    private void OnEnable()
    {
        RegisterButtonEvents();
        SubscribeNetworkEvents();
        RefreshLocalPlayer(forceSearch: true);
        RefreshUI(forceButtonRefresh: true);
    }

    private void OnDisable()
    {
        UnregisterButtonEvents();
        UnsubscribeNetworkEvents();
        RestoreCursor();
    }

    private void OnDestroy()
    {
        UnregisterButtonEvents();
        UnsubscribeNetworkEvents();
        RestoreCursor();
    }

    private void Update()
    {
        if (!IsValidLocalUpgrade(localUpgrade))
        {
            if (localUpgrade != null || matchState != null)
            {
                localUpgrade = null;
                matchState = null;
                RefreshUI(forceButtonRefresh: false);
            }

            if (Time.unscaledTime >= nextPlayerSearchTime)
            {
                nextPlayerSearchTime = Time.unscaledTime + DiscoveryIntervalSeconds;
                RefreshLocalPlayer(forceSearch: true);
                RefreshUI(forceButtonRefresh: true);
            }

            return;
        }

        if (!HasValidMatchState() && Time.unscaledTime >= nextPlayerSearchTime)
        {
            nextPlayerSearchTime = Time.unscaledTime + DiscoveryIntervalSeconds;
            ResolveMatchState();
        }

        RefreshUI(forceButtonRefresh: false);
    }

    public void SyncFromVisibilityController(bool allowed)
    {
        hasExternalVisibilityGate = true;
        externalVisibilityAllowed = allowed;

        if (!IsValidLocalUpgrade(localUpgrade))
            RefreshLocalPlayer(forceSearch: true);

        RefreshUI(forceButtonRefresh: allowed);
    }

    private void SubscribeNetworkEvents()
    {
        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleStateChanged;
        NetworkPlayerRoleState.LocalRoleStateChanged += HandleLocalRoleStateChanged;

        NetworkPlayerRoleState.LocalRoleStateDespawned -= HandleLocalRoleStateDespawned;
        NetworkPlayerRoleState.LocalRoleStateDespawned += HandleLocalRoleStateDespawned;

        ThiefCardUpgrade.AnyCardSelectionChanged -= HandleAnyCardSelectionChanged;
        ThiefCardUpgrade.AnyCardSelectionChanged += HandleAnyCardSelectionChanged;

        ThiefCardUpgrade.LocalCardUpgradeDespawned -= HandleLocalCardUpgradeDespawned;
        ThiefCardUpgrade.LocalCardUpgradeDespawned += HandleLocalCardUpgradeDespawned;

        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkMatchState.PhaseChanged += HandleMatchPhaseChanged;
    }

    private void UnsubscribeNetworkEvents()
    {
        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleStateChanged;
        NetworkPlayerRoleState.LocalRoleStateDespawned -= HandleLocalRoleStateDespawned;
        ThiefCardUpgrade.AnyCardSelectionChanged -= HandleAnyCardSelectionChanged;
        ThiefCardUpgrade.LocalCardUpgradeDespawned -= HandleLocalCardUpgradeDespawned;
        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
    }

    private void HandleLocalRoleStateChanged(NetworkPlayerRoleState roleState)
    {
        if (roleState == null || roleState.Object == null || !roleState.Object.IsValid || !roleState.Object.HasInputAuthority)
            return;

        localUpgrade = roleState.GetComponent<ThiefCardUpgrade>();
        ResolveMatchState();
        RefreshUI(forceButtonRefresh: true);
    }

    private void HandleLocalRoleStateDespawned(NetworkPlayerRoleState roleState)
    {
        if (roleState == null || localUpgrade == null || localUpgrade.gameObject != roleState.gameObject)
            return;

        localUpgrade = null;
        matchState = null;
        RefreshUI(forceButtonRefresh: false);
    }

    private void HandleAnyCardSelectionChanged(ThiefCardUpgrade upgrade)
    {
        if (upgrade != null && upgrade.Object != null && upgrade.Object.IsValid && upgrade.Object.HasInputAuthority)
        {
            localUpgrade = upgrade;
            ResolveMatchState();
        }

        RefreshUI(forceButtonRefresh: true);
    }

    private void HandleLocalCardUpgradeDespawned(ThiefCardUpgrade upgrade)
    {
        if (upgrade == null || upgrade != localUpgrade)
            return;

        localUpgrade = null;
        matchState = null;
        RefreshUI(forceButtonRefresh: false);
    }

    private void HandleMatchPhaseChanged(NetworkMatchState state)
    {
        if (state == null || state.Object == null || !state.Object.IsValid)
            return;

        if (IsValidLocalUpgrade(localUpgrade) && state.Runner != localUpgrade.Runner)
            return;

        matchState = state;
        RefreshUI(forceButtonRefresh: true);
    }

    private void CacheButtonColors()
    {
        if (speedButton != null) speedDefaultColors = speedButton.colors;
        if (oneHitGuardButton != null) oneHitGuardDefaultColors = oneHitGuardButton.colors;
        if (extraStaminaButton != null) extraStaminaDefaultColors = extraStaminaButton.colors;
        if (obstacleVaultButton != null) obstacleVaultDefaultColors = obstacleVaultButton.colors;
    }

    private void RegisterButtonEvents()
    {
        UnregisterButtonEvents();
        if (speedButton != null) speedButton.onClick.AddListener(OnSpeedClicked);
        if (oneHitGuardButton != null) oneHitGuardButton.onClick.AddListener(OnOneHitGuardClicked);
        if (extraStaminaButton != null) extraStaminaButton.onClick.AddListener(OnExtraStaminaClicked);
        if (obstacleVaultButton != null) obstacleVaultButton.onClick.AddListener(OnObstacleVaultClicked);
        if (exitButton != null) exitButton.onClick.AddListener(OnExitClicked);
    }

    private void UnregisterButtonEvents()
    {
        if (speedButton != null) speedButton.onClick.RemoveListener(OnSpeedClicked);
        if (oneHitGuardButton != null) oneHitGuardButton.onClick.RemoveListener(OnOneHitGuardClicked);
        if (extraStaminaButton != null) extraStaminaButton.onClick.RemoveListener(OnExtraStaminaClicked);
        if (obstacleVaultButton != null) obstacleVaultButton.onClick.RemoveListener(OnObstacleVaultClicked);
        if (exitButton != null) exitButton.onClick.RemoveListener(OnExitClicked);
    }

    private void OnSpeedClicked() => SelectCard(ThiefCardType.Speed);
    private void OnOneHitGuardClicked() => SelectCard(ThiefCardType.OneHitGuard);
    private void OnExtraStaminaClicked() => SelectCard(ThiefCardType.ExtraStamina);
    private void OnObstacleVaultClicked() => SelectCard(ThiefCardType.ObstacleVault);

    private void OnExitClicked()
    {
        hasClosedPanel = true;

        if (cardSelectionPanel != null)
            cardSelectionPanel.SetActive(false);

        RestoreCursor();
        Debug.Log("[Card UI] Player closed card selection panel.");
    }

    private void SelectCard(ThiefCardType card)
    {
        if (!CanSelectCard())
        {
            Debug.LogWarning("[Card UI] Cannot select card at this time.");
            return;
        }

        if (!localUpgrade.IsCardAvailable(card))
        {
            GameAudioManager.Play2D(GameSoundId.UiError);
            Debug.LogWarning($"[Card UI] Card {card} has already been selected by another Thief.");
            RefreshCardButtons();
            RefreshSelectionStatus();
            return;
        }

        bool requestSent = localUpgrade.RequestSelectCard(card);

        if (requestSent)
        {
            GameAudioManager.Play2D(GameSoundId.UiCardSelect);
            Debug.Log($"[Card UI] Sent selection request: {card}");
        }
        else
        {
            GameAudioManager.Play2D(GameSoundId.UiError);
            Debug.LogWarning($"[Card UI] Failed to send selection request: {card}");
        }
    }

    private bool CanSelectCard()
    {
        return localUpgrade != null &&
               localUpgrade.Object != null &&
               localUpgrade.Object.IsValid &&
               localUpgrade.Object.HasInputAuthority &&
               localUpgrade.IsThief &&
               !localUpgrade.IsCardSelectionCompleted &&
               IsPreparingPhase();
    }

    private bool HasValidMatchState()
    {
        return matchState != null &&
               matchState.Object != null &&
               matchState.Object.IsValid &&
               (localUpgrade == null || matchState.Runner == localUpgrade.Runner);
    }

    private bool IsPreparingPhase()
    {
        return HasValidMatchState() &&
               matchState.Phase == NetworkMatchPhase.Preparing;
    }

    private void RefreshLocalPlayer(bool forceSearch = false)
    {
        if (IsValidLocalUpgrade(localUpgrade))
        {
            ResolveMatchState();
            return;
        }

        localUpgrade = null;
        matchState = null;

        if (!forceSearch)
            return;

        ThiefCardUpgrade[] upgrades = FindObjectsByType<ThiefCardUpgrade>(FindObjectsSortMode.None);

        foreach (ThiefCardUpgrade upgrade in upgrades)
        {
            if (!IsValidLocalUpgrade(upgrade)) continue;

            localUpgrade = upgrade;
            ResolveMatchState();
            break;
        }
    }

    private bool IsValidLocalUpgrade(ThiefCardUpgrade upgrade)
    {
        return upgrade != null &&
               upgrade.Object != null &&
               upgrade.Object.IsValid &&
               upgrade.Object.HasInputAuthority;
    }

    private void ResolveMatchState()
    {
        if (localUpgrade == null || localUpgrade.Runner == null || !localUpgrade.Runner.IsRunning)
        {
            matchState = null;
            return;
        }

        if (matchState != null &&
            matchState.Runner == localUpgrade.Runner &&
            matchState.Object != null &&
            matchState.Object.IsValid)
            return;

        matchState = null;

        NetworkMatchState[] states = FindObjectsByType<NetworkMatchState>(FindObjectsSortMode.None);

        foreach (NetworkMatchState state in states)
        {
            if (state == null ||
                state.Runner != localUpgrade.Runner ||
                state.Object == null ||
                !state.Object.IsValid)
                continue;

            if (matchState != null)
            {
                matchState = null;
                Debug.LogError("[Card UI] Multiple NetworkMatchState objects found.");
                return;
            }

            matchState = state;
        }
    }

    private void RefreshUI(bool forceButtonRefresh = false)
    {
        if (cardSelectionPanel == null) return;

        bool isLocalThief = IsValidLocalUpgrade(localUpgrade) && localUpgrade.IsThief;
        bool isCardCompleted = isLocalThief && localUpgrade.IsCardSelectionCompleted;
        bool isPreparingThief = isLocalThief && IsPreparingPhase() && !isCardCompleted;

        if (!isPreparingThief) hasClosedPanel = false;

        bool allowedByController = !hasExternalVisibilityGate || externalVisibilityAllowed;
        bool shouldDisplay = allowedByController && isPreparingThief && !hasClosedPanel;

        bool visibilityChanged = cardSelectionPanel.activeSelf != shouldDisplay;
        if (visibilityChanged)
            cardSelectionPanel.SetActive(shouldDisplay);

        if (shouldDisplay)
        {
            UnlockCursor();

            if (forceButtonRefresh || visibilityChanged || Time.unscaledTime >= nextButtonRefreshTime)
            {
                nextButtonRefreshTime = Time.unscaledTime + ButtonRefreshIntervalSeconds;
                RefreshCardButtons();
                RefreshSelectionStatus();
            }
        }
        else
        {
            RestoreCursor();
        }
    }

    private void UnlockCursor()
    {
        if (!cursorOverrideActive)
        {
            previousCursorLockState = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            cursorOverrideActive = true;
        }

        // Báo cho camera biết UI đang cần chuột. Camera không được khóa chuột
        // lại trong lúc người chơi đang chọn thẻ.
        LocalPlayerCameraFollow.SetUICursorOverride(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void RestoreCursor()
    {
        // Luôn nhả override, kể cả khi panel bị đóng bởi đổi phase hoặc OnDestroy.
        LocalPlayerCameraFollow.SetUICursorOverride(false);

        if (!cursorOverrideActive) return;

        Cursor.lockState = previousCursorLockState;
        Cursor.visible = previousCursorVisible;
        cursorOverrideActive = false;
    }

    private void RefreshCardButtons()
    {
        if (localUpgrade == null) return;

        bool canChangeCard = CanSelectCard();

        SetCardButtonState(speedButton, speedDefaultColors, ThiefCardType.Speed, canChangeCard);
        SetCardButtonState(oneHitGuardButton, oneHitGuardDefaultColors, ThiefCardType.OneHitGuard, canChangeCard);
        SetCardButtonState(extraStaminaButton, extraStaminaDefaultColors, ThiefCardType.ExtraStamina, canChangeCard);
        SetCardButtonState(obstacleVaultButton, obstacleVaultDefaultColors, ThiefCardType.ObstacleVault, canChangeCard);
    }

    private void SetCardButtonState(Button button, ColorBlock defaultColors, ThiefCardType card, bool canChangeCard)
    {
        if (button == null) return;

        bool available = localUpgrade.IsCardAvailable(card);
        button.interactable = canChangeCard && available;

        UpdateButtonHighlight(
            button,
            defaultColors,
            localUpgrade.HasSelectedCard && localUpgrade.SelectedCard == card);
    }

    private void UpdateButtonHighlight(Button button, ColorBlock defaultColors, bool isSelected)
    {
        if (button == null) return;

        ColorBlock colors = defaultColors;

        if (isSelected)
        {
            colors.normalColor = selectedCardColor;
            colors.highlightedColor = selectedCardColor;
            colors.pressedColor = selectedCardColor;
            colors.selectedColor = selectedCardColor;
        }

        button.colors = colors;
    }

    private void RefreshSelectionStatus()
    {
        if (selectionStatusText == null || localUpgrade == null) return;

        if (!localUpgrade.HasSelectedCard)
        {
            selectionStatusText.text = "Bạn chưa chọn thẻ.";
            return;
        }

        selectionStatusText.text = $"Thẻ đã chọn: {GetCardDisplayName(localUpgrade.SelectedCard)}";
    }

    private string GetCardDisplayName(ThiefCardType card)
    {
        switch (card)
        {
            case ThiefCardType.Speed: return "Speed";
            case ThiefCardType.OneHitGuard: return "One Hit Guard";
            case ThiefCardType.ExtraStamina: return "Extra Stamina";
            case ThiefCardType.ObstacleVault: return "Obstacle Vault";
            default: return "None";
        }
    }

    public void OpenSelectionPanel()
    {
        hasClosedPanel = false;
        RefreshLocalPlayer(forceSearch: true);
        RefreshUI(forceButtonRefresh: true);
    }
}
