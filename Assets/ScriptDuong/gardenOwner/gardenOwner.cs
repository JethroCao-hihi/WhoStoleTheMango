using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Offline Garden Owner coordinator (used by both Player and OwnerAI).
/// Delegates skeletal animation to <see cref="OwnerAnimatorRig"/>, thief carry/tie to <see cref="OwnerCarrySystem"/>,
/// and trap/dog/slipper abilities to <see cref="OwnerSkillSystem"/> while preserving all serialized fields and public API.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController), typeof(GardenPlayer))]
public class gardenOwner : MonoBehaviour
{
    [Header("Movement")]
    public bool readKeyboardInput = true;
    public Transform movementCamera;
    [Min(0f)] public float walkSpeed = 3f;
    [Min(0f)] public float runSpeed = 6f;
    [Min(0f)] public float jumpHeight = 1.25f;
    [Range(0f, 0.25f)] public float jumpTakeoffDelay = 0.08f;
    [Range(0f, 0.25f)] public float jumpLandHoldDuration = 0.07f;
    public float gravity = -25f;
    [Min(0f)] public float rotationSpeed = 12f;

    [Header("Animation: Bool parameters")]
    public Animator animator;
    public bool isJumping { get; private set; }
    public bool isWalk { get; private set; }
    public bool isRun { get; private set; }

    [Header("Basic Attack (Left Click / F)")]
    [Min(0f)] public float attackDamage = 35f;
    [Min(0.5f)] public float attackRange = 2.3f;
    [Range(30f, 360f)] public float attackArc = 130f;
    [Min(0.1f)] public float attackCooldown = 1.2f;
    [Tooltip("Debug cube swing visualizer; disabled by default because the owner uses the Cross Punch animation.")]
    public bool showDebugSwingVisual = false;
    public UnityEvent onBasicAttack = new UnityEvent();

    [Header("Capture & Tie to Tree (G)")]
    [Min(0.5f)] public float pickupRange = 2.5f;
    [Min(0.5f)] public float tieToTreeRange = 3.2f;
    [Range(0.2f, 1f)] public float carrySpeedMultiplier = 0.78f;
    [Min(0.2f)] public float tieDistanceFromTrunk = 0.42f;
    public Transform carryPoint;

    [Header("Skills: Q / E / R")]
    public GardenTrap trapPrefab;
    public GardenDog dogPrefab;
    public SlipperProjectile slipperPrefab;
    public AStarGrid navigationGrid;
    public Transform throwPoint;
    public LayerMask groundMask = ~0;
    [Min(0f)] public float placementDistance = 1.5f;
    [Min(1)] public int maxActiveTraps = 3;
    [Min(0f)] public float trapCooldown = 5f;
    [Min(0f)] public float dogCooldown = 30f;
    [Min(0f)] public float slipperCooldown = 1f;
    [Min(0f)] public float throwSpeed = 18f;
    public float throwUpSpeed = 3f;
    [Tooltip("Delay (seconds) from Triggering Throw animation until the slipper leaves the hand.")]
    [Range(0f, 1.5f)] public float throwReleaseDelay = 0.58f;
    [Tooltip("Delay (seconds) from Triggering PlaceTrap animation until the trap appears on the ground.")]
    [Range(0f, 2.5f)] public float trapPlaceDelay = 1.00f;

    public GardenPlayer Player => player;
    public float AttackCooldownRemaining => Mathf.Max(0f, nextAttackTime - Time.time);
    public float TrapCooldownRemaining => skills.TrapCooldownRemaining;
    public float DogCooldownRemaining => skills.DogCooldownRemaining;
    public float SlipperCooldownRemaining => skills.SlipperCooldownRemaining;
    public bool HasActiveDog => skills.HasActiveDog;
    public GardenDog ActiveDog => skills.ActiveDog;
    public bool IsAttacking => Time.time < attackVisualUntil;
    public GardenPlayer CarriedThief => carrySystem.CarriedThief;
    public bool IsCarryingThief => carrySystem.IsCarryingThief;
    public bool IsStunned => player != null && player.IsStunned;

    private readonly OwnerAnimatorRig animRig = new OwnerAnimatorRig();
    private readonly OwnerCarrySystem carrySystem = new OwnerCarrySystem();
    private readonly OwnerSkillSystem skills = new OwnerSkillSystem();

