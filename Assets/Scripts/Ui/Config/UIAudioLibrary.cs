using UnityEngine;
using UnityEngine.Audio;

namespace MangoHeist.UI
{
    public enum UISoundType
    {
        None = 0,
        Hover = 1,
        Click = 2,
        Confirm = 3,
        Back = 4,
        PopupOpen = 5,
        PopupClose = 6
    }

    /// <summary>
    /// Shared UI audio palette with pitch & volume randomization to prevent repetitive SFX.
    /// </summary>
    [CreateAssetMenu(fileName = "UIAudioLibrary", menuName = "MangoHeist/UI/UI Audio Library")]
    public sealed class UIAudioLibrary : ScriptableObject
    {
        [Header("Mixer Routing")]
        public AudioMixerGroup uiMixerGroup;

        [Header("Clips")]
        public AudioClip[] hoverClips;
        public AudioClip[] clickClips;
        public AudioClip[] confirmClips;
        public AudioClip[] backClips;
        public AudioClip[] popupOpenClips;
        public AudioClip[] popupCloseClips;

        [Header("Volumes & Variation")]
        [Range(0f, 1f)] public float hoverVolume = 0.45f;
        [Range(0f, 1f)] public float clickVolume = 0.75f;
        [Range(0f, 1f)] public float confirmVolume = 0.82f;
        [Range(0f, 1f)] public float backVolume = 0.70f;
        [Range(0f, 1f)] public float popupVolume = 0.65f;
        [Range(0f, 0.15f)] public float pitchVariation = 0.05f;
        [Range(0f, 0.15f)] public float volumeVariation = 0.06f;

        public AudioClip GetClip(UISoundType type, ref int lastIndex, out float baseVolume)
        {
            AudioClip[] pool = GetPool(type, out baseVolume);
            if (pool == null || pool.Length == 0)
            {
                lastIndex = -1;
                return null;
            }

            if (pool.Length == 1)
            {
                lastIndex = 0;
                return pool[0];
            }

            int idx = Random.Range(0, pool.Length);
            if (idx == lastIndex)
                idx = (idx + 1) % pool.Length;

            lastIndex = idx;
            return pool[idx];
        }

        private AudioClip[] GetPool(UISoundType type, out float baseVolume)
        {
            switch (type)
            {
                case UISoundType.Hover:
                    baseVolume = hoverVolume;
                    return hoverClips;
                case UISoundType.Click:
                    baseVolume = clickVolume;
                    return clickClips;
                case UISoundType.Confirm:
                    baseVolume = confirmVolume;
                    return confirmClips;
                case UISoundType.Back:
                    baseVolume = backVolume;
                    return backClips;
                case UISoundType.PopupOpen:
                    baseVolume = popupVolume;
                    return popupOpenClips;
                case UISoundType.PopupClose:
                    baseVolume = popupVolume;
                    return popupCloseClips;
                default:
                    baseVolume = 0f;
                    return null;
            }
        }
    }
}
