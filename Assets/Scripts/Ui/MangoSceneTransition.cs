using System.Collections;
using System.Text.RegularExpressions;
using MangoHeist.UI.Mobile;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Illustrated Orchard Loading Screen &amp; Scene Transition (DontDestroyOnLoad):
    /// - Uses Expand CanvasScaler + SafeAreaFitter for crisp display across PC, Ultrawide, and Mobile notches.
    /// - Displays blurred Twilight Orchard art, spinning golden sunburst, bouncing mango emblem,
    ///   real AsyncOperation progress bar, dynamic Vietnamese destination header, and PC/Mobile-aware tips.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MangoSceneTransition : MonoBehaviour
    {
        private static readonly string[] PcOrchardTips =
        {
            "Mẹo PC: Giữ [C / Ctrl] để cúi người đi lén, giảm tiếng bước chân trước Chủ Vườn!",
            "Mẹo PC: Bấm [F] để núp vào bụi cây khi thấy luồng đèn chòi canh quét gần!",
            "Mẹo PC: Trèo lên cây [V] giúp quan sát toàn vườn và né chó tuần tra cực hiệu quả!",
            "Mẹo PC: Nhấn [F1] trong trận Online hoặc [Esc] ở Offline để đổi nhanh PC ↔ Mobile!",
            "Mẹo PC: Thẻ TỐC ĐỘ hoặc THỂ LỰC+ cực lợi hại ở các màn có nhiều chó tuần tra!"
        };

        private static readonly string[] MobileOrchardTips =
        {
            "Mẹo Mobile: Kéo trong vòng Joystick để đi chậm; vuốt thẳng lên Icon Chạy Nhanh để khóa Tự Chạy!",
            "Mẹo Mobile: Chạm và vuốt vùng trống nửa phải màn hình để xoay góc nhìn quan sát Chủ Vườn!",
            "Mẹo Mobile: Vào Cài đặt bất cứ lúc nào để chọn Joystick Cố định/Linh hoạt và chỉnh độ nhạy Camera!",
            "Mẹo Mobile: Chạm nút CÚI một lần để khóa đi lén — di chuyển bình thường sẽ không tự đứng dậy!",
            "Mẹo Mobile: Bấm nút NÚP BỤI hoặc LEO CÂY ngay khi đèn chòi canh quét qua để ẩn thân an toàn!"
        };

        private static MangoSceneTransition instance;

        private CanvasGroup curtainGroup;
        private RectTransform bgArtRect;
        private RectTransform sunburstRect;
        private RectTransform mangoEmblem;
        private TMP_Text headingText;
        private TMP_Text percentText;
        private TMP_Text tipText;
        private Image progressFillImage;
        private bool isTransitioning;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => instance = null;

        public static void LoadScene(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName)) return;
            MangoSceneTransition mgr = EnsureInstance();
            if (mgr.isTransitioning) return;
            mgr.StartCoroutine(mgr.TransitionRoutine(sceneName));
        }

        private static MangoSceneTransition EnsureInstance()
        {
            if (instance != null) return instance;
            GameObject go = new GameObject("[MangoSceneTransition]");
            instance = go.AddComponent<MangoSceneTransition>();
            DontDestroyOnLoad(go);
            instance.BuildOverlayUI();
            return instance;
        }

        private void BuildOverlayUI()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            gameObject.AddComponent<UIAdaptiveCanvasScaler>();

            curtainGroup = gameObject.AddComponent<CanvasGroup>();
            curtainGroup.alpha = 0f;
            curtainGroup.blocksRaycasts = false;

            Sprite bgArt = Resources.Load<Sprite>("UI_Wood/LoginBG_TwilightOrchard")
                        ?? Resources.Load<Sprite>("UI_Wood/LoginBG_CleanOrchard");
            Sprite sunburstSp = Resources.Load<Sprite>("UI_Wood/UI_SunburstGlow");
            Sprite mangoSp = Resources.Load<Sprite>("UI_Wood/Icon_Mango");
            Sprite cardSp = Resources.Load<Sprite>("UI_Wood/UI_DarkGlassCard");
            Sprite inputSp = Resources.Load<Sprite>("UI_Wood/UI_DarkGlassInput");
            Sprite barFillSp = Resources.Load<Sprite>("UI_Wood/UI_BarFill");
            Sprite branchSp = Resources.Load<Sprite>("UI_Wood/UI_MangoCornerBranch");

            // 1. Solid Warm Espresso Base
            GameObject solidBg = CreateUi("SolidBackdrop", transform);
            Stretch(solidBg);
            Image solidImg = solidBg.AddComponent<Image>();
            solidImg.color = new Color(0.09f, 0.05f, 0.02f, 1f);
            solidImg.raycastTarget = true;

            // 2. Illustrated Twilight Orchard Art (aspect-enveloped, soft dark tint)
            if (bgArt != null)
            {
                GameObject artGo = CreateUi("OrchardArtwork", transform);
                Stretch(artGo);
                bgArtRect = artGo.GetComponent<RectTransform>();
                Image artImg = artGo.AddComponent<Image>();
                artImg.sprite = bgArt;
                artImg.color = new Color(0.42f, 0.34f, 0.28f, 0.72f);
                artImg.raycastTarget = false;
                AspectRatioFitter arf = artGo.AddComponent<AspectRatioFitter>();
                arf.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                arf.aspectRatio = bgArt.rect.height > 0f ? bgArt.rect.width / bgArt.rect.height : 16f / 9f;
            }

            // 3. Warm Atmospheric Scrim Overlay
            GameObject scrimGo = CreateUi("WarmScrim", transform);
            Stretch(scrimGo);
            Image scrimImg = scrimGo.AddComponent<Image>();
            scrimImg.color = new Color(0.06f, 0.035f, 0.015f, 0.56f);
            scrimImg.raycastTarget = false;

            // 4. SafeArea Content Root
            GameObject safeRoot = CreateUi("SafeAreaRoot", transform);
            Stretch(safeRoot);
            safeRoot.AddComponent<SafeAreaFitter>();

            // 5. Center Spinning Sunburst + Bouncing Golden Mango Emblem
            if (sunburstSp != null)
            {
                GameObject sunGo = CreateUi("SunburstGlow", safeRoot.transform);
                sunburstRect = sunGo.GetComponent<RectTransform>();
                sunburstRect.anchoredPosition = new Vector2(0f, 128f);
                sunburstRect.sizeDelta = new Vector2(400f, 400f);
                Image sunImg = sunGo.AddComponent<Image>();
                sunImg.sprite = sunburstSp;
                sunImg.color = new Color(1f, 0.86f, 0.34f, 0.42f);
                sunImg.preserveAspect = true;
                sunImg.raycastTarget = false;
            }

            GameObject emblemGo = CreateUi("MangoEmblem", safeRoot.transform);
            mangoEmblem = emblemGo.GetComponent<RectTransform>();
            mangoEmblem.anchoredPosition = new Vector2(0f, 128f);
            mangoEmblem.sizeDelta = new Vector2(158f, 158f);
            Image emblemImg = emblemGo.AddComponent<Image>();
            emblemImg.sprite = mangoSp;
            emblemImg.preserveAspect = true;
            emblemImg.raycastTarget = false;

            // 6. Destination Header Title
            GameObject loadGo = CreateUi("LoadingHeading", safeRoot.transform);
            RectTransform rtLoad = loadGo.GetComponent<RectTransform>();
            rtLoad.anchoredPosition = new Vector2(0f, 4f);
            rtLoad.sizeDelta = new Vector2(920f, 54f);
            headingText = loadGo.AddComponent<TextMeshProUGUI>();
            headingText.text = "ĐANG MỞ VƯỜN XOÀI...";
            headingText.fontSize = 32f;
            headingText.fontStyle = FontStyles.Bold;
            headingText.color = new Color(1f, 0.88f, 0.38f, 1f);
            headingText.alignment = TextAlignmentOptions.Center;
            headingText.raycastTarget = false;
            AddShadow(loadGo);

            // 7. Illustrated Progress Bar Track + Fill + Percent
            GameObject barBg = CreateUi("ProgressBarTrack", safeRoot.transform);
            RectTransform barRt = barBg.GetComponent<RectTransform>();
            barRt.anchoredPosition = new Vector2(0f, -66f);
            barRt.sizeDelta = new Vector2(720f, 34f);
            Image barBgImg = barBg.AddComponent<Image>();
            if (inputSp != null)
            {
                barBgImg.sprite = inputSp;
                barBgImg.type = Image.Type.Sliced;
                barBgImg.pixelsPerUnitMultiplier = 1.8f;
                barBgImg.color = new Color(1f, 0.96f, 0.88f, 0.95f);
            }
            else
            {
                barBgImg.color = new Color(0.14f, 0.08f, 0.04f, 0.92f);
            }
            barBgImg.raycastTarget = false;

            GameObject fillGo = CreateUi("ProgressFill", barBg.transform);
            Stretch(fillGo, 6f, 5f, -6f, -5f);
            progressFillImage = fillGo.AddComponent<Image>();
            progressFillImage.sprite = barFillSp;
            progressFillImage.type = Image.Type.Filled;
            progressFillImage.fillMethod = Image.FillMethod.Horizontal;
            progressFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            progressFillImage.fillAmount = 0f;
            progressFillImage.color = new Color(0.98f, 0.78f, 0.22f, 1f);
            progressFillImage.raycastTarget = false;

            GameObject pctGo = CreateUi("PercentText", barBg.transform);
            Stretch(pctGo);
            percentText = pctGo.AddComponent<TextMeshProUGUI>();
            percentText.text = "0%";
            percentText.fontSize = 16.5f;
            percentText.fontStyle = FontStyles.Bold;
            percentText.color = new Color(1f, 0.98f, 0.92f, 1f);
            percentText.alignment = TextAlignmentOptions.Center;
            percentText.raycastTarget = false;
            AddShadow(pctGo);

            // 8. Dark Wood Glass Tip Card at Bottom-Center
            GameObject tipCard = CreateUi("TipCard", safeRoot.transform);
            RectTransform tcRt = tipCard.GetComponent<RectTransform>();
            tcRt.anchorMin = tcRt.anchorMax = new Vector2(0.5f, 0f);
            tcRt.pivot = new Vector2(0.5f, 0f);
            tcRt.anchoredPosition = new Vector2(0f, 58f);
            tcRt.sizeDelta = new Vector2(960f, 92f);
            Image tcImg = tipCard.AddComponent<Image>();
            if (cardSp != null)
            {
                tcImg.sprite = cardSp;
                tcImg.type = Image.Type.Sliced;
                tcImg.pixelsPerUnitMultiplier = 1.5f;
                tcImg.color = new Color(1f, 0.97f, 0.92f, 0.94f);
            }
            else
            {
                tcImg.color = new Color(0.12f, 0.07f, 0.03f, 0.88f);
            }
            tcImg.raycastTarget = false;

            if (branchSp != null)
            {
                GameObject brGo = CreateUi("BranchAccent", tipCard.transform);
                RectTransform brRt = brGo.GetComponent<RectTransform>();
                brRt.anchorMin = brRt.anchorMax = new Vector2(1f, 1f);
                brRt.pivot = new Vector2(0.7f, 0.7f);
                brRt.anchoredPosition = new Vector2(10f, 10f);
                brRt.sizeDelta = new Vector2(88f, 88f);
                Image brImg = brGo.AddComponent<Image>();
                brImg.sprite = branchSp;
                brImg.preserveAspect = true;
                brImg.raycastTarget = false;
            }

            GameObject tipGo = CreateUi("TipText", tipCard.transform);
            Stretch(tipGo, 36f, 12f, -36f, -12f);
            tipText = tipGo.AddComponent<TextMeshProUGUI>();
            tipText.fontSize = 20.5f;
            tipText.color = new Color(1f, 0.95f, 0.82f, 0.98f);
            tipText.alignment = TextAlignmentOptions.Center;
            tipText.textWrappingMode = TextWrappingModes.Normal;
            tipText.raycastTarget = false;
            AddShadow(tipGo);
        }

        private IEnumerator TransitionRoutine(string sceneName)
        {
            isTransitioning = true;
            Time.timeScale = 1f;
            curtainGroup.blocksRaycasts = true;

            if (headingText != null)
                headingText.text = FormatDestinationHeading(sceneName);

            if (tipText != null)
            {
                string[] pool = UIControlModeSettings.IsMobileMode ? MobileOrchardTips : PcOrchardTips;
                tipText.text = pool[Random.Range(0, pool.Length)];
            }

            SetProgressVisual(0f);

            // 1. Smoothly fade curtain in + pop mango emblem
            const float closeDur = 0.28f;
            float t = 0f;
            while (t < closeDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / closeDur);
                curtainGroup.alpha = u * u * (3f - 2f * u);
                AnimateEmblem(u, isOpening: false);
                SetProgressVisual(Mathf.Lerp(0f, 0.14f, u));
                yield return null;
            }
            curtainGroup.alpha = 1f;

            // 2. Load target scene asynchronously with smooth progress fill
            float displayedProgress = 0.14f;
            if (Application.CanStreamedLevelBeLoaded(sceneName))
            {
                AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
                if (op != null)
                {
                    while (!op.isDone)
                    {
                        float realProgress = Mathf.Clamp01(op.progress / 0.9f);
                        float target = Mathf.Lerp(0.14f, 0.96f, realProgress);
                        displayedProgress = Mathf.MoveTowards(displayedProgress, target, Time.unscaledDeltaTime * 2.4f);
                        SetProgressVisual(displayedProgress);
                        AnimateEmblem(1f, isOpening: false);
                        yield return null;
                    }
                }
            }
            else
            {
                Debug.LogWarning($"[MangoSceneTransition] Scene '{sceneName}' is not in Build Settings.");
            }

            // Smooth quick ramp to 100% so bar finishes crisply as scene settles
            const float finishDur = 0.18f;
            t = 0f;
            float startP = displayedProgress;
            while (t < finishDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / finishDur);
                SetProgressVisual(Mathf.Lerp(startP, 1f, u));
                AnimateEmblem(1f, isOpening: false);
                yield return null;
            }
            SetProgressVisual(1f);

            // 3. Fade curtain out cleanly
            const float openDur = 0.34f;
            t = 0f;
            while (t < openDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / openDur);
                curtainGroup.alpha = 1f - (u * u * (3f - 2f * u));
                AnimateEmblem(u, isOpening: true);
                yield return null;
            }

            curtainGroup.alpha = 0f;
            curtainGroup.blocksRaycasts = false;
            isTransitioning = false;
        }

        private void AnimateEmblem(float u, bool isOpening)
        {
            float now = Time.unscaledTime;
            if (sunburstRect != null)
                sunburstRect.localRotation = Quaternion.Euler(0f, 0f, -now * 26f);

            if (mangoEmblem != null)
            {
                if (!isOpening)
                {
                    float pop = u < 1f ? EaseOutBack(u, 1.55f) : (1f + Mathf.Sin(now * 5.2f) * 0.045f);
                    mangoEmblem.localScale = new Vector3(pop, pop, 1f);
                    mangoEmblem.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 6.5f) * 10f);
                }
                else
                {
                    float sc = Mathf.Lerp(1f, 0.72f, u);
                    mangoEmblem.localScale = new Vector3(sc, sc, 1f);
                }
            }
        }

        private void SetProgressVisual(float progress01)
        {
            float p = Mathf.Clamp01(progress01);
            if (progressFillImage != null)
            {
                progressFillImage.fillAmount = p;
                progressFillImage.color = Color.Lerp(
                    new Color(0.98f, 0.74f, 0.20f, 1f),
                    new Color(0.42f, 0.90f, 0.38f, 1f),
                    p * p);
            }
            if (percentText != null)
                percentText.text = $"{Mathf.RoundToInt(p * 100f)}%";
        }

        private static string FormatDestinationHeading(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
                return "ĐANG MỞ VƯỜN XOÀI...";

            Match m = Regex.Match(sceneName, @"Level\s*(\d+)", RegexOptions.IgnoreCase);
            if (m.Success)
                return $"ĐANG VÀO MÀN {m.Groups[1].Value} — CHIẾN DỊCH VƯỜN XOÀI...";

            string lower = sceneName.ToLowerInvariant();
            if (lower.Contains("menu")) return "ĐANG VỀ MENU CHÍNH...";
            if (lower.Contains("lobby")) return "ĐANG MỞ PHÒNG CHỜ ONLINE...";
            if (lower.Contains("game")) return "ĐANG VÀO TRẬN ĐẤU ONLINE...";
            if (lower.Contains("login")) return "ĐANG MỞ MÀN HÌNH ĐĂNG NHẬP...";
            return "ĐANG MỞ VƯỜN XOÀI...";
        }

        private static GameObject CreateUi(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(GameObject go, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(r, t);
        }

        private static void AddShadow(GameObject go)
        {
            Shadow sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.08f, 0.03f, 0.01f, 0.92f);
            sh.effectDistance = new Vector2(0f, -2f);
        }

        private static float EaseOutBack(float t, float ov)
        {
            float c3 = ov + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + ov * u * u;
        }
    }
}
