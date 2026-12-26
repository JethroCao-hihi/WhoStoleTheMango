using UnityEngine;
using ThiefPlayer;

namespace MangoThiefAI
{
    /// <summary>
    /// Đánh dấu GameObject là xe đẩy nhận xoài từ thief.
    /// Khi người chơi đang giữ xoài trong túi, xe đẩy tự động dựng cột sáng thẳng lên trời
    /// kèm vòng sáng mặt đất để người chơi dễ dàng xác định vị trí mang xoài về giao.
    /// </summary>
    public sealed class ThiefCart : MonoBehaviour
    {
        [Tooltip("Điểm thief sẽ đứng khi giao xoài (mặc định dùng vị trí của chính GameObject này).")]
        public Transform deliveryPoint;

        [Header("Delivery Zone")]
        [Tooltip("Bán kính ngang quanh xe đẩy để tự động giao xoài.")]
        [Min(0.8f)] public float deliveryRadius = 3.2f;

        [Header("Vertical Sky Beacon (Active When Carrying Mangoes)")]
        public bool enableCarryBeacon = true;
        public Material beaconMaterial;
        public Material groundRingMaterial;
        [Min(5f)] public float beaconHeight = 46f;
        [Min(0.2f)] public float beaconOuterRadius = 1.15f;
        [Min(0.1f)] public float beaconInnerRadius = 0.36f;
        [Min(0.5f)] public float groundRingRadius = 2.9f;
        [Min(0.5f)] public float fadeSpeed = 4.5f;
        public Color carryingBeamColor = new Color(1.0f, 0.86f, 0.28f, 0.52f);
        public Color fullBagBeamColor = new Color(1.0f, 0.96f, 0.45f, 0.80f);
        public Color deliveryFlashColor = new Color(0.45f, 1.0f, 0.52f, 0.95f);

        [Header("Beacon Point Light")]
        public bool enableBeaconLight = true;
        [Min(0f)] public float beaconLightIntensity = 18f;
        [Min(1f)] public float beaconLightRange = 14f;

        /// <summary>Tổng số xoài đã nhận từ thief.</summary>
        public int TotalMangoes { get; private set; }

        /// <summary>True nếu cột sáng định vị đang hiển thị.</summary>
        public bool IsBeaconVisible => currentVisibility > 0.01f;

        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int RingColorPropId = Shader.PropertyToID("_RingColor");
        private static readonly int CoreBoostPropId = Shader.PropertyToID("_CoreBoost");
        private static readonly int PulseSpeedPropId = Shader.PropertyToID("_PulseSpeed");

        private static Mesh sharedCylinderMesh;
        private static Mesh sharedQuadMesh;

        private ThiefInventory trackedInventory;
        private float nextInventorySearchTime;

        private GameObject beaconRoot;
        private Transform outerBeamTransform;
        private MeshRenderer outerBeamRenderer;
        private Transform innerBeamTransform;
        private MeshRenderer innerBeamRenderer;
        private Transform groundRingTransform;
        private MeshRenderer groundRingRenderer;
        private Light beaconLight;

        private MaterialPropertyBlock outerMpb;
        private MaterialPropertyBlock innerMpb;
        private MaterialPropertyBlock ringMpb;

        private float currentVisibility;
        private float deliveryFlashTimer;
        private const float DeliveryFlashDuration = 0.65f;

        private void Awake()
        {
            if (enableCarryBeacon)
                EnsureBeaconVisuals();
        }

        private void Update()
        {
            if (!enableCarryBeacon)
            {
                if (beaconRoot != null && beaconRoot.activeSelf)
                    beaconRoot.SetActive(false);
                return;
            }

            if (trackedInventory == null && Time.time >= nextInventorySearchTime)
            {
                nextInventorySearchTime = Time.time + 0.5f;
                TryAutoBindPlayerInventory();
            }

            bool hasMangoes = trackedInventory != null
                && trackedInventory.isActiveAndEnabled
                && trackedInventory.MangoCount > 0;
            bool isBagFull = hasMangoes && trackedInventory.IsFull;

            if (deliveryFlashTimer > 0f)
                deliveryFlashTimer = Mathf.Max(0f, deliveryFlashTimer - Time.deltaTime);

            bool shouldShow = hasMangoes || deliveryFlashTimer > 0f;
            float targetVis = shouldShow ? 1f : 0f;
            currentVisibility = Mathf.MoveTowards(currentVisibility, targetVis, fadeSpeed * Time.deltaTime);

            UpdateBeaconVisuals(isBagFull);
        }

