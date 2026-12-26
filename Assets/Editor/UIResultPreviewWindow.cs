#if UNITY_EDITOR
using System.Reflection;
using OfflineCampaign;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace MangoHeist.EditorTools
{
    /// <summary>
    /// Editor-only quick preview window for testing Win / Lose / Card Select / Pause UI
    /// without playing through a full match. Never included in builds; zero gameplay edits.
    /// </summary>
    public sealed class UIResultPreviewWindow : EditorWindow
    {
        [MenuItem("Tools/UI Preview/Test Nhanh Win - Lose & Popup %#w")]
        public static void OpenWindow()
        {
            var win = GetWindow<UIResultPreviewWindow>("Test Win/Lose UI");
            win.minSize = new Vector2(300f, 340f);
            win.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("TEST NHANH MÀN HÌNH WIN / LOSE", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Công cụ chỉ chạy trong Unity Editor (không vào bản Build).\n" +
                "• Ở màn Offline (Play Mode): bấm để bật ngay Thắng / Thua / Chọn Thẻ.\n" +
                "• Ở GameScene (Online): bấm để xem trước 4 bảng Thắng/Thua ngay lập tức không cần tạo phòng.",
                MessageType.Info);

            EditorGUILayout.Space(8);

            // =================================================================
            // 1. OFFLINE CAMPAIGN (Play Mode)
            // =================================================================
            EditorGUILayout.LabelField("1. Chiến dịch Offline (OfflineLevel_01..10)", EditorStyles.boldLabel);
            OfflineCampaignManager offlineMgr = FindFirstObjectByType<OfflineCampaignManager>();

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
            // 2. ONLINE GAMESCENE (Edit Mode or Play Mode!)
            // =================================================================
            EditorGUILayout.LabelField("2. GameScene Online (4 bảng Thắng/Thua + 4 Thẻ)", EditorStyles.boldLabel);
            MatchResultUIController resultCtrl = FindFirstObjectByType<MatchResultUIController>();

            if (resultCtrl == null)
            {
                EditorGUILayout.HelpBox("Mở GameScene.unity để preview 4 bảng MatchResult & bảng chọn thẻ Online.", MessageType.None);
            }
            else
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Thief Victory", GUILayout.Height(30)))
                        PreviewOnlinePanel(resultCtrl, "ThiefVictory", "THIEF VICTORY", "Cả đội đã trốn thoát thành công!", "12/12", "3/3", "");

                    if (GUILayout.Button("Thief Defeat", GUILayout.Height(30)))
                        PreviewOnlinePanel(resultCtrl, "ThiefDefeat", "THIEF DEFEAT", "Đội Thief không thể hoàn thành nhiệm vụ!", "5/12", "0/3", "Bị loại: 3");
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Owner Victory", GUILayout.Height(30)))
                        PreviewOnlinePanel(resultCtrl, "OwnerVictory", "OWNER VICTORY", "Khu vườn đã được bảo vệ!", "3/3", "4/12", "");

                    if (GUILayout.Button("Owner Defeat", GUILayout.Height(30)))
                        PreviewOnlinePanel(resultCtrl, "OwnerDefeat", "OWNER DEFEAT", "Những tên trộm đã trốn thoát!", "12/12", "", "");
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Xem 4 Thẻ Trộm", GUILayout.Height(28)))
                        ToggleOnlineCardSelect(true, resultCtrl);

                    if (GUILayout.Button("Ẩn hết Preview", GUILayout.Height(28)))
                    {
                        HideAllOnlinePanels(resultCtrl);
                        ToggleOnlineCardSelect(false, resultCtrl);
                    }
                }
            }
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

        private static void PreviewOnlinePanel(MatchResultUIController ctrl, string childName, string title, string msg, string stat1, string stat2, string stat3)
        {
            HideAllOnlinePanels(ctrl);
            ToggleOnlineCardSelect(false, ctrl);

            Transform panelTr = ctrl.transform.Find(childName);
            if (panelTr == null) return;
            panelTr.gameObject.SetActive(true);

            // Populate sample stats cleanly if texts exist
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

        private static void ToggleOnlineCardSelect(bool show, MatchResultUIController ctrl)
        {
            if (show) HideAllOnlinePanels(ctrl);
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

        private static void SetTmp(TMP_Text txt, string value)
        {
            if (txt != null) txt.text = value;
        }
    }
}
#endif
