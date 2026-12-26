using UnityEngine;
using UnityEngine.InputSystem;
using MangoThiefAI;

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
        [Min(0f)] public float jumpHeight = 1.6f;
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
        [Min(0.5f)] public float climbMountRange = 2.2f;
        [Min(0.5f)] public float hideRange = 2.2f;

        [Header("Interaction & Inventory")]
        [Min(0.5f)] public float interactionRange = 2.2f;
        [Min(0)] public int defaultCapacityIfUnlimited = 5;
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
        private bool wasIncapacitated;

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
            if (autoCreateHUD && GetComponent<ThiefPlayerHUD>() == null)
                gameObject.AddComponent<ThiefPlayerHUD>();
        }

        private void Update()
        {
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

        private void ExitSpecialStatesForIncapacitated()
        {
            if (IsHiddenInBush) ExitBushHide();
            if (IsClimbing || IsPerchedInTree) ForceExitClimb();
            crouchToggleActive = false;
            IsCrouching = false;
            ApplyColliderHeight(standingHeight);
        }

        private void HandleStruggleInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            bool leftPressed = keyboard.aKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame;
            bool rightPressed = keyboard.dKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame;

            if (leftPressed) player.RegisterStruggleInput(false);
            if (rightPressed) player.RegisterStruggleInput(true);
        }

        private void HandleCrouch()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.cKey.wasPressedThisFrame)
                crouchToggleActive = !crouchToggleActive;

            bool holdCrouch = keyboard != null && (keyboard.leftCtrlKey.isPressed || keyboard.rightCtrlKey.isPressed);
            bool wantsCrouch = crouchToggleActive || holdCrouch;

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

            if (keyboard != null)
            {
                input.x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                    - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
                input.y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                    - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
                wantsRun = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                jump = keyboard.spaceKey.wasPressedThisFrame;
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

            // If player holds Shift while crouching and can stand, auto-stand to sprint
            if (wantsRun && hasMoveInput && IsCrouching && CanStandUp())
            {
                crouchToggleActive = false;
                IsCrouching = false;
            }

            bool canRun = !IsCrouching && !IsExhausted && CurrentStamina > 0.1f;
            bool run = wantsRun && hasMoveInput && canRun;
            UpdateStamina(run);

            bool grounded = controller.isGrounded;
            if (grounded && verticalSpeed < 0f) verticalSpeed = -2f;
            float effectiveGravity = Mathf.Min(-0.01f, gravity);

            if (grounded && jump && !IsCrouching)
                verticalSpeed = Mathf.Sqrt(jumpHeight * -2f * effectiveGravity);

            verticalSpeed += effectiveGravity * deltaTime;

            // Rotation
            if (hasMoveInput)
            {
                Quaternion targetRot = Quaternion.LookRotation(moveDirection);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 1f - Mathf.Exp(-rotationSpeed * deltaTime));
            }

            // Move
            float speed = IsCrouching ? crouchSpeed : (run ? runSpeed : walkSpeed);
            Vector3 motion = (moveDirection * speed + Vector3.up * verticalSpeed) * deltaTime;
            controller.Move(motion);

            Vector3 horizVel = controller.velocity;
            horizVel.y = 0f;
            float currentSpeed = horizVel.magnitude;
            IsMoving = currentSpeed > 0.1f;
            IsRunning = IsMoving && run;

            if (animationDriver != null)
            {
                ThiefStateId animState = ThiefStateId.Idle;
                bool airborne = !controller.isGrounded && verticalSpeed > 0.1f;
                animationDriver.Tick(currentSpeed, IsRunning, animState, climbing: false, crouching: IsCrouching, jumping: airborne, sitting: false);
            }
        }

        private void UpdateStamina(bool isSpending)
        {
            if (isSpending)
            {
                CurrentStamina = Mathf.Max(0f, CurrentStamina - staminaDrainPerSecond * Time.deltaTime);
                lastStaminaSpendTime = Time.time;
                if (CurrentStamina <= 0.01f)
                    IsExhausted = true;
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
            if (keyboard == null) return;

            // Auto-delivery near cart
            if (cartTarget != null && inventory != null && inventory.MangoCount > 0)
            {
                float distToCart = Vector3.Distance(transform.position, cartTarget.GetDeliveryTransform().position);
                if (distToCart <= 2.5f)
                {
                    int count = inventory.MangoCount;
                    inventory.Clear();
                    cartTarget.ReceiveMangoes(count);
                    Debug.Log($"[ThiefPlayer] Delivered {count} mangoes to cart!");
                }
            }

            // Press E to harvest from nearest mango tree
            if (keyboard.eKey.wasPressedThisFrame)
            {
                TryHarvestNearestTree();
            }

            // Press F to hide in nearest bush
            if (keyboard.fKey.wasPressedThisFrame)
            {
                ThiefHideSpot spot = FindNearestHideSpot(out _);
                if (spot != null)
                {
                    EnterBushHide(spot);
                }
            }

            // Press V to climb nearest tree
            if (keyboard.vKey.wasPressedThisFrame)
            {
                ClimbableTree tree = FindNearestClimbableTree(out _);
                if (tree != null)
                {
                    BeginClimbUp(tree);
                }
            }
        }

        private void EnterBushHide(ThiefHideSpot spot)
        {
            if (spot == null) return;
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
        }

        private void UpdateBushHiding()
        {
            IsMoving = false;
            IsRunning = false;
            if (animationDriver != null)
                animationDriver.Tick(0f, false, ThiefStateId.Idle, crouching: true, sitting: false);

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.fKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
            {
                ExitBushHide();
            }
        }

        private void ExitBushHide()
        {
            IsHiddenInBush = false;
            CurrentHideSpot = null;
            if (CanStandUp())
            {
                IsCrouching = false;
                crouchToggleActive = false;
            }
        }

        private bool BeginClimbUp(ClimbableTree tree)
        {
            if (tree == null || !tree.TryReserveForPlayer(this)) return false;

            CurrentClimbTree = tree;
            climbStartPos = tree.climbStartPoint.position;
            climbEndPos = tree.climbEndPoint.position;
            climbPerchPos = tree.hidePoint.position;

            if (controller != null) controller.enabled = false;
            IsClimbing = true;
            IsPerchedInTree = false;
            climbingDown = false;
            climbSegment = 0;
            IsMoving = false;
            IsRunning = false;
            IsCrouching = false;
            crouchToggleActive = false;
            return true;
        }

        private void UpdateClimbing()
        {
            Keyboard keyboard = Keyboard.current;

            if (IsPerchedInTree)
            {
                if (animationDriver != null)
                    animationDriver.Tick(0f, false, ThiefStateId.TreeHide, sitting: true);

                if (keyboard != null && keyboard.eKey.wasPressedThisFrame)
                    TryHarvestNearestTree();

                if (keyboard != null && (keyboard.vKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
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

            Vector3 lookDir = target - transform.position;
            lookDir.y = 0f;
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

        private bool TryHarvestNearestTree()
        {
            MangoThiefAI.MangoTree nearestTree = FindNearestHarvestableTree(out _);
            if (nearestTree != null && inventory != null && !inventory.IsFull)
            {
                if (nearestTree.TryHarvest(inventory, transform.position))
                {
                    if (animationDriver != null) animationDriver.TriggerPickFruit();
                    Debug.Log($"[ThiefPlayer] Harvested mango! Total in backpack: {inventory.MangoCount}");
                    return true;
                }
            }
            return false;
        }

        private MangoThiefAI.MangoTree FindNearestHarvestableTree(out float nearestDist)
        {
            MangoThiefAI.MangoTree nearest = null;
            nearestDist = float.MaxValue;
            foreach (MangoThiefAI.MangoTree tree in MangoThiefAI.MangoTree.ActiveTrees)
            {
                if (tree == null || !tree.HasMangoes) continue;
                float effectiveRange = Mathf.Max(interactionRange, tree.interactionRange, 2.8f);
                Vector2 flatDelta = new Vector2(
                    transform.position.x - tree.HarvestPosition.x,
                    transform.position.z - tree.HarvestPosition.z);
                float dist = flatDelta.magnitude;
                if (dist <= effectiveRange && dist < nearestDist)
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
            nearestDist = climbMountRange;
            foreach (ClimbableTree tree in ClimbableTree.ActiveTrees)
            {
                if (tree == null || !tree.IsAvailableForPlayer(this)) continue;
                float dist = Vector3.Distance(transform.position, tree.climbStartPoint.position);
                if (dist <= nearestDist)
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
                    float distToCart = Vector3.Distance(transform.position, cartTarget.GetDeliveryTransform().position);
                    CurrentPromptText = distToCart <= 3.5f
                        ? "Đang giao xoài về xe..."
                        : "Túi đã đầy! Mang xoài về xe đẩy";
                    return;
                }
            }

            if (NearestHarvestableTree != null)
            {
                CurrentPromptText = $"[E] Hái xoài (còn {NearestHarvestableTree.MangoCount} quả)";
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
