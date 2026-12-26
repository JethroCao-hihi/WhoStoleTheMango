using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    public enum IconAnimStyle
    {
        None = 0,
        MangoWiggle = 1,
        KeyShake = 2,
        MapPop = 3,
        GearSpin = 4,
        BookTilt = 5,
        StarPulse = 6,
        DoorNudge = 7
    }

    /// <summary>
    /// Gives each UI button icon its own playful hover micro-animation
    /// (wiggling mango, spinning gear, jingling key, nudging exit door, etc.).
    /// Zero Update() overhead — runs short unscaled Coroutines only on hover/exit.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIIconMicroAnim : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        [SerializeField] private RectTransform iconTransform;
        [SerializeField] private IconAnimStyle style = IconAnimStyle.MangoWiggle;

        private Selectable selectable;
        private Vector2 basePos;
        private Vector3 baseScale = Vector3.one;
        private Quaternion baseRot = Quaternion.identity;
        private bool baseCached;
        private Coroutine activeRoutine;

        public void Configure(RectTransform targetIcon, IconAnimStyle animStyle)
        {
            iconTransform = targetIcon;
            style = animStyle;
            baseCached = false;
            CacheBase();
        }

        private void Awake()
        {
            CacheBase();
        }

        private void OnEnable()
        {
            CacheBase();
            ResetImmediate();
        }

        private void OnDisable()
        {
            StopRoutine();
            ResetImmediate();
        }

        private void CacheBase()
        {
            if (selectable == null)
                selectable = GetComponent<Selectable>();

            if (iconTransform == null)
            {
                Transform t = transform.Find("ButtonIcon") ?? transform.Find("Icon");
                if (t != null) iconTransform = t as RectTransform;
            }

            if (!baseCached && iconTransform != null)
            {
                basePos = iconTransform.anchoredPosition;
                baseScale = iconTransform.localScale;
                if (baseScale.sqrMagnitude < 0.001f) baseScale = Vector3.one;
                baseRot = iconTransform.localRotation;
                baseCached = true;
            }
        }

        private bool IsInteractable() => selectable == null || selectable.IsInteractable();

        public void OnPointerEnter(PointerEventData eventData) => PlayHoverAnim();
        public void OnSelect(BaseEventData eventData) => PlayHoverAnim();
        public void OnPointerExit(PointerEventData eventData) => PlayReturnAnim();
        public void OnDeselect(BaseEventData eventData) => PlayReturnAnim();

        private void PlayHoverAnim()
        {
            CacheBase();
            if (iconTransform == null || style == IconAnimStyle.None || !IsInteractable() || !isActiveAndEnabled)
                return;

            StopRoutine();
            activeRoutine = StartCoroutine(HoverRoutine());
        }

        private void PlayReturnAnim()
        {
            if (iconTransform == null || !baseCached || !isActiveAndEnabled)
                return;

            StopRoutine();
            activeRoutine = StartCoroutine(ReturnRoutine());
        }

        private IEnumerator HoverRoutine()
        {
            float elapsed = 0f;
            switch (style)
            {
                case IconAnimStyle.GearSpin:
                {
                    float dur = 0.34f;
                    Quaternion startRot = iconTransform.localRotation;
                    Quaternion endRot = baseRot * Quaternion.Euler(0f, 0f, -65f);
                    Vector3 endScale = baseScale * 1.12f;
                    while (elapsed < dur)
                    {
                        elapsed += Time.unscaledDeltaTime;
                        float t = EaseOutBack(Mathf.Clamp01(elapsed / dur), 1.4f);
                        iconTransform.localRotation = Quaternion.LerpUnclamped(startRot, endRot, t);
                        iconTransform.localScale = Vector3.LerpUnclamped(baseScale, endScale, t);
                        yield return null;
                    }
                    iconTransform.localRotation = endRot;
                    iconTransform.localScale = endScale;
                    break;
                }

                case IconAnimStyle.DoorNudge:
                {
                    float dur = 0.22f;
                    Vector2 endPos = basePos + new Vector2(7f, 0f);
                    Vector3 endScale = baseScale * 1.1f;
                    while (elapsed < dur)
                    {
                        elapsed += Time.unscaledDeltaTime;
                        float t = EaseOutBack(Mathf.Clamp01(elapsed / dur), 1.8f);
                        iconTransform.anchoredPosition = Vector2.LerpUnclamped(basePos, endPos, t);
                        iconTransform.localScale = Vector3.LerpUnclamped(baseScale, endScale, t);
                        yield return null;
                    }
                    iconTransform.anchoredPosition = endPos;
                    iconTransform.localScale = endScale;
                    break;
                }

                case IconAnimStyle.StarPulse:
                {
                    float dur = 0.36f;
                    Vector3 endScale = baseScale * 1.16f;
                    while (elapsed < dur)
                    {
                        elapsed += Time.unscaledDeltaTime;
                        float u = Mathf.Clamp01(elapsed / dur);
                        float angle = Mathf.Sin(u * Mathf.PI * 2f) * 16f * (1f - u * 0.6f);
                        iconTransform.localRotation = baseRot * Quaternion.Euler(0f, 0f, angle);
                        iconTransform.localScale = Vector3.LerpUnclamped(baseScale, endScale, EaseOutBack(u, 1.8f));
                        yield return null;
                    }
                    iconTransform.localRotation = baseRot;
                    iconTransform.localScale = endScale;
                    break;
                }

                case IconAnimStyle.KeyShake:
                {
                    float dur = 0.34f;
                    Vector3 endScale = baseScale * 1.12f;
                    while (elapsed < dur)
                    {
                        elapsed += Time.unscaledDeltaTime;
                        float u = Mathf.Clamp01(elapsed / dur);
                        float shake = Mathf.Sin(u * Mathf.PI * 3.5f) * 20f * (1f - u);
                        iconTransform.localRotation = baseRot * Quaternion.Euler(0f, 0f, shake);
                        iconTransform.localScale = Vector3.LerpUnclamped(baseScale, endScale, EaseOutBack(u, 1.4f));
                        yield return null;
                    }
                    iconTransform.localRotation = baseRot;
                    iconTransform.localScale = endScale;
                    break;
                }

                case IconAnimStyle.BookTilt:
                case IconAnimStyle.MapPop:
                {
                    float dur = 0.24f;
                    float targetAngle = style == IconAnimStyle.BookTilt ? -10f : 9f;
                    Vector2 endPos = basePos + new Vector2(0f, 4f);
                    Vector3 endScale = baseScale * 1.12f;
                    Quaternion endRot = baseRot * Quaternion.Euler(0f, 0f, targetAngle);
                    while (elapsed < dur)
                    {
                        elapsed += Time.unscaledDeltaTime;
                        float t = EaseOutBack(Mathf.Clamp01(elapsed / dur), 1.6f);
                        iconTransform.anchoredPosition = Vector2.LerpUnclamped(basePos, endPos, t);
                        iconTransform.localRotation = Quaternion.LerpUnclamped(baseRot, endRot, t);
                        iconTransform.localScale = Vector3.LerpUnclamped(baseScale, endScale, t);
                        yield return null;
                    }
                    iconTransform.anchoredPosition = endPos;
                    iconTransform.localRotation = endRot;
                    iconTransform.localScale = endScale;
                    break;
                }

                default: // MangoWiggle
                {
                    float dur = 0.38f;
                    Vector3 endScale = baseScale * 1.15f;
                    while (elapsed < dur)
                    {
                        elapsed += Time.unscaledDeltaTime;
                        float u = Mathf.Clamp01(elapsed / dur);
                        float wiggle = Mathf.Sin(u * Mathf.PI * 3f) * 16f * (1f - u * 0.7f);
                        float hop = Mathf.Sin(u * Mathf.PI) * 6f;
                        iconTransform.anchoredPosition = basePos + new Vector2(0f, hop);
                        iconTransform.localRotation = baseRot * Quaternion.Euler(0f, 0f, wiggle);
                        iconTransform.localScale = Vector3.LerpUnclamped(baseScale, endScale, EaseOutBack(u, 1.8f));
                        yield return null;
                    }
                    iconTransform.anchoredPosition = basePos;
                    iconTransform.localRotation = baseRot;
                    iconTransform.localScale = endScale;
                    break;
                }
            }

            activeRoutine = null;
        }

        private IEnumerator ReturnRoutine()
        {
            float dur = 0.16f;
            float elapsed = 0f;
            Vector2 startPos = iconTransform.anchoredPosition;
            Vector3 startScale = iconTransform.localScale;
            Quaternion startRot = iconTransform.localRotation;

            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / dur), 3f);
                iconTransform.anchoredPosition = Vector2.Lerp(startPos, basePos, t);
                iconTransform.localScale = Vector3.Lerp(startScale, baseScale, t);
                iconTransform.localRotation = Quaternion.Slerp(startRot, baseRot, t);
                yield return null;
            }

            ResetImmediate();
            activeRoutine = null;
        }

        private void ResetImmediate()
        {
            if (baseCached && iconTransform != null)
            {
                iconTransform.anchoredPosition = basePos;
                iconTransform.localScale = baseScale;
                iconTransform.localRotation = baseRot;
            }
        }

        private void StopRoutine()
        {
            if (activeRoutine != null)
            {
                StopCoroutine(activeRoutine);
                activeRoutine = null;
            }
        }

        private static float EaseOutBack(float t, float overshoot)
        {
            float c3 = overshoot + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + overshoot * u * u;
        }
    }
}
