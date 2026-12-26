using UnityEngine;
using UnityEngine.Audio;

namespace MangoHeist.Audio
{
    public enum GameSFXType
    {
        None = 0,
        MangoPick = 1,
        MangoDeliver = 2,
        SlipperThrow = 3,
        HitBonk = 4,
        TrapSnap = 5,
        DogBark = 6,
        WatchtowerAlarm = 7,
        Victory = 8,
        Defeat = 9
    }

    /// <summary>
    /// Shared ScriptableObject holding MainAudioMixer, Music/SFX bus groups,
    /// BGM tracks, and Gameplay SFX clips with pitch/volume randomization.
    /// </summary>
    [CreateAssetMenu(fileName = "GameAudioLibrary", menuName = "MangoHeist/Audio/Game Audio Library")]
    public sealed class GameAudioLibrary : ScriptableObject
    {
        [Header("Mixer Routing")]
        public AudioMixer mainMixer;
        public AudioMixerGroup musicMixerGroup;
        public AudioMixerGroup sfxMixerGroup;

        [Header("Background Music (Seamless Loops)")]
        public AudioClip menuMusic;
        public AudioClip gameplayMusic;
        [Range(0f, 1f)] public float musicBaseVolume = 0.55f;
        [Range(0.2f, 3f)] public float musicCrossfadeSeconds = 1.1f;

        [Header("Gameplay SFX Clips")]
        public AudioClip mangoPick;
        public AudioClip mangoDeliver;
        public AudioClip slipperThrow;
        public AudioClip hitBonk;
        public AudioClip trapSnap;
        public AudioClip dogBark;
        public AudioClip watchtowerAlarm;
        public AudioClip victoryFanfare;
        public AudioClip defeatJingle;

        [Header("SFX Variation")]
        [Range(0f, 1f)] public float sfxBaseVolume = 0.85f;
        [Range(0f, 0.15f)] public float pitchVariation = 0.06f;
        [Range(0f, 0.15f)] public float volumeVariation = 0.06f;

        public AudioClip GetSFX(GameSFXType type, out float volumeMultiplier, out bool allowPitchJitter)
        {
            allowPitchJitter = true;
            volumeMultiplier = 1f;

            switch (type)
            {
                case GameSFXType.MangoPick:
                    return mangoPick;
                case GameSFXType.MangoDeliver:
                    return mangoDeliver;
                case GameSFXType.SlipperThrow:
                    volumeMultiplier = 0.85f;
                    return slipperThrow;
                case GameSFXType.HitBonk:
                    return hitBonk;
                case GameSFXType.TrapSnap:
                    return trapSnap;
                case GameSFXType.DogBark:
                    volumeMultiplier = 0.9f;
                    return dogBark;
                case GameSFXType.WatchtowerAlarm:
                    allowPitchJitter = false;
                    volumeMultiplier = 0.85f;
                    return watchtowerAlarm;
                case GameSFXType.Victory:
                    allowPitchJitter = false;
                    return victoryFanfare;
                case GameSFXType.Defeat:
                    allowPitchJitter = false;
                    return defeatJingle;
                default:
                    return null;
            }
        }
    }
}
