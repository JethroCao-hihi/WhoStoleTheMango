using UnityEngine;
using UnityEngine.InputSystem;
using MangoThiefAI;
using MangoHeist.UI.Mobile;

namespace ThiefPlayer
{
    /// <summary>
    /// Player controller for the Thief character.
    /// Supports WASD movement, running with Stamina, jumping, crouching/stealth,
    /// hiding in bushes (ThiefHideSpot), climbing trees (ClimbableTree),
    /// harvesting mangoes (E), and delivering to the cart.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController), typeof(GardenPlayer), typeof(ThiefInventory))]
    public sealed class ThiefPlayerController : MonoBehaviour
    {
        [Header("Movement")]
        public Transform movementCamera;
        [Min(0f)] public float walkSpeed = 3.2f;
        [Min(0f)] public float runSpeed = 6.5f;
        [Min(0f)] public float crouchSpeed = 1.8f;
        [Min(0f)] public float jumpHeight = 1.25f;
        [Range(0f, 0.25f)] public float jumpTakeoffDelay = 0.09f;
        [Range(0f, 0.25f)] public float jumpLandHoldDuration = 0.08f;
        public float gravity = -25f;
        [Min(0f)] public float rotationSpeed = 14f;

        [Header("Crouch & Stealth")]
        [Range(0.35f, 0.9f)] public float crouchHeightRatio = 0.58f;
        [Min(1f)] public float crouchTransitionSpeed = 12f;

        [Header("Stamina")]
        [Min(1f)] public float maxStamina = 100f;
        [Min(0f)] public float staminaDrainPerSecond = 22f;
        [Min(0f)] public float staminaRegenPerSecond = 16f;
        [Min(0f)] public float staminaRegenDelay = 1.0f;
        [Min(0f)] public float minStaminaToRun = 15f;

        [Header("Climbing & Hiding")]
        [Min(0.5f)] public float climbSpeed = 2.5f;
        [Min(0.5f)] public float climbMountRange = 2.8f;
        [Min(0.5f)] public float hideRange = 2.2f;

        [Header("Interaction & Inventory")]
        [Min(0.5f)] public float interactionRange = 3.5f;
        [Min(1)] public int defaultCapacityIfUnlimited = 3;
        public LayerMask interactionMask = ~0;

        [Header("Delivery")]
        public ThiefCart cartTarget;

        [Header("Animation")]
        public ThiefAnimationDriver animationDriver;

        [Header("HUD")]
        public bool autoCreateHUD = true;

        public bool IsRunning { get; private set; }
        public bool IsMoving { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsHiddenInBush { get; private set; }
        public bool IsClimbing { get; private set; }
        public bool IsPerchedInTree { get; private set; }
        public bool IsExhausted { get; private set; }
        public bool IsStealthSilent => IsCrouching || IsHiddenInBush || IsPerchedInTree;

        public float CurrentStamina { get; private set; }
        public float StaminaNormalized => maxStamina > 0f ? Mathf.Clamp01(CurrentStamina / maxStamina) : 0f;
        public string CurrentPromptText { get; private set; } = string.Empty;
        public string StatusToastText { get; private set; } = string.Empty;
        public Color StatusToastColor { get; private set; } = Color.white;
        public bool HasActiveToast => statusToastTimer > 0f && !string.IsNullOrEmpty(StatusToastText);
        public float StatusToastNormalized => statusToastDuration > 0f ? Mathf.Clamp01(statusToastTimer / statusToastDuration) : 0f;
        public float BagFullPulseTimer { get; private set; }

        public ThiefHideSpot CurrentHideSpot { get; private set; }
        public ClimbableTree CurrentClimbTree { get; private set; }
        public MangoThiefAI.MangoTree NearestHarvestableTree { get; private set; }

        private CharacterController controller;
        private GardenPlayer player;
        private ThiefInventory inventory;
        private float verticalSpeed;

        // Crouch state
        private float standingHeight = 1.8f;
        private Vector3 standingCenter = new Vector3(0f, 0.9f, 0f);
        private bool crouchToggleActive;

        // Stamina state
        private float lastStaminaSpendTime = -999f;

        // Climbing state
        private bool climbingDown;
        private int climbSegment;
        private Vector3 climbStartPos;
        private Vector3 climbEndPos;
        private Vector3 climbPerchPos;
        private Vector3 climbFacingDir;
        private bool wasIncapacitated;

        // Pick fruit animation state
        private float pickFruitAnimTimer;
        private Vector3 pickFruitFacingDir;

        // Status toast feedback state
        private float statusToastTimer;
        private float statusToastDuration = 2.5f;

        // Jump timing & airborne state (syncs takeoff push-off, full jump arc, and landing recovery)
        private const float ReferenceJumpClipActiveDuration = 0.82f;
        private bool jumpWindupActive;
        private float jumpWindupTimer;
        private bool jumpInFlight;
        private float airborneTimer;
        private float jumpLandHoldTimer;

        // Audio state
        private bool wasGrounded = true;
        private float nextStepAudioTime;
        private float nextClimbAudioTime;
        private int lastMobileStruggleSign;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            player = GetComponent<GardenPlayer>();
            inventory = GetComponent<ThiefInventory>();

            if (controller != null)
            {
                standingHeight = Mathf.Max(0.8f, controller.height);
                standingCenter = controller.center;
            }

            if (inventory != null && inventory.capacity == 0 && defaultCapacityIfUnlimited > 0)
                inventory.capacity = defaultCapacityIfUnlimited;

            CurrentStamina = maxStamina;

            if (animationDriver == null) animationDriver = GetComponent<ThiefAnimationDriver>();
            if (movementCamera == null && Camera.main != null) movementCamera = Camera.main.transform;
            if (cartTarget == null) cartTarget = FindFirstObjectByType<ThiefCart>();
            if (cartTarget != null && inventory != null) cartTarget.BindPlayerInventory(inventory);
            if (autoCreateHUD && GetComponent<ThiefPlayerHUD>() == null)
                gameObject.AddComponent<ThiefPlayerHUD>();
        }

