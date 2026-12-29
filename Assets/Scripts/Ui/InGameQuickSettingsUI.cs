using MangoHeist.UI.Mobile;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Compact In-Game Settings button & modal for Online GameScene:
    /// - Switch live between PC and Mobile UI mid-match via UIControlModeSwitcher.
    /// - Adjust Master, Music, and SFX volumes synced with OptionsMenuController & GameAudioManager.
    /// - Cooperates cleanly with LocalPlayerCameraFollow.SetUICursorOverride.
    /// Zero gameplay or Photon netcode modifications.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InGameQuickSettingsUI : MonoBehaviour
    {
        private const string PrefMasterVolume = "Mango_MasterVolume";
        private const string PrefMusicVolume = "Mango_MusicVolume";
        private const string PrefSfxVolume = "Mango_SfxVolume";

        [Header("Core References")]
        [SerializeField] private Button gearButton;
        [SerializeField] private GameObject backdropRoot;
        [SerializeField] private GameObject modalRoot;
        [SerializeField] private Button resumeButton;
        [SerializeField] private AudioMixer mainMixer;

        [Header("Audio Sliders")]
        [SerializeField] private Slider masterSlider;
        [SerializeField] private TMP_Text masterValueText;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private TMP_Text musicValueText;
        [SerializeField] private Slider sfxSlider;
        [SerializeField] private TMP_Text sfxValueText;

        private bool isOpen;

        public void Configure(
            Button gearBtn, GameObject backdrop, GameObject modal, Button resumeBtn,
            Slider masterSld, TMP_Text masterVal,
            Slider musicSld, TMP_Text musicVal,
            Slider sfxSld, TMP_Text sfxVal,
            AudioMixer mixer = null)
        {
            gearButton = gearBtn;
            backdropRoot = backdrop;
            modalRoot = modal;
            resumeButton = resumeBtn;
            masterSlider = masterSld;
            masterValueText = masterVal;
            musicSlider = musicSld;
            musicValueText = musicVal;
            sfxSlider = sfxSld;
            sfxValueText = sfxVal;
            mainMixer = mixer;
        }

        private void Awake()
        {
            SetOpen(false, immediate: true);
        }

        private void OnEnable()
        {
            if (gearButton != null)
            {
                gearButton.onClick.RemoveListener(ToggleSettings);
                gearButton.onClick.AddListener(ToggleSettings);
            }
            if (resumeButton != null)
            {
                resumeButton.onClick.RemoveListener(CloseSettings);
                resumeButton.onClick.AddListener(CloseSettings);
            }
            if (masterSlider != null)
            {
                masterSlider.onValueChanged.RemoveListener(OnMasterChanged);
                masterSlider.onValueChanged.AddListener(OnMasterChanged);
            }
            if (musicSlider != null)
            {
                musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
                musicSlider.onValueChanged.AddListener(OnMusicChanged);
            }
            if (sfxSlider != null)
            {
                sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
                sfxSlider.onValueChanged.AddListener(OnSfxChanged);
            }
        }

        private void OnDisable()
        {
            if (isOpen)
                LocalPlayerCameraFollow.SetUICursorOverride(false);
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            // F1 toggles quick in-game settings anytime; Escape closes it if currently open.
            if (kb.f1Key.wasPressedThisFrame)
                ToggleSettings();
            else if (isOpen && kb.escapeKey.wasPressedThisFrame)
                CloseSettings();
        }

        public void ToggleSettings() => SetOpen(!isOpen, immediate: false);
        public void OpenSettings() => SetOpen(true, immediate: false);
        public void CloseSettings() => SetOpen(false, immediate: false);

        private void SetOpen(bool open, bool immediate)
        {
            isOpen = open;
            if (open)
                SyncSlidersFromPrefs();

            if (backdropRoot != null)
                backdropRoot.SetActive(open);

            if (modalRoot != null)
                modalRoot.SetActive(open);

            if (!immediate)
            {
                if (open)
                {
                    LocalPlayerCameraFollow.SetUICursorOverride(true);
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    UIAudioPlayer.PlayGlobal(UISoundType.PopupOpen);
                }
                else
                {
                    // Keep cursor unlocked if Mobile Mode is currently active on PC so touch UI remains clickable!
                    if (!UIControlModeSettings.IsMobileMode)
                        LocalPlayerCameraFollow.SetUICursorOverride(false);
                    UIAudioPlayer.PlayGlobal(UISoundType.PopupClose);
                }
            }
        }

        private void SyncSlidersFromPrefs()
        {
            float m = PlayerPrefs.GetFloat(PrefMasterVolume, 0.85f);
            float mu = PlayerPrefs.GetFloat(PrefMusicVolume, 0.80f);
            float sf = PlayerPrefs.GetFloat(PrefSfxVolume, 0.85f);
            SetSlider(masterSlider, masterValueText, m);
            SetSlider(musicSlider, musicValueText, mu);
            SetSlider(sfxSlider, sfxValueText, sf);
        }

        private void OnMasterChanged(float val)
        {
            val = Mathf.Clamp01(val);
            ApplyMixer(OptionsMenuController.MixerParamMaster, val, isMaster: true);
            if (GameAudioManager.Instance != null) GameAudioManager.Instance.MasterVolume = val;
            PlayerPrefs.SetFloat(PrefMasterVolume, val);
            PlayerPrefs.Save();
            SetPct(masterValueText, val);
        }

        private void OnMusicChanged(float val)
        {
            val = Mathf.Clamp01(val);
            ApplyMixer(OptionsMenuController.MixerParamMusic, val, isMaster: false);
            if (GameAudioManager.Instance != null) GameAudioManager.Instance.MusicVolume = val;
            PlayerPrefs.SetFloat(PrefMusicVolume, val);
            PlayerPrefs.Save();
            SetPct(musicValueText, val);
        }

        private void OnSfxChanged(float val)
        {
            val = Mathf.Clamp01(val);
            ApplyMixer(OptionsMenuController.MixerParamSfx, val, isMaster: false);
            if (GameAudioManager.Instance != null)
            {
                GameAudioManager.Instance.SfxVolume = val;
                GameAudioManager.Instance.AmbienceVolume = val;
            }
            PlayerPrefs.SetFloat(PrefSfxVolume, val);
            PlayerPrefs.Save();
            SetPct(sfxValueText, val);
        }

        private void ApplyMixer(string param, float val01, bool isMaster)
        {
            float shaped = val01 * val01;
            if (mainMixer != null)
            {
                float db = shaped <= 0.0001f ? -80f : 20f * Mathf.Log10(shaped);
                mainMixer.SetFloat(param, db);
            }
            if (isMaster)
                AudioListener.volume = mainMixer != null ? (val01 <= 0.0001f ? 0f : 1f) : shaped;
        }

        private static void SetSlider(Slider sld, TMP_Text txt, float val)
        {
            if (sld != null) sld.SetValueWithoutNotify(val);
            SetPct(txt, val);
        }

        private static void SetPct(TMP_Text txt, float val)
        {
            if (txt != null) txt.text = $"{Mathf.RoundToInt(Mathf.Clamp01(val) * 100f)}%";
        }
    }
}
