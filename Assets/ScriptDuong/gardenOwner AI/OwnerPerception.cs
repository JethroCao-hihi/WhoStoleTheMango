using UnityEngine;

namespace GardenOwnerAI
{
    /// <summary>
    /// Handles sight and hearing perception for the Garden Owner AI.
    /// Detects any hostile GardenPlayer (Thief).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OwnerPerception : MonoBehaviour
    {
        [Header("Vision Settings")]
        [Min(1f)] public float sightRadius = 18f;
        [Range(10f, 360f)] public float fieldOfView = 120f;
        [Min(0f)] public float eyeHeight = 1.6f;
        [Min(0f)] public float targetEyeHeight = 1.3f;
        [Min(0f)] public float immediateDetectionRange = 2.5f;

        [Header("Hearing Settings")]
        [Min(0f)] public float hearingRadius = 8f;
        [Min(0f)] public float runHearingRadius = 14f;

        [Header("Memory Settings")]
        [Min(0.5f)] public float memoryDuration = 6f;
        [Min(0.05f)] public float scanInterval = 0.15f;

        [Header("Debug")]
        public bool drawGizmos = true;

        public GardenPlayer TargetThief { get; private set; }
        public GardenPlayer KnockedOutThief { get; private set; }
        public bool CanSeeThief { get; private set; }
        public bool CanHearThief { get; private set; }
        public bool HasPendingExternalAlert => Time.time < externalAlertUntil;
        public Vector3 LastKnownPosition { get; private set; }
        public float LastSeenTime { get; private set; }
        public float TimeSinceSeen => Time.time - LastSeenTime;
        public bool HasRecentMemory => TargetThief != null && TimeSinceSeen <= memoryDuration;

        public LayerMask ObstacleMask => owner != null && owner.navigationGrid != null
            ? owner.navigationGrid.obstacleMask : (LayerMask)0;

        private gardenOwner owner;
        private GardenPlayer player;
        private float nextScanTime;
        private float externalAlertUntil = -999f;

        private void Awake()
        {
            owner = GetComponent<gardenOwner>();
            player = GetComponent<GardenPlayer>();
            LastSeenTime = -999f;
        }

        public void Tick()
        {
            if (Time.time < nextScanTime) return;
            nextScanTime = Time.time + Mathf.Max(0.05f, scanInterval);

            ScanForThief();
        }

        private void ScanForThief()
        {
            CanSeeThief = false;
            CanHearThief = false;
            KnockedOutThief = null;
            GardenPlayer bestCandidate = null;
            float closestDistance = float.PositiveInfinity;
            float closestKnockedDistance = float.PositiveInfinity;

            Vector3 eyePosition = transform.position + Vector3.up * eyeHeight;

            foreach (GardenPlayer candidate in GardenPlayer.ActivePlayers)
            {
                if (candidate == null) continue;

                // Detect knocked-out thief ready to be captured and tied to a tree
                if (candidate.CanBeCapturedBy(player))
                {
                    float knockedDist = Vector3.Distance(transform.position, candidate.transform.position);
                    if (knockedDist <= Mathf.Max(sightRadius, runHearingRadius) && knockedDist < closestKnockedDistance)
                    {
                        closestKnockedDistance = knockedDist;
                        KnockedOutThief = candidate;
                    }
                    continue;
                }

                if (!candidate.CanBeTargetedBy(player)) continue;

                var thiefCtrl = candidate.GetComponent<ThiefPlayer.ThiefPlayerController>();
                bool isHidden = thiefCtrl != null && (thiefCtrl.IsHiddenInBush || thiefCtrl.IsPerchedInTree);
                bool isCrouching = thiefCtrl != null && thiefCtrl.IsCrouching;

                float effectiveEyeHeight = isCrouching ? targetEyeHeight * 0.6f : targetEyeHeight;
                Vector3 targetHead = candidate.transform.position + Vector3.up * effectiveEyeHeight;
                Vector3 toTarget = targetHead - eyePosition;
                float distance = toTarget.magnitude;

                if (distance > Mathf.Max(sightRadius, runHearingRadius)) continue;
                if (isHidden && distance > 1.5f) continue;

                // 1. Line-of-sight check
                float effectiveSightRadius = isCrouching ? sightRadius * 0.7f : sightRadius;
                bool inFov = Vector3.Angle(transform.forward, toTarget) <= fieldOfView * 0.5f;
                bool immediate = distance <= (isHidden ? 1.5f : immediateDetectionRange);

                bool lineOfSight = false;
                if ((inFov && distance <= effectiveSightRadius) || immediate)
                {
                    lineOfSight = !Physics.Linecast(eyePosition, targetHead, ObstacleMask, QueryTriggerInteraction.Ignore);
                }

                // 2. Hearing check (thief moving or running; silent when crouching or hidden)
                bool heard = false;
                if (!isHidden && !isCrouching)
                {
                    CharacterController cc = candidate.GetComponent<CharacterController>();
                    if (cc != null && cc.enabled)
                    {
                        float speedSqr = cc.velocity.sqrMagnitude;
                        if (speedSqr > 0.05f && distance <= hearingRadius)
                        {
                            heard = true;
                        }
                        else if (speedSqr > 9f && distance <= runHearingRadius) // Running fast
                        {
                            heard = true;
                        }
                    }
                }

                if (lineOfSight || heard)
                {
                    if (distance < closestDistance)
                    {
                        closestDistance = distance;
                        bestCandidate = candidate;
                        CanSeeThief = lineOfSight;
                        CanHearThief = heard;
                    }
                }
            }

            if (bestCandidate != null)
            {
                TargetThief = bestCandidate;
                LastKnownPosition = bestCandidate.transform.position;
                LastSeenTime = Time.time;
            }
            else
            {
                // Preserve recent alarm trap / watchtower alerts across perception ticks so FSM states never miss them
                if (Time.time < externalAlertUntil)
                    CanHearThief = true;

                if (TargetThief != null && !TargetThief.CanBeTargetedBy(player))
                {
                    // Target was knocked out, tied, or disabled
                    TargetThief = null;
                }
            }
        }

        public void ReportExternalSighting(GardenPlayer thief, Vector3 worldPosition)
        {
            if (thief == null || !thief.CanBeTargetedBy(player)) return;
            TargetThief = thief;
            LastKnownPosition = worldPosition;
            LastSeenTime = Time.time;
            externalAlertUntil = Time.time + 2.0f;
            CanHearThief = true;
        }

        public void ConsumeExternalAlert()
        {
            externalAlertUntil = -999f;
            CanHearThief = false;
        }

        public void ClearMemory()
        {
            TargetThief = null;
            KnockedOutThief = null;
            CanSeeThief = false;
            CanHearThief = false;
            externalAlertUntil = -999f;
            LastSeenTime = -999f;
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawGizmos) return;

            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            // Vision cone
            Gizmos.color = CanSeeThief ? Color.red : Color.yellow;
            Gizmos.DrawWireSphere(transform.position, sightRadius);

            Vector3 leftRay = Quaternion.Euler(0f, -fieldOfView * 0.5f, 0f) * transform.forward;
            Vector3 rightRay = Quaternion.Euler(0f, fieldOfView * 0.5f, 0f) * transform.forward;
            Gizmos.DrawRay(eye, leftRay * sightRadius);
            Gizmos.DrawRay(eye, rightRay * sightRadius);

            // Hearing radius
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, hearingRadius);

            // Last known position
            if (HasRecentMemory)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireSphere(LastKnownPosition + Vector3.up * 0.5f, 0.4f);
                Gizmos.DrawLine(eye, LastKnownPosition + Vector3.up * 0.5f);
            }
        }
    }
}
