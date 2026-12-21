using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using MangoThiefAI;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController), typeof(GardenPlayer))]
public class gardenOwner : MonoBehaviour
{
    [Header("Movement")]
    public bool readKeyboardInput = true;
    public Transform movementCamera;
    [Min(0f)] public float walkSpeed = 3f;
    [Min(0f)] public float runSpeed = 6f;
    [Min(0f)] public float jumpHeight = 1.5f;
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
    public UnityEvent onBasicAttack = new UnityEvent();

    [Header("Capture & Tie to Tree (G)")]
    [Min(0.5f)] public float pickupRange = 2.5f;
    [Min(0.5f)] public float tieToTreeRange = 3.2f;
    [Range(0.2f, 1f)] public float carrySpeedMultiplier = 0.78f;
    [Min(0.2f)] public float tieDistanceFromTrunk = 0.9f;
    public Transform carryPoint;

    [Header("Skills: Q / E / R")]
    public GardenTrap trapPrefab;
    public GardenDog dogPrefab;
    public SlipperProjectile slipperPrefab;
    public AStarGrid navigationGrid;
    public Transform throwPoint;
    public LayerMask groundMask = ~0;
    [Min(0f)] public float placementDistance = 1.5f;
    [Min(0f)] public float trapCooldown = 5f;
    [Min(0f)] public float dogCooldown = 15f;
    [Min(0f)] public float slipperCooldown = 1f;
    [Min(0f)] public float throwSpeed = 18f;
    public float throwUpSpeed = 3f;

    public GardenPlayer Player => player;
    public float AttackCooldownRemaining => Mathf.Max(0f, nextAttackTime - Time.time);
    public float TrapCooldownRemaining => Mathf.Max(0f, nextTrapTime - Time.time);
    public float DogCooldownRemaining => Mathf.Max(0f, nextDogTime - Time.time);
    public float SlipperCooldownRemaining => Mathf.Max(0f, nextSlipperTime - Time.time);
    public bool IsAttacking => Time.time < attackVisualUntil;
    public GardenPlayer CarriedThief { get; private set; }
    public bool IsCarryingThief => CarriedThief != null;
    public bool IsStunned => player != null && player.IsStunned;

