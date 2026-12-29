using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Cinematic golden-wood Level Intro Ribbon that sweeps smoothly across the top-center of the screen
    /// when a match begins, announcing the stage name and objective for ~2.6s on unscaled time before fading cleanly.
    /// Zero Update() overhead when idle.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UILevelIntroBanner : MonoBehaviour
    {
        private RectTransform bannerRoot;
        private CanvasGroup canvasGroup;
        private TMP_Text titleText;
        private TMP_Text subtitleText;
        private Coroutine playRoutine;

        public static void ShowOnCanvas(Canvas targetCanvas, string title, string subtitle)
        {
            if (targetCanvas == null || string.IsNullOrEmpty(title)) return;
            targetCanvas = targetCanvas.rootCanvas;

            UILevelIntroBanner banner = targetCanvas.GetComponent<UILevelIntroBanner>();
            if (banner == null)
                banner = targetCanvas.gameObject.AddComponent<UILevelIntroBanner>();

            banner.Play(title, subtitle);
        }

        private void EnsureBuilt()
        {
            if (bannerRoot != null) return;

            Sprite cardSp = Resources.Load<Sprite>("UI_Wood/UI_DarkGlassCard");
            Sprite ribbonSp = Resources.Load<Sprite>("UI_Wood/UI_HeaderRibbon");
            Sprite mangoSp = Resources.Load<Sprite>("UI_Wood/Icon_Mango");

            GameObject go = new GameObject("_LevelIntroBanner", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(transform, false);
            go.transform.SetAsLastSibling();
            bannerRoot = go.GetComponent<RectTransform>();
            bannerRoot.anchorMin = bannerRoot.anchorMax = new Vector2(0.5f, 1f);
            bannerRoot.pivot = new Vector2(0.5f, 1f);
            bannerRoot.anchoredPosition = new Vector2(0f, -132f);
            bannerRoot.sizeDelta = new Vector2(760f, 108f);

            canvasGroup = go.GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.blocksRaycasts = false;
            canvasGroup.interactable = false;

            // Dark glass backing strip
            Image bg = go.AddComponent<Image>();
            if (cardSp != null)
            {
                bg.sprite = cardSp;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 1.5f;
                bg.color = new Color(1f, 0.96f, 0.90f, 0.96f);
            }
            else
            {
                bg.color = new Color(0.10f, 0.06f, 0.02f, 0.92f);
            }
            bg.raycastTarget = false;

            // Decorative Header Ribbon Badge overlapping top center
            GameObject ribGo = new GameObject("TopRibbon", typeof(RectTransform), typeof(Image));
            ribGo.transform.SetParent(go.transform, false);
            RectTransform ribRt = ribGo.GetComponent<RectTransform>();
            ribRt.anchorMin = ribRt.anchorMax = new Vector2(0.5f, 1f);
            ribRt.pivot = new Vector2(0.5f, 0.5f);
            ribRt.anchoredPosition = new Vector2(0f, 4f);
            ribRt.sizeDelta = new Vector2(360f, 42f);
            Image ribImg = ribGo.GetComponent<Image>();
            if (ribbonSp != null)
            {
                ribImg.sprite = ribbonSp;
                ribImg.type = Image.Type.Sliced;
                ribImg.pixelsPerUnitMultiplier = 1.6f;
            }
            else
            {
                ribImg.color = new Color(0.86f, 0.55f, 0.12f, 1f);
            }
            ribImg.raycastTarget = false;

            GameObject tagGo = new GameObject("RibbonTag", typeof(RectTransform), typeof(TextMeshProUGUI));
            tagGo.transform.SetParent(ribGo.transform, false);
            Stretch(tagGo);
            TMP_Text tagTxt = tagGo.GetComponent<TextMeshProUGUI>();
            tagTxt.text = "BẮT ĐẦU PHI VỤ!";
            tagTxt.fontSize = 16.5f;
            tagTxt.fontStyle = FontStyles.Bold;
            tagTxt.color = new Color(1f, 0.97f, 0.86f, 1f);
            tagTxt.alignment = TextAlignmentOptions.Center;
            tagTxt.raycastTarget = false;
            AddShadow(tagGo);

            // Left & Right Mango Accents
            if (mangoSp != null)
            {
                CreateSideIcon("MangoL", go.transform, mangoSp, new Vector2(44f, -4f), new Vector2(0f, 0.5f));
                CreateSideIcon("MangoR", go.transform, mangoSp, new Vector2(-44f, -4f), new Vector2(1f, 0.5f));
            }

            // Main Title
            GameObject tGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            tGo.transform.SetParent(go.transform, false);
            RectTransform tRt = tGo.GetComponent<RectTransform>();
            tRt.anchorMin = tRt.anchorMax = new Vector2(0.5f, 0.5f);
            tRt.anchoredPosition = new Vector2(0f, 6f);
            tRt.sizeDelta = new Vector2(600f, 40f);
            titleText = tGo.GetComponent<TextMeshProUGUI>();
            titleText.fontSize = 27f;
            titleText.fontStyle = FontStyles.Bold;
            titleText.color = new Color(1f, 0.88f, 0.36f, 1f);
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.raycastTarget = false;
            AddShadow(tGo);

            // Objective Subtitle
            GameObject sGo = new GameObject("Subtitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            sGo.transform.SetParent(go.transform, false);
            RectTransform sRt = sGo.GetComponent<RectTransform>();
            sRt.anchorMin = sRt.anchorMax = new Vector2(0.5f, 0.5f);
            sRt.anchoredPosition = new Vector2(0f, -26f);
            sRt.sizeDelta = new Vector2(620f, 30f);
            subtitleText = sGo.GetComponent<TextMeshProUGUI>();
            subtitleText.fontSize = 17.5f;
            subtitleText.color = new Color(0.98f, 0.95f, 0.86f, 0.96f);
            subtitleText.alignment = TextAlignmentOptions.Center;
            subtitleText.raycastTarget = false;
            AddShadow(sGo);

            go.SetActive(false);
        }

        private void Play(string title, string subtitle)
        {
            EnsureBuilt();
            if (playRoutine != null)
                StopCoroutine(playRoutine);

            titleText.text = title;
            subtitleText.text = subtitle ?? string.Empty;
            bannerRoot.gameObject.SetActive(true);
            bannerRoot.SetAsLastSibling();
            playRoutine = StartCoroutine(PlayRoutine());
        }

        private IEnumerator PlayRoutine()
        {
            Vector2 restPos = new Vector2(0f, -138f);
            Vector2 startPos = new Vector2(0f, -52f);
            Vector2 exitPos = new Vector2(0f, -94f);

            // 1. Enter with overshoot ease
            const float inDur = 0.40f;
            float t = 0f;
            while (t < inDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / inDur);
                float ease = EaseOutBack(u, 1.35f);
                bannerRoot.anchoredPosition = Vector2.LerpUnclamped(startPos, restPos, ease);
                float sx = Mathf.LerpUnclamped(0.84f, 1f, ease);
                bannerRoot.localScale = new Vector3(sx, 1f, 1f);
                canvasGroup.alpha = Mathf.Clamp01(u * 1.8f);
                yield return null;
            }
            bannerRoot.anchoredPosition = restPos;
            bannerRoot.localScale = Vector3.one;
            canvasGroup.alpha = 1f;

            // 2. Hold cleanly so player reads level name & goal
            yield return new WaitForSecondsRealtime(2.15f);

            // 3. Smooth fade & drift upward
            const float outDur = 0.42f;
            t = 0f;
            while (t < outDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / outDur);
                float ease = u * u * (3f - 2f * u);
                bannerRoot.anchoredPosition = Vector2.Lerp(restPos, exitPos, ease);
                bannerRoot.localScale = Vector3.Lerp(Vector3.one, new Vector3(0.92f, 0.92f, 1f), ease);
                canvasGroup.alpha = 1f - ease;
                yield return null;
            }

            canvasGroup.alpha = 0f;
            bannerRoot.gameObject.SetActive(false);
            playRoutine = null;
        }

        private static void CreateSideIcon(string name, Transform parent, Sprite sp, Vector2 pos, Vector2 anchor)
        {
            GameObject ic = new GameObject(name, typeof(RectTransform), typeof(Image));
            ic.transform.SetParent(parent, false);
            RectTransform rt = ic.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(46f, 46f);
            Image img = ic.GetComponent<Image>();
            img.sprite = sp;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private static void Stretch(GameObject go)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        private static void AddShadow(GameObject go)
        {
            Shadow sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.08f, 0.03f, 0.01f, 0.92f);
            sh.effectDistance = new Vector2(0f, -1.8f);
        }

        private static float EaseOutBack(float t, float ov)
        {
            float c3 = ov + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + ov * u * u;
        }
    }
}
