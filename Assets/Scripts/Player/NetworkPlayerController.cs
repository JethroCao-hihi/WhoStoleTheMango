
using System.Collections.Generic;
using Assets.Scripts.GameManager;
using Fusion;
using UnityEngine;

[RequireComponent(typeof(CharacterController), typeof(OnlineGarden.GardenPlayer))]
public class NetworkPlayerController : NetworkBehaviour
{
    [Header("Thief movement - GDD")]
    [SerializeField, Min(0f)] private float walkSpeed = 3.5f;
    [SerializeField, Min(0f)] private float runSpeed = 6f;
    [SerializeField, Min(0f)] private float mediumLoadRunSpeed = 5.4f;
    [SerializeField, Min(0f)] private float fullLoadRunSpeed = 4.8f;
    [SerializeField, Min(0f)] private float rotationSpeed = 12f;
    [SerializeField] private float gravity = -20f;

    [Header("Stamina - values to tune after playtest")]
    [SerializeField, Min(1f)] private float maxStamina = 100f;
    [SerializeField, Min(0f)] private float staminaDrainPerSecond = 20f;
    [SerializeField, Min(0f)] private float staminaRecoveryPerSecond = 15f;
    [SerializeField, Min(0f)] private float minimumStaminaToStartRun = 10f;

    [Header("Long jump over ditches - GDD")]
    [SerializeField, Min(0f)] private float jumpVerticalSpeed = 7.5f;
    [SerializeField, Min(0f)] private float jumpHorizontalSpeed = 6f;
    [SerializeField, Min(0f)] private float jumpStaminaCost = 25f;
    [SerializeField, Min(0f)] private float jumpCooldown = 5f;

    [Header("Crouch / hide - GDD")]
    [SerializeField, Range(0.2f, 1f)] private float crouchSpeedMultiplier = 0.5f;
    [SerializeField, Min(0.5f)] private float crouchedHeight = 1.2f;

    [Header("Water - tune in playtest")]
    [SerializeField, Range(0.1f, 1f)] private float waterMoveMultiplier = 0.45f;

    [Header("Rescue teammates - GDD")]
    [SerializeField, Min(0.1f)] private float rescueRadius = 2f;
    [SerializeField, Min(0.1f)] private float rescueDuration = 5f;
    [SerializeField, Min(0f)] private float rescueProtectionDuration = 3f;
    [Header("Carry / Capture")]
    [SerializeField, Min(0.1f)] private float carryInteractRadius = 2f;
    [SerializeField, Min(0.1f)] private float captureInteractRadius = 2.5f;
    [SerializeField, Min(5f)] private float captureDeathDuration = 45f;
    [SerializeField] private Transform carryPoint;
    [SerializeField] private GameObject ropeVisualPrefab;

    [Header("Climbing")]
    [SerializeField] private float climbSpeed = 3f;
    [SerializeField] private float climbInteractRadius = 2f;
    [SerializeField] private float climbArrivalThreshold = 0.05f;

    [Header("Harvesting - GDD")]
    [SerializeField] private float harvestDuration = 2.5f;
    [SerializeField] private float harvestRadius = 3f;

    [Header("Dropped mangoes")]
    [SerializeField] private NetworkObject droppedMangoPrefab;
    [SerializeField, Min(0.2f)] private float droppedMangoPickupRadius = 1.6f;
    [SerializeField, Min(0f)] private float droppedMangoForwardOffset = 0.8f;

    [Header("Footstep / sound detection")]
    [SerializeField, Min(0.05f)] private float walkFootstepInterval = 0.7f;
    [SerializeField, Min(0.05f)] private float runFootstepInterval = 0.45f;
    [SerializeField, Min(0.05f)] private float crouchFootstepInterval = 1f;
    [SerializeField, Min(0f)] private float walkNoiseRadius = 5f;
    [SerializeField, Min(0f)] private float crouchNoiseRadius = 2f;
    [SerializeField, Min(0f)] private float runNoiseRadius = 10f;
    [SerializeField, Min(0f)] private float noisySurfaceRunRadius = 15f;
    [SerializeField, Min(0f)] private float harvestNoiseRadius = 10f;
    [SerializeField, Min(0f)] private float splashNoiseRadius = 20f;
    [SerializeField] private LayerMask noisySurfaceLayers;

    [Header("Downed - Owner attack")]
    [SerializeField, Min(0f)] private float crawlSpeed = 1f;
    [SerializeField] private Transform downedVisual;
    [SerializeField] private Vector3 downedVisualLocalPosition = new(0f, 0.5f, 0f);
    [SerializeField] private Vector3 downedVisualLocalEulerAngles = new(90f, 0f, 0f);

    [Header("Owner Hit / Downed")]
    [SerializeField, Min(1)]
    private const int BaseThiefHearts = 2;

    [Header("Thief Cards - Card Effects")]
    [SerializeField, Min(1f)] private float speedCardMultiplier = 1.2f;
    [SerializeField, Min(0f)] private float extraStaminaBonus = 30f;
    [SerializeField, Min(1f)] private float obstacleVaultHorizontalMultiplier = 1.25f;
    [SerializeField, Min(1f)] private float obstacleVaultVerticalMultiplier = 1.2f;
    [SerializeField, Range(0.1f, 1f)] private float obstacleVaultCooldownMultiplier = 0.75f;

    [Networked] private NetworkButtons PreviousButtons { get; set; }
    [Networked] private NetworkBool IsClimbing { get; set; }
    [Networked] private NetworkBool IsOnTree { get; set; }
    [Networked] private NetworkBool IsClimbingDown { get; set; }
    [Networked] private Vector3 ClimbTarget { get; set; }
    [Networked] private Vector3 ClimbBasePosition { get; set; }

    [Networked] public NetworkBool IsHarvesting { get; private set; }
    [Networked] public float HarvestProgress { get; private set; }
    [Networked] public float Stamina { get; private set; }
    [Networked] public NetworkBool IsSprinting { get; private set; }
    [Networked] public NetworkBool IsJumping { get; private set; }
    [Networked] public float JumpCooldownRemaining { get; private set; }
    [Networked] public NetworkBool IsCrouching { get; private set; }
    [Networked] public NetworkBool IsInWater { get; private set; }
    [Networked] public NetworkBool IsHiddenInCover { get; private set; }
    [Networked, OnChangedRender(nameof(OnHudStateChanged))] public NetworkBool IsCaptured { get; private set; }
    [Networked] public NetworkBool IsRescuing { get; private set; }
    // Thief đang được Owner vác.
    [Networked, OnChangedRender(nameof(OnHudStateChanged))] public NetworkBool IsBeingCarried { get; private set; }

    // NetworkId của Owner đang vác Thief.
    [Networked] private NetworkId CarrierNetworkId { get; set; }

    // NetworkId của Thief mà Owner đang vác.
    [Networked] private NetworkId CarriedThiefNetworkId { get; set; }
    [Networked] public float InteractionProgress { get; private set; }
    [Networked] public float RescueProtectionRemaining { get; private set; }
    [Networked] private NetworkBool PendingDropMangoRequest { get; set; }
    [Networked] private Vector3 JumpDirection { get; set; }
    [Networked, OnChangedRender(nameof(OnHudStateChanged))] public NetworkBool IsDowned { get; private set; }
    [Networked, OnChangedRender(nameof(OnHudStateChanged))] public NetworkBool IsDead { get; private set; }
    [Networked] private TickTimer CaptureDeathTimer { get; set; }
    [Networked, OnChangedRender(nameof(OnHudStateChanged))] private int OwnerHitCount { get; set; }
    [Networked] private NetworkBool CardEffectsInitialized { get; set; }
    [Networked] private NetworkBool OneHitGuardConsumed { get; set; }

    private CharacterController characterController;
    private NetworkPlayerData playerData;
    private NetworkPlayerSoundState soundState;
    private NetworkPlayerRoleState roleState;
    private NetworkMatchState matchState;
    private OnlineGarden.GardenPlayer gardenPlayer;

    private float verticalVelocity;
    private float harvestElapsed;
    private float actionElapsed;
    private float footstepElapsed;

    private NetworkMango currentMangoTarget;
    private NetworkPlayerController currentActionTarget;
    private bool actionRequiresRelease;
    private float standingHeight;
    private Vector3 standingCenter;
    private bool hasStandingColliderValues;

    private readonly HashSet<ThiefCoverZone> activeCoverZones = new();

