using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MangoHeist.UI
{
    /// <summary>
    /// Điều khiển bảng Cài đặt hệ thống (Âm lượng, Đồ họa, Toàn màn hình) chuẩn Audio-Design và Game-UI-UX.
    /// </summary>
    public class OptionsMenuController : MonoBehaviour
    {
        [Header("Audio Sliders")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private TMP_Text masterVolumeText;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private TMP_Text musicVolumeText;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private TMP_Text sfxVolumeText;

        [Header("Display Settings")]
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private TMP_Dropdown qualityDropdown;

        private const string PREF_MASTER = "Audio_MasterVolume";
        private const string PREF_MUSIC = "Audio_MusicVolume";
        private const string PREF_SFX = "Audio_SFXVolume";
        private const string PREF_FULLSCREEN = "Display_Fullscreen";
        private const string PREF_QUALITY = "Display_Quality";

        private void Start()
        {
            LoadSettings();
            RegisterListeners();
        }

        private void LoadSettings()
        {
            // Master Volume (0.0 to 1.0)
            float master = PlayerPrefs.GetFloat(PREF_MASTER, 1f);
            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.value = master;
                UpdateVolumeLabel(masterVolumeText, master);
            }
            AudioListener.volume = master;

            // Music Volume
            float music = PlayerPrefs.GetFloat(PREF_MUSIC, 0.8f);
            if (musicVolumeSlider != null)
            {
                musicVolumeSlider.value = music;
                UpdateVolumeLabel(musicVolumeText, music);
            }

            // SFX Volume
            float sfx = PlayerPrefs.GetFloat(PREF_SFX, 1f);
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.value = sfx;
                UpdateVolumeLabel(sfxVolumeText, sfx);
            }

            // Fullscreen
            bool isFull = PlayerPrefs.GetInt(PREF_FULLSCREEN, Screen.fullScreen ? 1 : 0) == 1;
            if (fullscreenToggle != null)
            {
                fullscreenToggle.isOn = isFull;
            }
            Screen.fullScreen = isFull;

            // Quality
            int quality = PlayerPrefs.GetInt(PREF_QUALITY, QualitySettings.GetQualityLevel());
            if (qualityDropdown != null)
            {
                qualityDropdown.value = Mathf.Clamp(quality, 0, QualitySettings.names.Length - 1);
            }
        }

        private void RegisterListeners()
        {
            if (masterVolumeSlider != null)
                masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);

            if (musicVolumeSlider != null)
                musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);

            if (sfxVolumeSlider != null)
                sfxVolumeSlider.onValueChanged.AddListener(OnSfxVolumeChanged);

            if (fullscreenToggle != null)
                fullscreenToggle.onValueChanged.AddListener(OnFullscreenChanged);

            if (qualityDropdown != null)
                qualityDropdown.onValueChanged.AddListener(OnQualityChanged);
        }

        private void OnMasterVolumeChanged(float value)
        {
            AudioListener.volume = value;
            PlayerPrefs.SetFloat(PREF_MASTER, value);
            UpdateVolumeLabel(masterVolumeText, value);
        }

        private void OnMusicVolumeChanged(float value)
        {
            PlayerPrefs.SetFloat(PREF_MUSIC, value);
            UpdateVolumeLabel(musicVolumeText, value);
        }

        private void OnSfxVolumeChanged(float value)
        {
            PlayerPrefs.SetFloat(PREF_SFX, value);
            UpdateVolumeLabel(sfxVolumeText, value);
        }

        private void OnFullscreenChanged(bool isFull)
        {
            Screen.fullScreen = isFull;
            PlayerPrefs.SetInt(PREF_FULLSCREEN, isFull ? 1 : 0);
        }

        private void OnQualityChanged(int index)
        {
            QualitySettings.SetQualityLevel(index, true);
            PlayerPrefs.SetInt(PREF_QUALITY, index);
        }

        private void UpdateVolumeLabel(TMP_Text label, float val)
        {
            if (label != null)
                label.text = $"{Mathf.RoundToInt(val * 100)}%";
        }

        public void SaveAndClose()
        {
            PlayerPrefs.Save();
        }
    }
}
