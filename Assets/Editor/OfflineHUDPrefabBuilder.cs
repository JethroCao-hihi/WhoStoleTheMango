#if UNITY_EDITOR
using MangoHeist.UI;
using OfflineCampaign;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.EditorTools
{
    public static class OfflineHUDPrefabBuilder
    {
        private const string WOOD_DIR = "Assets/_Project/Resources/UI_Wood/";
        private const string CARTOON_DIR = "Assets/_Project/Resources/UI_Cartoon/";
        private const string PREFAB_PATH = WOOD_DIR + "OfflineCampaignHUD.prefab";

        private static readonly Color BrownText = new Color(0.27f, 0.15f, 0.06f, 1f);
        private static readonly Color SubBrownText = new Color(0.45f, 0.26f, 0.12f, 1f);
        private static readonly Color TitleOrange = new Color(0.76f, 0.34f, 0.04f, 1f);

        [MenuItem("Tools/Cartoon UI/Build Offline Campaign HUD Prefab")]
        public static void BuildPrefab()
        {
            Sprite spPanel = AssetDatabase.LoadAssetAtPath<Sprite>(CARTOON_DIR + "UI_Cartoon_Panel.png");
            Sprite spSlot = AssetDatabase.LoadAssetAtPath<Sprite>(CARTOON_DIR + "UI_Cartoon_Slot.png");
            Sprite spGreen = AssetDatabase.LoadAssetAtPath<Sprite>(WOOD_DIR + "UI_Wood_Btn_Green.png");
            Sprite spGold = AssetDatabase.LoadAssetAtPath<Sprite>(WOOD_DIR + "UI_Wood_Btn_Gold.png");
            Sprite spOrange = AssetDatabase.LoadAssetAtPath<Sprite>(WOOD_DIR + "UI_Wood_Btn_Orange.png");
            Sprite spRed = AssetDatabase.LoadAssetAtPath<Sprite>(WOOD_DIR + "UI_Wood_Btn_Red.png");
            Sprite spCircle = AssetDatabase.LoadAssetAtPath<Sprite>(WOOD_DIR + "UI_Wood_Btn_Circle.png");
            Sprite spBlue = AssetDatabase.LoadAssetAtPath<Sprite>(CARTOON_DIR + "UI_Cartoon_Btn_Blue.png");
            Sprite icGear = AssetDatabase.LoadAssetAtPath<Sprite>(WOOD_DIR + "Icon_Gear.png");
            Sprite icMango = AssetDatabase.LoadAssetAtPath<Sprite>(WOOD_DIR + "Icon_Mango.png");
            Sprite icSpeed = AssetDatabase.LoadAssetAtPath<Sprite>(WOOD_DIR + "Icon_Card_Speed.png");
            Sprite icShield = AssetDatabase.LoadAssetAtPath<Sprite>(WOOD_DIR + "Icon_Card_Shield.png");
            Sprite icStamina = AssetDatabase.LoadAssetAtPath<Sprite>(WOOD_DIR + "Icon_Card_Stamina.png");
            Sprite icVault = AssetDatabase.LoadAssetAtPath<Sprite>(WOOD_DIR + "Icon_Card_Vault.png");

            UIButtonJuiceConfig juiceCfg = AssetDatabase.LoadAssetAtPath<UIButtonJuiceConfig>("Assets/_Project/Data/UI/UIButtonJuiceConfig.asset");
            UIPanelTransitionConfig transCfg = AssetDatabase.LoadAssetAtPath<UIPanelTransitionConfig>("Assets/_Project/Data/UI/UIPanelTransitionConfig.asset");
            UIAudioLibrary audioLib = AssetDatabase.LoadAssetAtPath<UIAudioLibrary>("Assets/_Project/Data/UI/UIAudioLibrary.asset");

            GameObject root = new GameObject("OfflineCampaignHUD", typeof(RectTransform));
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30;

            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            root.AddComponent<GraphicRaycaster>();

            UIAudioPlayer audioPlayer = root.AddComponent<UIAudioPlayer>();
            SerializedObject apSo = new SerializedObject(audioPlayer);
            apSo.FindProperty("audioLibrary").objectReferenceValue = audioLib;
            apSo.ApplyModifiedPropertiesWithoutUndo();

            OfflineCampaignUGUI ugui = root.AddComponent<OfflineCampaignUGUI>();

            // 1. Full-bleed ModalBackdrop
            GameObject backdropGo = CreateUI("ModalBackdrop", root.transform);
            Stretch(backdropGo);
            Image bgImg = backdropGo.AddComponent<Image>();
            bgImg.color = new Color(0.05f, 0.07f, 0.11f, 1f);
            CanvasGroup backdropCg = backdropGo.AddComponent<CanvasGroup>();
            backdropCg.alpha = 0f;
            backdropCg.blocksRaycasts = false;
            backdropGo.SetActive(false);

            // 2. SafeAreaRoot
            GameObject safeGo = CreateUI("SafeAreaRoot", root.transform);
            Stretch(safeGo);
            safeGo.AddComponent<SafeAreaFitter>();

            // 3. In-Game HUDRoot
            GameObject hudRoot = CreateUI("HUDRoot", safeGo.transform);
            Stretch(hudRoot);

            // Top-Center Objective Plaque
            GameObject objBar = CreateSlicedImage("ObjectiveBar", hudRoot.transform, spPanel, 3.2f);
            RectTransform rtObj = objBar.GetComponent<RectTransform>();
            rtObj.anchorMin = rtObj.anchorMax = new Vector2(0.5f, 1f);
            rtObj.pivot = new Vector2(0.5f, 1f);
            rtObj.anchoredPosition = new Vector2(0f, -14f);
            rtObj.sizeDelta = new Vector2(560f, 108f);

            TMP_Text levelTitleTxt = CreateText("LevelTitleText", objBar.transform, "<b>MÀN 1/10:</b> Khởi động vườn xoài", 20, TitleOrange, TextAlignmentOptions.Center, new Vector2(0f, 15f), new Vector2(490f, 30f));
            TMP_Text objectiveTxt = CreateText("ObjectiveText", objBar.transform, "Xoài: <b>0 / 4</b>", 20, BrownText, TextAlignmentOptions.MidlineLeft, new Vector2(-100f, -18f), new Vector2(240f, 30f));
            TMP_Text timerTxt = CreateText("TimerText", objBar.transform, "03:00", 22, BrownText, TextAlignmentOptions.MidlineRight, new Vector2(125f, -18f), new Vector2(180f, 30f));
            timerTxt.fontStyle = FontStyles.Bold;

            // Top-Left Thief Status Card (Replaces legacy ThiefPlayerHUD IMGUI)
            GameObject statusCard = CreateSlicedImage("ThiefStatusCard", hudRoot.transform, spPanel, 2.8f);
            RectTransform rtStatus = statusCard.GetComponent<RectTransform>();
            rtStatus.anchorMin = rtStatus.anchorMax = new Vector2(0f, 1f);
            rtStatus.pivot = new Vector2(0f, 1f);
            rtStatus.anchoredPosition = new Vector2(22f, -16f);
            rtStatus.sizeDelta = new Vector2(360f, 198f);

            TMP_Text stealthStateTxt = CreateText("StealthStateText", statusCard.transform, "<b>Bình thường</b>", 18, BrownText, TextAlignmentOptions.MidlineLeft, new Vector2(0f, 62f), new Vector2(304f, 28f));

            Image healthFillImg = CreateStatusBar("HealthBar", statusCard.transform, spSlot, new Vector2(0f, 24f), new Vector2(304f, 30f), new Color(0.28f, 0.76f, 0.24f, 1f), "<b>Máu: 100 / 100</b>", out TMP_Text healthValTxt);
            Image staminaFillImg = CreateStatusBar("StaminaBar", statusCard.transform, spSlot, new Vector2(0f, -16f), new Vector2(304f, 30f), new Color(0.98f, 0.76f, 0.16f, 1f), "<b>Thể lực: 100%</b>", out TMP_Text staminaValTxt);

            GameObject bagIconGo = CreateUI("MangoBagIcon", statusCard.transform);
            RectTransform rtBagIc = bagIconGo.GetComponent<RectTransform>();
            rtBagIc.anchoredPosition = new Vector2(-132f, -58f);
            rtBagIc.sizeDelta = new Vector2(34f, 34f);
            Image bagIcImg = bagIconGo.AddComponent<Image>();
            bagIcImg.sprite = icMango;
            bagIcImg.preserveAspect = true;
            bagIcImg.raycastTarget = false;

            TMP_Text mangoBagTxt = CreateText("MangoBagText", statusCard.transform, "Túi: <b>0/5</b>   |   Đã giao: <b>0</b>", 18, BrownText, TextAlignmentOptions.MidlineLeft, new Vector2(20f, -58f), new Vector2(266f, 30f));

            // Active Card Mini Badge right below Status Card
            TMP_Text activeCardBadgeTxt = CreateText("ActiveCardBadge", hudRoot.transform, "", 16, new Color(1f, 0.92f, 0.56f, 1f), TextAlignmentOptions.MidlineLeft, Vector2.zero, new Vector2(340f, 32f));
            RectTransform rtBadge = activeCardBadgeTxt.rectTransform;
            rtBadge.anchorMin = rtBadge.anchorMax = new Vector2(0f, 1f);
            rtBadge.pivot = new Vector2(0f, 1f);
            rtBadge.anchoredPosition = new Vector2(32f, -218f);
            Shadow bSh = activeCardBadgeTxt.gameObject.AddComponent<Shadow>();
            bSh.effectColor = new Color(0.10f, 0.04f, 0.01f, 0.95f);
            bSh.effectDistance = new Vector2(0f, -2f);

            // Bottom-Center Context Prompt Pill
            GameObject promptGo = CreateSlicedImage("ContextPrompt", hudRoot.transform, spSlot, 3.0f);
            RectTransform rtPrompt = promptGo.GetComponent<RectTransform>();
            rtPrompt.anchorMin = rtPrompt.anchorMax = new Vector2(0.5f, 0f);
            rtPrompt.pivot = new Vector2(0.5f, 0f);
            rtPrompt.anchoredPosition = new Vector2(0f, 96f);
            rtPrompt.sizeDelta = new Vector2(420f, 52f);
            promptGo.GetComponent<Image>().color = new Color(0.22f, 0.12f, 0.05f, 0.92f);
            TMP_Text promptTxt = CreateText("PromptText", promptGo.transform, "<b>[E] Hái xoài</b>", 20, new Color(1f, 0.90f, 0.45f, 1f), TextAlignmentOptions.Center, Vector2.zero, new Vector2(380f, 38f));
            promptGo.SetActive(false);

            // Bottom-Left Controls Hint Card (Expanded + Collapsed)
            GameObject ctrlExpanded = CreateSlicedImage("ControlsHintExpanded", hudRoot.transform, spSlot, 3.2f);
            RectTransform rtCtrlExp = ctrlExpanded.GetComponent<RectTransform>();
            rtCtrlExp.anchorMin = rtCtrlExp.anchorMax = new Vector2(0f, 0f);
            rtCtrlExp.pivot = new Vector2(0f, 0f);
            rtCtrlExp.anchoredPosition = new Vector2(22f, 18f);
            rtCtrlExp.sizeDelta = new Vector2(690f, 74f);
            ctrlExpanded.GetComponent<Image>().color = new Color(0.18f, 0.10f, 0.04f, 0.86f);
            CreateText("ControlsHintText", ctrlExpanded.transform,
                "<color=#FFD966><b>[WASD]</b></color> Di chuyển  •  <color=#FFD966><b>[Shift]</b></color> Chạy  •  <color=#FFD966><b>[Space]</b></color> Nhảy  •  <color=#FFD966><b>[C/Ctrl]</b></color> Cúi\n" +
                "<color=#FFD966><b>[E]</b></color> Hái xoài  •  <color=#FFD966><b>[F]</b></color> Núp bụi  •  <color=#FFD966><b>[V]</b></color> Trèo cây  •  <color=#FFD966><b>[H]</b></color> Ẩn gợi ý",
                15, new Color(0.98f, 0.95f, 0.88f, 1f), TextAlignmentOptions.MidlineLeft, new Vector2(4f, 0f), new Vector2(648f, 58f));

            GameObject ctrlCollapsed = CreateSlicedImage("ControlsHintCollapsed", hudRoot.transform, spSlot, 3.8f);
            RectTransform rtCtrlCol = ctrlCollapsed.GetComponent<RectTransform>();
            rtCtrlCol.anchorMin = rtCtrlCol.anchorMax = new Vector2(0f, 0f);
            rtCtrlCol.pivot = new Vector2(0f, 0f);
            rtCtrlCol.anchoredPosition = new Vector2(22f, 18f);
            rtCtrlCol.sizeDelta = new Vector2(220f, 40f);
            ctrlCollapsed.GetComponent<Image>().color = new Color(0.18f, 0.10f, 0.04f, 0.84f);
            CreateText("CollapsedText", ctrlCollapsed.transform, "<color=#FFD966><b>[H]</b></color> Hiện gợi ý phím", 15, new Color(0.98f, 0.95f, 0.88f, 1f), TextAlignmentOptions.Center, Vector2.zero, new Vector2(200f, 30f));
            ctrlCollapsed.SetActive(false);

            // Alert Banner below Objective Bar
            GameObject alertGo = CreateSlicedImage("AlertBanner", hudRoot.transform, spRed, 1.9f);
            RectTransform rtAlert = alertGo.GetComponent<RectTransform>();
            rtAlert.anchorMin = rtAlert.anchorMax = new Vector2(0.5f, 1f);
            rtAlert.pivot = new Vector2(0.5f, 1f);
            rtAlert.anchoredPosition = new Vector2(0f, -110f);
            rtAlert.sizeDelta = new Vector2(680f, 52f);
            TMP_Text alertTxt = CreateText("AlertText", alertGo.transform, "CẢNH BÁO!", 19, Color.white, TextAlignmentOptions.Center, Vector2.zero, new Vector2(640f, 40f));
            alertTxt.fontStyle = FontStyles.Bold;
            alertGo.SetActive(false);

            // Top-Right Pause Medallion Button
            GameObject pauseBtnGo = CreateUI("PauseButton", hudRoot.transform);
            RectTransform rtPauseBtn = pauseBtnGo.GetComponent<RectTransform>();
            rtPauseBtn.anchorMin = rtPauseBtn.anchorMax = new Vector2(1f, 1f);
            rtPauseBtn.pivot = new Vector2(1f, 1f);
            rtPauseBtn.anchoredPosition = new Vector2(-24f, -18f);
            rtPauseBtn.sizeDelta = new Vector2(82f, 82f);
            Image pBtnImg = pauseBtnGo.AddComponent<Image>();
            pBtnImg.sprite = spCircle;
            pBtnImg.preserveAspect = true;
            Button pauseBtn = pauseBtnGo.AddComponent<Button>();
            pauseBtn.transition = Selectable.Transition.None;
            pauseBtnGo.AddComponent<UIButtonJuice>().Configure(juiceCfg, UISoundType.Click, UISoundType.Hover);

            GameObject pIcGo = CreateUI("Icon", pauseBtnGo.transform);
            RectTransform rtPIc = pIcGo.GetComponent<RectTransform>();
            rtPIc.sizeDelta = new Vector2(44f, 44f);
            Image pIcImg = pIcGo.AddComponent<Image>();
            pIcImg.sprite = icGear;
            pIcImg.preserveAspect = true;
            pIcImg.raycastTarget = false;

            // 4. Pause Modal
            GameObject pauseModal = CreateModal("PauseModal", safeGo.transform, spPanel, new Vector2(540f, 490f), transCfg, out TMP_Text pauseTitleTxt);
            TMP_Text pauseDescTxt = CreateText("PauseDescText", pauseModal.transform, "Mô tả màn chơi", 17, SubBrownText, TextAlignmentOptions.Center, new Vector2(0f, 128f), new Vector2(440f, 54f));
            Button resumeBtn = CreatePlankButton("ResumeButton", pauseModal.transform, spGreen, "TIẾP TỤC CHƠI", new Vector2(0f, 42f), new Vector2(360f, 68f), 21, juiceCfg, UISoundType.Confirm);
            Button pauseRestartBtn = CreatePlankButton("RestartButton", pauseModal.transform, spGold, "CHƠI LẠI MÀN NÀY", new Vector2(0f, -38f), new Vector2(360f, 64f), 20, juiceCfg, UISoundType.Click);
            Button pauseLevelSelectBtn = CreatePlankButton("LevelSelectButton", pauseModal.transform, spOrange, "BẢNG CHỌN 10 MÀN", new Vector2(0f, -114f), new Vector2(360f, 64f), 20, juiceCfg, UISoundType.Click);
            Button pauseMainMenuBtn = CreatePlankButton("MainMenuButton", pauseModal.transform, spRed, "VỀ MENU CHÍNH", new Vector2(0f, -190f), new Vector2(360f, 64f), 20, juiceCfg, UISoundType.Back);
            pauseModal.SetActive(false);

            // 5. Level Select Modal (10-Level Grid)
            GameObject levelSelectModal = CreateModal("LevelSelectModal", safeGo.transform, spPanel, new Vector2(1240f, 750f), transCfg, out TMP_Text lsTitle);
            lsTitle.text = "<b>CHIẾN DỊCH OFFLINE — 10 MÀN</b>";
            TMP_Text lsSummaryTxt = CreateText("SummaryText", levelSelectModal.transform, "Tiến độ: 1/10", 19, SubBrownText, TextAlignmentOptions.Center, new Vector2(0f, 275f), new Vector2(1100f, 34f));

            GameObject gridGo = CreateUI("LevelsGrid", levelSelectModal.transform);
            RectTransform rtGrid = gridGo.GetComponent<RectTransform>();
            rtGrid.anchoredPosition = new Vector2(0f, 14f);
            rtGrid.sizeDelta = new Vector2(1150f, 456f);
            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(216f, 218f);
            grid.spacing = new Vector2(16f, 18f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.childAlignment = TextAnchor.MiddleCenter;

            var slots = new OfflineCampaignUGUI.LevelSlotView[10];
            OfflineLevelConfig[] defaults = OfflineLevelConfig.CreateDefault10Levels();
            for (int i = 0; i < 10; i++)
            {
                GameObject card = CreateSlicedImage($"LevelSlot_{i + 1:00}", gridGo.transform, spSlot, 2.2f);
                TMP_Text hTxt = CreateText("Header", card.transform, $"<b>MÀN {i + 1}</b>", 19, TitleOrange, TextAlignmentOptions.Center, new Vector2(0f, 78f), new Vector2(194f, 28f));
                TMP_Text nTxt = CreateText("Name", card.transform, defaults[i].levelName, 16, BrownText, TextAlignmentOptions.Center, new Vector2(0f, 44f), new Vector2(194f, 40f));
                TMP_Text iTxt = CreateText("Info", card.transform, "", 14, SubBrownText, TextAlignmentOptions.Center, new Vector2(0f, -8f), new Vector2(194f, 52f));
                Button playBtn = CreatePlankButton("PlayBtn", card.transform, spGreen, "CHƠI", new Vector2(0f, -72f), new Vector2(166f, 50f), 17, juiceCfg, UISoundType.Confirm);
                slots[i] = new OfflineCampaignUGUI.LevelSlotView
                {
                    playButton = playBtn,
                    headerText = hTxt,
                    nameText = nTxt,
                    infoText = iTxt,
                    buttonLabelText = playBtn.GetComponentInChildren<TMP_Text>(true),
                    cardBackground = card.GetComponent<Image>()
                };
            }

            Button lsMenuBtn = CreatePlankButton("MainMenuBtn", levelSelectModal.transform, spRed, "VỀ MENU CHÍNH", new Vector2(-380f, -312f), new Vector2(250f, 64f), 19, juiceCfg, UISoundType.Back);
            Button lsUnlockBtn = CreatePlankButton("UnlockAllBtn", levelSelectModal.transform, spGold, "MỞ KHÓA 10 MÀN (TEST)", new Vector2(0f, -312f), new Vector2(330f, 64f), 18, juiceCfg, UISoundType.Click);
            Button lsResumeBtn = CreatePlankButton("ResumeBtn", levelSelectModal.transform, spGreen, "TIẾP TỤC MÀN NÀY", new Vector2(380f, -312f), new Vector2(270f, 64f), 19, juiceCfg, UISoundType.Confirm);
            levelSelectModal.SetActive(false);

            // 6. Result Modal (Victory / Defeat)
            GameObject resultModal = CreateModal("ResultModal", safeGo.transform, spPanel, new Vector2(600f, 490f), transCfg, out TMP_Text resTitleTxt);
            TMP_Text resDetailTxt = CreateText("ResultDetailText", resultModal.transform, "Chi tiết kết quả", 20, BrownText, TextAlignmentOptions.Center, new Vector2(0f, 118f), new Vector2(510f, 76f));
            Button nextLvlBtn = CreatePlankButton("NextLevelButton", resultModal.transform, spGreen, "QUA MÀN TIẾP", new Vector2(0f, 26f), new Vector2(380f, 68f), 21, juiceCfg, UISoundType.Confirm);
            Button resRetryBtn = CreatePlankButton("RetryButton", resultModal.transform, spGold, "CHƠI LẠI MÀN NÀY", new Vector2(0f, -52f), new Vector2(380f, 64f), 20, juiceCfg, UISoundType.Click);
            Button resSelectBtn = CreatePlankButton("SelectLevelButton", resultModal.transform, spOrange, "BẢNG CHỌN 10 MÀN", new Vector2(0f, -126f), new Vector2(380f, 62f), 19, juiceCfg, UISoundType.Click);
            Button resMenuBtn = CreatePlankButton("ResultMenuButton", resultModal.transform, spRed, "VỀ MENU CHÍNH", new Vector2(0f, -198f), new Vector2(380f, 60f), 19, juiceCfg, UISoundType.Back);
            resultModal.SetActive(false);

            // 7. Card Selection Modal (4 Rich Rustic Wood Upgrade Cards)
            GameObject cardModal = CreateModal("CardSelectModal", safeGo.transform, spPanel, new Vector2(1180f, 610f), transCfg, out TMP_Text cardTitleTxt);
            cardTitleTxt.text = "<b>CHỌN THẺ SỨC MẠNH</b>";
            TMP_Text cardSubTxt = CreateText("CardSubtitleText", cardModal.transform, "Chọn 1 thẻ kỹ năng cho màn chơi này!", 19, SubBrownText, TextAlignmentOptions.Center, new Vector2(0f, 198f), new Vector2(1040f, 34f));

            Button cSpeedBtn = CreateUpgradeCard("Card_Speed", cardModal.transform, spPanel, spSlot, spCircle, spBlue, icSpeed, "TỐC ĐỘ", "+20% Tốc Chạy", "Di chuyển nhanh hơn\ncắt đuôi Chủ Vườn", -399f, juiceCfg);
            Button cGuardBtn = CreateUpgradeCard("Card_Guard", cardModal.transform, spPanel, spSlot, spCircle, spGreen, icShield, "GIÁP CHẮN", "+50 Máu Tối Đa", "Chịu thêm đòn đánh\ntừ Chủ Vườn & Dép", -133f, juiceCfg);
            Button cStamBtn = CreateUpgradeCard("Card_Stamina", cardModal.transform, spPanel, spSlot, spCircle, spGold, icStamina, "THỂ LỰC+", "+35 Thể Lực Max", "Chạy nước rút lâu\n& hồi nhanh hơn 25%", 133f, juiceCfg);
            Button cVaultBtn = CreateUpgradeCard("Card_Vault", cardModal.transform, spPanel, spSlot, spCircle, spOrange, icVault, "NHẢY XA", "+35% Độ Cao Nhảy", "Vượt hàng rào & trèo\ncây xoài nhanh 25%", 399f, juiceCfg);
            cardModal.SetActive(false);

            // Wire all SerializedFields on OfflineCampaignUGUI
            SerializedObject so = new SerializedObject(ugui);
            so.Update();
            so.FindProperty("transitionConfig").objectReferenceValue = transCfg;
            so.FindProperty("modalBackdrop").objectReferenceValue = backdropCg;
            so.FindProperty("hudRoot").objectReferenceValue = hudRoot;
            so.FindProperty("levelTitleText").objectReferenceValue = levelTitleTxt;
            so.FindProperty("objectiveText").objectReferenceValue = objectiveTxt;
            so.FindProperty("timerText").objectReferenceValue = timerTxt;
            so.FindProperty("pauseButton").objectReferenceValue = pauseBtn;
            so.FindProperty("alertBannerRoot").objectReferenceValue = alertGo;
            so.FindProperty("alertBannerText").objectReferenceValue = alertTxt;

            so.FindProperty("stealthStateText").objectReferenceValue = stealthStateTxt;
            so.FindProperty("healthFillImage").objectReferenceValue = healthFillImg;
            so.FindProperty("healthValueText").objectReferenceValue = healthValTxt;
            so.FindProperty("staminaFillImage").objectReferenceValue = staminaFillImg;
            so.FindProperty("staminaValueText").objectReferenceValue = staminaValTxt;
            so.FindProperty("mangoBagText").objectReferenceValue = mangoBagTxt;
            so.FindProperty("promptRoot").objectReferenceValue = promptGo;
            so.FindProperty("promptText").objectReferenceValue = promptTxt;
            so.FindProperty("controlsExpandedRoot").objectReferenceValue = ctrlExpanded;
            so.FindProperty("controlsCollapsedRoot").objectReferenceValue = ctrlCollapsed;

            so.FindProperty("pauseModal").objectReferenceValue = pauseModal;
            so.FindProperty("pauseTitleText").objectReferenceValue = pauseTitleTxt;
            so.FindProperty("pauseDescText").objectReferenceValue = pauseDescTxt;
            so.FindProperty("resumeButton").objectReferenceValue = resumeBtn;
            so.FindProperty("pauseRestartButton").objectReferenceValue = pauseRestartBtn;
            so.FindProperty("pauseLevelSelectButton").objectReferenceValue = pauseLevelSelectBtn;
            so.FindProperty("pauseMainMenuButton").objectReferenceValue = pauseMainMenuBtn;

            so.FindProperty("levelSelectModal").objectReferenceValue = levelSelectModal;
            so.FindProperty("levelSelectSummaryText").objectReferenceValue = lsSummaryTxt;
            SerializedProperty arr = so.FindProperty("levelSlots");
            arr.arraySize = slots.Length;
            for (int i = 0; i < slots.Length; i++)
            {
                SerializedProperty el = arr.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("playButton").objectReferenceValue = slots[i].playButton;
                el.FindPropertyRelative("headerText").objectReferenceValue = slots[i].headerText;
                el.FindPropertyRelative("nameText").objectReferenceValue = slots[i].nameText;
                el.FindPropertyRelative("infoText").objectReferenceValue = slots[i].infoText;
                el.FindPropertyRelative("buttonLabelText").objectReferenceValue = slots[i].buttonLabelText;
                el.FindPropertyRelative("cardBackground").objectReferenceValue = slots[i].cardBackground;
            }
            so.FindProperty("unlockAllButton").objectReferenceValue = lsUnlockBtn;
            so.FindProperty("levelSelectMainMenuButton").objectReferenceValue = lsMenuBtn;
            so.FindProperty("levelSelectResumeButton").objectReferenceValue = lsResumeBtn;

            so.FindProperty("resultModal").objectReferenceValue = resultModal;
            so.FindProperty("resultTitleText").objectReferenceValue = resTitleTxt;
            so.FindProperty("resultDetailText").objectReferenceValue = resDetailTxt;
            so.FindProperty("nextLevelButton").objectReferenceValue = nextLvlBtn;
            so.FindProperty("nextLevelButtonLabel").objectReferenceValue = nextLvlBtn.GetComponentInChildren<TMP_Text>(true);
            so.FindProperty("resultRetryButton").objectReferenceValue = resRetryBtn;
            so.FindProperty("resultRetryButtonLabel").objectReferenceValue = resRetryBtn.GetComponentInChildren<TMP_Text>(true);
            so.FindProperty("resultLevelSelectButton").objectReferenceValue = resSelectBtn;
            so.FindProperty("resultMainMenuButton").objectReferenceValue = resMenuBtn;

            so.FindProperty("cardSelectModal").objectReferenceValue = cardModal;
            so.FindProperty("cardSelectSubtitleText").objectReferenceValue = cardSubTxt;
            so.FindProperty("cardSpeedButton").objectReferenceValue = cSpeedBtn;
            so.FindProperty("cardGuardButton").objectReferenceValue = cGuardBtn;
            so.FindProperty("cardStaminaButton").objectReferenceValue = cStamBtn;
            so.FindProperty("cardVaultButton").objectReferenceValue = cVaultBtn;
            so.FindProperty("activeCardBadgeText").objectReferenceValue = activeCardBadgeTxt;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PREFAB_PATH);
            UnityEngine.Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("[OfflineHUDPrefabBuilder] Saved " + PREFAB_PATH);
        }

        private static GameObject CreateUI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(GameObject go)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static GameObject CreateSlicedImage(string name, Transform parent, Sprite sprite, float ppu)
        {
            GameObject go = CreateUI(name, parent);
            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppu;
            img.color = Color.white;
            return go;
        }

        private static GameObject CreateModal(string name, Transform parent, Sprite spPanel, Vector2 size, UIPanelTransitionConfig transCfg, out TMP_Text titleText)
        {
            GameObject modal = CreateSlicedImage(name, parent, spPanel, 2.2f);
            RectTransform rt = modal.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            modal.AddComponent<CanvasGroup>();
            modal.AddComponent<UIPanelTransition>().Configure(transCfg, null, withPopupSounds: true);

            titleText = CreateText("TitleText", modal.transform, "<b>TITLE</b>", 30, TitleOrange, TextAlignmentOptions.Center, new Vector2(0f, size.y * 0.5f - 54f), new Vector2(size.x - 80f, 46f));
            return modal;
        }

        private static Button CreatePlankButton(string name, Transform parent, Sprite sprite, string label, Vector2 pos, Vector2 size, float fontSize, UIButtonJuiceConfig juiceCfg, UISoundType sfx)
        {
            GameObject go = CreateSlicedImage(name, parent, sprite, 1.9f);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Button btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            go.AddComponent<UIButtonJuice>().Configure(juiceCfg, sfx, UISoundType.Hover);

            TMP_Text tmp = CreateText("Text (TMP)", go.transform, $"<b>{label}</b>", fontSize, Color.white, TextAlignmentOptions.Center, Vector2.zero, size);
            Stretch(tmp.gameObject);
            tmp.rectTransform.offsetMin = new Vector2(18f, 4f);
            tmp.rectTransform.offsetMax = new Vector2(-18f, -2f);
            tmp.raycastTarget = false;
            Shadow sh = tmp.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.15f, 0.06f, 0.01f, 0.9f);
            sh.effectDistance = new Vector2(0f, -2.5f);
            return btn;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float fontSize, Color color, TextAlignmentOptions align, Vector2 pos, Vector2 size)
        {
            GameObject go = CreateUI(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            return tmp;
        }

        private static Image CreateStatusBar(string name, Transform parent, Sprite spSlot, Vector2 pos, Vector2 size, Color fillColor, string initialText, out TMP_Text valueText)
        {
            GameObject bgGo = CreateSlicedImage(name, parent, spSlot, 4.0f);
            RectTransform rtBg = bgGo.GetComponent<RectTransform>();
            rtBg.anchoredPosition = pos;
            rtBg.sizeDelta = size;
            bgGo.GetComponent<Image>().color = new Color(0.32f, 0.20f, 0.10f, 0.85f);

            GameObject fillGo = CreateUI("Fill", bgGo.transform);
            RectTransform rtFill = fillGo.GetComponent<RectTransform>();
            rtFill.anchorMin = Vector2.zero;
            rtFill.anchorMax = Vector2.one;
            rtFill.offsetMin = new Vector2(4f, 4f);
            rtFill.offsetMax = new Vector2(-4f, -4f);

            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = spSlot;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 1f;
            fillImg.color = fillColor;
            fillImg.raycastTarget = false;

            valueText = CreateText("ValueText", bgGo.transform, initialText, 15, Color.white, TextAlignmentOptions.Center, Vector2.zero, size);
            Stretch(valueText.gameObject);
            Shadow sh = valueText.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0.10f, 0.04f, 0.01f, 0.92f);
            sh.effectDistance = new Vector2(0f, -1.5f);
            return fillImg;
        }

        private static Button CreateUpgradeCard(
            string name, Transform parent, Sprite spPanel, Sprite spSlot, Sprite spCircle,
            Sprite bannerSp, Sprite iconSp, string title, string statLine, string descLine,
            float xPos, UIButtonJuiceConfig juiceCfg)
        {
            GameObject cardGo = CreateSlicedImage(name, parent, spPanel, 2.6f);
            RectTransform rt = cardGo.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(xPos, -30f);
            rt.sizeDelta = new Vector2(248f, 360f);

            Button btn = cardGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            cardGo.AddComponent<UIButtonJuice>().Configure(juiceCfg, UISoundType.Confirm, UISoundType.Hover);

            // Top colored banner
            GameObject banGo = CreateSlicedImage("Banner", cardGo.transform, bannerSp, bannerSp.name.Contains("Blue") ? 3.5f : 2.2f);
            RectTransform rtBan = banGo.GetComponent<RectTransform>();
            rtBan.anchorMin = rtBan.anchorMax = new Vector2(0.5f, 1f);
            rtBan.pivot = new Vector2(0.5f, 1f);
            rtBan.anchoredPosition = new Vector2(0f, -20f);
            rtBan.sizeDelta = new Vector2(204f, 48f);
            banGo.GetComponent<Image>().raycastTarget = false;

            TMP_Text tTmp = CreateText("Title", banGo.transform, $"<b>{title}</b>", 20, Color.white, TextAlignmentOptions.Center, Vector2.zero, new Vector2(190f, 40f));
            tTmp.raycastTarget = false;
            Shadow tSh = tTmp.gameObject.AddComponent<Shadow>();
            tSh.effectColor = new Color(0.12f, 0.05f, 0.01f, 0.9f);
            tSh.effectDistance = new Vector2(0f, -2f);

            // Wooden medallion + icon
            GameObject medGo = CreateUI("Medallion", cardGo.transform);
            RectTransform rtMed = medGo.GetComponent<RectTransform>();
            rtMed.anchoredPosition = new Vector2(0f, 34f);
            rtMed.sizeDelta = new Vector2(116f, 116f);
            Image medImg = medGo.AddComponent<Image>();
            medImg.sprite = spCircle;
            medImg.preserveAspect = true;
            medImg.raycastTarget = false;

            GameObject icGo = CreateUI("Icon", medGo.transform);
            icGo.GetComponent<RectTransform>().sizeDelta = new Vector2(68f, 68f);
            Image icImg = icGo.AddComponent<Image>();
            icImg.sprite = iconSp;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            // Stat + description
            TMP_Text dTmp = CreateText("Desc", cardGo.transform, $"<b><color=#C2570A>{statLine}</color></b>\n<size=14.5>{descLine}</size>", 17, BrownText, TextAlignmentOptions.Top, new Vector2(0f, -76f), new Vector2(204f, 84f));
            dTmp.raycastTarget = false;

            // Bottom "CHỌN THẺ" tag
            GameObject tagGo = CreateSlicedImage("Tag", cardGo.transform, spSlot, 4.2f);
            RectTransform rtTag = tagGo.GetComponent<RectTransform>();
            rtTag.anchorMin = rtTag.anchorMax = new Vector2(0.5f, 0f);
            rtTag.pivot = new Vector2(0.5f, 0f);
            rtTag.anchoredPosition = new Vector2(0f, 22f);
            rtTag.sizeDelta = new Vector2(156f, 36f);
            tagGo.GetComponent<Image>().color = new Color(0.28f, 0.16f, 0.06f, 0.92f);
            tagGo.GetComponent<Image>().raycastTarget = false;

            TMP_Text tagTxt = CreateText("TagText", tagGo.transform, "<b>CHỌN THẺ</b>", 14.5f, new Color(1f, 0.92f, 0.62f, 1f), TextAlignmentOptions.Center, Vector2.zero, new Vector2(148f, 30f));
            tagTxt.raycastTarget = false;
            return btn;
        }
    }
}
#endif
