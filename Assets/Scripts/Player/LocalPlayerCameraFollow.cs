using System.Collections.Generic;
using Assets.Scripts.GameManager;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(1000)]
public class LocalPlayerCameraFollow : MonoBehaviour
{
    private const string DefaultOverrideKey = "Default";
    private const string MenuSceneName = "MenuScene";
    private const string LobbySceneName = "LobbyScene";
    private const string GameSceneName = "MangoMapOnline";

    public static float CurrentYaw { get; private set; }

    // Named UI cursor overrides prevent one UI system (e.g. ThiefCardSelectionUI)
    // from clearing another UI system's cursor unlock (e.g. MatchResultUIController).
    private static readonly HashSet<string> ActiveUICursorOverrides = new();
    private static bool sceneHookRegistered;

    public static bool IsUICursorOverrideActive => ActiveUICursorOverrides.Count > 0;

    [Header("Mouse Look")]
    [SerializeField] private float mouseSensitivity = 0.12f;
    [SerializeField] private float minPitch = -25f;
    [SerializeField] private float maxPitch = 65f;

    [Header("Third Person Camera")]
    [SerializeField] private float cameraDistance = 5.5f;
    [SerializeField] private float targetHeight = 1.3f;
    [SerializeField] private float shoulderOffset = 0.35f;

    [Header("Spectator Orbit Camera")]
    [SerializeField] private float spectatorDistance = 5.8f;
    [SerializeField] private float spectatorTargetHeight = 1.65f;
    [SerializeField] private float spectatorShoulderOffset = 0.45f;

    [Header("Anti-Jitter")]
    [Tooltip("Giáº£m rung vá»‹ trÃ­ camera khi Transform cáº­p nháº­t tá»« network.")]
    [SerializeField] private float followSmoothTime = 0.045f;

    [Header("Camera Collision")]
    [Tooltip("Chá»‰ nhá»¯ng Layer Ä‘Æ°á»£c chá»n má»›i cÃ³ thá»ƒ cháº·n camera.")]
    [SerializeField] private LayerMask collisionLayers = ~0;
    [SerializeField] private float collisionRadius = 0.25f;
    [SerializeField] private float collisionBuffer = 0.08f;
    [Tooltip("Tá»‘c Ä‘á»™ camera lÃ¹i ra khi háº¿t váº­t cáº£n.")]
    [SerializeField] private float collisionReturnSpeed = 8f;

    [Header("Cursor")]
    [SerializeField] private bool ignoreHostJoinPanel = true;

    private Transform target;
    private NetworkMatchState matchState;
    private bool spectatorMode;
    private bool userManuallyUnlockedCursor;
    private bool hasAutoLockedForPlayingPhase;
    private float yaw;
    private float pitch = 12f;
    private float nextSearchTime;
    private float nextMatchStateSearchTime;
    private Vector3 smoothedPivot;
    private Vector3 pivotVelocity;
    private float currentDistance;
    private bool cameraInitialized;
    private readonly RaycastHit[] collisionHits = new RaycastHit[32];

    public bool IsSpectatorMode => spectatorMode;
    public Transform CurrentTarget => target;

    /// <summary>
    /// Legacy overload routed through the default override key.
    /// Prefer SetUICursorOverride(ownerKey, active) so independent UI systems cannot clobber each other.
    /// </summary>
    public static void SetUICursorOverride(bool active)
    {
        SetUICursorOverride(DefaultOverrideKey, active);
    }

    /// <summary>
    /// Scoped UI cursor override: while any owner holds an active override,
    /// the cursor remains unlocked and visible and camera mouse-look / click-to-lock are suppressed.
    /// </summary>
    public static void SetUICursorOverride(string ownerKey, bool active)
    {
        string key = string.IsNullOrEmpty(ownerKey) ? DefaultOverrideKey : ownerKey;

        if (active)
        {
            ActiveUICursorOverrides.Add(key);
            ApplyUnlockedCursor();
        }
        else
        {
            ActiveUICursorOverrides.Remove(key);
        }
    }

    /// <summary>
    /// Clears all UI cursor overrides and ensures the cursor stays visible and unlocked
    /// during transitions back to LobbyScene or MenuScene.
    /// </summary>
    public static void PrepareForMenuOrLobbyTransition()
    {
        ActiveUICursorOverrides.Clear();
        ApplyUnlockedCursor();
    }

    private static void ApplyUnlockedCursor()
    {
        if (Cursor.lockState != CursorLockMode.None)
            Cursor.lockState = CursorLockMode.None;
        if (!Cursor.visible)
            Cursor.visible = true;
    }

