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
    public static class MenuRevampTool
    {
        private const string UI_PATH = "Assets/_Project/Resources/UI/";

        [MenuItem("Tools/Antigravity MCP/Cải tạo MenuScene UI")]
        public static string Revamp()
        {
            try
            {
                Scene scene = SceneManager.GetActiveScene();
                if (string.IsNullOrEmpty(scene.name) || !scene.name.Equals("MenuScene", StringComparison.OrdinalIgnoreCase))
                {
                    scene = EditorSceneManager.OpenScene("Assets/Scenes/MenuScene.unity");
                }

                Debug.Log($"[MenuRevamp] Active scene: {scene.name}");
                AssetDatabase.Refresh();

                // 1. Tải các asset sprite giao diện
                Sprite spMainCard = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_MainCard_BambooFrame.png");
                Sprite spTitleLogo = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Title_Logo.png");
                Sprite spBtnGreen = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Btn_Green.png");
                Sprite spBtnBlue = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Btn_Blue.png");
                Sprite spBtnGrey = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Btn_Grey.png");
                Sprite spInputSlot = AssetDatabase.LoadAssetAtPath<Sprite>(UI_PATH + "UI_Input_Slot.png");

                Debug.Log($"[MenuRevamp] Sprites loaded: spBtnGreen={(spBtnGreen != null)}, spTitleLogo={(spTitleLogo != null)}");

                // 2. Tìm Canvas Menu và MainMenuPanel
                GameObject menuGo = GameObject.Find("Menu");
                if (menuGo == null)
                {
                    Canvas anyCanvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
                    if (anyCanvas != null) menuGo = anyCanvas.gameObject;
                }

                if (menuGo != null)
                {
                    CanvasScaler scaler = menuGo.GetComponent<CanvasScaler>();
                    if (scaler != null)
                    {
                        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                        scaler.referenceResolution = new Vector2(1920, 1080);
                        scaler.matchWidthOrHeight = 0.5f;
                    }
                }

                GameObject mainMenuPanel = GameObject.Find("MainMenuPanel");
                if (mainMenuPanel != null)
                {
                    RectTransform rtMain = mainMenuPanel.GetComponent<RectTransform>();
                    if (rtMain != null)
                    {
                        // Đặt card menu ở bên trái màn hình, cân đối với khung cảnh nhà vườn
                        rtMain.anchorMin = new Vector2(0f, 0.5f);
                        rtMain.anchorMax = new Vector2(0f, 0.5f);
                        rtMain.pivot = new Vector2(0f, 0.5f);
                        rtMain.anchoredPosition = new Vector2(80f, 0f);
                        rtMain.sizeDelta = new Vector2(460f, 720f);
                    }

                    // Thêm/cập nhật khung card tre nứa
                    Image imgPanel = mainMenuPanel.GetComponent<Image>();
                    if (imgPanel == null) imgPanel = mainMenuPanel.AddComponent<Image>();
                    if (spMainCard != null)
                    {
                        imgPanel.sprite = spMainCard;
                        imgPanel.type = Image.Type.Sliced;
                        imgPanel.color = new Color(1f, 1f, 1f, 0.96f);
                    }
                    else
                    {
                        imgPanel.color = new Color(0.12f, 0.16f, 0.12f, 0.88f);
                    }

                    // Layout dọc tự động canh lề
                    VerticalLayoutGroup vlg = mainMenuPanel.GetComponent<VerticalLayoutGroup>();
                    if (vlg == null) vlg = mainMenuPanel.AddComponent<VerticalLayoutGroup>();
                    vlg.padding = new RectOffset(45, 45, 50, 45);
                    vlg.spacing = 16f;
                    vlg.childAlignment = TextAnchor.UpperCenter;
                    vlg.childControlWidth = true;
                    vlg.childControlHeight = false;
                    vlg.childForceExpandWidth = true;
                    vlg.childForceExpandHeight = false;

                    // 3. Logo Tiêu đề Game
                    Transform nameGameTr = mainMenuPanel.transform.Find("NameGame");
                    if (nameGameTr != null)
                    {
                        nameGameTr.gameObject.SetActive(false);
                    }

                    Transform existingLogo = mainMenuPanel.transform.Find("TitleLogo");
                    GameObject logoGo = existingLogo != null ? existingLogo.gameObject : new GameObject("TitleLogo");
                    logoGo.transform.SetParent(mainMenuPanel.transform, false);
                    logoGo.transform.SetSiblingIndex(0);

                    RectTransform rtLogo = logoGo.GetComponent<RectTransform>();
                    if (rtLogo == null) rtLogo = logoGo.AddComponent<RectTransform>();
                    rtLogo.sizeDelta = new Vector2(360f, 110f);

                    Image titleImg = logoGo.GetComponent<Image>();
                    if (titleImg == null) titleImg = logoGo.AddComponent<Image>();
                    if (spTitleLogo != null)
                    {
                        titleImg.sprite = spTitleLogo;
                        titleImg.preserveAspect = true;
                        titleImg.color = Color.white;
                    }

                    LayoutElement leLogo = logoGo.GetComponent<LayoutElement>();
                    if (leLogo == null) leLogo = logoGo.AddComponent<LayoutElement>();
                    leLogo.minHeight = 110f;
                    leLogo.preferredHeight = 110f;

                    // 4. Định hình các nút bấm
                    RevampButton(mainMenuPanel.transform.Find("HostGame"), spBtnGreen, "TẠO PHÒNG (HOST)", 54f, Color.white);
                    RevampButton(mainMenuPanel.transform.Find("JoinLobby"), spBtnBlue, "VÀO PHÒNG (JOIN)", 54f, Color.white);
                    RevampButton(mainMenuPanel.transform.Find("PlayOffline"), spBtnGrey, "CHƠI ĐƠN (OFFLINE)", 50f, new Color(0.95f, 0.95f, 0.95f));
                    RevampButton(mainMenuPanel.transform.Find("HowToPlay"), spBtnGrey, "HƯỚNG DẪN CHƠI", 50f, new Color(0.95f, 0.95f, 0.95f));
                    RevampButton(mainMenuPanel.transform.Find("Options"), spBtnGrey, "CÀI ĐẶT (OPTIONS)", 50f, new Color(0.95f, 0.95f, 0.95f));
                    RevampButton(mainMenuPanel.transform.Find("Quit"), spBtnGrey, "THOÁT TRÒ CHƠI", 50f, new Color(1f, 0.75f, 0.75f));
                }

                // 5. Cải tạo Sub-panels bên trong "Panel"
                GameObject parentPanel = GameObject.Find("Panel");
                if (parentPanel != null)
                {
                    Transform tr = parentPanel.transform;
                    RevampSubPanel(tr.Find("HostGameMenu"), spMainCard, spInputSlot, spBtnGreen, spBtnGrey);
                    RevampSubPanel(tr.Find("JoinLobbyMenu"), spMainCard, spInputSlot, spBtnBlue, spBtnGrey);
                    RevampSubPanel(tr.Find("OptionsMenu"), spMainCard, spInputSlot, spBtnGreen, spBtnGrey);
                    RevampSubPanel(tr.Find("HowToPlayMenu"), spMainCard, spInputSlot, spBtnGreen, spBtnGrey);
                    RevampSubPanel(tr.Find("QuitPanel"), spMainCard, spInputSlot, spBtnGreen, spBtnGrey);
                }

                // 6. Cải tạo 3D Background: Đưa nhân vật và bối cảnh vào thay thế capsule
                Revamp3DBackground();

                // 7. Lưu scene
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);

                Debug.Log("<color=#4CAF50><b>[MenuRevamp]</b></color> Đã nâng cấp toàn bộ giao diện MenuScene thành công!");
                return "{\"success\":true,\"scene\":\"MenuScene\"}";
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MenuRevamp Error] {ex}");
                return $"{{\"error\":\"{ex.Message}\"}}";
            }
        }

        private static void RevampButton(Transform btnTr, Sprite bgSprite, string textVn, float height, Color textColor)
        {
            if (btnTr == null) return;

            RectTransform rt = btnTr.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.sizeDelta = new Vector2(360f, height);
            }

            LayoutElement le = btnTr.GetComponent<LayoutElement>();
            if (le == null) le = btnTr.gameObject.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;

            Image img = btnTr.GetComponent<Image>();
            if (img == null) img = btnTr.gameObject.AddComponent<Image>();
            if (bgSprite != null)
            {
                img.sprite = bgSprite;
                img.type = Image.Type.Sliced;
                img.color = Color.white;
            }

            Button btn = btnTr.GetComponent<Button>();
            if (btn != null)
            {
                btn.transition = Selectable.Transition.ColorTint;
                ColorBlock cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1f, 0.95f, 0.7f, 1f);
                cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
                cb.selectedColor = new Color(1f, 0.95f, 0.7f, 1f);
                btn.colors = cb;
            }

            if (btnTr.GetComponent<MangoHeist.UI.UIButtonJuice>() == null)
            {
                btnTr.gameObject.AddComponent<MangoHeist.UI.UIButtonJuice>();
            }

            TMP_Text tmp = btnTr.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null)
            {
                tmp.text = $"<b>{textVn}</b>";
                tmp.fontSize = 20;
                tmp.color = textColor;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.characterSpacing = 2f;

                RectTransform rtText = tmp.GetComponent<RectTransform>();
                if (rtText != null)
                {
                    rtText.anchorMin = Vector2.zero;
                    rtText.anchorMax = Vector2.one;
                    rtText.sizeDelta = Vector2.zero;
                    rtText.anchoredPosition = Vector2.zero;
                }
            }
        }

        private static void RevampSubPanel(Transform panelTr, Sprite cardBg, Sprite inputBg, Sprite primaryBtn, Sprite secondaryBtn)
        {
            if (panelTr == null) return;
            GameObject panelGo = panelTr.gameObject;

            RectTransform rt = panelGo.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f);
                rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(620f, 480f);
            }

            Image img = panelGo.GetComponent<Image>();
            if (img == null) img = panelGo.AddComponent<Image>();
            if (cardBg != null)
            {
                img.sprite = cardBg;
                img.type = Image.Type.Sliced;
                img.color = new Color(1f, 1f, 1f, 0.98f);
            }

            TMP_InputField[] inputs = panelGo.GetComponentsInChildren<TMP_InputField>(true);
            foreach (var inp in inputs)
            {
                Image inpImg = inp.GetComponent<Image>();
                if (inpImg != null && inputBg != null)
                {
                    inpImg.sprite = inputBg;
                    inpImg.type = Image.Type.Sliced;
                }
            }

            Button[] btns = panelGo.GetComponentsInChildren<Button>(true);
            foreach (var b in btns)
            {
                string bname = b.gameObject.name.ToLower();
                Sprite targetSprite = (bname.Contains("exit") || bname.Contains("back")) ? secondaryBtn : primaryBtn;

                Image bimg = b.GetComponent<Image>();
                if (bimg == null) bimg = b.gameObject.AddComponent<Image>();
                if (targetSprite != null)
                {
                    bimg.sprite = targetSprite;
                    bimg.type = Image.Type.Sliced;
                }

                if (b.GetComponent<MangoHeist.UI.UIButtonJuice>() == null)
                {
                    b.gameObject.AddComponent<MangoHeist.UI.UIButtonJuice>();
                }

                TMP_Text btmp = b.GetComponentInChildren<TMP_Text>(true);
                if (btmp != null)
                {
                    btmp.fontSize = 18;
                    btmp.alignment = TextAlignmentOptions.Center;
                    btmp.color = Color.white;
                }
            }
        }

        private static void Revamp3DBackground()
        {
            try
            {
                Camera cam = Camera.main;
                if (cam == null) cam = UnityEngine.Object.FindAnyObjectByType<Camera>();
                Vector3 camPos = cam != null ? cam.transform.position : Vector3.zero;

                GameObject groundGo = GameObject.Find("Ground");
                GameObject planeGo = GameObject.Find("Plane");
                GameObject houseGo = GameObject.Find("House");
                GameObject playerGo = GameObject.Find("Player");

                float groundY = 0f;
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

                Debug.Log($"[3D Background] Cam={camPos}, GroundY={groundY}, Player={(playerGo != null ? playerGo.transform.position.ToString() : "null")}");

                // Ẩn khối capsule Player cũ
                Vector3 playerPos = Vector3.zero;
                if (playerGo != null)
                {
                    playerPos = playerGo.transform.position;
                    playerGo.SetActive(false);
                }

                // Xóa instance cũ nếu có
                GameObject oldInst = GameObject.Find("MangoHeist_Characters_Detailed");
                if (oldInst != null)
                {
                    UnityEngine.Object.DestroyImmediate(oldInst);
                }

                // Import và thiết lập FBX
                string fbxPath = "Assets/Models/MangoHeist_Characters_Detailed.fbx";
                AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
                ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer != null)
                {
                    importer.animationType = ModelImporterAnimationType.Generic;
                    var clips = importer.defaultClipAnimations;
                    if (clips != null && clips.Length > 0)
                    {
                        foreach (var c in clips)
                        {
                            c.loopTime = true;
                        }
                        importer.clipAnimations = clips;
                    }
                    importer.SaveAndReimport();
                }

                // Tạo và nạp các Material đẹp chuẩn Synty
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

                // Instantiate prefab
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

                    // Tọa độ đặt nhân vật: Đứng trên mặt cỏ (groundY + 0.85f bù trừ trục chân), quy mô 1.25x
                    charInst.transform.localScale = Vector3.one * 1.25f;

                    // Đặt nhân vật lệch sang phải camera để tránh bị che bởi MainMenuPanel
                    Vector3 spawnPos = new Vector3(0.8f, groundY + 0.90f, 0.4f);
                    if (playerPos != Vector3.zero)
                    {
                        spawnPos = new Vector3(playerPos.x + 0.3f, groundY + 0.85f, playerPos.z + 0.2f);
                    }
                    charInst.transform.position = spawnPos;

                    if (cam != null)
                    {
                        Vector3 lookDir = (camPos - charInst.transform.position);
                        lookDir.y = 0;
                        if (lookDir.sqrMagnitude > 0.001f)
                        {
                            charInst.transform.rotation = Quaternion.LookRotation(lookDir) * Quaternion.Euler(0, 10f, 0);
                        }
                    }

                    Animator anim = charInst.GetComponent<Animator>();
                    if (anim == null) anim = charInst.AddComponent<Animator>();

                    Debug.Log($"[3D Background] Successfully placed characters at {charInst.transform.position}");
                }

                // Cập nhật chất liệu cỏ sân vườn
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

                // Cập nhật ánh sáng Directional Light sang hoàng hôn ấm áp
                GameObject lightGo = GameObject.Find("Directional Light");
                if (lightGo != null)
                {
                    Light light = lightGo.GetComponent<Light>();
                    if (light != null)
                    {
                        light.color = new Color(1.0f, 0.78f, 0.48f);
                        light.intensity = 1.35f;
                        light.shadows = LightShadows.Soft;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Revamp3DBackground Error] {ex}");
            }
        }
    }
}
#endif
