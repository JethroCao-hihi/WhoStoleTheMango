using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MangoHeist.UI
{
    /// <summary>
    /// Interactive 3D Menu Camera Director for MenuScene.
    /// - Smoothly glides between cinematic orchard camera angles in response to MenuPanelController.ViewStateChanged.
    /// - Adds subtle frame-rate-independent Mouse Parallax & gentle handheld breathing so the 3D orchard feels alive.
    /// - Zero gameplay coupling; pure visual presentation driven by Time.unscaledDeltaTime.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class MenuCameraDirector : MonoBehaviour
    {
        [Serializable]
        public struct CameraShot
        {
            public MenuViewState state;
            public Vector3 position;
            public Vector3 eulerAngles;
            [Range(30f, 80f)] public float fieldOfView;
        }

        [Header("References (Auto-resolved if null)")]
        [SerializeField] private MenuPanelController menuController;

        [Header("Transition Feel")]
        [SerializeField, Range(1f, 12f)] private float glideSpeed = 4.2f;
        [SerializeField, Range(1f, 12f)] private float fovSpeed = 4.5f;

        [Header("Mouse Parallax")]
        [SerializeField] private bool enableParallax = true;
        [SerializeField, Range(1f, 15f)] private float parallaxSmoothSpeed = 5.5f;
        [SerializeField] private Vector2 parallaxPositionRange = new Vector2(0.45f, 0.18f);
        [SerializeField] private Vector2 parallaxAngleRange = new Vector2(2.4f, 1.3f);
        [SerializeField, Range(0f, 1f)] private float modalParallaxMultiplier = 0.35f;

        [Header("Ambient Handheld Breathing")]
        [SerializeField] private bool enableBreathing = true;
        [SerializeField, Range(0f, 0.2f)] private float breathPositionY = 0.055f;
        [SerializeField, Range(0f, 0.2f)] private float breathPositionX = 0.035f;
        [SerializeField, Range(0f, 1.5f)] private float breathRollDegrees = 0.28f;
        [SerializeField, Range(0.1f, 2f)] private float breathFrequency = 0.55f;

        [Header("Cinematic Camera Presets")]
        [SerializeField] private CameraShot[] shots;

        [Header("Dynamic Depth of Field & Showcase Rim Light")]
        [SerializeField] private Volume postProcessVolume;
        [SerializeField] private Light showcaseRimLight;
        [SerializeField] private float showcaseFocusDistance = 3.32f;
        [SerializeField] private float showcaseFocalLength = 54f;
        [SerializeField] private float showcaseAperture = 2.8f;
        [SerializeField] private float showcaseRimIntensity = 3.2f;

        private Camera targetCamera;
        private CameraShot mainShot;
        private CameraShot desiredShot;
        private DepthOfField runtimeDof;
        private MenuViewState currentState = MenuViewState.Main;

        private Vector3 currentBasePosition;
        private Quaternion currentBaseRotation;
        private float currentFov;
        private float currentFocusDist = 11f;
        private float currentFocalLength = 12f;
        private float currentAperture = 16f;
        private float currentRimIntensity;
        private Vector3 targetRimPos;

        private Vector2 smoothedMouseNorm;
        private float currentParallaxWeight = 1f;
        private float desiredParallaxWeight = 1f;

        private void Awake()
        {
            targetCamera = GetComponent<Camera>();

            // Capture authored MainCamera framing in MenuScene as the exact Main shot.
            mainShot = new CameraShot
            {
                state = MenuViewState.Main,
                position = transform.position,
                eulerAngles = transform.eulerAngles,
                fieldOfView = targetCamera != null ? targetCamera.fieldOfView : 60f
            };

            if (shots == null || shots.Length == 0)
                shots = CreateDefaultOrchardShots(mainShot);

            desiredShot = mainShot;
            currentBasePosition = mainShot.position;
            currentBaseRotation = Quaternion.Euler(mainShot.eulerAngles);
            currentFov = mainShot.fieldOfView;

            ResolvePostProcessAndLights();
        }

        private void ResolvePostProcessAndLights()
        {
            if (postProcessVolume == null)
                postProcessVolume = FindAnyObjectByType<Volume>();

            if (postProcessVolume != null && postProcessVolume.profile != null)
            {
                if (!postProcessVolume.profile.TryGet(out runtimeDof))
                {
                    runtimeDof = postProcessVolume.profile.Add<DepthOfField>(true);
                }
                if (runtimeDof != null)
                {
                    runtimeDof.active = true;
                    runtimeDof.mode.overrideState = true;
                    runtimeDof.mode.value = DepthOfFieldMode.Bokeh;
                    runtimeDof.focusDistance.overrideState = true;
                    runtimeDof.focalLength.overrideState = true;
                    runtimeDof.aperture.overrideState = true;
                    runtimeDof.focusDistance.value = currentFocusDist;
                    runtimeDof.focalLength.value = currentFocalLength;
                    runtimeDof.aperture.value = currentAperture;
                }
            }

            if (showcaseRimLight != null)
            {
                showcaseRimLight.intensity = 0f;
                targetRimPos = showcaseRimLight.transform.position;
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

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (dt <= 0f)
                return;

            // 1. Frame-rate-independent exponential smoothing toward desired cinematic shot
            float moveAlpha = 1f - Mathf.Exp(-glideSpeed * dt);
            float fovAlpha = 1f - Mathf.Exp(-fovSpeed * dt);

            Quaternion targetRot = Quaternion.Euler(desiredShot.eulerAngles);
            currentBasePosition = Vector3.Lerp(currentBasePosition, desiredShot.position, moveAlpha);
            currentBaseRotation = Quaternion.Slerp(currentBaseRotation, targetRot, moveAlpha);
            currentFov = Mathf.Lerp(currentFov, desiredShot.fieldOfView, fovAlpha);
            currentParallaxWeight = Mathf.Lerp(currentParallaxWeight, desiredParallaxWeight, moveAlpha);

            // 2. Smooth normalized mouse coordinates [-1, 1] for 3D parallax
            Vector2 targetMouse = Vector2.zero;
            if (enableParallax && Application.isFocused && Mouse.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 mousePx = Mouse.current.position.ReadValue();
                float nx = Mathf.Clamp((mousePx.x / Screen.width) * 2f - 1f, -1f, 1f);
                float ny = Mathf.Clamp((mousePx.y / Screen.height) * 2f - 1f, -1f, 1f);
                targetMouse = new Vector2(nx, ny);
            }

            float pAlpha = 1f - Mathf.Exp(-parallaxSmoothSpeed * dt);
            smoothedMouseNorm = Vector2.Lerp(smoothedMouseNorm, targetMouse, pAlpha);

            Vector2 effectiveParallax = smoothedMouseNorm * currentParallaxWeight;
            Vector3 localPosOffset = new Vector3(
                effectiveParallax.x * parallaxPositionRange.x,
                effectiveParallax.y * parallaxPositionRange.y,
                0f);

            float yawOffset = effectiveParallax.x * parallaxAngleRange.x;
            float pitchOffset = -effectiveParallax.y * parallaxAngleRange.y;
            float rollOffset = 0f;

            // 3. Gentle handheld ambient breathing (compound non-repeating sines)
            if (enableBreathing)
            {
                float t = Time.unscaledTime * breathFrequency;
                localPosOffset.x += Mathf.Sin(t * 0.73f) * breathPositionX;
                localPosOffset.y += Mathf.Sin(t * 1.17f) * breathPositionY;
                rollOffset = Mathf.Sin(t * 0.61f) * breathRollDegrees;
            }

            // Apply composed transform in camera's local basis so parallax always feels natural at every angle
            transform.position = currentBasePosition + currentBaseRotation * localPosOffset;
            transform.rotation = currentBaseRotation * Quaternion.Euler(pitchOffset, yawOffset, rollOffset);

            if (targetCamera != null)
                targetCamera.fieldOfView = currentFov;

            // 4. Smooth dynamic Depth of Field & Showcase Golden Rim Light
            bool isShowcase = currentState == MenuViewState.HowToPlayThief || currentState == MenuViewState.HowToPlayOwner;
            float desiredFocus = isShowcase ? showcaseFocusDistance : 11.5f;
            float desiredFocal = isShowcase ? showcaseFocalLength : 12f;
            float desiredAp = isShowcase ? showcaseAperture : 18f;

            currentFocusDist = Mathf.Lerp(currentFocusDist, desiredFocus, moveAlpha);
            currentFocalLength = Mathf.Lerp(currentFocalLength, desiredFocal, moveAlpha);
            currentAperture = Mathf.Lerp(currentAperture, desiredAp, moveAlpha);

            if (runtimeDof != null)
            {
                runtimeDof.focusDistance.value = currentFocusDist;
                runtimeDof.focalLength.value = currentFocalLength;
                runtimeDof.aperture.value = currentAperture;
            }

            if (showcaseRimLight != null)
            {
                float desiredRim = isShowcase ? showcaseRimIntensity : 0f;
                currentRimIntensity = Mathf.Lerp(currentRimIntensity, desiredRim, moveAlpha);
                showcaseRimLight.intensity = currentRimIntensity;
                showcaseRimLight.transform.position = Vector3.Lerp(showcaseRimLight.transform.position, targetRimPos, moveAlpha);
            }
        }

        private void HandleViewStateChanged(MenuViewState newState)
        {
            currentState = newState;
            desiredShot = FindShot(newState);
            desiredParallaxWeight = newState == MenuViewState.Main ? 1f : modalParallaxMultiplier;

            if (newState == MenuViewState.HowToPlayThief)
                targetRimPos = new Vector3(-0.30f, 2.75f, -2.05f);
            else if (newState == MenuViewState.HowToPlayOwner)
                targetRimPos = new Vector3(1.25f, 2.85f, -1.45f);
        }

        private CameraShot FindShot(MenuViewState state)
        {
            if (state == MenuViewState.Main)
                return mainShot;

            if (shots != null)
            {
                for (int i = 0; i < shots.Length; i++)
                {
                    if (shots[i].state == state)
                        return shots[i];
                }
            }

            return mainShot;
        }

        /// <summary>
        /// Pre-tuned cinematic angles tailored specifically to MenuScene's 3D Orchard layout:
        /// House (-0.44, 1.05, 3.80), Thief (0.05, 1.00, -3.10), Owner (1.65, 1.00, -2.50), MangoTree (-2.12, 1.12, -2.62).
        /// </summary>
        public static CameraShot[] CreateDefaultOrchardShots(CameraShot baseMain)
        {
            return new[]
            {
                baseMain,
                // Host / Join: warm glide closer toward the Orchard House porch
                CreateLookAtShot(MenuViewState.Host, new Vector3(-0.35f, 3.15f, -8.10f), new Vector3(-0.20f, 2.25f, 1.80f), 55f),
                CreateLookAtShot(MenuViewState.Join, new Vector3(1.10f, 3.10f, -8.25f), new Vector3(-0.20f, 2.20f, 1.60f), 55f),
                // Offline 10 Levels: elevated wide tactical overview of the entire mango orchard
                CreateLookAtShot(MenuViewState.Offline, new Vector3(-2.40f, 5.55f, -11.40f), new Vector3(0.40f, 1.80f, 1.20f), 58f),
                // How To Play (Thief tab): zooms Thief heroically DEAD-CENTER (vpX=0.50) surrounded by floating callout arrows!
                CreateLookAtShot(MenuViewState.HowToPlayThief, new Vector3(-0.22f, 1.92f, -6.25f), new Vector3(0.05f, 1.72f, -3.09f), 42f),
                // How To Play (Owner tab): glides right & zooms Owner heroically DEAD-CENTER (vpX=0.50) surrounded by floating callout arrows!
                CreateLookAtShot(MenuViewState.HowToPlayOwner, new Vector3(2.05f, 2.02f, -5.65f), new Vector3(1.64f, 1.79f, -2.53f), 42f),
                // Options: dreamy golden-hour gaze up through the mango canopy & warm sun motes
                CreateLookAtShot(MenuViewState.Options, new Vector3(-4.10f, 2.65f, -7.40f), new Vector3(0.30f, 3.00f, 1.50f), 54f),
                // Credits: scenic wide sunlit orchard showcase from the right fence
                CreateLookAtShot(MenuViewState.Credits, new Vector3(2.85f, 4.05f, -10.30f), new Vector3(-0.55f, 2.35f, 1.50f), 57f),
                // Quit: calm gentle pull-back
                CreateLookAtShot(MenuViewState.Quit, new Vector3(-1.80f, 3.90f, -10.90f), new Vector3(0.30f, 2.15f, 0.50f), 62f)
            };
        }

        private static CameraShot CreateLookAtShot(MenuViewState state, Vector3 camPos, Vector3 lookTarget, float fov)
        {
            Vector3 dir = (lookTarget - camPos).normalized;
            Quaternion rot = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;
            return new CameraShot
            {
                state = state,
                position = camPos,
                eulerAngles = rot.eulerAngles,
                fieldOfView = fov
            };
        }
    }
}
