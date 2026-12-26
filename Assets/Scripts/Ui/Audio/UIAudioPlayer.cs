using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace MangoHeist.UI
{
    /// <summary>
    /// Lightweight polyphonic UI audio player routed through the UI AudioMixerGroup.
    /// Uses a small fixed pool of AudioSources so rapid hover/click never cuts off or allocates GC.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UIAudioPlayer : MonoBehaviour
    {
        public static UIAudioPlayer Instance { get; private set; }

        [Header("Audio Palette")]
        [SerializeField] private UIAudioLibrary audioLibrary;
        [SerializeField] private AudioMixerGroup fallbackMixerGroup;
        [SerializeField, Range(2, 8)] private int voicePoolSize = 4;
        [SerializeField, Range(0.01f, 0.15f)] private float hoverCooldownSeconds = 0.045f;

        private AudioSource[] sources;
        private int nextSourceIndex;
        private float lastHoverTime = -10f;
        private readonly Dictionary<UISoundType, int> lastClipIndices = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            InitializePool();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void SetLibrary(UIAudioLibrary library)
        {
            audioLibrary = library;
            ApplyMixerGroup();
        }

        public void Play(UISoundType soundType)
        {
            if (soundType == UISoundType.None || audioLibrary == null)
                return;

            if (soundType == UISoundType.Hover)
            {
                if (Time.unscaledTime - lastHoverTime < hoverCooldownSeconds)
                    return;
                lastHoverTime = Time.unscaledTime;
            }

            if (sources == null || sources.Length == 0)
                InitializePool();

            lastClipIndices.TryGetValue(soundType, out int lastIdx);
            AudioClip clip = audioLibrary.GetClip(soundType, ref lastIdx, out float baseVolume);
            lastClipIndices[soundType] = lastIdx;

            if (clip == null || baseVolume <= 0.0001f)
                return;

            AudioSource src = sources[nextSourceIndex];
            nextSourceIndex = (nextSourceIndex + 1) % sources.Length;

            float pitchJitter = Random.Range(-audioLibrary.pitchVariation, audioLibrary.pitchVariation);
            float volJitter = Random.Range(-audioLibrary.volumeVariation, audioLibrary.volumeVariation);

            src.pitch = 1f + pitchJitter;
            src.volume = Mathf.Clamp01(baseVolume + volJitter);
            src.clip = clip;
            src.Play();
        }

        public static void PlayGlobal(UISoundType soundType)
        {
            if (Instance != null)
                Instance.Play(soundType);
        }

        private void InitializePool()
        {
            int count = Mathf.Clamp(voicePoolSize, 2, 8);
            sources = new AudioSource[count];

            AudioMixerGroup group = ResolveMixerGroup();
            for (int i = 0; i < count; i++)
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.ignoreListenerPause = true;
                src.outputAudioMixerGroup = group;
                sources[i] = src;
            }
        }

        private void ApplyMixerGroup()
        {
            if (sources == null)
                return;

            AudioMixerGroup group = ResolveMixerGroup();
            for (int i = 0; i < sources.Length; i++)
            {
                if (sources[i] != null)
                    sources[i].outputAudioMixerGroup = group;
            }
        }

        private AudioMixerGroup ResolveMixerGroup()
        {
            if (audioLibrary != null && audioLibrary.uiMixerGroup != null)
                return audioLibrary.uiMixerGroup;
            return fallbackMixerGroup;
        }
    }
}
