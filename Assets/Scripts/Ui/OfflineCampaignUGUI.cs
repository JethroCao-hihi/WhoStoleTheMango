using System;
using System.Collections;
using MangoHeist.UI.Mobile;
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
        [SerializeField] private GameObject mobileControlsPrefab;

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
        [SerializeField] private Image resultRibbonImage;
        [SerializeField] private TMP_Text resultTitleText;
        [SerializeField] private TMP_Text resultDetailText;
        [SerializeField] private GameObject victoryStarsRow;
        [SerializeField] private GameObject defeatBadgeRow;
        [SerializeField] private Image[] victoryStarImages = Array.Empty<Image>();
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private TMP_Text nextLevelButtonLabel;
        [SerializeField] private Button resultRetryButton;
        [SerializeField] private TMP_Text resultRetryButtonLabel;
        [SerializeField] private Button resultLevelSelectButton;
        [SerializeField] private Button resultMainMenuButton;

        [Header("Colors")]
        [SerializeField] private Color normalTimerColor = new Color(1f, 0.96f, 0.82f, 1f);
        [SerializeField] private Color urgentTimerColor = new Color(1f, 0.34f, 0.30f, 1f);
        [SerializeField] private Color unlockedCardColor = Color.white;
        [SerializeField] private Color lockedCardColor = new Color(0.46f, 0.42f, 0.40f, 0.72f);

        private OfflineCampaignManager manager;
        private ThiefPlayerController thiefController;
        private GardenPlayer thiefGardenPlayer;
        private ThiefInventory thiefInventory;
        private Coroutine backdropRoutine;
        private Coroutine statusShakeRoutine;
        private Coroutine timerPulseRoutine;
        private Coroutine alertSlideRoutine;
        private Coroutine victoryStarsRoutine;
        private Coroutine victoryCountRoutine;
        private int lastDelivered = -1;
        private int lastCarrying = -1;
        private int lastSeconds = -1;
        private float lastHealthNorm = -1f;
        private float healthGhostDelayTimer;
        private Image healthGhostFillImage;
        private RectTransform statusCardRect;
        private Vector2 statusCardBasePos;
        private bool statusCardBaseCached;
        private CanvasGroup alertCanvasGroup;
        private RectTransform alertRect;
        private Vector2 alertBasePos;
        private bool alertBaseCached;
        private bool alertCurrentlyShown;
        private string lastAlertText = string.Empty;
        private string lastPromptText = string.Empty;
        private bool showControlsHint = true;
        private MobileControlsHUDController spawnedMobileControls;
        private UITensionVignette tensionVignette;
        private bool introBannerShown;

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
                EnsureDynamicHudHelpers();
                EnsureMobileControlsInstance();
                UIControlModeSettings.ModeChanged -= HandleControlModeChanged;
                UIControlModeSettings.ModeChanged += HandleControlModeChanged;
                manager.MatchStateChanged += HandleMatchStateChanged;
                HandleMatchStateChanged(manager.MatchState);
            }
        }

        private void OnDestroy()
        {
            UIControlModeSettings.ModeChanged -= HandleControlModeChanged;
            if (manager != null)
                manager.MatchStateChanged -= HandleMatchStateChanged;
        }

        private void HandleControlModeChanged(UIControlPlatformMode _)
        {
            ApplyControlsHintVisibility();
            if (spawnedMobileControls != null)
                spawnedMobileControls.RefreshVisibilityAndRole(force: true);
        }

        private void EnsureMobileControlsInstance()
        {
            if (spawnedMobileControls != null) return;
            spawnedMobileControls = FindAnyObjectByType<MobileControlsHUDController>(FindObjectsInactive.Include);
            if (spawnedMobileControls != null) return;

            GameObject prefab = mobileControlsPrefab != null
                ? mobileControlsPrefab
                : Resources.Load<GameObject>("UI_Mobile/MobileControlsHUD");
            if (prefab == null) return;

            GameObject inst = Instantiate(prefab);
            inst.name = "MobileControlsHUD";
            spawnedMobileControls = inst.GetComponent<MobileControlsHUDController>();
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
                bool gained = lastDelivered >= 0 && delivered > lastDelivered;
                if (gained)
                {
                    int delta = delivered - lastDelivered;
                    GameAudioManager.Play2D(GameSoundId.ThiefMangoDeliver);
                    if (objectiveText != null)
                    {
                        Transform barTr = objectiveText.transform.parent != null ? objectiveText.transform.parent : objectiveText.transform;
                        StartCoroutine(PunchScaleRoutine(barTr as RectTransform, 1.11f, 0.24f));
                        SpawnFloatingDelta(barTr as RectTransform, $"+{delta} ĐÃ GIAO!", new Color(0.55f, 1f, 0.42f, 1f), new Vector2(0f, -54f));
                        UIFlyingMangoJuice.PlayToTarget(barTr as RectTransform, delta, isDelivery: true);
                    }
                }
                lastDelivered = delivered;
                if (objectiveText != null)
                    objectiveText.text = $"Xoài: <color=#7CFC88><b>{delivered} / {cfg.targetMangoes}</b></color>";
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
                    if (totalSecs <= 30 && totalSecs > 0)
                    {
                        if (timerPulseRoutine != null) StopCoroutine(timerPulseRoutine);
                        timerPulseRoutine = StartCoroutine(PunchScaleRoutine(timerText.rectTransform, 1.22f, 0.24f));
                    }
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

            // 1. Stealth State (vivid bright colors tuned for Dark Orchard Glass!)
            if (stealthStateText != null)
            {
                if (thiefGardenPlayer != null && (thiefGardenPlayer.IsKnockedOut || thiefGardenPlayer.IsCarried))
                {
                    stealthStateText.text = "<b>BỊ CHOÁNG / ĐANG BỊ BẾ!</b>";
                    stealthStateText.color = new Color(1f, 0.36f, 0.32f, 1f);
                }
                else if (thiefController.IsHiddenInBush)
                {
                    stealthStateText.text = "<b>ĐANG NÚP BỤI (Ẩn thân)</b>";
                    stealthStateText.color = new Color(0.46f, 0.94f, 0.44f, 1f);
                }
                else if (thiefController.IsPerchedInTree)
                {
                    stealthStateText.text = "<b>TRÊN CÂY (Ẩn thân)</b>";
                    stealthStateText.color = new Color(0.38f, 0.92f, 0.86f, 1f);
                }
                else if (thiefController.IsCrouching)
                {
                    stealthStateText.text = "<b>ĐANG CÚI (Đi lén)</b>";
                    stealthStateText.color = new Color(0.52f, 0.82f, 1f, 1f);
                }
                else if (thiefController.IsRunning)
                {
                    stealthStateText.text = "<b>ĐANG CHẠY (Gây tiếng động)</b>";
                    stealthStateText.color = new Color(1f, 0.74f, 0.28f, 1f);
                }
                else
                {
                    stealthStateText.text = "<b>Bình thường</b>";
                    stealthStateText.color = new Color(0.98f, 0.95f, 0.86f, 1f);
                }
            }

            // 2. Health Bar + Delayed Damage Ghost Bar + Micro-Shake on Hit
            float hpNorm = thiefGardenPlayer != null && thiefGardenPlayer.maxHealth > 0f
                ? Mathf.Clamp01(thiefGardenPlayer.Health / thiefGardenPlayer.maxHealth)
                : 1f;

            if (lastHealthNorm >= 0f && hpNorm < lastHealthNorm - 0.002f)
            {
                healthGhostDelayTimer = 0.26f;
                TriggerDamageFeedback();
            }
            lastHealthNorm = hpNorm;

            if (healthFillImage != null)
            {
                healthFillImage.fillAmount = hpNorm;
                healthFillImage.color = hpNorm > 0.5f
                    ? new Color(0.28f, 0.76f, 0.24f, 1f)
                    : (hpNorm > 0.25f ? new Color(0.95f, 0.68f, 0.14f, 1f) : new Color(0.86f, 0.22f, 0.20f, 1f));
            }
            if (healthGhostFillImage != null)
            {
                if (hpNorm >= healthGhostFillImage.fillAmount)
                {
                    healthGhostFillImage.fillAmount = hpNorm;
                }
                else if (healthGhostDelayTimer > 0f)
                {
                    healthGhostDelayTimer -= Time.unscaledDeltaTime;
                }
                else
                {
                    healthGhostFillImage.fillAmount = Mathf.MoveTowards(
                        healthGhostFillImage.fillAmount,
                        hpNorm,
                        Time.unscaledDeltaTime * 0.55f);
                }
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

            // 3b. Tension & Low-Stamina Heartbeat Vignette (WCAG-safe)
            if (tensionVignette == null)
                tensionVignette = UITensionVignette.GetOrAdd(GetComponentInParent<Canvas>());
            if (tensionVignette != null)
            {
                bool inDanger = thiefGardenPlayer != null && (thiefGardenPlayer.IsKnockedOut || thiefGardenPlayer.IsCarried);
                tensionVignette.SetVitalState(thiefController.StaminaNormalized, thiefController.IsExhausted, hpNorm, inDanger);
            }

            // 4. Mango Bag + Pick Juice
            if (mangoBagText != null)
            {
                int carrying = thiefInventory != null ? thiefInventory.MangoCount : 0;
                if (lastCarrying >= 0 && carrying > lastCarrying)
                {
                    int delta = carrying - lastCarrying;
                    GameAudioManager.Play2D(GameSoundId.ThiefHarvest);
                    Transform bagIcon = statusCardRect != null ? statusCardRect.Find("MangoBagIcon") : null;
                    RectTransform flyTarget = (bagIcon != null ? bagIcon : mangoBagText.transform) as RectTransform;
                    StartCoroutine(PunchScaleRoutine(flyTarget, 1.34f, 0.26f));
                    SpawnFloatingDelta(statusCardRect != null ? statusCardRect : mangoBagText.rectTransform, $"+{delta} XOÀI!", new Color(1f, 0.88f, 0.24f, 1f), new Vector2(18f, -34f));
                    UIFlyingMangoJuice.PlayToTarget(flyTarget, delta, isDelivery: false);
                }
                lastCarrying = carrying;
                int cap = thiefInventory != null ? thiefInventory.capacity : 5;
                int delivered = manager.DeliveredMangoes;
                mangoBagText.text = $"Túi: <color=#FFD147><b>{carrying}/{cap}</b></color>   •   Đã giao: <color=#7CFC88><b>{delivered}</b></color>";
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
            bool isMobile = UIControlModeSettings.IsMobileMode;
            if (controlsExpandedRoot != null)
                controlsExpandedRoot.SetActive(!isMobile && showControlsHint);
            if (controlsCollapsedRoot != null)
                controlsCollapsedRoot.SetActive(!isMobile && !showControlsHint);

            // Slightly compact top HUD cards in Mobile mode so the center of the phone screen stays wide open!
            if (hudRoot != null)
            {
                Transform statusCard = hudRoot.transform.Find("ThiefStatusCard");
                if (statusCard != null)
                    statusCard.localScale = Vector3.one * (isMobile ? 0.84f : 1f);

                Transform objBar = hudRoot.transform.Find("ObjectiveBar");
                if (objBar != null)
                    objBar.localScale = Vector3.one * (isMobile ? 0.88f : 1f);

                Transform badgePill = hudRoot.transform.Find("ActiveCardBadgePill");
                if (badgePill != null)
                {
                    RectTransform bRt = badgePill as RectTransform;
                    if (bRt != null)
                        bRt.anchoredPosition = new Vector2(22f, isMobile ? -190f : -222f);
                    badgePill.localScale = Vector3.one * (isMobile ? 0.88f : 1f);
                }
            }
        }

        private void UpdateAlertBanner()
        {
            if (alertBannerRoot == null)
                return;

            bool watchtower = manager.IsWatchtowerAlertActive;
            bool ownerSees = manager.IsOwnerSeeingThief;
            bool show = watchtower || ownerSees;

            if (alertCurrentlyShown != show)
            {
                alertCurrentlyShown = show;
                if (show && watchtower)
                    GameAudioManager.Play2D(GameSoundId.WatchtowerAlarm);
                AnimateAlertBanner(show);
            }

            if (!show)
                return;

            if (alertCanvasGroup != null && alertSlideRoutine == null)
                alertCanvasGroup.alpha = 0.84f + Mathf.Sin(Time.unscaledTime * 7.5f) * 0.16f;

            if (alertBannerText == null)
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
            if (spawnedMobileControls != null)
                spawnedMobileControls.RefreshVisibilityAndRole(force: true);

            if (playing)
            {
                OfflineLevelConfig cfg = manager.CurrentConfig;
                if (cfg != null && levelTitleText != null)
                    levelTitleText.text = $"<color=#FFD147><b>MÀN {cfg.levelNumber}/10:</b></color> {cfg.levelName}";
                lastDelivered = -1;
                lastCarrying = -1;
                lastSeconds = -1;
                lastHealthNorm = -1f;
                alertCurrentlyShown = false;
                if (alertSlideRoutine != null) { StopCoroutine(alertSlideRoutine); alertSlideRoutine = null; }
                if (alertBannerRoot != null)
                    alertBannerRoot.SetActive(false);

                UpdateActiveCardBadge();
                HideModal(cardSelectModal);
                HideModal(pauseModal);
                HideModal(levelSelectModal);
                HideModal(resultModal);
                AnimateBackdrop(false);

                if (!introBannerShown && cfg != null)
                {
                    introBannerShown = true;
                    string title = $"MÀN {cfg.levelNumber}  •  {cfg.levelName.ToUpperInvariant()}";
                    string sub = $"Mục tiêu: Giao <b>{cfg.targetMangoes} Xoài</b>  •  Thời gian: <b>{Mathf.RoundToInt(cfg.timeLimitSeconds)}s</b>";
                    UILevelIntroBanner.ShowOnCanvas(GetComponentInParent<Canvas>(), title, sub);
                }
                return;
            }

            if (tensionVignette != null)
                tensionVignette.ClearImmediate();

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
                ThiefCardType.Speed => "Thẻ: <color=#72D8FF><b>TỐC ĐỘ (+20%)</b></color>",
                ThiefCardType.OneHitGuard => "Thẻ: <color=#7CFC88><b>GIÁP CHẮN (+50 HP)</b></color>",
                ThiefCardType.ExtraStamina => "Thẻ: <color=#FFD147><b>THỂ LỰC+ (+35)</b></color>",
                ThiefCardType.ObstacleVault => "Thẻ: <color=#FFAE62><b>NHẢY XA (+35%)</b></color>",
                _ => string.Empty
            };
            bool hasCard = !string.IsNullOrEmpty(cardName);
            GameObject badgeObj = activeCardBadgeText.transform.parent != null && activeCardBadgeText.transform.parent.name == "ActiveCardBadgePill"
                ? activeCardBadgeText.transform.parent.gameObject
                : activeCardBadgeText.gameObject;
            badgeObj.SetActive(hasCard);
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
            int clearedCount = Mathf.Clamp(unlockedCount - 1, 0, levels.Length);
            if (levelSelectSummaryText != null)
                levelSelectSummaryText.text = $"<b>CHINH PHỤC:</b> <color=#FFD147>{unlockedCount}/{levels.Length} màn</color>  •  <color=#7CFC88>Đã qua: {clearedCount} ★</color>";

            for (int i = 0; i < levelSlots.Length && i < levels.Length; i++)
            {
                LevelSlotView slot = levelSlots[i];
                OfflineLevelConfig cfg = levels[i];
                if (slot == null || cfg == null) continue;

                bool unlocked = (i + 1) <= unlockedCount;
                bool cleared = (i + 1) < unlockedCount;
                bool isNext = (i + 1) == unlockedCount;
                string timeTag = cfg.nightFactor >= 0.65f ? " • ĐÊM" : "";

                if (slot.headerText != null) slot.headerText.text = $"<b>MÀN {cfg.levelNumber}{timeTag}</b>";
                if (slot.nameText != null) slot.nameText.text = cfg.levelName;
                if (slot.infoText != null) slot.infoText.text = $"Xoài: {cfg.targetMangoes} | {Mathf.RoundToInt(cfg.timeLimitSeconds)}s\nTháp: {cfg.activeWatchtowers} | Chó: {cfg.roamingDogCount}";
                if (slot.buttonLabelText != null) slot.buttonLabelText.text = !unlocked ? "KHÓA" : (isNext ? "CHƠI NGAY" : "CHƠI LẠI");
                if (slot.playButton != null) slot.playButton.interactable = unlocked;

                Transform cardRoot = slot.cardBackground != null
                    ? slot.cardBackground.transform
                    : (slot.playButton != null ? slot.playButton.transform.parent : null);
                if (cardRoot != null)
                {
                    Transform clearedBadge = cardRoot.Find("ClearedStarBadge");
                    if (clearedBadge != null) clearedBadge.gameObject.SetActive(cleared);

                    Transform diffBadge = cardRoot.Find("DifficultyBadge");
                    if (diffBadge != null)
                    {
                        string diffLbl = cfg.levelNumber <= 2 ? "DỄ" : (cfg.levelNumber <= 5 ? "VỪA" : (cfg.levelNumber <= 8 ? "KHÓ" : "CỰC KHÓ"));
                        Color diffCol = cfg.levelNumber <= 2 ? new Color(0.18f, 0.62f, 0.30f, 0.95f)
                                      : (cfg.levelNumber <= 5 ? new Color(0.76f, 0.56f, 0.10f, 0.95f)
                                      : (cfg.levelNumber <= 8 ? new Color(0.84f, 0.38f, 0.12f, 0.95f)
                                      : new Color(0.76f, 0.16f, 0.18f, 0.95f)));
                        if (!unlocked) diffCol = new Color(diffCol.r * 0.45f, diffCol.g * 0.45f, diffCol.b * 0.45f, 0.72f);
                        Image dImg = diffBadge.GetComponent<Image>();
                        if (dImg != null) dImg.color = diffCol;
                        TMP_Text dTxt = diffBadge.GetComponentInChildren<TMP_Text>(true);
                        if (dTxt != null) dTxt.text = diffLbl;
                    }
                }

                if (slot.cardBackground != null)
                {
                    if (!unlocked) slot.cardBackground.color = lockedCardColor;
                    else if (isNext) slot.cardBackground.color = new Color(1f, 0.96f, 0.82f, 1f);
                    else slot.cardBackground.color = unlockedCardColor;
                }
            }

            if (unlockAllButton != null)
                unlockAllButton.gameObject.SetActive(unlockedCount < levels.Length);
        }

        private void RefreshResultModal(bool victory)
        {
            OfflineLevelConfig cfg = manager.CurrentConfig;
            int delivered = manager.DeliveredMangoes;
            int remainingSecs = Mathf.CeilToInt(Mathf.Max(0f, manager.TimeRemaining));

            if (victoryStarsRoutine != null) { StopCoroutine(victoryStarsRoutine); victoryStarsRoutine = null; }
            if (victoryCountRoutine != null) { StopCoroutine(victoryCountRoutine); victoryCountRoutine = null; }

            if (resultTitleText != null)
            {
                resultTitleText.text = victory
                    ? $"<b>HOÀN THÀNH MÀN {(cfg != null ? cfg.levelNumber : 1)}!</b>"
                    : $"<b>THẤT BẠI — MÀN {(cfg != null ? cfg.levelNumber : 1)}</b>";
            }

            if (resultRibbonImage != null)
                resultRibbonImage.color = victory ? Color.white : new Color(0.86f, 0.32f, 0.28f, 1f);

            if (victoryStarsRow != null)
                victoryStarsRow.SetActive(victory);
            if (defeatBadgeRow != null)
                defeatBadgeRow.SetActive(!victory);

            if (victory)
            {
                UIVictoryCelebration.PlayConfetti(resultModal != null ? resultModal.transform : transform, 52);

                if (victoryStarImages != null && victoryStarImages.Length > 0 && cfg != null)
                {
                    float ratio = cfg.timeLimitSeconds > 1f ? manager.TimeRemaining / cfg.timeLimitSeconds : 0.5f;
                    int earnedStars = ratio >= 0.45f ? 3 : (ratio >= 0.20f ? 2 : 1);
                    if (isActiveAndEnabled)
                        victoryStarsRoutine = StartCoroutine(UIVictoryCelebration.AnimateStarsRoutine(victoryStarImages, earnedStars));
                }

                if (resultDetailText != null && cfg != null)
                {
                    if (isActiveAndEnabled)
                        victoryCountRoutine = StartCoroutine(RollVictoryStatsRoutine(delivered, cfg.targetMangoes, remainingSecs));
                    else
                        resultDetailText.text = $"Bạn đã giao đủ <color=#7CFC88><b>{delivered}/{cfg.targetMangoes}</b></color> quả xoài!\nThời gian còn lại: <color=#FFD147><b>{remainingSecs}s</b></color>";
                }
            }
            else if (resultDetailText != null && cfg != null)
            {
                resultDetailText.text = $"<color=#FFB0A8>{manager.EndReasonText}</color>\nXoài đã giao: <color=#FFD147><b>{delivered}/{cfg.targetMangoes}</b></color>";
            }

            bool hasNext = victory && manager.levels != null && manager.CurrentLevelIndex + 1 < manager.levels.Length;
            if (nextLevelButton != null)
                nextLevelButton.gameObject.SetActive(hasNext);
            if (hasNext && nextLevelButtonLabel != null)
                nextLevelButtonLabel.text = $"<b>QUA MÀN {manager.CurrentLevelIndex + 2}</b>";

            if (resultRetryButtonLabel != null)
                resultRetryButtonLabel.text = victory ? "<b>CHƠI LẠI MÀN NÀY</b>" : "<b>THỬ LẠI MÀN NÀY</b>";
        }

        private IEnumerator RollVictoryStatsRoutine(int delivered, int target, int remainingSecs)
        {
            float dur = 0.62f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = 1f - Mathf.Pow(1f - Mathf.Clamp01(elapsed / dur), 3f);
                int curMangoes = Mathf.RoundToInt(Mathf.Lerp(0f, delivered, u));
                int curSecs = Mathf.RoundToInt(Mathf.Lerp(0f, remainingSecs, u));
                if (resultDetailText != null)
                    resultDetailText.text = $"Bạn đã giao đủ <color=#7CFC88><b>{curMangoes}/{target}</b></color> quả xoài!\nThời gian còn lại: <color=#FFD147><b>{curSecs}s</b></color>";
                yield return null;
            }
            if (resultDetailText != null)
                resultDetailText.text = $"Bạn đã giao đủ <color=#7CFC88><b>{delivered}/{target}</b></color> quả xoài!\nThời gian còn lại: <color=#FFD147><b>{remainingSecs}s</b></color>";
            victoryCountRoutine = null;
        }

        private void EnsureDynamicHudHelpers()
        {
            // 1. Delayed Damage Ghost Bar right behind healthFillImage
            if (healthFillImage != null && healthGhostFillImage == null)
            {
                Transform barParent = healthFillImage.transform.parent;
                if (barParent != null)
                {
                    Transform existing = barParent.Find("GhostFill");
                    if (existing != null)
                    {
                        healthGhostFillImage = existing.GetComponent<Image>();
                    }
                    else
                    {
                        GameObject ghostGo = new GameObject("GhostFill", typeof(RectTransform), typeof(Image));
                        ghostGo.transform.SetParent(barParent, false);
                        ghostGo.transform.SetSiblingIndex(healthFillImage.transform.GetSiblingIndex());
                        RectTransform gRt = ghostGo.GetComponent<RectTransform>();
                        RectTransform hRt = healthFillImage.rectTransform;
                        gRt.anchorMin = hRt.anchorMin;
                        gRt.anchorMax = hRt.anchorMax;
                        gRt.offsetMin = hRt.offsetMin;
                        gRt.offsetMax = hRt.offsetMax;

                        healthGhostFillImage = ghostGo.GetComponent<Image>();
                        healthGhostFillImage.sprite = healthFillImage.sprite;
                        healthGhostFillImage.type = Image.Type.Filled;
                        healthGhostFillImage.fillMethod = Image.FillMethod.Horizontal;
                        healthGhostFillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
                        healthGhostFillImage.fillAmount = 1f;
                        healthGhostFillImage.color = new Color(1f, 0.90f, 0.80f, 0.92f);
                        healthGhostFillImage.raycastTarget = false;
                    }
                }
            }

            // 2. Cache ThiefStatusCard RectTransform for damage micro-shake
            if (hudRoot != null && !statusCardBaseCached)
            {
                Transform cardTr = hudRoot.transform.Find("ThiefStatusCard");
                if (cardTr != null)
                {
                    statusCardRect = cardTr as RectTransform;
                    statusCardBasePos = statusCardRect.anchoredPosition;
                    statusCardBaseCached = true;
                }
            }

            // 3. Cache AlertBanner RectTransform & CanvasGroup for slide/pulse
            if (alertBannerRoot != null && !alertBaseCached)
            {
                alertRect = alertBannerRoot.GetComponent<RectTransform>();
                alertBasePos = alertRect.anchoredPosition;
                alertCanvasGroup = alertBannerRoot.GetComponent<CanvasGroup>();
                if (alertCanvasGroup == null) alertCanvasGroup = alertBannerRoot.AddComponent<CanvasGroup>();
                alertBaseCached = true;
            }
        }

        private void TriggerDamageFeedback()
        {
            if (statusCardRect == null || !isActiveAndEnabled) return;
            if (statusShakeRoutine != null) StopCoroutine(statusShakeRoutine);
            statusShakeRoutine = StartCoroutine(DamageShakeRoutine());
        }

        private IEnumerator DamageShakeRoutine()
        {
            Image cardImg = statusCardRect.GetComponent<Image>();
            Color origColor = cardImg != null ? cardImg.color : Color.white;
            Color flashColor = new Color(1f, 0.72f, 0.68f, 1f);
            float dur = 0.24f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float damper = 1f - u;
                float dx = Mathf.Sin(u * Mathf.PI * 5f) * 9f * damper;
                float dy = Mathf.Cos(u * Mathf.PI * 4f) * 3f * damper;
                statusCardRect.anchoredPosition = statusCardBasePos + new Vector2(dx, dy);
                if (cardImg != null) cardImg.color = Color.Lerp(flashColor, origColor, u);
                yield return null;
            }
            statusCardRect.anchoredPosition = statusCardBasePos;
            if (cardImg != null) cardImg.color = origColor;
            statusShakeRoutine = null;
        }

        private void AnimateAlertBanner(bool show)
        {
            if (alertBannerRoot == null) return;
            if (alertSlideRoutine != null) StopCoroutine(alertSlideRoutine);
            if (!isActiveAndEnabled)
            {
                alertBannerRoot.SetActive(show);
                return;
            }
            alertSlideRoutine = StartCoroutine(AlertSlideRoutine(show));
        }

        private IEnumerator AlertSlideRoutine(bool show)
        {
            EnsureDynamicHudHelpers();
            if (show) alertBannerRoot.SetActive(true);

            Vector2 hiddenPos = alertBasePos + new Vector2(0f, 28f);
            Vector2 startPos = show ? hiddenPos : alertRect.anchoredPosition;
            Vector2 endPos = show ? alertBasePos : hiddenPos;
            float startA = alertCanvasGroup != null ? alertCanvasGroup.alpha : (show ? 0f : 1f);
            float endA = show ? 1f : 0f;
            float dur = show ? 0.22f : 0.16f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float eased = 1f - Mathf.Pow(1f - u, 3f);
                if (alertRect != null) alertRect.anchoredPosition = Vector2.Lerp(startPos, endPos, eased);
                if (alertCanvasGroup != null) alertCanvasGroup.alpha = Mathf.Lerp(startA, endA, eased);
                yield return null;
            }
            if (alertRect != null) alertRect.anchoredPosition = endPos;
            if (alertCanvasGroup != null) alertCanvasGroup.alpha = endA;
            if (!show) alertBannerRoot.SetActive(false);
            alertSlideRoutine = null;
        }

        private static IEnumerator PunchScaleRoutine(RectTransform rt, float peakScale, float dur)
        {
            if (rt == null) yield break;
            Vector3 restScale = rt.localScale;
            if (restScale.sqrMagnitude < 0.01f) restScale = Vector3.one;
            float half = dur * 0.42f;
            float elapsed = 0f;
            while (elapsed < half)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / half);
                rt.localScale = restScale * Mathf.Lerp(1f, peakScale, 1f - (1f - u) * (1f - u));
                yield return null;
            }
            elapsed = 0f;
            float rest = dur - half;
            while (elapsed < rest)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / rest);
                rt.localScale = restScale * Mathf.Lerp(peakScale, 1f, u * u * (3f - 2f * u));
                yield return null;
            }
            rt.localScale = restScale;
        }

        private void SpawnFloatingDelta(RectTransform anchorParent, string label, Color color, Vector2 startOffset)
        {
            if (anchorParent == null || !isActiveAndEnabled) return;
            GameObject go = new GameObject("[HUDFloatText]", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(anchorParent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = startOffset;
            rt.sizeDelta = new Vector2(220f, 36f);

            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = $"<b>{label}</b>";
            tmp.fontSize = 22f;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            Shadow sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.10f, 0.04f, 0.01f, 0.95f);
            sh.effectDistance = new Vector2(0f, -2f);

            StartCoroutine(FloatTextRoutine(rt, tmp, startOffset));
        }

        private static IEnumerator FloatTextRoutine(RectTransform rt, TMP_Text tmp, Vector2 startPos)
        {
            float dur = 0.85f;
            float elapsed = 0f;
            Color baseCol = tmp.color;
            while (elapsed < dur && rt != null && tmp != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float move = 1f - Mathf.Pow(1f - u, 2.5f);
                rt.anchoredPosition = startPos + new Vector2(0f, move * 46f);
                float sc = u < 0.25f ? Mathf.Lerp(0.7f, 1.15f, u / 0.25f) : Mathf.Lerp(1.15f, 1f, (u - 0.25f) / 0.75f);
                rt.localScale = Vector3.one * sc;
                Color c = baseCol;
                c.a = u < 0.6f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.6f) / 0.4f);
                tmp.color = c;
                yield return null;
            }
            if (rt != null) Destroy(rt.gameObject);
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
