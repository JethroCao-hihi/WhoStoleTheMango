#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using MangoHeist.UI;
using OfflineCampaign;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MangoHeist.EditorTools
{
    public static class ProMainMenuBuilder
    {
        private const string TARGET_SCENE = "Assets/Scenes/phan MInh/MenuScene.unity";
        private const string SPRITE_DIR = "Assets/_Project/Resources/UI_Cartoon/";
        private const string AUDIO_DIR = "Assets/_Project/Audio/";
        private const string UI_SFX_DIR = "Assets/_Project/Audio/UI/";
        private const string DATA_DIR = "Assets/_Project/Data/UI/";

        private static readonly Color BrownText = new Color(0.27f, 0.15f, 0.06f, 1f);
        private static readonly Color SubBrownText = new Color(0.42f, 0.25f, 0.12f, 1f);
        private static readonly Color TitleOrange = new Color(0.76f, 0.34f, 0.04f, 1f);
        private static readonly Color WhiteText = Color.white;

        [MenuItem("Tools/Cartoon UI/Build Pro Main Menu")]
        public static void BuildProMainMenu()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // 1. Create / load AudioMixer & ScriptableObject assets
            AudioMixer mainMixer = EnsureMainAudioMixer(out AudioMixerGroup uiGroup);
            UIButtonJuiceConfig juiceConfig = EnsureAsset<UIButtonJuiceConfig>(DATA_DIR + "UIButtonJuiceConfig.asset");
            UIPanelTransitionConfig transitionConfig = EnsureAsset<UIPanelTransitionConfig>(DATA_DIR + "UIPanelTransitionConfig.asset");
            UIAudioLibrary audioLibrary = EnsureUIAudioLibrary(DATA_DIR + "UIAudioLibrary.asset", uiGroup);

            // 2. Open MenuScene
            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != TARGET_SCENE)
                scene = EditorSceneManager.OpenScene(TARGET_SCENE, OpenSceneMode.Single);

            // Load Cartoon sprites
            Sprite spPanel = AssetDatabase.LoadAssetAtPath<Sprite>(SPRITE_DIR + "UI_Cartoon_Panel.png");
            Sprite spGreen = AssetDatabase.LoadAssetAtPath<Sprite>(SPRITE_DIR + "UI_Cartoon_Btn_Green.png");
            Sprite spYellow = AssetDatabase.LoadAssetAtPath<Sprite>(SPRITE_DIR + "UI_Cartoon_Btn_Yellow.png");
            Sprite spBlue = AssetDatabase.LoadAssetAtPath<Sprite>(SPRITE_DIR + "UI_Cartoon_Btn_Blue.png");
            Sprite spCoral = AssetDatabase.LoadAssetAtPath<Sprite>(SPRITE_DIR + "UI_Cartoon_Btn_Coral.png");
            Sprite spSlot = AssetDatabase.LoadAssetAtPath<Sprite>(SPRITE_DIR + "UI_Cartoon_Slot.png");

            MenuPanelController controller = UnityEngine.Object.FindAnyObjectByType<MenuPanelController>();
            if (controller == null)
            {
                Debug.LogError("[ProMainMenuBuilder] MenuPanelController not found in MenuScene!");
                return;
            }

            // 3. Ensure UIAudioPlayer on MenuControler
            UIAudioPlayer audioPlayer = controller.GetComponent<UIAudioPlayer>();
            if (audioPlayer == null)
                audioPlayer = controller.gameObject.AddComponent<UIAudioPlayer>();
            SerializedObject audioPlayerSo = new SerializedObject(audioPlayer);
            audioPlayerSo.FindProperty("audioLibrary").objectReferenceValue = audioLibrary;
            audioPlayerSo.FindProperty("fallbackMixerGroup").objectReferenceValue = uiGroup;
            audioPlayerSo.ApplyModifiedPropertiesWithoutUndo();

            // 4. Configure Menu & Panel Canvases with CanvasScaler (1920x1080, Match=0.5) & SafeAreaFitter
            GameObject menuCanvasGo = GameObject.Find("Menu");
            GameObject panelCanvasGo = GameObject.Find("Panel");
            SetupCanvasScaler(menuCanvasGo, 10);
            SetupCanvasScaler(panelCanvasGo, 20);

            Transform menuSafeArea = EnsureSafeAreaRoot(menuCanvasGo.transform);
            CanvasGroup modalBackdrop = EnsureModalBackdrop(panelCanvasGo.transform);
            Transform panelSafeArea = EnsureSafeAreaRoot(panelCanvasGo.transform);
            panelSafeArea.SetAsLastSibling();

            // 5. Reparent & Polish MainMenuPanel inside Menu/SafeAreaRoot
            GameObject mainMenuPanel = FindInScene("MainMenuPanel", menuCanvasGo.transform);
            if (mainMenuPanel != null && mainMenuPanel.transform.parent != menuSafeArea)
                mainMenuPanel.transform.SetParent(menuSafeArea, false);

            GameObject mainDefaultBtn = PolishMainMenuPanel(
                mainMenuPanel, controller, spBlue, spSlot, juiceConfig, transitionConfig);

            // 6. Reparent all existing popups into Panel/SafeAreaRoot & build/upgrade each
            GameObject hostPanel = ReparentTo(FindInScene("HostGameMenu", panelCanvasGo.transform), panelSafeArea);
            GameObject joinPanel = ReparentTo(FindInScene("JoinLobbyMenu", panelCanvasGo.transform), panelSafeArea);
            GameObject offlinePanel = ReparentTo(FindInScene("PlayOfflineMenu", panelCanvasGo.transform), panelSafeArea);
            GameObject howToPanel = ReparentTo(FindInScene("HowToPlayMenu", panelCanvasGo.transform), panelSafeArea);
            GameObject optionsPanel = ReparentTo(FindInScene("OptionsMenu", panelCanvasGo.transform), panelSafeArea);
            GameObject quitPanel = ReparentTo(FindInScene("QuitPanel", panelCanvasGo.transform), panelSafeArea);
            GameObject creditsPanel = EnsureChildObject(panelSafeArea, "CreditsMenu");

            // Strip per-panel opaque backdrop (ModalBackdrop now handles smooth fade globally)
            StripPerPanelBackdrop(hostPanel);
            StripPerPanelBackdrop(joinPanel);
            StripPerPanelBackdrop(offlinePanel);
            StripPerPanelBackdrop(howToPanel);
            StripPerPanelBackdrop(optionsPanel);
            StripPerPanelBackdrop(quitPanel);

            // Upgrade Offline Panel (replace IMGUI OfflineMenuLauncher with UGUI Cartoon 10-level grid)
            Button offlineBackBtn = BuildOfflineUGUI(
                offlinePanel, controller, spPanel, spSlot, spGreen, spYellow, spCoral, juiceConfig, transitionConfig);

            // Upgrade Options Panel (4 AudioMixer dB sliders + Quality + Fullscreen)
            BuildProOptionsPanel(
                optionsPanel, controller, mainMixer, spPanel, spSlot, spBlue, spCoral, juiceConfig, transitionConfig);

            // Build Credits Panel
            BuildCreditsPanel(
                creditsPanel, controller, spPanel, spSlot, spCoral, juiceConfig, transitionConfig);

            // Configure UIPanelTransition + UIButtonJuice on remaining panels
            ConfigureModalPanel(hostPanel, transitionConfig, juiceConfig, "CreateRoomButton");
            ConfigureModalPanel(joinPanel, transitionConfig, juiceConfig, "JoinRoomButton");
            ConfigureModalPanel(howToPanel, transitionConfig, juiceConfig, "ThiefTabButton");
            ConfigureModalPanel(quitPanel, transitionConfig, juiceConfig, "CancelQuitButton");

            // Tag Confirm / Back sounds across all buttons in MenuScene
            ApplyButtonJuiceConfigs(menuCanvasGo.transform, juiceConfig);
            ApplyButtonJuiceConfigs(panelCanvasGo.transform, juiceConfig);

            // 7. Wire MenuPanelController fields cleanly
            SerializedObject ctrlSo = new SerializedObject(controller);
            ctrlSo.Update();
            ctrlSo.FindProperty("transitionConfig").objectReferenceValue = transitionConfig;
            ctrlSo.FindProperty("modalBackdrop").objectReferenceValue = modalBackdrop;
            ctrlSo.FindProperty("mainPanel").objectReferenceValue = mainMenuPanel;
            ctrlSo.FindProperty("hostGamePanel").objectReferenceValue = hostPanel;
            ctrlSo.FindProperty("joinLobbyPanel").objectReferenceValue = joinPanel;
            ctrlSo.FindProperty("playOfflinePanel").objectReferenceValue = offlinePanel;
            ctrlSo.FindProperty("howToPlayPanel").objectReferenceValue = howToPanel;
            ctrlSo.FindProperty("optionsPanel").objectReferenceValue = optionsPanel;
            ctrlSo.FindProperty("creditsPanel").objectReferenceValue = creditsPanel;
            ctrlSo.FindProperty("quitConfirmPanel").objectReferenceValue = quitPanel;
            ctrlSo.FindProperty("mainDefaultSelected").objectReferenceValue = mainDefaultBtn;
            if (offlineBackBtn != null)
                ctrlSo.FindProperty("offlineBackToMenuButton").objectReferenceValue = offlineBackBtn;
            ctrlSo.ApplyModifiedPropertiesWithoutUndo();

            // Set clean initial edit-mode visibility (Main visible, modals hidden)
            if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
            SetInactive(hostPanel);
            SetInactive(joinPanel);
            SetInactive(offlinePanel);
            SetInactive(howToPanel);
            SetInactive(optionsPanel);
            SetInactive(creditsPanel);
            SetInactive(quitPanel);
            if (modalBackdrop != null) modalBackdrop.gameObject.SetActive(false);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log("[ProMainMenuBuilder] Built Pro Main Menu, AudioMixer, SO Configs, SafeArea, Offline UGUI & Credits successfully!");
        }

        // =========================================================================
        // ASSETS: AUDIO MIXER & SCRIPTABLE OBJECTS
        // =========================================================================

        private static AudioMixer EnsureMainAudioMixer(out AudioMixerGroup uiGroup)
        {
            EnsureFolder("Assets/_Project");
            EnsureFolder("Assets/_Project/Audio");
            string mixerPath = AUDIO_DIR + "MainAudioMixer.mixer";

            AudioMixer existing = AssetDatabase.LoadAssetAtPath<AudioMixer>(mixerPath);
            if (existing != null)
            {
                AudioMixerGroup[] groups = existing.FindMatchingGroups("UI");
                uiGroup = (groups != null && groups.Length > 0) ? groups[0] : null;
                if (uiGroup != null)
                    return existing;
            }

            // Create genuine AudioMixer asset via UnityEditor.Audio.AudioMixerController
            Type controllerType = Type.GetType("UnityEditor.Audio.AudioMixerController, UnityEditor");
            if (controllerType == null)
            {
                Debug.LogWarning("[ProMainMenuBuilder] AudioMixerController type not found; skipping mixer creation.");
                uiGroup = null;
                return existing;
            }

            MethodInfo createMethod = controllerType.GetMethod(
                "CreateMixerControllerAtPath",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

            object mixerCtrl = createMethod != null
                ? createMethod.Invoke(null, new object[] { mixerPath })
                : null;

            if (mixerCtrl == null)
            {
                Debug.LogWarning("[ProMainMenuBuilder] Could not create AudioMixerController at " + mixerPath);
                uiGroup = null;
                return existing;
            }

            PropertyInfo masterProp = controllerType.GetProperty("masterGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            object masterGroup = masterProp?.GetValue(mixerCtrl);

            MethodInfo createGroupMethod = controllerType.GetMethod("CreateNewGroup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo addChildMethod = controllerType.GetMethod("AddChildToParent", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            MethodInfo addToCurrentView = controllerType.GetMethod("AddGroupToCurrentView", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            object musicGroupObj = CreateChildGroup(mixerCtrl, masterGroup, "Music", createGroupMethod, addChildMethod, addToCurrentView);
            object sfxGroupObj = CreateChildGroup(mixerCtrl, masterGroup, "SFX", createGroupMethod, addChildMethod, addToCurrentView);
            object uiGroupObj = CreateChildGroup(mixerCtrl, masterGroup, "UI", createGroupMethod, addChildMethod, addToCurrentView);

            ExposeGroupVolume(mixerCtrl, controllerType, masterGroup, OptionsMenuController.MixerParamMaster);
            ExposeGroupVolume(mixerCtrl, controllerType, musicGroupObj, OptionsMenuController.MixerParamMusic);
            ExposeGroupVolume(mixerCtrl, controllerType, sfxGroupObj, OptionsMenuController.MixerParamSfx);
            ExposeGroupVolume(mixerCtrl, controllerType, uiGroupObj, OptionsMenuController.MixerParamUi);

            EditorUtility.SetDirty((UnityEngine.Object)mixerCtrl);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(mixerPath, ImportAssetOptions.ForceUpdate);

            AudioMixer createdMixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(mixerPath);
            AudioMixerGroup[] foundUi = createdMixer != null ? createdMixer.FindMatchingGroups("UI") : null;
            uiGroup = (foundUi != null && foundUi.Length > 0) ? foundUi[0] : null;
            return createdMixer;
        }

        private static object CreateChildGroup(
            object mixerCtrl, object parentGroup, string name,
            MethodInfo createGroupMethod, MethodInfo addChildMethod, MethodInfo addToCurrentView)
        {
            if (createGroupMethod == null || addChildMethod == null || parentGroup == null)
                return null;

            object group = createGroupMethod.Invoke(mixerCtrl, new object[] { name, false });
            if (group != null)
            {
                addChildMethod.Invoke(mixerCtrl, new object[] { group, parentGroup });
                try { addToCurrentView?.Invoke(mixerCtrl, new object[] { group }); } catch { }
            }
            return group;
        }

        private static void ExposeGroupVolume(object mixerCtrl, Type controllerType, object groupObj, string exposedName)
        {
            if (groupObj == null) return;
            try
            {
                Type groupType = groupObj.GetType();
                MethodInfo getGuidMethod = groupType.GetMethod("GetGUIDForVolume", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (getGuidMethod == null) return;

                object volumeGuid = getGuidMethod.Invoke(groupObj, null);
                Type exposedType = Type.GetType("UnityEditor.Audio.ExposedAudioParameter, UnityEditor");
                if (exposedType == null) return;

                object exposedParam = Activator.CreateInstance(exposedType);
                exposedType.GetField("guid", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(exposedParam, volumeGuid);
                exposedType.GetField("name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(exposedParam, exposedName);

                PropertyInfo exposedListProp = controllerType.GetProperty("exposedParameters", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (exposedListProp == null) return;

                Array currentArr = exposedListProp.GetValue(mixerCtrl) as Array;
                int len = currentArr != null ? currentArr.Length : 0;
                Array newArr = Array.CreateInstance(exposedType, len + 1);
                if (currentArr != null)
                    Array.Copy(currentArr, newArr, len);
                newArr.SetValue(exposedParam, len);
                exposedListProp.SetValue(mixerCtrl, newArr);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[ProMainMenuBuilder] Could not expose mixer param '{exposedName}': {ex.Message}");
            }
        }

        private static T EnsureAsset<T>(string assetPath) where T : ScriptableObject
        {
            EnsureFolder("Assets/_Project");
            EnsureFolder("Assets/_Project/Data");
            EnsureFolder("Assets/_Project/Data/UI");

            T asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, assetPath);
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssets();
            }
            return asset;
        }

        private static UIAudioLibrary EnsureUIAudioLibrary(string assetPath, AudioMixerGroup uiGroup)
        {
            UIAudioLibrary lib = EnsureAsset<UIAudioLibrary>(assetPath);
            lib.uiMixerGroup = uiGroup;
            lib.hoverClips = LoadClipArray(UI_SFX_DIR + "ui_hover.wav");
            lib.clickClips = LoadClipArray(UI_SFX_DIR + "ui_click.wav");
            lib.confirmClips = LoadClipArray(UI_SFX_DIR + "ui_confirm.wav");
            lib.backClips = LoadClipArray(UI_SFX_DIR + "ui_back.wav");
            lib.popupOpenClips = LoadClipArray(UI_SFX_DIR + "ui_popup_open.wav");
            lib.popupCloseClips = LoadClipArray(UI_SFX_DIR + "ui_popup_close.wav");
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            return lib;
        }

        private static AudioClip[] LoadClipArray(string path)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            return clip != null ? new[] { clip } : Array.Empty<AudioClip>();
        }

        // =========================================================================
        // MAIN MENU POLISH (SAFE AREA, CREDITS CORNER BUTTON, VERSION BADGE)
        // =========================================================================

        private static GameObject PolishMainMenuPanel(
            GameObject mainMenuPanel,
            MenuPanelController controller,
            Sprite spBlue,
            Sprite spSlot,
            UIButtonJuiceConfig juiceConfig,
            UIPanelTransitionConfig transitionConfig)
        {
            if (mainMenuPanel == null) return null;

            RectTransform rtMain = EnsureRectTransform(mainMenuPanel);
            rtMain.anchorMin = Vector2.zero;
            rtMain.anchorMax = Vector2.one;
            rtMain.offsetMin = Vector2.zero;
            rtMain.offsetMax = Vector2.zero;

            CanvasGroup cg = EnsureComponent<CanvasGroup>(mainMenuPanel);
            cg.alpha = 1f;
            cg.interactable = true;
            cg.blocksRaycasts = true;

            GameObject createBtn = FindChild(mainMenuPanel.transform, "HostGame");
            if (createBtn == null) createBtn = FindChild(mainMenuPanel.transform, "HostGameButton");
            UIPanelTransition tr = EnsureComponent<UIPanelTransition>(mainMenuPanel);
            tr.Configure(transitionConfig, createBtn, withPopupSounds: false);

            // Bottom-right utility corner: Credits button + Version Badge
            GameObject cornerBar = EnsureChildObject(mainMenuPanel.transform, "BottomRightUtility");
            RectTransform rtCorner = EnsureRectTransform(cornerBar);
            rtCorner.anchorMin = new Vector2(1f, 0f);
            rtCorner.anchorMax = new Vector2(1f, 0f);
            rtCorner.pivot = new Vector2(1f, 0f);
            rtCorner.anchoredPosition = new Vector2(-36f, 28f);
            rtCorner.sizeDelta = new Vector2(260f, 108f);

            GameObject creditsBtnGo = EnsureChildObject(cornerBar.transform, "CreditsButton");
            RectTransform rtCred = EnsureRectTransform(creditsBtnGo);
            rtCred.anchorMin = new Vector2(1f, 1f);
            rtCred.anchorMax = new Vector2(1f, 1f);
            rtCred.pivot = new Vector2(1f, 1f);
            rtCred.anchoredPosition = Vector2.zero;
            rtCred.sizeDelta = new Vector2(210f, 58f);
            Button creditsBtn = StyleCartoonButton(creditsBtnGo, "CREDITS", spBlue, 20, WhiteText, true, juiceConfig, UISoundType.Click);
            ClearAndAddPersistentListener(creditsBtn, controller.OpenCreditsPanel);

            GameObject versionBadge = EnsureChildImage(cornerBar.transform, "VersionBadge", spSlot, new Vector2(0f, 0f), new Vector2(240f, 48f));
            RectTransform rtVer = EnsureRectTransform(versionBadge);
            rtVer.anchorMin = new Vector2(1f, 0f);
            rtVer.anchorMax = new Vector2(1f, 0f);
            rtVer.pivot = new Vector2(1f, 0f);
            rtVer.anchoredPosition = Vector2.zero;
            rtVer.sizeDelta = new Vector2(240f, 48f);
            Image verImg = versionBadge.GetComponent<Image>();
            verImg.pixelsPerUnitMultiplier = 3.8f;
            verImg.color = new Color(1f, 0.96f, 0.88f, 0.96f);

            GameObject verTextGo = EnsureChildObject(versionBadge.transform, "VersionText");
            RectTransform rtVerText = EnsureRectTransform(verTextGo);
            rtVerText.anchorMin = Vector2.zero;
            rtVerText.anchorMax = Vector2.one;
            rtVerText.offsetMin = new Vector2(10f, 2f);
            rtVerText.offsetMax = new Vector2(-10f, -2f);
            ConfigureTMP(verTextGo, "v1.0 • Mango Orchard", 16, SubBrownText, TextAlignmentOptions.Center, false);

            return createBtn;
        }

        // =========================================================================
        // OFFLINE CAMPAIGN UGUI (10-LEVEL CARTOON GRID)
        // =========================================================================

        private static Button BuildOfflineUGUI(
            GameObject panel,
            MenuPanelController controller,
            Sprite spPanel,
            Sprite spSlot,
            Sprite spGreen,
            Sprite spYellow,
            Sprite spCoral,
            UIButtonJuiceConfig juiceConfig,
            UIPanelTransitionConfig transitionConfig)
        {
            if (panel == null) return null;

            // Remove legacy IMGUI OfflineMenuLauncher so it no longer draws over UGUI!
            OfflineMenuLauncher legacyLauncher = panel.GetComponent<OfflineMenuLauncher>();
            if (legacyLauncher != null)
                UnityEngine.Object.DestroyImmediate(legacyLauncher);

            // Clear old children cleanly
            for (int i = panel.transform.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(panel.transform.GetChild(i).gameObject);

            StretchFull(panel);
            GameObject card = CreateModalCard(panel.transform, spPanel, new Vector2(1240f, 760f), "CHIẾN DỊCH OFFLINE — 10 MÀN");

            // Progress summary subtitle
            GameObject summaryGo = EnsureChildObject(card.transform, "ProgressSummaryText");
            TMP_Text summaryText = ConfigureLabel(
                summaryGo,
                "Tiến độ: Đã mở 1/10 màn chơi",
                20, SubBrownText, TextAlignmentOptions.Center,
                new Vector2(0f, 280f), new Vector2(1140f, 38f));

            // Grid container (2 rows x 5 columns)
            GameObject gridGo = EnsureChildObject(card.transform, "LevelsGrid");
            RectTransform rtGrid = EnsureRectTransform(gridGo);
            rtGrid.anchorMin = rtGrid.anchorMax = rtGrid.pivot = new Vector2(0.5f, 0.5f);
            rtGrid.anchoredPosition = new Vector2(0f, 15f);
            rtGrid.sizeDelta = new Vector2(1150f, 460f);

            GridLayoutGroup grid = EnsureComponent<GridLayoutGroup>(gridGo);
            grid.cellSize = new Vector2(216f, 218f);
            grid.spacing = new Vector2(16f, 18f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.childAlignment = TextAnchor.MiddleCenter;

            OfflineCampaignPanelUI offlineUi = EnsureComponent<OfflineCampaignPanelUI>(panel);
            var levelCards = new OfflineCampaignPanelUI.LevelCardView[10];
            OfflineLevelConfig[] defaults = OfflineLevelConfig.CreateDefault10Levels();

            for (int i = 0; i < 10; i++)
            {
                OfflineLevelConfig cfg = defaults[i];
                GameObject slotGo = EnsureChildImage(gridGo.transform, $"LevelCard_{i + 1:00}", spSlot, Vector2.zero, new Vector2(216f, 218f));
                Image slotBg = slotGo.GetComponent<Image>();

                TMP_Text headerTxt = EnsureChildText(slotGo.transform, "HeaderText", $"<b>MÀN {cfg.levelNumber}</b>", 20, TitleOrange, TextAlignmentOptions.Center, new Vector2(0f, 78f), new Vector2(194f, 28f));
                TMP_Text nameTxt = EnsureChildText(slotGo.transform, "NameText", cfg.levelName, 16, BrownText, TextAlignmentOptions.Center, new Vector2(0f, 44f), new Vector2(194f, 40f));
                TMP_Text infoTxt = EnsureChildText(slotGo.transform, "InfoText", $"Xoài: {cfg.targetMangoes} | {Mathf.RoundToInt(cfg.timeLimitSeconds)}s\nTháp: {cfg.activeWatchtowers} | Chó: {cfg.roamingDogCount}", 14, SubBrownText, TextAlignmentOptions.Center, new Vector2(0f, -8f), new Vector2(194f, 52f));

                GameObject playBtnGo = EnsureChildObject(slotGo.transform, "PlayLevelButton");
                RectTransform rtPlay = EnsureRectTransform(playBtnGo);
                rtPlay.anchorMin = rtPlay.anchorMax = rtPlay.pivot = new Vector2(0.5f, 0f);
                rtPlay.anchoredPosition = new Vector2(0f, 34f);
                rtPlay.sizeDelta = new Vector2(164f, 48f);

                Button playBtn = StyleCartoonButton(playBtnGo, "CHƠI", spGreen, 18, WhiteText, true, juiceConfig, UISoundType.Confirm);
                TMP_Text btnLabel = playBtnGo.GetComponentInChildren<TMP_Text>(true);

                levelCards[i] = new OfflineCampaignPanelUI.LevelCardView
                {
                    playButton = playBtn,
                    levelHeaderText = headerTxt,
                    levelNameText = nameTxt,
                    detailsText = infoTxt,
                    buttonLabelText = btnLabel,
                    cardBackground = slotBg
                };
            }

            // Bottom action bar
            GameObject backGo = EnsureChildObject(card.transform, "OfflineBackButton");
            RectTransform rtBack = EnsureRectTransform(backGo);
            rtBack.anchorMin = rtBack.anchorMax = rtBack.pivot = new Vector2(0.5f, 0f);
            rtBack.anchoredPosition = new Vector2(-380f, 58f);
            rtBack.sizeDelta = new Vector2(250f, 66f);
            Button backBtn = StyleCartoonButton(backGo, "QUAY LẠI", spCoral, 20, WhiteText, true, juiceConfig, UISoundType.Back);
            ClearAndAddPersistentListener(backBtn, controller.BackToMainMenu);

            GameObject unlockGo = EnsureChildObject(card.transform, "UnlockAllTestButton");
            RectTransform rtUnlock = EnsureRectTransform(unlockGo);
            rtUnlock.anchorMin = rtUnlock.anchorMax = rtUnlock.pivot = new Vector2(0.5f, 0f);
            rtUnlock.anchoredPosition = new Vector2(0f, 58f);
            rtUnlock.sizeDelta = new Vector2(340f, 66f);
            Button unlockBtn = StyleCartoonButton(unlockGo, "MỞ KHÓA 10 MÀN (TEST)", spYellow, 18, BrownText, true, juiceConfig, UISoundType.Click);

            GameObject quickGo = EnsureChildObject(card.transform, "QuickPlayLevel1Button");
            RectTransform rtQuick = EnsureRectTransform(quickGo);
            rtQuick.anchorMin = rtQuick.anchorMax = rtQuick.pivot = new Vector2(0.5f, 0f);
            rtQuick.anchoredPosition = new Vector2(380f, 58f);
            rtQuick.sizeDelta = new Vector2(270f, 66f);
            Button quickBtn = StyleCartoonButton(quickGo, "CHƠI MÀN 1 NGAY", spGreen, 20, WhiteText, true, juiceConfig, UISoundType.Confirm);

            // Serialize OfflineCampaignPanelUI references
            SerializedObject offSo = new SerializedObject(offlineUi);
            offSo.Update();
            SerializedProperty arrProp = offSo.FindProperty("levelCards");
            arrProp.arraySize = levelCards.Length;
            for (int i = 0; i < levelCards.Length; i++)
            {
                SerializedProperty elem = arrProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("playButton").objectReferenceValue = levelCards[i].playButton;
                elem.FindPropertyRelative("levelHeaderText").objectReferenceValue = levelCards[i].levelHeaderText;
                elem.FindPropertyRelative("levelNameText").objectReferenceValue = levelCards[i].levelNameText;
                elem.FindPropertyRelative("detailsText").objectReferenceValue = levelCards[i].detailsText;
                elem.FindPropertyRelative("buttonLabelText").objectReferenceValue = levelCards[i].buttonLabelText;
                elem.FindPropertyRelative("cardBackground").objectReferenceValue = levelCards[i].cardBackground;
            }
            offSo.FindProperty("progressSummaryText").objectReferenceValue = summaryText;
            offSo.FindProperty("unlockAllTestButton").objectReferenceValue = unlockBtn;
            offSo.FindProperty("quickPlayLevel1Button").objectReferenceValue = quickBtn;
            offSo.ApplyModifiedPropertiesWithoutUndo();

            EnsureComponent<CanvasGroup>(panel);
            UIPanelTransition tr = EnsureComponent<UIPanelTransition>(panel);
            tr.Configure(transitionConfig, levelCards[0].playButton.gameObject, withPopupSounds: true);

            return backBtn;
        }

        // =========================================================================
        // OPTIONS PANEL (4 LOGARITHMIC DB MIXER SLIDERS + QUALITY + FULLSCREEN)
        // =========================================================================

        private static void BuildProOptionsPanel(
            GameObject panel,
            MenuPanelController controller,
            AudioMixer mainMixer,
            Sprite spPanel,
            Sprite spSlot,
            Sprite spBlue,
            Sprite spCoral,
            UIButtonJuiceConfig juiceConfig,
            UIPanelTransitionConfig transitionConfig)
        {
            if (panel == null) return;

            // Preserve existing TMP_Dropdown if present so its template works out of the box
            GameObject existingDropdown = FindChild(panel.transform, "QualityDropdown");
            if (existingDropdown != null)
                existingDropdown.transform.SetParent(panel.transform.parent, false);

            for (int i = panel.transform.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(panel.transform.GetChild(i).gameObject);

            StretchFull(panel);
            GameObject card = CreateModalCard(panel.transform, spPanel, new Vector2(800f, 650f), "CÀI ĐẶT");

            Slider masterSl = CreateVolumeRow(card.transform, "MasterRow", "Âm Lượng Tổng", 175f, spSlot, out TMP_Text masterVal);
            Slider musicSl = CreateVolumeRow(card.transform, "MusicRow", "Nhạc Nền (Music)", 110f, spSlot, out TMP_Text musicVal);
            Slider sfxSl = CreateVolumeRow(card.transform, "SfxRow", "Hiệu Ứng (SFX)", 45f, spSlot, out TMP_Text sfxVal);
            Slider uiSl = CreateVolumeRow(card.transform, "UiRow", "Giao Diện (UI)", -20f, spSlot, out TMP_Text uiVal);

            // Quality row
            EnsureChildText(card.transform, "QualityLabel", "<b>Chất Lượng Đồ Họa</b>", 20, BrownText, TextAlignmentOptions.MidlineLeft, new Vector2(-180f, -92f), new Vector2(280f, 40f));
            TMP_Dropdown qualityDd = null;
            if (existingDropdown != null)
            {
                existingDropdown.transform.SetParent(card.transform, false);
                RectTransform rtDd = EnsureRectTransform(existingDropdown);
                rtDd.anchorMin = rtDd.anchorMax = rtDd.pivot = new Vector2(0.5f, 0.5f);
                rtDd.anchoredPosition = new Vector2(150f, -92f);
                rtDd.sizeDelta = new Vector2(320f, 52f);
                qualityDd = existingDropdown.GetComponent<TMP_Dropdown>();
            }

            // Fullscreen row
            EnsureChildText(card.transform, "FullscreenLabel", "<b>Toàn Màn Hình</b>", 20, BrownText, TextAlignmentOptions.MidlineLeft, new Vector2(-180f, -158f), new Vector2(280f, 40f));
            Toggle fsToggle = CreateCartoonToggle(card.transform, "FullscreenToggle", new Vector2(18f, -158f), spSlot);

            // Save & Back button
            GameObject backGo = EnsureChildObject(card.transform, "OptionsBackButton");
            RectTransform rtBack = EnsureRectTransform(backGo);
            rtBack.anchorMin = rtBack.anchorMax = rtBack.pivot = new Vector2(0.5f, 0f);
            rtBack.anchoredPosition = new Vector2(0f, 62f);
            rtBack.sizeDelta = new Vector2(300f, 68f);
            Button backBtn = StyleCartoonButton(backGo, "LƯU & QUAY LẠI", spCoral, 22, WhiteText, true, juiceConfig, UISoundType.Back);
            ClearAndAddPersistentListener(backBtn, controller.BackToMainMenu);

            // Wire OptionsMenuController
            OptionsMenuController optCtrl = EnsureComponent<OptionsMenuController>(panel);
            SerializedObject optSo = new SerializedObject(optCtrl);
            optSo.Update();
            optSo.FindProperty("mainMixer").objectReferenceValue = mainMixer;
            optSo.FindProperty("volumeSlider").objectReferenceValue = masterSl;
            optSo.FindProperty("volumeValueText").objectReferenceValue = masterVal;
            optSo.FindProperty("musicSlider").objectReferenceValue = musicSl;
            optSo.FindProperty("musicValueText").objectReferenceValue = musicVal;
            optSo.FindProperty("sfxSlider").objectReferenceValue = sfxSl;
            optSo.FindProperty("sfxValueText").objectReferenceValue = sfxVal;
            optSo.FindProperty("uiSlider").objectReferenceValue = uiSl;
            optSo.FindProperty("uiValueText").objectReferenceValue = uiVal;
            if (qualityDd != null)
                optSo.FindProperty("qualityDropdown").objectReferenceValue = qualityDd;
            optSo.FindProperty("fullscreenToggle").objectReferenceValue = fsToggle;
            optSo.ApplyModifiedPropertiesWithoutUndo();

            EnsureComponent<CanvasGroup>(panel);
            UIPanelTransition tr = EnsureComponent<UIPanelTransition>(panel);
            tr.Configure(transitionConfig, masterSl.gameObject, withPopupSounds: true);
        }

        private static Slider CreateVolumeRow(Transform parent, string name, string label, float yPos, Sprite spSlot, out TMP_Text valueText)
        {
            EnsureChildText(parent, name + "_Label", $"<b>{label}</b>", 20, BrownText, TextAlignmentOptions.MidlineLeft, new Vector2(-180f, yPos), new Vector2(280f, 38f));

            GameObject sliderGo = EnsureChildObject(parent, name + "_Slider");
            RectTransform rtSl = EnsureRectTransform(sliderGo);
            rtSl.anchorMin = rtSl.anchorMax = rtSl.pivot = new Vector2(0.5f, 0.5f);
            rtSl.anchoredPosition = new Vector2(115f, yPos);
            rtSl.sizeDelta = new Vector2(250f, 32f);

            GameObject bgGo = EnsureChildImage(sliderGo.transform, "Background", spSlot, Vector2.zero, Vector2.zero);
            StretchFull(bgGo);
            bgGo.GetComponent<Image>().color = new Color(0.86f, 0.78f, 0.65f, 1f);

            GameObject fillArea = EnsureChildObject(sliderGo.transform, "Fill Area");
            RectTransform rtFillArea = EnsureRectTransform(fillArea);
            rtFillArea.anchorMin = Vector2.zero;
            rtFillArea.anchorMax = Vector2.one;
            rtFillArea.offsetMin = new Vector2(6f, 5f);
            rtFillArea.offsetMax = new Vector2(-6f, -5f);

            GameObject fillGo = EnsureChildObject(fillArea.transform, "Fill");
            RectTransform rtFill = EnsureRectTransform(fillGo);
            rtFill.anchorMin = Vector2.zero;
            rtFill.anchorMax = Vector2.one;
            rtFill.offsetMin = Vector2.zero;
            rtFill.offsetMax = Vector2.zero;
            Image fillImg = EnsureComponent<Image>(fillGo);
            fillImg.color = new Color(0.32f, 0.78f, 0.22f, 1f);

            GameObject handleArea = EnsureChildObject(sliderGo.transform, "Handle Slide Area");
            RectTransform rtHandleArea = EnsureRectTransform(handleArea);
            rtHandleArea.anchorMin = Vector2.zero;
            rtHandleArea.anchorMax = Vector2.one;
            rtHandleArea.offsetMin = new Vector2(10f, 0f);
            rtHandleArea.offsetMax = new Vector2(-10f, 0f);

            GameObject handleGo = EnsureChildObject(handleArea.transform, "Handle");
            RectTransform rtHandle = EnsureRectTransform(handleGo);
            rtHandle.sizeDelta = new Vector2(28f, 38f);
            Image handleImg = EnsureComponent<Image>(handleGo);
            handleImg.sprite = spSlot;
            handleImg.type = Image.Type.Sliced;
            handleImg.color = new Color(1f, 0.85f, 0.25f, 1f);

            Slider slider = EnsureComponent<Slider>(sliderGo);
            slider.fillRect = rtFill;
            slider.handleRect = rtHandle;
            slider.targetGraphic = handleImg;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.85f;

            valueText = EnsureChildText(parent, name + "_Value", "85%", 19, TitleOrange, TextAlignmentOptions.MidlineRight, new Vector2(290f, yPos), new Vector2(80f, 38f));
            return slider;
        }

        private static Toggle CreateCartoonToggle(Transform parent, string name, Vector2 pos, Sprite spSlot)
        {
            GameObject toggleGo = EnsureChildObject(parent, name);
            RectTransform rt = EnsureRectTransform(toggleGo);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(54f, 54f);

            GameObject bgGo = EnsureChildImage(toggleGo.transform, "Background", spSlot, Vector2.zero, new Vector2(54f, 54f));
            Image bgImg = bgGo.GetComponent<Image>();

            GameObject checkGo = EnsureChildObject(bgGo.transform, "Checkmark");
            RectTransform rtCheck = EnsureRectTransform(checkGo);
            rtCheck.anchorMin = Vector2.zero;
            rtCheck.anchorMax = Vector2.one;
            rtCheck.offsetMin = new Vector2(10f, 10f);
            rtCheck.offsetMax = new Vector2(-10f, -10f);
            Image checkImg = EnsureComponent<Image>(checkGo);
            checkImg.color = new Color(0.24f, 0.72f, 0.22f, 1f);

            Toggle toggle = EnsureComponent<Toggle>(toggleGo);
            toggle.targetGraphic = bgImg;
            toggle.graphic = checkImg;
            toggle.isOn = true;
            return toggle;
        }

        // =========================================================================
        // CREDITS PANEL
        // =========================================================================

        private static void BuildCreditsPanel(
            GameObject panel,
            MenuPanelController controller,
            Sprite spPanel,
            Sprite spSlot,
            Sprite spCoral,
            UIButtonJuiceConfig juiceConfig,
            UIPanelTransitionConfig transitionConfig)
        {
            if (panel == null) return;

            for (int i = panel.transform.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(panel.transform.GetChild(i).gameObject);

            StretchFull(panel);
            GameObject card = CreateModalCard(panel.transform, spPanel, new Vector2(720f, 500f), "THÔNG TIN & CREDITS");

            GameObject infoBox = EnsureChildImage(card.transform, "CreditsContentBox", spSlot, new Vector2(0f, 16f), new Vector2(620f, 260f));
            infoBox.GetComponent<Image>().color = new Color(1f, 0.98f, 0.93f, 0.96f);

            string creditsBody =
                "<b><color=#C2570A>WHO STOLE THE MANGO?</color></b>\n" +
                "Game trộm xoài đối kháng vui nhộn 1 vs Nhiều & Chiến dịch Offline 10 màn\n\n" +
                "<b>Phát triển:</b> Nhóm Đồ Án 3 — WhoStoleTheMango\n" +
                "<b>Công nghệ:</b> Unity 6 (URP) • Photon Fusion • Unity Gaming Services\n" +
                "<b>Âm thanh & Giao diện:</b> Cartoon UI System + Custom AudioMixer";

            GameObject bodyGo = EnsureChildObject(infoBox.transform, "CreditsBodyText");
            RectTransform rtBody = EnsureRectTransform(bodyGo);
            rtBody.anchorMin = Vector2.zero;
            rtBody.anchorMax = Vector2.one;
            rtBody.offsetMin = new Vector2(24f, 18f);
            rtBody.offsetMax = new Vector2(-24f, -18f);
            ConfigureTMP(bodyGo, creditsBody, 20, BrownText, TextAlignmentOptions.Center, false);

            GameObject backGo = EnsureChildObject(card.transform, "CreditsBackButton");
            RectTransform rtBack = EnsureRectTransform(backGo);
            rtBack.anchorMin = rtBack.anchorMax = rtBack.pivot = new Vector2(0.5f, 0f);
            rtBack.anchoredPosition = new Vector2(0f, 58f);
            rtBack.sizeDelta = new Vector2(260f, 66f);
            Button backBtn = StyleCartoonButton(backGo, "QUAY LẠI", spCoral, 22, WhiteText, true, juiceConfig, UISoundType.Back);
            ClearAndAddPersistentListener(backBtn, controller.BackToMainMenu);

            EnsureComponent<CanvasGroup>(panel);
            UIPanelTransition tr = EnsureComponent<UIPanelTransition>(panel);
            tr.Configure(transitionConfig, backGo, withPopupSounds: true);
        }

        // =========================================================================
        // HELPERS
        // =========================================================================

        private static void ConfigureModalPanel(GameObject panel, UIPanelTransitionConfig transitionConfig, UIButtonJuiceConfig juiceConfig, string defaultBtnName)
        {
            if (panel == null) return;
            EnsureComponent<CanvasGroup>(panel);
            UIPanelTransition tr = EnsureComponent<UIPanelTransition>(panel);
            GameObject defBtn = !string.IsNullOrEmpty(defaultBtnName) ? FindChild(panel.transform, defaultBtnName) : null;
            if (defBtn == null)
            {
                Button first = panel.GetComponentInChildren<Button>(true);
                if (first != null) defBtn = first.gameObject;
            }
            tr.Configure(transitionConfig, defBtn, withPopupSounds: true);
        }

        private static void ApplyButtonJuiceConfigs(Transform root, UIButtonJuiceConfig juiceConfig)
        {
            if (root == null) return;
            Button[] buttons = root.GetComponentsInChildren<Button>(true);
            foreach (Button btn in buttons)
            {
                if (btn == null) continue;
                UIButtonJuice juice = EnsureComponent<UIButtonJuice>(btn.gameObject);
                string n = btn.name.ToLowerInvariant();
                UISoundType clickSfx = UISoundType.Click;
                if (n.Contains("back") || n.Contains("cancel") || n.Contains("close"))
                    clickSfx = UISoundType.Back;
                else if (n.Contains("create") || n.Contains("join") || n.Contains("confirm") || n.Contains("play"))
                    clickSfx = UISoundType.Confirm;

                juice.Configure(juiceConfig, clickSfx, UISoundType.Hover);
            }
        }

        private static void SetupCanvasScaler(GameObject canvasGo, int sortingOrder)
        {
            if (canvasGo == null) return;
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = sortingOrder;
            }

            CanvasScaler scaler = EnsureComponent<CanvasScaler>(canvasGo);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        private static Transform EnsureSafeAreaRoot(Transform canvasTransform)
        {
            GameObject safeGo = FindChild(canvasTransform, "SafeAreaRoot");
            if (safeGo == null)
            {
                safeGo = new GameObject("SafeAreaRoot", typeof(RectTransform));
                safeGo.transform.SetParent(canvasTransform, false);
            }
            StretchFull(safeGo);
            EnsureComponent<SafeAreaFitter>(safeGo);
            return safeGo.transform;
        }

        private static CanvasGroup EnsureModalBackdrop(Transform panelCanvasTransform)
        {
            GameObject bgGo = FindChild(panelCanvasTransform, "ModalBackdrop");
            if (bgGo == null)
            {
                bgGo = new GameObject("ModalBackdrop", typeof(RectTransform));
                bgGo.transform.SetParent(panelCanvasTransform, false);
            }
            bgGo.transform.SetAsFirstSibling();
            StretchFull(bgGo);

            Image img = EnsureComponent<Image>(bgGo);
            img.sprite = null;
            img.color = new Color(0.06f, 0.08f, 0.12f, 1f);
            img.raycastTarget = true;

            CanvasGroup cg = EnsureComponent<CanvasGroup>(bgGo);
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;
            return cg;
        }

        private static void StripPerPanelBackdrop(GameObject panel)
        {
            if (panel == null) return;
            Image img = panel.GetComponent<Image>();
            if (img != null)
                UnityEngine.Object.DestroyImmediate(img);
        }

        private static GameObject ReparentTo(GameObject go, Transform newParent)
        {
            if (go != null && newParent != null && go.transform.parent != newParent)
                go.transform.SetParent(newParent, false);
            return go;
        }

        private static GameObject CreateModalCard(Transform parent, Sprite spPanel, Vector2 cardSize, string titleText)
        {
            GameObject card = EnsureChildImage(parent, "CartoonModalCard", spPanel, Vector2.zero, cardSize);
            GameObject titleGo = EnsureChildObject(card.transform, "ModalTitle");
            RectTransform rtTitle = EnsureRectTransform(titleGo);
            rtTitle.anchorMin = new Vector2(0.5f, 1f);
            rtTitle.anchorMax = new Vector2(0.5f, 1f);
            rtTitle.pivot = new Vector2(0.5f, 1f);
            rtTitle.anchoredPosition = new Vector2(0f, -32f);
            rtTitle.sizeDelta = new Vector2(cardSize.x - 80f, 54f);
            ConfigureTMP(titleGo, titleText, 32, TitleOrange, TextAlignmentOptions.Center, true);
            return card;
        }

        private static Button StyleCartoonButton(
            GameObject btnGo, string text, Sprite sprite, float fontSize, Color textColor, bool bold,
            UIButtonJuiceConfig juiceConfig, UISoundType clickSound)
        {
            Image img = EnsureComponent<Image>(btnGo);
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = (sprite != null && sprite.name.Contains("Green")) ? 4.3f : 3.2f;
            img.color = Color.white;

            Button btn = EnsureComponent<Button>(btnGo);
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None; // UIButtonJuice handles smooth color & scale!

            UIButtonJuice juice = EnsureComponent<UIButtonJuice>(btnGo);
            juice.Configure(juiceConfig, clickSound, UISoundType.Hover);

            TextMeshProUGUI tmp = btnGo.GetComponentInChildren<TextMeshProUGUI>(true);
            GameObject textGo = tmp != null ? tmp.gameObject : EnsureChildObject(btnGo.transform, "Text (TMP)");
            RectTransform rtText = EnsureRectTransform(textGo);
            rtText.anchorMin = Vector2.zero;
            rtText.anchorMax = Vector2.one;
            rtText.offsetMin = new Vector2(14f, 6f);
            rtText.offsetMax = new Vector2(-14f, -2f);

            tmp = ConfigureTMP(textGo, bold ? $"<b>{text}</b>" : text, fontSize, textColor, TextAlignmentOptions.Center, true);
            tmp.raycastTarget = false;
            return btn;
        }

        private static TMP_Text ConfigureLabel(GameObject go, string text, float fontSize, Color color, TextAlignmentOptions align, Vector2 pos, Vector2 size)
        {
            RectTransform rt = EnsureRectTransform(go);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return ConfigureTMP(go, text, fontSize, color, align, false);
        }

        private static TextMeshProUGUI ConfigureTMP(GameObject go, string text, float fontSize, Color color, TextAlignmentOptions align, bool addShadow)
        {
            TextMeshProUGUI tmp = EnsureComponent<TextMeshProUGUI>(go);
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            if (addShadow)
            {
                Shadow sh = EnsureComponent<Shadow>(go);
                sh.effectColor = new Color(0.15f, 0.06f, 0.01f, 0.85f);
                sh.effectDistance = new Vector2(0f, -3f);
            }
            return tmp;
        }

        private static void ClearAndAddPersistentListener(Button btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null || action == null) return;
            for (int i = btn.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(btn.onClick, i);
            UnityEventTools.AddPersistentListener(btn.onClick, action);
        }

        private static GameObject EnsureChildImage(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size)
        {
            GameObject go = EnsureChildObject(parent, name);
            RectTransform rt = EnsureRectTransform(go);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = EnsureComponent<Image>(go);
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 2.2f;
            img.color = Color.white;
            return go;
        }

        private static TMP_Text EnsureChildText(Transform parent, string name, string text, float fontSize, Color color, TextAlignmentOptions align, Vector2 pos, Vector2 size)
        {
            GameObject go = EnsureChildObject(parent, name);
            return ConfigureLabel(go, text, fontSize, color, align, pos, size);
        }

        private static GameObject EnsureChildObject(Transform parent, string name)
        {
            GameObject go = FindChild(parent, name);
            if (go == null)
            {
                go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(parent, false);
            }
            return go;
        }

        private static void StretchFull(GameObject go)
        {
            RectTransform rt = EnsureRectTransform(go);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static RectTransform EnsureRectTransform(GameObject go) => EnsureComponent<RectTransform>(go);

        private static T EnsureComponent<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            return comp != null ? comp : go.AddComponent<T>();
        }

        private static GameObject FindChild(Transform parent, string name)
        {
            if (parent == null) return null;
            Transform t = parent.Find(name);
            if (t != null) return t.gameObject;
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
            {
                if (child != parent && child.name == name)
                    return child.gameObject;
            }
            return null;
        }

        private static GameObject FindInScene(string name, Transform parent)
        {
            if (parent != null)
            {
                GameObject found = FindChild(parent, name);
                if (found != null) return found;
            }
            foreach (Transform t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t.name == name && t.gameObject.scene.IsValid())
                    return t.gameObject;
            }
            return null;
        }

        private static void SetInactive(GameObject go)
        {
            if (go != null) go.SetActive(false);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
                AssetDatabase.CreateFolder(parent, name);
        }
    }
}
#endif