    private CharacterController controller;
    private GardenPlayer player;
    private GardenDog activeDog;
    private float verticalSpeed;
    private float nextAttackTime;
    private float attackVisualUntil;
    private float nextTrapTime;
    private float nextDogTime;
    private float nextSlipperTime;
    private bool hasAttackTrigger;
    private bool hasAttackBool;
    private GameObject attackSwingVisual;
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int IsAttackHash = Animator.StringToHash("isAttack");
    private static readonly int IsCarryingHash = Animator.StringToHash("isCarrying");
    private static readonly int PlaceTrapHash = Animator.StringToHash("PlaceTrap");
    private static readonly int TieThiefHash = Animator.StringToHash("TieThief");
    private bool hasCarryingBool;
    private bool hasPlaceTrapTrigger;
    private bool hasTieThiefTrigger;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.minMoveDistance = 0f;
        player = GetComponent<GardenPlayer>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            CacheAnimatorParameters();
        }
        if (movementCamera == null && Camera.main != null) movementCamera = Camera.main.transform;
    }

    private void CacheAnimatorParameters()
    {
        hasAttackTrigger = false;
        hasAttackBool = false;
        hasCarryingBool = false;
        hasPlaceTrapTrigger = false;
        hasTieThiefTrigger = false;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.nameHash == AttackHash && param.type == AnimatorControllerParameterType.Trigger)
                hasAttackTrigger = true;
            if (param.nameHash == IsAttackHash && param.type == AnimatorControllerParameterType.Bool)
                hasAttackBool = true;
            if (param.nameHash == IsCarryingHash && param.type == AnimatorControllerParameterType.Bool)
                hasCarryingBool = true;
            if (param.nameHash == PlaceTrapHash && param.type == AnimatorControllerParameterType.Trigger)
                hasPlaceTrapTrigger = true;
            if (param.nameHash == TieThiefHash && param.type == AnimatorControllerParameterType.Trigger)
                hasTieThiefTrigger = true;
        }
    }

    private void Update()
    {
        UpdateAttackVisual();

        // External controllers can call Move and the Try... methods instead.
        if (!readKeyboardInput) return;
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

        // Basic attack: Left Click or F
        bool attackPressed = keyboard.fKey.wasPressedThisFrame
            || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        if (attackPressed) TryBasicAttack();

        // Grab knocked-out thief or tie carried thief to a nearby tree: G
        if (keyboard.gKey.wasPressedThisFrame)
        {
            if (IsCarryingThief) TryTieCarriedThiefToTree();
            else TryPickupKnockedOutThief();
        }

        if (keyboard.qKey.wasPressedThisFrame) TryPlaceTrap();
        if (keyboard.eKey.wasPressedThisFrame) TryCallDog();
        if (keyboard.rKey.wasPressedThisFrame) TryThrowSlipper();
    }

    private void LateUpdate()
    {
        if (CarriedThief == null) return;

        if (!CarriedThief.IsCarried || CarriedThief.Carrier != this)
        {
            CarriedThief = null;
            return;
        }

        Vector3 holdPos = carryPoint != null
            ? carryPoint.position
            : transform.position + transform.forward * 0.75f + Vector3.up * 1.05f;

        CarriedThief.transform.position = holdPos;
        // Rest the carried thief horizontally across the owner's arms/shoulder
        CarriedThief.transform.rotation = transform.rotation * Quaternion.Euler(0f, 90f, 80f);
    }

    /// <summary>
    /// Moves the garden owner in world space coordinates. Useful for AI controllers.
    /// Converts worldDirection to camera-relative input before calling Move.
    /// </summary>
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

    /// <summary>
    /// Stops all movement and resets walking/running animations.
    /// Safe to call at any time (including OnDisable or before CharacterController is active).
    /// </summary>
    public void Stop()
    {
        verticalSpeed = 0f;
        isWalk = false;
        isRun = false;
        UpdateAnimator();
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

        bool grounded = controller.isGrounded;
        if (grounded && verticalSpeed < 0f) verticalSpeed = -2f;
        float effectiveGravity = Mathf.Min(-0.01f, gravity);
        if (grounded && jump && player.CanMove && !IsCarryingThief)
            verticalSpeed = Mathf.Sqrt(jumpHeight * -2f * effectiveGravity);
        verticalSpeed += effectiveGravity * deltaTime;

        if (direction.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction),
                1f - Mathf.Exp(-rotationSpeed * deltaTime));

        float speed = (run ? runSpeed : walkSpeed) * (IsCarryingThief ? carrySpeedMultiplier : 1f);
        CollisionFlags flags = controller.Move((direction * speed
            + Vector3.up * verticalSpeed) * deltaTime);
        if ((flags & CollisionFlags.Above) != 0 && verticalSpeed > 0f) verticalSpeed = 0f;
        isJumping = !controller.isGrounded;
        Vector3 horizontalVelocity = controller.velocity;
        horizontalVelocity.y = 0f;
        bool moving = horizontalVelocity.sqrMagnitude > 0.01f;
        isWalk = moving && !run && !isJumping;
        isRun = moving && run && !isJumping;
        UpdateAnimator();
    }

    private void UpdateAnimator()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        animator.SetBool("isJumping", isJumping);
        animator.SetBool("isWalk", isWalk);
        animator.SetBool("isRun", isRun);
        if (hasAttackBool) animator.SetBool(IsAttackHash, IsAttacking);
        if (hasCarryingBool) animator.SetBool(IsCarryingHash, IsCarryingThief);
    }

    /// <summary>
    /// Performs a melee basic attack in front of the owner with a cooldown.
    /// Damages and can knock out thieves within attackRange and attackArc.
    /// </summary>
    public bool TryBasicAttack()
    {
        if (!player.CanMove || IsCarryingThief || Time.time < nextAttackTime) return false;

        nextAttackTime = Time.time + attackCooldown;
        attackVisualUntil = Time.time + 0.25f;

        if (animator != null && animator.runtimeAnimatorController != null && hasAttackTrigger)
            animator.SetTrigger(AttackHash);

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

    /// <summary>Picks up a nearby knocked-out thief so the owner can carry them to a tree.</summary>
    public bool TryPickupKnockedOutThief(GardenPlayer specificTarget = null)
    {
        if (!player.CanMove || IsCarryingThief) return false;

        GardenPlayer chosen = null;
        if (specificTarget != null)
        {
            if (specificTarget.CanBeCapturedBy(player)
                && Vector3.Distance(transform.position, specificTarget.transform.position) <= pickupRange)
            {
                chosen = specificTarget;
            }
        }
        else
        {
            float bestDist = pickupRange;
            foreach (GardenPlayer candidate in GardenPlayer.ActivePlayers)
            {
                if (candidate == null || !candidate.CanBeCapturedBy(player)) continue;
                float dist = Vector3.Distance(transform.position, candidate.transform.position);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    chosen = candidate;
                }
            }
        }

        if (chosen == null) return false;
        if (!chosen.BeginCarry(this)) return false;

        CarriedThief = chosen;
        return true;
    }

    /// <summary>Ties the currently carried thief to the nearest valid tree within tieToTreeRange.</summary>
    public bool TryTieCarriedThiefToTree(Transform specificTree = null)
    {
        if (!player.CanMove || !IsCarryingThief) return false;

        Transform treeTransform = specificTree;
        if (treeTransform != null)
        {
            if (Vector3.Distance(transform.position, treeTransform.position) > tieToTreeRange)
                return false;
        }
        else
        {
            if (!TryFindNearestTieTree(transform.position, out treeTransform, out _))
                return false;
            if (Vector3.Distance(transform.position, treeTransform.position) > tieToTreeRange)
                return false;
        }

        Vector3 outDir = transform.position - treeTransform.position;
        outDir.y = 0f;
        if (outDir.sqrMagnitude < 0.001f) outDir = Vector3.forward;
        outDir.Normalize();

        Vector3 tiePosition = treeTransform.position + outDir * tieDistanceFromTrunk;
        if (Physics.Raycast(tiePosition + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 5f, groundMask, QueryTriggerInteraction.Ignore))
        {
            tiePosition.y = hit.point.y;
        }
        else
        {
            tiePosition.y = transform.position.y;
        }

        GardenPlayer thief = CarriedThief;
        if (!thief.TieToTree(treeTransform, tiePosition, outDir)) return false;

        if (animator != null && animator.runtimeAnimatorController != null && hasTieThiefTrigger)
            animator.SetTrigger(TieThiefHash);

        CarriedThief = null;
        return true;
    }

    /// <summary>Finds the nearest MangoTree or ClimbableTree that can be used to tie a thief.</summary>
    public bool TryFindNearestTieTree(Vector3 fromPosition, out Transform treeTransform, out Vector3 approachPosition)
    {
        treeTransform = null;
        approachPosition = fromPosition;
        float bestDistSqr = float.PositiveInfinity;

        foreach (MangoThiefAI.MangoTree tree in MangoThiefAI.MangoTree.ActiveTrees)
        {
            if (tree == null || !tree.isActiveAndEnabled) continue;
            float distSqr = (tree.transform.position - fromPosition).sqrMagnitude;
            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                treeTransform = tree.transform;
                approachPosition = tree.HarvestPosition;
            }
        }

        foreach (ClimbableTree tree in ClimbableTree.ActiveTrees)
        {
            if (tree == null || !tree.isActiveAndEnabled) continue;
            float distSqr = (tree.transform.position - fromPosition).sqrMagnitude;
            if (distSqr < bestDistSqr)
            {
                bestDistSqr = distSqr;
                treeTransform = tree.transform;
                approachPosition = tree.climbStartPoint != null ? tree.climbStartPoint.position : tree.transform.position;
            }
        }

        return treeTransform != null;
    }

    /// <summary>Called when the carried thief wakes up/breaks free from the owner.</summary>
    public void OnCarriedThiefEscaped(GardenPlayer thief, float stunDuration)
    {
        if (CarriedThief == thief) CarriedThief = null;
        Stop();
        if (stunDuration > 0f && player != null)
        {
            player.Stun(stunDuration);
        }
    }

    /// <summary>Drops the currently carried thief without tying them.</summary>
    public void DropCarriedThief(bool stunOwner, float stunDuration)
    {
        if (CarriedThief != null) CarriedThief = null;
        if (stunOwner && stunDuration > 0f && player != null)
            player.Stun(stunDuration);
    }

    public bool TryPlaceTrap()
    {
        if (!player.CanMove || IsCarryingThief || trapPrefab == null || Time.time < nextTrapTime) return false;
        Vector3 origin = transform.position + transform.forward * placementDistance + Vector3.up * 2f;
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 5f, groundMask,
            QueryTriggerInteraction.Ignore)) return false;
        GardenTrap trap = Instantiate(trapPrefab, hit.point + hit.normal * 0.03f,
            Quaternion.FromToRotation(Vector3.up, hit.normal) * transform.rotation);
        trap.Initialize(player);
        nextTrapTime = Time.time + trapCooldown;
        if (animator != null && animator.runtimeAnimatorController != null && hasPlaceTrapTrigger)
            animator.SetTrigger(PlaceTrapHash);
        return true;
    }

    public bool TryCallDog()
    {
        if (!player.CanMove || IsCarryingThief || dogPrefab == null || activeDog != null || Time.time < nextDogTime)
            return false;
        if (navigationGrid == null) navigationGrid = FindFirstObjectByType<AStarGrid>();
        if (navigationGrid == null || !navigationGrid.isActiveAndEnabled) return false;
        Vector3 requestedPosition = transform.position + transform.forward * placementDistance;
        if (!navigationGrid.TryGetWalkablePosition(requestedPosition, 2f, out Vector3 spawn)) return false;
        activeDog = Instantiate(dogPrefab, spawn + Vector3.up * 0.05f, transform.rotation);
        activeDog.Initialize(player, navigationGrid);
        nextDogTime = Time.time + dogCooldown;
        return true;
    }

    public bool TryThrowSlipper()
    {
        if (!player.CanMove || IsCarryingThief || slipperPrefab == null || Time.time < nextSlipperTime) return false;
        Vector3 origin = throwPoint != null ? throwPoint.position : transform.position + Vector3.up * 1.3f;
        SlipperProjectile slipper = Instantiate(slipperPrefab, origin, transform.rotation);
        slipper.Initialize(player, transform.forward * throwSpeed + Vector3.up * throwUpSpeed);
        nextSlipperTime = Time.time + slipperCooldown;
        if (animator != null && animator.runtimeAnimatorController != null && hasAttackTrigger)
            animator.SetTrigger(AttackHash);
        return true;
    }

    private void ShowAttackSwingVisual()
    {
        if (attackSwingVisual == null)
        {
            attackSwingVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            attackSwingVisual.name = "BasicAttackSwingVisual";
            attackSwingVisual.transform.SetParent(transform, false);
            attackSwingVisual.transform.localScale = new Vector3(1.5f, 0.14f, 0.35f);
            Collider col = attackSwingVisual.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer rend = attackSwingVisual.GetComponent<Renderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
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
        isJumping = isWalk = isRun = false;
        verticalSpeed = 0f;
        if (attackSwingVisual != null) attackSwingVisual.SetActive(false);
        UpdateAnimator();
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
