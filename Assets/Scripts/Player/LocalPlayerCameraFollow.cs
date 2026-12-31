using MangoHeist.UI.Mobile;
using Fusion;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(1000)]
public class LocalPlayerCameraFollow : MonoBehaviour
{
    public static float CurrentYaw { get; private set; }

    // UI bật cờ này khi cần người chơi thao tác bằng chuột.
    // Camera không được tự khóa chuột cho tới khi UI nhả cờ.
    private static bool uiCursorOverride;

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
    [Tooltip("Giảm rung vị trí camera khi Transform cập nhật từ network.")]
    [SerializeField] private float followSmoothTime = 0.045f;

    [Header("Camera Collision")]
    [Tooltip("Chỉ những Layer được chọn mới có thể chặn camera.")]
    [SerializeField] private LayerMask collisionLayers = ~0;
    [SerializeField] private float collisionRadius = 0.25f;
    [SerializeField] private float collisionBuffer = 0.08f;
    [Tooltip("Tốc độ camera lùi ra khi hết vật cản.")]
    [SerializeField] private float collisionReturnSpeed = 8f;

    [Header("Cursor")]
    [SerializeField] private bool ignoreHostJoinPanel = true;

    private Transform target;
    private bool spectatorMode;
    private float yaw;
    private float pitch = 12f;
    private float nextSearchTime;
    private Vector3 smoothedPivot;
    private Vector3 pivotVelocity;
    private float currentDistance;
    private bool cameraInitialized;
    private readonly RaycastHit[] collisionHits = new RaycastHit[32];

    public bool IsSpectatorMode => spectatorMode;
    public Transform CurrentTarget => target;

    /// <summary>
    /// Gọi true khi UI cần chuột (card selection, menu, inventory...); false khi UI đóng.
    /// </summary>
    public static void SetUICursorOverride(bool active)
    {
        uiCursorOverride = active;

        if (active)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        uiCursorOverride = false;
        CurrentYaw = 0f;
    }

    private void Awake()
    {
        yaw = transform.eulerAngles.y;
        CurrentYaw = yaw;
        currentDistance = cameraDistance;
    }

    private void Update()
    {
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
        if (UIControlModeSettings.IsMobileMode)
        {
            Vector2 touchDelta = MobileVirtualInput.ConsumeLookDelta();
            if (touchDelta.sqrMagnitude > 0.0001f)
            {
                yaw = Mathf.Repeat(yaw + touchDelta.x * 0.42f, 360f);
                pitch = Mathf.Clamp(pitch - touchDelta.y * 0.34f, minPitch, maxPitch);
            }
            return;
        }

        if (Mouse.current == null ||
            Cursor.lockState != CursorLockMode.Locked ||
            uiCursorOverride)
            return;

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        yaw += mouseDelta.x * mouseSensitivity;
        pitch -= mouseDelta.y * mouseSensitivity;
        yaw = Mathf.Repeat(yaw, 360f);
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    private void HandleCursor()
    {
        // Quan trọng: UI đang mở hoặc đang dùng chế độ Mobile thì ép trạng thái unlocked và thoát sớm.
        if (uiCursorOverride || UIControlModeSettings.IsMobileMode)
        {
            if (Cursor.lockState != CursorLockMode.None)
                Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible)
                Cursor.visible = true;
            return;
        }

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            UnlockCursor();
            return;
        }

        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
        {
            if (Cursor.lockState == CursorLockMode.Locked)
                UnlockCursor();
            else
                LockCursor();
            return;
        }

        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        if (ignoreHostJoinPanel && IsOverHostJoinPanel())
            return;

        LockCursor();
    }

    private bool IsOverHostJoinPanel()
    {
        if (Mouse.current == null)
            return false;

        Vector2 mousePosition = Mouse.current.position.ReadValue();
        // OnGUI dùng tọa độ gốc ở góc trên trái.
        return mousePosition.x >= 0f &&
               mousePosition.x <= 340f &&
               mousePosition.y >= Screen.height - 250f &&
               mousePosition.y <= Screen.height;
    }

    private void LockCursor()
    {
        if (uiCursorOverride)
            return;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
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