        /// <summary>Gắn trực tiếp túi xoài của người chơi để cột sáng tự động bật/tắt theo số xoài mang theo.</summary>
        public void BindPlayerInventory(ThiefInventory inventory)
        {
            trackedInventory = inventory;
        }

        private void TryAutoBindPlayerInventory()
        {
            ThiefPlayerController player = FindAnyObjectByType<ThiefPlayerController>();
            if (player != null && player.isActiveAndEnabled)
            {
                trackedInventory = player.GetComponent<ThiefInventory>();
            }
        }

        /// <summary>Kiểm tra vị trí có nằm trong vùng giao xoài quanh xe đẩy hay không.</summary>
        public bool IsWithinDeliveryRange(Vector3 worldPos)
        {
            Vector3 anchor = GetDeliveryTransform().position;
            Vector3 delta = worldPos - anchor;
            if (Mathf.Abs(delta.y) > 3.5f) return false;
            delta.y = 0f;
            return delta.sqrMagnitude <= deliveryRadius * deliveryRadius;
        }

        /// <summary>Khoảng cách ngang từ một vị trí tới điểm giao xoài của xe đẩy.</summary>
        public float GetHorizontalDistance(Vector3 worldPos)
        {
            Vector3 delta = worldPos - GetDeliveryTransform().position;
            delta.y = 0f;
            return delta.magnitude;
        }

        /// <summary>Gọi sau khi giao xong để cộng số xoài và phát hiệu ứng sáng xác nhận.</summary>
        public void ReceiveMangoes(int count)
        {
            TotalMangoes += count;
            if (count > 0)
            {
                deliveryFlashTimer = DeliveryFlashDuration;
                currentVisibility = 1f;
                GameAudioManager.Play3D(GameSoundId.ThiefMangoDeliver, transform.position);
            }
            Debug.Log($"[ThiefCart] Received {count} mangoes. Total: {TotalMangoes}", this);
        }

        /// <summary>Đặt lại số xoài về 0 khi bắt đầu màn mới.</summary>
        public void ResetCart()
        {
            TotalMangoes = 0;
            deliveryFlashTimer = 0f;
            currentVisibility = 0f;
            if (beaconRoot != null)
                beaconRoot.SetActive(false);
        }

        /// <summary>Trả về điểm giao hàng: deliveryPoint nếu được gán, còn không thì dùng transform của xe.</summary>
        public Transform GetDeliveryTransform() => deliveryPoint != null ? deliveryPoint : transform;

