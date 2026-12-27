using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public enum PlayerCaptureState
{
    Normal = 0,
    KnockedOut = 1,
    Carried = 2,
    TiedToTree = 3
}

/// <summary>Attach to the root of every player that dogs, attacks, and skills can target.</summary>
[DisallowMultipleComponent]
public class GardenPlayer : MonoBehaviour
{
    private static readonly HashSet<GardenPlayer> players = new HashSet<GardenPlayer>();
    public static IEnumerable<GardenPlayer> ActivePlayers => players;

    [Header("Health")]
    [Min(1f)] public float maxHealth = 100f;

    [Header("Knockout & Capture")]
    [Tooltip("If true (default for thieves), reaching 0 HP knocks the player out instead of permanently dying.")]
    public bool knockoutOnZeroHealth = true;
    [Tooltip("Maximum time (seconds) the player stays knocked out before automatically waking up if not tied to a tree.")]
    [Min(1f)] public float knockoutDuration = 12f;
    [Tooltip("Seconds of recovery progress gained per alternating A/D press while knocked out or carried.")]
    [Min(0.05f)] public float struggleBoostPerPress = 0.75f;
    [Tooltip("Fraction of max health restored when waking up from knockout.")]
    [Range(0.1f, 1f)] public float recoveryHealthPercent = 0.6f;
    [Tooltip("Duration (seconds) the garden owner is stunned when the thief breaks free / wakes up.")]
    [Min(0.5f)] public float wakeUpOwnerStunDuration = 3f;
    [Tooltip("If the thief wakes up on the ground, any garden owner within this radius is stunned.")]
    [Min(0.5f)] public float wakeUpStunRadius = 5f;

    [Header("Rope Visual (Used Only When Tied To Tree)")]
    [Tooltip("Prefab containing the rope model + RopeTieVisual. Falls back to Resources/RopeTie if unassigned.")]
    public GameObject ropeVisualPrefab;

    [Header("Events")]
    public UnityEvent onDamaged = new UnityEvent();
    public UnityEvent onDied = new UnityEvent();
    public UnityEvent onRooted = new UnityEvent();
    public UnityEvent onStunned = new UnityEvent();
    public UnityEvent onKnockedOut = new UnityEvent();
    public UnityEvent onPickedUp = new UnityEvent();
    public UnityEvent onTiedToTree = new UnityEvent();
    public UnityEvent onRecovered = new UnityEvent();

    public float Health { get; private set; }
    public PlayerCaptureState CaptureState { get; private set; } = PlayerCaptureState.Normal;
    public bool IsKnockedOut => CaptureState == PlayerCaptureState.KnockedOut;
    public bool IsCarried => CaptureState == PlayerCaptureState.Carried;
    public bool IsTiedToTree => CaptureState == PlayerCaptureState.TiedToTree;
    public bool IsIncapacitated => CaptureState != PlayerCaptureState.Normal;

    public bool IsAlive => Health > 0f || IsIncapacitated;
    public bool IsRooted => Time.time < rootedUntil;
    public bool IsStunned => Time.time < stunnedUntil;
    public float StunRemaining => Mathf.Max(0f, stunnedUntil - Time.time);
    public bool CanMove => IsAlive && !IsRooted && !IsStunned && CaptureState == PlayerCaptureState.Normal;

    public float KnockoutElapsed { get; private set; }
    public float KnockoutProgress => knockoutDuration > 0f ? Mathf.Clamp01(KnockoutElapsed / knockoutDuration) : 1f;
    public float KnockoutRemaining => Mathf.Max(0f, knockoutDuration - KnockoutElapsed);
    public bool HasStruggleStarted => hasStruggleStarted;
    public bool ExpectedNextKeyIsD => expectedNextKeyIsD;
    public gardenOwner Carrier { get; private set; }
    public gardenOwner LastAttacker { get; private set; }
    public Transform TiedTree { get; private set; }

    private float rootedUntil;
    private float stunnedUntil;
    private bool hasStruggleStarted;
    private bool expectedNextKeyIsD;
    private CharacterController controller;
    private Animator cachedAnimator;
    private bool hasSittingParam;
    private Transform hipsBone;
    private Transform leftLowerLegBone;
    private Transform rightLowerLegBone;
    private Vector3 knockoutGroundPos;
    private float knockoutYaw;
    private float tiedGroundY;
    private float struggleShakeTimer;
    private GameObject ropeVisualRoot;

