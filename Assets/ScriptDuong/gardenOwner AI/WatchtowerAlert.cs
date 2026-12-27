using UnityEngine;
using ThiefPlayer;

namespace GardenOwnerAI
{
    /// <summary>
    /// Mounted on a Searchlight Watchtower. Sweeps a focused searchlight cone (Spot Light +
    /// volumetric light beam + ground search pool) across a defined orchard zone, rotates the
    /// searchlight model to match, and alerts all Garden Owners (OwnerPerception) whenever
    /// the Thief is caught inside the beam.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WatchtowerAlert : MonoBehaviour
    {
        public static float LastGlobalAlertTime { get; private set; } = -999f;
        public static string LastAlertSourceName { get; private set; } = string.Empty;

        [Header("Activation")]
        public bool watchtowerActive = true;

        [Header("Detection")]
        [Min(2f)] public float detectionRange = 26f;
        [Range(15f, 90f)] public float fovAngle = 32f;
        [Min(0.5f)] public float eyeHeight = 6.35f;
        [Min(0f)] public float lensForwardOffset = 0.45f;
        [Min(0f)] public float headLensHeightOffset = 0.82f;
        [Min(0.05f)] public float scanInterval = 0.12f;
        [Min(0.5f)] public float alertCooldown = 2.5f;
        [Min(0f)] public float alertTrackDuration = 1.6f;
        public LayerMask obstacleMask = ~0;
        public LayerMask groundMask = ~0;

        [Header("Search Area Sweep")]
        public bool sweepRotation = true;
        [Range(0f, 180f)] public float sweepAngle = 48f;
        [Min(0.05f)] public float sweepSpeed = 0.55f;
        [Range(8f, 65f)] public float minPitchAngle = 14f;
        [Range(8f, 65f)] public float maxPitchAngle = 32f;
        [Range(0.1f, 2f)] public float pitchSweepRatio = 0.53f;

        [Header("Searchlight Visuals & Model")]
        public Light searchLight;
        public Transform searchlightHead;
        [Tooltip("Yaw offset in degrees to align the searchlight model's front lens with +Z.")]
        public float modelYawOffset = 90f;
        public Material beamMaterial;
        public Material groundPoolMaterial;
        public bool showVolumetricBeam = true;
        public bool showGroundPool = true;
        [Min(1f)] public float idleLightIntensity = 260f;
        [Min(1f)] public float alertLightIntensity = 420f;
        public Color idleLightColor = new Color(1f, 0.90f, 0.62f, 1f);
        public Color alertLightColor = new Color(1f, 0.20f, 0.16f, 1f);
        public Color idleBeamColor = new Color(1f, 0.92f, 0.65f, 0.24f);
        public Color alertBeamColor = new Color(1f, 0.18f, 0.14f, 0.42f);
        public Color idlePoolColor = new Color(1f, 0.90f, 0.58f, 0.38f);
        public Color alertPoolColor = new Color(1f, 0.20f, 0.16f, 0.58f);

        [Header("Guard on Watchtower")]
        public bool spawnGuardVisual = true;
        public Transform guardVisual;
        public float guardPlatformHeight = 5.45f;

        public bool IsAlerting { get; private set; }

        private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
        private static readonly int RingColorPropId = Shader.PropertyToID("_RingColor");
        private static Mesh sharedConeMesh;
        private static Mesh sharedQuadMesh;

        private float baseYaw;
        private float currentYaw;
        private float currentPitch;
        private float nextScanTime;
        private float lastAlertTime = -999f;
        private float lastSpottedTime = -999f;
        private Vector3 lastSpottedPos;
        private float sweepPhase;

        private Transform beamTransform;
        private MeshRenderer beamRenderer;
        private Transform groundPoolTransform;
        private MeshRenderer groundPoolRenderer;
        private MaterialPropertyBlock beamMpb;
        private MaterialPropertyBlock poolMpb;
        private Color currentBeamColor;
        private Color currentPoolColor;

        private void Awake()
        {
            baseYaw = transform.eulerAngles.y;
            currentYaw = baseYaw;
            currentPitch = (minPitchAngle + maxPitchAngle) * 0.5f;
            sweepPhase = Random.Range(0f, Mathf.PI * 2f);
            currentBeamColor = idleBeamColor;
            currentPoolColor = idlePoolColor;

            FindSearchlightHeadIfMissing();
            EnsureSearchLight();
            EnsureVolumetricVisuals();
            ApplyActiveState();
        }

        public void ConfigureForLevel(bool active, float range, float speed, GameObject guardModelPrefab = null, RuntimeAnimatorController guardController = null)
        {
            watchtowerActive = active;
            detectionRange = Mathf.Max(8f, range);
            sweepSpeed = Mathf.Max(0.1f, speed);
            IsAlerting = false;
            lastSpottedTime = -999f;

            FindSearchlightHeadIfMissing();
            EnsureSearchLight();
            EnsureVolumetricVisuals();

            if (searchLight != null)
            {
                searchLight.range = detectionRange + 10f;
                searchLight.spotAngle = fovAngle;
                searchLight.innerSpotAngle = fovAngle * 0.62f;
            }

            if (spawnGuardVisual && active && guardVisual == null && guardModelPrefab != null)
            {
                GameObject guard = Instantiate(guardModelPrefab, transform);
                guard.name = "Watchtower_GuardVisual";
                guard.transform.localPosition = new Vector3(0f, guardPlatformHeight, 0f);
                guard.transform.localRotation = Quaternion.identity;
                guard.transform.localScale = Vector3.one;

                foreach (Collider c in guard.GetComponentsInChildren<Collider>(true))
                    Destroy(c);

                if (guardController != null)
                {
                    Animator anim = guard.GetComponentInChildren<Animator>(true);
                    if (anim == null) anim = guard.AddComponent<Animator>();
                    anim.runtimeAnimatorController = guardController;
                    anim.applyRootMotion = false;
                }
                guardVisual = guard.transform;
            }

            ApplyActiveState();
        }

        private void FindSearchlightHeadIfMissing()
        {
            if (searchlightHead != null) return;
            Transform existing = transform.Find("Watchtower_SearchlightModel");
            if (existing != null)
                searchlightHead = existing;
        }

        private void ApplyActiveState()
        {
            if (searchLight != null) searchLight.enabled = watchtowerActive;
            if (beamRenderer != null) beamRenderer.enabled = watchtowerActive && showVolumetricBeam;
            if (groundPoolRenderer != null) groundPoolRenderer.enabled = watchtowerActive && showGroundPool;
            if (guardVisual != null) guardVisual.gameObject.SetActive(watchtowerActive && spawnGuardVisual);
        }

        private void EnsureSearchLight()
        {
            if (searchLight == null)
            {
                Transform existing = transform.Find("Watchtower_SearchLight");
                if (existing != null)
                    searchLight = existing.GetComponent<Light>();
            }

            if (searchLight == null)
            {
                GameObject go = new GameObject("Watchtower_SearchLight");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, eyeHeight, 0f);
                go.transform.localRotation = Quaternion.Euler((minPitchAngle + maxPitchAngle) * 0.5f, 0f, 0f);
                searchLight = go.AddComponent<Light>();
            }

            searchLight.type = LightType.Spot;
            searchLight.range = detectionRange + 10f;
            searchLight.spotAngle = fovAngle;
            searchLight.innerSpotAngle = fovAngle * 0.62f;
            searchLight.intensity = idleLightIntensity;
            searchLight.color = idleLightColor;
            searchLight.shadows = LightShadows.None;
        }

