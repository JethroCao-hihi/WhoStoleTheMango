using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Assets.Scripts.GameManager;
using Fusion;
using Fusion.Sockets;
using MangoHeist.Networking;
using MangoHeist.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Strictly opt-in CLI-gated automated QA driver for multi-client Windows Standalone testing.
/// Does NOTHING unless '-qa-auto' is explicitly passed on the command line.
/// Drives the real production UI/controllers and feeds real Fusion NetworkPlayerInput via
/// INetworkRunnerCallbacks without altering any gameplay script.
/// </summary>
public sealed class QAMultiplayerAutoDriver : MonoBehaviour, INetworkRunnerCallbacks
{
    private string mode = "host";       // host | client
    private string roomCode = "QATEST";
    private string roleArg = "owner";   // owner | thief
    private string scenario = "lobby2"; // lobby2 | full_thieveswin | full_ownerwins | deep_gameplay
    private int clientIndex;

    private int matchNumber = 1;
    private bool loginClicked;
    private bool sessionStarted;
    private bool roleRequested;
    private bool gameStarted;
    private bool disconnectTriggered;
    private bool cardSelected;
    private bool gameplayVerified;
    private bool ownerSkillsTriggered;
    private bool finishTriggered;
    private bool resultVerified;
    private bool postResultActionTriggered;
    private bool postTransitionVerified;
    private bool deepRoutineStarted;
    private bool match2Verified;
    private float gameSceneEnteredTime = -1f;
    private float playingEnteredTime = -1f;
    private float lobbyEnteredTime = -1f;
    private float resultEnteredTime = -1f;

    // Real Fusion NetworkPlayerInput state (active ONLY when deep_gameplay drives input)
    private NetworkRunner registeredRunner;
    private bool qaInputOverrideActive;
    private Vector2 qaMove;
    private float qaCameraYaw;
    private bool qaSprint;
    private bool qaCrouch;
    private bool qaRescue;
    private bool qaInteract;
    private bool qaHarvest;
    private bool qaJump;
    private bool qaDrop;
    private bool qaTrap;
    private bool qaDog;
    private bool qaSlipper;

    private readonly List<Vector3> navPath = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapIfRequested()
    {
        string[] args = Environment.GetCommandLineArgs();
        if (!args.Any(a => string.Equals(a, "-qa-auto", StringComparison.OrdinalIgnoreCase)))
            return;

        GameObject go = new GameObject("[QA_AutoDriver]");
        DontDestroyOnLoad(go);
        QAMultiplayerAutoDriver driver = go.AddComponent<QAMultiplayerAutoDriver>();
        driver.ParseArgs(args);
    }

    private void OnDestroy()
    {
        DetachRunnerCallbacks();
    }

