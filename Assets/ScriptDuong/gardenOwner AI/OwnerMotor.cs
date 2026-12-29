using System.Collections.Generic;
using UnityEngine;

namespace GardenOwnerAI
{
    public enum OwnerMoveStatus { None, Moving, Arrived, Failed }

    /// <summary>
    /// Follows A* paths on the AStarGrid by calling gardenOwner.MoveWorld.
    /// Handles waypoint progression, arrival distance, and stuck recovery.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(gardenOwner), typeof(CharacterController))]
    public sealed class OwnerMotor : MonoBehaviour
    {
        [Header("Pathfinding")]
        public AStarGrid navigationGrid;
        [Min(0f)] public float destinationSampleRadius = 1.2f;
        [Min(0.05f)] public float stoppingDistance = 0.5f;
        [Min(0.05f)] public float waypointTolerance = 0.4f;
        [Min(0.1f)] public float repathInterval = 0.5f;

        [Header("Stuck Recovery")]
        [Min(0.2f)] public float stuckTimeout = 1.5f;
        [Min(0.01f)] public float progressDistance = 0.2f;
        [Min(0)] public int maxStuckRepaths = 2;

        [Header("Footstep Audio")]
        [Min(0.15f)] public float walkFootstepInterval = 0.50f;
        [Min(0.12f)] public float runFootstepInterval = 0.31f;

        [Header("Debug")]
        public bool drawGizmos = true;

        public OwnerMoveStatus Status { get; private set; }
        public bool RequestedRun { get; private set; }
        public Vector3 Destination { get; private set; }
        public string FailureReason { get; private set; }
        public IReadOnlyList<Vector3> Path => path;

        public Vector3 FeetPosition => transform.position;

        private readonly List<Vector3> path = new List<Vector3>();
        private gardenOwner owner;
        private CharacterController controller;
        private int currentWaypoint;
        private int stuckCount;
        private float lastProgressTime;
        private float nextRepathTime;
        private float footstepTimer;
        private Vector3 progressAnchor;
        private Vector3 targetDestination;

        private void Awake()
        {
            owner = GetComponent<gardenOwner>();
            controller = GetComponent<CharacterController>();
            if (navigationGrid == null && owner != null)
                navigationGrid = owner.navigationGrid;
            if (navigationGrid == null)
                navigationGrid = FindFirstObjectByType<AStarGrid>();
        }

        public bool TrySetDestination(Vector3 destination, bool run)
        {
            targetDestination = destination;
            RequestedRun = run;
            FailureReason = null;
            stuckCount = 0;

            if (!isActiveAndEnabled || !controller.enabled)
                return Fail("Movement or CharacterController is disabled.");

            if (!BuildPath()) return false;

            Status = OwnerMoveStatus.Moving;
            ResetProgress();
            return true;
        }

        public void Stop()
        {
            path.Clear();
            currentWaypoint = 0;
            footstepTimer = 0f;
            Status = OwnerMoveStatus.None;
            if (owner == null) owner = GetComponent<gardenOwner>();
            if (owner != null) owner.Stop();
        }

        public void Tick(float deltaTime, bool canMove)
        {
            if (Status != OwnerMoveStatus.Moving || !canMove) return;

            if (path.Count == 0 || currentWaypoint >= path.Count)
            {
                Arrive();
                return;
            }

            Vector3 currentFeet = FeetPosition;
            Vector3 targetPoint = path[currentWaypoint];
            Vector3 toTarget = targetPoint - currentFeet;
            toTarget.y = 0f;

            // Check if arrived at current waypoint
            bool isLast = currentWaypoint >= path.Count - 1;
            float tolerance = isLast ? stoppingDistance : waypointTolerance;

            if (toTarget.sqrMagnitude <= tolerance * tolerance)
            {
                currentWaypoint++;
                if (currentWaypoint >= path.Count)
                {
                    Arrive();
                    return;
                }
                targetPoint = path[currentWaypoint];
                toTarget = targetPoint - currentFeet;
                toTarget.y = 0f;
            }

            // Move towards waypoint
            Vector3 moveDirection = toTarget.normalized;
            owner.MoveWorld(moveDirection, RequestedRun, false);

            // Play 3D Owner footsteps
            float stepInterval = RequestedRun ? runFootstepInterval : walkFootstepInterval;
            footstepTimer += deltaTime;
            if (footstepTimer >= stepInterval)
            {
                footstepTimer = 0f;
                GameAudioManager.Play3D(
                    RequestedRun ? GameSoundId.OwnerStepRun : GameSoundId.OwnerStepWalk,
                    transform.position);
            }

            // Stuck detection
            CheckProgress();
        }

        private bool BuildPath()
        {
            if (navigationGrid == null)
                navigationGrid = FindFirstObjectByType<AStarGrid>();

            if (navigationGrid == null || !navigationGrid.isActiveAndEnabled)
                return Fail("No active AStarGrid available.");

            if (!navigationGrid.TryGetWalkablePosition(targetDestination, destinationSampleRadius, out Vector3 sampled))
                return Fail("Target position is outside grid or unwalkable.");

            if (!navigationGrid.TryFindPath(FeetPosition, sampled, path) || path.Count == 0)
                return Fail("Cannot find A* path to target.");

            Destination = sampled;
            currentWaypoint = 0;
            // Skip the starting cell center if it is already behind or within tolerance,
            // so periodic repaths do not cause the owner to turn around in circles.
            if (path.Count > 1)
            {
                Vector3 toFirst = path[0] - FeetPosition;
                toFirst.y = 0f;
                Vector3 firstToSecond = path[1] - path[0];
                firstToSecond.y = 0f;
                if (toFirst.sqrMagnitude <= waypointTolerance * waypointTolerance
                    || Vector3.Dot(toFirst, firstToSecond) <= 0f)
                {
                    currentWaypoint = 1;
                }
            }
            return true;
        }

        private void CheckProgress()
        {
            if (Vector3.Distance(FeetPosition, progressAnchor) >= progressDistance)
            {
                ResetProgress();
                return;
            }

            if (Time.time - lastProgressTime < stuckTimeout) return;

            // Stuck! Attempt repath
            if (++stuckCount > maxStuckRepaths)
            {
                Fail("Stuck: could not make progress toward destination.");
                return;
            }

            ResetProgress();
            if (!BuildPath())
                Fail("Stuck: failed to rebuild path.");
        }

        private void ResetProgress()
        {
            progressAnchor = FeetPosition;
            lastProgressTime = Time.time;
        }

        private void Arrive()
        {
            Status = OwnerMoveStatus.Arrived;
            path.Clear();
            if (owner != null) owner.Stop();
        }

        private bool Fail(string reason)
        {
            FailureReason = reason;
            Status = OwnerMoveStatus.Failed;
            path.Clear();
            if (owner != null) owner.Stop();
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos || path.Count == 0) return;

            Gizmos.color = Color.green;
            for (int i = 0; i < path.Count - 1; i++)
            {
                Gizmos.DrawLine(path[i] + Vector3.up * 0.1f, path[i + 1] + Vector3.up * 0.1f);
                Gizmos.DrawSphere(path[i] + Vector3.up * 0.1f, 0.12f);
            }
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(Destination + Vector3.up * 0.1f, stoppingDistance);
        }
    }
}