        private void EnsureVolumetricVisuals()
        {
            if (beamMpb == null) beamMpb = new MaterialPropertyBlock();
            if (poolMpb == null) poolMpb = new MaterialPropertyBlock();

            if (showVolumetricBeam && searchLight != null)
            {
                Transform existingBeam = searchLight.transform.Find("Watchtower_BeamMesh");
                if (existingBeam == null)
                {
                    GameObject beamGo = new GameObject("Watchtower_BeamMesh");
                    beamGo.transform.SetParent(searchLight.transform, false);
                    beamGo.transform.localPosition = Vector3.zero;
                    beamGo.transform.localRotation = Quaternion.identity;
                    beamGo.layer = 0;

                    MeshFilter mf = beamGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = GetOrCreateConeMesh();

                    beamRenderer = beamGo.AddComponent<MeshRenderer>();
                    beamRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    beamRenderer.receiveShadows = false;
                    beamRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    beamRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                    beamTransform = beamGo.transform;
                }
                else
                {
                    beamTransform = existingBeam;
                    beamRenderer = existingBeam.GetComponent<MeshRenderer>();
                    MeshFilter mf = existingBeam.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh == null) mf.sharedMesh = GetOrCreateConeMesh();
                }

                if (beamRenderer != null)
                {
                    if (beamMaterial == null)
                    {
                        Shader s = Shader.Find("Custom/SearchlightBeam");
                        if (s != null) beamMaterial = new Material(s);
                    }
                    if (beamMaterial != null) beamRenderer.sharedMaterial = beamMaterial;
                }
            }