    private static void ApplyLockedCursor()
    {
        if (Cursor.lockState != CursorLockMode.Locked)
            Cursor.lockState = CursorLockMode.Locked;
        if (Cursor.visible)
            Cursor.visible = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        ActiveUICursorOverrides.Clear();
        CurrentYaw = 0f;

        if (sceneHookRegistered)
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            sceneHookRegistered = false;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureSceneHookRegistered()
    {
        if (sceneHookRegistered)
            return;

        SceneManager.sceneLoaded += HandleSceneLoaded;
        sceneHookRegistered = true;

        string activeScene = SceneManager.GetActiveScene().name;
        if (activeScene == MenuSceneName || activeScene == LobbySceneName)
            PrepareForMenuOrLobbyTransition();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == MenuSceneName || scene.name == LobbySceneName)
        {
            PrepareForMenuOrLobbyTransition();
        }
        else if (scene.name == GameSceneName)
        {
            ActiveUICursorOverrides.Clear();
        }
    }

    private void Awake()
    {
        EnsureSceneHookRegistered();
        yaw = transform.eulerAngles.y;
        CurrentYaw = yaw;
        currentDistance = cameraDistance;
    }

    private void OnEnable()
    {
        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
        NetworkMatchState.PhaseChanged += HandleMatchPhaseChanged;
        ResolveMatchState();
        SyncCursorForCurrentMatchPhase();
    }

    private void OnDisable()
    {
        NetworkMatchState.PhaseChanged -= HandleMatchPhaseChanged;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus)
            return;

