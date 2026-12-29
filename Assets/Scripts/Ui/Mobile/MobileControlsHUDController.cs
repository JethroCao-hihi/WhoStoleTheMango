using OfflineCampaign;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI.Mobile
{
    /// <summary>
    /// Root orchestrator for MobileControlsHUD.prefab:
    /// - Driven live by UIControlModeSettings (Menu Settings & In-Game Settings PC <-> Mobile switch)
    ///   AND by Editor Preview (Ctrl+Shift+W).
    /// - Smartly adapts ThiefMobilePad for Offline (Hái, Leo cây, Núp bụi, Nhảy, Chạy, Cúi) vs
    ///   Online (Hái, Leo/Nhặt, Nhảy, Chạy, Cúi, Giải cứu, Thả xoài).
    /// - For Owner Mobile mode, mirrors live cooldowns onto the 3 circular touch skill buttons
    ///   and cleanly hides the redundant PC bottom-center AbilityPanel (restoring it on PC switch!).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MobileControlsHUDController : MonoBehaviour
    {
        [Header("Roots")]
        [SerializeField] private GameObject controlsRoot;
        [SerializeField] private GameObject thiefPadRoot;
        [SerializeField] private GameObject ownerPadRoot;
        [SerializeField] private GameObject previewBannerRoot;
        [SerializeField] private TMP_Text previewBannerText;

        [Header("Thief Context-Specific Buttons")]
        [SerializeField] private GameObject thiefOfflineBushButton;
        [SerializeField] private GameObject thiefOnlineRescueButton;
        [SerializeField] private GameObject thiefOnlineDropButton;
        [SerializeField] private TMP_Text thiefInteractLabel;

        [Header("Owner Skill Buttons (Auto-mirrored from OwnerHUD)")]
        [SerializeField] private MobileActionButton ownerTrapButton;
        [SerializeField] private MobileActionButton ownerDogButton;
        [SerializeField] private MobileActionButton ownerSlipperButton;

        [Header("Sync Cadence")]
        [SerializeField, Min(0.1f)] private float syncInterval = 0.2f;

        private float nextSyncTime;
        private bool mirrorsBound;
        private bool appliedCursorUnlockForMobile;
        private GameObject hiddenPcOwnerAbilityPanel;
        private OfflineCampaignManager cachedOfflineManager;
        private bool searchedOfflineManager;
        private CanvasGroup controlsCanvasGroup;
        private RectTransform joystickBaseRect;

        public void Configure(
            GameObject root, GameObject thiefPad, GameObject ownerPad,
            GameObject previewBanner, TMP_Text previewLabel,
            MobileActionButton trapBtn, MobileActionButton dogBtn, MobileActionButton slipperBtn,
            GameObject bushBtn = null, GameObject rescueBtn = null, GameObject dropBtn = null, TMP_Text interactLbl = null)
        {
            controlsRoot = root;
            thiefPadRoot = thiefPad;
            ownerPadRoot = ownerPad;
            previewBannerRoot = previewBanner;
            previewBannerText = previewLabel;
            ownerTrapButton = trapBtn;
            ownerDogButton = dogBtn;
            ownerSlipperButton = slipperBtn;
            thiefOfflineBushButton = bushBtn;
            thiefOnlineRescueButton = rescueBtn;
            thiefOnlineDropButton = dropBtn;
            thiefInteractLabel = interactLbl;
        }

        private void Awake()
        {
            ResolveOptionalButtonRefs();
            RefreshVisibilityAndRole(force: true);
        }

        private void OnEnable()
        {
            ResolveOptionalButtonRefs();
            UIControlModeSettings.ModeChanged -= HandleControlModeChanged;
            UIControlModeSettings.ModeChanged += HandleControlModeChanged;
            UIControlModeSettings.MobileTuningChanged -= ApplyMobileErgonomics;
            UIControlModeSettings.MobileTuningChanged += ApplyMobileErgonomics;
            ApplyMobileErgonomics();
            RefreshVisibilityAndRole(force: true);
        }

        private void OnDisable()
        {
            UIControlModeSettings.ModeChanged -= HandleControlModeChanged;
            UIControlModeSettings.MobileTuningChanged -= ApplyMobileErgonomics;
            RestorePcOwnerAbilityPanel();
            ReleaseMobileCursorUnlock();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextSyncTime)
                return;

            nextSyncTime = Time.unscaledTime + syncInterval;
            RefreshVisibilityAndRole(force: false);
        }

        private void HandleControlModeChanged(UIControlPlatformMode _)
        {
            ApplyMobileErgonomics();
            RefreshVisibilityAndRole(force: true);
        }

        public void ApplyMobileErgonomics()
        {
            if (controlsRoot != null)
            {
                if (controlsCanvasGroup == null)
                    controlsCanvasGroup = controlsRoot.GetComponent<CanvasGroup>();
                if (controlsCanvasGroup == null)
                    controlsCanvasGroup = controlsRoot.AddComponent<CanvasGroup>();
                controlsCanvasGroup.alpha = UIControlModeSettings.MobileHudOpacity;
            }

            float sc = UIControlModeSettings.MobileButtonScale;
            Vector3 scaleVec = new Vector3(sc, sc, 1f);

            // Scale right-thumb action arcs around bottom-right corner (pivot 1, 0) so spacing scales proportionally without overlap!
            ApplyCornerScale(thiefPadRoot, new Vector2(1f, 0f), scaleVec);
            ApplyCornerScale(ownerPadRoot, new Vector2(1f, 0f), scaleVec);

            if (joystickBaseRect == null && controlsRoot != null)
                joystickBaseRect = controlsRoot.transform.Find("JoystickTouchArea/FloatingJoystickBase") as RectTransform;
            if (joystickBaseRect != null)
                joystickBaseRect.localScale = scaleVec;
        }

        private static void ApplyCornerScale(GameObject padRoot, Vector2 cornerPivot, Vector3 scaleVec)
        {
            if (padRoot == null) return;
            RectTransform rt = padRoot.transform as RectTransform;
            if (rt == null) return;
            if (rt.pivot != cornerPivot)
            {
                rt.pivot = cornerPivot;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
            }
            rt.localScale = scaleVec;
        }

        public void SetEditorPreview(bool enable, MobileControlRole role)
        {
            MobileVirtualInput.ForcePreviewVisible = enable;
            MobileVirtualInput.PreviewRole = role;
            if (!enable)
                MobileVirtualInput.ClearAll();
            RefreshVisibilityAndRole(force: true);
        }

        public void RefreshVisibilityAndRole(bool force)
        {
            bool preview = MobileVirtualInput.ForcePreviewVisible;
            bool userWantsMobile = UIControlModeSettings.IsMobileMode;
            bool shouldShow = preview || userWantsMobile;

            bool isOfflineMode;
            MobileControlRole role = ResolveActiveRole(preview, out isOfflineMode);
            if (!preview && role == MobileControlRole.Auto)
                shouldShow = false;

            if (controlsRoot != null && (force || controlsRoot.activeSelf != shouldShow))
                controlsRoot.SetActive(shouldShow);

            UpdateDesktopTestCursorUnlock(shouldShow && !Application.isMobilePlatform && Application.isPlaying);

            if (!shouldShow)
            {
                RestorePcOwnerAbilityPanel();
                return;
            }

            bool showOwner = role == MobileControlRole.OrchardOwner;
            bool showThief = !showOwner;

            if (thiefPadRoot != null && (force || thiefPadRoot.activeSelf != showThief))
                thiefPadRoot.SetActive(showThief);

            if (ownerPadRoot != null && (force || ownerPadRoot.activeSelf != showOwner))
                ownerPadRoot.SetActive(showOwner);

            if (showThief)
                ApplyThiefContextButtons(isOfflineMode && !preview);

            if (showOwner)
            {
                if (!mirrorsBound) TryBindOwnerCooldownMirrors();
                SetPcOwnerAbilityPanelHidden(true);
            }
            else
            {
                RestorePcOwnerAbilityPanel();
            }

            if (previewBannerRoot != null)
            {
                if (previewBannerRoot.activeSelf != preview)
                    previewBannerRoot.SetActive(preview);
                if (preview && previewBannerText != null)
                {
                    previewBannerText.text = showOwner
                        ? "MOBILE UI PREVIEW  •  CHỦ VƯỜN (FLOATING JOYSTICK)"
                        : "MOBILE UI PREVIEW  •  TRỘM XOÀI (FLOATING JOYSTICK)";
                }
            }
        }

        private void ApplyThiefContextButtons(bool offlineLayout)
        {
            if (thiefOfflineBushButton != null && thiefOfflineBushButton.activeSelf != offlineLayout)
                thiefOfflineBushButton.SetActive(offlineLayout);
            if (thiefOnlineRescueButton != null && thiefOnlineRescueButton.activeSelf == offlineLayout)
                thiefOnlineRescueButton.SetActive(!offlineLayout);
            if (thiefOnlineDropButton != null && thiefOnlineDropButton.activeSelf == offlineLayout)
                thiefOnlineDropButton.SetActive(!offlineLayout);
            if (thiefInteractLabel != null)
                thiefInteractLabel.text = offlineLayout ? "LEO CÂY" : "LEO / NHẶT";
        }

        private MobileControlRole ResolveActiveRole(bool isPreview, out bool isOfflineMode)
        {
            isOfflineMode = false;

            if (isPreview && MobileVirtualInput.PreviewRole != MobileControlRole.Auto)
                return MobileVirtualInput.PreviewRole;

            // 1. Online GameScene: follow RoleHUDVisibilityController (hides during Card Select / Result / Spectator)
            RoleHUDVisibilityController vis = RoleHUDVisibilityController.ActiveInstance;
            if (vis != null)
            {
                if (vis.ShouldShowOwnerHud) return MobileControlRole.OrchardOwner;
                if (vis.ShouldShowThiefHud) return MobileControlRole.Thief;
                return MobileControlRole.Auto;
            }

            // 2. Offline Campaign: show Thief Mobile Pad ONLY during active Playing state
            if (!searchedOfflineManager)
            {
                searchedOfflineManager = true;
                cachedOfflineManager = FindAnyObjectByType<OfflineCampaignManager>();
            }
            if (cachedOfflineManager != null)
            {
                isOfflineMode = true;
                return cachedOfflineManager.MatchState == CampaignMatchState.Playing
                    ? MobileControlRole.Thief
                    : MobileControlRole.Auto;
            }

            return isPreview ? MobileControlRole.Thief : MobileControlRole.Auto;
        }

        private void SetPcOwnerAbilityPanelHidden(bool hide)
        {
            RoleHUDVisibilityController vis = RoleHUDVisibilityController.ActiveInstance;
            if (vis == null)
                vis = FindAnyObjectByType<RoleHUDVisibilityController>(FindObjectsInactive.Include);
            if (vis == null) return;

            Transform abPanel = vis.transform.Find("OwnerHUD/AbilityPanel");
            if (abPanel == null) return;

            if (hide)
            {
                hiddenPcOwnerAbilityPanel = abPanel.gameObject;
                if (abPanel.gameObject.activeSelf)
                    abPanel.gameObject.SetActive(false);
            }
        }

        private void RestorePcOwnerAbilityPanel()
        {
            if (hiddenPcOwnerAbilityPanel != null)
            {
                if (!hiddenPcOwnerAbilityPanel.activeSelf)
                    hiddenPcOwnerAbilityPanel.SetActive(true);
                hiddenPcOwnerAbilityPanel = null;
            }
        }

        private void UpdateDesktopTestCursorUnlock(bool shouldUnlock)
        {
            if (shouldUnlock)
            {
                if (!appliedCursorUnlockForMobile)
                {
                    appliedCursorUnlockForMobile = true;
                    LocalPlayerCameraFollow.SetUICursorOverride(true);
                }
                if (Cursor.lockState != CursorLockMode.None)
                    Cursor.lockState = CursorLockMode.None;
                if (!Cursor.visible)
                    Cursor.visible = true;
            }
            else
            {
                ReleaseMobileCursorUnlock();
            }
        }

        private void ReleaseMobileCursorUnlock()
        {
            if (!appliedCursorUnlockForMobile) return;
            appliedCursorUnlockForMobile = false;
            LocalPlayerCameraFollow.SetUICursorOverride(false);
        }

        private void ResolveOptionalButtonRefs()
        {
            if (thiefPadRoot == null) return;
            Transform tp = thiefPadRoot.transform;
            if (thiefOfflineBushButton == null) thiefOfflineBushButton = tp.Find("Btn_Bush")?.gameObject;
            if (thiefOnlineRescueButton == null) thiefOnlineRescueButton = tp.Find("Btn_Rescue")?.gameObject;
            if (thiefOnlineDropButton == null) thiefOnlineDropButton = tp.Find("Btn_Drop")?.gameObject;
            if (thiefInteractLabel == null) thiefInteractLabel = tp.Find("Btn_Interact")?.GetComponentInChildren<TMP_Text>(true);
        }

        private void TryBindOwnerCooldownMirrors()
        {
            RoleHUDVisibilityController vis = RoleHUDVisibilityController.ActiveInstance;
            if (vis == null)
                vis = FindAnyObjectByType<RoleHUDVisibilityController>(FindObjectsInactive.Include);
            if (vis == null) return;

            Transform abPanel = vis.transform.Find("OwnerHUD/AbilityPanel");
            if (abPanel == null) return;

            BindSlotMirror(ownerTrapButton, abPanel.Find("Skill_01"));
            BindSlotMirror(ownerDogButton, abPanel.Find("Skill_02"));
            BindSlotMirror(ownerSlipperButton, abPanel.Find("Skill_03"));
            mirrorsBound = true;
        }

        private static void BindSlotMirror(MobileActionButton btn, Transform sourceSlot)
        {
            if (btn == null || sourceSlot == null) return;
            Image fill = sourceSlot.Find("CountDown")?.GetComponent<Image>();
            TMP_Text txt = sourceSlot.Find("Text (TMP)")?.GetComponent<TMP_Text>();
            btn.BindCooldownMirror(fill, txt);
        }
    }
}
