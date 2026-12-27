#if UNITY_EDITOR
using System.Reflection;
using MangoHeist.UI.Mobile;
using OfflineCampaign;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.EditorTools
{
    /// <summary>
    /// Editor-only quick preview window for testing Win / Lose / Card Select / OwnerHUD /
    /// ThiefHUD / SpectatorMode without playing through a full match or spawning 3 players.
    /// Never included in builds; zero gameplay edits.
    /// </summary>
    public sealed class UIResultPreviewWindow : EditorWindow
    {
        private Vector2 _scrollPos;

        [MenuItem("Tools/UI Preview/Test Nhanh Win - Lose & Popup %#w")]
        public static void OpenWindow()
        {
            var win = GetWindow<UIResultPreviewWindow>("Test UI & HUD");
            win.minSize = new Vector2(330f, 520f);
            win.Show();
        }

        private void OnGUI()
        {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("TEST NHANH GIAO DIỆN WIN / LOSE & HUD", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Công cụ chỉ chạy trong Unity Editor (không vào bản Build).\n" +
                "• Ở màn Offline (Play Mode): bấm để bật ngay Thắng / Thua / Chọn Thẻ.\n" +
                "• Ở GameScene (Online): bấm 1 nút để xem trước HUD Chủ Vườn, HUD Trộm Xoài, 4 Thẻ, Spectator & 4 bảng Thắng/Thua mà không cần tạo phòng!",
                MessageType.Info);

            EditorGUILayout.Space(8);

            // =================================================================
            // 1. OFFLINE CAMPAIGN (Play Mode)
            // =================================================================
            EditorGUILayout.LabelField("1. Chiến dịch Offline (OfflineLevel_01..10)", EditorStyles.boldLabel);
            OfflineCampaignManager offlineMgr = FindAnyObjectByType<OfflineCampaignManager>();

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Mở 1 màn OfflineLevel_01..10 và bấm Play để test nút bên dưới.", MessageType.None);
            }
            else if (offlineMgr == null)
            {
                EditorGUILayout.HelpBox("Scene hiện tại không có OfflineCampaignManager.", MessageType.None);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("THẮNG (Victory)", GUILayout.Height(34)))
                        InvokePrivate(offlineMgr, "TriggerVictory");

                    if (GUILayout.Button("THUA (Defeat)", GUILayout.Height(34)))
                        InvokePrivate(offlineMgr, "TriggerDefeat", "Test nhanh màn hình thất bại!");
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Chọn 4 Thẻ", GUILayout.Height(28)))
                        offlineMgr.RestartCurrentLevel();

                    if (GUILayout.Button("Tạm Dừng", GUILayout.Height(28)))
                        offlineMgr.PauseGame();

                    if (GUILayout.Button("10 Màn", GUILayout.Height(28)))
                        offlineMgr.OpenLevelSelect();
                }

                if (GUILayout.Button("Quay lại trạng thái đang chơi (Resume)", GUILayout.Height(26)))
                    offlineMgr.ResumeGame();
            }

            EditorGUILayout.Space(12);

            // =================================================================
            // 2. ONLINE GAMESCENE — IN-GAME HUD (OWNER & THIEF + SPECTATOR)
            // =================================================================
            EditorGUILayout.LabelField("2. GameScene Online — HUD Trong Trận (Edit/Play)", EditorStyles.boldLabel);
            RoleHUDVisibilityController roleVis = FindAnyObjectByType<RoleHUDVisibilityController>(FindObjectsInactive.Include);
            MatchResultUIController resultCtrl = FindAnyObjectByType<MatchResultUIController>(FindObjectsInactive.Include);

            if (roleVis == null)
            {
                EditorGUILayout.HelpBox("Mở GameScene.unity để xem trước HUD Chủ Vườn & HUD Trộm Xoài.", MessageType.None);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUI.backgroundColor = new Color(1f, 0.84f, 0.45f);
                    if (GUILayout.Button("HUD Chủ Vườn (Owner)", GUILayout.Height(34)))
                        PreviewOwnerHud(roleVis, resultCtrl);

                    GUI.backgroundColor = new Color(0.55f, 0.94f, 0.68f);
                    if (GUILayout.Button("HUD Trộm Xoài (Thief)", GUILayout.Height(34)))
                        PreviewThiefHud(roleVis, resultCtrl);
                    GUI.backgroundColor = Color.white;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Xem Spectator Mode", GUILayout.Height(28)))
                        PreviewSpectator(roleVis, resultCtrl);

                    if (GUILayout.Button("Ẩn hết Preview", GUILayout.Height(28)))
                        HideAllOnlinePreviews(roleVis, resultCtrl);
                }

                EditorGUILayout.Space(4);
                using (new EditorGUI.DisabledScope(Application.isPlaying))
                {
                    if (GUILayout.Button("Áp dụng lại UI Online (RoleHUD + GameScene)", GUILayout.Height(26)))
                        OnlineGameUIBuilder.BuildAll(interactive: true);
                }
            }

            EditorGUILayout.Space(12);

            // =================================================================
            // 3. ONLINE GAMESCENE — 4 BẢNG THẮNG/THUA + 4 THẺ
            // =================================================================
            EditorGUILayout.LabelField("3. GameScene Online — 4 Bảng Thắng/Thua & 4 Thẻ", EditorStyles.boldLabel);
            if (resultCtrl == null)
            {
                EditorGUILayout.HelpBox("Mở GameScene.unity để preview 4 bảng MatchResult & bảng chọn thẻ Online.", MessageType.None);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Thief Victory", GUILayout.Height(30)))
                        PreviewOnlinePanel(roleVis, resultCtrl, "ThiefVictory", "THIEF VICTORY", "Cả đội đã trốn thoát thành công!", "12/12", "3/3", "");

                    if (GUILayout.Button("Thief Defeat", GUILayout.Height(30)))
                        PreviewOnlinePanel(roleVis, resultCtrl, "ThiefDefeat", "THIEF DEFEAT", "Đội Trộm không thể hoàn thành nhiệm vụ!", "5/12", "0/3", "Bị loại: 3");
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Owner Victory", GUILayout.Height(30)))
                        PreviewOnlinePanel(roleVis, resultCtrl, "OwnerVictory", "OWNER VICTORY", "Khu vườn đã được bảo vệ thành công!", "3/3", "4/12", "");

                    if (GUILayout.Button("Owner Defeat", GUILayout.Height(30)))
                        PreviewOnlinePanel(roleVis, resultCtrl, "OwnerDefeat", "OWNER DEFEAT", "Những tên trộm đã tẩu thoát cùng xoài!", "12/12", "", "");
                }

                if (GUILayout.Button("Xem Bảng 4 Thẻ Kỹ Năng (Trộm Xoài)", GUILayout.Height(30)))
                {
                    HideAllOnlinePreviews(roleVis, resultCtrl);
                    ToggleOnlineCardSelect(true);
                }
            }

            // =================================================================
            // 4. DEMO UI MOBILE (PC & DEVICE SIMULATOR — ZERO GAMEPLAY EDITS)
            // =================================================================
            EditorGUILayout.Space(12);
            EditorGUILayout.LabelField("4. Chế độ PC / Mobile & Demo Mobile UI", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                bool isMob = UIControlModeSettings.IsMobileMode;
                GUI.backgroundColor = !isMob ? new Color(0.50f, 0.90f, 0.58f) : Color.white;
                if (GUILayout.Button(!isMob ? "Đang chọn: PC" : "Chuyển sang PC", GUILayout.Height(28)))
                    UIControlModeSettings.SetMode(UIControlPlatformMode.PC);

                GUI.backgroundColor = isMob ? new Color(1f, 0.80f, 0.35f) : Color.white;
                if (GUILayout.Button(isMob ? "Đang chọn: MOBILE" : "Chuyển sang MOBILE", GUILayout.Height(28)))
                    UIControlModeSettings.SetMode(UIControlPlatformMode.Mobile);
                GUI.backgroundColor = Color.white;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                bool isFix = UIControlModeSettings.IsFixedJoystick;
                GUI.backgroundColor = isFix ? new Color(0.50f, 0.90f, 0.58f) : Color.white;
                if (GUILayout.Button(isFix ? "Joystick: CỐ ĐỊNH" : "Đổi Cố định", GUILayout.Height(24)))
                    UIControlModeSettings.SetJoystickMode(MobileJoystickMode.Fixed);

                GUI.backgroundColor = !isFix ? new Color(1f, 0.80f, 0.35f) : Color.white;
                if (GUILayout.Button(!isFix ? "Joystick: LINH HOẠT" : "Đổi Linh hoạt", GUILayout.Height(24)))
                    UIControlModeSettings.SetJoystickMode(MobileJoystickMode.Floating);
                GUI.backgroundColor = Color.white;
            }

            MobileControlsHUDController mobileCtrl = FindAnyObjectByType<MobileControlsHUDController>(FindObjectsInactive.Include);

            if (mobileCtrl == null)
            {
                EditorGUILayout.HelpBox("Mở GameScene.unity hoặc vào Play Mode ở màn OfflineLevel_01..10 để xem & kéo thử UI Mobile.", MessageType.None);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUI.backgroundColor = new Color(0.55f, 0.94f, 0.68f);
                    if (GUILayout.Button("Mobile — Trộm Xoài", GUILayout.Height(34)))
                        PreviewMobileHud(roleVis, resultCtrl, mobileCtrl, MobileControlRole.Thief);

                    GUI.backgroundColor = new Color(1f, 0.84f, 0.45f);
                    if (GUILayout.Button("Mobile — Chủ Vườn", GUILayout.Height(34)))
                        PreviewMobileHud(roleVis, resultCtrl, mobileCtrl, MobileControlRole.OrchardOwner);
                    GUI.backgroundColor = Color.white;
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Tắt Preview Mobile", GUILayout.Height(26)))
                    {
                        mobileCtrl.SetEditorPreview(false, MobileControlRole.Auto);
                        HideAllOnlinePreviews(roleVis, resultCtrl);
                    }

                    using (new EditorGUI.DisabledScope(Application.isPlaying))
                    {
                        if (GUILayout.Button("Build lại UI Mobile & Juice", GUILayout.Height(26)))
                            MobileAndJuiceUIBuilder.BuildAll(interactive: true);
                    }
                }
            }

            EditorGUILayout.EndScrollView();
        }

        // =====================================================================
        // OWNER & THIEF HUD MOCK PREVIEW HELPERS
        // =====================================================================
        private static void PreviewOwnerHud(RoleHUDVisibilityController roleVis, MatchResultUIController resultCtrl)
        {
            HideAllOnlinePreviews(roleVis, resultCtrl);
            SetLiveHudControllersEnabled(roleVis, enabled: false);

            Transform ownerHud = roleVis.transform.Find("OwnerHUD");
            if (ownerHud == null) return;
            ownerHud.gameObject.SetActive(true);

            // OwnerInfo mock
            SetTmp(ownerHud.Find("OwnerInfo/PayerName"), "Chủ Vườn (Bạn)");

            // GardenInfo mock
            SetTmp(ownerHud.Find("GardenInfo/Timer"), "07:15");
            SetTmp(ownerHud.Find("GardenInfo/ProgressText"), "6 / 20");
            SetTmp(ownerHud.Find("GardenInfo/ProgressText (1)"), "1 - 2");
            Slider mangoSld = ownerHud.Find("GardenInfo/Slider")?.GetComponent<Slider>();
            if (mangoSld != null) mangoSld.value = 0.30f;

            // ThiefTrackingPanel mock (2 active thieves)
            SetTrackSlot(ownerHud.Find("ThiefTrackingPanel/Thief_01"), true, "Player 2", "Đang hái xoài", new Color(1f, 0.82f, 0.36f, 1f));
            SetTrackSlot(ownerHud.Find("ThiefTrackingPanel/Thief_02"), true, "Player 3", "Bị trói trên cây", new Color(1f, 0.45f, 0.42f, 1f));
            SetTrackSlot(ownerHud.Find("ThiefTrackingPanel/Thief_03"), false, "", "", Color.white);
            SetTrackSlot(ownerHud.Find("ThiefTrackingPanel/Thief_04"), false, "", "", Color.white);

            // 3 Skill Slots mock (1 Ready, 2 Active Dog, 3 Cooldown 4.5s)
            SetOwnerSkillMock(ownerHud.Find("AbilityPanel/Skill_01"), 0f, "Sẵn sàng", new Color(0.29f, 0.87f, 0.50f, 1f), Color.white);
            SetOwnerSkillMock(ownerHud.Find("AbilityPanel/Skill_02"), 1f, "Đang thả", new Color(1f, 0.82f, 0.40f, 1f), new Color(0.55f, 0.55f, 0.58f, 1f));
            SetOwnerSkillMock(ownerHud.Find("AbilityPanel/Skill_03"), 0.55f, "4.5s", new Color(0.99f, 0.65f, 0.65f, 1f), new Color(0.55f, 0.55f, 0.58f, 1f));

            // Notification banners mock
            ShowMockBanner(ownerHud.Find("Notifications/WarningBanner"), "WarningText", "BÁO ĐỘNG BẪY: Trộm vừa lại gần bẫy cảm biến (cách 18m, hướng Đông)!");
            ShowMockBanner(ownerHud.Find("Notifications/ActionBanner"), "ActionNotification", "Đã trói Player 3 tại Cây Xoài Cổng Bắc.");
        }

        private static void PreviewThiefHud(RoleHUDVisibilityController roleVis, MatchResultUIController resultCtrl)
        {
            HideAllOnlinePreviews(roleVis, resultCtrl);
            SetLiveHudControllersEnabled(roleVis, enabled: false);

            Transform thiefHud = roleVis.transform.Find("ThiefHUD");
            if (thiefHud == null) return;
            thiefHud.gameObject.SetActive(true);

            // PlayerInfo mock
            SetTmp(thiefHud.Find("PlayerInfo/PlayerName"), "Player 2 (Bạn)");
            SetHeartTint(thiefHud.Find("PlayerInfo/HealthPanel/Heart_01"), Color.white);
            SetHeartTint(thiefHud.Find("PlayerInfo/HealthPanel/Heart_02"), Color.white);
            SetHeartTint(thiefHud.Find("PlayerInfo/HealthPanel/Heart_03"), new Color(0.24f, 0.22f, 0.26f, 0.36f));
            Slider stamSld = thiefHud.Find("PlayerInfo/StaminaPanel/Slider")?.GetComponent<Slider>();
            if (stamSld != null) stamSld.value = 0.72f;

            // Inventory mock
            SetTmp(thiefHud.Find("Inventory/Text (TMP)"), "3/5");
            SetTmp(thiefHud.Find("Inventory/TeamProgressText"), "8/20");
            Slider teamSld = thiefHud.Find("Inventory/TeamMangoProgress/Slider")?.GetComponent<Slider>();
            if (teamSld != null) teamSld.value = 0.40f;

            // TeammatePanel mock
            SetTeammateMock(thiefHud.Find("TeammatePanel/Teammate_01"), true, "Player 3", 3, "Bình thường", new Color(0.36f, 0.90f, 0.62f, 1f), "");
            SetTeammateMock(thiefHud.Find("TeammatePanel/Teammate_02"), true, "Player 4", 0, "Bị trói", new Color(1f, 0.48f, 0.44f, 1f), "00:24");
            SetTeammateMock(thiefHud.Find("TeammatePanel/Teammate_01 (2)"), false, "", 0, "", Color.white, "");

            // Interaction prompt mock
            Transform promptCard = thiefHud.Find("Interaction/PromptCard");
            if (promptCard != null)
            {
                promptCard.gameObject.SetActive(true);
                SetActiveChild(promptCard, "KeyBackground", true);
                SetTmp(promptCard.Find("KeyBackground/Text (TMP)"), "F");
                SetActiveChild(promptCard, "KeyText", true);
                SetTmp(promptCard.Find("KeyText"), "Đang hái xoài chín...");
                SetActiveChild(promptCard, "KeyText (1)", true);
                SetTmp(promptCard.Find("KeyText (1)"), "[E] Leo xuống cây");
                Transform sldTr = promptCard.Find("Slider");
                if (sldTr != null)
                {
                    sldTr.gameObject.SetActive(true);
                    Slider s = sldTr.GetComponent<Slider>();
                    if (s != null) s.value = 0.65f;
                }
            }

            // Notification banners mock
            ShowMockBanner(thiefHud.Find("Notifications/WarningBanner"), "WarningText", "Cảnh báo: Player 4 đã bị trói tại Cây Xoài Cổng Bắc!");
            ShowMockBanner(thiefHud.Find("Notifications/ActionBanner"), "ActionNotification", "Đội đã thu thập được 8/20 quả xoài!");
        }

        private static void PreviewSpectator(RoleHUDVisibilityController roleVis, MatchResultUIController resultCtrl)
        {
            HideAllOnlinePreviews(roleVis, resultCtrl);
            if (resultCtrl == null) return;

            Transform spec = resultCtrl.transform.Find("SpectatorMode");
            if (spec == null) return;
            spec.gameObject.SetActive(true);

            SetTmp(spec.Find("Image/SpectatorModeTitle"), "CHẾ ĐỘ QUAN SÁT");
            SetTmp(spec.Find("Image/Text (TMP)"), "BẠN ĐÃ BỊ BẮT");
            SetTmp(spec.Find("Image/Text (TMP) (1)"), "Bạn đã bị loại — đang theo dõi đồng đội còn sống sót.");
            SetTmp(spec.Find("Panel/Text (TMP)"), "Đồng đội còn sống");
            SetTmp(spec.Find("Panel/Text (TMP) (1)"), "2/3");
            SetTeammateMock(spec.Find("Teammate_01"), true, "Đang quan sát: Player 3", 2, "Đang chạy", new Color(0.36f, 0.90f, 0.62f, 1f), "");
            SetTmp(spec.Find("ControlsHintPill/ControlsHint"), "[A / ← / 1] Đồng đội trước   |   [D / → / 2] Đồng đội tiếp   |   [Chuột] Xoay camera");
        }

        private static void PreviewMobileHud(
            RoleHUDVisibilityController roleVis,
            MatchResultUIController resultCtrl,
            MobileControlsHUDController mobileCtrl,
            MobileControlRole role)
        {
            if (role == MobileControlRole.OrchardOwner)
                PreviewOwnerHud(roleVis, resultCtrl);
            else
                PreviewThiefHud(roleVis, resultCtrl);

            mobileCtrl.SetEditorPreview(true, role);

            if (role == MobileControlRole.OrchardOwner)
            {
                Transform ownerPad = mobileCtrl.transform.Find("ControlsSafeRoot/OwnerMobilePad");
                if (ownerPad != null)
                {
                    ownerPad.Find("Btn_Skill_Trap")?.GetComponent<MobileActionButton>()?.SetMockCooldownVisual(0f, "ĐẶT BẪY", new Color(0.36f, 0.92f, 0.60f, 1f));
                    ownerPad.Find("Btn_Skill_Dog")?.GetComponent<MobileActionButton>()?.SetMockCooldownVisual(1f, "Đang thả", new Color(1f, 0.86f, 0.40f, 1f));
                    ownerPad.Find("Btn_Skill_Slipper")?.GetComponent<MobileActionButton>()?.SetMockCooldownVisual(0.55f, "4.5s", new Color(1f, 0.65f, 0.65f, 1f));
                }
            }
        }

        private static void HideAllOnlinePreviews(RoleHUDVisibilityController roleVis, MatchResultUIController resultCtrl)
        {
            HideAllOnlinePanels(resultCtrl);
            ToggleOnlineCardSelect(false);

            MobileControlsHUDController mobileCtrl = FindAnyObjectByType<MobileControlsHUDController>(FindObjectsInactive.Include);
            if (mobileCtrl != null)
                mobileCtrl.SetEditorPreview(false, MobileControlRole.Auto);

            if (resultCtrl != null)
            {
                Transform spec = resultCtrl.transform.Find("SpectatorMode");
                if (spec != null) spec.gameObject.SetActive(false);
            }

            if (roleVis != null)
            {
                Transform o = roleVis.transform.Find("OwnerHUD");
                Transform t = roleVis.transform.Find("ThiefHUD");
                if (o != null) o.gameObject.SetActive(false);
                if (t != null) t.gameObject.SetActive(false);
                SetLiveHudControllersEnabled(roleVis, enabled: true);
            }
        }

        private static void SetLiveHudControllersEnabled(RoleHUDVisibilityController roleVis, bool enabled)
        {
            if (roleVis == null || !Application.isPlaying) return;
            roleVis.enabled = enabled;
            OwnerHUDController oCtrl = roleVis.GetComponentInChildren<OwnerHUDController>(true);
            if (oCtrl != null) oCtrl.enabled = enabled;
            ThiefHUDController tCtrl = roleVis.GetComponentInChildren<ThiefHUDController>(true);
            if (tCtrl != null) tCtrl.enabled = enabled;
        }

        private static void SetTrackSlot(Transform slot, bool active, string pName, string state, Color stateColor)
        {
            if (slot == null) return;
            slot.gameObject.SetActive(active);
            if (!active) return;
            SetTmp(slot.Find("NamePlayerThief"), pName);
            TMP_Text st = slot.Find("State")?.GetComponent<TMP_Text>();
            if (st != null) { st.text = state; st.color = stateColor; }
        }

        private static void SetOwnerSkillMock(Transform slot, float fill, string statusText, Color textColor, Color iconTint)
        {
            if (slot == null) return;
            Image ic = slot.Find("ImageSkill")?.GetComponent<Image>();
            if (ic != null) ic.color = iconTint;
            Image cd = slot.Find("CountDown")?.GetComponent<Image>();
            if (cd != null) { cd.fillAmount = fill; cd.enabled = fill > 0.001f; }
            TMP_Text txt = slot.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            if (txt != null) { txt.text = statusText; txt.color = textColor; }
        }

        private static void SetTeammateMock(Transform slot, bool active, string pName, int hearts, string cond, Color condCol, string countdown)
        {
            if (slot == null) return;
            slot.gameObject.SetActive(active);
            if (!active) return;
            SetTmp(slot.Find("PlayerName"), pName);
            Transform hs = slot.Find("HealthStatus");
            if (hs != null)
            {
                hs.gameObject.SetActive(true);
                string[] hn = { "Health", "Health (1)", "Health (2)" };
                for (int i = 0; i < hn.Length; i++)
                    SetHeartTint(hs.Find(hn[i]), i < hearts ? Color.white : new Color(0.24f, 0.22f, 0.26f, 0.36f));
            }
            Transform cTr = slot.Find("PlayerCondition");
            if (cTr != null)
            {
                cTr.gameObject.SetActive(!string.IsNullOrEmpty(cond));
                TMP_Text ct = cTr.GetComponent<TMP_Text>();
                if (ct != null) { ct.text = cond; ct.color = condCol; }
            }
            Transform cdTr = slot.Find("DeathCountdown");
            if (cdTr != null)
            {
                cdTr.gameObject.SetActive(!string.IsNullOrEmpty(countdown));
                SetTmp(cdTr, countdown);
            }
        }

        private static void ShowMockBanner(Transform banner, string txtChild, string msg)
        {
            if (banner == null) return;
            banner.gameObject.SetActive(true);
            Transform t = banner.Find(txtChild);
            if (t != null)
            {
                t.gameObject.SetActive(true);
                SetTmp(t, msg);
            }
        }

        private static void SetHeartTint(Transform tr, Color col)
        {
            if (tr == null) return;
            tr.gameObject.SetActive(true);
            Graphic g = tr.GetComponent<Graphic>();
            if (g != null) g.color = col;
        }

        private static void SetActiveChild(Transform parent, string name, bool active)
        {
            Transform ch = parent.Find(name);
            if (ch != null) ch.gameObject.SetActive(active);
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            if (target == null) return;
            MethodInfo mi = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (mi != null)
                mi.Invoke(target, args);
            else
                Debug.LogWarning($"[UIResultPreview] Không tìm thấy method {methodName}.");
        }

        private static void HideAllOnlinePanels(MatchResultUIController ctrl)
        {
            if (ctrl == null) return;
            string[] names = { "ThiefVictory", "ThiefDefeat", "OwnerVictory", "OwnerDefeat" };
            foreach (string n in names)
            {
                Transform t = ctrl.transform.Find(n);
                if (t != null) t.gameObject.SetActive(false);
            }
        }

        private static void PreviewOnlinePanel(
            RoleHUDVisibilityController roleVis, MatchResultUIController ctrl,
            string childName, string title, string msg, string stat1, string stat2, string stat3)
        {
            HideAllOnlinePreviews(roleVis, ctrl);
            if (ctrl == null) return;

            Transform panelTr = ctrl.transform.Find(childName);
            if (panelTr == null) return;
            panelTr.gameObject.SetActive(true);

            SerializedObject so = new SerializedObject(ctrl);
            string fieldName = char.ToLowerInvariant(childName[0]) + childName.Substring(1) + "Panel";
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop != null)
            {
                SetTmp(prop.FindPropertyRelative("titleText").objectReferenceValue as TMP_Text, title);
                SetTmp(prop.FindPropertyRelative("messageText").objectReferenceValue as TMP_Text, msg);
                SetTmp(prop.FindPropertyRelative("primaryStatText").objectReferenceValue as TMP_Text, stat1);
                SetTmp(prop.FindPropertyRelative("secondaryStatText").objectReferenceValue as TMP_Text, stat2);
                TMP_Text t3 = prop.FindPropertyRelative("tertiaryStatText").objectReferenceValue as TMP_Text;
                if (t3 != null)
                {
                    t3.gameObject.SetActive(!string.IsNullOrEmpty(stat3));
                    t3.text = stat3;
                }
            }

            if (Application.isPlaying)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private static void ToggleOnlineCardSelect(bool show)
        {
            GameObject uiRoot = GameObject.Find("ThiefCardSelectionUI");
            if (uiRoot == null)
            {
                foreach (GameObject r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                {
                    if (r.name == "ThiefCardSelectionUI") { uiRoot = r; break; }
                }
            }
            if (uiRoot == null) return;

            Transform panel = uiRoot.transform.Find("Canvas/Panel");
            if (panel != null) panel.gameObject.SetActive(show);
        }

        private static void SetTmp(Transform tr, string value)
        {
            if (tr != null) SetTmp(tr.GetComponent<TMP_Text>(), value);
        }

        private static void SetTmp(TMP_Text txt, string value)
        {
            if (txt != null) txt.text = value;
        }
    }
}
#endif