    private void ParseArgs(string[] args)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-qa-mode") mode = args[i + 1].ToLowerInvariant();
            else if (args[i] == "-qa-room") roomCode = args[i + 1].ToUpperInvariant();
            else if (args[i] == "-qa-role") roleArg = args[i + 1].ToLowerInvariant();
            else if (args[i] == "-qa-scenario") scenario = args[i + 1].ToLowerInvariant();
            else if (args[i] == "-qa-index" && int.TryParse(args[i + 1], out int idx)) clientIndex = idx;
        }

        Log($"BOOT mode={mode} room={roomCode} role={roleArg} scenario={scenario} idx={clientIndex} scene={SceneManager.GetActiveScene().name}");
        StartCoroutine(RunLoop());
    }

    private IEnumerator RunLoop()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(0.4f);
            string scene = SceneManager.GetActiveScene().name;

            if (scene == "LoginScene")
                HandleLoginScene();
            else if (scene == "MenuScene")
                HandleMenuScene();
            else if (scene == "LobbyScene")
                HandleLobbyScene();
            else if (scene == "MangoMapOnline")
                HandleGameScene();
        }
    }

    private void HandleLoginScene()
    {
        if (loginClicked) return;

        LoginUIController login = FindAnyObjectByType<LoginUIController>();
        if (login == null) return;

        Log($"LOGIN_SCENE cursorLock={Cursor.lockState} cursorVisible={Cursor.visible}");
        loginClicked = true;
        login.OnGuestClicked();
        Log("LOGIN_GUEST_CLICKED -> loading MenuScene");
    }

    private void HandleMenuScene()
    {
        if (postResultActionTriggered && !postTransitionVerified)
        {
            postTransitionVerified = true;
            PhotonLobbyManager lm = PhotonLobbyManager.Existing;
            Log($"POST_EXIT_MENU_VERIFIED scene=MenuScene cursorLock={Cursor.lockState} cursorVisible={Cursor.visible} lobbyState={(lm != null ? lm.State.ToString() : "null")}");
            StartCoroutine(QuitAfterDelay(2f));
            return;
        }

        if (sessionStarted) return;

        PhotonLobbyManager manager = PhotonLobbyManager.EnsureInstance();
        if (manager == null) return;

        Log($"MENU_SCENE cursorLock={Cursor.lockState} cursorVisible={Cursor.visible} state={manager.State}");
        sessionStarted = true;

        if (mode == "host")
        {
            manager.CreateRoom(roomCode);
            Log($"HOST_CREATE_ROOM code={roomCode}");
        }
        else
        {
            StartCoroutine(DelayedJoin(manager, 8.0f + clientIndex * 2.0f));
        }
    }

    private IEnumerator DelayedJoin(PhotonLobbyManager manager, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        manager.JoinRoom(roomCode);
        Log($"CLIENT_JOIN_ROOM code={roomCode}");
    }

    private void HandleLobbyScene()
    {
        ClearQaInput();

        // Transition back to LobbyScene after Match 1 (handles both Host-initiated and Client-initiated BackToLobby!)
        if ((postResultActionTriggered || resultVerified) && !postTransitionVerified)
        {
            PhotonLobbyManager postLm = PhotonLobbyManager.Existing;
            if (postLm != null && postLm.CanChooseRole)
            {
                postTransitionVerified = true;
                Log($"POST_BACK_TO_LOBBY_VERIFIED match={matchNumber} scene=LobbyScene cursorLock={Cursor.lockState} cursorVisible={Cursor.visible} canChooseRole={postLm.CanChooseRole} players={postLm.PlayerLabels.Count}");

                if ((scenario == "deep_gameplay" || scenario == "natural_thieveswin_rematch") && matchNumber == 1)
                {
                    // Reset per-match state and start Match 2!
                    matchNumber = 2;
                    lobbyEnteredTime = Time.unscaledTime;
                    roleRequested = false;
                    gameStarted = false;
                    cardSelected = false;
                    gameplayVerified = false;
                    ownerSkillsTriggered = false;
                    finishTriggered = false;
                    resultVerified = false;
                    postResultActionTriggered = false;
                    postTransitionVerified = false;
                    deepRoutineStarted = false;
                    gameSceneEnteredTime = -1f;
                    playingEnteredTime = -1f;
                    resultEnteredTime = -1f;
                    Log("REMATCH_INITIATING match=2");
                    return;
                }

                StartCoroutine(QuitAfterDelay(3f));
            }
            return;
        }

        if (lobbyEnteredTime < 0f)
        {
            lobbyEnteredTime = Time.unscaledTime;
            Log($"LOBBY_ENTERED match={matchNumber} cursorLock={Cursor.lockState} cursorVisible={Cursor.visible}");
        }

        PhotonLobbyManager manager = PhotonLobbyManager.Existing;
        if (manager == null || !manager.IsInRoom) return;

        if (!roleRequested && manager.CanChooseRole && Time.unscaledTime - lobbyEnteredTime >= 1.5f)
        {
            roleRequested = true;
            NetworkPlayerTeam desired = roleArg == "owner" ? NetworkPlayerTeam.OrchardOwner : NetworkPlayerTeam.Thief;
            manager.RequestRoleSelection(desired);
            Log($"ROLE_REQUESTED match={matchNumber} desired={desired} room={manager.RoomCode} players={manager.PlayerLabels.Count}");
        }

        if (scenario == "lobby2")
        {
            if (Time.unscaledTime - lobbyEnteredTime >= 8f && !disconnectTriggered)
            {
                Log($"LOBBY2_SNAPSHOT room={manager.RoomCode} isHost={manager.IsHost} players={manager.PlayerLabels.Count} labels=[{string.Join(" | ", manager.PlayerLabels)}] canStart={manager.CanStartGame} status='{manager.StatusMessage}'");
                if (mode == "client")
                {
                    disconnectTriggered = true;
                    Log("LOBBY2_CLIENT_DISCONNECTING");
                    _ = manager.LeaveAndReturnToMenuAsync();
                    StartCoroutine(QuitAfterDelay(4f));
                }
                else
                {
                    disconnectTriggered = true;
                    StartCoroutine(HostVerifyDisconnectAndQuit(manager));
                }
            }
            return;
        }

        if (mode == "host" && !gameStarted && manager.CanStartGame && Time.unscaledTime - lobbyEnteredTime >= 5f)
        {
            gameStarted = true;
            Log($"HOST_START_GAME match={matchNumber} players={manager.PlayerLabels.Count} labels=[{string.Join(" | ", manager.PlayerLabels)}]");
            manager.StartGame();
        }
    }

    private IEnumerator HostVerifyDisconnectAndQuit(PhotonLobbyManager manager)
    {
        yield return new WaitForSecondsRealtime(6f);
        Log($"LOBBY2_HOST_AFTER_DISCONNECT players={manager.PlayerLabels.Count} labels=[{string.Join(" | ", manager.PlayerLabels)}] state={manager.State}");
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }

    private void HandleGameScene()
    {
        if (gameSceneEnteredTime < 0f)
        {
            gameSceneEnteredTime = Time.unscaledTime;
            Log($"GAMESCENE_ENTERED match={matchNumber} cursorLock={Cursor.lockState} cursorVisible={Cursor.visible}");
        }

        NetworkMatchState matchState = FindAnyObjectByType<NetworkMatchState>();
        NetworkPlayerController[] allPlayers = FindObjectsByType<NetworkPlayerController>();
        NetworkPlayerController localPlayer = allPlayers.FirstOrDefault(p => p != null && p.Object != null && p.Object.IsValid && p.Object.HasInputAuthority);
        if (matchState == null || localPlayer == null) return;

        if (scenario == "deep_gameplay" || scenario == "natural_thieveswin_rematch")
            EnsureRunnerCallbacks(localPlayer.Runner);

        // Preparing phase: select Thief card via real ThiefCardUpgrade RPC
        if (matchState.Phase == NetworkMatchPhase.Preparing && !cardSelected && localPlayer.IsThief && Time.unscaledTime - gameSceneEnteredTime >= 2.0f)
        {
            ThiefCardUpgrade upgrade = localPlayer.GetComponent<ThiefCardUpgrade>();
            if (upgrade != null && !upgrade.HasSelectedCard)
            {
                cardSelected = true;
                ThiefCardType card = clientIndex <= 1 ? ThiefCardType.Speed : ThiefCardType.ExtraStamina;
                Log($"THIEF_CARD_SELECT_ATTEMPT match={matchNumber} card={card} cursorLock={Cursor.lockState} cursorVisible={Cursor.visible}");
                upgrade.RequestSelectCard(card);
            }
        }

        // Playing phase checks
        if (matchState.Phase == NetworkMatchPhase.Playing)
        {
            if (playingEnteredTime < 0f)
            {
                playingEnteredTime = Time.unscaledTime;
                Log($"MATCH_PLAYING_ENTERED match={matchNumber} remaining={matchState.PlayingTimeRemaining:F1}s originalThieves={matchState.OriginalThiefCount} cursorLock={Cursor.lockState} cursorVisible={Cursor.visible}");
            }

            if ((scenario == "deep_gameplay" || scenario == "natural_thieveswin_rematch") && matchNumber == 2)
            {
                if (!match2Verified && Time.unscaledTime - playingEnteredTime >= 2.5f)
                {
                    match2Verified = true;
                    VerifyGameplayAndHUD(matchState, localPlayer, allPlayers);
                    NetworkPlayerData localData = localPlayer.GetComponent<NetworkPlayerData>();
                    int teamDeposited = FindObjectsByType<NetworkPlayerData>().Sum(d => d != null && d.Object != null && d.Object.IsValid ? d.DepositedMangoCount : 0);
                    Log($"MATCH2_REMATCH_VERIFIED scene={SceneManager.GetActiveScene().name} phase={matchState.Phase} " +
                        $"cursorLock={Cursor.lockState} cursorVisible={Cursor.visible} uiOverride={LocalPlayerCameraFollow.IsUICursorOverrideActive} " +
                        $"isDead={localPlayer.IsDead} hearts={localPlayer.CurrentHeartsForHUD}/{localPlayer.MaxHeartsForHUD} " +
                        $"teamDeposited={teamDeposited} bag={(localData != null ? localData.MangoCount : -1)} " +
                        $"trees={FindObjectsByType<MangoTree>().Length} worldMangoes={FindObjectsByType<NetworkMango>().Length}");
                    StartCoroutine(QuitAfterDelay(2.5f));
                }
                return;
            }

            if (!gameplayVerified && Time.unscaledTime - playingEnteredTime >= 1.5f)
            {
                gameplayVerified = true;
                VerifyGameplayAndHUD(matchState, localPlayer, allPlayers);
            }

            if (scenario == "deep_gameplay")
            {
                if (!deepRoutineStarted && Time.unscaledTime - playingEnteredTime >= 1.5f)
                {
                    deepRoutineStarted = true;
                    if (mode == "host")
                        StartCoroutine(DeepGameplayHostRoutine(matchState, localPlayer));
                    else if (clientIndex == 1)
                        StartCoroutine(DeepGameplayClient1Routine(matchState, localPlayer));
                    else
                        StartCoroutine(DeepGameplayClient2Routine(matchState, localPlayer));
                }
                return;
            }

            if (scenario == "natural_thieveswin_rematch")
            {
                if (!deepRoutineStarted && Time.unscaledTime - playingEnteredTime >= 1.5f)
                {
                    deepRoutineStarted = true;
                    if (mode == "client")
                        StartCoroutine(NaturalThievesWinThiefRoutine(matchState, localPlayer));
                    else
                        StartCoroutine(NaturalThievesWinHostObserver(matchState));
                }
                return;
            }

            // Legacy full_thieveswin / full_ownerwins scenarios
            if (mode == "host" && localPlayer.IsOwner && !ownerSkillsTriggered && Time.unscaledTime - playingEnteredTime >= 4f)
            {
                ownerSkillsTriggered = true;
                StartCoroutine(VerifyOwnerAbilitiesOnHost(localPlayer));
            }

            if (mode == "host" && !finishTriggered && Time.unscaledTime - playingEnteredTime >= 11f)
            {
                finishTriggered = true;
                NetworkMatchOutcome outcome = scenario == "full_ownerwins"
                    ? NetworkMatchOutcome.OrchardOwnerWins
                    : NetworkMatchOutcome.ThievesWin;
                bool ok = matchState.TryFinish(outcome);
                Log($"HOST_TRIGGER_FINISH outcome={outcome} ok={ok} phase={matchState.Phase}");
            }
        }

        // Finished phase: verify Match Result UI & Cursor unlocked on ALL peers!
        if (matchState.Phase == NetworkMatchPhase.Finished)
        {
            ClearQaInput();
            if (resultEnteredTime < 0f)
                resultEnteredTime = Time.unscaledTime;

            if (!resultVerified && Time.unscaledTime - resultEnteredTime >= 1.5f)
            {
                resultVerified = true;
                VerifyMatchResultAndCursor(matchState, localPlayer);
            }

            if (resultVerified && !postResultActionTriggered && Time.unscaledTime - resultEnteredTime >= 3.5f)
            {
                postResultActionTriggered = true;
                if (scenario == "deep_gameplay" || scenario == "natural_thieveswin_rematch")
                {
                    // Test CLIENT-INITIATED BackToLobby (Client 1 clicks BackToLobby on ThiefVictory/ThiefDefeat!)
                    if (mode == "client" && clientIndex == 1)
                    {
                        Log("RESULT_CLICK_BACK_TO_LOBBY (Client1)");
                        ClickActiveResultButton("BackToLobby");
                    }
                    else
                    {
                        Log($"RESULT_WAITING_FOR_CLIENT1_BACK_TO_LOBBY ({mode}#{clientIndex})");
                    }
                }
                else if (scenario == "full_thieveswin")
                {
                    if (mode == "host")
                    {
                        Log("RESULT_CLICK_BACK_TO_LOBBY (Host)");
                        ClickActiveResultButton("BackToLobby");
                    }
                    else
                    {
                        Log("RESULT_WAITING_FOR_HOST_BACK_TO_LOBBY (Client)");
                    }
                }
                else
                {
                    Log("RESULT_CLICK_EXIT_GAME");
                    ClickActiveResultButton("ExitGame");
                }
            }
        }
    }

    // =========================================================================
    // NATURAL THIEVES WIN (20/20 MANGOES + ESCAPE ZONE) & MATCH 2 REMATCH
    // =========================================================================

    private IEnumerator NaturalThievesWinHostObserver(NetworkMatchState matchState)
    {
        bool escapeLogged = false;
        while (IsPlaying(matchState))
        {
            if (matchState.IsEscapeActivated && !escapeLogged)
            {
                escapeLogged = true;
                Log($"HOST_OBSERVED_ESCAPE_ACTIVATED teamDeposited={GetTeamDeposited()}/{matchState.RequiredMangoGoal}");
            }
            yield return new WaitForSecondsRealtime(0.4f);
        }
        Log($"NATURAL_THIEVES_WIN_HOST_FINAL phase={matchState.Phase} outcome={matchState.Outcome} " +
            $"stats=[mangoes={matchState.FinalDepositedMangoes}/{matchState.RequiredMangoGoal},surv={matchState.FinalSurvivingThieves}/{matchState.OriginalThiefCount}]");
    }

    private IEnumerator NaturalThievesWinThiefRoutine(NetworkMatchState matchState, NetworkPlayerController localPlayer)
    {
        NetworkPlayerData localData = localPlayer.GetComponent<NetworkPlayerData>();
        OnlineGarden.AStarGrid grid = FindAnyObjectByType<OnlineGarden.AStarGrid>();
        MangoDeliveryPoint delivery = FindAnyObjectByType<MangoDeliveryPoint>();
        MangoTree[] allTrees = FindObjectsByType<MangoTree>()
            .Where(t => t != null && t.HasClimbPoints)
            .OrderBy(t => t.name)
            .ToArray();

        qaInputOverrideActive = true;
        qaCameraYaw = 0f;

        // Partition trees: Client 1 harvests indices 0, 1, 2; Client 2 harvests indices 3, 4
        int[] myTreeIndices = clientIndex == 1 ? new[] { 0, 1, 2 } : new[] { 3, 4 };
        bool verifiedMaxLoad = false;

        foreach (int treeIdx in myTreeIndices)
        {
            if (!IsPlaying(matchState) || matchState.IsEscapeActivated) break;
            if (treeIdx >= allTrees.Length) continue;

            MangoTree tree = allTrees[treeIdx];
            yield return SteerTowardPoint(localPlayer, grid, tree.ClimbStartPoint.position, 1.3f, 14f, sprint: true);
            qaMove = Vector2.zero;
            qaSprint = false;

            // Climb up
            for (int a = 0; a < 3 && !localPlayer.IsOnTreeForHUD && IsPlaying(matchState); a++)
            {
                qaInteract = true;
                float waitUntil = Time.unscaledTime + 4.5f;
                while (Time.unscaledTime < waitUntil && !localPlayer.IsOnTreeForHUD && IsPlaying(matchState))
                    yield return null;
            }
            if (!localPlayer.IsOnTreeForHUD) continue;

            // Harvest up to MaxMangoCount (5) from this tree
            int maxBag = NetworkPlayerData.MaxMangoCount;
            for (int h = 0; h < maxBag && localData != null && localData.MangoCount < maxBag && IsPlaying(matchState); h++)
            {
                int before = localData.MangoCount;
                qaHarvest = true;
                float waitUntil = Time.unscaledTime + 4.2f;
                while (Time.unscaledTime < waitUntil && localData.MangoCount == before && IsPlaying(matchState))
                    yield return null;
                if (localData.MangoCount == before)
                    break; // tree out of mangoes
            }

            // Try harvesting one extra time when bag == 5/5 to verify max carry cap!
            if (localData != null && localData.MangoCount >= maxBag && !verifiedMaxLoad)
            {
                qaHarvest = true;
                yield return new WaitForSecondsRealtime(0.5f);
                Log($"THIEF_MAX_CARRY_VERIFIED bag={localData.MangoCount}/{maxBag} isHarvestingAtCap={localPlayer.IsHarvestingForHUD}");
            }

            // Climb down
            qaInteract = true;
            float downWait = Time.unscaledTime + 5.0f;
            while (Time.unscaledTime < downWait && (localPlayer.IsOnTreeForHUD || localPlayer.IsClimbingForHUD) && IsPlaying(matchState))
                yield return null;

            // Measure full-load sprint speed once while carrying 5/5 mangoes
            if (!verifiedMaxLoad && localData != null && localData.MangoCount >= maxBag && delivery != null && IsPlaying(matchState))
            {
                verifiedMaxLoad = true;
                Vector3 p0 = localPlayer.transform.position;
                SteerStepWithGrid(p0, delivery.transform.position, grid, sprint: true);
                yield return new WaitForSecondsRealtime(1.0f);
                float distFullLoad = Vector3.Distance(p0, localPlayer.transform.position);
                Log($"THIEF_FULL_LOAD_SPEED_VERIFIED bag={localData.MangoCount}/{maxBag} distIn1s={distFullLoad:F2}m");
            }

            // Deliver at MangoDeliveryPoint
            if (delivery != null && localData != null && localData.MangoCount > 0 && IsPlaying(matchState))
            {
                yield return SteerTowardPoint(localPlayer, grid, delivery.transform.position, 0.7f, 16f, sprint: true);
                qaMove = Vector2.zero;
                qaSprint = false;
                yield return new WaitForSecondsRealtime(0.6f);
                if (localData != null && localData.Object != null && localData.Object.IsValid && IsPlaying(matchState))
                    Log($"THIEF_TRIP_DELIVERED personalDeposited={localData.DepositedMangoCount} teamDeposited={GetTeamDeposited()}/{matchState.RequiredMangoGoal} escapeActivated={matchState.IsEscapeActivated}");
            }
        }

        // Once escape activates (or all trips done), stand inside Escape Zone to trigger NATURAL ThievesWin!
        ThiefEscapeZone escapeZone = FindAnyObjectByType<ThiefEscapeZone>();
        Vector3 escapePos = escapeZone != null ? escapeZone.transform.position : (delivery != null ? delivery.transform.position : Vector3.zero);
        while (IsPlaying(matchState))
        {
            if (Vector3.Distance(localPlayer.transform.position, escapePos) > 0.9f)
                SteerStepWithGrid(localPlayer.transform.position, escapePos, grid, sprint: true);
            else
            {
                qaMove = Vector2.zero;
                qaSprint = false;
            }
            yield return new WaitForSecondsRealtime(0.25f);
        }

        ClearQaInput();
    }

    // =========================================================================
    // DEEP GAMEPLAY ROUTINES (Real Fusion OnInput steering & gameplay checks)
    // =========================================================================

    private IEnumerator DeepGameplayClient1Routine(NetworkMatchState matchState, NetworkPlayerController localPlayer)
    {
        NetworkPlayerData localData = localPlayer.GetComponent<NetworkPlayerData>();
        OnlineGarden.AStarGrid grid = FindAnyObjectByType<OnlineGarden.AStarGrid>();

        // --- 1. LOCOMOTION, SPRINT + STAMINA DRAIN/REGEN, CROUCH, JUMP ---
        Vector3 startPos = localPlayer.transform.position;
        float staminaStart = localPlayer.Stamina;

        // Sprint forward
        qaInputOverrideActive = true;
        qaCameraYaw = 0f;
        qaMove = new Vector2(0f, 1f);
        qaSprint = true;
        bool sawSprinting = false;
        float tEnd = Time.unscaledTime + 1.6f;
        while (Time.unscaledTime < tEnd && IsPlaying(matchState))
        {
            if (localPlayer.IsSprinting) sawSprinting = true;
            yield return null;
        }
        Vector3 afterSprintPos = localPlayer.transform.position;
        float staminaAfterSprint = localPlayer.Stamina;
        float sprintDelta = Vector3.Distance(startPos, afterSprintPos);

        // Rest to verify stamina recovery
        qaMove = Vector2.zero;
        qaSprint = false;
        yield return new WaitForSecondsRealtime(1.6f);
        float staminaAfterRest = localPlayer.Stamina;

        // Crouch walk
        Vector3 beforeCrouchPos = localPlayer.transform.position;
        qaMove = new Vector2(1f, 0f);
        qaCrouch = true;
        bool sawCrouching = false;
        tEnd = Time.unscaledTime + 1.0f;
        while (Time.unscaledTime < tEnd && IsPlaying(matchState))
        {
            if (localPlayer.IsCrouching) sawCrouching = true;
            yield return null;
        }
        float crouchDelta = Vector3.Distance(beforeCrouchPos, localPlayer.transform.position);
        qaCrouch = false;

        // Long jump
        qaMove = new Vector2(0f, 1f);
        qaJump = true;
        bool sawJumping = false;
        tEnd = Time.unscaledTime + 1.0f;
        while (Time.unscaledTime < tEnd && IsPlaying(matchState))
        {
            if (localPlayer.IsJumping) sawJumping = true;
            yield return null;
        }
        qaMove = Vector2.zero;

        Log($"THIEF_LOCOMOTION_VERIFIED sprintDelta={sprintDelta:F2}m sawSprinting={sawSprinting} " +
            $"stamina=[start={staminaStart:F1},afterSprint={staminaAfterSprint:F1},afterRest={staminaAfterRest:F1}] " +
            $"sawCrouching={sawCrouching} crouchDelta={crouchDelta:F2}m sawJumping={sawJumping}");

        // --- 2. TREE CLIMB, HARVEST (F), DROP (Q), CLIMB DOWN (E), PICKUP (E), DELIVERY ---
        MangoTree targetTree = FindNearestClimbableTree(localPlayer.transform.position);
        bool climbedTree = false;
        bool harvestedMango = false;
        bool droppedMango = false;
        bool climbedDown = false;
        bool pickedUpMango = false;
        bool deliveredMango = false;

        if (targetTree != null)
        {
            yield return SteerTowardPoint(localPlayer, grid, targetTree.ClimbStartPoint.position, 1.3f, 12f, sprint: true);
            qaMove = Vector2.zero;
            qaSprint = false;

            // Press E to climb
            bool sawClimbing = false;
            for (int attempt = 0; attempt < 3 && !localPlayer.IsOnTreeForHUD && IsPlaying(matchState); attempt++)
            {
                qaInteract = true;
                float waitUntil = Time.unscaledTime + 4.5f;
                while (Time.unscaledTime < waitUntil && !localPlayer.IsOnTreeForHUD && IsPlaying(matchState))
                {
                    if (localPlayer.IsClimbingForHUD) sawClimbing = true;
                    yield return null;
                }
            }
            climbedTree = localPlayer.IsOnTreeForHUD;
            Log($"THIEF_CLIMB_VERIFIED tree={targetTree.name} sawClimbing={sawClimbing} isOnTree={climbedTree}");

            // Press F to harvest mango on tree
            if (climbedTree && IsPlaying(matchState))
            {
                int bagBefore = localData != null ? localData.MangoCount : 0;
                bool sawHarvesting = false;
                qaHarvest = true;
                float waitUntil = Time.unscaledTime + 5.5f;
                while (Time.unscaledTime < waitUntil && IsPlaying(matchState))
                {
                    if (localPlayer.IsHarvestingForHUD) sawHarvesting = true;
                    if (localData != null && localData.MangoCount > bagBefore) break;
                    yield return null;
                }
                int bagAfterHarvest = localData != null ? localData.MangoCount : 0;
                harvestedMango = bagAfterHarvest > bagBefore;
                Log($"THIEF_HARVEST_VERIFIED sawHarvesting={sawHarvesting} bagBefore={bagBefore} bagAfter={bagAfterHarvest}");

                // Press Q to drop mango
                if (harvestedMango && IsPlaying(matchState))
                {
                    qaDrop = true;
                    yield return new WaitForSecondsRealtime(0.8f);
                    int bagAfterDrop = localData != null ? localData.MangoCount : 0;
                    int droppedCount = CountDroppedMangoes();
                    droppedMango = bagAfterDrop < bagAfterHarvest && droppedCount > 0;
                    Log($"THIEF_DROP_VERIFIED bagAfterDrop={bagAfterDrop} droppedInWorld={droppedCount}");
                }

                // Press E to climb down
                qaInteract = true;
                float downWait = Time.unscaledTime + 5.0f;
                while (Time.unscaledTime < downWait && (localPlayer.IsOnTreeForHUD || localPlayer.IsClimbingForHUD) && IsPlaying(matchState))
                    yield return null;
                climbedDown = !localPlayer.IsOnTreeForHUD && !localPlayer.IsClimbingForHUD;
                Log($"THIEF_CLIMB_DOWN_VERIFIED climbedDown={climbedDown}");
            }

            // Pick up dropped mango with E
            if (droppedMango && climbedDown && IsPlaying(matchState))
            {
                NetworkDroppedMangoMarker dropped = FindNearestDroppedMango(localPlayer.transform.position);
                if (dropped != null)
                {
                    int bagBeforePickup = localData != null ? localData.MangoCount : 0;
                    yield return SteerTowardPoint(localPlayer, grid, dropped.transform.position, 1.1f, 8f, sprint: false);
                    qaMove = Vector2.zero;
                    for (int attempt = 0; attempt < 3 && IsPlaying(matchState); attempt++)
                    {
                        qaInteract = true;
                        yield return new WaitForSecondsRealtime(0.6f);
                        if (localData != null && localData.MangoCount > bagBeforePickup) break;
                    }
                    int bagAfterPickup = localData != null ? localData.MangoCount : 0;
                    pickedUpMango = bagAfterPickup > bagBeforePickup;
                    Log($"THIEF_PICKUP_VERIFIED bagBefore={bagBeforePickup} bagAfter={bagAfterPickup}");
                }
            }

            // Walk to MangoDeliveryPoint to deposit mango
            MangoDeliveryPoint delivery = FindAnyObjectByType<MangoDeliveryPoint>();
            if (delivery != null && localData != null && localData.MangoCount > 0 && IsPlaying(matchState))
            {
                int depBefore = localData.DepositedMangoCount;
                yield return SteerTowardPoint(localPlayer, grid, delivery.transform.position, 0.8f, 15f, sprint: true);
                qaMove = Vector2.zero;
                qaSprint = false;
                yield return new WaitForSecondsRealtime(0.8f);
                int depAfter = localData.DepositedMangoCount;
                deliveredMango = depAfter > depBefore;
                Log($"THIEF_DELIVERY_VERIFIED depositedBefore={depBefore} depositedAfter={depAfter} bagRemaining={localData.MangoCount}");
            }
        }

        Log($"THIEF_LOOP_SUMMARY climbed={climbedTree} harvested={harvestedMango} dropped={droppedMango} climbedDown={climbedDown} pickedUp={pickedUpMango} delivered={deliveredMango}");

        // --- 3. WAIT FOR OWNER COMBAT -> DOWNED CRAWL -> CAPTURE #1 -> RESCUE -> CAPTURE #2 -> DEATH -> SPECTATOR ---
        bool crawlVerified = false;
        bool capture1Seen = false;
        bool rescueVerified = false;
        bool capture2Seen = false;
        bool spectatorVerified = false;

        float loopDeadline = Time.unscaledTime + 150f;
        while (IsPlaying(matchState) && Time.unscaledTime < loopDeadline)
        {
            if (localPlayer.IsDowned && !localPlayer.IsCaptured && !localPlayer.IsBeingCarried && !crawlVerified)
            {
                Vector3 crawlStart = localPlayer.transform.position;
                qaMove = new Vector2(0f, 1f);
                qaSprint = false;
                yield return new WaitForSecondsRealtime(1.2f);
                qaMove = Vector2.zero;
                float crawlDelta = Vector3.Distance(crawlStart, localPlayer.transform.position);
                crawlVerified = true;
                Log($"THIEF_DOWNED_CRAWL_VERIFIED hearts={localPlayer.CurrentHeartsForHUD} isDowned={localPlayer.IsDowned} crawlDelta={crawlDelta:F2}m");
            }
            else if (localPlayer.IsCaptured && !capture1Seen)
            {
                capture1Seen = true;
                qaMove = Vector2.zero;
                Log($"THIEF_CAPTURED_1_SEEN deathTimer={localPlayer.CaptureDeathTimeRemaining:F1}s");
            }
            else if (capture1Seen && !rescueVerified && !localPlayer.IsCaptured && !localPlayer.IsDead)
            {
                rescueVerified = true;
                Log($"THIEF_RESCUED_VERIFIED isCaptured={localPlayer.IsCaptured} isDowned={localPlayer.IsDowned} rescueProtection={localPlayer.RescueProtectionRemaining:F1}s hearts={localPlayer.CurrentHeartsForHUD}");
            }
            else if (rescueVerified && !capture2Seen && localPlayer.IsCaptured)
            {
                capture2Seen = true;
                qaMove = Vector2.zero;
                Log($"THIEF_CAPTURED_2_SEEN deathTimer={localPlayer.CaptureDeathTimeRemaining:F1}s (waiting for 45s capture death)");
            }
            else if (localPlayer.IsDead && !spectatorVerified)
            {
                // Give ThiefSpectatorController 1.5s to activate and attach camera
                yield return new WaitForSecondsRealtime(1.5f);
                ThiefSpectatorController spec = FindAnyObjectByType<ThiefSpectatorController>();
                LocalPlayerCameraFollow cam = FindAnyObjectByType<LocalPlayerCameraFollow>();
                RoleHUDVisibilityController vis = RoleHUDVisibilityController.ActiveInstance;
                GameObject mrs = GameObject.Find("MatchResultSystem");
                bool specPanelActive = mrs != null && mrs.transform.Find("SpectatorMode")?.gameObject.activeSelf == true;

                // Test dead player cannot move even if Move input is sent
                Vector3 deadPosBefore = localPlayer.transform.position;
                qaMove = new Vector2(0f, 1f);
                yield return new WaitForSecondsRealtime(1.0f);
                qaMove = Vector2.zero;
                float deadMoveDelta = Vector3.Distance(deadPosBefore, localPlayer.transform.position);

                // Test target switching API cleanly
                spec?.SelectNextTarget();
                yield return new WaitForSecondsRealtime(0.25f);
                spec?.SelectPreviousTarget();
                yield return new WaitForSecondsRealtime(0.25f);

                spectatorVerified = true;
                Log($"THIEF_SPECTATOR_VERIFIED isDead={localPlayer.IsDead} isSpectating={(spec != null && spec.IsSpectating)} " +
                    $"specPanelActive={specPanelActive} thiefHudHidden={(vis != null && !vis.ShouldShowThiefHud)} " +
                    $"ownerHudHidden={(vis != null && !vis.ShouldShowOwnerHud)} " +
                    $"camIsSpectator={(cam != null && cam.IsSpectatorMode)} camTarget={(cam != null && cam.CurrentTarget != null ? cam.CurrentTarget.name : "null")} " +
                    $"deadMoveDelta={deadMoveDelta:F3}m");
            }
            else
            {
                qaMove = Vector2.zero;
            }

            yield return new WaitForSecondsRealtime(0.25f);
        }

        ClearQaInput();
    }

    private IEnumerator DeepGameplayClient2Routine(NetworkMatchState matchState, NetworkPlayerController localPlayer)
    {
        OnlineGarden.AStarGrid grid = FindAnyObjectByType<OnlineGarden.AStarGrid>();
        qaInputOverrideActive = true;
        qaCameraYaw = 0f;

        // --- 1. WATER ZONE SLOW CHECK ---
        WaterZone water = FindAnyObjectByType<WaterZone>();
        bool enteredWater = false;
        if (water != null)
        {
            Vector3 waterCenter = water.GetComponent<Collider>() != null
                ? water.GetComponent<Collider>().bounds.center
                : water.transform.position;
            yield return SteerTowardPoint(localPlayer, grid, waterCenter, 1.0f, 14f, sprint: true, stopOnWater: true);
            enteredWater = localPlayer.IsInWater;
            Log($"THIEF_WATER_ZONE_VERIFIED found=True enteredWater={enteredWater} pos={localPlayer.transform.position}");
            // Walk back toward center so ready to rescue Client 1
            yield return SteerTowardPoint(localPlayer, grid, Vector3.zero, 2.5f, 10f, sprint: false);
        }
        else
        {
            Log("THIEF_WATER_ZONE_VERIFIED found=False enteredWater=False");
        }
        qaMove = Vector2.zero;

        // --- 2. MONITOR CLIENT 1: RESCUE ON 1ST CAPTURE, STAY ALIVE AS SPECTATOR TARGET ON 2ND ---
        bool rescuedOnce = false;
        bool loggedNonDeadSpectator = false;
        float deadline = Time.unscaledTime + 150f;
        while (IsPlaying(matchState) && Time.unscaledTime < deadline)
        {
            NetworkPlayerController otherThief = FindOtherThief(localPlayer);
            if (otherThief == null)
            {
                yield return new WaitForSecondsRealtime(0.3f);
                continue;
            }

            if (!rescuedOnce && otherThief.IsCaptured && !otherThief.IsDead)
            {
                Log($"CLIENT2_MOVING_TO_RESCUE target=P{otherThief.PlayerIdForHUD}");
                yield return SteerTowardPoint(localPlayer, grid, otherThief.transform.position, 1.4f, 14f, sprint: true);
                qaMove = Vector2.zero;
                qaSprint = false;
                qaRescue = true;
                bool sawRescuing = false;
                float rescueDeadline = Time.unscaledTime + 8.5f;
                while (Time.unscaledTime < rescueDeadline && otherThief.IsCaptured && !otherThief.IsDead && IsPlaying(matchState))
                {
                    if (localPlayer.IsRescuing) sawRescuing = true;
                    // Stay within rescue radius if needed
                    if (Vector3.Distance(localPlayer.transform.position, otherThief.transform.position) > 1.7f)
                        SteerStepDirect(localPlayer.transform.position, otherThief.transform.position, sprint: false);
                    else
                        qaMove = Vector2.zero;
                    yield return null;
                }
                qaRescue = false;
                qaMove = Vector2.zero;
                rescuedOnce = !otherThief.IsCaptured;
                Log($"CLIENT2_RESCUE_VERIFIED sawRescuing={sawRescuing} targetFreed={rescuedOnce}");

                // Step away so Host can re-capture Client 1 without Client 2 interfering
                yield return SteerTowardPoint(localPlayer, grid, new Vector3(6f, 0f, 6f), 1.5f, 6f, sprint: true);
                qaMove = Vector2.zero;
                qaSprint = false;
            }
            else if (otherThief.IsDead && !loggedNonDeadSpectator)
            {
                loggedNonDeadSpectator = true;
                GameObject mrs = GameObject.Find("MatchResultSystem");
                bool specPanelActive = mrs != null && mrs.transform.Find("SpectatorMode")?.gameObject.activeSelf == true;
                Log($"LIVING_THIEF_SPECTATOR_HIDDEN_VERIFIED specPanelActive={specPanelActive} otherThiefDead=True");
            }
            else
            {
                qaMove = Vector2.zero;
            }

            yield return new WaitForSecondsRealtime(0.3f);
        }

        ClearQaInput();
    }

    private IEnumerator DeepGameplayHostRoutine(NetworkMatchState matchState, NetworkPlayerController localOwner)
    {
        OnlineGarden.AStarGrid grid = FindAnyObjectByType<OnlineGarden.AStarGrid>();
        qaInputOverrideActive = true;
        qaCameraYaw = 0f;

        // Track Client 1 replicated movement and delivery
        NetworkPlayerController c1 = FindThiefByIndex(0);
        Vector3 c1InitialPos = c1 != null ? c1.transform.position : Vector3.zero;
        yield return new WaitForSecondsRealtime(4.0f);
        c1 = FindThiefByIndex(0);
        float c1ReplicatedDelta = c1 != null ? Vector3.Distance(c1InitialPos, c1.transform.position) : 0f;
        Log($"HOST_REPLICATED_THIEF_MOVE_VERIFIED target={(c1 != null ? "P" + c1.PlayerIdForHUD : "null")} delta={c1ReplicatedDelta:F2}m");

        // Wait until Client 1 finishes delivery (deposited >= 1) or timeout at 28s
        float deliveryWaitEnd = Time.unscaledTime + 28f;
        while (Time.unscaledTime < deliveryWaitEnd && IsPlaying(matchState))
        {
            int teamDep = GetTeamDeposited();
            if (teamDep > 0)
            {
                Log($"HOST_REPLICATED_DELIVERY_VERIFIED teamDeposited={teamDep}");
                break;
            }
            yield return new WaitForSecondsRealtime(0.5f);
        }

        // --- CAPTURE #1 OF CLIENT 1 (so Client 2 can rescue!) ---
        c1 = FindThiefByIndex(0);
        if (c1 != null && IsPlaying(matchState))
        {
            yield return HostDownCarryAndCaptureThief(matchState, localOwner, c1, grid, captureTag: "CAPTURE1");

            // Step away from tree so Client 2 can safely rescue Client 1
            Vector3 retreat = localOwner.transform.position + new Vector3(-6f, 0f, -6f);
            yield return SteerTowardPoint(localOwner, grid, retreat, 1.5f, 5f, sprint: false);
            qaMove = Vector2.zero;

            // Wait for Client 2 to rescue Client 1
            float rescueWaitEnd = Time.unscaledTime + 25f;
            while (Time.unscaledTime < rescueWaitEnd && c1.IsCaptured && !c1.IsDead && IsPlaying(matchState))
                yield return new WaitForSecondsRealtime(0.3f);

            // Wait for rescue protection (3s) to wear off before Capture #2
            if (!c1.IsCaptured && !c1.IsDead)
            {
                Log($"HOST_OBSERVED_RESCUE target=P{c1.PlayerIdForHUD} protection={c1.RescueProtectionRemaining:F1}s");
                yield return new WaitForSecondsRealtime(3.5f);
            }

            // --- CAPTURE #2 OF CLIENT 1 (let 45s countdown expire -> Death & Spectator Mode!) ---
            if (!c1.IsDead && IsPlaying(matchState))
            {
                yield return HostDownCarryAndCaptureThief(matchState, localOwner, c1, grid, captureTag: "CAPTURE2");
                qaMove = Vector2.zero;

                // Wait for real 45s capture death timer to expire naturally
                Log($"HOST_WAITING_FOR_CAPTURE_DEATH target=P{c1.PlayerIdForHUD} remaining={c1.CaptureDeathTimeRemaining:F1}s");
                float deathWaitEnd = Time.unscaledTime + 55f;
                while (Time.unscaledTime < deathWaitEnd && !c1.IsDead && IsPlaying(matchState))
                    yield return new WaitForSecondsRealtime(0.5f);

                GameObject mrs = GameObject.Find("MatchResultSystem");
                bool specPanelActive = mrs != null && mrs.transform.Find("SpectatorMode")?.gameObject.activeSelf == true;
                Log($"HOST_OBSERVED_THIEF_DEATH target=P{c1.PlayerIdForHUD} isDead={c1.IsDead} ownerSpectatorUIActive={specPanelActive}");

                // Wait 4.5s so Client 1 finishes its Spectator Mode audit before ending match
                yield return new WaitForSecondsRealtime(4.5f);
            }
        }

        // --- CAPTURE LAST LIVING THIEF (CLIENT 2) -> NATURAL ORCHARD OWNER WINS! ---
        NetworkPlayerController c2 = FindAnyLivingUnboundThief();
        if (c2 != null && IsPlaying(matchState))
        {
            Log($"HOST_HUNTING_LAST_THIEF target=P{c2.PlayerIdForHUD}");
            yield return HostDownCarryAndCaptureThief(matchState, localOwner, c2, grid, captureTag: "CAPTURE_FINAL");
            qaMove = Vector2.zero;

            // Wait up to 4s for NetworkMatchState to NATURALLY transition to Finished / OrchardOwnerWins!
            float naturalEndWait = Time.unscaledTime + 4.0f;
            while (Time.unscaledTime < naturalEndWait && matchState.Phase == NetworkMatchPhase.Playing)
                yield return new WaitForSecondsRealtime(0.2f);

            Log($"NATURAL_OWNER_WINS_CHECK phase={matchState.Phase} outcome={matchState.Outcome} " +
                $"stats=[mangoes={matchState.FinalDepositedMangoes}/{matchState.RequiredMangoGoal},surv={matchState.FinalSurvivingThieves}/{matchState.OriginalThiefCount},elim={matchState.FinalEliminatedThieves},cap={matchState.FinalCapturedThieves}]");
        }

        ClearQaInput();
    }

    private IEnumerator HostDownCarryAndCaptureThief(
        NetworkMatchState matchState,
        NetworkPlayerController owner,
        NetworkPlayerController thief,
        OnlineGarden.AStarGrid grid,
        string captureTag)
    {
        // Step 1: Chase Thief & attack using REAL Owner skills (Trap / Dog / Slipper via Fusion OnInput!)
        float chaseDeadline = Time.unscaledTime + 28f;
        float nextSkillTime = 0f;
        int skillStep = 0;
        while (Time.unscaledTime < chaseDeadline && !thief.IsDowned && !thief.IsCaptured && !thief.IsDead && IsPlaying(matchState))
        {
            float dist = Vector3.Distance(owner.transform.position, thief.transform.position);
            if (dist > 1.6f)
                SteerStepWithGrid(owner.transform.position, thief.transform.position, grid, sprint: false);
            else
                SteerStepDirect(owner.transform.position, thief.transform.position, sprint: false);

            if (dist <= 3.5f && Time.unscaledTime >= nextSkillTime)
            {
                nextSkillTime = Time.unscaledTime + 1.1f;
                int choice = skillStep++ % 3;
                if (choice == 0) qaDog = true;
                else if (choice == 1) qaSlipper = true;
                else qaTrap = true;
            }
            yield return new WaitForSecondsRealtime(0.15f);
        }
        qaMove = Vector2.zero;
        Log($"HOST_{captureTag}_DOWNED target=P{thief.PlayerIdForHUD} isDowned={thief.IsDowned} hearts={thief.CurrentHeartsForHUD}");

        if (!thief.IsDowned || thief.IsDead || !IsPlaying(matchState))
            yield break;

        // Give Client 1 a brief moment on first down to verify crawl movement
        if (captureTag == "CAPTURE1")
            yield return new WaitForSecondsRealtime(1.5f);

        // Step 2: Carry downed Thief with real Interact (E)
        float carryDeadline = Time.unscaledTime + 12f;
        while (Time.unscaledTime < carryDeadline && !thief.IsBeingCarried && !thief.IsCaptured && !thief.IsDead && IsPlaying(matchState))
        {
            float dist = Vector3.Distance(owner.transform.position, thief.transform.position);
            if (dist > 1.4f)
                SteerStepWithGrid(owner.transform.position, thief.transform.position, grid, sprint: false);
            else
            {
                qaMove = Vector2.zero;
                qaInteract = true;
            }
            yield return new WaitForSecondsRealtime(0.25f);
        }
        qaMove = Vector2.zero;
        Log($"HOST_{captureTag}_CARRY target=P{thief.PlayerIdForHUD} isBeingCarried={thief.IsBeingCarried} ownerCarrying={owner.IsCarryingThiefForHUD}");

        if (!thief.IsBeingCarried || !IsPlaying(matchState))
            yield break;

        // Step 3: Walk to nearest MangoTree.CapturePoint and press Interact (E) to capture!
        MangoTree captureTree = FindNearestCaptureTree(owner.transform.position);
        if (captureTree != null)
        {
            yield return SteerTowardPoint(owner, grid, captureTree.CapturePoint.position, 1.8f, 15f, sprint: false);
            qaMove = Vector2.zero;
            for (int attempt = 0; attempt < 4 && !thief.IsCaptured && IsPlaying(matchState); attempt++)
            {
                qaInteract = true;
                yield return new WaitForSecondsRealtime(0.4f);
            }
            Log($"HOST_{captureTag}_CAPTURED target=P{thief.PlayerIdForHUD} tree={captureTree.name} isCaptured={thief.IsCaptured} deathTimer={thief.CaptureDeathTimeRemaining:F1}s");
        }
    }

    // =========================================================================
    // NAVIGATION & HELPER METHODS
    // =========================================================================

    private IEnumerator SteerTowardPoint(
        NetworkPlayerController player,
        OnlineGarden.AStarGrid grid,
        Vector3 destination,
        float stopRadius,
        float timeoutSeconds,
        bool sprint,
        bool stopOnWater = false)
    {
        float deadline = Time.unscaledTime + timeoutSeconds;
        while (Time.unscaledTime < deadline && player != null && !player.IsDead)
        {
            if (stopOnWater && player.IsInWater)
                break;

            Vector3 flatDiff = destination - player.transform.position;
            flatDiff.y = 0f;
            if (flatDiff.magnitude <= stopRadius)
                break;

            SteerStepWithGrid(player.transform.position, destination, grid, sprint);
            yield return new WaitForSecondsRealtime(0.12f);
        }
        qaMove = Vector2.zero;
        qaSprint = false;
    }

    private void SteerStepWithGrid(Vector3 from, Vector3 to, OnlineGarden.AStarGrid grid, bool sprint)
    {
        Vector3 target = to;
        if (grid != null && grid.isActiveAndEnabled && grid.TryFindPath(from, to, navPath) && navPath.Count > 1)
        {
            target = navPath[1];
        }
        SteerStepDirect(from, target, sprint);
    }

    private void SteerStepDirect(Vector3 from, Vector3 to, bool sprint)
    {
        Vector3 dir = to - from;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f)
        {
            qaMove = Vector2.zero;
            qaSprint = false;
            return;
        }
        dir.Normalize();
        qaCameraYaw = 0f;
        qaMove = new Vector2(dir.x, dir.z);
        qaSprint = sprint;
    }

    private static bool IsPlaying(NetworkMatchState ms) =>
        ms != null && ms.Object != null && ms.Object.IsValid && ms.Phase == NetworkMatchPhase.Playing;

    private static MangoTree FindNearestClimbableTree(Vector3 pos)
    {
        return FindObjectsByType<MangoTree>()
            .Where(t => t != null && t.HasClimbPoints)
            .OrderBy(t => (t.ClimbStartPoint.position - pos).sqrMagnitude)
            .FirstOrDefault();
    }

    private static MangoTree FindNearestCaptureTree(Vector3 pos)
    {
        return FindObjectsByType<MangoTree>()
            .Where(t => t != null && t.HasCapturePoint)
            .OrderBy(t => (t.CapturePoint.position - pos).sqrMagnitude)
            .FirstOrDefault();
    }

    private static int CountDroppedMangoes()
    {
        return FindObjectsByType<NetworkDroppedMangoMarker>()
            .Count(m => m != null && m.Object != null && m.Object.IsValid && m.IsDropped);
    }

    private static NetworkDroppedMangoMarker FindNearestDroppedMango(Vector3 pos)
    {
        return FindObjectsByType<NetworkDroppedMangoMarker>()
            .Where(m => m != null && m.Object != null && m.Object.IsValid && m.IsDropped)
            .OrderBy(m => (m.transform.position - pos).sqrMagnitude)
            .FirstOrDefault();
    }

    private static int GetTeamDeposited()
    {
        return FindObjectsByType<NetworkPlayerData>()
            .Where(d => d != null && d.Object != null && d.Object.IsValid)
            .Sum(d => Mathf.Max(0, d.DepositedMangoCount));
    }

    private static NetworkPlayerController FindOtherThief(NetworkPlayerController local)
    {
        return FindObjectsByType<NetworkPlayerController>()
            .Where(p => p != null && p != local && p.Object != null && p.Object.IsValid && p.IsThief)
            .OrderBy(p => p.PlayerIdForHUD)
            .FirstOrDefault();
    }

    private static NetworkPlayerController FindThiefByIndex(int index)
    {
        NetworkPlayerController[] thieves = FindObjectsByType<NetworkPlayerController>()
            .Where(p => p != null && p.Object != null && p.Object.IsValid && p.IsThief)
            .OrderBy(p => p.PlayerIdForHUD)
            .ToArray();
        return index >= 0 && index < thieves.Length ? thieves[index] : null;
    }

    private static NetworkPlayerController FindAnyLivingUnboundThief()
    {
        return FindObjectsByType<NetworkPlayerController>()
            .Where(p => p != null && p.Object != null && p.Object.IsValid && p.IsThief && !p.IsDead && !p.IsCaptured)
            .OrderBy(p => p.PlayerIdForHUD)
            .FirstOrDefault();
    }

    private void ClearQaInput()
    {
        qaInputOverrideActive = false;
        qaMove = Vector2.zero;
        qaSprint = false;
        qaCrouch = false;
        qaRescue = false;
        qaInteract = false;
        qaHarvest = false;
        qaJump = false;
        qaDrop = false;
        qaTrap = false;
        qaDog = false;
        qaSlipper = false;
    }

    private void EnsureRunnerCallbacks(NetworkRunner runner)
    {
        if (runner == null || !runner.IsRunning) return;
        if (registeredRunner == runner) return;
        DetachRunnerCallbacks();
        registeredRunner = runner;
        registeredRunner.AddCallbacks(this);
        Log($"QA_RUNNER_CALLBACKS_ATTACHED runner={runner.GetHashCode()}");
    }

    private void DetachRunnerCallbacks()
    {
        if (registeredRunner != null)
        {
            registeredRunner.RemoveCallbacks(this);
            registeredRunner = null;
        }
    }

    // =========================================================================
    // AUDIT & LEGACY HELPERS
    // =========================================================================

    private void VerifyGameplayAndHUD(NetworkMatchState matchState, NetworkPlayerController localPlayer, NetworkPlayerController[] allPlayers)
    {
        RoleHUDVisibilityController vis = RoleHUDVisibilityController.ActiveInstance;
        MangoTree[] trees = FindObjectsByType<MangoTree>();
        NetworkMango[] mangoes = FindObjectsByType<NetworkMango>();
        OnlineGarden.AStarGrid grid = FindAnyObjectByType<OnlineGarden.AStarGrid>();
        ThiefEscapeZone zone = FindAnyObjectByType<ThiefEscapeZone>();
        NetworkPlayerData localData = localPlayer.GetComponent<NetworkPlayerData>();

        string positions = string.Join("; ", allPlayers.Select(p =>
            $"P{p.PlayerIdForHUD}({p.CurrentRole})@{p.transform.position.x:F1},{p.transform.position.z:F1}"));

        Log($"GAMEPLAY_AUDIT match={matchNumber} localRole={localPlayer.CurrentRole} players={allPlayers.Length} [{positions}] " +
            $"showThiefHUD={(vis != null && vis.ShouldShowThiefHud)} showOwnerHUD={(vis != null && vis.ShouldShowOwnerHud)} " +
            $"showCardUI={(vis != null && vis.ShouldShowCardSelectionUI)} " +
            $"hearts={localPlayer.CurrentHeartsForHUD}/{localPlayer.MaxHeartsForHUD} stamina={localPlayer.Stamina:F0}/{localPlayer.MaxStaminaForHUD:F0} " +
            $"mangoesInBag={(localData != null ? localData.MangoCount : -1)} trees={trees.Length} worldMangoes={mangoes.Length} " +
            $"gridValid={(grid != null && grid.isActiveAndEnabled)} escapeZoneValid={(zone != null)} " +
            $"cursorLock={Cursor.lockState} cursorVisible={Cursor.visible}");
    }

    private IEnumerator VerifyOwnerAbilitiesOnHost(NetworkPlayerController localOwner)
    {
        NetworkGardenOwner ownerSkill = localOwner.GetComponent<NetworkGardenOwner>();
        if (ownerSkill == null)
        {
            Log("OWNER_SKILLS_FAIL missing NetworkGardenOwner");
            yield break;
        }

        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        typeof(NetworkGardenOwner).GetMethod("TrySpawnTrap", flags)?.Invoke(ownerSkill, null);
        yield return new WaitForSecondsRealtime(0.4f);
        typeof(NetworkGardenOwner).GetMethod("TrySpawnDog", flags)?.Invoke(ownerSkill, null);
        yield return new WaitForSecondsRealtime(0.4f);
        typeof(NetworkGardenOwner).GetMethod("TrySpawnSlipper", flags)?.Invoke(ownerSkill, null);
        yield return new WaitForSecondsRealtime(0.6f);

        int trapCount = FindObjectsByType<OnlineGarden.GardenTrap>().Length;
        int dogCount = FindObjectsByType<OnlineGarden.GardenDog>().Length;
        int slipperCount = FindObjectsByType<OnlineGarden.SlipperProjectile>().Length;
        Log($"OWNER_SKILLS_VERIFIED traps={trapCount} dogs={dogCount} slippers={slipperCount} " +
            $"trapCD={ownerSkill.TrapCooldownRemaining:F1}s dogActive={ownerSkill.IsDogActive} dogCD={ownerSkill.DogCooldownRemaining:F1}s slipperCD={ownerSkill.SlipperCooldownRemaining:F1}s");
    }

    private void VerifyMatchResultAndCursor(NetworkMatchState matchState, NetworkPlayerController localPlayer)
    {
        RoleHUDVisibilityController vis = RoleHUDVisibilityController.ActiveInstance;
        GameObject mrs = GameObject.Find("MatchResultSystem");
        bool tv = mrs != null && mrs.transform.Find("ThiefVictory")?.gameObject.activeSelf == true;
        bool td = mrs != null && mrs.transform.Find("ThiefDefeat")?.gameObject.activeSelf == true;
        bool ov = mrs != null && mrs.transform.Find("OwnerVictory")?.gameObject.activeSelf == true;
        bool od = mrs != null && mrs.transform.Find("OwnerDefeat")?.gameObject.activeSelf == true;
        bool spec = mrs != null && mrs.transform.Find("SpectatorMode")?.gameObject.activeSelf == true;

        Log($"MATCH_RESULT_AUDIT match={matchNumber} role={localPlayer.CurrentRole} outcome={matchState.Outcome} " +
            $"panels=[TV={tv},TD={td},OV={ov},OD={od},Spec={spec}] " +
            $"hudHidden=[ThiefHUD={(vis != null && vis.ShouldShowThiefHud)},OwnerHUD={(vis != null && vis.ShouldShowOwnerHud)}] " +
            $"cursorLock={Cursor.lockState} cursorVisible={Cursor.visible} " +
            $"uiOverride={LocalPlayerCameraFollow.IsUICursorOverrideActive} " +
            $"stats=[mangoes={matchState.FinalDepositedMangoes}/{matchState.RequiredMangoGoal},surv={matchState.FinalSurvivingThieves}/{matchState.OriginalThiefCount},elim={matchState.FinalEliminatedThieves},cap={matchState.FinalCapturedThieves}]");
    }

    private void ClickActiveResultButton(string buttonName)
    {
        GameObject mrs = GameObject.Find("MatchResultSystem");
        if (mrs == null) return;

        foreach (Transform panel in mrs.transform)
        {
            if (!panel.gameObject.activeSelf) continue;
            Button[] buttons = panel.GetComponentsInChildren<Button>(false);
            foreach (Button btn in buttons)
            {
                if (btn.name == buttonName)
                {
                    Log($"CLICKING_BUTTON panel={panel.name} button={btn.name} interactable={btn.interactable}");
                    btn.onClick.Invoke();
                    return;
                }
            }
        }
        Log($"CLICKING_BUTTON_FAILED could not find active '{buttonName}'");
    }

    private IEnumerator QuitAfterDelay(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        Log("QA_RUN_COMPLETE_EXIT");
        Application.Quit();
    }

    private void Log(string msg)
    {
        Debug.Log($"[QA_AUTO][{mode}#{clientIndex}] {msg}");
    }

    // =========================================================================
    // INetworkRunnerCallbacks (ONLY feeds OnInput during active deep_gameplay QA)
    // =========================================================================

    public void OnInput(NetworkRunner currentRunner, NetworkInput input)
    {
        if (!qaInputOverrideActive || currentRunner != registeredRunner)
            return;

        NetworkButtons buttons = default;
        buttons.Set(PlayerInputButton.Interact, qaInteract);
        buttons.Set(PlayerInputButton.Harvest, qaHarvest);
        buttons.Set(PlayerInputButton.Jump, qaJump);
        buttons.Set(PlayerInputButton.DropMango, qaDrop);
        buttons.Set(PlayerInputButton.Sprint, qaSprint);
        buttons.Set(PlayerInputButton.Crouch, qaCrouch);
        buttons.Set(PlayerInputButton.Rescue, qaRescue);
        buttons.Set(PlayerInputButton.GardenTrap, qaTrap);
        buttons.Set(PlayerInputButton.GardenDog, qaDog);
        buttons.Set(PlayerInputButton.GardenSlipper, qaSlipper);

        input.Set(new NetworkPlayerInput
        {
            Move = qaMove,
            Buttons = buttons,
            CameraYaw = qaCameraYaw
        });

        qaInteract = false;
        qaHarvest = false;
        qaJump = false;
        qaDrop = false;
        qaTrap = false;
        qaDog = false;
        qaSlipper = false;
    }

    public void OnPlayerJoined(NetworkRunner runner, PlayerRef player) { }
    public void OnPlayerLeft(NetworkRunner runner, PlayerRef player) { }
    public void OnInputMissing(NetworkRunner runner, PlayerRef player, NetworkInput input) { }
    public void OnShutdown(NetworkRunner runner, ShutdownReason shutdownReason) { registeredRunner = null; }
    public void OnConnectedToServer(NetworkRunner runner) { }
    public void OnDisconnectedFromServer(NetworkRunner runner, NetDisconnectReason reason) { }
    public void OnConnectRequest(NetworkRunner runner, NetworkRunnerCallbackArgs.ConnectRequest request, byte[] token) { }
    public void OnConnectFailed(NetworkRunner runner, NetAddress remoteAddress, NetConnectFailedReason reason) { }
    public void OnUserSimulationMessage(NetworkRunner runner, SimulationMessagePtr message) { }
    public void OnSessionListUpdated(NetworkRunner runner, List<SessionInfo> sessionList) { }
    public void OnCustomAuthenticationResponse(NetworkRunner runner, Dictionary<string, object> data) { }
    public void OnHostMigration(NetworkRunner runner, HostMigrationToken hostMigrationToken) { }
    public void OnReliableDataReceived(NetworkRunner runner, PlayerRef player, ReliableKey key, ReadOnlySpan<byte> data) { }
    public void OnReliableDataProgress(NetworkRunner runner, PlayerRef player, ReliableKey key, float progress) { }
    public void OnSceneLoadDone(NetworkRunner runner) { }
    public void OnSceneLoadStart(NetworkRunner runner) { }
    public void OnObjectExitAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
    public void OnObjectEnterAOI(NetworkRunner runner, NetworkObject obj, PlayerRef player) { }
}



