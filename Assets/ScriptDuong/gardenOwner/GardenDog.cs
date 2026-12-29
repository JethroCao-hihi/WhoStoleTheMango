using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controls both Summoned Dogs (called by the Garden Owner via E) and Persistent Roaming Guard Dogs.
/// Features:
/// - Balanced pursuit & combat stats (fair attack cooldown, chase speed, and owner leash).
/// - Automatic Return-to-Owner when a summoned dog chases a thief too far away from the Garden Owner,
///   preventing infinite cross-map chases.
/// - Smooth 2D locomotion animation driving (Speed + Turn) for Idle, Walk, Run, and Lean Left/Right.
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

    private readonly List<Vector3> path = new List<Vector3>();
    private readonly List<GardenPlayer> candidates = new List<GardenPlayer>();
    private CharacterController controller;
    private GardenPlayer owner;
    private AStarGrid grid;
    private int waypoint;
    private float nextRepathTime;
    private float nextAttackTime;
    private float nextBarkTime;
    private float verticalSpeed;
    private bool initialized;
    private int patrolIndex;
    private float nextPatrolRepathTime;
    private float nextReturnRepathTime;
    private bool isReturningToOwner;
    private float reengageBlockedUntil = -999f;
    private Vector3 guardHomePosition;
    private float previousYaw;
    private float attackAnimTimer;
    private float nextSightAlertTime;

    // Visual & skeletal references for procedural Lunge + Bite animation
    private Transform visualRoot;
    private Vector3 visualRootBaseLocalPos;
    private Quaternion visualRootBaseLocalRot;
    private bool hasVisualRootBase;
    private Transform neckBone;
    private Transform headBone;
    private Transform jawBone;

    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int TurnHash = Animator.StringToHash("Turn");
    private static readonly int IsRunningHash = Animator.StringToHash("isRunning");
    private static readonly int IsWalkingHash = Animator.StringToHash("isWalking");

    private bool hasSpeedParam;
    private bool hasTurnParam;
    private bool hasIsRunningParam;
    private bool hasIsWalkingParam;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        controller.minMoveDistance = 0f;

        animator = ResolveRigAnimator();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            CacheAnimatorParameters();
            CacheBiteRigBones();
        }

        previousYaw = transform.eulerAngles.y;
        guardHomePosition = transform.position;
    }

    private void CacheBiteRigBones()
    {
        if (animator != null && animator.transform != transform)
        {
            visualRoot = animator.transform;
            if (!hasVisualRootBase)
            {
                visualRootBaseLocalPos = visualRoot.localPosition;
                visualRootBaseLocalRot = visualRoot.localRotation;
                hasVisualRootBase = true;
            }
        }

        Transform searchRoot = animator != null ? animator.transform : transform;
        foreach (Transform t in searchRoot.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (jawBone == null && n == "DEF-jaw") jawBone = t;
            else if (headBone == null && n == "DEF-spine.011") headBone = t;
            else if (neckBone == null && n == "DEF-spine.010") neckBone = t;
        }
    }

    private Animator ResolveRigAnimator()
    {
        // Prefer the Animator located directly on the SK_GermanShepherd_01 rig root (parent of "Group")
        // because RSG_DogsPack clips bind bone paths as "Group/Rig_1 type/...".
        Animator[] all = GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Animator a = all[i];
            if (a != null && a.transform.Find("Group") != null)
                return a;
        }
        if (animator != null) return animator;
        return all.Length > 0 ? all[0] : null;
    }

    private void CacheAnimatorParameters()
    {
        hasSpeedParam = false;
        hasTurnParam = false;
        hasIsRunningParam = false;
        hasIsWalkingParam = false;

        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.nameHash == SpeedHash && p.type == AnimatorControllerParameterType.Float) hasSpeedParam = true;
            else if (p.nameHash == TurnHash && p.type == AnimatorControllerParameterType.Float) hasTurnParam = true;
            else if (p.nameHash == IsRunningHash && p.type == AnimatorControllerParameterType.Bool) hasIsRunningParam = true;
            else if (p.nameHash == IsWalkingHash && p.type == AnimatorControllerParameterType.Bool) hasIsWalkingParam = true;
        }
    }

    public void Initialize(GardenPlayer source, AStarGrid navigationGrid)
    {
        owner = source;
        grid = navigationGrid;
        initialized = owner != null && grid != null;
        isReturningToOwner = false;
        reengageBlockedUntil = -999f;
        Target = null;
        path.Clear();
        waypoint = 0;
        previousYaw = transform.eulerAngles.y;
        guardHomePosition = (patrolPoints != null && patrolPoints.Length > 0) ? patrolPoints[0] : transform.position;

        animator = ResolveRigAnimator();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            CacheAnimatorParameters();
            CacheBiteRigBones();
        }

        // The summoner should never block their own dog.
        if (owner != null)
            foreach (Collider sourceCollider in owner.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(controller, sourceCollider);

        if (!persistentGuard && lifetime > 0f)
            Destroy(gameObject, lifetime);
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
        float distFromAnchor = HorizontalDistance(transform.position, GetLeashAnchorPosition());
        float activeLeashRadius = persistentGuard ? patrolLeashRadius : maxDistanceFromOwner;

        // 1. Leash check: if dog ran too far from the owner (or patrol anchor), break off chase and return!
        if (!isReturningToOwner && distFromAnchor > activeLeashRadius)
        {
            BeginReturnToAnchor();
        }

        if (isReturningToOwner)
        {
            float reengageDist = Mathf.Max(returnStopDistance, activeLeashRadius * 0.55f);
            if (distFromAnchor <= returnStopDistance ||
                (distFromAnchor <= reengageDist && Time.time >= reengageBlockedUntil))
            {
                if (distFromAnchor <= returnStopDistance)
                {
                    isReturningToOwner = false;
                    path.Clear();
                    waypoint = 0;
                }
                else if (Time.time >= nextRepathTime)
                {
                    // Close enough to owner again — allow re-engaging if a thief is nearby within leash
                    nextRepathTime = Time.time + repathInterval;
                    FindReachableTarget();
                    if (Target != null)
                        isReturningToOwner = false;
                }
            }
        }
        else
        {
            if (grid == null || !grid.isActiveAndEnabled)
            {
                Target = null;
                path.Clear();
            }
            else if (Time.time >= nextRepathTime && Time.time >= reengageBlockedUntil)
            {
                FindReachableTarget();
                nextRepathTime = Time.time + repathInterval;
            }

            // Drop target immediately if invalid, thief climbed a tree, out of detection range, or escaped beyond leash
            if (Target != null)
            {
                bool targetInvalid = !Target.CanBeTargetedBy(owner) || IsTargetSafeOnTree(Target);
                bool outOfDetect = HorizontalDistance(Target.transform.position, transform.position) > detectionRadius * 1.15f;
                bool targetTooFarFromAnchor = HorizontalDistance(Target.transform.position, GetLeashAnchorPosition()) > activeLeashRadius + 2f;

                if (targetInvalid || outOfDetect || targetTooFarFromAnchor)
                {
                    if (targetTooFarFromAnchor && !persistentGuard && !IsTargetSafeOnTree(Target))
                        BeginReturnToAnchor();
                    else
                    {
                        Target = null;
                        path.Clear();
                        waypoint = 0;
                    }
                }
            }
        }

        // 2. Compute desired movement vector for current behavior
        bool canAttack = !isReturningToOwner && Target != null && InAttackRange();
        Vector3 desiredMove = Vector3.zero;
        float desiredMoveSpeed = moveSpeed;

        if (isReturningToOwner)
        {
            desiredMoveSpeed = moveSpeed * returnSpeedMultiplier;
            desiredMove = ComputePathMoveToward(GetLeashAnchorPosition(), desiredMoveSpeed, dt, ref nextReturnRepathTime, 0.45f, 0.35f);
        }
        else if (Target != null && !canAttack)
        {
            desiredMoveSpeed = moveSpeed;
            desiredMove = FollowCurrentPath(desiredMoveSpeed, dt, 0.18f);
            // Smooth fallback if A* path ended slightly short of the thief
            if (desiredMove.sqrMagnitude < 0.00001f)
            {
                Vector3 direct = Target.transform.position - transform.position;
                direct.y = 0f;
                if (direct.sqrMagnitude > attackRange * attackRange * 0.6f)
                    desiredMove = Vector3.ClampMagnitude(direct, desiredMoveSpeed * dt);
            }
        }
        else if (Target == null)
        {
            if (persistentGuard && patrolPoints != null && patrolPoints.Length > 0 && grid != null && grid.isActiveAndEnabled)
            {
                desiredMoveSpeed = moveSpeed * walkSpeedMultiplier;
                Vector3 goal = patrolPoints[patrolIndex % patrolPoints.Length];
                if (HorizontalDistance(goal, transform.position) < 2.0f)
                {
                    patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                    goal = patrolPoints[patrolIndex];
                    guardHomePosition = goal;
                    path.Clear();
                    nextPatrolRepathTime = 0f;
                }
                desiredMove = ComputePathMoveToward(goal, desiredMoveSpeed, dt, ref nextPatrolRepathTime, 2.2f, 0.45f);
            }
            else if (!persistentGuard && distFromAnchor > followOwnerDistance)
            {
                // Summoned dog stays near the gardener when idle instead of standing stranded far away
                desiredMoveSpeed = moveSpeed * walkSpeedMultiplier;
                desiredMove = ComputePathMoveToward(owner.transform.position, desiredMoveSpeed, dt, ref nextReturnRepathTime, 0.6f, 0.4f);
            }
        }

        // 3. Smooth rotation (face movement direction, or face target when biting)
        Vector3 lookDir = desiredMove;
        if (lookDir.sqrMagnitude < 0.00001f && canAttack && Target != null)
        {
            lookDir = Target.transform.position - transform.position;
            lookDir.y = 0f;
        }
        if (lookDir.sqrMagnitude > 0.00001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot,
                1f - Mathf.Exp(-rotationSpeed * dt));
        }

        // 4. Apply CharacterController motion + gravity
        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += Mathf.Min(-0.01f, gravity) * dt;
        Vector3 oldPosition = transform.position;

        controller.Move(desiredMove + Vector3.up * (verticalSpeed * dt));

        // 5. Drive smooth 2D Blend Tree animation (Speed + Turn) from actual ground displacement & yaw rate
        Vector3 moved = transform.position - oldPosition;
        moved.y = 0f;
        float actualSpeed = moved.magnitude / dt;
        float normalizedSpeed = moveSpeed > 0.01f ? Mathf.Clamp01(actualSpeed / moveSpeed) : 0f;
        if (actualSpeed < 0.08f) normalizedSpeed = 0f;

        float currentYaw = transform.eulerAngles.y;
        float yawDelta = Mathf.DeltaAngle(previousYaw, currentYaw);
        previousYaw = currentYaw;
        float yawRate = yawDelta / dt;
        float normalizedTurn = normalizedSpeed > 0.08f
            ? Mathf.Clamp(yawRate / Mathf.Max(30f, maxTurnRateDegrees), -1f, 1f)
            : 0f;

        UpdateAnimatorLocomotion(normalizedSpeed, normalizedTurn, dt);

        // 6. Bark, Bite combat & Alert Owner by barking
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
            attackAnimTimer = Mathf.Max(0.15f, attackAnimDuration);
            GameAudioManager.Play3D(GameSoundId.OwnerDogBite, transform.position);
            // Bark loudly on bite so the Garden Owner hears where the thief is and heads over
            GameAudioManager.Play3D(GameSoundId.OwnerDogBark, transform.position, 1f);
            nextBarkTime = Time.time + 1.6f;
            Target.TakeDamage(damage);
            AlertOwnerOfThief(Target);
        }

        if (attackAnimTimer > 0f)
            attackAnimTimer = Mathf.Max(0f, attackAnimTimer - dt);
    }

    private void LateUpdate()
    {
        if (visualRoot == null || !hasVisualRootBase) return;

        if (attackAnimTimer <= 0f)
        {
            visualRoot.localPosition = visualRootBaseLocalPos;
            visualRoot.localRotation = visualRootBaseLocalRot;
            return;
        }

        float dur = Mathf.Max(0.15f, attackAnimDuration);
        float p = 1f - Mathf.Clamp01(attackAnimTimer / dur); // 0 -> 1 over bite cycle

        float lungeZ;
        float hopY;
        float bodyPitch;
        float jawOpenDeg;
        float headPitchDeg;

        if (p < 0.24f)
        {
            // Phase 1: Quick crouch coil & open jaws wide
            float s = Mathf.SmoothStep(0f, 1f, p / 0.24f);
            lungeZ = Mathf.Lerp(0f, -0.10f, s);
            hopY = Mathf.Lerp(0f, -0.04f, s);
            bodyPitch = Mathf.Lerp(0f, 7f, s);
            jawOpenDeg = Mathf.Lerp(0f, 38f, s);
            headPitchDeg = Mathf.Lerp(0f, -12f, s);
        }
        else if (p < 0.56f)
        {
            // Phase 2: Explosive forward lunge & jaw snap!
            float t = (p - 0.24f) / 0.32f;
            float snap = Mathf.Sin(t * Mathf.PI);
            lungeZ = Mathf.Lerp(-0.10f, 0.44f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 1.35f)));
            hopY = snap * 0.13f;
            bodyPitch = Mathf.Lerp(7f, -10f, Mathf.SmoothStep(0f, 1f, t));
            jawOpenDeg = Mathf.Lerp(38f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 1.8f)));
            headPitchDeg = Mathf.Lerp(-12f, 16f, Mathf.SmoothStep(0f, 1f, t));
        }
        else
        {
            // Phase 3: Recoil smoothly back to neutral stance
            float s = Mathf.SmoothStep(0f, 1f, (p - 0.56f) / 0.44f);
            lungeZ = Mathf.Lerp(0.44f, 0f, s);
            hopY = 0f;
            bodyPitch = Mathf.Lerp(-10f, 0f, s);
            jawOpenDeg = 0f;
            headPitchDeg = Mathf.Lerp(16f, 0f, s);
        }

        visualRoot.localPosition = visualRootBaseLocalPos + new Vector3(0f, hopY, lungeZ);
        visualRoot.localRotation = visualRootBaseLocalRot * Quaternion.Euler(bodyPitch, 0f, 0f);

        if (neckBone != null)
            neckBone.localRotation *= Quaternion.Euler(headPitchDeg * 0.45f, 0f, 0f);
        if (headBone != null)
            headBone.localRotation *= Quaternion.Euler(headPitchDeg * 0.55f, 0f, 0f);
        if (jawBone != null && jawOpenDeg > 0.1f)
            jawBone.localRotation *= Quaternion.Euler(jawOpenDeg, 0f, 0f);
    }

    private void AlertOwnerOfThief(GardenPlayer thief)
    {
        if (thief == null) return;
        Vector3 thiefPos = thief.transform.position;

        // Report sighting to Owner AI so it hears the dog's bark and runs straight to assist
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

    private bool IsTargetSafeOnTree(GardenPlayer candidate)
    {
        if (candidate == null) return false;

        var thiefCtrl = candidate.GetComponent<ThiefPlayer.ThiefPlayerController>();
        if (thiefCtrl != null && (thiefCtrl.IsPerchedInTree || thiefCtrl.IsClimbing))
            return true;

        var thiefClimber = candidate.GetComponent<MangoThiefAI.ThiefClimber>();
        if (thiefClimber != null && thiefClimber.ControlsMovement)
            return true;

        // Fallback vertical clearance check (thief climbed well above the dog's reach)
        if (candidate.transform.position.y - transform.position.y > 1.8f)
            return true;

        return false;
    }

    private void BeginReturnToAnchor()
    {
        isReturningToOwner = true;
        Target = null;
        path.Clear();
        waypoint = 0;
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
        if (!persistentGuard && owner != null)
            return owner.transform.position;
        return guardHomePosition;
    }

    private Vector3 ComputePathMoveToward(
        Vector3 destination,
        float speed,
        float dt,
        ref float nextRepath,
        float repathDelay,
        float waypointReach)
    {
        if (grid != null && grid.isActiveAndEnabled)
        {
            if (path.Count == 0 || waypoint >= path.Count || Time.time >= nextRepath)
            {
                if (grid.TryFindPath(transform.position, destination, path))
                    waypoint = path.Count > 1 ? 1 : 0;
                else
                    path.Clear();
                nextRepath = Time.time + repathDelay;
            }

            Vector3 step = FollowCurrentPath(speed, dt, waypointReach);
            if (step.sqrMagnitude > 0.00001f)
                return step;
        }

        // Direct movement fallback if A* grid cannot reach exact owner/patrol spot
        Vector3 direct = destination - transform.position;
        direct.y = 0f;
        if (direct.sqrMagnitude <= waypointReach * waypointReach)
            return Vector3.zero;
        return Vector3.ClampMagnitude(direct, speed * dt);
    }

    private Vector3 FollowCurrentPath(float speed, float dt, float waypointReach)
    {
        float reachSqr = waypointReach * waypointReach;
        while (waypoint < path.Count)
        {
            Vector3 offset = path[waypoint] - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > reachSqr) break;
            waypoint++;
        }

        if (waypoint < path.Count)
        {
            Vector3 delta = path[waypoint] - transform.position;
            delta.y = 0f;
            return Vector3.ClampMagnitude(delta, speed * dt);
        }

        return Vector3.zero;
    }

    private void UpdateAnimatorLocomotion(float normalizedSpeed, float normalizedTurn, float dt)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;

        if (hasSpeedParam)
            animator.SetFloat(SpeedHash, normalizedSpeed, speedDampTime, dt);
        if (hasTurnParam)
            animator.SetFloat(TurnHash, normalizedTurn, turnDampTime, dt);
        if (hasIsRunningParam)
            animator.SetBool(IsRunningHash, normalizedSpeed >= 0.62f);
        if (hasIsWalkingParam)
            animator.SetBool(IsWalkingHash, normalizedSpeed >= 0.08f && normalizedSpeed < 0.62f);
    }

    private void FindReachableTarget()
    {
        candidates.Clear();
        Vector3 anchor = GetLeashAnchorPosition();
        float activeLeash = persistentGuard ? patrolLeashRadius : maxDistanceFromOwner;

        foreach (GardenPlayer candidate in GardenPlayer.ActivePlayers)
        {
            if (candidate == null || !candidate.CanBeTargetedBy(owner)) continue;

            // Do not chase targets already outside our leash boundary or safely up in a tree
            if (HorizontalDistance(candidate.transform.position, anchor) > activeLeash)
                continue;
            if (IsTargetSafeOnTree(candidate))
                continue;

            var thiefCtrl = candidate.GetComponent<ThiefPlayer.ThiefPlayerController>();
            float sqrDist = (candidate.transform.position - transform.position).sqrMagnitude;
            if (thiefCtrl != null && thiefCtrl.IsHiddenInBush && sqrDist > 4f)
                continue;

            float effectiveRadius = (thiefCtrl != null && thiefCtrl.IsCrouching) ? detectionRadius * 0.65f : detectionRadius;
            if (sqrDist <= effectiveRadius * effectiveRadius)
                candidates.Add(candidate);
        }

        candidates.Sort((a, b) => (a.transform.position - transform.position).sqrMagnitude
            .CompareTo((b.transform.position - transform.position).sqrMagnitude));

        Target = null;
        path.Clear();
        waypoint = 0;

        foreach (GardenPlayer candidate in candidates)
        {
            if (!grid.TryFindPath(transform.position, candidate.transform.position, path)) continue;
            Target = candidate;
            waypoint = path.Count > 1 ? 1 : 0;
            break;
        }
    }

    private bool InAttackRange()
    {
        if (Target == null) return false;
        if ((Target.transform.position - transform.position).sqrMagnitude > attackRange * attackRange) return false;
        return !Physics.Linecast(transform.position + Vector3.up * 0.5f,
            Target.transform.position + Vector3.up * 0.5f, grid.obstacleMask, QueryTriggerInteraction.Ignore);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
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
