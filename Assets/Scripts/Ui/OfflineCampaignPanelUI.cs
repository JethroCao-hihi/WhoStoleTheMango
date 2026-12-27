using System;
using OfflineCampaign;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// UGUI Cartoon replacement for the legacy IMGUI OfflineMenuLauncher.
    /// Reads OfflineLevelConfig.CreateDefault10Levels() and the same PlayerPrefs key
    /// ("MangoOffline_UnlockedLevel") so campaign progress remains 100% compatible.
    /// Event-driven with zero Update() polling.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OfflineCampaignPanelUI : MonoBehaviour
    {
        private const string PrefUnlockedLevelKey = "MangoOffline_UnlockedLevel";

        [Serializable]
        public sealed class LevelCardView
        {
            public Button playButton;
            public TMP_Text levelHeaderText;
            public TMP_Text levelNameText;
            public TMP_Text detailsText;
            public TMP_Text buttonLabelText;
            public Image cardBackground;
        }

        [Header("Level Cards (10 Slots)")]
        [SerializeField] private LevelCardView[] levelCards = Array.Empty<LevelCardView>();

        [Header("Header & Utility Buttons")]
        [SerializeField] private TMP_Text progressSummaryText;
        [SerializeField] private Image progressBarFill;
        [SerializeField] private Button unlockAllTestButton;
        [SerializeField] private Button quickPlayLevel1Button;

        [Header("Card Colors")]
        [SerializeField] private Color unlockedCardColor = Color.white;
        [SerializeField] private Color lockedCardColor = new Color(0.46f, 0.42f, 0.40f, 0.72f);

        private OfflineLevelConfig[] levels;
        private int unlockedCount = 1;

        private void OnEnable()
        {
            if (levels == null || levels.Length == 0)
                levels = OfflineLevelConfig.CreateDefault10Levels();

            Time.timeScale = 1f;
            RegisterListeners();
            RefreshCards();
        }

        private void OnDisable()
        {
            UnregisterListeners();
        }

        private void RegisterListeners()
        {
            UnregisterListeners();

            for (int i = 0; i < levelCards.Length; i++)
            {
                LevelCardView card = levelCards[i];
                if (card == null || card.playButton == null) continue;
                int capturedIndex = i;
                card.playButton.onClick.AddListener(() => LaunchLevel(capturedIndex));
            }

            if (unlockAllTestButton != null)
                unlockAllTestButton.onClick.AddListener(UnlockAllLevelsForTest);

            if (quickPlayLevel1Button != null)
                quickPlayLevel1Button.onClick.AddListener(QuickPlayLevel1);
        }

        private void UnregisterListeners()
        {
            for (int i = 0; i < levelCards.Length; i++)
            {
                LevelCardView card = levelCards[i];
                if (card != null && card.playButton != null)
                    card.playButton.onClick.RemoveAllListeners();
            }

            if (unlockAllTestButton != null)
                unlockAllTestButton.onClick.RemoveListener(UnlockAllLevelsForTest);

            if (quickPlayLevel1Button != null)
                quickPlayLevel1Button.onClick.RemoveListener(QuickPlayLevel1);
        }

        public void RefreshCards()
        {
            if (levels == null || levels.Length == 0)
                levels = OfflineLevelConfig.CreateDefault10Levels();

            unlockedCount = Mathf.Clamp(PlayerPrefs.GetInt(PrefUnlockedLevelKey, 1), 1, levels.Length);

            int clearedCount = Mathf.Clamp(unlockedCount - 1, 0, levels.Length);
            int pct = Mathf.RoundToInt((float)unlockedCount / levels.Length * 100f);

            if (progressSummaryText != null)
                progressSummaryText.text = $"<b>CHINH PHỤC VƯỜN XOÀI:</b> <color=#FFD147>{unlockedCount}/{levels.Length} MÀN ({pct}%)</color>  •  <color=#7CFC88>Đã qua: {clearedCount} ★</color>";

            if (progressBarFill != null && levels.Length > 0)
                progressBarFill.fillAmount = Mathf.Clamp01((float)unlockedCount / levels.Length);

            for (int i = 0; i < levelCards.Length && i < levels.Length; i++)
            {
                LevelCardView card = levelCards[i];
                OfflineLevelConfig cfg = levels[i];
                if (card == null || cfg == null) continue;

                bool unlocked = (i + 1) <= unlockedCount;
                bool cleared = (i + 1) < unlockedCount;
                bool isCurrentNext = (i + 1) == unlockedCount;

                if (card.levelHeaderText != null)
                {
                    string timeTag = cfg.nightFactor >= 0.65f ? " • ĐÊM" : (cfg.nightFactor >= 0.25f ? " • CHIỀU" : "");
                    card.levelHeaderText.text = $"MÀN {cfg.levelNumber}{timeTag}";
                }

                if (card.levelNameText != null)
                    card.levelNameText.text = cfg.levelName;

                if (card.detailsText != null)
                    card.detailsText.text = $"<color=#FFD147>Xoài:</color> <b>{cfg.targetMangoes}</b>  •  <b>{Mathf.RoundToInt(cfg.timeLimitSeconds)}s</b>\n<color=#9FD4FF>Tháp:</color> <b>{cfg.activeWatchtowers}</b>  •  <color=#FFAE70>Chó:</color> <b>{cfg.roamingDogCount}</b>";

                if (card.buttonLabelText != null)
                    card.buttonLabelText.text = !unlocked ? "KHÓA" : (isCurrentNext ? "CHƠI NGAY" : "CHƠI LẠI");

                Transform cardRoot = card.cardBackground != null
                    ? card.cardBackground.transform
                    : (card.playButton != null ? card.playButton.transform.parent : null);

                if (card.playButton != null)
                {
                    card.playButton.interactable = unlocked;
                    Transform lockObj = cardRoot != null ? cardRoot.Find("LockOverlay") : null;
                    if (lockObj != null) lockObj.gameObject.SetActive(!unlocked);
                }

                if (cardRoot != null)
                {
                    Transform clearedBadge = cardRoot.Find("ClearedStarBadge");
                    if (clearedBadge != null)
                        clearedBadge.gameObject.SetActive(cleared);

                    Transform diffBadge = cardRoot.Find("DifficultyBadge");
                    if (diffBadge != null)
                        ApplyDifficultyBadge(diffBadge, cfg.levelNumber, unlocked);
                }

                if (card.cardBackground != null)
                {
                    if (!unlocked) card.cardBackground.color = lockedCardColor;
                    else if (isCurrentNext) card.cardBackground.color = new Color(1f, 0.96f, 0.82f, 1f);
                    else card.cardBackground.color = unlockedCardColor;
                }
            }

            if (unlockAllTestButton != null)
                unlockAllTestButton.gameObject.SetActive(unlockedCount < levels.Length);
        }

        private static void ApplyDifficultyBadge(Transform badgeRoot, int levelNumber, bool unlocked)
        {
            string label;
            Color bgCol;
            if (levelNumber <= 2)
            {
                label = "DỄ";
                bgCol = new Color(0.18f, 0.62f, 0.30f, 0.96f);
            }
            else if (levelNumber <= 5)
            {
                label = "VỪA";
                bgCol = new Color(0.76f, 0.56f, 0.10f, 0.96f);
            }
            else if (levelNumber <= 8)
            {
                label = "KHÓ";
                bgCol = new Color(0.84f, 0.38f, 0.12f, 0.96f);
            }
            else
            {
                label = "CỰC KHÓ";
                bgCol = new Color(0.76f, 0.16f, 0.18f, 0.96f);
            }

            if (!unlocked)
                bgCol = new Color(bgCol.r * 0.45f, bgCol.g * 0.45f, bgCol.b * 0.45f, 0.72f);

            Image bg = badgeRoot.GetComponent<Image>();
            if (bg != null) bg.color = bgCol;

            TMP_Text txt = badgeRoot.GetComponentInChildren<TMP_Text>(true);
            if (txt != null) txt.text = label;
        }

        private void LaunchLevel(int index)
        {
            if (levels == null || index < 0 || index >= levels.Length)
                return;

            if ((index + 1) > unlockedCount)
                return;

            UIAudioPlayer.PlayGlobal(UISoundType.Confirm);
            Time.timeScale = 1f;
            MangoSceneTransition.LoadScene(levels[index].sceneName);
        }

        private void QuickPlayLevel1()
        {
            LaunchLevel(0);
        }

        private void UnlockAllLevelsForTest()
        {
            if (levels == null || levels.Length == 0) return;

            unlockedCount = levels.Length;
            PlayerPrefs.SetInt(PrefUnlockedLevelKey, unlockedCount);
            PlayerPrefs.Save();
            UIAudioPlayer.PlayGlobal(UISoundType.Confirm);
            RefreshCards();
        }
    }
}
