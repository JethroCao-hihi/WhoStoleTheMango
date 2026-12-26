using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace MangoHeist.UI
{
    /// <summary>
    /// Adds tactile golden Focus Glow + subtle scale lift to TMP_InputFields,
    /// plus an optional Show/Hide Password eye button toggle.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TMP_InputField))]
    public sealed class UIInputFieldPolish : MonoBehaviour
    {
        [Header("Focus Glow Feel")]
        [SerializeField] private Color focusOutlineColor = new Color(1f, 0.80f, 0.22f, 0.95f);
        [SerializeField] private Color focusedBgTint = new Color(1f, 0.99f, 0.94f, 1f);
        [SerializeField] private float focusScale = 1.018f;
        [SerializeField] private float smoothSpeed = 14f;

        [Header("Optional Password Visibility Toggle")]
        [SerializeField] private Button passwordToggleButton;
        [SerializeField] private Image passwordToggleIcon;
        [SerializeField] private Sprite eyeOpenSprite;
        [SerializeField] private Sprite eyeClosedSprite;

        private TMP_InputField inputField;
        private Image bgImage;
        private Outline focusOutline;
        private Color baseBgColor = Color.white;
        private Vector3 baseScale = Vector3.one;
        private bool isFocused;
        private bool passwordVisible;
        private bool cached;

        private void Awake()
        {
            inputField = GetComponent<TMP_InputField>();
            bgImage = GetComponent<Image>();
            if (bgImage != null) baseBgColor = bgImage.color;
            baseScale = transform.localScale;
            if (baseScale.sqrMagnitude < 0.001f) baseScale = Vector3.one;

            focusOutline = GetComponent<Outline>();
            if (focusOutline == null)
            {
                focusOutline = gameObject.AddComponent<Outline>();
                focusOutline.effectDistance = new Vector2(3.5f, -3.5f);
            }
            focusOutline.effectColor = new Color(focusOutlineColor.r, focusOutlineColor.g, focusOutlineColor.b, 0f);
            cached = true;
        }

        private void OnEnable()
        {
            if (inputField != null)
            {
                inputField.onSelect.AddListener(HandleSelect);
                inputField.onDeselect.AddListener(HandleDeselect);
            }
            if (passwordToggleButton != null)
            {
                passwordToggleButton.onClick.RemoveListener(TogglePasswordVisibility);
                passwordToggleButton.onClick.AddListener(TogglePasswordVisibility);
                UpdateEyeIcon();
            }
        }

        private void OnDisable()
        {
            if (inputField != null)
            {
                inputField.onSelect.RemoveListener(HandleSelect);
                inputField.onDeselect.RemoveListener(HandleDeselect);
            }
            if (passwordToggleButton != null)
                passwordToggleButton.onClick.RemoveListener(TogglePasswordVisibility);

            isFocused = false;
            if (cached)
            {
                transform.localScale = baseScale;
                if (bgImage != null) bgImage.color = baseBgColor;
                if (focusOutline != null) focusOutline.effectColor = new Color(focusOutlineColor.r, focusOutlineColor.g, focusOutlineColor.b, 0f);
            }
        }

        private void Update()
        {
            if (!cached) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (dt <= 0f) return;

            float k = 1f - Mathf.Exp(-smoothSpeed * dt);
            Vector3 targetScale = isFocused ? baseScale * focusScale : baseScale;
            transform.localScale = Vector3.Lerp(transform.localScale, targetScale, k);

            if (focusOutline != null)
            {
                Color targetOut = new Color(focusOutlineColor.r, focusOutlineColor.g, focusOutlineColor.b, isFocused ? focusOutlineColor.a : 0f);
                focusOutline.effectColor = Color.Lerp(focusOutline.effectColor, targetOut, k);
            }

            if (bgImage != null)
            {
                Color targetBg = isFocused ? focusedBgTint : baseBgColor;
                bgImage.color = Color.Lerp(bgImage.color, targetBg, k);
            }
        }

        private void HandleSelect(string _)
        {
            isFocused = true;
            UIAudioPlayer.PlayGlobal(UISoundType.Hover);
        }

        private void HandleDeselect(string _)
        {
            isFocused = false;
        }

        public void TogglePasswordVisibility()
        {
            if (inputField == null) return;
            passwordVisible = !passwordVisible;
            inputField.contentType = passwordVisible
                ? TMP_InputField.ContentType.Standard
                : TMP_InputField.ContentType.Password;
            inputField.ForceLabelUpdate();
            UpdateEyeIcon();
            UIAudioPlayer.PlayGlobal(UISoundType.Click);
        }

        private void UpdateEyeIcon()
        {
            if (passwordToggleIcon == null) return;
            if (passwordVisible && eyeOpenSprite != null)
                passwordToggleIcon.sprite = eyeOpenSprite;
            else if (!passwordVisible && eyeClosedSprite != null)
                passwordToggleIcon.sprite = eyeClosedSprite;
        }
    }
}
