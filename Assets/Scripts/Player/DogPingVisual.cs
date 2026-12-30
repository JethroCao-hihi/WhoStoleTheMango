using UnityEngine;

/// <summary>
/// Lightweight procedural world ping marker shown locally when the Garden Owner
/// middle-clicks to send their summoned dog to inspect a location.
/// </summary>
public sealed class DogPingVisual : MonoBehaviour
{
    private const float Duration = 2.5f;

    private float elapsed;
    private Transform ringTransform;
    private Transform beaconTransform;
    private Material sharedMaterial;

    public static void Spawn(Vector3 worldPosition)
    {
        GameObject root = new GameObject("DogPingMarker");
        root.transform.position = worldPosition + Vector3.up * 0.06f;
        root.AddComponent<DogPingVisual>();
    }

    private void Awake()
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Sprites/Default");

        sharedMaterial = new Material(shader);
        sharedMaterial.color = new Color(1f, 0.85f, 0.2f, 0.85f);

        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "Ring";
        Destroy(ring.GetComponent<Collider>());
        ring.transform.SetParent(transform, false);
        ring.transform.localPosition = Vector3.zero;
        ring.transform.localScale = new Vector3(1.1f, 0.03f, 1.1f);
        Renderer ringRenderer = ring.GetComponent<Renderer>();
        ringRenderer.sharedMaterial = sharedMaterial;
        ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ringRenderer.receiveShadows = false;
        ringTransform = ring.transform;

        GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        beacon.name = "Beacon";
        Destroy(beacon.GetComponent<Collider>());
        beacon.transform.SetParent(transform, false);
        beacon.transform.localPosition = new Vector3(0f, 1.1f, 0f);
        beacon.transform.localScale = new Vector3(0.14f, 1.1f, 0.14f);
        Renderer beaconRenderer = beacon.GetComponent<Renderer>();
        beaconRenderer.sharedMaterial = sharedMaterial;
        beaconRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        beaconRenderer.receiveShadows = false;
        beaconTransform = beacon.transform;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= Duration)
        {
            Destroy(gameObject);
            return;
        }

        float t = Mathf.Clamp01(elapsed / Duration);
        float pulse = 1f + Mathf.Sin(elapsed * 8f) * 0.15f;
        float fadeScale = 1f - Mathf.SmoothStep(0.65f, 1f, t);

        if (ringTransform != null)
        {
            float r = (0.75f + t * 0.65f) * pulse * Mathf.Max(0.05f, fadeScale);
            ringTransform.localScale = new Vector3(r, 0.03f, r);
        }

        if (beaconTransform != null)
        {
            float h = 1.1f * fadeScale;
            float w = 0.14f * fadeScale;
            beaconTransform.localPosition = new Vector3(0f, h, 0f);
            beaconTransform.localScale = new Vector3(w, h, w);
        }
    }

    private void OnDestroy()
    {
        if (sharedMaterial != null)
            Destroy(sharedMaterial);
    }
}
