
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.Events;
using Assets.Scripts.GameManager;

namespace OnlineGarden
{
/// <summary>
/// Attach to the root of every player that dogs and skills can target.
/// </summary>
[DisallowMultipleComponent]
public class GardenPlayer : NetworkBehaviour
{
    private static readonly HashSet<GardenPlayer> players =
        new HashSet<GardenPlayer>();

    public static IEnumerable<GardenPlayer> ActivePlayers => players;

    private NetworkPlayerRoleState roleState;
    private NetworkPlayerController playerController;

    [Header("Health")]
    [Min(1f)]
    public float maxHealth = 100f;

    public UnityEvent onDamaged = new UnityEvent();
    public UnityEvent onDied = new UnityEvent();
    public UnityEvent onRooted = new UnityEvent();

    [Networked]
    public float Health { get; private set; }

    public bool IsAlive => Health > 0f;

    public bool IsRooted =>
        Runner != null
            ? Runner.SimulationTime < RootedUntil
            : Time.time < rootedUntil;

    public bool CanMove => IsAlive && !IsRooted;

    private float rootedUntil;

    [Networked]
    private float RootedUntil { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry()
    {
        players.Clear();
    }

    private void Awake()
    {
        // Chỉ cache các component Unity tại đây.
        // Không đọc hoặc ghi Networked Properties trong Awake().
        roleState = GetComponent<NetworkPlayerRoleState>();
        playerController = GetComponent<NetworkPlayerController>();
    }

    public override void Spawned()
    {
        // Chỉ State Authority được khởi tạo Networked Properties.
        if (Object.HasStateAuthority)
        {
            Health = Mathf.Max(1f, maxHealth);
            RootedUntil = 0f;
        }

        // Làm mới component references nếu cần.
        if (roleState == null)
            roleState = GetComponent<NetworkPlayerRoleState>();

        if (playerController == null)
            playerController = GetComponent<NetworkPlayerController>();
    }

    private void OnEnable()
    {
        players.Add(this);
    }

    private void OnDisable()
    {
        players.Remove(this);
    }

    public bool CanBeTargetedBy(GardenPlayer owner)
    {
        if (owner == null || this == owner || !isActiveAndEnabled || !IsAlive)
            return false;

        if (roleState == null)
            roleState = GetComponent<NetworkPlayerRoleState>();
        if (roleState == null || !roleState.IsThief)
            return false;

        if (playerController == null)
            playerController = GetComponent<NetworkPlayerController>();
        if (playerController != null &&
            (playerController.IsDead || playerController.IsCaptured || playerController.IsDowned || playerController.IsBeingCarried))
            return false;

        return true;
    }


    public void TakeOwnerDamage(float damage, GardenPlayer attacker)
    {
        if (!IsAlive || damage <= 0f || attacker == null)
            return;

        // Chỉ State Authority xử lý đòn đánh.
        if (Object == null ||
            !Object.IsValid ||
            !Object.HasStateAuthority)
        {
            return;
        }

        if (roleState == null)
            roleState = GetComponent<NetworkPlayerRoleState>();

        if (roleState == null || !roleState.IsThief)
            return;

        if (playerController == null)
            playerController = GetComponent<NetworkPlayerController>();

        if (playerController == null)
            return;

        // Mỗi đòn Owner đánh trúng chỉ mất đúng một trái tim.
        // Không gọi TryBlockOwnerHit.
        // Không trừ Health 100/100 tại đây.
        bool hitAccepted = playerController.RegisterOwnerHit(attacker);

        if (!hitAccepted)
            return;

        // Giữ sự kiện phản hồi khi nhân vật bị đánh.
        onDamaged.Invoke();

        Debug.Log(
            $"[GardenPlayer] Owner hit accepted: {name} | " +
            $"Remaining hearts: {playerController.CurrentHeartsForHUD}",
            this
        );
    }


    public void TakeDamage(float damage)
    {
        if (!IsAlive || damage <= 0f)
            return;

        if (Object == null ||
            !Object.IsValid ||
            !Object.HasStateAuthority)
        {
            return;
        }

        // No damage before official gameplay starts.
        if (!NetworkMatchState.IsRunnerInPlayingPhase(Runner))
            return;

        Health = Mathf.Max(0f, Health - damage);

        onDamaged.Invoke();

        if (!IsAlive)
            onDied.Invoke();
    }

    public void Root(float duration)
    {
        if (!IsAlive || duration <= 0f)
            return;

        if (Object == null ||
            !Object.IsValid ||
            !Object.HasStateAuthority)
        {
            return;
        }

        float currentTime = Runner != null
            ? (float)Runner.SimulationTime
            : Time.time;

        float until = currentTime + duration;

        if (Runner != null)
        {
            RootedUntil = Mathf.Max(RootedUntil, until);
        }
        else
        {
            rootedUntil = Mathf.Max(rootedUntil, until);
        }

        onRooted.Invoke();
    }
}
}
