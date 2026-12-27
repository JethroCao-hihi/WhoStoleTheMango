using UnityEngine;

namespace GardenOwnerAI
{
    public sealed class OwnerIdleState : OwnerState
    {
        private float elapsed;
        private float turnTimer;
        private float targetAngle;

        public override OwnerStateId Id => OwnerStateId.Idle;
        public OwnerIdleState(OwnerAI ai) : base(ai) { }

        public override void Enter()
        {
            elapsed = 0f;
            turnTimer = 0f;
            targetAngle = AI.transform.eulerAngles.y;
            AI.Motor.Stop();
        }

        public override void Tick(float deltaTime)
        {
            // 1. Perception checks
            if (AI.Perception.CanSeeThief)
            {
                AI.EnterState(OwnerStateId.Chase);
                return;
            }
            if (AI.Perception.CanHearThief)
            {
                AI.EnterState(OwnerStateId.Investigate);
                return;
            }

            // 2. Idle looking around
            elapsed += deltaTime;
            turnTimer += deltaTime;

            if (turnTimer >= 1.2f)
            {
                turnTimer = 0f;
                // Randomly look left or right
                targetAngle = AI.transform.eulerAngles.y + Random.Range(-45f, 45f);
            }

            Quaternion targetRotation = Quaternion.Euler(0f, targetAngle, 0f);
            AI.transform.rotation = Quaternion.Slerp(AI.transform.rotation, targetRotation, deltaTime * 4f);

            // 3. Time to patrol
            if (elapsed >= AI.idleDuration)
            {
                AI.EnterState(OwnerStateId.Patrol);
            }
        }
    }

    public sealed class OwnerPatrolState : OwnerState
    {
        public override OwnerStateId Id => OwnerStateId.Patrol;
        public OwnerPatrolState(OwnerAI ai) : base(ai) { }

        public override void Enter()
        {
            if (AI.GetNextPatrolPoint(out Vector3 destination))
            {
                AI.Navigate(destination, false); // Walk while patrolling
            }
            else
            {
                AI.ReturnToIdle();
            }
        }

        public override void Tick(float deltaTime)
        {
            if (AI.Perception.CanSeeThief)
            {
                AI.EnterState(OwnerStateId.Chase);
                return;
            }
            if (AI.Perception.CanHearThief)
            {
                AI.EnterState(OwnerStateId.Investigate);
                return;
            }

            if (AI.Motor.Status == OwnerMoveStatus.Arrived)
            {
                // Strategically place an alarm trap near patrolled mango trees when off cooldown
                if (AI.Owner.trapPrefab != null && AI.Owner.TrapCooldownRemaining <= 0f)
                {
                    AI.Owner.TryPlaceTrap();
                }
                AI.EnterState(OwnerStateId.Idle);
            }
            else if (AI.Motor.Status == OwnerMoveStatus.Failed)
            {
                AI.EnterState(OwnerStateId.Idle);
            }
        }
    }

    public sealed class OwnerChaseState : OwnerState
    {
        private float nextRepathTime;

        public override OwnerStateId Id => OwnerStateId.Chase;
        public OwnerChaseState(OwnerAI ai) : base(ai) { }

        public override void Enter()
        {
            nextRepathTime = 0f;
            RepathToThief();
        }