        private void Update()
        {
            if (statusToastTimer > 0f)
                statusToastTimer = Mathf.Max(0f, statusToastTimer - Time.deltaTime);
            if (BagFullPulseTimer > 0f)
                BagFullPulseTimer = Mathf.Max(0f, BagFullPulseTimer - Time.deltaTime);

            if (player == null || !player.IsAlive)
            {
                CurrentPromptText = string.Empty;
                if (animationDriver != null) animationDriver.Tick(0f, false);
                return;
            }

            // While knocked out or being carried, allow rapid alternating A/D presses to wake up faster
            if (player.IsKnockedOut || player.IsCarried)
            {
                wasIncapacitated = true;
                ExitSpecialStatesForIncapacitated();
                CurrentPromptText = "[A / D] Nhấn liên tục để vùng vẫy!";
                if (animationDriver != null) animationDriver.Tick(0f, false, ThiefStateId.Hide, sitting: true);
                HandleStruggleInput();
                return;
            }

            if (player.IsTiedToTree)
            {
                wasIncapacitated = true;
                CurrentPromptText = "Bạn đã bị trói vào cây!";
                if (animationDriver != null) animationDriver.Tick(0f, false, ThiefStateId.Hide, sitting: true);
                return;
            }

            if (wasIncapacitated)
            {
                wasIncapacitated = false;
                if (animationDriver != null) animationDriver.TriggerStandUp();
            }

            if (!player.CanMove)
            {
                CurrentPromptText = string.Empty;
                if (animationDriver != null) animationDriver.Tick(0f, false);
                return;
            }

            if (IsClimbing || IsPerchedInTree)
            {
                UpdateClimbing();
                UpdateStamina(false);
                UpdateContextPrompt();
                return;
            }

            if (IsHiddenInBush)
            {
                UpdateBushHiding();
                UpdateStamina(false);
                UpdateContextPrompt();
                return;
            }

            HandleCrouch();
            HandleMovement();
            HandleInteraction();
            UpdateContextPrompt();
        }

        private void ResetJumpState()
        {
            jumpWindupActive = false;
            jumpWindupTimer = 0f;
            jumpInFlight = false;
            airborneTimer = 0f;
            jumpLandHoldTimer = 0f;
        }

        private void ExitSpecialStatesForIncapacitated()
        {
            if (IsHiddenInBush) ExitBushHide();
            if (IsClimbing || IsPerchedInTree) ForceExitClimb();
            ResetJumpState();
            crouchToggleActive = false;
            IsCrouching = false;
            MobileVirtualInput.SetToggleState(MobileActionId.Crouch, false);
            MobileVirtualInput.SetToggleState(MobileActionId.Sprint, false);
            ApplyColliderHeight(standingHeight);
        }

