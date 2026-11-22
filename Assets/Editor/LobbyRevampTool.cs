#if UNITY_EDITOR
using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MangoHeist.EditorTools
{
    public static class LobbyRevampTool
    {
        private const string UI_PATH = "Assets/_Project/Resources/UI/";

        [MenuItem("Tools/Antigravity MCP/Cải tạo LobbyScene Toàn Diện")]
        public static string RevampLobby()
        {
            try
            {
                Scene scene = SceneManager.GetActiveScene();
                if (string.IsNullOrEmpty(scene.name) || !scene.name.Equals("LobbyScene", StringComparison.OrdinalIgnoreCase))
                {
                    scene = EditorSceneManager.OpenScene("Assets/Scenes/LobbyScene.unity");
                }

                Debug.Log($"[LobbyRevamp] Đang cải tạo toàn diện 3D & UI cho: {scene.name}");

                // =========================================================================
                // 1. NÂNG CẤP MÔI TRƯỜNG 3D VÀ NHÂN VẬT SYNTY (CHUẨN MENUSCENE)
                // =========================================================================
                Camera cam = Camera.main;
                if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
                Vector3 camPos = cam != null ? cam.transform.position : new Vector3(0, 4.4f, -10.27f);

                // Tìm mặt đất
                GameObject groundGo = GameObject.Find("Ground");
                GameObject planeGo = GameObject.Find("Plane");
                float groundY = 0.48f;
                if (groundGo != null)
                {
                    groundY = groundGo.transform.position.y;
                    var rend = groundGo.GetComponent<Renderer>();
                    if (rend != null) groundY = rend.bounds.max.y;
                }
                else if (planeGo != null)
                {
                    groundY = planeGo.transform.position.y;
                    var rend = planeGo.GetComponent<Renderer>();
                    if (rend != null) groundY = rend.bounds.max.y;
                }

                // Gán chất liệu cỏ sân vườn xanh tươi (M_YFGM_GrassLeafs01)
                string grassPath = "Assets/YughuesFreeGroundMaterials/Materials/M_YFGM_GrassLeafs01.mat";
                Material grassMat = AssetDatabase.LoadAssetAtPath<Material>(grassPath);
                if (grassMat != null)
                {
                    if (groundGo != null && groundGo.GetComponent<Renderer>() != null)
                    {
                        groundGo.GetComponent<Renderer>().sharedMaterial = grassMat;
                    }
                    if (planeGo != null && planeGo.GetComponent<Renderer>() != null)
                    {
                        planeGo.GetComponent<Renderer>().sharedMaterial = grassMat;
                    }
                }

                // Ẩn tất cả các capsule placeholder cũ (Gardener, Steal, StealMangoes)
                string[] oldCapsules = new string[] { "Gardener", "Steal", "StealMangoes", "Player" };
                var allObjs = Resources.FindObjectsOfTypeAll<GameObject>();
                foreach (var g in allObjs)
                {
                    if (g.scene == scene)
                    {
                        foreach (var name in oldCapsules)
                        {
                            if (g.name.Equals(name, StringComparison.OrdinalIgnoreCase))
                            {
                                g.SetActive(false);
                            }
                        }
                    }
                }

                // Cập nhật ánh sáng Directional Light sang hoàng hôn vàng ấm rực rỡ
                GameObject lightGo = GameObject.Find("Directional Light");
                if (lightGo != null)
                {
                    Light light = lightGo.GetComponent<Light>();
                    if (light != null)
                    {
                        light.color = new Color(1.0f, 0.94f, 0.84f);
                        light.intensity = 1.30f;
                        light.shadows = LightShadows.Soft;
                        lightGo.transform.rotation = Quaternion.Euler(38f, -40f, 0f);
                    }
                }

                // Xóa instance nhân vật cũ nếu có để tạo mới sạch đẹp
                GameObject oldCharInst = GameObject.Find("MangoHeist_Characters_Detailed");
                if (oldCharInst != null)
                {
                    UnityEngine.Object.DestroyImmediate(oldCharInst);
                }

                // Import và thiết lập FBX nhân vật chi tiết
                string fbxPath = "Assets/Models/MangoHeist_Characters_Detailed.fbx";
                AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);

                // Khởi tạo các Material Synty
                string matDir = "Assets/Models/Materials/";
                if (!Directory.Exists(matDir)) Directory.CreateDirectory(matDir);

                Material GetOrCreateMat(string name, Color color, float roughness = 0.6f)
                {
                    string path = matDir + name + ".mat";
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null)
                    {
                        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
                        if (sh == null) sh = Shader.Find("Standard");
                        m = new Material(sh);
                        AssetDatabase.CreateAsset(m, path);
                    }
                    m.color = color;
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 1f - roughness);
                    return m;
                }

                Material mSkinBoy = GetOrCreateMat("M_SkinBoy", new Color(0.92f, 0.72f, 0.56f));
                Material mSkinOld = GetOrCreateMat("M_SkinOld", new Color(0.82f, 0.58f, 0.42f));
                Material mBaBaBrown = GetOrCreateMat("M_AoBaBaBrown", new Color(0.34f, 0.20f, 0.11f));
                Material mPantsOld = GetOrCreateMat("M_PantsOld", new Color(0.16f, 0.15f, 0.14f));
                Material mShirtBoy = GetOrCreateMat("M_ShirtBoy", new Color(0.92f, 0.90f, 0.86f));
                Material mShortsBoy = GetOrCreateMat("M_ShortsBoy", new Color(0.18f, 0.46f, 0.74f));
                Material mDogGold = GetOrCreateMat("M_DogGold", new Color(0.94f, 0.70f, 0.36f));
                Material mDogWhite = GetOrCreateMat("M_DogWhite", new Color(0.98f, 0.96f, 0.92f));
                Material mGoldMango = GetOrCreateMat("M_RipeMango", new Color(1.0f, 0.74f, 0.05f), 0.2f);
                Material mStraw = GetOrCreateMat("M_Straw", new Color(0.88f, 0.76f, 0.48f));
                Material mBamboo = GetOrCreateMat("M_Bamboo", new Color(0.64f, 0.72f, 0.32f));
                Material mTreeCanopy = GetOrCreateMat("M_TreeCanopy", new Color(0.18f, 0.48f, 0.14f));
                Material mTreeBark = GetOrCreateMat("M_TreeBark", new Color(0.28f, 0.18f, 0.10f));
                Material mPottery = GetOrCreateMat("M_Pottery", new Color(0.58f, 0.28f, 0.14f), 0.3f);
                Material mBlack = GetOrCreateMat("M_Black", new Color(0.05f, 0.05f, 0.05f));
                Material mRed = GetOrCreateMat("M_RedCloth", new Color(0.84f, 0.16f, 0.14f));
                Material mKhanRan = GetOrCreateMat("M_KhanRan", new Color(0.85f, 0.85f, 0.85f));

                // Instantiate Prefab nhân vật 3D vào LobbyScene
                GameObject fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbxPrefab != null)
                {
                    GameObject charInst = PrefabUtility.InstantiatePrefab(fbxPrefab) as GameObject;
                    if (charInst == null) charInst = UnityEngine.Object.Instantiate(fbxPrefab);
                    charInst.name = "MangoHeist_Characters_Detailed";

                    // Gán Material tương ứng cho từng part
                    Renderer[] rends = charInst.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in rends)
                    {
                        string rname = r.gameObject.name.ToLower();
                        if (rname.Contains("skin") || rname.Contains("head") || rname.Contains("foot") || rname.Contains("nose"))
                        {
                            r.sharedMaterial = rname.Contains("bb") ? mSkinOld : mSkinBoy;
                        }
                        else if (rname.Contains("baba") || rname.Contains("torso") && rname.Contains("bb") || rname.Contains("arml") && rname.Contains("bb") || rname.Contains("armr") && rname.Contains("bb"))
                        {
                            r.sharedMaterial = mBaBaBrown;
                        }
                        else if (rname.Contains("pants") || rname.Contains("clog"))
                        {
                            r.sharedMaterial = mPantsOld;
                        }
                        else if (rname.Contains("shirt") || rname.Contains("torso") && rname.Contains("tc") || rname.Contains("arml") && rname.Contains("tc") || rname.Contains("armr") && rname.Contains("tc"))
                        {
                            r.sharedMaterial = mShirtBoy;
                        }
                        else if (rname.Contains("shorts"))
                        {
                            r.sharedMaterial = mShortsBoy;
                        }
                        else if (rname.Contains("nonla") || rname.Contains("satchel") || rname.Contains("straw") || rname.Contains("net"))
                        {
                            r.sharedMaterial = mStraw;
                        }
                        else if (rname.Contains("pole") || rname.Contains("bamboo") || rname.Contains("fence"))
                        {
                            r.sharedMaterial = mBamboo;
                        }
                        else if (rname.Contains("cv_body") || rname.Contains("cv_head") || rname.Contains("ear") || rname.Contains("tail"))
                        {
                            r.sharedMaterial = mDogGold;
                        }
                        else if (rname.Contains("cv_snout") || rname.Contains("paw"))
                        {
                            r.sharedMaterial = mDogWhite;
                        }
                        else if (rname.Contains("mango"))
                        {
                            r.sharedMaterial = mGoldMango;
                        }
                        else if (rname.Contains("tree") && rname.Contains("canopy"))
                        {
                            r.sharedMaterial = mTreeCanopy;
                        }
                        else if (rname.Contains("trunk"))
                        {
                            r.sharedMaterial = mTreeBark;
                        }
                        else if (rname.Contains("lusanh") || rname.Contains("pottery"))
                        {
                            r.sharedMaterial = mPottery;
                        }
                        else if (rname.Contains("scarf") || rname.Contains("khanran"))
                        {
                            r.sharedMaterial = mKhanRan;
                        }
                        else if (rname.Contains("collar") || rname.Contains("red"))
                        {
                            r.sharedMaterial = mRed;
                        }
                        else if (rname.Contains("eye") || rname.Contains("brow") || rname.Contains("stache") || rname.Contains("black"))
                        {
                            r.sharedMaterial = mBlack;
                        }
                    }

                    // Tọa độ đặt nhân vật: Đứng ở trung tâm sân vườn giữa 2 thẻ UI
                    charInst.transform.localScale = Vector3.one * 1.35f;
                    charInst.transform.position = new Vector3(0f, groundY + 0.90f, -0.6f);

                    if (cam != null)
                    {
                        Vector3 lookDir = (camPos - charInst.transform.position);
                        lookDir.y = 0;
                        if (lookDir.sqrMagnitude > 0.001f)
                        {
                            charInst.transform.rotation = Quaternion.LookRotation(lookDir) * Quaternion.Euler(0, 5f, 0);
                        }
                    }

                    Debug.Log($"[LobbyRevamp] Đã đặt nhân vật 3D Synty tại vị trí {charInst.transform.position}");
                }


                // =========================================================================
                // 2. NÂNG CẤP GIAO DIỆN LOBBY UI (CANVAS, CARDS, MODAL)
                // =========================================================================
                // 2.1 Tải sprites
                Sprite spMainCard = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_MainCard_BambooFrame.png");
                Sprite spTitleLogo = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Title_Logo.png");
                Sprite spBtnGreen = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Btn_Green.png");
                Sprite spBtnBlue = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Btn_Blue.png");
                Sprite spBtnGrey = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Btn_Grey.png");
                Sprite spInputSlot = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Input_Slot.png");

                // 2.2 Tìm Canvas & Cấu hình CanvasScaler
                Canvas canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
                if (canvas == null) return "{\"error\":\"Khong tim thay Canvas trong LobbyScene\"}";

                CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
                if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.matchWidthOrHeight = 0.5f;

                // 2.3 Lấy Controller
                MangoHeist.UI.LobbySceneUIController controller = UnityEngine.Object.FindAnyObjectByType<MangoHeist.UI.LobbySceneUIController>();
                if (controller == null) return "{\"error\":\"Khong tim thay LobbySceneUIController trong LobbyScene\"}";

                // 2.4 Panel chính với nền trong suốt dịu nhẹ để lộ khung cảnh 3D sống động
                GameObject mainPanel = GameObject.Find("Panel");
                if (mainPanel == null)
                {
                    var pTr = canvas.transform.Find("Panel");
                    if (pTr != null) mainPanel = pTr.gameObject;
                }

                GameObject roleModal = GameObject.Find("RoleSelectionPanel");
                if (roleModal == null)
                {
                    var rTr = canvas.transform.Find("RoleSelectionPanel");
                    if (rTr != null) roleModal = rTr.gameObject;
                }

                if (mainPanel != null)
                {
                    RectTransform rtMain = mainPanel.GetComponent<RectTransform>();
                    rtMain.anchorMin = Vector2.zero;
                    rtMain.anchorMax = Vector2.one;
                    rtMain.offsetMin = Vector2.zero;
                    rtMain.offsetMax = Vector2.zero;

                    Image imgMain = mainPanel.GetComponent<Image>();
                    if (imgMain != null)
                    {
                        imgMain.color = new Color(0, 0, 0, 0.12f); // Nền siêu trong suốt để thưởng thức vườn xoài 3D
                    }
                }

                // =========================================================================
                // A. TOP BAR: Logo, Mã Phòng & Trạng Thái, Huy Hiệu Người Chơi
                // =========================================================================
                GameObject topBar = GameObject.Find("Lobby_TopBar");
                if (topBar == null)
                {
                    topBar = new GameObject("Lobby_TopBar", typeof(RectTransform));
                    topBar.transform.SetParent(mainPanel != null ? mainPanel.transform : canvas.transform, false);
                }
                RectTransform rtTopBar = topBar.GetComponent<RectTransform>();
                rtTopBar.anchorMin = new Vector2(0.5f, 1f);
                rtTopBar.anchorMax = new Vector2(0.5f, 1f);
                rtTopBar.pivot = new Vector2(0.5f, 1f);
                rtTopBar.anchoredPosition = new Vector2(0f, -50f);
                rtTopBar.sizeDelta = new Vector2(1780f, 95f);

                // A.1 Logo
                GameObject logoGo = GameObject.Find("Lobby_Logo");
                if (logoGo == null)
                {
                    logoGo = new GameObject("Lobby_Logo", typeof(RectTransform), typeof(Image));
                    logoGo.transform.SetParent(topBar.transform, false);
                }
                RectTransform rtLogo = logoGo.GetComponent<RectTransform>();
                rtLogo.anchorMin = new Vector2(0f, 0.5f);
                rtLogo.anchorMax = new Vector2(0f, 0.5f);
                rtLogo.pivot = new Vector2(0f, 0.5f);
                rtLogo.anchoredPosition = new Vector2(10f, 0f);
                rtLogo.sizeDelta = new Vector2(260f, 90f);
                Image imgLogo = logoGo.GetComponent<Image>();
                if (spTitleLogo != null)
                {
                    imgLogo.sprite = spTitleLogo;
                    imgLogo.preserveAspect = true;
                }

                // A.2 Thẻ Mã Phòng ở giữa
                GameObject roomBox = GameObject.Find("Lobby_RoomCodeBox");
                if (roomBox == null)
                {
                    roomBox = new GameObject("Lobby_RoomCodeBox", typeof(RectTransform), typeof(Image));
                    roomBox.transform.SetParent(topBar.transform, false);
                }
                RectTransform rtRoomBox = roomBox.GetComponent<RectTransform>();
                rtRoomBox.anchorMin = new Vector2(0.5f, 0.5f);
                rtRoomBox.anchorMax = new Vector2(0.5f, 0.5f);
                rtRoomBox.pivot = new Vector2(0.5f, 0.5f);
                rtRoomBox.anchoredPosition = Vector2.zero;
                rtRoomBox.sizeDelta = new Vector2(440f, 85f);
                Image imgRoomBox = roomBox.GetComponent<Image>();
                if (spInputSlot != null)
                {
                    imgRoomBox.sprite = spInputSlot;
                    imgRoomBox.type = Image.Type.Sliced;
                }

                // RoomCodeText
                GameObject roomCodeGo = GameObject.Find("RomeCode");
                if (roomCodeGo == null) roomCodeGo = GameObject.Find("RoomCode");
                if (roomCodeGo == null)
                {
                    roomCodeGo = new GameObject("RoomCode", typeof(RectTransform), typeof(TextMeshProUGUI));
                }
                roomCodeGo.name = "RoomCode";
                roomCodeGo.transform.SetParent(roomBox.transform, false);
                RectTransform rtRoomCode = roomCodeGo.GetComponent<RectTransform>();
                rtRoomCode.anchorMin = new Vector2(0.5f, 0.5f);
                rtRoomCode.anchorMax = new Vector2(0.5f, 0.5f);
                rtRoomCode.pivot = new Vector2(0.5f, 0.5f);
                rtRoomCode.anchoredPosition = new Vector2(0f, 15f);
                rtRoomCode.sizeDelta = new Vector2(420f, 36f);
                TextMeshProUGUI tmpRoom = roomCodeGo.GetComponent<TextMeshProUGUI>();
                tmpRoom.text = "<b>MÃ PHÒNG: #8892</b>";
                tmpRoom.fontSize = 24;
                tmpRoom.alignment = TextAlignmentOptions.Center;
                tmpRoom.color = new Color(1.0f, 0.88f, 0.35f);

                // StatusText
                GameObject statusGo = GameObject.Find("Status");
                if (statusGo == null)
                {
                    statusGo = new GameObject("Status", typeof(RectTransform), typeof(TextMeshProUGUI));
                }
                statusGo.transform.SetParent(roomBox.transform, false);
                RectTransform rtStatus = statusGo.GetComponent<RectTransform>();
                rtStatus.anchorMin = new Vector2(0.5f, 0.5f);
                rtStatus.anchorMax = new Vector2(0.5f, 0.5f);
                rtStatus.pivot = new Vector2(0.5f, 0.5f);
                rtStatus.anchoredPosition = new Vector2(0f, -18f);
                rtStatus.sizeDelta = new Vector2(420f, 26f);
                TextMeshProUGUI tmpStatus = statusGo.GetComponent<TextMeshProUGUI>();
                tmpStatus.text = "<color=#81C784>● Đã kết nối phòng chờ</color>";
                tmpStatus.fontSize = 15;
                tmpStatus.alignment = TextAlignmentOptions.Center;
                tmpStatus.color = new Color(0.85f, 0.95f, 0.85f, 0.9f);

                // A.3 Thẻ Đếm Người Chơi ở góc phải
                GameObject countBox = GameObject.Find("Lobby_PlayerCountBox");
                if (countBox == null)
                {
                    countBox = new GameObject("Lobby_PlayerCountBox", typeof(RectTransform), typeof(Image));
                    countBox.transform.SetParent(topBar.transform, false);
                }
                RectTransform rtCountBox = countBox.GetComponent<RectTransform>();
                rtCountBox.anchorMin = new Vector2(1f, 0.5f);
                rtCountBox.anchorMax = new Vector2(1f, 0.5f);
                rtCountBox.pivot = new Vector2(1f, 0.5f);
                rtCountBox.anchoredPosition = new Vector2(-10f, 0f);
                rtCountBox.sizeDelta = new Vector2(260f, 65f);
                Image imgCountBox = countBox.GetComponent<Image>();
                if (spBtnBlue != null)
                {
                    imgCountBox.sprite = spBtnBlue;
                    imgCountBox.type = Image.Type.Sliced;
                }

                GameObject countGo = GameObject.Find("PlayerCountBadge");
                if (countGo == null)
                {
                    countGo = new GameObject("PlayerCountBadge", typeof(RectTransform), typeof(TextMeshProUGUI));
                    countGo.transform.SetParent(countBox.transform, false);
                }
                RectTransform rtCount = countGo.GetComponent<RectTransform>();
                rtCount.anchorMin = Vector2.zero;
                rtCount.anchorMax = Vector2.one;
                rtCount.offsetMin = Vector2.zero;
                rtCount.offsetMax = Vector2.zero;
                TextMeshProUGUI tmpCount = countGo.GetComponent<TextMeshProUGUI>();
                tmpCount.text = "<b>THÀNH VIÊN: 1/4</b>";
                tmpCount.fontSize = 18;
                tmpCount.alignment = TextAlignmentOptions.Center;
                tmpCount.color = Color.white;


                // =========================================================================
                // B. CỘT TRÁI: BẢNG DANH SÁCH THÀNH VIÊN (Player Roster Card)
                // Đặt lệch trái x = -540, rộng 530px để mở rộng khoảng trống trung tâm cho 3D!
                // =========================================================================
                GameObject rosterCard = GameObject.Find("Lobby_RosterCard");
                if (rosterCard == null)
                {
                    rosterCard = new GameObject("Lobby_RosterCard", typeof(RectTransform), typeof(Image));
                    rosterCard.transform.SetParent(mainPanel != null ? mainPanel.transform : canvas.transform, false);
                }
                RectTransform rtRoster = rosterCard.GetComponent<RectTransform>();
                rtRoster.anchorMin = new Vector2(0.5f, 0.5f);
                rtRoster.anchorMax = new Vector2(0.5f, 0.5f);
                rtRoster.pivot = new Vector2(0.5f, 0.5f);
                rtRoster.anchoredPosition = new Vector2(-540f, -25f);
                rtRoster.sizeDelta = new Vector2(530f, 670f);

                Image imgRoster = rosterCard.GetComponent<Image>();
                if (spMainCard != null)
                {
                    imgRoster.sprite = spMainCard;
                    imgRoster.type = Image.Type.Sliced;
                    imgRoster.color = new Color(1f, 1f, 1f, 0.94f);
                }

                // Tiêu đề bảng thành viên
                GameObject rosterTitleGo = GameObject.Find("Lobby_RosterTitle");
                if (rosterTitleGo == null)
                {
                    rosterTitleGo = new GameObject("Lobby_RosterTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
                    rosterTitleGo.transform.SetParent(rosterCard.transform, false);
                }
                RectTransform rtRosterTitle = rosterTitleGo.GetComponent<RectTransform>();
                rtRosterTitle.anchorMin = new Vector2(0.5f, 1f);
                rtRosterTitle.anchorMax = new Vector2(0.5f, 1f);
                rtRosterTitle.pivot = new Vector2(0.5f, 1f);
                rtRosterTitle.anchoredPosition = new Vector2(0f, -42f);
                rtRosterTitle.sizeDelta = new Vector2(450f, 45f);
                TextMeshProUGUI tmpRosterTitle = rosterTitleGo.GetComponent<TextMeshProUGUI>();
                tmpRosterTitle.text = "<b>DANH SÁCH THÀNH VIÊN</b>";
                tmpRosterTitle.fontSize = 21;
                tmpRosterTitle.alignment = TextAlignmentOptions.Center;
                tmpRosterTitle.color = new Color(1.0f, 0.86f, 0.40f);

                // Khung chứa danh sách người chơi
                GameObject rosterListBg = GameObject.Find("Lobby_RosterListSlot");
                if (rosterListBg == null)
                {
                    rosterListBg = new GameObject("Lobby_RosterListSlot", typeof(RectTransform), typeof(Image));
                    rosterListBg.transform.SetParent(rosterCard.transform, false);
                }
                RectTransform rtListBg = rosterListBg.GetComponent<RectTransform>();
                rtListBg.anchorMin = new Vector2(0.5f, 0.5f);
                rtListBg.anchorMax = new Vector2(0.5f, 0.5f);
                rtListBg.pivot = new Vector2(0.5f, 0.5f);
                rtListBg.anchoredPosition = new Vector2(0f, -25f);
                rtListBg.sizeDelta = new Vector2(450f, 490f);
                Image imgListBg = rosterListBg.GetComponent<Image>();
                if (spInputSlot != null)
                {
                    imgListBg.sprite = spInputSlot;
                    imgListBg.type = Image.Type.Sliced;
                }

                // Text hiển thị người chơi
                GameObject listTextGo = GameObject.Find("PlayerListText");
                if (listTextGo == null)
                {
                    listTextGo = new GameObject("PlayerListText", typeof(RectTransform), typeof(TextMeshProUGUI));
                }
                listTextGo.transform.SetParent(rosterListBg.transform, false);
                RectTransform rtListText = listTextGo.GetComponent<RectTransform>();
                rtListText.anchorMin = Vector2.zero;
                rtListText.anchorMax = Vector2.one;
                rtListText.offsetMin = new Vector2(25f, 20f);
                rtListText.offsetMax = new Vector2(-25f, -20f);
                TextMeshProUGUI tmpList = listTextGo.GetComponent<TextMeshProUGUI>();
                tmpList.text = "<b>1. Bạn (Chủ Phòng)</b>  -  <color=#FFD54F>Phe Trộm Xoài [Thằng Cu]</color>\n<color=#A5D6A7>● Sẵn sàng</color>\n\n<color=#B0BEC5>2. Đang chờ người chơi tham gia...</color>\n<color=#B0BEC5>3. Đang chờ người chơi tham gia...</color>\n<color=#B0BEC5>4. Đang chờ người chơi tham gia...</color>";
                tmpList.fontSize = 18;
                tmpList.lineSpacing = 12f;
                tmpList.alignment = TextAlignmentOptions.TopLeft;
                tmpList.color = Color.white;


                // =========================================================================
                // C. CỘT PHẢI: BẢNG CHIẾN THUẬT PHE PHÁI (Role Strategy Card)
                // Đặt lệch phải x = 540, rộng 530px
                // =========================================================================
                GameObject roleCard = GameObject.Find("Lobby_RoleCard");
                if (roleCard == null)
                {
                    roleCard = new GameObject("Lobby_RoleCard", typeof(RectTransform), typeof(Image));
                    roleCard.transform.SetParent(mainPanel != null ? mainPanel.transform : canvas.transform, false);
                }
                RectTransform rtRole = roleCard.GetComponent<RectTransform>();
                rtRole.anchorMin = new Vector2(0.5f, 0.5f);
                rtRole.anchorMax = new Vector2(0.5f, 0.5f);
                rtRole.pivot = new Vector2(0.5f, 0.5f);
                rtRole.anchoredPosition = new Vector2(540f, -25f);
                rtRole.sizeDelta = new Vector2(530f, 670f);

                Image imgRole = roleCard.GetComponent<Image>();
                if (spMainCard != null)
                {
                    imgRole.sprite = spMainCard;
                    imgRole.type = Image.Type.Sliced;
                    imgRole.color = new Color(1f, 1f, 1f, 0.94f);
                }

                // Tiêu đề bảng chiến thuật
                GameObject roleTitleGo = GameObject.Find("Lobby_RoleTitle");
                if (roleTitleGo == null)
                {
                    roleTitleGo = new GameObject("Lobby_RoleTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
                    roleTitleGo.transform.SetParent(roleCard.transform, false);
                }
                RectTransform rtRoleTitle = roleTitleGo.GetComponent<RectTransform>();
                rtRoleTitle.anchorMin = new Vector2(0.5f, 1f);
                rtRoleTitle.anchorMax = new Vector2(0.5f, 1f);
                rtRoleTitle.pivot = new Vector2(0.5f, 1f);
                rtRoleTitle.anchoredPosition = new Vector2(0f, -42f);
                rtRoleTitle.sizeDelta = new Vector2(450f, 45f);
                TextMeshProUGUI tmpRoleTitle = roleTitleGo.GetComponent<TextMeshProUGUI>();
                tmpRoleTitle.text = "<b>CHIẾN THUẬT PHE PHÁI</b>";
                tmpRoleTitle.fontSize = 21;
                tmpRoleTitle.alignment = TextAlignmentOptions.Center;
                tmpRoleTitle.color = new Color(1.0f, 0.86f, 0.40f);

                // Hộp mô tả Phe 1: Trộm Xoài
                GameObject boxThief = GameObject.Find("Lobby_BoxThief");
                if (boxThief == null)
                {
                    boxThief = new GameObject("Lobby_BoxThief", typeof(RectTransform), typeof(Image));
                    boxThief.transform.SetParent(roleCard.transform, false);
                }
                RectTransform rtBoxThief = boxThief.GetComponent<RectTransform>();
                rtBoxThief.anchorMin = new Vector2(0.5f, 0.5f);
                rtBoxThief.anchorMax = new Vector2(0.5f, 0.5f);
                rtBoxThief.pivot = new Vector2(0.5f, 0.5f);
                rtBoxThief.anchoredPosition = new Vector2(0f, 115f);
                rtBoxThief.sizeDelta = new Vector2(450f, 165f);
                Image imgBoxThief = boxThief.GetComponent<Image>();
                if (spInputSlot != null) { imgBoxThief.sprite = spInputSlot; imgBoxThief.type = Image.Type.Sliced; }

                GameObject descThiefGo = GameObject.Find("Lobby_DescThief");
                if (descThiefGo == null)
                {
                    descThiefGo = new GameObject("Lobby_DescThief", typeof(RectTransform), typeof(TextMeshProUGUI));
                    descThiefGo.transform.SetParent(boxThief.transform, false);
                }
                RectTransform rtDescT = descThiefGo.GetComponent<RectTransform>();
                rtDescT.anchorMin = Vector2.zero; rtDescT.anchorMax = Vector2.one;
                rtDescT.offsetMin = new Vector2(18f, 12f); rtDescT.offsetMax = new Vector2(-18f, -12f);
                TextMeshProUGUI tmpDescT = descThiefGo.GetComponent<TextMeshProUGUI>();
                tmpDescT.text = "<color=#64B5F6><b>[PHE TRỘM XOÀI - THẰNG CU]</b></color>\n• Dùng sào tre vươn cao hái xoài chín vàng trên cây.\n• Chạy nhanh, luồn lách né cún cưng và dép bay!\n• Đem đủ số xoài về điểm tập kết để giành chiến thắng.";
                tmpDescT.fontSize = 16;
                tmpDescT.lineSpacing = 8f;

                // Hộp mô tả Phe 2: Chủ Vườn
                GameObject boxOwner = GameObject.Find("Lobby_BoxOwner");
                if (boxOwner == null)
                {
                    boxOwner = new GameObject("Lobby_BoxOwner", typeof(RectTransform), typeof(Image));
                    boxOwner.transform.SetParent(roleCard.transform, false);
                }
                RectTransform rtBoxOwner = boxOwner.GetComponent<RectTransform>();
                rtBoxOwner.anchorMin = new Vector2(0.5f, 0.5f);
                rtBoxOwner.anchorMax = new Vector2(0.5f, 0.5f);
                rtBoxOwner.pivot = new Vector2(0.5f, 0.5f);
                rtBoxOwner.anchoredPosition = new Vector2(0f, -70f);
                rtBoxOwner.sizeDelta = new Vector2(450f, 165f);
                Image imgBoxOwner = boxOwner.GetComponent<Image>();
                if (spInputSlot != null) { imgBoxOwner.sprite = spInputSlot; imgBoxOwner.type = Image.Type.Sliced; }

                GameObject descOwnerGo = GameObject.Find("Lobby_DescOwner");
                if (descOwnerGo == null)
                {
                    descOwnerGo = new GameObject("Lobby_DescOwner", typeof(RectTransform), typeof(TextMeshProUGUI));
                    descOwnerGo.transform.SetParent(boxOwner.transform, false);
                }
                RectTransform rtDescO = descOwnerGo.GetComponent<RectTransform>();
                rtDescO.anchorMin = Vector2.zero; rtDescO.anchorMax = Vector2.one;
                rtDescO.offsetMin = new Vector2(18f, 12f); rtDescO.offsetMax = new Vector2(-18f, -12f);
                TextMeshProUGUI tmpDescO = descOwnerGo.GetComponent<TextMeshProUGUI>();
                tmpDescO.text = "<color=#81C784><b>[PHE CHỦ VƯỜN - BÁC BA & CẬU VÀNG]</b></color>\n• Tuần tra bảo vệ vườn xoài sum suê trĩu quả.\n• Phối hợp cùng Cậu Vàng đánh hơi bắt kẻ đột nhập.\n• Ném dép chuẩn xác để ngăn chặn tên trộm trốn thoát!";
                tmpDescO.fontSize = 16;
                tmpDescO.lineSpacing = 8f;

                // Nút "ĐỔI PHE / CHỌN VAI TRÒ" (openRolePanelButton)
                GameObject btnRoleGo = GameObject.Find("Customize");
                if (btnRoleGo == null)
                {
                    btnRoleGo = new GameObject("Customize", typeof(RectTransform), typeof(Image), typeof(Button));
                }
                btnRoleGo.transform.SetParent(roleCard.transform, false);
                RectTransform rtBtnRole = btnRoleGo.GetComponent<RectTransform>();
                rtBtnRole.anchorMin = new Vector2(0.5f, 0f);
                rtBtnRole.anchorMax = new Vector2(0.5f, 0f);
                rtBtnRole.pivot = new Vector2(0.5f, 0f);
                rtBtnRole.anchoredPosition = new Vector2(0f, 35f);
                rtBtnRole.sizeDelta = new Vector2(430f, 65f);
                Image imgBtnRole = btnRoleGo.GetComponent<Image>();
                if (spBtnBlue != null) { imgBtnRole.sprite = spBtnBlue; imgBtnRole.type = Image.Type.Sliced; }

                for (int i = btnRoleGo.transform.childCount - 1; i >= 0; i--)
                {
                    UnityEngine.Object.DestroyImmediate(btnRoleGo.transform.GetChild(i).gameObject);
                }
                GameObject tRoleGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                tRoleGo.transform.SetParent(btnRoleGo.transform, false);
                TextMeshProUGUI tmpBtnRole = tRoleGo.GetComponent<TextMeshProUGUI>();
                tmpBtnRole.text = "<b>ĐỔI PHE / CHỌN VAI TRÒ</b>";
                tmpBtnRole.fontSize = 20;
                tmpBtnRole.alignment = TextAlignmentOptions.Center;
                tmpBtnRole.color = Color.white;
                RectTransform rtBtnRoleText = tmpBtnRole.GetComponent<RectTransform>();
                rtBtnRoleText.anchorMin = Vector2.zero; rtBtnRoleText.anchorMax = Vector2.one;
                rtBtnRoleText.offsetMin = Vector2.zero; rtBtnRoleText.offsetMax = Vector2.zero;

                if (btnRoleGo.GetComponent<MangoHeist.UI.UIButtonJuice>() == null)
                    btnRoleGo.AddComponent<MangoHeist.UI.UIButtonJuice>();


                // =========================================================================
                // D. BOTTOM ACTION BUTTONS: "RỜI PHÒNG" & "BẮT ĐẦU TRẬN ĐẤU"
                // =========================================================================
                // D.1 Nút Rời Phòng (Căn chỉnh theo cột trái)
                GameObject btnLeaveGo = GameObject.Find("LeaveButton");
                if (btnLeaveGo == null)
                {
                    btnLeaveGo = new GameObject("LeaveButton", typeof(RectTransform), typeof(Image), typeof(Button));
                }
                btnLeaveGo.transform.SetParent(mainPanel != null ? mainPanel.transform : canvas.transform, false);
                RectTransform rtLeave = btnLeaveGo.GetComponent<RectTransform>();
                rtLeave.anchorMin = new Vector2(0.5f, 0f);
                rtLeave.anchorMax = new Vector2(0.5f, 0f);
                rtLeave.pivot = new Vector2(0.5f, 0f);
                rtLeave.anchoredPosition = new Vector2(-540f, 40f);
                rtLeave.sizeDelta = new Vector2(530f, 70f);
                Image imgLeave = btnLeaveGo.GetComponent<Image>();
                if (spBtnGrey != null) { imgLeave.sprite = spBtnGrey; imgLeave.type = Image.Type.Sliced; }

                for (int i = btnLeaveGo.transform.childCount - 1; i >= 0; i--)
                {
                    UnityEngine.Object.DestroyImmediate(btnLeaveGo.transform.GetChild(i).gameObject);
                }
                GameObject tLeaveGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                tLeaveGo.transform.SetParent(btnLeaveGo.transform, false);
                TextMeshProUGUI tmpLeave = tLeaveGo.GetComponent<TextMeshProUGUI>();
                tmpLeave.text = "<b>RỜI PHÒNG</b>";
                tmpLeave.fontSize = 20;
                tmpLeave.alignment = TextAlignmentOptions.Center;
                tmpLeave.color = Color.white;
                RectTransform rtLeaveText = tmpLeave.GetComponent<RectTransform>();
                rtLeaveText.anchorMin = Vector2.zero; rtLeaveText.anchorMax = Vector2.one;
                rtLeaveText.offsetMin = Vector2.zero; rtLeaveText.offsetMax = Vector2.zero;

                if (btnLeaveGo.GetComponent<MangoHeist.UI.UIButtonJuice>() == null)
                    btnLeaveGo.AddComponent<MangoHeist.UI.UIButtonJuice>();

                // D.2 Nút Bắt Đầu Trận Đấu (Căn chỉnh theo cột phải)
                GameObject btnStartGo = GameObject.Find("Start");
                if (btnStartGo == null)
                {
                    btnStartGo = new GameObject("Start", typeof(RectTransform), typeof(Image), typeof(Button));
                }
                btnStartGo.transform.SetParent(mainPanel != null ? mainPanel.transform : canvas.transform, false);
                RectTransform rtStart = btnStartGo.GetComponent<RectTransform>();
                rtStart.anchorMin = new Vector2(0.5f, 0f);
                rtStart.anchorMax = new Vector2(0.5f, 0f);
                rtStart.pivot = new Vector2(0.5f, 0f);
                rtStart.anchoredPosition = new Vector2(540f, 40f);
                rtStart.sizeDelta = new Vector2(530f, 70f);
                Image imgStart = btnStartGo.GetComponent<Image>();
                if (spBtnGreen != null) { imgStart.sprite = spBtnGreen; imgStart.type = Image.Type.Sliced; }

                for (int i = btnStartGo.transform.childCount - 1; i >= 0; i--)
                {
                    UnityEngine.Object.DestroyImmediate(btnStartGo.transform.GetChild(i).gameObject);
                }
                GameObject tStartGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                tStartGo.transform.SetParent(btnStartGo.transform, false);
                TextMeshProUGUI tmpStart = tStartGo.GetComponent<TextMeshProUGUI>();
                tmpStart.text = "<b>BẮT ĐẦU TRẬN ĐẤU</b>";
                tmpStart.fontSize = 22;
                tmpStart.alignment = TextAlignmentOptions.Center;
                tmpStart.color = Color.white;
                RectTransform rtStartText = tmpStart.GetComponent<RectTransform>();
                rtStartText.anchorMin = Vector2.zero; rtStartText.anchorMax = Vector2.one;
                rtStartText.offsetMin = Vector2.zero; rtStartText.offsetMax = Vector2.zero;

                if (btnStartGo.GetComponent<MangoHeist.UI.UIButtonJuice>() == null)
                    btnStartGo.AddComponent<MangoHeist.UI.UIButtonJuice>();


                // =========================================================================
                // E. MODAL CHỌN PHE (RoleSelectionPanel)
                // =========================================================================
                GameObject btnThiefGo = null;
                GameObject btnOwnerGo = null;
                GameObject btnCloseModal = null;

                if (roleModal != null)
                {
                    roleModal.SetActive(true);

                    RectTransform rtModal = roleModal.GetComponent<RectTransform>();
                    rtModal.anchorMin = Vector2.zero; rtModal.anchorMax = Vector2.one;
                    rtModal.offsetMin = Vector2.zero; rtModal.offsetMax = Vector2.zero;

                    Image imgOverlay = roleModal.GetComponent<Image>();
                    if (imgOverlay != null) imgOverlay.color = new Color(0, 0, 0, 0.65f);

                    Transform modalCardTr = roleModal.transform.Find("RoleModal_Card");
                    GameObject modalCard = modalCardTr != null ? modalCardTr.gameObject : null;
                    if (modalCard == null)
                    {
                        modalCard = new GameObject("RoleModal_Card", typeof(RectTransform), typeof(Image));
                        modalCard.transform.SetParent(roleModal.transform, false);
                    }
                    RectTransform rtCard = modalCard.GetComponent<RectTransform>();
                    rtCard.anchorMin = new Vector2(0.5f, 0.5f);
                    rtCard.anchorMax = new Vector2(0.5f, 0.5f);
                    rtCard.pivot = new Vector2(0.5f, 0.5f);
                    rtCard.anchoredPosition = Vector2.zero;
                    rtCard.sizeDelta = new Vector2(920f, 520f);

                    Image imgCard = modalCard.GetComponent<Image>();
                    if (spMainCard != null) { imgCard.sprite = spMainCard; imgCard.type = Image.Type.Sliced; }

                    GameObject mTitleGo = GameObject.Find("RoleModal_Title");
                    if (mTitleGo == null)
                    {
                        mTitleGo = new GameObject("RoleModal_Title", typeof(RectTransform), typeof(TextMeshProUGUI));
                    }
                    mTitleGo.transform.SetParent(modalCard.transform, false);
                    RectTransform rtMTitle = mTitleGo.GetComponent<RectTransform>();
                    rtMTitle.anchorMin = new Vector2(0.5f, 1f);
                    rtMTitle.anchorMax = new Vector2(0.5f, 1f);
                    rtMTitle.pivot = new Vector2(0.5f, 1f);
                    rtMTitle.anchoredPosition = new Vector2(0f, -40f);
                    rtMTitle.sizeDelta = new Vector2(700f, 50f);
                    TextMeshProUGUI tmpMTitle = mTitleGo.GetComponent<TextMeshProUGUI>();
                    tmpMTitle.text = "<b>CHỌN PHE CHIẾN ĐẤU</b>";
                    tmpMTitle.fontSize = 24;
                    tmpMTitle.alignment = TextAlignmentOptions.Center;
                    tmpMTitle.color = new Color(1.0f, 0.88f, 0.35f);

                    // Nút chọn Phe Trộm
                    btnThiefGo = GameObject.Find("ChooseThiefButton");
                    if (btnThiefGo == null)
                    {
                        btnThiefGo = new GameObject("ChooseThiefButton", typeof(RectTransform), typeof(Image), typeof(Button));
                    }
                    btnThiefGo.name = "ChooseThiefButton";
                    btnThiefGo.transform.SetParent(modalCard.transform, false);
                    btnThiefGo.SetActive(true);
                    RectTransform rtThief = btnThiefGo.GetComponent<RectTransform>();
                    rtThief.anchorMin = new Vector2(0.5f, 0.5f);
                    rtThief.anchorMax = new Vector2(0.5f, 0.5f);
                    rtThief.pivot = new Vector2(0.5f, 0.5f);
                    rtThief.anchoredPosition = new Vector2(-210f, 10f);
                    rtThief.sizeDelta = new Vector2(360f, 260f);

                    Image imgT = btnThiefGo.GetComponent<Image>();
                    if (imgT == null) imgT = btnThiefGo.AddComponent<Image>();
                    if (spBtnBlue != null) { imgT.sprite = spBtnBlue; imgT.type = Image.Type.Sliced; }

                    for (int i = btnThiefGo.transform.childCount - 1; i >= 0; i--)
                    {
                        UnityEngine.Object.DestroyImmediate(btnThiefGo.transform.GetChild(i).gameObject);
                    }
                    GameObject tThiefTextGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    tThiefTextGo.transform.SetParent(btnThiefGo.transform, false);
                    TextMeshProUGUI tmpT = tThiefTextGo.GetComponent<TextMeshProUGUI>();
                    tmpT.text = "<b>[PHE TRỘM XOÀI]</b>\n<size=19>THẰNG CU</size>\n\n<size=15>• Tốc độ chạy cực nhanh\n• Dùng sào tre trộm quả\n• Lẻn vào điểm an toàn</size>";
                    tmpT.fontSize = 22;
                    tmpT.alignment = TextAlignmentOptions.Center;
                    tmpT.color = Color.white;
                    RectTransform rtTText = tmpT.GetComponent<RectTransform>();
                    rtTText.anchorMin = Vector2.zero; rtTText.anchorMax = Vector2.one;
                    rtTText.offsetMin = new Vector2(15f, 15f); rtTText.offsetMax = new Vector2(-15f, -15f);

                    if (btnThiefGo.GetComponent<MangoHeist.UI.UIButtonJuice>() == null)
                        btnThiefGo.AddComponent<MangoHeist.UI.UIButtonJuice>();

                    // Nút chọn Phe Chủ Vườn
                    btnOwnerGo = GameObject.Find("ChooseOwnerButton");
                    if (btnOwnerGo == null)
                    {
                        btnOwnerGo = new GameObject("ChooseOwnerButton", typeof(RectTransform), typeof(Image), typeof(Button));
                    }
                    btnOwnerGo.name = "ChooseOwnerButton";
                    btnOwnerGo.transform.SetParent(modalCard.transform, false);
                    btnOwnerGo.SetActive(true);
                    RectTransform rtOwner = btnOwnerGo.GetComponent<RectTransform>();
                    rtOwner.anchorMin = new Vector2(0.5f, 0.5f);
                    rtOwner.anchorMax = new Vector2(0.5f, 0.5f);
                    rtOwner.pivot = new Vector2(0.5f, 0.5f);
                    rtOwner.anchoredPosition = new Vector2(210f, 10f);
                    rtOwner.sizeDelta = new Vector2(360f, 260f);

                    Image imgO = btnOwnerGo.GetComponent<Image>();
                    if (imgO == null) imgO = btnOwnerGo.AddComponent<Image>();
                    if (spBtnGreen != null) { imgO.sprite = spBtnGreen; imgO.type = Image.Type.Sliced; }

                    for (int i = btnOwnerGo.transform.childCount - 1; i >= 0; i--)
                    {
                        UnityEngine.Object.DestroyImmediate(btnOwnerGo.transform.GetChild(i).gameObject);
                    }
                    GameObject tOwnerTextGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    tOwnerTextGo.transform.SetParent(btnOwnerGo.transform, false);
                    TextMeshProUGUI tmpO = tOwnerTextGo.GetComponent<TextMeshProUGUI>();
                    tmpO.text = "<b>[PHE CHỦ VƯỜN]</b>\n<size=19>BÁC BA & CẬU VÀNG</size>\n\n<size=15>• Cún cưng đánh hơi chuẩn\n• Ném dép chặn tên trộm\n• Giữ gìn mùa quả ngọt</size>";
                    tmpO.fontSize = 22;
                    tmpO.alignment = TextAlignmentOptions.Center;
                    tmpO.color = Color.white;
                    RectTransform rtOText = tmpO.GetComponent<RectTransform>();
                    rtOText.anchorMin = Vector2.zero; rtOText.anchorMax = Vector2.one;
                    rtOText.offsetMin = new Vector2(15f, 15f); rtOText.offsetMax = new Vector2(-15f, -15f);

                    if (btnOwnerGo.GetComponent<MangoHeist.UI.UIButtonJuice>() == null)
                        btnOwnerGo.AddComponent<MangoHeist.UI.UIButtonJuice>();

                    // Nút Đóng Modal
                    btnCloseModal = GameObject.Find("CloseRoleModalButton");
                    if (btnCloseModal == null)
                    {
                        btnCloseModal = new GameObject("CloseRoleModalButton", typeof(RectTransform), typeof(Image), typeof(Button));
                    }
                    btnCloseModal.name = "CloseRoleModalButton";
                    btnCloseModal.transform.SetParent(modalCard.transform, false);
                    btnCloseModal.SetActive(true);
                    RectTransform rtClose = btnCloseModal.GetComponent<RectTransform>();
                    rtClose.anchorMin = new Vector2(0.5f, 0f);
                    rtClose.anchorMax = new Vector2(0.5f, 0f);
                    rtClose.pivot = new Vector2(0.5f, 0f);
                    rtClose.anchoredPosition = new Vector2(0f, 35f);
                    rtClose.sizeDelta = new Vector2(280f, 65f);

                    Image imgClose = btnCloseModal.GetComponent<Image>();
                    if (imgClose == null) imgClose = btnCloseModal.AddComponent<Image>();
                    if (spBtnGrey != null) { imgClose.sprite = spBtnGrey; imgClose.type = Image.Type.Sliced; }

                    for (int i = btnCloseModal.transform.childCount - 1; i >= 0; i--)
                    {
                        UnityEngine.Object.DestroyImmediate(btnCloseModal.transform.GetChild(i).gameObject);
                    }
                    GameObject tCloseTextGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                    tCloseTextGo.transform.SetParent(btnCloseModal.transform, false);
                    TextMeshProUGUI tmpClose = tCloseTextGo.GetComponent<TextMeshProUGUI>();
                    tmpClose.text = "<b>XÁC NHẬN / ĐÓNG</b>";
                    tmpClose.fontSize = 20;
                    tmpClose.alignment = TextAlignmentOptions.Center;
                    tmpClose.color = Color.white;
                    RectTransform rtCloseText = tmpClose.GetComponent<RectTransform>();
                    rtCloseText.anchorMin = Vector2.zero; rtCloseText.anchorMax = Vector2.one;
                    rtCloseText.offsetMin = Vector2.zero; rtCloseText.offsetMax = Vector2.zero;

                    if (btnCloseModal.GetComponent<MangoHeist.UI.UIButtonJuice>() == null)
                        btnCloseModal.AddComponent<MangoHeist.UI.UIButtonJuice>();

                    roleModal.SetActive(false); // Ẩn lại sau khi cấu hình xong
                }


                // =========================================================================
                // F. GÁN TẤT CẢ SERIALIZED FIELDS CHO CONTROLLER
                // =========================================================================
                SerializedObject so = new SerializedObject(controller);
                so.Update();

                so.FindProperty("roomCodeText").objectReferenceValue = tmpRoom;
                so.FindProperty("statusText").objectReferenceValue = tmpStatus;
                so.FindProperty("playerCountText").objectReferenceValue = tmpCount;
                so.FindProperty("playerListText").objectReferenceValue = tmpList;

                if (roleModal != null) so.FindProperty("roleSelectionPanel").objectReferenceValue = roleModal;
                if (btnRoleGo != null) so.FindProperty("openRolePanelButton").objectReferenceValue = btnRoleGo.GetComponent<Button>();

                if (btnThiefGo != null) so.FindProperty("chooseThiefButton").objectReferenceValue = btnThiefGo.GetComponent<Button>();
                if (btnOwnerGo != null) so.FindProperty("chooseOwnerButton").objectReferenceValue = btnOwnerGo.GetComponent<Button>();
                if (btnCloseModal != null) so.FindProperty("closeRolePanelButton").objectReferenceValue = btnCloseModal.GetComponent<Button>();

                if (btnStartGo != null) so.FindProperty("startGameButton").objectReferenceValue = btnStartGo.GetComponent<Button>();
                if (btnLeaveGo != null) so.FindProperty("leaveRoomButton").objectReferenceValue = btnLeaveGo.GetComponent<Button>();

                so.ApplyModifiedProperties();

                // Lưu Scene
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);

                Debug.Log("<color=#4CAF50><b>[LobbyRevamp]</b></color> Đã nâng cấp toàn bộ 3D & UI LobbyScene thành công!");
                return "{\"success\":true,\"scene\":\"LobbyScene\"}";
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LobbyRevamp Error] {ex}");
                return $"{{\"error\":\"{ex.Message}\"}}";
            }
        }
    }
}
#endif
