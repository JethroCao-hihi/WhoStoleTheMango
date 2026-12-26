using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Canvas-native 2D Victory Celebration VFX:
    /// - Confetti & golden mango-petal twin fountain burst (unscaled time, self-cleaning).
    /// - Sequential 1-3 Golden Star pop-in animation for Victory modals.
    /// </summary>
    public static class UIVictoryCelebration
    {
        private static Sprite sharedConfettiSprite;
        private static Sprite sharedMangoSprite;

        private static readonly Color[] OrchardPalette =
        {
            new Color(1.00f, 0.84f, 0.16f, 1f), // Mango Gold
            new Color(1.00f, 0.54f, 0.12f, 1f), // Ripe Orange
            new Color(0.42f, 0.84f, 0.24f, 1f), // Leaf Green
            new Color(1.00f, 0.96f, 0.78f, 1f), // Warm Cream
            new Color(0.96f, 0.34f, 0.26f, 1f)  // Festive Red
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            sharedConfettiSprite = null;
            sharedMangoSprite = null;
        }

        public static void PlayConfetti(Transform anyUiTransform, int count = 46)
        {
            if (anyUiTransform == null) return;
            Canvas canvas = anyUiTransform.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            RectTransform rootRect = canvas.rootCanvas.transform as RectTransform;
            if (rootRect == null) return;

            GameObject host = new GameObject("[UIVictoryConfetti]", typeof(RectTransform));
            host.transform.SetParent(rootRect, false);
            host.transform.SetAsLastSibling();
            RectTransform rt = host.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            ConfettiRunner runner = host.AddComponent<ConfettiRunner>();
            runner.Launch(count, GetConfettiSprite(), GetMangoSprite());
        }

        public static IEnumerator AnimateStarsRoutine(Image[] stars, int earnedCount)
        {
            if (stars == null || stars.Length == 0) yield break;

            Color earnedColor = new Color(1f, 0.86f, 0.18f, 1f);
            Color dimmedColor = new Color(0.42f, 0.30f, 0.18f, 0.42f);

            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null) continue;
                stars[i].color = dimmedColor;
                stars[i].rectTransform.localScale = Vector3.one * 0.75f;
                stars[i].rectTransform.localRotation = Quaternion.identity;
            }

            yield return new WaitForSecondsRealtime(0.22f);

            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null) continue;
                bool earned = i < earnedCount;
                if (!earned) continue;

                stars[i].color = earnedColor;
                UIAudioPlayer.PlayGlobal(i == earnedCount - 1 ? UISoundType.Confirm : UISoundType.Hover);

                float dur = 0.28f;
                float elapsed = 0f;
                while (elapsed < dur)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float u = Mathf.Clamp01(elapsed / dur);
                    float sc = EaseOutBack(u, 2.2f);
                    stars[i].rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(0.2f, 1.08f, sc);
                    stars[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI) * 16f);
                    yield return null;
                }

                stars[i].rectTransform.localScale = Vector3.one;
                stars[i].rectTransform.localRotation = Quaternion.identity;
                yield return new WaitForSecondsRealtime(0.08f);
            }
        }

        private static Sprite GetConfettiSprite()
        {
            if (sharedConfettiSprite != null) return sharedConfettiSprite;
            Texture2D tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    bool edge = x == 0 || x == 15 || y == 0 || y == 15;
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, edge ? 0.55f : 1f));
                }
            }
            tex.Apply();
            sharedConfettiSprite = Sprite.Create(tex, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f));
            return sharedConfettiSprite;
        }

        private static Sprite GetMangoSprite()
        {
            if (sharedMangoSprite == null)
                sharedMangoSprite = Resources.Load<Sprite>("UI_Wood/Icon_Mango");
            return sharedMangoSprite;
        }

        private static float EaseOutBack(float t, float ov)
        {
            float c3 = ov + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + ov * u * u;
        }

        private sealed class ConfettiRunner : MonoBehaviour
        {
            private struct Piece
            {
                public RectTransform rt;
                public Image img;
                public Vector2 pos;
                public Vector2 vel;
                public float rotZ;
                public float spinSpeed;
                public float flutterPhase;
                public float delay;
                public Color color;
            }

            public void Launch(int count, Sprite ribbonSprite, Sprite mangoSprite)
            {
                StartCoroutine(RunRoutine(count, ribbonSprite, mangoSprite));
            }

            private IEnumerator RunRoutine(int count, Sprite ribbonSprite, Sprite mangoSprite)
            {
                RectTransform hostRt = transform as RectTransform;
                float w = hostRt != null && hostRt.rect.width > 100f ? hostRt.rect.width : 1920f;
                float h = hostRt != null && hostRt.rect.height > 100f ? hostRt.rect.height : 1080f;

                Piece[] pieces = new Piece[count];
                for (int i = 0; i < count; i++)
                {
                    bool fromLeft = (i % 2 == 0);
                    bool isMango = mangoSprite != null && (i % 7 == 0);

                    GameObject g = new GameObject("P", typeof(RectTransform), typeof(Image));
                    g.transform.SetParent(transform, false);
                    RectTransform rt = g.GetComponent<RectTransform>();
                    rt.sizeDelta = isMango
                        ? new Vector2(34f, 34f)
                        : new Vector2(Random.Range(12f, 22f), Random.Range(22f, 36f));

                    Image img = g.GetComponent<Image>();
                    img.sprite = isMango ? mangoSprite : ribbonSprite;
                    img.preserveAspect = isMango;
                    img.raycastTarget = false;

                    Color col = isMango ? Color.white : OrchardPalette[i % OrchardPalette.Length];
                    img.color = new Color(col.r, col.g, col.b, 0f);

                    Vector2 startPos = new Vector2(
                        fromLeft ? -w * 0.36f : w * 0.36f,
                        -h * 0.34f + Random.Range(-40f, 100f));

                    float vx = (fromLeft ? 1f : -1f) * Random.Range(180f, 680f);
                    float vy = Random.Range(740f, 1240f);

                    pieces[i] = new Piece
                    {
                        rt = rt,
                        img = img,
                        pos = startPos,
                        vel = new Vector2(vx, vy),
                        rotZ = Random.Range(0f, 360f),
                        spinSpeed = Random.Range(-320f, 320f),
                        flutterPhase = Random.Range(0f, 6.28f),
                        delay = Random.Range(0f, 0.52f),
                        color = col
                    };
                    rt.anchoredPosition = startPos;
                }

                float totalDur = 3.25f;
                float elapsed = 0f;
                while (elapsed < totalDur)
                {
                    float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    elapsed += dt;

                    for (int i = 0; i < count; i++)
                    {
                        if (pieces[i].rt == null) continue;
                        float localT = elapsed - pieces[i].delay;
                        if (localT < 0f) continue;

                        pieces[i].vel.y -= 860f * dt;
                        pieces[i].vel.x *= (1f - 1.05f * dt);
                        float flutter = Mathf.Sin(localT * 6.5f + pieces[i].flutterPhase) * 80f;
                        pieces[i].pos += (pieces[i].vel + new Vector2(flutter, 0f)) * dt;
                        pieces[i].rotZ += pieces[i].spinSpeed * dt;

                        pieces[i].rt.anchoredPosition = pieces[i].pos;
                        pieces[i].rt.localRotation = Quaternion.Euler(0f, 0f, pieces[i].rotZ);
                        float flipX = Mathf.Cos(localT * 7.5f + pieces[i].flutterPhase);
                        pieces[i].rt.localScale = new Vector3(Mathf.Lerp(0.35f, 1f, Mathf.Abs(flipX)), 1f, 1f);

                        float fadeOut = 1f - Mathf.Clamp01((localT - 1.95f) / 0.85f);
                        Color c = pieces[i].color;
                        c.a = fadeOut;
                        pieces[i].img.color = c;
                    }

                    yield return null;
                }

                Destroy(gameObject);
            }
        }
    }
}
