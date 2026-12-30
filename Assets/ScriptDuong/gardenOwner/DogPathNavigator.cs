using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Encapsulates A* pathfinding, waypoint tracking, and fallback direct steering for GardenDog.
/// </summary>
public sealed class DogPathNavigator
{
    private readonly List<Vector3> path = new List<Vector3>();
    private AStarGrid grid;
    private int waypoint;

    public AStarGrid Grid => grid;
    public bool HasGrid => grid != null && grid.isActiveAndEnabled;

    public void SetGrid(AStarGrid navigationGrid)
    {
        grid = navigationGrid;
        ClearPath();
    }

    public void ClearPath()
    {
        path.Clear();
        waypoint = 0;
    }

    public bool TrySnapWalkable(Vector3 position, float searchRadius, out Vector3 walkable)
    {
        walkable = position;
        return HasGrid && grid.TryGetWalkablePosition(position, searchRadius, out walkable);
    }

    public bool TrySetPathTo(Vector3 start, Vector3 destination)
    {
        ClearPath();
        if (!HasGrid || !grid.TryFindPath(start, destination, path))
            return false;

        waypoint = path.Count > 1 ? 1 : 0;
        return true;
    }

    public Vector3 ComputeMoveToward(
        Vector3 currentPosition,
        Vector3 destination,
        float speed,
        float dt,
        ref float nextRepathTime,
        float repathDelay,
        float waypointReach)
    {
        if (HasGrid)
        {
            if (path.Count == 0 || waypoint >= path.Count || Time.time >= nextRepathTime)
            {
                if (grid.TryFindPath(currentPosition, destination, path))
                    waypoint = path.Count > 1 ? 1 : 0;
                else
                    path.Clear();
                nextRepathTime = Time.time + repathDelay;
            }

            Vector3 step = FollowCurrentPath(currentPosition, speed, dt, waypointReach);
            if (step.sqrMagnitude > 0.00001f)
                return step;
        }

        Vector3 direct = destination - currentPosition;
        direct.y = 0f;
        if (direct.sqrMagnitude <= waypointReach * waypointReach)
            return Vector3.zero;
        return Vector3.ClampMagnitude(direct, speed * dt);
    }

    public Vector3 FollowCurrentPath(Vector3 currentPosition, float speed, float dt, float waypointReach)
    {
        float reachSqr = waypointReach * waypointReach;
        while (waypoint < path.Count)
        {
            Vector3 offset = path[waypoint] - currentPosition;
            offset.y = 0f;
            if (offset.sqrMagnitude > reachSqr) break;
            waypoint++;
        }

        if (waypoint < path.Count)
        {
            Vector3 delta = path[waypoint] - currentPosition;
            delta.y = 0f;
            return Vector3.ClampMagnitude(delta, speed * dt);
        }

        return Vector3.zero;
    }

    public static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }
}
