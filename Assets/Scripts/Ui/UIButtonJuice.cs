using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Reusable, lightweight, Animator-free button juice component.
    /// - Zero Update() overhead when idle (runs unscaled Coroutines only during transitions).
    /// - Smooth hover scale + highlight tint, crisp press squash, elastic EaseOutBack release bounce.
    /// - Supports both Mouse Pointer and Gamepad/Keyboard Selection + UI SFX via UIAudioPlayer.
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

        [Header("Fallback Tuning (used if Config is null)")]
        [SerializeField] private float hoverScale = 1.06f;
        [SerializeField] private float pressScale = 0.92f;
        [SerializeField] private float hoverDuration = 0.14f;
        [SerializeField] private float pressDuration = 0.07f;
        [SerializeField] private float releaseDuration = 0.20f;
        [SerializeField] private float exitDuration = 0.14f;
        [SerializeField] private float hoverOvershoot = 1.35f;
        [SerializeField] private float releaseOvershoot = 2.1f;

        private Selectable selectable;
        private Vector3 baseScale = Vector3.one;
        private Color baseGraphicColor = Color.white;
        private bool baseValuesCached;

        private bool isHovered;
        private bool isSelected;
        private bool isPressed;
        private Coroutine activeTween;

        private float HoverScale => config != null ? config.hoverScale : hoverScale;
        private float PressScale => config != null ? config.pressScale : pressScale;
        private float HoverDuration => config != null ? config.hoverDuration : hoverDuration;
        private float PressDuration => config != null ? config.pressDuration : pressDuration;
        private float ReleaseDuration => config != null ? config.releaseDuration : releaseDuration;
        private float ExitDuration => config != null ? config.exitDuration : exitDuration;
        private float HoverOvershoot => config != null ? config.hoverOvershoot : hoverOvershoot;
        private float ReleaseOvershoot => config != null ? config.releaseOvershoot : releaseOvershoot;
        private Color NormalTint => config != null ? config.normalTint : Color.white;
        private Color HoverTint => config != null ? config.hoverTint : new Color(1.06f, 1.06f, 1.06f, 1f);
        private Color PressTint => config != null ? config.pressTint : new Color(0.88f, 0.88f, 0.88f, 1f);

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
            StopActiveTween();
            if (animateScale)
                transform.localScale = baseScale;
            ApplyTintImmediate(NormalTint);
        }

        private void OnDisable()
        {
            StopActiveTween();
            if (baseValuesCached)
            {
                if (animateScale)
                    transform.localScale = baseScale;
                ApplyTintImmediate(NormalTint);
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

        private void CacheBaseValues()
        {
            if (selectable == null)
                selectable = GetComponent<Selectable>();

            if (highlightGraphic == null)
                highlightGraphic = selectable != null ? selectable.targetGraphic : GetComponent<Graphic>();

            if (!baseValuesCached)
            {
                baseScale = transform.localScale;
                if (baseScale.sqrMagnitude < 0.001f)
                    baseScale = Vector3.one;

                if (highlightGraphic != null)
                    baseGraphicColor = highlightGraphic.color;

                baseValuesCached = true;
            }
        }

        private bool IsInteractable()
        {
            return selectable == null || selectable.IsInteractable();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!IsInteractable()) return;
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null &&
                EventSystem.current.currentSelectedGameObject != gameObject)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
            bool wasHighlighted = isHovered || isSelected;
            isHovered = true;
            if (!wasHighlighted)
                UIAudioPlayer.PlayGlobal(hoverSound);
            AnimateToState(HoverDuration, useBackEase: true, overshoot: HoverOvershoot);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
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
            if (!IsInteractable()) return;
            if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
                return;

            isPressed = true;
            AnimateToState(PressDuration, useBackEase: false, overshoot: 0f);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!isPressed) return;
            isPressed = false;

            // Mouse clicks should not leave buttons stuck in Gamepad-selected enlarged state
            // (especially when clicking opens a modal over this button).
            if (isSelected)
            {
                isSelected = false;
                if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
                    EventSystem.current.SetSelectedGameObject(null);
            }

            if (IsInteractable())
                UIAudioPlayer.PlayGlobal(clickSound);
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
            if (!isActiveAndEnabled) return;
            StopActiveTween();
            activeTween = StartCoroutine(SubmitPunchRoutine());
        }

        private void AnimateToState(float duration, bool useBackEase, float overshoot)
        {
            if (!isActiveAndEnabled)
                return;

            Vector3 targetScale;
            Color targetTint;

            if (!IsInteractable())
            {
                targetScale = baseScale;
                targetTint = NormalTint;
            }
            else if (isPressed)
            {
                targetScale = baseScale * PressScale;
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
            activeTween = StartCoroutine(TweenRoutine(targetScale, targetTint, Mathf.Max(0.01f, duration), useBackEase, overshoot));
        }

        private IEnumerator SubmitPunchRoutine()
        {
            Vector3 pressedScale = baseScale * PressScale;
            yield return TweenRoutine(pressedScale, PressTint, Mathf.Max(0.01f, PressDuration), false, 0f);
            Vector3 restScale = (isHovered || isSelected) ? baseScale * HoverScale : baseScale;
            Color restTint = (isHovered || isSelected) ? HoverTint : NormalTint;
            yield return TweenRoutine(restScale, restTint, Mathf.Max(0.01f, ReleaseDuration), true, ReleaseOvershoot);
            activeTween = null;
        }

        private IEnumerator TweenRoutine(Vector3 targetScale, Color targetTint, float duration, bool useBackEase, float overshoot)
        {
            Vector3 startScale = transform.localScale;
            Color startColor = highlightGraphic != null ? highlightGraphic.color : baseGraphicColor;
            Color endColor = MultiplyColor(baseGraphicColor, targetTint);

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float easedScale = useBackEase ? EaseOutBack(t, overshoot) : EaseOutCubic(t);
                float easedColor = EaseOutCubic(t);

                if (animateScale)
                    transform.localScale = Vector3.LerpUnclamped(startScale, targetScale, easedScale);
                if (highlightGraphic != null)
                    highlightGraphic.color = Color.Lerp(startColor, endColor, easedColor);

                yield return null;
            }

            // Snap cleanly to rest target so repeated interactions never drift.
            if (animateScale)
                transform.localScale = targetScale;
            if (highlightGraphic != null)
                highlightGraphic.color = endColor;

            activeTween = null;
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
            if (highlightGraphic != null)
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
