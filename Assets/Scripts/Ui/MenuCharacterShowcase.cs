using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Interactive 3D Character Showcase for MenuScene's HowToPlay split-screen.
    /// - Lets players drag with Left Mouse on the right showcase half to spin the featured 3D Thief/Owner 360° with inertia.
    /// - Smoothly resets character facing when switching tabs or returning to Main Menu.
    /// - Drives the Character Nameplate + 3 animated mini stat bars below the featured character.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuCharacterShowcase : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MenuPanelController menuController;
        [SerializeField] private Transform thiefModel;
        [SerializeField] private Transform ownerModel;

        [Header("Character Nameplate UI (Right-Bottom Showcase)")]
        [SerializeField] private CanvasGroup nameplateGroup;
        [SerializeField] private TMP_Text roleTitleText;
        [SerializeField] private TMP_Text roleSubtitleText;
        [SerializeField] private TMP_Text stat1LabelText;
        [SerializeField] private TMP_Text stat2LabelText;
        [SerializeField] private TMP_Text stat3LabelText;
        [SerializeField] private Image stat1Fill;
        [SerializeField] private Image stat2Fill;
        [SerializeField] private Image stat3Fill;

        [Header("360° Turntable Feel")]
        [SerializeField] private float dragSensitivity = 0.42f;
        [SerializeField] private float inertiaDamping = 6.5f;
        [SerializeField] private float resetYawSpeed = 5.0f;
        [SerializeField, Range(0.15f, 0.45f)] private float centerZoneMinViewportX = 0.28f;
        [SerializeField, Range(0.55f, 0.85f)] private float centerZoneMaxViewportX = 0.72f;

        private float baseThiefYaw;
        private float baseOwnerYaw;
        private float thiefYawOffset;
        private float ownerYawOffset;
        private float angularVelocity;
        private bool isDragging;
        private float lastMouseX;

        private MenuViewState activeState = MenuViewState.Main;
        private float targetStat1, targetStat2, targetStat3;
        private Color targetBarColor = new Color(0.98f, 0.72f, 0.16f, 1f);
        private Coroutine nameplateFadeRoutine;

        private static readonly Color ThiefGoldColor = new Color(0.98f, 0.72f, 0.16f, 1f);
        private static readonly Color OwnerGreenColor = new Color(0.32f, 0.78f, 0.28f, 1f);

        private void Awake()
        {
            if (thiefModel != null) baseThiefYaw = thiefModel.eulerAngles.y;
            if (ownerModel != null) baseOwnerYaw = ownerModel.eulerAngles.y;

            if (nameplateGroup != null)
            {
                nameplateGroup.alpha = 0f;
                nameplateGroup.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (menuController == null)
                menuController = FindAnyObjectByType<MenuPanelController>();

            if (menuController != null)
            {
                menuController.ViewStateChanged -= HandleViewStateChanged;
                menuController.ViewStateChanged += HandleViewStateChanged;
                HandleViewStateChanged(menuController.CurrentViewState);
            }
        }

        private void OnDisable()
        {
            if (menuController != null)
                menuController.ViewStateChanged -= HandleViewStateChanged;
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (dt <= 0f) return;

            bool isThiefShowcase = activeState == MenuViewState.HowToPlayThief;
            bool isOwnerShowcase = activeState == MenuViewState.HowToPlayOwner;
            bool inShowcase = isThiefShowcase || isOwnerShowcase;

            // 1. Handle Left-Mouse 360° turntable drag in the centered 3D character showcase corridor
            Mouse mouse = Mouse.current;
            if (inShowcase && mouse != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 pos = mouse.position.ReadValue();
                float vpX = pos.x / Screen.width;
                float vpY = pos.y / Screen.height;
                if (mouse.leftButton.wasPressedThisFrame &&
                    vpX >= centerZoneMinViewportX && vpX <= centerZoneMaxViewportX &&
                    vpY >= 0.14f && vpY <= 0.84f)
                {
                    isDragging = true;
                    lastMouseX = pos.x;
                    angularVelocity = 0f;
                }
                else if (isDragging && mouse.leftButton.isPressed)
                {
                    float dx = pos.x - lastMouseX;
                    lastMouseX = pos.x;
                    float deltaYaw = -dx * dragSensitivity;
                    if (isThiefShowcase) thiefYawOffset += deltaYaw;
                    else ownerYawOffset += deltaYaw;
                    angularVelocity = deltaYaw / Mathf.Max(0.004f, dt);
                }
                else if (isDragging)
                {
                    isDragging = false;
                }
            }
            else
            {
                isDragging = false;
            }

            // 2. Apply smooth spin inertia or gently return to hero facing when not showcased
            if (!isDragging && Mathf.Abs(angularVelocity) > 0.1f && inShowcase)
            {
                float step = angularVelocity * dt;
                if (isThiefShowcase) thiefYawOffset += step;
                else ownerYawOffset += step;
                angularVelocity = Mathf.Lerp(angularVelocity, 0f, 1f - Mathf.Exp(-inertiaDamping * dt));
            }

            float kReset = 1f - Mathf.Exp(-resetYawSpeed * dt);
            if (!isThiefShowcase)
                thiefYawOffset = Mathf.LerpAngle(thiefYawOffset, 0f, kReset);
            if (!isOwnerShowcase)
                ownerYawOffset = Mathf.LerpAngle(ownerYawOffset, 0f, kReset);

            // Subtle friendly turn toward left card when featured (if untouched)
            if (thiefModel != null)
            {
                Vector3 e = thiefModel.eulerAngles;
                thiefModel.eulerAngles = new Vector3(e.x, baseThiefYaw + thiefYawOffset, e.z);
            }
            if (ownerModel != null)
            {
                Vector3 e = ownerModel.eulerAngles;
                ownerModel.eulerAngles = new Vector3(e.x, baseOwnerYaw + ownerYawOffset, e.z);
            }

            // 3. Smoothly animate stat bars on the Character Nameplate
            if (inShowcase)
            {
                float barK = 1f - Mathf.Exp(-8.5f * dt);
                AnimateBar(stat1Fill, targetStat1, targetBarColor, barK);
                AnimateBar(stat2Fill, targetStat2, targetBarColor, barK);
                AnimateBar(stat3Fill, targetStat3, targetBarColor, barK);
            }
        }

        private void HandleViewStateChanged(MenuViewState next)
        {
            activeState = next;
            isDragging = false;
            angularVelocity = 0f;

            if (next == MenuViewState.HowToPlayThief)
            {
                thiefYawOffset = 0f;
                if (thiefModel != null) thiefModel.gameObject.SetActive(true);
                if (ownerModel != null) ownerModel.gameObject.SetActive(false);
                ApplyNameplateData(
                    "TRỘM XOÀI",
                    "Nhanh nhẹn  •  Leo cây  •  Núp bụi",
                    "TỐC ĐỘ", 0.90f,
                    "ẨN NẤP", 0.95f,
                    "SỨC MẠNH", 0.45f,
                    ThiefGoldColor);
                FadeNameplate(true);
            }
            else if (next == MenuViewState.HowToPlayOwner)
            {
                ownerYawOffset = 0f;
                if (thiefModel != null) thiefModel.gameObject.SetActive(false);
                if (ownerModel != null) ownerModel.gameObject.SetActive(true);
                ApplyNameplateData(
                    "CHỦ VƯỜN",
                    "Tuần tra  •  Ném dép  •  Đặt bẫy",
                    "TỐC ĐỘ", 0.68f,
                    "CẢNH GIÁC", 0.88f,
                    "SỨC MẠNH", 0.95f,
                    OwnerGreenColor);
                FadeNameplate(true);
            }
            else
            {
                if (thiefModel != null) thiefModel.gameObject.SetActive(true);
                if (ownerModel != null) ownerModel.gameObject.SetActive(true);
                FadeNameplate(false);
            }
        }

        private void ApplyNameplateData(
            string title, string subtitle,
            string l1, float v1,
            string l2, float v2,
            string l3, float v3,
            Color barColor)
        {
            if (roleTitleText != null)
            {
                roleTitleText.text = $"<b>{title}</b>";
                roleTitleText.color = barColor;
            }
            if (roleSubtitleText != null) roleSubtitleText.text = subtitle;
            if (stat1LabelText != null) stat1LabelText.text = l1;
            if (stat2LabelText != null) stat2LabelText.text = l2;
            if (stat3LabelText != null) stat3LabelText.text = l3;

            targetStat1 = v1;
            targetStat2 = v2;
            targetStat3 = v3;
            targetBarColor = barColor;

            // Kick bars slightly from 0.15 so switching tabs produces a juicy fill-up sweep!
            if (stat1Fill != null) stat1Fill.fillAmount = Mathf.Min(stat1Fill.fillAmount, 0.18f);
            if (stat2Fill != null) stat2Fill.fillAmount = Mathf.Min(stat2Fill.fillAmount, 0.18f);
            if (stat3Fill != null) stat3Fill.fillAmount = Mathf.Min(stat3Fill.fillAmount, 0.18f);
        }

        private void FadeNameplate(bool show)
        {
            if (nameplateGroup == null) return;
            if (nameplateFadeRoutine != null) StopCoroutine(nameplateFadeRoutine);
            if (!isActiveAndEnabled)
            {
                nameplateGroup.gameObject.SetActive(show);
                nameplateGroup.alpha = show ? 1f : 0f;
                return;
            }
            nameplateFadeRoutine = StartCoroutine(FadeNameplateRoutine(show));
        }

        private IEnumerator FadeNameplateRoutine(bool show)
        {
            if (show) nameplateGroup.gameObject.SetActive(true);
            float start = nameplateGroup.alpha;
            float end = show ? 1f : 0f;
            float dur = show ? 0.26f : 0.14f;
            float elapsed = 0f;
            while (elapsed < dur)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / dur);
                nameplateGroup.alpha = Mathf.Lerp(start, end, t * t * (3f - 2f * t));
                yield return null;
            }
            nameplateGroup.alpha = end;
            if (!show) nameplateGroup.gameObject.SetActive(false);
            nameplateFadeRoutine = null;
        }

        private static void AnimateBar(Image fill, float target, Color col, float k)
        {
            if (fill == null) return;
            fill.fillAmount = Mathf.Lerp(fill.fillAmount, target, k);
            fill.color = Color.Lerp(fill.color, col, k);
        }
    }
}
