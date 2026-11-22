using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MangoHeist.UI
{
    /// <summary>
    /// Thêm hiệu ứng nhún nhảy (Juice) chuẩn Game-Feel khi hover và click chuột.
    /// </summary>
    public class UIButtonJuice : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        [Header("Scale Settings")]
        [SerializeField] private float hoverScale = 1.05f;
        [SerializeField] private float pressScale = 0.94f;
        [SerializeField] private float speed = 15f;

        private Vector3 initialScale;
        private Vector3 targetScale;
        private Coroutine scaleCoroutine;

        private void Awake()
        {
            initialScale = transform.localScale;
            targetScale = initialScale;
        }

        private void OnDisable()
        {
            transform.localScale = initialScale;
            targetScale = initialScale;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            targetScale = initialScale * hoverScale;
            StartAnimate();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            targetScale = initialScale;
            StartAnimate();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            targetScale = initialScale * pressScale;
            StartAnimate();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            targetScale = initialScale * hoverScale;
            StartAnimate();
        }

        private void StartAnimate()
        {
            if (scaleCoroutine != null)
                StopCoroutine(scaleCoroutine);

            scaleCoroutine = StartCoroutine(AnimateScale());
        }

        private IEnumerator AnimateScale()
        {
            while (Vector3.Distance(transform.localScale, targetScale) > 0.002f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.unscaledDeltaTime * speed);
                yield return null;
            }
            transform.localScale = targetScale;
            scaleCoroutine = null;
        }
    }
}
