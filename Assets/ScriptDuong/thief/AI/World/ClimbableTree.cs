using System.Collections.Generic;
using UnityEngine;

namespace MangoThiefAI
{
    public sealed class ClimbableTree : MonoBehaviour
    {
        private static readonly HashSet<ClimbableTree> trees = new HashSet<ClimbableTree>();
        public static IEnumerable<ClimbableTree> ActiveTrees => trees;
        public Transform climbStartPoint;
        public Transform climbEndPoint;
        public Transform hidePoint;
        private ThiefClimber occupant;
        private Component playerOccupant;
        public bool IsConfigured => isActiveAndEnabled && climbStartPoint != null
            && climbEndPoint != null && hidePoint != null;
        public bool IsOccupied => occupant != null || playerOccupant != null;
        public bool IsAvailableFor(ThiefClimber climber) => IsConfigured && playerOccupant == null && (occupant == null || occupant == climber);
        public bool IsAvailableForPlayer(Component player) => IsConfigured && occupant == null && (playerOccupant == null || playerOccupant == player);
        public bool TryReserve(ThiefClimber climber)
        {
            if (climber == null || !IsAvailableFor(climber)) return false;
            occupant = climber;
            return true;
        }
        public bool TryReserveForPlayer(Component player)
        {
            if (player == null || !IsAvailableForPlayer(player)) return false;
            playerOccupant = player;
            return true;
        }
        public void Release(ThiefClimber climber) { if (occupant == climber) occupant = null; }
        public void ReleaseForPlayer(Component player) { if (playerOccupant == player) playerOccupant = null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() => trees.Clear();
        private void OnEnable() => trees.Add(this);
        private void OnDisable() => trees.Remove(this);
        private void OnDrawGizmosSelected()
        {
            if (!IsConfigured) return;
            Gizmos.color = Color.green;
            Gizmos.DrawLine(climbStartPoint.position, climbEndPoint.position);
            Gizmos.DrawLine(climbEndPoint.position, hidePoint.position);
            Gizmos.DrawWireSphere(hidePoint.position, 0.4f);
        }
    }
}
