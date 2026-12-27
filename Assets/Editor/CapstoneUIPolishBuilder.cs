#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using MangoHeist.UI;
using MangoHeist.UI.Mobile;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MangoHeist.EditorTools
{
    /// <summary>
    /// Final Graduation Capstone UI/UX Polish Builder:
    /// 1) Ensures MobilePolishAndWiringBuilder (v4) runs first in deterministic order.
    /// 2) Configures Wood &amp; Mango PC cursor textures (TextureImporterType.Cursor, RGBA32, readable).
    /// 3) Upgrades MenuScene OptionsMenu, OfflineCampaignHUD PauseModal, and GameScene InGameQuickSettings
    ///    into clean 2-Tab modals with live Mobile Ergonomics Sliders (Sensitivity, Button Scale, Opacity).
    /// 4) Adds color-coded Difficulty Badges + Golden Cleared Star Badges onto all 10 Offline Campaign cards
    ///    in both MenuScene and OfflineCampaignHUD.prefab.
    /// 5) Runs a safe RaycastTarget &amp; Expand CanvasScaler performance optimization pass across all scenes &amp; HUD prefabs.
    /// </summary>
    public static class CapstoneUIPolishBuilder
    {
        private const string WoodArtDir = "Assets/_Project/Resources/UI_Wood/";
        private const string DataDir = "Assets/_Project/Data/UI/";
        private const string MobilePrefabPath = "Assets/Prefabs/UI/MobileControlsHUD.prefab";
        private const string RoleHudPrefabPath = "Assets/Prefabs/UI/RoleHUD.prefab";
        private const string OfflineHudPrefabPath = "Assets/_Project/Resources/UI_Wood/OfflineCampaignHUD.prefab";
        private const string MenuScenePath = "Assets/Scenes/phan MInh/MenuScene.unity";
        private const string LobbyScenePath = "Assets/Scenes/phan MInh/LobbyScene.unity";
        private const string LoginScenePath = "Assets/Scenes/phan MInh/LoginScene.unity";
        private const string GameScenePath = "Assets/Scenes/phan MInh/GameScene.unity";
        private const string AutoRunPrefKey = "WSTM_CapstoneUIPolishBuilder_v1";
        private const string PrereqPrefKey = "WSTM_MobilePolishAndWiringBuilder_v4";

        private static readonly Color CreamText = new Color(0.99f, 0.96f, 0.89f, 1f);
        private static readonly Color GoldText = new Color(1f, 0.88f, 0.38f, 1f);

        [InitializeOnLoadMethod]
        private static void RunOnceOnCompile()
        {
            if (Application.dataPath.IndexOf("/Library/VP/mppm", StringComparison.OrdinalIgnoreCase) >= 0)
                return;

            if (EditorPrefs.GetBool(AutoRunPrefKey, false))
                return;

            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.delayCall += TryRunPendingAutoBuild;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += TryRunPendingAutoBuild;
        }

        private static void TryRunPendingAutoBuild()
        {
            if (EditorPrefs.GetBool(AutoRunPrefKey, false))
                return;

            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                return;

            EditorPrefs.SetBool(AutoRunPrefKey, true);
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            try
            {
                BuildAll(interactive: false);
            }
            catch (Exception ex)
            {
                EditorPrefs.DeleteKey(AutoRunPrefKey);
                Debug.LogError("[CapstoneUIPolishBuilder] Auto-build error: " + ex);
            }
        }

        [MenuItem("Tools/WhoStoleTheMango/UI/8. Apply Final Capstone UI Polish (Tabs, Badges, Cursor, Perf)")]
        public static void BuildAllMenu()
        {
            BuildAll(interactive: true);
        }

        public static void BuildAll(bool interactive)
        {
            if (EditorApplication.isPlaying)
            {
                if (interactive)
                    EditorUtility.DisplayDialog("Đang ở Play Mode", "Hãy tắt Play Mode trước khi áp dụng bộ nâng cấp Capstone UI.", "OK");
                return;
            }

            string prevScene = SceneManager.GetActiveScene().path;

            // 1. Guarantee MobilePolishAndWiringBuilder v4 has completed first so our layout starts from a clean baseline!
            if (!EditorPrefs.GetBool(PrereqPrefKey, false) || interactive)
            {
                EditorPrefs.SetBool(PrereqPrefKey, true);
                MobilePolishAndWiringBuilder.BuildAll(interactive: false);
            }

            // 2. Configure Wood & Mango Cursor Texture Importers
            ConfigureCursorTextures();

            // 3. Upgrade MenuScene (2-Tab OptionsMenu + 10 Campaign Card Badges + Raycast Perf)
            UpgradeMenuScene();

            // 4. Upgrade OfflineCampaignHUD.prefab (2-Tab PauseModal + 10 LevelSlot Badges + Raycast Perf)
            UpgradeOfflineHudPrefab();

            // 5. Upgrade GameScene (2-Tab InGameQuickSettings + Raycast Perf)
            UpgradeGameScene();

            // 6. Optimize Raycasts & Expand CanvasScaler on remaining scenes & prefabs
            int optCount = 0;
            optCount += OptimizeScenePerformance(LoginScenePath);
            optCount += OptimizeScenePerformance(LobbyScenePath);
            optCount += OptimizePrefabPerformance(RoleHudPrefabPath);
            optCount += OptimizePrefabPerformance(MobilePrefabPath);

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene) &&
                !string.Equals(SceneManager.GetActiveScene().path, prevScene, StringComparison.OrdinalIgnoreCase))
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            OnlineTestHelperWindow.SyncAllFusionMppmDependencies(forceReimport: true);
            Debug.Log($"[CapstoneUIPolishBuilder] DONE! Đã cài Cursor Gỗ-Xoài, 2-Tab Cài đặt Mobile (Độ nhạy/Cỡ nút/Độ mờ), Huy hiệu Độ khó & Sao 10 màn Offline, và tối ưu {optCount} Raycast thừa!");
        }

        // =========================================================================
        // 1. CURSOR TEXTURE IMPORTERS
        // =========================================================================
        private static void ConfigureCursorTextures()
        {
            string[] paths =
            {
                WoodArtDir + "UI_Cursor_Default.png",
                WoodArtDir + "UI_Cursor_Hover.png"
            };

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            foreach (string path in paths)
            {
                if (!File.Exists(path)) continue;
                TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp == null) continue;

                bool dirty = false;
                if (imp.textureType != TextureImporterType.Cursor) { imp.textureType = TextureImporterType.Cursor; dirty = true; }
                if (!imp.isReadable) { imp.isReadable = true; dirty = true; }
                if (imp.mipmapEnabled) { imp.mipmapEnabled = false; dirty = true; }
                if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; dirty = true; }
                if (imp.npotScale != TextureImporterNPOTScale.None) { imp.npotScale = TextureImporterNPOTScale.None; dirty = true; }
                if (imp.textureCompression != TextureImporterCompression.Uncompressed) { imp.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }

                if (dirty)
                    imp.SaveAndReimport();
            }
        }

        // =========================================================================
        // 2. MENU SCENE: 2-TAB OPTIONS MENU + CAMPAIGN DIFFICULTY & STAR BADGES
        // =========================================================================
        private static void UpgradeMenuScene()
        {
            if (!File.Exists(MenuScenePath)) return;

            TMP_FontAsset fontTitle = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-ExtraBold SDF.asset");
            TMP_FontAsset fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Nunito-Bold SDF.asset") ?? fontTitle;
            Sprite spDarkInput = LoadSprite(WoodArtDir + "UI_DarkGlassInput.png");
            Sprite spDarkTile = LoadSprite(WoodArtDir + "UI_DarkLevelTile.png");
            Sprite spBarFill = LoadSprite(WoodArtDir + "UI_BarFill.png");
            Sprite spSliderTrack = LoadSprite(WoodArtDir + "UI_SliderTrack.png");
            Sprite spSliderKnob = LoadSprite(WoodArtDir + "UI_SliderKnob.png");
            Sprite spStar = LoadSprite(WoodArtDir + "Icon_VictoryStar.png");
            UIButtonJuiceConfig juiceCfg = AssetDatabase.LoadAssetAtPath<UIButtonJuiceConfig>(DataDir + "UIButtonJuiceConfig.asset");

            Scene scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == "Menu")
                {
                    // A. Upgrade OptionsMenu -> 2 Clean Tabs: [ ÂM THANH & HIỂN THỊ ] | [ ĐIỀU KHIỂN & MOBILE ]
                    Transform optMenu = FindDeep(r.transform, "OptionsMenu");
                    Transform card = optMenu != null ? optMenu.Find("CartoonModalCard") : null;
                    if (card != null)
                    {
                        UpgradeOptionsModalToTwoTabs(card, fontTitle, fontBold, spDarkInput, spDarkTile, spBarFill, spSliderTrack, spSliderKnob, juiceCfg);
                    }

                    // B. Add Difficulty & Cleared Star Badges onto all 10 LevelCard_01..LevelCard_10
                    for (int i = 1; i <= 10; i++)
                    {
                        Transform lc = FindDeep(r.transform, $"LevelCard_{i:00}");
                        if (lc != null)
                            AddCampaignCardBadges(lc, i, fontTitle, spBarFill, spStar);
                    }
                }

                OptimizeRootHierarchy(r);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void UpgradeOptionsModalToTwoTabs(
            Transform card, TMP_FontAsset fontTitle, TMP_FontAsset fontBold,
            Sprite spDarkInput, Sprite spDarkTile, Sprite spBarFill,
            Sprite spSliderTrack, Sprite spSliderKnob, UIButtonJuiceConfig juiceCfg)
        {
            // Keep OptionsModal clean, roomy, and compact (fits 1080p and Mobile Simulator effortlessly!)
            card.GetComponent<RectTransform>().sizeDelta = new Vector2(840f, 754f);

            // Idempotent cleanup of prior tabs while preserving existing Audio/Display controls
            Transform oldTabGen = card.Find("TabContent_General");
            if (oldTabGen != null) ReparentAllChildren(oldTabGen, card);
            Transform oldTabMob = card.Find("TabContent_Controls");
            if (oldTabMob != null)
            {
                MoveNamedChildIfExists(oldTabMob, card, "ControlModeLabel");
                MoveNamedChildIfExists(oldTabMob, card, "ControlModeSwitcher");
                MoveNamedChildIfExists(oldTabMob, card, "JoystickModeLabel");
                MoveNamedChildIfExists(oldTabMob, card, "JoystickModeSwitcher");
            }

            DestroyChild(card, "OptionsTabBar");
            DestroyChild(card, "TabContent_General");
            DestroyChild(card, "TabContent_Controls");

            // Create Tab Bar directly under header ribbon
            GameObject tabBar = CreateUi("OptionsTabBar", card);
            RectTransform tbRt = tabBar.GetComponent<RectTransform>();
            tbRt.anchorMin = tbRt.anchorMax = new Vector2(0.5f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.anchoredPosition = new Vector2(0f, -62f);
            tbRt.sizeDelta = new Vector2(752f, 54f);
            SetSliced(tabBar.transform, spDarkTile, 1.8f, new Color(0.86f, 0.82f, 0.78f, 0.96f));

            Button tabBtn0 = CreateTabButton("Tab_General", tabBar.transform, new Vector2(-186f, 0f), new Vector2(364f, 44f),
                "ÂM THANH & HIỂN THỊ", spBarFill, fontTitle, juiceCfg, out Image tabBg0, out TMP_Text tabLbl0);
            Button tabBtn1 = CreateTabButton("Tab_Controls", tabBar.transform, new Vector2(+186f, 0f), new Vector2(364f, 44f),
                "ĐIỀU KHIỂN & MOBILE", spBarFill, fontTitle, juiceCfg, out Image tabBg1, out TMP_Text tabLbl1);

            // Create Tab 1 Container (General: Audio + Display)
            GameObject tabGeneral = CreateUi("TabContent_General", card);
            Stretch(tabGeneral);

            string[] generalNames =
            {
                "Section_Audio",
                "MasterRow_Label", "MasterRow_Slider", "MasterRow_Value",
                "MusicRow_Label", "MusicRow_Slider", "MusicRow_Value",
                "SfxRow_Label", "SfxRow_Slider", "SfxRow_Value",
                "UiRow_Label", "UiRow_Slider", "UiRow_Value",
                "Section_Display",
                "QualityLabel", "QualityDropdown",
                "FullscreenLabel", "FullscreenToggle"
            };
            foreach (string n in generalNames)
                MoveNamedChildIfExists(card, tabGeneral.transform, n);

            // Tidy Y coordinates inside Tab 1 so everything breathes nicely under the tab bar!
            Transform secAudio = tabGeneral.transform.Find("Section_Audio");
            if (secAudio != null)
            {
                RectTransform rt = secAudio.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(0f, 102f);
                rt.sizeDelta = new Vector2(752f, 296f);
            }
            string[] audioPrefixes = { "MasterRow", "MusicRow", "SfxRow", "UiRow" };
            float[] audioYs = { 172f, 114f, 56f, -2f };
            for (int i = 0; i < audioPrefixes.Length; i++)
            {
                SetY(tabGeneral.transform.Find(audioPrefixes[i] + "_Label"), audioYs[i]);
                SetY(tabGeneral.transform.Find(audioPrefixes[i] + "_Slider"), audioYs[i]);
                SetY(tabGeneral.transform.Find(audioPrefixes[i] + "_Value"), audioYs[i]);
            }

            Transform secDisp = tabGeneral.transform.Find("Section_Display");
            if (secDisp != null)
            {
                RectTransform sdRt = secDisp.GetComponent<RectTransform>();
                sdRt.anchoredPosition = new Vector2(0f, -148f);
                sdRt.sizeDelta = new Vector2(752f, 162f);

                DestroyChild(secDisp, "RowStrip_ControlMode");
                DestroyChild(secDisp, "RowStrip_JoystickMode");
                SetY(secDisp.Find("RowStrip_Quality"), 26f);
                SetY(secDisp.Find("RowStrip_Fullscreen"), -34f);
            }
            SetY(tabGeneral.transform.Find("QualityLabel"), -122f);
            SetY(tabGeneral.transform.Find("QualityDropdown"), -122f);
            SetY(tabGeneral.transform.Find("FullscreenLabel"), -182f);
            SetY(tabGeneral.transform.Find("FullscreenToggle"), -182f);

            // Create Tab 2 Container (Controls & Mobile Ergonomics)
            GameObject tabControls = CreateUi("TabContent_Controls", card);
            Stretch(tabControls);

            // Mode & Joystick Rows Card Backing
            GameObject ctrlCard = CreateUi("Section_PlatformControls", tabControls.transform);
            RectTransform ccRt = ctrlCard.GetComponent<RectTransform>();
            ccRt.anchoredPosition = new Vector2(0f, 152f);
            ccRt.sizeDelta = new Vector2(752f, 164f);
            SetSliced(ctrlCard.transform, spDarkTile, 1.8f, new Color(0.92f, 0.88f, 0.82f, 0.88f));

            CreateRowStrip("Strip_ControlMode", ctrlCard.transform, 32f, 712f, 56f, spDarkInput);
            CreateRowStrip("Strip_JoystickMode", ctrlCard.transform, -34f, 712f, 56f, spDarkInput);

            MoveNamedChildIfExists(card, tabControls.transform, "ControlModeLabel");
            MoveNamedChildIfExists(card, tabControls.transform, "ControlModeSwitcher");
            MoveNamedChildIfExists(card, tabControls.transform, "JoystickModeLabel");
            MoveNamedChildIfExists(card, tabControls.transform, "JoystickModeSwitcher");

            SetPos(tabControls.transform.Find("ControlModeLabel"), new Vector2(-210f, 184f));
            SetPos(tabControls.transform.Find("ControlModeSwitcher"), new Vector2(142f, 184f));
            SetPos(tabControls.transform.Find("JoystickModeLabel"), new Vector2(-210f, 118f));
            SetPos(tabControls.transform.Find("JoystickModeSwitcher"), new Vector2(142f, 118f));

            // Mobile Ergonomics Sliders Section (Sensitivity, Button Size, Opacity)
            GameObject mobCard = CreateUi("Section_MobileErgonomics", tabControls.transform);
            RectTransform mcRt = mobCard.GetComponent<RectTransform>();
            mcRt.anchoredPosition = new Vector2(0f, -72f);
            mcRt.sizeDelta = new Vector2(752f, 248f);
            SetSliced(mobCard.transform, spDarkTile, 1.8f, new Color(0.92f, 0.88f, 0.82f, 0.88f));

            TMP_Text mobTitle = CreateTmp("SectionHeader", mobCard.transform, "TÙY CHỈNH CẢM ỨNG MOBILE", fontTitle, 16f, GoldText, TextAlignmentOptions.MidlineLeft);
            RectTransform mtRt = mobTitle.rectTransform;
            mtRt.anchorMin = mtRt.anchorMax = new Vector2(0f, 1f);
            mtRt.pivot = new Vector2(0f, 1f);
            mtRt.anchoredPosition = new Vector2(22f, -10f);
            mtRt.sizeDelta = new Vector2(400f, 28f);

            BuildErgonomicsSliderRow("Row_Sensitivity", mobCard.transform, 44f, 712f, "Độ nhạy Camera",
                spDarkInput, spSliderTrack, spBarFill, spSliderKnob, fontBold, fontTitle, out Slider sSens, out TMP_Text tSens);
            BuildErgonomicsSliderRow("Row_BtnScale", mobCard.transform, -22f, 712f, "Kích thước nút",
                spDarkInput, spSliderTrack, spBarFill, spSliderKnob, fontBold, fontTitle, out Slider sScale, out TMP_Text tScale);
            BuildErgonomicsSliderRow("Row_Opacity", mobCard.transform, -88f, 712f, "Độ mờ nút Mobile",
                spDarkInput, spSliderTrack, spBarFill, spSliderKnob, fontBold, fontTitle, out Slider sOp, out TMP_Text tOp);

            UIMobileErgonomicsSliders mobSliders = mobCard.AddComponent<UIMobileErgonomicsSliders>();
            mobSliders.Configure(sSens, tSens, sScale, tScale, sOp, tOp);

            // Helpful PUBG Sprint Tip Footer inside Controls tab
            TMP_Text tip = CreateTmp("ControlsTip", tabControls.transform,
                "<color=#FFD147>Mẹo Mobile:</color> Kéo trong vòng Joystick để đi bộ • Vuốt thẳng lên <b>Icon Chạy Nhanh</b> phía trên để chạy & khóa Tự Chạy!",
                fontBold, 14.5f, CreamText, TextAlignmentOptions.Center);
            RectTransform tipRt = tip.rectTransform;
            tipRt.anchoredPosition = new Vector2(0f, -226f);
            tipRt.sizeDelta = new Vector2(730f, 40f);

            // Wire Tab Switcher
            UITabGroupSwitcher tabSwitcher = tabBar.AddComponent<UITabGroupSwitcher>();
            tabSwitcher.Configure(
                new[] { tabBtn0, tabBtn1 },
                new[] { tabBg0, tabBg1 },
                new[] { tabLbl0, tabLbl1 },
                new[] { tabGeneral, tabControls },
                initialIndex: 0);
            tabControls.SetActive(false);

            Transform resetBtn = card.Find("ResetDefaultsButton");
            if (resetBtn != null) resetBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-150f, 50f);
            Transform backBtn = card.Find("OptionsBackButton");
            if (backBtn != null) backBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(138f, 50f);

            card.Find("MangoCornerBranch")?.SetAsLastSibling();
            card.Find("FloatingHeaderRibbon")?.SetAsLastSibling();
        }

        // =========================================================================
        // 3. OFFLINE CAMPAIGN HUD PREFAB: 2-TAB PAUSE MODAL + 10 LEVEL BADGES
        // =========================================================================
        private static void UpgradeOfflineHudPrefab()
        {
            if (!File.Exists(OfflineHudPrefabPath)) return;

            TMP_FontAsset fontTitle = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-ExtraBold SDF.asset");
            TMP_FontAsset fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Nunito-Bold SDF.asset") ?? fontTitle;
            Sprite spDarkInput = LoadSprite(WoodArtDir + "UI_DarkGlassInput.png");
            Sprite spDarkTile = LoadSprite(WoodArtDir + "UI_DarkLevelTile.png");
            Sprite spBarFill = LoadSprite(WoodArtDir + "UI_BarFill.png");
            Sprite spSliderTrack = LoadSprite(WoodArtDir + "UI_SliderTrack.png");
            Sprite spSliderKnob = LoadSprite(WoodArtDir + "UI_SliderKnob.png");
            Sprite spStar = LoadSprite(WoodArtDir + "Icon_VictoryStar.png");
            UIButtonJuiceConfig juiceCfg = AssetDatabase.LoadAssetAtPath<UIButtonJuiceConfig>(DataDir + "UIButtonJuiceConfig.asset");

            GameObject root = PrefabUtility.LoadPrefabContents(OfflineHudPrefabPath);
            try
            {
                // A. 2-Tab PauseModal: [ TẠM DỪNG ] | [ TÙY CHỈNH MOBILE ]
                Transform pauseModal = root.transform.Find("SafeAreaRoot/PauseModal");
                if (pauseModal != null)
                {
                    pauseModal.GetComponent<RectTransform>().sizeDelta = new Vector2(580f, 696f);

                    Transform oldTabMain = pauseModal.Find("TabContent_Main");
                    if (oldTabMain != null) ReparentAllChildren(oldTabMain, pauseModal);
                    DestroyChild(pauseModal, "PauseTabBar");
                    DestroyChild(pauseModal, "TabContent_Main");
                    DestroyChild(pauseModal, "TabContent_Mobile");

                    GameObject tabBar = CreateUi("PauseTabBar", pauseModal);
                    RectTransform tbRt = tabBar.GetComponent<RectTransform>();
                    tbRt.anchorMin = tbRt.anchorMax = new Vector2(0.5f, 1f);
                    tbRt.pivot = new Vector2(0.5f, 1f);
                    tbRt.anchoredPosition = new Vector2(0f, -58f);
                    tbRt.sizeDelta = new Vector2(490f, 48f);
                    SetSliced(tabBar.transform, spDarkTile, 1.8f, new Color(0.86f, 0.82f, 0.78f, 0.96f));

                    Button tBtn0 = CreateTabButton("Tab_Main", tabBar.transform, new Vector2(-120f, 0f), new Vector2(236f, 38f),
                        "TẠM DỪNG", spBarFill, fontTitle, juiceCfg, out Image tBg0, out TMP_Text tLbl0);
                    Button tBtn1 = CreateTabButton("Tab_Mobile", tabBar.transform, new Vector2(+120f, 0f), new Vector2(236f, 38f),
                        "TÙY CHỈNH MOBILE", spBarFill, fontTitle, juiceCfg, out Image tBg1, out TMP_Text tLbl1);

                    GameObject tabMain = CreateUi("TabContent_Main", pauseModal);
                    Stretch(tabMain);

                    string[] mainNames =
                    {
                        "PauseDescBox", "PauseDescText", "ControlModeRow", "JoystickModeRow",
                        "RestartButton", "LevelSelectButton", "MainMenuButton"
                    };
                    foreach (string n in mainNames)
                        MoveNamedChildIfExists(pauseModal, tabMain.transform, n);

                    SetPosSize(tabMain.transform.Find("PauseDescBox"), new Vector2(0f, 196f), new Vector2(490f, 56f));
                    SetPosSize(tabMain.transform.Find("PauseDescText"), new Vector2(0f, 196f), new Vector2(460f, 50f));
                    SetPosSize(tabMain.transform.Find("ControlModeRow"), new Vector2(0f, 130f), new Vector2(490f, 52f));
                    SetPosSize(tabMain.transform.Find("JoystickModeRow"), new Vector2(0f, 70f), new Vector2(490f, 52f));
                    SetPosSize(tabMain.transform.Find("RestartButton"), new Vector2(0f, -6f), new Vector2(380f, 54f));
                    SetPosSize(tabMain.transform.Find("LevelSelectButton"), new Vector2(0f, -68f), new Vector2(380f, 54f));
                    SetPosSize(tabMain.transform.Find("MainMenuButton"), new Vector2(0f, -130f), new Vector2(380f, 54f));

                    // Keep ResumeButton pinned at bottom of PauseModal so players can resume from EITHER tab!
                    SetPosSize(pauseModal.Find("ResumeButton"), new Vector2(0f, -218f), new Vector2(380f, 62f));

                    // Tab 2: Live Mobile Ergonomics Sliders
                    GameObject tabMob = CreateUi("TabContent_Mobile", pauseModal);
                    Stretch(tabMob);

                    BuildErgonomicsSliderRow("Row_Sensitivity", tabMob.transform, 136f, 490f, "Độ nhạy Camera",
                        spDarkInput, spSliderTrack, spBarFill, spSliderKnob, fontBold, fontTitle, out Slider sSens, out TMP_Text tSens);
                    BuildErgonomicsSliderRow("Row_BtnScale", tabMob.transform, 64f, 490f, "Kích thước nút",
                        spDarkInput, spSliderTrack, spBarFill, spSliderKnob, fontBold, fontTitle, out Slider sScale, out TMP_Text tScale);
                    BuildErgonomicsSliderRow("Row_Opacity", tabMob.transform, -8f, 490f, "Độ mờ nút Mobile",
                        spDarkInput, spSliderTrack, spBarFill, spSliderKnob, fontBold, fontTitle, out Slider sOp, out TMP_Text tOp);

                    UIMobileErgonomicsSliders sliders = tabMob.AddComponent<UIMobileErgonomicsSliders>();
                    sliders.Configure(sSens, tSens, sScale, tScale, sOp, tOp);

                    TMP_Text mobNote = CreateTmp("MobileNote", tabMob.transform,
                        "Thay đổi áp dụng ngay lập tức cho cụm nút cảm ứng.\nKéo lên <b>Icon Chạy Nhanh</b> phía trên Joystick để khóa Tự Chạy!",
                        fontBold, 14.5f, CreamText, TextAlignmentOptions.Center);
                    RectTransform mnRt = mobNote.rectTransform;
                    mnRt.anchoredPosition = new Vector2(0f, -96f);
                    mnRt.sizeDelta = new Vector2(466f, 64f);

                    UITabGroupSwitcher switcher = tabBar.AddComponent<UITabGroupSwitcher>();
                    switcher.Configure(
                        new[] { tBtn0, tBtn1 },
                        new[] { tBg0, tBg1 },
                        new[] { tLbl0, tLbl1 },
                        new[] { tabMain, tabMob },
                        initialIndex: 0);
                    tabMob.SetActive(false);

                    pauseModal.Find("MangoCornerBranch")?.SetAsLastSibling();
                    pauseModal.Find("FloatingHeaderRibbon")?.SetAsLastSibling();
                }

                // B. Difficulty + Star Badges on all 10 LevelSlot_01..LevelSlot_10 inside LevelSelectModal
                for (int i = 1; i <= 10; i++)
                {
                    Transform slot = FindDeep(root.transform, $"LevelSlot_{i:00}");
                    if (slot != null)
                        AddCampaignCardBadges(slot, i, fontTitle, spBarFill, spStar);
                }

                OptimizeRootHierarchy(root);
                PrefabUtility.SaveAsPrefabAsset(root, OfflineHudPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // =========================================================================
        // 4. GAMESCENE: 2-TAB IN-GAME QUICK SETTINGS MODAL + PERF PASS
        // =========================================================================
        private static void UpgradeGameScene()
        {
            if (!File.Exists(GameScenePath)) return;

            TMP_FontAsset fontTitle = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-ExtraBold SDF.asset");
            TMP_FontAsset fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Nunito-Bold SDF.asset") ?? fontTitle;
            Sprite spDarkInput = LoadSprite(WoodArtDir + "UI_DarkGlassInput.png");
            Sprite spDarkTile = LoadSprite(WoodArtDir + "UI_DarkLevelTile.png");
            Sprite spBarFill = LoadSprite(WoodArtDir + "UI_BarFill.png");
            Sprite spSliderTrack = LoadSprite(WoodArtDir + "UI_SliderTrack.png");
            Sprite spSliderKnob = LoadSprite(WoodArtDir + "UI_SliderKnob.png");
            UIButtonJuiceConfig juiceCfg = AssetDatabase.LoadAssetAtPath<UIButtonJuiceConfig>(DataDir + "UIButtonJuiceConfig.asset");

            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == "InGameQuickSettings")
                {
                    Transform modal = r.transform.Find("SettingsModal");
                    if (modal != null)
                    {
                        modal.GetComponent<RectTransform>().sizeDelta = new Vector2(640f, 608f);

                        Transform oldGen = modal.Find("TabContent_QuickGeneral");
                        if (oldGen != null) ReparentAllChildren(oldGen, modal);
                        DestroyChild(modal, "QuickTabBar");
                        DestroyChild(modal, "TabContent_QuickGeneral");
                        DestroyChild(modal, "TabContent_QuickMobile");

                        GameObject tabBar = CreateUi("QuickTabBar", modal);
                        RectTransform tbRt = tabBar.GetComponent<RectTransform>();
                        tbRt.anchorMin = tbRt.anchorMax = new Vector2(0.5f, 1f);
                        tbRt.pivot = new Vector2(0.5f, 1f);
                        tbRt.anchoredPosition = new Vector2(0f, -58f);
                        tbRt.sizeDelta = new Vector2(564f, 48f);
                        SetSliced(tabBar.transform, spDarkTile, 1.8f, new Color(0.86f, 0.82f, 0.78f, 0.96f));

                        Button tb0 = CreateTabButton("Tab_QuickGen", tabBar.transform, new Vector2(-138f, 0f), new Vector2(272f, 38f),
                            "CÀI ĐẶT CHUNG", spBarFill, fontTitle, juiceCfg, out Image bg0, out TMP_Text lbl0);
                        Button tb1 = CreateTabButton("Tab_QuickMob", tabBar.transform, new Vector2(+138f, 0f), new Vector2(272f, 38f),
                            "TÙY CHỈNH MOBILE", spBarFill, fontTitle, juiceCfg, out Image bg1, out TMP_Text lbl1);

                        GameObject tabGen = CreateUi("TabContent_QuickGeneral", modal);
                        Stretch(tabGen);

                        string[] genNames = { "ControlModeRow", "JoystickModeRow", "MasterRow", "MusicRow", "SfxRow", "ShortcutHint" };
                        foreach (string n in genNames)
                            MoveNamedChildIfExists(modal, tabGen.transform, n);

                        SetY(tabGen.transform.Find("ControlModeRow"), 142f);
                        SetY(tabGen.transform.Find("JoystickModeRow"), 74f);
                        SetY(tabGen.transform.Find("MasterRow"), 4f);
                        SetY(tabGen.transform.Find("MusicRow"), -58f);
                        SetY(tabGen.transform.Find("SfxRow"), -120f);
                        SetY(tabGen.transform.Find("ShortcutHint"), -172f);

                        GameObject tabMob = CreateUi("TabContent_QuickMobile", modal);
                        Stretch(tabMob);

                        BuildErgonomicsSliderRow("Row_Sensitivity", tabMob.transform, 114f, 564f, "Độ nhạy Camera",
                            spDarkInput, spSliderTrack, spBarFill, spSliderKnob, fontBold, fontTitle, out Slider sSens, out TMP_Text tSens);
                        BuildErgonomicsSliderRow("Row_BtnScale", tabMob.transform, 40f, 564f, "Kích thước nút",
                            spDarkInput, spSliderTrack, spBarFill, spSliderKnob, fontBold, fontTitle, out Slider sScale, out TMP_Text tScale);
                        BuildErgonomicsSliderRow("Row_Opacity", tabMob.transform, -34f, 564f, "Độ mờ nút Mobile",
                            spDarkInput, spSliderTrack, spBarFill, spSliderKnob, fontBold, fontTitle, out Slider sOp, out TMP_Text tOp);

                        UIMobileErgonomicsSliders mobSliders = tabMob.AddComponent<UIMobileErgonomicsSliders>();
                        mobSliders.Configure(sSens, tSens, sScale, tScale, sOp, tOp);

                        TMP_Text mobNote = CreateTmp("MobileNote", tabMob.transform,
                            "Tự lưu cấu hình cho cả Trộm Xoài & Chủ Vườn trên thiết bị này.",
                            fontBold, 14.5f, CreamText, TextAlignmentOptions.Center);
                        RectTransform mnRt = mobNote.rectTransform;
                        mnRt.anchoredPosition = new Vector2(0f, -118f);
                        mnRt.sizeDelta = new Vector2(520f, 44f);

                        UITabGroupSwitcher switcher = tabBar.AddComponent<UITabGroupSwitcher>();
                        switcher.Configure(
                            new[] { tb0, tb1 },
                            new[] { bg0, bg1 },
                            new[] { lbl0, lbl1 },
                            new[] { tabGen, tabMob },
                            initialIndex: 0);
                        tabMob.SetActive(false);

                        Transform resBtn = modal.Find("ResumeButton");
                        if (resBtn != null) resBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 50f);

                        modal.Find("MangoCornerBranch")?.SetAsLastSibling();
                        modal.Find("FloatingHeaderRibbon")?.SetAsLastSibling();
                    }
                }

                OptimizeRootHierarchy(r);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // =========================================================================
        // 5. CONSERVATIVE SAFE RAYCAST & EXPAND CANVAS SCALER PERFORMANCE PASS
        // =========================================================================
        private static int OptimizeScenePerformance(string scenePath)
        {
            if (!File.Exists(scenePath)) return 0;
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int disabled = 0;
            foreach (GameObject r in scene.GetRootGameObjects())
                disabled += OptimizeRootHierarchy(r);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return disabled;
        }

        private static int OptimizePrefabPerformance(string prefabPath)
        {
            if (!File.Exists(prefabPath)) return 0;
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            int disabled = 0;
            try
            {
                disabled = OptimizeRootHierarchy(root);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return disabled;
        }

        private static int OptimizeRootHierarchy(GameObject root)
        {
            if (root == null) return 0;

            foreach (CanvasScaler cs in root.GetComponentsInChildren<CanvasScaler>(true))
            {
                cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                cs.referenceResolution = new Vector2(1920f, 1080f);
                cs.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                if (cs.GetComponent<UIAdaptiveCanvasScaler>() == null)
                    cs.gameObject.AddComponent<UIAdaptiveCanvasScaler>();
            }

            // Collect all graphics explicitly referenced by interactive components so we NEVER disable them!
            HashSet<Graphic> protectedGraphics = new HashSet<Graphic>();
            foreach (Selectable sel in root.GetComponentsInChildren<Selectable>(true))
            {
                if (sel.targetGraphic != null) protectedGraphics.Add(sel.targetGraphic);
                if (sel is Toggle tgl && tgl.graphic != null) protectedGraphics.Add(tgl.graphic);
                if (sel is Slider sl)
                {
                    if (sl.handleRect != null) foreach (Graphic g in sl.handleRect.GetComponentsInChildren<Graphic>(true)) protectedGraphics.Add(g);
                    if (sl.fillRect != null) foreach (Graphic g in sl.fillRect.GetComponentsInChildren<Graphic>(true)) protectedGraphics.Add(g);
                }
                if (sel is TMP_InputField inp)
                {
                    foreach (Graphic g in inp.GetComponentsInChildren<Graphic>(true)) protectedGraphics.Add(g);
                }
                if (sel is TMP_Dropdown dd)
                {
                    foreach (Graphic g in dd.GetComponentsInChildren<Graphic>(true)) protectedGraphics.Add(g);
                }
            }
            foreach (ScrollRect sr in root.GetComponentsInChildren<ScrollRect>(true))
            {
                Graphic g = sr.GetComponent<Graphic>();
                if (g != null) protectedGraphics.Add(g);
                if (sr.viewport != null)
                {
                    Graphic vg = sr.viewport.GetComponent<Graphic>();
                    if (vg != null) protectedGraphics.Add(vg);
                }
            }

            int disabledCount = 0;
            foreach (Graphic g in root.GetComponentsInChildren<Graphic>(true))
            {
                if (!g.raycastTarget) continue;
                if (protectedGraphics.Contains(g)) continue;
                if (g.GetComponent<Selectable>() != null) continue;
                if (g.GetComponent<IEventSystemHandler>() != null) continue;
                if (g.GetComponent<Mask>() != null || g.GetComponent<RectMask2D>() != null) continue;
                if (g.GetComponent<ScrollRect>() != null) continue;

                // Safe conservative rule: disable raycastTarget on leaf TMP_Text labels and clearly decorative art!
                if (g is TMP_Text)
                {
                    g.raycastTarget = false;
                    disabledCount++;
                    continue;
                }

                string n = g.gameObject.name;
                if (IsClearlyDecorativeName(n))
                {
                    g.raycastTarget = false;
                    disabledCount++;
                }
            }
            return disabledCount;
        }

        private static bool IsClearlyDecorativeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string[] safePrefixes =
            {
                "Icon", "Branch", "MangoCorner", "Sunburst", "FloatingHeaderRibbon",
                "Ribbon", "Star", "Glow", "Badge", "Arrow", "Separator", "Logo",
                "Scrim", "Bleed", "DifficultyBadge", "ClearedStarBadge", "RowStrip",
                "SectionHeader", "Sparkle", "Confetti", "Vignette"
            };
            foreach (string p in safePrefixes)
            {
                if (name.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        // =========================================================================
        // UI BUILDER HELPERS
        // =========================================================================
        private static void AddCampaignCardBadges(Transform cardRoot, int levelNumber, TMP_FontAsset fontTitle, Sprite barFill, Sprite starSprite)
        {
            DestroyChild(cardRoot, "DifficultyBadge");
            DestroyChild(cardRoot, "ClearedStarBadge");

            // 1. Color-coded Difficulty Pill at Top-Right
            string diffLabel = levelNumber <= 2 ? "DỄ" : (levelNumber <= 5 ? "VỪA" : (levelNumber <= 8 ? "KHÓ" : "CỰC KHÓ"));
            Color diffCol = levelNumber <= 2 ? new Color(0.18f, 0.62f, 0.30f, 0.96f)
                          : (levelNumber <= 5 ? new Color(0.76f, 0.56f, 0.10f, 0.96f)
                          : (levelNumber <= 8 ? new Color(0.84f, 0.38f, 0.12f, 0.96f)
                          : new Color(0.76f, 0.16f, 0.18f, 0.96f)));

            GameObject dBadge = CreateUi("DifficultyBadge", cardRoot);
            RectTransform dRt = dBadge.GetComponent<RectTransform>();
            dRt.anchorMin = dRt.anchorMax = new Vector2(1f, 1f);
            dRt.pivot = new Vector2(1f, 1f);
            dRt.anchoredPosition = new Vector2(-8f, -8f);
            dRt.sizeDelta = new Vector2(levelNumber >= 9 ? 76f : 56f, 22f);
            SetSliced(dBadge.transform, barFill, 2.2f, diffCol);
            TMP_Text dTxt = CreateTmp("Text", dBadge.transform, diffLabel, fontTitle, 11.5f, Color.white, TextAlignmentOptions.Center);
            Stretch(dTxt.gameObject, 2f, 1f, -2f, -1f);
            AddShadow(dTxt.gameObject);

            // 2. Golden Victory Star Badge at Top-Left (shown dynamically on cleared levels!)
            GameObject cBadge = CreateUi("ClearedStarBadge", cardRoot);
            RectTransform cRt = cBadge.GetComponent<RectTransform>();
            cRt.anchorMin = cRt.anchorMax = new Vector2(0f, 1f);
            cRt.pivot = new Vector2(0f, 1f);
            cRt.anchoredPosition = new Vector2(6f, -6f);
            cRt.sizeDelta = new Vector2(28f, 28f);
            Image cImg = cBadge.AddComponent<Image>();
            cImg.sprite = starSprite;
            cImg.preserveAspect = true;
            cImg.raycastTarget = false;
            cBadge.SetActive(false);

            Transform lockObj = cardRoot.Find("LockOverlay");
            if (lockObj != null) lockObj.SetAsLastSibling();
        }

        private static void BuildErgonomicsSliderRow(
            string name, Transform parent, float y, float width, string label,
            Sprite rowBg, Sprite trackSp, Sprite fillSp, Sprite knobSp,
            TMP_FontAsset fontBold, TMP_FontAsset fontTitle,
            out Slider slider, out TMP_Text valueText)
        {
            GameObject row = CreateUi(name, parent);
            RectTransform rRt = row.GetComponent<RectTransform>();
            rRt.anchoredPosition = new Vector2(0f, y);
            rRt.sizeDelta = new Vector2(width, 56f);
            SetSliced(row.transform, rowBg, 1.6f, Color.white);

            float labelW = Mathf.Clamp(width * 0.34f, 150f, 220f);
            float valW = 72f;
            float sliderW = Mathf.Max(140f, width - labelW - valW - 44f);

            TMP_Text lbl = CreateTmp("Label", row.transform, label, fontBold, 17f, CreamText, TextAlignmentOptions.MidlineLeft);
            RectTransform lRt = lbl.rectTransform;
            lRt.anchorMin = lRt.anchorMax = new Vector2(0f, 0.5f);
            lRt.pivot = new Vector2(0f, 0.5f);
            lRt.anchoredPosition = new Vector2(18f, 0f);
            lRt.sizeDelta = new Vector2(labelW, 34f);

            // Slider
            GameObject slGo = CreateUi("Slider", row.transform);
            RectTransform slRt = slGo.GetComponent<RectTransform>();
            slRt.anchorMin = slRt.anchorMax = new Vector2(0f, 0.5f);
            slRt.pivot = new Vector2(0f, 0.5f);
            slRt.anchoredPosition = new Vector2(18f + labelW + 8f, 0f);
            slRt.sizeDelta = new Vector2(sliderW, 28f);

            GameObject bgGo = CreateUi("Background", slGo.transform);
            Stretch(bgGo, 0f, 6f, 0f, -6f);
            SetSliced(bgGo.transform, trackSp, 2.0f, Color.white);

            GameObject fillArea = CreateUi("Fill Area", slGo.transform);
            Stretch(fillArea, 6f, 6f, -6f, -6f);
            GameObject fillGo = CreateUi("Fill", fillArea.transform);
            Stretch(fillGo);
            SetSliced(fillGo.transform, fillSp, 2.0f, new Color(1f, 0.78f, 0.22f, 1f));

            GameObject handleArea = CreateUi("Handle Slide Area", slGo.transform);
            Stretch(handleArea, 10f, 0f, -10f, 0f);
            GameObject handleGo = CreateUi("Handle", handleArea.transform);
            RectTransform hRt = handleGo.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(28f, 28f);
            Image hImg = handleGo.AddComponent<Image>();
            hImg.sprite = knobSp;
            hImg.preserveAspect = true;
            hImg.raycastTarget = true;

            slider = slGo.AddComponent<Slider>();
            slider.fillRect = fillGo.GetComponent<RectTransform>();
            slider.handleRect = hRt;
            slider.targetGraphic = hImg;
            slider.direction = Slider.Direction.LeftToRight;

            valueText = CreateTmp("Value", row.transform, "100%", fontTitle, 17f, GoldText, TextAlignmentOptions.MidlineRight);
            RectTransform vRt = valueText.rectTransform;
            vRt.anchorMin = vRt.anchorMax = new Vector2(1f, 0.5f);
            vRt.pivot = new Vector2(1f, 0.5f);
            vRt.anchoredPosition = new Vector2(-16f, 0f);
            vRt.sizeDelta = new Vector2(valW, 34f);
            AddShadow(valueText.gameObject);
        }

        private static Button CreateTabButton(
            string name, Transform parent, Vector2 pos, Vector2 size, string label,
            Sprite fillSprite, TMP_FontAsset fontTitle, UIButtonJuiceConfig juiceCfg,
            out Image bgImg, out TMP_Text txt)
        {
            GameObject go = CreateUi(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            SetSliced(go.transform, fillSprite, 2.0f, Color.white);
            bgImg = go.GetComponent<Image>();
            bgImg.raycastTarget = true;

            Button btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            UIButtonJuice j = go.AddComponent<UIButtonJuice>();
            j.Configure(juiceCfg, UISoundType.Click, UISoundType.Hover);
            j.SetAnimateTint(false);

            txt = CreateTmp("Label", go.transform, label, fontTitle, 15.5f, Color.white, TextAlignmentOptions.Center);
            Stretch(txt.gameObject, 6f, 2f, -6f, -2f);
            return btn;
        }

        private static void CreateRowStrip(string name, Transform parent, float y, float w, float h, Sprite sp)
        {
            GameObject go = CreateUi(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(w, h);
            SetSliced(go.transform, sp, 1.6f, Color.white);
        }

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);
        private static GameObject CreateUi(string name, Transform parent) { var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false); return go; }
        private static void Stretch(GameObject go, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(r, t);
        }
        private static void SetSliced(Transform tr, Sprite sp, float ppu, Color col)
        {
            var img = tr.GetComponent<Image>() ?? tr.gameObject.AddComponent<Image>();
            img.sprite = sp; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = ppu; img.color = col; img.raycastTarget = false;
        }
        private static TMP_Text CreateTmp(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
        {
            var go = CreateUi(name, parent);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text; tmp.fontSize = size; tmp.color = color; tmp.alignment = align; tmp.margin = Vector4.zero; tmp.raycastTarget = false;
            return tmp;
        }
        private static void AddShadow(GameObject go)
        {
            var sh = go.GetComponent<Shadow>() ?? go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.09f, 0.04f, 0.01f, 0.92f); sh.effectDistance = new Vector2(0f, -1.5f);
        }
        private static void SetY(Transform tr, float y) { if (tr == null) return; var rt = tr.GetComponent<RectTransform>(); rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y); }
        private static void SetPos(Transform tr, Vector2 p) { if (tr == null) return; tr.GetComponent<RectTransform>().anchoredPosition = p; }
        private static void SetPosSize(Transform tr, Vector2 p, Vector2 s) { if (tr == null) return; var rt = tr.GetComponent<RectTransform>(); rt.anchoredPosition = p; rt.sizeDelta = s; }
        private static void DestroyChild(Transform p, string n) { var c = p.Find(n); if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject); }
        private static void MoveNamedChildIfExists(Transform from, Transform to, string name)
        {
            Transform c = from.Find(name);
            if (c != null) c.SetParent(to, worldPositionStays: false);
        }
        private static void ReparentAllChildren(Transform from, Transform to)
        {
            while (from.childCount > 0)
                from.GetChild(0).SetParent(to, worldPositionStays: false);
        }
        private static Transform FindDeep(Transform tr, string name)
        {
            if (tr.name == name) return tr;
            for (int i = 0; i < tr.childCount; i++) { var f = FindDeep(tr.GetChild(i), name); if (f != null) return f; }
            return null;
        }
    }
}
#endif
