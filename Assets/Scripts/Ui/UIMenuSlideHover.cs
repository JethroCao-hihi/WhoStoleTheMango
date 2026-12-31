using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Editorial slide-out hover feel for Frameless Open-Air Main Menu buttons:
    /// - Smoothly slides the button rightward (+slideOffsetX) on hover/select.
    /// - Reveals a golden pointer chevron on the left side.
    /// Zero conflict with UIButtonJuice (scale/tint/audio) or UIIconMicroAnim (icon wiggle).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UIMenuSlideHover : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        [SerializeField, Range(4f, 36f)] private float slideOffsetX = 18f;
        [SerializeField, Range(6f, 24f)] private float smoothSpeed = 14f;
        [SerializeField] private CanvasGroup pointerArrowGroup;
        [SerializeField] private RectTransform pointerArrowRect;

        private RectTransform rectTransform;
        private Selectable selectable;
        private Vector2 baseAnchoredPos;
        private Vector2 arrowBasePos;
        private bool cached;
        private bool isHovered;
        private bool isSelected;

        public void Configure(CanvasGroup arrowGroup, RectTransform arrowRt, float slideX = 18f)
        {
            pointerArrowGroup = arrowGroup;
            pointerArrowRect = arrowRt;
            slideOffsetX = slideX;
        }

        private void Awake() => CacheBase();

        private void OnEnable()
        {
            CacheBase();
            isHovered = false;
            isSelected = false;
            if (cached)
                rectTransform.anchoredPosition = baseAnchoredPos;
            if (pointerArrowGroup != null)
                pointerArrowGroup.alpha = 0f;
        }

        private void OnDisable()
        {
            isHovered = false;
            isSelected = false;
            if (cached && rectTransform != null)
                rectTransform.anchoredPosition = baseAnchoredPos;
            if (pointerArrowGroup != null)
                pointerArrowGroup.alpha = 0f;
        }

        private void Update()
        {
            if (!cached) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (dt <= 0f) return;

            bool active = (isHovered || isSelected) && IsInteractable();
            float k = 1f - Mathf.Exp(-smoothSpeed * dt);

            Vector2 targetPos = baseAnchoredPos + (active ? new Vector2(slideOffsetX, 0f) : Vector2.zero);
            rectTransform.anchoredPosition = Vector2.Lerp(rectTransform.anchoredPosition, targetPos, k);

            if (pointerArrowGroup != null)
                pointerArrowGroup.alpha = Mathf.Lerp(pointerArrowGroup.alpha, active ? 1f : 0f, k);

            if (pointerArrowRect != null)
            {
                float bob = active ? Mathf.Sin(Time.unscaledTime * 7f) * 3.5f : -10f;
                Vector2 targetArrowPos = arrowBasePos + new Vector2(bob, 0f);
                pointerArrowRect.anchoredPosition = Vector2.Lerp(pointerArrowRect.anchoredPosition, targetArrowPos, k);
            }
        }

        public void OnPointerEnter(PointerEventData eventData) => isHovered = true;
        public void OnPointerExit(PointerEventData eventData) { isHovered = false; isSelected = false; }
        public void OnSelect(BaseEventData eventData) => isSelected = true;
        public void OnDeselect(BaseEventData eventData) => isSelected = false;

        private bool IsInteractable() => selectable == null || selectable.IsInteractable();

        private void CacheBase()
        {
            if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
            if (selectable == null) selectable = GetComponent<Selectable>();
            if (!cached && rectTransform != null)
            {
                baseAnchoredPos = rectTransform.anchoredPosition;
                if (pointerArrowRect != null)
                    arrowBasePos = pointerArrowRect.anchoredPosition;
                cached = true;
            }
        }
    }
}
