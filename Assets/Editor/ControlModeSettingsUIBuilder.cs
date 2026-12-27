#if UNITY_EDITOR
using System;
using System.IO;
using MangoHeist.UI;
using MangoHeist.UI.Mobile;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MangoHeist.EditorTools
{
    /// <summary>
    /// Idempotent builder adding live PC <-> Mobile UI switching across:
    /// 1) MenuScene.unity (OptionsMenu -> Section_Display -> Giao dien: [PC] [MOBILE])
    /// 2) OfflineCampaignHUD.prefab (PauseModal -> Giao dien: [PC] [MOBILE] + wires MobileControlsHUD.prefab)
    /// 3) GameScene.unity (InGameQuickSettings gear button + compact PC/Mobile & Audio Settings modal).
    /// Zero edits to gameplay logic or Photon netcode.
    /// </summary>
    public static class ControlModeSettingsUIBuilder
    {
        private const string MenuScenePath = "Assets/Scenes/phan MInh/MenuScene.unity";
        private const string GameScenePath = "Assets/Scenes/phan MInh/GameScene.unity";
        private const string OfflineHudPath = "Assets/_Project/Resources/UI_Wood/OfflineCampaignHUD.prefab";
        private const string MobileHudPath = "Assets/Prefabs/UI/MobileControlsHUD.prefab";
        private const string WoodDir = "Assets/_Project/Resources/UI_Wood/";
        private const string DataDir = "Assets/_Project/Data/UI/";
        private const string AutoRunPrefKey = "WSTM_ControlModeSettingsUIBuilder_v1";

        private static readonly Color CreamText = new Color(0.99f, 0.96f, 0.89f, 1f);
        private static readonly Color GoldText = new Color(1f, 0.86f, 0.36f, 1f);

        private sealed class AssetsPack
        {
            public TMP_FontAsset fontTitle;
            public TMP_FontAsset fontTitleBold;
            public TMP_FontAsset fontBodyBold;
            public Sprite darkCard;
            public Sprite darkInput;
            public Sprite darkTile;
            public Sprite ribbon;
            public Sprite branch;
            public Sprite circleGold;
            public Sprite btnGreen;
            public Sprite sliderTrack;
            public Sprite barFill;
            public Sprite sliderKnob;
            public Sprite icGear;
            public Sprite icAudioMaster;
            public Sprite icAudioMusic;
            public Sprite icAudioSfx;
            public UIButtonJuiceConfig juiceCfg;
            public AudioMixer mainMixer;
        }

        [InitializeOnLoadMethod]
        private static void RunOnceOnCompile()
        {
            if (Application.dataPath.IndexOf("/Library/VP/mppm", StringComparison.OrdinalIgnoreCase) >= 0)
                return;

            if (EditorPrefs.GetBool(AutoRunPrefKey, false))
                return;

            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                    return;

                if (EditorPrefs.GetBool(AutoRunPrefKey, false))
                    return;

                EditorPrefs.SetBool(AutoRunPrefKey, true);
                try
                {
                    BuildAll(interactive: false);
                }
                catch (Exception ex)
                {
                    EditorPrefs.DeleteKey(AutoRunPrefKey);
                    Debug.LogError("[ControlModeSettingsUIBuilder] Auto-build error: " + ex);
                }
            };
        }

        [MenuItem("Tools/WhoStoleTheMango/UI/6. Build PC-Mobile Settings (Menu + Offline + Online)")]
        public static void BuildAllMenu()
        {
            BuildAll(interactive: true);
        }

        public static void BuildAll(bool interactive)
        {
            if (EditorApplication.isPlaying)
            {
                if (interactive)
                    EditorUtility.DisplayDialog("Đang ở Play Mode", "Hãy tắt Play Mode trước khi cập nhật Settings PC/Mobile.", "OK");
                return;
            }

            // Guarantee MobileControlsHUD.prefab exists first
            if (!File.Exists(MobileHudPath))
                MobileAndJuiceUIBuilder.BuildAll(interactive: false);

            AssetsPack a = LoadAssets();
            string prevScenePath = SceneManager.GetActiveScene().path;

            UpgradeMenuSceneOptions(a);
            UpgradeOfflineCampaignHudPrefab(a);
            UpgradeGameSceneQuickSettings(a);

            if (!string.IsNullOrEmpty(prevScenePath) && File.Exists(prevScenePath) &&
                !string.Equals(SceneManager.GetActiveScene().path, prevScenePath, StringComparison.OrdinalIgnoreCase))
            {
                EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            OnlineTestHelperWindow.SyncAllFusionMppmDependencies(forceReimport: true);
            Debug.Log("[ControlModeSettingsUIBuilder] DONE! Đã thêm chuyển đổi PC <-> Mobile vào Menu Settings, Offline PauseModal (+ auto MobileControlsHUD), và Online GameScene Quick Settings!");
        }

        private static AssetsPack LoadAssets()
        {
            var a = new AssetsPack
            {
                fontTitle = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-ExtraBold SDF.asset"),
                fontTitleBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-Bold SDF.asset"),
                fontBodyBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Nunito-Bold SDF.asset"),
                darkCard = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "UI_DarkGlassCard.png"),
                darkInput = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "UI_DarkGlassInput.png"),
                darkTile = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "UI_DarkLevelTile.png"),
                ribbon = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "UI_HeaderRibbon.png"),
                branch = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "UI_MangoCornerBranch.png"),
                circleGold = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "UI_Wood_Btn_Circle.png"),
                btnGreen = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "UI_Wood_Btn_Green.png"),
                sliderTrack = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "UI_SliderTrack.png"),
                barFill = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "UI_BarFill.png"),
                sliderKnob = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "UI_SliderKnob.png"),
                icGear = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "Icon_Gear.png"),
                icAudioMaster = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "Icon_AudioMaster.png"),
                icAudioMusic = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "Icon_AudioMusic.png"),
                icAudioSfx = AssetDatabase.LoadAssetAtPath<Sprite>(WoodDir + "Icon_AudioSfx.png"),
                juiceCfg = AssetDatabase.LoadAssetAtPath<UIButtonJuiceConfig>(DataDir + "UIButtonJuiceConfig.asset")
            };

            string[] mixerGuids = AssetDatabase.FindAssets("t:AudioMixer");
            if (mixerGuids != null && mixerGuids.Length > 0)
                a.mainMixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AssetDatabase.GUIDToAssetPath(mixerGuids[0]));

            if (a.fontTitleBold == null) a.fontTitleBold = a.fontTitle;
            if (a.fontBodyBold == null) a.fontBodyBold = a.fontTitleBold;
            return a;
        }

        // =========================================================================
        // 1. MENU SCENE: ADD [ PC | MOBILE ] ROW IN OptionsMenu -> Section_Display
        // =========================================================================
        private static void UpgradeMenuSceneOptions(AssetsPack a)
        {
            if (!File.Exists(MenuScenePath)) return;

            Scene menuScene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            Transform optMenu = FindTransformInScene(menuScene, "OptionsMenu");
            if (optMenu == null)
            {
                Debug.LogWarning("[ControlModeSettingsUIBuilder] Không tìm thấy OptionsMenu trong MenuScene.");
                return;
            }

            Transform card = optMenu.Find("CartoonModalCard");
            if (card == null) return;

            // Expand card slightly from 676 -> 748 to comfortably house 3 display rows
            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.sizeDelta = new Vector2(840f, 748f);

            // Shift Audio section & its 4 rows cleanly to absolute top coordinates (idempotent!)
            Transform secAudio = card.Find("Section_Audio");
            if (secAudio != null)
            {
                RectTransform rt = secAudio.GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2(0f, 146f);
                rt.sizeDelta = new Vector2(752f, 306f);
            }

            string[] audioPrefixes = { "MasterRow", "MusicRow", "SfxRow", "UiRow" };
            float[] audioYs = { 218f, 158f, 98f, 38f };
            for (int i = 0; i < audioPrefixes.Length; i++)
            {
                SetY(card.Find(audioPrefixes[i] + "_Label"), audioYs[i]);
                SetY(card.Find(audioPrefixes[i] + "_Slider"), audioYs[i]);
                SetY(card.Find(audioPrefixes[i] + "_Value"), audioYs[i]);
            }

            // Expand Section_Display to hold Quality (-98), Fullscreen (-158), and ControlMode (-218)
            Transform secDisp = card.Find("Section_Display");
            if (secDisp != null)
            {
                RectTransform sdRt = secDisp.GetComponent<RectTransform>();
                sdRt.anchoredPosition = new Vector2(0f, -142f);
                sdRt.sizeDelta = new Vector2(752f, 228f);

                Transform rq = secDisp.Find("RowStrip_Quality");
                if (rq != null) rq.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 44f);
                Transform rf = secDisp.Find("RowStrip_Fullscreen");
                if (rf != null) rf.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -16f);

                DestroyChild(secDisp, "RowStrip_ControlMode");
                GameObject rowStrip = CreateUi("RowStrip_ControlMode", secDisp);
                RectTransform rsRt = rowStrip.GetComponent<RectTransform>();
                rsRt.anchorMin = rsRt.anchorMax = new Vector2(0.5f, 0.5f);
                rsRt.anchoredPosition = new Vector2(0f, -76f);
                rsRt.sizeDelta = new Vector2(712f, 52f);
                SetSliced(rowStrip.transform, a.darkInput, 1.6f, Color.white);

                GameObject ic = CreateUi("RowIcon", rowStrip.transform);
                RectTransform icRt = ic.GetComponent<RectTransform>();
                icRt.anchorMin = icRt.anchorMax = new Vector2(0f, 0.5f);
                icRt.pivot = new Vector2(0f, 0.5f);
                icRt.anchoredPosition = new Vector2(14f, 0f);
                icRt.sizeDelta = new Vector2(28f, 28f);
                Image icImg = ic.AddComponent<Image>();
                icImg.sprite = a.icGear;
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;
            }

            SetY(card.Find("QualityLabel"), -98f);
            SetY(card.Find("QualityDropdown"), -98f);
            SetY(card.Find("FullscreenLabel"), -158f);
            SetY(card.Find("FullscreenToggle"), -158f);

            // Add ControlModeLabel + Segmented [ PC | MOBILE ] Switcher cleanly aligned with QualityDropdown!
            DestroyChild(card, "ControlModeLabel");
            DestroyChild(card, "ControlModeSwitcher");

            TMP_Text cmLbl = CreateTmp("ControlModeLabel", card, "Giao diện", a.fontBodyBold, 19f, CreamText, TextAlignmentOptions.MidlineLeft);
            RectTransform cmlRt = cmLbl.rectTransform;
            cmlRt.anchorMin = cmlRt.anchorMax = new Vector2(0.5f, 0.5f);
            cmlRt.anchoredPosition = new Vector2(-190f, -218f);
            cmlRt.sizeDelta = new Vector2(218f, 38f);

            BuildSegmentedSwitcher("ControlModeSwitcher", card, new Vector2(142f, -218f), new Vector2(380f, 40f), a);

            // Keep bottom buttons neatly tucked with generous margin
            Transform resetBtn = card.Find("ResetDefaultsButton");
            if (resetBtn != null) resetBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-150f, 56f);
            Transform backBtn = card.Find("OptionsBackButton");
            if (backBtn != null) backBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(138f, 56f);

            card.Find("MangoCornerBranch")?.SetAsLastSibling();
            card.Find("FloatingHeaderRibbon")?.SetAsLastSibling();

            EditorSceneManager.MarkSceneDirty(menuScene);
            EditorSceneManager.SaveScene(menuScene);
            Debug.Log("[ControlModeSettingsUIBuilder] Added PC/Mobile Switcher to MenuScene OptionsMenu.");
        }

        // =========================================================================
        // 2. OFFLINE CAMPAIGN HUD PREFAB: PAUSE MODAL SWITCHER + MOBILE PREFAB WIRE
        // =========================================================================
        private static void UpgradeOfflineCampaignHudPrefab(AssetsPack a)
        {
            if (!File.Exists(OfflineHudPath)) return;

            GameObject mobilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MobileHudPath);
            GameObject root = PrefabUtility.LoadPrefabContents(OfflineHudPath);
            try
            {
                // Wire MobileControlsHUD.prefab directly onto OfflineCampaignUGUI so ALL 10 Offline levels spawn it!
                OfflineCampaignUGUI ugui = root.GetComponent<OfflineCampaignUGUI>();
                if (ugui != null && mobilePrefab != null)
                {
                    SerializedObject so = new SerializedObject(ugui);
                    so.FindProperty("mobileControlsPrefab").objectReferenceValue = mobilePrefab;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                // Upgrade PauseModal with recessed [ Giao dien: PC | MOBILE ] bar!
                Transform pauseModal = root.transform.Find("SafeAreaRoot/PauseModal");
                if (pauseModal != null)
                {
                    RectTransform pmRt = pauseModal.GetComponent<RectTransform>();
                    pmRt.sizeDelta = new Vector2(580f, 594f);

                    Transform descBox = pauseModal.Find("PauseDescBox");
                    if (descBox != null)
                    {
                        RectTransform rt = descBox.GetComponent<RectTransform>();
                        rt.anchoredPosition = new Vector2(0f, 186f);
                        rt.sizeDelta = new Vector2(490f, 68f);
                    }
                    Transform descTxt = pauseModal.Find("PauseDescText");
                    if (descTxt != null)
                    {
                        RectTransform rt = descTxt.GetComponent<RectTransform>();
                        rt.anchoredPosition = new Vector2(0f, 186f);
                        rt.sizeDelta = new Vector2(460f, 60f);
                    }

                    DestroyChild(pauseModal, "ControlModeRow");
                    GameObject cmRow = CreateUi("ControlModeRow", pauseModal);
                    RectTransform cmRt = cmRow.GetComponent<RectTransform>();
                    cmRt.anchorMin = cmRt.anchorMax = new Vector2(0.5f, 0.5f);
                    cmRt.anchoredPosition = new Vector2(0f, 106f);
                    cmRt.sizeDelta = new Vector2(490f, 60f);
                    SetSliced(cmRow.transform, a.darkInput, 1.6f, Color.white);

                    TMP_Text lbl = CreateTmp("Label", cmRow.transform, "Giao diện:", a.fontTitleBold, 18f, CreamText, TextAlignmentOptions.MidlineLeft);
                    RectTransform lRt = lbl.rectTransform;
                    lRt.anchorMin = lRt.anchorMax = new Vector2(0f, 0.5f);
                    lRt.pivot = new Vector2(0f, 0.5f);
                    lRt.anchoredPosition = new Vector2(18f, 0f);
                    lRt.sizeDelta = new Vector2(140f, 36f);

                    BuildSegmentedSwitcher("ControlModeSwitcher", cmRow.transform, new Vector2(104f, 0f), new Vector2(256f, 40f), a);

                    SetPosSize(pauseModal.Find("ResumeButton"), new Vector2(0f, 24f), new Vector2(380f, 64f));
                    SetPosSize(pauseModal.Find("RestartButton"), new Vector2(0f, -48f), new Vector2(380f, 60f));
                    SetPosSize(pauseModal.Find("LevelSelectButton"), new Vector2(0f, -118f), new Vector2(380f, 60f));
                    SetPosSize(pauseModal.Find("MainMenuButton"), new Vector2(0f, -188f), new Vector2(380f, 60f));

                    pauseModal.Find("MangoCornerBranch")?.SetAsLastSibling();
                    pauseModal.Find("FloatingHeaderRibbon")?.SetAsLastSibling();
                }

                PrefabUtility.SaveAsPrefabAsset(root, OfflineHudPath);
                Debug.Log("[ControlModeSettingsUIBuilder] Upgraded OfflineCampaignHUD.prefab (PauseModal PC/Mobile + wired MobileControlsHUD).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // =========================================================================
        // 3. ONLINE GAMESCENE: COMPACT IN-GAME QUICK SETTINGS (GEAR + MODAL)
        // =========================================================================
        private static void UpgradeGameSceneQuickSettings(AssetsPack a)
        {
            if (!File.Exists(GameScenePath)) return;

            Scene gameScene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            foreach (GameObject r in gameScene.GetRootGameObjects())
            {
                if (r.name == "InGameQuickSettings")
                    UnityEngine.Object.DestroyImmediate(r);
            }

            GameObject root = new GameObject("InGameQuickSettings", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(root, gameScene);

            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 35;

            CanvasScaler cs = root.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            cs.matchWidthOrHeight = 0.5f;

            root.AddComponent<GraphicRaycaster>();
            InGameQuickSettingsUI ctrl = root.AddComponent<InGameQuickSettingsUI>();

            // SafeArea container
            GameObject safeGo = CreateUi("SafeAreaRoot", root.transform);
            Stretch(safeGo);
            safeGo.AddComponent<SafeAreaFitter>();

            // Compact circular Gear button tucked neatly to the left of top-right GardenInfo / Inventory!
            GameObject gearGo = CreateUi("QuickSettingsButton", safeGo.transform);
            RectTransform gRt = gearGo.GetComponent<RectTransform>();
            gRt.anchorMin = gRt.anchorMax = new Vector2(1f, 1f);
            gRt.pivot = new Vector2(1f, 1f);
            gRt.anchoredPosition = new Vector2(-390f, -22f);
            gRt.sizeDelta = new Vector2(56f, 56f);
            Image gImg = gearGo.AddComponent<Image>();
            gImg.sprite = a.circleGold;
            gImg.preserveAspect = true;
            gImg.raycastTarget = true;
            Button gearBtn = gearGo.AddComponent<Button>();
            gearBtn.transition = Selectable.Transition.None;
            gearGo.AddComponent<UIButtonJuice>().Configure(a.juiceCfg, UISoundType.Click, UISoundType.Hover);

            GameObject gIc = CreateUi("Icon", gearGo.transform);
            gIc.GetComponent<RectTransform>().sizeDelta = new Vector2(30f, 30f);
            Image gIcImg = gIc.AddComponent<Image>();
            gIcImg.sprite = a.icGear;
            gIcImg.preserveAspect = true;
            gIcImg.raycastTarget = false;

            // Dark Backdrop Scrim
            GameObject backdrop = CreateUi("SettingsBackdrop", root.transform);
            Stretch(backdrop);
            Image bdImg = backdrop.AddComponent<Image>();
            bdImg.color = new Color(0.04f, 0.03f, 0.02f, 0.72f);
            bdImg.raycastTarget = true;
            backdrop.SetActive(false);

            // Compact Dark Orchard Glass Settings Modal
            GameObject modal = CreateUi("SettingsModal", root.transform);
            RectTransform mRt = modal.GetComponent<RectTransform>();
            mRt.anchorMin = mRt.anchorMax = new Vector2(0.5f, 0.5f);
            mRt.sizeDelta = new Vector2(640f, 488f);
            SetSliced(modal.transform, a.darkCard, 1.6f, Color.white);
            modal.AddComponent<UIEnablePopTransition>().Configure(0.22f, 0.90f, 1.4f, new Vector2(0f, -22f), withSound: false);

            // Mango corner branch + Floating Header Ribbon
            GameObject br = CreateUi("MangoCornerBranch", modal.transform);
            RectTransform brRt = br.GetComponent<RectTransform>();
            brRt.anchorMin = brRt.anchorMax = new Vector2(1f, 1f);
            brRt.anchoredPosition = new Vector2(-10f, -10f);
            brRt.sizeDelta = new Vector2(106f, 106f);
            Image brImg = br.AddComponent<Image>();
            brImg.sprite = a.branch;
            brImg.preserveAspect = true;
            brImg.raycastTarget = false;

            GameObject rib = CreateUi("FloatingHeaderRibbon", modal.transform);
            RectTransform rRt = rib.GetComponent<RectTransform>();
            rRt.anchorMin = rRt.anchorMax = new Vector2(0.5f, 1f);
            rRt.anchoredPosition = new Vector2(0f, 4f);
            rRt.sizeDelta = new Vector2(440f, 82f);
            SetSliced(rib.transform, a.ribbon, 1.55f, Color.white);
            TMP_Text rTitle = CreateTmp("Title", rib.transform, "CÀI ĐẶT NHANH", a.fontTitle, 25f, Color.white, TextAlignmentOptions.Center);
            Stretch(rTitle.gameObject, 24f, 14f, -24f, -6f);
            AddShadow(rTitle.gameObject);

            // Row 1: Control Mode Switcher [ PC | MOBILE ]
            GameObject modeRow = CreateUi("ControlModeRow", modal.transform);
            RectTransform mrRt = modeRow.GetComponent<RectTransform>();
            mrRt.anchoredPosition = new Vector2(0f, 134f);
            mrRt.sizeDelta = new Vector2(564f, 64f);
            SetSliced(modeRow.transform, a.darkInput, 1.6f, Color.white);
            TMP_Text modeLbl = CreateTmp("Label", modeRow.transform, "Giao diện:", a.fontTitleBold, 19f, CreamText, TextAlignmentOptions.MidlineLeft);
            RectTransform mlRt = modeLbl.rectTransform;
            mlRt.anchorMin = mlRt.anchorMax = new Vector2(0f, 0.5f);
            mlRt.pivot = new Vector2(0f, 0.5f);
            mlRt.anchoredPosition = new Vector2(20f, 0f);
            mlRt.sizeDelta = new Vector2(150f, 36f);
            BuildSegmentedSwitcher("ControlModeSwitcher", modeRow.transform, new Vector2(102f, 0f), new Vector2(320f, 42f), a);

            // Rows 2-4: Quick Audio Sliders (Master / Music / SFX)
            Slider masterSld = CreateQuickSliderRow("MasterRow", modal.transform, 52f, a.icAudioMaster, "Âm lượng tổng", a, out TMP_Text masterVal);
            Slider musicSld = CreateQuickSliderRow("MusicRow", modal.transform, -14f, a.icAudioMusic, "Nhạc nền", a, out TMP_Text musicVal);
            Slider sfxSld = CreateQuickSliderRow("SfxRow", modal.transform, -80f, a.icAudioSfx, "Hiệu ứng SFX", a, out TMP_Text sfxVal);

            // Hint text
            TMP_Text hintTxt = CreateTmp("ShortcutHint", modal.transform, "Phím tắt: [F1] Mở/Đóng cài đặt nhanh", a.fontBodyBold, 13.5f, new Color(0.84f, 0.78f, 0.68f, 0.9f), TextAlignmentOptions.Center);
            RectTransform hRt = hintTxt.rectTransform;
            hRt.anchoredPosition = new Vector2(0f, -132f);
            hRt.sizeDelta = new Vector2(520f, 24f);

            // Bottom Green Resume Button
            GameObject resGo = CreateUi("ResumeButton", modal.transform);
            RectTransform resRt = resGo.GetComponent<RectTransform>();
            resRt.anchorMin = resRt.anchorMax = new Vector2(0.5f, 0f);
            resRt.anchoredPosition = new Vector2(0f, 54f);
            resRt.sizeDelta = new Vector2(280f, 62f);
            SetSliced(resGo.transform, a.btnGreen, 1.9f, Color.white);
            resGo.GetComponent<Image>().raycastTarget = true;
            Button resBtn = resGo.AddComponent<Button>();
            resBtn.transition = Selectable.Transition.None;
            resGo.AddComponent<UIButtonJuice>().Configure(a.juiceCfg, UISoundType.Confirm, UISoundType.Hover);
            TMP_Text resLbl = CreateTmp("Text (TMP)", resGo.transform, "TIẾP TỤC", a.fontTitle, 21f, Color.white, TextAlignmentOptions.Center);
            Stretch(resLbl.gameObject);
            AddShadow(resLbl.gameObject);

            modal.SetActive(false);

            ctrl.Configure(gearBtn, backdrop, modal, resBtn, masterSld, masterVal, musicSld, musicVal, sfxSld, sfxVal, a.mainMixer);

            EditorSceneManager.MarkSceneDirty(gameScene);
            EditorSceneManager.SaveScene(gameScene);
            Debug.Log("[ControlModeSettingsUIBuilder] Added InGameQuickSettings (Gear + PC/Mobile Switcher + Audio) to GameScene.unity.");
        }

        // =========================================================================
        // SHARED WIDGET BUILDERS
        // =========================================================================
        private static UIControlModeSwitcher BuildSegmentedSwitcher(
            string name, Transform parent, Vector2 anchoredPos, Vector2 size, AssetsPack a)
        {
            GameObject root = CreateUi(name, parent);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            SetSliced(root.transform, a.darkTile, 2.0f, new Color(0.85f, 0.82f, 0.78f, 0.96f));

            float halfW = (size.x - 10f) * 0.5f;
            float btnH = size.y - 8f;

            Button pcBtn = CreateSegmentButton("Btn_PC", root.transform, new Vector2(-(halfW * 0.5f + 2f), 0f), new Vector2(halfW, btnH), "PC", a, out Image pcBg, out TMP_Text pcTxt);
            Button mobBtn = CreateSegmentButton("Btn_Mobile", root.transform, new Vector2(+(halfW * 0.5f + 2f), 0f), new Vector2(halfW, btnH), "MOBILE", a, out Image mobBg, out TMP_Text mobTxt);

            UIControlModeSwitcher sw = root.AddComponent<UIControlModeSwitcher>();
            sw.Configure(pcBtn, mobBtn, pcBg, mobBg, pcTxt, mobTxt);
            return sw;
        }

        private static Button CreateSegmentButton(
            string name, Transform parent, Vector2 pos, Vector2 size, string label, AssetsPack a,
            out Image bgImg, out TMP_Text txt)
        {
            GameObject go = CreateUi(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            SetSliced(go.transform, a.barFill, 2.0f, Color.white);
            bgImg = go.GetComponent<Image>();
            bgImg.raycastTarget = true;

            Button btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            go.AddComponent<UIButtonJuice>().Configure(a.juiceCfg, UISoundType.Click, UISoundType.Hover);

            txt = CreateTmp("Label", go.transform, label, a.fontTitle, 16.5f, Color.white, TextAlignmentOptions.Center);
            Stretch(txt.gameObject);
            AddShadow(txt.gameObject);
            return btn;
        }

        private static Slider CreateQuickSliderRow(
            string name, Transform parent, float yPos, Sprite iconSp, string labelText, AssetsPack a, out TMP_Text valueTmp)
        {
            GameObject row = CreateUi(name, parent);
            RectTransform rt = row.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(0f, yPos);
            rt.sizeDelta = new Vector2(564f, 54f);
            SetSliced(row.transform, a.darkInput, 1.6f, Color.white);

            GameObject ic = CreateUi("Icon", row.transform);
            RectTransform iRt = ic.GetComponent<RectTransform>();
            iRt.anchorMin = iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.pivot = new Vector2(0f, 0.5f);
            iRt.anchoredPosition = new Vector2(16f, 0f);
            iRt.sizeDelta = new Vector2(26f, 26f);
            Image iImg = ic.AddComponent<Image>();
            iImg.sprite = iconSp;
            iImg.preserveAspect = true;
            iImg.raycastTarget = false;

            TMP_Text lbl = CreateTmp("Label", row.transform, labelText, a.fontBodyBold, 16.5f, CreamText, TextAlignmentOptions.MidlineLeft);
            RectTransform lRt = lbl.rectTransform;
            lRt.anchorMin = lRt.anchorMax = new Vector2(0f, 0.5f);
            lRt.pivot = new Vector2(0f, 0.5f);
            lRt.anchoredPosition = new Vector2(52f, 0f);
            lRt.sizeDelta = new Vector2(158f, 32f);

            // Slider
            GameObject sGo = CreateUi("Slider", row.transform);
            RectTransform sRt = sGo.GetComponent<RectTransform>();
            sRt.anchorMin = sRt.anchorMax = new Vector2(0.5f, 0.5f);
            sRt.anchoredPosition = new Vector2(58f, 0f);
            sRt.sizeDelta = new Vector2(250f, 22f);

            GameObject bg = CreateUi("Background", sGo.transform);
            Stretch(bg);
            SetSliced(bg.transform, a.sliderTrack, 1.8f, Color.white);

            GameObject fa = CreateUi("Fill Area", sGo.transform);
            Stretch(fa, 4f, 4f, -4f, -4f);
            GameObject fl = CreateUi("Fill", fa.transform);
            Stretch(fl);
            SetSliced(fl.transform, a.barFill, 1.6f, GoldText);

            GameObject hsa = CreateUi("Handle Slide Area", sGo.transform);
            Stretch(hsa, 10f, 0f, -10f, 0f);
            GameObject hnd = CreateUi("Handle", hsa.transform);
            RectTransform hRt = hnd.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(28f, 28f);
            Image hImg = hnd.AddComponent<Image>();
            hImg.sprite = a.sliderKnob;
            hImg.preserveAspect = true;

            Slider sld = sGo.AddComponent<Slider>();
            sld.fillRect = fl.GetComponent<RectTransform>();
            sld.handleRect = hRt;
            sld.targetGraphic = hImg;
            sld.minValue = 0f;
            sld.maxValue = 1f;
            sld.value = 0.85f;

            valueTmp = CreateTmp("Value", row.transform, "85%", a.fontTitle, 16.5f, GoldText, TextAlignmentOptions.MidlineRight);
            RectTransform vRt = valueTmp.rectTransform;
            vRt.anchorMin = vRt.anchorMax = new Vector2(1f, 0.5f);
            vRt.pivot = new Vector2(1f, 0.5f);
            vRt.anchoredPosition = new Vector2(-18f, 0f);
            vRt.sizeDelta = new Vector2(68f, 32f);

            return sld;
        }

        private static Transform FindTransformInScene(Scene scene, string name)
        {
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                Transform found = FindDeep(r.transform, name);
                if (found != null) return found;
            }
            return null;
        }

        private static Transform FindDeep(Transform tr, string name)
        {
            if (tr.name == name) return tr;
            for (int i = 0; i < tr.childCount; i++)
            {
                Transform f = FindDeep(tr.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        private static void SetY(Transform tr, float y)
        {
            if (tr == null) return;
            RectTransform rt = tr.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y);
        }

        private static void SetPosSize(Transform tr, Vector2 pos, Vector2 size)
        {
            if (tr == null) return;
            RectTransform rt = tr.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void DestroyChild(Transform parent, string name)
        {
            Transform ch = parent.Find(name);
            if (ch != null) UnityEngine.Object.DestroyImmediate(ch.gameObject);
        }

        private static GameObject CreateUi(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(GameObject go, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(r, t);
        }

        private static void SetSliced(Transform tr, Sprite sp, float ppu, Color col)
        {
            Image img = tr.GetComponent<Image>() ?? tr.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppu;
            img.color = col;
            img.raycastTarget = false;
        }

        private static TMP_Text CreateTmp(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
        {
            GameObject go = CreateUi(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.margin = Vector4.zero;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void AddShadow(GameObject go)
        {
            Shadow sh = go.GetComponent<Shadow>() ?? go.AddComponent<Shadow>();
            sh.effectColor = new Color(0.12f, 0.05f, 0.01f, 0.94f);
            sh.effectDistance = new Vector2(0f, -2f);
        }
    }
}
#endif
