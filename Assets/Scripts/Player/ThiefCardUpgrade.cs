
using System;
using Assets.Scripts.GameManager;
using Fusion;
using UnityEngine;

public enum ThiefCardType
{
    None = 0,
    Speed = 1,
    OneHitGuard = 2,
    ExtraStamina = 3,
    ObstacleVault = 4
}

[DisallowMultipleComponent]
[RequireComponent(typeof(NetworkPlayerRoleState))]
public class ThiefCardUpgrade : NetworkBehaviour
{
    public static event Action<ThiefCardUpgrade> AnyCardSelectionChanged;
    public static event Action<ThiefCardUpgrade> LocalCardSelectionChanged;
    public static event Action<ThiefCardUpgrade> LocalCardUpgradeDespawned;

    public event Action CardSelectionChanged;

    [Networked, OnChangedRender(nameof(OnCardSelectionChanged))] private int SelectedCardId { get; set; }
    [Networked, OnChangedRender(nameof(OnCardSelectionChanged))] public NetworkBool HasSelectedCard { get; private set; }

    private NetworkPlayerRoleState roleState;
    private NetworkMatchState matchState;
    private bool wasLocalInputAuthority;

    public ThiefCardType SelectedCard =>
        HasSelectedCard ? (ThiefCardType)SelectedCardId : ThiefCardType.None;

    public bool IsCardSelectionCompleted =>
        Object != null &&
        Object.IsValid &&
        IsThief &&
        HasSelectedCard &&
        IsValidCard(SelectedCard);

    public bool IsThief
    {
        get
        {
            CacheReferences();
            return roleState != null && roleState.IsThief;
        }
    }

    public bool IsSelectionPhase
    {
        get
        {
            NetworkMatchState state = ResolveMatchState();
            return state != null && state.Phase == NetworkMatchPhase.Preparing;
        }
    }

    public bool CanLocalPlayerSelectCard =>
        Object != null && Object.IsValid &&
        Object.HasInputAuthority && IsThief && IsSelectionPhase;

    public override void Spawned()
    {
        CacheReferences();
        ResolveMatchState();
        wasLocalInputAuthority = Object != null && Object.IsValid && Object.HasInputAuthority;

        if (Object.HasStateAuthority)
        {
            SelectedCardId = (int)ThiefCardType.None;
            HasSelectedCard = false;
        }

        NotifyCardSelectionChanged();
        Debug.Log($"[ThiefCard] Spawned: {name} | InputAuthority={Object.HasInputAuthority} | StateAuthority={Object.HasStateAuthority}", this);
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (wasLocalInputAuthority)
        {
            wasLocalInputAuthority = false;
            LocalCardUpgradeDespawned?.Invoke(this);
        }
    }

    private void CacheReferences()
    {
        if (roleState == null) roleState = GetComponent<NetworkPlayerRoleState>();
    }

    private NetworkMatchState ResolveMatchState()
    {
        if (matchState != null && matchState.Runner == Runner &&
            matchState.Object != null && matchState.Object.IsValid)
            return matchState;

        matchState = null;
        if (Runner == null || !Runner.IsRunning) return null;

        NetworkMatchState[] candidates = FindObjectsByType<NetworkMatchState>(FindObjectsSortMode.None);

        foreach (NetworkMatchState candidate in candidates)
        {
            if (candidate == null || candidate.Runner != Runner ||
                candidate.Object == null || !candidate.Object.IsValid)
                continue;

            if (matchState != null)
            {
                Debug.LogError("[ThiefCard] Multiple NetworkMatchState objects found for the same Runner.", this);
                matchState = null;
                return null;
            }

            matchState = candidate;
        }

        return matchState;
    }

    public bool IsCardAvailable(ThiefCardType card)
    {
        NetworkMatchState state = ResolveMatchState();
        return state != null && state.IsCardAvailable(this, card);
    }

    public bool RequestSelectCard(ThiefCardType card)
    {
        if (!CanLocalPlayerSelectCard)
        {
            Debug.LogWarning("[ThiefCard] Bạn không thể chọn thẻ ở thời điểm này.", this);
            return false;
        }

        if (!IsValidCard(card))
        {
            Debug.LogWarning($"[ThiefCard] Invalid card: {card}", this);
            return false;
        }

        RPC_RequestSelectCard((int)card);
        return true;
    }

    public bool AssignDefaultCard(ThiefCardType card)
    {
        if (Object == null || !Object.IsValid || !Object.HasStateAuthority ||
            HasSelectedCard || !IsValidCard(card) || !IsThief)
            return false;

        NetworkMatchState state = ResolveMatchState();

        if (state == null || state.Phase != NetworkMatchPhase.Preparing ||
            !state.IsCardAvailable(this, card))
            return false;

        SetSelectedCard(card);
        Debug.LogWarning($"[ThiefCard][Host] {name} did not select a card. Default card assigned: {card}.", this);
        return true;
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_RequestSelectCard(int cardId)
    {
        if (Object == null || !Object.IsValid || !Object.HasStateAuthority || !IsThief)
            return;

        NetworkMatchState state = ResolveMatchState();
        ThiefCardType requestedCard = (ThiefCardType)cardId;

        if (state == null || state.Phase != NetworkMatchPhase.Preparing ||
            !IsValidCard(requestedCard))
            return;

        if (!state.IsCardAvailable(this, requestedCard))
        {
            Debug.LogWarning($"[ThiefCard][Host] {name} tried to select an unavailable card: {requestedCard}.", this);
            return;
        }

        SetSelectedCard(requestedCard);
        Debug.Log($"[ThiefCard][Host] {name} selected: {requestedCard}", this);
    }

    private void SetSelectedCard(ThiefCardType card)
    {
        SelectedCardId = (int)card;
        HasSelectedCard = true;
        NotifyCardSelectionChanged();
    }

    private void OnCardSelectionChanged()
    {
        NotifyCardSelectionChanged();
    }

    private void NotifyCardSelectionChanged()
    {
        if (Object == null || !Object.IsValid)
            return;

        CardSelectionChanged?.Invoke();
        AnyCardSelectionChanged?.Invoke(this);

        if (Object.HasInputAuthority)
        {
            wasLocalInputAuthority = true;
            LocalCardSelectionChanged?.Invoke(this);
        }
    }

    private static bool IsValidCard(ThiefCardType card)
    {
        return card >= ThiefCardType.Speed &&
               card <= ThiefCardType.ObstacleVault;
    }
}