    private Vector3 standingVisualLocalPosition;
    private Quaternion standingVisualLocalRotation;
    private bool hasStandingVisualValues;
    private GameObject activeRopeVisual;
    private ThiefCardUpgrade thiefCardUpgrade;
    private bool hasWarnedMissingCardUpgrade;

    public static event System.Action<NetworkPlayerController> AnyPlayerHudStateChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticEvents()
    {
        AnyPlayerHudStateChanged = null;
    }

    public bool IsClimbingForHUD => IsClimbing;
    public bool IsOnTreeForHUD => IsOnTree;
    public bool IsHarvestingForHUD => IsHarvesting;
    public bool IsSprintingForHUD => IsSprinting;
    public float MaxStaminaForHUD => GetMaxStamina();
    public int PlayerIdForHUD => Object != null && Object.IsValid ? Object.InputAuthority.PlayerId : -1;
    public bool IsCarryingThiefForHUD => Object != null && Object.IsValid && CarriedThiefNetworkId != default;

    public float ClimbInteractRadius => climbInteractRadius;
    public float HarvestRadius => harvestRadius;
    public float DroppedMangoPickupRadius => droppedMangoPickupRadius;
    public float RescueRadius => rescueRadius;
    public float CarryInteractRadius => carryInteractRadius;
    public float CaptureInteractRadius => captureInteractRadius;

    public bool HasCaptureDeathTimer =>
        Object != null && Object.IsValid && IsCaptured && !IsDead && CaptureDeathTimer.IsRunning;

    public float CaptureDeathTimeRemaining =>
        HasCaptureDeathTimer && Runner != null && Runner.IsRunning
            ? Mathf.Max(0f, CaptureDeathTimer.RemainingTime(Runner) ?? 0f)
            : 0f;

    public bool IsLivingThiefForMatch => IsThief && !IsDead;
    public bool IsReadyToEscapeForMatch => IsThief && !IsDead && !IsDowned && !IsCaptured && !IsBeingCarried;

    public NetworkPlayerTeam CurrentRole => roleState != null ? roleState.CurrentRole : NetworkPlayerTeam.Thief;

    public bool IsThief => roleState != null && roleState.IsThief;
    public bool IsOwner => roleState != null && roleState.IsOwner;

    // Tổng số trái tim của Thief.
    public int MaxHeartsForHUD => IsThief ? GetRequiredOwnerHits() : 0;

    // Số trái tim còn lại.
    public int CurrentHeartsForHUD => IsThief ? Mathf.Clamp(GetRequiredOwnerHits() - OwnerHitCount, 0, GetRequiredOwnerHits()) : 0;

    private void Awake()
    {
        CacheComponents();
        CacheStandingColliderValues();
        CacheDownedVisual();
    }

    private void CacheComponents()
    {
        if (characterController == null) characterController = GetComponent<CharacterController>();
        if (playerData == null) playerData = GetComponent<NetworkPlayerData>();
        if (soundState == null) soundState = GetComponent<NetworkPlayerSoundState>();
        if (roleState == null) roleState = GetComponent<NetworkPlayerRoleState>();
        if (gardenPlayer == null) gardenPlayer = GetComponent<OnlineGarden.GardenPlayer>();
        if (thiefCardUpgrade == null) thiefCardUpgrade = GetComponent<ThiefCardUpgrade>();
        if (carryPoint == null)
            carryPoint = transform.Find("CarryPoint");
    }

    private void CacheStandingColliderValues()
    {
        if (characterController == null || hasStandingColliderValues) return;

        standingHeight = characterController.height;
        standingCenter = characterController.center;
        hasStandingColliderValues = true;
    }

    public override void Spawned()
    {
        CacheComponents();
        CacheStandingColliderValues();
        CacheDownedVisual();
        ResolveMatchState();

        if (Object.HasStateAuthority)
        {
            Stamina = GetMaxStamina();
            IsBeingCarried = false;
            CarrierNetworkId = default;
            CarriedThiefNetworkId = default;
            IsSprinting = false;
            IsCaptured = false;
            IsDowned = false;
            IsDead = false;
            CaptureDeathTimer = default;
            OwnerHitCount = 0;
            RescueProtectionRemaining = 0f;
            IsRescuing = false;
            InteractionProgress = 0f;
            CardEffectsInitialized = false;
            OneHitGuardConsumed = false;
        }

        ApplyCharacterControllerState();
        NotifyHudStateChanged();
        Debug.Log($"[Player] Spawned: {name} | StateAuthority={Object.HasStateAuthority}", this);
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        ClearCapturedRopeVisual();
        AnyPlayerHudStateChanged?.Invoke(this);
        base.Despawned(runner, hasState);
    }

    private void OnHudStateChanged()
    {
        NotifyHudStateChanged();
    }

    private void NotifyHudStateChanged()
    {
        if (Object != null && Object.IsValid)
            AnyPlayerHudStateChanged?.Invoke(this);
    }

