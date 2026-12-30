using UnityEngine;

/// <summary>
/// Coordinator for Summoned Dogs (called by Garden Owner) and Persistent Roaming Guard Dogs.
/// Delegates pathing to <see cref="DogPathNavigator"/>, target selection to <see cref="DogTargetSelector"/>,
/// and Blend Tree + procedural bite animation to <see cref="DogVisualAnimator"/>.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public class GardenDog : MonoBehaviour
{
    [Header("Movement & Pursuit")]
    [Min(0f)] public float moveSpeed = 4.8f;
    [Range(0.35f, 1f)] public float walkSpeedMultiplier = 0.58f;
    [Range(0.5f, 1.1f)] public float returnSpeedMultiplier = 0.85f;
    [Min(0f)] public float detectionRadius = 16f;
    [Min(0.1f)] public float repathInterval = 0.45f;
    [Min(0.1f)] public float lifetime = 22f;
    [Min(0f)] public float rotationSpeed = 10f;
    public float gravity = -25f;

    [Header("Owner Leash & Balance (Summoned Dog)")]
    [Tooltip("Maximum distance a summoned dog can stray from the Garden Owner before breaking off the chase and returning.")]
    [Min(4f)] public float maxDistanceFromOwner = 16f;
    [Tooltip("Distance from the Garden Owner where a returning dog resumes normal readiness.")]
    [Min(1f)] public float returnStopDistance = 2.6f;
    [Tooltip("When idle with no target, follow the owner if farther than this distance.")]
    [Min(1.5f)] public float followOwnerDistance = 4.5f;
    [Tooltip("Brief cooldown after breaking off a chase before locking onto a thief again (prevents leash edge jitter).")]
    [Min(0f)] public float reengageCooldown = 1.5f;

    [Header("Ping / Command Inspection")]
    [Tooltip("Distance from the commanded position considered arrived.")]
    [Min(0.4f)] public float pingArriveDistance = 1.4f;
    [Tooltip("How long the dog inspects the commanded spot before resuming normal behavior.")]
    [Min(0.5f)] public float pingInspectDuration = 2.5f;
    [Tooltip("Leash multiplier allowed while running to an owner-commanded inspection spot.")]
    [Min(1f)] public float pingLeashMultiplier = 1.75f;

    [Header("Guard Patrol (Persistent Level Dogs)")]
    [Tooltip("If true, dog never despawns and patrols waypoints when idle.")]
    public bool persistentGuard;
    public Vector3[] patrolPoints = new Vector3[0];
    [Tooltip("Maximum distance a persistent guard dog will chase away from its patrol anchor before returning.")]
    [Min(6f)] public float patrolLeashRadius = 22f;

    [Header("Combat (Balanced)")]
    [Min(0.1f)] public float attackRange = 1.6f;
    [Min(0.2f)] public float attackCooldown = 1.8f;
    [Min(0f)] public float damage = 12f;
    [Min(0.15f)] public float attackAnimDuration = 0.42f;

    [Header("Animation")]
    [SerializeField] private Animator animator;
    [Min(0.02f)] public float speedDampTime = 0.12f;
    [Min(0.02f)] public float turnDampTime = 0.14f;
    [Min(30f)] public float maxTurnRateDegrees = 150f;

    public GardenPlayer Target { get; private set; }
    public bool IsReturningToOwner => isReturningToOwner;
    public bool HasPingCommand => hasPingCommand;
    public Vector3 PingTargetPosition => pingTargetPosition;

    private readonly DogPathNavigator navigator = new DogPathNavigator();
    private readonly DogTargetSelector targetSelector = new DogTargetSelector();
    private readonly DogVisualAnimator visualAnimator = new DogVisualAnimator();

    private CharacterController controller;
    private GardenPlayer owner;
    private float nextRepathTime;
    private float nextAttackTime;
    private float nextBarkTime;
    private float verticalSpeed;
    private bool initialized;
    private int patrolIndex;
    private float nextPatrolRepathTime;
    private float nextReturnRepathTime;
    private bool isReturningToOwner;
    private bool hasPingCommand;
    private Vector3 pingTargetPosition;
    private float pingArriveHoldUntil = -1f;
    private float nextPingRepathTime;
    private float reengageBlockedUntil = -999f;
    private Vector3 guardHomePosition;
    private float previousYaw;
    private float nextSightAlertTime;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.minMoveDistance = 0f;

        visualAnimator.Bind(transform, animator);
        animator = visualAnimator.Animator;
        previousYaw = transform.eulerAngles.y;
        guardHomePosition = transform.position;
    }

    public void Initialize(GardenPlayer source, AStarGrid navigationGrid)
    {
        owner = source;
        navigator.SetGrid(navigationGrid);
        initialized = owner != null && navigationGrid != null;
        isReturningToOwner = false;
        hasPingCommand = false;
        pingArriveHoldUntil = -1f;
        nextPingRepathTime = 0f;
        reengageBlockedUntil = -999f;
        Target = null;
        previousYaw = transform.eulerAngles.y;
        guardHomePosition = (patrolPoints != null && patrolPoints.Length > 0) ? patrolPoints[0] : transform.position;

        visualAnimator.Bind(transform, animator);
        animator = visualAnimator.Animator;

        if (owner != null)
            foreach (Collider sourceCollider in owner.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(controller, sourceCollider);

        if (!persistentGuard && lifetime > 0f)
            Destroy(gameObject, lifetime);
    }

    /// <summary>
    /// Commands the dog to run to a world position (from Player middle-click ping or OwnerAI random search)
    /// and inspect it. If a thief is spotted along the way, the dog immediately switches to chasing the thief.
    /// </summary>
    public void CommandGoTo(Vector3 worldPosition)
    {
        if (!initialized) return;

        Vector3 destination = navigator.TrySnapWalkable(worldPosition, 3.5f, out Vector3 walkable)
            ? walkable
            : worldPosition;

        pingTargetPosition = destination;
        hasPingCommand = true;
        pingArriveHoldUntil = -1f;
        isReturningToOwner = false;
        reengageBlockedUntil = -999f;
        Target = null;
        navigator.ClearPath();
        nextPingRepathTime = 0f;

        GameAudioManager.Play3D(GameSoundId.OwnerDogBark, transform.position, 0.85f);
    }

    public void ClearPingCommand()
    {
        hasPingCommand = false;
        pingArriveHoldUntil = -1f;
    }

    private void Update()
    {
        if (!initialized || !controller.enabled) return;

        if (owner == null || !owner.isActiveAndEnabled || !owner.IsAlive)
        {
            Destroy(gameObject);
            return;
        }

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 anchorPos = GetLeashAnchorPosition();
        float distFromAnchor = DogPathNavigator.HorizontalDistance(transform.position, anchorPos);
        float activeLeashRadius = GetActiveLeashRadius(anchorPos);

        UpdateTargetAndLeash(anchorPos, distFromAnchor, activeLeashRadius);

        bool canAttack = !isReturningToOwner && Target != null &&
            targetSelector.IsInAttackRange(transform.position, Target, attackRange, navigator.Grid);
        Vector3 desiredMove = ComputeDesiredMove(anchorPos, distFromAnchor, canAttack, dt);

        ApplyRotationAndMotion(desiredMove, canAttack, dt, out float normalizedSpeed);
        TickCombatAndBark(canAttack, normalizedSpeed);
    }

    private void LateUpdate()
    {
        visualAnimator.ApplyLateUpdateBitePose();
    }

    private void UpdateTargetAndLeash(Vector3 anchorPos, float distFromAnchor, float activeLeashRadius)
    {
        if (!isReturningToOwner && distFromAnchor > activeLeashRadius)
        {
            ClearPingCommand();
            BeginReturnToAnchor();
        }

        if (isReturningToOwner)
        {
            float reengageDist = Mathf.Max(returnStopDistance, activeLeashRadius * 0.55f);
            if (distFromAnchor <= returnStopDistance)
            {
                isReturningToOwner = false;
                navigator.ClearPath();
            }
            else if (distFromAnchor <= reengageDist && Time.time >= reengageBlockedUntil && Time.time >= nextRepathTime)
            {
                nextRepathTime = Time.time + repathInterval;
                Target = targetSelector.FindReachableTarget(
                    transform.position, anchorPos, owner, navigator, detectionRadius, activeLeashRadius);
                if (Target != null)
                    isReturningToOwner = false;
            }
            return;
        }

        if (!navigator.HasGrid)
        {
            Target = null;
            navigator.ClearPath();
        }
        else if (Time.time >= nextRepathTime && Time.time >= reengageBlockedUntil)
        {
            Target = targetSelector.FindReachableTarget(
                transform.position, anchorPos, owner, navigator, detectionRadius, activeLeashRadius);
            nextRepathTime = Time.time + repathInterval;
        }

        if (Target == null) return;

        ClearPingCommand();
        bool targetInvalid = !Target.CanBeTargetedBy(owner) || targetSelector.IsTargetSafeOnTree(Target, transform.position.y);
        bool outOfDetect = DogPathNavigator.HorizontalDistance(Target.transform.position, transform.position) > detectionRadius * 1.15f;
        bool targetTooFarFromAnchor = DogPathNavigator.HorizontalDistance(Target.transform.position, anchorPos) > activeLeashRadius + 2f;

        if (targetInvalid || outOfDetect || targetTooFarFromAnchor)
        {
            if (targetTooFarFromAnchor && !persistentGuard && !targetSelector.IsTargetSafeOnTree(Target, transform.position.y))
            {
                BeginReturnToAnchor();
            }
            else
            {
                Target = null;
                navigator.ClearPath();
            }
        }
    }

    private Vector3 ComputeDesiredMove(Vector3 anchorPos, float distFromAnchor, bool canAttack, float dt)
    {
        if (isReturningToOwner)
        {
            return navigator.ComputeMoveToward(
                transform.position, anchorPos, moveSpeed * returnSpeedMultiplier, dt, ref nextReturnRepathTime, 0.45f, 0.35f);
        }

        if (Target != null && !canAttack)
        {
            Vector3 step = navigator.FollowCurrentPath(transform.position, moveSpeed, dt, 0.18f);
            if (step.sqrMagnitude < 0.00001f)
            {
                Vector3 direct = Target.transform.position - transform.position;
                direct.y = 0f;
                if (direct.sqrMagnitude > attackRange * attackRange * 0.6f)
                    step = Vector3.ClampMagnitude(direct, moveSpeed * dt);
            }
            return step;
        }

        if (Target != null) return Vector3.zero;

        if (hasPingCommand)
        {
            float distToPing = DogPathNavigator.HorizontalDistance(transform.position, pingTargetPosition);
            if (distToPing > pingArriveDistance && pingArriveHoldUntil < 0f)
            {
                return navigator.ComputeMoveToward(
                    transform.position, pingTargetPosition, moveSpeed, dt, ref nextPingRepathTime, 0.5f, 0.35f);
            }

            if (pingArriveHoldUntil < 0f)
            {
                pingArriveHoldUntil = Time.time + pingInspectDuration;
                navigator.ClearPath();
            }
            else if (Time.time >= pingArriveHoldUntil)
            {
                ClearPingCommand();
            }
            return Vector3.zero;
        }

        if (persistentGuard && patrolPoints != null && patrolPoints.Length > 0 && navigator.HasGrid)
        {
            Vector3 goal = patrolPoints[patrolIndex % patrolPoints.Length];
            if (DogPathNavigator.HorizontalDistance(goal, transform.position) < 2.0f)
            {
                patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                goal = patrolPoints[patrolIndex];
                guardHomePosition = goal;
                navigator.ClearPath();
                nextPatrolRepathTime = 0f;
            }
            return navigator.ComputeMoveToward(
                transform.position, goal, moveSpeed * walkSpeedMultiplier, dt, ref nextPatrolRepathTime, 2.2f, 0.45f);
        }

        if (!persistentGuard && distFromAnchor > followOwnerDistance)
        {
            return navigator.ComputeMoveToward(
                transform.position, owner.transform.position, moveSpeed * walkSpeedMultiplier, dt, ref nextReturnRepathTime, 0.6f, 0.4f);
        }

        return Vector3.zero;
    }

    private void ApplyRotationAndMotion(Vector3 desiredMove, bool canAttack, float dt, out float normalizedSpeed)
    {
        Vector3 lookDir = desiredMove;
        if (lookDir.sqrMagnitude < 0.00001f && canAttack && Target != null)
        {
            lookDir = Target.transform.position - transform.position;
            lookDir.y = 0f;
        }
        if (lookDir.sqrMagnitude > 0.00001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-rotationSpeed * dt));
        }

        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += Mathf.Min(-0.01f, gravity) * dt;
        Vector3 oldPosition = transform.position;

        controller.Move(desiredMove + Vector3.up * (verticalSpeed * dt));

        Vector3 moved = transform.position - oldPosition;
        moved.y = 0f;
        float actualSpeed = moved.magnitude / dt;
        normalizedSpeed = moveSpeed > 0.01f ? Mathf.Clamp01(actualSpeed / moveSpeed) : 0f;
        if (actualSpeed < 0.08f) normalizedSpeed = 0f;

        float currentYaw = transform.eulerAngles.y;
        float yawDelta = Mathf.DeltaAngle(previousYaw, currentYaw);
        previousYaw = currentYaw;
        float normalizedTurn = normalizedSpeed > 0.08f
            ? Mathf.Clamp((yawDelta / dt) / Mathf.Max(30f, maxTurnRateDegrees), -1f, 1f)
            : 0f;

        visualAnimator.TickLocomotion(normalizedSpeed, normalizedTurn, speedDampTime, turnDampTime, dt);
    }

    private void TickCombatAndBark(bool canAttack, float normalizedSpeed)
    {
        bool isChasing = !isReturningToOwner && Target != null && !canAttack && normalizedSpeed > 0.45f;
        if (isChasing && Time.time >= nextBarkTime)
        {
            nextBarkTime = Time.time + Random.Range(2.4f, 4.2f);
            GameAudioManager.Play3D(GameSoundId.OwnerDogBark, transform.position);
            if (Time.time >= nextSightAlertTime)
            {
                nextSightAlertTime = Time.time + 2.2f;
                AlertOwnerOfThief(Target);
            }
        }

        if (canAttack && Time.time >= nextAttackTime)
        {
            nextAttackTime = Time.time + attackCooldown;
            visualAnimator.TriggerBite(attackAnimDuration);
            GameAudioManager.Play3D(GameSoundId.OwnerDogBite, transform.position);
            GameAudioManager.Play3D(GameSoundId.OwnerDogBark, transform.position, 1f);
            nextBarkTime = Time.time + 1.6f;
            Target.TakeDamage(damage);
            AlertOwnerOfThief(Target);
        }
    }

    private void AlertOwnerOfThief(GardenPlayer thief)
    {
        if (thief == null) return;
        Vector3 thiefPos = thief.transform.position;

        if (owner != null)
        {
            var perception = owner.GetComponent<GardenOwnerAI.OwnerPerception>();
            if (perception != null)
                perception.ReportExternalSighting(thief, thiefPos);
        }
        else if (persistentGuard)
        {
            foreach (var perception in FindObjectsByType<GardenOwnerAI.OwnerPerception>(FindObjectsSortMode.None))
            {
                if (perception != null && perception.isActiveAndEnabled)
                    perception.ReportExternalSighting(thief, thiefPos);
            }
        }
    }

    private void BeginReturnToAnchor()
    {
        isReturningToOwner = true;
        Target = null;
        navigator.ClearPath();
        nextReturnRepathTime = 0f;
        reengageBlockedUntil = Time.time + reengageCooldown;
        if (!persistentGuard)
        {
            GameAudioManager.Play3D(GameSoundId.OwnerDogBark, transform.position, 0.7f);
            Debug.Log("[GardenDog] Chạy quá xa chủ vườn — chó tự động quay về bên cạnh chủ!", this);
        }
    }

    private Vector3 GetLeashAnchorPosition()
    {
        return (!persistentGuard && owner != null) ? owner.transform.position : guardHomePosition;
    }

    private float GetActiveLeashRadius(Vector3 anchorPos)
    {
        float baseLeash = persistentGuard ? patrolLeashRadius : maxDistanceFromOwner;
        return hasPingCommand
            ? Mathf.Max(baseLeash * pingLeashMultiplier, DogPathNavigator.HorizontalDistance(anchorPos, pingTargetPosition) + 3f)
            : baseLeash;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.65f, 0.15f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
        Gizmos.color = new Color(0.25f, 0.85f, 1f, 0.45f);
        Vector3 anchor = Application.isPlaying ? GetLeashAnchorPosition() : transform.position;
        Gizmos.DrawWireSphere(anchor, persistentGuard ? patrolLeashRadius : maxDistanceFromOwner);
    }
}
