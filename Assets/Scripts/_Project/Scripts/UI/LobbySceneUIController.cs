using System;
using System.Collections;
using System.Text;
using MangoHeist.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    public sealed class LobbySceneUIController : MonoBehaviour
    {
        [Header("Room Information")]
        [SerializeField] private TMP_Text roomCodeText;       // Hiển thị Mã Phòng
        [SerializeField] private TMP_Text playerCountText;    // Hiển thị số lượng người (VD: 1/3)
        [SerializeField] private TMP_Text playerListText;     // Danh sách tên và role người chơi
        [SerializeField] private TMP_Text statusText;         // Trạng thái kết nối
        [SerializeField] private Button copyRoomCodeButton;   // Nút sao chép nhanh mã phòng
        [SerializeField] private TMP_Text copyRoomCodeLabel;  // Chữ trên nút sao chép

        [Header("Top Banner & Readiness")]
        [SerializeField] private TMP_Text localRoleBadgeText; // Badge phe hiện tại của bạn
        [SerializeField] private TMP_Text startHintText;      // Gợi ý điều kiện để bắt đầu trận

        [Header("Role Selection Panel")]
        [SerializeField] private GameObject roleModalBackdrop;  // Nền tối mờ sau modal chọn phe
        [SerializeField] private GameObject roleSelectionPanel; // Panel chứa 2 thẻ chọn phe
        [SerializeField] private Button openRolePanelButton;    // Nút mở Panel chọn phe
        [SerializeField] private Button chooseThiefButton;      // Nút chọn phe: Trộm Xoài
        [SerializeField] private Button chooseOwnerButton;      // Nút chọn phe: Chủ Vườn
        [SerializeField] private Button closeRolePanelButton;   // Nút đóng Panel chọn phe

        [Header("Role Selection Information")]
        [SerializeField] private TMP_Text roleSelectionMessageText;
        [SerializeField] private TMP_Text ownerSlotStatusText;
        [SerializeField] private TMP_Text thiefSlotStatusText;

        [Header("Lobby Actions")]
        [SerializeField] private Button startGameButton;      // Nút Start (Chỉ Host thấy)
        [SerializeField] private Button leaveRoomButton;      // Nút Rời phòng

        [Header("Camera Director (Auto-resolved if null)")]
        [SerializeField] private LobbyRoleCameraDirector cameraDirector;

        private PhotonLobbyManager lobbyManager;
        private string lastLoggedRoster;
        private Coroutine copyFeedbackRoutine;
        private CanvasGroup startButtonCanvasGroup;

        private void Awake()
        {
            lobbyManager = PhotonLobbyManager.EnsureInstance();
            EnsureLobbyVisualControllers();

            if (leaveRoomButton != null &&
                (leaveRoomButton == chooseOwnerButton || leaveRoomButton == chooseThiefButton))
            {
                Debug.LogError(
                    "LobbySceneUIController: Leave Room Button is assigned to a role button. " +
                    "Clear Leave Room Button and assign the actual leave button in the Inspector.", this);
                leaveRoomButton = null;
            }

            if (startGameButton != null)
            {
                startButtonCanvasGroup = startGameButton.GetComponent<CanvasGroup>();
                if (startButtonCanvasGroup == null)
                    startButtonCanvasGroup = startGameButton.gameObject.AddComponent<CanvasGroup>();
            }

            SetRoleModalVisible(false, instant: true);
        }

        private void EnsureLobbyVisualControllers()
        {
            if (cameraDirector == null)
                cameraDirector = FindAnyObjectByType<LobbyRoleCameraDirector>();

            if (cameraDirector == null && Camera.main != null)
            {
                MenuCameraDirector legacyDirector = Camera.main.GetComponent<MenuCameraDirector>();
                if (legacyDirector != null)
                {
                    legacyDirector.enabled = false;
                    Destroy(legacyDirector);
                }

                cameraDirector = Camera.main.gameObject.AddComponent<LobbyRoleCameraDirector>();
            }

            if (FindAnyObjectByType<LobbyRoleModelVisibilityController>() == null)
            {
                GameObject roleAreas = GameObject.Find("RoleAreas");
                if (roleAreas != null)
                    roleAreas.AddComponent<LobbyRoleModelVisibilityController>();
            }

            GameObject roleLabels = GameObject.Find("RoleSlotLabels");
            if (roleLabels != null)
            {
                Transform ownLbl = roleLabels.transform.Find("OwnerLabel");
                if (ownLbl != null) ownLbl.position = new Vector3(-3.18f, 2.58f, -3.07f);

                float[] thiefZs = { -1.41f, -3.08f, -4.66f, -6.08f };
                for (int i = 0; i < thiefZs.Length; i++)
                {
                    Transform tLbl = roleLabels.transform.Find($"ThiefLabel_0{i + 1}");
                    if (tLbl != null) tLbl.position = new Vector3(3.97f, 2.18f, thiefZs[i]);
                }
            }
        }

        private void OnEnable()
        {
            PhotonLobbyManager currentManager = PhotonLobbyManager.EnsureInstance();
            if (lobbyManager != currentManager)
            {
                if (lobbyManager != null)
                    lobbyManager.Changed -= Refresh;
                lobbyManager = currentManager;
            }

            if (lobbyManager != null)
            {
                lobbyManager.Changed -= Refresh;
                lobbyManager.Changed += Refresh;
                Debug.Log($"[RoleRoster][LobbyUI] Subscribed. Controller={GetHashCode()}, Manager={lobbyManager.GetHashCode()}, IsSingleton={lobbyManager == PhotonLobbyManager.Existing}.", this);
            }

            // Đăng ký sự kiện nút bấm
            AddListener(openRolePanelButton, OpenRolePanel);
            AddListener(closeRolePanelButton, CloseRolePanel);
            AddListener(chooseThiefButton, ChooseThief);
            AddListener(chooseOwnerButton, ChooseOwner);
            AddListener(startGameButton, StartGame);
            AddListener(leaveRoomButton, LeaveRoom);
            AddListener(copyRoomCodeButton, CopyRoomCode);

            Refresh();
        }

        private void OnDisable()
        {
            if (lobbyManager != null)
                lobbyManager.Changed -= Refresh;

            RemoveListener(openRolePanelButton, OpenRolePanel);
            RemoveListener(closeRolePanelButton, CloseRolePanel);
            RemoveListener(chooseThiefButton, ChooseThief);
            RemoveListener(chooseOwnerButton, ChooseOwner);
            RemoveListener(startGameButton, StartGame);
            RemoveListener(leaveRoomButton, LeaveRoom);
            RemoveListener(copyRoomCodeButton, CopyRoomCode);

            if (copyFeedbackRoutine != null)
            {
                StopCoroutine(copyFeedbackRoutine);
                copyFeedbackRoutine = null;
            }
        }

        private void OpenRolePanel() => SetRoleModalVisible(true, instant: false);
        private void CloseRolePanel() => SetRoleModalVisible(false, instant: false);

        public void ChooseThief()
        {
            if (lobbyManager == null) return;
            lobbyManager.RequestRoleSelection(NetworkPlayerTeam.Thief);
            if (cameraDirector != null)
                cameraDirector.SetRole(NetworkPlayerTeam.Thief);
            SetRoleModalVisible(false, instant: false);
        }

        public void ChooseOwner()
        {
            if (lobbyManager == null) return;
            lobbyManager.RequestRoleSelection(NetworkPlayerTeam.OrchardOwner);
            if (cameraDirector != null)
                cameraDirector.SetRole(NetworkPlayerTeam.OrchardOwner);
            SetRoleModalVisible(false, instant: false);
        }

        private void CopyRoomCode()
        {
            if (lobbyManager == null || string.IsNullOrEmpty(lobbyManager.RoomCode))
                return;

            GUIUtility.systemCopyBuffer = lobbyManager.RoomCode;

            if (copyFeedbackRoutine != null)
                StopCoroutine(copyFeedbackRoutine);
            copyFeedbackRoutine = StartCoroutine(ShowCopyFeedbackRoutine());
        }

        private IEnumerator ShowCopyFeedbackRoutine()
        {
            if (copyRoomCodeLabel != null)
                copyRoomCodeLabel.text = "<color=#4ADE80>ĐÃ CHÉP!</color>";

            yield return new WaitForSecondsRealtime(1.5f);

            if (copyRoomCodeLabel != null)
                copyRoomCodeLabel.text = "SAO CHÉP";
            copyFeedbackRoutine = null;
        }

        private void StartGame()
        {
            if (lobbyManager != null)
                lobbyManager.StartGame();
        }

        private void LeaveRoom()
        {
            if (lobbyManager != null)
                _ = lobbyManager.LeaveAndReturnToMenuAsync();
        }

        private void SetRoleModalVisible(bool isOpen, bool instant)
        {
            if (cameraDirector != null)
                cameraDirector.SetModalOpen(isOpen);

            if (roleModalBackdrop != null)
                roleModalBackdrop.SetActive(isOpen);

            if (roleSelectionPanel == null)
                return;

            var transition = roleSelectionPanel.GetComponent<UIPanelTransition>();
            if (transition != null && !instant && gameObject.activeInHierarchy)
            {
                if (isOpen)
                {
                    if (!roleSelectionPanel.activeSelf)
                        transition.Show();
                }
                else
                {
                    if (roleSelectionPanel.activeSelf)
                        transition.Hide();
                }
            }
            else
            {
                roleSelectionPanel.SetActive(isOpen);
                var cg = roleSelectionPanel.GetComponent<CanvasGroup>();
                if (cg != null && isOpen)
                {
                    cg.alpha = 1f;
                    cg.interactable = true;
                    cg.blocksRaycasts = true;
                }
            }
        }

        private void Refresh()
        {
            if (lobbyManager == null)
                return;

            // 1. Hiển thị trạng thái kết nối (Việt hóa gọn gàng)
            SetText(statusText, LocalizeStatusMessage(lobbyManager.StatusMessage));

            // 2. Hiển thị mã phòng
            bool hasRoomCode = !string.IsNullOrEmpty(lobbyManager.RoomCode);
            SetText(roomCodeText, hasRoomCode ? lobbyManager.RoomCode : "---");
            if (copyRoomCodeButton != null)
                copyRoomCodeButton.interactable = hasRoomCode;

            // 3. Số lượng & danh sách người chơi
            int currentPlayers = lobbyManager.PlayerLabels.Count;
            int maxPlayers = PhotonLobbyManager.RoomCapacity;
            bool isFull = currentPlayers >= maxPlayers && maxPlayers > 0;
            string countColor = isFull ? "#4ADE80" : "#FFD166";

            int localPlayerId = -1;
            bool hasLocalId = lobbyManager.TryGetLocalPlayerId(out localPlayerId);
            string formattedRoster = FormatPlayerRoster(lobbyManager.PlayerLabels, hasLocalId ? localPlayerId : -1);

            bool countAndListShareText = playerCountText != null && playerCountText == playerListText;
            if (countAndListShareText)
            {
                playerCountText.text = $"<color={countColor}>NGƯỜI CHƠI: {currentPlayers} / {maxPlayers}</color>\n{formattedRoster}";
            }
            else
            {
                SetText(playerCountText, $"NGƯỜI CHƠI: <color={countColor}>{currentPlayers} / {maxPlayers}</color>");
                SetText(playerListText, formattedRoster);
            }

            string renderedRoster = string.Join(" | ", lobbyManager.PlayerLabels);
            if (playerListText != null && renderedRoster != lastLoggedRoster)
            {
                lastLoggedRoster = renderedRoster;
                Debug.Log($"[RoleRoster][LobbyUI] Rendered. Controller={GetHashCode()}, Manager={lobbyManager.GetHashCode()}, RunnerLocalPlayer={(hasLocalId ? localPlayerId.ToString() : "none")}, Labels={lobbyManager.PlayerLabels.Count}: [{renderedRoster}].", this);
            }

            // 4. Thông tin chọn phe (Việt hóa & tô màu phân cấp)
            SetText(roleSelectionMessageText, LocalizeRoleMessage(lobbyManager.RoleSelectionMessage));
            SetText(ownerSlotStatusText, LocalizeOwnerSlotStatus(lobbyManager.OwnerSlotStatus));
            SetText(thiefSlotStatusText, LocalizeThiefSlotStatus(lobbyManager.ThiefSlotStatus));

            // 5. Badge phe hiện tại ở thanh trên cùng
            NetworkPlayerTeam? localRole = lobbyManager.LocalAcceptedRole;
            if (localRoleBadgeText != null)
            {
                if (!lobbyManager.IsInRoom)
                {
                    localRoleBadgeText.text = "<color=#D6C7B2>Chưa vào phòng trực tuyến</color>";
                }
                else if (localRole == NetworkPlayerTeam.OrchardOwner)
                {
                    localRoleBadgeText.text = "PHE CỦA BẠN: <color=#FFD166><b>CHỦ VƯỜN</b></color>";
                }
                else if (localRole == NetworkPlayerTeam.Thief)
                {
                    localRoleBadgeText.text = "PHE CỦA BẠN: <color=#4ADE80><b>TRỘM XOÀI</b></color>";
                }
                else
                {
                    localRoleBadgeText.text = "<color=#FBBF24>CHƯA CHỌN PHE</color> • Bấm Chọn Phe bên dưới";
                }
            }

            // 6. Gợi ý trạng thái bắt đầu ở thanh dưới cùng
            if (startHintText != null)
            {
                if (!lobbyManager.IsInRoom)
                {
                    startHintText.text = "Đang chờ kết nối phòng chơi...";
                }
                else if (!localRole.HasValue)
                {
                    startHintText.text = "<color=#FBBF24>Hãy bấm <b>CHỌN PHE</b> để chọn Chủ Vườn hoặc Trộm Xoài!</color>";
                }
                else if (lobbyManager.IsHost)
                {
                    if (lobbyManager.CanStartGame)
                    {
                        startHintText.text = "<color=#4ADE80>Đã đủ đội hình! Bấm <b>BẮT ĐẦU</b> để vào trận ngay.</color>";
                    }
                    else
                    {
                        startHintText.text = $"Cần đủ <b>{PhotonLobbyManager.RequiredOwners} Chủ Vườn + {PhotonLobbyManager.RequiredThieves} Trộm Xoài</b> đã chọn phe để bắt đầu.";
                    }
                }
                else
                {
                    startHintText.text = "<color=#93C5FD>Đã chọn phe xong! Đang chờ Chủ phòng bấm Bắt Đầu...</color>";
                }
            }

            // 7. Kiểm tra quyền chọn phe
            bool canChooseRole =
                lobbyManager.CanChooseRole &&
                !lobbyManager.IsRoleRequestPending;

            if (openRolePanelButton != null)
                openRolePanelButton.interactable = canChooseRole;

            // 8. Tự động mở bảng chọn phe nếu người chơi chưa chọn
            bool hasSelectedRole = localRole.HasValue;
            if (roleSelectionPanel != null &&
                lobbyManager.CanChooseRole &&
                !hasSelectedRole &&
                !lobbyManager.IsRoleRequestPending &&
                !roleSelectionPanel.activeSelf)
            {
                SetRoleModalVisible(true, instant: false);
            }

            // 9. Khóa nút chọn trong lúc đang chờ Host xác nhận
            if (chooseThiefButton != null)
                chooseThiefButton.interactable = canChooseRole;

            if (chooseOwnerButton != null)
                chooseOwnerButton.interactable = canChooseRole;

            // 10. Nút Start chỉ Host thấy; mờ đi nhẹ khi chưa đủ đội hình
            if (startGameButton != null)
            {
                startGameButton.gameObject.SetActive(lobbyManager.IsHost);
                startGameButton.interactable = lobbyManager.CanStartGame;
                if (startButtonCanvasGroup != null)
                    startButtonCanvasGroup.alpha = lobbyManager.CanStartGame ? 1f : 0.48f;
            }

            // 11. Nút rời phòng
            if (leaveRoomButton != null)
                leaveRoomButton.interactable = !lobbyManager.IsBusy;
        }

        private static string FormatPlayerRoster(System.Collections.Generic.IReadOnlyList<string> labels, int localPlayerId)
        {
            if (labels == null || labels.Count == 0)
                return "<color=#A89984>Đang chờ người chơi tham gia...</color>";

            var sb = new StringBuilder();
            for (int i = 0; i < labels.Count; i++)
            {
                if (i > 0) sb.Append('\n');
                string line = labels[i] ?? string.Empty;

                // Highlight local player if matching "Player X"
                string localTag = string.Empty;
                if (localPlayerId >= 0 && line.StartsWith($"Player {localPlayerId}", StringComparison.OrdinalIgnoreCase))
                    localTag = " <color=#93C5FD>(Bạn)</color>";

                if (line.Contains("OrchardOwner", StringComparison.OrdinalIgnoreCase))
                {
                    string namePart = line.Replace("OrchardOwner", string.Empty).Replace("—", string.Empty).Trim();
                    sb.Append($"<color=#FFD166>●</color> <b>{namePart}</b>{localTag}  <color=#FFD166>Chủ Vườn</color>");
                }
                else if (line.Contains("Thief", StringComparison.OrdinalIgnoreCase))
                {
                    string namePart = line.Replace("Thief", string.Empty).Replace("—", string.Empty).Trim();
                    sb.Append($"<color=#4ADE80>●</color> <b>{namePart}</b>{localTag}  <color=#4ADE80>Trộm Xoài</color>");
                }
                else
                {
                    string cleaned = line
                        .Replace("Not selected", "Chưa chọn phe")
                        .Replace("Unassigned", "Chưa chọn phe")
                        .Replace("—", "·");
                    sb.Append($"<color=#9CA3AF>○</color> {cleaned}{localTag}");
                }
            }
            return sb.ToString();
        }

        private static string LocalizeStatusMessage(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "Chưa kết nối";

            if (raw.Equals("Not connected", StringComparison.OrdinalIgnoreCase))
                return "Chưa kết nối phòng";

            if (raw.StartsWith("Connected to room ", StringComparison.OrdinalIgnoreCase))
            {
                string code = raw.Substring("Connected to room ".Length).TrimEnd('.');
                return $"<color=#4ADE80>●</color> Đã kết nối phòng <b>{code}</b>";
            }

            if (raw.StartsWith("Creating room ", StringComparison.OrdinalIgnoreCase))
                return "Đang tạo phòng chơi...";

            if (raw.StartsWith("Joining room ", StringComparison.OrdinalIgnoreCase))
                return "Đang tham gia phòng...";

            if (raw.StartsWith("Host is starting the game", StringComparison.OrdinalIgnoreCase))
                return "<color=#FFD166>Chủ phòng đang bắt đầu trận đấu...</color>";

            if (raw.StartsWith("Cannot start:", StringComparison.OrdinalIgnoreCase))
                return "<color=#FCA5A5>Chưa đủ đội hình để bắt đầu trận!</color>";

            return raw;
        }

        private static string LocalizeOwnerSlotStatus(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "<color=#4ADE80>Đang trống (0/1)</color>";

            if (raw.Contains("open", StringComparison.OrdinalIgnoreCase) || raw.Contains("empty", StringComparison.OrdinalIgnoreCase))
                return "<color=#4ADE80>Đang trống (0/1)</color>";

            int colon = raw.IndexOf(':');
            if (colon >= 0 && colon + 1 < raw.Length)
            {
                string occupant = raw.Substring(colon + 1).Trim();
                return $"<color=#FFD166>Đã chọn: <b>{occupant}</b> (1/1)</color>";
            }

            return raw;
        }

        private static string LocalizeThiefSlotStatus(string raw)
        {
            int maxThieves = PhotonLobbyManager.RequiredThieves;
            if (string.IsNullOrWhiteSpace(raw))
                return $"<color=#4ADE80>Đang trống (0/{maxThieves})</color>";

            // Expected format from PhotonLobbyManager: "Thief slots: {open}/{max} open"
            int colon = raw.IndexOf(':');
            if (colon >= 0 && colon + 1 < raw.Length)
            {
                string tail = raw.Substring(colon + 1).Replace("open", string.Empty).Trim();
                string[] parts = tail.Split('/');
                if (parts.Length == 2 &&
                    int.TryParse(parts[0].Trim(), out int openSlots) &&
                    int.TryParse(parts[1].Trim(), out int totalSlots) &&
                    totalSlots > 0)
                {
                    int picked = Mathf.Clamp(totalSlots - openSlots, 0, totalSlots);
                    if (picked <= 0)
                        return $"<color=#4ADE80>Đang trống (0/{totalSlots})</color>";
                    if (picked >= totalSlots)
                        return $"<color=#FCA5A5>Đã đầy (<b>{picked}/{totalSlots}</b>)</color>";
                    return $"<color=#4ADE80>Đã chọn: <b>{picked}/{totalSlots}</b> (Còn {openSlots} chỗ)</color>";
                }
            }

            return raw;
        }

        private static string LocalizeRoleMessage(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return "Hãy chọn phe Chủ Vườn hoặc Trộm Xoài để sẵn sàng.";

            if (raw.Contains("confirmed your role", StringComparison.OrdinalIgnoreCase))
            {
                if (raw.Contains("Thief", StringComparison.OrdinalIgnoreCase))
                    return "<color=#4ADE80>Đã xác nhận phe của bạn: <b>Trộm Xoài</b>!</color>";
                if (raw.Contains("OrchardOwner", StringComparison.OrdinalIgnoreCase))
                    return "<color=#FFD166>Đã xác nhận phe của bạn: <b>Chủ Vườn</b>!</color>";
            }

            if (raw.Contains("Role request sent", StringComparison.OrdinalIgnoreCase))
                return "<color=#93C5FD>Đang gửi yêu cầu chọn phe tới Chủ phòng...</color>";

            if (raw.Contains("Owner", StringComparison.OrdinalIgnoreCase) && raw.Contains("taken", StringComparison.OrdinalIgnoreCase))
                return "<color=#FCA5A5>Vị trí Chủ Vườn đã có người chọn! Hãy chọn Trộm Xoài.</color>";

            if (raw.Contains("Thief", StringComparison.OrdinalIgnoreCase) && raw.Contains("full", StringComparison.OrdinalIgnoreCase))
                return "<color=#FCA5A5>Phe Trộm Xoài đã đủ người! Hãy chọn Chủ Vườn.</color>";

            if (raw.Contains("Select", StringComparison.OrdinalIgnoreCase) || raw.Contains("Choose", StringComparison.OrdinalIgnoreCase))
                return "Chọn 1 trong 2 phe phía trên để vào đội hình xuất phát.";

            if (raw.Contains("timed out", StringComparison.OrdinalIgnoreCase))
                return "<color=#FCA5A5>Quá thời gian phản hồi từ Chủ phòng, đang đồng bộ lại...</color>";

            return raw;
        }

        private static void SetText(TMP_Text target, string value)
        {
            if (target != null) target.text = value;
        }

        private void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null || action == null)
                return;

            // Avoid double-firing when LobbyScene.unity already wires the same public callback in the Inspector.
            if (HasPublicPersistentListener(button, this, action.Method.Name) && action.Method.IsPublic)
                return;

            button.onClick.RemoveListener(action);
            button.onClick.AddListener(action);
        }

        private static bool HasPublicPersistentListener(Button button, UnityEngine.Object target, string methodName)
        {
            int count = button.onClick.GetPersistentEventCount();
            for (int index = 0; index < count; index++)
            {
                if (button.onClick.GetPersistentTarget(index) == target &&
                    button.onClick.GetPersistentMethodName(index) == methodName)
                {
                    return true;
                }
            }

            return false;
        }

        private static void RemoveListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null && action != null) button.onClick.RemoveListener(action);
        }
    }
}
