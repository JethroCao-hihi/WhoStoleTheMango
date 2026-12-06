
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
        [Networked] public NetworkMatchOutcome Outcome { get; private set; }
        [Networked] private NetworkBool GameplayReady { get; set; }
        [Networked] private TickTimer PreparingTimer { get; set; }
        [Networked] private TickTimer PlayingTimer { get; set; }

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

        public static bool IsRunnerInPlayingPhase(NetworkRunner runner)
        {
            if (runner == null || !runner.IsRunning) return false;

            NetworkMatchState found = null;
            NetworkMatchState[] states = FindObjectsByType<NetworkMatchState>(FindObjectsSortMode.None);

            foreach (NetworkMatchState candidate in states)
            {
                if (candidate == null || candidate.Runner != runner ||
                    candidate.Object == null || !candidate.Object.IsValid)
                    continue;

                if (found != null) return false;
                found = candidate;
            }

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
            Phase = NetworkMatchPhase.Playing;
            NotifyPhaseChanged();

            Debug.Log("[Match] All Thieves have cards. Match is now Playing.");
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

            if (Phase == NetworkMatchPhase.Playing && PlayingTimer.Expired(Runner))
                FinishOnStateAuthority(NetworkMatchOutcome.OrchardOwnerWins);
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

            Outcome = outcome;
            PreparingTimer = default;
            PlayingTimer = default;
            Phase = NetworkMatchPhase.Finished;
            NotifyPhaseChanged();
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
