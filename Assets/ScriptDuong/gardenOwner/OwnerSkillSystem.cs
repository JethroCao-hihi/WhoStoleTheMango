using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Manages the Offline Garden Owner's 3 active skills:
/// 1. Alarm Trap (delayed spawn synced to animation + max active cap)
/// 2. Summoned Dog (30s cooldown starting only after dog despawn + ping command)
/// 3. Slipper Throw (delayed ballistic release synced to animation)
/// </summary>
public sealed class OwnerSkillSystem
{
    private readonly List<GardenTrap> placedTraps = new List<GardenTrap>();
    private GardenDog activeDog;
    private bool wasDogActive;

    private float nextTrapTime;
    private float nextDogTime;
    private float nextSlipperTime;

    private bool pendingTrapActive;
    private float pendingTrapTimer;
    private Vector3 pendingTrapPos;
    private Quaternion pendingTrapRot;

    private bool pendingThrowActive;
    private float pendingThrowTimer;
    private bool pendingThrowHasAimTarget;
    private Vector3 pendingThrowAimTarget;

    public float TrapCooldownRemaining => Mathf.Max(0f, nextTrapTime - Time.time);
    public float DogCooldownRemaining => Mathf.Max(0f, nextDogTime - Time.time);
    public float SlipperCooldownRemaining => Mathf.Max(0f, nextSlipperTime - Time.time);
    public bool HasActiveDog => activeDog != null;
    public GardenDog ActiveDog => activeDog;

    public void Tick(gardenOwner owner, GardenPlayer player, OwnerAnimatorRig rig, bool isCarrying, float dt)
    {
        UpdateDogCooldownState(owner.dogCooldown);

        if (player == null || !player.IsAlive || !player.CanMove || isCarrying)
        {
            CancelPendingActions();
            return;
        }

        if (pendingTrapActive)
        {
            pendingTrapTimer -= dt;
            if (pendingTrapTimer <= 0f)
            {
                pendingTrapActive = false;
                SpawnPendingTrapNow(owner, player);
            }
        }

        if (pendingThrowActive)
        {
            pendingThrowTimer -= dt;
            if (pendingThrowTimer <= 0f)
            {
                pendingThrowActive = false;
                SpawnPendingSlipperNow(owner, player, rig);
            }
        }
    }

    public void CancelPendingActions()
    {
        pendingTrapActive = false;
        pendingTrapTimer = 0f;
        pendingThrowActive = false;
        pendingThrowTimer = 0f;
    }

