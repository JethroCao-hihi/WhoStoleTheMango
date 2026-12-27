using System;
using System.Collections.Generic;
using Assets.Scripts.GameManager;
using Fusion;
using UnityEngine;

namespace OnlineGarden
{
/// <summary>
/// Networked Laser Proximity Alarm Trap placed by the Online Orchard Owner.
/// When a Thief approaches within detectionRadius, it flashes red across all clients,
/// sounds an alarm, and notifies the Orchard Owner HUD where the thief was detected.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SphereCollider), typeof(Rigidbody))]
public class GardenTrap : NetworkBehaviour
{
    public static float LastGlobalAlarmTime { get; private set; } = -999f;
    public static Vector3 LastAlarmPosition { get; private set; }

    [Header("Alarm Sensor Settings")]
    [Min(0f)] public float armDelay = 0.5f;
    [Min(0.8f)] public float detectionRadius = 4.2f;
    [Min(0.5f)] public float alarmDuration = 4.0f;
    [Min(0.5f)] public float alertCooldown = 3.5f;
    [Min(0.1f)] public float lifetime = 45f;
    public bool consumeAfterAlarm = false;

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

    [Networked] private NetworkBool IsArmedNet { get; set; }
    [Networked] private NetworkBool IsAlarmingNet { get; set; }
    [Networked, OnChangedRender(nameof(OnAlarmSequenceChanged))] private int AlarmSequence { get; set; }

    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorPropId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");
    private static readonly int RingColorPropId = Shader.PropertyToID("_RingColor");
    private static Mesh sharedRingQuad;

    private SphereCollider triggerCollider;
    private GardenPlayer owner;
    private NetworkObject ownerObject;
    private float armedAt;
    private float despawnAt;
    private float alarmUntil = -999f;
    private float nextAlertTime = -999f;
    private bool consumed;

    private readonly List<Renderer> emitterRenderers = new List<Renderer>();
    private MaterialPropertyBlock emitterMpb;
    private Transform sensorRingTransform;
    private MeshRenderer sensorRingRenderer;
    private MaterialPropertyBlock ringMpb;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        LastGlobalAlarmTime = -999f;
        LastAlarmPosition = Vector3.zero;
    }

    private void Awake()
    {
        triggerCollider = GetComponent<SphereCollider>();
        triggerCollider.isTrigger = true;
        triggerCollider.radius = Mathf.Max(0.8f, detectionRadius);

        Rigidbody body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        CacheVisualComponents();
    }

    public override void Spawned()
    {
        if (Object != null && Object.HasStateAuthority)
        {
            if (despawnAt <= 0f)
            {
                armedAt = Time.time + armDelay;
                despawnAt = Time.time + lifetime;
            }
            IsArmedNet = armDelay <= 0f;
            IsAlarmingNet = false;
            AlarmSequence = 0;
        }

        GameAudioManager.Play3D(GameSoundId.OwnerTrapPlace, transform.position);
        UpdateVisuals();
    }

    public void Initialize(GardenPlayer source)
    {
        owner = source;
        armedAt = Time.time + armDelay;
        despawnAt = Time.time + lifetime;
        alarmUntil = -999f;
        nextAlertTime = -999f;
        consumed = false;

        if (triggerCollider != null)
            triggerCollider.radius = Mathf.Max(0.8f, detectionRadius);

        if (Object == null || !Object.IsValid)
            GameAudioManager.Play3D(GameSoundId.OwnerTrapPlace, transform.position);
    }

    public void Initialize(NetworkObject source)
    {
        ownerObject = source;
        Initialize(source != null ? source.GetComponent<GardenPlayer>() : null);
    }

    public override void FixedUpdateNetwork()
    {
        if (Object == null || !Object.IsValid || !Object.HasStateAuthority)
            return;

        if (Time.time >= despawnAt)
        {
            Runner.Despawn(Object);
            return;
        }

        bool armed = Time.time >= armedAt;
        if (IsArmedNet != armed)
            IsArmedNet = armed;

        bool alarming = Time.time < alarmUntil;
        if (IsAlarmingNet != alarming)
            IsAlarmingNet = alarming;

        if (!consumed && armed && Time.time >= nextAlertTime)
        {
            ScanForApproachingThieves();
        }
    }

