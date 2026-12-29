using Assets.Scripts.GameManager;
using Fusion;
using MangoHeist.UI;
using UnityEngine;

/// <summary>
/// Centralized role-based HUD visibility controller for GameScene.
/// Reads ONLY the local player's confirmed role (HasInputAuthority) and
/// authoritative ThiefCardUpgrade / NetworkMatchState state to control
/// ThiefHUD, OwnerHUD, and coordination with ThiefCardSelectionUI.
/// </summary>
[DisallowMultipleComponent]
public sealed class RoleHUDVisibilityController : MonoBehaviour
{
    public static RoleHUDVisibilityController ActiveInstance { get; private set; }

    [Header("Role HUD Roots")]
    [SerializeField] private GameObject thiefHudRoot;
    [SerializeField] private GameObject ownerHudRoot;

    [Header("Card Selection UI (Optional - Auto-resolved if unassigned)")]
    [SerializeField] private ThiefCardSelectionUI thiefCardSelectionUI;

    [Header("Discovery")]
    [SerializeField, Min(0.05f)] private float playerSearchInterval = 0.2f;

    private NetworkPlayerRoleState localRoleState;
    private NetworkPlayerController localPlayerController;
    private ThiefCardUpgrade localCardUpgrade;
    private NetworkMatchState matchState;

    private float nextPlayerSearchTime;
    private float nextMatchStateSearchTime;
    private float nextCardUiSearchTime;

    private bool hasAppliedVisibility;
    private bool lastRoleConfirmed;
    private NetworkPlayerTeam lastRole;
    private bool lastCardCompleted;
    private bool lastLocalDead;
    private NetworkMatchPhase lastMatchPhase;
    private bool lastShowThiefHud;
    private bool lastShowOwnerHud;
    private bool lastShowCardSelection;
    private bool introBannerShown;

