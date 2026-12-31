using MangoHeist.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays the local Thief's avatar (existing placeholder preserved), display name,
/// heart-based HP, and normalized stamina slider.
/// </summary>
[DisallowMultipleComponent]
public sealed class ThiefPlayerInfoUI : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] private Image avatarImage;
    [SerializeField] private TMP_Text playerNameText;

    [Header("Health Hearts (Supports RawImage or Image)")]
    [SerializeField] private Graphic[] heartGraphics;
    [SerializeField] private Color fullHeartColor = new(0.95f, 0.22f, 0.28f, 1f);
    [SerializeField] private Color emptyHeartColor = new(0.28f, 0.28f, 0.28f, 0.45f);
    [SerializeField] private Color downedHeartColor = new(0.65f, 0.14f, 0.14f, 0.65f);

    [Header("Stamina")]
    [SerializeField] private Slider staminaSlider;

    private string lastName;
    private int lastCurrentHearts = -1;
    private int lastMaxHearts = -1;
    private bool lastDowned;
    private bool lastCaptured;
    private float lastNormalizedStamina = -1f;
    private UITensionVignette tensionVignette;

    private void OnDisable()
    {
        if (tensionVignette != null)
            tensionVignette.ClearImmediate();
    }

    private void Awake()
    {
        if (staminaSlider != null)
        {
            staminaSlider.minValue = 0f;
            staminaSlider.maxValue = 1f;
            staminaSlider.wholeNumbers = false;
            staminaSlider.interactable = false;
        }
        else
        {
            Debug.LogWarning("[ThiefHUD] ThiefPlayerInfoUI: staminaSlider is not assigned.", this);
        }

        if (heartGraphics == null || heartGraphics.Length == 0)
            Debug.LogWarning("[ThiefHUD] ThiefPlayerInfoUI: heartGraphics are not assigned.", this);
        if (avatarImage == null)
            Debug.LogWarning("[ThiefHUD] ThiefPlayerInfoUI: avatarImage is not assigned.", this);
    }

    public void SetPlayerName(string displayName)
    {
        if (playerNameText == null || displayName == lastName)
            return;

        lastName = displayName;
        playerNameText.text = displayName;
    }

    public void UpdateHealth(int currentHearts, int maxHearts, bool isDowned, bool isCaptured)
    {
        int safeMax = Mathf.Max(0, maxHearts);
        int safeCurrent = (isDowned || isCaptured) ? 0 : Mathf.Clamp(currentHearts, 0, safeMax);

        if (safeCurrent == lastCurrentHearts &&
            safeMax == lastMaxHearts &&
            isDowned == lastDowned &&
            isCaptured == lastCaptured)
        {
            return;
        }

        lastCurrentHearts = safeCurrent;
        lastMaxHearts = safeMax;
        lastDowned = isDowned;
        lastCaptured = isCaptured;

        if (heartGraphics == null)
            return;

        for (int i = 0; i < heartGraphics.Length; i++)
        {
            Graphic heart = heartGraphics[i];
            if (heart == null)
                continue;

            bool shouldShowSlot = i < safeMax;
            if (heart.gameObject.activeSelf != shouldShowSlot)
                heart.gameObject.SetActive(shouldShowSlot);

            if (!shouldShowSlot)
                continue;

            if (isDowned || isCaptured)
                heart.color = downedHeartColor;
            else
                heart.color = i < safeCurrent ? fullHeartColor : emptyHeartColor;
        }

        UpdateTensionVignette();
    }

    public void UpdateStamina(float currentStamina, float maxStamina)
    {
        if (staminaSlider == null)
            return;

        float normalized = Mathf.Clamp01(currentStamina / Mathf.Max(0.01f, maxStamina));
        if (Mathf.Approximately(normalized, lastNormalizedStamina))
            return;

        lastNormalizedStamina = normalized;
        staminaSlider.value = normalized;
        UpdateTensionVignette();
    }

    public void ResetDisplay()
    {
        lastName = null;
        lastCurrentHearts = -1;
        lastMaxHearts = -1;
        lastNormalizedStamina = -1f;
        UpdateHealth(0, 0, false, false);
        UpdateStamina(0f, 1f);
        if (tensionVignette != null)
            tensionVignette.ClearImmediate();
    }

    private void UpdateTensionVignette()
    {
        if (!isActiveAndEnabled) return;
        if (tensionVignette == null)
            tensionVignette = UITensionVignette.GetOrAdd(GetComponentInParent<Canvas>());
        if (tensionVignette == null) return;

        float hpNorm = lastMaxHearts > 0 ? Mathf.Clamp01((float)lastCurrentHearts / lastMaxHearts) : 1f;
        float stNorm = lastNormalizedStamina >= 0f ? lastNormalizedStamina : 1f;
        tensionVignette.SetVitalState(stNorm, stNorm <= 0.04f, hpNorm, lastDowned || lastCaptured);
    }
}
