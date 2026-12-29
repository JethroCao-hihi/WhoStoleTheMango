using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Lightweight event-driven micro-juice for HUD widgets:
    /// 1) PlayReadyPop(): crisp squash-stretch bounce + subtle flash when an ability comes off cooldown.
    /// 2) SetUrgentPulse(): WCAG-safe (&lt;= 1.8 Hz) breathing highlight for low timer (&lt;30s) or full bag (5/5).
    /// Zero per-frame cost when idle; always snaps back cleanly to exact rest transform.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIHudPulseFeedback : MonoBehaviour
    {
        [SerializeField] private Graphic targetGraphic;
        [SerializeField, Range(1.04f, 1.25f)] private float popScale = 1.13f;
        [SerializeField, Range(0.12f, 0.45f)] private float popDuration = 0.28f;
        [SerializeField, Range(0.8f, 2.2f)] private float urgentPulseHz = 1.5f;

        private Vector3 baseScale = Vector3.one;
        private Color baseColor = Color.white;
        private bool baseCached;
        private bool isUrgentPulsing;
        private Color urgentTint = new Color(1f, 0.42f, 0.38f, 1f);
        private Coroutine popRoutine;
        private Coroutine urgentRoutine;

        private void Awake()
        {
            CacheBase();
        }

        private void OnDisable()
        {
            StopAllFeedback();
        }

        public static UIHudPulseFeedback GetOrAdd(GameObject go)
        {
            if (go == null) return null;
            UIHudPulseFeedback fb = go.GetComponent<UIHudPulseFeedback>();
            if (fb == null) fb = go.AddComponent<UIHudPulseFeedback>();
            return fb;
        }

        public void PlayReadyPop(Color? flashColor = null)
        {
            if (!Application.isPlaying || !isActiveAndEnabled)
                return;

            CacheBase();
            if (popRoutine != null) StopCoroutine(popRoutine);
            popRoutine = StartCoroutine(ReadyPopRoutine(flashColor ?? new Color(1f, 0.94f, 0.62f, 1f)));
        }

        public void SetUrgentPulse(bool urgent, Color pulseColor)
        {
            if (isUrgentPulsing == urgent)
                return;

            CacheBase();
            isUrgentPulsing = urgent;
            urgentTint = pulseColor;

            if (urgentRoutine != null)
            {
                StopCoroutine(urgentRoutine);
                urgentRoutine = null;
            }

            if (urgent && Application.isPlaying && isActiveAndEnabled)
            {
                urgentRoutine = StartCoroutine(UrgentPulseRoutine());
            }
            else
            {
                if (popRoutine == null)
                    transform.localScale = baseScale;
                if (targetGraphic != null)
                    targetGraphic.color = baseColor;
            }
        }

        private void CacheBase()
        {
            if (targetGraphic == null)
                targetGraphic = GetComponent<Graphic>();

            if (!baseCached)
            {
                baseScale = transform.localScale;
                if (baseScale.sqrMagnitude < 0.001f) baseScale = Vector3.one;
                if (targetGraphic != null) baseColor = targetGraphic.color;
                baseCached = true;
            }
        }

        private void StopAllFeedback()
        {
            if (popRoutine != null) { StopCoroutine(popRoutine); popRoutine = null; }
            if (urgentRoutine != null) { StopCoroutine(urgentRoutine); urgentRoutine = null; }
            isUrgentPulsing = false;
            if (baseCached)
            {
                transform.localScale = baseScale;
                if (targetGraphic != null) targetGraphic.color = baseColor;
            }
        }

        private IEnumerator ReadyPopRoutine(Color flashColor)
        {
            float dur = Mathf.Max(0.1f, popDuration);
            float elapsed = 0f;

            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float bell = Mathf.Sin(t * Mathf.PI);
                float sx = 1f + (popScale - 1f) * bell;
                float sy = 1f + (popScale - 1f) * bell * 0.85f;
                transform.localScale = new Vector3(baseScale.x * sx, baseScale.y * sy, baseScale.z);

                if (targetGraphic != null)
                    targetGraphic.color = Color.Lerp(baseColor, flashColor, bell * 0.55f);

                yield return null;
            }

            transform.localScale = baseScale;
            if (targetGraphic != null && !isUrgentPulsing)
                targetGraphic.color = baseColor;
            popRoutine = null;
        }

        private IEnumerator UrgentPulseRoutine()
        {
            float phase = 0f;
            while (isUrgentPulsing && isActiveAndEnabled)
            {
                phase += Time.unscaledDeltaTime * urgentPulseHz * Mathf.PI * 2f;
                float wave = 0.5f + 0.5f * Mathf.Sin(phase);
                if (popRoutine == null)
                {
                    float sc = 1f + 0.055f * wave;
                    transform.localScale = baseScale * sc;
                }
                if (targetGraphic != null)
                    targetGraphic.color = Color.Lerp(baseColor, urgentTint, wave * 0.72f);

                yield return null;
            }

            transform.localScale = baseScale;
            if (targetGraphic != null)
                targetGraphic.color = baseColor;
            urgentRoutine = null;
        }
    }
}