        private void EnsureBeaconVisuals()
        {
            if (outerMpb == null) outerMpb = new MaterialPropertyBlock();
            if (innerMpb == null) innerMpb = new MaterialPropertyBlock();
            if (ringMpb == null) ringMpb = new MaterialPropertyBlock();

            Transform existing = transform.Find("Cart_SkyBeacon");
            if (existing != null)
            {
                beaconRoot = existing.gameObject;
                outerBeamTransform = existing.Find("Beacon_OuterBeam");
                innerBeamTransform = existing.Find("Beacon_InnerCore");
                groundRingTransform = existing.Find("Beacon_GroundRing");
                if (outerBeamTransform != null) outerBeamRenderer = outerBeamTransform.GetComponent<MeshRenderer>();
                if (innerBeamTransform != null) innerBeamRenderer = innerBeamTransform.GetComponent<MeshRenderer>();
                if (groundRingTransform != null) groundRingRenderer = groundRingTransform.GetComponent<MeshRenderer>();
                Transform lightTr = existing.Find("Beacon_Light");
                if (lightTr != null) beaconLight = lightTr.GetComponent<Light>();
            }
            else
            {
                beaconRoot = new GameObject("Cart_SkyBeacon");
                beaconRoot.transform.SetParent(transform, false);
                beaconRoot.transform.localPosition = Vector3.zero;
                beaconRoot.transform.localRotation = Quaternion.identity;

                // Outer soft light pillar
                GameObject outerGo = new GameObject("Beacon_OuterBeam");
                outerGo.transform.SetParent(beaconRoot.transform, false);
                outerGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateCylinderMesh();
                outerBeamRenderer = ConfigureNoShadowRenderer(outerGo.AddComponent<MeshRenderer>());
                outerBeamTransform = outerGo.transform;

                // Inner bright core shaft (readable even in bright daylight)
                GameObject innerGo = new GameObject("Beacon_InnerCore");
                innerGo.transform.SetParent(beaconRoot.transform, false);
                innerGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateCylinderMesh();
                innerBeamRenderer = ConfigureNoShadowRenderer(innerGo.AddComponent<MeshRenderer>());
                innerBeamTransform = innerGo.transform;

                // Ground drop-off halo ring
                GameObject ringGo = new GameObject("Beacon_GroundRing");
                ringGo.transform.SetParent(beaconRoot.transform, false);
                ringGo.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                ringGo.AddComponent<MeshFilter>().sharedMesh = GetOrCreateQuadMesh();
                groundRingRenderer = ConfigureNoShadowRenderer(ringGo.AddComponent<MeshRenderer>());
                groundRingTransform = ringGo.transform;

                // Local warm point light
                GameObject lightGo = new GameObject("Beacon_Light");
                lightGo.transform.SetParent(beaconRoot.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
                beaconLight = lightGo.AddComponent<Light>();
                beaconLight.type = LightType.Point;
                beaconLight.shadows = LightShadows.None;
                beaconLight.range = beaconLightRange;
            }

            if (beaconMaterial == null)
            {
                Shader s = Shader.Find("Custom/CartBeaconBeam");
                if (s == null) s = Shader.Find("Custom/SearchlightBeam");
                if (s != null) beaconMaterial = new Material(s);
            }
            if (groundRingMaterial == null)
            {
                Shader s = Shader.Find("Custom/SearchlightGroundPool");
                if (s != null) groundRingMaterial = new Material(s);
            }

            if (outerBeamRenderer != null && beaconMaterial != null)
                outerBeamRenderer.sharedMaterial = beaconMaterial;
            if (innerBeamRenderer != null && beaconMaterial != null)
                innerBeamRenderer.sharedMaterial = beaconMaterial;
            if (groundRingRenderer != null && groundRingMaterial != null)
                groundRingRenderer.sharedMaterial = groundRingMaterial;

            beaconRoot.SetActive(false);
        }

        private void UpdateBeaconVisuals(bool isBagFull)
        {
            if (beaconRoot == null)
                EnsureBeaconVisuals();
            if (beaconRoot == null) return;

            bool active = currentVisibility > 0.005f;
            if (beaconRoot.activeSelf != active)
                beaconRoot.SetActive(active);

            if (!active) return;

            float pulseFreq = isBagFull ? 4.4f : 2.3f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseFreq);
            float flashWeight = deliveryFlashTimer > 0f ? Mathf.Clamp01(deliveryFlashTimer / DeliveryFlashDuration) : 0f;

            Color targetColor = isBagFull ? fullBagBeamColor : carryingBeamColor;
            if (flashWeight > 0f)
                targetColor = Color.Lerp(targetColor, deliveryFlashColor, flashWeight);

            float outerWidthScale = Mathf.Lerp(0.92f, isBagFull ? 1.18f : 1.06f, pulse) * (1f + flashWeight * 0.25f);
            float innerWidthScale = Mathf.Lerp(0.88f, isBagFull ? 1.25f : 1.08f, pulse);
            float ringScale = groundRingRadius * Mathf.Lerp(0.95f, isBagFull ? 1.08f : 1.02f, pulse);

            if (outerBeamTransform != null)
                outerBeamTransform.localScale = new Vector3(beaconOuterRadius * outerWidthScale, beaconHeight, beaconOuterRadius * outerWidthScale);
            if (innerBeamTransform != null)
                innerBeamTransform.localScale = new Vector3(beaconInnerRadius * innerWidthScale, beaconHeight * 0.94f, beaconInnerRadius * innerWidthScale);
            if (groundRingTransform != null)
                groundRingTransform.localScale = new Vector3(ringScale, 1f, ringScale);

            // Outer beam MPB
            if (outerBeamRenderer != null)
            {
                Color cOuter = targetColor;
                cOuter.a *= currentVisibility * Mathf.Lerp(0.82f, 1.05f, pulse);
                outerMpb.SetColor(BaseColorPropId, cOuter);
                outerMpb.SetFloat(CoreBoostPropId, isBagFull ? 2.1f : 1.55f);
                outerMpb.SetFloat(PulseSpeedPropId, isBagFull ? 2.6f : 1.4f);
                outerBeamRenderer.SetPropertyBlock(outerMpb);
            }

            // Inner bright core MPB
            if (innerBeamRenderer != null)
            {
                Color cInner = Color.Lerp(targetColor, Color.white, isBagFull ? 0.45f : 0.30f);
                cInner.a = Mathf.Clamp01(targetColor.a * 1.35f) * currentVisibility;
                innerMpb.SetColor(BaseColorPropId, cInner);
                innerMpb.SetFloat(CoreBoostPropId, isBagFull ? 2.8f : 2.1f);
                innerMpb.SetFloat(PulseSpeedPropId, isBagFull ? 3.2f : 1.9f);
                innerBeamRenderer.SetPropertyBlock(innerMpb);
            }

            // Ground halo ring MPB
            if (groundRingRenderer != null)
            {
                Color poolFill = targetColor;
                poolFill.a = (isBagFull ? 0.36f : 0.24f) * currentVisibility;
                Color poolRing = Color.Lerp(targetColor, Color.white, 0.35f);
                poolRing.a = (isBagFull ? 0.92f : 0.70f) * currentVisibility;
                ringMpb.SetColor(BaseColorPropId, poolFill);
                ringMpb.SetColor(RingColorPropId, poolRing);
                groundRingRenderer.SetPropertyBlock(ringMpb);
            }

            // Point light
            if (beaconLight != null)
            {
                beaconLight.enabled = enableBeaconLight && active;
                beaconLight.color = new Color(targetColor.r, targetColor.g, targetColor.b, 1f);
                beaconLight.range = beaconLightRange;
                float fullMult = isBagFull ? 1.45f : 1.0f;
                beaconLight.intensity = beaconLightIntensity * fullMult * Mathf.Lerp(0.85f, 1.18f, pulse) * currentVisibility * (1f + flashWeight * 0.6f);
            }
        }

