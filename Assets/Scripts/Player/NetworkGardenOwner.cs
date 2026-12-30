using System.Collections.Generic;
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
    [SerializeField, Min(1)] private int maxActiveTraps = 3;
    [SerializeField, Min(0f)] private float trapCooldown = 5f;
    [SerializeField, Min(0f)] private float dogCooldown = 30f;
    [SerializeField, Min(0f)] private float slipperCooldown = 1f;
    [SerializeField, Min(0f)] private float throwSpeed = 18f;
    [SerializeField] private float throwUpSpeed = 3f;

    [Header("Animation Release Sync")]
    [SerializeField, Range(0f, 1.5f)] private float throwReleaseDelay = 0.58f;
    [SerializeField, Range(0f, 2.5f)] private float trapPlaceDelay = 1.00f;

    [Networked] private NetworkObject ActiveDog { get; set; }
    [Networked] private NetworkBool WasDogActive { get; set; }
    [Networked] private TickTimer TrapCooldownTimer { get; set; }
    [Networked] private TickTimer DogCooldownTimer { get; set; }
    [Networked] private TickTimer SlipperCooldownTimer { get; set; }
    [Networked] private TickTimer PendingTrapTimer { get; set; }
    [Networked] private TickTimer PendingThrowTimer { get; set; }
    [Networked] private NetworkButtons PreviousButtons { get; set; }

    [Networked] private float NetMoveBlend { get; set; }
    [Networked] private float NetCarryBlend { get; set; }
    [Networked] private int NetPlaceTrapSeq { get; set; }
    [Networked] private int NetThrowSeq { get; set; }
    [Networked] private int NetDogPingSeq { get; set; }
    [Networked] private Vector3 NetDogPingPos { get; set; }

    private NetworkPlayerController playerController;
    private OnlineGarden.GardenPlayer gardenPlayer;
    private CharacterController characterController;
    private readonly List<NetworkObject> spawnedTraps = new();

    private Animator ownerAnimator;
    private Transform rightHandBone;
    private int lastPlaceTrapSeq;
    private int lastThrowSeq;
    private int lastDogPingSeq;
    private bool hasMoveBlendParam;
    private bool hasCarryBlendParam;
    private bool hasIsCarryingParam;
    private bool hasPlaceTrapParam;
    private bool hasThrowParam;

    private static readonly int MoveBlendHash = Animator.StringToHash("MoveBlend");
    private static readonly int CarryBlendHash = Animator.StringToHash("CarryBlend");
    private static readonly int IsCarryingHash = Animator.StringToHash("isCarrying");
    private static readonly int PlaceTrapHash = Animator.StringToHash("PlaceTrap");
    private static readonly int ThrowHash = Animator.StringToHash("Throw");

    public float TrapCooldownDuration => trapCooldown;
    public float DogCooldownDuration => dogCooldown;
    public float SlipperCooldownDuration => slipperCooldown;

    public float TrapCooldownRemaining => GetRemainingSeconds(TrapCooldownTimer);
    public float DogCooldownRemaining => GetRemainingSeconds(DogCooldownTimer);
    public float SlipperCooldownRemaining => GetRemainingSeconds(SlipperCooldownTimer);

    public bool IsDogActive => ActiveDog != null && ActiveDog.IsValid;
    public bool IsTrapReady => !PendingTrapTimer.IsRunning && TrapCooldownRemaining <= 0.001f;
    public bool IsDogReady => !IsDogActive && DogCooldownRemaining <= 0.001f;
    public bool IsSlipperReady => !PendingThrowTimer.IsRunning && SlipperCooldownRemaining <= 0.001f;

    private void Awake()
    {
        playerController = GetComponent<NetworkPlayerController>();
        gardenPlayer = GetComponent<OnlineGarden.GardenPlayer>();
        characterController = GetComponent<CharacterController>();
        ResolveOwnerAnimator();
    }

    public override void Spawned()
    {
        if (navigationGrid == null)
            navigationGrid = FindFirstObjectByType<OnlineGarden.AStarGrid>();

        ResolveOwnerAnimator();
        lastPlaceTrapSeq = NetPlaceTrapSeq;
        lastThrowSeq = NetThrowSeq;
        lastDogPingSeq = NetDogPingSeq;

        if (Object != null && Object.HasStateAuthority)
        {
            WasDogActive = false;
            TrapCooldownTimer = default;
            DogCooldownTimer = default;
            SlipperCooldownTimer = default;
            PendingTrapTimer = default;
            PendingThrowTimer = default;
            PreviousButtons = default;
            NetMoveBlend = 0f;
            NetCarryBlend = 0f;
        }
    }

    private void ResolveOwnerAnimator()
    {
        Transform visualOwner = transform.Find("Visual_Owner");
        ownerAnimator = visualOwner != null
            ? visualOwner.GetComponentInChildren<Animator>(true)
            : GetComponentInChildren<Animator>(true);

        hasMoveBlendParam = hasCarryBlendParam = hasIsCarryingParam = hasPlaceTrapParam = hasThrowParam = false;
        rightHandBone = null;

        if (ownerAnimator == null) return;
        ownerAnimator.applyRootMotion = false;

        if (ownerAnimator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter p in ownerAnimator.parameters)
            {
                if (p.nameHash == MoveBlendHash && p.type == AnimatorControllerParameterType.Float) hasMoveBlendParam = true;
                else if (p.nameHash == CarryBlendHash && p.type == AnimatorControllerParameterType.Float) hasCarryBlendParam = true;
                else if (p.nameHash == IsCarryingHash && p.type == AnimatorControllerParameterType.Bool) hasIsCarryingParam = true;
                else if (p.nameHash == PlaceTrapHash && p.type == AnimatorControllerParameterType.Trigger) hasPlaceTrapParam = true;
                else if (p.nameHash == ThrowHash && p.type == AnimatorControllerParameterType.Trigger) hasThrowParam = true;
            }
        }

        foreach (Transform t in ownerAnimator.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Bip001 R Hand" || t.name.EndsWith("RightHand"))
            {
                rightHandBone = t;
                break;
            }
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (!Object.HasStateAuthority || playerController.CurrentRole != NetworkPlayerTeam.OrchardOwner)
            return;

        // Start the 30s dog cooldown ONLY AFTER the active dog has despawned.
        bool dogActiveNow = IsDogActive;
        if (WasDogActive && !dogActiveNow)
        {
            WasDogActive = false;
            ActiveDog = default;
            DogCooldownTimer = dogCooldown > 0f
                ? TickTimer.CreateFromSeconds(Runner, dogCooldown)
                : default;
        }
        else if (dogActiveNow)
        {
            WasDogActive = true;
        }

        // Cancel pending trap/throw if owner is stunned, dead, or starts carrying a thief
        if (!gardenPlayer.CanMove || playerController.IsCarryingThiefForHUD)
        {
            PendingTrapTimer = default;
            PendingThrowTimer = default;
        }
        else
        {
            if (PendingTrapTimer.Expired(Runner))
            {
                PendingTrapTimer = default;
                SpawnTrapNow();
            }
            if (PendingThrowTimer.Expired(Runner))
            {
                PendingThrowTimer = default;
                SpawnSlipperNow();
            }
        }

        // Sync Owner locomotion & carry Blend Tree values for all clients
        Vector3 horizVel = characterController != null ? characterController.velocity : Vector3.zero;
        horizVel.y = 0f;
        float speed = horizVel.magnitude;
        bool moving = speed > 0.15f;
        bool carrying = playerController.IsCarryingThiefForHUD;
        NetMoveBlend = !moving ? 0f : (speed > 4.2f ? 1f : 0.5f);
        NetCarryBlend = (carrying && moving) ? 1f : 0f;

        if (!gardenPlayer.CanMove || !GetInput(out NetworkPlayerInput input))
            return;

        NetworkButtons pressed = input.Buttons.GetPressed(PreviousButtons);
        PreviousButtons = input.Buttons;
        if (pressed.IsSet(PlayerInputButton.GardenTrap))
            TryStartTrapPlacement();
        if (pressed.IsSet(PlayerInputButton.GardenDog))
            TrySpawnDog();
        if (pressed.IsSet(PlayerInputButton.GardenSlipper))
            TryStartSlipperThrow();
        if (pressed.IsSet(PlayerInputButton.GardenDogPing))
            TryCommandDog(input.DogPingPosition);
    }

    public override void Render()
    {
        if (Object == null || !Object.IsValid || playerController == null || !playerController.IsOwner)
            return;

        if (ownerAnimator == null)
            ResolveOwnerAnimator();
        if (ownerAnimator == null || ownerAnimator.runtimeAnimatorController == null)
            return;

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        bool carrying = playerController.IsCarryingThiefForHUD;

        if (hasIsCarryingParam)
            ownerAnimator.SetBool(IsCarryingHash, carrying);
        if (hasMoveBlendParam)
            ownerAnimator.SetFloat(MoveBlendHash, NetMoveBlend, 0.08f, dt);
        if (hasCarryBlendParam)
            ownerAnimator.SetFloat(CarryBlendHash, carrying ? NetCarryBlend : 0f, 0.10f, dt);

        if (NetPlaceTrapSeq != lastPlaceTrapSeq)
        {
            lastPlaceTrapSeq = NetPlaceTrapSeq;
            if (hasPlaceTrapParam)
            {
                ownerAnimator.ResetTrigger(PlaceTrapHash);
                ownerAnimator.SetTrigger(PlaceTrapHash);
            }
        }

        if (NetThrowSeq != lastThrowSeq)
        {
            lastThrowSeq = NetThrowSeq;
            if (hasThrowParam)
            {
                ownerAnimator.ResetTrigger(ThrowHash);
                ownerAnimator.SetTrigger(ThrowHash);
            }
        }

        if (NetDogPingSeq != lastDogPingSeq)
        {
            lastDogPingSeq = NetDogPingSeq;
            if (Object.HasInputAuthority)
                DogPingVisual.Spawn(NetDogPingPos);
        }
    }

    private void TryStartTrapPlacement()
    {
        if (trapPrefab == null || playerController.IsCarryingThiefForHUD || PendingTrapTimer.IsRunning ||
            !TrapCooldownTimer.ExpiredOrNotRunning(Runner))
            return;

        Vector3 origin = transform.position + transform.forward * placementDistance + Vector3.up * 2f;
        if (!Physics.Raycast(origin, Vector3.down, out _, 5f, groundMask, QueryTriggerInteraction.Ignore))
            return;

        float effectiveCooldown = Mathf.Max(trapCooldown, trapPlaceDelay + 0.1f);
        TrapCooldownTimer = effectiveCooldown > 0f
            ? TickTimer.CreateFromSeconds(Runner, effectiveCooldown)
            : default;
        NetPlaceTrapSeq++;

        if (trapPlaceDelay > 0.02f)
            PendingTrapTimer = TickTimer.CreateFromSeconds(Runner, trapPlaceDelay);
        else
            SpawnTrapNow();
    }

    private void SpawnTrapNow()
    {
        if (trapPrefab == null) return;
        Vector3 origin = transform.position + transform.forward * placementDistance + Vector3.up * 2f;
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 5f, groundMask,
            QueryTriggerInteraction.Ignore))
            return;

        spawnedTraps.RemoveAll(t => t == null || !t.IsValid);
        int trapLimit = Mathf.Max(1, maxActiveTraps);
        while (spawnedTraps.Count >= trapLimit)
        {
            NetworkObject oldest = spawnedTraps[0];
            spawnedTraps.RemoveAt(0);
            if (oldest != null && oldest.IsValid && oldest.HasStateAuthority)
                Runner.Despawn(oldest);
        }

        NetworkObject spawned = Runner.Spawn(trapPrefab, hit.point + hit.normal * 0.03f,
            Quaternion.FromToRotation(Vector3.up, hit.normal) * transform.rotation);
        OnlineGarden.GardenTrap trap = spawned.GetComponent<OnlineGarden.GardenTrap>();
        if (trap != null) trap.Initialize(Object);
        if (spawned != null && spawned.IsValid)
            spawnedTraps.Add(spawned);
        GameAudioManager.Play3D(GameSoundId.OwnerTrapPlace, hit.point);
    }

    private void TrySpawnDog()
    {
        if (dogPrefab == null || playerController.IsCarryingThiefForHUD || IsDogActive ||
            !DogCooldownTimer.ExpiredOrNotRunning(Runner) ||
            navigationGrid == null || !navigationGrid.isActiveAndEnabled)
            return;

        Vector3 requested = transform.position + transform.forward * placementDistance;
        if (!navigationGrid.TryGetWalkablePosition(requested, 2f, out Vector3 spawn)) return;

        ActiveDog = Runner.Spawn(dogPrefab, spawn + Vector3.up * 0.05f, transform.rotation);
        OnlineGarden.GardenDog dog = ActiveDog.GetComponent<OnlineGarden.GardenDog>();
        if (dog != null) dog.Initialize(gardenPlayer, navigationGrid);
        WasDogActive = true;
        GameAudioManager.Play3D(GameSoundId.OwnerDogSummon, spawn);
    }

    private void TryCommandDog(Vector3 worldPosition)
    {
        if (!IsDogActive) return;

        OnlineGarden.GardenDog dog = ActiveDog.GetComponent<OnlineGarden.GardenDog>();
        if (dog == null) return;

        Vector3 targetPos = worldPosition;
        if (navigationGrid != null && navigationGrid.isActiveAndEnabled &&
            navigationGrid.TryGetWalkablePosition(worldPosition, 3.5f, out Vector3 walkable))
        {
            targetPos = walkable;
        }

        dog.CommandGoTo(targetPos);
        NetDogPingPos = targetPos;
        NetDogPingSeq++;
    }

    private void TryStartSlipperThrow()
    {
        if (slipperPrefab == null || playerController.IsCarryingThiefForHUD || PendingThrowTimer.IsRunning ||
            !SlipperCooldownTimer.ExpiredOrNotRunning(Runner))
            return;

        float effectiveCooldown = Mathf.Max(slipperCooldown, throwReleaseDelay + 0.1f);
        SlipperCooldownTimer = effectiveCooldown > 0f
            ? TickTimer.CreateFromSeconds(Runner, effectiveCooldown)
            : default;
        NetThrowSeq++;

        if (throwReleaseDelay > 0.02f)
            PendingThrowTimer = TickTimer.CreateFromSeconds(Runner, throwReleaseDelay);
        else
            SpawnSlipperNow();
    }

    private void SpawnSlipperNow()
    {
        if (slipperPrefab == null) return;
        Vector3 origin = rightHandBone != null
            ? rightHandBone.position + transform.forward * 0.15f
            : (throwPoint != null ? throwPoint.position : transform.position + Vector3.up * 1.3f);

        NetworkObject spawned = Runner.Spawn(slipperPrefab, origin, transform.rotation);
        OnlineGarden.SlipperProjectile slipper = spawned.GetComponent<OnlineGarden.SlipperProjectile>();
        if (slipper != null)
            slipper.Initialize(Object, transform.forward * throwSpeed + Vector3.up * throwUpSpeed);
        GameAudioManager.Play3D(GameSoundId.OwnerSlipperThrow, origin);
    }

    private float GetRemainingSeconds(TickTimer timer)
    {
        if (Object == null || !Object.IsValid || Runner == null || !Runner.IsRunning)
            return 0f;

        float? remaining = timer.RemainingTime(Runner);
        return remaining.HasValue && remaining.Value > 0f ? remaining.Value : 0f;
    }
}
