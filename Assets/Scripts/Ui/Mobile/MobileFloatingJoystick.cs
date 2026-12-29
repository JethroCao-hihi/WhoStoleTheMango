using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MangoHeist.UI.Mobile
{
    /// <summary>
    /// PUBG Mobile-style Dual-Mode Joystick (Fixed / Floating) with Dedicated Upward Sprint Icon &amp; Auto-Run Lock:
    /// - Inside the normal joystick circle (0..100%): ALWAYS walks calmly (analog slow -> normal walk; NEVER accidentally sprints!).
    /// - Pushing forward reveals a glowing Sprint Icon above the joystick (y = +200px).
    /// - Dragging your thumb UP into the Sprint Icon activates Sprint (CHẠY NHANH); releasing ON the Sprint Icon
    ///   engages hands-free Auto-Sprint Lock (TỰ CHẠY) until you touch the joystick again or crouch!
    /// - Supports both Fixed (Cố định) and Floating (Linh hoạt) via UIControlModeSettings.JoystickMode.
    /// - Strictly disables sprint while Crouch toggle is ON so sneaking never cancels crouch.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class MobileFloatingJoystick : MonoBehaviour,
        IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Header("Core Joystick References")]
        [SerializeField] private RectTransform joystickBase;
        [SerializeField] private RectTransform joystickKnob;
        [SerializeField] private CanvasGroup baseCanvasGroup;
        [SerializeField] private Image baseRingImage;

        [Header("PUBG Mobile Upward Sprint Icon & Rail")]
        [SerializeField] private GameObject sprintIndicatorRoot;
        [SerializeField] private RectTransform sprintIconRect;
        [SerializeField] private Image sprintIconBg;
        [SerializeField] private TMP_Text sprintLabelText;
        [SerializeField] private GameObject sprintGuideRail;

        [Header("Walk / PUBG Sprint Tuning")]
        [SerializeField, Min(40f)] private float maxRadius = 104f;
        [SerializeField, Range(0.05f, 0.28f)] private float deadzone = 0.12f;
        [SerializeField] private float sprintIconOffsetY = 204f;
        [SerializeField] private float sprintTriggerY = 158f;
        [SerializeField] private float sprintMaxSideX = 128f;
        [SerializeField] private float sprintRevealY = 38f;
        [SerializeField, Range(0.25f, 1f)] private float floatingIdleAlpha = 0.58f;
        [SerializeField, Range(0.55f, 1f)] private float fixedIdleAlpha = 0.88f;
        [SerializeField, Range(6f, 25f)] private float returnSpeed = 14f;

        [Header("Colors")]
        [SerializeField] private Color normalRingTint = Color.white;
        [SerializeField] private Color sprintRingTint = new Color(1f, 0.90f, 0.42f, 1f);
        [SerializeField] private Color sprintIconIdleTint = new Color(0.85f, 0.82f, 0.76f, 0.90f);
        [SerializeField] private Color sprintIconActiveTint = new Color(1f, 0.84f, 0.24f, 1f);
        [SerializeField] private Color sprintIconLockedTint = new Color(0.45f, 0.98f, 0.60f, 1f);

        private RectTransform touchArea;
        private Vector2 restBasePosition;
        private bool restCached;

        private int activePointerId = int.MinValue;
        private bool isDragging;
        private Vector2 currentInput;
        private bool isHoveringSprintIcon;
        private bool isSprintLocked;

        private void Awake()
        {
            touchArea = GetComponent<RectTransform>();
            CacheRest();
        }

        private void OnEnable()
        {
            CacheRest();
            MobileVirtualInput.StateCleared -= HandleStateCleared;
            MobileVirtualInput.StateCleared += HandleStateCleared;
            MobileVirtualInput.ActionToggled -= HandleActionToggled;
            MobileVirtualInput.ActionToggled += HandleActionToggled;
            UIControlModeSettings.JoystickModeChanged -= HandleJoystickModeChanged;
            UIControlModeSettings.JoystickModeChanged += HandleJoystickModeChanged;
            ResetImmediate();
        }

        private void OnDisable()
        {
            MobileVirtualInput.StateCleared -= HandleStateCleared;
            MobileVirtualInput.ActionToggled -= HandleActionToggled;
            UIControlModeSettings.JoystickModeChanged -= HandleJoystickModeChanged;
            ResetImmediate();
        }

        public void Configure(
            RectTransform baseRect, RectTransform knobRect,
            CanvasGroup canvasGrp, Image ringImg,
            GameObject sprintRoot, RectTransform spIconRect = null,
            Image spIconBg = null, TMP_Text spLabel = null, GameObject spRail = null)
        {
            joystickBase = baseRect;
            joystickKnob = knobRect;
            baseCanvasGroup = canvasGrp;
            baseRingImage = ringImg;
            sprintIndicatorRoot = sprintRoot;
            sprintIconRect = spIconRect;
            sprintIconBg = spIconBg;
            sprintLabelText = spLabel;
            sprintGuideRail = spRail;
            restCached = false;
            CacheRest();
        }

        private void HandleStateCleared()
        {
            isDragging = false;
            activePointerId = int.MinValue;
            currentInput = Vector2.zero;
            isHoveringSprintIcon = false;
            isSprintLocked = false;
            ApplyVisualState(showSprintUi: false);
        }

        private void HandleActionToggled(MobileActionId action, bool active)
        {
            if (action == MobileActionId.Crouch && active)
            {
                isHoveringSprintIcon = false;
                isSprintLocked = false;
                MobileVirtualInput.SetMoveInput(isDragging ? currentInput : Vector2.zero, false);
                ApplyVisualState(showSprintUi: false);
            }
        }

        private void HandleJoystickModeChanged(MobileJoystickMode _)
        {
            ResetImmediate();
        }

        private void Update()
        {
            if (joystickBase == null || joystickKnob == null)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float k = 1f - Mathf.Exp(-returnSpeed * dt);

            // Smooth spring animation for Sprint Icon hover/lock size
            if (sprintIconRect != null && sprintIndicatorRoot != null && sprintIndicatorRoot.activeSelf)
            {
                float targetScale = (isHoveringSprintIcon || isSprintLocked) ? 1.20f : 0.96f;
                sprintIconRect.localScale = Vector3.Lerp(sprintIconRect.localScale, Vector3.one * targetScale, k);
            }

            if (isDragging)
                return;

            // Keep feeding forward sprint when PUBG Auto-Run Sprint Lock is active!
            if (isSprintLocked)
            {
                if (MobileVirtualInput.IsToggled(MobileActionId.Crouch))
                {
                    isSprintLocked = false;
                    MobileVirtualInput.SetMoveInput(Vector2.zero, false);
                    ApplyVisualState(showSprintUi: false);
                }
                else
                {
                    MobileVirtualInput.SetMoveInput(Vector2.up, isAutoSprint: true);
                    joystickKnob.anchoredPosition = Vector2.Lerp(joystickKnob.anchoredPosition, new Vector2(0f, maxRadius * 0.85f), k);
                    if (baseCanvasGroup != null)
                        baseCanvasGroup.alpha = Mathf.Lerp(baseCanvasGroup.alpha, 0.95f, k);
                    return;
                }
            }

            if ((joystickBase.anchoredPosition - restBasePosition).sqrMagnitude > 0.25f)
                joystickBase.anchoredPosition = Vector2.Lerp(joystickBase.anchoredPosition, restBasePosition, k);
            else
                joystickBase.anchoredPosition = restBasePosition;

            if (joystickKnob.anchoredPosition.sqrMagnitude > 0.25f)
                joystickKnob.anchoredPosition = Vector2.Lerp(joystickKnob.anchoredPosition, Vector2.zero, k);
            else
                joystickKnob.anchoredPosition = Vector2.zero;

            if (baseCanvasGroup != null)
            {
                float targetAlpha = (MobileVirtualInput.ForcePreviewVisible || UIControlModeSettings.IsFixedJoystick)
                    ? fixedIdleAlpha
                    : floatingIdleAlpha;
                if (!Mathf.Approximately(baseCanvasGroup.alpha, targetAlpha))
                    baseCanvasGroup.alpha = Mathf.Lerp(baseCanvasGroup.alpha, targetAlpha, k);
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (isDragging || touchArea == null || joystickBase == null)
                return;

            activePointerId = eventData.pointerId;
            isDragging = true;
            isSprintLocked = false; // Touching joystick always cancels prior hands-free Sprint Lock!

            if (!UIControlModeSettings.IsFixedJoystick)
            {
                // Floating mode: snap base cleanly under thumb with headroom on top for the PUBG Sprint Icon!
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(touchArea, eventData.position, eventData.pressEventCamera, out Vector2 localPt))
                {
                    Rect r = touchArea.rect;
                    float padSide = maxRadius + 30f;
                    float padTop = sprintIconOffsetY + 56f;
                    float clampedX = Mathf.Clamp(localPt.x, r.xMin + padSide, r.xMax - padSide);
                    float clampedY = Mathf.Clamp(localPt.y, r.yMin + padSide, Mathf.Max(r.yMin + padSide, r.yMax - padTop));
                    // Convert from touchArea pivot-local coords to joystickBase anchor-relative anchoredPosition!
                    float anchorOriginX = r.xMin + r.width * joystickBase.anchorMin.x;
                    float anchorOriginY = r.yMin + r.height * joystickBase.anchorMin.y;
                    joystickBase.anchoredPosition = new Vector2(clampedX - anchorOriginX, clampedY - anchorOriginY);
                }
            }
            else
            {
                joystickBase.anchoredPosition = restBasePosition;
            }

            if (baseCanvasGroup != null)
                baseCanvasGroup.alpha = 1f;

            UpdateDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!isDragging || eventData.pointerId != activePointerId)
                return;

            UpdateDrag(eventData);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!isDragging || eventData.pointerId != activePointerId)
                return;

            bool lockSprintOnRelease = isHoveringSprintIcon && !MobileVirtualInput.IsToggled(MobileActionId.Crouch);
            isDragging = false;
            activePointerId = int.MinValue;
            isHoveringSprintIcon = false;

            if (lockSprintOnRelease)
            {
                // PUBG Mobile Auto-Run Lock! Keep sprinting forward hands-free!
                isSprintLocked = true;
                currentInput = Vector2.up;
                MobileVirtualInput.SetMoveInput(Vector2.up, isAutoSprint: true);
                ApplyVisualState(showSprintUi: true);
            }
            else
            {
                isSprintLocked = false;
                currentInput = Vector2.zero;
                MobileVirtualInput.SetMoveInput(Vector2.zero, false);
                ApplyVisualState(showSprintUi: false);
            }
        }

        private void UpdateDrag(PointerEventData eventData)
        {
            if (joystickBase == null || joystickKnob == null)
                return;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(joystickBase, eventData.position, eventData.pressEventCamera, out Vector2 offset))
                return;

            bool isCrouched = MobileVirtualInput.IsToggled(MobileActionId.Crouch);
            float rawDist = offset.magnitude;
            float normDist = rawDist / Mathf.Max(1f, maxRadius);
            Vector2 dir = rawDist > 0.001f ? offset / rawDist : Vector2.zero;

            // Show the upward PUBG Sprint Icon whenever player pushes forward and is NOT crouched!
            bool showSprintUi = !isCrouched && offset.y >= sprintRevealY;

            // Trigger Sprint ONLY when thumb swipes UP into the Sprint Icon zone (never during normal walking!)
            isHoveringSprintIcon = !isCrouched &&
                                   offset.y >= sprintTriggerY &&
                                   Mathf.Abs(offset.x) <= sprintMaxSideX;

            if (isHoveringSprintIcon)
            {
                // Pull knob up toward the Sprint Icon visually + steer smoothly while sprinting
                Vector2 clampedSprintVisual = new Vector2(
                    Mathf.Clamp(offset.x, -maxRadius * 0.45f, maxRadius * 0.45f),
                    Mathf.Clamp(offset.y, maxRadius, sprintIconOffsetY - 12f));
                joystickKnob.anchoredPosition = clampedSprintVisual;

                Vector2 sprintDir = new Vector2(Mathf.Clamp(offset.x / sprintMaxSideX, -0.55f, 0.55f), 1f).normalized;
                currentInput = sprintDir;
                MobileVirtualInput.SetMoveInput(currentInput, isAutoSprint: true);
            }
            else
            {
                // Inside normal joystick circle: ALWAYS calm analog walk (NEVER sprints!)
                Vector2 clampedKnob = Vector2.ClampMagnitude(offset, maxRadius);
                joystickKnob.anchoredPosition = clampedKnob;

                if (normDist < deadzone)
                {
                    currentInput = Vector2.zero;
                }
                else
                {
                    float walkT = Mathf.InverseLerp(deadzone, 1f, Mathf.Clamp01(normDist));
                    // Gentle analog walk speed: light touch = slow creep, edge = normal full walk
                    float walkMag = Mathf.Lerp(0.32f, 1.0f, walkT);
                    currentInput = dir * walkMag;
                }

                MobileVirtualInput.SetMoveInput(currentInput, isAutoSprint: false);
            }

            ApplyVisualState(showSprintUi);
        }

        private void ApplyVisualState(bool showSprintUi)
        {
            bool sprinting = isHoveringSprintIcon || isSprintLocked;

            if (baseRingImage != null)
                baseRingImage.color = sprinting ? sprintRingTint : normalRingTint;

            bool shouldShowIcon = showSprintUi || isSprintLocked || MobileVirtualInput.ForcePreviewVisible;
            if (sprintIndicatorRoot != null && sprintIndicatorRoot.activeSelf != shouldShowIcon)
                sprintIndicatorRoot.SetActive(shouldShowIcon);

            if (sprintGuideRail != null && sprintGuideRail.activeSelf != shouldShowIcon)
                sprintGuideRail.SetActive(shouldShowIcon);

            if (sprintIconBg != null)
            {
                sprintIconBg.color = isSprintLocked
                    ? sprintIconLockedTint
                    : (isHoveringSprintIcon ? sprintIconActiveTint : sprintIconIdleTint);
            }

            if (sprintLabelText != null)
            {
                sprintLabelText.text = isSprintLocked
                    ? "TỰ CHẠY"
                    : (isHoveringSprintIcon ? "CHẠY NHANH!" : "VUỐT CHẠY");
                sprintLabelText.color = isSprintLocked
                    ? new Color(0.55f, 1f, 0.70f, 1f)
                    : (isHoveringSprintIcon ? new Color(1f, 0.92f, 0.35f, 1f) : new Color(0.96f, 0.92f, 0.84f, 0.95f));
            }
        }

        private void CacheRest()
        {
            if (!restCached && joystickBase != null)
            {
                restBasePosition = joystickBase.anchoredPosition;
                restCached = true;
            }
        }

        private void ResetImmediate()
        {
            isDragging = false;
            activePointerId = int.MinValue;
            currentInput = Vector2.zero;
            isHoveringSprintIcon = false;
            isSprintLocked = false;
            MobileVirtualInput.SetMoveInput(Vector2.zero, false);

            if (joystickBase != null && restCached)
                joystickBase.anchoredPosition = restBasePosition;
            if (joystickKnob != null)
                joystickKnob.anchoredPosition = Vector2.zero;
            if (baseCanvasGroup != null)
            {
                baseCanvasGroup.alpha = (MobileVirtualInput.ForcePreviewVisible || UIControlModeSettings.IsFixedJoystick)
                    ? fixedIdleAlpha
                    : floatingIdleAlpha;
            }
            ApplyVisualState(showSprintUi: false);
        }
    }
}
