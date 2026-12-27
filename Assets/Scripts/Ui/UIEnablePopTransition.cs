using System.Collections;
using UnityEngine;

namespace MangoHeist.UI
{
    /// <summary>
    /// Drop-in smooth unscaled entrance animation triggered automatically whenever a modal,
    /// notification banner, or interaction prompt becomes active via SetActive(true).
    /// Zero changes required to existing Photon/gameplay controllers.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIEnablePopTransition : MonoBehaviour
    {
        [SerializeField, Range(0.08f, 0.5f)] private float duration = 0.24f;
        [SerializeField, Range(0.75f, 1f)] private float startScale = 0.90f;
        [SerializeField, Range(0f, 3f)] private float overshoot = 1.45f;
        [SerializeField] private Vector2 slideOffset = new Vector2(0f, -24f);
        [SerializeField] private bool playPopupSound;
        [SerializeField] private UISoundType soundType = UISoundType.PopupOpen;

        private RectTransform rectTransform;
        private CanvasGroup canvasGroup;
        private Vector2 restAnchoredPos;
        private Vector3 restScale = Vector3.one;
        private bool restCached;
        private Coroutine routine;

        public void Configure(float dur, float fromScale, float backOvershoot, Vector2 offset, bool withSound = false)
        {
            duration = dur;
            startScale = fromScale;
            overshoot = backOvershoot;
            slideOffset = offset;
            playPopupSound = withSound;
        }

        private void Awake()
        {
            CacheRest();
        }

        private void OnEnable()
        {
            CacheRest();
            if (!Application.isPlaying)
                return;

            if (playPopupSound)
                UIAudioPlayer.PlayGlobal(soundType);

            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(PopInRoutine());
        }

        private void OnDisable()
        {
            if (routine != null)
            {
                StopCoroutine(routine);
                routine = null;
            }
            RestoreRest();
        }

        private void CacheRest()
        {
            if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
            if (!restCached && rectTransform != null)
            {
                restAnchoredPos = rectTransform.anchoredPosition;
                restScale = rectTransform.localScale;
                if (restScale.sqrMagnitude < 0.001f) restScale = Vector3.one;
                restCached = true;
            }
        }

        private void RestoreRest()
        {
            if (!restCached) return;
            if (rectTransform != null)
            {
                rectTransform.anchoredPosition = restAnchoredPos;
                rectTransform.localScale = restScale;
            }
            if (canvasGroup != null)
                canvasGroup.alpha = 1f;
        }

        private IEnumerator PopInRoutine()
        {
            float dur = Mathf.Max(0.05f, duration);
            Vector2 fromPos = restAnchoredPos + slideOffset;
            Vector3 fromSc = restScale * startScale;

            rectTransform.anchoredPosition = fromPos;
            rectTransform.localScale = fromSc;
            if (canvasGroup != null) canvasGroup.alpha = 0f;

            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                float inv = 1f - t;
                float easeOut = 1f - inv * inv * inv;
                float u = t - 1f;
                float c3 = overshoot + 1f;
                float easeBack = 1f + c3 * u * u * u + overshoot * u * u;

                rectTransform.anchoredPosition = Vector2.LerpUnclamped(fromPos, restAnchoredPos, easeOut);
                rectTransform.localScale = Vector3.LerpUnclamped(fromSc, restScale, easeBack);
                if (canvasGroup != null) canvasGroup.alpha = Mathf.Clamp01(easeOut * 1.15f);
                yield return null;
            }

            RestoreRest();
            routine = null;
        }
    }
}
