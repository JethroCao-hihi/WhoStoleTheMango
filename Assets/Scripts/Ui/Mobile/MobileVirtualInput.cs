using System;
using UnityEngine;

namespace MangoHeist.UI.Mobile
{
    public enum MobileControlRole
    {
        Auto = 0,
        Thief = 1,
        OrchardOwner = 2
    }

    public enum MobileActionId
    {
        // Shared / Movement
        Jump = 0,
        Sprint = 1,
        Crouch = 2,

        // Thief Actions
        ThiefHarvest = 10,
        ThiefInteract = 11,
        ThiefRescue = 12,
        ThiefDropMango = 13,
        ThiefBushHide = 14,

        // Orchard Owner Actions
        OwnerAttack = 20,
        OwnerCarryInteract = 21,
        OwnerSkillTrap = 22,
        OwnerSkillDog = 23,
        OwnerSkillSlipper = 24
    }

    /// <summary>
    /// Decoupled static/event input adapter bridging MobileControlsHUD into both
    /// Offline (ThiefPlayerController + CameraFollow) and Online (PhotonLobbyManager + LocalPlayerCameraFollow).
    /// Cleanly clears all held/toggle/look states on mode switch so PC <-> Mobile never leaks stuck inputs.
    /// </summary>
    public static class MobileVirtualInput
    {
        private const int MaxActions = 32;

        private static readonly bool[] heldStates = new bool[MaxActions];
        private static readonly bool[] pressedLatch = new bool[MaxActions];
        private static readonly bool[] toggleStates = new bool[MaxActions];

        private static Vector2 moveInput;
        private static Vector2 pendingLookDelta;
        private static bool autoSprinting;

        public static event Action<MobileActionId> ActionPressed;
        public static event Action<MobileActionId> ActionReleased;
        public static event Action<MobileActionId, bool> ActionToggled;
        public static event Action StateCleared;

        public static bool IsMobileInputEnabled => UIControlModeSettings.IsMobileMode || ForcePreviewVisible;
        public static Vector2 MoveInput => IsMobileInputEnabled ? moveInput : Vector2.zero;
        public static bool IsAutoSprinting => IsMobileInputEnabled && autoSprinting;
        public static bool HasActiveMobileInput => IsMobileInputEnabled && (moveInput.sqrMagnitude > 0.0001f || pendingLookDelta.sqrMagnitude > 0.0001f);

        /// <summary>Editor / PC demo override toggled from UI Preview window (Ctrl+Shift+W).</summary>
        public static bool ForcePreviewVisible { get; set; }
        public static MobileControlRole PreviewRole { get; set; } = MobileControlRole.Auto;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            ClearAll();
            ForcePreviewVisible = false;
            PreviewRole = MobileControlRole.Auto;
            ActionPressed = null;
            ActionReleased = null;
            ActionToggled = null;
            StateCleared = null;
        }

        public static void ClearAll()
        {
            moveInput = Vector2.zero;
            pendingLookDelta = Vector2.zero;
            autoSprinting = false;
            Array.Clear(heldStates, 0, heldStates.Length);
            Array.Clear(pressedLatch, 0, pressedLatch.Length);
            Array.Clear(toggleStates, 0, toggleStates.Length);
            StateCleared?.Invoke();
        }

        public static void SetMoveInput(Vector2 value, bool isAutoSprint)
        {
            moveInput = Vector2.ClampMagnitude(value, 1f);
            autoSprinting = isAutoSprint;
        }

        public static void AddLookDelta(Vector2 delta)
        {
            pendingLookDelta += delta;
        }

        public static Vector2 ConsumeLookDelta()
        {
            if (!IsMobileInputEnabled)
            {
                pendingLookDelta = Vector2.zero;
                return Vector2.zero;
            }
            Vector2 result = pendingLookDelta;
            pendingLookDelta = Vector2.zero;
            return result;
        }

        public static void SetActionDown(MobileActionId action, bool isToggleAction = false)
        {
            int idx = (int)action;
            if (idx < 0 || idx >= MaxActions) return;

            heldStates[idx] = true;
            pressedLatch[idx] = true;

            if (isToggleAction)
            {
                toggleStates[idx] = !toggleStates[idx];
                ActionToggled?.Invoke(action, toggleStates[idx]);
            }

            ActionPressed?.Invoke(action);
        }

        public static void SetActionUp(MobileActionId action)
        {
            int idx = (int)action;
            if (idx < 0 || idx >= MaxActions) return;

            if (heldStates[idx])
            {
                heldStates[idx] = false;
                ActionReleased?.Invoke(action);
            }
        }

        public static void SetToggleState(MobileActionId action, bool active)
        {
            int idx = (int)action;
            if (idx < 0 || idx >= MaxActions) return;
            if (toggleStates[idx] == active) return;

            toggleStates[idx] = active;
            ActionToggled?.Invoke(action, active);
        }

        public static bool IsHeld(MobileActionId action)
        {
            if (!IsMobileInputEnabled) return false;
            int idx = (int)action;
            return idx >= 0 && idx < MaxActions && heldStates[idx];
        }

        public static bool IsToggled(MobileActionId action)
        {
            if (!IsMobileInputEnabled) return false;
            int idx = (int)action;
            return idx >= 0 && idx < MaxActions && toggleStates[idx];
        }

        public static bool ConsumePress(MobileActionId action)
        {
            int idx = (int)action;
            if (idx < 0 || idx >= MaxActions || !pressedLatch[idx])
                return false;

            pressedLatch[idx] = false;
            return IsMobileInputEnabled;
        }
    }
}
