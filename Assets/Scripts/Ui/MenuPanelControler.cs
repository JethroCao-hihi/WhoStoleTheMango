using System;
using System.Collections;
using System.Collections.Generic;
using MangoHeist.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    public enum MenuViewState
    {
        Main = 0,
        Host = 1,
        Join = 2,
        Offline = 3,
        HowToPlayThief = 4,
        HowToPlayOwner = 5,
        Options = 6,
        Credits = 7,
        Quit = 8,
        Logout = 9
    }
    /// <summary>
    /// Event-driven Main Menu controller with:
    /// - Screen Stack navigation (Push modal / Pop via Back or ESC / Gamepad B).
    /// - Smooth CanvasGroup fade + slide/scale transitions via UIPanelTransition.
    /// - Focus trapping & Gamepad/Keyboard focus restoration on open/close.
    /// - Zero Update() polling (uses InputAction callback for Cancel).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuPanelController : MonoBehaviour
    {
        private struct StackEntry
        {
            public GameObject panel;
            public GameObject returnFocusTarget;
        }

        [Header("Shared Transition Config")]
        [SerializeField] private UIPanelTransitionConfig transitionConfig;
        [SerializeField] private CanvasGroup modalBackdrop;

        [Header("Panels")]
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject hostGamePanel;
        [SerializeField] private GameObject joinLobbyPanel;
        [SerializeField] private GameObject playOfflinePanel;
        [SerializeField] private GameObject howToPlayPanel;
        [SerializeField] private GameObject optionsPanel;
        [SerializeField] private GameObject creditsPanel;
        [SerializeField] private GameObject quitConfirmPanel;
        [SerializeField] private GameObject logoutConfirmPanel;

        [Header("Default Focus Targets (Gamepad / Keyboard)")]
        [SerializeField] private GameObject mainDefaultSelected;

        [Header("How To Play")]
        [SerializeField] private GameObject thiefGuideContent;
        [SerializeField] private GameObject ownerGuideContent;
        [SerializeField] private Button tabThiefButton;
        [SerializeField] private Button tabOwnerButton;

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
        [SerializeField] private Button offlineBackToMenuButton;

        private PhotonLobbyManager lobbyManager;
        private readonly Stack<StackEntry> modalStack = new();
        private InputAction cancelAction;
        private Coroutine backdropRoutine;
        private Coroutine mainPanelFadeRoutine;
        private Coroutine focusRoutine;
        private bool howToPlayShowingOwner;

        public MenuViewState CurrentViewState { get; private set; } = MenuViewState.Main;
        public event Action<MenuViewState> ViewStateChanged;

        private void Awake()
        {
            lobbyManager = PhotonLobbyManager.EnsureInstance();

            cancelAction = new InputAction("MenuCancel", InputActionType.Button);
            cancelAction.AddBinding("<Keyboard>/escape");
            cancelAction.AddBinding("<Gamepad>/buttonEast");

            SetHostRoomInfo();
            InitializePanelsInstant();
        }

        private void OnEnable()
        {
            if (lobbyManager == null)
                lobbyManager = PhotonLobbyManager.EnsureInstance();

            if (lobbyManager != null)
                lobbyManager.Changed += RefreshConnectionStatus;

            if (cancelAction != null)
            {
                cancelAction.performed += OnCancelPerformed;
                cancelAction.Enable();
            }

            RegisterButtonListeners();
            RefreshConnectionStatus();
            if (Gamepad.current != null)
                SelectNextFrame(mainDefaultSelected);
        }

        private void OnDisable()
        {
            if (lobbyManager != null)
                lobbyManager.Changed -= RefreshConnectionStatus;

            if (cancelAction != null)
            {
                cancelAction.performed -= OnCancelPerformed;
                cancelAction.Disable();
            }

            RemoveButtonListeners();
        }

        private void OnDestroy()
        {
            cancelAction?.Dispose();
        }

        private void InitializePanelsInstant()
        {
            modalStack.Clear();

            HidePanelInstant(hostGamePanel);
            HidePanelInstant(joinLobbyPanel);
            HidePanelInstant(playOfflinePanel);
            HidePanelInstant(howToPlayPanel);
            HidePanelInstant(optionsPanel);
            HidePanelInstant(creditsPanel);
            HidePanelInstant(quitConfirmPanel);
            HidePanelInstant(logoutConfirmPanel);

            if (mainPanel != null)
            {
                mainPanel.SetActive(true);
                UIPanelTransition mainTr = mainPanel.GetComponent<UIPanelTransition>();
                if (mainTr != null)
                    mainTr.Show(instant: true);
                CanvasGroup mainCg = mainPanel.GetComponent<CanvasGroup>();
                if (mainCg != null) mainCg.alpha = 1f;
                SetPanelInteractable(mainPanel, true);
            }

            if (modalBackdrop != null)
            {
                modalBackdrop.alpha = 0f;
                modalBackdrop.interactable = false;
                modalBackdrop.blocksRaycasts = false;
                modalBackdrop.gameObject.SetActive(false);
            }
        }

        private void RegisterButtonListeners()
        {
            RemoveButtonListeners();

            if (createRoomButton != null)
                createRoomButton.onClick.AddListener(CreateRoom);

            if (joinRoomButton != null)
                joinRoomButton.onClick.AddListener(JoinRoom);

            if (hostBackToMenuButton != null)
                hostBackToMenuButton.onClick.AddListener(BackToMainMenu);

            if (joinBackToMenuButton != null)
                joinBackToMenuButton.onClick.AddListener(BackToMainMenu);

            if (offlineBackToMenuButton != null)
                offlineBackToMenuButton.onClick.AddListener(BackToMainMenu);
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

            if (offlineBackToMenuButton != null)
                offlineBackToMenuButton.onClick.RemoveListener(BackToMainMenu);
        }

        private void SetHostRoomInfo()
        {
            if (hostRoomInfoText == null)
                return;

            int maxPlayers = PhotonLobbyManager.RoomCapacity;
            int thieves = PhotonLobbyManager.RequiredThieves;
            string thiefLabel = thieves == 1 ? "Thief" : "Thieves";

            hostRoomInfoText.text =
                $"Map: Mango Orchard\nSố người chơi tối đa: {maxPlayers}\nChế độ: 1 Chủ Vườn + {thieves} {thiefLabel}";
        }

        // =========================================================================
        // Screen Stack Navigation
        // =========================================================================

        public void ShowMainPanel()
        {
            while (modalStack.Count > 0)
            {
                StackEntry top = modalStack.Pop();
                HidePanel(top.panel);
            }

            SetPanelInteractable(mainPanel, true);
            AnimateMainPanelVisibility(visible: true);
            AnimateBackdrop(show: false);
            SelectNextFrame(mainDefaultSelected);
            NotifyViewStateChanged();
        }

        public void OpenHostGamePanel()
        {
            if (hostRoomCodeInput != null)
                hostRoomCodeInput.text = string.Empty;

            SetStatus(hostStatusText, string.Empty);
            PushModal(hostGamePanel);
            RefreshConnectionStatus();
        }

        public void OpenJoinLobbyPanel()
        {
            if (joinRoomCodeInput != null)
                joinRoomCodeInput.text = string.Empty;

            SetStatus(joinStatusText, string.Empty);
            PushModal(joinLobbyPanel);
            RefreshConnectionStatus();
        }

        public void OpenPlayOfflinePanel()
        {
            PushModal(playOfflinePanel);
        }

        public void OpenHowToPlayPanel()
        {
            PushModal(howToPlayPanel);
            ShowThiefGuide();
        }

        public void OpenOptionsPanel()
        {
            PushModal(optionsPanel);
        }

        public void OpenCreditsPanel()
        {
            PushModal(creditsPanel);
        }

        public void OpenQuitConfirmPanel()
        {
            PushModal(quitConfirmPanel);
        }

        public void OpenLogoutConfirmPanel()
        {
            PushModal(logoutConfirmPanel);
        }

        public void ConfirmLogoutToLogin()
        {
            if (lobbyManager != null && lobbyManager.IsBusy)
                return;

            MangoHeist.Auth.AuthManager auth = FindFirstObjectByType<MangoHeist.Auth.AuthManager>();
            if (auth != null)
                auth.Logout();

            UIAudioPlayer.PlayGlobal(UISoundType.Confirm);
            Time.timeScale = 1f;
            MangoSceneTransition.LoadScene("LoginScene");
        }

        private void PushModal(GameObject modal)
        {
            if (modal == null)
                return;

            if (modalStack.Count > 0 && modalStack.Peek().panel == modal)
                return;

            GameObject previousFocus = EventSystem.current != null
                ? EventSystem.current.currentSelectedGameObject
                : null;

            // Trap focus & input on top-most modal by locking whatever is beneath it.
            if (modalStack.Count > 0)
                SetPanelInteractable(modalStack.Peek().panel, false);
            else
            {
                SetPanelInteractable(mainPanel, false);
                AnimateMainPanelVisibility(visible: false);
            }

            modalStack.Push(new StackEntry
            {
                panel = modal,
                returnFocusTarget = previousFocus != null ? previousFocus : mainDefaultSelected
            });

            bool isCharacterShowcase = modal == howToPlayPanel;
            AnimateBackdrop(show: true, customAlpha: isCharacterShowcase ? 0.06f : -1f);
            ShowPanel(modal);

            GameObject focusTarget = ResolveDefaultFocus(modal);
            SelectNextFrame(focusTarget);
            NotifyViewStateChanged();
        }

        public void PopTopModal()
        {
            if (modalStack.Count == 0)
                return;

            StackEntry top = modalStack.Pop();
            HidePanel(top.panel);

            if (modalStack.Count > 0)
            {
                GameObject nextTop = modalStack.Peek().panel;
                SetPanelInteractable(nextTop, true);
                bool isCharacterShowcase = nextTop == howToPlayPanel;
                AnimateBackdrop(show: true, customAlpha: isCharacterShowcase ? 0.06f : -1f);
                SelectNextFrame(top.returnFocusTarget != null ? top.returnFocusTarget : ResolveDefaultFocus(nextTop));
            }
            else
            {
                SetPanelInteractable(mainPanel, true);
                AnimateMainPanelVisibility(visible: true);
                AnimateBackdrop(show: false);
                SelectNextFrame(top.returnFocusTarget != null ? top.returnFocusTarget : mainDefaultSelected);
            }

            NotifyViewStateChanged();
        }

        private void OnCancelPerformed(InputAction.CallbackContext ctx)
        {
            // Ignore Escape while user is actively typing in a TMP_InputField.
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            {
                TMP_InputField activeField = EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>();
                if (activeField != null && activeField.isFocused)
                    return;
            }

            if (modalStack.Count > 0)
            {
                BackToMainMenu();
            }
            else
            {
                OpenQuitConfirmPanel();
            }
        }

        // =========================================================================
        // Host / Join Online
        // =========================================================================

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

            SetStatus(hostStatusText, "Đang tạo phòng...");
            lobbyManager.CreateRoom(requestedCode);
            RefreshConnectionStatus();
        }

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

            SetStatus(joinStatusText, "Đang vào phòng...");
            lobbyManager.JoinRoom(requestedCode);
            RefreshConnectionStatus();
        }

        // =========================================================================
        // How To Play Tabs
        // =========================================================================

        public void ShowThiefGuide()
        {
            howToPlayShowingOwner = false;

            if (thiefGuideContent != null)
                thiefGuideContent.SetActive(true);

            if (ownerGuideContent != null)
                ownerGuideContent.SetActive(false);

            UpdateHowToPlayTabVisuals(ownerActive: false);
            NotifyViewStateChanged();
        }

        public void ShowOwnerGuide()
        {
            howToPlayShowingOwner = true;

            if (thiefGuideContent != null)
                thiefGuideContent.SetActive(false);

            if (ownerGuideContent != null)
                ownerGuideContent.SetActive(true);

            UpdateHowToPlayTabVisuals(ownerActive: true);
            NotifyViewStateChanged();
        }

        private void UpdateHowToPlayTabVisuals(bool ownerActive)
        {
            if (howToPlayPanel != null)
            {
                if (tabThiefButton == null)
                    tabThiefButton = howToPlayPanel.transform.Find("CartoonModalCard/TabThiefButton")?.GetComponent<Button>();
                if (tabOwnerButton == null)
                    tabOwnerButton = howToPlayPanel.transform.Find("CartoonModalCard/TabOwnerButton")?.GetComponent<Button>();
            }

            ApplyTabAlpha(tabThiefButton, !ownerActive ? 1f : 0.56f);
            ApplyTabAlpha(tabOwnerButton, ownerActive ? 1f : 0.56f);
        }

        private static void ApplyTabAlpha(Button btn, float alpha)
        {
            if (btn == null) return;
            CanvasGroup cg = btn.GetComponent<CanvasGroup>();
            if (cg == null) cg = btn.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = alpha;
        }

        private void NotifyViewStateChanged()
        {
            MenuViewState next = ResolveCurrentViewState();
            if (next == CurrentViewState)
                return;

            CurrentViewState = next;
            ViewStateChanged?.Invoke(CurrentViewState);
        }

        private MenuViewState ResolveCurrentViewState()
        {
            if (modalStack.Count == 0)
                return MenuViewState.Main;

            GameObject top = modalStack.Peek().panel;
            if (top == hostGamePanel) return MenuViewState.Host;
            if (top == joinLobbyPanel) return MenuViewState.Join;
            if (top == playOfflinePanel) return MenuViewState.Offline;
            if (top == howToPlayPanel) return howToPlayShowingOwner ? MenuViewState.HowToPlayOwner : MenuViewState.HowToPlayThief;
            if (top == optionsPanel) return MenuViewState.Options;
            if (top == creditsPanel) return MenuViewState.Credits;
            if (top == quitConfirmPanel) return MenuViewState.Quit;
            if (top == logoutConfirmPanel) return MenuViewState.Logout;
            return MenuViewState.Main;
        }

        // =========================================================================
        // Back & Quit
        // =========================================================================

        public void BackToMainMenu()
        {
            if (lobbyManager != null && lobbyManager.IsBusy)
            {
                RefreshConnectionStatus();
                return;
            }

            if (lobbyManager != null && lobbyManager.IsInRoom)
            {
                const string message = "Bạn đã kết nối phòng. Hãy rời phòng trước khi quay lại menu chính.";
                SetStatus(hostStatusText, message);
                SetStatus(joinStatusText, message);
                return;
            }

            if (modalStack.Count > 0)
                PopTopModal();
            else
                ShowMainPanel();
        }

        public void ConfirmQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // =========================================================================
        // Photon Connection Status
        // =========================================================================

        private void RefreshConnectionStatus()
        {
            if (lobbyManager == null)
                return;

            string message = lobbyManager.StatusMessage;

            if (lobbyManager.State == PhotonLobbyState.InRoom)
            {
                message = string.IsNullOrEmpty(lobbyManager.RoomCode)
                    ? "Đã kết nối. Đang chờ vào phòng chờ..."
                    : $"Đã kết nối phòng {lobbyManager.RoomCode}.";
            }

            SetStatus(hostStatusText, message);
            SetStatus(joinStatusText, message);

            bool canConnect = !lobbyManager.IsBusy && !lobbyManager.IsInRoom;

            if (createRoomButton != null) createRoomButton.interactable = canConnect;
            if (joinRoomButton != null) joinRoomButton.interactable = canConnect;
            if (hostRoomCodeInput != null) hostRoomCodeInput.interactable = canConnect;
            if (joinRoomCodeInput != null) joinRoomCodeInput.interactable = canConnect;

            if (hostBackToMenuButton != null) hostBackToMenuButton.interactable = canConnect;
            if (joinBackToMenuButton != null) joinBackToMenuButton.interactable = canConnect;
            if (offlineBackToMenuButton != null) offlineBackToMenuButton.interactable = true;
        }

        // =========================================================================
        // Transition, Backdrop & Focus Helpers
        // =========================================================================

        private void ShowPanel(GameObject panel)
        {
            if (panel == null) return;
            UIPanelTransition tr = panel.GetComponent<UIPanelTransition>();
            if (tr != null)
                tr.Show(instant: false);
            else
                panel.SetActive(true);
        }

        private void HidePanel(GameObject panel)
        {
            if (panel == null) return;
            UIPanelTransition tr = panel.GetComponent<UIPanelTransition>();
            if (tr != null)
                tr.Hide(instant: false);
            else
                panel.SetActive(false);
        }

        private static void HidePanelInstant(GameObject panel)
        {
            if (panel == null) return;
            UIPanelTransition tr = panel.GetComponent<UIPanelTransition>();
            if (tr != null)
                tr.Hide(instant: true);
            else
                panel.SetActive(false);
        }

        private static void SetPanelInteractable(GameObject panel, bool interactable)
        {
            if (panel == null) return;
            UIPanelTransition tr = panel.GetComponent<UIPanelTransition>();
            if (tr != null)
            {
                tr.SetInteractable(interactable);
                return;
            }

            CanvasGroup cg = panel.GetComponent<CanvasGroup>();
            if (cg != null)
            {
                cg.interactable = interactable;
                cg.blocksRaycasts = interactable;
            }
        }

        private void AnimateMainPanelVisibility(bool visible)
        {
            if (mainPanel == null) return;
            CanvasGroup cg = mainPanel.GetComponent<CanvasGroup>();
            if (cg == null) cg = mainPanel.AddComponent<CanvasGroup>();

            if (mainPanelFadeRoutine != null)
            {
                StopCoroutine(mainPanelFadeRoutine);
                mainPanelFadeRoutine = null;
            }

            float target = visible ? 1f : 0f;
            if (!isActiveAndEnabled)
            {
                cg.alpha = target;
                return;
            }

            mainPanelFadeRoutine = StartCoroutine(FadeCanvasGroupRoutine(cg, target, visible ? 0.20f : 0.14f));
        }

        private IEnumerator FadeCanvasGroupRoutine(CanvasGroup cg, float targetAlpha, float duration)
        {
            float startAlpha = cg.alpha;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
                cg.alpha = Mathf.Lerp(startAlpha, targetAlpha, t * t * (3f - 2f * t));
                yield return null;
            }
            cg.alpha = targetAlpha;
            mainPanelFadeRoutine = null;
        }

        private void AnimateBackdrop(bool show, float customAlpha = -1f)
        {
            if (modalBackdrop == null) return;

            if (backdropRoutine != null)
            {
                StopCoroutine(backdropRoutine);
                backdropRoutine = null;
            }

            float resolvedTarget = show
                ? (customAlpha >= 0f ? customAlpha : (transitionConfig != null ? transitionConfig.backdropAlpha : 0.52f))
                : 0f;

            if (!isActiveAndEnabled)
            {
                modalBackdrop.gameObject.SetActive(show);
                modalBackdrop.alpha = resolvedTarget;
                modalBackdrop.blocksRaycasts = show;
                return;
            }

            backdropRoutine = StartCoroutine(BackdropRoutine(show, resolvedTarget));
        }

        private IEnumerator BackdropRoutine(bool show, float targetAlpha)
        {
            float duration = show
                ? (transitionConfig != null ? transitionConfig.showDuration : 0.22f)
                : (transitionConfig != null ? transitionConfig.hideDuration : 0.16f);

            if (show)
            {
                modalBackdrop.gameObject.SetActive(true);
                modalBackdrop.blocksRaycasts = true;
            }

            float startAlpha = modalBackdrop.alpha;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
                modalBackdrop.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
                yield return null;
            }

            modalBackdrop.alpha = targetAlpha;
            if (!show)
            {
                modalBackdrop.blocksRaycasts = false;
                modalBackdrop.gameObject.SetActive(false);
            }

            backdropRoutine = null;
        }

        private GameObject ResolveDefaultFocus(GameObject panel)
        {
            if (panel == null) return null;

            UIPanelTransition tr = panel.GetComponent<UIPanelTransition>();
            if (tr != null && tr.DefaultSelectedObject != null && tr.DefaultSelectedObject.activeInHierarchy)
                return tr.DefaultSelectedObject;

            Selectable first = panel.GetComponentInChildren<Selectable>(includeInactive: false);
            return first != null ? first.gameObject : null;
        }

        private void SelectNextFrame(GameObject target)
        {
            if (!isActiveAndEnabled || target == null) return;
            if (Gamepad.current == null)
            {
                if (EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(null);
                return;
            }

            if (focusRoutine != null)
                StopCoroutine(focusRoutine);

            focusRoutine = StartCoroutine(SelectNextFrameRoutine(target));
        }

        private IEnumerator SelectNextFrameRoutine(GameObject target)
        {
            yield return null;
            if (EventSystem.current != null && target != null && target.activeInHierarchy)
            {
                EventSystem.current.SetSelectedGameObject(null);
                EventSystem.current.SetSelectedGameObject(target);
            }
            focusRoutine = null;
        }

        private static void SetStatus(TMP_Text target, string value)
        {
            if (target != null)
                target.text = value;
        }
    }
}
