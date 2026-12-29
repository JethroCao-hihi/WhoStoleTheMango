using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Adds a sleek diagonal glossy sheen sweep across primary CTA buttons on a periodic unscaled timer.
    /// Automatically creates a lightweight RectMask2D container + angled soft highlight bar at runtime.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIButtonSheen : MonoBehaviour
    {
        [SerializeField, Range(1.5f, 8f)] private float intervalSeconds = 3.4f;
        [SerializeField, Range(0.25f, 1.5f)] private float sweepDuration = 0.65f;
        [SerializeField, Range(0f, 1f)] private float sheenAlpha = 0.34f;
        [SerializeField, Range(20f, 120f)] private float barWidth = 56f;
        [SerializeField] private float initialDelay = 1.2f;

        private RectTransform maskContainer;
        private RectTransform sheenBar;
        private Coroutine loopRoutine;
        private static Sprite sharedSoftBarSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => sharedSoftBarSprite = null;

        public void Configure(float delay, float interval = 3.4f, float alpha = 0.34f)
        {
            initialDelay = delay;
            intervalSeconds = interval;
            sheenAlpha = alpha;
        }

        private void OnEnable()
        {
            EnsureSheenBar();
            if (loopRoutine != null) StopCoroutine(loopRoutine);
            loopRoutine = StartCoroutine(SheenLoop());
        }

        private void OnDisable()
        {
            if (loopRoutine != null)
            {
                StopCoroutine(loopRoutine);
                loopRoutine = null;
            }
            if (sheenBar != null)
                sheenBar.gameObject.SetActive(false);
        }

        private IEnumerator SheenLoop()
        {
            if (initialDelay > 0f)
                yield return new WaitForSecondsRealtime(initialDelay);

            while (isActiveAndEnabled)
            {
                yield return SweepOnce();
                yield return new WaitForSecondsRealtime(intervalSeconds);
            }
        }

        private IEnumerator SweepOnce()
        {
            RectTransform host = transform as RectTransform;
            if (host == null || sheenBar == null) yield break;

            float halfW = host.rect.width * 0.5f + barWidth * 1.4f;
            float startX = -halfW;
            float endX = halfW;

            sheenBar.gameObject.SetActive(true);
            float elapsed = 0f;
            float dur = Mathf.Max(0.15f, sweepDuration);

            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float eased = t * t * (3f - 2f * t);
                sheenBar.anchoredPosition = new Vector2(Mathf.Lerp(startX, endX, eased), 0f);
                yield return null;
            }

            sheenBar.gameObject.SetActive(false);
        }

        private void EnsureSheenBar()
        {
            if (maskContainer != null && sheenBar != null)
                return;

            Transform existingMask = transform.Find("SheenMask");
            if (existingMask != null)
            {
                maskContainer = existingMask as RectTransform;
                Transform existingBar = existingMask.Find("SheenBar");
                if (existingBar != null)
                    sheenBar = existingBar as RectTransform;
                if (sheenBar != null)
                    return;
            }

            GameObject maskGo = new GameObject("SheenMask", typeof(RectTransform), typeof(RectMask2D));
            maskGo.transform.SetParent(transform, false);
            maskGo.transform.SetAsFirstSibling();
            maskContainer = maskGo.GetComponent<RectTransform>();
            maskContainer.anchorMin = Vector2.zero;
            maskContainer.anchorMax = Vector2.one;
            maskContainer.offsetMin = new Vector2(10f, 8f);
            maskContainer.offsetMax = new Vector2(-10f, -8f);

            GameObject barGo = new GameObject("SheenBar", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(maskContainer, false);
            sheenBar = barGo.GetComponent<RectTransform>();
            sheenBar.anchorMin = new Vector2(0.5f, 0.5f);
            sheenBar.anchorMax = new Vector2(0.5f, 0.5f);
            sheenBar.pivot = new Vector2(0.5f, 0.5f);
            sheenBar.sizeDelta = new Vector2(barWidth, 240f);
            sheenBar.localRotation = Quaternion.Euler(0f, 0f, -24f);

            Image img = barGo.GetComponent<Image>();
            img.sprite = GetSoftBarSprite();
            img.color = new Color(1f, 0.99f, 0.92f, sheenAlpha);
            img.raycastTarget = false;
            barGo.SetActive(false);
        }

        private static Sprite GetSoftBarSprite()
        {
            if (sharedSoftBarSprite != null)
                return sharedSoftBarSprite;

            const int w = 32;
            const int h = 4;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)(w - 1);
                float a = Mathf.Sin(u * Mathf.PI);
                a = a * a;
                Color col = new Color(1f, 1f, 1f, a);
                for (int y = 0; y < h; y++)
                    tex.SetPixel(x, y, col);
            }
            tex.Apply();
            sharedSoftBarSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return sharedSoftBarSprite;
        }
    }
}
