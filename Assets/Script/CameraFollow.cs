using UnityEngine;

/// <summary>
/// Smooth third-person / top-down camera follower.
/// Automatically focuses on the designated target.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    [Header("Target")]
    public Transform target;

    [Header("Follow Settings")]
    public Vector3 offset = new Vector3(0f, 6f, -7f);
    [Min(0f)] public float smoothSpeed = 8f;
    public bool lookAtTarget = true;
    public Vector3 lookOffset = new Vector3(0f, 1.2f, 0f);

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 desiredPosition = target.position + offset;
        transform.position = Vector3.Lerp(transform.position, desiredPosition, Time.deltaTime * smoothSpeed);

        if (lookAtTarget)
        {
            Vector3 lookTarget = target.position + lookOffset;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookTarget - transform.position), Time.deltaTime * smoothSpeed);
        }
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }
}
