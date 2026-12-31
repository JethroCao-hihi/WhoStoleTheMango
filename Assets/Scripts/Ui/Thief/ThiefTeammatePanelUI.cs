using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays other Thief teammates (never the local Thief) identified by network PlayerId.
/// Shows avatar, name, heart HP, current status, and capture death countdown ONLY if
/// gameplay actually provides a capture death timer.
/// </summary>
[DisallowMultipleComponent]
public sealed class ThiefTeammatePanelUI : MonoBehaviour
{
    [Serializable]
    public sealed class TeammateSlot
    {
        public GameObject root;
        public Image avatarImage;
        public TMP_Text playerNameText;
        public GameObject healthStatusRoot;
        public Graphic[] heartGraphics;
        public TMP_Text conditionText;
        public TMP_Text deathCountdownText;
    }

    [Header("Teammate Slots")]
    [SerializeField] private TeammateSlot[] slots = Array.Empty<TeammateSlot>();

    [Header("Heart Colors")]
    [SerializeField] private Color fullHeartColor = new(0.95f, 0.22f, 0.28f, 1f);
    [SerializeField] private Color emptyHeartColor = new(0.28f, 0.28f, 0.28f, 0.45f);
    [SerializeField] private Color downedHeartColor = new(0.65f, 0.14f, 0.14f, 0.65f);

    [Header("Condition Colors")]
    [SerializeField] private Color normalConditionColor = Color.white;
    [SerializeField] private Color downedConditionColor = new(1f, 0.68f, 0.2f, 1f);
    [SerializeField] private Color capturedConditionColor = new(1f, 0.25f, 0.25f, 1f);

    private void Awake()
    {
        if (slots == null || slots.Length == 0)
            Debug.LogWarning("[ThiefHUD] ThiefTeammatePanelUI: no teammate slots assigned.", this);

        HideAllSlots();
    }

    public void UpdateTeammates(IReadOnlyList<NetworkPlayerController> teammates)
    {
        if (slots == null || slots.Length == 0)
            return;

        int teammateCount = teammates != null ? teammates.Count : 0;

        for (int i = 0; i < slots.Length; i++)
        {
            TeammateSlot slot = slots[i];
            if (slot == null)
                continue;

            if (i >= teammateCount)
            {
                if (slot.root != null && slot.root.activeSelf)
                    slot.root.SetActive(false);
                continue;
            }

            NetworkPlayerController teammate = teammates[i];
            if (!RoleHUDUtility.IsValidNetworkObject(teammate))
            {
                if (slot.root != null && slot.root.activeSelf)
                    slot.root.SetActive(false);
                continue;
            }

            if (slot.root != null && !slot.root.activeSelf)
                slot.root.SetActive(true);

            if (slot.playerNameText != null)
                slot.playerNameText.text = RoleHUDUtility.FormatPlayerName(teammate);

            UpdateSlotHearts(slot, teammate);
            UpdateSlotConditionAndCountdown(slot, teammate);
        }
    }

    public void HideAllSlots()
    {
        if (slots == null)
            return;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && slots[i].root != null)
                slots[i].root.SetActive(false);
        }
    }

    private void UpdateSlotHearts(TeammateSlot slot, NetworkPlayerController teammate)
    {
        if (slot.healthStatusRoot != null && !slot.healthStatusRoot.activeSelf)
            slot.healthStatusRoot.SetActive(true);

        if (slot.heartGraphics == null)
            return;

        int maxHearts = Mathf.Max(0, teammate.MaxHeartsForHUD);
        bool isDisabled = teammate.IsDowned || teammate.IsCaptured || teammate.IsBeingCarried;
        int currentHearts = isDisabled ? 0 : Mathf.Clamp(teammate.CurrentHeartsForHUD, 0, maxHearts);

        for (int h = 0; h < slot.heartGraphics.Length; h++)
        {
            Graphic heart = slot.heartGraphics[h];
            if (heart == null)
                continue;

            bool show = h < maxHearts;
            if (heart.gameObject.activeSelf != show)
                heart.gameObject.SetActive(show);

            if (!show)
                continue;

            if (isDisabled)
                heart.color = downedHeartColor;
            else
                heart.color = h < currentHearts ? fullHeartColor : emptyHeartColor;
        }
    }

    private void UpdateSlotConditionAndCountdown(TeammateSlot slot, NetworkPlayerController teammate)
    {
        if (slot.conditionText != null)
        {
            slot.conditionText.text = RoleHUDUtility.FormatThiefCondition(teammate);

            if (teammate.IsCaptured)
                slot.conditionText.color = capturedConditionColor;
            else if (teammate.IsDowned || teammate.IsBeingCarried)
                slot.conditionText.color = downedConditionColor;
            else
                slot.conditionText.color = normalConditionColor;
        }

        if (slot.deathCountdownText != null)
        {
            // Never fabricate a countdown if the gameplay script does not provide one.
            bool showCountdown = teammate.IsCaptured && teammate.HasCaptureDeathTimer;
            if (slot.deathCountdownText.gameObject.activeSelf != showCountdown)
                slot.deathCountdownText.gameObject.SetActive(showCountdown);

            if (showCountdown)
                slot.deathCountdownText.text = RoleHUDUtility.FormatMinutesSeconds(teammate.CaptureDeathTimeRemaining);
            else
                slot.deathCountdownText.text = string.Empty;
        }
    }
}
