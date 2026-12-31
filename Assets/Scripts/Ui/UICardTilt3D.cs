using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Tactile Balatro/Hearthstone-style 3D Card Tilt & Fan Entrance for the 4 Thief Upgrade Cards
    /// (works in both Offline Campaign and Online GameScene).
    /// - Smoothly tilts the hovered card in 3D toward the cursor + lifts it upward + softens sibling cards.
    /// - Staggered fan-out entrance animation on enable.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class UICardTilt3D : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler,
        ISelectHandler, IDeselectHandler
    {
        [Header("Card Index (0..3 for Fan Entrance)")]
        [SerializeField] private int cardIndex;

        [Header("3D Tilt Feel")]
        [SerializeField, Range(4f, 22f)] private float maxTiltDegrees = 13f;
        [SerializeField, Range(4f, 36f)] private float hoverLiftY = 20f;
        [SerializeField, Range(1f, 1.15f)] private float hoverScale = 1.07f;
        [SerializeField, Range(4f, 20f)] private float smoothSpeed = 12f;
        [SerializeField, Range(0.5f, 1f)] private float unfocusedSiblingAlpha = 0.78f;

        [Header("Foil / Balatro Glare & Golden Hover Rim")]
        [SerializeField] private bool enableFoilGlare = true;
        [SerializeField, Range(0f, 0.7f)] private float maxGlareAlpha = 0.36f;
        [SerializeField] private Color hoverRimColor = new Color(1f, 0.86f, 0.28f, 0.92f);

        private RectTransform rectTransform;
        private CanvasGroup canvasGroup;
        private Selectable selectable;
        private Vector2 baseAnchoredPos;
        private Vector3 baseScale = Vector3.one;
        private bool baseCached;

        private bool isHovered;
        private Vector2 pointerLocalNorm;
        private bool animatingEntrance;
        private Coroutine entranceRoutine;

        private RectTransform foilGlareRect;
        private Image foilGlareImage;
        private Outline goldenRimOutline;
        private static Sprite sharedRadialGlareSprite;

        private readonly List<UICardTilt3D> siblings = new(4);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => sharedRadialGlareSprite = null;

        public void SetCardIndex(int index) => cardIndex = index;

        private void Awake()
        {
            CacheBase();
        }

        private void OnEnable()
        {
            CacheBase();
            EnsureFoilAndRim();
            RefreshSiblings();
            isHovered = false;
            pointerLocalNorm = Vector2.zero;

            if (entranceRoutine != null) StopCoroutine(entranceRoutine);
            entranceRoutine = StartCoroutine(FanEntranceRoutine());
        }

        private void OnDisable()
        {
            if (entranceRoutine != null) { StopCoroutine(entranceRoutine); entranceRoutine = null; }
            animatingEntrance = false;
            isHovered = false;
            if (baseCached && rectTransform != null)
            {
                rectTransform.anchoredPosition = baseAnchoredPos;
                rectTransform.localRotation = Quaternion.identity;
                rectTransform.localScale = baseScale;
            }
            if (canvasGroup != null) canvasGroup.alpha = 1f;
            if (foilGlareImage != null) foilGlareImage.color = new Color(1f, 0.98f, 0.88f, 0f);
            if (goldenRimOutline != null) goldenRimOutline.effectColor = new Color(hoverRimColor.r, hoverRimColor.g, hoverRimColor.b, 0f);
        }

        private void Update()
        {
            if (animatingEntrance || !baseCached)
                return;

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (dt <= 0f) return;

            bool anySiblingHovered = false;
            for (int i = 0; i < siblings.Count; i++)
            {
                if (siblings[i] != null && siblings[i] != this && siblings[i].isHovered)
                {
                    anySiblingHovered = true;
                    break;
                }
            }

            Vector2 targetPos = baseAnchoredPos + (isHovered ? new Vector2(0f, hoverLiftY) : (anySiblingHovered ? new Vector2(0f, -6f) : Vector2.zero));
            Vector3 targetScale = baseScale * (isHovered ? hoverScale : (anySiblingHovered ? 0.97f : 1f));
            float targetAlpha = (!isHovered && anySiblingHovered) ? unfocusedSiblingAlpha : 1f;

            Quaternion targetRot = Quaternion.identity;
            if (isHovered)
            {
                float rotX = pointerLocalNorm.y * maxTiltDegrees;
                float rotY = -pointerLocalNorm.x * maxTiltDegrees;
                float rotZ = -pointerLocalNorm.x * 2.2f;
                targetRot = Quaternion.Euler(rotX, rotY, rotZ);
            }

            float k = 1f - Mathf.Exp(-smoothSpeed * dt);
            rectTransform.anchoredPosition = Vector2.Lerp(rectTransform.anchoredPosition, targetPos, k);
            rectTransform.localScale = Vector3.Lerp(rectTransform.localScale, targetScale, k);
            rectTransform.localRotation = Quaternion.Slerp(rectTransform.localRotation, targetRot, k);
            if (canvasGroup != null)
                canvasGroup.alpha = Mathf.Lerp(canvasGroup.alpha, targetAlpha, k);

            // Dynamic Holographic / Foil specular reflection moving opposite to cursor tilt
            if (foilGlareImage != null && foilGlareRect != null)
            {
                Rect r = rectTransform.rect;
                Vector2 targetGlarePos = isHovered
                    ? new Vector2(-pointerLocalNorm.x * r.width * 0.48f, -pointerLocalNorm.y * r.height * 0.42f)
                    : Vector2.zero;
                foilGlareRect.anchoredPosition = Vector2.Lerp(foilGlareRect.anchoredPosition, targetGlarePos, k);

                float tiltMag = isHovered ? Mathf.Clamp01(0.45f + pointerLocalNorm.magnitude * 0.55f) : 0f;
                float targetGlareA = isHovered ? maxGlareAlpha * tiltMag : 0f;
                Color gc = foilGlareImage.color;
                // Subtle warm rainbow-gold iridescent tint shift with horizontal cursor position
                Color tint = isHovered
                    ? Color.Lerp(new Color(1f, 0.94f, 0.72f, targetGlareA), new Color(0.84f, 0.97f, 1f, targetGlareA), (pointerLocalNorm.x + 1f) * 0.5f)
                    : new Color(1f, 0.96f, 0.82f, 0f);
                foilGlareImage.color = Color.Lerp(gc, tint, k);
            }

            if (goldenRimOutline != null)
            {
                Color targetRim = new Color(hoverRimColor.r, hoverRimColor.g, hoverRimColor.b, isHovered ? hoverRimColor.a : 0f);
                goldenRimOutline.effectColor = Color.Lerp(goldenRimOutline.effectColor, targetRim, k);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!IsInteractable()) return;
            isHovered = true;
            UpdatePointerNorm(eventData);
            transform.SetAsLastSibling();
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            if (!isHovered) return;
            UpdatePointerNorm(eventData);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            isHovered = false;
            pointerLocalNorm = Vector2.zero;
        }

        public void OnSelect(BaseEventData eventData)
        {
            if (!IsInteractable()) return;
            isHovered = true;
            pointerLocalNorm = new Vector2(0f, 0.25f);
            transform.SetAsLastSibling();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            isHovered = false;
            pointerLocalNorm = Vector2.zero;
        }

        private void UpdatePointerNorm(PointerEventData eventData)
        {
            if (eventData == null || rectTransform == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, eventData.position, eventData.enterEventCamera, out Vector2 localPt))
            {
                Rect r = rectTransform.rect;
                float nx = r.width > 1f ? Mathf.Clamp(localPt.x / (r.width * 0.5f), -1f, 1f) : 0f;
                float ny = r.height > 1f ? Mathf.Clamp(localPt.y / (r.height * 0.5f), -1f, 1f) : 0f;
                pointerLocalNorm = new Vector2(nx, ny);
            }
        }

        private IEnumerator FanEntranceRoutine()
        {
            animatingEntrance = true;
            float delay = 0.05f + cardIndex * 0.07f;
            float dur = 0.34f;

            float fanAngle = (cardIndex - 1.5f) * -5.5f;
            Vector2 startPos = baseAnchoredPos + new Vector2((cardIndex - 1.5f) * -28f, -55f);
            Quaternion startRot = Quaternion.Euler(0f, 0f, fanAngle);
            Vector3 startScale = baseScale * 0.72f;

            rectTransform.anchoredPosition = startPos;
            rectTransform.localRotation = startRot;
            rectTransform.localScale = startScale;
            if (canvasGroup != null) canvasGroup.alpha = 0f;

            if (delay > 0f)
                yield return new WaitForSecondsRealtime(delay);

            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float eased = EaseOutBack(u, 1.55f);
                rectTransform.anchoredPosition = Vector2.LerpUnclamped(startPos, baseAnchoredPos, eased);
                rectTransform.localRotation = Quaternion.Slerp(startRot, Quaternion.identity, Mathf.Clamp01(u * 1.2f));
                rectTransform.localScale = Vector3.LerpUnclamped(startScale, baseScale, eased);
                if (canvasGroup != null) canvasGroup.alpha = Mathf.Clamp01(u * 1.5f);
                yield return null;
            }

            rectTransform.anchoredPosition = baseAnchoredPos;
            rectTransform.localRotation = Quaternion.identity;
            rectTransform.localScale = baseScale;
            if (canvasGroup != null) canvasGroup.alpha = 1f;
            animatingEntrance = false;
            entranceRoutine = null;
        }

        private void CacheBase()
        {
            if (rectTransform == null) rectTransform = GetComponent<RectTransform>();
            if (selectable == null) selectable = GetComponent<Selectable>();
            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }
            if (!baseCached && rectTransform != null)
            {
                baseAnchoredPos = rectTransform.anchoredPosition;
                baseScale = rectTransform.localScale;
                if (baseScale.sqrMagnitude < 0.001f) baseScale = Vector3.one;
                baseCached = true;
            }
        }

        private void RefreshSiblings()
        {
            siblings.Clear();
            if (transform.parent == null) return;
            foreach (Transform ch in transform.parent)
            {
                UICardTilt3D c = ch.GetComponent<UICardTilt3D>();
                if (c != null) siblings.Add(c);
            }
        }

        private void EnsureFoilAndRim()
        {
            if (!enableFoilGlare) return;

            if (goldenRimOutline == null)
            {
                goldenRimOutline = GetComponent<Outline>();
                if (goldenRimOutline == null)
                {
                    goldenRimOutline = gameObject.AddComponent<Outline>();
                    goldenRimOutline.effectDistance = new Vector2(4.5f, -4.5f);
                }
                goldenRimOutline.effectColor = new Color(hoverRimColor.r, hoverRimColor.g, hoverRimColor.b, 0f);
            }

            if (foilGlareImage != null) return;

            Transform maskTr = transform.Find("FoilGlareMask");
            if (maskTr == null)
            {
                GameObject maskGo = new GameObject("FoilGlareMask", typeof(RectTransform), typeof(RectMask2D));
                maskGo.transform.SetParent(transform, false);
                maskGo.transform.SetAsLastSibling();
                RectTransform rtMask = maskGo.GetComponent<RectTransform>();
                rtMask.anchorMin = Vector2.zero;
                rtMask.anchorMax = Vector2.one;
                rtMask.offsetMin = new Vector2(8f, 8f);
                rtMask.offsetMax = new Vector2(-8f, -8f);
                maskTr = maskGo.transform;
            }

            Transform glareTr = maskTr.Find("FoilGlare");
            if (glareTr == null)
            {
                GameObject glareGo = new GameObject("FoilGlare", typeof(RectTransform), typeof(Image));
                glareGo.transform.SetParent(maskTr, false);
                foilGlareRect = glareGo.GetComponent<RectTransform>();
                foilGlareRect.sizeDelta = new Vector2(260f, 340f);
                foilGlareRect.localRotation = Quaternion.Euler(0f, 0f, -22f);
                foilGlareImage = glareGo.GetComponent<Image>();
                foilGlareImage.sprite = GetRadialGlareSprite();
                foilGlareImage.color = new Color(1f, 0.96f, 0.82f, 0f);
                foilGlareImage.raycastTarget = false;
            }
            else
            {
                foilGlareRect = glareTr as RectTransform;
                foilGlareImage = glareTr.GetComponent<Image>();
            }
        }

        private static Sprite GetRadialGlareSprite()
        {
            if (sharedRadialGlareSprite != null) return sharedRadialGlareSprite;
            const int sz = 64;
            Texture2D tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    // Elliptical soft specular spot + subtle diagonal glossy streak
                    float radial = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx * 1.4f + dy * dy * 0.75f));
                    float streak = Mathf.Clamp01(1f - Mathf.Abs(dx * 0.85f + dy * 0.35f) * 3.2f) * Mathf.Clamp01(1f - Mathf.Abs(dy) * 0.9f);
                    float a = Mathf.Clamp01(radial * radial * 0.85f + streak * streak * 0.45f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            }
            tex.Apply();
            sharedRadialGlareSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
            return sharedRadialGlareSprite;
        }

        private bool IsInteractable() => selectable == null || selectable.IsInteractable();

        private static float EaseOutBack(float t, float ov)
        {
            float c3 = ov + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + ov * u * u;
        }
    }
}
