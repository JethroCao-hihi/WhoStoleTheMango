using UnityEngine;

namespace MangoThiefAI
{
    /// <summary>Visual output only. No animation event or clip controls gameplay.</summary>
    [DisallowMultipleComponent]
    public sealed class ThiefAnimationDriver : MonoBehaviour
    {
        public Animator animator;
        [Min(0.001f)] public float movingThreshold = 0.05f;
        private static readonly int Walk = Animator.StringToHash("isWalk");
        private static readonly int Run = Animator.StringToHash("isRun");
        private static readonly int Crouch = Animator.StringToHash("isCrouch");
        private static readonly int Jumping = Animator.StringToHash("isJumping");
        private static readonly int Sitting = Animator.StringToHash("isSitting");
        private static readonly int StandUp = Animator.StringToHash("StandUp");
        private static readonly int PickFruit = Animator.StringToHash("PickFruit");
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int CrouchSpeed = Animator.StringToHash("CrouchSpeed");
        private static readonly int JumpSpeed = Animator.StringToHash("JumpSpeed");
        private static readonly int Action = Animator.StringToHash("Action");
        private static readonly int State = Animator.StringToHash("AIState");

        private RuntimeAnimatorController cachedController;
        private Animator cachedAnimator;
        private bool hasWalk;
        private bool hasRun;
        private bool hasCrouch;
        private bool hasJumping;
        private bool hasSitting;
        private bool hasStandUp;
        private bool hasPickFruit;
        private bool hasSpeed;
        private bool hasCrouchSpeed;
        private bool hasJumpSpeed;
        private bool hasAction;
        private bool hasState;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            RefreshParameters();
        }

        private void RefreshParameters()
        {
            cachedAnimator = animator;
            cachedController = animator != null ? animator.runtimeAnimatorController : null;
            hasWalk = hasRun = hasCrouch = hasJumping = hasSitting = hasStandUp = hasPickFruit = hasSpeed = hasCrouchSpeed = hasJumpSpeed = hasAction = hasState = false;
            if (cachedController == null) return;
            animator.applyRootMotion = false;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Bool)
                {
                    if (parameter.nameHash == Walk) hasWalk = true;
                    if (parameter.nameHash == Run) hasRun = true;
                    if (parameter.nameHash == Crouch) hasCrouch = true;
                    if (parameter.nameHash == Jumping) hasJumping = true;
                    if (parameter.nameHash == Sitting) hasSitting = true;
                }
                if (parameter.nameHash == StandUp && parameter.type == AnimatorControllerParameterType.Trigger)
                    hasStandUp = true;
                if (parameter.nameHash == PickFruit && parameter.type == AnimatorControllerParameterType.Trigger)
                    hasPickFruit = true;
                if (parameter.nameHash == Speed && parameter.type == AnimatorControllerParameterType.Float)
                    hasSpeed = true;
                if (parameter.nameHash == CrouchSpeed && parameter.type == AnimatorControllerParameterType.Float)
                    hasCrouchSpeed = true;
                if (parameter.nameHash == JumpSpeed && parameter.type == AnimatorControllerParameterType.Float)
                    hasJumpSpeed = true;
                if (parameter.nameHash == Action && parameter.type == AnimatorControllerParameterType.Int)
                    hasAction = true;
                if (parameter.nameHash == State && parameter.type == AnimatorControllerParameterType.Int)
                    hasState = true;
            }
            if (!hasWalk || !hasRun)
                Debug.LogWarning("Thief Animator needs Bool isWalk and isRun. Use Tools/Thief AI/Create Locomotion Controller.", this);
        }

        public void Tick(float actualSpeed, bool requestedRun, ThiefStateId state = ThiefStateId.Idle, bool climbing = false,
            bool crouching = false, bool jumping = false, bool sitting = false, float jumpSpeed = 1f)
        {
            if (!isActiveAndEnabled || animator == null) return;
            Apply(actualSpeed, requestedRun, state, climbing, crouching, jumping, sitting, jumpSpeed);
        }

        public void TriggerStandUp()
        {
            if (!isActiveAndEnabled || animator == null) return;
            if (cachedAnimator != animator || cachedController != animator.runtimeAnimatorController)
                RefreshParameters();
            if (hasStandUp) animator.SetTrigger(StandUp);
        }

        public void TriggerPickFruit()
        {
            if (!isActiveAndEnabled || animator == null) return;
            if (cachedAnimator != animator || cachedController != animator.runtimeAnimatorController)
                RefreshParameters();
            if (hasPickFruit)
            {
                animator.ResetTrigger(PickFruit);
                animator.SetTrigger(PickFruit);
            }
        }

        private void Apply(float actualSpeed, bool requestedRun, ThiefStateId state = ThiefStateId.Idle, bool climbing = false,
            bool crouching = false, bool jumping = false, bool sitting = false, float jumpSpeed = 1f)
        {
            if (animator == null) return;
            if (cachedAnimator != animator || cachedController != animator.runtimeAnimatorController)
                RefreshParameters();
            if (cachedController == null) return;

            bool moving = actualSpeed > Mathf.Max(0.001f, movingThreshold);
            int action = state == ThiefStateId.StealMango ? 1
                : state == ThiefStateId.Hide && !moving ? 2
                : state == ThiefStateId.ClimbTree && climbing ? 3
                : state == ThiefStateId.TreeHide ? 4
                : state == ThiefStateId.ClimbDown && climbing ? 5 : 0;

            bool effectiveSitting = sitting || action == 2 || action == 4;
            bool allowStandingLocomotion = action == 0 && !crouching && !effectiveSitting && !jumping;

            if (hasWalk) animator.SetBool(Walk, moving && !requestedRun && allowStandingLocomotion);
            if (hasRun) animator.SetBool(Run, moving && requestedRun && allowStandingLocomotion);
            if (hasCrouch) animator.SetBool(Crouch, crouching && !effectiveSitting && !jumping && !climbing);
            if (hasJumping) animator.SetBool(Jumping, jumping && !climbing && !effectiveSitting);
            if (hasSitting) animator.SetBool(Sitting, effectiveSitting);
            if (hasSpeed) animator.SetFloat(Speed, actualSpeed);
            if (hasCrouchSpeed) animator.SetFloat(CrouchSpeed, moving ? 1f : 0f);
            if (hasJumpSpeed) animator.SetFloat(JumpSpeed, Mathf.Clamp(jumpSpeed, 0.4f, 2.5f));
            if (hasAction) animator.SetInteger(Action, action);
            if (hasState) animator.SetInteger(State, (int)state);
        }

        private void OnDisable() => Apply(0f, false);
    }
}
