
using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace Assets.Scripts.GameManager
{
    public enum NetworkMatchPhase
    {
        NotStarted = 0,
        Preparing = 1,
        Playing = 2,
        Finished = 3,
        Aborted = 4
    }

    public enum NetworkMatchOutcome
    {
        None = 0,
        ThievesWin = 1,
        OrchardOwnerWins = 2
    }

    public sealed class NetworkMatchState : NetworkBehaviour
    {
        public static event System.Action<NetworkMatchState> PhaseChanged;
        public static event System.Action<NetworkMatchState, string> TreeHarvestStarted;
        public static event System.Action<NetworkMatchState, int, string> ThiefCaptured;
        public static event System.Action<NetworkMatchState, int, int> ThiefRescued;
        public static event System.Action<NetworkMatchState, int> ThiefEliminated;
        public static event System.Action<NetworkMatchState, int, int> TeamMangoGoalReached;
        public static event System.Action<NetworkMatchState, string> EscapeExitAvailable;
        public static event System.Action<NetworkMatchState, Vector3> TrapAlarmTriggered;
        public static event System.Action<NetworkMatchState> ReturnToLobbyRequested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticEvents()
        {
            PhaseChanged = null;
            TreeHarvestStarted = null;
            ThiefCaptured = null;
            ThiefRescued = null;
            ThiefEliminated = null;
            TeamMangoGoalReached = null;
            EscapeExitAvailable = null;
            TrapAlarmTriggered = null;
            ReturnToLobbyRequested = null;
        }

        public const float PreparingDurationSeconds = 15f;
        public const float PlayingDurationSeconds = 8f * 60f;

        private static readonly ThiefCardType[] AvailableCards =
        {
            ThiefCardType.Speed,
            ThiefCardType.OneHitGuard,
            ThiefCardType.ExtraStamina,
            ThiefCardType.ObstacleVault
        };

        [Networked, OnChangedRender(nameof(OnPhaseChanged))] public NetworkMatchPhase Phase { get; private set; }
        [Networked, OnChangedRender(nameof(OnPhaseChanged))] public NetworkMatchOutcome Outcome { get; private set; }
        [Networked] private NetworkBool GameplayReady { get; set; }
        [Networked] private TickTimer PreparingTimer { get; set; }
        [Networked] private TickTimer PlayingTimer { get; set; }
        [Networked] public NetworkBool IsEscapeActivated { get; private set; }
        [Networked] public int OriginalThiefCount { get; private set; }
        [Networked] public int RequiredMangoGoal { get; private set; }
        [Networked] public int FinalDepositedMangoes { get; private set; }
        [Networked] public int FinalHarvestedMangoes { get; private set; }
        [Networked] public int FinalSurvivingThieves { get; private set; }
        [Networked] public int FinalEliminatedThieves { get; private set; }
        [Networked] public int FinalCapturedThieves { get; private set; }

        private TickTimer outcomeCheckTimer;

        public override void Spawned()
        {
            NotifyPhaseChanged();
        }

        public bool IsGameplayReady => GameplayReady;

        public bool IsPreparationComplete =>
            Phase == NetworkMatchPhase.Preparing &&
            RunnerIsRunning &&
            PreparingTimer.Expired(Runner);

        public bool IsWaitingForGameplayReady =>
            IsPreparationComplete && !GameplayReady;

        public float PreparingTimeRemaining =>
            GetRemainingSeconds(Phase == NetworkMatchPhase.Preparing ? PreparingTimer : default);

        public float PlayingTimeRemaining =>
            GetRemainingSeconds(Phase == NetworkMatchPhase.Playing ? PlayingTimer : default);

        private bool RunnerIsRunning => Runner != null && Runner.IsRunning;

        public static NetworkMatchState FindForRunner(NetworkRunner runner)
        {
            if (runner == null || !runner.IsRunning) return null;

            NetworkMatchState found = null;
            NetworkMatchState[] states = FindObjectsByType<NetworkMatchState>(FindObjectsSortMode.None);

            foreach (NetworkMatchState candidate in states)
            {
                if (candidate == null || candidate.Runner != runner ||
                    candidate.Object == null || !candidate.Object.IsValid)
                    continue;

                if (found != null) return null;
                found = candidate;
            }

            return found;
        }

        public static bool IsRunnerInPlayingPhase(NetworkRunner runner)
        {
            NetworkMatchState found = FindForRunner(runner);
            return found != null && found.Phase == NetworkMatchPhase.Playing;
        }

        public bool TryBeginPreparing()
        {
            if (!HasStateAuthority || !RunnerIsRunning ||
                Phase != NetworkMatchPhase.NotStarted ||
                Outcome != NetworkMatchOutcome.None)
                return false;

            GameplayReady = false;
            PlayingTimer = default;
            PreparingTimer = TickTimer.CreateFromSeconds(Runner, PreparingDurationSeconds);
            Phase = NetworkMatchPhase.Preparing;
            NotifyPhaseChanged();

            Debug.Log($"[Match] Preparing started. Card selection time: {PreparingDurationSeconds}s.");
            return true;
        }

        public bool ConfirmGameplayReady()
        {
            if (!HasStateAuthority || !RunnerIsRunning ||
                Phase != NetworkMatchPhase.Preparing || GameplayReady)
                return false;

            GameplayReady = true;
            Debug.Log("[Match] Gameplay setup is ready.");
            return true;
        }

        /// <summary>
        /// Checks whether a card is available to a specific Thief.
        /// The requester's own current selection does not block changing their card.
        /// </summary>
        public bool IsCardAvailable(ThiefCardUpgrade requester, ThiefCardType card)
        {
            if (requester == null || !IsValidCard(card)) return false;

            ThiefCardUpgrade[] upgrades = FindObjectsByType<ThiefCardUpgrade>(FindObjectsSortMode.None);

            foreach (ThiefCardUpgrade upgrade in upgrades)
            {
                if (upgrade == null || upgrade == requester ||
                    upgrade.Runner != Runner ||
                    upgrade.Object == null || !upgrade.Object.IsValid ||
                    !upgrade.IsThief || !upgrade.HasSelectedCard)
                    continue;

                if (upgrade.SelectedCard == card) return false;
            }

            return true;
        }

        /// <summary>
        /// True only when every Thief in this Runner has a confirmed card.
        /// </summary>
        public bool AreAllThievesSelected()
        {
            if (!RunnerIsRunning) return false;

            ThiefCardUpgrade[] upgrades = FindObjectsByType<ThiefCardUpgrade>(FindObjectsSortMode.None);
            int thiefCount = 0;

            foreach (ThiefCardUpgrade upgrade in upgrades)
            {
                if (upgrade == null || upgrade.Runner != Runner ||
                    upgrade.Object == null || !upgrade.Object.IsValid ||
                    !upgrade.IsThief)
                    continue;

                thiefCount++;
                if (!upgrade.HasSelectedCard) return false;
            }

            return thiefCount > 0;
        }

        /// <summary>
        /// Host assigns a random card that nobody else has selected to each unselected Thief.
        /// </summary>
        private void AssignDefaultCardsToUnselectedThieves()
        {
            if (!HasStateAuthority || !RunnerIsRunning ||
                Phase != NetworkMatchPhase.Preparing)
                return;

            ThiefCardUpgrade[] upgrades = FindObjectsByType<ThiefCardUpgrade>(FindObjectsSortMode.None);

            foreach (ThiefCardUpgrade upgrade in upgrades)
            {
                if (upgrade == null || upgrade.Runner != Runner ||
                    upgrade.Object == null || !upgrade.Object.IsValid ||
                    !upgrade.IsThief || upgrade.HasSelectedCard)
                    continue;

                List<ThiefCardType> available = new List<ThiefCardType>();

                foreach (ThiefCardType card in AvailableCards)
                {
                    if (IsCardAvailable(upgrade, card))
                        available.Add(card);
                }

                if (available.Count == 0)
                {
                    Debug.LogError($"[Match] No unselected card is available for {upgrade.name}.");
                    continue;
                }

                ThiefCardType assignedCard = available[Random.Range(0, available.Count)];
                upgrade.AssignDefaultCard(assignedCard);
            }
        }

        public bool TryStartPlaying()
        {
            if (!HasStateAuthority || !RunnerIsRunning ||
                Phase != NetworkMatchPhase.Preparing ||
                !GameplayReady || !PreparingTimer.Expired(Runner))
                return false;

            AssignDefaultCardsToUnselectedThieves();

            if (!AreAllThievesSelected())
            {
                Debug.LogWarning("[Match] Cannot start: some Thieves still do not have a card.");
                return false;
            }

            StartPlayingOnStateAuthority();
            return true;
        }

        private void StartPlayingOnStateAuthority()
        {
            if (!HasStateAuthority || Phase != NetworkMatchPhase.Preparing ||
                !GameplayReady || !AreAllThievesSelected())
                return;

            PreparingTimer = default;
            PlayingTimer = TickTimer.CreateFromSeconds(Runner, PlayingDurationSeconds);
            IsEscapeActivated = false;
            RequiredMangoGoal = NetworkPlayerData.TeamMangoGoal;
            OriginalThiefCount = CountConfirmedThievesOnRunner();
            FinalDepositedMangoes = 0;
            FinalHarvestedMangoes = 0;
            FinalSurvivingThieves = OriginalThiefCount;
            FinalEliminatedThieves = 0;
            FinalCapturedThieves = 0;
            outcomeCheckTimer = TickTimer.CreateFromSeconds(Runner, 0.2f);
            Phase = NetworkMatchPhase.Playing;
            NotifyPhaseChanged();

            Debug.Log($"[Match] All Thieves have cards. Match is now Playing. OriginalThiefCount={OriginalThiefCount}");
        }

        public bool TryFinish(NetworkMatchOutcome outcome)
        {
            if (!HasStateAuthority || !RunnerIsRunning ||
                Phase != NetworkMatchPhase.Playing ||
                Outcome != NetworkMatchOutcome.None ||
                (outcome != NetworkMatchOutcome.ThievesWin &&
                 outcome != NetworkMatchOutcome.OrchardOwnerWins))
                return false;

            FinishOnStateAuthority(outcome);
            return true;
        }

        public bool TryAbortBeforePlaying()
        {
            if (!HasStateAuthority || !RunnerIsRunning ||
                Outcome != NetworkMatchOutcome.None ||
                (Phase != NetworkMatchPhase.NotStarted &&
                 Phase != NetworkMatchPhase.Preparing))
                return false;

            PreparingTimer = default;
            PlayingTimer = default;
            GameplayReady = false;
            Phase = NetworkMatchPhase.Aborted;
            NotifyPhaseChanged();
            return true;
        }
        public bool TryFinalizeThiefCards()
        {
            if (!HasStateAuthority || !RunnerIsRunning)
            {
                Debug.LogWarning(
                    "[CardFinalize] Failed: No State Authority or Runner.");
                return false;
            }

            if (Phase != NetworkMatchPhase.Preparing)
            {
                Debug.LogWarning(
                    $"[CardFinalize] Failed: Wrong phase. Phase={Phase}");
                return false;
            }

            if (!PreparingTimer.Expired(Runner))
            {
                Debug.LogWarning(
                    "[CardFinalize] Preparing timer has not expired.");
                return false;
            }

            Debug.Log(
                "[CardFinalize] Timer expired. Assigning default cards...");

            AssignDefaultCardsToUnselectedThieves();

            if (!AreAllThievesSelected())
            {
                Debug.LogError(
                    "[CardFinalize] Failed: Some Thieves have no selected card.");
                return false;
            }

            Debug.Log(
                "[CardFinalize] SUCCESS: All Thief cards finalized.");
            return true;
        }

        public override void FixedUpdateNetwork()
        {
            if (!HasStateAuthority || !RunnerIsRunning) return;

            if (Phase == NetworkMatchPhase.Preparing && PreparingTimer.Expired(Runner))
            {
                AssignDefaultCardsToUnselectedThieves();

                if (GameplayReady && AreAllThievesSelected())
                    StartPlayingOnStateAuthority();

                return;
            }

            if (Phase == NetworkMatchPhase.Playing)
            {
                if (OriginalThiefCount <= 0)
                    OriginalThiefCount = CountConfirmedThievesOnRunner();

                if (outcomeCheckTimer.ExpiredOrNotRunning(Runner))
                {
                    outcomeCheckTimer = TickTimer.CreateFromSeconds(Runner, 0.2f);
                    EvaluateAuthoritativeMatchOutcome();
                    if (Phase != NetworkMatchPhase.Playing)
                        return;
                }

                if (PlayingTimer.Expired(Runner))
                    FinishOnStateAuthority(NetworkMatchOutcome.OrchardOwnerWins);
            }
        }

        private void EvaluateAuthoritativeMatchOutcome()
        {
            if (!HasStateAuthority || !RunnerIsRunning ||
                Phase != NetworkMatchPhase.Playing ||
                Outcome != NetworkMatchOutcome.None)
            {
                return;
            }

            GatherCurrentThiefStats(
                out int totalPresentThieves,
                out int livingThieves,
                out int deadThieves,
                out int capturedLivingThieves,
                out int activeUnboundThieves,
                out bool allLivingReadyAndInEscape);

            int originalCount = Mathf.Max(OriginalThiefCount, totalPresentThieves);
            if (originalCount > OriginalThiefCount)
                OriginalThiefCount = originalCount;

            // Priority 1 (Deterministic): Thief Victory when objective delivered, escape active,
            // at least one living Thief remains, and EVERY living Thief is ready & inside an escape zone.
            if (IsEscapeActivated && livingThieves > 0 && allLivingReadyAndInEscape)
            {
                FinishOnStateAuthority(NetworkMatchOutcome.ThievesWin);
                return;
            }

            // Priority 2: Owner Victory when all Thieves are captured/eliminated (no Thief can continue).
            if (originalCount > 0 && (livingThieves == 0 || activeUnboundThieves == 0))
            {
                FinishOnStateAuthority(NetworkMatchOutcome.OrchardOwnerWins);
            }
        }

        private int CountConfirmedThievesOnRunner()
        {
            GatherCurrentThiefStats(out int total, out _, out _, out _, out _, out _);
            return total;
        }

        private void GatherCurrentThiefStats(
            out int totalPresentThieves,
            out int livingThieves,
            out int deadThieves,
            out int capturedLivingThieves,
            out int activeUnboundThieves,
            out bool allLivingReadyAndInEscape)
        {
            totalPresentThieves = 0;
            livingThieves = 0;
            deadThieves = 0;
            capturedLivingThieves = 0;
            activeUnboundThieves = 0;
            allLivingReadyAndInEscape = true;

            if (!RunnerIsRunning)
            {
                allLivingReadyAndInEscape = false;
                return;
            }

            NetworkPlayerController[] players = FindObjectsByType<NetworkPlayerController>(FindObjectsSortMode.None);
            for (int i = 0; i < players.Length; i++)
            {
                NetworkPlayerController player = players[i];
                if (player == null || player.Runner != Runner ||
                    player.Object == null || !player.Object.IsValid)
                {
                    continue;
                }

                NetworkPlayerRoleState roleState = player.GetComponent<NetworkPlayerRoleState>();
                if (roleState == null || roleState.Object == null || !roleState.Object.IsValid ||
                    !roleState.IsRoleConfirmed || !roleState.IsThief)
                {
                    continue;
                }

                totalPresentThieves++;

                if (player.IsDead)
                {
                    deadThieves++;
                    continue;
                }

                livingThieves++;

                if (player.IsCaptured)
                    capturedLivingThieves++;
                else
                    activeUnboundThieves++;

                if (!player.IsReadyToEscapeForMatch || !ThiefEscapeZone.IsPlayerInsideAnyZone(player))
                    allLivingReadyAndInEscape = false;
            }

            if (livingThieves == 0)
                allLivingReadyAndInEscape = false;
        }

        private void SnapshotFinalMatchStatistics()
        {
            GatherCurrentThiefStats(
                out int totalPresentThieves,
                out int livingThieves,
                out int deadThieves,
                out int capturedLivingThieves,
                out _,
                out _);

            int originalCount = Mathf.Max(OriginalThiefCount, totalPresentThieves);
            if (originalCount > OriginalThiefCount)
                OriginalThiefCount = originalCount;

            int disconnectedThieves = Mathf.Max(0, originalCount - totalPresentThieves);
            int totalEliminated = Mathf.Clamp(deadThieves + disconnectedThieves, 0, originalCount);
            int totalSurvivors = Mathf.Clamp(livingThieves, 0, originalCount);
            int totalCapturedOrEliminated = Mathf.Clamp(capturedLivingThieves + totalEliminated, 0, originalCount);

            int deposited = 0;
            int harvested = 0;
            NetworkPlayerData[] allData = FindObjectsByType<NetworkPlayerData>(FindObjectsSortMode.None);
            for (int i = 0; i < allData.Length; i++)
            {
                NetworkPlayerData data = allData[i];
                if (data == null || data.Runner != Runner || data.Object == null || !data.Object.IsValid)
                    continue;

                NetworkPlayerRoleState roleState = data.GetComponent<NetworkPlayerRoleState>();
                if (roleState != null && roleState.Object != null && roleState.Object.IsValid &&
                    roleState.IsRoleConfirmed && !roleState.IsThief)
                {
                    continue;
                }

                deposited += Mathf.Max(0, data.DepositedMangoCount);
                harvested += Mathf.Max(0, data.HarvestedMangoCount);
            }

            RequiredMangoGoal = NetworkPlayerData.TeamMangoGoal;
            FinalDepositedMangoes = deposited;
            FinalHarvestedMangoes = Mathf.Max(harvested, deposited);
            FinalSurvivingThieves = totalSurvivors;
            FinalEliminatedThieves = totalEliminated;
            FinalCapturedThieves = totalCapturedOrEliminated;
        }

        private float GetRemainingSeconds(TickTimer timer)
        {
            if (!RunnerIsRunning) return 0f;

            float? remaining = timer.RemainingTime(Runner);
            return remaining.HasValue && remaining.Value > 0f ? remaining.Value : 0f;
        }

        private static bool IsValidCard(ThiefCardType card)
        {
            return card >= ThiefCardType.Speed &&
                   card <= ThiefCardType.ObstacleVault;
        }

        private void FinishOnStateAuthority(NetworkMatchOutcome outcome)
        {
            if (!HasStateAuthority || Phase != NetworkMatchPhase.Playing ||
                Outcome != NetworkMatchOutcome.None)
                return;

            SnapshotFinalMatchStatistics();
            Outcome = outcome;
            PreparingTimer = default;
            PlayingTimer = default;
            Phase = NetworkMatchPhase.Finished;
            NotifyPhaseChanged();

            Debug.Log(
                $"[Match] Finished! Outcome={Outcome} | Mangoes={FinalDepositedMangoes}/{RequiredMangoGoal} " +
                $"(Harvested={FinalHarvestedMangoes}) | Survivors={FinalSurvivingThieves}/{OriginalThiefCount} | " +
                $"Eliminated={FinalEliminatedThieves} | Captured={FinalCapturedThieves}",
                this);
        }

        public void ActivateEscapeOnStateAuthority(int totalDeposited, int goal, string exitLocationDescription)
        {
            if (!HasStateAuthority || !RunnerIsRunning || Phase != NetworkMatchPhase.Playing)
                return;

            if (IsEscapeActivated)
                return;

            IsEscapeActivated = true;
            RequiredMangoGoal = Mathf.Max(1, goal);
            BroadcastTeamMangoGoalReached(totalDeposited, RequiredMangoGoal);
            BroadcastEscapeExitAvailable(exitLocationDescription);
            EvaluateAuthoritativeMatchOutcome();
        }

        public void BroadcastThiefEliminated(int eliminatedPlayerId)
        {
            if (!HasStateAuthority || !RunnerIsRunning || Phase != NetworkMatchPhase.Playing)
                return;

            RPC_NotifyThiefEliminated(eliminatedPlayerId);
            EvaluateAuthoritativeMatchOutcome();
        }

        public void RequestReturnToLobbyFromAnyClient()
        {
            if (!RunnerIsRunning || Object == null || !Object.IsValid)
                return;

            if (Phase != NetworkMatchPhase.Finished && Phase != NetworkMatchPhase.Aborted)
                return;

            if (HasStateAuthority)
                ReturnToLobbyRequested?.Invoke(this);
            else
                RPC_RequestReturnToLobby();
        }

        public void BroadcastTreeHarvestStarted(string treeName)
        {
            if (!HasStateAuthority || !RunnerIsRunning || Phase != NetworkMatchPhase.Playing)
                return;

            string safeName = string.IsNullOrWhiteSpace(treeName) ? "cây xoài" : treeName.Trim();
            RPC_NotifyTreeHarvestStarted(safeName);
        }

        public void BroadcastThiefCaptured(int capturedPlayerId, string treeName)
        {
            if (!HasStateAuthority || !RunnerIsRunning || Phase != NetworkMatchPhase.Playing)
                return;

            string safeName = string.IsNullOrWhiteSpace(treeName) ? string.Empty : treeName.Trim();
            RPC_NotifyThiefCaptured(capturedPlayerId, safeName);
        }

        public void BroadcastThiefRescued(int rescuerPlayerId, int rescuedPlayerId)
        {
            if (!HasStateAuthority || !RunnerIsRunning || Phase != NetworkMatchPhase.Playing)
                return;

            RPC_NotifyThiefRescued(rescuerPlayerId, rescuedPlayerId);
        }

        public void BroadcastTeamMangoGoalReached(int totalDeposited, int goal)
        {
            if (!HasStateAuthority || !RunnerIsRunning)
                return;

            RPC_NotifyTeamMangoGoalReached(totalDeposited, goal);
        }

        public void BroadcastEscapeExitAvailable(string exitLocationDescription)
        {
            if (!HasStateAuthority || !RunnerIsRunning)
                return;

            RPC_NotifyEscapeExitAvailable(exitLocationDescription ?? string.Empty);
        }

        public void BroadcastTrapAlarmTriggered(Vector3 alarmPosition)
        {
            if (!HasStateAuthority || !RunnerIsRunning || Phase != NetworkMatchPhase.Playing)
                return;

            RPC_NotifyTrapAlarmTriggered(alarmPosition);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_NotifyTreeHarvestStarted(string treeName)
        {
            if (Object != null && Object.IsValid)
                TreeHarvestStarted?.Invoke(this, treeName);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_NotifyThiefCaptured(int capturedPlayerId, string treeName)
        {
            if (Object != null && Object.IsValid)
                ThiefCaptured?.Invoke(this, capturedPlayerId, treeName);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_NotifyThiefRescued(int rescuerPlayerId, int rescuedPlayerId)
        {
            if (Object != null && Object.IsValid)
                ThiefRescued?.Invoke(this, rescuerPlayerId, rescuedPlayerId);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_NotifyTeamMangoGoalReached(int totalDeposited, int goal)
        {
            if (Object != null && Object.IsValid)
                TeamMangoGoalReached?.Invoke(this, totalDeposited, goal);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_NotifyEscapeExitAvailable(string exitLocationDescription)
        {
            if (Object != null && Object.IsValid)
                EscapeExitAvailable?.Invoke(this, exitLocationDescription);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_NotifyThiefEliminated(int eliminatedPlayerId)
        {
            if (Object != null && Object.IsValid)
                ThiefEliminated?.Invoke(this, eliminatedPlayerId);
        }

        [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
        private void RPC_NotifyTrapAlarmTriggered(Vector3 alarmPosition)
        {
            if (Object != null && Object.IsValid)
                TrapAlarmTriggered?.Invoke(this, alarmPosition);
        }

        [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
        private void RPC_RequestReturnToLobby()
        {
            if (!HasStateAuthority || Object == null || !Object.IsValid)
                return;

            if (Phase == NetworkMatchPhase.Finished || Phase == NetworkMatchPhase.Aborted)
                ReturnToLobbyRequested?.Invoke(this);
        }

        private void OnPhaseChanged()
        {
            NotifyPhaseChanged();
        }

        private void NotifyPhaseChanged()
        {
            if (Object != null && Object.IsValid)
                PhaseChanged?.Invoke(this);
        }
    }
}
