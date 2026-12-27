using MangoHeist.UI.Mobile;
using UnityEngine;

namespace MangoHeist.UI
{
    /// <summary>
    /// Branded Wood &amp; Golden Mango PC Cursor Manager (DontDestroyOnLoad).
    /// Automatically initializes on startup, swaps between Default and Glowing Hover cursor
    /// whenever hovering interactive buttons (UIButtonJuice), and stays out of the way on Mobile.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UICustomCursorManager : MonoBehaviour
    {
        private static readonly Vector2 CursorHotspot = new Vector2(6f, 6f);

        private static UICustomCursorManager instance;
        private static Texture2D defaultCursorTex;
        private static Texture2D hoverCursorTex;
        private static int hoverRefCount;
        private static bool isHoverApplied;
        private static bool initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            instance = null;
            defaultCursorTex = null;
            hoverCursorTex = null;
            hoverRefCount = 0;
            isHoverApplied = false;
            initialized = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Application.isMobilePlatform) return;
            EnsureInstance();
        }

        public static void NotifyHoverEnter()
        {
            if (Application.isMobilePlatform) return;
            EnsureInstance();
            hoverRefCount = Mathf.Max(0, hoverRefCount) + 1;
            ApplyCursorState();
        }

        public static void NotifyHoverExit()
        {
            if (Application.isMobilePlatform) return;
            hoverRefCount = Mathf.Max(0, hoverRefCount - 1);
            ApplyCursorState();
        }

        public static void ResetHoverCount()
        {
            hoverRefCount = 0;
            ApplyCursorState();
        }

        private static void EnsureInstance()
        {
            if (initialized && instance != null) return;
            initialized = true;

            defaultCursorTex = Resources.Load<Texture2D>("UI_Wood/UI_Cursor_Default");
            hoverCursorTex = Resources.Load<Texture2D>("UI_Wood/UI_Cursor_Hover");

            if (instance == null)
            {
                GameObject go = new GameObject("[UICustomCursorManager]");
                instance = go.AddComponent<UICustomCursorManager>();
                DontDestroyOnLoad(go);
            }

            ApplyCursorState(force: true);
        }

        private void OnEnable()
        {
            UIControlModeSettings.ModeChanged -= HandleModeChanged;
            UIControlModeSettings.ModeChanged += HandleModeChanged;
        }

        private void OnDisable()
        {
            UIControlModeSettings.ModeChanged -= HandleModeChanged;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                hoverRefCount = 0;
                ApplyCursorState(force: true);
            }
        }

        private static void HandleModeChanged(UIControlPlatformMode _)
        {
            hoverRefCount = 0;
            ApplyCursorState(force: true);
        }

        private static void ApplyCursorState(bool force = false)
        {
            if (defaultCursorTex == null) return;

            bool wantHover = hoverRefCount > 0 && Cursor.visible && Cursor.lockState == CursorLockMode.None;
            if (!force && wantHover == isHoverApplied)
                return;

            isHoverApplied = wantHover;
            Texture2D target = wantHover && hoverCursorTex != null ? hoverCursorTex : defaultCursorTex;
            if (target != null && target.isReadable)
                Cursor.SetCursor(target, CursorHotspot, CursorMode.Auto);
        }
    }
}
