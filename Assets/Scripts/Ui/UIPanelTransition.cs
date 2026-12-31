using System;
using System.Collections;
using UnityEngine;

namespace MangoHeist.UI
{
    /// <summary>
    /// Smooth CanvasGroup fade + slide + scale transition for Menu panels and modal popups.
    /// Uses Time.unscaledDeltaTime so transitions stay buttery smooth even when Time.timeScale == 0.
    /// Zero Update() polling.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class UIPanelTransition : MonoBehaviour
    {
        [Header("Shared Config (Optional)")]
        [SerializeField] private UIPanelTransitionConfig config;

        [Header("Focus & Audio")]
        [SerializeField] private GameObject defaultSelectedObject;
        [SerializeField] private bool playPopupSounds = true;

        [Header("Fallback Tuning")]
        [SerializeField] private float showDuration = 0.22f;
        [SerializeField] private float hideDuration = 0.16f;
        [SerializeField] private float hiddenScale = 0.92f;
        [SerializeField] private float showOvershoot = 1.15f;
        [SerializeField] private Vector2 slideOffset = new Vector2(0f, -28f);

        private CanvasGroup canvasGroup;
        private RectTransform rectTransform;
        private Vector2 restAnchoredPosition;
        private Vector3 restScale = Vector3.one;
        private bool layoutCached;
        private Coroutine transitionRoutine;

        public GameObject DefaultSelectedObject
        {
            get => defaultSelectedObject;
            set => defaultSelectedObject = value;
        }

        public bool IsVisible { get; private set; }

        private float ShowDuration => config != null ? config.showDuration : showDuration;
        private float HideDuration => config != null ? config.hideDuration : hideDuration;
        private float HiddenScale => config != null ? config.hiddenScale : hiddenScale;
        private float ShowOvershoot => config != null ? config.showOvershoot : showOvershoot;
        private Vector2 SlideOffset => config != null ? config.slideOffset : slideOffset;

        private void Awake()
        {
            CacheComponents();
        }

        public void Configure(UIPanelTransitionConfig sharedConfig, GameObject defaultSelected = null, bool withPopupSounds = true)
        {
            config = sharedConfig;
            if (defaultSelected != null)
                defaultSelectedObject = defaultSelected;
            playPopupSounds = withPopupSounds;
        }

        public void SetInteractable(bool interactable)
        {
            CacheComponents();
            if (canvasGroup != null)
            {
                canvasGroup.interactable = interactable;
                canvasGroup.blocksRaycasts = interactable;
            }
        }

        public void Show(bool instant = false)
        {
            CacheComponents();
            IsVisible = true;

            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            StopActiveTransition();

            if (instant || !isActiveAndEnabled)
            {
                ApplyRestState(visible: true);
                return;
            }

            if (playPopupSounds)
                UIAudioPlayer.PlayGlobal(UISoundType.PopupOpen);

            transitionRoutine = StartCoroutine(AnimateShowRoutine());
        }

        public void Hide(bool instant = false, Action onHidden = null)
        {
            CacheComponents();
            IsVisible = false;
            StopActiveTransition();

            if (instant || !gameObject.activeInHierarchy)
            {
                ApplyRestState(visible: false);
                gameObject.SetActive(false);
                onHidden?.Invoke();
                return;
            }

            if (playPopupSounds)
                UIAudioPlayer.PlayGlobal(UISoundType.PopupClose);

            transitionRoutine = StartCoroutine(AnimateHideRoutine(onHidden));
        }

        private IEnumerator AnimateShowRoutine()
        {
            float duration = Mathf.Max(0.01f, ShowDuration);
            Vector2 startPos = restAnchoredPosition + SlideOffset;
            Vector3 startScale = restScale * HiddenScale;

            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = true;
            rectTransform.anchoredPosition = startPos;
            rectTransform.localScale = startScale;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float easedAlpha = EaseOutCubic(t);
                float easedMove = EaseOutCubic(t);
                float easedScale = EaseOutBack(t, ShowOvershoot);

                canvasGroup.alpha = easedAlpha;
                rectTransform.anchoredPosition = Vector2.LerpUnclamped(startPos, restAnchoredPosition, easedMove);
                rectTransform.localScale = Vector3.LerpUnclamped(startScale, restScale, easedScale);
                yield return null;
            }

            ApplyRestState(visible: true);
            transitionRoutine = null;
        }

        private IEnumerator AnimateHideRoutine(Action onHidden)
        {
            float duration = Mathf.Max(0.01f, HideDuration);
            float startAlpha = canvasGroup.alpha;
            Vector2 startPos = rectTransform.anchoredPosition;
            Vector3 startScale = rectTransform.localScale;

            Vector2 endPos = restAnchoredPosition + SlideOffset * 0.65f;
            Vector3 endScale = restScale * HiddenScale;

            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float eased = EaseInCubic(t);

                canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, eased);
                rectTransform.anchoredPosition = Vector2.LerpUnclamped(startPos, endPos, eased);
                rectTransform.localScale = Vector3.LerpUnclamped(startScale, endScale, eased);
                yield return null;
            }

            ApplyRestState(visible: false);
            gameObject.SetActive(false);
            transitionRoutine = null;
            onHidden?.Invoke();
        }

        private void ApplyRestState(bool visible)
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = visible ? 1f : 0f;
                canvasGroup.interactable = visible;
                canvasGroup.blocksRaycasts = visible;
            }

            if (rectTransform != null)
            {
                rectTransform.anchoredPosition = restAnchoredPosition;
                rectTransform.localScale = restScale;
            }
        }

        private void CacheComponents()
        {
            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();
            if (rectTransform == null)
                rectTransform = GetComponent<RectTransform>();

            if (!layoutCached && rectTransform != null)
            {
                restAnchoredPosition = rectTransform.anchoredPosition;
                restScale = rectTransform.localScale;
                if (restScale.sqrMagnitude < 0.001f)
                    restScale = Vector3.one;
                layoutCached = true;
            }
        }

        private void StopActiveTransition()
        {
            if (transitionRoutine != null)
            {
                StopCoroutine(transitionRoutine);
                transitionRoutine = null;
            }
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        private static float EaseInCubic(float t) => t * t * t;

        private static float EaseOutBack(float t, float overshoot)
        {
            float c1 = overshoot;
            float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
