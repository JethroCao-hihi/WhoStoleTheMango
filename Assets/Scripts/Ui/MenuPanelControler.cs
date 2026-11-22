
using MangoHeist.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Controls existing MenuScene panels and connects
    /// Host/Join buttons to PhotonLobbyManager.
    /// This component does not create UI or implement networking.
    /// </summary>
    public sealed class MenuPanelController : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject hostGamePanel;
        [SerializeField] private GameObject joinLobbyPanel;
        [SerializeField] private GameObject playOfflinePanel;
        [SerializeField] private GameObject howToPlayPanel;
        [SerializeField] private GameObject optionsPanel;
        [SerializeField] private GameObject quitConfirmPanel;

        [Header("How To Play")]
        [SerializeField] private GameObject thiefGuideContent;
        [SerializeField] private GameObject ownerGuideContent;

        [Header("Host Game Fields")]
        [SerializeField] private TMP_InputField hostRoomCodeInput;
        [SerializeField] private TMP_Text hostRoomInfoText;
        [SerializeField] private TMP_Text hostStatusText;
        [SerializeField] private Button createRoomButton;
        [SerializeField] private Button hostBackToMenuButton;

        [Header("Join Lobby Fields")]
        [SerializeField] private TMP_InputField joinRoomCodeInput;
        [SerializeField] private TMP_Text joinStatusText;
        [SerializeField] private Button joinRoomButton;
        [SerializeField] private Button joinBackToMenuButton;

        [Header("Play Offline Fields")]
        [SerializeField] private Button offlineStartGameButton;
        [SerializeField] private Button offlineBackToMenuButton;

        [Header("Subpanels Navigation")]
        [SerializeField] private Button howToPlayBackButton;
        [SerializeField] private Button optionsBackButton;
        [SerializeField] private Button quitConfirmButton;
        [SerializeField] private Button quitCancelButton;

        private PhotonLobbyManager lobbyManager;

        private void Awake()
        {
            EnsurePanels();
            EnsureSubpanelButtons();

            lobbyManager = PhotonLobbyManager.EnsureInstance();

            SetHostRoomInfo();
            ShowMainPanel();
        }

        public void EnsurePanels()
        {
            var panel = GameObject.Find("Panel");
            if (panel != null)
            {
                if (mainPanel == null) mainPanel = panel.transform.Find("MainMenuPanel")?.gameObject;
                if (hostGamePanel == null) hostGamePanel = panel.transform.Find("HostGameMenu")?.gameObject;
                if (joinLobbyPanel == null) joinLobbyPanel = panel.transform.Find("JoinLobbyMenu")?.gameObject;
                if (playOfflinePanel == null) playOfflinePanel = panel.transform.Find("PlayOfflineMenu")?.gameObject;
                if (howToPlayPanel == null) howToPlayPanel = panel.transform.Find("HowToPlayMenu")?.gameObject;
                if (optionsPanel == null) optionsPanel = panel.transform.Find("OptionsMenu")?.gameObject;
                if (quitConfirmPanel == null) quitConfirmPanel = panel.transform.Find("QuitPanel")?.gameObject;
            }
        }

        public void EnsureSubpanelButtons()
        {
            if (offlineStartGameButton == null && playOfflinePanel != null)
                offlineStartGameButton = playOfflinePanel.transform.Find("Btn_VÀO_VƯỜN_XOÀI_NGAY")?.GetComponent<Button>();
            if (offlineBackToMenuButton == null && playOfflinePanel != null)
                offlineBackToMenuButton = playOfflinePanel.transform.Find("Btn_QUAY_LẠI_MENU")?.GetComponent<Button>();
            if (howToPlayBackButton == null && howToPlayPanel != null)
                howToPlayBackButton = howToPlayPanel.transform.Find("Btn_ĐÃ_HIỂU_/_QUAY_LẠI")?.GetComponent<Button>();
            if (optionsBackButton == null && optionsPanel != null)
                optionsBackButton = optionsPanel.transform.Find("Btn_LƯU_&_QUAY_LẠI")?.GetComponent<Button>();
            if (quitConfirmButton == null && quitConfirmPanel != null)
                quitConfirmButton = quitConfirmPanel.transform.Find("Btn_THOÁT_GAME")?.GetComponent<Button>();
            if (quitCancelButton == null && quitConfirmPanel != null)
                quitCancelButton = quitConfirmPanel.transform.Find("Btn_Ở_LẠI_CHƠI")?.GetComponent<Button>();

            if (offlineStartGameButton != null) { offlineStartGameButton.onClick.RemoveAllListeners(); offlineStartGameButton.onClick.AddListener(StartOfflineGame); }
            if (offlineBackToMenuButton != null) { offlineBackToMenuButton.onClick.RemoveAllListeners(); offlineBackToMenuButton.onClick.AddListener(BackToMainMenu); }
            if (howToPlayBackButton != null) { howToPlayBackButton.onClick.RemoveAllListeners(); howToPlayBackButton.onClick.AddListener(BackToMainMenu); }
            if (optionsBackButton != null) { optionsBackButton.onClick.RemoveAllListeners(); optionsBackButton.onClick.AddListener(BackToMainMenu); }
            if (quitConfirmButton != null) { quitConfirmButton.onClick.RemoveAllListeners(); quitConfirmButton.onClick.AddListener(ConfirmQuit); }
            if (quitCancelButton != null) { quitCancelButton.onClick.RemoveAllListeners(); quitCancelButton.onClick.AddListener(BackToMainMenu); }
        }

        private void OnEnable()
        {
            if (lobbyManager == null)
                lobbyManager = PhotonLobbyManager.EnsureInstance();

            if (lobbyManager != null)
                lobbyManager.Changed += RefreshConnectionStatus;

            RegisterButtonListeners();
            RefreshConnectionStatus();
        }

        private void OnDisable()
        {
            if (lobbyManager != null)
                lobbyManager.Changed -= RefreshConnectionStatus;

            RemoveButtonListeners();
        }

        private void RegisterButtonListeners()
        {
            if (createRoomButton != null)
                createRoomButton.onClick.AddListener(CreateRoom);

            if (joinRoomButton != null)
                joinRoomButton.onClick.AddListener(JoinRoom);

            if (hostBackToMenuButton != null)
                hostBackToMenuButton.onClick.AddListener(BackToMainMenu);

            if (joinBackToMenuButton != null)
                joinBackToMenuButton.onClick.AddListener(BackToMainMenu);

            // Main menu buttons
            if (mainPanel != null)
            {
                var hostBtn = mainPanel.transform.Find("HostGame")?.GetComponent<Button>();
                if (hostBtn != null) hostBtn.onClick.AddListener(OpenHostGamePanel);

                var joinBtn = mainPanel.transform.Find("JoinLobby")?.GetComponent<Button>();
                if (joinBtn != null) joinBtn.onClick.AddListener(OpenJoinLobbyPanel);

                var offlineBtn = mainPanel.transform.Find("PlayOffline")?.GetComponent<Button>();
                if (offlineBtn != null) offlineBtn.onClick.AddListener(OpenPlayOfflinePanel);

                var howToPlayBtn = mainPanel.transform.Find("HowToPlay")?.GetComponent<Button>();
                if (howToPlayBtn != null) howToPlayBtn.onClick.AddListener(OpenHowToPlayPanel);

                var optBtn = mainPanel.transform.Find("Options")?.GetComponent<Button>();
                if (optBtn != null) optBtn.onClick.AddListener(OpenOptionsPanel);

                var quitBtn = mainPanel.transform.Find("Quit")?.GetComponent<Button>();
                if (quitBtn != null) quitBtn.onClick.AddListener(OpenQuitConfirmPanel);
            }

            if (offlineBackToMenuButton != null)
                offlineBackToMenuButton.onClick.AddListener(BackToMainMenu);

            if (offlineStartGameButton != null)
                offlineStartGameButton.onClick.AddListener(StartOfflineGame);

            if (howToPlayBackButton != null)
                howToPlayBackButton.onClick.AddListener(BackToMainMenu);

            if (optionsBackButton != null)
                optionsBackButton.onClick.AddListener(BackToMainMenu);

            if (quitConfirmButton != null)
                quitConfirmButton.onClick.AddListener(ConfirmQuit);

            if (quitCancelButton != null)
                quitCancelButton.onClick.AddListener(BackToMainMenu);
        }

        private void RemoveButtonListeners()
        {
            if (createRoomButton != null)
                createRoomButton.onClick.RemoveListener(CreateRoom);

            if (joinRoomButton != null)
                joinRoomButton.onClick.RemoveListener(JoinRoom);

            if (hostBackToMenuButton != null)
                hostBackToMenuButton.onClick.RemoveListener(BackToMainMenu);

            if (joinBackToMenuButton != null)
                joinBackToMenuButton.onClick.RemoveListener(BackToMainMenu);

            if (mainPanel != null)
            {
                var hostBtn = mainPanel.transform.Find("HostGame")?.GetComponent<Button>();
                if (hostBtn != null) hostBtn.onClick.RemoveListener(OpenHostGamePanel);

                var joinBtn = mainPanel.transform.Find("JoinLobby")?.GetComponent<Button>();
                if (joinBtn != null) joinBtn.onClick.RemoveListener(OpenJoinLobbyPanel);

                var offlineBtn = mainPanel.transform.Find("PlayOffline")?.GetComponent<Button>();
                if (offlineBtn != null) offlineBtn.onClick.RemoveListener(OpenPlayOfflinePanel);

                var howToPlayBtn = mainPanel.transform.Find("HowToPlay")?.GetComponent<Button>();
                if (howToPlayBtn != null) howToPlayBtn.onClick.RemoveListener(OpenHowToPlayPanel);

                var optBtn = mainPanel.transform.Find("Options")?.GetComponent<Button>();
                if (optBtn != null) optBtn.onClick.RemoveListener(OpenOptionsPanel);

                var quitBtn = mainPanel.transform.Find("Quit")?.GetComponent<Button>();
                if (quitBtn != null) quitBtn.onClick.RemoveListener(OpenQuitConfirmPanel);
            }

            if (offlineBackToMenuButton != null)
                offlineBackToMenuButton.onClick.RemoveListener(BackToMainMenu);

            if (offlineStartGameButton != null)
                offlineStartGameButton.onClick.RemoveListener(StartOfflineGame);

            if (howToPlayBackButton != null)
                howToPlayBackButton.onClick.RemoveListener(BackToMainMenu);

            if (optionsBackButton != null)
                optionsBackButton.onClick.RemoveListener(BackToMainMenu);

            if (quitConfirmButton != null)
                quitConfirmButton.onClick.RemoveListener(ConfirmQuit);

            if (quitCancelButton != null)
                quitCancelButton.onClick.RemoveListener(BackToMainMenu);
        }

        private void SetHostRoomInfo()
        {
            if (hostRoomInfoText == null)
                return;

            hostRoomInfoText.text = PhotonLobbyManager.UseTwoPlayerDemo
                ? "Map: Mango Orchard\nMaximum players: 2\nMode: 1 OrchardOwner + 1 Thief"
                : "Map: Mango Orchard\nMaximum players: 5\nMode: 1 OrchardOwner + 4 Thieves";
        }

        // Main Menu navigation

        public void ShowMainPanel()
        {
            ShowOnly(null);
        }

        public void OpenHostGamePanel()
        {
            if (hostRoomCodeInput != null)
                hostRoomCodeInput.text = string.Empty;

            SetStatus(hostStatusText, string.Empty);
            ShowOnly(hostGamePanel);
            RefreshConnectionStatus();
        }

        public void OpenJoinLobbyPanel()
        {
            if (joinRoomCodeInput != null)
                joinRoomCodeInput.text = string.Empty;

            SetStatus(joinStatusText, string.Empty);
            ShowOnly(joinLobbyPanel);
            RefreshConnectionStatus();
        }

        public void OpenPlayOfflinePanel()
        {
            ShowOnly(playOfflinePanel);
        }

        public void OpenHowToPlayPanel()
        {
            ShowOnly(howToPlayPanel);
            ShowThiefGuide();
        }

        public void OpenOptionsPanel()
        {
            ShowOnly(optionsPanel);
        }

        public void OpenQuitConfirmPanel()
        {
            ShowOnly(quitConfirmPanel);
        }

        // Host Game

        public void CreateRoom()
        {
            if (lobbyManager == null)
                lobbyManager = PhotonLobbyManager.EnsureInstance();

            if (lobbyManager == null)
            {
                SetStatus(hostStatusText, "Photon Lobby Manager is unavailable.");
                return;
            }

            if (lobbyManager.IsBusy || lobbyManager.IsInRoom)
            {
                SetStatus(hostStatusText, lobbyManager.StatusMessage);
                return;
            }

            string requestedCode = hostRoomCodeInput != null
                ? hostRoomCodeInput.text
                : string.Empty;

            SetStatus(hostStatusText, "Creating room...");

            lobbyManager.CreateRoom(requestedCode);
            RefreshConnectionStatus();
        }

        // Join Lobby

        public void JoinRoom()
        {
            if (lobbyManager == null)
                lobbyManager = PhotonLobbyManager.EnsureInstance();

            if (lobbyManager == null)
            {
                SetStatus(joinStatusText, "Photon Lobby Manager is unavailable.");
                return;
            }

            if (lobbyManager.IsBusy || lobbyManager.IsInRoom)
            {
                SetStatus(joinStatusText, lobbyManager.StatusMessage);
                return;
            }

            string requestedCode = joinRoomCodeInput != null
                ? joinRoomCodeInput.text
                : string.Empty;

            SetStatus(joinStatusText, "Joining room...");

            lobbyManager.JoinRoom(requestedCode);
            RefreshConnectionStatus();
        }

        // How To Play

        public void ShowThiefGuide()
        {
            if (thiefGuideContent != null)
                thiefGuideContent.SetActive(true);

            if (ownerGuideContent != null)
                ownerGuideContent.SetActive(false);
        }

        public void ShowOwnerGuide()
        {
            if (thiefGuideContent != null)
                thiefGuideContent.SetActive(false);

            if (ownerGuideContent != null)
                ownerGuideContent.SetActive(true);
        }

        // Back buttons

        public void BackToMainMenu()
        {
            if (lobbyManager != null && lobbyManager.IsBusy)
            {
                RefreshConnectionStatus();
                return;
            }

            if (lobbyManager != null && lobbyManager.IsInRoom)
            {
                const string message =
                    "You are already connected. Leave the room before returning to the main menu.";

                SetStatus(hostStatusText, message);
                SetStatus(joinStatusText, message);
                return;
            }

            ShowMainPanel();
        }

        // Play Offline mode
        public void StartOfflineGame()
        {
            SceneFlowState.EnterOffline();
            UnityEngine.SceneManagement.SceneManager.LoadScene("GameScene");
        }

        // Quit confirmation

        public void ConfirmQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // Photon status

        private void RefreshConnectionStatus()
        {
            if (lobbyManager == null)
                return;

            string message = lobbyManager.StatusMessage;

            if (lobbyManager.State == PhotonLobbyState.InRoom)
            {
                message = string.IsNullOrEmpty(lobbyManager.RoomCode)
                    ? "Connected. Waiting for the Lobby..."
                    : $"Connected to room {lobbyManager.RoomCode}.";
            }

            SetStatus(hostStatusText, message);
            SetStatus(joinStatusText, message);

            bool canConnect =
                !lobbyManager.IsBusy &&
                !lobbyManager.IsInRoom;

            if (createRoomButton != null)
                createRoomButton.interactable = canConnect;

            if (joinRoomButton != null)
                joinRoomButton.interactable = canConnect;

            if (hostRoomCodeInput != null)
                hostRoomCodeInput.interactable = canConnect;

            if (joinRoomCodeInput != null)
                joinRoomCodeInput.interactable = canConnect;

            bool canGoBack =
                !lobbyManager.IsBusy &&
                !lobbyManager.IsInRoom;

            if (hostBackToMenuButton != null)
                hostBackToMenuButton.interactable = canGoBack;

            if (joinBackToMenuButton != null)
                joinBackToMenuButton.interactable = canGoBack;

            if (offlineBackToMenuButton != null)
                offlineBackToMenuButton.interactable = true;
        }

        // Panel visibility

        private void ShowOnly(GameObject selected)
        {
            EnsurePanels();
            EnsureSubpanelButtons();
            SetActive(mainPanel, selected == null);
            SetActive(hostGamePanel, selected == hostGamePanel);
            SetActive(joinLobbyPanel, selected == joinLobbyPanel);
            SetActive(playOfflinePanel, selected == playOfflinePanel);
            SetActive(howToPlayPanel, selected == howToPlayPanel);
            SetActive(optionsPanel, selected == optionsPanel);
            SetActive(quitConfirmPanel, selected == quitConfirmPanel);
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null)
                target.SetActive(active);
        }

        private static void SetActive(Button target, bool active)
        {
            if (target != null)
                target.gameObject.SetActive(active);
        }

        private static void SetStatus(TMP_Text target, string value)
        {
            if (target != null)
                target.text = value;
        }
    }
}