    public bool TryPlaceTrap(gardenOwner owner, GardenPlayer player, OwnerAnimatorRig rig, bool isCarrying)
    {
        if (!player.CanMove || isCarrying || owner.trapPrefab == null || pendingTrapActive || Time.time < nextTrapTime)
            return false;

        Vector3 origin = owner.transform.position + owner.transform.forward * owner.placementDistance + Vector3.up * 2f;
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 5f, owner.groundMask, QueryTriggerInteraction.Ignore))
            return false;

        pendingTrapPos = hit.point + hit.normal * 0.03f;
        pendingTrapRot = Quaternion.FromToRotation(Vector3.up, hit.normal) * owner.transform.rotation;
        nextTrapTime = Time.time + Mathf.Max(owner.trapCooldown, owner.trapPlaceDelay + 0.1f);

        rig?.TriggerPlaceTrap();

        if (owner.trapPlaceDelay > 0.02f)
        {
            pendingTrapActive = true;
            pendingTrapTimer = owner.trapPlaceDelay;
        }
        else
        {
            SpawnPendingTrapNow(owner, player);
        }

        return true;
    }

    public bool TryCallDog(gardenOwner owner, GardenPlayer player, bool isCarrying)
    {
        if (!player.CanMove || isCarrying || owner.dogPrefab == null || activeDog != null || Time.time < nextDogTime)
            return false;

        if (owner.navigationGrid == null)
            owner.navigationGrid = Object.FindFirstObjectByType<AStarGrid>();
        if (owner.navigationGrid == null || !owner.navigationGrid.isActiveAndEnabled)
            return false;

        Vector3 requestedPosition = owner.transform.position + owner.transform.forward * owner.placementDistance;
        if (!owner.navigationGrid.TryGetWalkablePosition(requestedPosition, 2f, out Vector3 spawn))
            return false;

        activeDog = Object.Instantiate(owner.dogPrefab, spawn + Vector3.up * 0.05f, owner.transform.rotation);
        activeDog.Initialize(player, owner.navigationGrid);
        wasDogActive = true;
        GameAudioManager.Play3D(GameSoundId.OwnerDogSummon, owner.transform.position);
        return true;
    }

    public bool TryCommandDog(gardenOwner owner, Vector3 worldPosition, bool showVisualPing)
    {
        if (activeDog == null) return false;

        Vector3 targetPos = worldPosition;
        if (owner.navigationGrid == null)
            owner.navigationGrid = Object.FindFirstObjectByType<AStarGrid>();
        if (owner.navigationGrid != null && owner.navigationGrid.isActiveAndEnabled &&
            owner.navigationGrid.TryGetWalkablePosition(worldPosition, 3.5f, out Vector3 walkable))
        {
            targetPos = walkable;
        }

        activeDog.CommandGoTo(targetPos);
        if (showVisualPing)
            DogPingVisual.Spawn(targetPos);
        return true;
    }

    public bool TryThrowSlipper(gardenOwner owner, GardenPlayer player, OwnerAnimatorRig rig, bool isCarrying, bool hasAimTarget, Vector3 aimTargetWorldPos)
    {
        if (!player.CanMove || isCarrying || owner.slipperPrefab == null || pendingThrowActive || Time.time < nextSlipperTime)
            return false;

        pendingThrowHasAimTarget = hasAimTarget;
        pendingThrowAimTarget = aimTargetWorldPos;
        nextSlipperTime = Time.time + Mathf.Max(owner.slipperCooldown, owner.throwReleaseDelay + 0.1f);

        rig?.TriggerThrow();

        if (owner.throwReleaseDelay > 0.02f)
        {
            pendingThrowActive = true;
            pendingThrowTimer = owner.throwReleaseDelay;
        }
        else
        {
            SpawnPendingSlipperNow(owner, player, rig);
        }

        return true;
    }

    private void UpdateDogCooldownState(float dogCooldown)
    {
        bool dogAlive = activeDog != null;
        if (wasDogActive && !dogAlive)
        {
            wasDogActive = false;
            nextDogTime = Time.time + dogCooldown;
        }
        else if (dogAlive)
        {
            wasDogActive = true;
        }
    }

    private void SpawnPendingTrapNow(gardenOwner owner, GardenPlayer player)
    {
        if (owner.trapPrefab == null || player == null || !player.IsAlive) return;

        Vector3 origin = owner.transform.position + owner.transform.forward * owner.placementDistance + Vector3.up * 2f;
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 5f, owner.groundMask, QueryTriggerInteraction.Ignore))
        {
            pendingTrapPos = hit.point + hit.normal * 0.03f;
            pendingTrapRot = Quaternion.FromToRotation(Vector3.up, hit.normal) * owner.transform.rotation;
        }

        placedTraps.RemoveAll(t => t == null);
        int trapLimit = Mathf.Max(1, owner.maxActiveTraps);
        while (placedTraps.Count >= trapLimit)
        {
            GardenTrap oldest = placedTraps[0];
            placedTraps.RemoveAt(0);
            if (oldest != null) Object.Destroy(oldest.gameObject);
        }

        GardenTrap trap = Object.Instantiate(owner.trapPrefab, pendingTrapPos, pendingTrapRot);
        trap.Initialize(player);
        placedTraps.Add(trap);
    }

    private void SpawnPendingSlipperNow(gardenOwner owner, GardenPlayer player, OwnerAnimatorRig rig)
    {
        if (owner.slipperPrefab == null || player == null || !player.IsAlive) return;

        Vector3 origin = ResolveThrowOrigin(owner, rig);
        Vector3 velocity;

        if (pendingThrowHasAimTarget)
        {
            Vector3 aimPoint = pendingThrowAimTarget + Vector3.up * 1.0f;
            Vector3 toTarget = aimPoint - origin;
            Vector3 horizontal = new Vector3(toTarget.x, 0f, toTarget.z);
            float horizDist = horizontal.magnitude;

            if (horizDist < 0.25f)
            {
                velocity = owner.transform.forward * owner.throwSpeed + Vector3.up * owner.throwUpSpeed;
            }
            else
            {
                float safeSpeed = Mathf.Max(4f, owner.throwSpeed);
                float flightTime = Mathf.Clamp(horizDist / safeSpeed, 0.12f, 1.35f);
                float gravityMag = Mathf.Abs(Physics.gravity.y);
                float vy = (toTarget.y + 0.5f * gravityMag * flightTime * flightTime) / flightTime;
                vy = Mathf.Clamp(vy, -2f, Mathf.Max(owner.throwUpSpeed * 2.2f, 8f));
                velocity = horizontal.normalized * (horizDist / flightTime) + Vector3.up * vy;
            }
        }
        else
        {
            velocity = owner.transform.forward * owner.throwSpeed + Vector3.up * owner.throwUpSpeed;
        }

        Vector3 flatDir = new Vector3(velocity.x, 0f, velocity.z);
        Quaternion spawnRot = flatDir.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(flatDir.normalized, Vector3.up)
            : owner.transform.rotation;

        SlipperProjectile slipper = Object.Instantiate(owner.slipperPrefab, origin, spawnRot);
        slipper.Initialize(player, velocity);
    }

    private static Vector3 ResolveThrowOrigin(gardenOwner owner, OwnerAnimatorRig rig)
    {
        if (owner.throwPoint != null) return owner.throwPoint.position;
        if (rig != null && rig.RightHandBone != null)
            return rig.RightHandBone.position + owner.transform.forward * 0.15f;
        return owner.transform.position + Vector3.up * 1.35f + owner.transform.forward * 0.4f;
    }
}
