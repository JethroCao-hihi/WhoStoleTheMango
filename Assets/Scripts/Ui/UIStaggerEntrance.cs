using System.Collections;
using UnityEngine;

namespace MangoHeist.UI
{
    /// <summary>
    /// Plays a snappy staggered EaseOutBack entrance cascade on child items whenever enabled
    /// (e.g., Main Menu buttons, 10-Level Grid cards, Login form). Zero Update() overhead.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIStaggerEntrance : MonoBehaviour
    {
        [SerializeField] private RectTransform[] items;
        [SerializeField, Range(0f, 0.3f)] private float startDelay = 0.04f;
        [SerializeField, Range(0.02f, 0.15f)] private float staggerInterval = 0.055f;
        [SerializeField, Range(0.12f, 0.5f)] private float itemDuration = 0.28f;
        [SerializeField, Range(0.5f, 0.95f)] private float startScale = 0.80f;
        [SerializeField, Range(0f, 2.5f)] private float overshoot = 1.45f;

        private Coroutine routine;
        private Vector3[] cachedBaseScales;
        private CanvasGroup[] cachedGroups;

        public void SetItems(RectTransform[] targets, float delay = 0.04f, float interval = 0.055f)
        {
            items = targets;
            startDelay = delay;
            staggerInterval = interval;
            cachedBaseScales = null;
        }

        private void OnEnable()
        {
            if (items == null || items.Length == 0)
            {
                int count = transform.childCount;
                items = new RectTransform[count];
                for (int i = 0; i < count; i++)
                    items[i] = transform.GetChild(i) as RectTransform;
            }

            // Hide via alpha ONLY on frame 0 so child UIButtonJuice.Awake()/OnEnable()
            // always caches the true authored localScale (never the shrunk startScale!).
            PrepareInvisibleImmediate();

            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(PlayCascade());
        }

        private void OnDisable()
        {
            if (routine != null) { StopCoroutine(routine); routine = null; }
            RestoreAllImmediate();
        }

        private void PrepareInvisibleImmediate()
        {
            if (items == null) return;
            cachedGroups = new CanvasGroup[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null || !items[i].gameObject.activeSelf) continue;
                CanvasGroup cg = items[i].GetComponent<CanvasGroup>();
                if (cg == null) cg = items[i].gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0f;
                cachedGroups[i] = cg;
            }
        }

        private void EnsureBaseScales()
        {
            if (items == null) return;
            if (cachedBaseScales != null && cachedBaseScales.Length == items.Length)
                return;

            cachedBaseScales = new Vector3[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                Vector3 s = items[i] != null ? items[i].localScale : Vector3.one;
                if (s.sqrMagnitude < 0.001f) s = Vector3.one;
                cachedBaseScales[i] = s;
            }
        }

        private void RestoreAllImmediate()
        {
            if (items == null) return;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] != null && cachedBaseScales != null && i < cachedBaseScales.Length)
                    items[i].localScale = cachedBaseScales[i];
                if (cachedGroups != null && i < cachedGroups.Length && cachedGroups[i] != null)
                    cachedGroups[i].alpha = 1f;
            }
        }

        private IEnumerator PlayCascade()
        {
            // Wait one frame while alpha == 0 so every child component finishes Awake/OnEnable
            // with untouched localScale before we begin the scale cascade.
            yield return null;

            EnsureBaseScales();

            int n = items.Length;
            for (int i = 0; i < n; i++)
            {
                if (items[i] == null || !items[i].gameObject.activeSelf) continue;
                items[i].localScale = cachedBaseScales[i] * startScale;
                if (cachedGroups == null || cachedGroups.Length != n)
                    cachedGroups = new CanvasGroup[n];
                if (cachedGroups[i] == null)
                {
                    CanvasGroup cg = items[i].GetComponent<CanvasGroup>();
                    if (cg == null) cg = items[i].gameObject.AddComponent<CanvasGroup>();
                    cachedGroups[i] = cg;
                }
                cachedGroups[i].alpha = 0f;
            }

            float totalTime = startDelay + staggerInterval * Mathf.Max(0, n - 1) + itemDuration;
            float elapsed = 0f;

            while (elapsed < totalTime)
            {
                elapsed += Time.unscaledDeltaTime;
                for (int i = 0; i < n; i++)
                {
                    if (items[i] == null || cachedGroups[i] == null) continue;
                    float localT = (elapsed - (startDelay + i * staggerInterval)) / Mathf.Max(0.01f, itemDuration);
                    if (localT <= 0f) continue;

                    float clamped = Mathf.Clamp01(localT);
                    float easedScale = EaseOutBack(clamped, overshoot);
                    Vector3 baseScale = cachedBaseScales[i];
                    items[i].localScale = Vector3.LerpUnclamped(baseScale * startScale, baseScale, easedScale);
                    cachedGroups[i].alpha = Mathf.Clamp01(clamped * 1.4f);
                }
                yield return null;
            }

            RestoreAllImmediate();
            routine = null;
        }

        private static float EaseOutBack(float t, float ov)
        {
            float c3 = ov + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + ov * u * u;
        }
    }
}
