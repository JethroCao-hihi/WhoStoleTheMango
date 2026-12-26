using Assets.Scripts.GameManager;
using Fusion;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class MangoDeliveryPoint : MonoBehaviour
{
    private bool escapeActivatedLogged;

    private void Awake()
    {
        // Ensure a ThiefEscapeZone exists in the scene; if no dedicated zone was placed,
        // MangoDeliveryPoint itself serves as the escape point once mangoes are delivered.
        if (GetComponent<ThiefEscapeZone>() == null && ThiefEscapeZone.AllActiveZones.Count == 0)
            gameObject.AddComponent<ThiefEscapeZone>();
    }

    private void Reset()
    {
        BoxCollider box = GetComponent<BoxCollider>();
        box.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        NetworkPlayerController playerController =
            other.GetComponentInParent<NetworkPlayerController>();

        if (playerController == null || !playerController.IsThief ||
            playerController.IsDead || playerController.IsDowned ||
            playerController.IsCaptured || playerController.IsBeingCarried)
        {
            return;
        }

        NetworkPlayerData playerData =
            other.GetComponentInParent<NetworkPlayerData>();

        if (playerData == null)
            return;

        // Hàm DepositMangoes tự kiểm tra State Authority.
        int deposited = playerData.DepositMangoes();

        if (deposited <= 0)
            return;

        MangoHeist.Audio.GameAudioManager.PlaySFX(MangoHeist.Audio.GameSFXType.MangoDeliver);

        int teamTotal = GetTeamDepositedTotal(playerData.Runner);

        Debug.Log(
            $"[Delivery Point] Người chơi giao {deposited} quả | " +
            $"Tổng đội đã giao={teamTotal}/{NetworkPlayerData.TeamMangoGoal}",
            this
        );

        if (teamTotal >= NetworkPlayerData.TeamMangoGoal &&
            !escapeActivatedLogged)
        {
            escapeActivatedLogged = true;

            NetworkMatchState matchState = NetworkMatchState.FindForRunner(playerData.Runner);
            matchState?.ActivateEscapeOnStateAuthority(
                teamTotal,
                NetworkPlayerData.TeamMangoGoal,
                ThiefEscapeZone.GetPrimaryLocationDescription());

            Debug.Log(
                "[GAMEPLAY] Đội trộm đã giao đủ 20 quả xoài! Điểm trốn thoát đã được kích hoạt.",
                this
            );
        }
    }

    private int GetTeamDepositedTotal(NetworkRunner targetRunner)
    {
        NetworkPlayerData[] players = FindObjectsByType<NetworkPlayerData>(FindObjectsSortMode.None);

        int total = 0;

        foreach (NetworkPlayerData player in players)
        {
            if (player == null || player.Object == null || !player.Object.IsValid)
                continue;
            if (targetRunner != null && player.Runner != targetRunner)
                continue;

            total += Mathf.Max(0, player.DepositedMangoCount);
        }

        return total;
    }
}