            if (showGroundPool)
            {
                Transform existingPool = transform.Find("Watchtower_GroundPool");
                if (existingPool == null)
                {
                    GameObject poolGo = new GameObject("Watchtower_GroundPool");
                    poolGo.transform.SetParent(transform, false);
                    poolGo.layer = 0;

                    MeshFilter mf = poolGo.AddComponent<MeshFilter>();
                    mf.sharedMesh = GetOrCreateQuadMesh();

                    groundPoolRenderer = poolGo.AddComponent<MeshRenderer>();
                    groundPoolRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    groundPoolRenderer.receiveShadows = false;
                    groundPoolRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    groundPoolRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                    groundPoolTransform = poolGo.transform;
                }
                else
                {
                    groundPoolTransform = existingPool;
                    groundPoolRenderer = existingPool.GetComponent<MeshRenderer>();
                    MeshFilter mf = existingPool.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh == null) mf.sharedMesh = GetOrCreateQuadMesh();
                }

                if (groundPoolRenderer != null)
                {
                    if (groundPoolMaterial == null)
                    {
                        Shader s = Shader.Find("Custom/SearchlightGroundPool");
                        if (s != null) groundPoolMaterial = new Material(s);
                    }
                    if (groundPoolMaterial != null) groundPoolRenderer.sharedMaterial = groundPoolMaterial;
                }
            }
        }

        private void Update()
        {
            if (!watchtowerActive)
            {
                IsAlerting = false;
                return;
            }

            float targetYaw = baseYaw;
            float targetPitch = (minPitchAngle + maxPitchAngle) * 0.5f;

            bool trackingTarget = (Time.time - lastSpottedTime) <= alertTrackDuration;
            if (trackingTarget)
            {
                Vector3 pivotWorld = GetBeamPivotWorld();
                Vector3 toTarget = lastSpottedPos - pivotWorld;
                if (toTarget.sqrMagnitude > 0.01f)
                {
                    Quaternion lookRot = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                    Vector3 euler = lookRot.eulerAngles;
                    targetYaw = euler.y;
                    targetPitch = Mathf.Clamp(NormalizeAngle(euler.x), 8f, 65f);
                }
            }
            else if (sweepRotation)
            {
                float t = Time.time * sweepSpeed + sweepPhase;
                targetYaw = baseYaw + Mathf.Sin(t) * sweepAngle;
                float pitch01 = 0.5f + 0.5f * Mathf.Sin(t * pitchSweepRatio + 0.8f);
                targetPitch = Mathf.Lerp(minPitchAngle, maxPitchAngle, pitch01);
            }

            float lerpSpeed = trackingTarget ? 10f : 6f;
            currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, Time.deltaTime * lerpSpeed);
            currentPitch = Mathf.Lerp(currentPitch, targetPitch, Time.deltaTime * lerpSpeed);

            UpdateTransformsAndVisuals(trackingTarget);

            if (Time.time < nextScanTime) return;
            nextScanTime = Time.time + scanInterval;

            ScanForThief();
        }

        private Vector3 GetBeamPivotWorld()
        {
            if (searchlightHead != null)
                return searchlightHead.position + Vector3.up * headLensHeightOffset;
            return transform.TransformPoint(new Vector3(0f, eyeHeight, 0f));
        }

        private void UpdateTransformsAndVisuals(bool alertVisual)
        {
            Vector3 pivotWorld = GetBeamPivotWorld();
            Quaternion beamRot = Quaternion.Euler(currentPitch, currentYaw, 0f);
            Vector3 beamForward = beamRot * Vector3.forward;
            Vector3 horizontalForward = Quaternion.Euler(0f, currentYaw, 0f) * Vector3.forward;

            if (searchlightHead != null)
            {
                searchlightHead.rotation = Quaternion.Euler(0f, currentYaw + modelYawOffset, 0f);
            }

            if (guardVisual != null)
            {
                guardVisual.rotation = Quaternion.Euler(0f, currentYaw, 0f);
            }

            bool isRed = IsAlerting || alertVisual;
            float pulse = isRed ? (0.85f + 0.25f * Mathf.Sin(Time.time * 14f)) : 1f;

            if (searchLight != null)
            {
                searchLight.transform.position = pivotWorld + horizontalForward * lensForwardOffset;
                searchLight.transform.rotation = beamRot;
                searchLight.spotAngle = fovAngle;
                searchLight.innerSpotAngle = fovAngle * 0.62f;
                searchLight.range = detectionRange + 10f;
                searchLight.color = Color.Lerp(searchLight.color, isRed ? alertLightColor : idleLightColor, Time.deltaTime * 10f);
                searchLight.intensity = Mathf.Lerp(searchLight.intensity, (isRed ? alertLightIntensity : idleLightIntensity) * pulse, Time.deltaTime * 10f);
            }

            // Raycast along beam center to stop the volumetric cone cleanly at the ground/obstacle
            float beamLen = detectionRange;
            Vector3 beamOrigin = searchLight != null ? searchLight.transform.position : pivotWorld;
            bool hitGround = false;
            RaycastHit groundHit = default;

            if (Physics.Raycast(beamOrigin, beamForward, out RaycastHit hit, detectionRange + 8f, groundMask, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(transform))
                {
                    beamLen = Mathf.Clamp(hit.distance, 2f, detectionRange + 4f);
                    hitGround = true;
                    groundHit = hit;
                }
            }

            float halfAngleRad = fovAngle * 0.5f * Mathf.Deg2Rad;
            float farRadius = Mathf.Max(0.8f, Mathf.Tan(halfAngleRad) * beamLen);

            if (beamTransform != null && beamRenderer != null && showVolumetricBeam)
            {
                beamTransform.localPosition = Vector3.zero;
                beamTransform.localRotation = Quaternion.identity;
                // Divide out parent lossyScale so world dimensions match spotlight cone accurately
                Vector3 parentScale = beamTransform.parent != null ? beamTransform.parent.lossyScale : Vector3.one;
                float sx = parentScale.x > 0.001f ? farRadius / parentScale.x : farRadius;
                float sy = parentScale.y > 0.001f ? farRadius / parentScale.y : farRadius;
                float sz = parentScale.z > 0.001f ? beamLen / parentScale.z : beamLen;
                beamTransform.localScale = new Vector3(sx, sy, sz);

                Color targetBeamCol = isRed ? alertBeamColor : idleBeamColor;
                currentBeamColor = Color.Lerp(currentBeamColor, targetBeamCol, Time.deltaTime * 10f);
                Color finalBeam = currentBeamColor;
                finalBeam.a *= pulse;
                beamMpb.SetColor(BaseColorPropId, finalBeam);
                beamRenderer.SetPropertyBlock(beamMpb);
            }

            if (groundPoolTransform != null && groundPoolRenderer != null && showGroundPool)
            {
                groundPoolRenderer.enabled = watchtowerActive && hitGround;
                if (hitGround)
                {
                    groundPoolTransform.position = groundHit.point + groundHit.normal * 0.07f;
                    groundPoolTransform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(beamForward, groundHit.normal).normalized, groundHit.normal) * Quaternion.Euler(90f, 0f, 0f);

                    float poolDiameter = farRadius * 2.0f;
                    // Account for oblique projection slightly elongating the ellipse on the ground
                    float cosIncidence = Mathf.Clamp(Vector3.Dot(-beamForward, groundHit.normal), 0.35f, 1f);
                    float poolLength = poolDiameter / cosIncidence;

                    Vector3 parentScale = transform.lossyScale;
                    float px = parentScale.x > 0.001f ? poolDiameter / parentScale.x : poolDiameter;
                    float py = parentScale.z > 0.001f ? poolLength / parentScale.z : poolLength;
                    groundPoolTransform.localScale = new Vector3(px, py, 1f);

                    Color targetPoolCol = isRed ? alertPoolColor : idlePoolColor;
                    currentPoolColor = Color.Lerp(currentPoolColor, targetPoolCol, Time.deltaTime * 10f);
                    Color ringCol = currentPoolColor;
                    ringCol.a = Mathf.Clamp01(currentPoolColor.a * 1.5f * pulse);
                    poolMpb.SetColor(BaseColorPropId, currentPoolColor);
                    poolMpb.SetColor(RingColorPropId, ringCol);
                    groundPoolRenderer.SetPropertyBlock(poolMpb);
                }
            }
        }

        private void ScanForThief()
        {
            IsAlerting = false;
            Vector3 beamOrigin = searchLight != null ? searchLight.transform.position : GetBeamPivotWorld();
            Vector3 beamForward = searchLight != null
                ? searchLight.transform.forward
                : (Quaternion.Euler(currentPitch, currentYaw, 0f) * Vector3.forward);
            float halfAngle = fovAngle * 0.5f;

            foreach (GardenPlayer candidate in GardenPlayer.ActivePlayers)
            {
                if (candidate == null || !candidate.IsAlive || candidate.IsIncapacitated) continue;
                var thiefCtrl = candidate.GetComponent<ThiefPlayerController>();
                var thiefAI = candidate.GetComponent<MangoThiefAI.ThiefAI>();
                if (thiefCtrl == null && thiefAI == null) continue;

                // Safe if hidden inside a bush or perched up in a mango tree
                if (thiefCtrl != null && (thiefCtrl.IsHiddenInBush || thiefCtrl.IsPerchedInTree))
                    continue;

                float effectiveRange = (thiefCtrl != null && thiefCtrl.IsCrouching)
                    ? detectionRange * 0.85f
                    : detectionRange;

                // Check chest and lower-body sample points against the actual 3D spotlight cone
                Vector3 chestPos = candidate.transform.position + Vector3.up * 1.15f;
                Vector3 waistPos = candidate.transform.position + Vector3.up * 0.45f;

                bool hitByBeam = IsPointIlluminated(beamOrigin, beamForward, halfAngle, effectiveRange, chestPos, candidate.transform)
                              || IsPointIlluminated(beamOrigin, beamForward, halfAngle, effectiveRange, waistPos, candidate.transform);

                if (!hitByBeam) continue;

                IsAlerting = true;
                lastSpottedTime = Time.time;
                lastSpottedPos = chestPos;
                LastGlobalAlertTime = Time.time;
                LastAlertSourceName = name;

                if (Time.time - lastAlertTime >= alertCooldown)
                {
                    lastAlertTime = Time.time;
                    AlertOwners(candidate, candidate.transform.position);
                }
                break;
            }
        }

        private bool IsPointIlluminated(Vector3 origin, Vector3 forward, float halfAngleDeg, float maxRange, Vector3 point, Transform targetRoot)
        {
            Vector3 toPoint = point - origin;
            float dist = toPoint.magnitude;
            if (dist < 0.1f || dist > maxRange) return false;

            float angle = Vector3.Angle(forward, toPoint);
            if (angle > halfAngleDeg) return false;

            // Obstacles (trees, boulders, house) block the searchlight beam
            if (Physics.Linecast(origin, point, out RaycastHit hit, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(targetRoot) && !hit.transform.IsChildOf(transform))
                    return false;
            }

            return true;
        }

        private void AlertOwners(GardenPlayer thief, Vector3 pos)
        {
            GameAudioManager.Play3D(GameSoundId.WatchtowerAlarm, transform.position);
            var perceptions = FindObjectsByType<OwnerPerception>(FindObjectsSortMode.None);
            foreach (var p in perceptions)
            {
                if (p != null && p.isActiveAndEnabled)
                    p.ReportExternalSighting(thief, pos);
            }
            Debug.Log($"[WatchtowerAlert] Searchlight {name} illuminated Thief at {pos} and alerted Garden Owner!", this);
        }

        public static void ResetGlobalAlert()
        {
            LastGlobalAlertTime = -999f;
            LastAlertSourceName = string.Empty;
        }

        private static float NormalizeAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }

        private static Mesh GetOrCreateConeMesh()
        {
            if (sharedConeMesh != null) return sharedConeMesh;

            const int segments = 28;
            const float nearRadiusNormalized = 0.08f; // Small lens aperture at apex

            Mesh mesh = new Mesh { name = "SearchlightConeMesh" };
            int vertCount = (segments + 1) * 2;
            Vector3[] verts = new Vector3[vertCount];
            Vector3[] norms = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            int[] tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float u = (float)i / segments;
                float rad = u * Mathf.PI * 2f;
                float c = Mathf.Cos(rad);
                float s = Mathf.Sin(rad);

                Vector3 radial = new Vector3(c, s, 0f);
                Vector3 normal = new Vector3(c, s, -0.35f).normalized;

                int nearIdx = i * 2;
                int farIdx = nearIdx + 1;

                verts[nearIdx] = radial * nearRadiusNormalized;
                norms[nearIdx] = normal;
                uvs[nearIdx] = new Vector2(u, 0f);

                verts[farIdx] = new Vector3(c, s, 1f);
                norms[farIdx] = normal;
                uvs[farIdx] = new Vector2(u, 1f);

                if (i < segments)
                {
                    int t = i * 6;
                    tris[t + 0] = nearIdx;
                    tris[t + 1] = farIdx;
                    tris[t + 2] = farIdx + 2;

                    tris[t + 3] = nearIdx;
                    tris[t + 4] = farIdx + 2;
                    tris[t + 5] = nearIdx + 2;
                }
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            sharedConeMesh = mesh;
            return sharedConeMesh;
        }

        private static Mesh GetOrCreateQuadMesh()
        {
            if (sharedQuadMesh != null) return sharedQuadMesh;

            Mesh mesh = new Mesh { name = "SearchlightPoolQuad" };
            mesh.vertices = new Vector3[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
            mesh.normals = new Vector3[]
            {
                Vector3.back, Vector3.back, Vector3.back, Vector3.back
            };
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

        private void OnDrawGizmosSelected()
        {
            Vector3 pivot = GetBeamPivotWorld();
            float yaw = Application.isPlaying ? currentYaw : transform.eulerAngles.y;
            float pitch = Application.isPlaying ? currentPitch : (minPitchAngle + maxPitchAngle) * 0.5f;

            // Draw sweep sector arc
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.45f);
            Vector3 leftEdge = Quaternion.Euler(minPitchAngle, transform.eulerAngles.y - sweepAngle, 0f) * Vector3.forward;
            Vector3 rightEdge = Quaternion.Euler(minPitchAngle, transform.eulerAngles.y + sweepAngle, 0f) * Vector3.forward;
            Gizmos.DrawRay(pivot, leftEdge * detectionRange);
            Gizmos.DrawRay(pivot, rightEdge * detectionRange);

            // Draw current spotlight cone
            Gizmos.color = IsAlerting ? Color.red : Color.yellow;
            Quaternion beamRot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 fwd = beamRot * Vector3.forward;
            Vector3 up = beamRot * Vector3.up;
            Vector3 right = beamRot * Vector3.right;
            float r = Mathf.Tan(fovAngle * 0.5f * Mathf.Deg2Rad) * detectionRange;
            Vector3 endCenter = pivot + fwd * detectionRange;
            Gizmos.DrawLine(pivot, endCenter + up * r);
            Gizmos.DrawLine(pivot, endCenter - up * r);
            Gizmos.DrawLine(pivot, endCenter + right * r);
            Gizmos.DrawLine(pivot, endCenter - right * r);
        }
    }
}
