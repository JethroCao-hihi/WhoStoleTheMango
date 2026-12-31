using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Reusable, lightweight, Animator-free button juice component (v2).
    /// - Zero Update() overhead when idle (unscaled Coroutines run only during transitions).
    /// - Constant-area Squash & Stretch + physical 3D Y press dip (layout-group safe).
    /// - Mobile/Touch-safe (pointerId >= 0 never sticks in enlarged hover state after tap).
    /// - Proper DisabledTint feedback + zero-GC pooled click/tap ripple ring.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIButtonJuice : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler,
        ISelectHandler, IDeselectHandler, ISubmitHandler
    {
        [Header("Shared Config (Optional - uses fallback values if null)")]
        [SerializeField] private UIButtonJuiceConfig config;

        [Header("Audio")]
        [SerializeField] private UISoundType hoverSound = UISoundType.Hover;
        [SerializeField] private UISoundType clickSound = UISoundType.Click;

        [Header("Target Visual (Auto-resolved if null)")]
        [SerializeField] private Graphic highlightGraphic;
        [SerializeField] private bool animateScale = true;
        [SerializeField] private bool animateTint = true;
        [SerializeField] private bool animatePressDip = true;
        [SerializeField] private bool enableRipple = true;

        [Header("Fallback Tuning (used if Config is null)")]
        [SerializeField] private float hoverScale = 1.06f;
        [SerializeField] private float pressScale = 0.92f;
        [SerializeField] private float pressSquashX = 1.045f;
        [SerializeField] private float pressSquashY = 0.915f;
        [SerializeField] private float pressOffsetY = -3.5f;
        [SerializeField] private float hoverDuration = 0.14f;
        [SerializeField] private float pressDuration = 0.065f;
        [SerializeField] private float releaseDuration = 0.21f;
        [SerializeField] private float exitDuration = 0.14f;
        [SerializeField] private float hoverOvershoot = 1.35f;
        [SerializeField] private float releaseOvershoot = 2.2f;

        private Selectable selectable;
        private RectTransform rectTransform;
        private bool isControlledByLayoutGroup;
        private Vector3 baseScale = Vector3.one;
        private Vector2 baseAnchoredPos;
        private Color baseGraphicColor = Color.white;
        private bool baseValuesCached;

        private bool isHovered;
        private bool isSelected;
        private bool isPressed;
        private bool lastInteractable = true;
        private Coroutine activeTween;
        private Coroutine rippleRoutine;
        private Image pooledRippleImage;

        private static Sprite sharedRippleSprite;
        private static bool rippleSpriteSearched;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            sharedRippleSprite = null;
            rippleSpriteSearched = false;
        }

        private float HoverScale => config != null ? config.hoverScale : hoverScale;
        private float PressScale => config != null ? config.pressScale : pressScale;
        private float PressSquashX => config != null ? config.pressSquashX : pressSquashX;
        private float PressSquashY => config != null ? config.pressSquashY : pressSquashY;
        private float PressOffsetY => config != null ? config.pressOffsetY : pressOffsetY;
        private bool UseRipple => enableRipple && (config == null || config.enableTouchRipple);
        private float HoverDuration => config != null ? config.hoverDuration : hoverDuration;
        private float PressDuration => config != null ? config.pressDuration : pressDuration;
        private float ReleaseDuration => config != null ? config.releaseDuration : releaseDuration;
        private float ExitDuration => config != null ? config.exitDuration : exitDuration;
        private float HoverOvershoot => config != null ? config.hoverOvershoot : hoverOvershoot;
        private float ReleaseOvershoot => config != null ? config.releaseOvershoot : releaseOvershoot;
        private Color NormalTint => config != null ? config.normalTint : Color.white;
        private Color HoverTint => config != null ? config.hoverTint : new Color(1.07f, 1.07f, 1.07f, 1f);
        private Color PressTint => config != null ? config.pressTint : new Color(0.88f, 0.88f, 0.88f, 1f);
        private Color DisabledTint => config != null ? config.disabledTint : new Color(0.66f, 0.64f, 0.62f, 0.72f);

        private void Awake()
        {
            CacheBaseValues();
        }

        private void OnEnable()
        {
            CacheBaseValues();
            isHovered = false;
            isSelected = false;
            isPressed = false;
            lastInteractable = IsInteractable();
            StopActiveTween();
            StopRipple();
            if (animateScale)
                transform.localScale = baseScale;
            if (CanDip())
                rectTransform.anchoredPosition = baseAnchoredPos;
            ApplyTintImmediate(lastInteractable ? NormalTint : DisabledTint);
        }

        private void OnDisable()
        {
            if (isHovered)
            {
                isHovered = false;
                UICustomCursorManager.NotifyHoverExit();
            }
            StopActiveTween();
            StopRipple();
            if (baseValuesCached)
            {
                if (animateScale)
                    transform.localScale = baseScale;
                if (CanDip())
                    rectTransform.anchoredPosition = baseAnchoredPos;
                ApplyTintImmediate(NormalTint);
            }
        }

        private void OnCanvasGroupChanged()
        {
            if (!baseValuesCached || !isActiveAndEnabled) return;
            bool nowInteractable = IsInteractable();
            if (nowInteractable != lastInteractable)
            {
                lastInteractable = nowInteractable;
                if (!nowInteractable)
                {
                    isHovered = false;
                    isPressed = false;
                }
                AnimateToState(ExitDuration, useBackEase: false, overshoot: 0f);
            }
        }

        public void Configure(UIButtonJuiceConfig sharedConfig, UISoundType onClickSound = UISoundType.Click, UISoundType onHoverSound = UISoundType.Hover)
        {
            config = sharedConfig;
            clickSound = onClickSound;
            hoverSound = onHoverSound;
        }

        public void SetAnimateScale(bool enabled)
        {
            animateScale = enabled;
        }

        public void SetAnimateTint(bool enabled)
        {
            animateTint = enabled;
        }

        private void CacheBaseValues()
        {
            if (selectable == null)
                selectable = GetComponent<Selectable>();

            if (rectTransform == null)
                rectTransform = transform as RectTransform;

            if (highlightGraphic == null)
                highlightGraphic = selectable != null ? selectable.targetGraphic : GetComponent<Graphic>();

            isControlledByLayoutGroup = transform.parent != null && transform.parent.GetComponent<LayoutGroup>() != null;

            if (!baseValuesCached)
            {
                baseScale = transform.localScale;
                if (baseScale.sqrMagnitude < 0.001f)
                    baseScale = Vector3.one;

                if (rectTransform != null)
                    baseAnchoredPos = rectTransform.anchoredPosition;

                if (highlightGraphic != null)
                    baseGraphicColor = highlightGraphic.color;

                baseValuesCached = true;
            }
        }

        private bool CanDip() => animatePressDip && !isControlledByLayoutGroup && rectTransform != null && baseValuesCached;

        private bool IsInteractable()
        {
            return selectable == null || selectable.IsInteractable();
        }

        private static bool IsTouchPointer(PointerEventData eventData)
        {
            // Mouse pointers in Unity UGUI have negative pointerId (-1, -2, -3); touch fingers are >= 0.
            return eventData != null && eventData.pointerId >= 0;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!IsInteractable())
            {
                ApplyTintImmediate(DisabledTint);
                return;
            }

            // Touch devices should never enter sticky hover state on tap.
            if (IsTouchPointer(eventData))
                return;

            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
                EventSystem.current.currentSelectedGameObject != gameObject)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }

            bool wasHighlighted = isHovered || isSelected;
            if (!isHovered)
            {
                isHovered = true;
                UICustomCursorManager.NotifyHoverEnter();
            }
            if (!wasHighlighted)
                UIAudioPlayer.PlayGlobal(hoverSound);
            AnimateToState(HoverDuration, useBackEase: true, overshoot: HoverOvershoot);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (isHovered)
            {
                isHovered = false;
                UICustomCursorManager.NotifyHoverExit();
            }
            isPressed = false;
            if (isSelected)
            {
                isSelected = false;
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
                    EventSystem.current.SetSelectedGameObject(null);
            }
            AnimateToState(ExitDuration, useBackEase: false, overshoot: 0f);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!IsInteractable())
            {
                ApplyTintImmediate(DisabledTint);
                return;
            }

            if (eventData != null && !IsTouchPointer(eventData) && eventData.button != PointerEventData.InputButton.Left)
                return;

            isPressed = true;
            if (IsTouchPointer(eventData))
                isHovered = false;

            AnimateToState(PressDuration, useBackEase: false, overshoot: 0f);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!isPressed) return;
            isPressed = false;

            if (IsTouchPointer(eventData))
                isHovered = false;

            // Mouse/touch clicks should not leave buttons stuck in Gamepad-selected enlarged state.
            if (isSelected)
            {
                isSelected = false;
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
                    EventSystem.current.SetSelectedGameObject(null);
            }

            if (IsInteractable())
            {
                UIAudioPlayer.PlayGlobal(clickSound);
                TriggerClickRipple();
            }

            AnimateToState(ReleaseDuration, useBackEase: true, overshoot: ReleaseOvershoot);
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!IsInteractable()) return;
            bool wasHighlighted = isHovered || isSelected;
            isSelected = true;
            if (!wasHighlighted)
                UIAudioPlayer.PlayGlobal(hoverSound);
            AnimateToState(HoverDuration, useBackEase: true, overshoot: HoverOvershoot);
        }

        public void OnDeselect(BaseEventData eventData)
        {
            isSelected = false;
            isPressed = false;
            AnimateToState(ExitDuration, useBackEase: false, overshoot: 0f);
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (!IsInteractable()) return;
            UIAudioPlayer.PlayGlobal(clickSound);
            TriggerClickRipple();
            if (!isActiveAndEnabled) return;
            StopActiveTween();
            activeTween = StartCoroutine(SubmitPunchRoutine());
        }

        private void AnimateToState(float duration, bool useBackEase, float overshoot)
        {
            if (!isActiveAndEnabled)
                return;

            bool interactable = IsInteractable();
            lastInteractable = interactable;

            Vector3 targetScale;
            Vector2 targetPos = baseAnchoredPos;
            Color targetTint;

            if (!interactable)
            {
                targetScale = baseScale;
                targetTint = DisabledTint;
            }
            else if (isPressed)
            {
                targetScale = new Vector3(
                    baseScale.x * PressScale * PressSquashX,
                    baseScale.y * PressScale * PressSquashY,
                    baseScale.z);
                targetPos = baseAnchoredPos + new Vector2(0f, PressOffsetY);
                targetTint = PressTint;
            }
            else if (isHovered || isSelected)
            {
                targetScale = baseScale * HoverScale;
                targetTint = HoverTint;
            }
            else
            {
                targetScale = baseScale;
                targetTint = NormalTint;
            }

            StopActiveTween();
            activeTween = StartCoroutine(TweenRoutine(targetScale, targetPos, targetTint, Mathf.Max(0.01f, duration), useBackEase, overshoot));
        }

        private IEnumerator SubmitPunchRoutine()
        {
            Vector3 pressedScale = new Vector3(
                baseScale.x * PressScale * PressSquashX,
                baseScale.y * PressScale * PressSquashY,
                baseScale.z);
            Vector2 pressedPos = baseAnchoredPos + new Vector2(0f, PressOffsetY);

            yield return TweenRoutine(pressedScale, pressedPos, PressTint, Mathf.Max(0.01f, PressDuration), false, 0f);

            Vector3 restScale = (isHovered || isSelected) ? baseScale * HoverScale : baseScale;
            Color restTint = (isHovered || isSelected) ? HoverTint : NormalTint;
            yield return TweenRoutine(restScale, baseAnchoredPos, restTint, Mathf.Max(0.01f, ReleaseDuration), true, ReleaseOvershoot);
            activeTween = null;
        }

        private IEnumerator TweenRoutine(Vector3 targetScale, Vector2 targetPos, Color targetTint, float duration, bool useBackEase, float overshoot)
        {
            Vector3 startScale = transform.localScale;
            Vector2 startPos = rectTransform != null ? rectTransform.anchoredPosition : baseAnchoredPos;
            Color startColor = highlightGraphic != null ? highlightGraphic.color : baseGraphicColor;
            Color endColor = MultiplyColor(baseGraphicColor, targetTint);
            bool doDip = CanDip();

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float easedScale = useBackEase ? EaseOutBack(t, overshoot) : EaseOutCubic(t);
                float easedSmooth = EaseOutCubic(t);

                if (animateScale)
                    transform.localScale = Vector3.LerpUnclamped(startScale, targetScale, easedScale);
                if (doDip)
                    rectTransform.anchoredPosition = Vector2.LerpUnclamped(startPos, targetPos, easedSmooth);
                if (animateTint && highlightGraphic != null)
                    highlightGraphic.color = Color.Lerp(startColor, endColor, easedSmooth);

                yield return null;
            }

            // Snap cleanly to rest target so repeated interactions never drift.
            if (animateScale)
                transform.localScale = targetScale;
            if (doDip)
                rectTransform.anchoredPosition = targetPos;
            if (animateTint && highlightGraphic != null)
                highlightGraphic.color = endColor;

            activeTween = null;
        }

        private void TriggerClickRipple()
        {
            if (!UseRipple || !isActiveAndEnabled || rectTransform == null)
                return;

            Sprite sp = GetRippleSprite();
            if (sp == null)
                return;

            if (pooledRippleImage == null)
            {
                Transform existing = transform.Find("_JuiceRipple");
                if (existing != null)
                {
                    pooledRippleImage = existing.GetComponent<Image>();
                }
                else
                {
                    GameObject go = new GameObject("_JuiceRipple", typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(transform, false);
                    go.transform.SetAsLastSibling();
                    RectTransform rRt = go.GetComponent<RectTransform>();
                    rRt.anchorMin = rRt.anchorMax = new Vector2(0.5f, 0.5f);
                    rRt.pivot = new Vector2(0.5f, 0.5f);
                    rRt.anchoredPosition = Vector2.zero;
                    float dim = Mathf.Clamp(Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 1.15f, 44f, 160f);
                    rRt.sizeDelta = new Vector2(dim, dim);
                    pooledRippleImage = go.GetComponent<Image>();
                    pooledRippleImage.sprite = sp;
                    pooledRippleImage.preserveAspect = true;
                    pooledRippleImage.raycastTarget = false;
                }
            }

            if (pooledRippleImage == null)
                return;

            if (rippleRoutine != null)
                StopCoroutine(rippleRoutine);
            rippleRoutine = StartCoroutine(RippleRoutine());
        }

        private IEnumerator RippleRoutine()
        {
            pooledRippleImage.gameObject.SetActive(true);
            Transform rTr = pooledRippleImage.transform;
            const float dur = 0.24f;
            float elapsed = 0f;

            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float ease = EaseOutCubic(t);
                float sc = Mathf.Lerp(0.52f, 1.24f, ease);
                rTr.localScale = new Vector3(sc, sc, 1f);
                pooledRippleImage.color = new Color(1f, 0.94f, 0.72f, (1f - ease) * 0.52f);
                yield return null;
            }

            pooledRippleImage.gameObject.SetActive(false);
            rippleRoutine = null;
        }

        private void StopRipple()
        {
            if (rippleRoutine != null)
            {
                StopCoroutine(rippleRoutine);
                rippleRoutine = null;
            }
            if (pooledRippleImage != null)
                pooledRippleImage.gameObject.SetActive(false);
        }

        private static Sprite GetRippleSprite()
        {
            if (!rippleSpriteSearched)
            {
                rippleSpriteSearched = true;
                sharedRippleSprite = Resources.Load<Sprite>("UI_Mobile/UI_Mobile_TouchRipple");
            }
            return sharedRippleSprite;
        }

        private void StopActiveTween()
        {
            if (activeTween != null)
            {
                StopCoroutine(activeTween);
                activeTween = null;
            }
        }

        private void ApplyTintImmediate(Color tint)
        {
            if (animateTint && highlightGraphic != null)
                highlightGraphic.color = MultiplyColor(baseGraphicColor, tint);
        }

        private static Color MultiplyColor(Color a, Color b)
        {
            return new Color(
                Mathf.Clamp01(a.r * b.r),
                Mathf.Clamp01(a.g * b.g),
                Mathf.Clamp01(a.b * b.b),
                Mathf.Clamp01(a.a * b.a));
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        private static float EaseOutBack(float t, float overshoot)
        {
            float c1 = overshoot;
            float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
