using System;
using MangoHeist.Networking;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MangoHeist.UI
{
    /// <summary>
    /// Smooth cinematic camera director for LobbyScene.
    /// - Starts on the wide orchard overview showing both factions.
    /// - Smoothly glides to a hero shot of the Orchard Owner when the local player selects OrchardOwner.
    /// - Smoothly glides to a squad shot framing all 4 Thief slots when the local player selects Thief.
    /// - Frame-rate-independent exponential smoothing (1 - exp(-rate * dt)) in LateUpdate + subtle parallax & breathing.
    /// - Pure visual presentation; reads authoritative role from PhotonLobbyManager.LocalAcceptedRole.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class LobbyRoleCameraDirector : MonoBehaviour
    {
        public enum LobbyCameraMode
        {
            Overview = 0,
            OrchardOwner = 1,
            ThiefSquad = 2
        }

        [Serializable]
        public struct CameraPreset
        {
            public Vector3 position;
            public Vector3 eulerAngles;
            [Range(28f, 75f)] public float fieldOfView;
            [Tooltip("URP Bokeh DoF focus distance (higher/aperture wider keeps full squad sharp).")]
            public float focusDistance;
            public float focalLength;
            public float aperture;
        }

        [Header("Transition Feel")]
        [SerializeField, Range(1f, 12f)] private float glideSpeed = 3.8f;
        [SerializeField, Range(1f, 12f)] private float fovSpeed = 4.2f;

        [Header("Subtle Mouse Parallax")]
        [SerializeField] private bool enableParallax = true;
        [SerializeField, Range(1f, 12f)] private float parallaxSmoothSpeed = 5.0f;
        [SerializeField] private Vector2 parallaxPositionRange = new Vector2(0.22f, 0.10f);
        [SerializeField] private Vector2 parallaxAngleRange = new Vector2(1.4f, 0.8f);
        [SerializeField, Range(0f, 1f)] private float modalParallaxMultiplier = 0.25f;

        [Header("Ambient Handheld Breathing")]
        [SerializeField] private bool enableBreathing = true;
        [SerializeField, Range(0f, 0.15f)] private float breathPositionX = 0.025f;
        [SerializeField, Range(0f, 0.15f)] private float breathPositionY = 0.04f;
        [SerializeField, Range(0f, 1f)] private float breathRollDegrees = 0.20f;
        [SerializeField, Range(0.1f, 2f)] private float breathFrequency = 0.50f;

        [Header("Camera Presets (Auto-tuned to LobbyScene 3D Layout)")]
        [SerializeField] private CameraPreset overviewShot;
        [SerializeField] private CameraPreset ownerShot;
        [SerializeField] private CameraPreset thiefSquadShot;

        [Header("Optional URP Post-Processing Volume")]
        [SerializeField] private Volume postProcessVolume;

        private Camera targetCamera;
        private PhotonLobbyManager lobbyManager;
        private DepthOfField runtimeDof;

        private LobbyCameraMode activeMode = LobbyCameraMode.Overview;
        private CameraPreset desiredPreset;
        private bool isModalOpen;

        private Vector3 currentBasePosition;
        private Quaternion currentBaseRotation;
        private float currentFov = 60f;
        private float currentFocusDist = 11.5f;
        private float currentFocalLength = 12f;
        private float currentAperture = 18f;

        private Vector2 smoothedMouseNorm;
        private float currentParallaxWeight = 1f;

        public LobbyCameraMode ActiveMode => activeMode;

        private void Awake()
        {
            targetCamera = GetComponent<Camera>();

            // Always capture authored LobbyScene camera transform as the Overview shot if unset.
            if (overviewShot.fieldOfView <= 0.1f)
            {
                overviewShot = new CameraPreset
                {
                    position = transform.position,
                    eulerAngles = transform.eulerAngles,
                    fieldOfView = targetCamera != null ? targetCamera.fieldOfView : 60f,
                    focusDistance = 12f,
                    focalLength = 12f,
                    aperture = 18f
                };
            }

            if (ownerShot.fieldOfView <= 0.1f)
                ownerShot = CreateDefaultOwnerShot();

            if (thiefSquadShot.fieldOfView <= 0.1f)
                thiefSquadShot = CreateDefaultThiefSquadShot();

            desiredPreset = overviewShot;
            currentBasePosition = overviewShot.position;
            currentBaseRotation = Quaternion.Euler(overviewShot.eulerAngles);
            currentFov = overviewShot.fieldOfView;
            currentFocusDist = overviewShot.focusDistance;
            currentFocalLength = overviewShot.focalLength;
            currentAperture = overviewShot.aperture;

            ResolvePostProcess();
        }

        private void ResolvePostProcess()
        {
            if (postProcessVolume == null)
                postProcessVolume = FindAnyObjectByType<Volume>();

            if (postProcessVolume != null && postProcessVolume.profile != null)
            {
                if (!postProcessVolume.profile.TryGet(out runtimeDof))
                    runtimeDof = postProcessVolume.profile.Add<DepthOfField>(true);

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
        }

        private void OnEnable()
        {
            PhotonLobbyManager currentManager = PhotonLobbyManager.EnsureInstance();
            if (lobbyManager != currentManager)
            {
                if (lobbyManager != null)
                    lobbyManager.Changed -= SyncFromLobbyManager;
                lobbyManager = currentManager;
            }

            if (lobbyManager != null)
            {
                lobbyManager.Changed -= SyncFromLobbyManager;
                lobbyManager.Changed += SyncFromLobbyManager;
            }

            SyncFromLobbyManager();
        }

        private void OnDisable()
        {
            if (lobbyManager != null)
                lobbyManager.Changed -= SyncFromLobbyManager;
        }

        /// <summary>
        /// Immediately begins gliding toward the requested role shot (called when user picks a role or Host confirms).
        /// </summary>
        public void SetMode(LobbyCameraMode mode, bool snapInstant = false)
        {
            activeMode = mode;
            desiredPreset = mode switch
            {
                LobbyCameraMode.OrchardOwner => ownerShot,
                LobbyCameraMode.ThiefSquad => thiefSquadShot,
                _ => overviewShot
            };

            if (snapInstant)
            {
                currentBasePosition = desiredPreset.position;
                currentBaseRotation = Quaternion.Euler(desiredPreset.eulerAngles);
                currentFov = desiredPreset.fieldOfView;
                currentFocusDist = desiredPreset.focusDistance;
                currentFocalLength = desiredPreset.focalLength;
                currentAperture = desiredPreset.aperture;
                ApplyTransformImmediate();
            }
        }

        public void SetRole(NetworkPlayerTeam? role, bool snapInstant = false)
        {
            if (role == NetworkPlayerTeam.OrchardOwner)
                SetMode(LobbyCameraMode.OrchardOwner, snapInstant);
            else if (role == NetworkPlayerTeam.Thief)
                SetMode(LobbyCameraMode.ThiefSquad, snapInstant);
            else
                SetMode(LobbyCameraMode.Overview, snapInstant);
        }

        public void SetModalOpen(bool open)
        {
            isModalOpen = open;
        }

        private void SyncFromLobbyManager()
        {
            if (lobbyManager == null)
                return;

            // Keep the authoritative accepted role in sync (even if a request was rejected by Host).
            if (lobbyManager.LocalAcceptedRole.HasValue)
            {
                SetRole(lobbyManager.LocalAcceptedRole.Value, snapInstant: false);
            }
            else if (!lobbyManager.IsRoleRequestPending)
            {
                SetMode(LobbyCameraMode.Overview, snapInstant: false);
            }
        }

        private void LateUpdate()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (dt <= 0f)
                return;

            // Frame-rate-independent exponential smoothing (1 - exp(-rate * dt))
            float moveAlpha = 1f - Mathf.Exp(-glideSpeed * dt);
            float fovAlpha = 1f - Mathf.Exp(-fovSpeed * dt);

            Quaternion targetRot = Quaternion.Euler(desiredPreset.eulerAngles);
            currentBasePosition = Vector3.Lerp(currentBasePosition, desiredPreset.position, moveAlpha);
            currentBaseRotation = Quaternion.Slerp(currentBaseRotation, targetRot, moveAlpha);
            currentFov = Mathf.Lerp(currentFov, desiredPreset.fieldOfView, fovAlpha);

            float desiredParallax = isModalOpen ? modalParallaxMultiplier : 1f;
            currentParallaxWeight = Mathf.Lerp(currentParallaxWeight, desiredParallax, moveAlpha);

            // Subtle mouse parallax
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

            // Gentle handheld ambient breathing
            if (enableBreathing)
            {
                float t = Time.unscaledTime * breathFrequency;
                localPosOffset.x += Mathf.Sin(t * 0.73f) * breathPositionX;
                localPosOffset.y += Mathf.Sin(t * 1.17f) * breathPositionY;
                rollOffset = Mathf.Sin(t * 0.61f) * breathRollDegrees;
            }

            transform.position = currentBasePosition + currentBaseRotation * localPosOffset;
            transform.rotation = currentBaseRotation * Quaternion.Euler(pitchOffset, yawOffset, rollOffset);

            if (targetCamera != null)
                targetCamera.fieldOfView = currentFov;

            // Smooth URP Depth of Field
            currentFocusDist = Mathf.Lerp(currentFocusDist, desiredPreset.focusDistance, moveAlpha);
            currentFocalLength = Mathf.Lerp(currentFocalLength, desiredPreset.focalLength, moveAlpha);
            currentAperture = Mathf.Lerp(currentAperture, desiredPreset.aperture, moveAlpha);

            if (runtimeDof != null)
            {
                runtimeDof.focusDistance.value = currentFocusDist;
                runtimeDof.focalLength.value = currentFocalLength;
                runtimeDof.aperture.value = currentAperture;
            }
        }

        private void ApplyTransformImmediate()
        {
            transform.position = currentBasePosition;
            transform.rotation = currentBaseRotation;
            if (targetCamera != null)
                targetCamera.fieldOfView = currentFov;
            if (runtimeDof != null)
            {
                runtimeDof.focusDistance.value = currentFocusDist;
                runtimeDof.focalLength.value = currentFocalLength;
                runtimeDof.aperture.value = currentAperture;
            }
        }

        /// <summary>
        /// Hero close-up shot framing Owner_Model (-3.18, 1.63, -3.07) facing (+0.64, 0, -0.77) on the wooden porch,
        /// positioned in the open yard so Owner appears clear of Top-Left RoomInfoCard and Bottom ActionDock.
        /// </summary>
        public static CameraPreset CreateDefaultOwnerShot()
        {
            Vector3 camPos = new Vector3(-0.35f, 2.38f, -6.55f);
            Vector3 lookTarget = new Vector3(-3.35f, 1.55f, -2.95f);
            return CreateLookAtPreset(camPos, lookTarget, 42f, 4.6f, 44f, 4.0f);
        }

        /// <summary>
        /// Straight-on perpendicular squad shot facing all 4 Thief slots side-by-side (3.97, 1.13, -1.41 to -6.08)
        /// with the wooden orchard fence across the foreground and all 4 thieves evenly framed across the screen.
        /// </summary>
        public static CameraPreset CreateDefaultThiefSquadShot()
        {
            Vector3 camPos = new Vector3(-2.15f, 3.45f, -3.72f);
            Vector3 lookTarget = new Vector3(3.97f, 1.32f, -3.72f);
            return CreateLookAtPreset(camPos, lookTarget, 46f, 6.2f, 22f, 14f);
        }

        public static CameraPreset CreateLookAtPreset(
            Vector3 camPos, Vector3 lookTarget, float fov,
            float focusDistance, float focalLength, float aperture)
        {
            Vector3 dir = (lookTarget - camPos).normalized;
            Quaternion rot = dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir, Vector3.up) : Quaternion.identity;
            return new CameraPreset
            {
                position = camPos,
                eulerAngles = rot.eulerAngles,
                fieldOfView = fov,
                focusDistance = focusDistance,
                focalLength = focalLength,
                aperture = aperture
            };
        }
    }
}
