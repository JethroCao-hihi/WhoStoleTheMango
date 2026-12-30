using UnityEngine;
using MangoThiefAI;

/// <summary>
/// Handles picking up knocked-out thieves, positioning the carried thief in the owner's arms,
/// finding nearby trees, and tying carried thieves to trees.
/// </summary>
public sealed class OwnerCarrySystem
{
    public GardenPlayer CarriedThief { get; private set; }
    public bool IsCarryingThief => CarriedThief != null;

    public bool TryPickup(gardenOwner owner, GardenPlayer ownerPlayer, GardenPlayer specificTarget = null)
    {
        if (ownerPlayer == null || !ownerPlayer.CanMove || IsCarryingThief) return false;

        GardenPlayer chosen = null;
        if (specificTarget != null)
        {
            if (specificTarget.CanBeCapturedBy(ownerPlayer) &&
                Vector3.Distance(owner.transform.position, specificTarget.transform.position) <= owner.pickupRange)
            {
                chosen = specificTarget;
            }
        }
        else
        {
            float bestDist = owner.pickupRange;
            foreach (GardenPlayer candidate in GardenPlayer.ActivePlayers)
            {
                if (candidate == null || !candidate.CanBeCapturedBy(ownerPlayer)) continue;
                float dist = Vector3.Distance(owner.transform.position, candidate.transform.position);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    chosen = candidate;
                }
            }
        }

        if (chosen == null || !chosen.BeginCarry(owner)) return false;

        CarriedThief = chosen;
        return true;
    }

    public bool TryTieToTree(gardenOwner owner, GardenPlayer ownerPlayer, OwnerAnimatorRig rig, Transform specificTree = null)
    {
        if (ownerPlayer == null || !ownerPlayer.CanMove || !IsCarryingThief) return false;

        Transform treeTransform = specificTree;
        if (treeTransform == null && !TryFindNearestTieTree(owner.transform.position, out treeTransform, out _))
            return false;

        Vector3 flatDelta = owner.transform.position - treeTransform.position;
        flatDelta.y = 0f;
        if (flatDelta.magnitude > owner.tieToTreeRange)
            return false;

        Vector3 outDir = flatDelta.sqrMagnitude < 0.001f ? Vector3.forward : flatDelta.normalized;
        float effectiveTieDist = Mathf.Clamp(owner.tieDistanceFromTrunk, 0.32f, 0.50f);
        Vector3 tiePosition = treeTransform.position + outDir * effectiveTieDist;

        if (Physics.Raycast(tiePosition + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 5f, owner.groundMask, QueryTriggerInteraction.Ignore))
            tiePosition.y = hit.point.y;
        else
            tiePosition.y = owner.transform.position.y;

        if (!CarriedThief.TieToTree(treeTransform, tiePosition, outDir)) return false;

        rig?.TriggerTieThief();
        CarriedThief = null;
        return true;
    }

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

    public void UpdateCarriedTransform(gardenOwner owner, OwnerAnimatorRig rig)
    {
        if (CarriedThief == null) return;

        if (!CarriedThief.IsCarried || CarriedThief.Carrier != owner)
        {
            CarriedThief = null;
            return;
        }

        rig?.LockPelvisHorizontally();

        if (owner.carryPoint != null)
        {
            CarriedThief.transform.SetPositionAndRotation(owner.carryPoint.position, owner.carryPoint.rotation);
            return;
        }

        Vector3 carryForward = owner.transform.forward;
        if (rig != null && rig.LeftShoulderBone != null && rig.RightShoulderBone != null)
        {
            Vector3 shoulderRight = rig.RightShoulderBone.position - rig.LeftShoulderBone.position;
            shoulderRight.y = 0f;
            if (shoulderRight.sqrMagnitude > 0.001f)
                carryForward = Vector3.Cross(shoulderRight.normalized, Vector3.up).normalized;
        }
        carryForward.y = 0f;
        if (carryForward.sqrMagnitude < 0.001f) carryForward = owner.transform.forward;
        carryForward.Normalize();

        Vector3 holdPos = (rig != null && rig.LeftHandBone != null && rig.RightHandBone != null)
            ? (rig.LeftHandBone.position + rig.RightHandBone.position) * 0.5f + carryForward * 0.08f + Vector3.up * 0.08f
            : owner.transform.position + carryForward * 0.55f + Vector3.up * 1.05f;

        Vector3 carryRight = Vector3.Cross(Vector3.up, carryForward).normalized;
        Vector3 bodyUp = carryRight;
        Vector3 bodyForward = (Vector3.up - carryForward * 0.28f).normalized;
        Quaternion carryRot = Quaternion.LookRotation(bodyForward, bodyUp);

        CarriedThief.transform.SetPositionAndRotation(holdPos - bodyUp * 0.68f, carryRot);
    }

    public void ClearIfMatches(GardenPlayer thief)
    {
        if (CarriedThief == thief) CarriedThief = null;
    }

    public void Clear()
    {
        CarriedThief = null;
    }
}