    public override void FixedUpdateNetwork()
    {
        if (!Object.HasStateAuthority) return;

        CacheComponents();

        if (!IsGameplayPhaseActive())
        {
            PreviousButtons = GetInput(out NetworkPlayerInput inactiveInput) ? inactiveInput.Buttons : default;
            ClearGameplayActionsWhileInactive();
            return;
        }

        EnsureThiefCardEffectsInitialized();

        float dt = Runner.DeltaTime;
        bool hasInput = GetInput(out NetworkPlayerInput input);
        NetworkButtons pressedButtons = default;

        if (hasInput)
        {
            pressedButtons = input.Buttons.GetPressed(PreviousButtons);
            PreviousButtons = input.Buttons;
        }

        if (gardenPlayer != null && !gardenPlayer.CanMove && !IsDowned)
        {
            IsSprinting = false;
            IsCrouching = false;
            IsRescuing = false;
            InteractionProgress = 0f;
            return;
        }

        bool interactPressed = pressedButtons.IsSet(PlayerInputButton.Interact);
        bool harvestPressed = pressedButtons.IsSet(PlayerInputButton.Harvest);
        bool jumpPressed = pressedButtons.IsSet(PlayerInputButton.Jump);
        bool dropPressed = pressedButtons.IsSet(PlayerInputButton.DropMango);

        if (dropPressed && IsThief)
        {
            PendingDropMangoRequest = true;
            CacheComponents();
            Debug.Log($"[Mango Drop Debug] Q received by StateAuthority. OnTree={IsOnTree} | Climbing={IsClimbing} | Harvesting={IsHarvesting} | Inventory={(playerData != null ? playerData.MangoCount : -1)}.", this);
        }

#if UNITY_EDITOR
        bool debugGiveMangoPressed = pressedButtons.IsSet(PlayerInputButton.DebugGiveMango);
#endif

        bool sprintHeld = hasInput && input.Buttons.IsSet(PlayerInputButton.Sprint);
        bool crouchHeld = hasInput && input.Buttons.IsSet(PlayerInputButton.Crouch);
        bool rescueHeld = hasInput && input.Buttons.IsSet(PlayerInputButton.Rescue);

        if (IsDead)
        {
            PendingDropMangoRequest = false;
            IsSprinting = false;
            IsCrouching = false;
            IsJumping = false;
            IsClimbing = false;
            IsOnTree = false;
            IsClimbingDown = false;
            IsRescuing = false;
            IsCaptured = false;
            IsDowned = false;
            IsBeingCarried = false;
            InteractionProgress = 0f;
            CancelHarvest();
            ApplyCharacterControllerState();
            return;
        }

        // Thief đang được Owner vác: không nhận điều khiển di chuyển.
        if (IsBeingCarried)
        {
            ProcessBeingCarried();
            return;
        }

        if (JumpCooldownRemaining > 0f) JumpCooldownRemaining = Mathf.Max(0f, JumpCooldownRemaining - dt);
        if (RescueProtectionRemaining > 0f) RescueProtectionRemaining = Mathf.Max(0f, RescueProtectionRemaining - dt);

        IsHiddenInCover = IsCrouching && activeCoverZones.Count > 0;

        if (IsCaptured)
        {
            if (CaptureDeathTimer.Expired(Runner))
            {
                ApplyDeadState();
                return;
            }

            PendingDropMangoRequest = false;
            UpdateStamina(false);
            IsSprinting = false;
            IsCrouching = false;
            IsRescuing = false;
            InteractionProgress = 0f;
            CancelHarvest();
            ApplyCharacterControllerState();
            return;
        }

        if (IsDowned)
        {
            ProcessDownedMovement(hasInput, hasInput ? input : default, dt);
            return;
        }

        if (ProcessRescue(IsThief && rescueHeld, dt))
        {
            UpdateStamina(false);
            IsSprinting = false;
            IsCrouching = false;
            UpdateCoverState();
            ApplyCharacterControllerState();
            return;
        }

        bool hasMoveInput = hasInput && input.Move.sqrMagnitude > 0.001f;
        bool crouchRequested = IsThief && crouchHeld && !IsJumping && !IsOnTree && !IsHarvesting && !IsInWater;
        bool wasCrouching = IsCrouching;
        IsCrouching = crouchRequested;

        if (wasCrouching != IsCrouching)
            Debug.Log($"[Thief Input] Crouch={(IsCrouching ? "ON" : "OFF")} | Input authority snapshot received.", this);

        bool sprintRequested = IsThief && hasMoveInput && sprintHeld && !IsCrouching && !IsClimbing && !IsOnTree && !IsHarvesting && !IsInWater && !IsJumping;

        if (!IsJumping && !jumpPressed) UpdateStamina(sprintRequested);
        else IsSprinting = false;

        if (IsJumping)
        {
            ProcessLongJump(dt);
            UpdateCoverState();
            return;
        }

        if (IsClimbing)
        {
            IsSprinting = false;
            ProcessClimbing();
            UpdateCoverState();
            return;
        }

        if (IsHarvesting)
        {
            IsSprinting = false;
            IsCrouching = false;
            ProcessHarvest();
            UpdateCoverState();
            return;
        }

        if (PendingDropMangoRequest && !IsClimbing && !IsHarvesting && !IsJumping && !IsCaptured)
        {
            PendingDropMangoRequest = false;
            Debug.Log($"[Mango Drop Debug] Processing queued Q. OnTree={IsOnTree} | Inventory={(playerData != null ? playerData.MangoCount : -1)}.", this);
            DropOneMango();
        }

        if (!hasInput)
        {
            ProcessGravityOnly(dt);
            UpdateCoverState();
            return;
        }

        Vector3 moveDirection = GetCameraRelativeMove(input.Move, input.CameraYaw);

        // Thief: nhặt xoài và leo cây.
        if (interactPressed && IsThief)
        {
            if (!IsOnTree && TryPickupDroppedMango())
            {
                UpdateCoverState();
                return;
            }

            HandleClimbInteraction();

            if (IsClimbing || IsOnTree)
            {
                IsSprinting = false;
                IsCrouching = false;
                ApplyCharacterControllerState();
                return;
            }
        }

        // Owner: vác Thief hoặc trói Thief lên cây.
        if (interactPressed && IsOwner)
        {
            HandleOwnerCarryInteraction();
        }

        if (harvestPressed && IsOnTree)
        {
            TryStartHarvest();
            if (IsHarvesting)
            {
                IsSprinting = false;
                IsCrouching = false;
                return;
            }
        }

#if UNITY_EDITOR
        if (debugGiveMangoPressed) DebugGrantOneMango();
#endif

        if (IsThief && jumpPressed)
        {
            Debug.Log($"[Thief Input] Jump received | grounded={characterController.isGrounded} | stamina={Stamina:F1} | cooldown={JumpCooldownRemaining:F1}", this);
            if (!IsCrouching && !IsInWater && !IsOnTree && !IsClimbing && !IsHarvesting)
                TryStartLongJump(moveDirection);
        }

        if (IsOnTree)
        {
            UpdateCoverState();
            return;
        }

        if (moveDirection.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(moveDirection, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * dt);
        }

        if (characterController.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;

        float speed = GetCurrentMoveSpeed();
        if (IsCrouching) speed *= crouchSpeedMultiplier;
        if (IsInWater) speed *= waterMoveMultiplier;

        verticalVelocity += gravity * dt;
        Vector3 velocity = moveDirection * speed + Vector3.up * verticalVelocity;
        CollisionFlags flags = characterController.Move(velocity * dt);

        if ((flags & CollisionFlags.Below) != 0 && verticalVelocity < 0f) verticalVelocity = -2f;

        UpdateFootstepNoise(moveDirection, dt);
        UpdateCoverState();
    }

    private void ResolveMatchState()
    {
        matchState = null;
        if (Runner == null || !Runner.IsRunning) return;

        NetworkMatchState[] candidates = FindObjectsByType<NetworkMatchState>(FindObjectsSortMode.None);

        foreach (NetworkMatchState candidate in candidates)
        {
            if (candidate == null || candidate.Runner != Runner || candidate.Object == null || !candidate.Object.IsValid) continue;
            if (matchState != null)
            {
                matchState = null;
                return;
            }
            matchState = candidate;
        }
    }

    private bool IsGameplayPhaseActive()
    {
        if (matchState == null || matchState.Runner != Runner || matchState.Object == null || !matchState.Object.IsValid)
            ResolveMatchState();

        return matchState != null && matchState.Runner == Runner && matchState.Object != null && matchState.Object.IsValid && matchState.Phase == NetworkMatchPhase.Playing;
    }

    private void ClearGameplayActionsWhileInactive()
    {
        PendingDropMangoRequest = false;
        CancelHarvest();
        currentActionTarget = null;
        actionElapsed = 0f;
        actionRequiresRelease = false;
        IsRescuing = false;
        InteractionProgress = 0f;
        IsSprinting = false;
        IsCrouching = false;
        IsJumping = false;
        IsClimbing = false;
        IsOnTree = false;
        IsClimbingDown = false;
        verticalVelocity = -2f;
        UpdateCoverState();
        ApplyCharacterControllerState();
    }

    private Vector3 GetCameraRelativeMove(Vector2 move, float cameraYaw)
    {
        Quaternion cameraRotation = Quaternion.Euler(0f, cameraYaw, 0f);
        Vector3 direction = cameraRotation * new Vector3(move.x, 0f, move.y);
        return Vector3.ClampMagnitude(direction, 1f);
    }

    private float GetMaxStamina()
    {
        float result = maxStamina;
        if (HasThiefCard(ThiefCardType.ExtraStamina)) result += extraStaminaBonus;
        return result;
    }

    private float GetCurrentMoveSpeed()
    {
        float baseSpeed = IsSprinting ? GetRunSpeedByMangoLoad() : walkSpeed;
        if (HasThiefCard(ThiefCardType.Speed)) baseSpeed *= speedCardMultiplier;
        return baseSpeed;
    }

    private void UpdateStamina(bool sprintRequested)
    {
        float staminaMax = GetMaxStamina();
        bool canSprint = sprintRequested && (IsSprinting || Stamina >= minimumStaminaToStartRun);

        if (canSprint)
        {
            Stamina = Mathf.Max(0f, Stamina - staminaDrainPerSecond * Runner.DeltaTime);
            IsSprinting = Stamina > 0.001f;
        }
        else
        {
            IsSprinting = false;
            Stamina = Mathf.Min(staminaMax, Stamina + staminaRecoveryPerSecond * Runner.DeltaTime);
        }
    }

    private float GetRunSpeedByMangoLoad()
    {
        CacheComponents();
        int mangoCount = playerData != null ? playerData.MangoCount : 0;

        if (mangoCount >= NetworkPlayerData.MaxMangoCount) return fullLoadRunSpeed;
        if (mangoCount >= 3) return mediumLoadRunSpeed;
        return runSpeed;
    }

    private void TryStartLongJump(Vector3 moveDirection)
    {
        bool hasObstacleVault = HasThiefCard(ThiefCardType.ObstacleVault);
        float effectiveCooldown = jumpCooldown;
        float effectiveVerticalSpeed = jumpVerticalSpeed;

        if (hasObstacleVault)
        {
            effectiveCooldown *= obstacleVaultCooldownMultiplier;
            effectiveVerticalSpeed *= obstacleVaultVerticalMultiplier;
        }

        if (JumpCooldownRemaining > 0f)
        {
            Debug.Log($"[Thief Jump] Cooldown còn lại: {JumpCooldownRemaining:F1}s.", this);
            return;
        }

        if (Stamina < jumpStaminaCost)
        {
            Debug.Log($"[Thief Jump] Không đủ thể lực: cần {jumpStaminaCost:F1}, hiện có {Stamina:F1}.", this);
            return;
        }

        if (!characterController.enabled || !characterController.isGrounded)
        {
            Debug.Log("[Thief Jump] Bạn phải đứng trên mặt đất để nhảy.", this);
            return;
        }

        if (moveDirection.sqrMagnitude <= 0.001f) moveDirection = transform.forward;

        JumpDirection = Vector3.ProjectOnPlane(moveDirection, Vector3.up).normalized;
        if (JumpDirection.sqrMagnitude < 0.001f) JumpDirection = transform.forward;

        Stamina = Mathf.Max(0f, Stamina - jumpStaminaCost);
        JumpCooldownRemaining = effectiveCooldown;
        verticalVelocity = effectiveVerticalSpeed;
        IsJumping = true;
        IsSprinting = false;

        Debug.Log($"[Thief Jump] Started | ObstacleVault={hasObstacleVault} | horizontal={GetCurrentJumpHorizontalSpeed():F1} | vertical={effectiveVerticalSpeed:F1} | cooldown={effectiveCooldown:F1} | stamina={Stamina:F1}", this);
        EmitNoise(PlayerNoiseType.Jump, runNoiseRadius);
    }

    private void ProcessLongJump(float dt)
    {
        if (characterController == null || !characterController.enabled) return;

        verticalVelocity += gravity * dt;
        Vector3 velocity = JumpDirection * GetCurrentJumpHorizontalSpeed() + Vector3.up * verticalVelocity;
        CollisionFlags flags = characterController.Move(velocity * dt);

        if (verticalVelocity <= 0f && (((flags & CollisionFlags.Below) != 0) || characterController.isGrounded))
        {
            IsJumping = false;
            verticalVelocity = -2f;
            if (!IsInWater) EmitNoise(PlayerNoiseType.Landing, walkNoiseRadius);
        }
    }

    private float GetCurrentJumpHorizontalSpeed()
    {
        float baseSpeed = Mathf.Min(jumpHorizontalSpeed, GetRunSpeedByMangoLoad());
        if (HasThiefCard(ThiefCardType.ObstacleVault)) baseSpeed *= obstacleVaultHorizontalMultiplier;
        return baseSpeed;
    }

    private void ProcessGravityOnly(float dt)
    {
        if (characterController == null || !characterController.enabled || IsOnTree || IsClimbing) return;
        if (characterController.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * dt;
        characterController.Move(Vector3.up * verticalVelocity * dt);
    }

    private bool ProcessRescue(bool isHeld, float dt)
    {
        if (!isHeld)
        {
            currentActionTarget = null;
            actionElapsed = 0f;
            actionRequiresRelease = false;
            IsRescuing = false;
            InteractionProgress = 0f;
            return false;
        }

        if (actionRequiresRelease) return false;

        if (!IsRescuing || currentActionTarget == null || !IsValidRescueTarget(currentActionTarget))
        {
            currentActionTarget = FindNearestCapturedTeammate(rescueRadius);
            actionElapsed = 0f;
        }

        if (currentActionTarget == null)
        {
            IsRescuing = false;
            InteractionProgress = 0f;
            return false;
        }

        if (Vector3.Distance(transform.position, currentActionTarget.transform.position) > rescueRadius)
        {
            currentActionTarget = null;
            actionElapsed = 0f;
            IsRescuing = false;
            InteractionProgress = 0f;
            return false;
        }

        IsRescuing = true;
        actionElapsed += dt;
        InteractionProgress = Mathf.Clamp01(actionElapsed / rescueDuration);

        if (actionElapsed >= rescueDuration)
        {
            int rescuedPlayerId = currentActionTarget.PlayerIdForHUD;
            currentActionTarget.ReleaseFromCapture();

            if (matchState == null || matchState.Runner != Runner || matchState.Object == null || !matchState.Object.IsValid)
                ResolveMatchState();
            matchState?.BroadcastThiefRescued(PlayerIdForHUD, rescuedPlayerId);

            currentActionTarget = null;
            actionElapsed = 0f;
            actionRequiresRelease = true;
            IsRescuing = false;
            InteractionProgress = 0f;
        }

        return true;
    }

    private bool IsValidRescueTarget(NetworkPlayerController target)
    {
        return target != null && target != this && target.IsCaptured && !target.IsDead;
    }

    private NetworkPlayerController FindNearestCapturedTeammate(float radius)
    {
        NetworkPlayerController[] players = FindObjectsByType<NetworkPlayerController>(FindObjectsSortMode.None);
        NetworkPlayerController nearest = null;
        float nearestSqr = radius * radius;

        foreach (NetworkPlayerController candidate in players)
        {
            if (candidate == null || candidate == this || !candidate.IsCaptured) continue;

            float distanceSqr = (candidate.transform.position - transform.position).sqrMagnitude;
            if (distanceSqr <= nearestSqr)
            {
                nearestSqr = distanceSqr;
                nearest = candidate;
            }
        }

        return nearest;
    }
    private void ProcessBeingCarried()
    {
        PendingDropMangoRequest = false;

        IsSprinting = false;
        IsJumping = false;
        IsCrouching = false;
        IsRescuing = false;

        CancelHarvest();

        if (CarrierNetworkId == default ||
            Runner == null ||
            !Runner.TryFindObject(CarrierNetworkId, out NetworkObject carrierObject))
        {
            DetachFromCarrier();
            return;
        }

        NetworkPlayerController carrier =
            carrierObject.GetComponent<NetworkPlayerController>();

        if (carrier == null ||
            !carrier.IsOwner ||
            carrier.CarriedThiefNetworkId != Object.Id ||
            carrier.carryPoint == null)
        {
            DetachFromCarrier();
            return;
        }

        // Đồng bộ vị trí Thief theo CarryPoint của Owner.
        if (characterController != null && characterController.enabled)
            characterController.enabled = false;

        transform.SetPositionAndRotation(
            carrier.carryPoint.position,
            carrier.carryPoint.rotation
        );
    }

    private bool TryBeginBeingCarried(NetworkPlayerController carrier)
    {
        CacheComponents();

        if (Object == null ||
            !Object.IsValid ||
            !Object.HasStateAuthority ||
            !IsThief ||
            !IsDowned ||
            IsDead ||
            IsCaptured ||
            IsBeingCarried)
        {
            return false;
        }

        if (carrier == null ||
            carrier == this ||
            carrier.Runner != Runner ||
            carrier.Object == null ||
            !carrier.Object.IsValid ||
            !carrier.Object.HasStateAuthority ||
            !carrier.IsOwner)
        {
            return false;
        }

        carrier.CacheComponents();

        if (carrier.carryPoint == null ||
            carrier.CarriedThiefNetworkId != default)
        {
            return false;
        }

        IsBeingCarried = true;
        CarrierNetworkId = carrier.Object.Id;

        carrier.CarriedThiefNetworkId = Object.Id;

        IsSprinting = false;
        IsJumping = false;
        IsCrouching = false;
        IsRescuing = false;

        CancelHarvest();

        currentActionTarget = null;
        actionElapsed = 0f;
        InteractionProgress = 0f;

        transform.SetPositionAndRotation(
            carrier.carryPoint.position,
            carrier.carryPoint.rotation
        );

        ApplyCharacterControllerState();
        NotifyHudStateChanged();

        Debug.Log($"[Carry] {carrier.name} đang vác {name}.", this);

        return true;
    }
    private void DetachFromCarrier()
    {
        if (CarrierNetworkId != default &&
            Runner != null &&
            Runner.TryFindObject(CarrierNetworkId, out NetworkObject carrierObject))
        {
            NetworkPlayerController carrier =
                carrierObject.GetComponent<NetworkPlayerController>();

            if (carrier != null &&
                carrier.CarriedThiefNetworkId == Object.Id)
            {
                carrier.CarriedThiefNetworkId = default;
            }
        }

        CarrierNetworkId = default;
        IsBeingCarried = false;

        ApplyCharacterControllerState();
        NotifyHudStateChanged();
    }

    private bool TryGetCarriedThief(out NetworkPlayerController target)
    {
        target = null;

        if (CarriedThiefNetworkId == default ||
            Runner == null ||
            !Runner.TryFindObject(CarriedThiefNetworkId, out NetworkObject targetObject))
        {
            return false;
        }

        if (targetObject == null || !targetObject.IsValid)
            return false;

        target = targetObject.GetComponent<NetworkPlayerController>();

        return target != null &&
               target.IsBeingCarried &&
               target.CarrierNetworkId == Object.Id;
    }
    private void TryCarryNearestDownedThief()
    {
        CacheComponents();

        if (carryPoint == null)
        {
            Debug.LogError("[Carry] Player prefab chưa gán CarryPoint.", this);
            return;
        }

        NetworkPlayerController[] players =
            FindObjectsByType<NetworkPlayerController>(FindObjectsSortMode.None);

        NetworkPlayerController nearest = null;

        float nearestDistanceSquared =
            carryInteractRadius * carryInteractRadius;

        foreach (NetworkPlayerController candidate in players)
        {
            if (candidate == null ||
                candidate == this ||
                candidate.Runner != Runner ||
                candidate.Object == null ||
                !candidate.Object.IsValid ||
                !candidate.IsThief ||
                !candidate.IsDowned ||
                candidate.IsDead ||
                candidate.IsCaptured ||
                candidate.IsBeingCarried)
            {
                continue;
            }

            float distanceSquared =
                (candidate.transform.position - transform.position).sqrMagnitude;

            if (distanceSquared <= nearestDistanceSquared)
            {
                nearestDistanceSquared = distanceSquared;
                nearest = candidate;
            }
        }

        if (nearest == null)
        {
            Debug.Log("[Carry] Không có Thief bị Knockout trong phạm vi.", this);
            return;
        }

        if (nearest.TryBeginBeingCarried(this))
        {
            Debug.Log($"[Carry] Đã vác {nearest.name}.", this);
        }
    }
    private MangoTree FindNearestCaptureTree(float radius)
    {
        MangoTree[] trees =
            FindObjectsByType<MangoTree>(FindObjectsSortMode.None);

        MangoTree nearest = null;
        float nearestDistanceSquared = radius * radius;

        foreach (MangoTree tree in trees)
        {
            if (tree == null || !tree.HasCapturePoint)
                continue;

            float distanceSquared =
                (tree.CapturePoint.position - transform.position).sqrMagnitude;

            if (distanceSquared <= nearestDistanceSquared)
            {
                nearestDistanceSquared = distanceSquared;
                nearest = tree;
            }
        }

        return nearest;
    }

    private void HandleOwnerCarryInteraction()
    {
        if (!IsOwner || Object == null || !Object.HasStateAuthority)
            return;

        // Trường hợp Owner đang vác Thief:
        // Nhấn E gần cây để trói.
        if (TryGetCarriedThief(out NetworkPlayerController carriedThief))
        {
            MangoTree nearestTree =
                FindNearestCaptureTree(captureInteractRadius);

            if (nearestTree == null)
            {
                Debug.Log("[Capture] Hãy đưa Thief đến gần cây trước.", this);
                return;
            }

            if (!carriedThief.TryCaptureAtTree(nearestTree, this))
            {
                Debug.LogWarning("[Capture] Không thể trói Thief tại cây này.", this);
            }

            return;
        }

        // Trường hợp Owner chưa vác ai:
        // Nhấn E gần Thief bị Knockout để vác.
        if (CarriedThiefNetworkId != default)
            CarriedThiefNetworkId = default;

        TryCarryNearestDownedThief();
    }

    private bool TryCaptureAtTree(
    MangoTree tree,
    NetworkPlayerController carrier)
    {
        if (tree == null ||
            !tree.HasCapturePoint ||
            carrier == null ||
            carrier.Object == null ||
            !carrier.Object.IsValid ||
            !IsBeingCarried ||
            CarrierNetworkId != carrier.Object.Id ||
            carrier.CarriedThiefNetworkId != Object.Id)
        {
            return false;
        }

        // Đưa Thief đến vị trí trói trên cây.
        transform.SetPositionAndRotation(
            tree.CapturePoint.position,
            tree.CapturePoint.rotation
        );

        ApplyCapturedState(tree.name);

        return IsCaptured;
    }
    public void ApplyCapturedState()
    {
        ApplyCapturedState(null);
    }

    public void ApplyCapturedState(string capturedTreeName)
    {
        if (Object == null ||
            !Object.HasStateAuthority ||
            !IsGameplayPhaseActive() ||
            IsDead ||
            IsCaptured ||
            !IsDowned)
        {
            return;
        }

        IsCaptured = true;
        CaptureDeathTimer = TickTimer.CreateFromSeconds(Runner, captureDeathDuration);

        // Xóa liên kết Owner - Thief sau khi trói.
        DetachFromCarrier();

        IsJumping = false;
        IsCrouching = false;
        IsSprinting = false;

        IsClimbing = false;
        IsOnTree = false;
        IsClimbingDown = false;

        IsRescuing = false;
        IsInWater = false;
        IsHiddenInCover = false;

        PendingDropMangoRequest = false;

        CancelHarvest();
        DropAllMangoes();

        EmitNoise(PlayerNoiseType.Capture, splashNoiseRadius);

        ApplyCharacterControllerState();
        NotifyHudStateChanged();

        if (matchState == null || matchState.Runner != Runner || matchState.Object == null || !matchState.Object.IsValid)
            ResolveMatchState();
        matchState?.BroadcastThiefCaptured(PlayerIdForHUD, capturedTreeName);

        Debug.Log($"[Capture] {name} bị Owner trói lên cây.", this);
    }

    private void ReleaseFromCapture()
    {
        if (Object == null ||
            !Object.HasStateAuthority ||
            !IsGameplayPhaseActive() ||
            IsDead ||
            !IsCaptured)
        {
            return;
        }

        DetachFromCarrier();

        IsCaptured = false;
        IsDowned = false;
        IsBeingCarried = false;
        CaptureDeathTimer = default;

        CarrierNetworkId = default;
        OwnerHitCount = 0;

        OneHitGuardConsumed = false;

        RescueProtectionRemaining = rescueProtectionDuration;

        IsRescuing = false;
        IsSprinting = false;
        IsCrouching = false;

        verticalVelocity = -2f;

        ApplyCharacterControllerState();
        NotifyHudStateChanged();

        Debug.Log($"[Rescue] {name} đã được đồng đội giải cứu.", this);
    }

    private void ApplyDeadState()
    {
        if (Object == null || !Object.HasStateAuthority || IsDead)
            return;

        DetachFromCarrier();

        IsDead = true;
        IsCaptured = false;
        IsDowned = false;
        IsBeingCarried = false;
        CaptureDeathTimer = default;

        IsSprinting = false;
        IsJumping = false;
        IsCrouching = false;
        IsClimbing = false;
        IsOnTree = false;
        IsClimbingDown = false;
        IsRescuing = false;
        IsHiddenInCover = false;
        PendingDropMangoRequest = false;
        InteractionProgress = 0f;
        CancelHarvest();

        ApplyCharacterControllerState();
        NotifyHudStateChanged();

        if (matchState == null || matchState.Runner != Runner || matchState.Object == null || !matchState.Object.IsValid)
            ResolveMatchState();
        matchState?.BroadcastThiefEliminated(PlayerIdForHUD);

        Debug.Log($"[Death] {name} (Player {PlayerIdForHUD}) đã hết thời gian giải cứu và bị loại khỏi trận đấu.", this);
    }

    private void DropAllMangoes()
    {
        CacheComponents();
        if (playerData == null) return;

        int count = Mathf.Clamp(playerData.MangoCount, 0, NetworkPlayerData.MaxMangoCount);

        if (count > 0 && droppedMangoPrefab == null)
        {
            Debug.LogError("[Mango Drop] Chưa gán Dropped Mango Prefab; không thể làm rơi số xoài đang mang.", this);
            return;
        }

        for (int i = 0; i < count; i++)
        {
            Vector2 spread = Random.insideUnitCircle * 0.45f;
            Vector3 dropPosition = transform.position + Vector3.up * 0.25f + new Vector3(spread.x, 0f, spread.y);
            Vector3 landingPosition = ResolveDroppedMangoLandingPosition(dropPosition);

            if (!SpawnOneDroppedMango(dropPosition, landingPosition, out NetworkObject droppedMango)) return;

            if (!playerData.TryRemoveMangoForDrop())
            {
                Runner.Despawn(droppedMango);
                Debug.LogError("[Mango Drop] Inventory changed before the drop could be committed; discarded the uncommitted item.", this);
                return;
            }
        }
    }

#if UNITY_EDITOR
    private void DebugGrantOneMango()
    {
        CacheComponents();

        if (playerData == null)
        {
            Debug.LogError("[Debug Mango] Player prefab thiếu NetworkPlayerData.", this);
            return;
        }

        if (playerData.MangoCount >= NetworkPlayerData.MaxMangoCount)
        {
            Debug.Log("[Debug Mango] Túi đã đầy, không thể cấp thêm.", this);
            return;
        }

        if (!playerData.AddMango()) return;
        Debug.Log($"[Debug Mango] Đã cấp 1 quả để test Q. Inventory={playerData.MangoCount}", this);
    }
#endif

    private void DropOneMango()
    {
        CacheComponents();

        if (playerData == null)
        {
            Debug.LogError("[Mango Drop] Player prefab thiếu NetworkPlayerData.", this);
            return;
        }

        if (playerData.MangoCount <= 0)
        {
            Debug.LogWarning("[Mango Drop] Túi đang trống. Hãy hái ít nhất 1 quả trước khi nhấn Q.", this);
            return;
        }

        Vector3 landingProbe = transform.position + transform.forward * (droppedMangoForwardOffset + 0.7f);
        Vector3 landingPosition = ResolveDroppedMangoLandingPosition(landingProbe);
        Vector3 spawnPosition = transform.position + transform.forward * 0.35f + Vector3.up * 0.55f;

        if (!SpawnOneDroppedMango(spawnPosition, landingPosition, out NetworkObject droppedMango)) return;

        if (!playerData.TryRemoveMangoForDrop())
        {
            Runner.Despawn(droppedMango);
            Debug.LogError("[Mango Drop] Inventory changed before the drop could be committed; discarded the uncommitted item.", this);
            return;
        }

        Debug.Log($"[Mango Drop] Đã thả 1 quả có hoạt ảnh. Start={spawnPosition} | Landing={landingPosition} | Còn lại={playerData.MangoCount}.", this);
    }

    private bool SpawnOneDroppedMango(Vector3 spawnPosition, Vector3 landingPosition, out NetworkObject dropped)
    {
        dropped = null;

        if (droppedMangoPrefab == null)
        {
            Debug.LogError("[Mango Drop] Chưa gán Dropped Mango Prefab vào NetworkPlayerController.", this);
            return false;
        }

        if (Runner == null || !Runner.IsRunning || Object == null || !Object.HasStateAuthority)
        {
            Debug.LogError("[Mango Drop] Cần Runner đang chạy và StateAuthority để spawn xoài.", this);
            return false;
        }

        dropped = Runner.Spawn(droppedMangoPrefab, spawnPosition, Quaternion.identity);
        if (dropped == null || !dropped.IsValid)
        {
            Debug.LogError("[Mango Drop] Fusion không spawn được Mango Prefab.", this);
            return false;
        }

        NetworkMango mango = dropped.GetComponent<NetworkMango>();
        NetworkDroppedMangoMarker droppedMarker = dropped.GetComponent<NetworkDroppedMangoMarker>();
        NetworkTransform networkTransform = dropped.GetComponent<NetworkTransform>();

        if (mango == null || droppedMarker == null)
        {
            Debug.LogError("[Mango Drop] Mango Prefab cần NetworkMango và NetworkDroppedMangoMarker trên root.", dropped);
            Runner.Despawn(dropped);
            return false;
        }

        if (networkTransform == null)
        {
            Debug.LogError("[Mango Drop] Mango Prefab thiếu NetworkTransform; hoạt ảnh không đồng bộ sang Client.", dropped);
            Runner.Despawn(dropped);
            return false;
        }

        float duration = IsOnTree ? 0.9f : 0.55f;
        if (!droppedMarker.MarkDropped(landingPosition, duration))
        {
            Runner.Despawn(dropped);
            dropped = null;
            Debug.LogError("[Mango Drop] The spawned mango could not enter its dropped state; inventory was not changed.", this);
            return false;
        }

        EmitNoise(PlayerNoiseType.MangoDrop, harvestNoiseRadius);
        Debug.Log($"[Mango Drop Debug] Spawned network mango {dropped.name}; start={spawnPosition}; land={landingPosition}; duration={duration:F2}s.", dropped);
        return true;
    }

    private Vector3 ResolveDroppedMangoLandingPosition(Vector3 desiredPosition)
    {
        float rayStartY = Mathf.Max(transform.position.y + 5f, desiredPosition.y + 5f);
        Vector3 rayOrigin = new(desiredPosition.x, rayStartY, desiredPosition.z);
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore);

        bool foundGround = false;
        float nearestDistance = float.MaxValue;
        Vector3 landingPosition = new(desiredPosition.x, 0.12f, desiredPosition.z);

        foreach (RaycastHit hit in hits)
        {
            Collider hitCollider = hit.collider;
            if (hitCollider == null || hit.normal.y < 0.35f) continue;
            if (hitCollider.GetComponentInParent<NetworkPlayerController>() != null) continue;
            if (hitCollider.GetComponentInParent<NetworkMango>() != null) continue;
            if (hitCollider.GetComponentInParent<MangoTree>() != null) continue;

            if (hit.distance < nearestDistance)
            {
                nearestDistance = hit.distance;
                landingPosition = hit.point + Vector3.up * 0.12f;
                foundGround = true;
            }
        }

        if (!foundGround)
            Debug.LogWarning("[Mango Drop] Không tìm thấy collider mặt đất ở điểm rơi. Hãy kiểm tra Ground/Terrain có Collider và nằm dưới cây.", this);

        return landingPosition;
    }

    private bool TryPickupDroppedMango()
    {
        if (!IsThief) return false;
        CacheComponents();

        if (playerData == null || playerData.MangoCount >= NetworkPlayerData.MaxMangoCount) return false;

        NetworkMango[] mangoes = FindObjectsByType<NetworkMango>(FindObjectsSortMode.None);
        NetworkMango nearest = null;
        float nearestSqr = droppedMangoPickupRadius * droppedMangoPickupRadius;

        foreach (NetworkMango mango in mangoes)
        {
            NetworkDroppedMangoMarker droppedMarker = mango != null ? mango.GetComponent<NetworkDroppedMangoMarker>() : null;

            if (mango == null || droppedMarker == null || !droppedMarker.IsDropped || droppedMarker.IsAnimatingDrop || !mango.CanBeCollected)
                continue;

            float distanceSqr = (mango.transform.position - transform.position).sqrMagnitude;
            if (distanceSqr <= nearestSqr)
            {
                nearestSqr = distanceSqr;
                nearest = mango;
            }
        }

        if (nearest == null) return false;

        bool success = nearest.TryCollect(playerData);
        if (success) Debug.Log($"[Mango Pickup] Nhặt lại xoài. Inventory={playerData.MangoCount}", this);
        return success;
    }

    private void UpdateFootstepNoise(Vector3 moveDirection, float dt)
    {
        if (soundState == null || moveDirection.sqrMagnitude <= 0.001f || IsInWater)
        {
            footstepElapsed = 0f;
            return;
        }

        float interval = IsCrouching ? crouchFootstepInterval : (IsSprinting ? runFootstepInterval : walkFootstepInterval);
        footstepElapsed += dt;
        if (footstepElapsed < interval) return;
        footstepElapsed = 0f;

        if (IsCrouching) EmitNoise(PlayerNoiseType.CrouchStep, crouchNoiseRadius);
        else if (IsSprinting) EmitNoise(PlayerNoiseType.RunStep, IsOnNoisySurface() ? noisySurfaceRunRadius : runNoiseRadius);
        else EmitNoise(PlayerNoiseType.WalkStep, walkNoiseRadius);
    }

    private bool IsOnNoisySurface()
    {
        if (noisySurfaceLayers.value == 0) return false;
        Vector3 origin = transform.position + Vector3.up * 0.15f;
        return Physics.Raycast(origin, Vector3.down, 1.5f, noisySurfaceLayers, QueryTriggerInteraction.Ignore);
    }

    private void EmitNoise(PlayerNoiseType type, float radius)
    {
        if (soundState != null && Object != null && Object.HasStateAuthority)
            soundState.EmitNoise(type, radius);
    }

    private void UpdateCoverState()
    {
        IsHiddenInCover = IsCrouching && activeCoverZones.Count > 0;
    }

    private int GetRequiredOwnerHits()
    {
        // Thief luôn có mặc định 2 trái tim.
        // Chỉ OneHitGuard mới được cộng thêm 1 trái tim.
        bool hasOneHitGuard =
            HasThiefCard(ThiefCardType.OneHitGuard);

        return BaseThiefHearts + (hasOneHitGuard ? 1 : 0);
    }

    public void EnterCoverZone(ThiefCoverZone zone)
    {
        if (Object == null || !Object.HasStateAuthority || zone == null) return;
        activeCoverZones.Add(zone);
        UpdateCoverState();
    }

    public void ExitCoverZone(ThiefCoverZone zone)
    {
        if (Object == null || !Object.HasStateAuthority || zone == null) return;
        activeCoverZones.Remove(zone);
        UpdateCoverState();
    }

    public void TryEnterWater(float waterSurfaceY)
    {
        if (Object == null || !Object.HasStateAuthority || !IsGameplayPhaseActive() || IsInWater || characterController == null) return;

        float feetY = characterController.bounds.min.y;
        if (feetY > waterSurfaceY + 0.12f || verticalVelocity > 0f) return;

        IsInWater = true;
        IsJumping = false;
        verticalVelocity = -2f;
        EmitNoise(PlayerNoiseType.Splash, splashNoiseRadius);
        Debug.Log($"[Water] {name} entered water.", this);
    }

    public void ExitWaterZone()
    {
        if (Object == null || !Object.HasStateAuthority || !IsInWater) return;
        IsInWater = false;
        verticalVelocity = -2f;
        Debug.Log($"[Water] {name} left water.", this);
    }

    private void HandleClimbInteraction()
    {
        if (IsOnTree)
        {
            IsClimbingDown = true;
            IsClimbing = true;
            ClimbTarget = ClimbBasePosition;
            characterController.enabled = false;
            IsCrouching = false;
            Debug.Log("[Climb] Bắt đầu leo xuống.", this);
            return;
        }

        MangoTree nearestTree = FindNearestClimbableTree();
        if (nearestTree == null)
        {
            Debug.Log("[Climb] Không có cây hợp lệ trong phạm vi tương tác.", this);
            return;
        }

        ClimbBasePosition = nearestTree.ClimbStartPoint.position;
        ClimbTarget = nearestTree.ClimbEndPoint.position;
        IsClimbingDown = false;
        IsClimbing = true;
        IsOnTree = false;
        IsCrouching = false;
        verticalVelocity = 0f;
        characterController.enabled = false;
        EmitNoise(PlayerNoiseType.Climb, walkNoiseRadius);
        Debug.Log($"[Climb] Bắt đầu leo cây: {nearestTree.name} | Target={ClimbTarget}", this);
    }

    private MangoTree FindNearestClimbableTree()
    {
        MangoTree[] trees = FindObjectsByType<MangoTree>(FindObjectsSortMode.None);
        MangoTree nearestTree = null;
        float nearestDistanceSquared = climbInteractRadius * climbInteractRadius;

        foreach (MangoTree tree in trees)
        {
            if (tree == null || !tree.HasClimbPoints) continue;
            Vector3 difference = transform.position - tree.ClimbStartPoint.position;
            difference.y = 0f;
            float distanceSquared = difference.sqrMagnitude;

            if (distanceSquared <= nearestDistanceSquared)
            {
                nearestDistanceSquared = distanceSquared;
                nearestTree = tree;
            }
        }

        return nearestTree;
    }

    private void ProcessClimbing()
    {
        if (Runner == null) return;

        transform.position = Vector3.MoveTowards(transform.position, ClimbTarget, climbSpeed * Runner.DeltaTime);
        if (Vector3.Distance(transform.position, ClimbTarget) > climbArrivalThreshold) return;

        transform.position = ClimbTarget;
        IsClimbing = false;

        if (IsClimbingDown)
        {
            IsOnTree = false;
            IsClimbingDown = false;
            verticalVelocity = -2f;
            Debug.Log("[Climb] Đã xuống đất.", this);
        }
        else
        {
            IsOnTree = true;
            Debug.Log("[Climb] Đã lên vị trí ẩn nấp.", this);
        }

        ApplyCharacterControllerState();
    }

    private bool TryStartHarvest()
    {
        if (!IsThief) return false;
        CacheComponents();

        if (playerData == null)
        {
            Debug.LogError("[Harvest] Player prefab thiếu NetworkPlayerData.", this);
            return false;
        }

        if (playerData.MangoCount >= NetworkPlayerData.MaxMangoCount)
        {
            Debug.Log("[Harvest] Túi xoài đã đầy.", this);
            return false;
        }

        NetworkMango target = FindNearestHarvestableMango();
        if (target == null)
        {
            Debug.Log("[Harvest] Không có xoài trong tầm hái.", this);
            return false;
        }

        currentMangoTarget = target;
        harvestElapsed = 0f;
        HarvestProgress = 0f;
        IsHarvesting = true;
        EmitNoise(PlayerNoiseType.Harvest, harvestNoiseRadius);

        if (matchState == null || matchState.Runner != Runner || matchState.Object == null || !matchState.Object.IsValid)
            ResolveMatchState();
        matchState?.BroadcastTreeHarvestStarted(ResolveHarvestTreeDisplayName(target));

        Debug.Log($"[Harvest] Bắt đầu hái {target.name}.", this);
        return true;
    }

    private string ResolveHarvestTreeDisplayName(NetworkMango mangoTarget)
    {
        if (mangoTarget != null)
        {
            MangoTree parentTree = mangoTarget.GetComponentInParent<MangoTree>();
            if (parentTree != null)
                return parentTree.name;
        }

        Vector3 referencePos = mangoTarget != null ? mangoTarget.transform.position : transform.position;
        MangoTree[] trees = FindObjectsByType<MangoTree>(FindObjectsSortMode.None);
        MangoTree nearest = null;
        float maxRadius = harvestRadius + 5f;
        float nearestSqr = maxRadius * maxRadius;

        foreach (MangoTree tree in trees)
        {
            if (tree == null) continue;
            float sqr = (tree.transform.position - referencePos).sqrMagnitude;
            if (sqr <= nearestSqr)
            {
                nearestSqr = sqr;
                nearest = tree;
            }
        }

        return nearest != null ? nearest.name : "cây xoài";
    }

    private NetworkMango FindNearestHarvestableMango()
    {
        NetworkMango[] mangoes = FindObjectsByType<NetworkMango>(FindObjectsSortMode.None);
        NetworkMango nearest = null;
        float nearestDistanceSquared = harvestRadius * harvestRadius;

        foreach (NetworkMango mango in mangoes)
        {
            NetworkDroppedMangoMarker droppedMarker = mango != null ? mango.GetComponent<NetworkDroppedMangoMarker>() : null;
            if (mango == null || (droppedMarker != null && droppedMarker.IsDropped) || !mango.CanBeCollected) continue;

            float distanceSquared = (mango.transform.position - transform.position).sqrMagnitude;
            if (distanceSquared <= nearestDistanceSquared)
            {
                nearestDistanceSquared = distanceSquared;
                nearest = mango;
            }
        }

        return nearest;
    }

    private void ProcessHarvest()
    {
        NetworkDroppedMangoMarker droppedMarker = currentMangoTarget != null ? currentMangoTarget.GetComponent<NetworkDroppedMangoMarker>() : null;

        if (currentMangoTarget == null || !currentMangoTarget.CanBeCollected || (droppedMarker != null && droppedMarker.IsDropped))
        {
            CancelHarvest();
            return;
        }

        harvestElapsed += Runner.DeltaTime;
        HarvestProgress = Mathf.Clamp01(harvestElapsed / Mathf.Max(0.01f, harvestDuration));
        if (HarvestProgress < 1f) return;

        CacheComponents();
        bool success = playerData != null && currentMangoTarget.TryCollect(playerData);
        Debug.Log(success ? "[Harvest] Hái xoài thành công." : "[Harvest] Không thể thu hoạch xoài.", this);
        CancelHarvest();
    }

    private void CancelHarvest()
    {
        IsHarvesting = false;
        HarvestProgress = 0f;
        harvestElapsed = 0f;
        currentMangoTarget = null;
    }

    public override void Render()
    {
        CacheComponents();
        ApplyCharacterControllerState();
        ApplyDownedVisualState();
    }

    private void CacheDownedVisual()
    {
        if (downedVisual == null)
        {
            Transform[] allChildren = GetComponentsInChildren<Transform>(true);
            foreach (Transform child in allChildren)
            {
                if (child.name != "Visual") continue;
                downedVisual = child;
                break;
            }
        }

        if (downedVisual == null || hasStandingVisualValues) return;

        standingVisualLocalPosition = downedVisual.localPosition;
        standingVisualLocalRotation = downedVisual.localRotation;
        hasStandingVisualValues = true;
        Debug.Log($"[Downed Visual] Found: {GetHierarchyPath(downedVisual)}", this);
    }

    private string GetHierarchyPath(Transform target)
    {
        if (target == null) return "NULL";
        string path = target.name;

        while (target.parent != null)
        {
            target = target.parent;
            path = target.name + "/" + path;
        }

        return path;
    }

    private bool CanProcessOwnerHit(OnlineGarden.GardenPlayer attacker)
    {
        CacheComponents();

        if (Object == null ||
            !Object.IsValid ||
            !Object.HasStateAuthority ||
            !IsGameplayPhaseActive() ||
            IsDead ||
            IsCaptured ||
            IsDowned ||
            RescueProtectionRemaining > 0f ||
            !IsThief)
        {
            return false;
        }

        if (attacker == null ||
            attacker == gardenPlayer ||
            attacker.Object == null ||
            !attacker.Object.IsValid ||
            attacker.Runner != Runner)
        {
            return false;
        }

        NetworkPlayerRoleState attackerRole =
            attacker.GetComponent<NetworkPlayerRoleState>();

        return attackerRole != null && attackerRole.IsOwner;
    }

    // Trả về true nếu OneHitGuard đã chặn hoàn toàn đòn đánh.
    public bool TryBlockOwnerHit(OnlineGarden.GardenPlayer attacker)
    {
        if (!CanProcessOwnerHit(attacker))
            return false;

        if (!HasThiefCard(ThiefCardType.OneHitGuard) ||
            OneHitGuardConsumed)
        {
            return false;
        }

        OneHitGuardConsumed = true;

        Debug.Log(
            $"[One Hit Guard] {name} đã chặn hoàn toàn đòn đánh đầu tiên. " +
            $"OwnerHitCount={OwnerHitCount}, Health vẫn được bảo toàn.",
            this
        );

        return true;
    }

    // Đăng ký đòn đánh không bị OneHitGuard chặn.
    public bool RegisterOwnerHit(OnlineGarden.GardenPlayer attacker)
    {
        if (!CanProcessOwnerHit(attacker))
            return false;

        int requiredHits = GetRequiredOwnerHits();

        if (OwnerHitCount >= requiredHits)
            return false;

        OwnerHitCount++;
        NotifyHudStateChanged();

        Debug.Log(
            $"[Owner Hit] {name}: " +
            $"{OwnerHitCount}/{requiredHits} | " +
            $"Remaining Hearts: {CurrentHeartsForHUD}",
            this
        );

        if (OwnerHitCount >= requiredHits)
        {
            Debug.Log(
                $"[Owner Hit] {name} hết trái tim và bị Knockout.",
                this
            );

            ApplyDownedState();
        }

        return true;
    }

    private void ApplyDownedState()
    {
        if (Object == null || !Object.HasStateAuthority || IsDowned || IsCaptured) return;

        IsDowned = true;
        IsSprinting = false;
        IsJumping = false;
        IsCrouching = false;
        IsHarvesting = false;
        IsRescuing = false;
        IsClimbing = false;
        IsOnTree = false;
        IsClimbingDown = false;
        IsHiddenInCover = false;
        PendingDropMangoRequest = false;
        currentActionTarget = null;
        actionElapsed = 0f;
        actionRequiresRelease = false;
        InteractionProgress = 0f;
        CancelHarvest();
        verticalVelocity = -2f;

        ApplyCharacterControllerState();
        NotifyHudStateChanged();
        Debug.Log($"[Downed] {name} đã bị hạ gục và có thể bò.", this);
    }

    private void ProcessDownedMovement(bool hasInput, NetworkPlayerInput input, float dt)
    {
        PendingDropMangoRequest = false;
        IsSprinting = false;
        IsJumping = false;
        IsCrouching = false;
        IsHarvesting = false;
        IsRescuing = false;
        IsClimbing = false;
        IsOnTree = false;
        IsClimbingDown = false;
        InteractionProgress = 0f;
        IsHiddenInCover = false;
        CancelHarvest();
        ApplyCharacterControllerState();

        if (characterController == null || !characterController.enabled) return;

        Vector3 moveDirection = hasInput ? GetCameraRelativeMove(input.Move, input.CameraYaw) : Vector3.zero;

        if (moveDirection.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(moveDirection, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * dt);
        }

        if (characterController.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * dt;

        Vector3 velocity = moveDirection * crawlSpeed + Vector3.up * verticalVelocity;
        CollisionFlags flags = characterController.Move(velocity * dt);

        if ((flags & CollisionFlags.Below) != 0 && verticalVelocity < 0f) verticalVelocity = -2f;

        UpdateStamina(false);
        UpdateCoverState();
    }

    private void ApplyDownedVisualState()
    {
        CacheDownedVisual();
        if (downedVisual == null || !hasStandingVisualValues) return;

        bool shouldShowVisual = !IsDead;
        if (downedVisual.gameObject.activeSelf != shouldShowVisual)
            downedVisual.gameObject.SetActive(shouldShowVisual);

        if (!shouldShowVisual)
        {
            ClearCapturedRopeVisual();
            return;
        }

        if (IsDowned && !IsCaptured)
        {
            downedVisual.localPosition = downedVisualLocalPosition;
            downedVisual.localRotation = Quaternion.Euler(downedVisualLocalEulerAngles);
        }
        else
        {
            downedVisual.localPosition = standingVisualLocalPosition;
            downedVisual.localRotation = standingVisualLocalRotation;
        }

        if (IsCaptured && !IsDead)
            EnsureCapturedRopeVisual();
        else
            ClearCapturedRopeVisual();
    }

    private void EnsureCapturedRopeVisual()
    {
        if (activeRopeVisual != null) return;
        activeRopeVisual = RopeTieVisual.SpawnAndBind(ropeVisualPrefab, transform);
    }

    private void ClearCapturedRopeVisual()
    {
        if (activeRopeVisual != null)
        {
            Destroy(activeRopeVisual);
            activeRopeVisual = null;
        }
    }

    private void ApplyCharacterControllerState()
    {
        if (characterController == null) return;
        CacheStandingColliderValues();

        bool shouldBeEnabled =
        !IsDead &&
        !IsClimbing &&
        !IsOnTree &&
        !IsCaptured &&
        !IsBeingCarried;
        if (characterController.enabled != shouldBeEnabled) characterController.enabled = shouldBeEnabled;

        if (!hasStandingColliderValues) return;

        float desiredHeight = IsCrouching && !IsCaptured && !IsDowned
            ? Mathf.Min(crouchedHeight, standingHeight)
            : standingHeight;

        if (!Mathf.Approximately(characterController.height, desiredHeight))
        {
            float heightDifference = standingHeight - desiredHeight;
            characterController.height = desiredHeight;
            characterController.center = standingCenter - Vector3.up * (heightDifference * 0.5f);
        }
        else if (!IsCrouching && !Mathf.Approximately(characterController.center.y, standingCenter.y))
        {
            characterController.center = standingCenter;
        }
    }
    private bool HasThiefCard(ThiefCardType cardType)
    {
        CacheComponents();

        return IsThief &&
               thiefCardUpgrade != null &&
               thiefCardUpgrade.HasSelectedCard &&
               thiefCardUpgrade.SelectedCard == cardType;
    }

    private void EnsureThiefCardEffectsInitialized()
    {
        if (CardEffectsInitialized || !IsThief) return;

        CacheComponents();

        if (thiefCardUpgrade == null)
        {
            if (!hasWarnedMissingCardUpgrade)
            {
                Debug.LogWarning(
                    $"[Thief Card] {name} thiếu ThiefCardUpgrade component.",
                    this
                );
                hasWarnedMissingCardUpgrade = true;
            }

            return;
        }

        if (!thiefCardUpgrade.HasSelectedCard) return;

        Stamina = GetMaxStamina();
        CardEffectsInitialized = true;
        OneHitGuardConsumed = false;

        Debug.Log(
            $"[Thief Card] {name} đã kích hoạt thẻ: {thiefCardUpgrade.SelectedCard}. Max Stamina={GetMaxStamina()}",
            this
        );
    }
}
