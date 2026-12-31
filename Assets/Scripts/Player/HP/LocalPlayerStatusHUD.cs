
using Fusion;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

[DisallowMultipleComponent]
public class LocalPlayerStatusHUD : MonoBehaviour
{
    [Header("Thief Heart UI")]
    [SerializeField] private GameObject heartGroup;

    [SerializeField] private Image[] heartImages;

    [Header("Heart Sprites")]
    [SerializeField] private Sprite fullHeartSprite;
    [SerializeField] private Sprite emptyHeartSprite;

    [Header("Heart Colors")]
    [SerializeField] private Color fullHeartColor = Color.white;
    [SerializeField] private Color emptyHeartColor = Color.white;

    [Header("Stamina UI")]
    [SerializeField] private Slider staminaSlider;
    [SerializeField] private TMP_Text staminaValueText;

    [Header("Stamina Animation")]
    [SerializeField, Min(1f)]
    private float sliderSmoothSpeed = 180f;

    [Header("Player Search")]
    [SerializeField, Min(0.1f)]
    private float searchInterval = 0.25f;

    private NetworkPlayerController localPlayer;

    private float displayedStamina;
    private float nextSearchTime;

    private bool hasWarnedMissingSprite;

    private void Awake()
    {
        SetupStaminaSlider();

        if (heartGroup != null)
            heartGroup.SetActive(false);

        if (heartImages == null || heartImages.Length != 3)
        {
            Debug.LogWarning(
                "[PlayerHUD] Heart Images cần đúng 3 phần tử.",
                this
            );
        }
    }

    private void Update()
    {
        if (!HasValidLocalPlayer())
        {
            if (Time.unscaledTime >= nextSearchTime)
            {
                nextSearchTime =
                    Time.unscaledTime + searchInterval;

                TryFindLocalPlayer();
            }
        }

        if (!HasValidLocalPlayer())
        {
            ShowWaitingForPlayer();
            return;
        }

        UpdateHearts();
        UpdateStamina();
    }

    private void SetupStaminaSlider()
    {
        if (staminaSlider == null)
            return;

        staminaSlider.minValue = 0f;
        staminaSlider.interactable = false;
        staminaSlider.wholeNumbers = false;
    }

    private bool HasValidLocalPlayer()
    {
        if (localPlayer == null)
            return false;

        NetworkObject networkObject = localPlayer.Object;

        return networkObject != null &&
               networkObject.IsValid &&
               networkObject.HasInputAuthority;
    }

    private void TryFindLocalPlayer()
    {
        NetworkPlayerController[] players =
            FindObjectsByType<NetworkPlayerController>(
                FindObjectsSortMode.None
            );

        foreach (NetworkPlayerController player in players)
        {
            if (player == null)
                continue;

            NetworkObject networkObject = player.Object;

            if (networkObject == null ||
                !networkObject.IsValid ||
                !networkObject.HasInputAuthority)
            {
                continue;
            }

            localPlayer = player;

            displayedStamina = Mathf.Clamp(
                localPlayer.Stamina,
                0f,
                Mathf.Max(1f, localPlayer.MaxStaminaForHUD)
            );

            Debug.Log(
                $"[PlayerHUD] Connected to: {player.name}",
                this
            );

            return;
        }
    }

    private void UpdateHearts()
    {
        bool isThief = localPlayer.IsThief;

        if (heartGroup != null)
            heartGroup.SetActive(isThief);

        if (!isThief)
            return;

        if (heartImages == null)
            return;

        // Lấy số tim từ NetworkPlayerController.
        int maxHearts = Mathf.Clamp(
            localPlayer.MaxHeartsForHUD,
            0,
            heartImages.Length
        );

        int currentHearts = Mathf.Clamp(
            localPlayer.CurrentHeartsForHUD,
            0,
            maxHearts
        );

        for (int i = 0; i < heartImages.Length; i++)
        {
            Image heart = heartImages[i];

            if (heart == null)
                continue;

            // Heart thứ 3 chỉ hiện khi maxHearts = 3.
            bool shouldShow = i < maxHearts;

            heart.gameObject.SetActive(shouldShow);

            if (!shouldShow)
                continue;

            bool isFull = i < currentHearts;

            Sprite targetSprite = isFull
                ? fullHeartSprite
                : emptyHeartSprite;

            if (targetSprite != null)
                heart.sprite = targetSprite;

            heart.color = isFull
                ? fullHeartColor
                : emptyHeartColor;

            heart.preserveAspect = true;

            if (targetSprite == null && !hasWarnedMissingSprite)
            {
                Debug.LogWarning(
                    "[PlayerHUD] Chưa gán Full Heart Sprite hoặc Empty Heart Sprite.",
                    this
                );

                hasWarnedMissingSprite = true;
            }
        }
    }

    private void UpdateStamina()
    {
        float maxStamina = Mathf.Max(
            1f,
            localPlayer.MaxStaminaForHUD
        );

        float currentStamina = Mathf.Clamp(
            localPlayer.Stamina,
            0f,
            maxStamina
        );

        if (staminaSlider != null)
        {
            staminaSlider.minValue = 0f;
            staminaSlider.maxValue = maxStamina;

            displayedStamina = Mathf.MoveTowards(
                displayedStamina,
                currentStamina,
                sliderSmoothSpeed * Time.unscaledDeltaTime
            );

            staminaSlider.SetValueWithoutNotify(
                displayedStamina
            );
        }

        if (staminaValueText != null)
        {
            staminaValueText.text =
                $"{Mathf.CeilToInt(currentStamina)} / " +
                $"{Mathf.CeilToInt(maxStamina)}";
        }
    }

    private void ShowWaitingForPlayer()
    {
        if (heartGroup != null)
            heartGroup.SetActive(false);

        if (staminaSlider != null)
            staminaSlider.SetValueWithoutNotify(0f);

        if (staminaValueText != null)
            staminaValueText.text = "-- / --";
    }

    private void OnDisable()
    {
        localPlayer = null;
    }
}
