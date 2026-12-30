using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Assets.Scripts.GameManager;
using Fusion;
using Fusion.Sockets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace MangoHeist.Networking
{
    public enum PhotonLobbyState
    {
        Idle,
        Connecting,
        InRoom,
        ShuttingDown,
        Error
    }

    /// <summary>
    /// Owns the production Runner, Lobby role roster, synchronized scene flow, and pre-play readiness.
    /// PhotonConnectionTest remains a separate diagnostic tool and is rejected if its Runner exists.
    /// </summary>
    public sealed class PhotonLobbyManager : MonoBehaviour, INetworkRunnerCallbacks
    {
        // Official production limits.
        public const int MaximumPlayers = 5;
        private const int MaximumThieves = MaximumPlayers - 1;

        // TEST MODES:
        // Two-player demo: 1 Owner + 1 Thief.
        // Three-player demo: 1 Owner + 2 Thieves.
        // Both false: Official mode, 1 Owner + 4 Thieves.
        public const bool UseTwoPlayerDemo = false;
        public const bool UseThreePlayerDemo = true;

        public static int RequiredOwners => 1;

        public static int RequiredThieves =>
            UseThreePlayerDemo ? 2 :
            UseTwoPlayerDemo ? 1 :
            MaximumThieves;

        public static int RequiredPlayers =>
            RequiredOwners + RequiredThieves;

        public static int RoomCapacity => RequiredPlayers;

        private const float MatchReadinessTimeoutSeconds = 30f;
        private const float LobbyReturnLoadTimeoutSeconds = 30f;
        private const float LobbyReturnAckTimeoutSeconds = 15f;
        private const string MenuSceneName = "MenuScene";
        private const string LobbySceneName = "LobbyScene";
        private const string LobbyScenePath = "Assets/Scenes/phan MInh/LobbyScene.unity";
        private const string GameSceneName = "GameScene";
        private const string GameScenePath = "Assets/Scenes/phan MInh/GameScene.unity";

        private static int ResolveSceneBuildIndex(string preferredPath, string sceneName)
        {
            int exactIndex = SceneUtility.GetBuildIndexByScenePath(preferredPath);
            if (exactIndex >= 0)
                return exactIndex;

            string suffix = "/" + sceneName + ".unity";
            int count = SceneManager.sceneCountInBuildSettings;
            for (int i = 0; i < count; i++)
            {
                string path = SceneUtility.GetScenePathByBuildIndex(i);
                if (!string.IsNullOrEmpty(path) &&
                    (path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(System.IO.Path.GetFileNameWithoutExtension(path), sceneName, StringComparison.OrdinalIgnoreCase)))
                {
                    return i;
                }
            }

            return -1;
        }
        private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        // Protocol v5 adds per-client build identity and the complete locally
        // observed roster to readiness diagnostics. Bump this whenever wire
        // layout or ReliableKey channel semantics change so stale v4 builds fail
        // closed instead of appearing to share the same protocol.
        private const byte RoleProtocolVersion = 5;
        private const string ProtocolBuildTag = "WhoStoleTheMango-RoleRoster-v5";
        private const byte RoleRequestMessageType = 1;
        private const byte RoleRosterMessageType = 2;
        private const byte RoleRosterRequestMessageType = 9;
        private const byte MatchReadinessChallengeMessageType = 3;
        private const byte MatchReadinessAckMessageType = 4;
        private const byte MatchReadinessFailedMessageType = 5;
        private const byte MatchReadinessDiagnosticMessageType = 10;
        private const byte RoleRosterAppliedAckMessageType = 11;
        private const byte LobbyReturnChallengeMessageType = 6;
        private const byte LobbyReturnAckMessageType = 7;
        private const byte LobbyReturnCompleteMessageType = 8;
        private const byte UnselectedRoleCode = byte.MaxValue;
        private const int RoleRosterHeaderSize = 21;
        private const int RoleRosterEntrySize = 5;
        private const int RoleRosterTargetPlayerIdOffset = 9;
        private const int RoleRosterRevisionOffset = 13;
        private const int RoleRosterHashOffset = 17;
        private const int ReliableDataKeyMagic = 0x574D524C;
        private const int RoleRequestChannel = 0x52455135;
        private const int RoleRosterChannel = 0x52535435;
        private const int RoleRosterAckChannel = 0x52414B35;
        private const int HostToClientMatchChannel = 0x484D4335;
        private const int ClientToHostMatchChannel = 0x434D4335;
        private const int ReadinessDiagnosticChannel = 0x52444735;
        private const int ClientDiagnosticMetricsSize = 25;
        private const int MaximumBuildInfoBytes = 128;

        [Flags]
        private enum ClientReadinessDiagnosticFlags : ushort
        {
            SceneLoaded = 1 << 0,
            ChallengeReceived = 1 << 1,
            NetworkMatchStateValid = 1 << 2,
            PlayerSpawnerReady = 1 << 3,
            PlayerObjectsReady = 1 << 4,
            InitialMangoesReady = 1 << 5
        }

        private enum ClientReadinessAckStatus : byte
        {
            NotSent = 0,
            Sent = 1,
            Failed = 2
        }

        private enum RoleSnapshotRejectReason : byte
        {
            None,
            NoCallback,
            WrongReliableKey,
            WrongRunner,
            RunnerStopped,
            ServerInstance,
            UntrustedHostDownlink,
            PayloadTooShort,
            BadProtocolVersion,
            BadMessageType,
            InvalidStatus,
            InvalidRejection,
            InvalidEntryCountOrLength,
            InvalidRevision,
            StaleRevision,
            RosterDigestMismatch,
            SameRevisionRosterConflict,
            MembershipMismatchDeferred,
            PlayerIdNotActive,
            DuplicatePlayer,
            UnknownRoleCode,
            RoleCapacityExceeded
        }

        private enum ReadinessChallengeRejectReason : byte
        {
            None,
            NoCallback,
            WrongReliableKey,
            WrongRunner,
            RunnerStopped,
            ServerInstance,
            LocalPlayerNotActive,
            UntrustedHostDownlink,
            InvalidPayloadLength,
            BadProtocolVersion,
            InvalidAttemptId,
            StaleAttempt,
            UnsupportedMessageType
        }

        private sealed class ClientReadinessDiagnostic
        {
            public int AttemptId;
            public int HostAttemptId;
            public ClientReadinessDiagnosticFlags Flags;
            public int AcceptedRoles;
            public byte LocalRoleCode;
            public ClientReadinessAckStatus AckStatus;
            public byte PhaseCode;
            public ushort RoleSnapshotCallbackCount;
            public ushort RoleSnapshotAppliedCount;
            public RoleSnapshotRejectReason RoleSnapshotRejectedReason;
            public ushort ReadinessChallengeCallbackCount;
            public ReadinessChallengeRejectReason ReadinessChallengeRejectedReason;
            public int LastReliableSenderPlayerId;
            public int LastReliableSenderRawEncoded;
            public bool LastReliableSenderIsReportingClient;
            public string LastReliableKey;
            public int RoleRosterRevision;
            public uint RoleRosterHash;
            public string BuildInfo;
            public string RoleMap;
            public string RoleMapValidation;
            public int TransferSequence;
            public double LastReceivedSimulationTime;
        }

        private enum RoleRequestStatus : byte
        {
            Snapshot = 0,
            Accepted = 1,
            Rejected = 2
        }

        private enum RoleRequestRejection : byte
        {
            None = 0,
            InvalidMessage = 1,
            InvalidRole = 2,
            PlayerNotInSession = 3,
            OwnerSlotTaken = 4,
            ThiefSlotsFull = 5,
            LobbyClosed = 6
        }

        private static PhotonLobbyManager instance;
        private readonly System.Threading.SemaphoreSlim lifecycleGate = new(1, 1);
        private readonly List<string> playerLabels = new();
        private readonly Dictionary<PlayerRef, NetworkPlayerTeam> acceptedRoleRoster = new();
        private readonly HashSet<PlayerRef> roleRosterRevisionAckedPlayers = new();
        private int roleRosterRevision;
        private int clientRoleRosterRevision;
        private int highestClientRoleRosterRevisionReceived;
        private uint clientRoleRosterHash;
        private int nextReliableTransferSequence;
        private byte[] pendingRoleRosterSnapshot;
        private PlayerRef pendingRoleRosterSender;
        private ReliableKey pendingRoleRosterKey;
        private float nextRoleRosterWaitDiagnosticTime;
        private float nextPendingRoleRosterApplyTime;
        private int pendingRoleRosterApplyAttempts;
        private float nextRoleRosterRequestTime;
        private int roleRosterRequestAttempts;
        private float nextHostRoleRosterResendTime;
        private const float RoleRosterRetryIntervalSeconds = 1.5f;
        private const float RoleRequestTimeoutSeconds = 5f;
        private const int MaximumRoleRosterRequestAttempts = 3;
        private const int MaximumPendingRoleRosterApplyAttempts = 10;
        private readonly HashSet<PlayerRef> matchReadyPlayers = new();
        private readonly Dictionary<PlayerRef, ClientReadinessDiagnostic> clientReadinessDiagnostics = new();
        private readonly HashSet<PlayerRef> lobbyReturnReadyPlayers = new();
        private NetworkRunner runner;
        private NetworkSceneManagerDefault networkSceneManager;
        private PlayerSpawner playerSpawner;
        private Assets.Scripts.GameManager.NetworkMatchState matchState;
        private MangoTree[] mangoTrees = Array.Empty<MangoTree>();
        private GameObject runnerRoot;
        private bool operationInProgress;
        private bool startGameRequested;
        private bool matchSceneLoadDoneLocally;
        private bool matchSceneReadyLocally;
        private bool clientGameSceneLoadInProgress;
        private bool readinessChallengeSent;
        private bool readinessAckSent;
        private bool readinessFailureSent;
        private bool readinessTimeoutActive;
        private double readinessDeadlineSimulationTime;
        private double nextReadinessResendSimulationTime;
        private float nextClientReadinessDiagnosticTime;
        private byte[] lastClientReadinessDiagnosticPayload;
        private float nextClientReadinessDiagnosticSampleTime;
        private float nextClientReadinessDiagnosticSendTime;
        private float nextClientReadinessDiagnosticFailureLogTime;
        private ushort roleSnapshotCallbackCount;
        private ushort roleSnapshotAppliedCount;
        private RoleSnapshotRejectReason roleSnapshotRejectedReason = RoleSnapshotRejectReason.NoCallback;
        private ushort readinessChallengeCallbackCount;
        private ReadinessChallengeRejectReason readinessChallengeRejectedReason = ReadinessChallengeRejectReason.NoCallback;
        private int lastReliableSenderPlayerId = -1;
        private int lastReliableSenderRawEncoded = int.MinValue;
        private string lastReliableKey = "None";
        private const float ClientReadinessDiagnosticSampleIntervalSeconds = 0.5f;
        private const float ClientReadinessDiagnosticReportIntervalSeconds = 2f;
        private const float ClientSceneObjectAttachTimeoutSeconds = 15f;
        private float clientSceneObjectAttachDeadline;
        private bool matchSceneSetupPending;
        private bool matchAbortRequested;
        private bool returnToLobbyRequested;
        private bool returnToLobbyLoadStarted;
        private bool postMatchLobbyReturn;
        private bool lobbySceneLoadDoneLocally;
        private bool lobbyReturnChallengeSent;
        private bool lobbyReturnAckSent;
        private bool clientLobbyReturnInProgress;
        private int clientLobbyReturnAttemptId;
        private int highestClientLobbyReturnAttemptId;
        private bool lobbyReturnAckTimeoutActive;
        private double lobbyReturnAckDeadlineSimulationTime;
        private double nextLobbyReturnResendSimulationTime;
        private double lobbySceneLoadDeadlineSimulationTime;
        private int matchStartAttemptId;
        private int clientReadinessAttemptId;
        private int highestClientReadinessAttemptId;
        private string matchSceneFailure;
        private string matchAbortReason;
        private bool leaveRequested;
        private bool shuttingDown;
        private bool unexpectedCleanupStarted;
        private string callbackFailure;
        private bool pendingInteract;
        private bool pendingHarvest;
        private bool pendingJump;
        private bool pendingDropMango;
        private bool pendingDebugGiveMango;
        private bool pendingGardenTrap;
        private bool pendingGardenDog;
        private bool pendingGardenSlipper;
        private bool pendingGardenDogPing;
        private Vector3 pendingGardenDogPingPosition;
        private bool sprintHeld;
        private bool crouchHeld;
        private bool rescueHeld;
        private Vector2 cachedMove;
        private bool roleRequestPending;
        private int roleRequestBaseRevision;
        private float roleRequestDeadline;
        private bool hasReceivedRoleRosterSnapshot;
        private bool roleRosterRequestSent;
        private bool roleRosterRequestSkipLogged;
        private string roleSelectionMessage = GetLobbyRoleSelectionPrompt();

        public static PhotonLobbyManager Existing => instance;
        public PhotonLobbyState State { get; private set; } = PhotonLobbyState.Idle;
        public string StatusMessage { get; private set; } = "Not connected";
        public string RoomCode { get; private set; } = string.Empty;
        public bool IsBusy => operationInProgress;
        public bool IsInRoom => State == PhotonLobbyState.InRoom && runner != null && runner.IsRunning;
        public bool IsHost => IsInRoom && runner.IsServer;
        public bool CanChooseRole => IsInRoom && !operationInProgress && !startGameRequested &&
                                     !clientLobbyReturnInProgress &&
                                     SceneManager.GetActiveScene().name == LobbySceneName;
        public bool IsRoleRequestPending => roleRequestPending;
        public int RoleRosterRevision => runner != null && runner.IsServer
            ? roleRosterRevision
            : clientRoleRosterRevision;
        public string RoleSelectionMessage => roleSelectionMessage;
        public string OwnerSlotStatus => GetOwnerSlotStatus();
        public string ThiefSlotStatus => $"Thief slots: {RequiredThieves - GetAssignedRoleCount(NetworkPlayerTeam.Thief)}/{RequiredThieves} open";
        public NetworkPlayerTeam? LocalAcceptedRole =>
            runner != null && acceptedRoleRoster.TryGetValue(runner.LocalPlayer, out NetworkPlayerTeam role)
                ? role
                : null;
        public bool HasValidRoleRoster => HasCompleteRoleRoster(runner);
        public bool CanStartGame => IsHost && !operationInProgress && !startGameRequested &&
                                    HasValidRoleRoster && HaveAllRemotePlayersAcknowledgedCurrentRoleRoster();
        public IReadOnlyList<string> PlayerLabels => playerLabels;
        public event Action Changed;

        public static PhotonLobbyManager EnsureInstance()
        {
            if (instance != null)
                return instance;

            instance = FindAnyObjectByType<PhotonLobbyManager>();
            if (instance != null)
                return instance;

            var root = new GameObject("[PhotonLobbyManager]");
            return root.AddComponent<PhotonLobbyManager>();
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Debug.LogWarning($"[RoleRoster][Manager] Destroying duplicate PhotonLobbyManager instance={GetHashCode()}, keeping instance={instance.GetHashCode()}.", this);
                Destroy(gameObject);
                return;
            }

            instance = this;
            Debug.Log($"[RoleRoster][Manager] Singleton established. Instance={GetHashCode()}, Object={name}.", this);
            DontDestroyOnLoad(gameObject);
            NetworkMatchState.ReturnToLobbyRequested -= HandleMatchReturnToLobbyRequested;
            NetworkMatchState.ReturnToLobbyRequested += HandleMatchReturnToLobbyRequested;
        }

        private void OnDestroy()
        {
            NetworkMatchState.ReturnToLobbyRequested -= HandleMatchReturnToLobbyRequested;
            if (instance == this)
                instance = null;
        }

        private void Update()
        {
            if (pendingRoleRosterSnapshot != null && runner != null && runner.IsRunning &&
                !runner.IsServer && Time.unscaledTime >= nextPendingRoleRosterApplyTime)
            {
                TryApplyPendingRoleRosterSnapshot(runner);
            }

            if (runner != null && runner.IsRunning && !runner.IsServer &&
                SceneManager.GetActiveScene().name == LobbySceneName &&
                !hasReceivedRoleRosterSnapshot && roleRosterRequestSent &&
                roleRosterRequestAttempts < MaximumRoleRosterRequestAttempts &&
                Time.unscaledTime >= nextRoleRosterRequestTime)
            {
                roleRosterRequestSent = false;
                RequestRoleRosterSnapshot();
            }

            if (runner != null && runner.IsRunning && !runner.IsServer &&
                roleRequestPending && roleRequestDeadline > 0f &&
                Time.unscaledTime >= roleRequestDeadline)
            {
                roleRequestPending = false;
                roleRequestDeadline = 0f;
                roleSelectionMessage = "Role request timed out. Requesting the latest roster from Host.";
                hasReceivedRoleRosterSnapshot = false;
                roleRosterRequestSent = false;
                roleRosterRequestAttempts = 0;
                RequestRoleRosterSnapshot();
                InvokeChangedSafely();
            }

            if (runner != null && runner.IsRunning && runner.IsServer &&
                !operationInProgress && !startGameRequested && !returnToLobbyRequested &&
                SceneManager.GetActiveScene().name == LobbySceneName &&
                !HaveAllRemotePlayersAcknowledgedCurrentRoleRoster() &&
                Time.unscaledTime >= nextHostRoleRosterResendTime)
            {
                nextHostRoleRosterResendTime = Time.unscaledTime + RoleRosterRetryIntervalSeconds;
                foreach (PlayerRef player in runner.ActivePlayers.OrderBy(candidate => candidate.PlayerId))
                {
                    if (player == runner.LocalPlayer || roleRosterRevisionAckedPlayers.Contains(player))
                        continue;

                    SendRoleRosterSnapshot(
                        -1,
                        RoleRequestStatus.Snapshot,
                        RoleRequestRejection.None,
                        targetPlayer: player);
                }
            }

            if (runner == null || !runner.IsRunning)
            {
                ClearGameplayInput();
                return;
            }

            if (SceneManager.GetActiveScene().name == GameSceneName)
            {
                Keyboard keyboard = Keyboard.current;
                bool mobileMode = MangoHeist.UI.Mobile.UIControlModeSettings.IsMobileMode;
                if (!Application.isFocused || (keyboard == null && !mobileMode) || ShouldBlockGameplayInput())
                {
                    ClearGameplayInput();
                }
                else
                {
                    cachedMove = Vector2.zero;
                    if (keyboard != null)
                    {
                        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) cachedMove.x -= 1f;
                        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) cachedMove.x += 1f;
                        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) cachedMove.y -= 1f;
                        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) cachedMove.y += 1f;

                        if (keyboard.eKey.wasPressedThisFrame)
                            pendingInteract = true;

                        if (keyboard.fKey.wasPressedThisFrame)
                            pendingHarvest = true;

                        if (keyboard.spaceKey.wasPressedThisFrame)
                            pendingJump = true;

                        if (keyboard.qKey.wasPressedThisFrame)
                            pendingDropMango = true;

                        // Owner abilities
                        if (keyboard.digit1Key.wasPressedThisFrame)
                            pendingGardenTrap = true;

                        if (keyboard.digit2Key.wasPressedThisFrame)
                            pendingGardenDog = true;

                        if (keyboard.digit3Key.wasPressedThisFrame)
                            pendingGardenSlipper = true;

#if UNITY_EDITOR
                        if (keyboard.gKey.wasPressedThisFrame) pendingDebugGiveMango = true;
#endif
                    }

                    Mouse mouse = Mouse.current;
                    if (mouse != null && mouse.middleButton.wasPressedThisFrame &&
                        TryResolveDogPingPosition(mouse, out Vector3 pingWorldPos))
                    {
                        pendingGardenDogPing = true;
                        pendingGardenDogPingPosition = pingWorldPos;
                    }

                    bool kbSprint = keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
                    bool kbCrouch = keyboard != null && (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed);
                    bool kbRescue = keyboard != null && keyboard.rKey.isPressed;

                    if (mobileMode)
                    {
                        cachedMove += MangoHeist.UI.Mobile.MobileVirtualInput.MoveInput;

                        if (MangoHeist.UI.Mobile.MobileVirtualInput.ConsumePress(MangoHeist.UI.Mobile.MobileActionId.ThiefInteract) ||
                            MangoHeist.UI.Mobile.MobileVirtualInput.ConsumePress(MangoHeist.UI.Mobile.MobileActionId.OwnerCarryInteract) ||
                            MangoHeist.UI.Mobile.MobileVirtualInput.ConsumePress(MangoHeist.UI.Mobile.MobileActionId.OwnerAttack))
                            pendingInteract = true;

                        if (MangoHeist.UI.Mobile.MobileVirtualInput.ConsumePress(MangoHeist.UI.Mobile.MobileActionId.ThiefHarvest))
                            pendingHarvest = true;

                        if (MangoHeist.UI.Mobile.MobileVirtualInput.ConsumePress(MangoHeist.UI.Mobile.MobileActionId.Jump))
                        {
                            pendingJump = true;
                            MangoHeist.UI.Mobile.MobileVirtualInput.SetToggleState(MangoHeist.UI.Mobile.MobileActionId.Crouch, false);
                        }

                        if (MangoHeist.UI.Mobile.MobileVirtualInput.ConsumePress(MangoHeist.UI.Mobile.MobileActionId.ThiefDropMango))
                            pendingDropMango = true;

                        if (MangoHeist.UI.Mobile.MobileVirtualInput.ConsumePress(MangoHeist.UI.Mobile.MobileActionId.OwnerSkillTrap))
                            pendingGardenTrap = true;

                        if (MangoHeist.UI.Mobile.MobileVirtualInput.ConsumePress(MangoHeist.UI.Mobile.MobileActionId.OwnerSkillDog))
                            pendingGardenDog = true;

                        if (MangoHeist.UI.Mobile.MobileVirtualInput.ConsumePress(MangoHeist.UI.Mobile.MobileActionId.OwnerSkillSlipper))
                            pendingGardenSlipper = true;
                    }

                    cachedMove = Vector2.ClampMagnitude(cachedMove, 1f);

                    bool mobileCrouch = mobileMode && MangoHeist.UI.Mobile.MobileVirtualInput.IsToggled(MangoHeist.UI.Mobile.MobileActionId.Crouch);
                    sprintHeld = kbSprint || (mobileMode && !mobileCrouch && MangoHeist.UI.Mobile.MobileVirtualInput.IsAutoSprinting);
                    crouchHeld = kbCrouch || mobileCrouch;
                    rescueHeld = kbRescue || (mobileMode &&
                        MangoHeist.UI.Mobile.MobileVirtualInput.IsHeld(MangoHeist.UI.Mobile.MobileActionId.ThiefRescue));
                }

                TryCompletePendingGameSceneSetup();
                UpdateMatchLifecycle();
                return;
            }

            if (SceneManager.GetActiveScene().name == LobbySceneName &&
                (returnToLobbyRequested || clientLobbyReturnInProgress || clientGameSceneLoadInProgress))
            {
                ClearGameplayInput();
                UpdateMatchLifecycle();
                return;
            }

            ClearGameplayInput();
        }

        private bool ShouldBlockGameplayInput()
        {
            if (returnToLobbyRequested || leaveRequested || shuttingDown)
                return true;

            NetworkMatchState activeMatch = matchState;
            if (activeMatch == null && runner != null && runner.IsRunning)
                activeMatch = NetworkMatchState.FindForRunner(runner);

            if (activeMatch != null && activeMatch.Object != null && activeMatch.Object.IsValid &&
                (activeMatch.Phase == NetworkMatchPhase.Finished || activeMatch.Phase == NetworkMatchPhase.Aborted))
            {
                return true;
            }

            if (runner != null && runner.IsRunning)
            {
                NetworkObject localObj = runner.GetPlayerObject(runner.LocalPlayer);
                if (localObj != null && localObj.IsValid)
                {
                    NetworkPlayerController localCtrl = localObj.GetComponent<NetworkPlayerController>();
                    if (localCtrl != null && localCtrl.IsDead)
                        return true;
                }
            }

            return false;
        }

        public void RequestReturnToLobbyAfterMatch()
        {
            if (runner == null || !runner.IsRunning || returnToLobbyRequested || leaveRequested || shuttingDown)
                return;

            if (SceneManager.GetActiveScene().name != GameSceneName)
                return;

            NetworkMatchState activeMatch = matchState ?? NetworkMatchState.FindForRunner(runner);
            if (activeMatch == null || activeMatch.Object == null || !activeMatch.Object.IsValid)
                return;

            if (activeMatch.Phase != NetworkMatchPhase.Finished && activeMatch.Phase != NetworkMatchPhase.Aborted)
                return;

            if (runner.IsServer)
            {
                matchState = activeMatch;
                BeginLobbyReturn(allowAfterFinished: true);
            }
            else
            {
                activeMatch.RequestReturnToLobbyFromAnyClient();
            }
        }

        private void HandleMatchReturnToLobbyRequested(NetworkMatchState state)
        {
            if (runner == null || !runner.IsRunning || !runner.IsServer)
                return;

            if (state == null || state.Runner != runner)
                return;

            matchState = state;
            BeginLobbyReturn(allowAfterFinished: true);
        }

        private void ClearGameplayInput()
        {
            cachedMove = Vector2.zero;
            pendingInteract = false;
            pendingHarvest = false;
            pendingJump = false;
            pendingDropMango = false;
            pendingDebugGiveMango = false;
            pendingGardenTrap = false;
            pendingGardenDog = false;
            pendingGardenSlipper = false;
            pendingGardenDogPing = false;
            sprintHeld = false;
            crouchHeld = false;
            rescueHeld = false;
        }

        private static bool TryResolveDogPingPosition(Mouse mouse, out Vector3 worldPosition)
        {
            worldPosition = Vector3.zero;
            Camera cam = Camera.main;
            if (cam == null) return false;

            Vector3 screenPoint = Cursor.lockState == CursorLockMode.Locked
                ? new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f)
                : (Vector3)mouse.position.ReadValue();

            Ray ray = cam.ScreenPointToRay(screenPoint);
            if (!Physics.Raycast(ray, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore))
                return false;

            worldPosition = hit.point;
            return true;
        }

        public void CreateRoom(string requestedCode)
        {
            if (operationInProgress || leaveRequested || IsInRoom)
                return;

            string code = string.IsNullOrWhiteSpace(requestedCode)
                ? GenerateRoomCode()
                : requestedCode.Trim().ToUpperInvariant();

            if (!IsValidRoomCode(code))
            {
                SetState(PhotonLobbyState.Error,
                    "Room code must contain 4–12 letters or numbers (excluding ambiguous characters).");
                return;
            }

            _ = StartSessionAsync(GameMode.Host, code);
        }

        public void JoinRoom(string requestedCode)
        {
            if (operationInProgress || leaveRequested || IsInRoom)
                return;

            string code = (requestedCode ?? string.Empty).Trim().ToUpperInvariant();
            if (!IsValidRoomCode(code))
            {
                SetState(PhotonLobbyState.Error, "Enter a valid room code (4–12 letters or numbers).");
                return;
            }

            _ = StartSessionAsync(GameMode.Client, code);
        }

        public void RequestRoleSelection(NetworkPlayerTeam requestedRole)
        {
            if (!CanChooseRole)
                return;

            if (!IsValidRole(requestedRole))
            {
                roleSelectionMessage = "That role selection is invalid.";
                InvokeChangedSafely();
                return;
            }

            if (runner.IsServer)
            {
                ProcessRoleRequest(runner.LocalPlayer, requestedRole);
                return;
            }

            if (roleRequestPending)
                return;

            roleRequestPending = true;
            roleRequestBaseRevision = clientRoleRosterRevision;
            roleRequestDeadline = Time.unscaledTime + RoleRequestTimeoutSeconds;
            roleSelectionMessage = "Role request sent. Waiting for Host confirmation.";
            InvokeChangedSafely();

            byte[] payload =
            {
                RoleProtocolVersion,
                RoleRequestMessageType,
                (byte)requestedRole
            };

            try
            {
                ReliableKey requestKey = CreateReliableDataKey(RoleRequestChannel, runner.LocalPlayer.PlayerId);
                runner.SendReliableDataToServer(requestKey, payload);
            }
            catch (Exception exception)
            {
                roleRequestPending = false;
                roleRequestDeadline = 0f;
                roleSelectionMessage = $"Could not send role request: {exception.Message}";
                InvokeChangedSafely();
            }
        }

        public bool TryGetAcceptedRole(PlayerRef player, out NetworkPlayerTeam role) =>
            acceptedRoleRoster.TryGetValue(player, out role);
        public bool TryGetLocalPlayerId(out int playerId)
        {
            playerId = -1;

            if (!IsInRoom || runner == null || !runner.LocalPlayer.IsRealPlayer)
                return false;

            playerId = runner.LocalPlayer.PlayerId;
            return true;
        }
        public void CollectAcceptedPlayerIds(
        NetworkPlayerTeam role,
        List<int> destination)
        {
            if (destination == null)
                return;

            destination.Clear();

            if (!IsInRoom || runner == null)
                return;

            foreach (PlayerRef player in runner.ActivePlayers
                         .OrderBy(player => player.PlayerId))
            {
                if (acceptedRoleRoster.TryGetValue(
                        player, out NetworkPlayerTeam acceptedRole) &&
                    acceptedRole == role)
                {
                    destination.Add(player.PlayerId);
                }
            }
        }

        public void CollectAcceptedPlayers(
            NetworkPlayerTeam role,
            List<PlayerRef> destination)
        {
            if (destination == null)
                return;

            destination.Clear();
            if (!IsInRoom || runner == null)
                return;

            foreach (PlayerRef player in runner.ActivePlayers.OrderBy(player => player.PlayerId))
            {
                if (acceptedRoleRoster.TryGetValue(player, out NetworkPlayerTeam acceptedRole) &&
                    acceptedRole == role)
                    destination.Add(player);
            }
        }
        public void StartGame()
        {
            // This check runs in the service too; UI visibility is not an authority boundary.
            if (!CanStartGame)
            {
                if (IsHost && !HasValidRoleRoster)
                    StatusMessage = $"Cannot start: {GetRequiredRosterDescription()}";
                else if (IsHost && !HaveAllRemotePlayersAcknowledgedCurrentRoleRoster())
                    StatusMessage = $"Cannot start yet: waiting for the latest Role Roster from [{GetPlayersMissingCurrentRoleRosterAck()}].";
                InvokeChangedSafely();
                return;
            }

            int buildIndex = ResolveSceneBuildIndex(GameScenePath, GameSceneName);
            if (buildIndex < 0)
            {
                StatusMessage = $"Cannot start: {GameSceneName} is not enabled in Build Settings.";
                InvokeChangedSafely();
                return;
            }

            SceneRef gameScene = SceneRef.FromIndex(buildIndex);
            if (!gameScene.IsValid)
            {
                StatusMessage = "Cannot start: Fusion could not resolve the GameScene build index.";
                InvokeChangedSafely();
                return;
            }

            ResetMatchReadinessState();
            matchStartAttemptId = unchecked(matchStartAttemptId + 1);
            if (matchStartAttemptId == 0)
                matchStartAttemptId = 1;
            startGameRequested = true;
            StatusMessage = "Host is starting the game…";
            InvokeChangedSafely();

            try
            {
                // Fusion's scene manager synchronizes this load to all peers in the session.
                NetworkSceneAsyncOp loadOperation = runner.LoadScene(gameScene, LoadSceneMode.Single);
                if (!loadOperation.IsValid)
                {
                    startGameRequested = false;
                    StatusMessage = $"Could not start GameScene: {loadOperation.Error}";
                    InvokeChangedSafely();
                    return;
                }

                _ = ObserveSceneLoadAsync(runner, loadOperation);
            }
            catch (Exception exception)
            {
                startGameRequested = false;
                StatusMessage = $"Could not start GameScene: {exception.Message}";
                InvokeChangedSafely();
                Debug.LogException(exception, this);
            }
        }

        private async Task ObserveSceneLoadAsync(NetworkRunner source, NetworkSceneAsyncOp loadOperation)
        {
            while (!loadOperation.IsDone)
            {
                if (source == null || source != runner || !source.IsRunning)
                    return;
                await Task.Yield();
            }

            if (source != runner || !startGameRequested || loadOperation.Error == null)
                return;

            startGameRequested = false;
            matchAbortRequested = false;
            matchAbortReason = null;
            StatusMessage = $"GameScene failed to load: {loadOperation.Error}";
            InvokeChangedSafely();
        }

        public Task LeaveRoomAsync() => LeaveCoreAsync(returnToMenu: false);

        public Task LeaveAndReturnToMenuAsync() => LeaveCoreAsync(returnToMenu: true);

        private async Task StartSessionAsync(GameMode gameMode, string code)
        {
            operationInProgress = true;
            startGameRequested = false;
            callbackFailure = null;
            ResetMatchReadinessState();
            matchStartAttemptId = 0;
            clientReadinessAttemptId = 0;
            highestClientReadinessAttemptId = 0;
            ClearRoleSelections();
            SetState(PhotonLobbyState.Connecting,
                gameMode == GameMode.Host ? $"Creating room {code}…" : $"Joining room {code}…");

            bool gateEntered = false;
            try
            {
                await lifecycleGate.WaitAsync();
                gateEntered = true;

                if (runner != null)
                    await ShutdownRunnerAsync();

                NetworkRunner[] existingRunners = FindObjectsByType<NetworkRunner>(FindObjectsSortMode.None);
                if (existingRunners.Any(existing => existing != null))
                    throw new InvalidOperationException(
                        "Another NetworkRunner already exists. Close the NetworkingTest session before using Lobby.");

                RoomCode = code;
                InvokeChangedSafely();
                runnerRoot = new GameObject("[Photon Lobby Runner]");
                DontDestroyOnLoad(runnerRoot);
                runner = runnerRoot.AddComponent<NetworkRunner>();
                // ProvideInput must be enabled on every peer for its own Input Authority player.
                // The callback sends neutral input while in Lobby and samples controls in GameScene.
                runner.ProvideInput = true;
                runner.AddCallbacks(this);
                networkSceneManager = runnerRoot.AddComponent<NetworkSceneManagerDefault>();

                // Register the currently active Lobby scene as Fusion's startup scene.
                // In Host mode this lets Fusion attach Lobby scene NetworkObjects and publish
                // the authoritative scene information to joining Clients.
                Scene activeStartupScene = SceneManager.GetActiveScene();
                if (!activeStartupScene.IsValid() || activeStartupScene.buildIndex < 0)
                {
                    throw new InvalidOperationException(
                        $"Cannot start Fusion from invalid scene '{activeStartupScene.name}'.");
                }

                NetworkSceneInfo startupSceneInfo = new NetworkSceneInfo();
                startupSceneInfo.AddSceneRef(
                    SceneRef.FromIndex(activeStartupScene.buildIndex),
                    LoadSceneMode.Single);

                StartGameResult result = await runner.StartGame(new StartGameArgs
                {
                    GameMode = gameMode,
                    SessionName = code,
                    // Fusion PlayerCount is the maximum number of peers in the room, including the Host.
                    PlayerCount = RoomCapacity,
                    IsOpen = true,
                    IsVisible = false,
                    Scene = startupSceneInfo,
                    SceneManager = networkSceneManager
                });

                if (!result.Ok)
                {
                    string message = FormatStartError(result.ShutdownReason, result.ErrorMessage);
                    await ShutdownRunnerAsync();
                    RoomCode = string.Empty;
                    startGameRequested = false;
                    ClearPlayers();
                    SetState(PhotonLobbyState.Error, message);
                    return;
                }

                if (leaveRequested)
                    return;

                if (!string.IsNullOrEmpty(callbackFailure))
                {
                    string message = callbackFailure;
                    await ShutdownRunnerAsync();
                    RoomCode = string.Empty;
                    ClearPlayers();
                    SetState(PhotonLobbyState.Error, message);
                    return;
                }

                RoomCode = string.IsNullOrEmpty(runner.SessionInfo.Name) ? code : runner.SessionInfo.Name;
                ReconcileRoleRoster(runner);
                if (runner.IsServer && roleRosterRevision == 0)
                    AdvanceRoleRosterRevision("initial Host session roster");
                RefreshPlayers(runner);
                if (runner.IsServer)
                    SendRoleRosterSnapshot(-1, RoleRequestStatus.Snapshot, RoleRequestRejection.None);
                SetState(PhotonLobbyState.InRoom, $"Connected to room {RoomCode}.");
            if (!runner.IsServer && SceneManager.GetActiveScene().name == LobbySceneName)
                RequestRoleRosterSnapshot();

                // >>> BỔ SUNG ĐOẠN NÀY ĐỂ TỰ ĐỘNG CHUYỂN SANG LOBBY SCENE KHI LÀ HOST <<<
                if (runner.IsServer && SceneManager.GetActiveScene().name == MenuSceneName)
                {
                    int lobbyBuildIndex = ResolveSceneBuildIndex(LobbyScenePath, LobbySceneName);
                    if (lobbyBuildIndex >= 0)
                    {
                        runner.LoadScene(SceneRef.FromIndex(lobbyBuildIndex), LoadSceneMode.Single);
                    }
                    else
                    {
                        Debug.LogError("LobbyScene path is not valid or missing in Build Settings!");
                    }
                }
            }
            catch (Exception exception)
            {
                string message = $"Photon connection failed: {exception.Message}";
                try
                {
                    await ShutdownRunnerAsync();
                }
                catch (Exception shutdownException)
                {
                    message += $" Shutdown also failed: {shutdownException.Message}";
                }

                RoomCode = string.Empty;
                startGameRequested = false;
                ClearPlayers();
                SetState(PhotonLobbyState.Error, message);
                Debug.LogException(exception, this);
            }
            finally
            {
                operationInProgress = leaveRequested;
                if (gateEntered)
                    lifecycleGate.Release();
                InvokeChangedSafely();
            }
        }

        private async Task LeaveCoreAsync(bool returnToMenu)
        {
            leaveRequested = true;
            operationInProgress = true;
            shuttingDown = true;
            SetState(PhotonLobbyState.ShuttingDown,
                returnToMenu ? "Leaving room and returning to Menu…" : "Leaving room…");

            bool gateEntered = false;
            try
            {
                // If StartGame is still pending, wait for it to resolve before shutting down the Runner.
                await lifecycleGate.WaitAsync();
                gateEntered = true;
                await ShutdownRunnerAsync();
                RoomCode = string.Empty;
                startGameRequested = false;
                ClearPlayers();
                SetState(PhotonLobbyState.Idle, "Not connected");
            }
            catch (Exception exception)
            {
                SetState(PhotonLobbyState.Error, $"Could not leave the Photon room cleanly: {exception.Message}");
                Debug.LogException(exception, this);
            }
            finally
            {
                if (gateEntered)
                    lifecycleGate.Release();
                shuttingDown = false;
                operationInProgress = false;
                leaveRequested = false;
                InvokeChangedSafely();
            }

            if (returnToMenu && State == PhotonLobbyState.Idle)
                SceneManager.LoadScene(MenuSceneName);
        }

        private async Task ShutdownRunnerAsync()
        {
            NetworkRunner oldRunner = runner;
            GameObject oldRoot = runnerRoot;
            if (oldRunner == null)
            {
                if (oldRoot != null)
                    Destroy(oldRoot);
                runnerRoot = null;
                return;
            }

            shuttingDown = true;
            try
            {
                oldRunner.RemoveCallbacks(this);
                // Shutdown initiates disposal; await completion before disabling/destroying the Runner root.
                await oldRunner.Shutdown(false);
            }
            finally
            {
                runner = null;
                networkSceneManager = null;
                runnerRoot = null;
                if (oldRoot != null)
                {
                    oldRoot.SetActive(false);
                    Destroy(oldRoot);
                }
                shuttingDown = false;
            }
        }

        private async Task CleanupUnexpectedRunnerAsync(NetworkRunner endedRunner)
        {
            bool wasInGameScene = SceneManager.GetActiveScene().name == GameSceneName;
            operationInProgress = true;
            SetState(PhotonLobbyState.Error, callbackFailure ?? "Photon disconnected unexpectedly.");
            bool gateEntered = false;
            try
            {
                await lifecycleGate.WaitAsync();
                gateEntered = true;
                if (runner == endedRunner)
                    await ShutdownRunnerAsync();
                RoomCode = string.Empty;
                startGameRequested = false;
                ClearPlayers();
                // Keep the Lobby visible after an unexpected disconnect so the user can see
                // the actual failure and start a new session. Explicit Leave still uses
                // LeaveCoreAsync and intentionally returns to Menu.
                if (wasInGameScene)
                    SceneManager.LoadScene(MenuSceneName);
                else if (SceneManager.GetActiveScene().name == LobbySceneName)
                {
                    SetState(PhotonLobbyState.Error,
                        callbackFailure ?? "Photon disconnected while the role roster was being updated.");
                    InvokeChangedSafely();
                }
            }
            catch (Exception exception)
            {
                SetState(PhotonLobbyState.Error, $"Disconnected; cleanup failed: {exception.Message}");
                Debug.LogException(exception, this);
            }
            finally
            {
                unexpectedCleanupStarted = false;
                operationInProgress = false;
                if (gateEntered)
                    lifecycleGate.Release();
                InvokeChangedSafely();
            }
        }

        private void HandleUnexpectedEnd(NetworkRunner currentRunner, string message)
        {
            if (currentRunner != runner || shuttingDown)
                return;

            callbackFailure = message;
            if (operationInProgress)
            {
                SetState(PhotonLobbyState.Error, message);
                return;
            }

            if (unexpectedCleanupStarted)
                return;

            unexpectedCleanupStarted = true;
            _ = CleanupUnexpectedRunnerAsync(currentRunner);
        }

        private bool IsRoleSelectionOpen(NetworkRunner source) =>
            source != null && source == runner && source.IsRunning && source.IsServer &&
            !operationInProgress && !startGameRequested &&
            SceneManager.GetActiveScene().name == LobbySceneName;

        private bool HasCompleteRoleRoster(NetworkRunner source)
        {
            if (source == null || source != runner || !source.IsRunning)
                return false;

            PlayerRef[] activePlayers = source.ActivePlayers.ToArray();
            if (activePlayers.Length != RequiredPlayers || acceptedRoleRoster.Count != RequiredPlayers)
                return false;

            int ownerCount = 0;
            int thiefCount = 0;
            foreach (PlayerRef player in activePlayers)
            {
                if (!acceptedRoleRoster.TryGetValue(player, out NetworkPlayerTeam role))
                    return false;

                if (role == NetworkPlayerTeam.OrchardOwner)
                    ownerCount++;
                else if (role == NetworkPlayerTeam.Thief)
                    thiefCount++;
                else
                    return false;
            }

            return ownerCount == RequiredOwners && thiefCount == RequiredThieves;
        }

        private bool HaveAllRemotePlayersAcknowledgedCurrentRoleRoster()
        {
            if (runner == null || !runner.IsRunning || !runner.IsServer)
                return false;

            foreach (PlayerRef player in runner.ActivePlayers)
            {
                if (player == runner.LocalPlayer)
                    continue;
                if (!roleRosterRevisionAckedPlayers.Contains(player))
                    return false;
            }

            return true;
        }

        private string GetPlayersMissingCurrentRoleRosterAck()
        {
            if (runner == null || !runner.IsRunning || !runner.IsServer)
                return "unknown";

            return string.Join(", ", runner.ActivePlayers
                .Where(player => player != runner.LocalPlayer &&
                                 !roleRosterRevisionAckedPlayers.Contains(player))
                .OrderBy(player => player.PlayerId));
        }

        private void AdvanceRoleRosterRevision(string reason)
        {
            roleRosterRevision = roleRosterRevision == int.MaxValue ? 1 : roleRosterRevision + 1;
            roleRosterRevisionAckedPlayers.Clear();
            nextHostRoleRosterResendTime = Time.unscaledTime + RoleRosterRetryIntervalSeconds;
            Debug.Log(
                $"[RoleRoster][Host] Revision advanced to {roleRosterRevision}. Reason={reason}; " +
                $"ActivePlayers=[{(runner != null && runner.IsRunning ? string.Join(", ", runner.ActivePlayers) : "none")}]; " +
                $"Roster=[{(runner != null && runner.IsRunning ? FormatActiveRoleRoster(runner, acceptedRoleRoster) : FormatRoleRoster(acceptedRoleRoster))}].",
                this);
        }

        private int GetAssignedRoleCount(NetworkPlayerTeam role)
        {
            if (runner == null || !runner.IsRunning)
                return 0;

            HashSet<PlayerRef> activePlayers = new(runner.ActivePlayers);
            return acceptedRoleRoster.Count(entry => activePlayers.Contains(entry.Key) && entry.Value == role);
        }

        private string GetOwnerSlotStatus()
        {
            if (runner == null || !runner.IsRunning)
                return "OrchardOwner slot: open";

            foreach (PlayerRef player in runner.ActivePlayers)
            {
                if (acceptedRoleRoster.TryGetValue(player, out NetworkPlayerTeam role) &&
                    role == NetworkPlayerTeam.OrchardOwner)
                    return $"OrchardOwner slot: Player {player.PlayerId}";
            }

            return "OrchardOwner slot: open";
        }

        private bool ReconcileRoleRoster(NetworkRunner source)
        {
            if (source == null || source != runner || !source.IsServer)
                return false;

            HashSet<PlayerRef> activePlayers = new(source.ActivePlayers);
            PlayerRef[] departed = acceptedRoleRoster.Keys
                .Where(player => !activePlayers.Contains(player))
                .ToArray();
            foreach (PlayerRef player in departed)
                acceptedRoleRoster.Remove(player);
            return departed.Length > 0;
        }

        private void ProcessRoleRequest(PlayerRef requester, NetworkPlayerTeam requestedRole)
        {
            if (runner == null || !runner.IsRunning || !runner.IsServer)
                return;

            RoleRequestStatus status = RoleRequestStatus.Rejected;
            RoleRequestRejection rejection = RoleRequestRejection.None;
            bool rosterChanged = false;

            if (!IsRoleSelectionOpen(runner))
            {
                rejection = RoleRequestRejection.LobbyClosed;
            }
            else if (!requester.IsRealPlayer || !runner.ActivePlayers.Contains(requester))
            {
                rejection = RoleRequestRejection.PlayerNotInSession;
            }
            else if (!IsValidRole(requestedRole))
            {
                rejection = RoleRequestRejection.InvalidRole;
            }
            else
            {
                rosterChanged = ReconcileRoleRoster(runner);

                int otherOwners = acceptedRoleRoster.Count(entry =>
                    entry.Key != requester && entry.Value == NetworkPlayerTeam.OrchardOwner);
                int otherThieves = acceptedRoleRoster.Count(entry =>
                    entry.Key != requester && entry.Value == NetworkPlayerTeam.Thief);

                if (requestedRole == NetworkPlayerTeam.OrchardOwner && otherOwners >= 1)
                    rejection = RoleRequestRejection.OwnerSlotTaken;
                else if (requestedRole == NetworkPlayerTeam.Thief && otherThieves >= RequiredThieves)
                    rejection = RoleRequestRejection.ThiefSlotsFull;
                else
                {
                    bool hadPreviousRole = acceptedRoleRoster.TryGetValue(requester, out NetworkPlayerTeam previousRole);
                    if (!hadPreviousRole || previousRole != requestedRole)
                    {
                        acceptedRoleRoster[requester] = requestedRole;
                        rosterChanged = true;
                    }
                    status = RoleRequestStatus.Accepted;
                }

                if (rosterChanged)
                    AdvanceRoleRosterRevision($"Host accepted {requester} -> {requestedRole}");
            }

            if (requester == runner.LocalPlayer)
                roleSelectionMessage = GetRoleMessage(status, rejection, requestedRole);

            if (rosterChanged)
                SendRoleRosterSnapshot(requester.PlayerId, status, rejection);
            else if (requester.IsRealPlayer && requester != runner.LocalPlayer)
                SendRoleRosterSnapshot(requester.PlayerId, status, rejection, targetPlayer: requester);
            RefreshPlayers(runner);
        }

        private void SendRoleRosterSnapshot(
            int requesterPlayerId,
            RoleRequestStatus status,
            RoleRequestRejection rejection,
            PlayerRef excludedPlayer = default,
            PlayerRef targetPlayer = default)
        {
            if (runner == null || !runner.IsRunning || !runner.IsServer)
                return;

            // Fusion 2.1.3 sets PlayerRef.None (default) as IsValid=true and IsRealPlayer=false.
            // Use IsRealPlayer so default(PlayerRef) means "broadcast to all remote clients".
            bool hasExcludedPlayer = excludedPlayer.IsRealPlayer;
            bool hasSpecificTarget = targetPlayer.IsRealPlayer;

            PlayerRef[] activePlayers = runner.ActivePlayers
                .Where(player => !hasExcludedPlayer || player != excludedPlayer)
                .OrderBy(player => player.PlayerId)
                .ToArray();
            Debug.Log(
                $"[RoleRoster][Host] Preparing snapshot. Runner={runner.GetHashCode()}, " +
                $"RequesterPlayerId={requesterPlayerId}, Target={(hasSpecificTarget ? targetPlayer.ToString() : "all clients")}, " +
                $"ProtocolVersion={RoleProtocolVersion}, BuildInfo={GetRuntimeBuildInfo()}, SnapshotRevision={roleRosterRevision}, EntryCount={activePlayers.Length}, " +
                $"ActivePlayers=[{string.Join(", ", activePlayers)}], " +
                $"AcceptedRoleRoster=[{FormatActiveRoleRoster(runner, acceptedRoleRoster)}], " +
                $"AcceptedRoles={acceptedRoleRoster.Count(entry => activePlayers.Contains(entry.Key))}/{activePlayers.Length}, " +
                $"LatestRevisionACKs=[{string.Join(", ", roleRosterRevisionAckedPlayers.OrderBy(player => player.PlayerId))}].", this);
            byte[] payload = new byte[RoleRosterHeaderSize + activePlayers.Length * RoleRosterEntrySize];

            payload[0] = RoleProtocolVersion;
            payload[1] = RoleRosterMessageType;
            payload[2] = (byte)status;
            payload[3] = (byte)rejection;
            BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(4, sizeof(int)), requesterPlayerId);
            payload[8] = (byte)activePlayers.Length;
            BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(RoleRosterRevisionOffset, sizeof(int)), roleRosterRevision);
            uint rosterHash = ComputeRoleRosterHash(activePlayers, acceptedRoleRoster);
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(RoleRosterHashOffset, sizeof(uint)), rosterHash);

            int offset = RoleRosterHeaderSize;
            foreach (PlayerRef player in activePlayers)
            {
                NetworkPlayerTeam role = acceptedRoleRoster.TryGetValue(player, out NetworkPlayerTeam acceptedRole)
                    ? acceptedRole
                    : default;
                byte roleCode = acceptedRoleRoster.ContainsKey(player) ? (byte)role : UnselectedRoleCode;
                Debug.Log($"[RoleRoster][Host] Snapshot entry PlayerRef={player}, PlayerId={player.PlayerId}, RoleCode={roleCode}, Role={(roleCode == UnselectedRoleCode ? "Unselected" : role.ToString())}.", this);
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(offset, sizeof(int)), player.PlayerId);
                payload[offset + sizeof(int)] = roleCode;
                offset += RoleRosterEntrySize;
            }

            nextHostRoleRosterResendTime = Time.unscaledTime + RoleRosterRetryIntervalSeconds;

            foreach (PlayerRef player in activePlayers)
            {
                if (player == runner.LocalPlayer)
                    continue;
                if (hasSpecificTarget && player != targetPlayer)
                    continue;

                try
                {
                    byte[] targetedPayload = (byte[])payload.Clone();
                    BinaryPrimitives.WriteInt32LittleEndian(
                        targetedPayload.AsSpan(RoleRosterTargetPlayerIdOffset, sizeof(int)), player.PlayerId);
                    ReliableKey snapshotKey = CreateReliableDataKey(RoleRosterChannel, player.PlayerId);
                    runner.SendReliableDataToPlayer(player, snapshotKey, targetedPayload);
                    Debug.Log($"[RoleRoster][Host] Snapshot sent. SnapshotRevision={roleRosterRevision}, RosterHash={rosterHash:X8}, Target={player}, Runner={runner.GetHashCode()}, ReliableKey={FormatReliableKey(snapshotKey)}, PayloadLength={targetedPayload.Length}, ProtocolVersion={targetedPayload[0]}, BuildInfo={GetRuntimeBuildInfo()}, EntryCount={targetedPayload[8]}, AcceptedRoles={acceptedRoleRoster.Count(entry => activePlayers.Contains(entry.Key))}/{activePlayers.Length}, Payload={FormatRolePayload(targetedPayload)}.", this);
                }
                catch (Exception exception)
                {
                    Debug.LogError($"Could not send the authoritative role roster to {player}: {exception.Message}", this);
                }
            }
        }

        private void ApplyRoleRosterSnapshot(NetworkRunner source, PlayerRef sender, ReliableKey key, ReadOnlySpan<byte> data)
        {
            Debug.Log($"[RoleRoster][Client] Snapshot received. Runner={(source == null ? "null" : source.GetHashCode().ToString())}, ManagerRunner={(runner == null ? "null" : runner.GetHashCode().ToString())}, SameRunner={source == runner}, CallbackPlayer={sender}, ReliableKey={FormatReliableKey(key)}, PayloadLength={data.Length}, Header={FormatRolePayload(data)}.", this);
            RoleSnapshotRejectReason snapshotRejectReason = RoleSnapshotRejectReason.None;
            string rejectReason = string.Empty;
            if (source == null) { snapshotRejectReason = RoleSnapshotRejectReason.WrongRunner; rejectReason = "source runner is null"; }
            else if (source != runner) { snapshotRejectReason = RoleSnapshotRejectReason.WrongRunner; rejectReason = "callback runner is not the manager's active runner"; }
            else if (!source.IsRunning) { snapshotRejectReason = RoleSnapshotRejectReason.RunnerStopped; rejectReason = "source runner is not running"; }
            else if (source.IsServer) { snapshotRejectReason = RoleSnapshotRejectReason.ServerInstance; rejectReason = "snapshot callback reached server-side manager"; }
            else if (data.Length < RoleRosterHeaderSize) { snapshotRejectReason = RoleSnapshotRejectReason.PayloadTooShort; rejectReason = $"payload too short ({data.Length} < {RoleRosterHeaderSize})"; }
            else if (data[0] != RoleProtocolVersion) { snapshotRejectReason = RoleSnapshotRejectReason.BadProtocolVersion; rejectReason = $"protocol version {data[0]} != {RoleProtocolVersion}"; }
            else if (data[1] != RoleRosterMessageType) { snapshotRejectReason = RoleSnapshotRejectReason.BadMessageType; rejectReason = $"message type {data[1]} != {RoleRosterMessageType}"; }
            else if (data[2] > (byte)RoleRequestStatus.Rejected) { snapshotRejectReason = RoleSnapshotRejectReason.InvalidStatus; rejectReason = $"invalid status code {data[2]}"; }
            else if (data[3] > (byte)RoleRequestRejection.LobbyClosed) { snapshotRejectReason = RoleSnapshotRejectReason.InvalidRejection; rejectReason = $"invalid rejection code {data[3]}"; }
            else if (!IsTrustedHostDownstream(source, sender, key, data, RoleRosterChannel,
                         RoleRosterMessageType, RoleRosterTargetPlayerIdOffset, "RoleRoster Snapshot"))
            { snapshotRejectReason = RoleSnapshotRejectReason.UntrustedHostDownlink; rejectReason = "downstream Host topology/key/recipient validation failed"; }
            if (snapshotRejectReason != RoleSnapshotRejectReason.None)
            {
                RejectRoleRosterSnapshot(snapshotRejectReason, rejectReason, source, sender, key, data);
                return;
            }

            int requesterPlayerId = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(4, sizeof(int)));
            int entryCount = data[8];
            int targetPlayerId = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(RoleRosterTargetPlayerIdOffset, sizeof(int)));
            if (entryCount > RoomCapacity ||
                data.Length != RoleRosterHeaderSize + entryCount * RoleRosterEntrySize)
            {
                RejectRoleRosterSnapshot(RoleSnapshotRejectReason.InvalidEntryCountOrLength,
                    $"invalid entry count/length; EntryCount={entryCount}, ExpectedLength={RoleRosterHeaderSize + entryCount * RoleRosterEntrySize}, ActualLength={data.Length}, RoomCapacity={RoomCapacity}",
                    source, sender, key, data);
                return;
            }

            int snapshotRevision = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(RoleRosterRevisionOffset, sizeof(int)));
            uint advertisedRosterHash = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(RoleRosterHashOffset, sizeof(uint)));
            if (snapshotRevision < 0)
            {
                RejectRoleRosterSnapshot(RoleSnapshotRejectReason.InvalidRevision,
                    $"negative SnapshotRevision={snapshotRevision}", source, sender, key, data);
                return;
            }
            if (snapshotRevision < highestClientRoleRosterRevisionReceived ||
                snapshotRevision < clientRoleRosterRevision)
            {
                RejectRoleRosterSnapshot(RoleSnapshotRejectReason.StaleRevision,
                    $"SnapshotRevision={snapshotRevision} is older than highest received/applied " +
                    $"revision {Math.Max(highestClientRoleRosterRevisionReceived, clientRoleRosterRevision)}",
                    source, sender, key, data);
                return;
            }
            highestClientRoleRosterRevisionReceived = Math.Max(highestClientRoleRosterRevisionReceived, snapshotRevision);

            PlayerRef[] activePlayers = source.ActivePlayers.ToArray();
            if (entryCount != activePlayers.Length)
            {
                DeferRoleRosterSnapshot(source, sender, key, data, entryCount, activePlayers.Length,
                    RoleSnapshotRejectReason.MembershipMismatchDeferred);
                return;
            }

            Dictionary<PlayerRef, NetworkPlayerTeam> nextRoster = new();
            HashSet<PlayerRef> seenPlayers = new();
            int ownerCount = 0;
            int thiefCount = 0;
            int offset = RoleRosterHeaderSize;

            for (int index = 0; index < entryCount; index++)
            {
                int playerId = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(offset, sizeof(int)));
                byte roleCode = data[offset + sizeof(int)];
                PlayerRef player = activePlayers.FirstOrDefault(candidate => candidate.PlayerId == playerId);
                if (!player.IsRealPlayer)
                {
                    DeferRoleRosterSnapshot(source, sender, key, data, entryCount, activePlayers.Length,
                        RoleSnapshotRejectReason.PlayerIdNotActive,
                        $"PlayerId {playerId} is not currently in ActivePlayers [{string.Join(", ", activePlayers)}]");
                    return;
                }
                if (!seenPlayers.Add(player))
                {
                    RejectRoleRosterSnapshot(RoleSnapshotRejectReason.DuplicatePlayer,
                        $"duplicate PlayerId {playerId} / PlayerRef {player} in payload", source, sender, key, data);
                    return;
                }

                if (roleCode == (byte)NetworkPlayerTeam.OrchardOwner)
                {
                    ownerCount++;
                    nextRoster.Add(player, NetworkPlayerTeam.OrchardOwner);
                }
                else if (roleCode == (byte)NetworkPlayerTeam.Thief)
                {
                    thiefCount++;
                    nextRoster.Add(player, NetworkPlayerTeam.Thief);
                }
                else if (roleCode != UnselectedRoleCode)
                {
                    RejectRoleRosterSnapshot(RoleSnapshotRejectReason.UnknownRoleCode,
                        $"unknown RoleCode {roleCode} for PlayerId={playerId}", source, sender, key, data);
                    return;
                }

                offset += RoleRosterEntrySize;
            }

            if (ownerCount > RequiredOwners || thiefCount > RequiredThieves)
            {
                RejectRoleRosterSnapshot(RoleSnapshotRejectReason.RoleCapacityExceeded,
                    $"role capacity exceeded; Owners={ownerCount}/{RequiredOwners}, Thieves={thiefCount}/{RequiredThieves}",
                    source, sender, key, data);
                return;
            }

            uint calculatedRosterHash = ComputeRoleRosterHash(activePlayers, nextRoster);
            if (calculatedRosterHash != advertisedRosterHash)
            {
                RejectRoleRosterSnapshot(RoleSnapshotRejectReason.RosterDigestMismatch,
                    $"snapshot roster digest {advertisedRosterHash:X8} does not match decoded PlayerRef/Role map {calculatedRosterHash:X8}",
                    source, sender, key, data);
                return;
            }

            if (snapshotRevision == clientRoleRosterRevision && hasReceivedRoleRosterSnapshot &&
                clientRoleRosterHash != calculatedRosterHash)
            {
                RejectRoleRosterSnapshot(RoleSnapshotRejectReason.SameRevisionRosterConflict,
                    $"revision {snapshotRevision} was already applied with roster digest {clientRoleRosterHash:X8}, incoming digest is {calculatedRosterHash:X8}",
                    source, sender, key, data);
                return;
            }

            acceptedRoleRoster.Clear();
            foreach (KeyValuePair<PlayerRef, NetworkPlayerTeam> entry in nextRoster)
                acceptedRoleRoster.Add(entry.Key, entry.Value);
            pendingRoleRosterSnapshot = null;
            pendingRoleRosterSender = default;
            pendingRoleRosterKey = default;
            pendingRoleRosterApplyAttempts = 0;
            roleRosterRequestAttempts = 0;
            hasReceivedRoleRosterSnapshot = true;
            clientRoleRosterRevision = snapshotRevision;
            clientRoleRosterHash = calculatedRosterHash;
            roleRosterRequestSent = false;
            roleSnapshotRejectedReason = RoleSnapshotRejectReason.None;
            roleSnapshotAppliedCount = roleSnapshotAppliedCount == ushort.MaxValue
                ? ushort.MaxValue
                : (ushort)(roleSnapshotAppliedCount + 1);

            RoleRequestStatus status = (RoleRequestStatus)data[2];
            RoleRequestRejection rejection = (RoleRequestRejection)data[3];
            if (requesterPlayerId == source.LocalPlayer.PlayerId && status != RoleRequestStatus.Snapshot)
            {
                roleRequestPending = false;
                roleRequestDeadline = 0f;
                NetworkPlayerTeam requestedRole = LocalAcceptedRole ?? NetworkPlayerTeam.Thief;
                roleSelectionMessage = GetRoleMessage(status, rejection, requestedRole);
            }
            else if (roleRequestPending && snapshotRevision > roleRequestBaseRevision)
            {
                roleRequestPending = false;
                roleRequestDeadline = 0f;
                roleSelectionMessage = LocalAcceptedRole.HasValue
                    ? GetRoleMessage(RoleRequestStatus.Accepted, RoleRequestRejection.None, LocalAcceptedRole.Value)
                    : GetLobbyRoleSelectionPrompt();
            }

            RefreshPlayers(source);
            Debug.Log(
                $"[RoleRoster][Client] Snapshot accepted/applied. SnapshotRevision={snapshotRevision}, CallbackPlayer={sender}, TargetPlayerId={targetPlayerId}, " +
                $"LocalPlayer={source.LocalPlayer}, BuildInfo={GetRuntimeBuildInfo()}, Status={(RoleRequestStatus)data[2]}, " +
                $"ActivePlayers=[{string.Join(", ", activePlayers)}], Players={entryCount}, " +
                $"AcceptedRoles={acceptedRoleRoster.Count}/{RequiredPlayers}, RosterHash={calculatedRosterHash:X8}, " +
                $"Roles={ownerCount} Owner/{thiefCount} Thief, " +
                $"LocalAcceptedRole={(LocalAcceptedRole.HasValue ? LocalAcceptedRole.Value.ToString() : "Not selected")}, " +
                $"PlayerLabels=[{string.Join(" | ", playerLabels)}], " +
                $"AcceptedRoleRoster=[{FormatActiveRoleRoster(source, acceptedRoleRoster)}].",
                this);
            TrySendRoleRosterAppliedAck(source, snapshotRevision, activePlayers.Length, acceptedRoleRoster.Count, calculatedRosterHash);
        }

        private void TrySendRoleRosterAppliedAck(
            NetworkRunner source,
            int snapshotRevision,
            int activePlayerCount,
            int acceptedRoleCount,
            uint rosterHash)
        {
            if (source == null || source != runner || !source.IsRunning || source.IsServer ||
                !source.LocalPlayer.IsRealPlayer || !source.ActivePlayers.Contains(source.LocalPlayer))
                return;

            byte[] payload = new byte[2 + sizeof(int) + 2 + sizeof(uint)];
            payload[0] = RoleProtocolVersion;
            payload[1] = RoleRosterAppliedAckMessageType;
            BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(2, sizeof(int)), snapshotRevision);
            payload[6] = (byte)activePlayerCount;
            payload[7] = (byte)acceptedRoleCount;
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(8, sizeof(uint)), rosterHash);

            try
            {
                ReliableKey ackKey = CreateReliableDataKey(RoleRosterAckChannel, source.LocalPlayer.PlayerId);
                source.SendReliableDataToServer(ackKey, payload);
                Debug.Log(
                    $"[RoleRoster][Client] Applied ACK sent. LocalPlayer={source.LocalPlayer}, SnapshotRevision={snapshotRevision}, " +
                    $"ActivePlayers={activePlayerCount}, AcceptedRoles={acceptedRoleCount}, RosterHash={rosterHash:X8}, " +
                    $"ReliableKey={FormatReliableKey(ackKey)}, PayloadLength={payload.Length}.",
                    this);
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"[RoleRoster][Client] Applied ACK failed. LocalPlayer={source.LocalPlayer}, " +
                    $"SnapshotRevision={snapshotRevision}, Reason={exception.Message}.", this);
            }
        }

        private void DeferRoleRosterSnapshot(
            NetworkRunner source,
            PlayerRef sender,
            ReliableKey key,
            ReadOnlySpan<byte> data,
            int snapshotPlayerCount,
            int localPlayerCount,
            RoleSnapshotRejectReason reason,
            string detail = null)
        {
            // Keep only a Host-authenticated payload; retry application at a bounded cadence.
            int previousPendingRevision = pendingRoleRosterSnapshot != null &&
                                          pendingRoleRosterSnapshot.Length >= RoleRosterHeaderSize
                ? BinaryPrimitives.ReadInt32LittleEndian(pendingRoleRosterSnapshot.AsSpan(RoleRosterRevisionOffset, sizeof(int)))
                : int.MinValue;
            int incomingRevision = data.Length >= RoleRosterHeaderSize
                ? BinaryPrimitives.ReadInt32LittleEndian(data.Slice(RoleRosterRevisionOffset, sizeof(int)))
                : int.MinValue;
            if (pendingRoleRosterSnapshot == null || incomingRevision > previousPendingRevision)
                pendingRoleRosterApplyAttempts = 0;

            pendingRoleRosterSnapshot = data.ToArray();
            pendingRoleRosterSender = sender;
            pendingRoleRosterKey = key;
            nextPendingRoleRosterApplyTime = Time.unscaledTime + RoleRosterRetryIntervalSeconds;
            hasReceivedRoleRosterSnapshot = false;
            roleRosterRequestSent = false;
            roleSnapshotRejectedReason = reason;

            if (Time.unscaledTime < nextRoleRosterWaitDiagnosticTime)
                return;

            nextRoleRosterWaitDiagnosticTime = Time.unscaledTime + 2f;
            Debug.LogWarning(
                $"[RoleRoster][Client] Snapshot deferred. Reason={reason}; Detail={detail ?? "snapshot/local membership differs"}. Host={sender}, " +
                $"LocalPlayer={source.LocalPlayer}, SnapshotPlayers={snapshotPlayerCount}, " +
                $"LocalPlayers={localPlayerCount}, ActivePlayers=[{string.Join(", ", source.ActivePlayers)}]. Retrying apply every {RoleRosterRetryIntervalSeconds}s (max {MaximumPendingRoleRosterApplyAttempts}).",
                this);
        }

        private void RejectRoleRosterSnapshot(
            RoleSnapshotRejectReason reason,
            string detail,
            NetworkRunner source,
            PlayerRef sender,
            ReliableKey key,
            ReadOnlySpan<byte> data)
        {
            roleSnapshotRejectedReason = reason;
            Debug.LogWarning(
                $"[RoleRoster][Client] Snapshot rejected. Reason={reason}; Detail={detail}; " +
                $"Runner={(source == null ? "null" : source.GetHashCode().ToString())}, " +
                $"ManagerRunner={(runner == null ? "null" : runner.GetHashCode().ToString())}, " +
                $"LocalPlayer={(source == null ? "unknown" : source.LocalPlayer.ToString())}, Sender={sender}, " +
                $"ReliableKey={FormatReliableKey(key)}, PayloadLength={data.Length}, " +
                $"Header={FormatRolePayload(data)}.", this);
        }

        private void TryApplyPendingRoleRosterSnapshot(NetworkRunner source)
        {
            if (pendingRoleRosterSnapshot == null || source == null || source != runner)
                return;

            if (++pendingRoleRosterApplyAttempts > MaximumPendingRoleRosterApplyAttempts)
            {
                Debug.LogError($"[RoleRoster][Client] Pending snapshot discarded after {MaximumPendingRoleRosterApplyAttempts} bounded apply attempts. LocalPlayer={source.LocalPlayer}, ActivePlayers=[{string.Join(", ", source.ActivePlayers)}], Payload={FormatRolePayload(pendingRoleRosterSnapshot)}. Requesting a fresh Host snapshot if request budget remains.", this);
                pendingRoleRosterSnapshot = null;
                pendingRoleRosterSender = default;
                pendingRoleRosterKey = default;
                roleRosterRequestSent = false;
                RequestRoleRosterSnapshot();
                return;
            }

            byte[] snapshot = pendingRoleRosterSnapshot;
            PlayerRef sender = pendingRoleRosterSender;
            ReliableKey key = pendingRoleRosterKey;
            nextPendingRoleRosterApplyTime = Time.unscaledTime + RoleRosterRetryIntervalSeconds;
            Debug.Log($"[RoleRoster][Client] Retrying deferred snapshot apply. Attempt={pendingRoleRosterApplyAttempts}/{MaximumPendingRoleRosterApplyAttempts}, ActivePlayers=[{string.Join(", ", source.ActivePlayers)}].", this);
            ApplyRoleRosterSnapshot(source, sender, key, snapshot);
        }

        private void RequestRoleRosterSnapshot()
        {
            if (roleRosterRequestSent || hasReceivedRoleRosterSnapshot || runner == null ||
                !runner.IsRunning || runner.IsServer ||
                SceneManager.GetActiveScene().name != LobbySceneName)
            {
                if (!roleRosterRequestSkipLogged && runner != null && runner.IsRunning && !runner.IsServer &&
                    !hasReceivedRoleRosterSnapshot && SceneManager.GetActiveScene().name != LobbySceneName)
                {
                    roleRosterRequestSkipLogged = true;
                    Debug.LogWarning($"[RoleRoster][Client] Snapshot request not sent. Reason=active scene is not LobbyScene; Scene={SceneManager.GetActiveScene().name}, Runner={runner.GetHashCode()}, LocalPlayer={runner.LocalPlayer}.", this);
                }
                return;
            }

            if (roleRosterRequestAttempts >= MaximumRoleRosterRequestAttempts)
            {
                Debug.LogError($"[RoleRoster][Client] Snapshot request stopped after {MaximumRoleRosterRequestAttempts} attempts without an accepted snapshot. Runner={runner.GetHashCode()}, LocalPlayer={runner.LocalPlayer}, ActivePlayers=[{string.Join(", ", runner.ActivePlayers)}], PendingSnapshot={(pendingRoleRosterSnapshot == null ? "none" : FormatRolePayload(pendingRoleRosterSnapshot))}.", this);
                return;
            }

            try
            {
                ReliableKey requestKey = CreateReliableDataKey(RoleRequestChannel, runner.LocalPlayer.PlayerId);
                runner.SendReliableDataToServer(
                    requestKey,
                    new[] { RoleProtocolVersion, RoleRosterRequestMessageType });
                roleRosterRequestSent = true;
                roleRosterRequestAttempts++;
                nextRoleRosterRequestTime = Time.unscaledTime + RoleRosterRetryIntervalSeconds;
                Debug.Log(
                    $"[RoleRoster][Client] Snapshot request sent. Runner={runner.GetHashCode()}, LocalPlayer={runner.LocalPlayer}, BuildInfo={GetRuntimeBuildInfo()}, Target=Server, ReliableKey={FormatReliableKey(requestKey)}, PayloadLength=2, ProtocolVersion={RoleProtocolVersion}, ActivePlayers=[{string.Join(", ", runner.ActivePlayers)}], Attempt={roleRosterRequestAttempts}/{MaximumRoleRosterRequestAttempts}.",
                    this);
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"[RoleRoster][Client] Snapshot request failed for {runner.LocalPlayer}: {exception.Message}",
                    this);
            }
        }

        private static string FormatRoleRoster(Dictionary<PlayerRef, NetworkPlayerTeam> roster) =>
            string.Join(", ", roster.OrderBy(entry => entry.Key.PlayerId)
                .Select(entry => $"{entry.Key}={entry.Value}"));

        private static string FormatActiveRoleRoster(
            NetworkRunner source,
            IReadOnlyDictionary<PlayerRef, NetworkPlayerTeam> roster)
        {
            if (source == null || !source.IsRunning)
                return "<runner unavailable>";

            return string.Join(", ", source.ActivePlayers
                .OrderBy(player => player.PlayerId)
                .Select(player => roster.TryGetValue(player, out NetworkPlayerTeam role)
                    ? $"{player}(PlayerId={player.PlayerId})={role}"
                    : $"{player}(PlayerId={player.PlayerId})=Not selected"));
        }

        private static string FormatRolePayload(ReadOnlySpan<byte> data)
        {
            if (data.Length == 0) return "<empty>";
            string header = data.Length >= RoleRosterHeaderSize
                ? $"version={data[0]}, type={data[1]}, status={data[2]}, rejection={data[3]}, requesterId={BinaryPrimitives.ReadInt32LittleEndian(data.Slice(4, sizeof(int)))}, entries={data[8]}, targetPlayerId={BinaryPrimitives.ReadInt32LittleEndian(data.Slice(RoleRosterTargetPlayerIdOffset, sizeof(int)))}, snapshotRevision={BinaryPrimitives.ReadInt32LittleEndian(data.Slice(RoleRosterRevisionOffset, sizeof(int)))}, rosterHash={BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(RoleRosterHashOffset, sizeof(uint))):X8}"
                : BitConverter.ToString(data.ToArray());
            if (data.Length < RoleRosterHeaderSize) return header;
            List<string> entries = new();
            int available = (data.Length - RoleRosterHeaderSize) / RoleRosterEntrySize;
            for (int i = 0; i < Math.Min(available, data[8]); i++)
            {
                int offset = RoleRosterHeaderSize + i * RoleRosterEntrySize;
                int id = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(offset, sizeof(int)));
                byte role = data[offset + sizeof(int)];
                entries.Add($"PlayerId={id}:RoleCode={role}");
            }
            return $"{header}, [{string.Join("; ", entries)}]";
        }

        private bool IsTrustedHostDownstream(
            NetworkRunner source,
            PlayerRef callbackPlayer,
            ReliableKey key,
            ReadOnlySpan<byte> payload,
            int expectedChannel,
            byte expectedMessageType,
            int targetPlayerIdOffset,
            string messageKind)
        {
            // Fusion 2.1.3 documents the callback PlayerRef as the stream source, but
            // this project has observed conflicting client-side diagnostics for this
            // field. Do not infer Host identity from PlayerId ordering or accept an
            // arbitrary callback PlayerRef: Host->Client streams are accepted only on
            // a running Host Mode Client, on the dedicated downlink channel, with a
            // valid protocol/message header and matching key/payload recipient. Fusion's
            // data-streaming API reserves SendReliableDataToPlayer for the server/host.
            bool correctRunner = source != null && source == runner && source.IsRunning;
            bool hostModeClient = correctRunner && source.GameMode == GameMode.Client && source.IsClient && !source.IsServer;
            bool localPlayerActive = hostModeClient && source.LocalPlayer.IsRealPlayer &&
                                     source.ActivePlayers.Contains(source.LocalPlayer);
            bool keyHasExpectedChannel = TryReadReliableDataKey(key, out int channel, out int transferSequence, out int keyTargetPlayerId) &&
                                         channel == expectedChannel && transferSequence > 0;
            bool messageTypeValid = payload.Length >= 2 && (expectedMessageType == byte.MaxValue
                ? payload[1] == MatchReadinessChallengeMessageType ||
                  payload[1] == LobbyReturnChallengeMessageType ||
                  payload[1] == LobbyReturnCompleteMessageType
                : payload[1] == expectedMessageType);
            bool headerValid = payload.Length >= 2 && payload[0] == RoleProtocolVersion && messageTypeValid;
            bool targetFieldValid = targetPlayerIdOffset >= 0 &&
                                    payload.Length >= targetPlayerIdOffset + sizeof(int);
            int targetPlayerId = targetFieldValid
                ? BinaryPrimitives.ReadInt32LittleEndian(payload.Slice(targetPlayerIdOffset, sizeof(int)))
                : int.MinValue;
            bool targetedToLocalPlayer = targetFieldValid && source != null &&
                                         targetPlayerId == source.LocalPlayer.PlayerId &&
                                         keyTargetPlayerId == source.LocalPlayer.PlayerId;
            bool accepted = correctRunner && hostModeClient && localPlayerActive && keyHasExpectedChannel &&
                            headerValid && targetedToLocalPlayer;
            string reason = accepted ? "trusted Host->Client stream topology, dedicated key, protocol and recipient match" :
                !correctRunner ? "callback Runner is not the active running Runner" :
                !hostModeClient ? $"receiver is not a Host Mode Client (GameMode={source.GameMode}, IsClient={source.IsClient}, IsServer={source.IsServer})" :
                !localPlayerActive ? $"local PlayerRef {source.LocalPlayer} is not active" :
                !keyHasExpectedChannel ? $"ReliableKey {FormatReliableKey(key)} is not a valid channel {expectedChannel:X8} stream" :
                !headerValid ? $"ProtocolVersion/MessageType mismatch (version={(payload.Length > 0 ? payload[0].ToString() : "missing")}, type={(payload.Length > 1 ? payload[1].ToString() : "missing")})" :
                $"payload/key recipient PlayerIds {targetPlayerId}/{keyTargetPlayerId} do not match local PlayerId {source.LocalPlayer.PlayerId}";

            Debug.Log(
                $"[ReliableData][HostDownlinkAuth][Client] Message={messageKind}, Runner={(source == null ? "null" : source.GetHashCode().ToString())}, " +
                $"LocalPlayer={(source == null ? "unknown" : source.LocalPlayer.ToString())}, CallbackPlayer={callbackPlayer}, " +
                $"SenderEqualsLocalPlayer={(source != null && callbackPlayer == source.LocalPlayer)}, " +
                $"ReliableKey={FormatReliableKey(key)}, ExpectedChannel={expectedChannel:X8}, TransferSequence={(keyHasExpectedChannel ? transferSequence.ToString() : "invalid")}, KeyTargetPlayerId={(keyHasExpectedChannel ? keyTargetPlayerId.ToString() : "invalid")}, PayloadLength={payload.Length}, " +
                $"ProtocolVersion={(payload.Length > 0 ? payload[0].ToString() : "missing")}, " +
                $"MessageType={(payload.Length > 1 ? payload[1].ToString() : "missing")}, " +
                $"AttemptId={(payload.Length >= 2 + sizeof(int) ? BinaryPrimitives.ReadInt32LittleEndian(payload.Slice(2, sizeof(int))).ToString() : "missing")}, " +
                $"TargetPlayerId={(targetFieldValid ? targetPlayerId.ToString() : "missing")}, " +
                $"RunnerValid={correctRunner}, HostModeClient={hostModeClient}, LocalPlayerActive={localPlayerActive}, " +
                $"KeyValid={keyHasExpectedChannel}, HeaderValid={headerValid}, RecipientValid={targetedToLocalPlayer}, " +
                $"Accepted={accepted}, Reason={reason}, ActivePlayers={(source == null ? "unknown" : string.Join(", ", source.ActivePlayers))}.", this);
            return accepted;
        }

        private static bool IsValidRole(NetworkPlayerTeam role) =>
            role == NetworkPlayerTeam.Thief ||
            role == NetworkPlayerTeam.OrchardOwner;

        private static string FormatReliableKey(ReliableKey key)
        {
            key.GetInts(out int key0, out int key1, out int key2, out int key3);
            return $"{key0:X8}-{key1:X8}-{key2:X8}-{key3:X8}";
        }

        private static string GetRuntimeBuildInfo() =>
            $"Code={ProtocolBuildTag};App={Application.version};Unity={Application.unityVersion};BuildGUID={Application.buildGUID};Protocol={RoleProtocolVersion}";

        private byte[] CreateClientDiagnosticRoleMap(NetworkRunner source)
        {
            PlayerRef[] activePlayers = source.ActivePlayers
                .OrderBy(player => player.PlayerId)
                .ToArray();
            byte[] payload = new byte[1 + activePlayers.Length * RoleRosterEntrySize];
            payload[0] = (byte)activePlayers.Length;
            int offset = 1;
            foreach (PlayerRef player in activePlayers)
            {
                BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(offset, sizeof(int)), player.PlayerId);
                payload[offset + sizeof(int)] = acceptedRoleRoster.TryGetValue(player, out NetworkPlayerTeam role)
                    ? (byte)role
                    : UnselectedRoleCode;
                offset += RoleRosterEntrySize;
            }

            return payload;
        }

        private static string DecodeClientDiagnosticRoleMap(
            NetworkRunner source,
            ReadOnlySpan<byte> data,
            uint reportedRosterHash,
            out string validation)
        {
            if (source == null || data.Length < 1 || data.Length != 1 + data[0] * RoleRosterEntrySize)
            {
                validation = $"InvalidPayloadLength={data.Length}";
                return "<invalid>";
            }

            PlayerRef[] hostActivePlayers = source.ActivePlayers
                .OrderBy(player => player.PlayerId)
                .ToArray();
            Dictionary<int, PlayerRef> activeById = hostActivePlayers
                .GroupBy(player => player.PlayerId)
                .ToDictionary(group => group.Key, group => group.First());
            Dictionary<PlayerRef, NetworkPlayerTeam> decodedRoster = new();
            HashSet<PlayerRef> seenPlayers = new();
            List<string> entries = new(data[0]);
            List<string> validationErrors = new();
            int roleCount = 0;

            for (int index = 0; index < data[0]; index++)
            {
                int offset = 1 + index * RoleRosterEntrySize;
                int playerId = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(offset, sizeof(int)));
                byte roleCode = data[offset + sizeof(int)];
                if (!activeById.TryGetValue(playerId, out PlayerRef player))
                {
                    entries.Add($"PlayerId={playerId}=NotActiveOnHost");
                    validationErrors.Add($"PlayerId={playerId} not active on Host");
                    continue;
                }

                if (!seenPlayers.Add(player))
                {
                    entries.Add($"{player}=Duplicate");
                    validationErrors.Add($"Duplicate PlayerRef={player}");
                    continue;
                }

                if (roleCode == (byte)NetworkPlayerTeam.Thief)
                {
                    decodedRoster[player] = NetworkPlayerTeam.Thief;
                    roleCount++;
                    entries.Add($"{player}=Thief");
                }
                else if (roleCode == (byte)NetworkPlayerTeam.OrchardOwner)
                {
                    decodedRoster[player] = NetworkPlayerTeam.OrchardOwner;
                    roleCount++;
                    entries.Add($"{player}=OrchardOwner");
                }
                else if (roleCode == UnselectedRoleCode)
                {
                    entries.Add($"{player}=Not selected");
                }
                else
                {
                    entries.Add($"{player}=InvalidRoleCode({roleCode})");
                    validationErrors.Add($"Invalid RoleCode={roleCode} for {player}");
                }
            }

            if (data[0] != hostActivePlayers.Length)
                validationErrors.Add($"EntryCount={data[0]}, HostActivePlayers={hostActivePlayers.Length}");

            foreach (PlayerRef player in hostActivePlayers)
            {
                if (!seenPlayers.Contains(player))
                    validationErrors.Add($"Missing PlayerRef={player}");
            }

            if (data[0] == hostActivePlayers.Length && seenPlayers.Count == hostActivePlayers.Length)
            {
                uint calculatedHash = ComputeRoleRosterHash(hostActivePlayers, decodedRoster);
                if (calculatedHash != reportedRosterHash)
                    validationErrors.Add($"Digest={reportedRosterHash:X8}, HostDecodedDigest={calculatedHash:X8}");
            }

            validation = validationErrors.Count == 0
                ? $"Valid;Players={seenPlayers.Count};AcceptedRoles={roleCount};Digest={reportedRosterHash:X8}"
                : string.Join("; ", validationErrors);
            return string.Join(", ", entries);
        }

        private ReliableKey CreateReliableDataKey(int channel, int peerPlayerId)
        {
            int sequence = nextReliableTransferSequence == int.MaxValue
                ? 1
                : nextReliableTransferSequence + 1;
            nextReliableTransferSequence = sequence;
            return ReliableKey.FromInts(ReliableDataKeyMagic, channel, sequence, peerPlayerId);
        }

        private static bool TryReadReliableDataKey(
            ReliableKey key,
            out int channel,
            out int transferSequence,
            out int peerPlayerId)
        {
            key.GetInts(out int magic, out channel, out transferSequence, out peerPlayerId);
            return magic == ReliableDataKeyMagic;
        }

        private static bool IsReliableDataChannel(ReliableKey key, int channel) =>
            TryReadReliableDataKey(key, out int actualChannel, out _, out _) && actualChannel == channel;

        private static bool IsReliableDataMessageFrom(
            ReliableKey key,
            int channel,
            PlayerRef sender)
        {
            return sender.IsRealPlayer &&
                   TryReadReliableDataKey(key, out int actualChannel, out int sequence, out int playerId) &&
                   actualChannel == channel && sequence > 0 && playerId == sender.PlayerId;
        }

        private static uint ComputeRoleRosterHash(
            IEnumerable<PlayerRef> activePlayers,
            IReadOnlyDictionary<PlayerRef, NetworkPlayerTeam> roster)
        {
            // FNV-1a over a canonical PlayerId-sorted (PlayerId, RoleCode) sequence.
            // Unselected players are included so different rosters cannot share an ACK count.
            uint hash = 2166136261;
            foreach (PlayerRef player in activePlayers.OrderBy(player => player.PlayerId))
            {
                int playerId = player.PlayerId;
                for (int shift = 0; shift < 32; shift += 8)
                {
                    hash ^= (byte)(playerId >> shift);
                    hash *= 16777619;
                }

                byte roleCode = roster.TryGetValue(player, out NetworkPlayerTeam role)
                    ? (byte)role
                    : UnselectedRoleCode;
                hash ^= roleCode;
                hash *= 16777619;
            }

            return hash;
        }

        private static string GetRequiredRosterDescription() =>
            $"assign exactly one OrchardOwner and {RequiredThieves} Thieves.";

        private static string GetLobbyRoleSelectionPrompt() =>
            $"Choose OrchardOwner or Thief. This room requires one Owner and {RequiredThieves} Thieves.";

        public static string GetRequiredRosterDescriptionForDiagnostics() => GetRequiredRosterDescription();

        private static string GetRoleMessage(
            RoleRequestStatus status,
            RoleRequestRejection rejection,
            NetworkPlayerTeam requestedRole)
        {
            if (status == RoleRequestStatus.Accepted)
                return $"Host confirmed your role: {requestedRole}.";

            if (status == RoleRequestStatus.Snapshot)
                return GetLobbyRoleSelectionPrompt();

            return rejection switch
            {
                RoleRequestRejection.InvalidMessage => "Role request format was invalid.",
                RoleRequestRejection.InvalidRole => "That role selection is invalid.",
                RoleRequestRejection.PlayerNotInSession => "Your player is no longer in this room.",
                RoleRequestRejection.OwnerSlotTaken => "The OrchardOwner slot is already taken.",
                RoleRequestRejection.ThiefSlotsFull => $"All {RequiredThieves} Thief slot(s) are taken.",
                RoleRequestRejection.LobbyClosed => "Role selection is closed because the match is starting.",
                _ => "The Host rejected the role request."
            };
        }

        private void ClearRoleSelections()
        {
            acceptedRoleRoster.Clear();
            roleRosterRevisionAckedPlayers.Clear();
            roleRosterRevision = 0;
            clientRoleRosterRevision = 0;
            highestClientRoleRosterRevisionReceived = 0;
            clientRoleRosterHash = 0;
            pendingRoleRosterSnapshot = null;
            pendingRoleRosterSender = default;
            pendingRoleRosterKey = default;
            pendingRoleRosterApplyAttempts = 0;
            roleRosterRequestAttempts = 0;
            roleRosterRequestSent = false;
            roleRosterRequestSkipLogged = false;
            nextRoleRosterRequestTime = 0f;
            nextRoleRosterWaitDiagnosticTime = 0f;
            nextHostRoleRosterResendTime = 0f;
            hasReceivedRoleRosterSnapshot = false;
            roleRequestPending = false;
            roleRequestBaseRevision = 0;
            roleRequestDeadline = 0f;
            roleSelectionMessage = GetLobbyRoleSelectionPrompt();
        }

        private void RefreshPlayers(NetworkRunner source)
        {
            if (source == null || source != runner)
                return;

            playerLabels.Clear();
            foreach (PlayerRef player in source.ActivePlayers.OrderBy(player => player.PlayerId))
            {
                string roleText = acceptedRoleRoster.TryGetValue(player, out NetworkPlayerTeam role)
                    ? role.ToString()
                    : "Not selected";
                playerLabels.Add($"Player {player.PlayerId} — {roleText}");
            }
            InvokeChangedSafely();
        }

        private void ClearPlayers()
        {
            playerLabels.Clear();
            ClearRoleSelections();
            InvokeChangedSafely();
        }

        private void SetState(PhotonLobbyState state, string message)
        {
            State = state;
            StatusMessage = message;
            InvokeChangedSafely();
        }

        private void InvokeChangedSafely()
        {
            Action listeners = Changed;
            if (listeners == null)
                return;

            foreach (Action listener in listeners.GetInvocationList())
            {
                try
                {
                    listener();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception, this);
                }
            }
        }

        private static string GenerateRoomCode()
        {
            char[] code = new char[6];
            for (int i = 0; i < code.Length; i++)
                code[i] = CodeAlphabet[UnityEngine.Random.Range(0, CodeAlphabet.Length)];
            return new string(code);
        }

        private static bool IsValidRoomCode(string code)
        {
            if (string.IsNullOrEmpty(code) || code.Length < 4 || code.Length > 12)
                return false;
            return code.All(character => CodeAlphabet.IndexOf(character) >= 0);
        }

        private static string FormatStartError(ShutdownReason reason, string detail)
        {
            string result = $"Photon could not start the session ({reason}).";
            if (!string.IsNullOrWhiteSpace(detail))
                result += $" {detail}";
            if (reason == ShutdownReason.GameNotFound)
                result += " Check the room code and make sure the host is still in the room.";
            else if (reason == ShutdownReason.GameIsFull)
                result += " The room has reached its player limit.";
            return result;
        }

        private void ResetMatchReadinessState()
        {
            matchReadyPlayers.Clear();
            clientReadinessDiagnostics.Clear();
            matchState = null;
            matchSceneLoadDoneLocally = false;
            matchSceneReadyLocally = false;
            clientGameSceneLoadInProgress = false;
            matchSceneSetupPending = false;
            clientSceneObjectAttachDeadline = 0f;
            readinessChallengeSent = false;
            readinessAckSent = false;
            readinessFailureSent = false;
            readinessTimeoutActive = false;
            readinessDeadlineSimulationTime = 0d;
            matchAbortRequested = false;
            returnToLobbyRequested = false;
            returnToLobbyLoadStarted = false;
            lobbySceneLoadDoneLocally = false;
            lobbyReturnChallengeSent = false;
            lobbyReturnAckSent = false;
            clientLobbyReturnInProgress = false;
            clientLobbyReturnAttemptId = 0;
            highestClientLobbyReturnAttemptId = 0;
            lobbyReturnReadyPlayers.Clear();
            lobbyReturnAckTimeoutActive = false;
            lobbyReturnAckDeadlineSimulationTime = 0d;
            nextLobbyReturnResendSimulationTime = 0d;
            lobbySceneLoadDeadlineSimulationTime = 0d;
            matchSceneFailure = null;
            matchAbortReason = null;
            clientReadinessAttemptId = 0;
            lastClientReadinessDiagnosticPayload = null;
            nextClientReadinessDiagnosticSampleTime = 0f;
            nextClientReadinessDiagnosticSendTime = 0f;
            nextClientReadinessDiagnosticFailureLogTime = 0f;
            roleSnapshotCallbackCount = 0;
            roleSnapshotAppliedCount = 0;
            roleSnapshotRejectedReason = RoleSnapshotRejectReason.NoCallback;
            readinessChallengeCallbackCount = 0;
            readinessChallengeRejectedReason = ReadinessChallengeRejectReason.NoCallback;
            lastReliableSenderPlayerId = -1;
            lastReliableSenderRawEncoded = int.MinValue;
            lastReliableKey = "None";
        }

        private void UpdateMatchLifecycle()
        {
            if (runner == null || !runner.IsRunning)
                return;

            // Clients only respond to Host readiness/lobby-return messages.
            if (!runner.IsServer)
            {
                TrySendClientLobbyReturnAck();
                TrySendClientReadinessResponse();
                UpdateClientReadinessDiagnostic();
                return;
            }

            // Handle an already-requested return to Lobby.
            if (returnToLobbyRequested)
            {
                if (!returnToLobbyLoadStarted && SceneManager.GetActiveScene().name == GameSceneName)
                    BeginLobbyReturn();
                else if (returnToLobbyLoadStarted && !lobbySceneLoadDoneLocally &&
                         runner.SimulationTime >= lobbySceneLoadDeadlineSimulationTime)
                    FailLobbyReturn("The synchronized Lobby scene load did not complete before its deadline.");
                else if (lobbySceneLoadDoneLocally)
                    AdvanceLobbyReturnBarrier();

                return;
            }

            // Process an aborted match before any further gameplay lifecycle work.
            if (matchAbortRequested)
            {
                if (SceneManager.GetActiveScene().name == GameSceneName)
                    BeginLobbyReturn();

                return;
            }

            if (!matchSceneReadyLocally ||
                matchState == null ||
                matchState.Object == null ||
                !matchState.Object.IsValid ||
                playerSpawner == null)
            {
                return;
            }

            if (!matchState.HasStateAuthority)
            {
                RequestPrePlayAbort("Host no longer has State Authority over NetworkMatchState.");
                return;
            }

            NetworkMatchPhase phase = matchState.Phase;

            if (phase == NetworkMatchPhase.Aborted || phase == NetworkMatchPhase.Finished)
                return;

            if (phase == NetworkMatchPhase.Playing)
                return;

            if (runner.ActivePlayers.Count() != RequiredPlayers || !HasCompleteRoleRoster(runner))
            {
                RequestPrePlayAbort("A player left before official play could start.");
                return;
            }

            PlayerRef[] activePlayers = runner.ActivePlayers
                .OrderBy(player => player.PlayerId)
                .ToArray();

            if (!playerSpawner.IsRosterSpawnedAndConfirmed(activePlayers, acceptedRoleRoster))
            {
                if (phase == NetworkMatchPhase.Preparing ||
                    (phase == NetworkMatchPhase.NotStarted && readinessChallengeSent))
                {
                    RequestPrePlayAbort(
                        "The complete player roster or confirmed roles were lost before play.");
                }

                return;
            }

            if (!AreInitialMangoesVisible(runner))
            {
                if (phase == NetworkMatchPhase.Preparing ||
                    (phase == NetworkMatchPhase.NotStarted && readinessChallengeSent))
                {
                    RequestPrePlayAbort(
                        "The initial network mangoes were lost before official play.");
                }

                return;
            }

            // PHASE 1: Wait for all peers to become ready, then enter Preparing.
            if (phase == NetworkMatchPhase.NotStarted)
            {
                if (!readinessChallengeSent)
                    return;

                if (!AreAllActivePlayersReady(activePlayers))
                {
                    // Repeat the authoritative roster and challenge while the barrier is
                    // open. A snapshot can arrive before the peer has its final player set.
                    if (runner.SimulationTime >= nextReadinessResendSimulationTime)
                    {
                        nextReadinessResendSimulationTime = runner.SimulationTime + 1.0;
                        SendRoleRosterSnapshot(-1, RoleRequestStatus.Snapshot, RoleRequestRejection.None);
                        foreach (PlayerRef player in activePlayers)
                        {
                            if (player == runner.LocalPlayer || matchReadyPlayers.Contains(player))
                                continue;

                            try
                            {
                                runner.SendReliableDataToPlayer(player, CreateReliableDataKey(HostToClientMatchChannel, player.PlayerId),
                                    CreateHostReadinessMessage(MatchReadinessChallengeMessageType, matchStartAttemptId, player.PlayerId));
                            }
                            catch (Exception exception)
                            {
                                RequestPrePlayAbort(
                                    $"Readiness retry to {player} failed (Attempt={matchStartAttemptId}, Phase={phase}): {exception.Message}");
                                return;
                            }
                        }
                    }

                    if (readinessTimeoutActive &&
                        runner.SimulationTime >= readinessDeadlineSimulationTime)
                    {
                        string missingPlayers = string.Join(",", activePlayers
                            .Where(player => !matchReadyPlayers.Contains(player))
                            .Select(player => player.ToString()));
                        LogClientReadinessDiagnostics(activePlayers, phase);
                        RequestPrePlayAbort(
                            $"Readiness timed out after {MatchReadinessTimeoutSeconds:0}s. " +
                            $"Attempt={matchStartAttemptId}, Phase={phase}, " +
                            $"ACKs={matchReadyPlayers.Count}/{RequiredPlayers}, Missing=[{missingPlayers}].");
                    }

                    return;
                }

                readinessTimeoutActive = false;

                if (!matchState.TryBeginPreparing())
                {
                    RequestPrePlayAbort(
                        "Host could not enter the Preparing phase from the current match state.");
                    return;
                }

                StatusMessage =
                    $"All {RequiredPlayers} players are ready. " +
                    $"Card selection started ({NetworkMatchState.PreparingDurationSeconds:0} seconds).";
                InvokeChangedSafely();
                return;
            }

            // PHASE 2: Keep the selection window open for the full 15 seconds.
            if (phase != NetworkMatchPhase.Preparing)
                return;

            if (!matchState.IsPreparationComplete)
                return;

            // PHASE 3: Host assigns unique default cards to Thieves who did not choose.
            if (!matchState.TryFinalizeThiefCards())
            {
                RequestPrePlayAbort(
                    "Host could not finalize all Thief card selections.");
                return;
            }

            // Verify the authoritative role roster and every Thief's final card.
            if (!FinalizeThiefCardSelections(activePlayers))
                return;

            // PHASE 4: Mark gameplay ready only after card validation succeeds.
            if (!matchState.IsGameplayReady && !matchState.ConfirmGameplayReady())
            {
                RequestPrePlayAbort("Could not confirm gameplay readiness.");
                return;
            }

            // PHASE 5: Start the actual match.
            if (!matchState.TryStartPlaying())
            {
                RequestPrePlayAbort(
                    "Could not transition from Preparing to Playing.");
                return;
            }

            Debug.Log(
                "[MatchLifecycle][Host] All Thief cards finalized. Playing started.",
                this);
        }

        private bool AreAllActivePlayersReady(IReadOnlyCollection<PlayerRef> activePlayers)
        {
            if (activePlayers == null || activePlayers.Count != RequiredPlayers ||
                matchReadyPlayers.Count != RequiredPlayers)
                return false;

            return activePlayers.All(matchReadyPlayers.Contains);
        }

        private bool AreInitialMangoesVisible(NetworkRunner source)
        {
            if (source == null || !source.IsRunning || mangoTrees == null || mangoTrees.Length == 0)
                return false;

            foreach (MangoTree mangoTree in mangoTrees)
            {
                if (mangoTree == null || !mangoTree.AreInitialMangoesVisible(source))
                    return false;
            }

            return true;
        }

        private void BeginReadinessBarrier()
        {
            if (runner == null || !runner.IsRunning || !runner.IsServer || readinessChallengeSent ||
                !matchSceneReadyLocally || playerSpawner == null || matchState == null ||
                matchState.Phase != NetworkMatchPhase.NotStarted)
                return;

            if (matchStartAttemptId <= 0)
            {
                RequestPrePlayAbort("The GameScene load has no valid Host start-attempt identifier.");
                return;
            }

            PlayerRef[] activePlayers = runner.ActivePlayers.OrderBy(player => player.PlayerId).ToArray();
            bool rosterReady = HasCompleteRoleRoster(runner);
            bool playersReady = playerSpawner.IsRosterSpawnedAndConfirmed(activePlayers, acceptedRoleRoster);
            bool mangoesReady = AreInitialMangoesVisible(runner);
            if (!rosterReady || !playersReady || !mangoesReady)
            {
                string reason =
                    $"Host readiness setup failed. ActivePlayers={activePlayers.Length}/{RequiredPlayers}, " +
                    $"AcceptedRoles={acceptedRoleRoster.Count}/{RequiredPlayers}, " +
                    $"RosterReady={rosterReady}, PlayerObjectsReady={playersReady}, " +
                    $"InitialMangoesReady={mangoesReady}, MangoTrees={mangoTrees?.Length ?? 0}.";
                RequestPrePlayAbort(reason);
                return;
            }

            matchReadyPlayers.Clear();
            matchReadyPlayers.Add(runner.LocalPlayer);
            readinessChallengeSent = true;
            readinessDeadlineSimulationTime = runner.SimulationTime + MatchReadinessTimeoutSeconds;
            nextReadinessResendSimulationTime = runner.SimulationTime + 1.0;
            readinessTimeoutActive = true;

            foreach (PlayerRef player in activePlayers)
            {
                if (player == runner.LocalPlayer)
                    continue;

                try
                {
                    runner.SendReliableDataToPlayer(player, CreateReliableDataKey(HostToClientMatchChannel, player.PlayerId),
                        CreateHostReadinessMessage(MatchReadinessChallengeMessageType, matchStartAttemptId, player.PlayerId));
                    Debug.Log($"[MatchReadiness][Host] Sent GameScene readiness challenge to {player}. Attempt={matchStartAttemptId}.", this);
                }
                catch (Exception exception)
                {
                    RequestPrePlayAbort($"Could not request GameScene readiness from {player}: {exception.Message}");
                    return;
                }
            }

            StatusMessage = "GameScene loaded. Waiting for all players to confirm scene and spawn readiness.";
            Debug.Log($"[MatchReadiness][Host] Barrier started. LocalPlayer={runner.LocalPlayer}, " +
                      $"Players={string.Join(",", activePlayers.Select(player => player.ToString()))}, " +
                      $"Attempt={matchStartAttemptId}, Phase={matchState.Phase}, " +
                      $"Ready={matchReadyPlayers.Count}/{RequiredPlayers}.", this);
            InvokeChangedSafely();
        }

        private void UpdateClientReadinessDiagnostic()
        {
            if (runner == null || !runner.IsRunning || runner.IsServer ||
                (SceneManager.GetActiveScene().name != GameSceneName && !clientGameSceneLoadInProgress) ||
                !runner.ActivePlayers.Contains(runner.LocalPlayer) || returnToLobbyRequested)
                return;

            if (Time.unscaledTime < nextClientReadinessDiagnosticSampleTime)
                return;
            nextClientReadinessDiagnosticSampleTime =
                Time.unscaledTime + ClientReadinessDiagnosticSampleIntervalSeconds;

            bool sceneLoaded = matchSceneLoadDoneLocally &&
                               SceneManager.GetActiveScene().name == GameSceneName;
            bool challengeReceived = clientReadinessAttemptId > 0;
            bool networkMatchStateValid = matchState != null && matchState.Object != null &&
                                          matchState.Object.IsValid;
            bool playerSpawnerReady = playerSpawner != null && playerSpawner.IsInitialized;
            PlayerRef[] activePlayers = runner.ActivePlayers.OrderBy(player => player.PlayerId).ToArray();
            int acceptedRoles = acceptedRoleRoster.Count;
            bool playerObjectsReady = playerSpawnerReady &&
                playerSpawner.IsRosterSpawnedAndConfirmed(activePlayers, acceptedRoleRoster);
            bool initialMangoesReady = AreInitialMangoesVisible(runner);
            byte localRoleCode = LocalAcceptedRole.HasValue
                ? (byte)LocalAcceptedRole.Value
                : byte.MaxValue;
            ClientReadinessAckStatus ackStatus = readinessFailureSent
                ? ClientReadinessAckStatus.Failed
                : readinessAckSent
                    ? ClientReadinessAckStatus.Sent
                    : ClientReadinessAckStatus.NotSent;
            byte phaseCode = networkMatchStateValid
                ? (byte)matchState.Phase
                : byte.MaxValue;

            ClientReadinessDiagnosticFlags flags = 0;
            if (sceneLoaded) flags |= ClientReadinessDiagnosticFlags.SceneLoaded;
            if (challengeReceived) flags |= ClientReadinessDiagnosticFlags.ChallengeReceived;
            if (networkMatchStateValid) flags |= ClientReadinessDiagnosticFlags.NetworkMatchStateValid;
            if (playerSpawnerReady) flags |= ClientReadinessDiagnosticFlags.PlayerSpawnerReady;
            if (playerObjectsReady) flags |= ClientReadinessDiagnosticFlags.PlayerObjectsReady;
            if (initialMangoesReady) flags |= ClientReadinessDiagnosticFlags.InitialMangoesReady;

            byte[] keyBytes = Encoding.UTF8.GetBytes(string.IsNullOrEmpty(lastReliableKey) ? "None" : lastReliableKey);
            if (keyBytes.Length > 64)
                Array.Resize(ref keyBytes, 64);
            byte[] buildInfoBytes = Encoding.UTF8.GetBytes(GetRuntimeBuildInfo());
            if (buildInfoBytes.Length > MaximumBuildInfoBytes)
                Array.Resize(ref buildInfoBytes, MaximumBuildInfoBytes);
            byte[] roleMapBytes = CreateClientDiagnosticRoleMap(runner);
            const int payloadHeaderLength = 2 + sizeof(int) + sizeof(int) + sizeof(ushort) + 4 + ClientDiagnosticMetricsSize;
            int payloadLength = payloadHeaderLength + keyBytes.Length + 1 + buildInfoBytes.Length + roleMapBytes.Length;
            byte[] payload = new byte[payloadLength];
            payload[0] = RoleProtocolVersion;
            payload[1] = MatchReadinessDiagnosticMessageType;
            BinaryPrimitives.WriteInt32LittleEndian(
                payload.AsSpan(2, sizeof(int)), challengeReceived ? clientReadinessAttemptId : 0);
            BinaryPrimitives.WriteInt32LittleEndian(
                payload.AsSpan(2 + sizeof(int), sizeof(int)), runner.LocalPlayer.PlayerId);
            BinaryPrimitives.WriteUInt16LittleEndian(
                payload.AsSpan(2 + 2 * sizeof(int), sizeof(ushort)), (ushort)flags);
            int tailOffset = 2 + 2 * sizeof(int) + sizeof(ushort);
            payload[tailOffset] = (byte)Math.Min(byte.MaxValue, acceptedRoles);
            payload[tailOffset + 1] = localRoleCode;
            payload[tailOffset + 2] = (byte)ackStatus;
            payload[tailOffset + 3] = phaseCode;
            int metricsOffset = tailOffset + 4;
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(metricsOffset, sizeof(ushort)), roleSnapshotCallbackCount);
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(metricsOffset + 2, sizeof(ushort)), roleSnapshotAppliedCount);
            payload[metricsOffset + 4] = (byte)roleSnapshotRejectedReason;
            BinaryPrimitives.WriteUInt16LittleEndian(payload.AsSpan(metricsOffset + 5, sizeof(ushort)), readinessChallengeCallbackCount);
            payload[metricsOffset + 7] = (byte)readinessChallengeRejectedReason;
            BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(metricsOffset + 8, sizeof(int)), lastReliableSenderPlayerId);
            BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(metricsOffset + 12, sizeof(int)), lastReliableSenderRawEncoded);
            payload[metricsOffset + 16] = (byte)keyBytes.Length;
            BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(metricsOffset + 17, sizeof(int)), clientRoleRosterRevision);
            BinaryPrimitives.WriteUInt32LittleEndian(payload.AsSpan(metricsOffset + 21, sizeof(uint)), clientRoleRosterHash);
            keyBytes.CopyTo(payload, payloadHeaderLength);
            int buildLengthOffset = payloadHeaderLength + keyBytes.Length;
            payload[buildLengthOffset] = (byte)buildInfoBytes.Length;
            buildInfoBytes.CopyTo(payload, buildLengthOffset + 1);
            roleMapBytes.CopyTo(payload, buildLengthOffset + 1 + buildInfoBytes.Length);

            bool changed = HasClientReadinessDiagnosticStateChanged(
                lastClientReadinessDiagnosticPayload, payload);
            bool periodicReportNeeded = !challengeReceived || !sceneLoaded || !networkMatchStateValid ||
                                        !playerSpawnerReady || acceptedRoles != RequiredPlayers ||
                                        !playerObjectsReady || !initialMangoesReady ||
                                        ackStatus != ClientReadinessAckStatus.Sent;
            bool periodicDue = periodicReportNeeded &&
                               Time.unscaledTime >= nextClientReadinessDiagnosticSendTime;
            if ((!changed && !periodicDue) ||
                Time.unscaledTime < nextClientReadinessDiagnosticFailureLogTime)
                return;

            try
            {
                ReliableKey diagnosticKey = CreateReliableDataKey(ReadinessDiagnosticChannel, runner.LocalPlayer.PlayerId);
                runner.SendReliableDataToServer(diagnosticKey, payload);
                lastClientReadinessDiagnosticPayload = payload;
                nextClientReadinessDiagnosticSendTime =
                    Time.unscaledTime + ClientReadinessDiagnosticReportIntervalSeconds;
            }
            catch (Exception exception)
            {
                nextClientReadinessDiagnosticFailureLogTime =
                    Time.unscaledTime + ClientReadinessDiagnosticReportIntervalSeconds;
                if (Time.unscaledTime >= nextClientReadinessDiagnosticTime)
                {
                    nextClientReadinessDiagnosticTime = Time.unscaledTime + 5f;
                    Debug.LogWarning(
                        $"[MatchReadiness][Client] Could not send diagnostics to Host. " +
                        $"LocalPlayer={runner.LocalPlayer}, Attempt={(challengeReceived ? clientReadinessAttemptId : 0)}, " +
                        $"Channel={ReadinessDiagnosticChannel:X8}, Reason={exception.Message}.", this);
                }
            }
        }

        private void HandleClientReadinessDiagnostic(
            NetworkRunner source,
            PlayerRef sender,
            ReliableKey key,
            ReadOnlySpan<byte> data)
        {
            const int payloadHeaderLength = 2 + sizeof(int) + sizeof(int) + sizeof(ushort) + 4 + ClientDiagnosticMetricsSize;
            if (source == null || source != runner || !source.IsRunning || !source.IsServer ||
                !sender.IsRealPlayer || !source.ActivePlayers.Contains(sender) ||
                !IsReliableDataMessageFrom(key, ReadinessDiagnosticChannel, sender))
            {
                Debug.LogWarning(
                    $"[MatchReadiness][Host] Rejected client diagnostic. Reason=invalid runner or sender; " +
                    $"Sender={sender}, Runner={(source == null ? "null" : source.GetHashCode().ToString())}.", this);
                return;
            }

            if (data.Length < payloadHeaderLength || data[0] != RoleProtocolVersion ||
                data[1] != MatchReadinessDiagnosticMessageType)
            {
                Debug.LogWarning(
                    $"[MatchReadiness][Host] Rejected diagnostic from {sender}. " +
                    $"Reason=invalid protocol/type/length; Length={data.Length}, Minimum={payloadHeaderLength}, " +
                    $"Version={(data.Length > 0 ? data[0].ToString() : "missing")}, " +
                    $"Type={(data.Length > 1 ? data[1].ToString() : "missing")}.", this);
                return;
            }

            int attemptId = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(2, sizeof(int)));
            int reportedPlayerId = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(2 + sizeof(int), sizeof(int)));
            ClientReadinessDiagnosticFlags flags = (ClientReadinessDiagnosticFlags)
                BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(2 + 2 * sizeof(int), sizeof(ushort)));
            int tailOffset = 2 + 2 * sizeof(int) + sizeof(ushort);
            int acceptedRoles = data[tailOffset];
            byte localRoleCode = data[tailOffset + 1];
            ClientReadinessAckStatus ackStatus = (ClientReadinessAckStatus)data[tailOffset + 2];
            byte phaseCode = data[tailOffset + 3];
            int metricsOffset = tailOffset + 4;
            ushort reportedRoleSnapshotCallbacks = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(metricsOffset, sizeof(ushort)));
            ushort reportedRoleSnapshotApplied = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(metricsOffset + 2, sizeof(ushort)));
            RoleSnapshotRejectReason reportedRoleRejectReason = (RoleSnapshotRejectReason)data[metricsOffset + 4];
            ushort reportedChallengeCallbacks = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(metricsOffset + 5, sizeof(ushort)));
            ReadinessChallengeRejectReason reportedChallengeRejectReason =
                (ReadinessChallengeRejectReason)data[metricsOffset + 7];
            int lastSenderPlayerId = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(metricsOffset + 8, sizeof(int)));
            int lastSenderRawEncoded = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(metricsOffset + 12, sizeof(int)));
            int keyLength = data[metricsOffset + 16];
            int reportedRosterRevision = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(metricsOffset + 17, sizeof(int)));
            uint reportedRosterHash = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(metricsOffset + 21, sizeof(uint)));
            int buildLengthOffset = payloadHeaderLength + keyLength;
            int buildInfoLength = data.Length > buildLengthOffset ? data[buildLengthOffset] : -1;
            int roleMapOffset = buildLengthOffset + 1 + Math.Max(0, buildInfoLength);
            int expectedRoleMapLength = roleMapOffset < data.Length ? data[roleMapOffset] * RoleRosterEntrySize + 1 : -1;
            if (keyLength > 64 || buildInfoLength < 0 || buildInfoLength > MaximumBuildInfoBytes ||
                roleMapOffset + expectedRoleMapLength != data.Length || expectedRoleMapLength < 1 ||
                !Enum.IsDefined(typeof(RoleSnapshotRejectReason), reportedRoleRejectReason) ||
                !Enum.IsDefined(typeof(ReadinessChallengeRejectReason), reportedChallengeRejectReason))
            {
                Debug.LogWarning($"[MatchReadiness][Host] Rejected diagnostic from {sender}. Reason=invalid callback metrics, key/build/map length; PayloadLength={data.Length}, KeyLength={keyLength}, BuildLength={buildInfoLength}, RoleMapLength={expectedRoleMapLength}.", this);
                return;
            }
            string reportedLastReliableKey = Encoding.UTF8.GetString(data.Slice(payloadHeaderLength, keyLength));
            string reportedBuildInfo = Encoding.UTF8.GetString(data.Slice(buildLengthOffset + 1, buildInfoLength));
            int roleMapCount = data[roleMapOffset];
            string reportedRoleMap = DecodeClientDiagnosticRoleMap(source, data.Slice(roleMapOffset, expectedRoleMapLength),
                reportedRosterHash, out string reportedRoleMapValidation);
            TryReadReliableDataKey(key, out _, out int transferSequence, out _);
            bool challengeReceived = flags.HasFlag(ClientReadinessDiagnosticFlags.ChallengeReceived);

            if (reportedPlayerId != sender.PlayerId)
            {
                Debug.LogWarning(
                    $"[MatchReadiness][Host] Rejected diagnostic from {sender}. " +
                    $"Reason=payload PlayerId {reportedPlayerId} does not match authenticated sender.", this);
                return;
            }

            if (clientReadinessDiagnostics.TryGetValue(sender, out ClientReadinessDiagnostic previousReport) &&
                transferSequence <= previousReport.TransferSequence)
            {
                Debug.LogWarning(
                    $"[MatchReadiness][Host] Ignored out-of-order diagnostics from {sender}. " +
                    $"TransferSequence={transferSequence}, LatestSequence={previousReport.TransferSequence}, Attempt={attemptId}.", this);
                return;
            }

            if (!startGameRequested || matchStartAttemptId <= 0 ||
                (SceneManager.GetActiveScene().name != GameSceneName &&
                 SceneManager.GetActiveScene().name != LobbySceneName) ||
                (challengeReceived ? attemptId != matchStartAttemptId : attemptId != 0) ||
                acceptedRoles > RequiredPlayers ||
                ackStatus > ClientReadinessAckStatus.Failed ||
                (flags & ~((ClientReadinessDiagnosticFlags)0x3F)) != 0 ||
                (phaseCode != byte.MaxValue && phaseCode > (byte)NetworkMatchPhase.Aborted) ||
                (localRoleCode != byte.MaxValue && !IsValidRole((NetworkPlayerTeam)localRoleCode)))
            {
                Debug.LogWarning(
                    $"[MatchReadiness][Host] Rejected diagnostic from {sender}. " +
                    $"Reason=stale/mismatched attempt or invalid report fields; ReportAttempt={attemptId}, " +
                    $"ChallengeReceived={challengeReceived}, HostAttempt={matchStartAttemptId}, " +
                    $"StartRequested={startGameRequested}, Scene={SceneManager.GetActiveScene().name}, " +
                    $"AcceptedRoles={acceptedRoles}, ACK={(byte)ackStatus}.", this);
                return;
            }

            ClientReadinessDiagnostic diagnostic = new()
            {
                AttemptId = attemptId,
                HostAttemptId = matchStartAttemptId,
                Flags = flags,
                AcceptedRoles = acceptedRoles,
                LocalRoleCode = localRoleCode,
                AckStatus = ackStatus,
                PhaseCode = phaseCode,
                RoleSnapshotCallbackCount = reportedRoleSnapshotCallbacks,
                RoleSnapshotAppliedCount = reportedRoleSnapshotApplied,
                RoleSnapshotRejectedReason = reportedRoleRejectReason,
                ReadinessChallengeCallbackCount = reportedChallengeCallbacks,
                ReadinessChallengeRejectedReason = reportedChallengeRejectReason,
                LastReliableSenderPlayerId = lastSenderPlayerId,
                LastReliableSenderRawEncoded = lastSenderRawEncoded,
                LastReliableSenderIsReportingClient = lastSenderPlayerId == reportedPlayerId,
                LastReliableKey = reportedLastReliableKey,
                RoleRosterRevision = reportedRosterRevision,
                RoleRosterHash = reportedRosterHash,
                BuildInfo = reportedBuildInfo,
                RoleMap = reportedRoleMap,
                RoleMapValidation = reportedRoleMapValidation,
                TransferSequence = transferSequence,
                LastReceivedSimulationTime = source.SimulationTime
            };
            clientReadinessDiagnostics[sender] = diagnostic;
            Debug.Log(
                $"[MatchReadiness][Host] Diagnostic accepted. Sender={sender}, Attempt={attemptId}, " +
                $"ProtocolVersion={data[0]}, BuildInfo={reportedBuildInfo}, RoleMapEntries={roleMapCount}, " +
                $"RoleRosterRevision={reportedRosterRevision}, RoleRosterHash={reportedRosterHash:X8}, " +
                $"RoleMap=[{reportedRoleMap}], RoleMapValidation={reportedRoleMapValidation}.", this);
        }

        private void LogClientReadinessDiagnostics(
            IReadOnlyCollection<PlayerRef> activePlayers,
            NetworkMatchPhase hostPhase)
        {
            foreach (PlayerRef player in activePlayers.OrderBy(player => player.PlayerId))
            {
                if (player == runner.LocalPlayer)
                {
                    bool hostSceneLoaded = matchSceneLoadDoneLocally &&
                                           SceneManager.GetActiveScene().name == GameSceneName;
                    bool hostStateValid = matchState != null && matchState.Object != null &&
                                          matchState.Object.IsValid;
                    bool hostSpawnerReady = playerSpawner != null && playerSpawner.IsInitialized;
                    bool hostObjectsReady = hostSpawnerReady &&
                        playerSpawner.IsRosterSpawnedAndConfirmed(activePlayers, acceptedRoleRoster);
                    bool hostMangoesReady = AreInitialMangoesVisible(runner);
                    string hostRole = acceptedRoleRoster.TryGetValue(player, out NetworkPlayerTeam role)
                        ? role.ToString()
                        : "None";
                    uint hostRosterHash = ComputeRoleRosterHash(activePlayers, acceptedRoleRoster);
                    Debug.LogError(
                        $"[MatchReadiness][Host][Player {player.PlayerId}] Local Host state. " +
                        $"SceneLoaded={hostSceneLoaded}, ChallengeReceived=N/A (Host), " +
                        $"NetworkMatchStateValid={hostStateValid}, PlayerSpawnerReady={hostSpawnerReady}, " +
                        $"AcceptedRoles={acceptedRoleRoster.Count}/{RequiredPlayers}, " +
                        $"RoleRosterRevision={roleRosterRevision}, RoleRosterHash={hostRosterHash:X8}, " +
                        $"HostRoleMap=[{FormatActiveRoleRoster(runner, acceptedRoleRoster)}], " +
                        $"PlayerObjectsReady={hostObjectsReady}, InitialMangoesReady={hostMangoesReady}, " +
                        $"LocalRole={hostRole}, ACKStatus={(matchReadyPlayers.Contains(player) ? "AcceptedByHost" : "NotApplicable")}, " +
                        $"Phase={hostPhase}.", this);
                    continue;
                }

                if (!clientReadinessDiagnostics.TryGetValue(player, out ClientReadinessDiagnostic report) ||
                    report.HostAttemptId != matchStartAttemptId)
                {
                    Debug.LogError(
                        $"[MatchReadiness][Host][Player {player.PlayerId}] NO CLIENT REPORT RECEIVED " +
                        $"for Attempt={matchStartAttemptId}, HostPhase={hostPhase}. " +
                        $"HostAckReceived={matchReadyPlayers.Contains(player)}. " +
                        "Cannot determine which local check failed; client may not have entered GameScene, " +
                        "may have lost the Runner/diagnostic connection, or its Reliable Data report was rejected.", this);
                    continue;
                }

                ClientReadinessDiagnosticFlags flags = report.Flags;
                string localRole = report.LocalRoleCode == byte.MaxValue
                    ? "None"
                    : ((NetworkPlayerTeam)report.LocalRoleCode).ToString();
                string phase = report.PhaseCode == byte.MaxValue
                    ? "Unavailable"
                    : ((NetworkMatchPhase)report.PhaseCode).ToString();
                double reportAge = Math.Max(0d, runner.SimulationTime - report.LastReceivedSimulationTime);
                string failed = BuildClientReadinessFailureList(flags, report.AcceptedRoles, report.AckStatus);
                Debug.LogError(
                    $"[MatchReadiness][Host][Player {player.PlayerId}] Client report. " +
                    $"HostAttempt={report.HostAttemptId}, ClientReportAttempt={report.AttemptId}, " +
                    $"FailedChecks=[{(failed.Length == 0 ? "none" : failed)}], " +
                    $"SceneLoaded={flags.HasFlag(ClientReadinessDiagnosticFlags.SceneLoaded)}, " +
                    $"ChallengeReceived={flags.HasFlag(ClientReadinessDiagnosticFlags.ChallengeReceived)}, " +
                    $"NetworkMatchStateValid={flags.HasFlag(ClientReadinessDiagnosticFlags.NetworkMatchStateValid)}, " +
                    $"PlayerSpawnerReady={flags.HasFlag(ClientReadinessDiagnosticFlags.PlayerSpawnerReady)}, " +
                    $"AcceptedRoles={report.AcceptedRoles}/{RequiredPlayers}, " +
                    $"PlayerObjectsReady={flags.HasFlag(ClientReadinessDiagnosticFlags.PlayerObjectsReady)}, " +
                    $"InitialMangoesReady={flags.HasFlag(ClientReadinessDiagnosticFlags.InitialMangoesReady)}, " +
                    $"LocalRole={localRole}, ClientACKStatus={report.AckStatus}, " +
                    $"RoleSnapshotCallbackCount={report.RoleSnapshotCallbackCount}, " +
                    $"RoleSnapshotAppliedCount={report.RoleSnapshotAppliedCount}, " +
                    $"RoleSnapshotRejectedReason={report.RoleSnapshotRejectedReason}, " +
                    $"ReadinessChallengeCallbackCount={report.ReadinessChallengeCallbackCount}, " +
                    $"ReadinessChallengeRejectedReason={report.ReadinessChallengeRejectedReason}, " +
                    $"RoleRosterRevision={report.RoleRosterRevision}, RoleRosterHash={report.RoleRosterHash:X8}, " +
                    $"ClientBuildInfo={report.BuildInfo}, ClientRoleMap=[{report.RoleMap}], " +
                    $"ClientRoleMapValidation={report.RoleMapValidation}, " +
                    $"LastReliableSenderCallbackPlayer={(report.LastReliableSenderPlayerId >= 0 ? $"Player:{report.LastReliableSenderPlayerId}" : "None")}, " +
                    $"LastReliableSenderRawEncoded={report.LastReliableSenderRawEncoded}, " +
                    $"LastReliableSenderMatchesClientLocalPlayer={report.LastReliableSenderIsReportingClient}, " +
                    $"LastReliableKey={report.LastReliableKey}, " +
                    $"HostAckReceived={matchReadyPlayers.Contains(player)}, ClientPhase={phase}, " +
                    $"LastReportAge={reportAge:0.0}s.", this);
            }
        }

        private static string BuildClientReadinessFailureList(
            ClientReadinessDiagnosticFlags flags,
            int acceptedRoles,
            ClientReadinessAckStatus ackStatus)
        {
            List<string> failures = new();
            if (!flags.HasFlag(ClientReadinessDiagnosticFlags.SceneLoaded)) failures.Add("SceneLoaded=false");
            if (!flags.HasFlag(ClientReadinessDiagnosticFlags.ChallengeReceived)) failures.Add("ChallengeReceived=false");
            if (!flags.HasFlag(ClientReadinessDiagnosticFlags.NetworkMatchStateValid)) failures.Add("NetworkMatchStateValid=false");
            if (!flags.HasFlag(ClientReadinessDiagnosticFlags.PlayerSpawnerReady)) failures.Add("PlayerSpawnerReady=false");
            if (acceptedRoles != RequiredPlayers) failures.Add($"AcceptedRoles={acceptedRoles}/{RequiredPlayers}");
            if (!flags.HasFlag(ClientReadinessDiagnosticFlags.PlayerObjectsReady)) failures.Add("PlayerObjectsReady=false");
            if (!flags.HasFlag(ClientReadinessDiagnosticFlags.InitialMangoesReady)) failures.Add("InitialMangoesReady=false");
            if (ackStatus != ClientReadinessAckStatus.Sent) failures.Add($"ACKStatus={ackStatus}");
            return string.Join(", ", failures);
        }

        private static ushort SaturatingIncrement(ushort value) =>
            value == ushort.MaxValue ? ushort.MaxValue : (ushort)(value + 1);

        private static bool HasClientReadinessDiagnosticStateChanged(byte[] previous, byte[] current)
        {
            if (previous == null || current == null || previous.Length != current.Length)
                return true;

            // Ignore callback counters here: they are refreshed in the regular 2s report,
            // while readiness flags, outcomes, sender and key changes are sent immediately.
            for (int index = 0; index < 16; index++)
            {
                if (previous[index] != current[index])
                    return true;
            }

            const int metricsOffset = 16;
            const int roleReasonOffset = metricsOffset + 4;
            const int challengeReasonOffset = metricsOffset + 7;
            const int senderOffset = metricsOffset + 8;
            if (previous[roleReasonOffset] != current[roleReasonOffset] ||
                previous[challengeReasonOffset] != current[challengeReasonOffset])
                return true;

            return !previous.AsSpan(senderOffset).SequenceEqual(current.AsSpan(senderOffset));
        }

        private void TrySendClientReadinessResponse()
        {
            if (clientReadinessAttemptId == 0 || runner == null || !runner.IsRunning || runner.IsServer ||
                !runner.ActivePlayers.Contains(runner.LocalPlayer) || !matchSceneLoadDoneLocally || returnToLobbyRequested ||
                SceneManager.GetActiveScene().name != GameSceneName)
                return;

            if (!string.IsNullOrEmpty(matchSceneFailure))
            {
                if (!readinessFailureSent)
                    SendClientReadinessResponse(MatchReadinessFailedMessageType);
                return;
            }

            if (readinessAckSent || playerSpawner == null || runner == null || !runner.IsRunning ||
                matchState == null || matchState.Object == null || !matchState.Object.IsValid)
                return;

            PlayerRef[] activePlayers = runner.ActivePlayers.OrderBy(player => player.PlayerId).ToArray();
            bool countReady = activePlayers.Length == RequiredPlayers;
            bool rolesReady = hasReceivedRoleRosterSnapshot &&
                              acceptedRoleRoster.Count == RequiredPlayers &&
                              HasCompleteRoleRoster(runner);
            bool playerObjectsReady = countReady && rolesReady &&
                playerSpawner.IsRosterSpawnedAndConfirmed(activePlayers, acceptedRoleRoster);
            bool mangoesReady = AreInitialMangoesVisible(runner);
            if (!countReady || !rolesReady || !playerObjectsReady || !mangoesReady)
            {
                if (Time.unscaledTime >= nextClientReadinessDiagnosticTime)
                {
                    nextClientReadinessDiagnosticTime = Time.unscaledTime + 2f;
                    Debug.LogWarning(
                        $"[MatchReadiness][Client] Waiting. ActivePlayers={activePlayers.Length}/{RequiredPlayers}, " +
                        $"LocalPlayer={runner.LocalPlayer}, Attempt={clientReadinessAttemptId}, " +
                        $"Phase={(matchState != null ? matchState.Phase.ToString() : "NoMatchState")}, " +
                        $"RoleSnapshotApplied={hasReceivedRoleRosterSnapshot}, AcceptedRoles={acceptedRoleRoster.Count}/{RequiredPlayers}, RolesReady={rolesReady}, " +
                        $"PlayerSpawnerReady={playerSpawner != null && playerSpawner.IsInitialized}, " +
                        $"PlayerObjectsReady={playerObjectsReady}, InitialMangoesReady={mangoesReady}, " +
                        $"MangoTrees={mangoTrees?.Length ?? 0}.", this);
                }
                return;
            }

            Debug.Log($"[MatchReadiness][Client] All local readiness checks passed. Sending ACK. " +
                      $"LocalPlayer={runner.LocalPlayer}, Attempt={clientReadinessAttemptId}.", this);
            SendClientReadinessResponse(MatchReadinessAckMessageType);
        }

        private void TrySendClientLobbyReturnAck()
        {
            if (!clientLobbyReturnInProgress || clientLobbyReturnAttemptId <= 0 ||
                lobbyReturnAckSent || runner == null || !runner.IsRunning || runner.IsServer ||
                !lobbySceneLoadDoneLocally || SceneManager.GetActiveScene().name != LobbySceneName ||
                !runner.ActivePlayers.Contains(runner.LocalPlayer))
                return;

            try
            {
                ReliableKey responseKey = CreateReliableDataKey(ClientToHostMatchChannel, runner.LocalPlayer.PlayerId);
                runner.SendReliableDataToServer(
                    responseKey,
                    CreateReadinessMessage(LobbyReturnAckMessageType, clientLobbyReturnAttemptId));
                lobbyReturnAckSent = true;
                Debug.Log($"[MatchLifecycle][Client] Lobby-return ACK sent. LocalPlayer={runner.LocalPlayer}, Attempt={clientLobbyReturnAttemptId}, ReliableKey={FormatReliableKey(responseKey)}.", this);
                StatusMessage = "Lobby loaded. Confirmed return to Host.";
                InvokeChangedSafely();
            }
            catch (Exception exception)
            {
                StatusMessage = $"Could not confirm Lobby return to Host: {exception.Message}";
                InvokeChangedSafely();
            }
        }

        private void BeginLobbyReturnReadinessBarrier()
        {
            if (runner == null || !runner.IsRunning || !runner.IsServer ||
                !returnToLobbyRequested || !lobbySceneLoadDoneLocally || lobbyReturnChallengeSent)
                return;

            if (matchStartAttemptId <= 0)
            {
                FailLobbyReturn("The aborted match has no valid transition attempt identifier.");
                return;
            }

            PlayerRef[] activePlayers = runner.ActivePlayers.OrderBy(player => player.PlayerId).ToArray();
            if (!activePlayers.Contains(runner.LocalPlayer))
            {
                FailLobbyReturn("Host is no longer an active player after returning to Lobby.");
                return;
            }

            lobbyReturnReadyPlayers.Clear();
            lobbyReturnReadyPlayers.Add(runner.LocalPlayer);
            lobbyReturnChallengeSent = true;
            lobbyReturnAckDeadlineSimulationTime = runner.SimulationTime + LobbyReturnAckTimeoutSeconds;
            nextLobbyReturnResendSimulationTime = runner.SimulationTime + 1.0;
            lobbyReturnAckTimeoutActive = true;

            foreach (PlayerRef player in activePlayers)
            {
                if (player == runner.LocalPlayer)
                    continue;

                try
                {
                    runner.SendReliableDataToPlayer(player, CreateReliableDataKey(HostToClientMatchChannel, player.PlayerId),
                        CreateHostReadinessMessage(LobbyReturnChallengeMessageType, matchStartAttemptId, player.PlayerId));
                }
                catch (Exception exception)
                {
                    FailLobbyReturn($"Could not request Lobby confirmation from {player}: {exception.Message}");
                    return;
                }
            }

            StatusMessage = "Lobby loaded locally. Confirming the return with all remaining players.";
            InvokeChangedSafely();
        }

        private void AdvanceLobbyReturnBarrier()
        {
            if (!returnToLobbyRequested || !lobbySceneLoadDoneLocally || !lobbyReturnChallengeSent ||
                !lobbyReturnAckTimeoutActive || runner == null || !runner.IsRunning || !runner.IsServer)
                return;

            PlayerRef[] activePlayers = runner.ActivePlayers.OrderBy(player => player.PlayerId).ToArray();
            if (activePlayers.All(lobbyReturnReadyPlayers.Contains) &&
                lobbyReturnReadyPlayers.Count == activePlayers.Length)
            {
                foreach (PlayerRef player in activePlayers)
                {
                    if (player == runner.LocalPlayer)
                        continue;

                    try
                    {
                        runner.SendReliableDataToPlayer(player, CreateReliableDataKey(HostToClientMatchChannel, player.PlayerId),
                            CreateHostReadinessMessage(LobbyReturnCompleteMessageType, matchStartAttemptId, player.PlayerId));
                    }
                    catch (Exception exception)
                    {
                        FailLobbyReturn($"Could not confirm Lobby return to {player}: {exception.Message}");
                        return;
                    }
                }

                CompleteHostLobbyReturn();
                return;
            }

            if (runner.SimulationTime >= nextLobbyReturnResendSimulationTime)
            {
                nextLobbyReturnResendSimulationTime = runner.SimulationTime + 1.0;
                foreach (PlayerRef player in activePlayers)
                {
                    if (player == runner.LocalPlayer || lobbyReturnReadyPlayers.Contains(player))
                        continue;

                    try
                    {
                        runner.SendReliableDataToPlayer(player, CreateReliableDataKey(HostToClientMatchChannel, player.PlayerId),
                            CreateHostReadinessMessage(LobbyReturnChallengeMessageType, matchStartAttemptId, player.PlayerId));
                    }
                    catch (Exception exception)
                    {
                        FailLobbyReturn(
                            $"Lobby return retry to {player} failed (Attempt={matchStartAttemptId}): {exception.Message}");
                        return;
                    }
                }
            }

            if (runner.SimulationTime >= lobbyReturnAckDeadlineSimulationTime)
            {
                string missingPlayers = string.Join(",", activePlayers
                    .Where(player => !lobbyReturnReadyPlayers.Contains(player))
                    .Select(player => player.ToString()));
                FailLobbyReturn(
                    $"Lobby return ACK timed out after {LobbyReturnAckTimeoutSeconds:0}s. " +
                    $"Attempt={matchStartAttemptId}, Phase={(matchState != null ? matchState.Phase.ToString() : "NoMatchState")}, " +
                    $"ACKs={lobbyReturnReadyPlayers.Count}/{activePlayers.Length}, Missing=[{missingPlayers}].");
            }
        }

        private void CompleteHostLobbyReturn()
        {
            bool wasPostMatch = postMatchLobbyReturn;
            postMatchLobbyReturn = false;
            startGameRequested = false;
            matchAbortRequested = false;
            returnToLobbyRequested = false;
            returnToLobbyLoadStarted = false;
            lobbySceneLoadDoneLocally = false;
            lobbyReturnChallengeSent = false;
            lobbyReturnAckTimeoutActive = false;
            readinessChallengeSent = false;
            readinessTimeoutActive = false;
            matchReadyPlayers.Clear();
            lobbyReturnReadyPlayers.Clear();

            if (runner != null && runner.IsRunning && runner.SessionInfo.IsValid)
                runner.SessionInfo.IsOpen = true;

            if (wasPostMatch)
            {
                acceptedRoleRoster.Clear();
                roleRosterRevisionAckedPlayers.Clear();
                ReconcileRoleRoster(runner);
                AdvanceRoleRosterRevision("post-match return to Lobby");
                SendRoleRosterSnapshot(-1, RoleRequestStatus.Snapshot, RoleRequestRejection.None);
            }
            else
            {
                ReconcileRoleRoster(runner);
                SendRoleRosterSnapshot(-1, RoleRequestStatus.Snapshot, RoleRequestRejection.None);
            }

            RefreshPlayers(runner);
            StatusMessage = wasPostMatch
                ? "Returned to Lobby. Choose roles for the next match."
                : (string.IsNullOrEmpty(matchAbortReason)
                    ? "Returned to Lobby before the match started."
                    : $"Returned to Lobby. {matchAbortReason}");
            InvokeChangedSafely();
        }

        private void CompleteClientLobbyReturn(int attemptId)
        {
            if (attemptId != clientLobbyReturnAttemptId || !clientLobbyReturnInProgress)
                return;

            clientLobbyReturnInProgress = false;
            lobbyReturnAckSent = false;
            startGameRequested = false;
            StatusMessage = "Host confirmed the session returned to Lobby.";
            InvokeChangedSafely();
        }

        private void SendClientReadinessResponse(byte messageType)
        {
            if (runner == null || !runner.IsRunning || runner.IsServer || clientReadinessAttemptId == 0)
                return;

            try
            {
                byte[] response;
                if (messageType == MatchReadinessFailedMessageType)
                {
                    // Include the actual client-side scene/setup failure so the Host can report
                    // the root cause without requiring access to the Client's separate Console.
                    byte[] reasonBytes = Encoding.UTF8.GetBytes(
                        string.IsNullOrWhiteSpace(matchSceneFailure)
                            ? "Client reported an unspecified GameScene setup failure."
                            : matchSceneFailure);

                    const int headerSize = 2 + sizeof(int);
                    response = new byte[headerSize + sizeof(ushort) + reasonBytes.Length];
                    response[0] = RoleProtocolVersion;
                    response[1] = messageType;
                    BinaryPrimitives.WriteInt32LittleEndian(
                        response.AsSpan(2, sizeof(int)), clientReadinessAttemptId);
                    BinaryPrimitives.WriteUInt16LittleEndian(
                        response.AsSpan(headerSize, sizeof(ushort)), (ushort)reasonBytes.Length);
                    reasonBytes.CopyTo(response, headerSize + sizeof(ushort));
                }
                else
                {
                    response = CreateReadinessMessage(messageType, clientReadinessAttemptId);
                }

                ReliableKey responseKey = CreateReliableDataKey(ClientToHostMatchChannel, runner.LocalPlayer.PlayerId);
                runner.SendReliableDataToServer(responseKey, response);
                if (messageType == MatchReadinessAckMessageType)
                {
                    readinessAckSent = true;
                    Debug.Log(
                        $"[MatchReadiness][Client] ACK sent to Host. LocalPlayer={runner.LocalPlayer}, " +
                        $"Attempt={clientReadinessAttemptId}, " +
                        $"ReliableKey={FormatReliableKey(responseKey)}, " +
                        $"Phase={(matchState != null ? matchState.Phase.ToString() : "NoMatchState")}.",
                        this);
                }
                else
                {
                    readinessFailureSent = true;
                    Debug.LogError($"[MatchReadiness][Client] FAILURE sent to Host. Attempt={clientReadinessAttemptId}, ReliableKey={FormatReliableKey(responseKey)}, SceneFailure={matchSceneFailure}", this);
                }
            }
            catch (Exception exception)
            {
                StatusMessage = $"Could not report GameScene readiness to Host: {exception.Message}";
                InvokeChangedSafely();
            }
        }

        private static byte[] CreateReadinessMessage(byte messageType, int attemptId)
        {
            byte[] message = new byte[2 + sizeof(int)];
            message[0] = RoleProtocolVersion;
            message[1] = messageType;
            BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(2, sizeof(int)), attemptId);
            return message;
        }

        private static byte[] CreateHostReadinessMessage(byte messageType, int attemptId, int targetPlayerId)
        {
            byte[] message = new byte[2 + sizeof(int) + sizeof(int)];
            message[0] = RoleProtocolVersion;
            message[1] = messageType;
            BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(2, sizeof(int)), attemptId);
            BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(2 + sizeof(int), sizeof(int)), targetPlayerId);
            return message;
        }

        private void HandleMatchReadinessMessage(NetworkRunner source, PlayerRef sender, ReliableKey key, ReadOnlySpan<byte> data)
        {
            if (source != runner || !source.IsRunning || !source.IsServer ||
                !IsReliableDataMessageFrom(key, ClientToHostMatchChannel, sender) || !sender.IsRealPlayer ||
                !source.ActivePlayers.Contains(sender) ||
                data.Length < 2 + sizeof(int) || data[0] != RoleProtocolVersion)
                return;

            byte messageType = data[1];
            int attemptId = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(2, sizeof(int)));

            if (messageType == LobbyReturnAckMessageType)
            {
                if (data.Length != 2 + sizeof(int))
                    return;

                if (SceneManager.GetActiveScene().name != LobbySceneName ||
                    !returnToLobbyRequested || !lobbySceneLoadDoneLocally ||
                    !lobbyReturnChallengeSent || attemptId != matchStartAttemptId ||
                    !lobbyReturnAckTimeoutActive)
                    return;

                lobbyReturnReadyPlayers.Add(sender);
                return;
            }

            if (SceneManager.GetActiveScene().name != GameSceneName ||
                !acceptedRoleRoster.ContainsKey(sender) || !readinessChallengeSent ||
                !readinessTimeoutActive || matchAbortRequested || returnToLobbyRequested)
                return;

            if (attemptId != matchStartAttemptId || matchState == null ||
                matchState.Phase != NetworkMatchPhase.NotStarted)
                return;

            if (messageType == MatchReadinessFailedMessageType)
            {
                string clientFailure = "Client did not include a detailed setup error.";
                const int headerSize = 2 + sizeof(int);
                if (data.Length >= headerSize + sizeof(ushort))
                {
                    int reasonLength = BinaryPrimitives.ReadUInt16LittleEndian(
                        data.Slice(headerSize, sizeof(ushort)));
                    if (reasonLength != data.Length - headerSize - sizeof(ushort))
                        return;

                    clientFailure = Encoding.UTF8.GetString(
                        data.Slice(headerSize + sizeof(ushort), reasonLength));
                }
                else if (data.Length != headerSize)
                {
                    return;
                }

                Debug.LogError(
                    $"[MatchReadiness][Host] Client {sender} reported setup failure. " +
                    $"Attempt={attemptId}, Phase={matchState.Phase}, Reason={clientFailure}", this);
                RequestPrePlayAbort(
                    $"Client {sender} reported GameScene setup failure: {clientFailure}");
                return;
            }

            if (messageType != MatchReadinessAckMessageType || data.Length != 2 + sizeof(int))
                return;

            PlayerRef[] activePlayers = source.ActivePlayers.OrderBy(player => player.PlayerId).ToArray();
            if (!HasCompleteRoleRoster(source) || playerSpawner == null ||
                !playerSpawner.IsRosterSpawnedAndConfirmed(activePlayers, acceptedRoleRoster))
            {
                RequestPrePlayAbort(
                    $"Rejected readiness ACK from {sender}: Host roster verification failed. " +
                    $"Attempt={attemptId}, Phase={matchState.Phase}, " +
                    $"Players={activePlayers.Length}/{RequiredPlayers}, Roles={acceptedRoleRoster.Count}/{RequiredPlayers}.");
                return;
            }

            if (!matchReadyPlayers.Add(sender))
                return;
            Debug.Log($"[MatchReadiness][Host] Accepted ACK from {sender}. " +
                      $"Ready={matchReadyPlayers.Count}/{RequiredPlayers}, Attempt={attemptId}, " +
                      $"Phase={matchState.Phase}.", this);
        }

        private void HandleReadinessChallenge(NetworkRunner source, PlayerRef sender, ReliableKey key, ReadOnlySpan<byte> data)
        {
            string rejectDetail = null;
            ReadinessChallengeRejectReason rejectReason = ReadinessChallengeRejectReason.None;
            if (source == null || source != runner)
            {
                rejectReason = ReadinessChallengeRejectReason.WrongRunner;
                rejectDetail = "callback Runner does not match this manager's Runner";
            }
            else if (!source.IsRunning)
            {
                rejectReason = ReadinessChallengeRejectReason.RunnerStopped;
                rejectDetail = "Runner is not running";
            }
            else if (source.IsServer)
            {
                rejectReason = ReadinessChallengeRejectReason.ServerInstance;
                rejectDetail = "Client challenge handler ran on a server instance";
            }
            else if (!source.ActivePlayers.Contains(source.LocalPlayer))
            {
                rejectReason = ReadinessChallengeRejectReason.LocalPlayerNotActive;
                rejectDetail = $"local PlayerRef {source.LocalPlayer} is not in ActivePlayers [{string.Join(", ", source.ActivePlayers)}]";
            }
            else if (data.Length != 2 + 2 * sizeof(int))
            {
                rejectReason = ReadinessChallengeRejectReason.InvalidPayloadLength;
                rejectDetail = $"expected 10-byte Host control payload, got {data.Length}";
            }
            else if (data[0] != RoleProtocolVersion)
            {
                rejectReason = ReadinessChallengeRejectReason.BadProtocolVersion;
                rejectDetail = $"protocol version {data[0]} != {RoleProtocolVersion}";
            }
            else if (!IsTrustedHostDownstream(source, sender, key, data, HostToClientMatchChannel,
                         byte.MaxValue, 2 + sizeof(int), "Readiness Control"))
            {
                rejectReason = ReadinessChallengeRejectReason.UntrustedHostDownlink;
                rejectDetail = "Host downlink topology/key/type/recipient validation failed";
            }

            if (rejectReason != ReadinessChallengeRejectReason.None)
            {
                RejectReadinessChallenge(source, sender, key, data, rejectReason, rejectDetail);
                return;
            }

            int attemptId = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(2, sizeof(int)));
            if (attemptId <= 0)
            {
                RejectReadinessChallenge(source, sender, key, data,
                    ReadinessChallengeRejectReason.InvalidAttemptId, $"AttemptId {attemptId} must be positive");
                return;
            }

            if (data[1] == MatchReadinessChallengeMessageType)
            {
                // A stale or duplicate challenge cannot reopen a canceled/completed attempt.
                if (attemptId < highestClientReadinessAttemptId)
                {
                    RejectReadinessChallenge(source, sender, key, data,
                        ReadinessChallengeRejectReason.StaleAttempt,
                        $"AttemptId {attemptId} is below highest accepted attempt {highestClientReadinessAttemptId}");
                    return;
                }

                readinessChallengeRejectedReason = ReadinessChallengeRejectReason.None;

                if (attemptId > highestClientReadinessAttemptId)
                {
                    highestClientReadinessAttemptId = attemptId;
                    clientReadinessAttemptId = attemptId;
                    readinessAckSent = false;
                    readinessFailureSent = false;
                    Debug.Log($"[MatchReadiness][Client] Received Host readiness challenge. " +
                              $"Host={sender}, LocalPlayer={source.LocalPlayer}, Attempt={attemptId}, " +
                              $"Phase={(matchState != null ? matchState.Phase.ToString() : "NoMatchState")}.", this);
                }
                Debug.Log($"[MatchReadiness][Client] Challenge accepted. Runner={source.GetHashCode()}, CallbackPlayer={sender}, LocalPlayer={source.LocalPlayer}, ReliableKey={FormatReliableKey(key)}, ProtocolVersion={data[0]}, MessageType={data[1]}, PayloadLength={data.Length}, AttemptId={attemptId}, TargetPlayerId={BinaryPrimitives.ReadInt32LittleEndian(data.Slice(2 + sizeof(int), sizeof(int)))}.", this);
                TrySendClientReadinessResponse();
                return;
            }

            if (data[1] == LobbyReturnChallengeMessageType)
            {
                if (attemptId <= highestClientLobbyReturnAttemptId)
                {
                    RejectReadinessChallenge(source, sender, key, data,
                        ReadinessChallengeRejectReason.StaleAttempt,
                        $"Lobby-return AttemptId {attemptId} is not newer than {highestClientLobbyReturnAttemptId}");
                    return;
                }

                readinessChallengeRejectedReason = ReadinessChallengeRejectReason.None;
                highestClientLobbyReturnAttemptId = attemptId;
                clientLobbyReturnAttemptId = attemptId;
                clientLobbyReturnInProgress = true;
                InvokeChangedSafely();
                TrySendClientLobbyReturnAck();
                return;
            }

            if (data[1] == LobbyReturnCompleteMessageType && clientLobbyReturnInProgress &&
                attemptId == clientLobbyReturnAttemptId)
            {
                readinessChallengeRejectedReason = ReadinessChallengeRejectReason.None;
                CompleteClientLobbyReturn(attemptId);
                return;
            }

            RejectReadinessChallenge(source, sender, key, data,
                ReadinessChallengeRejectReason.UnsupportedMessageType,
                $"MessageType {data[1]} is not a readiness or lobby-return message");
        }

        private void RejectReadinessChallenge(
            NetworkRunner source,
            PlayerRef sender,
            ReliableKey key,
            ReadOnlySpan<byte> data,
            ReadinessChallengeRejectReason reason,
            string detail)
        {
            readinessChallengeRejectedReason = reason;
            int? attemptId = data.Length >= 2 + sizeof(int)
                ? BinaryPrimitives.ReadInt32LittleEndian(data.Slice(2, sizeof(int)))
                : null;
            Debug.LogWarning(
                $"[MatchReadiness][Client] Challenge rejected. Reason={reason}; Detail={detail}; " +
                $"Runner={(source == null ? "null" : source.GetHashCode().ToString())}, " +
                $"ManagerRunner={(runner == null ? "null" : runner.GetHashCode().ToString())}, " +
                $"CallbackPlayer={sender}, LocalPlayer={(source == null ? "unknown" : source.LocalPlayer.ToString())}, " +
                $"ReliableKey={FormatReliableKey(key)}, PayloadLength={data.Length}, " +
                $"ProtocolVersion={(data.Length > 0 ? data[0].ToString() : "missing")}, " +
                $"MessageType={(data.Length > 1 ? data[1].ToString() : "missing")}, " +
                $"AttemptId={(attemptId.HasValue ? attemptId.Value.ToString() : "missing")}, " +
                $"ActivePlayers={(source == null ? "unknown" : string.Join(", ", source.ActivePlayers))}.", this);
        }

        private void RequestPrePlayAbort(string reason)
        {
            if (runner == null || !runner.IsRunning || !runner.IsServer ||
                returnToLobbyRequested || matchAbortRequested)
                return;

            if (matchState != null &&
                (matchState.Phase == NetworkMatchPhase.Playing || matchState.Phase == NetworkMatchPhase.Finished))
                return;

            matchAbortRequested = true;
            readinessTimeoutActive = false;
            matchAbortReason = reason;
            StatusMessage = $"Match start canceled: {reason}";
            Debug.LogError(
                $"[MatchLifecycle][Host] PRE-PLAY ABORT: {reason} | " +
                $"HostPlayer={runner.LocalPlayer}, Attempt={matchStartAttemptId}, " +
                $"Phase={(matchState != null ? matchState.Phase.ToString() : "NoMatchState")}",
                this);
            InvokeChangedSafely();
        }

        private void BeginLobbyReturn(bool allowAfterFinished = false)
        {
            if (runner == null || !runner.IsRunning || !runner.IsServer || returnToLobbyLoadStarted)
                return;

            if (!allowAfterFinished && matchState != null &&
                (matchState.Phase == NetworkMatchPhase.Playing || matchState.Phase == NetworkMatchPhase.Finished))
            {
                matchAbortRequested = false;
                return;
            }

            postMatchLobbyReturn = allowAfterFinished;
            if (allowAfterFinished)
            {
                matchAbortReason = null;
                if (matchStartAttemptId <= 0)
                    matchStartAttemptId = 1;
            }

            LocalPlayerCameraFollow.SetUICursorOverride(false);

            returnToLobbyRequested = true;
            returnToLobbyLoadStarted = true;
            Debug.Log($"[MatchLifecycle][Host] Returning from GameScene to Lobby. PostMatch={allowAfterFinished}, AbortReason=" +
                      $"{(string.IsNullOrEmpty(matchAbortReason) ? "<none recorded>" : matchAbortReason)}", this);
            readinessTimeoutActive = false;
            lobbySceneLoadDoneLocally = false;
            lobbyReturnChallengeSent = false;
            lobbyReturnAckTimeoutActive = false;
            lobbyReturnReadyPlayers.Clear();

            // Despawn all runtime match objects so no stale players, mangoes, traps, dogs, or projectiles remain.
            if (playerSpawner != null)
                playerSpawner.DespawnAllPlayers();

            if (mangoTrees != null)
            {
                foreach (MangoTree mangoTree in mangoTrees)
                {
                    if (mangoTree != null)
                        mangoTree.DespawnInitialMangoes(runner);
                }
            }

            DespawnRemainingMatchObjectsOnHost();

            if (!allowAfterFinished &&
                matchState != null && matchState.Object != null && matchState.Object.IsValid &&
                matchState.HasStateAuthority && !matchState.TryAbortBeforePlaying() &&
                matchState.Phase != NetworkMatchPhase.Aborted)
            {
                StatusMessage = "Could not mark the pre-play match as aborted; returning to Lobby without resetting it.";
            }

            int lobbyBuildIndex = ResolveSceneBuildIndex(LobbyScenePath, LobbySceneName);
            if (lobbyBuildIndex < 0)
            {
                FailLobbyReturn("LobbyScene is not enabled in Build Settings.");
                return;
            }

            try
            {
                NetworkSceneAsyncOp loadOperation = runner.LoadScene(
                    SceneRef.FromIndex(lobbyBuildIndex), LoadSceneMode.Single);
                if (!loadOperation.IsValid)
                {
                    FailLobbyReturn($"Fusion rejected the Lobby transition: {loadOperation.Error}");
                    return;
                }

                lobbySceneLoadDeadlineSimulationTime = runner.SimulationTime + LobbyReturnLoadTimeoutSeconds;
                _ = ObserveLobbyReturnAsync(runner, loadOperation);
            }
            catch (Exception exception)
            {
                FailLobbyReturn($"Could not return to Lobby: {exception.Message}");
            }
        }

        private void DespawnRemainingMatchObjectsOnHost()
        {
            if (runner == null || !runner.IsRunning || !runner.IsServer)
                return;

            DespawnAllOfType<NetworkMango>();
            DespawnAllOfType<OnlineGarden.GardenTrap>();
            DespawnAllOfType<OnlineGarden.GardenDog>();
            DespawnAllOfType<OnlineGarden.SlipperProjectile>();
        }

        private void DespawnAllOfType<T>() where T : NetworkBehaviour
        {
            T[] instances = FindObjectsByType<T>(FindObjectsSortMode.None);
            for (int i = 0; i < instances.Length; i++)
            {
                T item = instances[i];
                if (item != null && item.Runner == runner && item.Object != null && item.Object.IsValid)
                    runner.Despawn(item.Object);
            }
        }

        private async Task ObserveLobbyReturnAsync(NetworkRunner source, NetworkSceneAsyncOp loadOperation)
        {
            while (!loadOperation.IsDone)
            {
                if (source == null || source != runner || !source.IsRunning)
                    return;
                await Task.Yield();
            }

            if (source != runner || loadOperation.Error == null)
                return;

            FailLobbyReturn($"The synchronized Lobby load failed: {loadOperation.Error}");
        }

        private void FailLobbyReturn(string reason)
        {
            if (!returnToLobbyRequested || leaveRequested)
                return;

            returnToLobbyRequested = false;
            returnToLobbyLoadStarted = false;
            matchAbortRequested = false;
            lobbyReturnAckTimeoutActive = false;
            StatusMessage = $"{reason} Closing the Photon session and returning to Menu.";
            Debug.LogError($"[MatchLifecycle][Host] LOBBY RETURN FAILED: {reason}. Session will close and return to Menu.", this);
            InvokeChangedSafely();
            _ = LeaveAndReturnToMenuAsync();
        }

        public void OnPlayerJoined(NetworkRunner currentRunner, PlayerRef player)
        {
            if (currentRunner != runner)
                return;

            if (!currentRunner.IsServer)
            {
                TryApplyPendingRoleRosterSnapshot(currentRunner);
                RequestRoleRosterSnapshot();
            }

            if (currentRunner.IsServer && !startGameRequested &&
                SceneManager.GetActiveScene().name == LobbySceneName)
            {
                ReconcileRoleRoster(currentRunner);
                AdvanceRoleRosterRevision($"active player joined: {player}");
                SendRoleRosterSnapshot(-1, RoleRequestStatus.Snapshot, RoleRequestRejection.None);
            }

            if (playerSpawner != null && currentRunner.IsServer)
            {
                if (acceptedRoleRoster.TryGetValue(player, out NetworkPlayerTeam role))
                    playerSpawner.HandlePlayerJoined(player, role);
                else
                    playerSpawner.HandlePlayerJoined(player, null);
            }

            if (currentRunner.IsServer && !returnToLobbyRequested &&
                SceneManager.GetActiveScene().name == GameSceneName &&
                matchState != null && matchState.Phase != NetworkMatchPhase.Playing &&
                matchState.Phase != NetworkMatchPhase.Finished)
            {
                RequestPrePlayAbort("A new player attempted to join after the Lobby was closed.");
            }

            RefreshPlayers(currentRunner);
        }

        public void OnPlayerLeft(NetworkRunner currentRunner, PlayerRef player)
        {
            if (currentRunner != runner)
                return;

            if (!currentRunner.IsServer)
            {
                TryApplyPendingRoleRosterSnapshot(currentRunner);
                RequestRoleRosterSnapshot();
            }

            if (playerSpawner != null)
                playerSpawner.HandlePlayerLeft(player);

            if (currentRunner.IsServer)
            {
                lobbyReturnReadyPlayers.Remove(player);
                acceptedRoleRoster.Remove(player);
                ReconcileRoleRoster(currentRunner);
                AdvanceRoleRosterRevision($"active player left: {player}");
                SendRoleRosterSnapshot(-1, RoleRequestStatus.Snapshot, RoleRequestRejection.None, player);

                NetworkMatchPhase phase = matchState != null
                    ? matchState.Phase
                    : NetworkMatchPhase.NotStarted;
                if ((startGameRequested || SceneManager.GetActiveScene().name == GameSceneName) &&
                    phase != NetworkMatchPhase.Playing && phase != NetworkMatchPhase.Finished)
                {
                    RequestPrePlayAbort("A player left before official play began.");
                }
            }
            RefreshPlayers(currentRunner);
        }
        public void OnShutdown(NetworkRunner currentRunner, ShutdownReason shutdownReason)
        {
            if (currentRunner == runner && !shuttingDown)
                HandleUnexpectedEnd(currentRunner, $"Photon session ended: {shutdownReason}.");
        }

        public void OnDisconnectedFromServer(NetworkRunner currentRunner, NetDisconnectReason reason) =>
            HandleUnexpectedEnd(currentRunner, $"Disconnected from Photon: {reason}.");

        public void OnConnectFailed(NetworkRunner currentRunner, NetAddress remoteAddress, NetConnectFailedReason reason) =>
            HandleUnexpectedEnd(currentRunner, $"Photon connection failed: {reason}.");

        public void OnConnectedToServer(NetworkRunner currentRunner)
        {
            if (currentRunner == runner)
                InvokeChangedSafely();
        }
        public void OnInput(NetworkRunner currentRunner, NetworkInput input)
        {
            if (currentRunner != runner)
                return;

            NetworkButtons buttons = default;
            buttons.Set(PlayerInputButton.Interact, pendingInteract);
            buttons.Set(PlayerInputButton.Harvest, pendingHarvest);
            buttons.Set(PlayerInputButton.Jump, pendingJump);
            buttons.Set(PlayerInputButton.DropMango, pendingDropMango);
            buttons.Set(PlayerInputButton.Sprint, sprintHeld);
            buttons.Set(PlayerInputButton.Crouch, crouchHeld);
            buttons.Set(PlayerInputButton.Rescue, rescueHeld);
            buttons.Set(PlayerInputButton.DebugGiveMango, pendingDebugGiveMango);
            buttons.Set(PlayerInputButton.GardenTrap, pendingGardenTrap);
            buttons.Set(PlayerInputButton.GardenDog, pendingGardenDog);
            buttons.Set(PlayerInputButton.GardenSlipper, pendingGardenSlipper);
            buttons.Set(PlayerInputButton.GardenDogPing, pendingGardenDogPing);

            input.Set(new NetworkPlayerInput
            {
                Move = cachedMove,
                Buttons = buttons,
                CameraYaw = LocalPlayerCameraFollow.CurrentYaw,
                DogPingPosition = pendingGardenDogPingPosition
            });

            // Edge-triggered input remains queued until Fusion consumes an input tick.
            pendingInteract = false;
            pendingHarvest = false;
            pendingJump = false;
            pendingDropMango = false;
            pendingDebugGiveMango = false;
            pendingGardenTrap = false;
            pendingGardenDog = false;
            pendingGardenSlipper = false;
            pendingGardenDogPing = false;
        }
        public void OnInputMissing(NetworkRunner currentRunner, PlayerRef player, NetworkInput input) { }
        public void OnConnectRequest(NetworkRunner currentRunner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token)
        {
            if (currentRunner != runner || !currentRunner.IsServer || !currentRunner.IsRunning ||
                startGameRequested || returnToLobbyRequested || matchAbortRequested ||
                SceneManager.GetActiveScene().name == GameSceneName)
            {
                request.Refuse();
                return;
            }

            request.Accept();
        }
        public void OnUserSimulationMessage(NetworkRunner currentRunner, SimulationMessagePtr message) { }
        public void OnSessionListUpdated(NetworkRunner currentRunner, List<SessionInfo> sessionList) { }
        public void OnCustomAuthenticationResponse(NetworkRunner currentRunner, Dictionary<string, object> data) { }
        public void OnHostMigration(NetworkRunner currentRunner, HostMigrationToken hostMigrationToken)
        {
            if (currentRunner == runner)
                HandleUnexpectedEnd(currentRunner,
                    "Photon Host migration is not supported for this MVP session.");
        }
        public void OnReliableDataReceived(NetworkRunner currentRunner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data)
        {
            string rawActivePlayers = "unknown";
            if (currentRunner != null)
            {
                try
                {
                    rawActivePlayers = string.Join(", ", currentRunner.ActivePlayers.Select(active =>
                        $"{active}(PlayerId={active.PlayerId},RawEncoded={active.RawEncoded},Valid={active.IsValid},None={active.IsNone},Real={active.IsRealPlayer})"));
                }
                catch (Exception exception)
                {
                    rawActivePlayers = $"unavailable:{exception.GetType().Name}";
                }
            }
            Debug.Log(
                $"[ReliableData][RawCallback] Runner={(currentRunner == null ? "null" : currentRunner.GetHashCode().ToString())}, " +
                $"Runner.LocalPlayer={(currentRunner == null ? "unknown" : currentRunner.LocalPlayer.ToString())}, " +
                $"Sender.ToString()={player}, Sender.PlayerId={player.PlayerId}, Sender.RawEncoded={player.RawEncoded}, " +
                $"Sender.IsValid={player.IsValid}, Sender.IsNone={player.IsNone}, Sender.IsRealPlayer={player.IsRealPlayer}, " +
                $"ActivePlayers=[{rawActivePlayers}], GameMode={(currentRunner == null ? "unknown" : currentRunner.GameMode.ToString())}, " +
                $"IsServer={(currentRunner != null && currentRunner.IsServer)}, IsClient={(currentRunner != null && currentRunner.IsClient)}, " +
                $"ReliableKey={FormatReliableKey(key)}, PayloadLength={data.Length}, " +
                $"ProtocolVersion={(data.Length > 0 ? data[0].ToString() : "missing")}, " +
                $"MessageType={(data.Length > 1 ? data[1].ToString() : "missing")}, " +
                $"AttemptId={(data.Length >= 2 + sizeof(int) ? BinaryPrimitives.ReadInt32LittleEndian(data.Slice(2, sizeof(int))).ToString() : "missing")}.", this);

            bool isRosterRequestKey = IsReliableDataChannel(key, RoleRequestChannel);
            bool isRosterSnapshotKey = IsReliableDataChannel(key, RoleRosterChannel);
            bool isHostToClientMatchKey = IsReliableDataChannel(key, HostToClientMatchChannel);
            bool isClientToHostMatchKey = IsReliableDataChannel(key, ClientToHostMatchChannel);
            bool isRoleRosterAckKey = IsReliableDataChannel(key, RoleRosterAckChannel);
            bool isReadinessDiagnosticKey = IsReliableDataChannel(key, ReadinessDiagnosticChannel);
            bool isChallengePayload = data.Length >= 2 && data[1] == MatchReadinessChallengeMessageType;
            bool isRoleSnapshotCandidate = isRosterSnapshotKey ||
                (data.Length >= 2 && data[1] == RoleRosterMessageType);
            bool isReadinessChallengeCandidate = isHostToClientMatchKey || isChallengePayload;
            bool isDiagnosticClient = currentRunner == runner && runner != null && !runner.IsServer;

            if (isDiagnosticClient)
            {
                bool awaitingRoleOrChallenge = !hasReceivedRoleRosterSnapshot || clientReadinessAttemptId == 0;
                if (isRoleSnapshotCandidate)
                {
                    roleSnapshotCallbackCount = SaturatingIncrement(roleSnapshotCallbackCount);
                    roleSnapshotRejectedReason = isRosterSnapshotKey
                        ? RoleSnapshotRejectReason.None
                        : RoleSnapshotRejectReason.WrongReliableKey;
                }
                if (isReadinessChallengeCandidate)
                {
                    readinessChallengeCallbackCount = SaturatingIncrement(readinessChallengeCallbackCount);
                    readinessChallengeRejectedReason = isHostToClientMatchKey
                        ? ReadinessChallengeRejectReason.None
                        : ReadinessChallengeRejectReason.WrongReliableKey;
                }

                if (isRoleSnapshotCandidate && !isRosterSnapshotKey)
                {
                    Debug.LogWarning(
                        $"[RoleRoster][Client] Snapshot rejected before apply. Reason=WrongReliableKey; " +
                        $"Sender={player}, ReliableKey={FormatReliableKey(key)}, ExpectedChannel={RoleRosterChannel:X8}, " +
                        $"ProtocolVersion={(data.Length > 0 ? data[0].ToString() : "missing")}, " +
                        $"MessageType={(data.Length > 1 ? data[1].ToString() : "missing")}, PayloadLength={data.Length}.", this);
                }
                if (isReadinessChallengeCandidate && !isHostToClientMatchKey)
                {
                    Debug.LogWarning(
                        $"[MatchReadiness][Client] Challenge rejected before handler. Reason=WrongReliableKey; " +
                        $"Sender={player}, ReliableKey={FormatReliableKey(key)}, ExpectedChannel={HostToClientMatchChannel:X8}, " +
                        $"ProtocolVersion={(data.Length > 0 ? data[0].ToString() : "missing")}, " +
                        $"MessageType={(data.Length > 1 ? data[1].ToString() : "missing")}, " +
                        $"AttemptId={(data.Length >= 2 + sizeof(int) ? BinaryPrimitives.ReadInt32LittleEndian(data.Slice(2, sizeof(int))).ToString() : "missing")}, PayloadLength={data.Length}.", this);
                }

                if (isRoleSnapshotCandidate || isReadinessChallengeCandidate || isHostToClientMatchKey || awaitingRoleOrChallenge)
                {
                    lastReliableSenderPlayerId = player.IsRealPlayer ? player.PlayerId : -1;
                    lastReliableSenderRawEncoded = player.RawEncoded;
                    lastReliableKey = FormatReliableKey(key);
                    if (isRoleSnapshotCandidate)
                    {
                        Debug.Log(
                            $"[RoleRoster][Client] Reliable snapshot callback received. KeyMatches={isRosterSnapshotKey}, Runner={(currentRunner == null ? "null" : currentRunner.GetHashCode().ToString())}, " +
                            $"ManagerRunner={runner.GetHashCode()}, Sender={player}, ReliableKey={FormatReliableKey(key)}, " +
                            $"PayloadLength={data.Length}, ProtocolVersion={(data.Length > 0 ? data[0].ToString() : "missing")}, " +
                            $"MessageType={(data.Length > 1 ? data[1].ToString() : "missing")}, " +
                            $"CallbackCount={roleSnapshotCallbackCount}.", this);
                    }
                    else if (isHostToClientMatchKey || isReadinessChallengeCandidate)
                    {
                        Debug.Log(
                            $"[MatchReadiness][Client] Reliable callback received. IsChallengePayload={isChallengePayload}, KeyMatches={isHostToClientMatchKey}, Runner={(currentRunner == null ? "null" : currentRunner.GetHashCode().ToString())}, " +
                            $"ManagerRunner={runner.GetHashCode()}, Sender={player}, ReliableKey={FormatReliableKey(key)}, " +
                            $"PayloadLength={data.Length}, ProtocolVersion={(data.Length > 0 ? data[0].ToString() : "missing")}, " +
                            $"MessageType={(data.Length > 1 ? data[1].ToString() : "missing")}, " +
                            $"AttemptId={(data.Length >= 2 + sizeof(int) ? BinaryPrimitives.ReadInt32LittleEndian(data.Slice(2, sizeof(int))).ToString() : "missing")}, " +
                            $"ChallengeCallbackCount={readinessChallengeCallbackCount}.", this);
                    }
                    else
                    {
                        Debug.LogWarning(
                            $"[ReliableData][Client] Received an unexpected key while awaiting RoleRoster/ReadinessChallenge. " +
                            $"Runner={(currentRunner == null ? "null" : currentRunner.GetHashCode().ToString())}, Sender={player}, " +
                            $"ReliableKey={FormatReliableKey(key)}, PayloadLength={data.Length}, " +
                            $"ProtocolVersion={(data.Length > 0 ? data[0].ToString() : "missing")}, " +
                            $"MessageType={(data.Length > 1 ? data[1].ToString() : "missing")}.", this);
                        if (isRoleSnapshotCandidate)
                        {
                            Debug.LogWarning(
                                $"[RoleRoster][Client] Snapshot rejected before apply. Reason={roleSnapshotRejectedReason}; " +
                                $"Sender={player}, ReliableKey={FormatReliableKey(key)}, ExpectedChannel={RoleRosterChannel:X8}, " +
                                $"PayloadLength={data.Length}, ProtocolVersion={data[0]}, MessageType={data[1]}.", this);
                        }
                        if (isReadinessChallengeCandidate)
                        {
                            Debug.LogWarning(
                                $"[MatchReadiness][Client] Challenge rejected before handler. Reason={readinessChallengeRejectedReason}; " +
                                $"Sender={player}, ReliableKey={FormatReliableKey(key)}, ExpectedChannel={HostToClientMatchChannel:X8}, " +
                                $"PayloadLength={data.Length}, ProtocolVersion={data[0]}, MessageType={data[1]}, " +
                                $"AttemptId={(data.Length >= 2 + sizeof(int) ? BinaryPrimitives.ReadInt32LittleEndian(data.Slice(2, sizeof(int))).ToString() : "missing")}.", this);
                        }
                    }
                }
            }

            if (isRosterRequestKey || isRosterSnapshotKey)
            {
                string peer = currentRunner != null && currentRunner.IsServer ? "Host" : "Client";
                Debug.Log($"[RoleRoster][{peer}] Reliable callback. Runner={(currentRunner == null ? "null" : currentRunner.GetHashCode().ToString())}, ManagerRunner={(runner == null ? "null" : runner.GetHashCode().ToString())}, SameRunner={currentRunner == runner}, LocalPlayer={(currentRunner == null ? "unknown" : currentRunner.LocalPlayer.ToString())}, CallbackPlayer={player}, ReliableKey={FormatReliableKey(key)}, IsRequestKey={isRosterRequestKey}, IsSnapshotKey={isRosterSnapshotKey}, PayloadLength={data.Length}, Payload={FormatRolePayload(data)}.", this);
            }
            else if (currentRunner == runner && currentRunner != null && !currentRunner.IsServer &&
                     SceneManager.GetActiveScene().name == LobbySceneName && !hasReceivedRoleRosterSnapshot)
            {
                Debug.LogWarning($"[RoleRoster][Client] Ignored unrelated reliable callback while awaiting roster. Runner={currentRunner.GetHashCode()}, Sender={player}, ReliableKey={FormatReliableKey(key)}, PayloadLength={data.Length}.", this);
            }
            if (currentRunner == null || currentRunner != runner || !currentRunner.IsRunning)
            {
                if (isDiagnosticClient && isRoleSnapshotCandidate)
                {
                    roleSnapshotRejectedReason = !isRosterSnapshotKey
                        ? RoleSnapshotRejectReason.WrongReliableKey
                        : currentRunner == runner
                        ? RoleSnapshotRejectReason.RunnerStopped
                        : RoleSnapshotRejectReason.WrongRunner;
                    Debug.LogWarning($"[RoleRoster][Client] Snapshot callback rejected before apply. Reason={roleSnapshotRejectedReason}; CallbackRunner={(currentRunner == null ? "null" : currentRunner.GetHashCode().ToString())}, ManagerRunner={runner.GetHashCode()}, Sender={player}, ReliableKey={FormatReliableKey(key)}, PayloadLength={data.Length}.", this);
                }
                if (isDiagnosticClient && isReadinessChallengeCandidate)
                {
                    readinessChallengeRejectedReason = !isHostToClientMatchKey
                        ? ReadinessChallengeRejectReason.WrongReliableKey
                        : currentRunner == runner
                        ? ReadinessChallengeRejectReason.RunnerStopped
                        : ReadinessChallengeRejectReason.WrongRunner;
                    Debug.LogWarning($"[MatchReadiness][Client] Challenge callback rejected before handler. Reason={readinessChallengeRejectedReason}; CallbackRunner={(currentRunner == null ? "null" : currentRunner.GetHashCode().ToString())}, ManagerRunner={runner.GetHashCode()}, Sender={player}, ReliableKey={FormatReliableKey(key)}, PayloadLength={data.Length}.", this);
                }
                if (isRosterRequestKey || isRosterSnapshotKey || isHostToClientMatchKey || isClientToHostMatchKey)
                    Debug.LogWarning($"[ReliableData][Callback] Ignored reliable data. Reason={(currentRunner == null ? "runner is null" : currentRunner != runner ? "runner does not match manager runner" : "runner is not running")}, Runner={(currentRunner == null ? "null" : currentRunner.GetHashCode().ToString())}, ManagerRunner={(runner == null ? "null" : runner.GetHashCode().ToString())}, Sender={player}, ReliableKey={FormatReliableKey(key)}, PayloadLength={data.Length}.", this);
                return;
            }

            if (currentRunner.IsServer)
            {
                if (isRoleRosterAckKey)
                {
                    HandleRoleRosterAppliedAck(currentRunner, player, key, data);
                    return;
                }
                if (isClientToHostMatchKey)
                {
                    HandleMatchReadinessMessage(currentRunner, player, key, data);
                    return;
                }
                if (isReadinessDiagnosticKey)
                {
                    HandleClientReadinessDiagnostic(currentRunner, player, key, data);
                    return;
                }
                if (!isRosterRequestKey)
                {
                    if (data.Length >= 2 && data[0] != RoleProtocolVersion)
                    {
                        Debug.LogWarning(
                            $"[ReliableData][Host] Rejected incompatible client stream. Sender={player}, " +
                            $"ProtocolVersion={data[0]}, RequiredProtocolVersion={RoleProtocolVersion}, " +
                            $"MessageType={data[1]}, ReliableKey={FormatReliableKey(key)}, PayloadLength={data.Length}.", this);
                    }
                    return;
                }

                HandleReliableRoleRequest(currentRunner, player, key, data);
                return;
            }

            if (isRosterSnapshotKey)
                ApplyRoleRosterSnapshot(currentRunner, player, key, data);
            else if (isHostToClientMatchKey)
                HandleReadinessChallenge(currentRunner, player, key, data);
        }

        private void HandleReliableRoleRequest(NetworkRunner currentRunner, PlayerRef requester, ReliableKey key, ReadOnlySpan<byte> data)
        {
            if (!IsReliableDataMessageFrom(key, RoleRequestChannel, requester) ||
                !requester.IsRealPlayer || !currentRunner.ActivePlayers.Contains(requester))
            {
                Debug.LogWarning($"[RoleRoster][Host] Rejected role request callback. Reason=invalid stream key, requester or membership; Requester={requester}, ReliableKey={FormatReliableKey(key)}, ActivePlayers=[{string.Join(", ", currentRunner.ActivePlayers)}], Payload={FormatRolePayload(data)}.", this);
                return;
            }

            if (data.Length == 2 && data[0] == RoleProtocolVersion &&
                data[1] == RoleRosterRequestMessageType)
            {
                if (SceneManager.GetActiveScene().name == LobbySceneName && !startGameRequested)
                {
                    SendRoleRosterSnapshot(
                        requester.PlayerId,
                        RoleRequestStatus.Snapshot,
                        RoleRequestRejection.None,
                        targetPlayer: requester);
                    Debug.Log(
                        $"[RoleRoster][Host] Replied to roster request from {requester}. " +
                        $"ActivePlayers={currentRunner.ActivePlayers.Count()}, " +
                        $"AcceptedRoles={acceptedRoleRoster.Count(entry => currentRunner.ActivePlayers.Contains(entry.Key))}/{currentRunner.ActivePlayers.Count()}, " +
                        $"Roster=[{FormatRoleRoster(acceptedRoleRoster)}], Requester={requester}, Target={requester}.",
                        this);
                }
                else
                    Debug.LogWarning($"[RoleRoster][Host] Did not answer roster request. Requester={requester}, Scene={SceneManager.GetActiveScene().name}, StartGameRequested={startGameRequested}.", this);

                return;
            }

            if (data.Length != 3 || data[0] != RoleProtocolVersion || data[1] != RoleRequestMessageType)
            {
                SendRoleRosterSnapshot(requester.PlayerId, RoleRequestStatus.Rejected,
                    RoleRequestRejection.InvalidMessage, targetPlayer: requester);
                return;
            }

            byte roleCode = data[2];
            if (roleCode != (byte)NetworkPlayerTeam.Thief &&
                roleCode != (byte)NetworkPlayerTeam.OrchardOwner)
            {
                SendRoleRosterSnapshot(requester.PlayerId, RoleRequestStatus.Rejected,
                    RoleRequestRejection.InvalidRole, targetPlayer: requester);
                return;
            }

            ProcessRoleRequest(requester, (NetworkPlayerTeam)roleCode);
        }

        private void HandleRoleRosterAppliedAck(
            NetworkRunner source,
            PlayerRef sender,
            ReliableKey key,
            ReadOnlySpan<byte> data)
        {
            string rejection = null;
            if (source == null || source != runner || !source.IsRunning || !source.IsServer ||
                source.GameMode != GameMode.Host)
                rejection = "callback runner is not the active Host runner";
            else if (!IsReliableDataMessageFrom(key, RoleRosterAckChannel, sender))
                rejection = $"ReliableKey {FormatReliableKey(key)} is not an ACK stream bound to {sender}";
            else if (!sender.IsRealPlayer || !source.ActivePlayers.Contains(sender) || sender == source.LocalPlayer)
                rejection = $"sender {sender} is not an active remote PlayerRef";
            else if (data.Length != 2 + sizeof(int) + 2 + sizeof(uint))
                rejection = $"payload length {data.Length} != 12";
            else if (data[0] != RoleProtocolVersion || data[1] != RoleRosterAppliedAckMessageType)
                rejection = $"protocol/message mismatch version={data[0]}, type={data[1]}";

            int snapshotRevision = data.Length >= 2 + sizeof(int)
                ? BinaryPrimitives.ReadInt32LittleEndian(data.Slice(2, sizeof(int)))
                : -1;
            int activeCount = data.Length > 6 ? data[6] : -1;
            int acceptedRoleCount = data.Length > 7 ? data[7] : -1;
            uint rosterHash = data.Length >= 12 ? BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(8, sizeof(uint))) : 0;
            int hostActiveCount = source != null && source.IsRunning ? source.ActivePlayers.Count() : -1;
            int hostAcceptedRoleCount = source != null && source.IsRunning
                ? acceptedRoleRoster.Count(entry => source.ActivePlayers.Contains(entry.Key))
                : -1;
            uint hostRosterHash = source != null && source.IsRunning
                ? ComputeRoleRosterHash(source.ActivePlayers, acceptedRoleRoster)
                : 0;

            if (rejection == null && snapshotRevision != roleRosterRevision)
                rejection = $"stale/future SnapshotRevision={snapshotRevision}, HostRevision={roleRosterRevision}";
            if (rejection == null && activeCount != hostActiveCount)
                rejection = $"ActivePlayers={activeCount}, HostActivePlayers={hostActiveCount}";
            if (rejection == null && acceptedRoleCount != hostAcceptedRoleCount)
                rejection = $"AcceptedRoles={acceptedRoleCount}, HostAcceptedRoles={hostAcceptedRoleCount}";
            if (rejection == null && rosterHash != hostRosterHash)
                rejection = $"RosterHash={rosterHash:X8}, HostRosterHash={hostRosterHash:X8}";

            if (rejection != null)
            {
                Debug.LogWarning(
                    $"[RoleRoster][Host] Applied ACK rejected. Sender={sender}, SnapshotRevision={snapshotRevision}, " +
                    $"HostRevision={roleRosterRevision}, ReliableKey={FormatReliableKey(key)}, PayloadLength={data.Length}, " +
                    $"ActivePlayers={activeCount}/{hostActiveCount}, AcceptedRoles={acceptedRoleCount}/{hostAcceptedRoleCount}, " +
                    $"RosterHash={rosterHash:X8}/{hostRosterHash:X8}, " +
                    $"Reason={rejection}.", this);
                return;
            }

            bool firstAckForRevision = roleRosterRevisionAckedPlayers.Add(sender);
            PlayerRef[] acknowledged = roleRosterRevisionAckedPlayers
                .Where(player => source.ActivePlayers.Contains(player))
                .OrderBy(player => player.PlayerId)
                .ToArray();
            int hostAckCount = acknowledged.Length + (source.ActivePlayers.Contains(source.LocalPlayer) ? 1 : 0);
            Debug.Log(
                $"[RoleRoster][Host] Applied ACK {(firstAckForRevision ? "accepted" : "duplicate")}. " +
                $"Sender={sender}, SnapshotRevision={snapshotRevision}, AcceptedRoles={acceptedRoleCount}/{activeCount}, RosterHash={rosterHash:X8}, " +
                $"RemoteACKs=[{string.Join(", ", acknowledged)}], ACKsIncludingHost={hostAckCount}/{hostActiveCount}.", this);
            if (firstAckForRevision)
                InvokeChangedSafely();
        }

        public void OnReliableDataProgress(NetworkRunner currentRunner, PlayerRef player, ReliableKey key, float progress) { }
        private void FailGameSceneSetup(NetworkRunner currentRunner, string reason)
        {
            matchSceneSetupPending = false;
            matchSceneReadyLocally = false;
            matchSceneFailure = string.IsNullOrWhiteSpace(reason)
                ? "GameScene setup failed for an unspecified reason."
                : reason;

            StatusMessage = matchSceneFailure;
            Debug.LogError($"[GameSceneSetup][{(currentRunner.IsServer ? "Host" : "Client")}] {matchSceneFailure}", this);

            // Only Host can abort the shared match. A Client reports its failure through
            // the existing detailed Reliable Data readiness response.
            if (currentRunner.IsServer)
                RequestPrePlayAbort(matchSceneFailure);
        }

        private void TryCompletePendingGameSceneSetup()
        {
            if (!matchSceneSetupPending || runner == null || !runner.IsRunning || runner.IsServer ||
                SceneManager.GetActiveScene().name != GameSceneName)
                return;

            bool attached = matchState != null &&
                            matchState.Object != null &&
                            matchState.Object.IsValid;

            if (attached)
            {
                Debug.Log(
                    $"[GameSceneSetup][Client] NetworkMatchState attached. " +
                    $"ObjectValid={matchState.Object.IsValid}. Completing local scene setup.", this);
                matchSceneSetupPending = false;
                CompleteGameSceneSetup(runner);
                return;
            }

            if (Time.unscaledTime >= clientSceneObjectAttachDeadline)
            {
                string objectInfo = matchState == null
                    ? "ComponentMissing=true"
                    : $"ComponentFound=true, ObjectExists={(matchState.Object != null)}, " +
                      $"ObjectValid={(matchState.Object != null && matchState.Object.IsValid)}, " +
                      $"GameObjectActive={matchState.gameObject.activeInHierarchy}, " +
                      $"ComponentEnabled={matchState.enabled}";

                FailGameSceneSetup(
                    runner,
                    $"Client could not attach the GameScene NetworkMatchState within " +
                    $"{ClientSceneObjectAttachTimeoutSeconds:0} seconds. {objectInfo}. " +
                    "Check that Host and Client use the same GameScene asset and baked Fusion scene-object data.");
                return;
            }

            if (Time.unscaledTime >= nextClientReadinessDiagnosticTime)
            {
                nextClientReadinessDiagnosticTime = Time.unscaledTime + 2f;
                Debug.LogWarning(
                    "[GameSceneSetup][Client] Waiting for Fusion to attach NetworkMatchState. " +
                    $"ComponentFound={(matchState != null)}, " +
                    $"ObjectExists={(matchState != null && matchState.Object != null)}, " +
                    $"ObjectValid={(matchState != null && matchState.Object != null && matchState.Object.IsValid)}, " +
                    $"Remaining={Mathf.Max(0f, clientSceneObjectAttachDeadline - Time.unscaledTime):0.0}s",
                    this);
            }
        }

        private void CompleteGameSceneSetup(NetworkRunner currentRunner)
        {
            if (currentRunner == null || currentRunner != runner || !currentRunner.IsRunning ||
                SceneManager.GetActiveScene().name != GameSceneName || matchSceneSetupPending)
                return;

            if (matchState == null)
            {
                FailGameSceneSetup(currentRunner, "GameScene does not contain NetworkMatchState.");
                return;
            }

            if (matchState.Object == null || !matchState.Object.IsValid)
            {
                FailGameSceneSetup(currentRunner,
                    "NetworkMatchState was found, but its Fusion NetworkObject is not attached.");
                return;
            }

            if (currentRunner.IsServer && !matchState.HasStateAuthority)
            {
                FailGameSceneSetup(currentRunner,
                    "Host does not have State Authority over NetworkMatchState.");
                return;
            }

            PlayerSpawner[] spawners = FindObjectsByType<PlayerSpawner>(FindObjectsSortMode.None);
            if (spawners.Length != 1)
            {
                FailGameSceneSetup(currentRunner,
                    $"Expected exactly one PlayerSpawner in GameScene, found {spawners.Length}.");
                return;
            }
            playerSpawner = spawners[0];

            mangoTrees = FindObjectsByType<MangoTree>(FindObjectsSortMode.None);
            if (mangoTrees.Length == 0)
            {
                FailGameSceneSetup(currentRunner, "GameScene has no MangoTree spawn points.");
                return;
            }

            foreach (MangoTree mangoTree in mangoTrees)
            {
                if (mangoTree == null || !mangoTree.HasConfiguredMangoPoints)
                {
                    FailGameSceneSetup(currentRunner,
                        "GameScene contains a MangoTree with missing mango spawn points.");
                    return;
                }
            }

            if (!playerSpawner.Initialize(currentRunner, acceptedRoleRoster))
            {
                FailGameSceneSetup(currentRunner,
                    string.IsNullOrWhiteSpace(playerSpawner.InitializationError)
                        ? "PlayerSpawner could not initialize."
                        : playerSpawner.InitializationError);
                return;
            }

            if (currentRunner.IsServer)
            {
                foreach (MangoTree mangoTree in mangoTrees)
                {
                    if (mangoTree.EnsureInitialMangoesSpawned(currentRunner, out string mangoError))
                        continue;

                    FailGameSceneSetup(currentRunner, mangoError);
                    return;
                }
            }

            matchSceneFailure = null;
            matchSceneReadyLocally = true;
            StatusMessage = "GameScene loaded. Synchronizing player readiness.";
            Debug.Log(
                $"[GameSceneSetup][{(currentRunner.IsServer ? "Host" : "Client")}] " +
                "Scene objects, PlayerSpawner and MangoTree setup completed.", this);

            if (currentRunner.IsServer)
                BeginReadinessBarrier();
        }

        public void OnSceneLoadDone(NetworkRunner currentRunner)
        {
            if (currentRunner != runner)
                return;

            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.name == GameSceneName)
            {
                clientGameSceneLoadInProgress = false;
                matchSceneLoadDoneLocally = true;
                matchSceneReadyLocally = false;
                matchSceneFailure = null;
                matchSceneSetupPending = false;
                playerSpawner = null;
                mangoTrees = Array.Empty<MangoTree>();
                matchState = null;

                Debug.Log(
                    $"[GameSceneAudit] Peer={(currentRunner.IsServer ? "HOST" : "CLIENT")} | " +
                    $"Scene={activeScene.name} | Path={activeScene.path} | " +
                    $"BuildIndex={activeScene.buildIndex} | Loaded={activeScene.isLoaded}",
                    this);

                Assets.Scripts.GameManager.NetworkMatchState[] allMatchStates =
                    FindObjectsByType<Assets.Scripts.GameManager.NetworkMatchState>(
                        FindObjectsInactive.Include, FindObjectsSortMode.None);

                Assets.Scripts.GameManager.NetworkMatchState[] matchStates = allMatchStates
                    .Where(state => state != null && state.gameObject.scene == activeScene)
                    .ToArray();

                Debug.Log(
                    $"[GameSceneAudit] Peer={(currentRunner.IsServer ? "HOST" : "CLIENT")} | " +
                    $"AllStates={allMatchStates.Length} | StatesInActiveScene={matchStates.Length}",
                    this);

                foreach (Assets.Scripts.GameManager.NetworkMatchState state in matchStates)
                {
                    Debug.Log(
                        $"[GameSceneAudit] Object={state.gameObject.name} | " +
                        $"Active={state.gameObject.activeInHierarchy} | " +
                        $"ComponentEnabled={state.enabled} | " +
                        $"ObjectExists={(state.Object != null)} | " +
                        $"NetworkObjectValid={(state.Object != null && state.Object.IsValid)}",
                        state);
                }

                if (matchStates.Length != 1)
                {
                    FailGameSceneSetup(currentRunner,
                        $"Expected exactly one NetworkMatchState in active GameScene, found {matchStates.Length}.");
                }
                else
                {
                    matchState = matchStates[0];
                    bool objectAttached = matchState.Object != null && matchState.Object.IsValid;

                    if (!objectAttached && !currentRunner.IsServer)
                    {
                        // Scene load callback means Unity loaded the scene, but a Client can
                        // still be waiting for Fusion to attach the Host-assigned NetworkId.
                        // Keep the scene setup pending; do not send a premature Failure.
                        matchSceneSetupPending = true;
                        clientSceneObjectAttachDeadline =
                            Time.unscaledTime + ClientSceneObjectAttachTimeoutSeconds;

                        Debug.LogWarning(
                            "[GameSceneSetup][Client] NetworkMatchState was found in GameScene, " +
                            "but Fusion has not attached it yet. Waiting before reporting setup failure.",
                            this);
                    }
                    else
                    {
                        CompleteGameSceneSetup(currentRunner);
                    }
                }
            }
            else
            {
                playerSpawner = null;
                mangoTrees = Array.Empty<MangoTree>();
                matchState = null;
                matchSceneLoadDoneLocally = false;
                matchSceneReadyLocally = false;
                matchSceneSetupPending = false;
                clientSceneObjectAttachDeadline = 0f;

                if (activeScene.name == LobbySceneName)
                {
                    clientGameSceneLoadInProgress = false;
                    lobbySceneLoadDoneLocally = true;
                    if (currentRunner.IsServer && returnToLobbyRequested)
                        BeginLobbyReturnReadinessBarrier();
                    else if (currentRunner.IsServer && !startGameRequested)
                    {
                        ReconcileRoleRoster(currentRunner);
                        SendRoleRosterSnapshot(-1, RoleRequestStatus.Snapshot, RoleRequestRejection.None);
                        RefreshPlayers(currentRunner);
                    }
                    else
                    {
                        if (!currentRunner.IsServer)
                        {
                            hasReceivedRoleRosterSnapshot = false;
                            roleRosterRequestSent = false;
                            roleRosterRequestAttempts = 0;
                            pendingRoleRosterApplyAttempts = 0;
                            RequestRoleRosterSnapshot();
                        }
                        TrySendClientLobbyReturnAck();
                    }
                }
            }

            InvokeChangedSafely();
        }

        private ThiefCardUpgrade FindThiefCardUpgrade(PlayerRef player)
        {
            ThiefCardUpgrade found = null;

            ThiefCardUpgrade[] upgrades =
                FindObjectsByType<ThiefCardUpgrade>(
                    FindObjectsSortMode.None);

            foreach (ThiefCardUpgrade upgrade in upgrades)
            {
                if (upgrade == null ||
                    upgrade.Runner != runner ||
                    upgrade.Object == null ||
                    !upgrade.Object.IsValid)
                {
                    continue;
                }

                if (upgrade.Object.InputAuthority != player)
                    continue;

                // Fail closed if multiple components match one PlayerRef.
                if (found != null)
                {
                    Debug.LogError(
                        $"[ThiefCard] Multiple card components found for {player}.",
                        this);

                    return null;
                }

                found = upgrade;
            }

            return found;
        }

        private bool FinalizeThiefCardSelections(PlayerRef[] activePlayers)
        {
            if (runner == null ||
                !runner.IsRunning ||
                !runner.IsServer ||
                activePlayers == null)
            {
                return false;
            }

            HashSet<ThiefCardType> selectedCards = new();

            foreach (PlayerRef player in activePlayers)
            {
                if (!acceptedRoleRoster.TryGetValue(player, out NetworkPlayerTeam role))
                {
                    RequestPrePlayAbort(
                        $"Could not resolve the role of {player} during card selection.");
                    return false;
                }

                // OrchardOwner does not select a Thief card.
                if (role != NetworkPlayerTeam.Thief)
                    continue;

                ThiefCardUpgrade upgrade = FindThiefCardUpgrade(player);
                if (upgrade == null)
                {
                    RequestPrePlayAbort(
                        $"Thief {player} has no valid ThiefCardUpgrade component.");
                    return false;
                }

                if (!upgrade.IsThief)
                {
                    RequestPrePlayAbort(
                        $"Player {player} is assigned as Thief but NetworkPlayerRoleState does not recognize the role.");
                    return false;
                }

                ThiefCardType selectedCard = upgrade.SelectedCard;
                if (!upgrade.HasSelectedCard ||
                    selectedCard < ThiefCardType.Speed ||
                    selectedCard > ThiefCardType.ObstacleVault)
                {
                    RequestPrePlayAbort(
                        $"Thief {player} has no valid selected card.");
                    return false;
                }

                // Every Thief must finish with a different card.
                if (!selectedCards.Add(selectedCard))
                {
                    RequestPrePlayAbort(
                        $"Duplicate Thief card detected: {selectedCard}.");
                    return false;
                }

                Debug.Log(
                    $"[ThiefCard][Host] Player {player} locked card: {selectedCard}",
                    this);
            }

            if (selectedCards.Count != RequiredThieves)
            {
                RequestPrePlayAbort(
                    $"Expected {RequiredThieves} Thief card(s), but verified {selectedCards.Count}.");
                return false;
            }

            Debug.Log(
                $"[ThiefCard][Host] All {selectedCards.Count} Thief card(s) verified.",
                this);

            return true;
        }

        public void OnSceneLoadStart(NetworkRunner currentRunner)
        {
            if (currentRunner == runner)
            {
                if (!currentRunner.IsServer &&
                    SceneManager.GetActiveScene().name == LobbySceneName &&
                    lobbySceneLoadDoneLocally && !clientLobbyReturnInProgress &&
                    !returnToLobbyRequested)
                {
                    clientGameSceneLoadInProgress = true;
                    readinessChallengeCallbackCount = 0;
                    readinessChallengeRejectedReason = ReadinessChallengeRejectReason.NoCallback;
                    UpdateClientReadinessDiagnostic();
                }
                InvokeChangedSafely();
            }
        }
        public void OnObjectExitAOI(NetworkRunner currentRunner, NetworkObject obj, PlayerRef player) { }
        public void OnObjectEnterAOI(NetworkRunner currentRunner, NetworkObject obj, PlayerRef player) { }
    }
}
