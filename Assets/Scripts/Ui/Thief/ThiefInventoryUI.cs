using MangoHeist.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays the local Thief's carried mango count separately from the team's
/// authoritative deposited mango objective progress.
/// </summary>
[DisallowMultipleComponent]
public sealed class ThiefInventoryUI : MonoBehaviour
{
    [Header("Inventory UI")]
    [SerializeField] private Image mangoIcon;
    [SerializeField] private TMP_Text mangoCountText;
    [SerializeField] private TMP_Text teamProgressText;
    [SerializeField] private Slider teamProgressSlider;

    private int lastCarried = -1;
    private int lastMaxCarry = -1;
    private int lastTeamDeposited = -1;
    private int lastTeamGoal = -1;

    private void Awake()
    {
        if (teamProgressSlider != null)
        {
            teamProgressSlider.minValue = 0f;
            teamProgressSlider.maxValue = 1f;
            teamProgressSlider.wholeNumbers = false;
            teamProgressSlider.interactable = false;
        }
        else
        {
            Debug.LogWarning("[ThiefHUD] ThiefInventoryUI: teamProgressSlider is not assigned.", this);
        }

        if (mangoCountText == null)
            Debug.LogWarning("[ThiefHUD] ThiefInventoryUI: mangoCountText is not assigned.", this);
        if (mangoIcon == null)
            Debug.LogWarning("[ThiefHUD] ThiefInventoryUI: mangoIcon is not assigned.", this);
    }

    public void UpdateInventory(int carriedMangoes, int maxCarry, int teamDeposited, int teamGoal)
    {
        int safeCarried = Mathf.Max(0, carriedMangoes);
        int safeMaxCarry = Mathf.Max(1, maxCarry);
        int safeDeposited = Mathf.Max(0, teamDeposited);
        int safeGoal = Mathf.Max(1, teamGoal);

        if (safeCarried == lastCarried &&
            safeMaxCarry == lastMaxCarry &&
            safeDeposited == lastTeamDeposited &&
            safeGoal == lastTeamGoal)
        {
            return;
        }

        int prevCarried = lastCarried;
        int prevDeposited = lastTeamDeposited;
        bool carriedIncreased = prevCarried >= 0 && safeCarried > prevCarried;
        bool depositedIncreased = prevDeposited >= 0 && safeDeposited > prevDeposited;
        lastCarried = safeCarried;
        lastMaxCarry = safeMaxCarry;
        lastTeamDeposited = safeDeposited;
        lastTeamGoal = safeGoal;

        if (teamProgressText != null)
        {
            if (mangoCountText != null)
                mangoCountText.text = $"{safeCarried}/{safeMaxCarry}";

            teamProgressText.text = $"{safeDeposited}/{safeGoal}";
        }
        else if (mangoCountText != null)
        {
            mangoCountText.text = $"Túi: {safeCarried}/{safeMaxCarry} | Đội: {safeDeposited}/{safeGoal}";
        }

        if (mangoCountText != null)
        {
            UIHudPulseFeedback bagFb = UIHudPulseFeedback.GetOrAdd(mangoCountText.gameObject);
            if (carriedIncreased)
            {
                bagFb?.PlayReadyPop(new Color(1f, 0.92f, 0.42f, 1f));
                RectTransform target = mangoIcon != null ? mangoIcon.rectTransform : mangoCountText.rectTransform;
                UIFlyingMangoJuice.PlayToTarget(target, safeCarried - prevCarried, isDelivery: false);
            }
            bagFb?.SetUrgentPulse(safeCarried >= safeMaxCarry, new Color(1f, 0.56f, 0.24f, 1f));
        }

        if (depositedIncreased)
        {
            RectTransform deliverTarget = teamProgressText != null
                ? teamProgressText.rectTransform
                : (teamProgressSlider != null ? teamProgressSlider.GetComponent<RectTransform>() : null);
            UIFlyingMangoJuice.PlayToTarget(deliverTarget, safeDeposited - prevDeposited, isDelivery: true);
        }

        if (teamProgressSlider != null)
            teamProgressSlider.value = Mathf.Clamp01((float)safeDeposited / safeGoal);
    }

    public void ResetDisplay()
    {
        lastCarried = -1;
        lastMaxCarry = -1;
        lastTeamDeposited = -1;
        lastTeamGoal = -1;
        UpdateInventory(0, NetworkPlayerData.MaxMangoCount, 0, NetworkPlayerData.TeamMangoGoal);
    }
}
