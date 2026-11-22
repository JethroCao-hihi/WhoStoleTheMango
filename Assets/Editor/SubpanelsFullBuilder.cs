#if UNITY_EDITOR
using System;
using MangoHeist.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MangoHeist.EditorTools
{
    public static class SubpanelsFullBuilder
    {
        private const string UI_PATH = "Assets/_Project/Resources/UI/";

        [MenuItem("Tools/Antigravity MCP/Xây dựng toàn bộ Subpanels Menu")]
        public static string BuildAll()
        {
            try
            {
                Scene scene = SceneManager.GetActiveScene();
                if (string.IsNullOrEmpty(scene.name) || !scene.name.Equals("MenuScene", StringComparison.OrdinalIgnoreCase))
                {
                    scene = EditorSceneManager.OpenScene("Assets/Scenes/MenuScene.unity");
                }

                Sprite spMainCard = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_MainCard_BambooFrame.png");
                Sprite spBtnGreen = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Btn_Green.png");
                Sprite spBtnBlue = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Btn_Blue.png");
                Sprite spBtnGrey = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Btn_Grey.png");
                Sprite spInputSlot = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Input_Slot.png");

                GameObject menuCtrlGo = GameObject.Find("MenuControler");
                MenuPanelController controller = menuCtrlGo != null ? menuCtrlGo.GetComponent<MenuPanelController>() : null;
                SerializedObject so = controller != null ? new SerializedObject(controller) : null;

                GameObject panelGo = GameObject.Find("Panel");
                if (panelGo == null) return "{\"error\":\"Panel not found\"}";
                panelGo.transform.localScale = Vector3.one;
                Transform panelTr = panelGo.transform;

                // Dọn dẹp các GameObject rác bị lạc ra root scene
                CleanupRootArtifacts(scene);

                // 1. Build PlayOfflineMenu
                Transform offlineTr = panelTr.Find("PlayOfflineMenu");
                if (offlineTr != null)
                {
                    if (so != null) so.FindProperty("playOfflinePanel").objectReferenceValue = offlineTr.gameObject;
                    ClearChildren(offlineTr);
                    SetupModalCard(offlineTr.gameObject, spMainCard, new Vector2(600f, 420f));

                    CreateTitle(offlineTr, "CHƠI ĐƠN (LUYỆN TẬP)", new Vector2(0f, 125f));
                    CreateParagraph(offlineTr, 
                        "Khám phá vườn xoài một mình không cần kết nối mạng!\nLuyện tập kỹ năng di chuyển, chạy nhanh, né bẫy gai và trèo cây hái trộm xoài chín để làm quen thao tác.",
                        new Vector2(0f, 35f), new Vector2(360f, 80f), 14);

                    Button btnStart = CreateButton(offlineTr, "VÀO VƯỜN XOÀI NGAY", spBtnGreen, new Vector2(0f, -50f), new Vector2(260f, 46f), Color.white);
                    Button btnBack = CreateButton(offlineTr, "QUAY LẠI MENU", spBtnGrey, new Vector2(0f, -110f), new Vector2(260f, 42f), new Color(0.9f, 0.9f, 0.9f));

                    if (so != null)
                    {
                        so.FindProperty("offlineStartGameButton").objectReferenceValue = btnStart;
                        so.FindProperty("offlineBackToMenuButton").objectReferenceValue = btnBack;
                    }
                }

                // 2. Build HowToPlayMenu
                Transform howToPlayTr = panelTr.Find("HowToPlayMenu");
                if (howToPlayTr != null)
                {
                    if (so != null) so.FindProperty("howToPlayPanel").objectReferenceValue = howToPlayTr.gameObject;
                    ClearChildren(howToPlayTr);
                    SetupModalCard(howToPlayTr.gameObject, spMainCard, new Vector2(680f, 520f));

                    CreateTitle(howToPlayTr, "HƯỚNG DẪN LUẬT CHƠI", new Vector2(0f, 180f));

                    string guideText = 
                        "<color=#FFD54F><b>[1] PHE KẺ TRỘM XOÀI:</b></color>\n" +
                        "• <b>Di chuyển:</b> Phím W / A / S / D  |  <b>Chạy:</b> Giữ Shift\n" +
                        "• <b>Hái trộm xoài:</b> Lại gần gốc cây xoài chín, giữ [E] để trèo & hái\n" +
                        "• <b>Ghi điểm:</b> Mang xoài về giỏ đựng giao nộp để tính điểm\n" +
                        "• <b>Cảnh giác:</b> Tránh xa chó canh và né đòn ném dép của chủ vườn!\n\n" +
                        "<color=#81C784><b>[2] PHE ÔNG CHỦ VƯỜN:</b></color>\n" +
                        "• <b>Bảo vệ nông sản:</b> Tuần tra các cây xoài trĩu quả\n" +
                        "• <b>Đặt bẫy:</b> Nhấn phím [F] để gài bẫy gai tại các rãnh cây\n" +
                        "• <b>Bắt trộm:</b> Nhấn [Chuột trái] để ném dép chuẩn xác tóm gọn kẻ trộm!";

                    CreateParagraph(howToPlayTr, guideText, new Vector2(0f, 20f), new Vector2(380f, 240f), 12, TextAlignmentOptions.TopLeft, 4f);

                    Button btnBack = CreateButton(howToPlayTr, "ĐÃ HIỂU / QUAY LẠI", spBtnGrey, new Vector2(0f, -170f), new Vector2(240f, 42f), Color.white);
                    if (so != null)
                    {
                        so.FindProperty("howToPlayBackButton").objectReferenceValue = btnBack;
                    }
                }

                // 3. Build OptionsMenu
                Transform optionsTr = panelTr.Find("OptionsMenu");
                if (optionsTr != null)
                {
                    if (so != null) so.FindProperty("optionsPanel").objectReferenceValue = optionsTr.gameObject;
                    ClearChildren(optionsTr);
                    SetupModalCard(optionsTr.gameObject, spMainCard, new Vector2(620f, 460f));

                    CreateTitle(optionsTr, "CÀI ĐẶT HỆ THỐNG", new Vector2(0f, 150f));

                    OptionsMenuController optCtrl = optionsTr.GetComponent<OptionsMenuController>();
                    if (optCtrl == null) optCtrl = optionsTr.gameObject.AddComponent<OptionsMenuController>();
                    SerializedObject soOpt = new SerializedObject(optCtrl);

                    Slider slMaster = CreateVolumeRow(optionsTr, "Âm Lượng Tổng:", new Vector2(0f, 65f), out TMP_Text lblMaster);
                    Slider slMusic = CreateVolumeRow(optionsTr, "Nhạc Nền:", new Vector2(0f, 15f), out TMP_Text lblMusic);
                    Slider slSFX = CreateVolumeRow(optionsTr, "Hiệu Ứng (SFX):", new Vector2(0f, -35f), out TMP_Text lblSFX);

                    soOpt.FindProperty("masterVolumeSlider").objectReferenceValue = slMaster;
                    soOpt.FindProperty("masterVolumeText").objectReferenceValue = lblMaster;
                    soOpt.FindProperty("musicVolumeSlider").objectReferenceValue = slMusic;
                    soOpt.FindProperty("musicVolumeText").objectReferenceValue = lblMusic;
                    soOpt.FindProperty("sfxVolumeSlider").objectReferenceValue = slSFX;
                    soOpt.FindProperty("sfxVolumeText").objectReferenceValue = lblSFX;
                    soOpt.ApplyModifiedProperties();

                    Button btnBack = CreateButton(optionsTr, "LƯU & QUAY LẠI", spBtnGreen, new Vector2(0f, -120f), new Vector2(240f, 44f), Color.white);
                    if (so != null)
                    {
                        so.FindProperty("optionsBackButton").objectReferenceValue = btnBack;
                    }
                }

                // 4. Build QuitPanel
                Transform quitTr = panelTr.Find("QuitPanel");
                if (quitTr != null)
                {
                    if (so != null) so.FindProperty("quitConfirmPanel").objectReferenceValue = quitTr.gameObject;
                    ClearChildren(quitTr);
                    SetupModalCard(quitTr.gameObject, spMainCard, new Vector2(500f, 300f));

                    CreateTitle(quitTr, "XÁC NHẬN THOÁT", new Vector2(0f, 75f));
                    CreateParagraph(quitTr, "Bạn có chắc chắn muốn rời khỏi trò chơi?", new Vector2(0f, 20f), new Vector2(340f, 40f), 15, TextAlignmentOptions.Center);

                    Button btnConfirm = CreateButton(quitTr, "THOÁT GAME", spBtnGrey, new Vector2(-75f, -38f), new Vector2(130f, 38f), new Color(1f, 0.7f, 0.7f));
                    Button btnCancel = CreateButton(quitTr, "Ở LẠI CHƠI", spBtnGreen, new Vector2(75f, -38f), new Vector2(130f, 38f), Color.white);

                    if (so != null)
                    {
                        so.FindProperty("quitConfirmButton").objectReferenceValue = btnConfirm;
                        so.FindProperty("quitCancelButton").objectReferenceValue = btnCancel;
                    }
                }

                // 5. Build HostGameMenu (Chuẩn hóa kích thước card & căn chỉnh các dropdown, input, nút)
                Transform hostTr = panelTr.Find("HostGameMenu");
                if (hostTr != null)
                {
                    if (so != null) so.FindProperty("hostGamePanel").objectReferenceValue = hostTr.gameObject;
                    SetupModalCard(hostTr.gameObject, spMainCard, new Vector2(640f, 520f));

                    // Title
                    Transform titleTr = hostTr.Find("TitleText");
                    if (titleTr == null)
                    {
                        CreateTitle(hostTr, "TẠO PHÒNG (HOST)", new Vector2(0f, 185f));
                    }
                    else
                    {
                        FormatRect(titleTr, new Vector2(0f, 185f), new Vector2(400f, 45f));
                    }

                    // Select Map Text
                    Transform selectMapTr = hostTr.Find("SelectMap");
                    if (selectMapTr != null)
                    {
                        FormatLabel(selectMapTr, "Chọn Bản Đồ:", new Vector2(0f, 130f), new Vector2(320f, 24f), 14, TextAlignmentOptions.Left);
                    }

                    // Dropdown Map
                    Transform ddMapTr = hostTr.Find("Dropdown");
                    if (ddMapTr != null)
                    {
                        FormatDropdown(ddMapTr, new Vector2(0f, 95f), new Vector2(320f, 36f), spInputSlot);
                    }

                    // Maximum Player Text
                    Transform maxPlayerTr = hostTr.Find("MaximumPlayer");
                    if (maxPlayerTr != null)
                    {
                        FormatLabel(maxPlayerTr, "Số Người Chơi:", new Vector2(0f, 55f), new Vector2(320f, 24f), 14, TextAlignmentOptions.Left);
                    }

                    // Dropdown Players
                    Transform ddPlayersTr = hostTr.Find("Dropdown (1)");
                    if (ddPlayersTr != null)
                    {
                        FormatDropdown(ddPlayersTr, new Vector2(0f, 20f), new Vector2(320f, 36f), spInputSlot);
                    }

                    // Room Code Text
                    Transform roomCodeTr = hostTr.Find("RoomCode");
                    if (roomCodeTr != null)
                    {
                        FormatLabel(roomCodeTr, "Mã Phòng:", new Vector2(0f, -20f), new Vector2(320f, 24f), 14, TextAlignmentOptions.Left);
                    }

                    // InputField (TMP)
                    Transform inputTr = hostTr.Find("InputField (TMP)");
                    if (inputTr != null)
                    {
                        FormatInputField(inputTr, new Vector2(0f, -55f), new Vector2(320f, 36f), spInputSlot, "Mã phòng ngẫu nhiên...");
                        if (so != null)
                        {
                            so.FindProperty("hostRoomCodeInput").objectReferenceValue = inputTr.GetComponent<TMP_InputField>();
                        }
                    }

                    // CreateButton
                    Transform createBtnTr = hostTr.Find("CreateButton");
                    if (createBtnTr != null)
                    {
                        Button btn = FormatButton(createBtnTr, "TẠO PHÒNG NGAY", spBtnGreen, new Vector2(0f, -115f), new Vector2(260f, 44f), Color.white);
                        if (so != null) so.FindProperty("createRoomButton").objectReferenceValue = btn;
                    }

                    // Exit
                    Transform exitBtnTr = hostTr.Find("Exit");
                    if (exitBtnTr != null)
                    {
                        Button btn = FormatButton(exitBtnTr, "QUAY LẠI MENU", spBtnGrey, new Vector2(0f, -170f), new Vector2(260f, 40f), new Color(0.9f, 0.9f, 0.9f));
                        if (so != null) so.FindProperty("hostBackToMenuButton").objectReferenceValue = btn;
                    }
                }

                // 6. Build JoinLobbyMenu (Chuẩn hóa kích thước card & căn chỉnh InputField, JoinButton, Exit)
                Transform joinTr = panelTr.Find("JoinLobbyMenu");
                if (joinTr != null)
                {
                    if (so != null) so.FindProperty("joinLobbyPanel").objectReferenceValue = joinTr.gameObject;
                    SetupModalCard(joinTr.gameObject, spMainCard, new Vector2(620f, 440f));

                    // Title
                    Transform titleTr = joinTr.Find("TitleText");
                    if (titleTr == null)
                    {
                        CreateTitle(joinTr, "VÀO PHÒNG (JOIN)", new Vector2(0f, 140f));
                    }
                    else
                    {
                        FormatRect(titleTr, new Vector2(0f, 140f), new Vector2(400f, 45f));
                    }

                    // Room Code Text
                    Transform roomCodeTr = joinTr.Find("RoomCode");
                    if (roomCodeTr != null)
                    {
                        FormatLabel(roomCodeTr, "Nhập Mã Phòng Để Tham Gia:", new Vector2(0f, 65f), new Vector2(320f, 30f), 15, TextAlignmentOptions.Center);
                    }

                    // InputField (TMP)
                    Transform inputTr = joinTr.Find("InputField (TMP)");
                    if (inputTr != null)
                    {
                        FormatInputField(inputTr, new Vector2(0f, 15f), new Vector2(320f, 44f), spInputSlot, "Nhập mã phòng...");
                        if (so != null)
                        {
                            so.FindProperty("joinRoomCodeInput").objectReferenceValue = inputTr.GetComponent<TMP_InputField>();
                        }
                    }

                    // JoinRoomButton
                    Transform joinBtnTr = joinTr.Find("JoinRoomButton");
                    if (joinBtnTr != null)
                    {
                        Button btn = FormatButton(joinBtnTr, "VÀO PHÒNG NGAY", spBtnGreen, new Vector2(0f, -55f), new Vector2(260f, 46f), Color.white);
                        if (so != null) so.FindProperty("joinRoomButton").objectReferenceValue = btn;
                    }

                    // Exit
                    Transform exitBtnTr = joinTr.Find("Exit");
                    if (exitBtnTr != null)
                    {
                        Button btn = FormatButton(exitBtnTr, "QUAY LẠI MENU", spBtnGrey, new Vector2(0f, -115f), new Vector2(260f, 42f), new Color(0.9f, 0.9f, 0.9f));
                        if (so != null) so.FindProperty("joinBackToMenuButton").objectReferenceValue = btn;
                    }
                }

                if (so != null)
                {
                    so.ApplyModifiedProperties();
                }

                // Đảm bảo toàn bộ Panel và con đều nằm trên Layer 5 (UI)
                SetLayerRecursively(panelGo, 5);

                // Ẩn tất cả subpanel lúc mở scene, chỉ hiện MainMenuPanel
                if (offlineTr != null) offlineTr.gameObject.SetActive(false);
                if (howToPlayTr != null) howToPlayTr.gameObject.SetActive(false);
                if (optionsTr != null) optionsTr.gameObject.SetActive(false);
                if (quitTr != null) quitTr.gameObject.SetActive(false);
                if (hostTr != null) hostTr.gameObject.SetActive(false);
                if (joinTr != null) joinTr.gameObject.SetActive(false);

                GameObject mainPanel = GameObject.Find("MainMenuPanel");
                if (mainPanel != null) mainPanel.SetActive(true);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);

                Debug.Log("<color=#4CAF50><b>[SubpanelsBuilder]</b></color> Đã chuẩn hóa 100% kích thước & giao diện toàn bộ 6 Subpanels!");
                return "{\"success\":true,\"panels\":[\"PlayOffline\",\"HowToPlay\",\"Options\",\"Quit\",\"HostGame\",\"JoinLobby\"]}";
            }
            catch (Exception ex)
            {
                Debug.LogError($"[SubpanelsBuilder Error] {ex}");
                return $"{{\"error\":\"{ex.Message}\"}}";
            }
        }

        private static void CleanupRootArtifacts(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            foreach (var r in roots)
            {
                if (r.name == "TitleText" || r.name == "BodyText" || r.name.StartsWith("Btn_"))
                {
                    UnityEngine.Object.DestroyImmediate(r);
                }
            }
        }

        private static void ClearChildren(Transform parent)
        {
            int count = parent.childCount;
            for (int i = count - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }
        }

        private static void SetupModalCard(GameObject go, Sprite cardBg, Vector2 size)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            if (img == null) img = go.AddComponent<Image>();
            img.sprite = cardBg;
            img.type = Image.Type.Sliced;
            img.color = new Color(1f, 1f, 1f, 0.98f);
        }

        private static void CreateTitle(Transform parent, string titleText, Vector2 pos)
        {
            GameObject titleGo = new GameObject("TitleText");
            titleGo.layer = 5;
            titleGo.transform.SetParent(parent, false);
            RectTransform rt = titleGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(400f, 45f);

            TextMeshProUGUI tmp = titleGo.AddComponent<TextMeshProUGUI>();
            tmp.text = $"<b>{titleText}</b>";
            tmp.fontSize = 22;
            tmp.color = new Color(1f, 0.88f, 0.35f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.characterSpacing = 1.5f;
        }

        private static void FormatRect(Transform tr, Vector2 pos, Vector2 size)
        {
            RectTransform rt = tr.GetComponent<RectTransform>();
            if (rt == null) rt = tr.gameObject.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        private static void FormatLabel(Transform tr, string text, Vector2 pos, Vector2 size, int fontSize, TextAlignmentOptions align)
        {
            FormatRect(tr, pos, size);
            TMP_Text tmp = tr.GetComponent<TMP_Text>();
            if (tmp == null) tmp = tr.GetComponentInChildren<TMP_Text>();
            if (tmp != null)
            {
                tmp.text = text;
                tmp.fontSize = fontSize;
                tmp.color = new Color(0.95f, 0.95f, 0.95f);
                tmp.alignment = align;
                tmp.enableWordWrapping = true;
            }
        }

        private static void FormatDropdown(Transform tr, Vector2 pos, Vector2 size, Sprite bg)
        {
            FormatRect(tr, pos, size);
            Image img = tr.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = bg;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }

            Transform labelTr = tr.Find("Label");
            if (labelTr != null)
            {
                RectTransform rtLabel = labelTr.GetComponent<RectTransform>();
                rtLabel.anchorMin = Vector2.zero;
                rtLabel.anchorMax = Vector2.one;
                rtLabel.sizeDelta = new Vector2(-40f, 0f);
                rtLabel.anchoredPosition = new Vector2(10f, 0f);

                TMP_Text tmp = labelTr.GetComponent<TMP_Text>();
                if (tmp != null)
                {
                    tmp.fontSize = 14;
                    tmp.alignment = TextAlignmentOptions.MidlineLeft;
                    tmp.color = Color.white;
                }
            }

            Transform arrowTr = tr.Find("Arrow");
            if (arrowTr != null)
            {
                RectTransform rtArrow = arrowTr.GetComponent<RectTransform>();
                rtArrow.anchorMin = new Vector2(1f, 0.5f);
                rtArrow.anchorMax = new Vector2(1f, 0.5f);
                rtArrow.pivot = new Vector2(1f, 0.5f);
                rtArrow.anchoredPosition = new Vector2(-10f, 0f);
                rtArrow.sizeDelta = new Vector2(20f, 20f);
            }
        }

        private static void FormatInputField(Transform tr, Vector2 pos, Vector2 size, Sprite bg, string placeholderText)
        {
            FormatRect(tr, pos, size);
            Image img = tr.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = bg;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }

            Transform textAreaTr = tr.Find("Text Area");
            if (textAreaTr != null)
            {
                RectTransform rtArea = textAreaTr.GetComponent<RectTransform>();
                rtArea.anchorMin = Vector2.zero;
                rtArea.anchorMax = Vector2.one;
                rtArea.sizeDelta = new Vector2(-20f, -6f);
                rtArea.anchoredPosition = Vector2.zero;

                Transform phTr = textAreaTr.Find("Placeholder");
                if (phTr != null)
                {
                    TMP_Text tmp = phTr.GetComponent<TMP_Text>();
                    if (tmp != null)
                    {
                        tmp.text = placeholderText;
                        tmp.fontSize = 14;
                        tmp.alignment = TextAlignmentOptions.MidlineLeft;
                        tmp.color = new Color(0.7f, 0.7f, 0.7f, 0.8f);
                    }
                }

                Transform textTr = textAreaTr.Find("Text");
                if (textTr != null)
                {
                    TMP_Text tmp = textTr.GetComponent<TMP_Text>();
                    if (tmp != null)
                    {
                        tmp.fontSize = 14;
                        tmp.alignment = TextAlignmentOptions.MidlineLeft;
                        tmp.color = Color.white;
                    }
                }
            }
        }

        private static Button FormatButton(Transform tr, string text, Sprite bg, Vector2 pos, Vector2 size, Color textColor)
        {
            FormatRect(tr, pos, size);
            Image img = tr.GetComponent<Image>();
            if (img == null) img = tr.gameObject.AddComponent<Image>();
            img.sprite = bg;
            img.type = Image.Type.Sliced;
            img.color = Color.white;

            Button btn = tr.GetComponent<Button>();
            if (btn == null) btn = tr.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 0.95f, 0.7f, 1f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            btn.colors = cb;

            if (tr.GetComponent<MangoHeist.UI.UIButtonJuice>() == null)
            {
                tr.gameObject.AddComponent<MangoHeist.UI.UIButtonJuice>();
            }

            TMP_Text tmp = tr.GetComponentInChildren<TMP_Text>();
            if (tmp != null)
            {
                tmp.text = $"<b>{text}</b>";
                tmp.fontSize = 16;
                tmp.color = textColor;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.characterSpacing = 1.2f;

                RectTransform rtText = tmp.GetComponent<RectTransform>();
                rtText.anchorMin = Vector2.zero;
                rtText.anchorMax = Vector2.one;
                rtText.sizeDelta = Vector2.zero;
                rtText.anchoredPosition = Vector2.zero;
            }

            return btn;
        }

        private static void CreateParagraph(Transform parent, string bodyText, Vector2 pos, Vector2 size, int fontSize = 14, TextAlignmentOptions align = TextAlignmentOptions.Center, float lineSpacing = 5f)
        {
            GameObject textGo = new GameObject("BodyText");
            textGo.layer = 5;
            textGo.transform.SetParent(parent, false);
            RectTransform rt = textGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.text = bodyText;
            tmp.fontSize = fontSize;
            tmp.color = new Color(0.95f, 0.95f, 0.95f);
            tmp.alignment = align;
            tmp.lineSpacing = lineSpacing;
            tmp.enableWordWrapping = true;
        }

        private static Button CreateButton(Transform parent, string text, Sprite bg, Vector2 pos, Vector2 size, Color textColor)
        {
            GameObject btnGo = new GameObject("Btn_" + text.Replace(" ", "_"));
            btnGo.layer = 5;
            btnGo.transform.SetParent(parent, false);

            RectTransform rt = btnGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = btnGo.AddComponent<Image>();
            img.sprite = bg;
            img.type = Image.Type.Sliced;
            img.color = Color.white;

            Button btn = btnGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f, 0.95f, 0.7f, 1f);
            cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            btn.colors = cb;

            btnGo.AddComponent<MangoHeist.UI.UIButtonJuice>();

            GameObject textGo = new GameObject("Text");
            textGo.layer = 5;
            textGo.transform.SetParent(btnGo.transform, false);
            RectTransform rtText = textGo.AddComponent<RectTransform>();
            rtText.anchorMin = Vector2.zero;
            rtText.anchorMax = Vector2.one;
            rtText.sizeDelta = Vector2.zero;
            rtText.anchoredPosition = Vector2.zero;

            TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.text = $"<b>{text}</b>";
            tmp.fontSize = 16;
            tmp.color = textColor;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.characterSpacing = 1.2f;

            return btn;
        }

        private static Slider CreateVolumeRow(Transform parent, string label, Vector2 pos, out TMP_Text valueLabel)
        {
            GameObject rowGo = new GameObject("Row_" + label.Replace(":", "").Replace(" ", "_"));
            rowGo.transform.SetParent(parent, false);
            RectTransform rtRow = rowGo.AddComponent<RectTransform>();
            rtRow.anchorMin = new Vector2(0.5f, 0.5f);
            rtRow.anchorMax = new Vector2(0.5f, 0.5f);
            rtRow.anchoredPosition = pos;
            rtRow.sizeDelta = new Vector2(360f, 32f);

            // Label name
            GameObject lblGo = new GameObject("Label");
            lblGo.transform.SetParent(rowGo.transform, false);
            RectTransform rtLbl = lblGo.AddComponent<RectTransform>();
            rtLbl.anchorMin = new Vector2(0f, 0.5f);
            rtLbl.anchorMax = new Vector2(0f, 0.5f);
            rtLbl.pivot = new Vector2(0f, 0.5f);
            rtLbl.anchoredPosition = new Vector2(0f, 0f);
            rtLbl.sizeDelta = new Vector2(120f, 30f);
            TextMeshProUGUI tmpLbl = lblGo.AddComponent<TextMeshProUGUI>();
            tmpLbl.text = label;
            tmpLbl.fontSize = 14;
            tmpLbl.color = Color.white;
            tmpLbl.alignment = TextAlignmentOptions.MidlineLeft;

            // Slider Background
            GameObject sliderGo = new GameObject("Slider");
            sliderGo.transform.SetParent(rowGo.transform, false);
            RectTransform rtSlider = sliderGo.AddComponent<RectTransform>();
            rtSlider.anchorMin = new Vector2(0f, 0.5f);
            rtSlider.anchorMax = new Vector2(0f, 0.5f);
            rtSlider.pivot = new Vector2(0f, 0.5f);
            rtSlider.anchoredPosition = new Vector2(125f, 0f);
            rtSlider.sizeDelta = new Vector2(180f, 18f);

            Image imgBg = sliderGo.AddComponent<Image>();
            imgBg.color = new Color(0.2f, 0.25f, 0.2f, 0.9f);

            // Fill Area
            GameObject fillArea = new GameObject("Fill Area");
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform rtFillArea = fillArea.AddComponent<RectTransform>();
            rtFillArea.anchorMin = Vector2.zero;
            rtFillArea.anchorMax = Vector2.one;
            rtFillArea.sizeDelta = new Vector2(-10f, 0f);

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            RectTransform rtFill = fill.AddComponent<RectTransform>();
            rtFill.anchorMin = Vector2.zero;
            rtFill.anchorMax = Vector2.one;
            rtFill.sizeDelta = Vector2.zero;
            Image imgFill = fill.AddComponent<Image>();
            imgFill.color = new Color(0.35f, 0.82f, 0.42f);

            // Handle
            GameObject handleArea = new GameObject("Handle Slide Area");
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform rtHandleArea = handleArea.AddComponent<RectTransform>();
            rtHandleArea.anchorMin = Vector2.zero;
            rtHandleArea.anchorMax = Vector2.one;
            rtHandleArea.sizeDelta = new Vector2(-15f, 0f);

            GameObject handle = new GameObject("Handle");
            handle.transform.SetParent(handleArea.transform, false);
            RectTransform rtHandle = handle.AddComponent<RectTransform>();
            rtHandle.sizeDelta = new Vector2(18f, 24f);
            Image imgHandle = handle.AddComponent<Image>();
            imgHandle.color = new Color(1f, 0.9f, 0.4f);

            Slider slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = rtFill;
            slider.handleRect = rtHandle;
            slider.targetGraphic = imgHandle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;

            // Value text
            GameObject valGo = new GameObject("ValueText");
            valGo.transform.SetParent(rowGo.transform, false);
            RectTransform rtVal = valGo.AddComponent<RectTransform>();
            rtVal.anchorMin = new Vector2(1f, 0.5f);
            rtVal.anchorMax = new Vector2(1f, 0.5f);
            rtVal.pivot = new Vector2(1f, 0.5f);
            rtVal.anchoredPosition = Vector2.zero;
            rtVal.sizeDelta = new Vector2(50f, 30f);
            TextMeshProUGUI tmpVal = valGo.AddComponent<TextMeshProUGUI>();
            tmpVal.text = "100%";
            tmpVal.fontSize = 13;
            tmpVal.color = new Color(1f, 0.9f, 0.4f);
            tmpVal.alignment = TextAlignmentOptions.MidlineRight;

            valueLabel = tmpVal;
            return slider;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            foreach (Transform t in go.transform)
            {
                SetLayerRecursively(t.gameObject, layer);
            }
        }
    }
}
#endif
