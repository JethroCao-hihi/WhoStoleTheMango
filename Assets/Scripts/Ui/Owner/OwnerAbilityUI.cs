using System;
using MangoHeist.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays the three OrchardOwner abilities in fixed order:
/// 1. Place Trap (Key 1), 2. Release Dog (Key 2), 3. Throw Slipper (Key 3).
/// Reads authoritative Fusion-synced cooldown timers from NetworkGardenOwner.
/// Supports both radial cooldown Image fill and optional Slider components.
/// </summary>
[DisallowMultipleComponent]
public sealed class OwnerAbilityUI : MonoBehaviour
{
    [Serializable]
    public sealed class AbilitySlot
    {
        public string defaultKeyLabel;
        public Image iconImage;
        public Image cooldownFillImage;
        public Slider cooldownSlider;
        public TMP_Text cooldownText;
        public TMP_Text keyLabelText;

        [NonSerialized] public float lastNormalized = -1f;
        [NonSerialized] public string lastStatusText;
        [NonSerialized] public bool lastReadyState;
        [NonSerialized] public bool initialized;
    }

    [Header("Ordered Abilities: 1. Trap, 2. Dog, 3. Slipper")]
    [SerializeField] private AbilitySlot trapSlot = new() { defaultKeyLabel = "1" };
    [SerializeField] private AbilitySlot dogSlot = new() { defaultKeyLabel = "2" };
    [SerializeField] private AbilitySlot slipperSlot = new() { defaultKeyLabel = "3" };

    [Header("Visual Feedback")]
    [SerializeField] private Color readyIconTint = Color.white;
    [SerializeField] private Color unavailableIconTint = new(0.55f, 0.55f, 0.58f, 1f);
    [SerializeField] private Color readyTextColor = new(0.29f, 0.87f, 0.50f, 1f);
    [SerializeField] private Color activeTextColor = new(1f, 0.82f, 0.40f, 1f);
    [SerializeField] private Color cooldownTextColor = new(0.99f, 0.65f, 0.65f, 1f);
    [SerializeField] private string readyLabel = "Sẵn sàng";
    [SerializeField] private string dogActiveLabel = "Đang thả";

    private void Awake()
    {
        InitializeSlot(trapSlot, "1", "Trap (Skill_01)");
        InitializeSlot(dogSlot, "2", "Dog (Skill_02)");
        InitializeSlot(slipperSlot, "3", "Slipper (Skill_03)");
    }

    private void InitializeSlot(AbilitySlot slot, string fallbackKey, string slotLabel)
    {
        if (slot == null)
            return;

        if (slot.cooldownSlider != null)
        {
            slot.cooldownSlider.minValue = 0f;
            slot.cooldownSlider.maxValue = 1f;
            slot.cooldownSlider.wholeNumbers = false;
            slot.cooldownSlider.interactable = false;
        }

        if (slot.keyLabelText != null)
        {
            string key = string.IsNullOrWhiteSpace(slot.defaultKeyLabel) ? fallbackKey : slot.defaultKeyLabel;
            slot.keyLabelText.text = key;
        }

        if (slot.cooldownFillImage == null && slot.cooldownSlider == null)
        {
            Debug.LogWarning(
                $"[OwnerHUD] OwnerAbilityUI: {slotLabel} has neither cooldownFillImage nor cooldownSlider assigned.",
                this);
        }
    }

    public void UpdateAbilities(NetworkGardenOwner gardenOwner)
    {
        if (gardenOwner == null || !RoleHUDUtility.IsValidNetworkObject(gardenOwner))
        {
            ApplySlotState(trapSlot, 0f, true, readyLabel);
            ApplySlotState(dogSlot, 0f, true, readyLabel);
            ApplySlotState(slipperSlot, 0f, true, readyLabel);
            return;
        }

        UpdateCooldownSlot(
            trapSlot,
            gardenOwner.TrapCooldownRemaining,
            gardenOwner.TrapCooldownDuration,
            gardenOwner.IsTrapReady,
            isActiveOverride: false,
            activeLabel: null);

        UpdateCooldownSlot(
            dogSlot,
            gardenOwner.DogCooldownRemaining,
            gardenOwner.DogCooldownDuration,
            gardenOwner.IsDogReady,
            isActiveOverride: gardenOwner.IsDogActive,
            activeLabel: dogActiveLabel);

        UpdateCooldownSlot(
            slipperSlot,
            gardenOwner.SlipperCooldownRemaining,
            gardenOwner.SlipperCooldownDuration,
            gardenOwner.IsSlipperReady,
            isActiveOverride: false,
            activeLabel: null);
    }

    private void UpdateCooldownSlot(
        AbilitySlot slot,
        float remaining,
        float duration,
        bool isReady,
        bool isActiveOverride,
        string activeLabel)
    {
        if (slot == null)
            return;

        if (isActiveOverride)
        {
            ApplySlotState(slot, 1f, false, activeLabel);
            return;
        }

        float safeDuration = Mathf.Max(0.01f, duration);
        float safeRemaining = Mathf.Max(0f, remaining);
        float normalized = isReady ? 0f : Mathf.Clamp01(safeRemaining / safeDuration);
        string statusText = isReady ? readyLabel : $"{safeRemaining:0.0}s";

        ApplySlotState(slot, normalized, isReady, statusText);
    }

    private void ApplySlotState(AbilitySlot slot, float normalizedCooldown, bool isReady, string statusText)
    {
        if (slot == null)
            return;

        float clamped = Mathf.Clamp01(normalizedCooldown);

        if (!slot.initialized || !Mathf.Approximately(slot.lastNormalized, clamped))
        {
            slot.lastNormalized = clamped;

            if (slot.cooldownFillImage != null)
            {
                slot.cooldownFillImage.fillAmount = clamped;
                slot.cooldownFillImage.enabled = clamped > 0.001f;
            }

            if (slot.cooldownSlider != null)
                slot.cooldownSlider.value = clamped;
        }

        if (!slot.initialized || slot.lastReadyState != isReady)
        {
            bool justBecameReady = slot.initialized && !slot.lastReadyState && isReady;
            slot.lastReadyState = isReady;
            if (slot.iconImage != null)
                slot.iconImage.color = isReady ? readyIconTint : unavailableIconTint;

            if (justBecameReady && slot.iconImage != null && slot.iconImage.transform.parent != null)
                UIHudPulseFeedback.GetOrAdd(slot.iconImage.transform.parent.gameObject)?.PlayReadyPop(readyTextColor);
        }

        if (slot.cooldownText != null && (!slot.initialized || slot.lastStatusText != statusText))
        {
            slot.lastStatusText = statusText;
            slot.cooldownText.text = statusText ?? string.Empty;
            slot.cooldownText.color = isReady
                ? readyTextColor
                : (string.Equals(statusText, dogActiveLabel, StringComparison.Ordinal) ? activeTextColor : cooldownTextColor);
        }

        slot.initialized = true;
    }
}
