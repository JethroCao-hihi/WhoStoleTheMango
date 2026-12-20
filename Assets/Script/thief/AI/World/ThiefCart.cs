using UnityEngine;

namespace MangoThiefAI
{
    /// <summary>
    /// Đánh dấu GameObject là xe đẩy nhận xoài từ thief.
    /// Gắn script này vào xe đẩy, sau đó kéo Transform vào field "Cart Target" trên ThiefAI.
    /// </summary>
    public sealed class ThiefCart : MonoBehaviour
    {
        [Tooltip("Điểm thief sẽ đứng khi giao xoài (mặc định dùng vị trí của chính GameObject này).")]
        public Transform deliveryPoint;

        /// <summary>Tổng số xoài đã nhận từ thief.</summary>
        public int TotalMangoes { get; private set; }

        /// <summary>Gọi từ ThiefAI sau khi giao xong để cộng số xoài.</summary>
        public void ReceiveMangoes(int count)
        {
            TotalMangoes += count;
            Debug.Log($"[ThiefCart] Received {count} mangoes. Total: {TotalMangoes}", this);
        }

        /// <summary>Đặt lại số xoài về 0 khi bắt đầu màn mới.</summary>
        public void ResetCart()
        {
            TotalMangoes = 0;
        }

        /// <summary>Trả về điểm giao hàng: deliveryPoint nếu được gán, còn không thì dùng transform của xe.</summary>
        public Transform GetDeliveryTransform() => deliveryPoint != null ? deliveryPoint : transform;

        private void OnDrawGizmos()
        {
            // Vẽ hộp màu vàng tại vị trí xe
            Gizmos.color = new Color(1f, 0.85f, 0f, 0.8f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.5f, new Vector3(1f, 1f, 1f));

            // Vẽ điểm giao hàng (nếu khác với transform của xe)
            if (deliveryPoint != null && deliveryPoint != transform)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(deliveryPoint.position, 0.3f);
                Gizmos.DrawLine(transform.position, deliveryPoint.position);
            }
        }
    }
}

