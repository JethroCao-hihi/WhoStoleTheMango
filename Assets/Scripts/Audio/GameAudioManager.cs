using System.Collections;
using MangoHeist.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MangoHeist.Audio
{
    /// <summary>
    /// Persistent DontDestroyOnLoad audio manager auto-bootstrapped on startup.
    /// - Applies saved PlayerPrefs dB volumes to MainAudioMixer immediately.
    /// - Smoothly crossfades Menu vs Gameplay BGM on scene load (bus: Music).
    /// - Plays pooled polyphonic Gameplay SFX with pitch/volume variation (bus: SFX).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameAudioManager : MonoBehaviour
    {
        private const string LibraryResourcePath = "Audio/GameAudioLibrary";
        private const string PrefMasterVolume = "Mango_MasterVolume";
        private const string PrefMusicVolume = "Mango_MusicVolume";
        private const string PrefSfxVolume = "Mango_SfxVolume";
        private const string PrefUiVolume = "Mango_UiVolume";

        public static GameAudioManager Instance { get; private set; }

        [SerializeField] private GameAudioLibrary library;
        [SerializeField, Range(3, 10)] private int sfxPoolSize = 6;

        private AudioSource musicA;
        private AudioSource musicB;
        private bool usingMusicA = true;
        private AudioClip currentMusicClip;
        private Coroutine crossfadeRoutine;

        private AudioSource[] sfxPool;
        private int nextSfxIndex;
        private float lastAlarmTime = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null) return;
            GameAudioLibrary lib = Resources.Load<GameAudioLibrary>(LibraryResourcePath);
            if (lib == null) return;

            GameObject go = new GameObject("[GameAudioManager]");
            GameAudioManager mgr = go.AddComponent<GameAudioManager>();
            mgr.Initialize(lib);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (library != null)
                Initialize(library);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void Initialize(GameAudioLibrary audioLibrary)
        {
            library = audioLibrary;
            EnsureAudioSources();
            ApplySavedMixerVolumes();
            PlayMusicForScene(SceneManager.GetActiveScene().name);
        }

        public static void PlaySFX(GameSFXType type)
        {
            if (Instance != null)
                Instance.PlaySFXInternal(type);
        }

        public void PlaySFXInternal(GameSFXType type)
        {
            if (type == GameSFXType.None || library == null)
                return;

            // Throttle repeated watchtower alarms so they don't stack every frame
            if (type == GameSFXType.WatchtowerAlarm)
            {
                if (Time.unscaledTime - lastAlarmTime < 2.2f)
                    return;
                lastAlarmTime = Time.unscaledTime;
            }

            AudioClip clip = library.GetSFX(type, out float volMul, out bool allowPitch);
            if (clip == null) return;

            EnsureAudioSources();
            AudioSource src = sfxPool[nextSfxIndex];
            nextSfxIndex = (nextSfxIndex + 1) % sfxPool.Length;

            float pitchJitter = allowPitch ? Random.Range(-library.pitchVariation, library.pitchVariation) : 0f;
            float volJitter = Random.Range(-library.volumeVariation, library.volumeVariation);

            src.pitch = 1f + pitchJitter;
            src.volume = Mathf.Clamp01(library.sfxBaseVolume * volMul + volJitter);
            src.clip = clip;
            src.Play();
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplySavedMixerVolumes();
            PlayMusicForScene(scene.name);
        }

        private void PlayMusicForScene(string sceneName)
        {
            if (library == null) return;

            string lower = (sceneName ?? string.Empty).ToLowerInvariant();
            bool isMenuFamily = lower.Contains("login") || lower.Contains("menu") || lower.Contains("lobby");
            AudioClip desired = isMenuFamily ? library.menuMusic : library.gameplayMusic;

            if (desired == null || desired == currentMusicClip)
                return;

            currentMusicClip = desired;
            EnsureAudioSources();

            if (crossfadeRoutine != null)
                StopCoroutine(crossfadeRoutine);
            crossfadeRoutine = StartCoroutine(CrossfadeMusicRoutine(desired));
        }

        private IEnumerator CrossfadeMusicRoutine(AudioClip nextClip)
        {
            AudioSource fadeOut = usingMusicA ? musicA : musicB;
            AudioSource fadeIn = usingMusicA ? musicB : musicA;
            usingMusicA = !usingMusicA;

            float targetVol = library != null ? library.musicBaseVolume : 0.55f;
            float duration = library != null ? Mathf.Max(0.1f, library.musicCrossfadeSeconds) : 1.0f;

            fadeIn.clip = nextClip;
            fadeIn.volume = 0f;
            fadeIn.Play();

            float startOutVol = fadeOut.isPlaying ? fadeOut.volume : 0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                fadeIn.volume = Mathf.Lerp(0f, targetVol, t);
                if (fadeOut.isPlaying)
                    fadeOut.volume = Mathf.Lerp(startOutVol, 0f, t);
                yield return null;
            }

            fadeIn.volume = targetVol;
            fadeOut.volume = 0f;
            fadeOut.Stop();
            crossfadeRoutine = null;
        }

        private void ApplySavedMixerVolumes()
        {
            if (library == null || library.mainMixer == null)
                return;

            ApplyBus(OptionsMenuController.MixerParamMaster, PlayerPrefs.GetFloat(PrefMasterVolume, 0.85f), isMaster: true);
            ApplyBus(OptionsMenuController.MixerParamMusic, PlayerPrefs.GetFloat(PrefMusicVolume, 0.80f), isMaster: false);
            ApplyBus(OptionsMenuController.MixerParamSfx, PlayerPrefs.GetFloat(PrefSfxVolume, 0.85f), isMaster: false);
            ApplyBus(OptionsMenuController.MixerParamUi, PlayerPrefs.GetFloat(PrefUiVolume, 0.90f), isMaster: false);
        }

        private void ApplyBus(string param, float slider01, bool isMaster)
        {
            float clamped = Mathf.Clamp01(slider01);
            float shaped = clamped * clamped;
            float db = shaped <= 0.0001f ? -80f : 20f * Mathf.Log10(shaped);
            library.mainMixer.SetFloat(param, db);
            if (isMaster)
                AudioListener.volume = clamped <= 0.0001f ? 0f : 1f;
        }

        private void EnsureAudioSources()
        {
            if (musicA == null)
            {
                musicA = CreateSource(loop: true, library != null ? library.musicMixerGroup : null);
                musicB = CreateSource(loop: true, library != null ? library.musicMixerGroup : null);
            }

            if (sfxPool == null || sfxPool.Length == 0)
            {
                int count = Mathf.Clamp(sfxPoolSize, 3, 10);
                sfxPool = new AudioSource[count];
                for (int i = 0; i < count; i++)
                    sfxPool[i] = CreateSource(loop: false, library != null ? library.sfxMixerGroup : null);
            }
        }

        private AudioSource CreateSource(bool loop, UnityEngine.Audio.AudioMixerGroup group)
        {
            AudioSource src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.ignoreListenerPause = true;
            src.outputAudioMixerGroup = group;
            return src;
        }
    }
}
