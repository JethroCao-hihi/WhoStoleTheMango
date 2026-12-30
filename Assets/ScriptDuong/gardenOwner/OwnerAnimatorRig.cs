using UnityEngine;

/// <summary>
/// Manages Animator parameter caching, locomotion/carry Blend Tree smoothing,
/// skeletal bone lookup (hands, shoulders, pelvis), and action triggers for <see cref="gardenOwner"/>.
/// </summary>
public sealed class OwnerAnimatorRig
{
    private static readonly int MoveBlendHash = Animator.StringToHash("MoveBlend");
    private static readonly int CarryBlendHash = Animator.StringToHash("CarryBlend");
    private static readonly int JumpSpeedHash = Animator.StringToHash("JumpSpeed");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int IsAttackHash = Animator.StringToHash("isAttack");
    private static readonly int IsCarryingHash = Animator.StringToHash("isCarrying");
    private static readonly int PlaceTrapHash = Animator.StringToHash("PlaceTrap");
    private static readonly int TieThiefHash = Animator.StringToHash("TieThief");
    private static readonly int ThrowHash = Animator.StringToHash("Throw");

    private Animator animator;
    private bool hasMoveBlendFloat;
    private bool hasCarryBlendFloat;
    private bool hasJumpSpeedFloat;
    private bool hasAttackTrigger;
    private bool hasAttackBool;
    private bool hasCarryingBool;
    private bool hasPlaceTrapTrigger;
    private bool hasTieThiefTrigger;
    private bool hasThrowTrigger;

    public Transform LeftShoulderBone { get; private set; }
    public Transform RightShoulderBone { get; private set; }
    public Transform LeftHandBone { get; private set; }
    public Transform RightHandBone { get; private set; }
    public Transform RootPelvisBone { get; private set; }
    public Vector3 RootPelvisRestLocalPos { get; private set; }
    public Animator Animator => animator;

    public void Bind(Transform ownerRoot, Animator preferredAnimator)
    {
        animator = preferredAnimator != null ? preferredAnimator : ownerRoot.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            CacheParameters();
        }
        CacheBones(ownerRoot);
    }

    public void TickBlend(float targetMoveBlend, float targetCarryBlend, bool isCarrying, float jumpAnimSpeed, float dt)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (hasMoveBlendFloat)
            animator.SetFloat(MoveBlendHash, targetMoveBlend, 0.08f, dt);
        if (hasCarryBlendFloat)
            animator.SetFloat(CarryBlendHash, isCarrying ? targetCarryBlend : 0f, 0.10f, dt);
        if (hasJumpSpeedFloat)
            animator.SetFloat(JumpSpeedHash, jumpAnimSpeed);
    }

    public void ApplyStateBools(bool isJumping, bool isWalk, bool isRun, bool isAttacking, bool isCarrying, float jumpAnimSpeed)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        animator.SetBool("isJumping", isJumping);
        animator.SetBool("isWalk", isWalk);
        animator.SetBool("isRun", isRun);
        if (hasAttackBool) animator.SetBool(IsAttackHash, isAttacking);
        if (hasCarryingBool) animator.SetBool(IsCarryingHash, isCarrying);
        if (hasJumpSpeedFloat) animator.SetFloat(JumpSpeedHash, jumpAnimSpeed);
    }

    public void TriggerAttack()
    {
        if (animator == null || animator.runtimeAnimatorController == null || !hasAttackTrigger) return;
        animator.ResetTrigger(AttackHash);
        animator.SetTrigger(AttackHash);
    }

    public void TriggerPlaceTrap()
    {
        if (animator == null || animator.runtimeAnimatorController == null || !hasPlaceTrapTrigger) return;
        animator.ResetTrigger(PlaceTrapHash);
        animator.SetTrigger(PlaceTrapHash);
    }

    public void TriggerTieThief()
    {
        if (animator == null || animator.runtimeAnimatorController == null || !hasTieThiefTrigger) return;
        animator.ResetTrigger(TieThiefHash);
        animator.SetTrigger(TieThiefHash);
    }

    public void TriggerThrow()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        if (hasThrowTrigger)
        {
            animator.ResetTrigger(ThrowHash);
            animator.SetTrigger(ThrowHash);
        }
        else if (hasAttackTrigger)
        {
            animator.ResetTrigger(AttackHash);
            animator.SetTrigger(AttackHash);
        }
    }

    public void LockPelvisHorizontally()
    {
        if (RootPelvisBone == null) return;
        Vector3 p = RootPelvisBone.localPosition;
        RootPelvisBone.localPosition = new Vector3(RootPelvisRestLocalPos.x, p.y, RootPelvisRestLocalPos.z);
    }

    private void CacheParameters()
    {
        hasMoveBlendFloat = hasCarryBlendFloat = hasJumpSpeedFloat = false;
        hasAttackTrigger = hasAttackBool = hasCarryingBool = false;
        hasPlaceTrapTrigger = hasTieThiefTrigger = hasThrowTrigger = false;

        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter param in animator.parameters)
        {
            if (param.nameHash == MoveBlendHash && param.type == AnimatorControllerParameterType.Float)
                hasMoveBlendFloat = true;
            if (param.nameHash == CarryBlendHash && param.type == AnimatorControllerParameterType.Float)
                hasCarryBlendFloat = true;
            if (param.nameHash == JumpSpeedHash && param.type == AnimatorControllerParameterType.Float)
                hasJumpSpeedFloat = true;
            if (param.nameHash == AttackHash && param.type == AnimatorControllerParameterType.Trigger)
                hasAttackTrigger = true;
            if (param.nameHash == IsAttackHash && param.type == AnimatorControllerParameterType.Bool)
                hasAttackBool = true;
            if (param.nameHash == IsCarryingHash && param.type == AnimatorControllerParameterType.Bool)
                hasCarryingBool = true;
            if (param.nameHash == PlaceTrapHash && param.type == AnimatorControllerParameterType.Trigger)
                hasPlaceTrapTrigger = true;
            if (param.nameHash == TieThiefHash && param.type == AnimatorControllerParameterType.Trigger)
                hasTieThiefTrigger = true;
            if (param.nameHash == ThrowHash && param.type == AnimatorControllerParameterType.Trigger)
                hasThrowTrigger = true;
        }
    }

    private void CacheBones(Transform ownerRoot)
    {
        if (animator != null && animator.isHuman)
        {
            RootPelvisBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            if (RootPelvisBone != null) RootPelvisRestLocalPos = RootPelvisBone.localPosition;
            LeftShoulderBone = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            RightShoulderBone = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            LeftHandBone = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            RightHandBone = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (LeftShoulderBone != null && RightShoulderBone != null) return;
        }

        foreach (Transform b in ownerRoot.GetComponentsInChildren<Transform>(true))
        {
            string n = b.name;
            if (RootPelvisBone == null && (n == "Bip001" || n == "mixamorig:Hips" || n == "Hips"))
            {
                RootPelvisBone = b;
                RootPelvisRestLocalPos = b.localPosition;
            }
            if (LeftShoulderBone == null && (n == "Bip001 L UpperArm" || n.EndsWith("LeftArm")))
                LeftShoulderBone = b;
            else if (RightShoulderBone == null && (n == "Bip001 R UpperArm" || n.EndsWith("RightArm")))
                RightShoulderBone = b;
            else if (LeftHandBone == null && (n == "Bip001 L Hand" || n.EndsWith("LeftHand")))
                LeftHandBone = b;
            else if (RightHandBone == null && (n == "Bip001 R Hand" || n.EndsWith("RightHand")))
                RightHandBone = b;
        }
    }
}