        public override void Tick(float deltaTime)
        {
            if (AI.Perception.KnockedOutThief != null)
            {
                AI.CaptureTarget = AI.Perception.KnockedOutThief;
                AI.EnterState(OwnerStateId.CaptureThief);
                return;
            }

            if (AI.Perception.CanSeeThief)
            {
                GardenPlayer target = AI.Perception.TargetThief;
                if (target == null || !target.IsAlive)
                {
                    AI.EnterState(OwnerStateId.ReturnToPatrol);
                    return;
                }

                if (target.IsKnockedOut)
                {
                    AI.CaptureTarget = target;
                    AI.EnterState(OwnerStateId.CaptureThief);
                    return;
                }

                float distance = Vector3.Distance(AI.transform.position, target.transform.position);

                // Priority 1: Basic melee attack when in melee range and off cooldown
                if (distance <= AI.Owner.attackRange * 0.95f && AI.Owner.AttackCooldownRemaining <= 0f)
                {
                    AI.EnterState(OwnerStateId.Attack);
                    return;
                }

                // Try to summon dog if available
                if (distance <= AI.dogSummonRange && distance >= 4f)
                {
                    AI.Owner.TryCallDog();
                }

                // If in range to throw slipper AND slipper is configured and off cooldown -> enter attack state
                if (AI.Owner.slipperPrefab != null
                    && AI.Owner.SlipperCooldownRemaining <= 0f
                    && distance >= AI.slipperMinRange
                    && distance <= AI.slipperMaxRange)
                {
                    AI.EnterState(OwnerStateId.Attack);
                    return;
                }

                // Periodic repath to follow running thief
                if (Time.time >= nextRepathTime)
                {
                    nextRepathTime = Time.time + AI.chaseRepathInterval;
                    RepathToThief();
                }
            }
            else
            {
                // Lost sight of thief: check if we should investigate last known position
                if (AI.Perception.TimeSinceSeen > 1.2f)
                {
                    AI.EnterState(OwnerStateId.Investigate);
                }
            }
        }

        private void RepathToThief()
        {
            if (AI.Perception.TargetThief != null)
            {
                AI.Navigate(AI.Perception.TargetThief.transform.position, true); // Run!
            }
            else if (AI.Perception.HasRecentMemory)
            {
                AI.Navigate(AI.Perception.LastKnownPosition, true);
            }
        }
    }

    public sealed class OwnerAttackState : OwnerState
    {
        private float elapsed;
        private bool performedAttack;

        public override OwnerStateId Id => OwnerStateId.Attack;
        public OwnerAttackState(OwnerAI ai) : base(ai) { }

        public override void Enter()
        {
            elapsed = 0f;
            performedAttack = false;
            AI.Motor.Stop();
        }

        public override void Tick(float deltaTime)
        {
            elapsed += deltaTime;

            GardenPlayer target = AI.Perception.TargetThief;
            Vector3 aimPosition = target != null ? target.transform.position : AI.Perception.LastKnownPosition;

            // Face the target
            Vector3 toTarget = aimPosition - AI.transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;
            if (toTarget.sqrMagnitude > 0.01f)
            {
                Quaternion lookRot = Quaternion.LookRotation(toTarget);
                AI.transform.rotation = Quaternion.Slerp(AI.transform.rotation, lookRot, deltaTime * 16f);
            }

            // Perform attack once facing target
            if (!performedAttack && elapsed >= 0.12f)
            {
                performedAttack = true;
                if (distance <= AI.Owner.attackRange * 1.05f)
                {
                    AI.Owner.TryBasicAttack();
                }
                else
                {
                    AI.Owner.TryThrowSlipperAt(aimPosition);
                    AI.Owner.TryCallDog();
                }
            }

            // If the attack knocked out the thief, immediately go capture them
            if (target != null && target.IsKnockedOut)
            {
                AI.CaptureTarget = target;
                AI.EnterState(OwnerStateId.CaptureThief);
                return;
            }
            if (AI.Perception.KnockedOutThief != null)
            {
                AI.CaptureTarget = AI.Perception.KnockedOutThief;
                AI.EnterState(OwnerStateId.CaptureThief);
                return;
            }

            // After attack recovery completes, resume chasing or investigating
            if (elapsed >= 0.38f)
            {
                if (AI.Perception.CanSeeThief)
                    AI.EnterState(OwnerStateId.Chase);
                else
                    AI.EnterState(OwnerStateId.Investigate);
            }
        }
    }

    public sealed class OwnerInvestigateState : OwnerState
    {
        private float arrivedAt;
        private Vector3 investigatedPos;

        public override OwnerStateId Id => OwnerStateId.Investigate;
        public OwnerInvestigateState(OwnerAI ai) : base(ai) { }

        public override void Enter()
        {
            arrivedAt = -1f;
            investigatedPos = AI.Perception.LastKnownPosition;
            AI.Perception.ConsumeExternalAlert();
            AI.Navigate(investigatedPos, true); // Hurry to check suspicious / alarm location
        }

