using UnityEngine;
using UnityEngine.EventSystems;

namespace MangoHeist.UI.Mobile
{
    /// <summary>
    /// Transparent right-half touch camera drag surface placed behind Mobile action buttons.
    /// Multi-touch safe: tracks a single finger independently from the left joystick.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MobileTouchLookPad : MonoBehaviour,
        IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [SerializeField, Range(0.05f, 2f)] private float lookSensitivity = 0.35f;
        [SerializeField] private bool invertY;

        private int activePointerId = int.MinValue;
        private bool isTracking;
        private Vector2 lastScreenPos;

        private void OnDisable()
        {
            isTracking = false;
            activePointerId = int.MinValue;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (isTracking) return;
            activePointerId = eventData.pointerId;
            isTracking = true;
            lastScreenPos = eventData.position;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!isTracking || eventData.pointerId != activePointerId)
                return;

            Vector2 delta = eventData.position - lastScreenPos;
            lastScreenPos = eventData.position;

            float userMult = UIControlModeSettings.MobileLookSensitivity;
            float scale = lookSensitivity * userMult * (1080f / Mathf.Max(320f, Screen.height));
            Vector2 scaled = new Vector2(delta.x * scale, (invertY ? -delta.y : delta.y) * scale);
            MobileVirtualInput.AddLookDelta(scaled);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!isTracking || eventData.pointerId != activePointerId)
                return;

            isTracking = false;
            activePointerId = int.MinValue;
        }
    }
}
