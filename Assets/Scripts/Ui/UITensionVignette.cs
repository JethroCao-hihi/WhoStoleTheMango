using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// WCAG-safe screen-edge tension vignette driven purely by HUD state (zero gameplay mutation):
    /// - Low Stamina (&lt; 22%) or Exhausted: gentle warm amber-crimson breathing vignette (~1.3 Hz).
    /// - Low Health / Downed / Captured: deeper crimson heartbeat edge glow (~1.8 Hz, always &lt; 3 Hz WCAG limit).
    /// Automatically creates a soft procedural radial vignette texture if none is assigned.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UITensionVignette : MonoBehaviour
    {
        [SerializeField] private Image vignetteImage;
        [SerializeField] private Color staminaLowColor = new Color(0.75f, 0.26f, 0.08f, 1f);
        [SerializeField] private Color dangerColor = new Color(0.84f, 0.08f, 0.08f, 1f);
        [SerializeField, Range(0.1f, 0.65f)] private float maxAlpha = 0.46f;

        private float targetIntensity;
        private Color targetColor;
        private float pulseFrequency = 1.4f;
        private float currentAlpha;

        private static Texture2D sharedRadialTex;
        private static Sprite sharedRadialSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            sharedRadialTex = null;
            sharedRadialSprite = null;
        }

        public static UITensionVignette GetOrAdd(Canvas targetCanvas)
        {
            if (targetCanvas == null) return null;
            UITensionVignette existing = targetCanvas.GetComponentInChildren<UITensionVignette>(true);
            if (existing != null) return existing;

            GameObject go = new GameObject("_TensionVignetteOverlay", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(targetCanvas.transform, false);
            go.transform.SetAsFirstSibling(); // Behind all HUD cards & modals!
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.color = new Color(0f, 0f, 0f, 0f);

            UITensionVignette v = go.AddComponent<UITensionVignette>();
            v.vignetteImage = img;
            v.EnsureSprite();
            return v;
        }

        private void Awake()
        {
            if (vignetteImage == null)
                vignetteImage = GetComponent<Image>();
            EnsureSprite();
            if (vignetteImage != null)
            {
                vignetteImage.raycastTarget = false;
                vignetteImage.color = new Color(dangerColor.r, dangerColor.g, dangerColor.b, 0f);
            }
        }

        public void SetVitalState(float staminaNorm, bool exhausted, float healthNorm, bool isDownedOrDanger)
        {
            if (isDownedOrDanger || healthNorm <= 0.34f)
            {
                float hpFactor = isDownedOrDanger ? 1f : Mathf.InverseLerp(0.34f, 0.05f, healthNorm);
                targetIntensity = Mathf.Lerp(0.45f, 1f, hpFactor);
                targetColor = dangerColor;
                pulseFrequency = isDownedOrDanger ? 1.85f : 1.55f;
            }
            else if (exhausted || staminaNorm < 0.22f)
            {
                float stFactor = exhausted ? 0.85f : Mathf.InverseLerp(0.22f, 0.02f, staminaNorm);
                targetIntensity = stFactor * 0.65f;
                targetColor = staminaLowColor;
                pulseFrequency = 1.25f;
            }
            else
            {
                targetIntensity = 0f;
            }
        }

        public void ClearImmediate()
        {
            targetIntensity = 0f;
            currentAlpha = 0f;
            if (vignetteImage != null)
                vignetteImage.color = new Color(dangerColor.r, dangerColor.g, dangerColor.b, 0f);
        }

        private void Update()
        {
            if (vignetteImage == null) return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            float goalAlpha = 0f;
            if (targetIntensity > 0.001f)
            {
                // Smooth rhythmic heartbeat wave strictly under 2 Hz (safe per WCAG 2.3.1)
                float wave = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * pulseFrequency * Mathf.PI * 2f);
                goalAlpha = targetIntensity * maxAlpha * wave;
            }

            if (Mathf.Abs(currentAlpha - goalAlpha) < 0.001f && goalAlpha <= 0.001f)
                return;

            currentAlpha = Mathf.MoveTowards(currentAlpha, goalAlpha, dt * (goalAlpha > currentAlpha ? 2.4f : 1.6f));
            vignetteImage.color = new Color(targetColor.r, targetColor.g, targetColor.b, currentAlpha);
        }

        private void EnsureSprite()
        {
            if (vignetteImage == null || vignetteImage.sprite != null)
                return;

            if (sharedRadialSprite == null)
            {
                const int size = 128;
                sharedRadialTex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
                sharedRadialTex.wrapMode = TextureWrapMode.Clamp;
                sharedRadialTex.filterMode = FilterMode.Bilinear;

                Color[] pixels = new Color[size * size];
                float half = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    float ny = (y - half) / half;
                    for (int x = 0; x < size; x++)
                    {
                        float nx = (x - half) / half;
                        // Elliptical distance from center: completely transparent middle, soft ramp near border
                        float dist = Mathf.Sqrt(nx * nx + ny * ny);
                        float edge = Mathf.InverseLerp(0.56f, 1.18f, dist);
                        float alpha = edge * edge * (3f - 2f * edge);
                        pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                    }
                }
                sharedRadialTex.SetPixels(pixels);
                sharedRadialTex.Apply(false, true);
                sharedRadialSprite = Sprite.Create(sharedRadialTex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            }

            vignetteImage.sprite = sharedRadialSprite;
            vignetteImage.type = Image.Type.Simple;
        }
    }
}