        private void HandleStruggleInput()
        {
            Keyboard keyboard = Keyboard.current;
            bool leftPressed = keyboard != null && (keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame);
            bool rightPressed = keyboard != null && (keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame);

            if (UIControlModeSettings.IsMobileMode)
            {
                // Allow mobile players to wiggle joystick left/right OR tap Harvest/Jump to struggle free!
                float joyX = MobileVirtualInput.MoveInput.x;
                if (joyX <= -0.55f && lastMobileStruggleSign != -1)
                {
                    lastMobileStruggleSign = -1;
                    leftPressed = true;
                }
                else if (joyX >= 0.55f && lastMobileStruggleSign != 1)
                {
                    lastMobileStruggleSign = 1;
                    rightPressed = true;
                }
                else if (Mathf.Abs(joyX) < 0.25f)
                {
                    lastMobileStruggleSign = 0;
                }

                if (MobileVirtualInput.ConsumePress(MobileActionId.ThiefHarvest))
                    leftPressed = true;
                if (MobileVirtualInput.ConsumePress(MobileActionId.Jump))
                    rightPressed = true;
            }

            if (leftPressed)
            {
                player.RegisterStruggleInput(false);
                GameAudioManager.Play2D(GameSoundId.ThiefStruggle);
            }
            if (rightPressed)
            {
                player.RegisterStruggleInput(true);
                GameAudioManager.Play2D(GameSoundId.ThiefStruggle);
            }
        }

        private void HandleCrouch()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.cKey.wasPressedThisFrame)
                crouchToggleActive = !crouchToggleActive;

            bool holdCrouch = keyboard != null && (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed);
            bool mobileCrouch = UIControlModeSettings.IsMobileMode &&
                                MobileVirtualInput.IsToggled(MobileActionId.Crouch);
            bool wantsCrouch = crouchToggleActive || holdCrouch || mobileCrouch;

            if (!wantsCrouch && IsCrouching && !CanStandUp())
                wantsCrouch = true;

