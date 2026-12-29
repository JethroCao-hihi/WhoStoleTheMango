using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Zero-GC pooled Flying Mango Arc feedback for both Offline and Online Thief HUDs.
    /// Spawns 1..4 golden mini mangoes arcing smoothly along a quadratic Bezier curve from
    /// screen center/origin toward the bag or objective counter, triggering a crisp squash-stretch
    /// pop and golden sparkle on impact! Runs on unscaled time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIFlyingMangoJuice : MonoBehaviour
    {
        private const int PoolSize = 8;

        private RectTransform canvasRect;
        private Image[] mangoPool;
        private Image[] sparklePool;
        private int nextPoolIndex;
        private Sprite mangoSprite;
        private Sprite sparkleSprite;
        private bool initialized;

        public static UIFlyingMangoJuice GetOrAdd(Canvas targetCanvas)
        {
            if (targetCanvas == null) return null;
            UIFlyingMangoJuice existing = targetCanvas.GetComponent<UIFlyingMangoJuice>();
            return existing != null ? existing : targetCanvas.gameObject.AddComponent<UIFlyingMangoJuice>();
        }

        public static void PlayToTarget(RectTransform targetRect, int count = 1, bool isDelivery = false)
        {
            if (targetRect == null || !targetRect.gameObject.activeInHierarchy)
                return;

            Canvas rootCanvas = targetRect.GetComponentInParent<Canvas>();
            if (rootCanvas == null) return;
            rootCanvas = rootCanvas.rootCanvas;

            UIFlyingMangoJuice juice = GetOrAdd(rootCanvas);
            if (juice != null && juice.isActiveAndEnabled)
                juice.Launch(targetRect, Mathf.Clamp(count, 1, 4), isDelivery);
        }

        private void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            canvasRect = transform as RectTransform;
            mangoSprite = Resources.Load<Sprite>("UI_Wood/Icon_Mango");
            sparkleSprite = Resources.Load<Sprite>("UI_Wood/T_SunMoteGlow");

            GameObject layer = new GameObject("_FlyingMangoJuiceLayer", typeof(RectTransform));
            layer.transform.SetParent(transform, false);
            layer.transform.SetAsLastSibling();
            RectTransform lRt = layer.GetComponent<RectTransform>();
            lRt.anchorMin = Vector2.zero;
            lRt.anchorMax = Vector2.one;
            lRt.offsetMin = Vector2.zero;
            lRt.offsetMax = Vector2.zero;

            mangoPool = new Image[PoolSize];
            sparklePool = new Image[PoolSize];

            for (int i = 0; i < PoolSize; i++)
            {
                GameObject mGo = new GameObject("FlyMango_" + i, typeof(RectTransform), typeof(Image));
                mGo.transform.SetParent(layer.transform, false);
                RectTransform mRt = mGo.GetComponent<RectTransform>();
                mRt.anchorMin = mRt.anchorMax = new Vector2(0.5f, 0.5f);
                mRt.sizeDelta = new Vector2(56f, 56f);
                Image mImg = mGo.GetComponent<Image>();
                mImg.sprite = mangoSprite;
                mImg.preserveAspect = true;
                mImg.raycastTarget = false;
                mGo.SetActive(false);
                mangoPool[i] = mImg;

                GameObject sGo = new GameObject("FlySpark_" + i, typeof(RectTransform), typeof(Image));
                sGo.transform.SetParent(layer.transform, false);
                RectTransform sRt = sGo.GetComponent<RectTransform>();
                sRt.anchorMin = sRt.anchorMax = new Vector2(0.5f, 0.5f);
                sRt.sizeDelta = new Vector2(96f, 96f);
                Image sImg = sGo.GetComponent<Image>();
                sImg.sprite = sparkleSprite;
                sImg.preserveAspect = true;
                sImg.raycastTarget = false;
                sGo.SetActive(false);
                sparklePool[i] = sImg;
            }
        }

        private void Launch(RectTransform targetRect, int count, bool isDelivery)
        {
            EnsureInitialized();
            if (canvasRect == null || mangoSprite == null)
                return;

            // Compute target center in canvas local coordinates
            Vector3 worldCenter = targetRect.TransformPoint(targetRect.rect.center);
            Vector2 endLocal = canvasRect.InverseTransformPoint(worldCenter);

            // Start gently near lower-center player view with slight fan-out per mango
            Vector2 baseStart = isDelivery
                ? new Vector2(Random.Range(-70f, 70f), -40f)
                : new Vector2(Random.Range(-90f, 90f), -90f);

            for (int i = 0; i < count; i++)
            {
                int slot = nextPoolIndex;
                nextPoolIndex = (nextPoolIndex + 1) % PoolSize;

                Vector2 start = baseStart + new Vector2((i - (count - 1) * 0.5f) * 44f, Random.Range(-18f, 22f));
                float delay = i * 0.065f;
                StartCoroutine(FlyRoutine(mangoPool[slot], sparklePool[slot], start, endLocal, targetRect, delay, isDelivery));
            }
        }

        private IEnumerator FlyRoutine(
            Image mango, Image sparkle, Vector2 start, Vector2 end,
            RectTransform targetRect, float delay, bool isDelivery)
        {
            if (mango == null) yield break;
            if (delay > 0f)
                yield return new WaitForSecondsRealtime(delay);

            RectTransform mRt = mango.rectTransform;
            mRt.anchoredPosition = start;
            mRt.localScale = Vector3.zero;
            mRt.localRotation = Quaternion.identity;
            mango.color = isDelivery ? new Color(0.86f, 1f, 0.72f, 1f) : Color.white;
            mango.gameObject.SetActive(true);

            // Arch sideways/upward so the flight reads dynamically across the screen
            Vector2 mid = (start + end) * 0.5f;
            Vector2 perp = new Vector2(-(end.y - start.y), end.x - start.x);
            if (perp.sqrMagnitude > 0.001f) perp.Normalize();
            float arch = Random.Range(95f, 165f) * (end.x < 0f ? -1f : 1f);
            Vector2 control = mid + perp * arch + Vector2.up * 70f;

            const float duration = 0.48f;
            float elapsed = 0f;
            float spinDir = Random.value > 0.5f ? 1f : -1f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / duration);
                // Ease-in-out cubic so it pops out gently then snaps into the counter!
                float t = u < 0.5f ? 2f * u * u : 1f - Mathf.Pow(-2f * u + 2f, 2f) * 0.5f;

                // Quadratic Bezier
                float inv = 1f - t;
                Vector2 pos = inv * inv * start + 2f * inv * t * control + t * t * end;
                mRt.anchoredPosition = pos;

                // Scale pop in -> hold -> crisp shrink on absorb
                float sc = u < 0.22f
                    ? Mathf.Lerp(0.15f, 1.18f, u / 0.22f)
                    : (u > 0.78f ? Mathf.Lerp(1.05f, 0.55f, (u - 0.78f) / 0.22f) : Mathf.Lerp(1.18f, 1.05f, (u - 0.22f) / 0.56f));
                mRt.localScale = new Vector3(sc, sc, 1f);
                mRt.localRotation = Quaternion.Euler(0f, 0f, u * 310f * spinDir);
                yield return null;
            }

            mango.gameObject.SetActive(false);

            // Impact target punch + golden sparkle burst!
            if (targetRect != null && targetRect.gameObject.activeInHierarchy)
            {
                UIHudPulseFeedback fb = UIHudPulseFeedback.GetOrAdd(targetRect.gameObject);
                fb?.PlayReadyPop(isDelivery ? new Color(0.55f, 1f, 0.55f, 1f) : new Color(1f, 0.90f, 0.36f, 1f));
            }

            if (sparkle != null && sparkleSprite != null)
            {
                RectTransform sRt = sparkle.rectTransform;
                sRt.anchoredPosition = end;
                sparkle.gameObject.SetActive(true);

                const float sparkDur = 0.24f;
                float se = 0f;
                Color baseCol = isDelivery ? new Color(0.55f, 1f, 0.45f, 0.95f) : new Color(1f, 0.90f, 0.36f, 0.95f);
                while (se < sparkDur)
                {
                    se += Time.unscaledDeltaTime;
                    float su = Mathf.Clamp01(se / sparkDur);
                    float ease = 1f - (1f - su) * (1f - su);
                    float ssc = Mathf.Lerp(0.4f, 1.55f, ease);
                    sRt.localScale = new Vector3(ssc, ssc, 1f);
                    sparkle.color = new Color(baseCol.r, baseCol.g, baseCol.b, (1f - ease) * baseCol.a);
                    yield return null;
                }
                sparkle.gameObject.SetActive(false);
            }
        }
    }
}