    private void Update()
    {
        if (Object != null && Object.IsValid)
            return;

        // Offline fallback if spawned without Fusion Runner
        if (Time.time >= despawnAt)
        {
            Destroy(gameObject);
            return;
        }

        if (!consumed && Time.time >= armedAt && Time.time >= nextAlertTime)
            ScanForApproachingThieves();

        UpdateVisuals();
    }

    public override void Render()
    {
        UpdateVisuals();
    }

    private void OnTriggerEnter(Collider other) => TryTriggerFromCollider(other);
    private void OnTriggerStay(Collider other) => TryTriggerFromCollider(other);

    private void TryTriggerFromCollider(Collider other)
    {
        if (Object != null && Object.IsValid && !Object.HasStateAuthority) return;
        if (consumed || Time.time < armedAt || Time.time < nextAlertTime) return;

        GardenPlayer target = other.GetComponentInParent<GardenPlayer>();
        if (target == null) return;
        TryTriggerAlarm(target);
    }

    private void ScanForApproachingThieves()
    {
        float radiusSqr = detectionRadius * detectionRadius;
        foreach (GardenPlayer candidate in GardenPlayer.ActivePlayers)
        {
            if (candidate == null || !candidate.CanBeTargetedBy(owner)) continue;
            if (Object != null && Object.IsValid && candidate.Runner != Runner) continue;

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
        if (consumed || Time.time < armedAt || Time.time < nextAlertTime) return false;
        if (target == null || !target.CanBeTargetedBy(owner)) return false;

        NetworkPlayerController npc = target.GetComponent<NetworkPlayerController>();
        if (npc != null)
        {
            if (!npc.IsThief || npc.IsDead || npc.IsCaptured || npc.IsDowned || npc.IsBeingCarried || npc.IsOnTreeForHUD)
                return false;
        }

        TriggerAlarmOnAuthority(target);
        return true;
    }

    private void TriggerAlarmOnAuthority(GardenPlayer target)
    {
        alarmUntil = Time.time + alarmDuration;
        nextAlertTime = Time.time + alertCooldown;

        if (Object != null && Object.IsValid)
        {
            IsAlarmingNet = true;
            AlarmSequence++;
            NetworkMatchState matchState = NetworkMatchState.FindForRunner(Runner);
            matchState?.BroadcastTrapAlarmTriggered(transform.position);
        }
        else
        {
            PlayLocalAlarmFeedback();
        }

        if (rootDuration > 0f) target.Root(rootDuration);
        if (damage > 0f) target.TakeOwnerDamage(damage, owner);

        if (consumeAfterAlarm)
        {
            consumed = true;
            despawnAt = Mathf.Min(despawnAt, Time.time + Mathf.Max(0.4f, alarmDuration));
        }
    }

    private void OnAlarmSequenceChanged()
    {
        if (AlarmSequence > 0)
            PlayLocalAlarmFeedback();
    }

    private void PlayLocalAlarmFeedback()
    {
        LastGlobalAlarmTime = Time.time;
        LastAlarmPosition = transform.position;
        GameAudioManager.Play3D(GameSoundId.WatchtowerAlarm, transform.position, 1.0f);
        GameAudioManager.Play3D(GameSoundId.OwnerTrapSnap, transform.position, 0.55f);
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
        bool hasNet = Object != null && Object.IsValid;
        bool armed = hasNet ? (bool)IsArmedNet : Time.time >= armedAt;
        bool alarming = hasNet ? (bool)IsAlarmingNet : Time.time < alarmUntil;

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
        Mesh mesh = new Mesh { name = "OnlineAlarmTrapRingQuad" };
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
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
    }
}
}
