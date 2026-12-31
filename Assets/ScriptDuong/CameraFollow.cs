using MangoHeist.UI.Mobile;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Smooth third-person free-look orbit camera for the player.
/// Supports mouse orbit, scroll zoom, collision avoidance, and automatic cursor unlock when paused.
/// </summary>
[DefaultExecutionOrder(900)]
public class CameraFollow : MonoBehaviour
{
    [Header("Target")]
    public Transform target;

    [Header("Third-Person Orbit")]
    public bool freeLookThirdPerson = true;
    [Min(0.01f)] public float mouseSensitivity = 0.14f;
    public float minPitch = -20f;
    public float maxPitch = 65f;
    public float defaultPitch = 18f;
    [Min(1f)] public float distance = 5.5f;
    [Min(1f)] public float minDistance = 2.8f;
    [Min(2f)] public float maxDistance = 9.5f;
    [Min(0f)] public float zoomSpeed = 0.5f;
    public float targetHeight = 1.45f;
    public float shoulderOffset = 0.35f;

    [Header("Smoothing & Collision")]
    [Min(0f)] public float smoothSpeed = 12f;
    public LayerMask collisionLayers = ~0;
    [Min(0.05f)] public float collisionRadius = 0.25f;
    [Min(0f)] public float collisionBuffer = 0.1f;
    [Min(0.5f)] public float collisionReturnSpeed = 10f;

    [Header("Cursor")]
    public bool lockCursorInGameplay = true;

    [Header("Legacy Fixed Offset (used only if freeLookThirdPerson is false)")]
    public Vector3 offset = new Vector3(0f, 6f, -7f);
    public bool lookAtTarget = true;
    public Vector3 lookOffset = new Vector3(0f, 1.2f, 0f);

    private float yaw;
    private float pitch;
    private float currentDistance;
    private Vector3 smoothedPivot;
    private bool initialized;
    private bool wasPaused;
    private readonly RaycastHit[] collisionHits = new RaycastHit[24];

    private void Start()
    {
        InitializeFromTarget();
    }

    private void OnDisable()
    {
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void InitializeFromTarget()
    {
        pitch = Mathf.Clamp(defaultPitch, minPitch, maxPitch);
        currentDistance = Mathf.Clamp(distance, minDistance, maxDistance);

        if (target != null)
        {
            yaw = target.eulerAngles.y;
            smoothedPivot = ComputeRawPivot();
            initialized = true;
        }
        else
        {
            yaw = transform.eulerAngles.y;
            initialized = false;
        }
    }

    private void Update()
    {
        if (!freeLookThirdPerson) return;

        bool isPaused = Time.timeScale <= 0.01f;
        if (isPaused)
        {
            wasPaused = true;
            UnlockCursor();
            return;
        }

        if (wasPaused)
        {
            wasPaused = false;
            if (lockCursorInGameplay && !UIControlModeSettings.IsMobileMode) LockCursor();
        }

        HandleCursorInput();
        HandleOrbitInput();
    }

    private void LateUpdate()
    {
        if (target == null) return;

        if (!freeLookThirdPerson)
        {
            Vector3 desiredPosition = target.position + offset;
            transform.position = Vector3.Lerp(transform.position, desiredPosition, Time.deltaTime * smoothSpeed);
            if (lookAtTarget)
            {
                Vector3 lookTarget = target.position + lookOffset;
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookTarget - transform.position), Time.deltaTime * smoothSpeed);
            }
            return;
        }

        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f) return;

        Vector3 rawPivot = ComputeRawPivot();
        if (!initialized)
        {
            smoothedPivot = rawPivot;
            currentDistance = Mathf.Clamp(distance, minDistance, maxDistance);
            initialized = true;
        }
        else
        {
            float followT = 1f - Mathf.Exp(-Mathf.Max(1f, smoothSpeed) * dt);
            smoothedPivot = Vector3.Lerp(smoothedPivot, rawPivot, followT);
        }

        Quaternion orbitRotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 backDir = orbitRotation * Vector3.back;

        float desiredDist = Mathf.Clamp(distance, minDistance, maxDistance);
        float safeDist = GetSafeCameraDistance(smoothedPivot, backDir, desiredDist);

        if (safeDist < currentDistance)
            currentDistance = safeDist;
        else
            currentDistance = Mathf.MoveTowards(currentDistance, safeDist, collisionReturnSpeed * dt);

        transform.position = smoothedPivot + backDir * currentDistance;
        Vector3 lookDir = smoothedPivot - transform.position;
        if (lookDir.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
    }

    private Vector3 ComputeRawPivot()
    {
        Vector3 pivot = target.position + Vector3.up * targetHeight;
        pivot += Quaternion.Euler(0f, yaw, 0f) * new Vector3(shoulderOffset, 0f, 0f);
        return pivot;
    }

    private void HandleCursorInput()
    {
        // In Mobile Mode, keep cursor unlocked so touch pads / Simulator / PC mouse can drag Joystick & buttons cleanly!
        if (UIControlModeSettings.IsMobileMode)
        {
            if (Cursor.lockState == CursorLockMode.Locked || !Cursor.visible)
                UnlockCursor();
            return;
        }

        Keyboard kb = Keyboard.current;
        Mouse mouse = Mouse.current;

        // Tab toggles cursor lock freely so player can click HUD buttons if needed
        if (kb != null && kb.tabKey.wasPressedThisFrame)
        {
            if (Cursor.lockState == CursorLockMode.Locked) UnlockCursor();
            else LockCursor();
            return;
        }

        // Left-click in game view locks cursor for smooth third-person mouse look
        if (lockCursorInGameplay && Cursor.lockState != CursorLockMode.Locked
            && mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            // Ignore clicks on the top-right Pause button area
            Vector2 pos = mouse.position.ReadValue();
            bool overTopRightButton = pos.x >= Screen.width - 160f && pos.y >= Screen.height - 120f;
            if (!overTopRightButton)
            {
                LockCursor();
            }
        }
    }

    private void HandleOrbitInput()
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

        Mouse mouse = Mouse.current;
        if (mouse == null) return;

        // Scroll wheel zooms camera in/out
        float scrollY = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scrollY) > 0.01f)
        {
            distance = Mathf.Clamp(distance - Mathf.Sign(scrollY) * zoomSpeed, minDistance, maxDistance);
        }

        // Rotate freely when cursor is locked, OR while holding Right Mouse Button
        bool canRotate = Cursor.lockState == CursorLockMode.Locked || mouse.rightButton.isPressed;
        if (!canRotate) return;

        Vector2 delta = mouse.delta.ReadValue();
        yaw = Mathf.Repeat(yaw + delta.x * mouseSensitivity, 360f);
        pitch = Mathf.Clamp(pitch - delta.y * mouseSensitivity, minPitch, maxPitch);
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
            Collider col = hit.collider;
            if (col == null || col.isTrigger) continue;

            Transform hitTransform = col.transform;
            if (target != null && (hitTransform == target || hitTransform.IsChildOf(target)))
                continue;

            float candidate = Mathf.Max(0.4f, hit.distance - collisionBuffer);
            if (candidate < safeDistance)
                safeDistance = candidate;
        }

        return safeDistance;
    }

    private void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        InitializeFromTarget();
    }
}
