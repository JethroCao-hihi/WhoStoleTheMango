using MangoHeist.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    public sealed class LobbySceneUIController : MonoBehaviour
    {
        [Header("Room Information")]
        [SerializeField] private TMP_Text roomCodeText;       // Hiển thị ID Phòng
        [SerializeField] private TMP_Text playerCountText;    // Hiển thị số lượng người (VD: 1/2 hoặc 1/5)
        [SerializeField] private TMP_Text playerListText;     // Danh sách tên và role người chơi
        [SerializeField] private TMP_Text statusText;         // Trạng thái kết nối

        [Header("Role Selection Panel")]
        [SerializeField] private GameObject roleSelectionPanel; // Panel chứa 2 nút chọn phe
        [SerializeField] private Button openRolePanelButton;    // Nút mở Panel chọn phe (Nút Customize hoặc nút Chọn Phe)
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

        private PhotonLobbyManager lobbyManager;
        private string lastLoggedRoster;

        private void Awake()
        {
            lobbyManager = PhotonLobbyManager.EnsureInstance();

            if (leaveRoomButton != null &&
                (leaveRoomButton == chooseOwnerButton || leaveRoomButton == chooseThiefButton))
            {
                Debug.LogError(
                    "LobbySceneUIController: Leave Room Button is assigned to a role button. " +
                    "Clear Leave Room Button and assign the actual leave button in the Inspector.", this);
                leaveRoomButton = null;
            }

            if (roleSelectionPanel != null)
                roleSelectionPanel.SetActive(false); // Mặc định ẩn bảng chọn phe lúc đầu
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
        }

        private void OpenRolePanel() => ToggleRolePanel(true);
        private void CloseRolePanel() => ToggleRolePanel(false);

        public void ChooseThief()
        {
            if (lobbyManager == null) return;
            lobbyManager.RequestRoleSelection(NetworkPlayerTeam.Thief);
            ToggleRolePanel(false);
        }

        public void ChooseOwner()
        {
            if (lobbyManager == null) return;
            lobbyManager.RequestRoleSelection(NetworkPlayerTeam.OrchardOwner);
            ToggleRolePanel(false);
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

        private void ToggleRolePanel(bool isOpen)
        {
            if (roleSelectionPanel != null)
                roleSelectionPanel.SetActive(isOpen);
        }

        private void Refresh()
        {
            if (lobbyManager == null)
                return;

            // 1. Hiển thị trạng thái kết nối
            SetText(statusText, lobbyManager.StatusMessage);

            // 2. Hiển thị mã phòng
            SetText(
                roomCodeText,
                string.IsNullOrEmpty(lobbyManager.RoomCode)
                    ? "Room ID: ---"
                    : $"Room ID: {lobbyManager.RoomCode}"
            );

            // 3. Số lượng người chơi
            int currentPlayers = lobbyManager.PlayerLabels.Count;
            int maxPlayers = PhotonLobbyManager.RoomCapacity;

            bool countAndListShareText = playerCountText != null &&
                                         playerCountText == playerListText;
            if (countAndListShareText)
            {
                string rosterLines = currentPlayers == 0
                    ? "Waiting for players..."
                    : string.Join("\n", lobbyManager.PlayerLabels);
                playerCountText.text = $"Players: {currentPlayers} / {maxPlayers}\n{rosterLines}";
            }
            else
            {
                SetText(playerCountText, $"Players: {currentPlayers} / {maxPlayers}");
            }

            // 4. Danh sách người chơi
            if (!countAndListShareText)
            {
                SetText(
                    playerListText,
                    currentPlayers == 0
                        ? "Waiting for players..."
                        : string.Join("\n", lobbyManager.PlayerLabels)
                );
            }

            string renderedRoster = string.Join(" | ", lobbyManager.PlayerLabels);
            if (playerListText != null && renderedRoster != lastLoggedRoster)
            {
                lastLoggedRoster = renderedRoster;
                Debug.Log($"[RoleRoster][LobbyUI] Rendered. Controller={GetHashCode()}, Manager={lobbyManager.GetHashCode()}, RunnerLocalPlayer={(lobbyManager.TryGetLocalPlayerId(out int refreshLocalId) ? refreshLocalId.ToString() : "none")}, Labels={lobbyManager.PlayerLabels.Count}: [{renderedRoster}].", this);
            }

            // 5. Thông tin chọn phe
            SetText(roleSelectionMessageText, lobbyManager.RoleSelectionMessage);
            SetText(ownerSlotStatusText, lobbyManager.OwnerSlotStatus);
            SetText(thiefSlotStatusText, lobbyManager.ThiefSlotStatus);

            // 6. Kiểm tra quyền chọn phe
            bool canChooseRole =
                lobbyManager.CanChooseRole &&
                !lobbyManager.IsRoleRequestPending;

            if (openRolePanelButton != null)
                openRolePanelButton.interactable = canChooseRole;

            // 7. Tự động mở bảng chọn phe nếu người chơi chưa chọn
            bool hasSelectedRole = lobbyManager.LocalAcceptedRole.HasValue;

            if (roleSelectionPanel != null &&
                lobbyManager.CanChooseRole &&
                !hasSelectedRole &&
                !lobbyManager.IsRoleRequestPending)
            {
                roleSelectionPanel.SetActive(true);
            }

            // 8. Khóa nút chọn trong lúc đang chờ Host xác nhận
            if (chooseThiefButton != null)
                chooseThiefButton.interactable = canChooseRole;

            if (chooseOwnerButton != null)
                chooseOwnerButton.interactable = canChooseRole;

            // 9. Nút Start chỉ Host được sử dụng
            if (startGameButton != null)
            {
                startGameButton.gameObject.SetActive(lobbyManager.IsHost);
                startGameButton.interactable = lobbyManager.CanStartGame;
            }

            // 10. Nút rời phòng
            if (leaveRoomButton != null)
                leaveRoomButton.interactable = !lobbyManager.IsBusy;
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

        private static bool HasPublicPersistentListener(Button button, Object target, string methodName)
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
