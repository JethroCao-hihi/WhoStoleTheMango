using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Lightweight, zero-Update 2-Tab switcher for clean Settings modals
    /// (e.g. "ÂM THANH &amp; HIỂN THỊ" vs "ĐIỀU KHIỂN &amp; MOBILE").
    /// Disables UIButtonJuice tint conflict cleanly so active tab glow never gets overwritten.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UITabGroupSwitcher : MonoBehaviour
    {
        [SerializeField] private Button[] tabButtons;
        [SerializeField] private Image[] tabBackgrounds;
        [SerializeField] private TMP_Text[] tabLabels;
        [SerializeField] private GameObject[] tabContents;
        [SerializeField] private int defaultTabIndex;

        [SerializeField] private Color activeBgColor = new Color(0.96f, 0.72f, 0.16f, 1f);
        [SerializeField] private Color inactiveBgColor = new Color(0.18f, 0.11f, 0.06f, 0.78f);
        [SerializeField] private Color activeTextColor = new Color(0.18f, 0.08f, 0.01f, 1f);
        [SerializeField] private Color inactiveTextColor = new Color(0.92f, 0.86f, 0.75f, 0.88f);

        private int activeIndex = -1;

        public void Configure(Button[] buttons, Image[] bgs, TMP_Text[] labels, GameObject[] contents, int initialIndex = 0)
        {
            tabButtons = buttons;
            tabBackgrounds = bgs;
            tabLabels = labels;
            tabContents = contents;
            defaultTabIndex = initialIndex;
        }

        private void Awake()
        {
            DisableJuiceTintOnTabs();
        }

        private void OnEnable()
        {
            DisableJuiceTintOnTabs();
            BindListeners();
            SelectTab(activeIndex >= 0 ? activeIndex : defaultTabIndex, playSound: false);
        }

        private void OnDisable()
        {
            UnbindListeners();
        }

        public void SelectTab(int index, bool playSound = true)
        {
            if (tabContents == null || tabContents.Length == 0) return;
            int clamped = Mathf.Clamp(index, 0, tabContents.Length - 1);
            bool changed = activeIndex != clamped;
            activeIndex = clamped;

            if (playSound && changed)
                UIAudioPlayer.PlayGlobal(UISoundType.Click);

            for (int i = 0; i < tabContents.Length; i++)
            {
                bool isSel = i == activeIndex;
                if (tabContents[i] != null && tabContents[i].activeSelf != isSel)
                    tabContents[i].SetActive(isSel);

                if (tabBackgrounds != null && i < tabBackgrounds.Length && tabBackgrounds[i] != null)
                    tabBackgrounds[i].color = isSel ? activeBgColor : inactiveBgColor;

                if (tabLabels != null && i < tabLabels.Length && tabLabels[i] != null)
                    tabLabels[i].color = isSel ? activeTextColor : inactiveTextColor;
            }
        }

        private void BindListeners()
        {
            UnbindListeners();
            if (tabButtons == null) return;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] == null) continue;
                int captured = i;
                tabButtons[i].onClick.AddListener(() => SelectTab(captured, playSound: true));
            }
        }

        private void UnbindListeners()
        {
            if (tabButtons == null) return;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] != null)
                    tabButtons[i].onClick.RemoveAllListeners();
            }
        }

        private void DisableJuiceTintOnTabs()
        {
            if (tabButtons == null) return;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                if (tabButtons[i] == null) continue;
                UIButtonJuice j = tabButtons[i].GetComponent<UIButtonJuice>();
                if (j != null) j.SetAnimateTint(false);
            }
        }
    }
}
