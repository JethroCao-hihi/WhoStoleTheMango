using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Cartoon Mango Transition Curtain (DontDestroyOnLoad) that eliminates abrupt Unity scene cuts.
    /// Smoothly closes a warm espresso curtain with a popping golden mango emblem & playful orchard tip,
    /// loads the target scene asynchronously, then opens smoothly using unscaled time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MangoSceneTransition : MonoBehaviour
    {
        private static readonly string[] OrchardTips =
        {
            "Mẹo: Cúi người [C / Ctrl] giúp giảm tiếng bước chân trước mặt Chủ Vườn!",
            "Mẹo: Núp vào bụi cây [F] để ẩn thân khi bị đèn chòi canh quét tới!",
            "Mẹo: Đừng tham hái đầy túi xoài khi Chủ Vườn đang đứng ngay gần đó!",
            "Mẹo: Trèo lên cây [V] vừa tránh chó canh vừa quan sát được toàn khu vườn!",
            "Mẹo: Chọn thẻ TỐC ĐỘ hoặc THỂ LỰC+ rất hiệu quả ở các màn có nhiều chó tuần tra!"
        };

        private static MangoSceneTransition instance;

        private CanvasGroup curtainGroup;
        private RectTransform mangoEmblem;
        private TMP_Text tipText;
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
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            curtainGroup = gameObject.AddComponent<CanvasGroup>();
            curtainGroup.alpha = 0f;
            curtainGroup.blocksRaycasts = false;

            // Warm dark espresso backdrop
            GameObject bgGo = new GameObject("CurtainBG", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(transform, false);
            RectTransform rtBg = bgGo.GetComponent<RectTransform>();
            rtBg.anchorMin = Vector2.zero; rtBg.anchorMax = Vector2.one;
            rtBg.offsetMin = Vector2.zero; rtBg.offsetMax = Vector2.zero;
            Image bgImg = bgGo.GetComponent<Image>();
            bgImg.color = new Color(0.11f, 0.06f, 0.02f, 1f);

            // Center popping golden Mango emblem
            GameObject emblemGo = new GameObject("MangoEmblem", typeof(RectTransform), typeof(Image));
            emblemGo.transform.SetParent(transform, false);
            mangoEmblem = emblemGo.GetComponent<RectTransform>();
            mangoEmblem.anchoredPosition = new Vector2(0f, 52f);
            mangoEmblem.sizeDelta = new Vector2(150f, 150f);
            Image emblemImg = emblemGo.GetComponent<Image>();
            emblemImg.sprite = Resources.Load<Sprite>("UI_Wood/Icon_Mango");
            emblemImg.preserveAspect = true;
            emblemImg.raycastTarget = false;

            // Subtle loading heading
            GameObject loadGo = new GameObject("LoadingHeading", typeof(RectTransform), typeof(TextMeshProUGUI));
            loadGo.transform.SetParent(transform, false);
            RectTransform rtLoad = loadGo.GetComponent<RectTransform>();
            rtLoad.anchoredPosition = new Vector2(0f, -44f);
            rtLoad.sizeDelta = new Vector2(560f, 44f);
            TMP_Text loadTxt = loadGo.GetComponent<TextMeshProUGUI>();
            loadTxt.text = "<b>ĐANG MỞ VƯỜN XOÀI...</b>";
            loadTxt.fontSize = 26f;
            loadTxt.color = new Color(1f, 0.84f, 0.32f, 1f);
            loadTxt.alignment = TextAlignmentOptions.Center;
            loadTxt.raycastTarget = false;

            // Playful orchard tip text
            GameObject tipGo = new GameObject("TipText", typeof(RectTransform), typeof(TextMeshProUGUI));
            tipGo.transform.SetParent(transform, false);
            RectTransform rtTip = tipGo.GetComponent<RectTransform>();
            rtTip.anchoredPosition = new Vector2(0f, -104f);
            rtTip.sizeDelta = new Vector2(1060f, 64f);
            tipText = tipGo.GetComponent<TextMeshProUGUI>();
            tipText.fontSize = 22f;
            tipText.color = new Color(1f, 0.94f, 0.78f, 0.95f);
            tipText.alignment = TextAlignmentOptions.Center;
            tipText.raycastTarget = false;
        }

        private IEnumerator TransitionRoutine(string sceneName)
        {
            isTransitioning = true;
            Time.timeScale = 1f;
            curtainGroup.blocksRaycasts = true;

            if (tipText != null)
                tipText.text = OrchardTips[Random.Range(0, OrchardTips.Length)];

            // 1. Close curtain + pop mango emblem
            float closeDur = 0.32f;
            float t = 0f;
            while (t < closeDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / closeDur);
                curtainGroup.alpha = u * u * (3f - 2f * u);
                if (mangoEmblem != null)
                {
                    float sc = EaseOutBack(u, 1.6f);
                    mangoEmblem.localScale = Vector3.one * sc;
                    mangoEmblem.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI * 2f) * 12f);
                }
                yield return null;
            }
            curtainGroup.alpha = 1f;

            // 2. Load target scene asynchronously
            if (Application.CanStreamedLevelBeLoaded(sceneName))
            {
                AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
                if (op != null)
                {
                    while (!op.isDone)
                    {
                        if (mangoEmblem != null)
                            mangoEmblem.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 8f) * 14f);
                        yield return null;
                    }
                }
            }
            else
            {
                Debug.LogWarning($"[MangoSceneTransition] Scene '{sceneName}' is not in Build Settings.");
            }

            // Brief breath so the new scene finishes its first layout frame
            yield return new WaitForSecondsRealtime(0.12f);

            // 3. Open curtain smoothly
            float openDur = 0.36f;
            t = 0f;
            while (t < openDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / openDur);
                curtainGroup.alpha = 1f - (u * u * (3f - 2f * u));
                if (mangoEmblem != null)
                    mangoEmblem.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 0.65f, u);
                yield return null;
            }

            curtainGroup.alpha = 0f;
            curtainGroup.blocksRaycasts = false;
            isTransitioning = false;
        }

        private static float EaseOutBack(float t, float ov)
        {
            float c3 = ov + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + ov * u * u;
        }
    }
}
