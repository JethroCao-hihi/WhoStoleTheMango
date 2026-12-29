#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using MangoHeist.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MangoHeist.EditorTools
{
    public static class CartoonMenuBuilder
    {
        private const string ASSET_DIR = "Assets/_Project/Resources/UI_Cartoon/";
        private const string TARGET_SCENE = "Assets/Scenes/phan MInh/MenuScene.unity";

        private static readonly Color BrownText = new Color(0.27f, 0.15f, 0.06f, 1f);
        private static readonly Color SubBrownText = new Color(0.42f, 0.25f, 0.12f, 1f);
        private static readonly Color WhiteText = Color.white;

        [MenuItem("Tools/Cartoon UI/1. Import & Slice Cartoon Sprites")]
        public static void ImportCartoonSprites()
        {
            ConfigureSprite(ASSET_DIR + "UI_Cartoon_Logo.png", Vector4.zero);
            ConfigureSprite(ASSET_DIR + "UI_Cartoon_Panel.png", new Vector4(65, 65, 65, 65));
            ConfigureSprite(ASSET_DIR + "UI_Cartoon_Btn_Green.png", new Vector4(120, 65, 120, 75));
            ConfigureSprite(ASSET_DIR + "UI_Cartoon_Btn_Yellow.png", new Vector4(100, 55, 100, 65));
            ConfigureSprite(ASSET_DIR + "UI_Cartoon_Btn_Blue.png", new Vector4(110, 55, 110, 65));
            ConfigureSprite(ASSET_DIR + "UI_Cartoon_Btn_Coral.png", new Vector4(100, 55, 100, 65));
            ConfigureSprite(ASSET_DIR + "UI_Cartoon_Slot.png", new Vector4(55, 55, 55, 55));
            AssetDatabase.Refresh();
        }

        private static void ConfigureSprite(string path, Vector4 border)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.spriteBorder = border;
            importer.SaveAndReimport();
        }

        [MenuItem("Tools/Cartoon UI/2. Build Cartoon MenuScene")]
        public static void BuildMenuScene()
        {
            ImportCartoonSprites();

            Scene scene = SceneManager.GetActiveScene();
            if (scene.path != TARGET_SCENE)
                scene = EditorSceneManager.OpenScene(TARGET_SCENE, OpenSceneMode.Single);

            // Load sprites
            Sprite spLogo = AssetDatabase.LoadAssetAtPath<Sprite>(ASSET_DIR + "UI_Cartoon_Logo.png");
            Sprite spPanel = AssetDatabase.LoadAssetAtPath<Sprite>(ASSET_DIR + "UI_Cartoon_Panel.png");
            Sprite spGreen = AssetDatabase.LoadAssetAtPath<Sprite>(ASSET_DIR + "UI_Cartoon_Btn_Green.png");
            Sprite spYellow = AssetDatabase.LoadAssetAtPath<Sprite>(ASSET_DIR + "UI_Cartoon_Btn_Yellow.png");
            Sprite spBlue = AssetDatabase.LoadAssetAtPath<Sprite>(ASSET_DIR + "UI_Cartoon_Btn_Blue.png");
            Sprite spCoral = AssetDatabase.LoadAssetAtPath<Sprite>(ASSET_DIR + "UI_Cartoon_Btn_Coral.png");
            Sprite spSlot = AssetDatabase.LoadAssetAtPath<Sprite>(ASSET_DIR + "UI_Cartoon_Slot.png");

            MenuPanelController controller = UnityEngine.Object.FindAnyObjectByType<MenuPanelController>();
            if (controller == null)
            {
                Debug.LogError("[CartoonMenuBuilder] MenuPanelController not found in scene!");
                return;
            }

            // 1. Enhance 3D Background (warm sunlight + grass ground + camera framing)
            Enhance3DBackground();

            // 2. Configure Canvases
            GameObject menuCanvasGo = GameObject.Find("Menu");
            GameObject panelCanvasGo = GameObject.Find("Panel");
            SetupCanvasScaler(menuCanvasGo, 10);
            SetupCanvasScaler(panelCanvasGo, 20);

            // 3. Build Left-Aligned MainMenuPanel
            GameObject mainMenuPanel = FindInScene("MainMenuPanel", menuCanvasGo != null ? menuCanvasGo.transform : null);
            BuildMainMenuPanel(mainMenuPanel, controller, spLogo, spPanel, spGreen, spYellow, spBlue, spCoral);

            // 4. Build 6 Sub-Panels inside Panel Canvas
            GameObject hostPanel = FindInScene("HostGameMenu", panelCanvasGo.transform);
            GameObject joinPanel = FindInScene("JoinLobbyMenu", panelCanvasGo.transform);
            GameObject offlinePanel = FindInScene("PlayOfflineMenu", panelCanvasGo.transform);
            GameObject howToPanel = FindInScene("HowToPlayMenu", panelCanvasGo.transform);
            GameObject optionsPanel = FindInScene("OptionsMenu", panelCanvasGo.transform);
            GameObject quitPanel = FindInScene("QuitPanel", panelCanvasGo.transform);

            BuildHostGamePanel(hostPanel, controller, spPanel, spSlot, spGreen, spCoral, out TMP_InputField hostInput, out TMP_Text hostInfo, out TMP_Text hostStatus, out Button createBtn, out Button hostBackBtn);
            BuildJoinLobbyPanel(joinPanel, controller, spPanel, spSlot, spGreen, spCoral, out TMP_InputField joinInput, out TMP_Text joinStatus, out Button joinBtn, out Button joinBackBtn);
            BuildPlayOfflinePanel(offlinePanel, controller, spPanel, spCoral, out Button offlineBackBtn);
            BuildHowToPlayPanel(howToPanel, controller, spPanel, spSlot, spYellow, spGreen, spCoral, out GameObject thiefContent, out GameObject ownerContent);
            BuildOptionsPanel(optionsPanel, controller, spPanel, spSlot, spBlue, spCoral);
            BuildQuitPanel(quitPanel, controller, spPanel, spGreen, spCoral);

            // 5. Wire MenuPanelController SerializedFields cleanly
            SerializedObject so = new SerializedObject(controller);
            so.Update();
            so.FindProperty("mainPanel").objectReferenceValue = mainMenuPanel;
            so.FindProperty("hostGamePanel").objectReferenceValue = hostPanel;
            so.FindProperty("joinLobbyPanel").objectReferenceValue = joinPanel;
            so.FindProperty("playOfflinePanel").objectReferenceValue = offlinePanel;
            so.FindProperty("howToPlayPanel").objectReferenceValue = howToPanel;
            so.FindProperty("optionsPanel").objectReferenceValue = optionsPanel;
            so.FindProperty("quitConfirmPanel").objectReferenceValue = quitPanel;

            so.FindProperty("thiefGuideContent").objectReferenceValue = thiefContent;
            so.FindProperty("ownerGuideContent").objectReferenceValue = ownerContent;

            so.FindProperty("hostRoomCodeInput").objectReferenceValue = hostInput;
            so.FindProperty("hostRoomInfoText").objectReferenceValue = hostInfo;
            so.FindProperty("hostStatusText").objectReferenceValue = hostStatus;
            so.FindProperty("createRoomButton").objectReferenceValue = createBtn;
            so.FindProperty("hostBackToMenuButton").objectReferenceValue = hostBackBtn;

            so.FindProperty("joinRoomCodeInput").objectReferenceValue = joinInput;
            so.FindProperty("joinStatusText").objectReferenceValue = joinStatus;
            so.FindProperty("joinRoomButton").objectReferenceValue = joinBtn;
            so.FindProperty("joinBackToMenuButton").objectReferenceValue = joinBackBtn;

            so.FindProperty("offlineBackToMenuButton").objectReferenceValue = offlineBackBtn;
            so.ApplyModifiedProperties();

            // Default view: MainMenuPanel active, all subpanels hidden
            if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
            if (hostPanel != null) hostPanel.SetActive(false);
            if (joinPanel != null) joinPanel.SetActive(false);
            if (offlinePanel != null) offlinePanel.SetActive(false);
            if (howToPanel != null) howToPanel.SetActive(false);
            if (optionsPanel != null) optionsPanel.SetActive(false);
            if (quitPanel != null) quitPanel.SetActive(false);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[CartoonMenuBuilder] Successfully built Cartoon UI for MenuScene!");
        }

        private static void Enhance3DBackground()
        {
            // Warm sunny cartoon lighting
            GameObject lightGo = GameObject.Find("Directional Light");
            if (lightGo != null)
            {
                Light l = lightGo.GetComponent<Light>();
                if (l != null)
                {
                    l.color = new Color(1.0f, 0.96f, 0.86f);
                    l.intensity = 1.25f;
                    l.shadows = LightShadows.Soft;
                }
                lightGo.transform.rotation = Quaternion.Euler(42f, -38f, 0f);
            }

            // Match foreground Plane material to lush green grass color
            GameObject planeGo = GameObject.Find("Plane");
            if (planeGo != null)
            {
                var pr = planeGo.GetComponent<Renderer>();
                if (pr != null)
                {
                    string grassMatPath = "Assets/_Project/Resources/UI_Cartoon/M_CartoonGrass.mat";
                    Material grassMat = AssetDatabase.LoadAssetAtPath<Material>(grassMatPath);
                    if (grassMat == null)
                    {
                        Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                        grassMat = new Material(sh);
                        AssetDatabase.CreateAsset(grassMat, grassMatPath);
                    }
                    Color grassGreen = new Color(0.27f, 0.49f, 0.12f, 1f);
                    grassMat.color = grassGreen;
                    if (grassMat.HasProperty("_BaseColor")) grassMat.SetColor("_BaseColor", grassGreen);
                    if (grassMat.HasProperty("_Smoothness")) grassMat.SetFloat("_Smoothness", 0.08f);
                    pr.sharedMaterial = grassMat;
                }
            }

            // Frame MainCamera slightly right-shifted so left UI leaves the house, trees, and characters clear on the right
            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.transform.position = new Vector3(-1.8f, 3.6f, -9.8f);
                cam.transform.rotation = Quaternion.Euler(11f, 8f, 0f);
                cam.fieldOfView = 55f;
            }
        }

        private static void SetupCanvasScaler(GameObject go, int sortOrder)
        {
            if (go == null) return;
            Canvas c = go.GetComponent<Canvas>();
            if (c != null) c.sortingOrder = sortOrder;

            CanvasScaler cs = go.GetComponent<CanvasScaler>();
            if (cs == null) cs = go.AddComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920, 1080);
            cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            cs.matchWidthOrHeight = 0.5f;
        }

        private static void BuildMainMenuPanel(
            GameObject panel, MenuPanelController controller,
            Sprite spLogo, Sprite spPanel, Sprite spGreen, Sprite spYellow, Sprite spBlue, Sprite spCoral)
        {
            if (panel == null) return;

            // Full-screen transparent overlay container
            RectTransform rtRoot = EnsureRectTransform(panel);
            rtRoot.anchorMin = Vector2.zero;
            rtRoot.anchorMax = Vector2.one;
            rtRoot.offsetMin = Vector2.zero;
            rtRoot.offsetMax = Vector2.zero;
            Image rootImg = panel.GetComponent<Image>();
            if (rootImg != null)
            {
                rootImg.sprite = null;
                rootImg.color = new Color(0f, 0f, 0f, 0f);
                rootImg.raycastTarget = false;
            }

            // 1. Logo Game ở góc trên bên trái
            GameObject nameGo = FindChild(panel.transform, "NameGame");
            if (nameGo == null) nameGo = new GameObject("NameGame", typeof(RectTransform));
            nameGo.transform.SetParent(panel.transform, false);

            // Convert old TMP object into clean Cartoon Logo container
            var oldTmp = nameGo.GetComponent<TextMeshProUGUI>();
            if (oldTmp != null) UnityEngine.Object.DestroyImmediate(oldTmp);
            var oldImg = nameGo.GetComponent<Image>();
            Image logoImg = oldImg != null ? oldImg : nameGo.AddComponent<Image>();
            logoImg.sprite = spLogo;
            logoImg.preserveAspect = true;
            logoImg.color = Color.white;
            logoImg.raycastTarget = false;

            RectTransform rtLogo = EnsureRectTransform(nameGo);
            rtLogo.anchorMin = new Vector2(0f, 1f);
            rtLogo.anchorMax = new Vector2(0f, 1f);
            rtLogo.pivot = new Vector2(0f, 1f);
            rtLogo.anchoredPosition = new Vector2(60f, -32f);
            rtLogo.sizeDelta = new Vector2(540f, 200f);

            // 2. Card khung Menu lệch trái chứa 6 nút
            GameObject cardGo = FindChild(panel.transform, "CartoonMenuCard");
            if (cardGo == null)
            {
                cardGo = new GameObject("CartoonMenuCard", typeof(RectTransform), typeof(Image));
                cardGo.transform.SetParent(panel.transform, false);
            }
            RectTransform rtCard = EnsureRectTransform(cardGo);
            rtCard.anchorMin = new Vector2(0f, 0.5f);
            rtCard.anchorMax = new Vector2(0f, 0.5f);
            rtCard.pivot = new Vector2(0f, 0.5f);
            rtCard.anchoredPosition = new Vector2(70f, -95f);
            rtCard.sizeDelta = new Vector2(490f, 700f);

            Image cardImg = cardGo.GetComponent<Image>();
            cardImg.sprite = spPanel;
            cardImg.type = Image.Type.Sliced;
            cardImg.pixelsPerUnitMultiplier = 2.0f;
            cardImg.color = new Color(1f, 1f, 1f, 0.98f);

            // Add VerticalLayoutGroup for crisp uniform spacing
            VerticalLayoutGroup vlg = cardGo.GetComponent<VerticalLayoutGroup>();
            if (vlg == null) vlg = cardGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(34, 34, 36, 36);
            vlg.spacing = 16f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            var btnSpecs = new (string name, string label, Sprite sprite, UnityEngine.Events.UnityAction action)[]
            {
                ("HostGame", "TẠO PHÒNG", spGreen, controller.OpenHostGamePanel),
                ("JoinLobby", "VÀO PHÒNG", spYellow, controller.OpenJoinLobbyPanel),
                ("PlayOffline", "CHƠI OFFLINE", spYellow, controller.OpenPlayOfflinePanel),
                ("HowToPlay", "HƯỚNG DẪN", spBlue, controller.OpenHowToPlayPanel),
                ("Options", "CÀI ĐẶT", spBlue, controller.OpenOptionsPanel),
                ("Quit", "THOÁT GAME", spCoral, controller.OpenQuitConfirmPanel),
            };

            List<Button> navButtons = new List<Button>();
            for (int i = 0; i < btnSpecs.Length; i++)
            {
                var spec = btnSpecs[i];
                GameObject btnGo = FindChild(panel.transform, spec.name);
                if (btnGo == null) btnGo = FindChild(cardGo.transform, spec.name);
                if (btnGo == null) btnGo = new GameObject(spec.name, typeof(RectTransform), typeof(Image), typeof(Button));

                btnGo.transform.SetParent(cardGo.transform, false);
                btnGo.transform.SetSiblingIndex(i);

                Button btn = StyleCartoonButton(btnGo, spec.label, spec.sprite, 25, WhiteText, true);
                ClearAndAddPersistentListener(btn, spec.action);
                navButtons.Add(btn);
            }

            // Explicit vertical gamepad/keyboard navigation
            for (int i = 0; i < navButtons.Count; i++)
            {
                Navigation nav = new Navigation { mode = Navigation.Mode.Explicit };
                nav.selectOnUp = navButtons[(i - 1 + navButtons.Count) % navButtons.Count];
                nav.selectOnDown = navButtons[(i + 1) % navButtons.Count];
                navButtons[i].navigation = nav;
            }
        }

        private static void BuildHostGamePanel(
            GameObject panel, MenuPanelController controller,
            Sprite spPanel, Sprite spSlot, Sprite spGreen, Sprite spCoral,
            out TMP_InputField hostInput, out TMP_Text hostInfo, out TMP_Text hostStatus,
            out Button createBtn, out Button backBtn)
        {
            hostInput = null; hostInfo = null; hostStatus = null; createBtn = null; backBtn = null;
            if (panel == null) return;

            panel.SetActive(true);
            GameObject card = PrepareModalBackdropAndCard(panel, spPanel, new Vector2(740f, 680f), "TẠO PHÒNG CHƠI");

            // Map & Max Player existing children
            GameObject selectMap = FindChild(panel.transform, "SelectMap") ?? FindChild(card.transform, "SelectMap");
            GameObject mapDropdown = FindChild(panel.transform, "Dropdown") ?? FindChild(card.transform, "Dropdown");
            GameObject maxPlayer = FindChild(panel.transform, "MaximumPlayer") ?? FindChild(card.transform, "MaximumPlayer");
            GameObject maxDropdown = FindChild(panel.transform, "Dropdown (1)") ?? FindChild(card.transform, "Dropdown (1)");
            GameObject roomCodeLbl = FindChild(panel.transform, "RoomCode") ?? FindChild(card.transform, "RoomCode");
            GameObject roomInputGo = FindChild(panel.transform, "InputField (TMP)") ?? FindChild(card.transform, "InputField (TMP)");
            GameObject createGo = FindChild(panel.transform, "CreateButton") ?? FindChild(card.transform, "CreateButton");
            GameObject exitGo = FindChild(panel.transform, "Exit") ?? FindChild(card.transform, "Exit");

            // Row 1: Select Map
            if (selectMap != null)
            {
                selectMap.transform.SetParent(card.transform, false);
                ConfigureLabel(selectMap, "BẢN ĐỒ:", 22, BrownText, TextAlignmentOptions.Left, new Vector2(-190, 175), new Vector2(180, 44));
            }
            if (mapDropdown != null)
            {
                mapDropdown.transform.SetParent(card.transform, false);
                SkinDropdown(mapDropdown, spSlot, new Vector2(100, 175), new Vector2(350, 56));
            }

            // Row 2: Maximum Players
            if (maxPlayer != null)
            {
                maxPlayer.transform.SetParent(card.transform, false);
                ConfigureLabel(maxPlayer, "SỐ NGƯỜI:", 22, BrownText, TextAlignmentOptions.Left, new Vector2(-190, 100), new Vector2(180, 44));
            }
            if (maxDropdown != null)
            {
                maxDropdown.transform.SetParent(card.transform, false);
                SkinDropdown(maxDropdown, spSlot, new Vector2(100, 100), new Vector2(350, 56));
            }

            // Row 3: Room Code Input
            if (roomCodeLbl != null)
            {
                roomCodeLbl.transform.SetParent(card.transform, false);
                ConfigureLabel(roomCodeLbl, "MÃ PHÒNG:", 22, BrownText, TextAlignmentOptions.Left, new Vector2(-190, 25), new Vector2(180, 44));
            }
            if (roomInputGo != null)
            {
                roomInputGo.transform.SetParent(card.transform, false);
                hostInput = SkinInputField(roomInputGo, spSlot, "Để trống để tự tạo mã...", new Vector2(100, 25), new Vector2(350, 58));
            }

            // Info & Status Box
            GameObject infoBox = EnsureChildImage(card.transform, "HostInfoBox", spSlot, new Vector2(0, -85), new Vector2(600, 115));
            hostInfo = EnsureChildText(infoBox.transform, "HostRoomInfoText", "", 19, BrownText, TextAlignmentOptions.Center, Vector2.zero, new Vector2(560, 96));

            GameObject statusGo = EnsureChildObject(card.transform, "HostStatusText");
            hostStatus = ConfigureLabel(statusGo, "", 18, SubBrownText, TextAlignmentOptions.Center, new Vector2(0, -170), new Vector2(600, 36));

            // Buttons row
            if (createGo != null)
            {
                createGo.transform.SetParent(card.transform, false);
                RectTransform rt = EnsureRectTransform(createGo);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(145, -245);
                rt.sizeDelta = new Vector2(260, 76);
                createBtn = StyleCartoonButton(createGo, "TẠO PHÒNG", spGreen, 24, WhiteText, true);
            }
            if (exitGo != null)
            {
                exitGo.transform.SetParent(card.transform, false);
                RectTransform rt = EnsureRectTransform(exitGo);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(-145, -245);
                rt.sizeDelta = new Vector2(260, 76);
                backBtn = StyleCartoonButton(exitGo, "QUAY LẠI", spCoral, 24, WhiteText, true);
                ClearAndAddPersistentListener(backBtn, controller.BackToMainMenu);
            }
        }

        private static void BuildJoinLobbyPanel(
            GameObject panel, MenuPanelController controller,
            Sprite spPanel, Sprite spSlot, Sprite spGreen, Sprite spCoral,
            out TMP_InputField joinInput, out TMP_Text joinStatus,
            out Button joinBtn, out Button backBtn)
        {
            joinInput = null; joinStatus = null; joinBtn = null; backBtn = null;
            if (panel == null) return;

            panel.SetActive(true);
            GameObject card = PrepareModalBackdropAndCard(panel, spPanel, new Vector2(660f, 440f), "THAM GIA PHÒNG");

            GameObject roomLbl = FindChild(panel.transform, "RoomCode") ?? FindChild(card.transform, "RoomCode");
            GameObject inputGo = FindChild(panel.transform, "InputField (TMP)") ?? FindChild(card.transform, "InputField (TMP)");
            GameObject joinGo = FindChild(panel.transform, "JoinRoomButton") ?? FindChild(card.transform, "JoinRoomButton");
            GameObject exitGo = FindChild(panel.transform, "Exit") ?? FindChild(card.transform, "Exit");

            if (roomLbl != null)
            {
                roomLbl.transform.SetParent(card.transform, false);
                ConfigureLabel(roomLbl, "NHẬP MÃ PHÒNG:", 22, BrownText, TextAlignmentOptions.Center, new Vector2(0, 82), new Vector2(520, 40));
            }
            if (inputGo != null)
            {
                inputGo.transform.SetParent(card.transform, false);
                joinInput = SkinInputField(inputGo, spSlot, "Ví dụ: 1234", new Vector2(0, 20), new Vector2(460, 68));
            }

            GameObject statusGo = EnsureChildObject(card.transform, "JoinStatusText");
            joinStatus = ConfigureLabel(statusGo, "", 18, SubBrownText, TextAlignmentOptions.Center, new Vector2(0, -45), new Vector2(520, 36));

            if (joinGo != null)
            {
                joinGo.transform.SetParent(card.transform, false);
                RectTransform rt = EnsureRectTransform(joinGo);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(135, -125);
                rt.sizeDelta = new Vector2(240, 74);
                joinBtn = StyleCartoonButton(joinGo, "VÀO PHÒNG", spGreen, 24, WhiteText, true);
            }
            if (exitGo != null)
            {
                exitGo.transform.SetParent(card.transform, false);
                RectTransform rt = EnsureRectTransform(exitGo);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(-135, -125);
                rt.sizeDelta = new Vector2(240, 74);
                backBtn = StyleCartoonButton(exitGo, "QUAY LẠI", spCoral, 24, WhiteText, true);
                ClearAndAddPersistentListener(backBtn, controller.BackToMainMenu);
            }
        }

        private static void BuildPlayOfflinePanel(
            GameObject panel, MenuPanelController controller,
            Sprite spPanel, Sprite spCoral, out Button offlineBackBtn)
        {
            offlineBackBtn = null;
            if (panel == null) return;

            panel.SetActive(true);
            RectTransform rtPanel = EnsureRectTransform(panel);
            rtPanel.anchorMin = Vector2.zero;
            rtPanel.anchorMax = Vector2.one;
            rtPanel.offsetMin = Vector2.zero;
            rtPanel.offsetMax = Vector2.zero;

            // Remove old placeholder Canvas child if present
            Transform oldCanvas = panel.transform.Find("Canvas");
            if (oldCanvas != null) UnityEngine.Object.DestroyImmediate(oldCanvas.gameObject);

            // Clean Back Button at bottom-center below OfflineMenuLauncher OnGUI modal
            GameObject backGo = EnsureChildObject(panel.transform, "OfflineBackButton");
            RectTransform rtBack = EnsureRectTransform(backGo);
            rtBack.anchorMin = new Vector2(0.5f, 0f);
            rtBack.anchorMax = new Vector2(0.5f, 0f);
            rtBack.pivot = new Vector2(0.5f, 0f);
            rtBack.anchoredPosition = new Vector2(0f, 36f);
            rtBack.sizeDelta = new Vector2(260f, 70f);
            offlineBackBtn = StyleCartoonButton(backGo, "QUAY LẠI MENU", spCoral, 22, WhiteText, true);
            ClearAndAddPersistentListener(offlineBackBtn, controller.BackToMainMenu);
        }

        private static void BuildHowToPlayPanel(
            GameObject panel, MenuPanelController controller,
            Sprite spPanel, Sprite spSlot, Sprite spYellow, Sprite spGreen, Sprite spCoral,
            out GameObject thiefContent, out GameObject ownerContent)
        {
            thiefContent = null;
            ownerContent = null;
            if (panel == null) return;

            panel.SetActive(true);
            Transform oldCanvas = panel.transform.Find("Canvas");
            if (oldCanvas != null) UnityEngine.Object.DestroyImmediate(oldCanvas.gameObject);

            GameObject card = PrepareModalBackdropAndCard(panel, spPanel, new Vector2(940f, 650f), "HƯỚNG DẪN CHƠI");

            // Tab Buttons
            GameObject btnThiefGo = EnsureChildObject(card.transform, "TabThiefButton");
            RectTransform rtT = EnsureRectTransform(btnThiefGo);
            rtT.anchorMin = rtT.anchorMax = rtT.pivot = new Vector2(0.5f, 0.5f);
            rtT.anchoredPosition = new Vector2(-170f, 185f);
            rtT.sizeDelta = new Vector2(310f, 68f);
            Button btnThief = StyleCartoonButton(btnThiefGo, "PHE TRỘM XOÀI", spYellow, 22, WhiteText, true);
            ClearAndAddPersistentListener(btnThief, controller.ShowThiefGuide);

            GameObject btnOwnerGo = EnsureChildObject(card.transform, "TabOwnerButton");
            RectTransform rtO = EnsureRectTransform(btnOwnerGo);
            rtO.anchorMin = rtO.anchorMax = rtO.pivot = new Vector2(0.5f, 0.5f);
            rtO.anchoredPosition = new Vector2(170f, 185f);
            rtO.sizeDelta = new Vector2(310f, 68f);
            Button btnOwner = StyleCartoonButton(btnOwnerGo, "PHE CHỦ VƯỜN", spGreen, 22, WhiteText, true);
            ClearAndAddPersistentListener(btnOwner, controller.ShowOwnerGuide);

            // Content Box
            GameObject contentFrame = EnsureChildImage(card.transform, "GuideContentSlot", spSlot, new Vector2(0f, -20f), new Vector2(820f, 300f));

            thiefContent = EnsureChildObject(contentFrame.transform, "ThiefGuideContent");
            ConfigureLabel(thiefContent,
                "<b><size=26><color=#C66900>NHIỆM VỤ PHE TRỘM XOÀI</color></size></b>\n\n" +
                "• Di chuyển khéo léo vào vườn xoài và tìm các cây có quả chín vàng.\n" +
                "• Trèo cây hoặc dùng sào tre để hái đủ số lượng xoài mục tiêu.\n" +
                "• Né tránh Chủ Vườn, chó giữ vườn và cạm bẫy đặt quanh sân.\n" +
                "• Mang xoài về điểm tập kết an toàn trước khi hết giờ để chiến thắng!",
                21, BrownText, TextAlignmentOptions.TopLeft, Vector2.zero, new Vector2(750f, 240f));

            ownerContent = EnsureChildObject(contentFrame.transform, "OwnerGuideContent");
            ConfigureLabel(ownerContent,
                "<b><size=26><color=#2E7D32>NHIỆM VỤ PHE CHỦ VƯỜN</color></size></b>\n\n" +
                "• Tuần tra quanh vườn xoài, bảo vệ các gốc cây có quả chín.\n" +
                "• Lắng nghe tiếng động và quan sát chó giữ vườn đánh hơi kẻ trộm.\n" +
                "• Đặt bẫy hợp lý và ném dép chuẩn xác để hạ gục tên trộm.\n" +
                "• Ngăn không cho phe Trộm mang đủ xoài thoát ra ngoài đến hết giờ!",
                21, BrownText, TextAlignmentOptions.TopLeft, Vector2.zero, new Vector2(750f, 240f));
            ownerContent.SetActive(false);

            // Back Button
            GameObject backGo = EnsureChildObject(card.transform, "HowToPlayBackButton");
            RectTransform rtB = EnsureRectTransform(backGo);
            rtB.anchorMin = rtB.anchorMax = rtB.pivot = new Vector2(0.5f, 0.5f);
            rtB.anchoredPosition = new Vector2(0f, -235f);
            rtB.sizeDelta = new Vector2(280f, 72f);
            Button btnBack = StyleCartoonButton(backGo, "ĐÃ HIỂU / ĐÓNG", spCoral, 22, WhiteText, true);
            ClearAndAddPersistentListener(btnBack, controller.BackToMainMenu);
        }

        private static void BuildOptionsPanel(
            GameObject panel, MenuPanelController controller,
            Sprite spPanel, Sprite spSlot, Sprite spBlue, Sprite spCoral)
        {
            if (panel == null) return;

            panel.SetActive(true);
            Transform oldCanvas = panel.transform.Find("Canvas");
            if (oldCanvas != null) UnityEngine.Object.DestroyImmediate(oldCanvas.gameObject);

            GameObject card = PrepareModalBackdropAndCard(panel, spPanel, new Vector2(760f, 560f), "CÀI ĐẶT GAME");

            OptionsMenuController optCtrl = panel.GetComponent<OptionsMenuController>();
            if (optCtrl == null) optCtrl = panel.AddComponent<OptionsMenuController>();

            // 1. Volume Slider Row
            GameObject volLbl = EnsureChildObject(card.transform, "VolumeLabel");
            ConfigureLabel(volLbl, "ÂM LƯỢNG:", 22, BrownText, TextAlignmentOptions.Left, new Vector2(-235f, 115f), new Vector2(180f, 44f));

            GameObject volSliderGo = FindChild(card.transform, "VolumeSlider");
            if (volSliderGo == null)
            {
                volSliderGo = DefaultControls.CreateSlider(new DefaultControls.Resources());
                volSliderGo.name = "VolumeSlider";
                volSliderGo.transform.SetParent(card.transform, false);
            }
            RectTransform rtSlider = EnsureRectTransform(volSliderGo);
            rtSlider.anchorMin = rtSlider.anchorMax = rtSlider.pivot = new Vector2(0.5f, 0.5f);
            rtSlider.anchoredPosition = new Vector2(35f, 115f);
            rtSlider.sizeDelta = new Vector2(310f, 34f);

            var bgImg = volSliderGo.transform.Find("Background")?.GetComponent<Image>();
            if (bgImg != null) { bgImg.sprite = spSlot; bgImg.type = Image.Type.Sliced; }
            var fillImg = volSliderGo.transform.Find("Fill Area/Fill")?.GetComponent<Image>();
            if (fillImg != null) { fillImg.color = new Color(0.32f, 0.78f, 0.14f, 1f); }
            var handleImg = volSliderGo.transform.Find("Handle Slide Area/Handle")?.GetComponent<Image>();
            if (handleImg != null) { handleImg.sprite = spBlue; handleImg.type = Image.Type.Sliced; }

            GameObject volValGo = EnsureChildObject(card.transform, "VolumeValueText");
            TMP_Text volValTxt = ConfigureLabel(volValGo, "85%", 22, BrownText, TextAlignmentOptions.Right, new Vector2(245f, 115f), new Vector2(80f, 44f));

            // 2. Quality Dropdown Row
            GameObject qualLbl = EnsureChildObject(card.transform, "QualityLabel");
            ConfigureLabel(qualLbl, "ĐỒ HỌA:", 22, BrownText, TextAlignmentOptions.Left, new Vector2(-235f, 25f), new Vector2(180f, 44f));

            GameObject qualDropGo = FindChild(card.transform, "QualityDropdown");
            if (qualDropGo == null)
            {
                qualDropGo = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
                qualDropGo.name = "QualityDropdown";
                qualDropGo.transform.SetParent(card.transform, false);
            }
            SkinDropdown(qualDropGo, spSlot, new Vector2(95f, 25f), new Vector2(360f, 56f));
            TMP_Dropdown qualDrop = qualDropGo.GetComponent<TMP_Dropdown>();
            qualDrop.ClearOptions();
            var qOptions = new List<string>(QualitySettings.names);
            if (qOptions.Count == 0) qOptions.AddRange(new[] { "Low", "Medium", "High" });
            qualDrop.AddOptions(qOptions);

            // 3. Fullscreen Toggle Row
            GameObject fsLbl = EnsureChildObject(card.transform, "FullscreenLabel");
            ConfigureLabel(fsLbl, "TOÀN MÀN HÌNH:", 22, BrownText, TextAlignmentOptions.Left, new Vector2(-190f, -65f), new Vector2(270f, 44f));

            GameObject fsToggleGo = FindChild(card.transform, "FullscreenToggle");
            if (fsToggleGo == null)
            {
                fsToggleGo = DefaultControls.CreateToggle(new DefaultControls.Resources());
                fsToggleGo.name = "FullscreenToggle";
                fsToggleGo.transform.SetParent(card.transform, false);
            }
            RectTransform rtToggle = EnsureRectTransform(fsToggleGo);
            rtToggle.anchorMin = rtToggle.anchorMax = rtToggle.pivot = new Vector2(0.5f, 0.5f);
            rtToggle.anchoredPosition = new Vector2(110f, -65f);
            rtToggle.sizeDelta = new Vector2(48f, 48f);
            var tLabel = fsToggleGo.transform.Find("Label");
            if (tLabel != null) tLabel.gameObject.SetActive(false);
            var tBg = fsToggleGo.transform.Find("Background")?.GetComponent<RectTransform>();
            if (tBg != null)
            {
                tBg.anchorMin = Vector2.zero; tBg.anchorMax = Vector2.one;
                tBg.offsetMin = Vector2.zero; tBg.offsetMax = Vector2.zero;
                var bgI = tBg.GetComponent<Image>();
                if (bgI != null) { bgI.sprite = spSlot; bgI.type = Image.Type.Sliced; }
            }
            var tCheck = fsToggleGo.transform.Find("Background/Checkmark")?.GetComponent<RectTransform>();
            if (tCheck != null)
            {
                tCheck.anchorMin = new Vector2(0.2f, 0.2f); tCheck.anchorMax = new Vector2(0.8f, 0.8f);
                tCheck.offsetMin = Vector2.zero; tCheck.offsetMax = Vector2.zero;
                var chkI = tCheck.GetComponent<Image>();
                if (chkI != null) chkI.color = new Color(0.25f, 0.72f, 0.12f, 1f);
            }

            // Wire OptionsMenuController
            optCtrl.volumeSlider = volSliderGo.GetComponent<Slider>();
            optCtrl.volumeValueText = volValTxt;
            optCtrl.qualityDropdown = qualDrop;
            optCtrl.fullscreenToggle = fsToggleGo.GetComponent<Toggle>();

            // 4. Save & Close Button
            GameObject backGo = EnsureChildObject(card.transform, "OptionsBackButton");
            RectTransform rtB = EnsureRectTransform(backGo);
            rtB.anchorMin = rtB.anchorMax = rtB.pivot = new Vector2(0.5f, 0.5f);
            rtB.anchoredPosition = new Vector2(0f, -185f);
            rtB.sizeDelta = new Vector2(280f, 72f);
            Button btnBack = StyleCartoonButton(backGo, "LƯU & QUAY LẠI", spCoral, 22, WhiteText, true);
            ClearAndAddPersistentListener(btnBack, controller.BackToMainMenu);
        }

        private static void BuildQuitPanel(
            GameObject panel, MenuPanelController controller,
            Sprite spPanel, Sprite spGreen, Sprite spCoral)
        {
            if (panel == null) return;

            panel.SetActive(true);
            // QuitPanel originally had a Button component on root, remove it so it acts cleanly as a modal backdrop
            Button rootBtn = panel.GetComponent<Button>();
            if (rootBtn != null) UnityEngine.Object.DestroyImmediate(rootBtn);
            Transform oldTmp = panel.transform.Find("Text (TMP)");
            if (oldTmp != null) UnityEngine.Object.DestroyImmediate(oldTmp.gameObject);

            GameObject card = PrepareModalBackdropAndCard(panel, spPanel, new Vector2(620f, 340f), "XÁC NHẬN THOÁT");

            GameObject msgGo = EnsureChildObject(card.transform, "QuitMessageText");
            ConfigureLabel(msgGo, "Bạn có chắc chắn muốn thoát khỏi\n<b>Who Stole The Mango?</b>", 22, BrownText, TextAlignmentOptions.Center, new Vector2(0f, 15f), new Vector2(540f, 90f));

            GameObject cancelGo = EnsureChildObject(card.transform, "CancelQuitButton");
            RectTransform rtCancel = EnsureRectTransform(cancelGo);
            rtCancel.anchorMin = rtCancel.anchorMax = rtCancel.pivot = new Vector2(0.5f, 0.5f);
            rtCancel.anchoredPosition = new Vector2(-130f, -85f);
            rtCancel.sizeDelta = new Vector2(230f, 72f);
            Button btnCancel = StyleCartoonButton(cancelGo, "Ở LẠI CHƠI", spGreen, 22, WhiteText, true);
            ClearAndAddPersistentListener(btnCancel, controller.BackToMainMenu);

            GameObject confirmGo = EnsureChildObject(card.transform, "ConfirmQuitButton");
            RectTransform rtConfirm = EnsureRectTransform(confirmGo);
            rtConfirm.anchorMin = rtConfirm.anchorMax = rtConfirm.pivot = new Vector2(0.5f, 0.5f);
            rtConfirm.anchoredPosition = new Vector2(130f, -85f);
            rtConfirm.sizeDelta = new Vector2(230f, 72f);
            Button btnConfirm = StyleCartoonButton(confirmGo, "THOÁT NGAY", spCoral, 22, WhiteText, true);
            ClearAndAddPersistentListener(btnConfirm, controller.ConfirmQuit);
        }

        // =========================================================================
        // HELPERS
        // =========================================================================

        private static GameObject PrepareModalBackdropAndCard(GameObject panel, Sprite spPanel, Vector2 cardSize, string titleText)
        {
            RectTransform rtPanel = EnsureRectTransform(panel);
            rtPanel.anchorMin = Vector2.zero;
            rtPanel.anchorMax = Vector2.one;
            rtPanel.offsetMin = Vector2.zero;
            rtPanel.offsetMax = Vector2.zero;

            Image bg = panel.GetComponent<Image>();
            if (bg == null) bg = panel.AddComponent<Image>();
            bg.sprite = null;
            bg.color = new Color(0.05f, 0.08f, 0.12f, 0.62f);
            bg.raycastTarget = true;

            GameObject card = EnsureChildImage(panel.transform, "CartoonModalCard", spPanel, Vector2.zero, cardSize);
            GameObject titleGo = EnsureChildObject(card.transform, "ModalTitle");
            RectTransform rtTitle = EnsureRectTransform(titleGo);
            rtTitle.anchorMin = new Vector2(0.5f, 1f);
            rtTitle.anchorMax = new Vector2(0.5f, 1f);
            rtTitle.pivot = new Vector2(0.5f, 1f);
            rtTitle.anchoredPosition = new Vector2(0f, -34f);
            rtTitle.sizeDelta = new Vector2(cardSize.x - 80f, 54f);
            ConfigureTMP(titleGo, titleText, 32, new Color(0.76f, 0.34f, 0.04f, 1f), TextAlignmentOptions.Center, true);

            return card;
        }

        private static Button StyleCartoonButton(GameObject btnGo, string text, Sprite sprite, float fontSize, Color textColor, bool bold)
        {
            Image img = btnGo.GetComponent<Image>();
            if (img == null) img = btnGo.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            // Green sprite has taller native pixel height (440px vs ~300px), scale PPU accordingly so corners stay round
            img.pixelsPerUnitMultiplier = (sprite != null && sprite.name.Contains("Green")) ? 4.3f : 3.2f;
            img.color = Color.white;

            Button btn = btnGo.GetComponent<Button>();
            if (btn == null) btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = img;

            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1f, 0.98f, 0.88f, 1f);
            colors.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            colors.selectedColor = new Color(1f, 0.96f, 0.82f, 1f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.8f);
            btn.colors = colors;

            if (btnGo.GetComponent<UIButtonJuice>() == null)
                btnGo.AddComponent<UIButtonJuice>();

            // Find or create label child
            TextMeshProUGUI tmp = btnGo.GetComponentInChildren<TextMeshProUGUI>(true);
            GameObject textGo = tmp != null ? tmp.gameObject : EnsureChildObject(btnGo.transform, "Text (TMP)");
            RectTransform rtText = EnsureRectTransform(textGo);
            rtText.anchorMin = Vector2.zero;
            rtText.anchorMax = Vector2.one;
            rtText.offsetMin = new Vector2(16f, 6f);
            rtText.offsetMax = new Vector2(-16f, -2f);

            tmp = ConfigureTMP(textGo, bold ? $"<b>{text}</b>" : text, fontSize, textColor, TextAlignmentOptions.Center, true);
            tmp.raycastTarget = false;
            return btn;
        }

        private static TMP_InputField SkinInputField(GameObject go, Sprite spSlot, string placeholderMsg, Vector2 pos, Vector2 size)
        {
            RectTransform rt = EnsureRectTransform(go);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            if (img != null) { img.sprite = spSlot; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 2.8f; img.color = Color.white; }

            TMP_InputField input = go.GetComponent<TMP_InputField>();
            if (input != null)
            {
                if (input.textViewport != null)
                {
                    input.textViewport.anchorMin = Vector2.zero;
                    input.textViewport.anchorMax = Vector2.one;
                    input.textViewport.offsetMin = new Vector2(18f, 8f);
                    input.textViewport.offsetMax = new Vector2(-18f, -8f);
                }
                if (input.textComponent != null)
                {
                    input.textComponent.color = BrownText;
                    input.textComponent.fontSize = 20;
                    input.textComponent.fontStyle = FontStyles.Bold;
                    input.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
                }
                if (input.placeholder is TMP_Text ph)
                {
                    ph.text = placeholderMsg;
                    ph.color = new Color(0.52f, 0.36f, 0.22f, 0.72f);
                    ph.fontSize = 18;
                    ph.alignment = TextAlignmentOptions.MidlineLeft;
                }
            }
            return input;
        }

        private static void SkinDropdown(GameObject go, Sprite spSlot, Vector2 pos, Vector2 size)
        {
            RectTransform rt = EnsureRectTransform(go);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = go.GetComponent<Image>();
            if (img != null) { img.sprite = spSlot; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 2.8f; img.color = Color.white; }

            Transform arrow = go.transform.Find("Arrow");
            if (arrow != null)
            {
                RectTransform rtArr = EnsureRectTransform(arrow.gameObject);
                rtArr.anchorMin = rtArr.anchorMax = new Vector2(1f, 0.5f);
                rtArr.pivot = new Vector2(1f, 0.5f);
                rtArr.anchoredPosition = new Vector2(-14f, 0f);
                rtArr.sizeDelta = new Vector2(22f, 22f);
            }

            TMP_Dropdown dd = go.GetComponent<TMP_Dropdown>();
            if (dd != null && dd.captionText != null)
            {
                RectTransform rtCap = dd.captionText.rectTransform;
                rtCap.anchorMin = Vector2.zero;
                rtCap.anchorMax = Vector2.one;
                rtCap.offsetMin = new Vector2(18f, 4f);
                rtCap.offsetMax = new Vector2(-42f, -4f);
                dd.captionText.color = BrownText;
                dd.captionText.fontSize = 20;
                dd.captionText.fontStyle = FontStyles.Bold;
                dd.captionText.alignment = TextAlignmentOptions.MidlineLeft;
            }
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
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (tmp == null) tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            if (addShadow)
            {
                Shadow sh = go.GetComponent<Shadow>();
                if (sh == null) sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0.15f, 0.06f, 0.01f, 0.85f);
                sh.effectDistance = new Vector2(0f, -3f);
                Outline ol = go.GetComponent<Outline>();
                if (ol == null) ol = go.AddComponent<Outline>();
                ol.effectColor = new Color(0.18f, 0.08f, 0.02f, 0.75f);
                ol.effectDistance = new Vector2(1.5f, -1.5f);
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

            Image img = go.GetComponent<Image>();
            if (img == null) img = go.AddComponent<Image>();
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

        private static RectTransform EnsureRectTransform(GameObject go)
        {
            RectTransform rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            return rt;
        }

        private static GameObject FindChild(Transform parent, string name)
        {
            if (parent == null) return null;
            Transform t = parent.Find(name);
            if (t != null) return t.gameObject;
            foreach (var child in parent.GetComponentsInChildren<Transform>(true))
            {
                if (child != parent && child.name == name) return child.gameObject;
            }
            return null;
        }

        private static GameObject FindInScene(string name, Transform parent)
        {
            if (parent != null)
            {
                var found = FindChild(parent, name);
                if (found != null) return found;
            }
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t.name == name && t.gameObject.scene.IsValid())
                    return t.gameObject;
            }
            return null;
        }
    }
}
#endif
