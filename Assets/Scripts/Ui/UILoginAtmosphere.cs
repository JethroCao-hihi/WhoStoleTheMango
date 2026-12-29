using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Canvas-native animated atmosphere for LoginScene:
    /// - Twinkling golden fireflies drifting smoothly across the orchard night/twilight backdrop.
    /// - Slowly tumbling stylized green mango leaves drifting diagonally across the screen.
    /// - Gently rotating golden sunburst halo behind the Game Logo.
    /// Zero per-frame allocations; runs in unscaled time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UILoginAtmosphere : MonoBehaviour
    {
        [Header("Sunburst Behind Logo (Optional)")]
        [SerializeField] private RectTransform logoSunburst;
        [SerializeField] private float sunburstRotateSpeed = 10f;

        [Header("Ambient Fireflies & Falling Leaves")]
        [SerializeField, Range(8, 40)] private int fireflyCount = 24;
        [SerializeField, Range(0, 14)] private int leafCount = 7;

        private struct Firefly
        {
            public RectTransform rt;
            public Image img;
            public Vector2 pos;
            public Vector2 driftVel;
            public float phase;
            public float twinkleSpeed;
            public float maxAlpha;
        }

        private struct FallingLeaf
        {
            public RectTransform rt;
            public Vector2 pos;
            public float fallSpeed;
            public float swayAmp;
            public float swayFreq;
            public float phase;
            public float rotSpeed;
        }

        private RectTransform hostRect;
        private Firefly[] fireflies;
        private FallingLeaf[] leaves;
        private static Sprite sharedGlowDot;
        private static Sprite sharedLeafSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            sharedGlowDot = null;
            sharedLeafSprite = null;
        }

        private void Awake()
        {
            hostRect = transform as RectTransform;
        }

        private void Start()
        {
            SpawnFireflies();
            SpawnLeaves();
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (dt <= 0f) return;

            float t = Time.unscaledTime;

            if (logoSunburst != null)
            {
                logoSunburst.Rotate(0f, 0f, -sunburstRotateSpeed * dt);
                float pulse = 1f + Mathf.Sin(t * 1.4f) * 0.045f;
                logoSunburst.localScale = Vector3.one * pulse;
            }

            float halfW = hostRect != null && hostRect.rect.width > 100f ? hostRect.rect.width * 0.54f : 1040f;
            float halfH = hostRect != null && hostRect.rect.height > 100f ? hostRect.rect.height * 0.54f : 590f;

            if (fireflies != null)
            {
                for (int i = 0; i < fireflies.Length; i++)
                {
                    if (fireflies[i].rt == null) continue;
                    Vector2 wobble = new Vector2(
                        Mathf.Sin(t * 0.7f + fireflies[i].phase) * 14f,
                        Mathf.Cos(t * 0.9f + fireflies[i].phase * 1.3f) * 12f);

                    fireflies[i].pos += (fireflies[i].driftVel + wobble) * dt;
                    if (fireflies[i].pos.x > halfW) fireflies[i].pos.x = -halfW;
                    if (fireflies[i].pos.x < -halfW) fireflies[i].pos.x = halfW;
                    if (fireflies[i].pos.y > halfH) fireflies[i].pos.y = -halfH;
                    if (fireflies[i].pos.y < -halfH) fireflies[i].pos.y = halfH;

                    fireflies[i].rt.anchoredPosition = fireflies[i].pos;

                    float tw = 0.25f + 0.75f * (0.5f + 0.5f * Mathf.Sin(t * fireflies[i].twinkleSpeed + fireflies[i].phase));
                    Color c = fireflies[i].img.color;
                    c.a = tw * fireflies[i].maxAlpha;
                    fireflies[i].img.color = c;
                    fireflies[i].rt.localScale = Vector3.one * (0.75f + 0.45f * tw);
                }
            }

            if (leaves != null)
            {
                for (int i = 0; i < leaves.Length; i++)
                {
                    if (leaves[i].rt == null) continue;
                    leaves[i].pos.y -= leaves[i].fallSpeed * dt;
                    leaves[i].pos.x += Mathf.Sin(t * leaves[i].swayFreq + leaves[i].phase) * leaves[i].swayAmp * dt - 18f * dt;

                    if (leaves[i].pos.y < -halfH - 40f)
                    {
                        leaves[i].pos.y = halfH + 40f;
                        leaves[i].pos.x = Random.Range(-halfW * 0.9f, halfW * 1.05f);
                    }
                    if (leaves[i].pos.x < -halfW - 60f)
                        leaves[i].pos.x = halfW + 40f;

                    leaves[i].rt.anchoredPosition = leaves[i].pos;
                    leaves[i].rt.Rotate(0f, 0f, leaves[i].rotSpeed * dt);
                }
            }
        }

        private void SpawnFireflies()
        {
            Sprite dot = GetGlowDotSprite();
            fireflies = new Firefly[fireflyCount];
            for (int i = 0; i < fireflyCount; i++)
            {
                GameObject g = new GameObject("Firefly_" + i, typeof(RectTransform), typeof(Image));
                g.transform.SetParent(transform, false);
                RectTransform rt = g.GetComponent<RectTransform>();
                float sz = Random.Range(12f, 28f);
                rt.sizeDelta = new Vector2(sz, sz);

                Image img = g.GetComponent<Image>();
                img.sprite = dot;
                img.color = Color.Lerp(new Color(1f, 0.88f, 0.30f, 0.85f), new Color(0.84f, 1f, 0.42f, 0.85f), Random.value);
                img.raycastTarget = false;

                Vector2 startPos = new Vector2(Random.Range(-960f, 960f), Random.Range(-540f, 540f));
                rt.anchoredPosition = startPos;

                fireflies[i] = new Firefly
                {
                    rt = rt,
                    img = img,
                    pos = startPos,
                    driftVel = new Vector2(Random.Range(-14f, 18f), Random.Range(8f, 24f)),
                    phase = Random.Range(0f, 6.28f),
                    twinkleSpeed = Random.Range(1.4f, 3.2f),
                    maxAlpha = Random.Range(0.45f, 0.92f)
                };
            }
        }

        private void SpawnLeaves()
        {
            if (leafCount <= 0) return;
            Sprite leafSp = GetLeafSprite();
            leaves = new FallingLeaf[leafCount];
            for (int i = 0; i < leafCount; i++)
            {
                GameObject g = new GameObject("Leaf_" + i, typeof(RectTransform), typeof(Image));
                g.transform.SetParent(transform, false);
                RectTransform rt = g.GetComponent<RectTransform>();
                float sc = Random.Range(0.75f, 1.25f);
                rt.sizeDelta = new Vector2(36f * sc, 20f * sc);

                Image img = g.GetComponent<Image>();
                img.sprite = leafSp;
                img.color = Color.Lerp(new Color(0.44f, 0.78f, 0.24f, 0.78f), new Color(0.72f, 0.86f, 0.28f, 0.72f), Random.value);
                img.raycastTarget = false;

                Vector2 startPos = new Vector2(Random.Range(-960f, 960f), Random.Range(-520f, 560f));
                rt.anchoredPosition = startPos;
                rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

                leaves[i] = new FallingLeaf
                {
                    rt = rt,
                    pos = startPos,
                    fallSpeed = Random.Range(32f, 62f),
                    swayAmp = Random.Range(26f, 58f),
                    swayFreq = Random.Range(0.9f, 1.8f),
                    phase = Random.Range(0f, 6.28f),
                    rotSpeed = Random.Range(-55f, 55f)
                };
            }
        }

        private static Sprite GetGlowDotSprite()
        {
            if (sharedGlowDot != null) return sharedGlowDot;
            const int sz = 32;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c)) / c;
                    float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.1f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            sharedGlowDot = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
            return sharedGlowDot;
        }

        private static Sprite GetLeafSprite()
        {
            if (sharedLeafSprite != null) return sharedLeafSprite;
            const int w = 48;
            const int h = 24;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                float ny = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (x / (float)(w - 1)) * 2f - 1f;
                    float halfThick = Mathf.Sin(Mathf.Clamp01((nx + 1f) * 0.5f) * Mathf.PI);
                    float edge = halfThick - Mathf.Abs(ny);
                    float a = Mathf.Clamp01(edge * 6f);
                    float vein = Mathf.Abs(ny) < 0.12f ? 1.12f : 1f;
                    tex.SetPixel(x, y, new Color(Mathf.Min(1f, vein), Mathf.Min(1f, vein), 0.92f, a));
                }
            }
            tex.Apply();
            sharedLeafSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
            return sharedLeafSprite;
        }
    }
}
