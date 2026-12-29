using MangoHeist.UI.Mobile;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Event-driven Options controller using logarithmic decibel scaling on an AudioMixer
    /// (Master, Music, SFX, UI buses) plus Quality & Fullscreen persistence.
    /// Zero Update() polling.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class OptionsMenuController : MonoBehaviour
    {
        private const string PrefMasterVolume = "Mango_MasterVolume";
        private const string PrefMusicVolume = "Mango_MusicVolume";
        private const string PrefSfxVolume = "Mango_SfxVolume";
        private const string PrefUiVolume = "Mango_UiVolume";
        private const string PrefQuality = "Mango_QualityLevel";
        private const string PrefFullscreen = "Mango_Fullscreen";

        public const string MixerParamMaster = "MasterVolume";
        public const string MixerParamMusic = "MusicVolume";
        public const string MixerParamSfx = "SFXVolume";
        public const string MixerParamUi = "UIVolume";

        [Header("Audio Mixer")]
        [SerializeField] private AudioMixer mainMixer;

        [Header("Master Volume (Required)")]
        [FormerlySerializedAs("volumeSlider")]
        public Slider volumeSlider;
        [FormerlySerializedAs("volumeValueText")]
        public TMP_Text volumeValueText;

        [Header("Category Volumes (Optional)")]
        public Slider musicSlider;
        public TMP_Text musicValueText;
        public Slider sfxSlider;
        public TMP_Text sfxValueText;
        public Slider uiSlider;
        public TMP_Text uiValueText;

        [Header("Display Controls")]
        public TMP_Dropdown qualityDropdown;
        public Toggle fullscreenToggle;

        private void Start()
        {
            // Apply saved mixer volumes immediately on startup even if the Options panel is hidden.
            ApplySavedAudioOnly();
        }

        private void OnEnable()
        {
            LoadSettings();
            RegisterListeners();
        }

        private void OnDisable()
        {
            UnregisterListeners();
        }

        public void ApplySavedAudioOnly()
        {
            float master = PlayerPrefs.GetFloat(PrefMasterVolume, 0.85f);
            float music = PlayerPrefs.GetFloat(PrefMusicVolume, 0.80f);
            float sfx = PlayerPrefs.GetFloat(PrefSfxVolume, 0.85f);
            float ui = PlayerPrefs.GetFloat(PrefUiVolume, 0.90f);

            ApplyBusVolume(MixerParamMaster, master, isMaster: true);
            ApplyBusVolume(MixerParamMusic, music, isMaster: false);
            ApplyBusVolume(MixerParamSfx, sfx, isMaster: false);
            ApplyBusVolume(MixerParamUi, ui, isMaster: false);
            SyncGlobalGameAudio(master, music, sfx);
        }

        private void LoadSettings()
        {
            float master = PlayerPrefs.GetFloat(PrefMasterVolume, 0.85f);
            float music = PlayerPrefs.GetFloat(PrefMusicVolume, 0.80f);
            float sfx = PlayerPrefs.GetFloat(PrefSfxVolume, 0.85f);
            float ui = PlayerPrefs.GetFloat(PrefUiVolume, 0.90f);

            ApplyBusVolume(MixerParamMaster, master, isMaster: true);
            ApplyBusVolume(MixerParamMusic, music, isMaster: false);
            ApplyBusVolume(MixerParamSfx, sfx, isMaster: false);
            ApplyBusVolume(MixerParamUi, ui, isMaster: false);
            SyncGlobalGameAudio(master, music, sfx);

            SyncSlider(volumeSlider, volumeValueText, master);
            SyncSlider(musicSlider, musicValueText, music);
            SyncSlider(sfxSlider, sfxValueText, sfx);
            SyncSlider(uiSlider, uiValueText, ui);

            int maxQuality = Mathf.Max(0, QualitySettings.names.Length - 1);
            int defaultQuality = Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, maxQuality);
            int savedQuality = Mathf.Clamp(PlayerPrefs.GetInt(PrefQuality, defaultQuality), 0, maxQuality);

            if (QualitySettings.GetQualityLevel() != savedQuality)
                QualitySettings.SetQualityLevel(savedQuality);

            if (qualityDropdown != null)
                qualityDropdown.SetValueWithoutNotify(savedQuality);

            bool fs = PlayerPrefs.GetInt(PrefFullscreen, Screen.fullScreen ? 1 : 0) == 1;
            Screen.fullScreen = fs;
            if (fullscreenToggle != null)
                fullscreenToggle.SetIsOnWithoutNotify(fs);
        }

        private void RegisterListeners()
        {
            if (volumeSlider != null) volumeSlider.onValueChanged.AddListener(OnMasterChanged);
            if (musicSlider != null) musicSlider.onValueChanged.AddListener(OnMusicChanged);
            if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(OnSfxChanged);
            if (uiSlider != null) uiSlider.onValueChanged.AddListener(OnUiChanged);
            if (qualityDropdown != null) qualityDropdown.onValueChanged.AddListener(OnQualityChanged);
            if (fullscreenToggle != null) fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);
        }

        private void UnregisterListeners()
        {
            if (volumeSlider != null) volumeSlider.onValueChanged.RemoveListener(OnMasterChanged);
            if (musicSlider != null) musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
            if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
            if (uiSlider != null) uiSlider.onValueChanged.RemoveListener(OnUiChanged);
            if (qualityDropdown != null) qualityDropdown.onValueChanged.RemoveListener(OnQualityChanged);
            if (fullscreenToggle != null) fullscreenToggle.onValueChanged.RemoveListener(OnFullscreenChanged);
        }

        private void OnMasterChanged(float val)
        {
            val = Mathf.Clamp01(val);
            ApplyBusVolume(MixerParamMaster, val, isMaster: true);
            if (GameAudioManager.Instance != null)
                GameAudioManager.Instance.MasterVolume = val;
            PlayerPrefs.SetFloat(PrefMasterVolume, val);
            PlayerPrefs.Save();
            UpdatePercentText(volumeValueText, val);
        }

        private void OnMusicChanged(float val)
        {
            val = Mathf.Clamp01(val);
            ApplyBusVolume(MixerParamMusic, val, isMaster: false);
            if (GameAudioManager.Instance != null)
                GameAudioManager.Instance.MusicVolume = val;
            PlayerPrefs.SetFloat(PrefMusicVolume, val);
            PlayerPrefs.Save();
            UpdatePercentText(musicValueText, val);
        }

        private void OnSfxChanged(float val)
        {
            val = Mathf.Clamp01(val);
            ApplyBusVolume(MixerParamSfx, val, isMaster: false);
            if (GameAudioManager.Instance != null)
            {
                GameAudioManager.Instance.SfxVolume = val;
                GameAudioManager.Instance.AmbienceVolume = val;
            }
            PlayerPrefs.SetFloat(PrefSfxVolume, val);
            PlayerPrefs.Save();
            UpdatePercentText(sfxValueText, val);
        }

        private void OnUiChanged(float val)
        {
            val = Mathf.Clamp01(val);
            ApplyBusVolume(MixerParamUi, val, isMaster: false);
            PlayerPrefs.SetFloat(PrefUiVolume, val);
            PlayerPrefs.Save();
            UpdatePercentText(uiValueText, val);
        }

        private void OnQualityChanged(int index)
        {
            QualitySettings.SetQualityLevel(index);
            PlayerPrefs.SetInt(PrefQuality, index);
            PlayerPrefs.Save();
            UIAudioPlayer.PlayGlobal(UISoundType.Click);
        }

        private void OnFullscreenChanged(bool isFull)
        {
            Screen.fullScreen = isFull;
            PlayerPrefs.SetInt(PrefFullscreen, isFull ? 1 : 0);
            PlayerPrefs.Save();
            UIAudioPlayer.PlayGlobal(UISoundType.Click);
        }

        public void ResetToDefaults()
        {
            OnMasterChanged(0.85f);
            OnMusicChanged(0.80f);
            OnSfxChanged(0.85f);
            OnUiChanged(0.90f);
            SyncSlider(volumeSlider, volumeValueText, 0.85f);
            SyncSlider(musicSlider, musicValueText, 0.80f);
            SyncSlider(sfxSlider, sfxValueText, 0.85f);
            SyncSlider(uiSlider, uiValueText, 0.90f);

            int maxQuality = Mathf.Max(0, QualitySettings.names.Length - 1);
            int targetQuality = maxQuality;
            OnQualityChanged(targetQuality);
            if (qualityDropdown != null) qualityDropdown.SetValueWithoutNotify(targetQuality);

            OnFullscreenChanged(true);
            if (fullscreenToggle != null) fullscreenToggle.SetIsOnWithoutNotify(true);
            UIControlModeSettings.ResetToPlatformDefault();
            UIAudioPlayer.PlayGlobal(UISoundType.Confirm);
        }

        /// <summary>
        /// Converts a 0..1 slider value to decibels using a perceptual squared taper
        /// (gain^2 -> 20 * log10, -80 dB floor) per audio-design best practices.
        /// </summary>
        private void ApplyBusVolume(string mixerParam, float slider01, bool isMaster)
        {
            float clamped = Mathf.Clamp01(slider01);
            float shaped = clamped * clamped;

            if (mainMixer != null)
            {
                float db = shaped <= 0.0001f ? -80f : 20f * Mathf.Log10(shaped);
                mainMixer.SetFloat(mixerParam, db);
            }

            if (isMaster)
            {
                // Fallback & global mute guarantee when mixer is absent or slider hits 0.
                AudioListener.volume = mainMixer != null ? (clamped <= 0.0001f ? 0f : 1f) : shaped;
            }
        }

        private static void SyncGlobalGameAudio(float master, float music, float sfx)
        {
            GameAudioManager mgr = GameAudioManager.Instance;
            if (mgr == null) return;
            mgr.MasterVolume = Mathf.Clamp01(master);
            mgr.MusicVolume = Mathf.Clamp01(music);
            mgr.SfxVolume = Mathf.Clamp01(sfx);
            mgr.AmbienceVolume = Mathf.Clamp01(sfx);
        }

        private static void SyncSlider(Slider slider, TMP_Text label, float value)
        {
            if (slider != null)
                slider.SetValueWithoutNotify(value);
            UpdatePercentText(label, value);
        }

        private static void UpdatePercentText(TMP_Text label, float value)
        {
            if (label != null)
                label.text = $"{Mathf.RoundToInt(Mathf.Clamp01(value) * 100f)}%";
        }
    }
}
