using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace OnlineGarden
{
/// <summary>
/// Networked Summoned Dog for Online Multiplayer (Photon Fusion).
/// Balanced combat & pursuit with an automatic Return-to-Owner leash so the dog never
/// chases a thief infinitely across the map, plus synced 2D locomotion Blend Tree animations.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public class GardenDog : NetworkBehaviour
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

    [Header("Owner Leash & Balance")]
    [Tooltip("Maximum distance the dog can stray from the Garden Owner before breaking off the chase and returning.")]
    [Min(4f)] public float maxDistanceFromOwner = 16f;
    [Tooltip("Distance from the Garden Owner where the returning dog stops and resumes readiness.")]
    [Min(1f)] public float returnStopDistance = 2.6f;
    [Tooltip("When idle with no target, trot back to stay near the Garden Owner if farther than this distance.")]
    [Min(1.5f)] public float followOwnerDistance = 4.5f;
    [Tooltip("Brief cooldown after giving up a chase before locking onto a thief again.")]
    [Min(0f)] public float reengageCooldown = 1.5f;

    [Header("Ping / Command Inspection")]
    [Tooltip("Distance from the pinged position considered arrived.")]
    [Min(0.4f)] public float pingArriveDistance = 1.4f;
    [Tooltip("How long the dog inspects the pinged spot before returning to normal behavior.")]
    [Min(0.5f)] public float pingInspectDuration = 2.5f;
    [Tooltip("Leash multiplier allowed while running to an owner-pinged inspection spot.")]
    [Min(1f)] public float pingLeashMultiplier = 1.75f;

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

    [Networked] private float NetAnimSpeed { get; set; }
    [Networked] private float NetAnimTurn { get; set; }
    [Networked] private int NetAttackSequence { get; set; }

    public GardenPlayer Target { get; private set; }
    public bool IsReturningToOwner => isReturningToOwner;
    public bool HasPingCommand => hasPingCommand;
    public Vector3 PingTargetPosition => pingTargetPosition;

    private readonly List<Vector3> path = new List<Vector3>();
    private readonly List<GardenPlayer> candidates = new List<GardenPlayer>();
    private CharacterController controller;
    private GardenPlayer owner;
    private AStarGrid grid;
    private int waypoint;
    private float nextRepathTime;
    private float nextReturnRepathTime;
    private float nextAttackTime;
    private float nextBarkTime;
    private float verticalSpeed;
    private float despawnAt;
    private bool initialized;
    private bool isReturningToOwner;
    private bool hasPingCommand;
    private Vector3 pingTargetPosition;
    private float pingArriveHoldUntil = -1f;
    private float nextPingRepathTime;
    private float reengageBlockedUntil = -999f;
    private float previousYaw;
    private float localAnimSpeed;
    private float localAnimTurn;
    private float attackAnimTimer;
    private int lastSeenAttackSequence;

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

    public override void Spawned()
    {
        animator = ResolveRigAnimator();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            CacheAnimatorParameters();
            CacheBiteRigBones();
        }

        lastSeenAttackSequence = NetAttackSequence;
        GameAudioManager.Play3D(GameSoundId.OwnerDogSummon, transform.position);
        nextBarkTime = Time.time + 0.6f;
        previousYaw = transform.eulerAngles.y;
    }

    public void Initialize(GardenPlayer source, AStarGrid navigationGrid)
    {
        owner = source;
        grid = navigationGrid;
        initialized = owner != null && grid != null;
        isReturningToOwner = false;
        hasPingCommand = false;
        pingArriveHoldUntil = -1f;
        nextPingRepathTime = 0f;
        reengageBlockedUntil = -999f;
        Target = null;
        path.Clear();
        waypoint = 0;
        previousYaw = transform.eulerAngles.y;

        if (owner != null)
            foreach (Collider sourceCollider in owner.GetComponentsInChildren<Collider>())
                Physics.IgnoreCollision(controller, sourceCollider);

        despawnAt = Time.time + lifetime;
        if (Object == null || !Object.IsValid)
            GameAudioManager.Play3D(GameSoundId.OwnerDogSummon, transform.position);
    }

    /// <summary>
    /// Commands the dog to run to a pinged world position and inspect it.
    /// If a thief is spotted along the way or at the spot, the dog will engage the thief.
    /// </summary>
    public void CommandGoTo(Vector3 worldPosition)
    {
        if (!initialized) return;

        Vector3 destination = worldPosition;
        if (grid != null && grid.isActiveAndEnabled &&
            grid.TryGetWalkablePosition(worldPosition, 3.5f, out Vector3 walkable))
        {
            destination = walkable;
        }

        pingTargetPosition = destination;
        hasPingCommand = true;
        pingArriveHoldUntil = -1f;
        isReturningToOwner = false;
        reengageBlockedUntil = -999f;
        Target = null;
        path.Clear();
        waypoint = 0;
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
        if (Object != null && Object.IsValid && !Object.HasStateAuthority) return;
        if (!initialized || !controller.enabled) return;

        if (Time.time >= despawnAt || owner == null || !owner.isActiveAndEnabled || !owner.IsAlive)
        {
            if (Object != null && Object.IsValid) Runner.Despawn(Object);
            else Destroy(gameObject);
            return;
        }

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 ownerPos = owner.transform.position;
        float distFromOwner = HorizontalDistance(transform.position, ownerPos);
        float effectiveLeash = hasPingCommand
            ? Mathf.Max(maxDistanceFromOwner * pingLeashMultiplier, HorizontalDistance(ownerPos, pingTargetPosition) + 3f)
            : maxDistanceFromOwner;

        // 1. Leash check: if dog chases too far away from the Garden Owner, turn back!
        if (!isReturningToOwner && distFromOwner > effectiveLeash)
        {
            hasPingCommand = false;
            pingArriveHoldUntil = -1f;
            BeginReturnToOwner();
        }

        if (isReturningToOwner)
        {
            float reengageDist = Mathf.Max(returnStopDistance, maxDistanceFromOwner * 0.55f);
            if (distFromOwner <= returnStopDistance)
            {
                isReturningToOwner = false;
                path.Clear();
                waypoint = 0;
            }
            else if (distFromOwner <= reengageDist && Time.time >= reengageBlockedUntil && Time.time >= nextRepathTime)
            {
                nextRepathTime = Time.time + repathInterval;
                FindReachableTarget();
                if (Target != null)
                    isReturningToOwner = false;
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

            if (Target != null)
            {
                // Spotted a thief while moving to / inspecting a pinged location -> engage thief!
                hasPingCommand = false;
                pingArriveHoldUntil = -1f;

                bool invalid = !IsValidChaseTarget(Target);
                bool outOfDetect = HorizontalDistance(Target.transform.position, transform.position) > detectionRadius * 1.15f;
                bool targetTooFarFromOwner = HorizontalDistance(Target.transform.position, ownerPos) > effectiveLeash + 2f;

                if (invalid || outOfDetect || targetTooFarFromOwner)
                {
                    if (targetTooFarFromOwner)
                        BeginReturnToOwner();
                    else
                    {
                        Target = null;
                        path.Clear();
                        waypoint = 0;
                    }
                }
            }
        }

        // 2. Compute desired movement vector
        bool canAttack = !isReturningToOwner && Target != null && InAttackRange();
        Vector3 desiredMove = Vector3.zero;

        if (isReturningToOwner)
        {
            float returnSpeed = moveSpeed * returnSpeedMultiplier;
            desiredMove = ComputePathMoveToward(ownerPos, returnSpeed, dt, ref nextReturnRepathTime, 0.45f, 0.35f);
        }
        else if (Target != null && !canAttack)
        {
            desiredMove = FollowCurrentPath(moveSpeed, dt, 0.18f);
            if (desiredMove.sqrMagnitude < 0.00001f)
            {
                Vector3 direct = Target.transform.position - transform.position;
                direct.y = 0f;
                if (direct.sqrMagnitude > attackRange * attackRange * 0.6f)
                    desiredMove = Vector3.ClampMagnitude(direct, moveSpeed * dt);
            }
        }
        else if (Target == null && hasPingCommand)
        {
            float distToPing = HorizontalDistance(transform.position, pingTargetPosition);
            if (distToPing > pingArriveDistance && pingArriveHoldUntil < 0f)
            {
                desiredMove = ComputePathMoveToward(pingTargetPosition, moveSpeed, dt, ref nextPingRepathTime, 0.5f, 0.35f);
            }
            else
            {
                if (pingArriveHoldUntil < 0f)
                {
                    pingArriveHoldUntil = Time.time + pingInspectDuration;
                    path.Clear();
                    waypoint = 0;
                }
                else if (Time.time >= pingArriveHoldUntil)
                {
                    hasPingCommand = false;
                    pingArriveHoldUntil = -1f;
                }
            }
        }
        else if (Target == null && distFromOwner > followOwnerDistance)
        {
            float followSpeed = moveSpeed * walkSpeedMultiplier;
            desiredMove = ComputePathMoveToward(ownerPos, followSpeed, dt, ref nextReturnRepathTime, 0.6f, 0.4f);
        }

        // 3. Smooth rotation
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

        // 4. Move with CharacterController + gravity
        if (controller.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += Mathf.Min(-0.01f, gravity) * dt;
        Vector3 oldPosition = transform.position;

        controller.Move(desiredMove + Vector3.up * (verticalSpeed * dt));

        // 5. Compute smooth locomotion parameters & sync over Fusion
        Vector3 moved = transform.position - oldPosition;
        moved.y = 0f;
        float actualSpeed = moved.magnitude / dt;
        float normalizedSpeed = moveSpeed > 0.01f ? Mathf.Clamp01(actualSpeed / moveSpeed) : 0f;
        if (actualSpeed < 0.08f) normalizedSpeed = 0f;

        float currentYaw = transform.eulerAngles.y;
        float yawDelta = Mathf.DeltaAngle(previousYaw, currentYaw);
        previousYaw = currentYaw;
        float normalizedTurn = normalizedSpeed > 0.08f
            ? Mathf.Clamp((yawDelta / dt) / Mathf.Max(30f, maxTurnRateDegrees), -1f, 1f)
            : 0f;

        localAnimSpeed = normalizedSpeed;
        localAnimTurn = normalizedTurn;

        if (Object != null && Object.IsValid && Object.HasStateAuthority)
        {
            NetAnimSpeed = normalizedSpeed;
            NetAnimTurn = normalizedTurn;
        }
        else
        {
            ApplyAnimatorLocomotion(localAnimSpeed, localAnimTurn, dt);
        }

        // 6. Bark & Bite combat
        bool isChasing = !isReturningToOwner && Target != null && !canAttack && normalizedSpeed > 0.45f;
        if (isChasing && Time.time >= nextBarkTime)
        {
            nextBarkTime = Time.time + Random.Range(2.4f, 4.2f);
            GameAudioManager.Play3D(GameSoundId.OwnerDogBark, transform.position);
        }

        if (canAttack && Time.time >= nextAttackTime)
        {
            nextAttackTime = Time.time + attackCooldown;
            attackAnimTimer = Mathf.Max(0.15f, attackAnimDuration);
            GameAudioManager.Play3D(GameSoundId.OwnerDogBite, transform.position);
            GameAudioManager.Play3D(GameSoundId.OwnerDogBark, transform.position, 0.7f);
            nextBarkTime = Time.time + 1.6f;
            Target.TakeOwnerDamage(damage, owner);

            if (Object != null && Object.IsValid && Object.HasStateAuthority)
            {
                NetAttackSequence++;
                lastSeenAttackSequence = NetAttackSequence;
            }
        }
    }

    public override void Render()
    {
        if (Object == null || !Object.IsValid) return;
        float spd = Object.HasStateAuthority ? localAnimSpeed : NetAnimSpeed;
        float trn = Object.HasStateAuthority ? localAnimTurn : NetAnimTurn;
        ApplyAnimatorLocomotion(spd, trn, Time.deltaTime);

        if (NetAttackSequence != lastSeenAttackSequence)
        {
            lastSeenAttackSequence = NetAttackSequence;
            attackAnimTimer = Mathf.Max(0.15f, attackAnimDuration);
            GameAudioManager.Play3D(GameSoundId.OwnerDogBite, transform.position);
            GameAudioManager.Play3D(GameSoundId.OwnerDogBark, transform.position, 0.7f);
        }
    }

    private void LateUpdate()
    {
        if (attackAnimTimer > 0f)
            attackAnimTimer = Mathf.Max(0f, attackAnimTimer - Time.deltaTime);

        if (visualRoot == null || !hasVisualRootBase) return;

        if (attackAnimTimer <= 0f)
        {
            visualRoot.localPosition = visualRootBaseLocalPos;
            visualRoot.localRotation = visualRootBaseLocalRot;
            return;
        }

        float dur = Mathf.Max(0.15f, attackAnimDuration);
        float p = 1f - Mathf.Clamp01(attackAnimTimer / dur);

        float lungeZ, hopY, bodyPitch, jawOpenDeg, headPitchDeg;
        if (p < 0.24f)
        {
            float s = Mathf.SmoothStep(0f, 1f, p / 0.24f);
            lungeZ = Mathf.Lerp(0f, -0.10f, s);
            hopY = Mathf.Lerp(0f, -0.04f, s);
            bodyPitch = Mathf.Lerp(0f, 7f, s);
            jawOpenDeg = Mathf.Lerp(0f, 38f, s);
            headPitchDeg = Mathf.Lerp(0f, -12f, s);
        }
        else if (p < 0.56f)
        {
            float t = (p - 0.24f) / 0.32f;
            lungeZ = Mathf.Lerp(-0.10f, 0.44f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 1.35f)));
            hopY = Mathf.Sin(t * Mathf.PI) * 0.13f;
            bodyPitch = Mathf.Lerp(7f, -10f, Mathf.SmoothStep(0f, 1f, t));
            jawOpenDeg = Mathf.Lerp(38f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 1.8f)));
            headPitchDeg = Mathf.Lerp(-12f, 16f, Mathf.SmoothStep(0f, 1f, t));
        }
        else
        {
            float s = Mathf.SmoothStep(0f, 1f, (p - 0.56f) / 0.44f);
            lungeZ = Mathf.Lerp(0.44f, 0f, s);
            hopY = 0f;
            bodyPitch = Mathf.Lerp(-10f, 0f, s);
            jawOpenDeg = 0f;
            headPitchDeg = Mathf.Lerp(16f, 0f, s);
        }

        visualRoot.localPosition = visualRootBaseLocalPos + new Vector3(0f, hopY, lungeZ);
        visualRoot.localRotation = visualRootBaseLocalRot * Quaternion.Euler(bodyPitch, 0f, 0f);
        if (neckBone != null) neckBone.localRotation *= Quaternion.Euler(headPitchDeg * 0.45f, 0f, 0f);
        if (headBone != null) headBone.localRotation *= Quaternion.Euler(headPitchDeg * 0.55f, 0f, 0f);
        if (jawBone != null && jawOpenDeg > 0.1f) jawBone.localRotation *= Quaternion.Euler(jawOpenDeg, 0f, 0f);
    }

    private void BeginReturnToOwner()
    {
        isReturningToOwner = true;
        Target = null;
        path.Clear();
        waypoint = 0;
        nextReturnRepathTime = 0f;
        reengageBlockedUntil = Time.time + reengageCooldown;
        GameAudioManager.Play3D(GameSoundId.OwnerDogBark, transform.position, 0.7f);
    }

    private void ApplyAnimatorLocomotion(float normalizedSpeed, float normalizedTurn, float dt)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        float safeDt = Mathf.Max(dt, 0.0001f);

        if (hasSpeedParam)
            animator.SetFloat(SpeedHash, normalizedSpeed, speedDampTime, safeDt);
        if (hasTurnParam)
            animator.SetFloat(TurnHash, normalizedTurn, turnDampTime, safeDt);
        if (hasIsRunningParam)
            animator.SetBool(IsRunningHash, normalizedSpeed >= 0.62f);
        if (hasIsWalkingParam)
            animator.SetBool(IsWalkingHash, normalizedSpeed >= 0.08f && normalizedSpeed < 0.62f);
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

    private bool IsValidChaseTarget(GardenPlayer candidate)
    {
        if (candidate == null || !candidate.CanBeTargetedBy(owner)) return false;
        if (Object != null && Object.IsValid && candidate.Runner != Runner) return false;

        NetworkPlayerController npc = candidate.GetComponent<NetworkPlayerController>();
        if (npc != null)
        {
            if (!npc.IsThief || npc.IsDead || npc.IsCaptured || npc.IsDowned || npc.IsBeingCarried || npc.IsOnTreeForHUD || npc.IsClimbingForHUD)
                return false;
        }
        return true;
    }

    private void FindReachableTarget()
    {
        candidates.Clear();
        Vector3 ownerPos = owner != null ? owner.transform.position : transform.position;
        float allowedLeash = hasPingCommand
            ? Mathf.Max(maxDistanceFromOwner * pingLeashMultiplier, HorizontalDistance(ownerPos, pingTargetPosition) + 3f)
            : maxDistanceFromOwner;

        foreach (GardenPlayer candidate in GardenPlayer.ActivePlayers)
        {
            if (!IsValidChaseTarget(candidate)) continue;
            if (HorizontalDistance(candidate.transform.position, ownerPos) > allowedLeash)
                continue;
            if ((candidate.transform.position - transform.position).sqrMagnitude <= detectionRadius * detectionRadius)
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
}
}
