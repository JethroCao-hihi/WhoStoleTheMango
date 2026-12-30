using System.Collections.Generic;
using UnityEngine;
using MangoThiefAI;

namespace GardenOwnerAI
{
    /// <summary>
    /// Master FSM controller for the Garden Owner AI.
    /// Manages Patrol, Chase, Investigate, and Attack states.
    /// Drives gardenOwner component with readKeyboardInput = false.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(gardenOwner), typeof(CharacterController), typeof(GardenPlayer))]
    public sealed class OwnerAI : MonoBehaviour
    {
        [Header("Patrol Settings")]
        [Tooltip("Custom waypoints for patrol. If empty, automatically patrols around mango trees!")]
        public Transform[] patrolWaypoints = new Transform[0];
        public bool loopPatrol = true;
        [Min(0.5f)] public float idleDuration = 2f;
        [Min(10f)] public float lookTurnSpeed = 90f;

        [Header("Combat & Chase Settings")]
        [Min(0.1f)] public float chaseRepathInterval = 0.4f;
        [Min(1f)] public float slipperMaxRange = 14f;
        [Min(1f)] public float slipperMinRange = 3f;
        [Min(1f)] public float dogSummonRange = 20f;
        [Min(0.5f)] public float trapPlaceDistance = 2.5f;

        [Header("Investigation Settings")]
        [Min(1f)] public float investigateDuration = 4f;

        [Header("Dog Command Settings")]
        [Tooltip("Interval (seconds) between AI random inspection commands sent to an idle summoned dog.")]
        [Min(2f)] public float dogRandomCommandInterval = 5.5f;
        [Min(3f)] public float dogRandomSearchMinRadius = 5f;
        [Min(5f)] public float dogRandomSearchMaxRadius = 15f;

        [Header("Debug")]
        public bool logStateChanges = true;
        public bool drawGizmos = true;

        public gardenOwner Owner { get; private set; }
        public GardenPlayer Player { get; private set; }
        public OwnerPerception Perception { get; private set; }
        public OwnerMotor Motor { get; private set; }
        public GardenPlayer CaptureTarget { get; internal set; }
        public OwnerStateId CurrentState => currentState != null ? currentState.Id : OwnerStateId.Idle;

        private readonly Dictionary<OwnerStateId, OwnerState> states = new Dictionary<OwnerStateId, OwnerState>();
        private OwnerState currentState;
        private int currentWaypointIndex;
        private float nextDogCommandTime;
        private bool wasDogActiveForAI;

        private T Ensure<T>() where T : Component
        {
            T comp = GetComponent<T>();
            return comp != null ? comp : gameObject.AddComponent<T>();
        }

        private void Awake()
        {
            InitializeComponents();
        }

        private void InitializeComponents()
        {
            if (Owner == null) Owner = GetComponent<gardenOwner>();
            if (Player == null) Player = GetComponent<GardenPlayer>();
            if (Perception == null) Perception = Ensure<OwnerPerception>();
            if (Motor == null) Motor = Ensure<OwnerMotor>();

            if (states.Count == 0)
            {
                Register(new OwnerIdleState(this));
                Register(new OwnerPatrolState(this));
                Register(new OwnerChaseState(this));
                Register(new OwnerInvestigateState(this));
                Register(new OwnerAttackState(this));
                Register(new OwnerReturnToPatrolState(this));
                Register(new OwnerCaptureThiefState(this));
                Register(new OwnerCarryToTreeState(this));
                Register(new OwnerStunnedState(this));
            }
        }

        private void Register(OwnerState state) => states.Add(state.Id, state);

        private void OnEnable()
        {
            InitializeComponents();

            // Crucial: disable keyboard input on gardenOwner so AI has full control
            if (Owner != null)
            {
                Owner.readKeyboardInput = false;
            }

            currentWaypointIndex = 0;
            EnterState(OwnerStateId.Idle);
        }

        private void OnDisable()
        {
            currentState?.Exit();
            currentState = null;
            if (Motor != null) Motor.Stop();
        }

        private void Update()
        {
            if (Player == null || !Player.IsAlive || !Owner.isActiveAndEnabled)
            {
                currentState?.Exit();
                currentState = null;
                Motor.Stop();
                return;
            }

            Perception.Tick();

            // Priority 1: Stunned (e.g., thief broke free / woke up)
            if (Player.IsStunned)
            {
                if (CurrentState != OwnerStateId.Stunned)
                    EnterState(OwnerStateId.Stunned);
                Motor.Stop();
                currentState?.Tick(Time.deltaTime);
                return;
            }

            // Priority 2: Carrying a thief -> take them to the nearest tree
            if (Owner.IsCarryingThief && CurrentState != OwnerStateId.CarryToTree)
            {
                EnterState(OwnerStateId.CarryToTree);
            }
            // Priority 3: Spotted a knocked-out thief on the ground -> go pick them up
            else if (!Owner.IsCarryingThief && Perception.KnockedOutThief != null
                && CurrentState != OwnerStateId.CaptureThief)
            {
                CaptureTarget = Perception.KnockedOutThief;
                EnterState(OwnerStateId.CaptureThief);
            }

            if (Player.CanMove)
            {
                currentState?.Tick(Time.deltaTime);
                Motor.Tick(Time.deltaTime, Player.CanMove);
            }
            else
            {
                Motor.Stop();
            }

            TickAIDogCommand();
        }

