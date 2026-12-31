using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MangoHeist.UI.Mobile
{
    /// <summary>
    /// Tactile Dark Orchard Glass circular touch button for Mobile HUD:
    /// - Multi-touch safe (locks to active pointerId so simultaneous joystick + jump/skill works cleanly).
    /// - Constant-area squash press + elastic EaseOutBack release + expanding touch ripple.
    /// - Optional toggle highlight (e.g. Crouch / Sprint) and optional radial cooldown mirror (Owner skills).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class MobileActionButton : MonoBehaviour,
        IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [Header("Binding")]
        [SerializeField] private MobileActionId actionId;
        [SerializeField] private bool isToggleAction;
        [SerializeField] private UISoundType pressSound = UISoundType.Click;

        [Header("Visual Elements")]
        [SerializeField] private Image backgroundImage;
        [SerializeField] private Image iconImage;
        [SerializeField] private Image rippleImage;
        [SerializeField] private Image cooldownFillImage;
        [SerializeField] private TMP_Text cooldownText;

        [Header("Colors")]
        [SerializeField] private Color normalTint = Color.white;
        [SerializeField] private Color pressedTint = new Color(1f, 0.92f, 0.62f, 1f);
        [SerializeField] private Color toggledTint = new Color(0.58f, 1f, 0.72f, 1f);
        [SerializeField] private Color cooldownIconTint = new Color(0.50f, 0.50f, 0.55f, 1f);

        private Vector3 baseScale = Vector3.one;
        private bool baseCached;
        private int activePointerId = int.MinValue;
        private bool isPressed;
        private bool isToggled;
        private Coroutine scaleRoutine;
        private Coroutine rippleRoutine;

        private Image mirrorFillSource;
        private TMP_Text mirrorTextSource;

        public MobileActionId ActionId => actionId;

        public void Configure(
            MobileActionId id, bool toggleMode,
            Image bgImg, Image icImg, Image ripImg,
            Image cdFill = null, TMP_Text cdTxt = null,
            UISoundType sfx = UISoundType.Click)
        {
            actionId = id;
            isToggleAction = toggleMode;
            backgroundImage = bgImg;
            iconImage = icImg;
            rippleImage = ripImg;
            cooldownFillImage = cdFill;
            cooldownText = cdTxt;
            pressSound = sfx;
        }

        public void BindCooldownMirror(Image sourceFill, TMP_Text sourceStatusText)
        {
            mirrorFillSource = sourceFill;
            mirrorTextSource = sourceStatusText;
        }

        public void SetMockCooldownVisual(float fillAmount, string statusText, Color statusColor)
        {
            if (cooldownFillImage != null)
            {
                cooldownFillImage.fillAmount = Mathf.Clamp01(fillAmount);
                cooldownFillImage.enabled = fillAmount > 0.001f;
            }
            if (iconImage != null)
                iconImage.color = fillAmount > 0.001f ? cooldownIconTint : Color.white;
            if (cooldownText != null)
            {
                cooldownText.text = statusText ?? string.Empty;
                cooldownText.color = statusColor;
            }
        }

        private void Awake()
        {
            CacheBase();
        }

        private void OnEnable()
        {
            CacheBase();
            MobileVirtualInput.ActionToggled -= HandleExternalToggle;
            MobileVirtualInput.ActionToggled += HandleExternalToggle;
            MobileVirtualInput.StateCleared -= HandleStateCleared;
            MobileVirtualInput.StateCleared += HandleStateCleared;
            isToggled = isToggleAction && MobileVirtualInput.IsToggled(actionId);
            ResetVisual();
        }

        private void OnDisable()
        {
            MobileVirtualInput.ActionToggled -= HandleExternalToggle;
            MobileVirtualInput.StateCleared -= HandleStateCleared;
            if (isPressed)
            {
                isPressed = false;
                activePointerId = int.MinValue;
                MobileVirtualInput.SetActionUp(actionId);
            }
            StopCoroutines();
            ResetVisual();
        }

        private void HandleExternalToggle(MobileActionId id, bool state)
        {
            if (!isToggleAction || id != actionId) return;
            isToggled = state;
            ApplyTint();
        }

        private void HandleStateCleared()
        {
            isPressed = false;
            activePointerId = int.MinValue;
            isToggled = false;
            ApplyTint();
        }

        private void LateUpdate()
        {
            if (mirrorFillSource == null && mirrorTextSource == null)
                return;

            if (cooldownFillImage != null && mirrorFillSource != null)
            {
                bool activeCd = mirrorFillSource.enabled && mirrorFillSource.fillAmount > 0.001f;
                cooldownFillImage.enabled = activeCd;
                cooldownFillImage.fillAmount = activeCd ? mirrorFillSource.fillAmount : 0f;
                if (iconImage != null)
                    iconImage.color = activeCd ? cooldownIconTint : Color.white;
            }

            if (cooldownText != null && mirrorTextSource != null)
            {
                if (cooldownText.text != mirrorTextSource.text)
                    cooldownText.text = mirrorTextSource.text;
                cooldownText.color = mirrorTextSource.color;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (isPressed) return;
            activePointerId = eventData.pointerId;
            isPressed = true;

            MobileVirtualInput.SetActionDown(actionId, isToggleAction);
            if (isToggleAction)
                isToggled = MobileVirtualInput.IsToggled(actionId);

            UIAudioPlayer.PlayGlobal(pressSound);
            PlayScaleTween(new Vector3(baseScale.x * 0.94f, baseScale.y * 0.84f, baseScale.z), 0.06f, useBack: false);
            ApplyTint();
            PlayRipple();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!isPressed || eventData.pointerId != activePointerId)
                return;

            ReleasePress();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            // Keep tracking drag while held on touch; release only if mouse exits unexpectedly without Up.
            if (isPressed && eventData != null && eventData.pointerId < 0)
                ReleasePress();
        }

        private void ReleasePress()
        {
            isPressed = false;
            activePointerId = int.MinValue;
            MobileVirtualInput.SetActionUp(actionId);
            PlayScaleTween(baseScale, 0.20f, useBack: true);
            ApplyTint();
        }

        private void ApplyTint()
        {
            if (backgroundImage == null) return;
            if (isPressed) backgroundImage.color = pressedTint;
            else if (isToggleAction && isToggled) backgroundImage.color = toggledTint;
            else backgroundImage.color = normalTint;
        }

        private void CacheBase()
        {
            if (!baseCached)
            {
                baseScale = transform.localScale;
                if (baseScale.sqrMagnitude < 0.001f) baseScale = Vector3.one;
                baseCached = true;
            }
        }

        private void ResetVisual()
        {
            if (baseCached) transform.localScale = baseScale;
            ApplyTint();
            if (rippleImage != null) rippleImage.gameObject.SetActive(false);
        }

        private void StopCoroutines()
        {
            if (scaleRoutine != null) { StopCoroutine(scaleRoutine); scaleRoutine = null; }
            if (rippleRoutine != null) { StopCoroutine(rippleRoutine); rippleRoutine = null; }
        }

        private void PlayScaleTween(Vector3 target, float dur, bool useBack)
        {
            if (!isActiveAndEnabled) return;
            if (scaleRoutine != null) StopCoroutine(scaleRoutine);
            scaleRoutine = StartCoroutine(ScaleRoutine(target, dur, useBack));
        }

        private IEnumerator ScaleRoutine(Vector3 target, float dur, bool useBack)
        {
            Vector3 start = transform.localScale;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float ease;
                if (useBack)
                {
                    float u = t - 1f;
                    const float ov = 2.0f;
                    ease = 1f + (ov + 1f) * u * u * u + ov * u * u;
                }
                else
                {
                    float inv = 1f - t;
                    ease = 1f - inv * inv * inv;
                }
                transform.localScale = Vector3.LerpUnclamped(start, target, ease);
                yield return null;
            }
            transform.localScale = target;
            scaleRoutine = null;
        }

        private void PlayRipple()
        {
            if (rippleImage == null || !isActiveAndEnabled) return;
            if (rippleRoutine != null) StopCoroutine(rippleRoutine);
            rippleRoutine = StartCoroutine(RippleRoutine());
        }

        private IEnumerator RippleRoutine()
        {
            rippleImage.gameObject.SetActive(true);
            Transform tr = rippleImage.transform;
            const float dur = 0.26f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float inv = 1f - t;
                float ease = 1f - inv * inv * inv;
                float s = Mathf.Lerp(0.75f, 1.42f, ease);
                tr.localScale = new Vector3(s, s, 1f);
                rippleImage.color = new Color(1f, 0.94f, 0.68f, (1f - ease) * 0.68f);
                yield return null;
            }
            rippleImage.gameObject.SetActive(false);
            rippleRoutine = null;
        }
    }
}
