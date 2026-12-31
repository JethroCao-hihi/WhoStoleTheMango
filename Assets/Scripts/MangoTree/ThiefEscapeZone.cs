using System.Collections.Generic;
using Assets.Scripts.GameManager;
using UnityEngine;

/// <summary>
/// Authoritative escape zone for Thieves once the team mango objective is delivered.
/// Can live on MangoDeliveryPoint or on a dedicated escape gate trigger collider.
/// Uses Collider.bounds checks so players already standing in the zone when escape activates
/// are detected reliably on StateAuthority without trigger race conditions.
/// </summary>
[RequireComponent(typeof(Collider))]
[DisallowMultipleComponent]
public sealed class ThiefEscapeZone : MonoBehaviour
{
    private static readonly List<ThiefEscapeZone> ActiveZones = new();

    [Header("Escape Zone")]
    [SerializeField] private string locationDescription = "Điểm trốn thoát";
    [SerializeField] private GameObject activeVisualIndicator;
    [SerializeField, Min(0f)] private float horizontalPadding = 0.35f;

    private Collider zoneCollider;
    private bool lastVisualActive;

    public static IReadOnlyList<ThiefEscapeZone> AllActiveZones => ActiveZones;
    public string LocationDescription => string.IsNullOrWhiteSpace(locationDescription) ? name : locationDescription.Trim();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticRegistry()
    {
        ActiveZones.Clear();
    }

    private void Awake()
    {
        zoneCollider = GetComponent<Collider>();
        if (zoneCollider != null)
            zoneCollider.isTrigger = true;

        SetVisualActive(false);
    }

    private void OnEnable()
    {
        if (!ActiveZones.Contains(this))
            ActiveZones.Add(this);

        NetworkMatchState.EscapeExitAvailable -= HandleEscapeExitAvailable;
        NetworkMatchState.EscapeExitAvailable += HandleEscapeExitAvailable;
        NetworkMatchState.PhaseChanged -= HandlePhaseChanged;
        NetworkMatchState.PhaseChanged += HandlePhaseChanged;
    }

    private void OnDisable()
    {
        ActiveZones.Remove(this);
        NetworkMatchState.EscapeExitAvailable -= HandleEscapeExitAvailable;
        NetworkMatchState.PhaseChanged -= HandlePhaseChanged;
    }

    public bool ContainsPosition(Vector3 worldPosition)
    {
        if (zoneCollider == null || !zoneCollider.enabled)
            return false;

        Bounds bounds = zoneCollider.bounds;
        bounds.Expand(new Vector3(horizontalPadding * 2f, 1.5f, horizontalPadding * 2f));
        return bounds.Contains(worldPosition);
    }

    public bool ContainsPlayer(NetworkPlayerController player)
    {
        if (player == null || !player.gameObject.activeInHierarchy)
            return false;

        Vector3 probePoint = player.transform.position + Vector3.up * 0.6f;
        return ContainsPosition(probePoint);
    }

    public static bool IsPlayerInsideAnyZone(NetworkPlayerController player)
    {
        for (int i = 0; i < ActiveZones.Count; i++)
        {
            ThiefEscapeZone zone = ActiveZones[i];
            if (zone != null && zone.ContainsPlayer(player))
                return true;
        }

        return false;
    }

    public static string GetPrimaryLocationDescription()
    {
        for (int i = 0; i < ActiveZones.Count; i++)
        {
            if (ActiveZones[i] != null)
                return ActiveZones[i].LocationDescription;
        }

        return "Điểm trốn thoát";
    }

    private void HandleEscapeExitAvailable(NetworkMatchState state, string _)
    {
        SetVisualActive(true);
    }

    private void HandlePhaseChanged(NetworkMatchState state)
    {
        if (state == null || state.Phase != NetworkMatchPhase.Playing)
            SetVisualActive(false);
        else if (state.IsEscapeActivated)
            SetVisualActive(true);
    }

    private void SetVisualActive(bool active)
    {
        if (activeVisualIndicator == null || lastVisualActive == active)
            return;

        lastVisualActive = active;
        activeVisualIndicator.SetActive(active);
    }
}