    public bool IsRoleConfirmed => HasValidLocalPlayer() && localRoleState.IsRoleConfirmed;
    public NetworkPlayerTeam ConfirmedRole => localRoleState != null ? localRoleState.CurrentRole : NetworkPlayerTeam.Thief;
    public bool IsCardSelectionCompleted => IsLocalThiefCardSelectionCompleted();
    public bool ShouldShowThiefHud => lastShowThiefHud;
    public bool ShouldShowOwnerHud => lastShowOwnerHud;
    public bool ShouldShowCardSelectionUI => lastShowCardSelection;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        ActiveInstance = null;
    }

    private void Awake()
    {
        ResolveReferences();
        // Always hide both role HUDs immediately on frame 0 so Inspector default active states never flash.
        ApplyVisibilityState(showThiefHud: false, showOwnerHud: false, showCardSelection: false, force: true);
    }

    private void OnEnable()
    {
        if (ActiveInstance != null && ActiveInstance != this)
        {
            Debug.LogWarning(
                $"[RoleHUD] Multiple RoleHUDVisibilityController instances detected ('{ActiveInstance.name}' and '{name}').",
                this);
        }
        else
        {
            ActiveInstance = this;
        }

        SubscribeEvents();
        TryBindExistingLocalPlayer();
        ResolveMatchState(forceSearch: true);
        RefreshVisibility(force: true);
    }

    private void OnDisable()
    {
        UnsubscribeEvents();

        if (ActiveInstance == this)
            ActiveInstance = null;
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();

        if (ActiveInstance == this)
            ActiveInstance = null;
    }

    private void Update()
    {
        if (!HasValidLocalPlayer())
        {
            if (localRoleState != null || localCardUpgrade != null)
            {
                ClearLocalPlayer();
                RefreshVisibility(force: true);
            }

            if (Time.unscaledTime >= nextPlayerSearchTime)
            {
                nextPlayerSearchTime = Time.unscaledTime + playerSearchInterval;
                if (TryBindExistingLocalPlayer())
                {
                    ResolveMatchState(forceSearch: true);
                    RefreshVisibility(force: true);
                }
            }

            return;
        }

        if (!HasValidMatchState() && Time.unscaledTime >= nextMatchStateSearchTime)
        {
            nextMatchStateSearchTime = Time.unscaledTime + playerSearchInterval;
            ResolveMatchState(forceSearch: true);
        }

        if (thiefCardSelectionUI == null && Time.unscaledTime >= nextCardUiSearchTime)
        {
            nextCardUiSearchTime = Time.unscaledTime + playerSearchInterval;
            thiefCardSelectionUI = FindAnyObjectByType<ThiefCardSelectionUI>(FindObjectsInactive.Include);
        }

        bool roleConfirmed = localRoleState.IsRoleConfirmed;
        NetworkPlayerTeam role = localRoleState.CurrentRole;
        bool cardCompleted = IsLocalThiefCardSelectionCompleted();
        bool localDead = IsLocalPlayerDead();
        NetworkMatchPhase phase = HasValidMatchState() ? matchState.Phase : NetworkMatchPhase.NotStarted;

        if (!hasAppliedVisibility ||
            roleConfirmed != lastRoleConfirmed ||
            role != lastRole ||
            cardCompleted != lastCardCompleted ||
            localDead != lastLocalDead ||
            phase != lastMatchPhase)
        {
            RefreshVisibility(force: false);
        }
    }

    private void ResolveReferences()
    {
        if (thiefHudRoot == null)
        {
            Transform child = transform.Find("ThiefHUD");
            if (child != null)
            {
                thiefHudRoot = child.gameObject;
                Debug.LogWarning(
                    "[RoleHUD] thiefHudRoot was unassigned in the Inspector; auto-bound child 'ThiefHUD'. Assign it in the Inspector.",
                    this);
            }
            else
            {
                Debug.LogWarning("[RoleHUD] thiefHudRoot is not assigned in the Inspector.", this);
            }
        }

        if (ownerHudRoot == null)
        {
            Transform child = transform.Find("OwnerHUD");
            if (child != null)
            {
                ownerHudRoot = child.gameObject;
                Debug.LogWarning(
                    "[RoleHUD] ownerHudRoot was unassigned in the Inspector; auto-bound child 'OwnerHUD'. Assign it in the Inspector.",
                    this);
            }
            else
            {
                Debug.LogWarning("[RoleHUD] ownerHudRoot is not assigned in the Inspector.", this);
            }
        }

        if (thiefHudRoot == gameObject)
        {
            Debug.LogError("[RoleHUD] thiefHudRoot must not reference the controller's own GameObject.", this);
            thiefHudRoot = null;
        }

        if (ownerHudRoot == gameObject)
        {
            Debug.LogError("[RoleHUD] ownerHudRoot must not reference the controller's own GameObject.", this);
            ownerHudRoot = null;
        }

        if (thiefHudRoot != null && ownerHudRoot != null && thiefHudRoot == ownerHudRoot)
        {
            Debug.LogError("[RoleHUD] thiefHudRoot and ownerHudRoot reference the same GameObject.", this);
        }

        if (thiefCardSelectionUI == null)
            thiefCardSelectionUI = FindAnyObjectByType<ThiefCardSelectionUI>(FindObjectsInactive.Include);
    }

    private void SubscribeEvents()
    {
        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleStateChanged;
        NetworkPlayerRoleState.LocalRoleStateChanged += HandleLocalRoleStateChanged;

        NetworkPlayerRoleState.LocalRoleStateDespawned -= HandleLocalRoleStateDespawned;
        NetworkPlayerRoleState.LocalRoleStateDespawned += HandleLocalRoleStateDespawned;

        ThiefCardUpgrade.LocalCardSelectionChanged -= HandleLocalCardSelectionChanged;
        ThiefCardUpgrade.LocalCardSelectionChanged += HandleLocalCardSelectionChanged;

        ThiefCardUpgrade.LocalCardUpgradeDespawned -= HandleLocalCardUpgradeDespawned;
        ThiefCardUpgrade.LocalCardUpgradeDespawned += HandleLocalCardUpgradeDespawned;

        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkMatchState.PhaseChanged += HandleMatchPhaseChanged;

        NetworkPlayerController.AnyPlayerHudStateChanged -= HandleAnyPlayerHudStateChanged;
        NetworkPlayerController.AnyPlayerHudStateChanged += HandleAnyPlayerHudStateChanged;
    }

    private void UnsubscribeEvents()
    {
        NetworkPlayerRoleState.LocalRoleStateChanged -= HandleLocalRoleStateChanged;
        NetworkPlayerRoleState.LocalRoleStateDespawned -= HandleLocalRoleStateDespawned;
        ThiefCardUpgrade.LocalCardSelectionChanged -= HandleLocalCardSelectionChanged;
        ThiefCardUpgrade.LocalCardUpgradeDespawned -= HandleLocalCardUpgradeDespawned;
        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkPlayerController.AnyPlayerHudStateChanged -= HandleAnyPlayerHudStateChanged;
    }

    private void HandleLocalRoleStateChanged(NetworkPlayerRoleState roleState)
    {
        if (!IsValidLocalRoleState(roleState))
            return;

        BindLocalPlayer(roleState);
        ResolveMatchState(forceSearch: false);
        RefreshVisibility(force: false);
    }

    private void HandleLocalRoleStateDespawned(NetworkPlayerRoleState roleState)
    {
        if (roleState == null || roleState != localRoleState)
            return;

        ClearLocalPlayer();
        RefreshVisibility(force: true);
    }

    private void HandleLocalCardSelectionChanged(ThiefCardUpgrade upgrade)
    {
        if (upgrade == null || upgrade.Object == null || !upgrade.Object.IsValid || !upgrade.Object.HasInputAuthority)
            return;

        NetworkPlayerRoleState roleState = upgrade.GetComponent<NetworkPlayerRoleState>();
        if (IsValidLocalRoleState(roleState))
            BindLocalPlayer(roleState);

        ResolveMatchState(forceSearch: false);
        RefreshVisibility(force: false);
    }

    private void HandleLocalCardUpgradeDespawned(ThiefCardUpgrade upgrade)
    {
        if (upgrade == null || upgrade != localCardUpgrade)
            return;

        localCardUpgrade = null;
        RefreshVisibility(force: true);
    }

    private void HandleMatchPhaseChanged(NetworkMatchState state)
    {
        if (state == null || state.Object == null || !state.Object.IsValid)
            return;

        if (HasValidLocalPlayer() && state.Runner != localRoleState.Runner)
            return;

        matchState = state;
        RefreshVisibility(force: false);
    }

    private void HandleAnyPlayerHudStateChanged(NetworkPlayerController controller)
    {
        if (controller != null && controller == localPlayerController)
            RefreshVisibility(force: false);
    }

    private bool TryBindExistingLocalPlayer()
    {
        NetworkPlayerRoleState[] roleStates = FindObjectsByType<NetworkPlayerRoleState>(FindObjectsSortMode.None);
        foreach (NetworkPlayerRoleState candidate in roleStates)
        {
            if (!IsValidLocalRoleState(candidate))
                continue;

            BindLocalPlayer(candidate);
            return true;
        }

        return false;
    }

    private void BindLocalPlayer(NetworkPlayerRoleState roleState)
    {
        if (localRoleState == roleState && localCardUpgrade != null && localPlayerController != null)
            return;

        localRoleState = roleState;
        localPlayerController = roleState.GetComponent<NetworkPlayerController>();
        localCardUpgrade = roleState.GetComponent<ThiefCardUpgrade>();
    }

    private void ClearLocalPlayer()
    {
        localRoleState = null;
        localPlayerController = null;
        localCardUpgrade = null;
        matchState = null;
    }

    private bool IsLocalPlayerDead()
    {
        return localPlayerController != null &&
               localPlayerController.Object != null &&
               localPlayerController.Object.IsValid &&
               localPlayerController.IsDead;
    }

    private bool HasValidLocalPlayer()
    {
        return IsValidLocalRoleState(localRoleState);
    }

    private static bool IsValidLocalRoleState(NetworkPlayerRoleState roleState)
    {
        return roleState != null &&
               roleState.Object != null &&
               roleState.Object.IsValid &&
               roleState.Object.HasInputAuthority;
    }

    private bool HasValidMatchState()
    {
        if (matchState == null || matchState.Object == null || !matchState.Object.IsValid)
            return false;

        if (HasValidLocalPlayer() && matchState.Runner != localRoleState.Runner)
            return false;

        return true;
    }

    private void ResolveMatchState(bool forceSearch)
    {
        if (HasValidMatchState())
            return;

        if (!forceSearch && !HasValidLocalPlayer())
            return;

        matchState = null;
        NetworkRunner targetRunner = HasValidLocalPlayer() ? localRoleState.Runner : null;
        if (targetRunner == null || !targetRunner.IsRunning)
            return;

        NetworkMatchState[] states = FindObjectsByType<NetworkMatchState>(FindObjectsSortMode.None);
        foreach (NetworkMatchState candidate in states)
        {
            if (candidate == null ||
                candidate.Runner != targetRunner ||
                candidate.Object == null ||
                !candidate.Object.IsValid)
            {
                continue;
            }

            if (matchState != null)
            {
                matchState = null;
                Debug.LogError("[RoleHUD] Multiple NetworkMatchState objects found for the same Runner.", this);
                return;
            }

            matchState = candidate;
        }
    }

    private bool IsMatchInPreparingPhase()
    {
        return HasValidMatchState() && matchState.Phase == NetworkMatchPhase.Preparing;
    }

    private bool IsLocalThiefCardSelectionCompleted()
    {
        if (!HasValidLocalPlayer() || !localRoleState.IsThief)
            return false;

        if (localCardUpgrade == null)
            localCardUpgrade = localRoleState.GetComponent<ThiefCardUpgrade>();

        return localCardUpgrade != null && localCardUpgrade.IsCardSelectionCompleted;
    }

    public void RefreshVisibility(bool force = false)
    {
        bool roleConfirmed = HasValidLocalPlayer() && localRoleState.IsRoleConfirmed;
        NetworkPlayerTeam role = roleConfirmed ? localRoleState.CurrentRole : NetworkPlayerTeam.Thief;
        bool cardCompleted = roleConfirmed && role == NetworkPlayerTeam.Thief && IsLocalThiefCardSelectionCompleted();
        bool localDead = IsLocalPlayerDead();
        NetworkMatchPhase phase = HasValidMatchState() ? matchState.Phase : NetworkMatchPhase.NotStarted;
        bool matchEnded = phase == NetworkMatchPhase.Finished || phase == NetworkMatchPhase.Aborted;

        bool showThiefHud = false;
        bool showOwnerHud = false;
        bool showCardSelection = false;

        if (roleConfirmed && !matchEnded)
        {
            if (role == NetworkPlayerTeam.OrchardOwner)
            {
                // Case B: OrchardOwner sees OwnerHUD immediately and never sees ThiefHUD or card selection.
                showOwnerHud = true;
                showThiefHud = false;
                showCardSelection = false;
            }
            else if (role == NetworkPlayerTeam.Thief)
            {
                // Dead Thief enters Spectator Mode: hide normal Thief gameplay HUD completely.
                if (localDead)
                {
                    showThiefHud = false;
                    showOwnerHud = false;
                    showCardSelection = false;
                }
                // Case A: Thief hides both role HUDs until card selection is confirmed, then shows ThiefHUD.
                else if (cardCompleted)
                {
                    showThiefHud = true;
                    showOwnerHud = false;
                    showCardSelection = false;
                }
                else
                {
                    showThiefHud = false;
                    showOwnerHud = false;
                    showCardSelection = phase == NetworkMatchPhase.Preparing;
                }
            }
        }

        // Strict mutual exclusion invariant: never display both role HUDs simultaneously.
        if (showThiefHud && showOwnerHud)
        {
            showThiefHud = false;
            showOwnerHud = false;
        }

        lastRoleConfirmed = roleConfirmed;
        lastRole = role;
        lastCardCompleted = cardCompleted;
        lastLocalDead = localDead;
        lastMatchPhase = phase;

        ApplyVisibilityState(showThiefHud, showOwnerHud, showCardSelection, force);
    }

    private void ApplyVisibilityState(
        bool showThiefHud,
        bool showOwnerHud,
        bool showCardSelection,
        bool force)
    {
        bool changed = !hasAppliedVisibility ||
                       showThiefHud != lastShowThiefHud ||
                       showOwnerHud != lastShowOwnerHud ||
                       showCardSelection != lastShowCardSelection;

        lastShowThiefHud = showThiefHud;
        lastShowOwnerHud = showOwnerHud;
        lastShowCardSelection = showCardSelection;
        hasAppliedVisibility = true;

        if (thiefHudRoot != null && thiefHudRoot != gameObject &&
            (force || thiefHudRoot.activeSelf != showThiefHud))
        {
            thiefHudRoot.SetActive(showThiefHud);
        }

        if (ownerHudRoot != null && ownerHudRoot != gameObject &&
            (force || ownerHudRoot.activeSelf != showOwnerHud))
        {
            ownerHudRoot.SetActive(showOwnerHud);
        }

        if (thiefCardSelectionUI != null)
            thiefCardSelectionUI.SyncFromVisibilityController(showCardSelection);

        if (changed)
        {
            if (!introBannerShown && (showThiefHud || showOwnerHud) && lastMatchPhase == NetworkMatchPhase.Playing)
            {
                introBannerShown = true;
                Canvas rootCanvas = GetComponentInParent<Canvas>();
                if (showOwnerHud)
                {
                    UILevelIntroBanner.ShowOnCanvas(
                        rootCanvas,
                        "PHE CHỦ VƯỜN  •  BẢO VỆ VƯỜN XOÀI",
                        "Ngăn chặn lũ trộm hái xoài! Dùng bẫy, thả chó và ném dép để bắt giữ!");
                }
                else
                {
                    UILevelIntroBanner.ShowOnCanvas(
                        rootCanvas,
                        "PHE TRỘM XOÀI  •  PHI VỤ ĐẠI CHIẾN",
                        "Hái trộm xoài mang về điểm giao và giải cứu đồng đội bị trói!");
                }
            }

            string roleText = lastRoleConfirmed ? lastRole.ToString() : "Unconfirmed";
            Debug.Log(
                $"[RoleHUD] Visibility updated. LocalRole={roleText}, Phase={lastMatchPhase}, " +
                $"CardCompleted={lastCardCompleted} -> ThiefHUD={showThiefHud}, OwnerHUD={showOwnerHud}, CardUI={showCardSelection}.",
                this);
        }
    }
}
