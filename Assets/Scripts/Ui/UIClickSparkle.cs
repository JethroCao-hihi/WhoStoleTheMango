using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Spawns a snappy radial burst of golden sparkles in 2D UI space when a primary button is clicked.
    /// Lightweight, Canvas-native, uses Time.unscaledDeltaTime, self-cleaning.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIClickSparkle : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField, Range(4, 14)] private int particleCount = 8;
        [SerializeField, Range(30f, 160f)] private float burstRadius = 74f;
        [SerializeField, Range(0.2f, 0.8f)] private float duration = 0.42f;
        [SerializeField] private Color primaryColor = new Color(1f, 0.90f, 0.35f, 1f);
        [SerializeField] private Color secondaryColor = new Color(0.55f, 0.95f, 0.32f, 1f);

        private Selectable selectable;
        private static Sprite sharedDotSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => sharedDotSprite = null;

        private void Awake()
        {
            selectable = GetComponent<Selectable>();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (selectable != null && !selectable.IsInteractable())
                return;

            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null) return;
            Canvas rootCanvas = canvas.rootCanvas;
            RectTransform rootRect = rootCanvas.transform as RectTransform;
            if (rootRect == null) return;

            Vector2 localCenter;
            if (eventData != null)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    rootRect, eventData.position,
                    rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera,
                    out localCenter);
            }
            else
            {
                localCenter = rootRect.InverseTransformPoint(transform.position);
            }

            // Host the burst on a tiny temporary runner on the root Canvas so deactivating this button never orphans sparkles!
            GameObject burstGo = new GameObject("[UISparkleBurst]", typeof(RectTransform));
            burstGo.transform.SetParent(rootRect, false);
            RectTransform rt = burstGo.GetComponent<RectTransform>();
            rt.anchoredPosition = localCenter;
            rt.sizeDelta = Vector2.zero;

            SparkleRunner runner = burstGo.AddComponent<SparkleRunner>();
            runner.Play(particleCount, burstRadius, duration, primaryColor, secondaryColor, GetDotSprite());
        }

        private static Sprite GetDotSprite()
        {
            if (sharedDotSprite != null) return sharedDotSprite;
            const int sz = 32;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.8f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            sharedDotSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
            return sharedDotSprite;
        }

        private sealed class SparkleRunner : MonoBehaviour
        {
            public void Play(int count, float radius, float dur, Color colA, Color colB, Sprite dot)
            {
                StartCoroutine(BurstRoutine(count, radius, dur, colA, colB, dot));
            }

            private IEnumerator BurstRoutine(int count, float radius, float dur, Color colA, Color colB, Sprite dot)
            {
                RectTransform[] dots = new RectTransform[count];
                Image[] imgs = new Image[count];
                Vector2[] dirs = new Vector2[count];
                float[] sizes = new float[count];
                Color[] baseCols = new Color[count];

                for (int i = 0; i < count; i++)
                {
                    float ang = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.25f, 0.25f);
                    float dist = radius * Random.Range(0.65f, 1.15f);
                    dirs[i] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist;
                    sizes[i] = Random.Range(12f, 22f);
                    baseCols[i] = (i % 2 == 0) ? colA : colB;

                    GameObject g = new GameObject("Dot", typeof(RectTransform), typeof(Image));
                    g.transform.SetParent(transform, false);
                    dots[i] = g.GetComponent<RectTransform>();
                    dots[i].sizeDelta = new Vector2(sizes[i], sizes[i]);
                    imgs[i] = g.GetComponent<Image>();
                    imgs[i].sprite = dot;
                    imgs[i].color = baseCols[i];
                    imgs[i].raycastTarget = false;
                }

                float elapsed = 0f;
                while (elapsed < dur)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / dur);
                    float moveT = 1f - Mathf.Pow(1f - t, 3f);
                    float fade = 1f - t * t;
                    float sc = Mathf.Lerp(1.1f, 0.2f, t);

                    for (int i = 0; i < count; i++)
                    {
                        if (dots[i] == null) continue;
                        dots[i].anchoredPosition = dirs[i] * moveT + new Vector2(0f, -18f * t * t);
                        dots[i].localScale = Vector3.one * sc;
                        Color c = baseCols[i];
                        c.a = fade;
                        imgs[i].color = c;
                    }
                    yield return null;
                }

                Destroy(gameObject);
            }
        }
    }
}
