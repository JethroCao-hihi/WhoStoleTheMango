using UnityEngine;
using ThiefPlayer;

namespace GardenOwnerAI
{
    /// <summary>
    /// Mounted on a Watchtower. Sweeps a spotlight across the garden with a visible
    /// Watchtower Guard on top, and alerts all Garden Owners (OwnerPerception) if
    /// the Thief is spotted outside cover.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WatchtowerAlert : MonoBehaviour
    {
        public static float LastGlobalAlertTime { get; private set; } = -999f;
        public static string LastAlertSourceName { get; private set; } = string.Empty;

        [Header("Activation")]
        public bool watchtowerActive = true;

        [Header("Detection")]
        [Min(2f)] public float detectionRange = 22f;
        [Range(15f, 120f)] public float fovAngle = 55f;
        [Min(0.5f)] public float eyeHeight = 6.5f;
        [Min(0.1f)] public float scanInterval = 0.2f;
        [Min(0.5f)] public float alertCooldown = 3f;
        public LayerMask obstacleMask = ~0;

        [Header("Sweep")]
        public bool sweepRotation = true;
        [Range(0f, 80f)] public float sweepAngle = 42f;
        [Min(0.05f)] public float sweepSpeed = 0.55f;

        [Header("Spotlight & Guard")]
        public Light searchLight;
        public Transform guardVisual;
        public float guardPlatformHeight = 5.45f;
        public Color idleLightColor = new Color(1f, 0.88f, 0.58f);
        public Color alertLightColor = new Color(1f, 0.22f, 0.18f);

        public bool IsAlerting { get; private set; }

        private float baseYaw;
        private float nextScanTime;
        private float lastAlertTime = -999f;
        private float sweepPhase;

        private void Awake()
        {
            baseYaw = transform.eulerAngles.y;
            sweepPhase = Random.Range(0f, Mathf.PI * 2f);
            EnsureSearchLight();
            ApplyActiveState();
        }

        public void ConfigureForLevel(bool active, float range, float speed, GameObject guardModelPrefab = null, RuntimeAnimatorController guardController = null)
        {
            watchtowerActive = active;
            detectionRange = Mathf.Max(5f, range);
            sweepSpeed = Mathf.Max(0.1f, speed);
            IsAlerting = false;

            EnsureSearchLight();
            if (searchLight != null)
            {
                searchLight.range = detectionRange + 6f;
                searchLight.spotAngle = fovAngle;
            }

            if (active && guardVisual == null && guardModelPrefab != null)
            {
                GameObject guard = Instantiate(guardModelPrefab, transform);
                guard.name = "Watchtower_GuardVisual";
                guard.transform.localPosition = new Vector3(0f, guardPlatformHeight, 0f);
                guard.transform.localRotation = Quaternion.identity;
                guard.transform.localScale = Vector3.one;

                // Remove any physics colliders on the decorative lookout guard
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

        private void ApplyActiveState()
        {
            if (searchLight != null) searchLight.enabled = watchtowerActive;
            if (guardVisual != null) guardVisual.gameObject.SetActive(watchtowerActive);
        }

        private void EnsureSearchLight()
        {
            if (searchLight != null) return;
            Transform existing = transform.Find("Watchtower_SearchLight");
            if (existing != null)
            {
                searchLight = existing.GetComponent<Light>();
                if (searchLight != null) return;
            }

            GameObject go = new GameObject("Watchtower_SearchLight");
            go.transform.SetParent(transform);
            go.transform.localPosition = new Vector3(0f, eyeHeight, 0f);
            go.transform.localRotation = Quaternion.Euler(24f, 0f, 0f);

            searchLight = go.AddComponent<Light>();
            searchLight.type = LightType.Spot;
            searchLight.range = detectionRange + 6f;
            searchLight.spotAngle = fovAngle;
            searchLight.intensity = 18f;
            searchLight.color = idleLightColor;
            searchLight.shadows = LightShadows.None;
        }

        private void Update()
        {
            if (!watchtowerActive)
            {
                IsAlerting = false;
                return;
            }

            float currentYaw = baseYaw;
            if (sweepRotation)
                currentYaw = baseYaw + Mathf.Sin(Time.time * sweepSpeed + sweepPhase) * sweepAngle;

            if (searchLight != null)
            {
                searchLight.transform.rotation = Quaternion.Euler(24f, currentYaw, 0f);
                searchLight.color = Color.Lerp(searchLight.color, IsAlerting ? alertLightColor : idleLightColor, Time.deltaTime * 8f);
                searchLight.intensity = Mathf.Lerp(searchLight.intensity, IsAlerting ? 28f : 18f, Time.deltaTime * 8f);
            }

            if (guardVisual != null)
                guardVisual.rotation = Quaternion.Euler(0f, currentYaw, 0f);

            if (Time.time < nextScanTime) return;
            nextScanTime = Time.time + scanInterval;

            ScanForThief(currentYaw);
        }

        private void ScanForThief(float currentYaw)
        {
            IsAlerting = false;
            Vector3 eyePos = transform.position + Vector3.up * eyeHeight;
            Vector3 scanForward = Quaternion.Euler(0f, currentYaw, 0f) * Vector3.forward;

            foreach (GardenPlayer candidate in GardenPlayer.ActivePlayers)
            {
                if (candidate == null || !candidate.IsAlive || candidate.IsIncapacitated) continue;
                var thiefCtrl = candidate.GetComponent<ThiefPlayerController>();
                var thiefAI = candidate.GetComponent<MangoThiefAI.ThiefAI>();
                if (thiefCtrl == null && thiefAI == null) continue;

                // Safe if hidden in bush or perched in tree
                if (thiefCtrl != null && (thiefCtrl.IsHiddenInBush || thiefCtrl.IsPerchedInTree))
                    continue;

                float effectiveRange = (thiefCtrl != null && thiefCtrl.IsCrouching)
                    ? detectionRange * 0.7f
                    : detectionRange;

                Vector3 targetPos = candidate.transform.position + Vector3.up * 1.1f;
                Vector3 toTarget = targetPos - eyePos;
                float dist = toTarget.magnitude;
                if (dist > effectiveRange) continue;

                Vector3 flatDir = new Vector3(toTarget.x, 0f, toTarget.z);
                if (flatDir.sqrMagnitude < 0.001f) continue;

                if (Vector3.Angle(scanForward, flatDir) > fovAngle * 0.5f) continue;

                // Obstacles (boulders, trees, house) block the spotlight
                if (Physics.Linecast(eyePos, targetPos, out RaycastHit hit, obstacleMask, QueryTriggerInteraction.Ignore))
                {
                    if (!hit.transform.IsChildOf(candidate.transform) && !hit.transform.IsChildOf(transform))
                        continue;
                }

                IsAlerting = true;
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

        private void AlertOwners(GardenPlayer thief, Vector3 pos)
        {
            var perceptions = FindObjectsByType<OwnerPerception>(FindObjectsSortMode.None);
            foreach (var p in perceptions)
            {
                if (p != null && p.isActiveAndEnabled)
                    p.ReportExternalSighting(thief, pos);
            }
            Debug.Log($"[WatchtowerAlert] {name} spotted Thief at {pos} and alerted Garden Owner!", this);
        }

        public static void ResetGlobalAlert()
        {
            LastGlobalAlertTime = -999f;
            LastAlertSourceName = string.Empty;
        }
    }
}