        private static MeshRenderer ConfigureNoShadowRenderer(MeshRenderer mr)
        {
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return mr;
        }

        private static Mesh GetOrCreateCylinderMesh()
        {
            if (sharedCylinderMesh != null) return sharedCylinderMesh;

            const int segments = 24;
            Mesh mesh = new Mesh { name = "CartBeaconCylinderMesh" };
            Vector3[] verts = new Vector3[(segments + 1) * 2];
            Vector3[] norms = new Vector3[verts.Length];
            Vector2[] uvs = new Vector2[verts.Length];
            int[] tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float ang = u * Mathf.PI * 2f;
                float cx = Mathf.Cos(ang);
                float cz = Mathf.Sin(ang);
                Vector3 normal = new Vector3(cx, 0f, cz);

                int bottomIdx = i * 2;
                int topIdx = bottomIdx + 1;

                verts[bottomIdx] = new Vector3(cx, 0f, cz);
                verts[topIdx] = new Vector3(cx, 1f, cz);
                norms[bottomIdx] = normal;
                norms[topIdx] = normal;
                uvs[bottomIdx] = new Vector2(u, 0f);
                uvs[topIdx] = new Vector2(u, 1f);

                if (i < segments)
                {
                    int t = i * 6;
                    tris[t + 0] = bottomIdx;
                    tris[t + 1] = topIdx;
                    tris[t + 2] = bottomIdx + 2;

                    tris[t + 3] = topIdx;
                    tris[t + 4] = topIdx + 2;
                    tris[t + 5] = bottomIdx + 2;
                }
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            sharedCylinderMesh = mesh;
            return sharedCylinderMesh;
        }

        private static Mesh GetOrCreateQuadMesh()
        {
            if (sharedQuadMesh != null) return sharedQuadMesh;

            Mesh mesh = new Mesh { name = "CartBeaconGroundQuad" };
            mesh.vertices = new Vector3[]
            {
                new Vector3(-1f, 0f, -1f),
                new Vector3( 1f, 0f, -1f),
                new Vector3( 1f, 0f,  1f),
                new Vector3(-1f, 0f,  1f)
            };
            mesh.normals = new Vector3[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
            mesh.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateBounds();
            sharedQuadMesh = mesh;
            return sharedQuadMesh;
        }

        private void OnDrawGizmos()
        {
            Vector3 anchor = GetDeliveryTransform().position;
            Gizmos.color = new Color(1f, 0.85f, 0f, 0.85f);
            Gizmos.DrawWireSphere(anchor, deliveryRadius);
            Gizmos.DrawLine(anchor, anchor + Vector3.up * Mathf.Min(15f, beaconHeight));

            if (deliveryPoint != null && deliveryPoint != transform)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(deliveryPoint.position, 0.3f);
                Gizmos.DrawLine(transform.position, deliveryPoint.position);
            }
        }
    }
}