    private CharacterController controller;
    private GardenPlayer player;
    private const float ReferenceOwnerJumpClipDuration = 0.68f;
    private float verticalSpeed;
    private float airborneTimer;
    private bool jumpWindupActive;
    private float jumpWindupTimer;
    private bool jumpInFlight;
    private float jumpLandHoldTimer;
    private float targetMoveBlend;
    private float targetCarryBlend;
    private float currentJumpAnimSpeed = 1f;
    private float nextAttackTime;
    private float attackVisualUntil;
    private GameObject attackSwingVisual;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.minMoveDistance = 0f;
        player = GetComponent<GardenPlayer>();
        animRig.Bind(transform, animator);
        animator = animRig.Animator;
        if (movementCamera == null && Camera.main != null) movementCamera = Camera.main.transform;
    }

    private void Update()
    {
        skills.Tick(this, player, animRig, IsCarryingThief, Time.deltaTime);
        UpdateAttackVisual();
        animRig.TickBlend(targetMoveBlend, targetCarryBlend, IsCarryingThief, currentJumpAnimSpeed, Time.deltaTime);

        if (!readKeyboardInput) return;
        HandleLocalPlayerInput();
    }

    private void LateUpdate()
    {
        carrySystem.UpdateCarriedTransform(this, animRig);
    }

    private void HandleLocalPlayerInput()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        Vector2 input = Vector2.zero;
        bool run = false;
        bool jump = false;

        if (keyboard != null)
        {
            input.x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
            input.y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
            run = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            jump = keyboard.spaceKey.wasPressedThisFrame;
        }

        Move(input, run, jump);
        if (keyboard == null || !player.CanMove) return;

        bool attackPressed = keyboard.fKey.wasPressedThisFrame
            || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        if (attackPressed) TryBasicAttack();

        if (keyboard.gKey.wasPressedThisFrame)
        {
            if (IsCarryingThief) TryTieCarriedThiefToTree();
            else TryPickupKnockedOutThief();
        }

        if (keyboard.qKey.wasPressedThisFrame) TryPlaceTrap();
        if (keyboard.eKey.wasPressedThisFrame) TryCallDog();
        if (keyboard.rKey.wasPressedThisFrame) TryThrowSlipper();

        if (mouse != null && mouse.middleButton.wasPressedThisFrame && HasActiveDog)
            TryPingDogFromMouse(mouse);
    }

    private bool TryPingDogFromMouse(Mouse mouse)
    {
        Camera cam = Camera.main;
        if (cam == null) return false;

        Vector3 screenPoint = Cursor.lockState == CursorLockMode.Locked
            ? new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f)
            : (Vector3)mouse.position.ReadValue();

        Ray ray = cam.ScreenPointToRay(screenPoint);
        if (!Physics.Raycast(ray, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
            return false;

        return TryCommandDog(hit.point, showVisualPing: true);
    }

    public void MoveWorld(Vector3 worldDirection, bool run, bool jump = false)
    {
        if (controller == null) controller = GetComponent<CharacterController>();
        if (controller == null || !controller.enabled || !gameObject.activeInHierarchy) return;
        Vector3 forward = movementCamera != null ? movementCamera.forward : Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        worldDirection.y = 0f;
        worldDirection = Vector3.ClampMagnitude(worldDirection, 1f);
        Vector2 input = new Vector2(Vector3.Dot(worldDirection, right), Vector3.Dot(worldDirection, forward));
        Move(input, run, jump);
    }

    public void Stop()
    {
        verticalSpeed = 0f;
        jumpWindupActive = false;
        jumpWindupTimer = 0f;
        jumpInFlight = false;
        jumpLandHoldTimer = 0f;
        airborneTimer = 0f;
        isJumping = false;
        isWalk = false;
        isRun = false;
        targetMoveBlend = 0f;
        targetCarryBlend = 0f;
        animRig.ApplyStateBools(isJumping, isWalk, isRun, IsAttacking, IsCarryingThief, currentJumpAnimSpeed);
    }

    public void Move(Vector2 input, bool run, bool jump)
    {
        if (controller == null) controller = GetComponent<CharacterController>();
        if (controller == null || !controller.enabled || !gameObject.activeInHierarchy) return;
        float deltaTime = Time.deltaTime;
        Vector3 forward = movementCamera != null ? movementCamera.forward : Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        input = Vector2.ClampMagnitude(input, 1f);
        Vector3 direction = player.CanMove ? forward * input.y + right * input.x : Vector3.zero;

        bool groundedBeforeMove = controller.isGrounded;
        float effectiveGravity = Mathf.Min(-0.01f, gravity);

        if (jumpLandHoldTimer > 0f)
            jumpLandHoldTimer = Mathf.Max(0f, jumpLandHoldTimer - deltaTime);

        if (IsCarryingThief || !player.CanMove)
        {
            jumpWindupActive = false;
            jumpWindupTimer = 0f;
        }

        if (groundedBeforeMove && jump && player.CanMove && !IsCarryingThief && !jumpWindupActive && !jumpInFlight)
        {
            jumpLandHoldTimer = 0f;
            if (jumpTakeoffDelay > 0.005f)
            {
                jumpWindupActive = true;
                jumpWindupTimer = jumpTakeoffDelay;
            }
            else
            {
                LaunchOwnerJump(effectiveGravity);
            }
        }

        if (jumpWindupActive)
        {
            jumpWindupTimer -= deltaTime;
            if (jumpWindupTimer <= 0f || !groundedBeforeMove)
            {
                jumpWindupActive = false;
                jumpWindupTimer = 0f;
                LaunchOwnerJump(effectiveGravity);
            }
        }

        if (groundedBeforeMove && !jumpInFlight && verticalSpeed < 0f)
            verticalSpeed = -2f;
        verticalSpeed += effectiveGravity * deltaTime;

        if (direction.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction),
                1f - Mathf.Exp(-rotationSpeed * deltaTime));

        float speed = (run ? runSpeed : walkSpeed) * (IsCarryingThief ? carrySpeedMultiplier : 1f);
        CollisionFlags flags = controller.Move((direction * speed + Vector3.up * verticalSpeed) * deltaTime);
        if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;

        bool groundedAfterMove = controller.isGrounded;
        if (groundedAfterMove)
        {
            if (jumpInFlight && verticalSpeed <= 0.05f)
            {
                jumpInFlight = false;
                jumpLandHoldTimer = direction.sqrMagnitude > 0.001f ? jumpLandHoldDuration * 0.6f : jumpLandHoldDuration;
            }
            airborneTimer = 0f;
        }
        else
        {
            airborneTimer += deltaTime;
        }

        isJumping = !IsCarryingThief && (jumpWindupActive || jumpInFlight || (!groundedAfterMove && airborneTimer > 0.10f) || jumpLandHoldTimer > 0f);
        float expectedAirtime = 2f * Mathf.Sqrt(2f * Mathf.Max(0.25f, jumpHeight) / Mathf.Abs(effectiveGravity));
        float totalJumpWindow = jumpTakeoffDelay + expectedAirtime + jumpLandHoldDuration;
        currentJumpAnimSpeed = Mathf.Clamp(ReferenceOwnerJumpClipDuration / Mathf.Max(0.3f, totalJumpWindow), 0.75f, 1.45f);

        Vector3 horizontalVelocity = controller.velocity;
        horizontalVelocity.y = 0f;
        bool moving = horizontalVelocity.sqrMagnitude > 0.01f;
        isWalk = moving && !run && !isJumping;
        isRun = moving && run && !isJumping;
        targetMoveBlend = (!moving || isJumping) ? 0f : (run ? 1f : 0.5f);
        targetCarryBlend = (IsCarryingThief && moving) ? 1f : 0f;
        animRig.ApplyStateBools(isJumping, isWalk, isRun, IsAttacking, IsCarryingThief, currentJumpAnimSpeed);
    }

    private void LaunchOwnerJump(float effectiveGravity)
    {
        jumpInFlight = true;
        airborneTimer = 0f;
        verticalSpeed = Mathf.Sqrt(Mathf.Max(0.1f, jumpHeight) * -2f * effectiveGravity);
    }

    public bool TryBasicAttack()
    {
        if (!player.CanMove || IsCarryingThief || Time.time < nextAttackTime) return false;

        nextAttackTime = Time.time + attackCooldown;
        attackVisualUntil = Time.time + 0.25f;
        animRig.TriggerAttack();

        ShowAttackSwingVisual();
        onBasicAttack.Invoke();

        GardenPlayer bestTarget = null;
        float bestDistSqr = attackRange * attackRange;
        Vector3 origin = transform.position + Vector3.up * 1f;
        LayerMask obstacleMask = navigationGrid != null ? navigationGrid.obstacleMask : (LayerMask)0;

        foreach (GardenPlayer candidate in GardenPlayer.ActivePlayers)
        {
            if (candidate == null || !candidate.CanBeTargetedBy(player)) continue;

            Vector3 toTarget = candidate.transform.position - transform.position;
            toTarget.y = 0f;
            float distSqr = toTarget.sqrMagnitude;
            if (distSqr > bestDistSqr) continue;

            if (distSqr > 0.01f && Vector3.Angle(transform.forward, toTarget) > attackArc * 0.5f)
                continue;

            Vector3 targetPos = candidate.transform.position + Vector3.up * 1f;
            if (obstacleMask.value != 0 && Physics.Linecast(origin, targetPos, obstacleMask, QueryTriggerInteraction.Ignore))
                continue;

            bestDistSqr = distSqr;
            bestTarget = candidate;
        }

        if (bestTarget != null)
        {
            bestTarget.TakeDamage(attackDamage, this);
            Debug.Log($"[gardenOwner] Đánh trúng {bestTarget.name} gây {attackDamage} sát thương! (HP còn: {bestTarget.Health:F0})", this);
        }

        return true;
    }

    public bool TryPickupKnockedOutThief(GardenPlayer specificTarget = null) =>
        carrySystem.TryPickup(this, player, specificTarget);

    public bool TryTieCarriedThiefToTree(Transform specificTree = null) =>
        carrySystem.TryTieToTree(this, player, animRig, specificTree);

    public bool TryFindNearestTieTree(Vector3 fromPosition, out Transform treeTransform, out Vector3 approachPosition) =>
        carrySystem.TryFindNearestTieTree(fromPosition, out treeTransform, out approachPosition);

    public void OnCarriedThiefEscaped(GardenPlayer thief, float stunDuration)
    {
        carrySystem.ClearIfMatches(thief);
        Stop();
        if (stunDuration > 0f && player != null)
            player.Stun(stunDuration);
    }

    public void DropCarriedThief(bool stunOwner, float stunDuration)
    {
        carrySystem.Clear();
        if (stunOwner && stunDuration > 0f && player != null)
            player.Stun(stunDuration);
    }

    public bool TryPlaceTrap() => skills.TryPlaceTrap(this, player, animRig, IsCarryingThief);
    public bool TryCallDog() => skills.TryCallDog(this, player, IsCarryingThief);
    public bool TryCommandDog(Vector3 worldPosition, bool showVisualPing = false) =>
        skills.TryCommandDog(this, worldPosition, showVisualPing);
    public bool TryThrowSlipper() =>
        skills.TryThrowSlipper(this, player, animRig, IsCarryingThief, hasAimTarget: false, Vector3.zero);
    public bool TryThrowSlipperAt(Vector3 targetWorldPosition) =>
        skills.TryThrowSlipper(this, player, animRig, IsCarryingThief, hasAimTarget: true, targetWorldPosition);

    private void ShowAttackSwingVisual()
    {
        if (!showDebugSwingVisual) return;
        if (attackSwingVisual == null)
        {
            attackSwingVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            attackSwingVisual.name = "BasicAttackSwingVisual";
            attackSwingVisual.transform.SetParent(transform, false);
            attackSwingVisual.transform.localScale = new Vector3(1.5f, 0.14f, 0.35f);
            Collider col = attackSwingVisual.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer rend = attackSwingVisual.GetComponent<Renderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (rend != null && shader != null)
            {
                Material mat = new Material(shader);
                mat.color = new Color(1f, 0.35f, 0.15f);
                rend.sharedMaterial = mat;
            }
        }
        attackSwingVisual.transform.localPosition = new Vector3(0f, 1.1f, attackRange * 0.55f);
        attackSwingVisual.transform.localRotation = Quaternion.Euler(0f, -35f, 0f);
        attackSwingVisual.SetActive(true);
    }

    private void UpdateAttackVisual()
    {
        if (attackSwingVisual == null) return;
        if (IsAttacking)
        {
            float t = 1f - Mathf.Clamp01((attackVisualUntil - Time.time) / 0.25f);
            attackSwingVisual.transform.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-45f, 45f, t), 0f);
        }
        else if (attackSwingVisual.activeSelf)
        {
            attackSwingVisual.SetActive(false);
        }
    }

    private void OnDisable()
    {
        skills.CancelPendingActions();
        isJumping = isWalk = isRun = false;
        verticalSpeed = 0f;
        if (attackSwingVisual != null) attackSwingVisual.SetActive(false);
        animRig.ApplyStateBools(isJumping, isWalk, isRun, IsAttacking, IsCarryingThief, currentJumpAnimSpeed);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.7f);
        Vector3 origin = transform.position + Vector3.up * 1f;
        Vector3 left = Quaternion.Euler(0f, -attackArc * 0.5f, 0f) * transform.forward;
        Vector3 right = Quaternion.Euler(0f, attackArc * 0.5f, 0f) * transform.forward;
        Gizmos.DrawRay(origin, left * attackRange);
        Gizmos.DrawRay(origin, right * attackRange);
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
