using Assets.Scripts.GameManager;
using Fusion;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(NetworkPlayerController), typeof(OnlineGarden.GardenPlayer))]
public sealed class NetworkGardenOwner : NetworkBehaviour
{
    [Header("Fusion prefabs")]
    [SerializeField] private NetworkObject trapPrefab;
    [SerializeField] private NetworkObject dogPrefab;
    [SerializeField] private NetworkObject slipperPrefab;
    [SerializeField] private OnlineGarden.AStarGrid navigationGrid;
    [SerializeField] private Transform throwPoint;
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField, Min(0f)] private float placementDistance = 1.5f;
    [SerializeField, Min(0f)] private float trapCooldown = 5f;
    [SerializeField, Min(0f)] private float dogCooldown = 15f;
    [SerializeField, Min(0f)] private float slipperCooldown = 1f;
    [SerializeField, Min(0f)] private float throwSpeed = 18f;
    [SerializeField] private float throwUpSpeed = 3f;

    [Networked] private NetworkObject ActiveDog { get; set; }
    [Networked] private TickTimer TrapCooldownTimer { get; set; }
    [Networked] private TickTimer DogCooldownTimer { get; set; }
    [Networked] private TickTimer SlipperCooldownTimer { get; set; }

    private NetworkPlayerController playerController;
    private OnlineGarden.GardenPlayer gardenPlayer;

    public float TrapCooldownDuration => trapCooldown;
    public float DogCooldownDuration => dogCooldown;
    public float SlipperCooldownDuration => slipperCooldown;

    public float TrapCooldownRemaining => GetRemainingSeconds(TrapCooldownTimer);
    public float DogCooldownRemaining => GetRemainingSeconds(DogCooldownTimer);
    public float SlipperCooldownRemaining => GetRemainingSeconds(SlipperCooldownTimer);

    public bool IsDogActive => ActiveDog != null && ActiveDog.IsValid;
    public bool IsTrapReady => TrapCooldownRemaining <= 0.001f;
    public bool IsDogReady => !IsDogActive && DogCooldownRemaining <= 0.001f;
    public bool IsSlipperReady => SlipperCooldownRemaining <= 0.001f;

    private void Awake()
    {
        playerController = GetComponent<NetworkPlayerController>();
        gardenPlayer = GetComponent<OnlineGarden.GardenPlayer>();
    }

    public override void Spawned()
    {
        ResolveSceneNavigationGrid();

        if (Object != null && Object.HasStateAuthority)
        {
            TrapCooldownTimer = default;
            DogCooldownTimer = default;
            SlipperCooldownTimer = default;
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (!Object.HasStateAuthority || playerController.CurrentRole != NetworkPlayerTeam.OrchardOwner ||
            !NetworkMatchState.IsRunnerInPlayingPhase(Runner) ||
            !gardenPlayer.CanMove || !GetInput(out NetworkPlayerInput input))
            return;

        NetworkButtons previous = default;
        NetworkButtons pressed = input.Buttons.GetPressed(previous);
        if (pressed.IsSet(PlayerInputButton.GardenTrap))
            TrySpawnTrap();
        if (pressed.IsSet(PlayerInputButton.GardenDog))
            TrySpawnDog();
        if (pressed.IsSet(PlayerInputButton.GardenSlipper))
            TrySpawnSlipper();
    }

    private void ResolveSceneNavigationGrid()
    {
        // Guard against a prefab asset reference serialized on Player.prefab (scene.IsValid() is false for prefab assets).
        if (navigationGrid != null && navigationGrid.gameObject.scene.IsValid())
            return;

        navigationGrid = FindFirstObjectByType<OnlineGarden.AStarGrid>();
    }

    private void TrySpawnTrap()
    {
        if (trapPrefab == null || !TrapCooldownTimer.ExpiredOrNotRunning(Runner)) return;
        Vector3 origin = transform.position + transform.forward * placementDistance + Vector3.up * 2f;
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 5f, groundMask,
            QueryTriggerInteraction.Ignore)) return;

        NetworkObject spawned = Runner.Spawn(trapPrefab, hit.point + hit.normal * 0.03f,
            Quaternion.FromToRotation(Vector3.up, hit.normal) * transform.rotation);
        OnlineGarden.GardenTrap trap = spawned.GetComponent<OnlineGarden.GardenTrap>();
        if (trap != null) trap.Initialize(Object);
        TrapCooldownTimer = trapCooldown > 0f
            ? TickTimer.CreateFromSeconds(Runner, trapCooldown)
            : default;
        MangoHeist.Audio.GameAudioManager.PlaySFX(MangoHeist.Audio.GameSFXType.TrapSnap);
    }

    private void TrySpawnDog()
    {
        ResolveSceneNavigationGrid();
        if (dogPrefab == null || IsDogActive || !DogCooldownTimer.ExpiredOrNotRunning(Runner) ||
            navigationGrid == null || !navigationGrid.isActiveAndEnabled) return;
        Vector3 requested = transform.position + transform.forward * placementDistance;
        if (!navigationGrid.TryGetWalkablePosition(requested, 2f, out Vector3 spawn)) return;

        ActiveDog = Runner.Spawn(dogPrefab, spawn + Vector3.up * 0.05f, transform.rotation);
        OnlineGarden.GardenDog dog = ActiveDog.GetComponent<OnlineGarden.GardenDog>();
        if (dog != null) dog.Initialize(gardenPlayer, navigationGrid);
        DogCooldownTimer = dogCooldown > 0f
            ? TickTimer.CreateFromSeconds(Runner, dogCooldown)
            : default;
        MangoHeist.Audio.GameAudioManager.PlaySFX(MangoHeist.Audio.GameSFXType.DogBark);
    }

    private void TrySpawnSlipper()
    {
        if (slipperPrefab == null || !SlipperCooldownTimer.ExpiredOrNotRunning(Runner)) return;
        Vector3 origin = throwPoint != null ? throwPoint.position : transform.position + Vector3.up * 1.3f;
        NetworkObject spawned = Runner.Spawn(slipperPrefab, origin, transform.rotation);
        OnlineGarden.SlipperProjectile slipper = spawned.GetComponent<OnlineGarden.SlipperProjectile>();
        if (slipper != null)
            slipper.Initialize(Object, transform.forward * throwSpeed + Vector3.up * throwUpSpeed);
        SlipperCooldownTimer = slipperCooldown > 0f
            ? TickTimer.CreateFromSeconds(Runner, slipperCooldown)
            : default;
        MangoHeist.Audio.GameAudioManager.PlaySFX(MangoHeist.Audio.GameSFXType.SlipperThrow);
    }

    private float GetRemainingSeconds(TickTimer timer)
    {
        if (Object == null || !Object.IsValid || Runner == null || !Runner.IsRunning)
            return 0f;

        float? remaining = timer.RemainingTime(Runner);
        return remaining.HasValue && remaining.Value > 0f ? remaining.Value : 0f;
    }
}
