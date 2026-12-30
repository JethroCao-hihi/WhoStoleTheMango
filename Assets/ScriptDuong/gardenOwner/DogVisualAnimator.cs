using UnityEngine;

/// <summary>
/// Handles 2D locomotion Blend Tree parameters (Speed + Turn) and procedural Lunge + Bite
/// skeletal animation for the Offline GardenDog.
/// </summary>
public sealed class DogVisualAnimator
{
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int TurnHash = Animator.StringToHash("Turn");
    private static readonly int IsRunningHash = Animator.StringToHash("isRunning");
    private static readonly int IsWalkingHash = Animator.StringToHash("isWalking");

    private Animator animator;
    private Transform visualRoot;
    private Vector3 visualRootBaseLocalPos;
    private Quaternion visualRootBaseLocalRot;
    private bool hasVisualRootBase;
    private Transform neckBone;
    private Transform headBone;
    private Transform jawBone;

    private bool hasSpeedParam;
    private bool hasTurnParam;
    private bool hasIsRunningParam;
    private bool hasIsWalkingParam;

    private float attackAnimTimer;
    private float attackAnimDuration = 0.42f;

    public Animator Animator => animator;

    public void Bind(Transform dogRoot, Animator preferredAnimator)
    {
        animator = ResolveRigAnimator(dogRoot, preferredAnimator);
        if (animator == null) return;

        animator.applyRootMotion = false;
        CacheAnimatorParameters();
        CacheBiteRigBones(dogRoot);
    }

    public void TriggerBite(float duration)
    {
        attackAnimDuration = Mathf.Max(0.15f, duration);
        attackAnimTimer = attackAnimDuration;
    }

    public void TickLocomotion(float normalizedSpeed, float normalizedTurn, float speedDampTime, float turnDampTime, float dt)
    {
        if (attackAnimTimer > 0f)
            attackAnimTimer = Mathf.Max(0f, attackAnimTimer - dt);

        if (animator == null || animator.runtimeAnimatorController == null) return;

        if (hasSpeedParam)
            animator.SetFloat(SpeedHash, normalizedSpeed, speedDampTime, dt);
        if (hasTurnParam)
            animator.SetFloat(TurnHash, normalizedTurn, turnDampTime, dt);
        if (hasIsRunningParam)
            animator.SetBool(IsRunningHash, normalizedSpeed >= 0.62f);
        if (hasIsWalkingParam)
            animator.SetBool(IsWalkingHash, normalizedSpeed >= 0.08f && normalizedSpeed < 0.62f);
    }

    public void ApplyLateUpdateBitePose()
    {
        if (visualRoot == null || !hasVisualRootBase) return;

        if (attackAnimTimer <= 0f)
        {
            visualRoot.localPosition = visualRootBaseLocalPos;
            visualRoot.localRotation = visualRootBaseLocalRot;
            return;
        }

        float dur = Mathf.Max(0.15f, attackAnimDuration);
        float p = 1f - Mathf.Clamp01(attackAnimTimer / dur);

        float lungeZ, hopY, bodyPitch, jawOpenDeg, headPitchDeg;
        if (p < 0.24f)
        {
            float s = Mathf.SmoothStep(0f, 1f, p / 0.24f);
            lungeZ = Mathf.Lerp(0f, -0.10f, s);
            hopY = Mathf.Lerp(0f, -0.04f, s);
            bodyPitch = Mathf.Lerp(0f, 7f, s);
            jawOpenDeg = Mathf.Lerp(0f, 38f, s);
            headPitchDeg = Mathf.Lerp(0f, -12f, s);
        }
        else if (p < 0.56f)
        {
            float t = (p - 0.24f) / 0.32f;
            float snap = Mathf.Sin(t * Mathf.PI);
            lungeZ = Mathf.Lerp(-0.10f, 0.44f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 1.35f)));
            hopY = snap * 0.13f;
            bodyPitch = Mathf.Lerp(7f, -10f, Mathf.SmoothStep(0f, 1f, t));
            jawOpenDeg = Mathf.Lerp(38f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 1.8f)));
            headPitchDeg = Mathf.Lerp(-12f, 16f, Mathf.SmoothStep(0f, 1f, t));
        }
        else
        {
            float s = Mathf.SmoothStep(0f, 1f, (p - 0.56f) / 0.44f);
            lungeZ = Mathf.Lerp(0.44f, 0f, s);
            hopY = 0f;
            bodyPitch = Mathf.Lerp(-10f, 0f, s);
            jawOpenDeg = 0f;
            headPitchDeg = Mathf.Lerp(16f, 0f, s);
        }

        visualRoot.localPosition = visualRootBaseLocalPos + new Vector3(0f, hopY, lungeZ);
        visualRoot.localRotation = visualRootBaseLocalRot * Quaternion.Euler(bodyPitch, 0f, 0f);

        if (neckBone != null)
            neckBone.localRotation *= Quaternion.Euler(headPitchDeg * 0.45f, 0f, 0f);
        if (headBone != null)
            headBone.localRotation *= Quaternion.Euler(headPitchDeg * 0.55f, 0f, 0f);
        if (jawBone != null && jawOpenDeg > 0.1f)
            jawBone.localRotation *= Quaternion.Euler(jawOpenDeg, 0f, 0f);
    }

    private static Animator ResolveRigAnimator(Transform dogRoot, Animator preferredAnimator)
    {
        Animator[] all = dogRoot.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Animator a = all[i];
            if (a != null && a.transform.Find("Group") != null)
                return a;
        }
        if (preferredAnimator != null) return preferredAnimator;
        return all.Length > 0 ? all[0] : null;
    }

    private void CacheAnimatorParameters()
    {
        hasSpeedParam = hasTurnParam = hasIsRunningParam = hasIsWalkingParam = false;
        if (animator == null || animator.runtimeAnimatorController == null) return;

        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.nameHash == SpeedHash && p.type == AnimatorControllerParameterType.Float) hasSpeedParam = true;
            else if (p.nameHash == TurnHash && p.type == AnimatorControllerParameterType.Float) hasTurnParam = true;
            else if (p.nameHash == IsRunningHash && p.type == AnimatorControllerParameterType.Bool) hasIsRunningParam = true;
            else if (p.nameHash == IsWalkingHash && p.type == AnimatorControllerParameterType.Bool) hasIsWalkingParam = true;
        }
    }

    private void CacheBiteRigBones(Transform dogRoot)
    {
        if (animator != null && animator.transform != dogRoot)
        {
            visualRoot = animator.transform;
            if (!hasVisualRootBase)
            {
                visualRootBaseLocalPos = visualRoot.localPosition;
                visualRootBaseLocalRot = visualRoot.localRotation;
                hasVisualRootBase = true;
            }
        }

        Transform searchRoot = animator != null ? animator.transform : dogRoot;
        foreach (Transform t in searchRoot.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name;
            if (jawBone == null && n == "DEF-jaw") jawBone = t;
            else if (headBone == null && n == "DEF-spine.011") headBone = t;
            else if (neckBone == null && n == "DEF-spine.010") neckBone = t;
        }
    }
}
