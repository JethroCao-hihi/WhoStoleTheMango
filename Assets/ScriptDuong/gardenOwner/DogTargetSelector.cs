using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Evaluates thief candidates for GardenDog, checking leash radius, tree safety,
/// stealth bushes, crouch detection reduction, A* reachability, and bite line-of-sight.
/// </summary>
public sealed class DogTargetSelector
{
    private readonly List<GardenPlayer> candidates = new List<GardenPlayer>();

    public bool IsTargetSafeOnTree(GardenPlayer candidate, float dogY)
    {
        if (candidate == null) return false;

        var thiefCtrl = candidate.GetComponent<ThiefPlayer.ThiefPlayerController>();
        if (thiefCtrl != null && (thiefCtrl.IsPerchedInTree || thiefCtrl.IsClimbing))
            return true;

        var thiefClimber = candidate.GetComponent<MangoThiefAI.ThiefClimber>();
        if (thiefClimber != null && thiefClimber.ControlsMovement)
            return true;

        return candidate.transform.position.y - dogY > 1.8f;
    }

    public GardenPlayer FindReachableTarget(
        Vector3 dogPosition,
        Vector3 anchorPosition,
        GardenPlayer owner,
        DogPathNavigator navigator,
        float detectionRadius,
        float activeLeash)
    {
        candidates.Clear();
        if (navigator == null || !navigator.HasGrid) return null;

        foreach (GardenPlayer candidate in GardenPlayer.ActivePlayers)
        {
            if (candidate == null || !candidate.CanBeTargetedBy(owner)) continue;
            if (DogPathNavigator.HorizontalDistance(candidate.transform.position, anchorPosition) > activeLeash)
                continue;
            if (IsTargetSafeOnTree(candidate, dogPosition.y))
                continue;

            var thiefCtrl = candidate.GetComponent<ThiefPlayer.ThiefPlayerController>();
            float sqrDist = (candidate.transform.position - dogPosition).sqrMagnitude;
            if (thiefCtrl != null && thiefCtrl.IsHiddenInBush && sqrDist > 4f)
                continue;

            float effectiveRadius = (thiefCtrl != null && thiefCtrl.IsCrouching)
                ? detectionRadius * 0.65f
                : detectionRadius;
            if (sqrDist <= effectiveRadius * effectiveRadius)
                candidates.Add(candidate);
        }

        candidates.Sort((a, b) => (a.transform.position - dogPosition).sqrMagnitude
            .CompareTo((b.transform.position - dogPosition).sqrMagnitude));

        navigator.ClearPath();
        foreach (GardenPlayer candidate in candidates)
        {
            if (!navigator.TrySetPathTo(dogPosition, candidate.transform.position))
                continue;
            return candidate;
        }

        return null;
    }

    public bool IsInAttackRange(Vector3 dogPosition, GardenPlayer target, float attackRange, AStarGrid grid)
    {
        if (target == null || grid == null) return false;
        if ((target.transform.position - dogPosition).sqrMagnitude > attackRange * attackRange)
            return false;

        return !Physics.Linecast(
            dogPosition + Vector3.up * 0.5f,
            target.transform.position + Vector3.up * 0.5f,
            grid.obstacleMask,
            QueryTriggerInteraction.Ignore);
    }
}
