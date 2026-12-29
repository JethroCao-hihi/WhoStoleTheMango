#if UNITY_EDITOR
using System;
using System.IO;
using MangoHeist.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MangoHeist.EditorTools
{
    /// <summary>
    /// Idempotent Dark Orchard Glass builder for all Online GameScene UI:
    /// 1) RoleHUD.prefab (CanvasScaler 1920x1080 + OwnerHUD + ThiefHUD + custom icons)
    /// 2) GameScene.unity (Revert broken RoleHUD overrides + ThiefCardSelectionUI +
    ///    4 MatchResultSystem Win/Lose panels + SpectatorMode).
    /// Pure presentation/UI only — zero gameplay or Photon netcode modifications.
    /// </summary>
    public static class OnlineGameUIBuilder
    {
        private const string RoleHudPrefabPath = "Assets/Prefabs/UI/RoleHUD.prefab";
        private const string GameScenePath = "Assets/Scenes/phan MInh/GameScene.unity";
        private const string WoodDir = "Assets/_Project/Resources/UI_Wood/";
        private const string CartoonDir = "Assets/_Project/Resources/UI_Cartoon/";
        private const string DataDir = "Assets/_Project/Data/UI/";
        private const string AutoRunPrefKey = "WSTM_OnlineGameUIBuilder_AutoRun_v1";

        private static readonly Color CreamText = new Color(0.99f, 0.96f, 0.89f, 1f);
        private static readonly Color MutedCream = new Color(0.86f, 0.80f, 0.69f, 0.95f);
        private static readonly Color GoldText = new Color(1f, 0.86f, 0.36f, 1f);
        private static readonly Color EmeraldText = new Color(0.36f, 0.90f, 0.62f, 1f);
        private static readonly Color CoralText = new Color(1f, 0.52f, 0.46f, 1f);
        private static readonly Color DarkBrownText = new Color(0.24f, 0.12f, 0.02f, 1f);

        private sealed class ThemeAssets
        {
            public TMP_FontAsset fontTitle;
            public TMP_FontAsset fontTitleBold;
            public TMP_FontAsset fontBodyBold;
            public TMP_FontAsset fontBodySemi;

            public Sprite darkCard;
            public Sprite darkInput;
            public Sprite darkTile;
            public Sprite ribbon;
            public Sprite branch;
            public Sprite sunburst;
            public Sprite sliderTrack;
            public Sprite barFill;

            public Sprite btnGreen;
            public Sprite btnGold;
            public Sprite btnOrange;
            public Sprite btnRed;
            public Sprite btnBlue;
            public Sprite circleGold;
            public Sprite circleRed;

            public Sprite icOwner;
            public Sprite icThief;
            public Sprite icTrap;
            public Sprite icDog;
            public Sprite icSlipper;
            public Sprite icMango;
            public Sprite icClock;
            public Sprite icHeart;
            public Sprite icTarget;
            public Sprite icTrophy;
            public Sprite icExit;
            public Sprite icCardSpeed;
            public Sprite icCardShield;
            public Sprite icCardStamina;
            public Sprite icCardVault;

            public UIButtonJuiceConfig juiceConfig;
        }

        [InitializeOnLoadMethod]
        private static void RunOnceAfterScriptCompile()
        {
            // Never run inside MPPM Read-Only Virtual Players or during Play Mode.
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
                    Debug.LogError("[OnlineGameUIBuilder] Auto-build error: " + ex);
                }
            };
        }

        [MenuItem("Tools/WhoStoleTheMango/UI/4. Build Online HUD & GameScene UI (Owner + Thief + Result)")]
        public static void BuildAllMenu()
        {
            BuildAll(interactive: true);
        }

        public static void BuildAll(bool interactive)
        {
            if (EditorApplication.isPlaying)
            {
                if (interactive)
                    EditorUtility.DisplayDialog("Đang chạy Play Mode", "Hãy tắt Play Mode trước khi cập nhật UI Online.", "OK");
                return;
            }

            ThemeAssets a = LoadThemeAssets();
            BuildRoleHudPrefab(a);
            BuildGameSceneUi(a);

            AssetDatabase.SaveAssets();
            OnlineTestHelperWindow.SyncAllFusionMppmDependencies(forceReimport: true);
            Debug.Log("[OnlineGameUIBuilder] DONE! Đã nâng cấp RoleHUD (OwnerHUD + ThiefHUD) và toàn bộ UI GameScene (4 Thẻ + 4 Bảng Thắng/Thua + SpectatorMode)!");
        }

        private static ThemeAssets LoadThemeAssets()
        {
            var a = new ThemeAssets
            {
                fontTitle = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-ExtraBold SDF.asset"),
                fontTitleBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Baloo2-Bold SDF.asset"),
                fontBodyBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Nunito-Bold SDF.asset"),
                fontBodySemi = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Fonts/Nunito-SemiBold SDF.asset"),

                darkCard = LoadSprite(WoodDir + "UI_DarkGlassCard.png"),
                darkInput = LoadSprite(WoodDir + "UI_DarkGlassInput.png"),
                darkTile = LoadSprite(WoodDir + "UI_DarkLevelTile.png"),
                ribbon = LoadSprite(WoodDir + "UI_HeaderRibbon.png"),
                branch = LoadSprite(WoodDir + "UI_MangoCornerBranch.png"),
                sunburst = LoadSprite(WoodDir + "UI_SunburstGlow.png"),
                sliderTrack = LoadSprite(WoodDir + "UI_SliderTrack.png"),
                barFill = LoadSprite(WoodDir + "UI_BarFill.png"),

                btnGreen = LoadSprite(WoodDir + "UI_Wood_Btn_Green.png"),
                btnGold = LoadSprite(WoodDir + "UI_Wood_Btn_Gold.png"),
                btnOrange = LoadSprite(WoodDir + "UI_Wood_Btn_Orange.png"),
                btnRed = LoadSprite(WoodDir + "UI_Wood_Btn_Red.png"),
                btnBlue = LoadSprite(CartoonDir + "UI_Cartoon_Btn_Blue.png"),
                circleGold = LoadSprite(WoodDir + "UI_Wood_Btn_Circle.png"),
                circleRed = LoadSprite(WoodDir + "UI_Wood_Btn_Circle_Red.png"),

                icOwner = LoadSprite(WoodDir + "Icon_Avatar_Owner.png"),
                icThief = LoadSprite(WoodDir + "Icon_Avatar_Thief.png"),
                icTrap = LoadSprite(WoodDir + "Icon_Skill_Trap.png"),
                icDog = LoadSprite(WoodDir + "Icon_Skill_Dog.png"),
                icSlipper = LoadSprite(WoodDir + "Icon_Skill_Slipper.png"),
                icMango = LoadSprite(WoodDir + "Icon_Mango.png"),
                icClock = LoadSprite(WoodDir + "Icon_Clock.png"),
                icHeart = LoadSprite(WoodDir + "Icon_Heart.png"),
                icTarget = LoadSprite(WoodDir + "Icon_ThiefTarget.png"),
                icTrophy = LoadSprite(WoodDir + "Icon_Trophy.png"),
                icExit = LoadSprite(WoodDir + "Icon_Exit.png"),
                icCardSpeed = LoadSprite(WoodDir + "Icon_Card_Speed.png"),
                icCardShield = LoadSprite(WoodDir + "Icon_Card_Shield.png"),
                icCardStamina = LoadSprite(WoodDir + "Icon_Card_Stamina.png"),
                icCardVault = LoadSprite(WoodDir + "Icon_Card_Vault.png"),

                juiceConfig = AssetDatabase.LoadAssetAtPath<UIButtonJuiceConfig>(DataDir + "UIButtonJuiceConfig.asset")
            };

            if (a.fontTitleBold == null) a.fontTitleBold = a.fontTitle;
            if (a.fontBodyBold == null) a.fontBodyBold = a.fontTitleBold;
            if (a.fontBodySemi == null) a.fontBodySemi = a.fontBodyBold;
            if (a.btnBlue == null) a.btnBlue = a.btnGold;
            return a;
        }

        private static Sprite LoadSprite(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

        // =========================================================================
        // PART 1: ROLEHUD.PREFAB (OWNERHUD + THIEFHUD)
        // =========================================================================
        private static void BuildRoleHudPrefab(ThemeAssets a)
        {
            if (!File.Exists(RoleHudPrefabPath))
            {
                Debug.LogError("[OnlineGameUIBuilder] Không tìm thấy " + RoleHudPrefabPath);
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(RoleHudPrefabPath);
            try
            {
                Canvas canvas = root.GetComponent<Canvas>();
                if (canvas != null)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 10;
                }

                CanvasScaler cs = root.GetComponent<CanvasScaler>();
                if (cs != null)
                {
                    cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    cs.referenceResolution = new Vector2(1920f, 1080f);
                    cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    cs.matchWidthOrHeight = 0.5f;
                }

                Transform ownerHud = root.transform.Find("OwnerHUD");
                if (ownerHud != null)
                    PolishOwnerHud(ownerHud, a);

                Transform thiefHud = root.transform.Find("ThiefHUD");
                if (thiefHud != null)
                    BuildThiefHud(thiefHud, a);

                PrefabUtility.SaveAsPrefabAsset(root, RoleHudPrefabPath);
                Debug.Log("[OnlineGameUIBuilder] Saved RoleHUD.prefab (OwnerHUD + ThiefHUD).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void PolishOwnerHud(Transform ownerHud, ThemeAssets a)
        {
            // Ensure generous TMP line-heights across OwnerHUD so Baloo2-ExtraBold never clips on Ellipsis.
            Transform ownerInfo = ownerHud.Find("OwnerInfo");
            if (ownerInfo != null)
            {
                SetTextRect(ownerInfo.Find("RoleTag"), new Vector2(92f, -13f), new Vector2(-106f, 24f));
                SetTextRect(ownerInfo.Find("PayerName"), new Vector2(92f, 14f), new Vector2(-106f, 38f));
            }

            Transform trackPanel = ownerHud.Find("ThiefTrackingPanel");
            if (trackPanel != null)
            {
                SetTextRect(trackPanel.Find("TrackerHeader"), new Vector2(6f, 0f), new Vector2(-12f, 24f));
                for (int i = 1; i <= 4; i++)
                {
                    Transform slot = trackPanel.Find("Thief_0" + i);
                    if (slot == null) continue;
                    SetTextRect(slot.Find("NamePlayerThief"), new Vector2(68f, -7f), new Vector2(-80f, 28f));
                    SetTextRect(slot.Find("State"), new Vector2(68f, 8f), new Vector2(-80f, 24f));
                }
            }

            Transform gInfo = ownerHud.Find("GardenInfo");
            if (gInfo != null)
            {
                Transform timer = gInfo.Find("Timer");
                if (timer != null)
                {
                    RectTransform rt = timer.GetComponent<RectTransform>();
                    rt.anchoredPosition = new Vector2(-28f, -17f);
                    rt.sizeDelta = new Vector2(134f, 42f);
                }
                Transform mTxt = gInfo.Find("ProgressText");
                if (mTxt != null)
                {
                    RectTransform rt = mTxt.GetComponent<RectTransform>();
                    rt.sizeDelta = new Vector2(124f, 36f);
                }
                Transform tCnt = gInfo.Find("ProgressText (1)");
                if (tCnt != null)
                {
                    RectTransform rt = tCnt.GetComponent<RectTransform>();
                    rt.sizeDelta = new Vector2(114f, 38f);
                }
            }

            Transform abPanel = ownerHud.Find("AbilityPanel");
            if (abPanel != null)
            {
                for (int i = 1; i <= 3; i++)
                {
                    Transform sk = abPanel.Find("Skill_0" + i);
                    if (sk == null) continue;
                    Transform sName = sk.Find("SkillName");
                    if (sName != null)
                    {
                        RectTransform rt = sName.GetComponent<RectTransform>();
                        rt.anchoredPosition = new Vector2(0f, 28f);
                        rt.sizeDelta = new Vector2(-10f, 26f);
                    }
                    Transform cdTxt = sk.Find("Text (TMP)");
                    if (cdTxt != null)
                    {
                        RectTransform rt = cdTxt.GetComponent<RectTransform>();
                        rt.anchoredPosition = new Vector2(0f, 7f);
                        rt.sizeDelta = new Vector2(-10f, 24f);
                    }
                }
            }
        }

        private static void BuildThiefHud(Transform thiefHud, ThemeAssets a)
        {
            // 1. TOP-LEFT: PlayerInfo (356x136 Dark Orchard Glass + Portrait + 3 Ruby Hearts + Stamina)
            Transform pInfo = thiefHud.Find("PlayerInfo");
            if (pInfo != null)
            {
                RectTransform piRt = pInfo.GetComponent<RectTransform>();
                piRt.anchorMin = piRt.anchorMax = new Vector2(0f, 1f);
                piRt.pivot = new Vector2(0f, 1f);
                piRt.anchoredPosition = new Vector2(24f, -20f);
                piRt.sizeDelta = new Vector2(356f, 136f);
                SetSlicedImage(pInfo, a.darkCard, 1.6f, Color.white);

                DestroyChildIfExists(pInfo, "AvatarRing");
                DestroyChildIfExists(pInfo, "RoleTag");

                GameObject ringGo = CreateUi("AvatarRing", pInfo);
                ringGo.transform.SetAsFirstSibling();
                RectTransform ringRt = ringGo.GetComponent<RectTransform>();
                ringRt.anchorMin = ringRt.anchorMax = new Vector2(0f, 0.5f);
                ringRt.pivot = new Vector2(0f, 0.5f);
                ringRt.anchoredPosition = new Vector2(14f, 0f);
                ringRt.sizeDelta = new Vector2(72f, 72f);
                Image ringImg = ringGo.AddComponent<Image>();
                ringImg.sprite = a.circleGold;
                ringImg.preserveAspect = true;
                ringImg.raycastTarget = false;

                Transform pAv = pInfo.Find("PlayerAvatar");
                if (pAv != null)
                {
                    RectTransform avRt = pAv.GetComponent<RectTransform>();
                    avRt.anchorMin = avRt.anchorMax = new Vector2(0f, 0.5f);
                    avRt.pivot = new Vector2(0f, 0.5f);
                    avRt.anchoredPosition = new Vector2(21f, 1f);
                    avRt.sizeDelta = new Vector2(58f, 58f);
                    Image avImg = pAv.GetComponent<Image>();
                    if (avImg != null)
                    {
                        avImg.sprite = a.icThief;
                        avImg.type = Image.Type.Simple;
                        avImg.preserveAspect = true;
                        avImg.color = Color.white;
                        avImg.raycastTarget = false;
                    }
                }

                TMP_Text roleTag = CreateTmp("RoleTag", pInfo, "TRỘM XOÀI", a.fontTitle, 12.5f, EmeraldText, TextAlignmentOptions.MidlineLeft);
                roleTag.characterSpacing = 2.5f;
                RectTransform rtTag = roleTag.rectTransform;
                rtTag.anchorMin = new Vector2(0f, 1f);
                rtTag.anchorMax = new Vector2(1f, 1f);
                rtTag.pivot = new Vector2(0f, 1f);
                rtTag.anchoredPosition = new Vector2(98f, -10f);
                rtTag.sizeDelta = new Vector2(-112f, 22f);

                Transform pName = pInfo.Find("PlayerName");
                if (pName != null)
                {
                    RectTransform pnRt = pName.GetComponent<RectTransform>();
                    pnRt.anchorMin = new Vector2(0f, 1f);
                    pnRt.anchorMax = new Vector2(1f, 1f);
                    pnRt.pivot = new Vector2(0f, 1f);
                    pnRt.anchoredPosition = new Vector2(98f, -29f);
                    pnRt.sizeDelta = new Vector2(-112f, 34f);
                    TMP_Text pnTmp = pName.GetComponent<TMP_Text>();
                    StyleTmp(pnTmp, a.fontTitle, 20f, CreamText, TextAlignmentOptions.MidlineLeft, singleLineEllipsis: true);
                    pnTmp.text = "Trộm Xoài";
                }

                // HealthPanel (3 glossy ruby hearts)
                Transform hpPanel = pInfo.Find("HealthPanel");
                if (hpPanel != null)
                {
                    RemoveLayoutGroups(hpPanel);
                    RectTransform hpRt = hpPanel.GetComponent<RectTransform>();
                    hpRt.anchorMin = hpRt.anchorMax = new Vector2(0f, 1f);
                    hpRt.pivot = new Vector2(0f, 1f);
                    hpRt.anchoredPosition = new Vector2(98f, -66f);
                    hpRt.sizeDelta = new Vector2(118f, 30f);
                    ClearBackgroundImage(hpPanel);

                    string[] hNames = { "Heart_01", "Heart_02", "Heart_03" };
                    for (int i = 0; i < hNames.Length; i++)
                    {
                        Transform h = hpPanel.Find(hNames[i]);
                        if (h == null) continue;
                        RectTransform hRt = h.GetComponent<RectTransform>();
                        hRt.anchorMin = hRt.anchorMax = new Vector2(0f, 0.5f);
                        hRt.pivot = new Vector2(0f, 0.5f);
                        hRt.anchoredPosition = new Vector2(i * 34f, 0f);
                        hRt.sizeDelta = new Vector2(28f, 28f);
                        ApplyHeartGraphic(h, a.icHeart);
                    }
                }

                // StaminaPanel/Slider
                Transform stPanel = pInfo.Find("StaminaPanel");
                if (stPanel != null)
                {
                    RectTransform stRt = stPanel.GetComponent<RectTransform>();
                    stRt.anchorMin = stRt.anchorMax = new Vector2(0f, 0f);
                    stRt.pivot = new Vector2(0f, 0f);
                    stRt.anchoredPosition = new Vector2(98f, 15f);
                    stRt.sizeDelta = new Vector2(238f, 18f);
                    ClearBackgroundImage(stPanel);

                    Transform sld = stPanel.Find("Slider");
                    if (sld != null)
                    {
                        Stretch(sld.gameObject);
                        StyleProgressSlider(sld, a.sliderTrack, a.barFill, new Color(0.98f, 0.78f, 0.16f, 1f), 1.8f);
                    }
                }

                // Update ThiefPlayerInfoUI heart colors so custom ruby heart renders with glossy highlight!
                ThiefPlayerInfoUI pInfoComp = pInfo.GetComponent<ThiefPlayerInfoUI>();
                if (pInfoComp != null)
                {
                    SerializedObject so = new SerializedObject(pInfoComp);
                    so.FindProperty("fullHeartColor").colorValue = Color.white;
                    so.FindProperty("emptyHeartColor").colorValue = new Color(0.24f, 0.22f, 0.26f, 0.36f);
                    so.FindProperty("downedHeartColor").colorValue = new Color(0.55f, 0.20f, 0.20f, 0.65f);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 2. LEFT COLUMN: TeammatePanel (Below PlayerInfo)
            Transform tmPanel = thiefHud.Find("TeammatePanel");
            if (tmPanel != null)
            {
                RemoveLayoutGroups(tmPanel);
                RectTransform tmRt = tmPanel.GetComponent<RectTransform>();
                tmRt.anchorMin = tmRt.anchorMax = new Vector2(0f, 1f);
                tmRt.pivot = new Vector2(0f, 1f);
                tmRt.anchoredPosition = new Vector2(24f, -170f);
                tmRt.sizeDelta = new Vector2(332f, 260f);
                ClearBackgroundImage(tmPanel);

                DestroyChildIfExists(tmPanel, "TeammateHeader");
                TMP_Text hdr = CreateTmp("TeammateHeader", tmPanel, "ĐỒNG ĐỘI TRỘM XOÀI", a.fontTitle, 12.5f, new Color(0.95f, 0.85f, 0.62f, 0.92f), TextAlignmentOptions.MidlineLeft);
                hdr.transform.SetAsFirstSibling();
                hdr.characterSpacing = 2.5f;
                RectTransform hRt = hdr.rectTransform;
                hRt.anchorMin = new Vector2(0f, 1f);
                hRt.anchorMax = new Vector2(1f, 1f);
                hRt.pivot = new Vector2(0f, 1f);
                hRt.anchoredPosition = new Vector2(6f, 0f);
                hRt.sizeDelta = new Vector2(-12f, 24f);

                string[] slotNames = { "Teammate_01", "Teammate_02", "Teammate_01 (2)" };
                for (int i = 0; i < slotNames.Length; i++)
                {
                    Transform slot = tmPanel.Find(slotNames[i]);
                    if (slot == null) continue;
                    StyleTeammateCard(slot, new Vector2(0f, -28f - i * 76f), new Vector2(332f, 68f), a);
                }

                ThiefTeammatePanelUI tmComp = tmPanel.GetComponent<ThiefTeammatePanelUI>();
                if (tmComp != null)
                {
                    SerializedObject so = new SerializedObject(tmComp);
                    so.FindProperty("fullHeartColor").colorValue = Color.white;
                    so.FindProperty("emptyHeartColor").colorValue = new Color(0.24f, 0.22f, 0.26f, 0.36f);
                    so.FindProperty("downedHeartColor").colorValue = new Color(0.55f, 0.20f, 0.20f, 0.65f);
                    so.FindProperty("normalConditionColor").colorValue = EmeraldText;
                    so.FindProperty("downedConditionColor").colorValue = GoldText;
                    so.FindProperty("capturedConditionColor").colorValue = CoralText;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 3. TOP-RIGHT: Inventory (338x150 Dark Orchard Glass — Bag + Team Goal Bar!)
            Transform inv = thiefHud.Find("Inventory");
            if (inv != null)
            {
                RectTransform invRt = inv.GetComponent<RectTransform>();
                invRt.anchorMin = invRt.anchorMax = new Vector2(1f, 1f);
                invRt.pivot = new Vector2(1f, 1f);
                invRt.anchoredPosition = new Vector2(-24f, -20f);
                invRt.sizeDelta = new Vector2(338f, 150f);
                SetSlicedImage(inv, a.darkCard, 1.6f, Color.white);

                DestroyChildIfExists(inv, "BagRowBg");
                DestroyChildIfExists(inv, "BagLabel");
                DestroyChildIfExists(inv, "TeamLabel");
                DestroyChildIfExists(inv, "TeamProgressText");

                GameObject bagBg = CreateUi("BagRowBg", inv);
                bagBg.transform.SetAsFirstSibling();
                RectTransform bbRt = bagBg.GetComponent<RectTransform>();
                bbRt.anchorMin = bbRt.anchorMax = new Vector2(0.5f, 1f);
                bbRt.pivot = new Vector2(0.5f, 1f);
                bbRt.anchoredPosition = new Vector2(0f, -14f);
                bbRt.sizeDelta = new Vector2(308f, 52f);
                SetSlicedImage(bagBg.transform, a.darkInput, 1.6f, Color.white);

                Transform mIcon = inv.Find("MangoIcon");
                if (mIcon != null)
                {
                    RectTransform miRt = mIcon.GetComponent<RectTransform>();
                    miRt.anchorMin = miRt.anchorMax = new Vector2(0f, 1f);
                    miRt.pivot = new Vector2(0f, 1f);
                    miRt.anchoredPosition = new Vector2(26f, -22f);
                    miRt.sizeDelta = new Vector2(36f, 36f);
                    Image miImg = mIcon.GetComponent<Image>();
                    if (miImg != null)
                    {
                        miImg.sprite = a.icMango;
                        miImg.type = Image.Type.Simple;
                        miImg.preserveAspect = true;
                        miImg.color = Color.white;
                        miImg.raycastTarget = false;
                    }
                }

                TMP_Text bagLbl = CreateTmp("BagLabel", inv, "TÚI XOÀI", a.fontBodyBold, 14.5f, MutedCream, TextAlignmentOptions.MidlineLeft);
                RectTransform blRt = bagLbl.rectTransform;
                blRt.anchorMin = blRt.anchorMax = new Vector2(0f, 1f);
                blRt.pivot = new Vector2(0f, 1f);
                blRt.anchoredPosition = new Vector2(70f, -26f);
                blRt.sizeDelta = new Vector2(126f, 28f);

                Transform bagCnt = inv.Find("Text (TMP)");
                if (bagCnt != null)
                {
                    RectTransform bcRt = bagCnt.GetComponent<RectTransform>();
                    bcRt.anchorMin = bcRt.anchorMax = new Vector2(1f, 1f);
                    bcRt.pivot = new Vector2(1f, 1f);
                    bcRt.anchoredPosition = new Vector2(-26f, -19f);
                    bcRt.sizeDelta = new Vector2(118f, 42f);
                    TMP_Text bcTmp = bagCnt.GetComponent<TMP_Text>();
                    StyleTmp(bcTmp, a.fontTitle, 26f, GoldText, TextAlignmentOptions.MidlineRight, singleLineEllipsis: false);
                    bcTmp.text = "0/5";
                }

                TMP_Text teamLbl = CreateTmp("TeamLabel", inv, "MỤC TIÊU ĐỘI", a.fontBodyBold, 13.5f, MutedCream, TextAlignmentOptions.MidlineLeft);
                RectTransform tlRt = teamLbl.rectTransform;
                tlRt.anchorMin = tlRt.anchorMax = new Vector2(0f, 1f);
                tlRt.pivot = new Vector2(0f, 1f);
                tlRt.anchoredPosition = new Vector2(20f, -78f);
                tlRt.sizeDelta = new Vector2(160f, 26f);

                TMP_Text teamProgTxt = CreateTmp("TeamProgressText", inv, "0/20", a.fontTitle, 21f, EmeraldText, TextAlignmentOptions.MidlineRight);
                RectTransform tpRt = teamProgTxt.rectTransform;
                tpRt.anchorMin = tpRt.anchorMax = new Vector2(1f, 1f);
                tpRt.pivot = new Vector2(1f, 1f);
                tpRt.anchoredPosition = new Vector2(-20f, -73f);
                tpRt.sizeDelta = new Vector2(114f, 36f);

                Transform tmProg = inv.Find("TeamMangoProgress");
                if (tmProg != null)
                {
                    RectTransform tmpRt = tmProg.GetComponent<RectTransform>();
                    tmpRt.anchorMin = tmpRt.anchorMax = new Vector2(0.5f, 0f);
                    tmpRt.pivot = new Vector2(0.5f, 0f);
                    tmpRt.anchoredPosition = new Vector2(0f, 16f);
                    tmpRt.sizeDelta = new Vector2(306f, 22f);
                    ClearBackgroundImage(tmProg);

                    Transform sld = tmProg.Find("Slider");
                    if (sld != null)
                    {
                        Stretch(sld.gameObject);
                        StyleProgressSlider(sld, a.sliderTrack, a.barFill, EmeraldText, 1.6f);
                    }
                }

                // Wire newly created TeamProgressText into ThiefInventoryUI!
                ThiefInventoryUI invComp = inv.GetComponent<ThiefInventoryUI>();
                if (invComp != null)
                {
                    SerializedObject so = new SerializedObject(invComp);
                    so.FindProperty("teamProgressText").objectReferenceValue = teamProgTxt;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 4. TOP-CENTER: Notifications (Transparent container + dynamic banner pills)
            Transform notifs = thiefHud.Find("Notifications");
            if (notifs != null)
            {
                RectTransform nRt = notifs.GetComponent<RectTransform>();
                nRt.anchorMin = nRt.anchorMax = new Vector2(0.5f, 1f);
                nRt.pivot = new Vector2(0.5f, 1f);
                nRt.anchoredPosition = new Vector2(0f, -20f);
                nRt.sizeDelta = new Vector2(700f, 130f);
                ClearBackgroundImage(notifs);

                Transform wTxt = notifs.Find("WarningText") ?? notifs.Find("WarningBanner/WarningText");
                Transform aTxt = notifs.Find("ActionNotification") ?? notifs.Find("ActionBanner/ActionNotification");
                if (wTxt != null) wTxt.SetParent(notifs, false);
                if (aTxt != null) aTxt.SetParent(notifs, false);
                DestroyChildIfExists(notifs, "WarningBanner");
                DestroyChildIfExists(notifs, "ActionBanner");

                GameObject wBan = CreateUi("WarningBanner", notifs);
                RectTransform wbRt = wBan.GetComponent<RectTransform>();
                wbRt.anchorMin = wbRt.anchorMax = new Vector2(0.5f, 1f);
                wbRt.pivot = new Vector2(0.5f, 1f);
                wbRt.anchoredPosition = Vector2.zero;
                wbRt.sizeDelta = new Vector2(680f, 56f);
                SetSlicedImage(wBan.transform, a.darkCard, 1.6f, new Color(1f, 0.36f, 0.32f, 0.96f));

                if (wTxt != null)
                {
                    wTxt.SetParent(wBan.transform, false);
                    Stretch(wTxt.gameObject, 20f, 4f, -20f, -4f);
                    TMP_Text wTmp = wTxt.GetComponent<TMP_Text>();
                    StyleTmp(wTmp, a.fontTitle, 19f, new Color(1f, 0.95f, 0.88f, 1f), TextAlignmentOptions.Center, singleLineEllipsis: true);
                    wTmp.enableAutoSizing = true;
                    wTmp.fontSizeMin = 13f;
                    wTmp.fontSizeMax = 19f;
                }
                wBan.SetActive(false);

                GameObject aBan = CreateUi("ActionBanner", notifs);
                RectTransform abRt = aBan.GetComponent<RectTransform>();
                abRt.anchorMin = abRt.anchorMax = new Vector2(0.5f, 1f);
                abRt.pivot = new Vector2(0.5f, 1f);
                abRt.anchoredPosition = new Vector2(0f, -64f);
                abRt.sizeDelta = new Vector2(560f, 46f);
                SetSlicedImage(aBan.transform, a.darkInput, 1.6f, Color.white);

                if (aTxt != null)
                {
                    aTxt.SetParent(aBan.transform, false);
                    Stretch(aTxt.gameObject, 18f, 4f, -18f, -4f);
                    TMP_Text aTmp = aTxt.GetComponent<TMP_Text>();
                    StyleTmp(aTmp, a.fontBodyBold, 16.5f, new Color(1f, 0.90f, 0.56f, 1f), TextAlignmentOptions.Center, singleLineEllipsis: true);
                    aTmp.enableAutoSizing = true;
                    aTmp.fontSizeMin = 12f;
                    aTmp.fontSizeMax = 16.5f;
                }
                aBan.SetActive(false);

                ThiefNotificationUI notifComp = notifs.GetComponent<ThiefNotificationUI>();
                if (notifComp != null)
                {
                    SerializedObject so = new SerializedObject(notifComp);
                    so.FindProperty("warningBannerRoot").objectReferenceValue = wBan;
                    so.FindProperty("actionBannerRoot").objectReferenceValue = aBan;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 5. BOTTOM-CENTER: Interaction Prompt Pill (Auto-hides cleanly when idle!)
            Transform inter = thiefHud.Find("Interaction");
            if (inter != null)
            {
                RectTransform iRt = inter.GetComponent<RectTransform>();
                iRt.anchorMin = iRt.anchorMax = new Vector2(0.5f, 0f);
                iRt.pivot = new Vector2(0.5f, 0f);
                iRt.anchoredPosition = new Vector2(0f, 28f);
                iRt.sizeDelta = new Vector2(450f, 108f);
                ClearBackgroundImage(inter);

                Transform keyBg = inter.Find("KeyBackground") ?? inter.Find("PromptCard/KeyBackground");
                Transform keyTxt = inter.Find("KeyText") ?? inter.Find("PromptCard/KeyText");
                Transform secTxt = inter.Find("KeyText (1)") ?? inter.Find("PromptCard/KeyText (1)");
                Transform progSld = inter.Find("Slider") ?? inter.Find("PromptCard/Slider");
                if (keyBg != null) keyBg.SetParent(inter, false);
                if (keyTxt != null) keyTxt.SetParent(inter, false);
                if (secTxt != null) secTxt.SetParent(inter, false);
                if (progSld != null) progSld.SetParent(inter, false);
                DestroyChildIfExists(inter, "PromptCard");

                GameObject card = CreateUi("PromptCard", inter);
                RectTransform cRt = card.GetComponent<RectTransform>();
                cRt.anchorMin = cRt.anchorMax = new Vector2(0.5f, 0f);
                cRt.pivot = new Vector2(0.5f, 0f);
                cRt.anchoredPosition = Vector2.zero;
                cRt.sizeDelta = new Vector2(440f, 98f);
                SetSlicedImage(card.transform, a.darkCard, 1.6f, Color.white);

                if (keyBg != null)
                {
                    keyBg.SetParent(card.transform, false);
                    RectTransform kbRt = keyBg.GetComponent<RectTransform>();
                    kbRt.anchorMin = kbRt.anchorMax = new Vector2(0f, 1f);
                    kbRt.pivot = new Vector2(0f, 1f);
                    kbRt.anchoredPosition = new Vector2(18f, -14f);
                    kbRt.sizeDelta = new Vector2(52f, 52f);
                    Image kbImg = keyBg.GetComponent<Image>();
                    if (kbImg != null)
                    {
                        kbImg.sprite = a.circleGold;
                        kbImg.type = Image.Type.Simple;
                        kbImg.preserveAspect = true;
                        kbImg.color = Color.white;
                        kbImg.raycastTarget = false;
                    }
                    TMP_Text kTmp = keyBg.GetComponentInChildren<TMP_Text>(true);
                    if (kTmp != null)
                    {
                        Stretch(kTmp.gameObject);
                        StyleTmp(kTmp, a.fontTitle, 23f, DarkBrownText, TextAlignmentOptions.Center, singleLineEllipsis: false);
                        kTmp.text = "F";
                    }
                }

                if (keyTxt != null)
                {
                    keyTxt.SetParent(card.transform, false);
                    RectTransform ktRt = keyTxt.GetComponent<RectTransform>();
                    ktRt.anchorMin = new Vector2(0f, 1f);
                    ktRt.anchorMax = new Vector2(1f, 1f);
                    ktRt.pivot = new Vector2(0f, 1f);
                    ktRt.anchoredPosition = new Vector2(82f, -13f);
                    ktRt.sizeDelta = new Vector2(-98f, 34f);
                    TMP_Text ktTmp = keyTxt.GetComponent<TMP_Text>();
                    StyleTmp(ktTmp, a.fontTitle, 20f, CreamText, TextAlignmentOptions.MidlineLeft, singleLineEllipsis: true);
                }

                if (secTxt != null)
                {
                    secTxt.SetParent(card.transform, false);
                    RectTransform stRt = secTxt.GetComponent<RectTransform>();
                    stRt.anchorMin = new Vector2(0f, 1f);
                    stRt.anchorMax = new Vector2(1f, 1f);
                    stRt.pivot = new Vector2(0f, 1f);
                    stRt.anchoredPosition = new Vector2(82f, -45f);
                    stRt.sizeDelta = new Vector2(-98f, 24f);
                    TMP_Text stTmp = secTxt.GetComponent<TMP_Text>();
                    StyleTmp(stTmp, a.fontBodyBold, 13.5f, GoldText, TextAlignmentOptions.MidlineLeft, singleLineEllipsis: true);
                }

                if (progSld != null)
                {
                    progSld.SetParent(card.transform, false);
                    RectTransform psRt = progSld.GetComponent<RectTransform>();
                    psRt.anchorMin = psRt.anchorMax = new Vector2(0.5f, 0f);
                    psRt.pivot = new Vector2(0.5f, 0f);
                    psRt.anchoredPosition = new Vector2(0f, 12f);
                    psRt.sizeDelta = new Vector2(396f, 14f);
                    StyleProgressSlider(progSld, a.sliderTrack, a.barFill, EmeraldText, 2.0f);
                }

                card.SetActive(false);

                ThiefInteractionUI interComp = inter.GetComponent<ThiefInteractionUI>();
                if (interComp != null)
                {
                    SerializedObject so = new SerializedObject(interComp);
                    so.FindProperty("promptContainerRoot").objectReferenceValue = card;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        // =========================================================================
        // PART 2: GAMESCENE.UNITY (ROLEHUD REVERT + 4 CARDS + 4 WIN/LOSE + SPECTATOR)
        // =========================================================================
        private static void BuildGameSceneUi(ThemeAssets a)
        {
            if (!File.Exists(GameScenePath))
            {
                Debug.LogError("[OnlineGameUIBuilder] Không tìm thấy " + GameScenePath);
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            bool needOpen = !string.Equals(activeScene.path, GameScenePath, StringComparison.OrdinalIgnoreCase);
            string prevScenePath = activeScene.path;
            Scene gameScene = needOpen
                ? EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single)
                : activeScene;

            GameObject roleHudGo = null;
            GameObject cardUiGo = null;
            GameObject matchSysGo = null;
            foreach (GameObject r in gameScene.GetRootGameObjects())
            {
                if (r.name == "RoleHUD") roleHudGo = r;
                else if (r.name == "ThiefCardSelectionUI") cardUiGo = r;
                else if (r.name == "MatchResultSystem") matchSysGo = r;
            }

            // 2A. Revert broken RoleHUD PrefabInstance overrides (fixes missing OwnerInfo, ThiefTrackingPanel, cooldown texts!)
            if (roleHudGo != null)
            {
                if (PrefabUtility.IsPartOfPrefabInstance(roleHudGo))
                    PrefabUtility.RevertPrefabInstance(roleHudGo, InteractionMode.AutomatedAction);

                RoleHUDVisibilityController visCtrl = roleHudGo.GetComponent<RoleHUDVisibilityController>();
                ThiefCardSelectionUI cardComp = cardUiGo != null ? cardUiGo.GetComponent<ThiefCardSelectionUI>() : null;
                if (visCtrl != null && cardComp != null)
                {
                    SerializedObject so = new SerializedObject(visCtrl);
                    so.FindProperty("thiefCardSelectionUI").objectReferenceValue = cardComp;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                Debug.Log("[OnlineGameUIBuilder] Reverted stale RoleHUD overrides in GameScene & re-wired thiefCardSelectionUI.");
            }

            // 2B. Style ThiefCardSelectionUI
            if (cardUiGo != null)
                BuildThiefCardSelectionUi(cardUiGo, a);

            // 2C. Style MatchResultSystem (4 Win/Lose panels + SpectatorMode)
            if (matchSysGo != null)
                BuildMatchResultAndSpectatorUi(matchSysGo, a);

            EditorSceneManager.MarkSceneDirty(gameScene);
            EditorSceneManager.SaveScene(gameScene);
            Debug.Log("[OnlineGameUIBuilder] Saved GameScene.unity.");

            if (needOpen && !string.IsNullOrEmpty(prevScenePath) && File.Exists(prevScenePath))
                EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
        }

        private static void BuildThiefCardSelectionUi(GameObject cardUiGo, ThemeAssets a)
        {
            Transform canvasTr = cardUiGo.transform.Find("Canvas");
            if (canvasTr == null) return;

            Canvas c = canvasTr.GetComponent<Canvas>();
            if (c != null) c.sortingOrder = 30;
            ConfigureScaler(canvasTr.GetComponent<CanvasScaler>());

            Transform panelTr = canvasTr.Find("Panel");
            if (panelTr == null) return;

            Stretch(panelTr.gameObject);
            Image scrimImg = panelTr.GetComponent<Image>();
            if (scrimImg != null)
            {
                scrimImg.sprite = null;
                scrimImg.color = new Color(0.04f, 0.03f, 0.02f, 0.72f);
                scrimImg.raycastTarget = true;
            }

            // Rescue bound buttons back to panelTr before rebuilding WoodCardBoard idempotently
            string[] btnNames = { "Speed", "OneHitGuard", "ExtraStamina", "ObstacleVault" };
            Transform existingBoard = panelTr.Find("WoodCardBoard");
            Transform[] cardTrs = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                cardTrs[i] = panelTr.Find(btnNames[i]) ?? (existingBoard != null ? existingBoard.Find(btnNames[i]) : null);
                if (cardTrs[i] != null) cardTrs[i].SetParent(panelTr, false);
            }
            Transform exitTr = panelTr.Find("Exit") ?? (existingBoard != null ? existingBoard.Find("Exit") : null);
            if (exitTr != null) exitTr.SetParent(panelTr, false);

            // Hide legacy separate text labels
            foreach (string legacy in new[] { "SpeedText", "OneHitGuardText", "ExtraStaminaText", "ObstacleVaultText" })
            {
                Transform l = panelTr.Find(legacy);
                if (l != null) l.gameObject.SetActive(false);
            }

            if (existingBoard != null) UnityEngine.Object.DestroyImmediate(existingBoard.gameObject);

            // Build Dark Orchard Glass board
            GameObject board = CreateUi("WoodCardBoard", panelTr);
            RectTransform bRt = board.GetComponent<RectTransform>();
            bRt.anchorMin = bRt.anchorMax = bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = Vector2.zero;
            bRt.sizeDelta = new Vector2(1200f, 620f);
            SetSlicedImage(board.transform, a.darkCard, 1.6f, Color.white);

            // Concise single-line ribbon title so Baloo2-ExtraBold never wraps!
            TMP_Text modalTitle = CreateTmp("ModalTitle", board.transform, "CHỌN THẺ KỸ NĂNG", a.fontTitle, 27f, Color.white, TextAlignmentOptions.Center);
            AddFloatingRibbon(board.transform, modalTitle.transform, a.icTrophy, 560f, isDefeat: false, a);

            // 4 Dark Foil Upgrade Cards with UICardTilt3D + UIButtonJuice!
            Sprite[] banners = { a.btnBlue, a.btnGreen, a.btnGold, a.btnOrange };
            Sprite[] icons = { a.icCardSpeed, a.icCardShield, a.icCardStamina, a.icCardVault };
            string[] titles = { "TỐC ĐỘ", "GIÁP CHẮN", "THỂ LỰC+", "NHẢY XA" };
            string[] stats = { "+20% Tốc Chạy", "Chặn 1 Đòn Đánh", "+35 Thể Lực Max", "Vượt Rào Siêu Nhanh" };
            string[] descs =
            {
                "Di chuyển linh hoạt\ncắt đuôi Chủ Vườn",
                "Miễn nhiễm 1 đòn đánh\ntrực tiếp từ Chủ Vườn",
                "Chạy nước rút lâu hơn\nkhi mang nhiều xoài",
                "Nhảy cao & leo cây\nnhanh hơn 25%"
            };
            float[] xs = { -402f, -134f, 134f, 402f };

            for (int i = 0; i < 4; i++)
            {
                Transform cTr = cardTrs[i];
                if (cTr == null) continue;
                cTr.SetParent(board.transform, false);
                StyleOnlineUpgradeCard(cTr, xs[i], banners[i], icons[i], titles[i], stats[i], descs[i], i, a);
            }

            // Selection status text
            TMP_Text statusTmp = CreateTmp("SelectionStatusText", board.transform, "Bạn chưa chọn thẻ.", a.fontBodySemi, 18f, CreamText, TextAlignmentOptions.Center);
            RectTransform stRt = statusTmp.rectTransform;
            stRt.anchorMin = stRt.anchorMax = new Vector2(0.5f, 0f);
            stRt.pivot = new Vector2(0.5f, 0.5f);
            stRt.anchoredPosition = new Vector2(0f, 94f);
            stRt.sizeDelta = new Vector2(720f, 32f);

            // Exit button (Wood Red Plank)
            if (exitTr != null)
            {
                exitTr.SetParent(board.transform, false);
                StylePlankButton(exitTr, a.btnRed, "ĐÓNG", new Vector2(0f, 44f), new Vector2(236f, 56f), 20f,
                    new Vector2(0.5f, 0f), a.fontTitle, a.juiceConfig, UISoundType.Back);
            }

            ThiefCardSelectionUI comp = cardUiGo.GetComponent<ThiefCardSelectionUI>();
            if (comp != null)
            {
                SerializedObject so = new SerializedObject(comp);
                so.FindProperty("selectionStatusText").objectReferenceValue = statusTmp;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            panelTr.gameObject.SetActive(false);
        }

        private static void StyleOnlineUpgradeCard(
            Transform cardTr, float xPos, Sprite bannerSp, Sprite iconSp,
            string title, string statLine, string descLine, int index, ThemeAssets a)
        {
            // Clear old visual children only (never touches Button / onClick!)
            for (int i = cardTr.childCount - 1; i >= 0; i--)
                UnityEngine.Object.DestroyImmediate(cardTr.GetChild(i).gameObject);

            RectTransform rt = cardTr.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(xPos, -6f);
            rt.sizeDelta = new Vector2(250f, 364f);
            rt.localScale = Vector3.one;
            rt.localRotation = Quaternion.identity;

            SetSlicedImage(cardTr, a.darkTile, 1.8f, Color.white);
            cardTr.GetComponent<Image>().raycastTarget = true;

            Button btn = cardTr.GetComponent<Button>();
            if (btn != null)
            {
                btn.transition = Selectable.Transition.ColorTint;
                ColorBlock cb = ColorBlock.defaultColorBlock;
                cb.normalColor = Color.white;
                cb.highlightedColor = Color.white;
                cb.pressedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
                cb.selectedColor = Color.white;
                cb.disabledColor = new Color(0.45f, 0.42f, 0.40f, 0.55f);
                btn.colors = cb;
            }

            UIButtonJuice juice = cardTr.GetComponent<UIButtonJuice>() ?? cardTr.gameObject.AddComponent<UIButtonJuice>();
            juice.Configure(a.juiceConfig, UISoundType.Confirm, UISoundType.Hover);

            UICardTilt3D tilt = cardTr.GetComponent<UICardTilt3D>() ?? cardTr.gameObject.AddComponent<UICardTilt3D>();
            tilt.SetCardIndex(index);

            // Colored top banner
            GameObject ban = CreateUi("Banner", cardTr);
            RectTransform bRt = ban.GetComponent<RectTransform>();
            bRt.anchorMin = bRt.anchorMax = new Vector2(0.5f, 1f);
            bRt.pivot = new Vector2(0.5f, 1f);
            bRt.anchoredPosition = new Vector2(0f, -18f);
            bRt.sizeDelta = new Vector2(204f, 46f);
            float ppu = bannerSp != null && bannerSp.name.Contains("Blue") ? 3.2f : 2.1f;
            SetSlicedImage(ban.transform, bannerSp, ppu, Color.white);

            TMP_Text tTmp = CreateTmp("Title", ban.transform, title, a.fontTitle, 19.5f, Color.white, TextAlignmentOptions.Center);
            Stretch(tTmp.gameObject, 8f, 2f, -8f, -2f);
            AddDropShadow(tTmp.gameObject, new Color(0.12f, 0.05f, 0.01f, 0.92f), new Vector2(0f, -2f));

            // Golden medallion + custom icon
            GameObject med = CreateUi("Medallion", cardTr);
            RectTransform mRt = med.GetComponent<RectTransform>();
            mRt.anchorMin = mRt.anchorMax = mRt.pivot = new Vector2(0.5f, 0.5f);
            mRt.anchoredPosition = new Vector2(0f, 38f);
            mRt.sizeDelta = new Vector2(114f, 114f);
            Image mImg = med.AddComponent<Image>();
            mImg.sprite = a.circleGold;
            mImg.preserveAspect = true;
            mImg.raycastTarget = false;

            GameObject ic = CreateUi("Icon", med.transform);
            ic.GetComponent<RectTransform>().sizeDelta = new Vector2(68f, 68f);
            Image iImg = ic.AddComponent<Image>();
            iImg.sprite = iconSp;
            iImg.preserveAspect = true;
            iImg.raycastTarget = false;

            // Bright gold stat + cream description
            TMP_Text desc = CreateTmp("Desc", cardTr,
                $"<b><color=#FFD147>{statLine}</color></b>\n<size=14.5>{descLine}</size>",
                a.fontBodySemi, 17f, CreamText, TextAlignmentOptions.Top);
            RectTransform dRt = desc.rectTransform;
            dRt.anchorMin = dRt.anchorMax = dRt.pivot = new Vector2(0.5f, 0.5f);
            dRt.anchoredPosition = new Vector2(0f, -72f);
            dRt.sizeDelta = new Vector2(214f, 90f);

            // Recessed bottom "CHỌN THẺ" tag
            GameObject tag = CreateUi("Tag", cardTr);
            RectTransform tagRt = tag.GetComponent<RectTransform>();
            tagRt.anchorMin = tagRt.anchorMax = new Vector2(0.5f, 0f);
            tagRt.pivot = new Vector2(0.5f, 0f);
            tagRt.anchoredPosition = new Vector2(0f, 20f);
            tagRt.sizeDelta = new Vector2(160f, 36f);
            SetSlicedImage(tag.transform, a.darkInput, 1.8f, Color.white);

            TMP_Text tagTxt = CreateTmp("TagText", tag.transform, "CHỌN THẺ", a.fontTitle, 14.5f, GoldText, TextAlignmentOptions.Center);
            Stretch(tagTxt.gameObject);
        }

        private static void BuildMatchResultAndSpectatorUi(GameObject matchSysGo, ThemeAssets a)
        {
            Canvas c = matchSysGo.GetComponent<Canvas>();
            if (c != null) c.sortingOrder = 40;
            ConfigureScaler(matchSysGo.GetComponent<CanvasScaler>());

            StyleMatchResultPanel(matchSysGo.transform.Find("ThiefVictory"), isDefeat: false,
                "THIEF VICTORY", "Cả đội đã trốn thoát thành công!",
                row1IconName: "MangoImage", row1Icon: a.icMango, row1Label: "Xoài đã nộp", row1ValName: "NumberMango",
                row2IconName: "TheRemainingNumber", row2Icon: a.icTarget, row2Label: "Trộm còn sống", row2ValName: "NumberPeople",
                extraValName: null, a);

            StyleMatchResultPanel(matchSysGo.transform.Find("ThiefDefeat"), isDefeat: true,
                "THIEF DEFEAT", "Đội Trộm không thể hoàn thành nhiệm vụ!",
                row1IconName: "MangoImage", row1Icon: a.icMango, row1Label: "Xoài đã nộp", row1ValName: "NumberMango",
                row2IconName: "TheRemainingNumber", row2Icon: a.icTarget, row2Label: "Trộm còn sống", row2ValName: "NumberPeople",
                extraValName: "EliminatedText", a);

            StyleMatchResultPanel(matchSysGo.transform.Find("OwnerVictory"), isDefeat: false,
                "OWNER VICTORY", "Khu vườn đã được bảo vệ thành công!",
                row1IconName: "ThiefImage", row1Icon: a.icTarget, row1Label: "Trộm đã bắt", row1ValName: "ThiefNumber",
                row2IconName: "NumberOfMangoesTaken", row2Icon: a.icMango, row2Label: "Xoài đội trộm", row2ValName: "MangoNumber",
                extraValName: null, a);

            StyleMatchResultPanel(matchSysGo.transform.Find("OwnerDefeat"), isDefeat: true,
                "OWNER DEFEAT", "Những tên trộm đã tẩu thoát cùng xoài!",
                row1IconName: "NumberOfMangoesTaken", row1Icon: a.icMango, row1Label: "Xoài bị đánh cắp", row1ValName: "MangoNumber",
                row2IconName: null, row2Icon: null, row2Label: null, row2ValName: null,
                extraValName: null, a);

            StyleSpectatorMode(matchSysGo.transform.Find("SpectatorMode"), matchSysGo.GetComponent<ThiefSpectatorController>(), a);
        }

        private static void StyleMatchResultPanel(
            Transform panelRoot, bool isDefeat, string defaultTitle, string defaultMsg,
            string row1IconName, Sprite row1Icon, string row1Label, string row1ValName,
            string row2IconName, Sprite row2Icon, string row2Label, string row2ValName,
            string extraValName, ThemeAssets a)
        {
            if (panelRoot == null) return;
            Stretch(panelRoot.gameObject);

            // Fullscreen dark scrim
            Transform bg = panelRoot.Find("BackGround");
            if (bg != null)
            {
                Stretch(bg.gameObject);
                Image bgImg = bg.GetComponent<Image>();
                if (bgImg != null)
                {
                    bgImg.sprite = null;
                    bgImg.color = new Color(0.04f, 0.03f, 0.02f, 0.78f);
                    bgImg.raycastTarget = true;
                }
            }

            // Rescue all bound objects from either raw minhcho hierarchy or previous WoodResultCard
            Transform titleTr = FindDeepChild(panelRoot, "TitleText");
            Transform msgTr = FindDeepChild(panelRoot, "MessageText");
            Transform backBtn = FindDeepChild(panelRoot, "BackToLobby");
            Transform exitBtn = FindDeepChild(panelRoot, "ExitGame");
            Transform r1IconTr = !string.IsNullOrEmpty(row1IconName) ? FindDeepChild(panelRoot, row1IconName) : null;
            Transform r1ValTr = !string.IsNullOrEmpty(row1ValName) ? FindDeepChild(panelRoot, row1ValName) : null;
            Transform r2IconTr = !string.IsNullOrEmpty(row2IconName) ? FindDeepChild(panelRoot, row2IconName) : null;
            Transform r2ValTr = !string.IsNullOrEmpty(row2ValName) ? FindDeepChild(panelRoot, row2ValName) : null;
            Transform extraTr = !string.IsNullOrEmpty(extraValName) ? FindDeepChild(panelRoot, extraValName) : null;

            foreach (Transform t in new[] { titleTr, msgTr, backBtn, exitBtn, r1IconTr, r1ValTr, r2IconTr, r2ValTr, extraTr })
            {
                if (t != null) t.SetParent(panelRoot, false);
            }

            // Hide legacy containers without deleting
            Transform oldHead = panelRoot.Find("ThiefwinBackGorund");
            if (oldHead != null) oldHead.gameObject.SetActive(false);
            Transform oldPan = panelRoot.Find("Panel");
            if (oldPan != null) oldPan.gameObject.SetActive(false);
            DestroyChildIfExists(panelRoot, "WoodResultCard");

            // Victory confetti on win panels!
            if (!isDefeat && panelRoot.GetComponent<UIVictoryConfettiOnEnable>() == null)
                panelRoot.gameObject.AddComponent<UIVictoryConfettiOnEnable>();

            // Build Dark Orchard Glass Result Card
            GameObject card = CreateUi("WoodResultCard", panelRoot);
            RectTransform cRt = card.GetComponent<RectTransform>();
            cRt.anchorMin = cRt.anchorMax = cRt.pivot = new Vector2(0.5f, 0.5f);
            cRt.anchoredPosition = Vector2.zero;
            cRt.sizeDelta = new Vector2(680f, 540f);
            SetSlicedImage(card.transform, a.darkCard, 1.6f, Color.white);

            // Subtle golden sunburst glow on Victory
            if (!isDefeat)
            {
                GameObject sun = CreateUi("OnlineVictorySunburst", card.transform);
                sun.transform.SetAsFirstSibling();
                RectTransform sRt = sun.GetComponent<RectTransform>();
                sRt.anchoredPosition = new Vector2(0f, 130f);
                sRt.sizeDelta = new Vector2(400f, 400f);
                Image sImg = sun.AddComponent<Image>();
                sImg.sprite = a.sunburst;
                sImg.color = new Color(1f, 0.88f, 0.36f, 0.28f);
                sImg.raycastTarget = false;
            }

            // Floating header ribbon holding existing TitleText
            if (titleTr != null)
            {
                TMP_Text tTmp = titleTr.GetComponent<TMP_Text>();
                if (tTmp != null) tTmp.text = defaultTitle;
                AddFloatingRibbon(card.transform, titleTr, isDefeat ? a.icExit : a.icTrophy, 530f, isDefeat, a);
            }

            // Subtitle message
            if (msgTr != null)
            {
                msgTr.SetParent(card.transform, false);
                RectTransform mRt = msgTr.GetComponent<RectTransform>();
                mRt.anchorMin = mRt.anchorMax = mRt.pivot = new Vector2(0.5f, 0.5f);
                mRt.anchoredPosition = new Vector2(0f, 152f);
                mRt.sizeDelta = new Vector2(580f, 52f);
                TMP_Text mTmp = msgTr.GetComponent<TMP_Text>();
                StyleTmp(mTmp, a.fontTitleBold, 21.5f, isDefeat ? new Color(1f, 0.68f, 0.62f, 1f) : GoldText, TextAlignmentOptions.Center, singleLineEllipsis: false);
                mTmp.text = defaultMsg;
            }

            // Recessed StatsBox
            GameObject statsBox = CreateUi("StatsBox", card.transform);
            RectTransform sbRt = statsBox.GetComponent<RectTransform>();
            sbRt.anchorMin = sbRt.anchorMax = sbRt.pivot = new Vector2(0.5f, 0.5f);
            sbRt.anchoredPosition = new Vector2(0f, 12f);
            sbRt.sizeDelta = new Vector2(576f, 186f);
            SetSlicedImage(statsBox.transform, a.darkInput, 1.6f, Color.white);

            bool hasRow2 = r2ValTr != null;
            bool hasExtra = extraTr != null;
            float row1Y = !hasRow2 ? 0f : (hasExtra ? 48f : 36f);
            float row2Y = hasExtra ? -4f : -36f;

            PlaceResultStatRow(statsBox.transform, row1Y, r1IconTr, row1Icon, row1Label, r1ValTr, GoldText, a);
            if (hasRow2)
                PlaceResultStatRow(statsBox.transform, row2Y, r2IconTr, row2Icon, row2Label, r2ValTr, EmeraldText, a);

            if (extraTr != null)
            {
                extraTr.SetParent(statsBox.transform, false);
                RectTransform eRt = extraTr.GetComponent<RectTransform>();
                eRt.anchorMin = eRt.anchorMax = eRt.pivot = new Vector2(0.5f, 0.5f);
                eRt.anchoredPosition = new Vector2(0f, -56f);
                eRt.sizeDelta = new Vector2(520f, 34f);
                TMP_Text eTmp = extraTr.GetComponent<TMP_Text>();
                StyleTmp(eTmp, a.fontBodyBold, 17f, CoralText, TextAlignmentOptions.Center, singleLineEllipsis: true);
            }

            // Bottom Action Buttons (Wood Planks + UIButtonJuice)
            if (backBtn != null)
            {
                backBtn.SetParent(card.transform, false);
                StylePlankButton(backBtn, a.btnGreen, "VỀ PHÒNG CHỜ", new Vector2(-146f, 70f), new Vector2(264f, 68f), 20f,
                    new Vector2(0.5f, 0f), a.fontTitle, a.juiceConfig, UISoundType.Confirm);
            }

            if (exitBtn != null)
            {
                exitBtn.SetParent(card.transform, false);
                StylePlankButton(exitBtn, a.btnRed, "VỀ MENU CHÍNH", new Vector2(146f, 70f), new Vector2(264f, 68f), 20f,
                    new Vector2(0.5f, 0f), a.fontTitle, a.juiceConfig, UISoundType.Back);
            }

            panelRoot.gameObject.SetActive(false);
        }

        private static void PlaceResultStatRow(
            Transform statsBox, float yPos, Transform iconTr, Sprite iconSp,
            string labelText, Transform valTr, Color valColor, ThemeAssets a)
        {
            if (iconTr != null)
            {
                iconTr.SetParent(statsBox, false);
                RectTransform iRt = iconTr.GetComponent<RectTransform>();
                iRt.anchorMin = iRt.anchorMax = new Vector2(0f, 0.5f);
                iRt.pivot = new Vector2(0f, 0.5f);
                iRt.anchoredPosition = new Vector2(30f, yPos);
                iRt.sizeDelta = new Vector2(40f, 40f);
                Image img = iconTr.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = iconSp;
                    img.type = Image.Type.Simple;
                    img.preserveAspect = true;
                    img.color = Color.white;
                    img.raycastTarget = false;
                }
            }

            if (!string.IsNullOrEmpty(labelText))
            {
                TMP_Text lbl = CreateTmp("Lbl_" + labelText, statsBox, labelText, a.fontBodyBold, 18.5f, CreamText, TextAlignmentOptions.MidlineLeft);
                RectTransform lRt = lbl.rectTransform;
                lRt.anchorMin = lRt.anchorMax = new Vector2(0f, 0.5f);
                lRt.pivot = new Vector2(0f, 0.5f);
                lRt.anchoredPosition = new Vector2(84f, yPos);
                lRt.sizeDelta = new Vector2(280f, 36f);
            }

            if (valTr != null)
            {
                valTr.SetParent(statsBox, false);
                RectTransform vRt = valTr.GetComponent<RectTransform>();
                vRt.anchorMin = vRt.anchorMax = new Vector2(1f, 0.5f);
                vRt.pivot = new Vector2(1f, 0.5f);
                vRt.anchoredPosition = new Vector2(-30f, yPos);
                vRt.sizeDelta = new Vector2(170f, 44f);
                TMP_Text vTmp = valTr.GetComponent<TMP_Text>();
                StyleTmp(vTmp, a.fontTitle, 28f, valColor, TextAlignmentOptions.MidlineRight, singleLineEllipsis: false);
            }
        }

        private static void StyleSpectatorMode(Transform specRoot, ThiefSpectatorController specCtrl, ThemeAssets a)
        {
            if (specRoot == null) return;
            Stretch(specRoot.gameObject);

            // Top-Center Header Card (uses existing Image + SpectatorModeTitle + Text (TMP) + Text (TMP) (1))
            Transform hdrImg = specRoot.Find("Image");
            Transform deadHead = FindDirectOrChild(specRoot, hdrImg, "Text (TMP)");
            Transform deadMsg = FindDirectOrChild(specRoot, hdrImg, "Text (TMP) (1)");
            if (hdrImg != null)
            {
                RectTransform hRt = hdrImg.GetComponent<RectTransform>();
                hRt.anchorMin = hRt.anchorMax = new Vector2(0.5f, 1f);
                hRt.pivot = new Vector2(0.5f, 1f);
                hRt.anchoredPosition = new Vector2(0f, -18f);
                hRt.sizeDelta = new Vector2(560f, 126f);
                SetSlicedImage(hdrImg, a.darkCard, 1.6f, Color.white);

                DestroyChildIfExists(hdrImg, "CrimsonAccent");
                GameObject acc = CreateUi("CrimsonAccent", hdrImg);
                acc.transform.SetAsFirstSibling();
                RectTransform aRt = acc.GetComponent<RectTransform>();
                aRt.anchorMin = aRt.anchorMax = new Vector2(0.5f, 1f);
                aRt.pivot = new Vector2(0.5f, 1f);
                aRt.anchoredPosition = new Vector2(0f, -6f);
                aRt.sizeDelta = new Vector2(490f, 4f);
                Image accImg = acc.AddComponent<Image>();
                accImg.color = CoralText;
                accImg.raycastTarget = false;

                Transform modeTitle = hdrImg.Find("SpectatorModeTitle");
                if (modeTitle != null)
                {
                    RectTransform mtRt = modeTitle.GetComponent<RectTransform>();
                    mtRt.anchorMin = new Vector2(0f, 1f);
                    mtRt.anchorMax = new Vector2(1f, 1f);
                    mtRt.pivot = new Vector2(0.5f, 1f);
                    mtRt.anchoredPosition = new Vector2(0f, -14f);
                    mtRt.sizeDelta = new Vector2(-24f, 24f);
                    TMP_Text mtTmp = modeTitle.GetComponent<TMP_Text>();
                    StyleTmp(mtTmp, a.fontTitle, 13.5f, GoldText, TextAlignmentOptions.Center, singleLineEllipsis: false);
                    mtTmp.characterSpacing = 3f;
                }

                if (deadHead != null)
                {
                    deadHead.SetParent(hdrImg, false);
                    RectTransform dhRt = deadHead.GetComponent<RectTransform>();
                    dhRt.anchorMin = new Vector2(0f, 1f);
                    dhRt.anchorMax = new Vector2(1f, 1f);
                    dhRt.pivot = new Vector2(0.5f, 1f);
                    dhRt.anchoredPosition = new Vector2(0f, -38f);
                    dhRt.sizeDelta = new Vector2(-24f, 42f);
                    StyleTmp(deadHead.GetComponent<TMP_Text>(), a.fontTitle, 26f, CoralText, TextAlignmentOptions.Center, singleLineEllipsis: false);
                }

                if (deadMsg != null)
                {
                    deadMsg.SetParent(hdrImg, false);
                    RectTransform dmRt = deadMsg.GetComponent<RectTransform>();
                    dmRt.anchorMin = new Vector2(0f, 0f);
                    dmRt.anchorMax = new Vector2(1f, 0f);
                    dmRt.pivot = new Vector2(0.5f, 0f);
                    dmRt.anchoredPosition = new Vector2(0f, 12f);
                    dmRt.sizeDelta = new Vector2(-30f, 34f);
                    StyleTmp(deadMsg.GetComponent<TMP_Text>(), a.fontBodySemi, 14.5f, MutedCream, TextAlignmentOptions.Center, singleLineEllipsis: true);
                }
            }

            // Top-Right Survivor Count Card
            Transform survPanel = specRoot.Find("Panel");
            if (survPanel != null)
            {
                RectTransform spRt = survPanel.GetComponent<RectTransform>();
                spRt.anchorMin = spRt.anchorMax = new Vector2(1f, 1f);
                spRt.pivot = new Vector2(1f, 1f);
                spRt.anchoredPosition = new Vector2(-24f, -20f);
                spRt.sizeDelta = new Vector2(268f, 92f);
                SetSlicedImage(survPanel, a.darkCard, 1.6f, Color.white);

                Transform sHdr = survPanel.Find("Text (TMP)");
                if (sHdr != null)
                {
                    RectTransform shRt = sHdr.GetComponent<RectTransform>();
                    shRt.anchorMin = new Vector2(0f, 1f);
                    shRt.anchorMax = new Vector2(1f, 1f);
                    shRt.pivot = new Vector2(0.5f, 1f);
                    shRt.anchoredPosition = new Vector2(0f, -12f);
                    shRt.sizeDelta = new Vector2(-20f, 26f);
                    StyleTmp(sHdr.GetComponent<TMP_Text>(), a.fontBodyBold, 14f, MutedCream, TextAlignmentOptions.Center, singleLineEllipsis: true);
                }
                Transform sCnt = survPanel.Find("Text (TMP) (1)");
                if (sCnt != null)
                {
                    RectTransform scRt = sCnt.GetComponent<RectTransform>();
                    scRt.anchorMin = new Vector2(0f, 0f);
                    scRt.anchorMax = new Vector2(1f, 0f);
                    scRt.pivot = new Vector2(0.5f, 0f);
                    scRt.anchoredPosition = new Vector2(0f, 10f);
                    scRt.sizeDelta = new Vector2(-20f, 44f);
                    StyleTmp(sCnt.GetComponent<TMP_Text>(), a.fontTitle, 29f, EmeraldText, TextAlignmentOptions.Center, singleLineEllipsis: false);
                }
            }

            // Bottom-Center Observed Teammate Card
            Transform obsCard = specRoot.Find("Teammate_01");
            if (obsCard != null)
            {
                StyleTeammateCard(obsCard, new Vector2(0f, 74f), new Vector2(470f, 82f), a, bottomCenterAnchor: true);
            }

            // Bottom-Center Controls Hint Pill
            Transform ctrlTxt = specRoot.Find("ControlsHint") ?? specRoot.Find("ControlsHintPill/ControlsHint");
            if (ctrlTxt != null) ctrlTxt.SetParent(specRoot, false);
            DestroyChildIfExists(specRoot, "ControlsHintPill");

            GameObject ctrlPill = CreateUi("ControlsHintPill", specRoot);
            RectTransform cpRt = ctrlPill.GetComponent<RectTransform>();
            cpRt.anchorMin = cpRt.anchorMax = new Vector2(0.5f, 0f);
            cpRt.pivot = new Vector2(0.5f, 0f);
            cpRt.anchoredPosition = new Vector2(0f, 20f);
            cpRt.sizeDelta = new Vector2(780f, 44f);
            SetSlicedImage(ctrlPill.transform, a.darkInput, 1.6f, Color.white);

            if (ctrlTxt != null)
            {
                ctrlTxt.SetParent(ctrlPill.transform, false);
                Stretch(ctrlTxt.gameObject, 18f, 4f, -18f, -4f);
                StyleTmp(ctrlTxt.GetComponent<TMP_Text>(), a.fontBodyBold, 14.5f, CreamText, TextAlignmentOptions.Center, singleLineEllipsis: true);
            }

            if (specCtrl != null)
            {
                SerializedObject so = new SerializedObject(specCtrl);
                so.FindProperty("fullHeartColor").colorValue = Color.white;
                so.FindProperty("emptyHeartColor").colorValue = new Color(0.24f, 0.22f, 0.26f, 0.36f);
                so.FindProperty("downedHeartColor").colorValue = new Color(0.55f, 0.20f, 0.20f, 0.65f);
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            specRoot.gameObject.SetActive(false);
        }

        // =========================================================================
        // SHARED DARK ORCHARD GLASS HELPERS
        // =========================================================================
        private static void StyleTeammateCard(Transform slot, Vector2 anchoredPos, Vector2 size, ThemeAssets a, bool bottomCenterAnchor = false)
        {
            RectTransform srt = slot.GetComponent<RectTransform>();
            if (bottomCenterAnchor)
            {
                srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 0f);
                srt.pivot = new Vector2(0.5f, 0f);
            }
            else
            {
                srt.anchorMin = srt.anchorMax = new Vector2(0f, 1f);
                srt.pivot = new Vector2(0f, 1f);
            }
            srt.anchoredPosition = anchoredPos;
            srt.sizeDelta = size;
            SetSlicedImage(slot, bottomCenterAnchor ? a.darkCard : a.darkTile, 1.8f, Color.white);

            Transform av = slot.Find("Avatar");
            if (av != null)
            {
                RectTransform art = av.GetComponent<RectTransform>();
                art.anchorMin = art.anchorMax = new Vector2(0f, 0.5f);
                art.pivot = new Vector2(0f, 0.5f);
                art.anchoredPosition = new Vector2(12f, 0f);
                art.sizeDelta = new Vector2(48f, 48f);
                Image aImg = av.GetComponent<Image>();
                if (aImg != null)
                {
                    aImg.sprite = a.icThief;
                    aImg.type = Image.Type.Simple;
                    aImg.preserveAspect = true;
                    aImg.color = Color.white;
                    aImg.raycastTarget = false;
                }
            }

            // Hide legacy duplicate Avatar (1)/(2)/(3) Fusion overlays
            for (int c = 0; c < slot.childCount; c++)
            {
                Transform ch = slot.GetChild(c);
                if (ch.name.StartsWith("Avatar (")) ch.gameObject.SetActive(false);
            }

            Transform pName = slot.Find("PlayerName");
            if (pName != null)
            {
                RectTransform nRt = pName.GetComponent<RectTransform>();
                nRt.anchorMin = new Vector2(0f, 1f);
                nRt.anchorMax = new Vector2(1f, 1f);
                nRt.pivot = new Vector2(0f, 1f);
                nRt.anchoredPosition = new Vector2(70f, -8f);
                nRt.sizeDelta = new Vector2(-84f, 28f);
                StyleTmp(pName.GetComponent<TMP_Text>(), a.fontTitle, 16f, CreamText, TextAlignmentOptions.MidlineLeft, singleLineEllipsis: true);
            }

            Transform hs = slot.Find("HealthStatus");
            if (hs != null)
            {
                RemoveLayoutGroups(hs);
                RectTransform hsRt = hs.GetComponent<RectTransform>();
                hsRt.anchorMin = hsRt.anchorMax = new Vector2(0f, 0f);
                hsRt.pivot = new Vector2(0f, 0f);
                hsRt.anchoredPosition = new Vector2(70f, 10f);
                hsRt.sizeDelta = new Vector2(78f, 22f);
                ClearBackgroundImage(hs);

                string[] hNames = { "Health", "Health (1)", "Health (2)" };
                for (int h = 0; h < hNames.Length; h++)
                {
                    Transform ht = hs.Find(hNames[h]);
                    if (ht == null) continue;
                    RectTransform htRt = ht.GetComponent<RectTransform>();
                    htRt.anchorMin = htRt.anchorMax = new Vector2(0f, 0.5f);
                    htRt.pivot = new Vector2(0f, 0.5f);
                    htRt.anchoredPosition = new Vector2(h * 24f, 0f);
                    htRt.sizeDelta = new Vector2(20f, 20f);
                    ApplyHeartGraphic(ht, a.icHeart);
                }
            }

            Transform cond = slot.Find("PlayerCondition");
            if (cond != null)
            {
                RectTransform cRt = cond.GetComponent<RectTransform>();
                cRt.anchorMin = new Vector2(0f, 0f);
                cRt.anchorMax = new Vector2(1f, 0f);
                cRt.pivot = new Vector2(0f, 0f);
                cRt.anchoredPosition = new Vector2(152f, 9f);
                cRt.sizeDelta = new Vector2(-224f, 24f);
                StyleTmp(cond.GetComponent<TMP_Text>(), a.fontBodyBold, 13f, EmeraldText, TextAlignmentOptions.MidlineLeft, singleLineEllipsis: true);
            }

            Transform cd = slot.Find("DeathCountdown");
            if (cd != null)
            {
                RectTransform cdRt = cd.GetComponent<RectTransform>();
                cdRt.anchorMin = cdRt.anchorMax = new Vector2(1f, 0f);
                cdRt.pivot = new Vector2(1f, 0f);
                cdRt.anchoredPosition = new Vector2(-12f, 8f);
                cdRt.sizeDelta = new Vector2(64f, 28f);
                StyleTmp(cd.GetComponent<TMP_Text>(), a.fontTitle, 16.5f, CoralText, TextAlignmentOptions.MidlineRight, singleLineEllipsis: false);
            }
        }

        private static void AddFloatingRibbon(Transform cardTr, Transform titleTr, Sprite iconSp, float ribWidth, bool isDefeat, ThemeAssets a)
        {
            DestroyChildIfExists(cardTr, "MangoCornerBranch");
            DestroyChildIfExists(cardTr, "FloatingHeaderRibbon");

            GameObject brGo = CreateUi("MangoCornerBranch", cardTr);
            RectTransform bRt = brGo.GetComponent<RectTransform>();
            bRt.anchorMin = bRt.anchorMax = new Vector2(1f, 1f);
            bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(-10f, -10f);
            bRt.sizeDelta = new Vector2(118f, 118f);
            Image bImg = brGo.AddComponent<Image>();
            bImg.sprite = a.branch;
            bImg.preserveAspect = true;
            bImg.raycastTarget = false;

            GameObject ribGo = CreateUi("FloatingHeaderRibbon", cardTr);
            ribGo.transform.SetAsLastSibling();
            RectTransform rRt = ribGo.GetComponent<RectTransform>();
            rRt.anchorMin = rRt.anchorMax = new Vector2(0.5f, 1f);
            rRt.pivot = new Vector2(0.5f, 0.5f);
            rRt.anchoredPosition = new Vector2(0f, 4f);
            rRt.sizeDelta = new Vector2(ribWidth, 88f);
            SetSlicedImage(ribGo.transform, a.ribbon, 1.55f,
                isDefeat ? new Color(0.86f, 0.32f, 0.28f, 1f) : Color.white);

            GameObject medGo = CreateUi("RibbonMedallion", ribGo.transform);
            RectTransform mRt = medGo.GetComponent<RectTransform>();
            mRt.anchorMin = mRt.anchorMax = new Vector2(0f, 0.5f);
            mRt.pivot = new Vector2(0.5f, 0.5f);
            mRt.anchoredPosition = new Vector2(84f, 6f);
            mRt.sizeDelta = new Vector2(56f, 56f);
            Image mImg = medGo.AddComponent<Image>();
            mImg.sprite = isDefeat ? a.circleRed : a.circleGold;
            mImg.preserveAspect = true;
            mImg.raycastTarget = false;

            GameObject icGo = CreateUi("Icon", medGo.transform);
            icGo.GetComponent<RectTransform>().sizeDelta = new Vector2(34f, 34f);
            Image iImg = icGo.AddComponent<Image>();
            iImg.sprite = iconSp;
            iImg.preserveAspect = true;
            iImg.raycastTarget = false;

            if (titleTr != null)
            {
                titleTr.SetParent(ribGo.transform, false);
                Stretch(titleTr.gameObject, 118f, 14f, -84f, -6f);
                TMP_Text tmp = titleTr.GetComponent<TMP_Text>();
                if (tmp != null)
                {
                    StyleTmp(tmp, a.fontTitle, 26f, Color.white, TextAlignmentOptions.Center, singleLineEllipsis: false);
                    tmp.enableAutoSizing = true;
                    tmp.fontSizeMin = 18f;
                    tmp.fontSizeMax = 27f;
                    tmp.enableVertexGradient = true;
                    tmp.colorGradient = new VertexGradient(
                        new Color(1f, 0.99f, 0.92f, 1f), new Color(1f, 0.99f, 0.92f, 1f),
                        new Color(1f, 0.85f, 0.42f, 1f), new Color(1f, 0.85f, 0.42f, 1f));
                    AddDropShadow(titleTr.gameObject, new Color(0.24f, 0.09f, 0.01f, 0.95f), new Vector2(0f, -3f));
                }
            }
        }

        private static void StylePlankButton(
            Transform btnTr, Sprite plankSp, string label, Vector2 anchoredPos, Vector2 size,
            float fontSize, Vector2 anchor, TMP_FontAsset font, UIButtonJuiceConfig juiceCfg, UISoundType sfx)
        {
            RectTransform rt = btnTr.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;

            SetSlicedImage(btnTr, plankSp, 1.9f, Color.white);
            btnTr.GetComponent<Image>().raycastTarget = true;

            Button btn = btnTr.GetComponent<Button>();
            if (btn != null) btn.transition = Selectable.Transition.None;

            UIButtonJuice juice = btnTr.GetComponent<UIButtonJuice>() ?? btnTr.gameObject.AddComponent<UIButtonJuice>();
            juice.Configure(juiceCfg, sfx, UISoundType.Hover);

            TMP_Text tmp = btnTr.GetComponentInChildren<TMP_Text>(true);
            if (tmp == null) tmp = CreateTmp("Text (TMP)", btnTr, label, font, fontSize, Color.white, TextAlignmentOptions.Center);
            Stretch(tmp.gameObject, 16f, 4f, -16f, -2f);
            StyleTmp(tmp, font, fontSize, Color.white, TextAlignmentOptions.Center, singleLineEllipsis: false);
            tmp.text = label;
            AddDropShadow(tmp.gameObject, new Color(0.15f, 0.06f, 0.01f, 0.92f), new Vector2(0f, -2.5f));
        }

        private static void StyleProgressSlider(Transform sldTr, Sprite trackSp, Sprite fillSp, Color fillColor, float trackPpu)
        {
            Transform bg = sldTr.Find("Background");
            if (bg != null)
            {
                Stretch(bg.gameObject);
                SetSlicedImage(bg, trackSp, trackPpu, Color.white);
            }

            Transform fa = sldTr.Find("Fill Area");
            if (fa != null)
            {
                Stretch(fa.gameObject, 3f, 3f, -3f, -3f);
                Transform fl = fa.Find("Fill");
                if (fl != null)
                {
                    RectTransform fRt = fl.GetComponent<RectTransform>();
                    fRt.offsetMin = Vector2.zero;
                    fRt.offsetMax = Vector2.zero;
                    SetSlicedImage(fl, fillSp, 1.6f, fillColor);
                }
            }

            Transform handle = sldTr.Find("Handle Slide Area");
            if (handle != null) handle.gameObject.SetActive(false);
        }

        private static void ApplyHeartGraphic(Transform t, Sprite heartSp)
        {
            if (heartSp == null) return;
            RawImage raw = t.GetComponent<RawImage>();
            if (raw != null)
            {
                raw.texture = heartSp.texture;
                raw.color = Color.white;
                raw.raycastTarget = false;
                return;
            }
            Image img = t.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = heartSp;
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
                img.color = Color.white;
                img.raycastTarget = false;
            }
        }

        private static void ConfigureScaler(CanvasScaler cs)
        {
            if (cs == null) return;
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            cs.matchWidthOrHeight = 0.5f;
        }

        private static void SetSlicedImage(Transform tr, Sprite sp, float ppu, Color color)
        {
            Image img = tr.GetComponent<Image>() ?? tr.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ppu;
            img.color = color;
            img.raycastTarget = false;
        }

        private static void ClearBackgroundImage(Transform tr)
        {
            Image img = tr.GetComponent<Image>();
            if (img != null)
            {
                img.color = new Color(0f, 0f, 0f, 0f);
                img.raycastTarget = false;
            }
        }

        private static void RemoveLayoutGroups(Transform tr)
        {
            foreach (LayoutGroup lg in tr.GetComponents<LayoutGroup>())
                UnityEngine.Object.DestroyImmediate(lg);
        }

        private static void StyleTmp(TMP_Text tmp, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align, bool singleLineEllipsis)
        {
            if (tmp == null) return;
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.margin = Vector4.zero;
            tmp.raycastTarget = false;
            if (singleLineEllipsis)
            {
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
            }
            else
            {
                tmp.textWrappingMode = TextWrappingModes.Normal;
                tmp.overflowMode = TextOverflowModes.Overflow;
            }
        }

        private static TMP_Text CreateTmp(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
        {
            GameObject go = CreateUi(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            StyleTmp(tmp, font, size, color, align, singleLineEllipsis: false);
            tmp.text = text;
            return tmp;
        }

        private static GameObject CreateUi(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void Stretch(GameObject go, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }

        private static void SetTextRect(Transform tr, Vector2 pos, Vector2 size)
        {
            if (tr == null) return;
            RectTransform rt = tr.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void AddDropShadow(GameObject go, Color color, Vector2 dist)
        {
            Shadow sh = go.GetComponent<Shadow>() ?? go.AddComponent<Shadow>();
            sh.effectColor = color;
            sh.effectDistance = dist;
        }

        private static void DestroyChildIfExists(Transform parent, string childName)
        {
            Transform ch = parent.Find(childName);
            if (ch != null) UnityEngine.Object.DestroyImmediate(ch.gameObject);
        }

        private static Transform FindDeepChild(Transform root, string targetName)
        {
            if (root == null) return null;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform ch = root.GetChild(i);
                if (ch.name == targetName) return ch;
                Transform found = FindDeepChild(ch, targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static Transform FindDirectOrChild(Transform a, Transform b, string name)
        {
            Transform t = a != null ? a.Find(name) : null;
            if (t == null && b != null) t = b.Find(name);
            return t;
        }
    }
}
#endif