            IsCrouching = wantsCrouch;
            float targetHeight = IsCrouching ? standingHeight * crouchHeightRatio : standingHeight;
            ApplyColliderHeight(targetHeight);
        }

        private void ApplyColliderHeight(float targetHeight)
        {
            if (controller == null) return;
            float nextHeight = Mathf.Lerp(controller.height, targetHeight, 1f - Mathf.Exp(-crouchTransitionSpeed * Time.deltaTime));
            if (Mathf.Abs(nextHeight - targetHeight) < 0.005f) nextHeight = targetHeight;

            float bottomOffset = standingCenter.y - standingHeight * 0.5f;
            controller.height = nextHeight;
            controller.center = new Vector3(standingCenter.x, bottomOffset + nextHeight * 0.5f, standingCenter.z);
        }

        private bool CanStandUp()
        {
            if (controller == null) return true;
            float radius = Mathf.Max(0.1f, controller.radius * 0.9f);
            float bottomY = transform.position.y + (standingCenter.y - standingHeight * 0.5f) + radius + 0.05f;
            float topY = transform.position.y + (standingCenter.y + standingHeight * 0.5f) - radius - 0.02f;
            if (topY <= bottomY) return true;

            Vector3 p1 = new Vector3(transform.position.x, bottomY, transform.position.z);
            Vector3 p2 = new Vector3(transform.position.x, topY, transform.position.z);

            Collider[] hits = Physics.OverlapCapsule(p1, p2, radius, ~0, QueryTriggerInteraction.Ignore);
            foreach (Collider hit in hits)
            {
                if (hit != null && !hit.transform.IsChildOf(transform) && hit != controller)
                    return false;
            }
            return true;
        }

        private void HandleMovement()
        {
            if (controller == null) controller = GetComponent<CharacterController>();
            if (controller == null || !controller.enabled || !gameObject.activeInHierarchy) return;

            Keyboard keyboard = Keyboard.current;
            Vector2 input = Vector2.zero;
            bool wantsRun = false;
            bool jump = false;

            bool pcWantsRun = false;
            if (keyboard != null)
            {
                input.x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                    - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
                input.y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                    - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
                pcWantsRun = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                wantsRun = pcWantsRun;
                jump = keyboard.spaceKey.wasPressedThisFrame;
            }

            if (UIControlModeSettings.IsMobileMode)
            {
                input += MobileVirtualInput.MoveInput;
                // Only engage joystick push-to-sprint when NOT crouched!
                if (!MobileVirtualInput.IsToggled(MobileActionId.Crouch))
                {
                    wantsRun = wantsRun || MobileVirtualInput.IsAutoSprinting;
                }
                if (MobileVirtualInput.ConsumePress(MobileActionId.Jump))
                {
                    jump = true;
                    // Tapping Jump while crouched smoothly stands up so the player can jump cleanly
                    if (MobileVirtualInput.IsToggled(MobileActionId.Crouch) && CanStandUp())
                    {
                        MobileVirtualInput.SetToggleState(MobileActionId.Crouch, false);
                        crouchToggleActive = false;
                        IsCrouching = false;
                    }
                }
            }

            float deltaTime = Time.deltaTime;
            Vector3 forward = movementCamera != null ? movementCamera.forward : Vector3.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            input = Vector2.ClampMagnitude(input, 1f);

            Vector3 moveDirection = forward * input.y + right * input.x;
            bool hasMoveInput = moveDirection.sqrMagnitude > 0.001f;

            // Only PC explicit Shift auto-stands out of crouch; Mobile crouch stays locked while sneaking!
            if (pcWantsRun && hasMoveInput && IsCrouching && CanStandUp())
            {
                crouchToggleActive = false;
                IsCrouching = false;
                MobileVirtualInput.SetToggleState(MobileActionId.Crouch, false);
            }

            bool canRun = !IsCrouching && !IsExhausted && CurrentStamina > 0.1f;
            bool run = wantsRun && hasMoveInput && canRun;
            UpdateStamina(run);

            bool groundedBeforeMove = controller.isGrounded;
            float effectiveGravity = Mathf.Min(-0.01f, gravity);

            if (IsCrouching && jumpWindupActive)
            {
                jumpWindupActive = false;
                jumpWindupTimer = 0f;
            }

            if (jumpLandHoldTimer > 0f)
                jumpLandHoldTimer = Mathf.Max(0f, jumpLandHoldTimer - deltaTime);

            // Start takeoff push-off on the ground first so the legs visibly push before flying up
            if (groundedBeforeMove && jump && !IsCrouching && !jumpWindupActive && !jumpInFlight)
            {
                jumpLandHoldTimer = 0f;
                pickFruitAnimTimer = 0f;
                if (jumpTakeoffDelay > 0.005f)
                {
                    jumpWindupActive = true;
                    jumpWindupTimer = jumpTakeoffDelay;
                }
                else
                {
                    LaunchVerticalJump(effectiveGravity);
                }
            }

            if (jumpWindupActive)
            {
                jumpWindupTimer -= deltaTime;
                // Launch once push-off finishes, or immediately if stepping off a ledge during push-off
                if (jumpWindupTimer <= 0f || !groundedBeforeMove)
                {
                    jumpWindupActive = false;
                    jumpWindupTimer = 0f;
                    LaunchVerticalJump(effectiveGravity);
                }
            }

            if (groundedBeforeMove && !jumpInFlight && verticalSpeed < 0f)
                verticalSpeed = -2f;

            verticalSpeed += effectiveGravity * deltaTime;

            // Rotation
            if (pickFruitAnimTimer > 0f)
            {
                pickFruitAnimTimer = Mathf.Max(0f, pickFruitAnimTimer - deltaTime);
                if (run || jump || jumpWindupActive || jumpInFlight)
                    pickFruitAnimTimer = 0f;
            }

            if (hasMoveInput)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-rotationSpeed * deltaTime));
            }
            else if (pickFruitAnimTimer > 0f && pickFruitFacingDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(pickFruitFacingDir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-rotationSpeed * deltaTime));
            }

            // Move (slightly dampen horizontal speed during the brief 0.09s push-off when standing/walking for natural weight)
            float speed = IsCrouching ? crouchSpeed : (run ? runSpeed : walkSpeed);
            Vector3 motion = (moveDirection * speed + Vector3.up * verticalSpeed) * deltaTime;
            CollisionFlags moveFlags = controller.Move(motion);
            if ((moveFlags & CollisionFlags.Above) != 0 && verticalSpeed > 0f)
                verticalSpeed = 0f;

            bool groundedAfterMove = controller.isGrounded;
            if (groundedAfterMove)
            {
                if (!wasGrounded && (verticalSpeed < -3.5f || jumpInFlight))
                    GameAudioManager.Play3D(GameSoundId.ThiefLand, transform.position);

                // Landed from an active jump once descending (or if blocked right off the ground)
                if (jumpInFlight && verticalSpeed <= 0.05f)
                {
                    jumpInFlight = false;
                    jumpLandHoldTimer = hasMoveInput ? jumpLandHoldDuration * 0.6f : jumpLandHoldDuration;
                }

                airborneTimer = 0f;
            }
            else
            {
                airborneTimer += deltaTime;
            }
            wasGrounded = groundedAfterMove;

            Vector3 horizVel = controller.velocity;
            horizVel.y = 0f;
            float currentSpeed = horizVel.magnitude;
            IsMoving = currentSpeed > 0.1f;
            IsRunning = IsMoving && run;

            if (IsMoving && groundedAfterMove && !jumpWindupActive && !jumpInFlight && Time.time >= nextStepAudioTime)
            {
                if (IsCrouching)
                {
                    GameAudioManager.Play3D(GameSoundId.ThiefStepCrouch, transform.position);
                    nextStepAudioTime = Time.time + 0.52f;
                }
                else if (IsRunning)
                {
                    GameAudioManager.Play3D(GameSoundId.ThiefStepRun, transform.position);
                    nextStepAudioTime = Time.time + 0.30f;
                }
                else
                {
                    GameAudioManager.Play3D(GameSoundId.ThiefStepWalk, transform.position);
                    nextStepAudioTime = Time.time + 0.44f;
                }
            }

            if (animationDriver != null)
            {
                ThiefStateId animState = ThiefStateId.Idle;
                // Keep isJumping active continuously: takeoff push-off -> full ascent & descent -> landing knee compression
                bool animJumping = jumpWindupActive
                    || jumpInFlight
                    || (!groundedAfterMove && airborneTimer > 0.10f)
                    || jumpLandHoldTimer > 0f;

                float expectedAirtime = 2f * Mathf.Sqrt(2f * Mathf.Max(0.25f, jumpHeight) / Mathf.Abs(effectiveGravity));
                float totalJumpWindow = jumpTakeoffDelay + expectedAirtime + jumpLandHoldDuration;
                float jumpAnimSpeed = Mathf.Clamp(ReferenceJumpClipActiveDuration / Mathf.Max(0.3f, totalJumpWindow), 0.75f, 1.45f);

                // Keep PickFruit animation playing briefly even if player was slightly moving or crouching
                bool holdPickAnim = pickFruitAnimTimer > 0.35f && !run && !animJumping;
                float animSpeed = holdPickAnim ? 0f : currentSpeed;
                bool animCrouch = holdPickAnim ? false : IsCrouching;
                animationDriver.Tick(
                    animSpeed,
                    IsRunning,
                    animState,
                    climbing: false,
                    crouching: animCrouch,
                    jumping: animJumping,
                    sitting: false,
                    jumpSpeed: jumpAnimSpeed);
            }
        }

        private void LaunchVerticalJump(float effectiveGravity)
        {
            jumpInFlight = true;
            airborneTimer = 0f;
            verticalSpeed = Mathf.Sqrt(Mathf.Max(0.1f, jumpHeight) * -2f * effectiveGravity);
            GameAudioManager.Play3D(GameSoundId.ThiefJump, transform.position);
        }

        private void UpdateStamina(bool isSpending)
        {
            if (isSpending)
            {
                CurrentStamina = Mathf.Max(0f, CurrentStamina - staminaDrainPerSecond * Time.deltaTime);
                lastStaminaSpendTime = Time.time;
                if (CurrentStamina <= 0.01f)
                {
                    if (!IsExhausted)
                        GameAudioManager.Play2D(GameSoundId.ThiefExhausted);
                    IsExhausted = true;
                }
            }
            else if (Time.time - lastStaminaSpendTime >= staminaRegenDelay)
            {
                CurrentStamina = Mathf.Min(maxStamina, CurrentStamina + staminaRegenPerSecond * Time.deltaTime);
                if (IsExhausted && CurrentStamina >= minStaminaToRun)
                    IsExhausted = false;
            }
        }

        private void HandleInteraction()
        {
            Keyboard keyboard = Keyboard.current;
            bool mobileMode = UIControlModeSettings.IsMobileMode;
            if (keyboard == null && !mobileMode) return;

            // Auto-delivery near cart
            if (cartTarget != null && inventory != null && inventory.MangoCount > 0)
            {
                if (cartTarget.IsWithinDeliveryRange(transform.position))
                {
                    int count = inventory.MangoCount;
                    inventory.Clear();
                    cartTarget.ReceiveMangoes(count);
                    ShowToast($"Đã giao +{count} quả xoài vào xe đẩy! (Tổng: {cartTarget.TotalMangoes})", new Color(0.45f, 1f, 0.55f), 2.8f);
                    Debug.Log($"[ThiefPlayer] Delivered {count} mangoes to cart!");
                }
            }

            // Press E (PC) or Harvest button (Mobile) to harvest from nearest mango tree
            bool harvestPressed = (keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
                                  (mobileMode && MobileVirtualInput.ConsumePress(MobileActionId.ThiefHarvest));
            if (harvestPressed)
            {
                TryHarvestNearestTree();
            }

            // Press F (PC) or Bush Hide button (Mobile) to hide in nearest bush
            bool bushPressed = (keyboard != null && keyboard.fKey.wasPressedThisFrame) ||
                               (mobileMode && MobileVirtualInput.ConsumePress(MobileActionId.ThiefBushHide));
            if (bushPressed)
            {
                ThiefHideSpot spot = FindNearestHideSpot(out _);
                if (spot != null)
                {
                    EnterBushHide(spot);
                    return;
                }
            }

            // Press V (PC) or Climb/Interact button (Mobile) to climb nearest tree (or hide in bush if right beside one!)
            bool climbPressed = (keyboard != null && keyboard.vKey.wasPressedThisFrame) ||
                                (mobileMode && MobileVirtualInput.ConsumePress(MobileActionId.ThiefInteract));
            if (climbPressed)
            {
                ClimbableTree tree = FindNearestClimbableTree(out _);
                if (tree != null)
                {
                    BeginClimbUp(tree);
                }
                else if (mobileMode)
                {
                    ThiefHideSpot spot = FindNearestHideSpot(out _);
                    if (spot != null) EnterBushHide(spot);
                }
            }
        }

        private void EnterBushHide(ThiefHideSpot spot)
        {
            if (spot == null) return;
            ResetJumpState();
            IsHiddenInBush = true;
            CurrentHideSpot = spot;
            IsMoving = false;
            IsRunning = false;
            IsCrouching = true;
            crouchToggleActive = true;
            ApplyColliderHeight(standingHeight * crouchHeightRatio);

            if (controller != null) controller.enabled = false;
            transform.position = new Vector3(spot.Position.x, transform.position.y, spot.Position.z);
            if (controller != null) controller.enabled = true;
            GameAudioManager.Play3D(GameSoundId.ThiefBushHide, transform.position);
        }

        private void UpdateBushHiding()
        {
            IsMoving = false;
            IsRunning = false;
            if (animationDriver != null)
                animationDriver.Tick(0f, false, ThiefStateId.Idle, crouching: true, sitting: false);

            Keyboard keyboard = Keyboard.current;
            bool exitPressed = (keyboard != null && (keyboard.fKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)) ||
                               (UIControlModeSettings.IsMobileMode &&
                                (MobileVirtualInput.ConsumePress(MobileActionId.ThiefBushHide) ||
                                 MobileVirtualInput.ConsumePress(MobileActionId.Jump) ||
                                 MobileVirtualInput.ConsumePress(MobileActionId.ThiefInteract)));
            if (exitPressed)
            {
                ExitBushHide();
            }
        }

        private void ExitBushHide()
        {
            GameAudioManager.Play3D(GameSoundId.ThiefBushHide, transform.position, 0.7f);
            IsHiddenInBush = false;
            CurrentHideSpot = null;
            if (CanStandUp())
            {
                IsCrouching = false;
                crouchToggleActive = false;
                MobileVirtualInput.SetToggleState(MobileActionId.Crouch, false);
            }
        }

        private bool BeginClimbUp(ClimbableTree tree)
        {
            if (tree == null || !tree.TryReserveForPlayer(this)) return false;

            ResetJumpState();
            CurrentClimbTree = tree;
            climbStartPos = tree.climbStartPoint.position;
            climbPerchPos = tree.hidePoint.position;
            climbEndPos = tree.climbEndPoint.position;

            // Safety clamp: never allow climbEndPos to overshoot above the perch/canopy
            if (climbEndPos.y > climbPerchPos.y + 0.15f)
                climbEndPos.y = climbPerchPos.y;

            Vector3 toTrunk = tree.transform.position - transform.position;
            toTrunk.y = 0f;
            if (toTrunk.sqrMagnitude < 0.001f)
            {
                toTrunk = climbEndPos - climbStartPos;
                toTrunk.y = 0f;
            }
            climbFacingDir = toTrunk.sqrMagnitude > 0.001f ? toTrunk.normalized : transform.forward;

            if (controller != null) controller.enabled = false;
            transform.position = new Vector3(climbStartPos.x, transform.position.y, climbStartPos.z);
            transform.rotation = Quaternion.LookRotation(climbFacingDir);
            IsClimbing = true;
            IsPerchedInTree = false;
            climbingDown = false;
            climbSegment = 0;
            IsMoving = false;
            IsRunning = false;
            IsCrouching = false;
            crouchToggleActive = false;
            pickFruitAnimTimer = 0f;
            return true;
        }

        private void UpdateClimbing()
        {
            Keyboard keyboard = Keyboard.current;

            if (IsPerchedInTree)
            {
                if (animationDriver != null)
                    animationDriver.Tick(0f, false, ThiefStateId.TreeHide, sitting: true);

                bool mobile = UIControlModeSettings.IsMobileMode;
                if ((keyboard != null && keyboard.eKey.wasPressedThisFrame) ||
                    (mobile && MobileVirtualInput.ConsumePress(MobileActionId.ThiefHarvest)))
                {
                    TryHarvestNearestTree();
                }

                if ((keyboard != null && (keyboard.vKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)) ||
                    (mobile && (MobileVirtualInput.ConsumePress(MobileActionId.ThiefInteract) || MobileVirtualInput.ConsumePress(MobileActionId.Jump))))
                {
                    IsPerchedInTree = false;
                    IsClimbing = true;
                    climbingDown = true;
                    climbSegment = 0;
                }
                return;
            }

            Vector3 target = climbSegment == 0 ? climbEndPos : (climbingDown ? climbStartPos : climbPerchPos);
            transform.position = Vector3.MoveTowards(transform.position, target, climbSpeed * Time.deltaTime);
            if (Time.time >= nextClimbAudioTime)
            {
                GameAudioManager.Play3D(GameSoundId.ThiefClimb, transform.position);
                nextClimbAudioTime = Time.time + 0.38f;
            }

            Vector3 lookDir = climbFacingDir;
            if (lookDir.sqrMagnitude < 0.001f)
            {
                lookDir = target - transform.position;
                lookDir.y = 0f;
            }
            if (lookDir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(lookDir), 10f * Time.deltaTime);

            if (animationDriver != null)
            {
                ThiefStateId state = climbingDown ? ThiefStateId.ClimbDown : ThiefStateId.ClimbTree;
                animationDriver.Tick(climbSpeed, false, state, climbing: true);
            }

            if ((transform.position - target).sqrMagnitude > 0.0025f) return;

            if (climbSegment == 0)
            {
                climbSegment = 1;
                return;
            }

            IsClimbing = false;
            if (climbingDown)
            {
                climbingDown = false;
                if (controller != null) controller.enabled = true;
                verticalSpeed = -2f;
                if (CurrentClimbTree != null)
                {
                    CurrentClimbTree.ReleaseForPlayer(this);
                    CurrentClimbTree = null;
                }
            }
            else
            {
                IsPerchedInTree = true;
            }
        }

        private void ForceExitClimb()
        {
            IsClimbing = false;
            IsPerchedInTree = false;
            climbingDown = false;
            if (controller != null) controller.enabled = true;
            if (CurrentClimbTree != null)
            {
                CurrentClimbTree.ReleaseForPlayer(this);
                CurrentClimbTree = null;
            }
        }

        private void ShowToast(string message, Color color, float duration = 2.5f)
        {
            StatusToastText = message;
            StatusToastColor = color;
            statusToastDuration = Mathf.Max(0.2f, duration);
            statusToastTimer = statusToastDuration;
        }

        private bool TryHarvestNearestTree()
        {
            MangoThiefAI.MangoTree nearestTree = FindNearestHarvestableTree(out _);
            if (nearestTree == null || inventory == null)
                return false;

            if (inventory.IsFull)
            {
                BagFullPulseTimer = 1.4f;
                ShowToast($"Túi đã đầy ({inventory.MangoCount}/{inventory.capacity})! Đi theo cột sáng vàng để giao về xe đẩy!", new Color(1f, 0.80f, 0.22f), 2.6f);
                GameAudioManager.Play2D(GameSoundId.ThiefExhausted, 0.55f);
                return false;
            }

            if (nearestTree.TryHarvest(inventory, transform.position, interactionRange))
            {
                Vector3 toTree = nearestTree.transform.position - transform.position;
                toTree.y = 0f;
                if (toTree.sqrMagnitude > 0.001f)
                    pickFruitFacingDir = toTree.normalized;

                pickFruitAnimTimer = 0.75f;
                if (animationDriver != null) animationDriver.TriggerPickFruit();
                GameAudioManager.Play3D(GameSoundId.ThiefHarvest, transform.position);

                if (inventory.IsFull)
                {
                    BagFullPulseTimer = 1.8f;
                    ShowToast($"Túi đã đầy ({inventory.MangoCount}/{inventory.capacity})! Theo cột sáng mang xoài về xe đẩy!", new Color(1f, 0.90f, 0.30f), 3.2f);
                }
                else if (inventory.MangoCount == 1)
                {
                    ShowToast("Cột sáng tại xe đẩy đã bật — mang xoài về giao bất cứ lúc nào!", new Color(1f, 0.92f, 0.55f), 2.8f);
                }

                Debug.Log($"[ThiefPlayer] Harvested mango! Total in backpack: {inventory.MangoCount}/{inventory.capacity}");
                return true;
            }
            return false;
        }

        private MangoThiefAI.MangoTree FindNearestHarvestableTree(out float nearestDist)
        {
            if (IsPerchedInTree && CurrentClimbTree != null)
            {
                MangoThiefAI.MangoTree perchedTree = CurrentClimbTree.GetComponent<MangoThiefAI.MangoTree>();
                if (perchedTree != null && perchedTree.HasMangoes)
                {
                    nearestDist = 0f;
                    return perchedTree;
                }
            }

            MangoThiefAI.MangoTree nearest = null;
            nearestDist = float.MaxValue;
            foreach (MangoThiefAI.MangoTree tree in MangoThiefAI.MangoTree.ActiveTrees)
            {
                if (tree == null || !tree.HasMangoes) continue;
                float effectiveRange = Mathf.Max(interactionRange, 2.8f);
                if (!tree.IsWithinHarvestRange(transform.position, effectiveRange)) continue;
                float dist = tree.GetHorizontalDistance(transform.position);
                if (dist < nearestDist)
                {
                    nearestDist = dist;
                    nearest = tree;
                }
            }
            return nearest;
        }

        private ThiefHideSpot FindNearestHideSpot(out float nearestDist)
        {
            ThiefHideSpot nearest = null;
            nearestDist = hideRange;
            foreach (ThiefHideSpot spot in ThiefHideSpot.ActiveSpots)
            {
                if (spot == null || !spot.isActiveAndEnabled) continue;
                float dist = Vector3.Distance(transform.position, spot.Position);
                if (dist <= nearestDist)
                {
                    nearestDist = dist;
                    nearest = spot;
                }
            }
            return nearest;
        }

        private ClimbableTree FindNearestClimbableTree(out float nearestDist)
        {
            ClimbableTree nearest = null;
            nearestDist = float.MaxValue;
            foreach (ClimbableTree tree in ClimbableTree.ActiveTrees)
            {
                if (tree == null || !tree.IsAvailableForPlayer(this)) continue;
                Vector3 delta = transform.position - tree.climbStartPoint.position;
                if (Mathf.Abs(delta.y) > 2.5f) continue;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist <= climbMountRange && dist < nearestDist)
                {
                    nearestDist = dist;
                    nearest = tree;
                }
            }
            return nearest;
        }

        private void UpdateContextPrompt()
        {
            NearestHarvestableTree = FindNearestHarvestableTree(out _);

            if (IsClimbing)
            {
                CurrentPromptText = climbingDown ? "Đang leo xuống..." : "Đang trèo lên cây...";
                return;
            }

            if (IsPerchedInTree)
            {
                if (NearestHarvestableTree != null && inventory != null && !inventory.IsFull)
                    CurrentPromptText = "[E] Hái xoài  |  [V / Space] Leo xuống cây";
                else
                    CurrentPromptText = "[V / Space] Leo xuống cây";
                return;
            }

            if (IsHiddenInBush)
            {
                CurrentPromptText = "[F / Space] Rời khỏi bụi";
                return;
            }

            if (inventory != null && inventory.IsFull)
            {
                if (cartTarget != null)
                {
                    float distToCart = cartTarget.GetHorizontalDistance(transform.position);
                    CurrentPromptText = cartTarget.IsWithinDeliveryRange(transform.position)
                        ? "Đang giao xoài về xe đẩy..."
                        : $"Túi đã đầy ({inventory.MangoCount}/{inventory.capacity})! Theo cột sáng về xe đẩy ({Mathf.CeilToInt(distToCart)}m)";
                    return;
                }
            }

            if (NearestHarvestableTree != null)
            {
                string bagInfo = inventory != null && inventory.capacity > 0
                    ? $" — Túi {inventory.MangoCount}/{inventory.capacity}"
                    : string.Empty;
                CurrentPromptText = $"[E] Hái xoài (cây còn {NearestHarvestableTree.MangoCount} quả{bagInfo})";
                return;
            }

            ClimbableTree tree = FindNearestClimbableTree(out _);
            ThiefHideSpot spot = FindNearestHideSpot(out _);

            if (tree != null && spot != null)
            {
                CurrentPromptText = "[V] Trèo lên cây  |  [F] Núp vào bụi";
                return;
            }

            if (tree != null)
            {
                CurrentPromptText = "[V] Trèo lên cây";
                return;
            }

            if (spot != null)
            {
                CurrentPromptText = "[F] Núp vào bụi";
                return;
            }

            CurrentPromptText = string.Empty;
        }

        private void OnDisable()
        {
            if (IsHiddenInBush) ExitBushHide();
            if (IsClimbing || IsPerchedInTree) ForceExitClimb();
            if (animationDriver != null) animationDriver.Tick(0f, false);
            verticalSpeed = 0f;
        }
    }
}