    private static readonly int IsSittingHash = Animator.StringToHash("isSitting");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetRegistry() => players.Clear();

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        Health = Mathf.Max(1f, maxHealth);
        // Garden owner does not enter thief knockout state by default.
        if (GetComponent<gardenOwner>() != null)
            knockoutOnZeroHealth = false;
        CacheRigBones();
    }

    private void CacheRigBones()
    {
        if (cachedAnimator == null)
            cachedAnimator = GetComponentInChildren<Animator>();

        hasSittingParam = false;
        if (cachedAnimator != null && cachedAnimator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter p in cachedAnimator.parameters)
            {
                if (p.nameHash == IsSittingHash && p.type == AnimatorControllerParameterType.Bool)
                {
                    hasSittingParam = true;
                    break;
                }
            }
        }

        if (cachedAnimator != null && cachedAnimator.isHuman)
        {
            hipsBone = cachedAnimator.GetBoneTransform(HumanBodyBones.Hips);
            leftLowerLegBone = cachedAnimator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            rightLowerLegBone = cachedAnimator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (hipsBone != null) return;
        }

        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (hipsBone == null && (n == "mixamorig:Hips" || n == "Hips" || n == "Bip001"))
                hipsBone = t;
            else if (leftLowerLegBone == null && (n == "mixamorig:LeftLeg" || n.EndsWith("LeftLeg")))
                leftLowerLegBone = t;
            else if (rightLowerLegBone == null && (n == "mixamorig:RightLeg" || n.EndsWith("RightLeg")))
                rightLowerLegBone = t;
        }
    }

    private void OnEnable() => players.Add(this);

    private void OnDisable()
    {
        players.Remove(this);
        ClearRopeVisuals();
    }

    private void Update()
    {
        if (CaptureState == PlayerCaptureState.KnockedOut || CaptureState == PlayerCaptureState.Carried)
        {
            KnockoutElapsed += Time.deltaTime;
            if (struggleShakeTimer > 0f)
                struggleShakeTimer = Mathf.Max(0f, struggleShakeTimer - Time.deltaTime);

            if (CaptureState == PlayerCaptureState.KnockedOut)
            {
                float shake = struggleShakeTimer > 0f ? Mathf.Sin(Time.time * 55f) * 8f : 0f;
                transform.rotation = Quaternion.Euler(85f, knockoutYaw + shake, 0f);
            }

            if (KnockoutElapsed >= knockoutDuration)
            {
                RecoverFromKnockout();
            }
        }
    }

    /// <summary>Returns true if this player is active, upright, and can be attacked/chased.</summary>
    public bool CanBeTargetedBy(GardenPlayer owner)
    {
        return owner != null && this != owner && isActiveAndEnabled
            && IsAlive && CaptureState == PlayerCaptureState.Normal;
    }

    /// <summary>Returns true if this player is knocked out on the ground and ready to be picked up.</summary>
    public bool CanBeCapturedBy(GardenPlayer owner)
    {
        return owner != null && this != owner && isActiveAndEnabled
            && CaptureState == PlayerCaptureState.KnockedOut;
    }

    public void TakeDamage(float damage) => TakeDamage(damage, null);

    public void TakeDamage(float damage, gardenOwner attacker)
    {
        if (!IsAlive || CaptureState != PlayerCaptureState.Normal || damage <= 0f) return;

        if (attacker != null) LastAttacker = attacker;
        Health = Mathf.Max(0f, Health - damage);
        GameAudioManager.Play3D(GameSoundId.ThiefHurt, transform.position);
        onDamaged.Invoke();

        if (Health <= 0f)
        {
            if (knockoutOnZeroHealth)
            {
                GameAudioManager.Play3D(GameSoundId.ThiefCaptured, transform.position);
                EnterKnockedOut(attacker);
            }
            else
            {
                onDied.Invoke();
            }
        }
    }

    public void Root(float duration)
    {
        if (!IsAlive || CaptureState != PlayerCaptureState.Normal || duration <= 0f) return;
        rootedUntil = Mathf.Max(rootedUntil, Time.time + duration);
        onRooted.Invoke();
    }

    public void Stun(float duration)
    {
        if (!IsAlive || duration <= 0f) return;
        stunnedUntil = Mathf.Max(stunnedUntil, Time.time + duration);
        onStunned.Invoke();
        Debug.Log($"[GardenPlayer] {name} bị choáng trong {duration:F1}s!", this);
    }

    public void EnterKnockedOut(gardenOwner attacker = null)
    {
        if (CaptureState != PlayerCaptureState.Normal) return;

        if (attacker != null) LastAttacker = attacker;
        Health = 0f;
        CaptureState = PlayerCaptureState.KnockedOut;
        KnockoutElapsed = 0f;
        hasStruggleStarted = false;
        expectedNextKeyIsD = false;
        Carrier = null;
        TiedTree = null;

        knockoutGroundPos = transform.position;
        knockoutYaw = transform.eulerAngles.y;

        if (controller != null) controller.enabled = false;
        transform.position = knockoutGroundPos + Vector3.up * 0.35f;
        transform.rotation = Quaternion.Euler(85f, knockoutYaw, 0f);

        onKnockedOut.Invoke();
        Debug.Log($"[GardenPlayer] {name} đã bị đánh ngất! Thời gian ngất: {knockoutDuration:F1}s.", this);
    }

    /// <summary>
    /// Registers an alternating A (false) / D (true) struggle input while knocked out or carried.
    /// Speeds up recovery so the thief wakes up faster and stuns the garden owner.
    /// </summary>
    public bool RegisterStruggleInput(bool pressedRightKey)
    {
        if (CaptureState != PlayerCaptureState.KnockedOut && CaptureState != PlayerCaptureState.Carried)
            return false;

        if (hasStruggleStarted && pressedRightKey != expectedNextKeyIsD)
            return false;

        hasStruggleStarted = true;
        expectedNextKeyIsD = !pressedRightKey;
        KnockoutElapsed += struggleBoostPerPress;
        struggleShakeTimer = 0.16f;

        if (KnockoutElapsed >= knockoutDuration)
        {
            RecoverFromKnockout();
        }
        return true;
    }

    public bool BeginCarry(gardenOwner carrier)
    {
        if (carrier == null || CaptureState != PlayerCaptureState.KnockedOut) return false;

        CaptureState = PlayerCaptureState.Carried;
        Carrier = carrier;
        LastAttacker = carrier;
        if (controller != null) controller.enabled = false;

        onPickedUp.Invoke();
        Debug.Log($"[GardenPlayer] {carrier.name} đã vác {name} lên để mang đi trói vào cây!", this);
        return true;
    }

    public bool TieToTree(Transform tree, Vector3 worldPosition, Vector3 faceDirection)
    {
        if (tree == null || (CaptureState != PlayerCaptureState.Carried && CaptureState != PlayerCaptureState.KnockedOut))
            return false;

        CaptureState = PlayerCaptureState.TiedToTree;
        Carrier = null;
        TiedTree = tree;
        tiedGroundY = worldPosition.y;
        if (controller != null) controller.enabled = false;

        transform.position = worldPosition;
        faceDirection.y = 0f;
        if (faceDirection.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(faceDirection.normalized);
        else
            transform.rotation = Quaternion.Euler(0f, knockoutYaw, 0f);

        if (cachedAnimator == null || hipsBone == null)
            CacheRigBones();
        if (cachedAnimator != null && hasSittingParam)
            cachedAnimator.SetBool(IsSittingHash, true);

        CreateRopeVisuals();
        onTiedToTree.Invoke();
        Debug.Log($"[GardenPlayer] {name} đã bị trói vào cây {tree.name}!", this);
        return true;
    }

    private void LateUpdate()
    {
        if (CaptureState != PlayerCaptureState.TiedToTree) return;

        if (cachedAnimator != null && hasSittingParam)
            cachedAnimator.SetBool(IsSittingHash, true);

        // Seat the Mixamo sitting pose flat on the ground ("ngồi bệt xuống đất") against the trunk
        // instead of hovering at chair height, and relax knees forward so feet rest on the grass.
        if (hipsBone != null)
        {
            Vector3 hp = hipsBone.position;
            hp.y = tiedGroundY + 0.14f;
            hipsBone.position = hp;
        }

        if (leftLowerLegBone != null)
            leftLowerLegBone.localRotation = Quaternion.Slerp(leftLowerLegBone.localRotation, Quaternion.Euler(14f, 0f, 0f), 0.78f);
        if (rightLowerLegBone != null)
            rightLowerLegBone.localRotation = Quaternion.Slerp(rightLowerLegBone.localRotation, Quaternion.Euler(14f, 0f, 0f), 0.78f);
    }

    public void RecoverFromKnockout()
    {
        if (CaptureState != PlayerCaptureState.KnockedOut && CaptureState != PlayerCaptureState.Carried)
            return;

        Vector3 wakePosition = knockoutGroundPos;
        float wakeYaw = knockoutYaw;
        gardenOwner formerCarrier = Carrier;

        if (formerCarrier != null)
        {
            // Place thief safely in front/beside the owner and stun the owner
            Vector3 dropOffset = formerCarrier.transform.forward * 1.15f;
            wakePosition = formerCarrier.transform.position + dropOffset;
            wakeYaw = formerCarrier.transform.eulerAngles.y;
            formerCarrier.OnCarriedThiefEscaped(this, wakeUpOwnerStunDuration);
        }

        // Also stun any nearby garden owner (or last attacker within stun radius)
        foreach (GardenPlayer other in players)
        {
            if (other == null || other == this || !other.IsAlive) continue;
            gardenOwner nearbyOwner = other.GetComponent<gardenOwner>();
            if (nearbyOwner == null || nearbyOwner == formerCarrier) continue;

            float dist = Vector3.Distance(wakePosition, other.transform.position);
            if (dist <= wakeUpStunRadius)
            {
                other.Stun(wakeUpOwnerStunDuration);
            }
        }

        ClearRopeVisuals();
        if (cachedAnimator != null && hasSittingParam)
            cachedAnimator.SetBool(IsSittingHash, false);
        CaptureState = PlayerCaptureState.Normal;
        Carrier = null;
        TiedTree = null;
        KnockoutElapsed = 0f;
        hasStruggleStarted = false;
        struggleShakeTimer = 0f;
        Health = Mathf.Clamp(maxHealth * recoveryHealthPercent, 1f, maxHealth);

        transform.position = wakePosition;
        transform.rotation = Quaternion.Euler(0f, wakeYaw, 0f);
        if (controller != null) controller.enabled = true;

        onRecovered.Invoke();
        Debug.Log($"[GardenPlayer] {name} đã vùng dậy chạy thoát! HP: {Health:F0}/{maxHealth:F0}", this);
    }

    /// <summary>Releases a tied or knocked-out player and restores full health (useful for testing/rescuing).</summary>
    public void UntieAndRestore()
    {
        if (Carrier != null)
        {
            Carrier.DropCarriedThief(false, 0f);
        }

        ClearRopeVisuals();
        if (cachedAnimator != null && hasSittingParam)
            cachedAnimator.SetBool(IsSittingHash, false);
        CaptureState = PlayerCaptureState.Normal;
        Carrier = null;
        TiedTree = null;
        KnockoutElapsed = 0f;
        hasStruggleStarted = false;
        struggleShakeTimer = 0f;
        Health = Mathf.Max(1f, maxHealth);

        Vector3 pos = transform.position;
        transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        transform.position = pos;
        if (controller != null) controller.enabled = true;

        onRecovered.Invoke();
        Debug.Log($"[GardenPlayer] {name} đã được thả tự do!", this);
    }

    private void CreateRopeVisuals()
    {
        ClearRopeVisuals();

        // Use the actual rope 3D model prefab (only shown while tied to a tree trunk).
        GameObject modelRope = RopeTieVisual.SpawnAndBind(ropeVisualPrefab, transform, TiedTree);
        if (modelRope != null)
        {
            ropeVisualRoot = modelRope;
            return;
        }

        // Fallback procedural bands if RopeTie prefab has not been generated yet.
        ropeVisualRoot = new GameObject("RopeVisuals");
        ropeVisualRoot.transform.SetParent(transform, false);

        Material ropeMat = null;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader != null)
        {
            ropeMat = new Material(shader);
            ropeMat.color = new Color(0.62f, 0.44f, 0.2f);
        }

        float[] heights = { 0.65f, 1.05f, 1.35f };
        foreach (float h in heights)
        {
            GameObject band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            band.name = "RopeBand";
            band.transform.SetParent(ropeVisualRoot.transform, false);
            band.transform.localPosition = new Vector3(0f, h, 0f);
            band.transform.localScale = new Vector3(0.75f, 0.04f, 0.75f);
            Collider col = band.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer rend = band.GetComponent<Renderer>();
            if (rend != null && ropeMat != null) rend.sharedMaterial = ropeMat;
        }
    }

    private void ClearRopeVisuals()
    {
        if (ropeVisualRoot != null)
        {
            Destroy(ropeVisualRoot);
            ropeVisualRoot = null;
        }
    }
}
