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
    /// Idempotent builder for:
    /// 1) Importing Dark Orchard Glass Mobile UI sprites (RGBA32 Uncompressed true-alpha)
    /// 2) Updating UIButtonJuiceConfig.asset with v2 Squash/Stretch + 3D press dip + ripple
    /// 3) Building Assets/Prefabs/UI/MobileControlsHUD.prefab (Floating Joystick + Thief & Owner Touch Pads + SafeArea)
    /// 4) Adding SafeAreaFitter + UIEnablePopTransition micro-juice to RoleHUD.prefab & GameScene.unity
    /// 5) Placing MobileControlsHUD prefab instance cleanly in GameScene.unity (hidden on PC, auto-on for Mobile/Simulator/Preview).
    /// Zero edits to gameplay logic or Photon netcode.
    /// </summary>
    public static class MobileAndJuiceUIBuilder
    {
        private const string MobileArtDir = "Assets/_Project/Resources/UI_Mobile/";
        private const string WoodArtDir = "Assets/_Project/Resources/UI_Wood/";
        private const string JuiceCfgPath = "Assets/_Project/Data/UI/UIButtonJuiceConfig.asset";
        private const string MobilePrefabPath = "Assets/Prefabs/UI/MobileControlsHUD.prefab";
        private const string RoleHudPrefabPath = "Assets/Prefabs/UI/RoleHUD.prefab";
        private const string GameScenePath = "Assets/Scenes/phan MInh/GameScene.unity";
        private const string AutoRunPrefKey = "WSTM_MobileAndJuiceUIBuilder_AutoRun_v1";

        private static readonly Color CreamText = new Color(0.99f, 0.96f, 0.89f, 1f);
        private static readonly Color GoldText = new Color(1f, 0.88f, 0.40f, 1f);
        private static readonly Color EmeraldText = new Color(0.36f, 0.92f, 0.60f, 1f);
        private static readonly Color DarkBrown = new Color(0.24f, 0.12f, 0.02f, 1f);

        [InitializeOnLoadMethod]
        private static void RunOnceAfterCompile()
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
                    Debug.LogError("[MobileAndJuiceUIBuilder] Auto-build failed: " + ex);
                }
            };
        }

        [MenuItem("Tools/WhoStoleTheMango/UI/5. Build Mobile UI Prefab & Button/HUD Juice Polish")]
        public static void BuildAllMenu()
        {
            BuildAll(interactive: true);
        }

        public static void BuildAll(bool interactive)
        {
            if (EditorApplication.isPlaying)
            {
                if (interactive)
                    EditorUtility.DisplayDialog("Đang chạy Play Mode", "Hãy tắt Play Mode trước khi build UI Mobile & Juice.", "OK");
                return;
            }

            ConfigureMobileSprites();
            UpgradeJuiceConfigAsset();
            BuildMobileControlsPrefab();
            UpgradeRoleHudWithSafeAreaAndPopJuice();
            UpgradeGameSceneWithPopJuiceAndMobilePrefab();

            AssetDatabase.SaveAssets();
            OnlineTestHelperWindow.SyncAllFusionMppmDependencies(forceReimport: true);
            Debug.Log("[MobileAndJuiceUIBuilder] DONE! Đã hoàn tất UIButtonJuice v2, HUD Micro-Juice, SafeArea cho RoleHUD và bộ MobileControlsHUD.prefab (Chủ Vườn + Trộm Xoài)!");
        }

        // =========================================================================
        // 1. IMPORT MOBILE SPRITES AS CRISP TRUE-ALPHA RGBA32 SPRITES
        // =========================================================================
        private static void ConfigureMobileSprites()
        {
            if (!Directory.Exists(MobileArtDir)) return;

            string[] files = Directory.GetFiles(MobileArtDir, "*.png", SearchOption.TopDirectoryOnly);
            foreach (string rawPath in files)
            {
                string path = rawPath.Replace("\\", "/");
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) continue;

                bool changed = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; changed = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
                if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
                if (ti.maxTextureSize < 512) { ti.maxTextureSize = 512; changed = true; }

                if (changed)
                    ti.SaveAndReimport();
            }
        }

        // =========================================================================
        // 2. UPGRADE SHARED UIButtonJuiceConfig.asset TO V2 DEFAULTS
        // =========================================================================
        private static void UpgradeJuiceConfigAsset()
        {
            UIButtonJuiceConfig cfg = AssetDatabase.LoadAssetAtPath<UIButtonJuiceConfig>(JuiceCfgPath);
            if (cfg == null) return;

            cfg.hoverScale = 1.06f;
            cfg.pressScale = 0.92f;
            cfg.pressSquashX = 1.045f;
            cfg.pressSquashY = 0.915f;
            cfg.pressOffsetY = -3.5f;
            cfg.enableTouchRipple = true;
            cfg.hoverDuration = 0.14f;
            cfg.pressDuration = 0.065f;
            cfg.releaseDuration = 0.21f;
            cfg.exitDuration = 0.14f;
            cfg.hoverOvershoot = 1.35f;
            cfg.releaseOvershoot = 2.2f;
            cfg.normalTint = Color.white;
            cfg.hoverTint = new Color(1.07f, 1.07f, 1.07f, 1f);
            cfg.pressTint = new Color(0.88f, 0.88f, 0.88f, 1f);
            cfg.disabledTint = new Color(0.66f, 0.64f, 0.62f, 0.72f);

            EditorUtility.SetDirty(cfg);
        }

        // =========================================================================
        // 3. BUILD Assets/Prefabs/UI/MobileControlsHUD.prefab (DARK ORCHARD GLASS)
        // =========================================================================
        private static void BuildMobileControlsPrefab()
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
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            cs.matchWidthOrHeight = 0.5f;

            root.AddComponent<GraphicRaycaster>();
            MobileControlsHUDController controller = root.AddComponent<MobileControlsHUDController>();

            // ControlsRoot wrapped with SafeAreaFitter so controls never touch notches/rounded corners!
            GameObject controlsRoot = CreateUi("ControlsSafeRoot", root.transform);
            Stretch(controlsRoot);
            controlsRoot.AddComponent<SafeAreaFitter>();

            // 1. Transparent Right-Half Camera Touch Look Pad (placed behind right action buttons!)
            GameObject lookZone = CreateUi("TouchLookZone", controlsRoot.transform);
            RectTransform lzRt = lookZone.GetComponent<RectTransform>();
            lzRt.anchorMin = new Vector2(0.46f, 0f);
            lzRt.anchorMax = new Vector2(1f, 0.78f);
            lzRt.offsetMin = Vector2.zero;
            lzRt.offsetMax = Vector2.zero;
            Image lzImg = lookZone.AddComponent<Image>();
            lzImg.color = new Color(0f, 0f, 0f, 0f);
            lzImg.raycastTarget = true;
            lookZone.AddComponent<MobileTouchLookPad>();

            // 2. Left-Half Floating Joystick Touch Area
            GameObject joyArea = CreateUi("JoystickTouchArea", controlsRoot.transform);
            RectTransform jaRt = joyArea.GetComponent<RectTransform>();
            jaRt.anchorMin = new Vector2(0f, 0f);
            jaRt.anchorMax = new Vector2(0.46f, 0.72f);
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
            jbRt.anchoredPosition = new Vector2(174f, 168f);
            jbRt.sizeDelta = new Vector2(246f, 246f);
            Image jbImg = joyBase.AddComponent<Image>();
            jbImg.sprite = spJoyBase;
            jbImg.preserveAspect = true;
            jbImg.raycastTarget = false;
            CanvasGroup jbCg = joyBase.AddComponent<CanvasGroup>();
            jbCg.alpha = 0.90f;
            jbCg.blocksRaycasts = false;

            GameObject joyKnob = CreateUi("JoystickKnob", joyBase.transform);
            RectTransform jkRt = joyKnob.GetComponent<RectTransform>();
            jkRt.anchorMin = jkRt.anchorMax = new Vector2(0.5f, 0.5f);
            jkRt.pivot = new Vector2(0.5f, 0.5f);
            jkRt.anchoredPosition = Vector2.zero;
            jkRt.sizeDelta = new Vector2(104f, 104f);
            Image jkImg = joyKnob.AddComponent<Image>();
            jkImg.sprite = spJoyKnob;
            jkImg.preserveAspect = true;
            jkImg.raycastTarget = false;

            // Subtle Auto-Sprint Pill right above joystick ring (lights up when pushed to outer edge!)
            GameObject sprintBadge = CreateUi("AutoSprintBadge", joyBase.transform);
            RectTransform sbRt = sprintBadge.GetComponent<RectTransform>();
            sbRt.anchorMin = sbRt.anchorMax = new Vector2(0.5f, 1f);
            sbRt.pivot = new Vector2(0.5f, 0f);
            sbRt.anchoredPosition = new Vector2(0f, 8f);
            sbRt.sizeDelta = new Vector2(142f, 30f);
            Image sbImg = sprintBadge.AddComponent<Image>();
            sbImg.sprite = spDarkInput;
            sbImg.type = Image.Type.Sliced;
            sbImg.pixelsPerUnitMultiplier = 1.8f;
            sbImg.raycastTarget = false;
            TMP_Text sbTmp = CreateTmp("Label", sprintBadge.transform, "CHẠY NHANH", fontTitle, 13f, GoldText, TextAlignmentOptions.Center);
            Stretch(sbTmp.gameObject);
            sprintBadge.SetActive(false);

            joystick.Configure(jbRt, jkRt, jbCg, jbImg, sprintBadge);

            // 3. THIEF RIGHT-THUMB ERGONOMIC ARC PAD (7 Dark Orchard Glass Touch Buttons)
            GameObject thiefPad = CreateUi("ThiefMobilePad", controlsRoot.transform);
            Stretch(thiefPad);

            CreateMobileTouchButton("Btn_Harvest", thiefPad.transform, spBtnPrimary, icMango, spRipple,
                "HÁI XOÀI", new Vector2(-112f, 114f), 146f, 76f, fontTitle,
                MobileActionId.ThiefHarvest, toggleMode: false, sfx: UISoundType.Confirm);

            CreateMobileTouchButton("Btn_Interact", thiefPad.transform, spBtnGlass, icInteract, spRipple,
                "LEO / NHẶT", new Vector2(-254f, 88f), 108f, 56f, fontBold,
                MobileActionId.ThiefInteract, toggleMode: false, sfx: UISoundType.Click);

            CreateMobileTouchButton("Btn_Jump", thiefPad.transform, spBtnGlass, icJump, spRipple,
                "NHẢY", new Vector2(-98f, 268f), 112f, 58f, fontBold,
                MobileActionId.Jump, toggleMode: false, sfx: UISoundType.Click);

            CreateMobileTouchButton("Btn_Sprint", thiefPad.transform, spBtnGlass, icSpeed, spRipple,
                "CHẠY", new Vector2(-220f, 224f), 96f, 50f, fontBold,
                MobileActionId.Sprint, toggleMode: true, sfx: UISoundType.Click);

            CreateMobileTouchButton("Btn_Crouch", thiefPad.transform, spBtnGlass, icCrouch, spRipple,
                "CÚI / NÚP", new Vector2(-342f, 158f), 94f, 50f, fontBold,
                MobileActionId.Crouch, toggleMode: true, sfx: UISoundType.Click);

            CreateMobileTouchButton("Btn_Rescue", thiefPad.transform, spBtnGlass, icRescue, spRipple,
                "GIẢI CỨU", new Vector2(-210f, 338f), 88f, 46f, fontBold,
                MobileActionId.ThiefRescue, toggleMode: false, sfx: UISoundType.Confirm);

            CreateMobileTouchButton("Btn_Drop", thiefPad.transform, spBtnGlass, icDrop, spRipple,
                "THẢ XOÀI", new Vector2(-94f, 390f), 84f, 44f, fontBold,
                MobileActionId.ThiefDropMango, toggleMode: false, sfx: UISoundType.Back);

            // 4. OWNER RIGHT-THUMB ERGONOMIC ARC PAD (Attack + Carry + 3 Radial Cooldown Skills!)
            GameObject ownerPad = CreateUi("OwnerMobilePad", controlsRoot.transform);
            Stretch(ownerPad);

            CreateMobileTouchButton("Btn_Attack", ownerPad.transform, spBtnPrimary, icAttack, spRipple,
                "ĐÁNH / BẮT", new Vector2(-112f, 114f), 146f, 78f, fontTitle,
                MobileActionId.OwnerAttack, toggleMode: false, sfx: UISoundType.Confirm);

            CreateMobileTouchButton("Btn_Carry", ownerPad.transform, spBtnGlass, icCarry, spRipple,
                "TRÓI CÂY", new Vector2(-254f, 88f), 108f, 56f, fontBold,
                MobileActionId.OwnerCarryInteract, toggleMode: false, sfx: UISoundType.Click);

            MobileActionButton btnSlipper = CreateMobileSkillButton("Btn_Skill_Slipper", ownerPad.transform, spBtnGlass, icSlipper, spRipple,
                spBarFill, spCircleGold, "NÉM DÉP", "3", new Vector2(-98f, 270f), 110f, fontTitle, fontBold, MobileActionId.OwnerSkillSlipper);

            MobileActionButton btnDog = CreateMobileSkillButton("Btn_Skill_Dog", ownerPad.transform, spBtnGlass, icDog, spRipple,
                spBarFill, spCircleGold, "THẢ CHÓ", "2", new Vector2(-224f, 228f), 110f, fontTitle, fontBold, MobileActionId.OwnerSkillDog);

            MobileActionButton btnTrap = CreateMobileSkillButton("Btn_Skill_Trap", ownerPad.transform, spBtnGlass, icTrap, spRipple,
                spBarFill, spCircleGold, "ĐẶT BẪY", "1", new Vector2(-340f, 154f), 110f, fontTitle, fontBold, MobileActionId.OwnerSkillTrap);

            // 5. Sleek Preview Mode Pill (Top-Center bottom of notch — hidden in real gameplay, shown in PC Preview!)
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

            // Default hidden on PC until Mobile/Simulator/Preview enables it!
            ownerPad.SetActive(false);
            controlsRoot.SetActive(false);

            controller.Configure(controlsRoot, thiefPad, ownerPad, previewPill, ppTxt, btnTrap, btnDog, btnSlipper);

            Directory.CreateDirectory(Path.GetDirectoryName(MobilePrefabPath) ?? "Assets/Prefabs/UI");
            PrefabUtility.SaveAsPrefabAsset(root, MobilePrefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            Debug.Log("[MobileAndJuiceUIBuilder] Built & saved " + MobilePrefabPath);
        }

        private static MobileActionButton CreateMobileTouchButton(
            string name, Transform parent, Sprite bgSprite, Sprite iconSprite, Sprite rippleSprite,
            string label, Vector2 bottomRightPos, float diameter, float iconSize, TMP_FontAsset labelFont,
            MobileActionId actionId, bool toggleMode, UISoundType sfx)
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
            RectTransform ripRt = ripGo.GetComponent<RectTransform>();
            ripRt.anchorMin = ripRt.anchorMax = new Vector2(0.5f, 0.5f);
            ripRt.sizeDelta = new Vector2(diameter * 1.05f, diameter * 1.05f);
            Image ripImg = ripGo.AddComponent<Image>();
            ripImg.sprite = rippleSprite;
            ripImg.preserveAspect = true;
            ripImg.raycastTarget = false;
            ripGo.SetActive(false);

            GameObject icGo = CreateUi("Icon", go.transform);
            RectTransform icRt = icGo.GetComponent<RectTransform>();
            icRt.anchorMin = icRt.anchorMax = new Vector2(0.5f, 0.5f);
            icRt.anchoredPosition = new Vector2(0f, 8f);
            icRt.sizeDelta = new Vector2(iconSize, iconSize);
            Image icImg = icGo.AddComponent<Image>();
            icImg.sprite = iconSprite;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            TMP_Text lbl = CreateTmp("Label", go.transform, label, labelFont, diameter >= 130f ? 14.5f : 11.5f, CreamText, TextAlignmentOptions.Center);
            RectTransform lRt = lbl.rectTransform;
            lRt.anchorMin = lRt.anchorMax = new Vector2(0.5f, 0f);
            lRt.pivot = new Vector2(0.5f, 0f);
            lRt.anchoredPosition = new Vector2(0f, diameter >= 130f ? 14f : 9f);
            lRt.sizeDelta = new Vector2(diameter + 24f, 22f);
            AddShadow(lbl.gameObject);

            MobileActionButton btn = go.AddComponent<MobileActionButton>();
            btn.Configure(actionId, toggleMode, bg, icImg, ripImg, null, null, sfx);
            return btn;
        }

        private static MobileActionButton CreateMobileSkillButton(
            string name, Transform parent, Sprite bgSprite, Sprite iconSprite, Sprite rippleSprite,
            Sprite fillSprite, Sprite keycapSprite, string label, string keyNum,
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
            icRt.sizeDelta = new Vector2(56f, 56f);
            Image icImg = icGo.AddComponent<Image>();
            icImg.sprite = iconSprite;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            // Radial dark cooldown sweep over the skill icon
            GameObject cdGo = CreateUi("CooldownFill", go.transform);
            RectTransform cdRt = cdGo.GetComponent<RectTransform>();
            cdRt.anchoredPosition = Vector2.zero;
            cdRt.sizeDelta = new Vector2(diameter - 12f, diameter - 12f);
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

            // Small golden skill number badge on top-left rim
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

            // Live status/cooldown label at bottom of circle
            TMP_Text statusTmp = CreateTmp("StatusText", go.transform, label, fontBold, 11.5f, EmeraldText, TextAlignmentOptions.Center);
            RectTransform stRt = statusTmp.rectTransform;
            stRt.anchorMin = stRt.anchorMax = new Vector2(0.5f, 0f);
            stRt.pivot = new Vector2(0.5f, 0f);
            stRt.anchoredPosition = new Vector2(0f, 10f);
            stRt.sizeDelta = new Vector2(diameter + 16f, 22f);
            AddShadow(statusTmp.gameObject);

            MobileActionButton btn = go.AddComponent<MobileActionButton>();
            btn.Configure(actionId, toggleMode: false, bg, icImg, ripImg, cdImg, statusTmp, UISoundType.Confirm);
            return btn;
        }

        // =========================================================================
        // 4. ADD SafeAreaFitter + UIEnablePopTransition TO RoleHUD.prefab
        // =========================================================================
        private static void UpgradeRoleHudWithSafeAreaAndPopJuice()
        {
            if (!File.Exists(RoleHudPrefabPath)) return;

            GameObject root = PrefabUtility.LoadPrefabContents(RoleHudPrefabPath);
            try
            {
                // Add SafeAreaFitter directly to OwnerHUD & ThiefHUD (preserves exact hierarchy paths!)
                foreach (string hudName in new[] { "OwnerHUD", "ThiefHUD" })
                {
                    Transform hud = root.transform.Find(hudName);
                    if (hud == null) continue;
                    if (hud.GetComponent<SafeAreaFitter>() == null)
                        hud.gameObject.AddComponent<SafeAreaFitter>();

                    AttachPop(hud.Find("Notifications/WarningBanner"), 0.22f, 0.92f, 1.35f, new Vector2(0f, 18f), withSound: false);
                    AttachPop(hud.Find("Notifications/ActionBanner"), 0.22f, 0.92f, 1.25f, new Vector2(0f, 14f), withSound: false);
                }

                AttachPop(root.transform.Find("ThiefHUD/Interaction/PromptCard"), 0.19f, 0.92f, 1.35f, new Vector2(0f, -16f), withSound: false);

                PrefabUtility.SaveAsPrefabAsset(root, RoleHudPrefabPath);
                Debug.Log("[MobileAndJuiceUIBuilder] Added SafeAreaFitter & pop transitions to RoleHUD.prefab.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // =========================================================================
        // 5. ADD POPUP TRANSITIONS + MobileControlsHUD INSTANCE IN GameScene.unity
        // =========================================================================
        private static void UpgradeGameSceneWithPopJuiceAndMobilePrefab()
        {
            if (!File.Exists(GameScenePath)) return;

            Scene active = SceneManager.GetActiveScene();
            bool needOpen = !string.Equals(active.path, GameScenePath, StringComparison.OrdinalIgnoreCase);
            string prevPath = active.path;
            Scene gameScene = needOpen
                ? EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single)
                : active;

            GameObject cardUi = null;
            GameObject matchSys = null;
            GameObject existingMobile = null;
            foreach (GameObject r in gameScene.GetRootGameObjects())
            {
                if (r.name == "ThiefCardSelectionUI") cardUi = r;
                else if (r.name == "MatchResultSystem") matchSys = r;
                else if (r.name == "MobileControlsHUD") existingMobile = r;
            }

            // Smooth pop-in entrance for Online 4-Card Selection board
            if (cardUi != null)
                AttachPop(cardUi.transform.Find("Canvas/Panel/WoodCardBoard"), 0.26f, 0.90f, 1.45f, new Vector2(0f, -26f), withSound: true);

            // Smooth pop-in entrance for all 4 Online Win/Lose result cards
            if (matchSys != null)
            {
                foreach (string panelName in new[] { "ThiefVictory", "ThiefDefeat", "OwnerVictory", "OwnerDefeat" })
                    AttachPop(matchSys.transform.Find(panelName + "/WoodResultCard"), 0.30f, 0.88f, 1.60f, new Vector2(0f, -32f), withSound: true);
            }

            // Place or refresh MobileControlsHUD prefab instance cleanly in GameScene
            GameObject mobilePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MobilePrefabPath);
            if (mobilePrefab != null)
            {
                if (existingMobile != null)
                    UnityEngine.Object.DestroyImmediate(existingMobile);

                PrefabUtility.InstantiatePrefab(mobilePrefab, gameScene);
            }

            EditorSceneManager.MarkSceneDirty(gameScene);
            EditorSceneManager.SaveScene(gameScene);
            Debug.Log("[MobileAndJuiceUIBuilder] Upgraded GameScene.unity with popup transitions & MobileControlsHUD prefab.");

            if (needOpen && !string.IsNullOrEmpty(prevPath) && File.Exists(prevPath))
                EditorSceneManager.OpenScene(prevPath, OpenSceneMode.Single);
        }

        private static void AttachPop(Transform target, float dur, float startScale, float overshoot, Vector2 slideOffset, bool withSound)
        {
            if (target == null) return;
            UIEnablePopTransition pop = target.GetComponent<UIEnablePopTransition>() ?? target.gameObject.AddComponent<UIEnablePopTransition>();
            pop.Configure(dur, startScale, overshoot, slideOffset, withSound);
        }

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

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
            sh.effectColor = new Color(0.10f, 0.04f, 0.01f, 0.94f);
            sh.effectDistance = new Vector2(0f, -1.8f);
        }
    }
}
#endif
