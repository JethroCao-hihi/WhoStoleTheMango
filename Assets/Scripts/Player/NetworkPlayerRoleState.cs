
using System;
using Fusion;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class NetworkPlayerRoleState : NetworkBehaviour
{
    public static event Action<NetworkPlayerRoleState> LocalRoleStateChanged;
    public static event Action<NetworkPlayerRoleState> LocalRoleStateDespawned;

    public event Action RoleStateChanged;

    [Header("Default Role")]
    [SerializeField] private NetworkPlayerTeam startingRole = NetworkPlayerTeam.Thief;

    [Header("Role Visuals")]
    [SerializeField] private GameObject thiefVisualRoot;
    [SerializeField] private GameObject ownerVisualRoot;

    [Networked, OnChangedRender(nameof(OnRoleChanged))]
    private int RoleCode { get; set; }

    [Networked, OnChangedRender(nameof(OnRoleChanged))]
    private NetworkBool RoleConfirmed { get; set; }

    private bool wasLocalInputAuthority;

    public NetworkPlayerTeam CurrentRole =>
        (NetworkPlayerTeam)Mathf.Clamp(RoleCode, 0, 1);

    public bool IsRoleConfirmed => RoleConfirmed;
    public bool IsThief => IsRoleConfirmed && CurrentRole == NetworkPlayerTeam.Thief;
    public bool IsOwner => IsRoleConfirmed && CurrentRole == NetworkPlayerTeam.OrchardOwner;

    public override void Spawned()
    {
        wasLocalInputAuthority = Object != null && Object.IsValid && Object.HasInputAuthority;

        if (Object.HasStateAuthority)
        {
            RoleCode = (int)startingRole;
            RoleConfirmed = false;
        }

        ApplyRoleVisuals();
        NotifyRoleStateChanged();
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        if (wasLocalInputAuthority)
        {
            wasLocalInputAuthority = false;
            LocalRoleStateDespawned?.Invoke(this);
        }
    }

    public bool AssignRole(NetworkPlayerTeam role)
    {
        if (Object == null ||
            !Object.IsValid ||
            !Object.HasStateAuthority ||
            (role != NetworkPlayerTeam.Thief &&
             role != NetworkPlayerTeam.OrchardOwner))
        {
            return false;
        }

        RoleCode = (int)role;
        RoleConfirmed = true;

        ApplyRoleVisuals();
        NotifyRoleStateChanged();

        Debug.Log($"[Role] {name} role set to {role}", this);
        return true;
    }

    private void OnRoleChanged()
    {
        ApplyRoleVisuals();
        NotifyRoleStateChanged();
    }

    private void NotifyRoleStateChanged()
    {
        if (Object == null || !Object.IsValid)
            return;

        RoleStateChanged?.Invoke();

        if (Object.HasInputAuthority)
        {
            wasLocalInputAuthority = true;
            LocalRoleStateChanged?.Invoke(this);
        }
    }

    private void ApplyRoleVisuals()
    {
        bool showThief = RoleConfirmed && CurrentRole == NetworkPlayerTeam.Thief;
        bool showOwner = RoleConfirmed && CurrentRole == NetworkPlayerTeam.OrchardOwner;

        // The role roots are also used as safe fallbacks while the real visual prefab
        // references are being assigned. Never leave both role visuals visible.
        if (thiefVisualRoot != null && thiefVisualRoot != gameObject)
            thiefVisualRoot.SetActive(showThief);

        if (ownerVisualRoot != null && ownerVisualRoot != gameObject)
            ownerVisualRoot.SetActive(showOwner);

        // Hide only renderers directly on the network root. Keep all colliders and
        // child renderers untouched so character physics and authored models survive.
        Renderer[] rootRenderers = GetComponents<Renderer>();
        foreach (Renderer renderer in rootRenderers)
        {
            if (renderer != null)
                renderer.enabled = !(showThief || showOwner);
        }

        if (RoleConfirmed && thiefVisualRoot == null && ownerVisualRoot == null)
            Debug.LogWarning($"[Role] {name} has a confirmed role but no role visual roots assigned on NetworkPlayerRoleState.", this);
    }
}
