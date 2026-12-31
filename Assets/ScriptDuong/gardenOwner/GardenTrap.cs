using System;
using System.Collections.Generic;
using UnityEngine;
using GardenOwnerAI;
using ThiefPlayer;

/// <summary>
/// Laser Proximity Alarm Trap placed by the Garden Owner.
/// After arming, whenever a thief approaches within detectionRadius, the device flashes red,
/// sounds an alarm, and alerts the Garden Owner (both AI perception and human Owner HUD/waypoint).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SphereCollider), typeof(Rigidbody))]
public class GardenTrap : MonoBehaviour
{
    public static event Action<GardenTrap, GardenPlayer, Vector3> OnAlarmTriggered;
    public static float LastGlobalAlarmTime { get; private set; } = -999f;
    public static Vector3 LastAlarmPosition { get; private set; }
    public static GardenPlayer LastAlarmOwner { get; private set; }

    private static readonly HashSet<GardenTrap> activeTraps = new HashSet<GardenTrap>();
    public static IEnumerable<GardenTrap> ActiveTraps => activeTraps;

    [Header("Alarm Sensor Settings")]
    [Min(0f)] public float armDelay = 0.5f;
    [Min(0.8f)] public float detectionRadius = 4.2f;
    [Min(0.5f)] public float alarmDuration = 4.0f;
    [Min(0.5f)] public float alertCooldown = 3.5f;
    [Min(0.1f)] public float lifetime = 45f;
    [Tooltip("If true, the trap destroys itself after its first alarm finishes. If false, it guards the area until lifetime expires.")]
    public bool consumeAfterAlarm = false;
    [Tooltip("Check line-of-sight against obstacles so thieves behind solid walls do not trigger the sensor.")]
    public bool requireLineOfSight = true;
    public LayerMask obstacleMask;

    [Header("Optional Legacy Effects (0 = Alarm Only)")]
    [Min(0f)] public float rootDuration = 0f;
    [Min(0f)] public float damage = 0f;

    [Header("Laser Alarm Visuals")]
    public Light alarmLight;
    public bool showSensorRing = true;
    public Color armingColor = new Color(1f, 0.78f, 0.20f, 1f);
    public Color armedColor = new Color(0.18f, 1f, 0.48f, 1f);
    public Color alarmColor = new Color(1f, 0.12f, 0.10f, 1f);
    [Min(0.1f)] public float idleLightIntensity = 1.6f;
    [Min(0.1f)] public float alarmLightIntensity = 7.5f;

    public bool IsArmed => Time.time >= armedAt;
    public bool IsAlarming => Time.time < alarmUntil;
    public GardenPlayer Owner => owner;

    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorPropId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");
    private static readonly int RingColorPropId = Shader.PropertyToID("_RingColor");
    private static Mesh sharedRingQuad;

    private SphereCollider triggerCollider;
    private GardenPlayer owner;
    private float armedAt;
    private float alarmUntil = -999f;
    private float nextAlertTime = -999f;
    private float nextScanTime;
    private bool consumed;