        public override void Tick(float deltaTime)
        {
            // If spotted thief while investigating -> Chase!
            if (AI.Perception.CanSeeThief)
            {
                AI.EnterState(OwnerStateId.Chase);
                return;
            }

            // Heard something else suspicious or another alarm fired at a new spot -> repath
            if (AI.Perception.CanHearThief &&
                (AI.Perception.LastKnownPosition - investigatedPos).sqrMagnitude > 2.25f)
            {
                Enter();
                return;
            }

            if (AI.Motor.Status == OwnerMoveStatus.Arrived && arrivedAt < 0f)
            {
                arrivedAt = Time.time;
            }

            if (arrivedAt >= 0f)
            {
                // Look around in circles to find thief
                AI.transform.Rotate(Vector3.up, AI.lookTurnSpeed * deltaTime);

                // Place a trap while searching
                AI.Owner.TryPlaceTrap();

                if (Time.time - arrivedAt >= AI.investigateDuration)
                {
                    // No thief found, give up and return to patrol
                    AI.Perception.ClearMemory();
                    AI.EnterState(OwnerStateId.ReturnToPatrol);
                }
            }
            else if (AI.Motor.Status == OwnerMoveStatus.Failed)
            {
                AI.EnterState(OwnerStateId.ReturnToPatrol);
            }
        }
    }

    public sealed class OwnerReturnToPatrolState : OwnerState
    {
        public override OwnerStateId Id => OwnerStateId.ReturnToPatrol;
        public OwnerReturnToPatrolState(OwnerAI ai) : base(ai) { }

        public override void Enter()
        {
            if (AI.GetNextPatrolPoint(out Vector3 destination))
            {
                AI.Navigate(destination, false); // Walk back calmly
            }
            else
            {
                AI.ReturnToIdle();
            }
        }

        public override void Tick(float deltaTime)
        {
            if (AI.Perception.CanSeeThief)
            {
                AI.EnterState(OwnerStateId.Chase);
                return;
            }
            if (AI.Perception.CanHearThief)
            {
                AI.EnterState(OwnerStateId.Investigate);
                return;
            }

            if (AI.Motor.Status == OwnerMoveStatus.Arrived)
            {
                AI.EnterState(OwnerStateId.Patrol);
            }
            else if (AI.Motor.Status == OwnerMoveStatus.Failed)
            {
                AI.EnterState(OwnerStateId.Idle);
            }
        }
    }

    /// <summary>AI walks/runs over to a knocked-out thief on the ground and picks them up.</summary>
    public sealed class OwnerCaptureThiefState : OwnerState
    {
        private float nextRepathTime;

        public override OwnerStateId Id => OwnerStateId.CaptureThief;
        public OwnerCaptureThiefState(OwnerAI ai) : base(ai) { }

        public override void Enter()
        {
            nextRepathTime = 0f;
            if (AI.CaptureTarget == null) AI.CaptureTarget = AI.Perception.KnockedOutThief;
            MoveToTarget();
        }

        public override void Tick(float deltaTime)
        {
            GardenPlayer target = AI.CaptureTarget != null ? AI.CaptureTarget : AI.Perception.KnockedOutThief;
            if (target == null || !target.IsKnockedOut)
            {
                AI.CaptureTarget = null;
                if (AI.Perception.CanSeeThief) AI.EnterState(OwnerStateId.Chase);
                else AI.EnterState(OwnerStateId.Patrol);
                return;
            }

            Vector3 toTarget = target.transform.position - AI.transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist <= AI.Owner.pickupRange * 0.92f)
            {
                if (AI.Owner.TryPickupKnockedOutThief(target))
                {
                    AI.EnterState(OwnerStateId.CarryToTree);
                    return;
                }
            }

            if (AI.Motor.Status == OwnerMoveStatus.Failed || AI.Motor.Status == OwnerMoveStatus.Arrived)
            {
                // Fallback direct walk if A* stops slightly short of the knocked-out body
                if (toTarget.sqrMagnitude > 0.01f)
                    AI.Owner.MoveWorld(toTarget.normalized, true, false);
            }
            else if (Time.time >= nextRepathTime)
            {
                nextRepathTime = Time.time + 0.5f;
                MoveToTarget();
            }
        }

