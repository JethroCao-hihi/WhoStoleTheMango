using System;
using UnityEngine;

namespace MangoHeist.UI.Mobile
{
    public enum UIControlPlatformMode
    {
        PC = 0,
        Mobile = 1
    }

    public enum MobileJoystickMode
    {
        Fixed = 0,
        Floating = 1
    }

    /// <summary>
    /// Persistent player preferences for PC <-> Mobile control switching and Mobile ergonomics:
    /// 1) Platform Mode: PC (Keyboard + Mouse) <-> Mobile (Touch UI)
    /// 2) Mobile Joystick behavior: Fixed (Cố định) <-> Floating (Linh hoạt)
    /// 3) Mobile Touch Look Sensitivity (0.5..2.0), Button Scale (0.8..1.25), and HUD Opacity (0.4..1.0).
    /// Automatically clears virtual inputs &amp; preview overrides on mode switch so zero stale state leaks.
    /// </summary>
    public static class UIControlModeSettings
    {
        private const string PrefControlMode = "Mango_ControlPlatformMode";
        private const string PrefJoystickMode = "Mango_MobileJoystickMode";
        private const string PrefLookSensitivity = "Mango_MobileLookSensitivity";
        private const string PrefButtonScale = "Mango_MobileButtonScale";
        private const string PrefHudOpacity = "Mango_MobileHudOpacity";

        private static bool initialized;
        private static UIControlPlatformMode currentMode;
        private static MobileJoystickMode currentJoystickMode;
        private static float lookSensitivity = 1f;
        private static float buttonScale = 1f;
        private static float hudOpacity = 0.95f;

        public static event Action<UIControlPlatformMode> ModeChanged;
        public static event Action<MobileJoystickMode> JoystickModeChanged;
        public static event Action MobileTuningChanged;

        public static UIControlPlatformMode CurrentMode
        {
            get { EnsureInitialized(); return currentMode; }
        }

        public static MobileJoystickMode JoystickMode
        {
            get { EnsureInitialized(); return currentJoystickMode; }
        }

        public static float MobileLookSensitivity
        {
            get { EnsureInitialized(); return lookSensitivity; }
        }

        public static float MobileButtonScale
        {
            get { EnsureInitialized(); return buttonScale; }
        }

        public static float MobileHudOpacity
        {
            get { EnsureInitialized(); return hudOpacity; }
        }

        public static bool IsMobileMode => CurrentMode == UIControlPlatformMode.Mobile;
        public static bool IsFixedJoystick => JoystickMode == MobileJoystickMode.Fixed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            initialized = false;
            ModeChanged = null;
            JoystickModeChanged = null;
            MobileTuningChanged = null;
        }

        public static void SetMode(UIControlPlatformMode mode)
        {
            EnsureInitialized();

            bool previewWasOn = MobileVirtualInput.ForcePreviewVisible;
            MobileVirtualInput.ForcePreviewVisible = false;
            MobileVirtualInput.PreviewRole = MobileControlRole.Auto;
            MobileVirtualInput.ClearAll();

            if (currentMode == mode && PlayerPrefs.HasKey(PrefControlMode) && !previewWasOn)
                return;

            currentMode = mode;
            PlayerPrefs.SetInt(PrefControlMode, (int)mode);
            PlayerPrefs.Save();
            ModeChanged?.Invoke(currentMode);
        }

        public static void SetJoystickMode(MobileJoystickMode mode)
        {
            EnsureInitialized();
            MobileVirtualInput.ClearAll();

            if (currentJoystickMode == mode && PlayerPrefs.HasKey(PrefJoystickMode))
                return;

            currentJoystickMode = mode;
            PlayerPrefs.SetInt(PrefJoystickMode, (int)mode);
            PlayerPrefs.Save();
            JoystickModeChanged?.Invoke(currentJoystickMode);
        }

        public static void SetMobileLookSensitivity(float value)
        {
            EnsureInitialized();
            float clamped = Mathf.Clamp(value, 0.5f, 2.0f);
            if (Mathf.Approximately(lookSensitivity, clamped) && PlayerPrefs.HasKey(PrefLookSensitivity))
                return;

            lookSensitivity = clamped;
            PlayerPrefs.SetFloat(PrefLookSensitivity, lookSensitivity);
            PlayerPrefs.Save();
            MobileTuningChanged?.Invoke();
        }

        public static void SetMobileButtonScale(float value)
        {
            EnsureInitialized();
            float clamped = Mathf.Clamp(value, 0.8f, 1.25f);
            if (Mathf.Approximately(buttonScale, clamped) && PlayerPrefs.HasKey(PrefButtonScale))
                return;

            buttonScale = clamped;
            PlayerPrefs.SetFloat(PrefButtonScale, buttonScale);
            PlayerPrefs.Save();
            MobileTuningChanged?.Invoke();
        }

        public static void SetMobileHudOpacity(float value)
        {
            EnsureInitialized();
            float clamped = Mathf.Clamp(value, 0.4f, 1.0f);
            if (Mathf.Approximately(hudOpacity, clamped) && PlayerPrefs.HasKey(PrefHudOpacity))
                return;

            hudOpacity = clamped;
            PlayerPrefs.SetFloat(PrefHudOpacity, hudOpacity);
            PlayerPrefs.Save();
            MobileTuningChanged?.Invoke();
        }

        public static void ToggleMode()
        {
            SetMode(IsMobileMode ? UIControlPlatformMode.PC : UIControlPlatformMode.Mobile);
        }

        public static void ResetToPlatformDefault()
        {
            UIControlPlatformMode def = Application.isMobilePlatform
                ? UIControlPlatformMode.Mobile
                : UIControlPlatformMode.PC;
            SetMode(def);
            SetJoystickMode(MobileJoystickMode.Fixed);
            SetMobileLookSensitivity(1.0f);
            SetMobileButtonScale(1.0f);
            SetMobileHudOpacity(0.95f);
        }

        private static void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;

            int defaultVal = Application.isMobilePlatform ? (int)UIControlPlatformMode.Mobile : (int)UIControlPlatformMode.PC;
            int saved = PlayerPrefs.GetInt(PrefControlMode, defaultVal);
            currentMode = saved == (int)UIControlPlatformMode.Mobile
                ? UIControlPlatformMode.Mobile
                : UIControlPlatformMode.PC;

            int savedJoy = PlayerPrefs.GetInt(PrefJoystickMode, (int)MobileJoystickMode.Fixed);
            currentJoystickMode = savedJoy == (int)MobileJoystickMode.Floating
                ? MobileJoystickMode.Floating
                : MobileJoystickMode.Fixed;

            lookSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(PrefLookSensitivity, 1.0f), 0.5f, 2.0f);
            buttonScale = Mathf.Clamp(PlayerPrefs.GetFloat(PrefButtonScale, 1.0f), 0.8f, 1.25f);
            hudOpacity = Mathf.Clamp(PlayerPrefs.GetFloat(PrefHudOpacity, 0.95f), 0.4f, 1.0f);
        }
    }
}