    private readonly List<Renderer> emitterRenderers = new List<Renderer>();
    private MaterialPropertyBlock emitterMpb;
    private Transform sensorRingTransform;
    private MeshRenderer sensorRingRenderer;
    private MaterialPropertyBlock ringMpb;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OnAlarmTriggered = null;
        activeTraps.Clear();
        ResetGlobalAlarm();
    }

    public static void ResetGlobalAlarm()
    {
        LastGlobalAlarmTime = -999f;
        LastAlarmPosition = Vector3.zero;
        LastAlarmOwner = null;
    }

    private void Awake()
    {
        triggerCollider = GetComponent<SphereCollider>();
        triggerCollider.isTrigger = true;
        triggerCollider.radius = Mathf.Max(0.8f, detectionRadius);

        Rigidbody body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        if (obstacleMask.value == 0)
        {
            int obstacleLayer = LayerMask.NameToLayer("GardenObstacle");
            if (obstacleLayer >= 0)
                obstacleMask = 1 << obstacleLayer;
        }

        CacheVisualComponents();
    }

    private void OnEnable() => activeTraps.Add(this);
    private void OnDisable() => activeTraps.Remove(this);

    public void Initialize(GardenPlayer source)
    {
        owner = source;
        armedAt = Time.time + armDelay;
        alarmUntil = -999f;
        nextAlertTime = -999f;
        consumed = false;

        if (triggerCollider != null)
            triggerCollider.radius = Mathf.Max(0.8f, detectionRadius);

        if (lifetime > 0f)
            Destroy(gameObject, lifetime);

        GameAudioManager.Play3D(GameSoundId.OwnerTrapPlace, transform.position);
        UpdateVisuals();
    }

    private void Update()
    {
        if (!consumed && IsArmed && Time.time >= nextScanTime)
        {
            nextScanTime = Time.time + 0.15f;
            ScanNearbyThieves();
        }

        UpdateVisuals();
    }

    private void OnTriggerEnter(Collider other) => TryTriggerFromCollider(other);
    private void OnTriggerStay(Collider other) => TryTriggerFromCollider(other);

    private void TryTriggerFromCollider(Collider other)
    {
        if (consumed || !IsArmed || Time.time < nextAlertTime) return;
        GardenPlayer target = other.GetComponentInParent<GardenPlayer>();
        if (target == null) return;
        TryTriggerAlarm(target);
    }

    private void ScanNearbyThieves()
    {
        if (Time.time < nextAlertTime) return;
        float radiusSqr = detectionRadius * detectionRadius;

        foreach (GardenPlayer candidate in GardenPlayer.ActivePlayers)
        {
            if (candidate == null || !candidate.CanBeTargetedBy(owner)) continue;
            Vector3 delta = candidate.transform.position - transform.position;
            if (Mathf.Abs(delta.y) > 2.4f) continue;
            delta.y = 0f;
            if (delta.sqrMagnitude > radiusSqr) continue;

            if (TryTriggerAlarm(candidate))
                break;
        }
    }

    private bool TryTriggerAlarm(GardenPlayer target)
    {
        if (consumed || !IsArmed || Time.time < nextAlertTime) return false;
        if (target == null || !target.CanBeTargetedBy(owner)) return false;

        // Ignore thieves perched high up in trees or completely hidden in bushes.
        ThiefPlayerController thiefCtrl = target.GetComponent<ThiefPlayerController>();
        if (thiefCtrl != null && thiefCtrl.IsPerchedInTree) return false;

        if (Mathf.Abs(target.transform.position.y - transform.position.y) > 2.4f)
            return false;

        if (requireLineOfSight && obstacleMask.value != 0)
        {
            Vector3 sensorOrigin = transform.position + Vector3.up * 0.35f;
            Vector3 targetCenter = target.transform.position + Vector3.up * 0.9f;
            if (Physics.Linecast(sensorOrigin, targetCenter, out RaycastHit hit, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(target.transform) && !hit.transform.IsChildOf(transform))
                    return false;
            }
        }

        TriggerAlarm(target);
        return true;
    }

    private void TriggerAlarm(GardenPlayer target)
    {
        alarmUntil = Time.time + alarmDuration;
        nextAlertTime = Time.time + alertCooldown;

        Vector3 alertPos = target.transform.position;
        LastGlobalAlarmTime = Time.time;
        LastAlarmPosition = alertPos;
        LastAlarmOwner = owner;

        // Play alarm siren + crisp sensor trigger beep
        GameAudioManager.Play3D(GameSoundId.WatchtowerAlarm, transform.position, 1.0f);
        GameAudioManager.Play3D(GameSoundId.OwnerTrapSnap, transform.position, 0.55f);

        // Alert all Garden Owner AI perceptions immediately
        OwnerPerception[] perceptions = FindObjectsByType<OwnerPerception>(FindObjectsSortMode.None);
        for (int i = 0; i < perceptions.Length; i++)
        {
            OwnerPerception p = perceptions[i];
            if (p != null && p.isActiveAndEnabled)
                p.ReportExternalSighting(target, alertPos);
        }

        OnAlarmTriggered?.Invoke(this, target, alertPos);
        Debug.Log($"[GardenTrap] BẪY BÁO ĐỘNG phát hiện {target.name} tại {alertPos}! Đã báo cho Chủ vườn!", this);

        // Optional legacy damage/root if explicitly configured > 0 in Inspector
        if (rootDuration > 0f) target.Root(rootDuration);
        if (damage > 0f) target.TakeDamage(damage);

        if (consumeAfterAlarm)
        {
            consumed = true;
            Destroy(gameObject, Mathf.Max(0.4f, alarmDuration));
        }
    }

    private void CacheVisualComponents()
    {
        emitterMpb = new MaterialPropertyBlock();
        ringMpb = new MaterialPropertyBlock();

        if (alarmLight == null)
        {
            alarmLight = GetComponentInChildren<Light>(true);
            if (alarmLight == null)
            {
                GameObject lightGo = new GameObject("AlarmLight");
                lightGo.transform.SetParent(transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.32f, 0f);
                alarmLight = lightGo.AddComponent<Light>();
                alarmLight.type = LightType.Point;
                alarmLight.shadows = LightShadows.None;
            }
        }

        alarmLight.range = Mathf.Max(4f, detectionRadius * 1.4f);

        emitterRenderers.Clear();
        Renderer[] allRenderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < allRenderers.Length; i++)
        {
            Renderer r = allRenderers[i];
            if (r == null || r.name == "Trap_SensorRing") continue;

            Material mat = r.sharedMaterial;
            if (mat != null && (
                mat.name.IndexOf("emitter", StringComparison.OrdinalIgnoreCase) >= 0 ||
                mat.name.IndexOf("laser2", StringComparison.OrdinalIgnoreCase) >= 0 ||
                mat.IsKeywordEnabled("_EMISSION")))
            {
                emitterRenderers.Add(r);
            }
        }

        if (showSensorRing)
            EnsureSensorRing();
    }

    private void EnsureSensorRing()
    {
        Transform existing = transform.Find("Trap_SensorRing");
        if (existing != null)
        {
            sensorRingTransform = existing;
            sensorRingRenderer = existing.GetComponent<MeshRenderer>();
        }
        else
        {
            Shader ringShader = Shader.Find("Custom/SearchlightGroundPool");
            if (ringShader == null) return;

            GameObject ringGo = new GameObject("Trap_SensorRing");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            ringGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            MeshFilter mf = ringGo.AddComponent<MeshFilter>();
            mf.sharedMesh = GetOrCreateRingQuad();

            sensorRingRenderer = ringGo.AddComponent<MeshRenderer>();
            sensorRingRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sensorRingRenderer.receiveShadows = false;
            sensorRingRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            sensorRingRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            sensorRingRenderer.sharedMaterial = new Material(ringShader);
            sensorRingTransform = ringGo.transform;
        }

        if (sensorRingTransform != null)
        {
            float diameter = detectionRadius * 2f;
            sensorRingTransform.localScale = new Vector3(diameter, diameter, 1f);
        }
    }

    private void UpdateVisuals()
    {
        bool armed = IsArmed;
        bool alarming = IsAlarming;

        Color activeColor;
        float lightIntensity;
        float emissionBoost;
        float ringAlpha;

        if (alarming)
        {
            float flash = 0.5f + 0.5f * Mathf.Sin(Time.time * 22f);
            activeColor = alarmColor;
            lightIntensity = Mathf.Lerp(alarmLightIntensity * 0.25f, alarmLightIntensity, flash);
            emissionBoost = Mathf.Lerp(1.2f, 5.0f, flash);
            ringAlpha = Mathf.Lerp(0.18f, 0.52f, flash);
        }
        else if (armed)
        {
            float breath = 0.75f + 0.25f * Mathf.Sin(Time.time * 3.2f);
            activeColor = armedColor;
            lightIntensity = idleLightIntensity * breath;
            emissionBoost = 1.6f * breath;
            ringAlpha = 0.14f * breath;
        }
        else
        {
            activeColor = armingColor;
            lightIntensity = idleLightIntensity * 0.6f;
            emissionBoost = 0.9f;
            ringAlpha = 0.08f;
        }

        if (alarmLight != null)
        {
            alarmLight.color = activeColor;
            alarmLight.intensity = lightIntensity;
        }

        if (emitterRenderers.Count > 0)
        {
            emitterMpb.SetColor(BaseColorPropId, activeColor);
            emitterMpb.SetColor(ColorPropId, activeColor);
            emitterMpb.SetColor(EmissionColorPropId, activeColor * emissionBoost);
            for (int i = 0; i < emitterRenderers.Count; i++)
            {
                if (emitterRenderers[i] != null)
                    emitterRenderers[i].SetPropertyBlock(emitterMpb);
            }
        }

        if (sensorRingRenderer != null)
        {
            Color fillCol = new Color(activeColor.r, activeColor.g, activeColor.b, ringAlpha * 0.45f);
            Color edgeCol = new Color(activeColor.r, activeColor.g, activeColor.b, Mathf.Clamp01(ringAlpha * 1.65f));
            ringMpb.SetColor(BaseColorPropId, fillCol);
            ringMpb.SetColor(RingColorPropId, edgeCol);
            sensorRingRenderer.SetPropertyBlock(ringMpb);
        }
    }

    private static Mesh GetOrCreateRingQuad()
    {
        if (sharedRingQuad != null) return sharedRingQuad;
        Mesh mesh = new Mesh { name = "AlarmTrapRingQuad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f),
            new Vector3( 0.5f, -0.5f, 0f),
            new Vector3( 0.5f,  0.5f, 0f),
            new Vector3(-0.5f,  0.5f, 0f)
        };
        mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        mesh.RecalculateBounds();
        sharedRingQuad = mesh;
        return sharedRingQuad;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = IsAlarming ? Color.red : new Color(0.2f, 1f, 0.45f, 0.65f);
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}
