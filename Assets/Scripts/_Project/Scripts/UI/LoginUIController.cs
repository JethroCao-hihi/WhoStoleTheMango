using System.Collections;
using MangoHeist.Auth;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace MangoHeist.UI
{
    /// <summary>
    /// Connects the LoginScene controls authored in Unity to the authentication flow.
    /// This component does not create, delete, or resize UI objects.
    /// </summary>
    public sealed class LoginUIController : MonoBehaviour
    {
        [Header("Scene-authored panels")]
        [SerializeField] private GameObject mainCard;
        [SerializeField] private GameObject profileCard;
        [SerializeField] private GameObject toastPopup;
        [SerializeField] private GameObject emailRow;
        [SerializeField] private GameObject confirmPasswordRow;

        [Header("Scene-authored inputs")]
        [SerializeField] private TMP_InputField usernameInput;
        [SerializeField] private TMP_InputField emailInput;
        [SerializeField] private TMP_InputField passwordInput;
        [SerializeField] private TMP_InputField confirmPasswordInput;

        [Header("Scene-authored buttons")]
        [SerializeField] private Button submitButton;
        [SerializeField] private Button guestButton;
        [SerializeField] private Button switchModeButton;
        [SerializeField] private Button playButton;
        [SerializeField] private Button logoutButton;

        [Header("Scene-authored labels")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text subtitleText;
        [SerializeField] private TMP_Text submitButtonLabel;
        [SerializeField] private TMP_Text switchModeButtonLabel;
        [SerializeField] private TMP_Text toastText;

        private bool isRegisterMode;
        private bool isLoadingMenu;
        private Coroutine toastCoroutine;
        private Coroutine cardShakeCoroutine;
        private Vector2 mainCardBasePos;
        private bool mainCardPosCached;

        private void Awake()
        {
            BindSceneAuthoredControls();
            WarnAboutMissingRequiredControls();
        }

        private void OnEnable()
        {
            AddListener(submitButton, OnSubmitClicked);
            AddListener(guestButton, OnGuestClicked);
            AddListener(switchModeButton, ToggleRegisterMode);
            AddListener(playButton, OnPlayClicked);
            AddListener(logoutButton, OnLogoutClicked);
        }

        private void OnDisable()
        {
            RemoveListener(submitButton, OnSubmitClicked);
            RemoveListener(guestButton, OnGuestClicked);
            RemoveListener(switchModeButton, ToggleRegisterMode);
            RemoveListener(playButton, OnPlayClicked);
            RemoveListener(logoutButton, OnLogoutClicked);
        }

        private void Start()
        {
            SetRegisterMode(false);
            if (toastPopup != null)
                toastPopup.SetActive(false);
        }

        private void Update()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.tabKey.wasPressedThisFrame)
                FocusNextInput();

            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
                OnSubmitClicked();
#endif
        }

        public void SetRegisterMode(bool registerMode)
        {
            isRegisterMode = registerMode;

            // Email registration is not supported by the current AuthManager flow.
            if (emailRow != null)
                emailRow.SetActive(false);
            if (confirmPasswordRow != null)
                confirmPasswordRow.SetActive(registerMode);

            if (titleText != null)
                titleText.text = registerMode ? "<b>ĐĂNG KÝ</b>" : "<b>ĐĂNG NHẬP</b>";
            if (submitButtonLabel != null)
                submitButtonLabel.text = registerMode ? "XÁC NHẬN ĐĂNG KÝ" : "ĐĂNG NHẬP";
            if (switchModeButtonLabel != null)
                switchModeButtonLabel.text = registerMode
                    ? "QUAY LẠI ĐĂNG NHẬP"
                    : "ĐĂNG KÝ TÀI KHOẢN MỚI";
            if (subtitleText != null)
                subtitleText.text = registerMode
                    ? "MANGO HEIST - ĐĂNG KÝ TÀI KHOẢN MỚI"
                    : "MANGO HEIST - HỆ THỐNG ĐĂNG NHẬP";
        }

        public void ToggleRegisterMode() => SetRegisterMode(!isRegisterMode);

        public void OnSubmitClicked()
        {
            string username = usernameInput != null ? usernameInput.text.Trim() : string.Empty;
            string password = passwordInput != null ? passwordInput.text : string.Empty;

            if (AuthManager.Instance == null)
            {
                ShowToast(AuthErrorCodes.DB_CONNECT_TIMEOUT);
                return;
            }

            if (isRegisterMode)
            {
                string confirmation = confirmPasswordInput != null
                    ? confirmPasswordInput.text
                    : string.Empty;

                AuthManager.Instance.Register(username, string.Empty, password, confirmation,
                    (success, message) =>
                    {
                        if (success)
                            OnLoginSuccess();
                        else
                            ShowToast(message);
                    });
            }
            else
            {
                AuthManager.Instance.Login(username, password, (success, message) =>
                {
                    if (success)
                        OnLoginSuccess();
                    else
                        ShowToast(message);
                });
            }
        }

        public void OnGuestClicked()
        {
            SceneFlowState.EnterOffline();
            LoadMenuScene();
        }

        public void OnPlayClicked() => LoadMenuScene();

        public void OnLogoutClicked()
        {
            if (AuthManager.Instance != null)
                AuthManager.Instance.Logout();

            if (profileCard != null) profileCard.SetActive(false);
            if (mainCard != null) mainCard.SetActive(true);
            if (passwordInput != null) passwordInput.text = string.Empty;
            if (confirmPasswordInput != null) confirmPasswordInput.text = string.Empty;
            ShowToast("Đã đăng xuất an toàn.", new Color32(59, 130, 246, 255));
        }

        public void ShowToast(string message, Color32? backgroundColor = null)
        {
            if (toastPopup == null || toastText == null)
                return;

            if (toastCoroutine != null)
                StopCoroutine(toastCoroutine);

            toastText.text = message;
            Image background = toastPopup.GetComponent<Image>();
            Color32 resolvedColor = backgroundColor ?? new Color32(154, 34, 28, 245);
            if (background != null)
                background.color = resolvedColor;

            // Play subtle horizontal error shake on MainCard when displaying an error toast
            bool isErrorToast = backgroundColor == null;
            if (isErrorToast && mainCard != null && mainCard.activeInHierarchy)
            {
                UIAudioPlayer.PlayGlobal(UISoundType.Back);
                if (cardShakeCoroutine != null) StopCoroutine(cardShakeCoroutine);
                cardShakeCoroutine = StartCoroutine(ShakeCardRoutine());
            }

            toastCoroutine = StartCoroutine(ToastRoutine(3f));
        }

        private void BindSceneAuthoredControls()
        {
            mainCard = FindObject(mainCard, "MainCard");
            profileCard = FindObject(profileCard, "ProfileCard");
            toastPopup = FindObject(toastPopup, "ToastPopup");
            emailRow = FindObject(emailRow, "Input_Email");
            confirmPasswordRow = FindObject(confirmPasswordRow, "Input_ConfirmPassword");

            usernameInput = FindComponent(usernameInput, "Input_Username");
            emailInput = FindComponent(emailInput, "Input_Email");
            passwordInput = FindComponent(passwordInput, "Input_Password");
            confirmPasswordInput = FindComponent(confirmPasswordInput, "Input_ConfirmPassword");

            submitButton = FindComponent(submitButton, "Btn_Login");
            guestButton = FindComponent(guestButton, "Btn_Guest");
            switchModeButton = FindComponent(switchModeButton, "Btn_SwitchMode");
            playButton = FindComponent(playButton, "Btn_Lobby");
            logoutButton = FindComponent(logoutButton, "Btn_Logout");

            titleText = FindComponent(titleText, "Title");
            subtitleText = FindComponent(subtitleText, "Subtitle");
            submitButtonLabel = FindLabel(submitButtonLabel, submitButton);
            switchModeButtonLabel = FindLabel(switchModeButtonLabel, switchModeButton);
            toastText = FindComponent(toastText, "ToastMessage");
        }

        private void WarnAboutMissingRequiredControls()
        {
            if (usernameInput == null || passwordInput == null || submitButton == null ||
                switchModeButton == null || guestButton == null)
            {
                Debug.LogWarning(
                    "LoginUIController is missing required scene-authored controls. Assign them in the Inspector or use the expected GameObject names.",
                    this);
            }
        }

        private void FocusNextInput()
        {
            if (usernameInput != null && usernameInput.isFocused)
            {
                passwordInput?.ActivateInputField();
                return;
            }

            if (passwordInput != null && passwordInput.isFocused)
            {
                if (isRegisterMode && confirmPasswordInput != null)
                    confirmPasswordInput.ActivateInputField();
                else
                    usernameInput?.ActivateInputField();
                return;
            }

            if (confirmPasswordInput != null && confirmPasswordInput.isFocused)
                usernameInput?.ActivateInputField();
        }

        private void OnLoginSuccess()
        {
            SceneFlowState.EnterOnline();
            LoadMenuScene();
        }

        private void LoadMenuScene()
        {
            if (isLoadingMenu)
                return;

            isLoadingMenu = true;
            try
            {
                if (!Application.CanStreamedLevelBeLoaded("MenuScene"))
                    throw new System.InvalidOperationException("MenuScene is not in Build Settings.");

                MangoSceneTransition.LoadScene("MenuScene");
            }
            catch (System.Exception exception)
            {
                isLoadingMenu = false;
                Debug.LogException(exception, this);
                ShowToast("Could not load MenuScene. Check Build Settings.");
            }
        }

        private IEnumerator ToastRoutine(float duration)
        {
            toastPopup.SetActive(true);
            RectTransform rt = toastPopup.GetComponent<RectTransform>();
            CanvasGroup cg = toastPopup.GetComponent<CanvasGroup>();
            if (cg == null) cg = toastPopup.AddComponent<CanvasGroup>();

            Vector2 targetPos = rt != null ? rt.anchoredPosition : Vector2.zero;
            Vector2 startPos = targetPos + new Vector2(0f, 44f);
            if (rt != null) rt.anchoredPosition = startPos;
            cg.alpha = 0f;

            // Smooth slide-down entrance
            float inDur = 0.24f;
            float t = 0f;
            while (t < inDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / inDur);
                float eased = 1f - Mathf.Pow(1f - u, 3f);
                if (rt != null) rt.anchoredPosition = Vector2.Lerp(startPos, targetPos, eased);
                cg.alpha = eased;
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = targetPos;
            cg.alpha = 1f;

            yield return new WaitForSecondsRealtime(duration);

            // Smooth slide-up exit
            float outDur = 0.18f;
            t = 0f;
            while (t < outDur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / outDur);
                if (rt != null) rt.anchoredPosition = Vector2.Lerp(targetPos, startPos, u * u);
                cg.alpha = 1f - u;
                yield return null;
            }
            if (rt != null) rt.anchoredPosition = targetPos;
            cg.alpha = 0f;
            toastPopup.SetActive(false);
            toastCoroutine = null;
        }

        private IEnumerator ShakeCardRoutine()
        {
            RectTransform rt = mainCard != null ? mainCard.GetComponent<RectTransform>() : null;
            if (rt == null) yield break;
            if (!mainCardPosCached)
            {
                mainCardBasePos = rt.anchoredPosition;
                mainCardPosCached = true;
            }

            float dur = 0.28f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(elapsed / dur);
                float dx = Mathf.Sin(u * Mathf.PI * 5f) * 11f * (1f - u);
                rt.anchoredPosition = mainCardBasePos + new Vector2(dx, 0f);
                yield return null;
            }
            rt.anchoredPosition = mainCardBasePos;
            cardShakeCoroutine = null;
        }

        private static GameObject FindObject(GameObject assigned, string objectName)
        {
            if (assigned != null)
                return assigned;

            foreach (Transform child in Object.FindObjectsByType<Transform>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (child.gameObject.scene == SceneManager.GetActiveScene() && child.name == objectName)
                    return child.gameObject;
            }

            return null;
        }

        private T FindComponent<T>(T assigned, string objectName) where T : Component
        {
            if (assigned != null)
                return assigned;

            foreach (Transform child in Object.FindObjectsByType<Transform>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (child.gameObject.scene != gameObject.scene || child.name != objectName)
                    continue;

                T component = child.GetComponent<T>();
                if (component != null)
                    return component;
            }

            return null;
        }

        private static TMP_Text FindLabel(TMP_Text assigned, Button button)
        {
            return assigned != null || button == null
                ? assigned
                : button.GetComponentInChildren<TMP_Text>(true);
        }

        private static void AddListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
                button.onClick.AddListener(action);
        }

        private static void RemoveListener(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button != null)
                button.onClick.RemoveListener(action);
        }
    }
}