        if (ShouldForceCursorUnlocked())
        {
            ApplyUnlockedCursor();
        }
        else if (IsMatchInPlayingPhase() && !userManuallyUnlockedCursor)
        {
            ApplyLockedCursor();
        }
    }

    private void Update()
    {
        if (!HasValidMatchState() && Time.unscaledTime >= nextMatchStateSearchTime)
        {
            nextMatchStateSearchTime = Time.unscaledTime + 0.25f;
            ResolveMatchState();
            SyncCursorForCurrentMatchPhase();
        }

        HandleCursor();
        HandleMouseLook();
        CurrentYaw = yaw;

        if (!spectatorMode && target == null && Time.unscaledTime >= nextSearchTime)
        {
            nextSearchTime = Time.unscaledTime + 0.25f;
            FindLocalPlayer();
        }
    }

    private void LateUpdate()
    {
        if (target == null)
            return;

        float deltaTime = Time.unscaledDeltaTime;
        if (deltaTime <= 0f)
            return;

        float activeHeight = spectatorMode ? spectatorTargetHeight : targetHeight;
        float activeShoulder = spectatorMode ? spectatorShoulderOffset : shoulderOffset;
        float activeDistance = spectatorMode ? spectatorDistance : cameraDistance;

        Vector3 rawPivot = target.position + Vector3.up * activeHeight;
        rawPivot += Quaternion.Euler(0f, yaw, 0f) * new Vector3(activeShoulder, 0f, 0f);

        if (!cameraInitialized)
        {
            smoothedPivot = rawPivot;
            pivotVelocity = Vector3.zero;
            currentDistance = activeDistance;
            cameraInitialized = true;
        }

        smoothedPivot = Vector3.SmoothDamp(
            smoothedPivot,
            rawPivot,
            ref pivotVelocity,
            Mathf.Max(0.001f, followSmoothTime),
            Mathf.Infinity,
            deltaTime
        );

        Quaternion orbitRotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 cameraDirection = orbitRotation * Vector3.back;
        float safeDistance = GetSafeCameraDistance(smoothedPivot, cameraDirection, activeDistance);

        if (safeDistance < currentDistance)
            currentDistance = safeDistance;
        else
            currentDistance = Mathf.MoveTowards(
                currentDistance,
                safeDistance,
                collisionReturnSpeed * deltaTime
            );

        transform.position = smoothedPivot + cameraDirection * currentDistance;
        Vector3 lookDirection = smoothedPivot - transform.position;

        if (lookDirection.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(
                lookDirection.normalized,
                Vector3.up
            );
        }
    }

    private float GetSafeCameraDistance(Vector3 pivot, Vector3 direction, float desiredDistance)
    {
        float safeDistance = desiredDistance;
        int hitCount = Physics.SphereCastNonAlloc(
            pivot,
            collisionRadius,
            direction,
            collisionHits,
            desiredDistance,
            collisionLayers,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = collisionHits[i];
            Collider hitCollider = hit.collider;
            if (hitCollider == null)
                continue;

            Transform hitTransform = hitCollider.transform;
            if (target != null &&
                (hitTransform == target || hitTransform.IsChildOf(target)))
                continue;

            if (hitCollider.isTrigger)
                continue;

            float candidateDistance = Mathf.Max(0.05f, hit.distance - collisionBuffer);
            if (candidateDistance < safeDistance)
                safeDistance = candidateDistance;
        }

        return safeDistance;
    }

    private void HandleMouseLook()
    {
        if (Mouse.current == null ||
            Cursor.lockState != CursorLockMode.Locked ||
            ShouldForceCursorUnlocked())
            return;

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        yaw += mouseDelta.x * mouseSensitivity;
        pitch -= mouseDelta.y * mouseSensitivity;
        yaw = Mathf.Repeat(yaw, 360f);
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    private void HandleCursor()
    {
        // Authoritative guard: while any UI cursor override is active (e.g. Card Selection,
        // Match Result screen) OR the match has reached Finished/Aborted, keep the cursor
        // unlocked and visible and never allow click/Tab to re-lock it.
        if (ShouldForceCursorUnlocked())
        {
            ApplyUnlockedCursor();
            return;
        }

        if (!hasAutoLockedForPlayingPhase && IsMatchInPlayingPhase() && Application.isFocused && !userManuallyUnlockedCursor)
        {
            hasAutoLockedForPlayingPhase = true;
            ApplyLockedCursor();
            return;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            userManuallyUnlockedCursor = true;
            UnlockCursor();
            return;
        }

        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                userManuallyUnlockedCursor = true;
                UnlockCursor();
            }
            else
            {
                userManuallyUnlockedCursor = false;
                LockCursor();
            }
            return;
        }

        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        if (ignoreHostJoinPanel && IsOverHostJoinPanel())
            return;

        userManuallyUnlockedCursor = false;
        LockCursor();
    }

    private bool ShouldForceCursorUnlocked()
    {
        return IsUICursorOverrideActive || IsMatchEndedPhase();
    }

    private bool HasValidMatchState()
    {
        return matchState != null && matchState.Object != null && matchState.Object.IsValid;
    }

    private bool IsMatchEndedPhase()
    {
        return HasValidMatchState() &&
               (matchState.Phase == NetworkMatchPhase.Finished || matchState.Phase == NetworkMatchPhase.Aborted);
    }

    private bool IsMatchInPlayingPhase()
    {
        return HasValidMatchState() && matchState.Phase == NetworkMatchPhase.Playing;
    }

    private void ResolveMatchState()
    {
        if (HasValidMatchState())
            return;

        NetworkMatchState[] states = FindObjectsByType<NetworkMatchState>();
        for (int i = 0; i < states.Length; i++)
        {
            NetworkMatchState candidate = states[i];
            if (candidate != null && candidate.Object != null && candidate.Object.IsValid)
            {
                matchState = candidate;
                return;
            }
        }
    }

    private void HandleMatchPhaseChanged(NetworkMatchState state)
    {
        if (state != null && state.Object != null && state.Object.IsValid)
            matchState = state;

        SyncCursorForCurrentMatchPhase();
    }

    private void SyncCursorForCurrentMatchPhase()
    {
        if (!HasValidMatchState())
            return;

        if (IsMatchEndedPhase())
        {
            hasAutoLockedForPlayingPhase = false;
            userManuallyUnlockedCursor = false;
            ApplyUnlockedCursor();
        }
        else if (IsMatchInPlayingPhase() && !IsUICursorOverrideActive && Application.isFocused && !userManuallyUnlockedCursor)
        {
            hasAutoLockedForPlayingPhase = true;
            ApplyLockedCursor();
        }
    }

    private bool IsOverHostJoinPanel()
    {
        if (Mouse.current == null)
            return false;

        Vector2 mousePosition = Mouse.current.position.ReadValue();
        // OnGUI dÃ¹ng tá»a Ä‘á»™ gá»‘c á»Ÿ gÃ³c trÃªn trÃ¡i.
        return mousePosition.x >= 0f &&
               mousePosition.x <= 340f &&
               mousePosition.y >= Screen.height - 250f &&
               mousePosition.y <= Screen.height;
    }

    private void LockCursor()
    {
        if (ShouldForceCursorUnlocked())
            return;

        ApplyLockedCursor();
    }

    private void UnlockCursor()
    {
        ApplyUnlockedCursor();
    }

    private void FindLocalPlayer()
    {
        NetworkPlayerController[] players =
            FindObjectsByType<NetworkPlayerController>(FindObjectsSortMode.None);

        foreach (NetworkPlayerController player in players)
        {
            if (player == null)
                continue;

            NetworkObject networkObject = player.GetComponent<NetworkObject>();
            if (networkObject == null || !networkObject.HasInputAuthority)
                continue;

            target = player.transform;
            yaw = target.eulerAngles.y;
            CurrentYaw = yaw;
            cameraInitialized = false;
            pivotVelocity = Vector3.zero;

            Debug.Log($"[Camera] Following local player: {player.name}", player);
            return;
        }
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;

        if (target != null)
        {
            yaw = target.eulerAngles.y;
            CurrentYaw = yaw;
        }

        cameraInitialized = false;
        pivotVelocity = Vector3.zero;
    }

    public void SetSpectatorMode(bool active, Transform spectatorTarget)
    {
        bool targetChanged = target != spectatorTarget || spectatorMode != active;
        spectatorMode = active;

        if (!active)
        {
            if (targetChanged)
            {
                target = null;
                cameraInitialized = false;
                pivotVelocity = Vector3.zero;
                FindLocalPlayer();
            }

            return;
        }

        target = spectatorTarget;
        if (target != null && targetChanged)
        {
            yaw = target.eulerAngles.y;
            pitch = Mathf.Clamp(16f, minPitch, maxPitch);
            CurrentYaw = yaw;
            cameraInitialized = false;
            pivotVelocity = Vector3.zero;
        }
    }

}