        private void MoveToTarget()
        {
            GardenPlayer target = AI.CaptureTarget != null ? AI.CaptureTarget : AI.Perception.KnockedOutThief;
            if (target != null) AI.Navigate(target.transform.position, true);
        }
    }

    /// <summary>AI carries the knocked-out thief to the nearest tree and ties them up.</summary>
    public sealed class OwnerCarryToTreeState : OwnerState
    {
        private Transform targetTree;
        private Vector3 approachPosition;
        private float nextRepathTime;

        public override OwnerStateId Id => OwnerStateId.CarryToTree;
        public OwnerCarryToTreeState(OwnerAI ai) : base(ai) { }

        public override void Enter()
        {
            nextRepathTime = 0f;
            if (!AI.Owner.TryFindNearestTieTree(AI.transform.position, out targetTree, out approachPosition))
            {
                targetTree = null;
                AI.Motor.Stop();
                return;
            }

            AI.Navigate(approachPosition, true);
        }

        public override void Tick(float deltaTime)
        {
            if (!AI.Owner.IsCarryingThief)
            {
                AI.CaptureTarget = null;
                if (AI.Player.IsStunned) AI.EnterState(OwnerStateId.Stunned);
                else if (AI.Perception.CanSeeThief) AI.EnterState(OwnerStateId.Chase);
                else AI.EnterState(OwnerStateId.Patrol);
                return;
            }

            if (targetTree == null)
            {
                if (!AI.Owner.TryFindNearestTieTree(AI.transform.position, out targetTree, out approachPosition))
                    return;
                AI.Navigate(approachPosition, true);
            }

            Vector3 toTree = targetTree.position - AI.transform.position;
            toTree.y = 0f;
            float distToTree = toTree.magnitude;
            if (distToTree <= AI.Owner.tieToTreeRange * 0.95f || AI.Motor.Status == OwnerMoveStatus.Arrived)
            {
                if (AI.Owner.TryTieCarriedThiefToTree(targetTree))
                {
                    AI.CaptureTarget = null;
                    AI.Perception.ClearMemory();
                    AI.EnterState(OwnerStateId.Patrol);
                    return;
                }

                // Arrived at A* destination but still slightly outside tie range: walk directly toward trunk
                if (AI.Motor.Status == OwnerMoveStatus.Arrived && toTree.sqrMagnitude > 0.01f)
                {
                    AI.Owner.MoveWorld(toTree.normalized, true, false);
                    return;
                }
            }

            if (AI.Motor.Status == OwnerMoveStatus.Failed || AI.Motor.Status == OwnerMoveStatus.None)
            {
                Vector3 toApproach = approachPosition - AI.transform.position;
                toApproach.y = 0f;
                if (toApproach.sqrMagnitude > 0.01f)
                    AI.Owner.MoveWorld(toApproach.normalized, true, false);
                else if (toTree.sqrMagnitude > 0.01f)
                    AI.Owner.MoveWorld(toTree.normalized, true, false);

                if (Time.time >= nextRepathTime)
                {
                    nextRepathTime = Time.time + 1.5f;
                    AI.Navigate(approachPosition, true);
                }
            }
        }
    }

    /// <summary>AI is stunned for a short duration after the thief breaks free / wakes up.</summary>
    public sealed class OwnerStunnedState : OwnerState
    {
        public override OwnerStateId Id => OwnerStateId.Stunned;
        public OwnerStunnedState(OwnerAI ai) : base(ai) { }

        public override void Enter()
        {
            AI.Motor.Stop();
        }

        public override void Tick(float deltaTime)
        {
            if (AI.Player.IsStunned) return;

            if (AI.Perception.CanSeeThief)
                AI.EnterState(OwnerStateId.Chase);
            else if (AI.Perception.HasRecentMemory)
                AI.EnterState(OwnerStateId.Investigate);
            else
                AI.EnterState(OwnerStateId.Patrol);
        }
    }
}
