using System.Collections.Generic;
using Fusion;
using UnityEngine;

/// <summary>
/// Shared read-only helpers for role-separated HUD controllers.
/// Contains no gameplay state and no MonoBehaviour lifecycle.
/// </summary>
public static class RoleHUDUtility
{
    public static bool IsValidNetworkObject(NetworkBehaviour behaviour)
    {
        return behaviour != null &&
               behaviour.Object != null &&
               behaviour.Object.IsValid &&
               behaviour.Runner != null &&
               behaviour.Runner.IsRunning;
    }

    public static bool IsValidLocalRolePlayer(
        NetworkPlayerController player,
        NetworkPlayerRoleState roleState,
        NetworkPlayerTeam expectedRole)
    {
        return IsValidNetworkObject(player) &&
               IsValidNetworkObject(roleState) &&
               player.Object.HasInputAuthority &&
               roleState.Object.HasInputAuthority &&
               roleState.IsRoleConfirmed &&
               roleState.CurrentRole == expectedRole;
    }

    public static bool TryFindLocalPlayerForRole(
        NetworkPlayerTeam expectedRole,
        out NetworkPlayerController localPlayer,
        out NetworkPlayerRoleState localRoleState)
    {
        localPlayer = null;
        localRoleState = null;

        NetworkPlayerRoleState[] roleStates = Object.FindObjectsByType<NetworkPlayerRoleState>(FindObjectsSortMode.None);
        foreach (NetworkPlayerRoleState candidate in roleStates)
        {
            if (!IsValidNetworkObject(candidate))
                continue;

            if (!candidate.Object.HasInputAuthority || !candidate.IsRoleConfirmed)
                continue;

            if (candidate.CurrentRole != expectedRole)
                continue;

            NetworkPlayerController controller = candidate.GetComponent<NetworkPlayerController>();
            if (!IsValidNetworkObject(controller) || !controller.Object.HasInputAuthority)
                continue;

            localPlayer = controller;
            localRoleState = candidate;
            return true;
        }

        return false;
    }

    public static void CollectConfirmedPlayersByRole(
        NetworkRunner runner,
        NetworkPlayerTeam role,
        List<NetworkPlayerController> destination,
        int excludePlayerId = -1)
    {
        destination.Clear();

        if (runner == null || !runner.IsRunning)
            return;

        NetworkPlayerController[] players = Object.FindObjectsByType<NetworkPlayerController>(FindObjectsSortMode.None);
        foreach (NetworkPlayerController candidate in players)
        {
            if (!IsValidNetworkObject(candidate) || candidate.Runner != runner)
                continue;

            NetworkPlayerRoleState roleState = candidate.GetComponent<NetworkPlayerRoleState>();
            if (!IsValidNetworkObject(roleState) || !roleState.IsRoleConfirmed || roleState.CurrentRole != role)
                continue;

            int candidatePlayerId = candidate.PlayerIdForHUD;
            if (excludePlayerId >= 0 && candidatePlayerId == excludePlayerId)
                continue;

            bool duplicate = false;
            for (int i = 0; i < destination.Count; i++)
            {
                if (destination[i].PlayerIdForHUD == candidatePlayerId && candidatePlayerId >= 0)
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
                destination.Add(candidate);
        }

        destination.Sort((a, b) => a.PlayerIdForHUD.CompareTo(b.PlayerIdForHUD));
    }

    public static void CollectTeamMangoTotals(
        NetworkRunner runner,
        out int totalHarvested,
        out int totalDeposited)
    {
        totalHarvested = 0;
        totalDeposited = 0;

        if (runner == null || !runner.IsRunning)
            return;

        NetworkPlayerData[] allData = Object.FindObjectsByType<NetworkPlayerData>(FindObjectsSortMode.None);
        foreach (NetworkPlayerData data in allData)
        {
            if (!IsValidNetworkObject(data) || data.Runner != runner)
                continue;

            NetworkPlayerRoleState roleState = data.GetComponent<NetworkPlayerRoleState>();
            if (roleState != null && roleState.Object != null && roleState.Object.IsValid && roleState.IsRoleConfirmed && !roleState.IsThief)
                continue;

            totalHarvested += Mathf.Max(0, data.HarvestedMangoCount);
            totalDeposited += Mathf.Max(0, data.DepositedMangoCount);
        }
    }

    public static string FormatMinutesSeconds(float seconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.CeilToInt(seconds));
        int minutes = totalSeconds / 60;
        int remainingSeconds = totalSeconds % 60;
        return $"{minutes:00}:{remainingSeconds:00}";
    }

    public static string FormatPlayerName(int playerId)
    {
        return playerId >= 0 ? $"Player {playerId}" : "Player";
    }

    public static string FormatPlayerName(NetworkPlayerController player)
    {
        return player != null ? FormatPlayerName(player.PlayerIdForHUD) : "Player";
    }

    public static string FormatThiefCondition(NetworkPlayerController thief)
    {
        if (thief == null || !IsValidNetworkObject(thief))
            return "Bình thường";

        if (thief.IsDead)
            return "Đã bị loại";

        if (thief.IsCaptured)
            return "Bị trói";

        if (thief.IsBeingCarried)
            return "Đang bị vác";

        if (thief.IsDowned)
            return "Bị hạ gục";

        return "Bình thường";
    }
}
