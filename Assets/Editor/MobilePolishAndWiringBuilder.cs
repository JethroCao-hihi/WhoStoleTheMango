#if UNITY_EDITOR
using System;
using System.IO;
using MangoHeist.UI;
using MangoHeist.UI.Mobile;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MangoHeist.EditorTools
{
    /// <summary>
    /// Mobile UX & Visual Ergonomics Polish Builder (v3):
    /// 1) Rebuilds MobileControlsHUD.prefab with PUBG Mobile Upward Sprint Icon + Guide Rail (Fixed &amp; Floating Joystick).
    /// 2) Fixes LoginScene.unity full-bleed scaling (AspectRatioFitter backdrop, RightDiagonalPanel + RightBleedExt,
    ///    proportional left hero logo anchors) and MenuScene.unity full-bleed LeftEdgeScrim.
    /// 3) Adds [ CỐ ĐỊNH | LINH HOẠT ] Joystick Mode Switcher into ALL 3 Settings panels
    ///    (MenuScene OptionsMenu, OfflineCampaignHUD PauseModal, and GameScene InGameQuickSettings).
    /// 4) Ensures UIAdaptiveCanvasScaler is attached to every Canvas across all scenes &amp; HUD prefabs.
    /// </summary>
    public static class MobilePolishAndWiringBuilder
    {
        private const string MobileArtDir = "Assets/_Project/Resources/UI_Mobile/";
        private const string WoodArtDir = "Assets/_Project/Resources/UI_Wood/";
        private const string DataDir = "Assets/_Project/Data/UI/";
        private const string MobilePrefabPath = "Assets/Prefabs/UI/MobileControlsHUD.prefab";
        private const string RoleHudPrefabPath = "Assets/Prefabs/UI/RoleHUD.prefab";
        private const string OfflineHudPrefabPath = "Assets/_Project/Resources/UI_Wood/OfflineCampaignHUD.prefab";
        private const string MenuScenePath = "Assets/Scenes/phan MInh/MenuScene.unity";
        private const string LobbyScenePath = "Assets/Scenes/phan MInh/LobbyScene.unity";
        private const string LoginScenePath = "Assets/Scenes/phan MInh/LoginScene.unity";
        private const string GameScenePath = "Assets/Scenes/phan MInh/GameScene.unity";
        private const string AutoRunPrefKey = "WSTM_MobilePolishAndWiringBuilder_v4";

        private static readonly Color CreamText = new Color(0.99f, 0.96f, 0.89f, 1f);
        private static readonly Color GoldText = new Color(1f, 0.88f, 0.40f, 1f);
        private static readonly Color EmeraldText = new Color(0.36f, 0.92f, 0.60f, 1f);
        private static readonly Color DarkBrown = new Color(0.24f, 0.12f, 0.02f, 1f);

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
                Debug.LogError("[MobilePolishAndWiringBuilder] Auto-build error: " + ex);
            }
        }

        [MenuItem("Tools/WhoStoleTheMango/UI/7. Polish Mobile Phone Visuals & PUBG Sprint Joystick")]
        public static void BuildAllMenu()
        {
            BuildAll(interactive: true);
        }

        public static void BuildAll(bool interactive)
        {
            if (EditorApplication.isPlaying)
            {
                if (interactive)
                    EditorUtility.DisplayDialog("Đang ở Play Mode", "Hãy tắt Play Mode trước khi cập nhật giao diện Mobile.", "OK");
                return;
            }

            string prevScene = SceneManager.GetActiveScene().path;

            RebuildMobileControlsPrefabWithPubgSprint();
            AddAdaptiveScalerToPrefab(RoleHudPrefabPath);
            UpgradeOfflineHudPrefabWithJoystickSetting();
            PolishMenuSceneAndOptionsJoystick();
            PolishLoginSceneForPhone();
            PolishSceneAdaptiveScalers(LobbyScenePath);
            PolishGameSceneAndQuickSettingsJoystick();

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene) &&
                !string.Equals(SceneManager.GetActiveScene().path, prevScene, StringComparison.OrdinalIgnoreCase))
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            OnlineTestHelperWindow.SyncAllFusionMppmDependencies(forceReimport: true);
            Debug.Log("[MobilePolishAndWiringBuilder] DONE (v3)! Đã thêm Icon Chạy Nhanh kiểu PUBG Mobile, tùy chọn Joystick Cố định/Linh hoạt ở đủ 3 bảng Setting, và fix full-bleed tỉ lệ cho LoginScene + MenuScene!");
        }

        // =========================================================================
        // 1. REBUILD MobileControlsHUD.prefab WITH PUBG UPWARD SPRINT ICON & RAIL
        // =========================================================================
        private static void RebuildMobileControlsPrefabWithPubgSprint()
        {
            TMP_FontAsset fontTitle = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-ExtraBold SDF.asset");
            TMP_FontAsset fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Nunito-Bold SDF.asset");
            if (fontBold == null) fontBold = fontTitle;

            Sprite spJoyBase = LoadSprite(MobileArtDir + "UI_Mobile_JoyBase.png");
            Sprite spJoyKnob = LoadSprite(MobileArtDir + "UI_Mobile_JoyKnob.png");
            Sprite spBtnGlass = LoadSprite(MobileArtDir + "UI_Mobile_BtnGlass.png");
            Sprite spBtnPrimary = LoadSprite(MobileArtDir + "UI_Mobile_BtnPrimary.png");
            Sprite spRipple = LoadSprite(MobileArtDir + "UI_Mobile_TouchRipple.png");

            Sprite spDarkInput = LoadSprite(WoodArtDir + "UI_DarkGlassInput.png");
            Sprite spBarFill = LoadSprite(WoodArtDir + "UI_BarFill.png");
            Sprite spCircleGold = LoadSprite(WoodArtDir + "UI_Wood_Btn_Circle.png");

            Sprite icMango = LoadSprite(WoodArtDir + "Icon_Mango.png");
            Sprite icSpeed = LoadSprite(WoodArtDir + "Icon_Card_Speed.png");
            Sprite icTrap = LoadSprite(WoodArtDir + "Icon_Skill_Trap.png");
            Sprite icDog = LoadSprite(WoodArtDir + "Icon_Skill_Dog.png");
            Sprite icSlipper = LoadSprite(WoodArtDir + "Icon_Skill_Slipper.png");

            Sprite icJump = LoadSprite(MobileArtDir + "Icon_Mob_Jump.png");
            Sprite icCrouch = LoadSprite(MobileArtDir + "Icon_Mob_Crouch.png");
            Sprite icInteract = LoadSprite(MobileArtDir + "Icon_Mob_Interact.png");
            Sprite icRescue = LoadSprite(MobileArtDir + "Icon_Mob_Rescue.png");
            Sprite icDrop = LoadSprite(MobileArtDir + "Icon_Mob_Drop.png");
            Sprite icAttack = LoadSprite(MobileArtDir + "Icon_Mob_Attack.png");
            Sprite icCarry = LoadSprite(MobileArtDir + "Icon_Mob_Carry.png");

            GameObject root = new GameObject("MobileControlsHUD", typeof(RectTransform));
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 18;

            CanvasScaler cs = root.AddComponent<CanvasScaler>();
            ConfigureExpandScaler(cs);

            root.AddComponent<GraphicRaycaster>();
            MobileControlsHUDController controller = root.AddComponent<MobileControlsHUDController>();

            GameObject controlsRoot = CreateUi("ControlsSafeRoot", root.transform);
            Stretch(controlsRoot);
            controlsRoot.AddComponent<SafeAreaFitter>();

            // 1. Right-Half Transparent Camera Drag Pad
            GameObject lookZone = CreateUi("TouchLookZone", controlsRoot.transform);
            RectTransform lzRt = lookZone.GetComponent<RectTransform>();
            lzRt.anchorMin = new Vector2(0.45f, 0f);
            lzRt.anchorMax = new Vector2(1f, 0.80f);
            lzRt.offsetMin = Vector2.zero;
            lzRt.offsetMax = Vector2.zero;
            Image lzImg = lookZone.AddComponent<Image>();
            lzImg.color = new Color(0f, 0f, 0f, 0f);
            lzImg.raycastTarget = true;
            lookZone.AddComponent<MobileTouchLookPad>();

            // 2. Left-Half Dual-Mode Joystick Area (Fixed/Floating + PUBG Upward Sprint Icon!)
            GameObject joyArea = CreateUi("JoystickTouchArea", controlsRoot.transform);
            RectTransform jaRt = joyArea.GetComponent<RectTransform>();
            jaRt.anchorMin = new Vector2(0f, 0f);
            jaRt.anchorMax = new Vector2(0.45f, 0.74f);
            jaRt.offsetMin = Vector2.zero;
            jaRt.offsetMax = Vector2.zero;
            Image jaImg = joyArea.AddComponent<Image>();
            jaImg.color = new Color(0f, 0f, 0f, 0f);
            jaImg.raycastTarget = true;
            MobileFloatingJoystick joystick = joyArea.AddComponent<MobileFloatingJoystick>();

            GameObject joyBase = CreateUi("FloatingJoystickBase", joyArea.transform);
            RectTransform jbRt = joyBase.GetComponent<RectTransform>();
            jbRt.anchorMin = jbRt.anchorMax = new Vector2(0f, 0f);
            jbRt.pivot = new Vector2(0.5f, 0.5f);
            jbRt.anchoredPosition = new Vector2(182f, 174f);
            jbRt.sizeDelta = new Vector2(262f, 262f);
            Image jbImg = joyBase.AddComponent<Image>();
            jbImg.sprite = spJoyBase;
            jbImg.preserveAspect = true;
            jbImg.raycastTarget = false;
            CanvasGroup jbCg = joyBase.AddComponent<CanvasGroup>();
            jbCg.alpha = 0.88f;
            jbCg.blocksRaycasts = false;

            // PUBG Mobile Vertical Guide Rail connecting top of joystick up to Sprint Icon!
            GameObject guideRail = CreateUi("SprintGuideRail", joyBase.transform);
            RectTransform grRt = guideRail.GetComponent<RectTransform>();
            grRt.anchorMin = grRt.anchorMax = new Vector2(0.5f, 0.5f);
            grRt.pivot = new Vector2(0.5f, 0f);
            grRt.anchoredPosition = new Vector2(0f, 122f);
            grRt.sizeDelta = new Vector2(10f, 52f);
            Image grImg = guideRail.AddComponent<Image>();
            grImg.sprite = spBarFill;
            grImg.type = Image.Type.Sliced;
            grImg.color = new Color(1f, 0.86f, 0.36f, 0.72f);
            grImg.raycastTarget = false;
            guideRail.SetActive(false);

            // PUBG Mobile Circular Sprint Lock Icon right above Joystick (y = +204)!
            GameObject sprintNode = CreateUi("SprintIconNode", joyBase.transform);
            RectTransform snRt = sprintNode.GetComponent<RectTransform>();
            snRt.anchorMin = snRt.anchorMax = new Vector2(0.5f, 0.5f);
            snRt.pivot = new Vector2(0.5f, 0.5f);
            snRt.anchoredPosition = new Vector2(0f, 204f);
            snRt.sizeDelta = new Vector2(82f, 82f);
            Image snBg = sprintNode.AddComponent<Image>();
            snBg.sprite = spBtnGlass;
            snBg.preserveAspect = true;
            snBg.raycastTarget = false;

            GameObject snIc = CreateUi("Icon", sprintNode.transform);
            snIc.GetComponent<RectTransform>().sizeDelta = new Vector2(46f, 46f);
            Image snIcImg = snIc.AddComponent<Image>();
            snIcImg.sprite = icSpeed;
            snIcImg.preserveAspect = true;
            snIcImg.raycastTarget = false;

            GameObject snLblPill = CreateUi("LabelPill", sprintNode.transform);
            RectTransform slpRt = snLblPill.GetComponent<RectTransform>();
            slpRt.anchorMin = slpRt.anchorMax = new Vector2(0.5f, 1f);
            slpRt.pivot = new Vector2(0.5f, 0f);
            slpRt.anchoredPosition = new Vector2(0f, 4f);
            slpRt.sizeDelta = new Vector2(126f, 24f);
            Image slpImg = snLblPill.AddComponent<Image>();
            slpImg.sprite = spDarkInput;
            slpImg.type = Image.Type.Sliced;
            slpImg.pixelsPerUnitMultiplier = 2.0f;
            slpImg.raycastTarget = false;
            TMP_Text snLbl = CreateTmp("SprintLabel", snLblPill.transform, "VUỐT CHẠY", fontTitle, 12.5f, GoldText, TextAlignmentOptions.Center);
            Stretch(snLbl.gameObject, 4f, 1f, -4f, -1f);
            AddShadow(snLbl.gameObject);
            sprintNode.SetActive(false);

            // Joystick Thumb Knob (placed last so it draws on top of the ring & rail!)
            GameObject joyKnob = CreateUi("JoystickKnob", joyBase.transform);
            RectTransform jkRt = joyKnob.GetComponent<RectTransform>();
            jkRt.anchorMin = jkRt.anchorMax = new Vector2(0.5f, 0.5f);
            jkRt.pivot = new Vector2(0.5f, 0.5f);
            jkRt.anchoredPosition = Vector2.zero;
            jkRt.sizeDelta = new Vector2(110f, 110f);
            Image jkImg = joyKnob.AddComponent<Image>();
            jkImg.sprite = spJoyKnob;
            jkImg.preserveAspect = true;
            jkImg.raycastTarget = false;

            joystick.Configure(jbRt, jkRt, jbCg, jbImg, sprintNode, snRt, snBg, snLbl, guideRail);

            // 3. THIEF RIGHT-THUMB CLEAN ARC (NO SPRINT BUTTON!)
            GameObject thiefPad = CreateUi("ThiefMobilePad", controlsRoot.transform);
            Stretch(thiefPad);

            CreateTouchBtn("Btn_Harvest", thiefPad.transform, spBtnPrimary, icMango, spRipple, spDarkInput,
                "HÁI XOÀI", new Vector2(-118f, 120f), 156f, 80f, fontTitle,
                MobileActionId.ThiefHarvest, toggleMode: false, sfx: UISoundType.Confirm, out _);

            CreateTouchBtn("Btn_Interact", thiefPad.transform, spBtnGlass, icInteract, spRipple, spDarkInput,
                "LEO / NHẶT", new Vector2(-276f, 94f), 116f, 58f, fontBold,
                MobileActionId.ThiefInteract, toggleMode: false, sfx: UISoundType.Click, out TMP_Text interactLbl);

            CreateTouchBtn("Btn_Jump", thiefPad.transform, spBtnGlass, icJump, spRipple, spDarkInput,
                "NHẢY", new Vector2(-104f, 288f), 118f, 60f, fontBold,
                MobileActionId.Jump, toggleMode: false, sfx: UISoundType.Click, out _);

            CreateTouchBtn("Btn_Crouch", thiefPad.transform, spBtnGlass, icCrouch, spRipple, spDarkInput,
                "CÚI", new Vector2(-244f, 240f), 106f, 54f, fontBold,
                MobileActionId.Crouch, toggleMode: true, sfx: UISoundType.Click, out _);

            MobileActionButton bushBtn = CreateTouchBtn("Btn_Bush", thiefPad.transform, spBtnGlass, icCrouch, spRipple, spDarkInput,
                "NÚP BỤI", new Vector2(-366f, 184f), 102f, 52f, fontBold,
                MobileActionId.ThiefBushHide, toggleMode: false, sfx: UISoundType.Confirm, out _);
            bushBtn.gameObject.SetActive(false);

            MobileActionButton rescueBtn = CreateTouchBtn("Btn_Rescue", thiefPad.transform, spBtnGlass, icRescue, spRipple, spDarkInput,
                "GIẢI CỨU", new Vector2(-366f, 184f), 100f, 50f, fontBold,
                MobileActionId.ThiefRescue, toggleMode: false, sfx: UISoundType.Confirm, out _);

            MobileActionButton dropBtn = CreateTouchBtn("Btn_Drop", thiefPad.transform, spBtnGlass, icDrop, spRipple, spDarkInput,
                "THẢ XOÀI", new Vector2(-234f, 366f), 94f, 46f, fontBold,
                MobileActionId.ThiefDropMango, toggleMode: false, sfx: UISoundType.Back, out _);

            // 4. OWNER RIGHT-THUMB CLEAN ARC (NO SPRINT BUTTON!)
            GameObject ownerPad = CreateUi("OwnerMobilePad", controlsRoot.transform);
            Stretch(ownerPad);

            CreateTouchBtn("Btn_Attack", ownerPad.transform, spBtnPrimary, icAttack, spRipple, spDarkInput,
                "BẮT / TRÓI", new Vector2(-118f, 120f), 156f, 80f, fontTitle,
                MobileActionId.OwnerAttack, toggleMode: false, sfx: UISoundType.Confirm, out _);

            CreateTouchBtn("Btn_Carry", ownerPad.transform, spBtnGlass, icCarry, spRipple, spDarkInput,
                "VÁC / TRÓI", new Vector2(-276f, 94f), 116f, 58f, fontBold,
                MobileActionId.OwnerCarryInteract, toggleMode: false, sfx: UISoundType.Click, out _);

            MobileActionButton btnSlipper = CreateSkillBtn("Btn_Skill_Slipper", ownerPad.transform, spBtnGlass, icSlipper, spRipple,
                spBarFill, spCircleGold, spDarkInput, "NÉM DÉP", "3", new Vector2(-104f, 290f), 116f, fontTitle, fontBold, MobileActionId.OwnerSkillSlipper);

            MobileActionButton btnDog = CreateSkillBtn("Btn_Skill_Dog", ownerPad.transform, spBtnGlass, icDog, spRipple,
                spBarFill, spCircleGold, spDarkInput, "THẢ CHÓ", "2", new Vector2(-240f, 246f), 116f, fontTitle, fontBold, MobileActionId.OwnerSkillDog);

            MobileActionButton btnTrap = CreateSkillBtn("Btn_Skill_Trap", ownerPad.transform, spBtnGlass, icTrap, spRipple,
                spBarFill, spCircleGold, spDarkInput, "ĐẶT BẪY", "1", new Vector2(-366f, 192f), 116f, fontTitle, fontBold, MobileActionId.OwnerSkillTrap);

            // 5. Preview Mode Pill
            GameObject previewPill = CreateUi("PreviewModePill", controlsRoot.transform);
            RectTransform ppRt = previewPill.GetComponent<RectTransform>();
            ppRt.anchorMin = ppRt.anchorMax = new Vector2(0.5f, 1f);
            ppRt.pivot = new Vector2(0.5f, 1f);
            ppRt.anchoredPosition = new Vector2(0f, -148f);
            ppRt.sizeDelta = new Vector2(460f, 34f);
            Image ppImg = previewPill.AddComponent<Image>();
            ppImg.sprite = spDarkInput;
            ppImg.type = Image.Type.Sliced;
            ppImg.pixelsPerUnitMultiplier = 1.8f;
            ppImg.color = new Color(1f, 0.96f, 0.85f, 0.92f);
            ppImg.raycastTarget = false;
            TMP_Text ppTxt = CreateTmp("PreviewText", previewPill.transform, "MOBILE UI PREVIEW", fontBold, 13f, GoldText, TextAlignmentOptions.Center);
            Stretch(ppTxt.gameObject, 12f, 2f, -12f, -2f);
            previewPill.SetActive(false);

            ownerPad.SetActive(false);
            controlsRoot.SetActive(false);

            controller.Configure(controlsRoot, thiefPad, ownerPad, previewPill, ppTxt,
                btnTrap, btnDog, btnSlipper, bushBtn.gameObject, rescueBtn.gameObject, dropBtn.gameObject, interactLbl);

            PrefabUtility.SaveAsPrefabAsset(root, MobilePrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
        }

        // =========================================================================
        // 2. POLISH LoginScene.unity FULL-BLEED PHONE SCALING!
        // =========================================================================
        private static void PolishLoginSceneForPhone()
        {
            if (!File.Exists(LoginScenePath)) return;

            Scene scene = EditorSceneManager.OpenScene(LoginScenePath, OpenSceneMode.Single);
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                foreach (CanvasScaler cs in r.GetComponentsInChildren<CanvasScaler>(true))
                    ConfigureExpandScaler(cs);

                if (r.name == "Canvas")
                {
                    // 1. Background image: UIBackgroundParallax handles native aspect-ratio enveloping + parallax drift
                    //    without Inspector conflicts; remove any stale AspectRatioFitter if present.
                    Transform bg = r.transform.Find("Background");
                    if (bg != null)
                    {
                        AspectRatioFitter staleArf = bg.GetComponent<AspectRatioFitter>();
                        if (staleArf != null) UnityEngine.Object.DestroyImmediate(staleArf);
                    }

                    // 2. Seal RightDiagonalPanel past right notch + top + bottom SafeArea edges!
                    Transform safeRoot = r.transform.Find("SafeAreaRoot");
                    if (safeRoot != null)
                    {
                        Transform rDiag = safeRoot.Find("RightDiagonalPanel");
                        if (rDiag != null)
                        {
                            RectTransform rt = rDiag.GetComponent<RectTransform>();
                            rt.anchorMin = new Vector2(1f, 0f);
                            rt.anchorMax = new Vector2(1f, 1f);
                            rt.pivot = new Vector2(1f, 0.5f);
                            rt.anchoredPosition = new Vector2(80f, 0f);
                            rt.sizeDelta = new Vector2(1010f, 420f); // +210px top & +210px bottom!

                            Transform oldExt = rDiag.Find("RightBleedExt");
                            if (oldExt != null) UnityEngine.Object.DestroyImmediate(oldExt.gameObject);
                            GameObject ext = CreateUi("RightBleedExt", rDiag);
                            RectTransform eRt = ext.GetComponent<RectTransform>();
                            eRt.anchorMin = new Vector2(1f, 0f);
                            eRt.anchorMax = new Vector2(1f, 1f);
                            eRt.pivot = new Vector2(0f, 0.5f);
                            eRt.anchoredPosition = new Vector2(-1f, 0f);
                            eRt.sizeDelta = new Vector2(520f, 0f); // +520px bleed right past iPhone notch/bezel!
                            Image eImg = ext.AddComponent<Image>();
                            eImg.color = new Color(0.043f, 0.024f, 0.016f, 0.929f);
                            eImg.raycastTarget = false;
                        }

                        // 3. Proportional Left Hero Logo & Tagline (centered at 27% width on EVERY aspect ratio!)
                        AnchorProportionalLeftHero(safeRoot.Find("LogoSunburst"), 0.27f, 82f);
                        AnchorProportionalLeftHero(safeRoot.Find("GameLogo"), 0.27f, 88f);
                        AnchorProportionalLeftHero(safeRoot.Find("LeftHeroTagline"), 0.27f, -116f);
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void AnchorProportionalLeftHero(Transform tr, float anchorX, float posY)
        {
            if (tr == null) return;
            RectTransform rt = tr.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(anchorX, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, posY);
        }

        // =========================================================================
        // 3. MENU SCENE: SEAL LeftEdgeScrim + ADD Joystick [CỐ ĐỊNH | LINH HOẠT] ROW
        // =========================================================================
        private static void PolishMenuSceneAndOptionsJoystick()
        {
            if (!File.Exists(MenuScenePath)) return;

            TMP_FontAsset fontTitle = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-ExtraBold SDF.asset");
            TMP_FontAsset fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Nunito-Bold SDF.asset");
            Sprite spDarkInput = LoadSprite(WoodArtDir + "UI_DarkGlassInput.png");
            Sprite spDarkTile = LoadSprite(WoodArtDir + "UI_DarkLevelTile.png");
            Sprite spBarFill = LoadSprite(WoodArtDir + "UI_BarFill.png");
            Sprite icGear = LoadSprite(WoodArtDir + "Icon_Gear.png");
            UIButtonJuiceConfig juiceCfg = AssetDatabase.LoadAssetAtPath<UIButtonJuiceConfig>(DataDir + "UIButtonJuiceConfig.asset");

            Scene scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                foreach (CanvasScaler cs in r.GetComponentsInChildren<CanvasScaler>(true))
                    ConfigureExpandScaler(cs);

                if (r.name == "Menu")
                {
                    // Seal LeftEdgeScrim full-bleed
                    Transform scrim = FindDeep(r.transform, "LeftEdgeScrim");
                    if (scrim != null)
                    {
                        RectTransform sRt = scrim.GetComponent<RectTransform>();
                        sRt.anchorMin = new Vector2(0f, 0f);
                        sRt.anchorMax = new Vector2(0f, 1f);
                        sRt.pivot = new Vector2(0f, 0.5f);
                        sRt.anchoredPosition = new Vector2(-80f, 0f);
                        sRt.sizeDelta = new Vector2(915f, 420f);

                        Transform oldExt = scrim.Find("LeftBleedExt");
                        if (oldExt != null) UnityEngine.Object.DestroyImmediate(oldExt.gameObject);
                        GameObject ext = CreateUi("LeftBleedExt", scrim);
                        RectTransform eRt = ext.GetComponent<RectTransform>();
                        eRt.anchorMin = new Vector2(0f, 0f);
                        eRt.anchorMax = new Vector2(0f, 1f);
                        eRt.pivot = new Vector2(1f, 0.5f);
                        eRt.anchoredPosition = new Vector2(1f, 0f);
                        eRt.sizeDelta = new Vector2(520f, 0f);
                        Image eImg = ext.AddComponent<Image>();
                        eImg.color = new Color(0.055f, 0.035f, 0.016f, 0.804f);
                        eImg.raycastTarget = false;
                    }

                    // Add Joystick [ CỐ ĐỊNH | LINH HOẠT ] row inside OptionsMenu/CartoonModalCard!
                    Transform optMenu = FindDeep(r.transform, "OptionsMenu");
                    Transform card = optMenu != null ? optMenu.Find("CartoonModalCard") : null;
                    if (card != null)
                    {
                        card.GetComponent<RectTransform>().sizeDelta = new Vector2(840f, 804f);

                        Transform secAudio = card.Find("Section_Audio");
                        if (secAudio != null)
                        {
                            RectTransform rt = secAudio.GetComponent<RectTransform>();
                            rt.anchoredPosition = new Vector2(0f, 174f);
                            rt.sizeDelta = new Vector2(752f, 306f);
                        }

                        string[] audioPrefixes = { "MasterRow", "MusicRow", "SfxRow", "UiRow" };
                        float[] audioYs = { 246f, 186f, 126f, 66f };
                        for (int i = 0; i < audioPrefixes.Length; i++)
                        {
                            SetY(card.Find(audioPrefixes[i] + "_Label"), audioYs[i]);
                            SetY(card.Find(audioPrefixes[i] + "_Slider"), audioYs[i]);
                            SetY(card.Find(audioPrefixes[i] + "_Value"), audioYs[i]);
                        }

                        Transform secDisp = card.Find("Section_Display");
                        if (secDisp != null)
                        {
                            RectTransform sdRt = secDisp.GetComponent<RectTransform>();
                            sdRt.anchoredPosition = new Vector2(0f, -142f);
                            sdRt.sizeDelta = new Vector2(752f, 286f);

                            SetY(secDisp.Find("RowStrip_Quality"), 74f);
                            SetY(secDisp.Find("RowStrip_Fullscreen"), 14f);
                            SetY(secDisp.Find("RowStrip_ControlMode"), -46f);

                            DestroyChild(secDisp, "RowStrip_JoystickMode");
                            GameObject jRow = CreateUi("RowStrip_JoystickMode", secDisp);
                            RectTransform jrRt = jRow.GetComponent<RectTransform>();
                            jrRt.anchorMin = jrRt.anchorMax = new Vector2(0.5f, 0.5f);
                            jrRt.anchoredPosition = new Vector2(0f, -106f);
                            jrRt.sizeDelta = new Vector2(712f, 52f);
                            SetSliced(jRow.transform, spDarkInput, 1.6f, Color.white);

                            GameObject jIc = CreateUi("RowIcon", jRow.transform);
                            RectTransform jicRt = jIc.GetComponent<RectTransform>();
                            jicRt.anchorMin = jicRt.anchorMax = new Vector2(0f, 0.5f);
                            jicRt.pivot = new Vector2(0f, 0.5f);
                            jicRt.anchoredPosition = new Vector2(14f, 0f);
                            jicRt.sizeDelta = new Vector2(28f, 28f);
                            Image jicImg = jIc.AddComponent<Image>();
                            jicImg.sprite = icGear;
                            jicImg.preserveAspect = true;
                            jicImg.raycastTarget = false;
                        }

                        SetY(card.Find("QualityLabel"), -68f);
                        SetY(card.Find("QualityDropdown"), -68f);
                        SetY(card.Find("FullscreenLabel"), -128f);
                        SetY(card.Find("FullscreenToggle"), -128f);
                        SetY(card.Find("ControlModeLabel"), -188f);
                        SetY(card.Find("ControlModeSwitcher"), -188f);

                        DestroyChild(card, "JoystickModeLabel");
                        DestroyChild(card, "JoystickModeSwitcher");

                        TMP_Text jmLbl = CreateTmp("JoystickModeLabel", card, "Joystick", fontBold, 19f, CreamText, TextAlignmentOptions.MidlineLeft);
                        RectTransform jmlRt = jmLbl.rectTransform;
                        jmlRt.anchorMin = jmlRt.anchorMax = new Vector2(0.5f, 0.5f);
                        jmlRt.anchoredPosition = new Vector2(-190f, -248f);
                        jmlRt.sizeDelta = new Vector2(218f, 38f);

                        BuildJoystickSwitcher("JoystickModeSwitcher", card, new Vector2(142f, -248f), new Vector2(380f, 40f),
                            spDarkTile, spBarFill, fontTitle, juiceCfg);

                        Transform resetBtn = card.Find("ResetDefaultsButton");
                        if (resetBtn != null) resetBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-150f, 52f);
                        Transform backBtn = card.Find("OptionsBackButton");
                        if (backBtn != null) backBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(138f, 52f);

                        card.Find("MangoCornerBranch")?.SetAsLastSibling();
                        card.Find("FloatingHeaderRibbon")?.SetAsLastSibling();
                    }
                }

                if (r.name == "Menu_FallingMangoLeaves")
                {
                    Camera cam = Camera.main != null ? Camera.main : UnityEngine.Object.FindAnyObjectByType<Camera>();
                    if (cam != null)
                    {
                        Transform ct = cam.transform;
                        r.transform.position = ct.position + ct.forward * 12.0f + Vector3.up * 5.6f;
                    }
                    ParticleSystem ps = r.GetComponent<ParticleSystem>();
                    if (ps != null)
                    {
                        var main = ps.main;
                        main.startSizeX = new ParticleSystem.MinMaxCurve(0.36f, 0.52f);
                        main.startSizeY = new ParticleSystem.MinMaxCurve(0.18f, 0.27f);
                        var shape = ps.shape;
                        shape.scale = new Vector3(18f, 0.5f, 4.5f);
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // =========================================================================
        // 4. OFFLINE HUD PREFAB: ADD Joystick [CỐ ĐỊNH | LINH HOẠT] TO PauseModal!
        // =========================================================================
        private static void UpgradeOfflineHudPrefabWithJoystickSetting()
        {
            if (!File.Exists(OfflineHudPrefabPath)) return;

            TMP_FontAsset fontTitle = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-ExtraBold SDF.asset");
            TMP_FontAsset fontTitleBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-Bold SDF.asset") ?? fontTitle;
            Sprite spDarkInput = LoadSprite(WoodArtDir + "UI_DarkGlassInput.png");
            Sprite spDarkTile = LoadSprite(WoodArtDir + "UI_DarkLevelTile.png");
            Sprite spBarFill = LoadSprite(WoodArtDir + "UI_BarFill.png");
            UIButtonJuiceConfig juiceCfg = AssetDatabase.LoadAssetAtPath<UIButtonJuiceConfig>(DataDir + "UIButtonJuiceConfig.asset");
            GameObject mobilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MobilePrefabPath);

            GameObject root = PrefabUtility.LoadPrefabContents(OfflineHudPrefabPath);
            try
            {
                foreach (CanvasScaler cs in root.GetComponentsInChildren<CanvasScaler>(true))
                    ConfigureExpandScaler(cs);

                OfflineCampaignUGUI ugui = root.GetComponent<OfflineCampaignUGUI>();
                if (ugui != null && mobilePrefab != null)
                {
                    SerializedObject so = new SerializedObject(ugui);
                    so.FindProperty("mobileControlsPrefab").objectReferenceValue = mobilePrefab;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                Transform pauseModal = root.transform.Find("SafeAreaRoot/PauseModal");
                if (pauseModal != null)
                {
                    pauseModal.GetComponent<RectTransform>().sizeDelta = new Vector2(580f, 658f);

                    SetPosSize(pauseModal.Find("PauseDescBox"), new Vector2(0f, 218f), new Vector2(490f, 64f));
                    SetPosSize(pauseModal.Find("PauseDescText"), new Vector2(0f, 218f), new Vector2(460f, 56f));
                    SetPosSize(pauseModal.Find("ControlModeRow"), new Vector2(0f, 144f), new Vector2(490f, 58f));

                    DestroyChild(pauseModal, "JoystickModeRow");
                    GameObject jRow = CreateUi("JoystickModeRow", pauseModal);
                    RectTransform jrRt = jRow.GetComponent<RectTransform>();
                    jrRt.anchorMin = jrRt.anchorMax = new Vector2(0.5f, 0.5f);
                    jrRt.anchoredPosition = new Vector2(0f, 78f);
                    jrRt.sizeDelta = new Vector2(490f, 58f);
                    SetSliced(jRow.transform, spDarkInput, 1.6f, Color.white);

                    TMP_Text jLbl = CreateTmp("Label", jRow.transform, "Joystick:", fontTitleBold, 18f, CreamText, TextAlignmentOptions.MidlineLeft);
                    RectTransform jlRt = jLbl.rectTransform;
                    jlRt.anchorMin = jlRt.anchorMax = new Vector2(0f, 0.5f);
                    jlRt.pivot = new Vector2(0f, 0.5f);
                    jlRt.anchoredPosition = new Vector2(18f, 0f);
                    jlRt.sizeDelta = new Vector2(140f, 36f);

                    BuildJoystickSwitcher("JoystickModeSwitcher", jRow.transform, new Vector2(104f, 0f), new Vector2(256f, 40f),
                        spDarkTile, spBarFill, fontTitle, juiceCfg);

                    SetPosSize(pauseModal.Find("ResumeButton"), new Vector2(0f, -2f), new Vector2(380f, 62f));
                    SetPosSize(pauseModal.Find("RestartButton"), new Vector2(0f, -72f), new Vector2(380f, 58f));
                    SetPosSize(pauseModal.Find("LevelSelectButton"), new Vector2(0f, -140f), new Vector2(380f, 58f));
                    SetPosSize(pauseModal.Find("MainMenuButton"), new Vector2(0f, -208f), new Vector2(380f, 58f));

                    pauseModal.Find("MangoCornerBranch")?.SetAsLastSibling();
                    pauseModal.Find("FloatingHeaderRibbon")?.SetAsLastSibling();
                }

                PrefabUtility.SaveAsPrefabAsset(root, OfflineHudPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // =========================================================================
        // 5. GAMESCENE: REFRESH MobileControlsHUD + ADD Joystick ROW TO QuickSettings!
        // =========================================================================
        private static void PolishGameSceneAndQuickSettingsJoystick()
        {
            if (!File.Exists(GameScenePath)) return;

            TMP_FontAsset fontTitle = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-ExtraBold SDF.asset");
            TMP_FontAsset fontTitleBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-Bold SDF.asset") ?? fontTitle;
            Sprite spDarkInput = LoadSprite(WoodArtDir + "UI_DarkGlassInput.png");
            Sprite spDarkTile = LoadSprite(WoodArtDir + "UI_DarkLevelTile.png");
            Sprite spBarFill = LoadSprite(WoodArtDir + "UI_BarFill.png");
            UIButtonJuiceConfig juiceCfg = AssetDatabase.LoadAssetAtPath<UIButtonJuiceConfig>(DataDir + "UIButtonJuiceConfig.asset");

            Scene scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            GameObject mobilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MobilePrefabPath);
            GameObject oldMobile = null;
            GameObject quickSettings = null;

            foreach (GameObject r in scene.GetRootGameObjects())
            {
                if (r.name == "MobileControlsHUD") oldMobile = r;
                if (r.name == "InGameQuickSettings") quickSettings = r;
                foreach (CanvasScaler cs in r.GetComponentsInChildren<CanvasScaler>(true))
                    ConfigureExpandScaler(cs);
            }

            if (mobilePrefab != null)
            {
                if (oldMobile != null) UnityEngine.Object.DestroyImmediate(oldMobile);
                PrefabUtility.InstantiatePrefab(mobilePrefab, scene);
            }

            if (quickSettings != null)
            {
                Transform modal = quickSettings.transform.Find("SettingsModal");
                if (modal != null)
                {
                    modal.GetComponent<RectTransform>().sizeDelta = new Vector2(640f, 554f);
                    SetY(modal.Find("ControlModeRow"), 168f);

                    DestroyChild(modal, "JoystickModeRow");
                    GameObject jRow = CreateUi("JoystickModeRow", modal);
                    RectTransform jrRt = jRow.GetComponent<RectTransform>();
                    jrRt.anchoredPosition = new Vector2(0f, 98f);
                    jrRt.sizeDelta = new Vector2(564f, 60f);
                    SetSliced(jRow.transform, spDarkInput, 1.6f, Color.white);

                    TMP_Text jLbl = CreateTmp("Label", jRow.transform, "Joystick:", fontTitleBold, 19f, CreamText, TextAlignmentOptions.MidlineLeft);
                    RectTransform jlRt = jLbl.rectTransform;
                    jlRt.anchorMin = jlRt.anchorMax = new Vector2(0f, 0.5f);
                    jlRt.pivot = new Vector2(0f, 0.5f);
                    jlRt.anchoredPosition = new Vector2(20f, 0f);
                    jlRt.sizeDelta = new Vector2(150f, 36f);

                    BuildJoystickSwitcher("JoystickModeSwitcher", jRow.transform, new Vector2(102f, 0f), new Vector2(320f, 42f),
                        spDarkTile, spBarFill, fontTitle, juiceCfg);

                    SetY(modal.Find("MasterRow"), 22f);
                    SetY(modal.Find("MusicRow"), -44f);
                    SetY(modal.Find("SfxRow"), -110f);
                    SetY(modal.Find("ShortcutHint"), -162f);
                    Transform resBtn = modal.Find("ResumeButton");
                    if (resBtn != null) resBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 50f);

                    modal.Find("MangoCornerBranch")?.SetAsLastSibling();
                    modal.Find("FloatingHeaderRibbon")?.SetAsLastSibling();
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void PolishSceneAdaptiveScalers(string scenePath)
        {
            if (!File.Exists(scenePath)) return;
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (GameObject r in scene.GetRootGameObjects())
            {
                foreach (CanvasScaler cs in r.GetComponentsInChildren<CanvasScaler>(true))
                    ConfigureExpandScaler(cs);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void AddAdaptiveScalerToPrefab(string prefabPath)
        {
            if (!File.Exists(prefabPath)) return;
            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                foreach (CanvasScaler cs in root.GetComponentsInChildren<CanvasScaler>(true))
                    ConfigureExpandScaler(cs);
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void ConfigureExpandScaler(CanvasScaler cs)
        {
            if (cs == null) return;
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            if (cs.GetComponent<UIAdaptiveCanvasScaler>() == null)
                cs.gameObject.AddComponent<UIAdaptiveCanvasScaler>();
        }

        // =========================================================================
        // HELPERS
        // =========================================================================
        private static UIJoystickModeSwitcher BuildJoystickSwitcher(
            string name, Transform parent, Vector2 anchoredPos, Vector2 size,
            Sprite darkTile, Sprite barFill, TMP_FontAsset fontTitle, UIButtonJuiceConfig juiceCfg)
        {
            GameObject root = CreateUi(name, parent);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            SetSliced(root.transform, darkTile, 2.0f, new Color(0.85f, 0.82f, 0.78f, 0.96f));

            float halfW = (size.x - 10f) * 0.5f;
            float btnH = size.y - 8f;

            Button fixedBtn = CreateSegmentBtn("Btn_Fixed", root.transform, new Vector2(-(halfW * 0.5f + 2f), 0f), new Vector2(halfW, btnH),
                "CỐ ĐỊNH", barFill, fontTitle, juiceCfg, out Image fixedBg, out TMP_Text fixedTxt);
            Button floatBtn = CreateSegmentBtn("Btn_Floating", root.transform, new Vector2(+(halfW * 0.5f + 2f), 0f), new Vector2(halfW, btnH),
                "LINH HOẠT", barFill, fontTitle, juiceCfg, out Image floatBg, out TMP_Text floatTxt);

            UIJoystickModeSwitcher sw = root.AddComponent<UIJoystickModeSwitcher>();
            sw.Configure(fixedBtn, floatBtn, fixedBg, floatBg, fixedTxt, floatTxt);
            return sw;
        }

        private static Button CreateSegmentBtn(
            string name, Transform parent, Vector2 pos, Vector2 size, string label,
            Sprite barFill, TMP_FontAsset fontTitle, UIButtonJuiceConfig juiceCfg,
            out Image bgImg, out TMP_Text txt)
        {
            GameObject go = CreateUi(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            SetSliced(go.transform, barFill, 2.0f, Color.white);
            bgImg = go.GetComponent<Image>();
            bgImg.raycastTarget = true;

            Button btn = go.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            UIButtonJuice juice = go.AddComponent<UIButtonJuice>();
            juice.Configure(juiceCfg, UISoundType.Click, UISoundType.Hover);
            juice.SetAnimateTint(false);

            txt = CreateTmp("Label", go.transform, label, fontTitle, 14.5f, Color.white, TextAlignmentOptions.Center);
            Stretch(txt.gameObject);
            AddShadow(txt.gameObject);
            return btn;
        }

        private static MobileActionButton CreateTouchBtn(
            string name, Transform parent, Sprite bgSprite, Sprite iconSprite, Sprite rippleSprite, Sprite pillBg,
            string label, Vector2 bottomRightPos, float diameter, float iconSize, TMP_FontAsset labelFont,
            MobileActionId actionId, bool toggleMode, UISoundType sfx, out TMP_Text labelTmp)
        {
            GameObject go = CreateUi(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = bottomRightPos;
            rt.sizeDelta = new Vector2(diameter, diameter);

            Image bg = go.AddComponent<Image>();
            bg.sprite = bgSprite;
            bg.preserveAspect = true;
            bg.color = Color.white;
            bg.raycastTarget = true;

            GameObject ripGo = CreateUi("TouchRipple", go.transform);
            ripGo.GetComponent<RectTransform>().sizeDelta = new Vector2(diameter * 1.05f, diameter * 1.05f);
            Image ripImg = ripGo.AddComponent<Image>();
            ripImg.sprite = rippleSprite;
            ripImg.preserveAspect = true;
            ripImg.raycastTarget = false;
            ripGo.SetActive(false);

            GameObject icGo = CreateUi("Icon", go.transform);
            RectTransform icRt = icGo.GetComponent<RectTransform>();
            icRt.anchoredPosition = new Vector2(0f, 8f);
            icRt.sizeDelta = new Vector2(iconSize, iconSize);
            Image icImg = icGo.AddComponent<Image>();
            icImg.sprite = iconSprite;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            GameObject lblPill = CreateUi("LabelPill", go.transform);
            RectTransform lpRt = lblPill.GetComponent<RectTransform>();
            lpRt.anchorMin = lpRt.anchorMax = new Vector2(0.5f, 0f);
            lpRt.pivot = new Vector2(0.5f, 0.5f);
            lpRt.anchoredPosition = new Vector2(0f, diameter >= 140f ? 14f : 10f);
            lpRt.sizeDelta = new Vector2(Mathf.Max(diameter * 0.88f, 84f), diameter >= 140f ? 26f : 22f);
            Image lpImg = lblPill.AddComponent<Image>();
            lpImg.sprite = pillBg;
            lpImg.type = Image.Type.Sliced;
            lpImg.pixelsPerUnitMultiplier = 2.0f;
            lpImg.color = new Color(1f, 1f, 1f, 0.90f);
            lpImg.raycastTarget = false;

            labelTmp = CreateTmp("Label", lblPill.transform, label, labelFont, diameter >= 140f ? 14f : 11.5f, CreamText, TextAlignmentOptions.Center);
            Stretch(labelTmp.gameObject, 4f, 1f, -4f, -1f);
            AddShadow(labelTmp.gameObject);

            MobileActionButton btn = go.AddComponent<MobileActionButton>();
            btn.Configure(actionId, toggleMode, bg, icImg, ripImg, null, null, sfx);
            return btn;
        }

        private static MobileActionButton CreateSkillBtn(
            string name, Transform parent, Sprite bgSprite, Sprite iconSprite, Sprite rippleSprite,
            Sprite fillSprite, Sprite keycapSprite, Sprite pillBg, string label, string keyNum,
            Vector2 bottomRightPos, float diameter, TMP_FontAsset fontTitle, TMP_FontAsset fontBold,
            MobileActionId actionId)
        {
            GameObject go = CreateUi(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = bottomRightPos;
            rt.sizeDelta = new Vector2(diameter, diameter);

            Image bg = go.AddComponent<Image>();
            bg.sprite = bgSprite;
            bg.preserveAspect = true;
            bg.raycastTarget = true;

            GameObject ripGo = CreateUi("TouchRipple", go.transform);
            ripGo.GetComponent<RectTransform>().sizeDelta = new Vector2(diameter * 1.05f, diameter * 1.05f);
            Image ripImg = ripGo.AddComponent<Image>();
            ripImg.sprite = rippleSprite;
            ripImg.preserveAspect = true;
            ripImg.raycastTarget = false;
            ripGo.SetActive(false);

            GameObject icGo = CreateUi("Icon", go.transform);
            RectTransform icRt = icGo.GetComponent<RectTransform>();
            icRt.anchoredPosition = new Vector2(0f, 8f);
            icRt.sizeDelta = new Vector2(58f, 58f);
            Image icImg = icGo.AddComponent<Image>();
            icImg.sprite = iconSprite;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            GameObject cdGo = CreateUi("CooldownFill", go.transform);
            cdGo.GetComponent<RectTransform>().sizeDelta = new Vector2(diameter - 12f, diameter - 12f);
            Image cdImg = cdGo.AddComponent<Image>();
            cdImg.sprite = fillSprite;
            cdImg.type = Image.Type.Filled;
            cdImg.fillMethod = Image.FillMethod.Radial360;
            cdImg.fillOrigin = (int)Image.Origin360.Top;
            cdImg.fillClockwise = false;
            cdImg.fillAmount = 0f;
            cdImg.color = new Color(0.05f, 0.03f, 0.02f, 0.76f);
            cdImg.raycastTarget = false;
            cdImg.enabled = false;

            GameObject badge = CreateUi("Badge", go.transform);
            RectTransform bdRt = badge.GetComponent<RectTransform>();
            bdRt.anchorMin = bdRt.anchorMax = new Vector2(0f, 1f);
            bdRt.pivot = new Vector2(0.5f, 0.5f);
            bdRt.anchoredPosition = new Vector2(18f, -18f);
            bdRt.sizeDelta = new Vector2(28f, 28f);
            Image bdImg = badge.AddComponent<Image>();
            bdImg.sprite = keycapSprite;
            bdImg.preserveAspect = true;
            bdImg.raycastTarget = false;
            TMP_Text bdTxt = CreateTmp("Num", badge.transform, keyNum, fontTitle, 15f, DarkBrown, TextAlignmentOptions.Center);
            Stretch(bdTxt.gameObject);

            GameObject stPill = CreateUi("StatusPill", go.transform);
            RectTransform spRt = stPill.GetComponent<RectTransform>();
            spRt.anchorMin = spRt.anchorMax = new Vector2(0.5f, 0f);
            spRt.pivot = new Vector2(0.5f, 0.5f);
            spRt.anchoredPosition = new Vector2(0f, 10f);
            spRt.sizeDelta = new Vector2(96f, 22f);
            Image spImg = stPill.AddComponent<Image>();
            spImg.sprite = pillBg;
            spImg.type = Image.Type.Sliced;
            spImg.pixelsPerUnitMultiplier = 2.0f;
            spImg.color = new Color(1f, 1f, 1f, 0.92f);
            spImg.raycastTarget = false;

            TMP_Text statusTmp = CreateTmp("StatusText", stPill.transform, label, fontBold, 11.5f, EmeraldText, TextAlignmentOptions.Center);
            Stretch(statusTmp.gameObject, 4f, 1f, -4f, -1f);
            AddShadow(statusTmp.gameObject);

            MobileActionButton btn = go.AddComponent<MobileActionButton>();
            btn.Configure(actionId, toggleMode: false, bg, icImg, ripImg, cdImg, statusTmp, UISoundType.Confirm);
            return btn;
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
            sh.effectColor = new Color(0.10f, 0.04f, 0.01f, 0.94f); sh.effectDistance = new Vector2(0f, -1.8f);
        }
        private static void SetY(Transform tr, float y) { if (tr == null) return; var rt = tr.GetComponent<RectTransform>(); rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, y); }
        private static void SetPosSize(Transform tr, Vector2 pos, Vector2 size) { if (tr == null) return; var rt = tr.GetComponent<RectTransform>(); rt.anchoredPosition = pos; rt.sizeDelta = size; }
        private static void DestroyChild(Transform p, string n) { var c = p.Find(n); if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject); }
        private static Transform FindDeep(Transform tr, string name)
        {
            if (tr.name == name) return tr;
            for (int i = 0; i < tr.childCount; i++) { var f = FindDeep(tr.GetChild(i), name); if (f != null) return f; }
            return null;
        }
    }
}
#endif