        private void TickAIDogCommand()
        {
            if (Owner == null) return;

            bool hasDog = Owner.HasActiveDog;
            if (!hasDog)
            {
                wasDogActiveForAI = false;
                return;
            }

            GardenDog dog = Owner.ActiveDog;
            if (dog == null) return;

            // Right after summoning, wait briefly before issuing the first random inspect command if dog has no target
            if (!wasDogActiveForAI)
            {
                wasDogActiveForAI = true;
                nextDogCommandTime = Time.time + 0.6f;
            }

            // Only command the dog when it is not actively chasing a thief and not already moving to an inspection point
            if (dog.Target != null || dog.HasPingCommand || Time.time < nextDogCommandTime)
                return;

            if (TryPickRandomDogInspectPoint(out Vector3 inspectPos))
            {
                Owner.TryCommandDog(inspectPos, showVisualPing: false);
                nextDogCommandTime = Time.time + dogRandomCommandInterval;
            }
            else
            {
                nextDogCommandTime = Time.time + 1.5f;
            }
        }

        private bool TryPickRandomDogInspectPoint(out Vector3 result)
        {
            result = transform.position;
            AStarGrid grid = Owner.navigationGrid != null ? Owner.navigationGrid : FindFirstObjectByType<AStarGrid>();

            float minR = Mathf.Max(2f, dogRandomSearchMinRadius);
            float maxR = Mathf.Max(minR + 1f, dogRandomSearchMaxRadius);

            // Try random points around the Owner first
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float radius = Random.Range(minR, maxR);
                Vector3 candidate = transform.position + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

                if (grid != null && grid.isActiveAndEnabled)
                {
                    if (grid.TryGetWalkablePosition(candidate, 3f, out Vector3 walkable))
                    {
                        result = walkable;
                        return true;
                    }
                }
                else
                {
                    result = candidate;
                    return true;
                }
            }

            // Fallback: pick a random mango tree in the orchard
            List<MangoThiefAI.MangoTree> trees = new List<MangoThiefAI.MangoTree>(MangoThiefAI.MangoTree.ActiveTrees);
            if (trees.Count > 0)
            {
                Vector3 treePos = trees[Random.Range(0, trees.Count)].HarvestPosition;
                if (grid != null && grid.isActiveAndEnabled &&
                    grid.TryGetWalkablePosition(treePos, 3f, out Vector3 walkableTree))
                {
                    result = walkableTree;
                    return true;
                }
                result = treePos;
                return true;
            }

            return false;
        }

        public void EnterState(OwnerStateId id)
        {
            if (!states.TryGetValue(id, out OwnerState next) || currentState == next) return;

            currentState?.Exit();
            Motor.Stop();
            currentState = next;
            currentState.Enter();

            if (id == OwnerStateId.Chase)
            {
                GameAudioManager.Play3D(GameSoundId.OwnerAlertSpot, transform.position);
                GameAudioManager.PlayMusic(GameSoundId.BgmGameplayChase, 0.7f);
            }
            else if (id == OwnerStateId.Patrol || id == OwnerStateId.Idle)
            {
                GameAudioManager.PlayMusic(GameSoundId.BgmGameplayStealth, 1.2f);
            }

            if (logStateChanges)
            {
                Debug.Log($"[GardenOwnerAI] State: {id}", this);
            }
        }

        public bool Navigate(Vector3 destination, bool run)
        {
            return Motor.TrySetDestination(destination, run);
        }

        public void ReturnToIdle()
        {
            EnterState(OwnerStateId.Idle);
        }

        /// <summary>
        /// Gets the next patrol point: uses custom waypoints if set, otherwise visits active mango trees.
        /// </summary>
        public bool GetNextPatrolPoint(out Vector3 destination)
        {
            destination = transform.position;

            // 1. If designer provided custom waypoints, use them
            if (patrolWaypoints != null && patrolWaypoints.Length > 0)
            {
                if (currentWaypointIndex >= patrolWaypoints.Length)
                {
                    if (!loopPatrol) return false;
                    currentWaypointIndex = 0;
                }

                Transform wp = patrolWaypoints[currentWaypointIndex++];
                if (wp != null)
                {
                    destination = wp.position;
                    return true;
                }
            }

            // 2. Otherwise dynamically patrol around mango trees
            List<MangoThiefAI.MangoTree> trees = new List<MangoThiefAI.MangoTree>(MangoThiefAI.MangoTree.ActiveTrees);
            if (trees.Count > 0)
            {
                currentWaypointIndex = (currentWaypointIndex + 1) % trees.Count;
                destination = trees[currentWaypointIndex].HarvestPosition;
                return true;
            }

            return false;
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos || patrolWaypoints == null) return;

            Gizmos.color = Color.cyan;
            foreach (Transform wp in patrolWaypoints)
            {
                if (wp != null)
                    Gizmos.DrawWireSphere(wp.position, 0.4f);
            }
        }
    }
}
