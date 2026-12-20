using System;
using Fusion;
using Assets.Scripts.GameManager;
using UnityEngine;

public class NetworkPlayerData : NetworkBehaviour
{
    public const int MaxMangoCount = 5;
    public const int TeamMangoGoal = 20;

    public static event Action<NetworkPlayerData> AnyInventoryChanged;

    // Số xoài đang mang trong túi.
    [Networked, OnChangedRender(nameof(OnInventoryChanged))]
    public int MangoCount { get; private set; }

    // Tổng số xoài người chơi này đã giao.
    [Networked, OnChangedRender(nameof(OnInventoryChanged))]
    public int DepositedMangoCount { get; private set; }

    // Tổng số xoài người chơi này đã hái thành công từ cây (không tính nhặt lại xoài rơi).
    [Networked, OnChangedRender(nameof(OnInventoryChanged))]
    public int HarvestedMangoCount { get; private set; }

    public override void Spawned()
    {
        if (Object != null && Object.HasStateAuthority)
        {
            MangoCount = 0;
            DepositedMangoCount = 0;
            HarvestedMangoCount = 0;
        }

        NotifyInventoryChanged();
    }

    public bool AddMango(bool countAsTreeHarvest = false)
    {
        if (Object == null || !Object.IsValid)
            return false;

        if (!CanChangeGameplayInventory() || !HasConfirmedThiefRole())
            return false;

        if (MangoCount >= MaxMangoCount)
            return false;

        MangoCount++;
        if (countAsTreeHarvest)
            HarvestedMangoCount++;

        NotifyInventoryChanged();

        Debug.Log(
            $"[Mango Inventory] {name}: {MangoCount}/{MaxMangoCount} (Harvested={HarvestedMangoCount})",
            this
        );

        return true;
    }

    /// <summary>Removes one carried mango only after an authoritative drop object was created.</summary>
    public bool TryRemoveMangoForDrop()
    {
        if (!CanChangeGameplayInventory() || !HasConfirmedThiefRole() || MangoCount <= 0)
            return false;

        MangoCount--;
        NotifyInventoryChanged();
        return true;
    }

    public int DepositMangoes()
    {
        if (Object == null || !Object.IsValid)
            return 0;

        // Chỉ State Authority được phép cập nhật dữ liệu.
        if (!CanChangeGameplayInventory() || !HasConfirmedThiefRole())
            return 0;

        if (MangoCount <= 0)
        {
            Debug.Log("[Mango Deposit] Túi đang trống.", this);
            return 0;
        }

        int amount = MangoCount;

        DepositedMangoCount += amount;
        MangoCount = 0;
        NotifyInventoryChanged();

        Debug.Log(
            $"[Mango Deposit] {name} giao {amount} quả | " +
            $"Đã giao cá nhân={DepositedMangoCount} | " +
            $"Túi hiện tại={MangoCount}",
            this
        );

        return amount;
    }

    private void OnInventoryChanged()
    {
        NotifyInventoryChanged();
    }

    private void NotifyInventoryChanged()
    {
        if (Object != null && Object.IsValid)
            AnyInventoryChanged?.Invoke(this);
    }

    private bool CanChangeGameplayInventory() =>
        Object != null && Object.IsValid && Object.HasStateAuthority && Runner != null && Runner.IsRunning &&
        NetworkMatchState.IsRunnerInPlayingPhase(Runner);

    private bool HasConfirmedThiefRole()
    {
        NetworkPlayerRoleState roleState = GetComponent<NetworkPlayerRoleState>();
        return roleState != null && roleState.IsRoleConfirmed && roleState.IsThief;
    }
}
