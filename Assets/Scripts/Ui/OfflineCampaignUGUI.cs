using System;
using System.Collections;
using MangoThiefAI;
using OfflineCampaign;
using ThiefPlayer;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Reusable Rustic Wood UGUI HUD & Modal controller for all 10 Offline Campaign levels.
    /// Automatically instantiated by OfflineCampaignManager from Resources/UI_Wood/OfflineCampaignHUD.
    /// Drives Pause, 10-Level Select, Victory, and Defeat via events + unscaled transitions.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OfflineCampaignUGUI : MonoBehaviour
    {
        [Serializable]
        public sealed class LevelSlotView
        {
            public Button playButton;
            public TMP_Text headerText;
            public TMP_Text nameText;
            public TMP_Text infoText;
            public TMP_Text buttonLabelText;
            public Image cardBackground;
        }

        [Header("Backdrop & Config")]
        [SerializeField] private UIPanelTransitionConfig transitionConfig;
        [SerializeField] private CanvasGroup modalBackdrop;

        [Header("In-Game HUD")]
        [SerializeField] private GameObject hudRoot;
        [SerializeField] private TMP_Text levelTitleText;
        [SerializeField] private TMP_Text objectiveText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private Button pauseButton;
        [SerializeField] private GameObject alertBannerRoot;
        [SerializeField] private TMP_Text alertBannerText;

        [Header("Thief Status Card (Replaces ThiefPlayerHUD IMGUI)")]
        [SerializeField] private TMP_Text stealthStateText;
        [SerializeField] private Image healthFillImage;
        [SerializeField] private TMP_Text healthValueText;
        [SerializeField] private Image staminaFillImage;
        [SerializeField] private TMP_Text staminaValueText;
        [SerializeField] private TMP_Text mangoBagText;

        [Header("Context Prompt & Controls Hint")]
        [SerializeField] private GameObject promptRoot;
        [SerializeField] private TMP_Text promptText;
        [SerializeField] private GameObject controlsExpandedRoot;
        [SerializeField] private GameObject controlsCollapsedRoot;

        [Header("Pause Modal")]
        [SerializeField] private GameObject pauseModal;
        [SerializeField] private TMP_Text pauseTitleText;
        [SerializeField] private TMP_Text pauseDescText;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button pauseRestartButton;
        [SerializeField] private Button pauseLevelSelectButton;
        [SerializeField] private Button pauseMainMenuButton;

        [Header("Level Select Modal")]
        [SerializeField] private GameObject levelSelectModal;
        [SerializeField] private TMP_Text levelSelectSummaryText;
        [SerializeField] private LevelSlotView[] levelSlots = Array.Empty<LevelSlotView>();
        [SerializeField] private Button unlockAllButton;
        [SerializeField] private Button levelSelectMainMenuButton;
        [SerializeField] private Button levelSelectResumeButton;

        [Header("Card Selection Modal (Start of Level)")]
        [SerializeField] private GameObject cardSelectModal;
        [SerializeField] private TMP_Text cardSelectSubtitleText;
        [SerializeField] private Button cardSpeedButton;
        [SerializeField] private Button cardGuardButton;
        [SerializeField] private Button cardStaminaButton;
        [SerializeField] private Button cardVaultButton;
        [SerializeField] private TMP_Text activeCardBadgeText;

        [Header("Result Modal (Victory / Defeat)")]
        [SerializeField] private GameObject resultModal;
        [SerializeField] private TMP_Text resultTitleText;
        [SerializeField] private TMP_Text resultDetailText;
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private TMP_Text nextLevelButtonLabel;
        [SerializeField] private Button resultRetryButton;
        [SerializeField] private TMP_Text resultRetryButtonLabel;
        [SerializeField] private Button resultLevelSelectButton;
        [SerializeField] private Button resultMainMenuButton;

        [Header("Colors")]
        [SerializeField] private Color normalTimerColor = new Color(0.27f, 0.15f, 0.06f, 1f);
        [SerializeField] private Color urgentTimerColor = new Color(0.82f, 0.14f, 0.12f, 1f);
        [SerializeField] private Color unlockedCardColor = Color.white;
        [SerializeField] private Color lockedCardColor = new Color(0.76f, 0.72f, 0.68f, 0.85f);

        private OfflineCampaignManager manager;
        private ThiefPlayerController thiefController;
        private GardenPlayer thiefGardenPlayer;
        private ThiefInventory thiefInventory;
        private Coroutine backdropRoutine;
        private int lastDelivered = -1;
        private int lastCarrying = -1;
        private int lastSeconds = -1;
        private string lastAlertText = string.Empty;
        private string lastPromptText = string.Empty;
        private bool showControlsHint = true;

        public void Bind(OfflineCampaignManager campaignManager)
        {
            if (manager != null)
                manager.MatchStateChanged -= HandleMatchStateChanged;

            manager = campaignManager;
            EnsureEventSystemExists();
            WireButtons();

            if (manager != null)
            {
                thiefController = manager.thiefPlayer;
                thiefGardenPlayer = manager.thiefGardenPlayer;
                thiefInventory = manager.thiefInventory;

                // Disable legacy IMGUI ThiefPlayerHUD so only our Rustic Wood UGUI renders!
                if (thiefController != null)
                {
                    ThiefPlayerHUD legacyHud = thiefController.GetComponent<ThiefPlayerHUD>();
                    if (legacyHud != null)
                        legacyHud.showHUD = false;
                }

                ApplyControlsHintVisibility();
                manager.MatchStateChanged += HandleMatchStateChanged;
                HandleMatchStateChanged(manager.MatchState);
            }
        }

        private void OnDestroy()
        {
            if (manager != null)
                manager.MatchStateChanged -= HandleMatchStateChanged;
        }

        private void Update()
        {
            if (manager == null || manager.MatchState != CampaignMatchState.Playing)
                return;

            OfflineLevelConfig cfg = manager.CurrentConfig;
            if (cfg == null)
                return;

            int delivered = manager.DeliveredMangoes;
            int totalSecs = Mathf.CeilToInt(Mathf.Max(0f, manager.TimeRemaining));

            if (delivered != lastDelivered)
            {
                if (lastDelivered >= 0 && delivered > lastDelivered)
                    MangoHeist.Audio.GameAudioManager.PlaySFX(MangoHeist.Audio.GameSFXType.MangoDeliver);
                lastDelivered = delivered;
                if (objectiveText != null)
                    objectiveText.text = $"Xoài: <b>{delivered} / {cfg.targetMangoes}</b>";
            }

            if (totalSecs != lastSeconds)
            {
                lastSeconds = totalSecs;
                int mins = totalSecs / 60;
                int secs = totalSecs % 60;
                if (timerText != null)
                {
                    timerText.text = $"{mins:00}:{secs:00}";
                    timerText.color = totalSecs <= 30 ? urgentTimerColor : normalTimerColor;
                }
            }

            UpdateAlertBanner();
            UpdateThiefStatusHUD();
        }

        private void UpdateThiefStatusHUD()
        {
            if (thiefController == null)
                return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame)
            {
                showControlsHint = !showControlsHint;
                ApplyControlsHintVisibility();
            }

            // 1. Stealth State
            if (stealthStateText != null)
            {
                if (thiefGardenPlayer != null && (thiefGardenPlayer.IsKnockedOut || thiefGardenPlayer.IsCarried))
                {
                    stealthStateText.text = "<b>BỊ CHOÁNG / ĐANG BỊ BẾ!</b>";
                    stealthStateText.color = new Color(0.82f, 0.14f, 0.12f, 1f);
                }
                else if (thiefController.IsHiddenInBush)
                {
                    stealthStateText.text = "<b>ĐANG NÚP BỤI (Ẩn thân)</b>";
                    stealthStateText.color = new Color(0.14f, 0.56f, 0.18f, 1f);
                }
                else if (thiefController.IsPerchedInTree)
                {
                    stealthStateText.text = "<b>TRÊN CÂY (Ẩn thân)</b>";
                    stealthStateText.color = new Color(0.12f, 0.52f, 0.46f, 1f);
                }
                else if (thiefController.IsCrouching)
                {
                    stealthStateText.text = "<b>ĐANG CÚI (Đi lén)</b>";
                    stealthStateText.color = new Color(0.16f, 0.44f, 0.72f, 1f);
                }
                else if (thiefController.IsRunning)
                {
                    stealthStateText.text = "<b>ĐANG CHẠY (Gây tiếng động)</b>";
                    stealthStateText.color = new Color(0.76f, 0.36f, 0.04f, 1f);
                }
                else
                {
                    stealthStateText.text = "<b>Bình thường</b>";
                    stealthStateText.color = normalTimerColor;
                }
            }

            // 2. Health Bar
            float hpNorm = thiefGardenPlayer != null && thiefGardenPlayer.maxHealth > 0f
                ? Mathf.Clamp01(thiefGardenPlayer.Health / thiefGardenPlayer.maxHealth)
                : 1f;
            if (healthFillImage != null)
            {
                healthFillImage.fillAmount = hpNorm;
                healthFillImage.color = hpNorm > 0.5f
                    ? new Color(0.28f, 0.76f, 0.24f, 1f)
                    : (hpNorm > 0.25f ? new Color(0.95f, 0.68f, 0.14f, 1f) : new Color(0.86f, 0.22f, 0.20f, 1f));
            }
            if (healthValueText != null)
            {
                healthValueText.text = thiefGardenPlayer != null
                    ? $"<b>Máu: {Mathf.CeilToInt(thiefGardenPlayer.Health)} / {Mathf.CeilToInt(thiefGardenPlayer.maxHealth)}</b>"
                    : "<b>Máu: 100 / 100</b>";
            }

            // 3. Stamina Bar
            if (staminaFillImage != null)
            {
                staminaFillImage.fillAmount = thiefController.StaminaNormalized;
                staminaFillImage.color = thiefController.IsExhausted
                    ? new Color(0.88f, 0.30f, 0.22f, 1f)
                    : new Color(0.98f, 0.76f, 0.16f, 1f);
            }
            if (staminaValueText != null)
            {
                staminaValueText.text = thiefController.IsExhausted
                    ? $"<b>Thể lực: HẾT ({Mathf.CeilToInt(thiefController.CurrentStamina)}%)</b>"
                    : $"<b>Thể lực: {Mathf.CeilToInt(thiefController.CurrentStamina)}%</b>";
            }

            // 4. Mango Bag
            if (mangoBagText != null)
            {
                int carrying = thiefInventory != null ? thiefInventory.MangoCount : 0;
                if (lastCarrying >= 0 && carrying > lastCarrying)
                    MangoHeist.Audio.GameAudioManager.PlaySFX(MangoHeist.Audio.GameSFXType.MangoPick);
                lastCarrying = carrying;
                int cap = thiefInventory != null ? thiefInventory.capacity : 5;
                int delivered = manager.DeliveredMangoes;
                mangoBagText.text = $"Túi: <b>{carrying}/{cap}</b>   |   Đã giao: <b>{delivered}</b>";
            }

            // 5. Context Prompt
            if (promptRoot != null)
            {
                string prompt = thiefController.CurrentPromptText ?? string.Empty;
                bool hasPrompt = !string.IsNullOrEmpty(prompt);
                if (promptRoot.activeSelf != hasPrompt)
                    promptRoot.SetActive(hasPrompt);
                if (hasPrompt && prompt != lastPromptText && promptText != null)
                {
                    lastPromptText = prompt;
                    promptText.text = $"<b>{prompt}</b>";
                }
            }
        }

        private void ApplyControlsHintVisibility()
        {
            if (controlsExpandedRoot != null)
                controlsExpandedRoot.SetActive(showControlsHint);
            if (controlsCollapsedRoot != null)
                controlsCollapsedRoot.SetActive(!showControlsHint);
        }

        private void UpdateAlertBanner()
        {
            if (alertBannerRoot == null)
                return;

            bool watchtower = manager.IsWatchtowerAlertActive;
            bool ownerSees = manager.IsOwnerSeeingThief;
            bool show = watchtower || ownerSees;

            if (alertBannerRoot.activeSelf != show)
            {
                alertBannerRoot.SetActive(show);
                if (show && watchtower)
                    MangoHeist.Audio.GameAudioManager.PlaySFX(MangoHeist.Audio.GameSFXType.WatchtowerAlarm);
            }

            if (!show || alertBannerText == null)
                return;

            string msg = watchtower
                ? "BỊ ĐÈN CHÒI CANH CHIẾU TRÚNG! CHỦ VƯỜN ĐANG CHẠY TỚI!"
                : "CHỦ VƯỜN ĐÃ PHÁT HIỆN BẠN! MAU CHẠY HOẶC NÚP BỤI!";

            if (msg != lastAlertText)
            {
                lastAlertText = msg;
                alertBannerText.text = msg;
            }
        }

        private void HandleMatchStateChanged(CampaignMatchState state)
        {
            if (manager == null)
                return;

            bool playing = state == CampaignMatchState.Playing;
            if (hudRoot != null)
                hudRoot.SetActive(playing);

            if (playing)
            {
                OfflineLevelConfig cfg = manager.CurrentConfig;
                if (cfg != null && levelTitleText != null)
                    levelTitleText.text = $"<b>MÀN {cfg.levelNumber}/10:</b> {cfg.levelName}";
                lastDelivered = -1;
                lastSeconds = -1;
                if (alertBannerRoot != null)
                    alertBannerRoot.SetActive(false);

                UpdateActiveCardBadge();
                HideModal(cardSelectModal);
                HideModal(pauseModal);
                HideModal(levelSelectModal);
                HideModal(resultModal);
                AnimateBackdrop(false);
                return;
            }

            // Unlock cursor cleanly for modal interaction
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            AnimateBackdrop(true);

            switch (state)
            {
                case CampaignMatchState.CardSelect:
                    RefreshCardSelectModal();
                    ShowModal(cardSelectModal);
                    HideModal(pauseModal);
                    HideModal(levelSelectModal);
                    HideModal(resultModal);
                    break;

                case CampaignMatchState.Paused:
                    RefreshPauseModal();
                    ShowModal(pauseModal);
                    HideModal(cardSelectModal);
                    HideModal(levelSelectModal);
                    HideModal(resultModal);
                    break;

                case CampaignMatchState.LevelSelect:
                    RefreshLevelSelectModal();
                    ShowModal(levelSelectModal);
                    HideModal(cardSelectModal);
                    HideModal(pauseModal);
                    HideModal(resultModal);
                    break;

                case CampaignMatchState.Victory:
                    RefreshResultModal(victory: true);
                    ShowModal(resultModal);
                    HideModal(cardSelectModal);
                    HideModal(pauseModal);
                    HideModal(levelSelectModal);
                    break;

                case CampaignMatchState.Defeat:
                    RefreshResultModal(victory: false);
                    ShowModal(resultModal);
                    HideModal(cardSelectModal);
                    HideModal(pauseModal);
                    HideModal(levelSelectModal);
                    break;
            }
        }

        private void RefreshCardSelectModal()
        {
            OfflineLevelConfig cfg = manager.CurrentConfig;
            if (cardSelectSubtitleText != null && cfg != null)
                cardSelectSubtitleText.text = $"<b>MÀN {cfg.levelNumber}/10: {cfg.levelName}</b> — Chọn 1 thẻ sức mạnh cho phi vụ này!";
        }

        private void UpdateActiveCardBadge()
        {
            if (activeCardBadgeText == null || manager == null) return;
            string cardName = manager.SelectedCard switch
            {
                ThiefCardType.Speed => "Thẻ: <b>TỐC ĐỘ (+20%)</b>",
                ThiefCardType.OneHitGuard => "Thẻ: <b>GIÁP CHẮN (+50 HP)</b>",
                ThiefCardType.ExtraStamina => "Thẻ: <b>THỂ LỰC+ (+35)</b>",
                ThiefCardType.ObstacleVault => "Thẻ: <b>NHẢY XA (+35%)</b>",
                _ => string.Empty
            };
            activeCardBadgeText.gameObject.SetActive(!string.IsNullOrEmpty(cardName));
            activeCardBadgeText.text = cardName;
        }

        private void RefreshPauseModal()
        {
            OfflineLevelConfig cfg = manager.CurrentConfig;
            if (pauseTitleText != null)
                pauseTitleText.text = cfg != null ? $"<b>TẠM DỪNG — MÀN {cfg.levelNumber}</b>" : "<b>TẠM DỪNG</b>";
            if (pauseDescText != null)
                pauseDescText.text = cfg != null ? cfg.description : string.Empty;
        }

        private void RefreshLevelSelectModal()
        {
            OfflineLevelConfig[] levels = manager.levels;
            if (levels == null) return;

            int unlockedCount = manager.UnlockedLevelCount;
            if (levelSelectSummaryText != null)
                levelSelectSummaryText.text = $"Tiến độ: Đã mở {unlockedCount}/{levels.Length} màn — Chọn màn để chơi ngay";

            for (int i = 0; i < levelSlots.Length && i < levels.Length; i++)
            {
                LevelSlotView slot = levelSlots[i];
                OfflineLevelConfig cfg = levels[i];
                if (slot == null || cfg == null) continue;

                bool unlocked = (i + 1) <= unlockedCount;
                if (slot.headerText != null) slot.headerText.text = $"<b>MÀN {cfg.levelNumber}</b>";
                if (slot.nameText != null) slot.nameText.text = cfg.levelName;
                if (slot.infoText != null) slot.infoText.text = $"Xoài: {cfg.targetMangoes} | {Mathf.RoundToInt(cfg.timeLimitSeconds)}s\nTháp: {cfg.activeWatchtowers} | Chó: {cfg.roamingDogCount}";
                if (slot.buttonLabelText != null) slot.buttonLabelText.text = unlocked ? "CHƠI" : "KHÓA";
                if (slot.playButton != null) slot.playButton.interactable = unlocked;
                if (slot.cardBackground != null) slot.cardBackground.color = unlocked ? unlockedCardColor : lockedCardColor;
            }

            if (unlockAllButton != null)
                unlockAllButton.gameObject.SetActive(unlockedCount < levels.Length);
        }

        private void RefreshResultModal(bool victory)
        {
            OfflineLevelConfig cfg = manager.CurrentConfig;
            int delivered = manager.DeliveredMangoes;

            if (resultTitleText != null)
            {
                resultTitleText.text = victory
                    ? $"<b>HOÀN THÀNH MÀN {(cfg != null ? cfg.levelNumber : 1)}!</b>"
                    : $"<b>THẤT BẠI — MÀN {(cfg != null ? cfg.levelNumber : 1)}</b>";
            }

            if (resultDetailText != null && cfg != null)
            {
                resultDetailText.text = victory
                    ? $"Bạn đã giao đủ <b>{delivered}/{cfg.targetMangoes}</b> quả xoài!\nThời gian còn lại: <b>{Mathf.CeilToInt(manager.TimeRemaining)}s</b>"
                    : $"{manager.EndReasonText}\nXoài đã giao: <b>{delivered}/{cfg.targetMangoes}</b>";
            }

            bool hasNext = victory && manager.levels != null && manager.CurrentLevelIndex + 1 < manager.levels.Length;
            if (nextLevelButton != null)
                nextLevelButton.gameObject.SetActive(hasNext);
            if (hasNext && nextLevelButtonLabel != null)
                nextLevelButtonLabel.text = $"<b>QUA MÀN {manager.CurrentLevelIndex + 2}</b>";

            if (resultRetryButtonLabel != null)
                resultRetryButtonLabel.text = victory ? "<b>CHƠI LẠI MÀN NÀY</b>" : "<b>THỬ LẠI MÀN NÀY</b>";
        }

        private void WireButtons()
        {
            BindBtn(pauseButton, () => manager?.PauseGame());
            BindBtn(resumeButton, () => manager?.ResumeGame());
            BindBtn(pauseRestartButton, () => manager?.RestartCurrentLevel());
            BindBtn(pauseLevelSelectButton, () => manager?.OpenLevelSelect());
            BindBtn(pauseMainMenuButton, () => manager?.ReturnToMainMenu());

            BindBtn(unlockAllButton, () =>
            {
                manager?.UnlockAllLevelsForTest();
                RefreshLevelSelectModal();
            });
            BindBtn(levelSelectMainMenuButton, () => manager?.ReturnToMainMenu());
            BindBtn(levelSelectResumeButton, () => manager?.ResumeGame());

            for (int i = 0; i < levelSlots.Length; i++)
            {
                int idx = i;
                if (levelSlots[i] != null)
                    BindBtn(levelSlots[i].playButton, () => manager?.LoadOrStartLevel(idx));
            }

            BindBtn(nextLevelButton, () => manager?.LoadNextLevel());
            BindBtn(resultRetryButton, () => manager?.RestartCurrentLevel());
            BindBtn(resultLevelSelectButton, () => manager?.OpenLevelSelect());
            BindBtn(resultMainMenuButton, () => manager?.ReturnToMainMenu());

            BindBtn(cardSpeedButton, () => manager?.SelectPowerCard(ThiefCardType.Speed));
            BindBtn(cardGuardButton, () => manager?.SelectPowerCard(ThiefCardType.OneHitGuard));
            BindBtn(cardStaminaButton, () => manager?.SelectPowerCard(ThiefCardType.ExtraStamina));
            BindBtn(cardVaultButton, () => manager?.SelectPowerCard(ThiefCardType.ObstacleVault));
        }

        private static void BindBtn(Button btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(action);
        }

        private static void ShowModal(GameObject modal)
        {
            if (modal == null) return;
            UIPanelTransition tr = modal.GetComponent<UIPanelTransition>();
            if (tr != null) tr.Show(instant: false);
            else modal.SetActive(true);
        }

        private static void HideModal(GameObject modal)
        {
            if (modal == null) return;
            UIPanelTransition tr = modal.GetComponent<UIPanelTransition>();
            if (tr != null) tr.Hide(instant: true);
            else modal.SetActive(false);
        }

        private void AnimateBackdrop(bool show)
        {
            if (modalBackdrop == null) return;
            if (backdropRoutine != null) { StopCoroutine(backdropRoutine); backdropRoutine = null; }
            if (!isActiveAndEnabled)
            {
                modalBackdrop.gameObject.SetActive(show);
                modalBackdrop.alpha = show ? 0.55f : 0f;
                modalBackdrop.blocksRaycasts = show;
                return;
            }
            backdropRoutine = StartCoroutine(BackdropRoutine(show));
        }

        private IEnumerator BackdropRoutine(bool show)
        {
            float target = show ? (transitionConfig != null ? transitionConfig.backdropAlpha : 0.55f) : 0f;
            float dur = show ? 0.2f : 0.14f;
            if (show) { modalBackdrop.gameObject.SetActive(true); modalBackdrop.blocksRaycasts = true; }
            float start = modalBackdrop.alpha;
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                modalBackdrop.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(t / dur));
                yield return null;
            }
            modalBackdrop.alpha = target;
            if (!show) { modalBackdrop.blocksRaycasts = false; modalBackdrop.gameObject.SetActive(false); }
            backdropRoutine = null;
        }

        private static void EnsureEventSystemExists()
        {
            if (EventSystem.current != null)
                return;

            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }
    }
}
