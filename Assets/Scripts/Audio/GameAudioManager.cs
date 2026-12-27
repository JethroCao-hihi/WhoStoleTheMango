using System;
using System.Collections.Generic;
using Assets.Scripts.GameManager;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Global audio manager auto-created before the first scene loads.
/// Handles 2D/3D pooled SFX, Music crossfading, Ambience crossfading,
/// volume preferences, scene-based music switching, and online match events.
/// </summary>
public sealed class GameAudioManager : MonoBehaviour
{
    private const string PrefMasterVol = "DOAN3_Audio_Master";
    private const string PrefMusicVol = "DOAN3_Audio_Music";
    private const string PrefSfxVol = "DOAN3_Audio_Sfx";
    private const string PrefAmbienceVol = "DOAN3_Audio_Ambience";
    private const int SfxPoolSize = 18;

    private static GameAudioManager instance;
    public static GameAudioManager Instance
    {
        get
        {
            if (instance == null)
                EnsureInstance();
            return instance;
        }
    }

    private GameAudioLibrary library;
    private AudioSource[] sfxPool;
    private int sfxPoolIndex;

    private AudioSource musicA;
    private AudioSource musicB;
    private bool musicUsingA = true;
    private GameSoundId currentMusicId = GameSoundId.None;
    private float musicFadeDuration;
    private float musicFadeElapsed;
    private float musicTargetVolume;

    private AudioSource ambA;
    private AudioSource ambB;
    private bool ambUsingA = true;
    private GameSoundId currentAmbienceId = GameSoundId.None;
    private float ambFadeDuration;
    private float ambFadeElapsed;
    private float ambTargetVolume;

    private readonly Dictionary<GameSoundId, float> lastPlayedTime = new Dictionary<GameSoundId, float>();

    private float masterVolume = 1f;
    private float musicVolume = 0.8f;
    private float sfxVolume = 1f;
    private float ambienceVolume = 0.8f;

    public float MasterVolume
    {
        get => masterVolume;
        set
        {
            masterVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PrefMasterVol, masterVolume);
            RefreshLoopVolumes();
        }
    }

    public float MusicVolume
    {
        get => musicVolume;
        set
        {
            musicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PrefMusicVol, musicVolume);
            RefreshLoopVolumes();
        }
    }

    public float SfxVolume
    {
        get => sfxVolume;
        set
        {
            sfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PrefSfxVol, sfxVolume);
        }
    }

    public float AmbienceVolume
    {
        get => ambienceVolume;
        set
        {
            ambienceVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PrefAmbienceVol, ambienceVolume);
            RefreshLoopVolumes();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        EnsureInstance();
    }

    private static void EnsureInstance()
    {
        if (instance != null) return;
        GameObject go = new GameObject("GameAudioManager");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameAudioManager>();
        go.AddComponent<UIButtonAudioAutoBinder>();
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        DontDestroyOnLoad(gameObject);

        masterVolume = PlayerPrefs.GetFloat(PrefMasterVol, 1f);
        musicVolume = PlayerPrefs.GetFloat(PrefMusicVol, 0.8f);
        sfxVolume = PlayerPrefs.GetFloat(PrefSfxVol, 1f);
        ambienceVolume = PlayerPrefs.GetFloat(PrefAmbienceVol, 0.8f);

        library = Resources.Load<GameAudioLibrary>(GameAudioLibrary.ResourcesPath);

        // Create pooled SFX sources
        sfxPool = new AudioSource[SfxPoolSize];
        for (int i = 0; i < SfxPoolSize; i++)
        {
            GameObject child = new GameObject($"SFX_Voice_{i:00}");
            child.transform.SetParent(transform, false);
            AudioSource src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.rolloffMode = AudioRolloffMode.Linear;
            sfxPool[i] = src;
        }

        musicA = CreateLoopSource("Music_A");
        musicB = CreateLoopSource("Music_B");
        ambA = CreateLoopSource("Ambience_A");
        ambB = CreateLoopSource("Ambience_B");
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += HandleSceneLoaded;
        NetworkMatchState.PhaseChanged += HandleNetworkPhaseChanged;
        NetworkMatchState.ThiefCaptured += HandleNetworkThiefCaptured;
        NetworkMatchState.ThiefRescued += HandleNetworkThiefRescued;
        NetworkMatchState.ThiefEliminated += HandleNetworkThiefEliminated;
        NetworkMatchState.TeamMangoGoalReached += HandleNetworkGoalReached;
        NetworkMatchState.EscapeExitAvailable += HandleNetworkEscapeAvailable;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        NetworkMatchState.PhaseChanged -= HandleNetworkPhaseChanged;
        NetworkMatchState.ThiefCaptured -= HandleNetworkThiefCaptured;
        NetworkMatchState.ThiefRescued -= HandleNetworkThiefRescued;
        NetworkMatchState.ThiefEliminated -= HandleNetworkThiefEliminated;
        NetworkMatchState.TeamMangoGoalReached -= HandleNetworkGoalReached;
        NetworkMatchState.EscapeExitAvailable -= HandleNetworkEscapeAvailable;
    }

    private void Start()
    {
        ApplySceneAudio(SceneManager.GetActiveScene().name);
    }

    private AudioSource CreateLoopSource(string goName)
    {
        GameObject child = new GameObject(goName);
        child.transform.SetParent(transform, false);
        AudioSource src = child.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.loop = true;
        src.spatialBlend = 0f;
        src.volume = 0f;
        return src;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        UpdateCrossfade(musicA, musicB, musicUsingA, ref musicFadeElapsed, musicFadeDuration,
            musicTargetVolume * musicVolume * masterVolume, dt);
        UpdateCrossfade(ambA, ambB, ambUsingA, ref ambFadeElapsed, ambFadeDuration,
            ambTargetVolume * ambienceVolume * masterVolume, dt);
    }

    private static void UpdateCrossfade(
        AudioSource a, AudioSource b, bool usingA,
        ref float elapsed, float duration, float targetVol, float dt)
    {
        if (duration <= 0f) return;
        elapsed += dt;
        float t = Mathf.Clamp01(elapsed / duration);
        AudioSource active = usingA ? a : b;
        AudioSource inactive = usingA ? b : a;

        if (active != null && active.isPlaying)
            active.volume = Mathf.Lerp(active.volume, targetVol, t);
        if (inactive != null && inactive.isPlaying)
        {
            inactive.volume = Mathf.Lerp(inactive.volume, 0f, t);
            if (t >= 1f)
            {
                inactive.Stop();
                inactive.volume = 0f;
            }
        }
        if (t >= 1f)
        {
            if (active != null && active.isPlaying) active.volume = targetVol;
        }
    }

    private void RefreshLoopVolumes()
    {
        AudioSource activeMusic = musicUsingA ? musicA : musicB;
        if (activeMusic != null && activeMusic.isPlaying)
            activeMusic.volume = musicTargetVolume * musicVolume * masterVolume;

        AudioSource activeAmb = ambUsingA ? ambA : ambB;
        if (activeAmb != null && activeAmb.isPlaying)
            activeAmb.volume = ambTargetVolume * ambienceVolume * masterVolume;
    }

    // =========================================================================
    // PUBLIC STATIC API
    // =========================================================================

    public static AudioClip GetClip(GameSoundId id)
    {
        GameAudioManager mgr = Instance;
        return mgr != null && mgr.library != null ? mgr.library.GetClip(id) : null;
    }

    public static void Play2D(GameSoundId id, float volumeScale = 1f)
    {
        Instance?.PlayInternal(id, false, Vector3.zero, volumeScale);
    }

    public static void Play3D(GameSoundId id, Vector3 position, float volumeScale = 1f)
    {
        Instance?.PlayInternal(id, true, position, volumeScale);
    }

    public static void PlayMusic(GameSoundId id, float fadeSeconds = 1.0f)
    {
        Instance?.PlayMusicInternal(id, fadeSeconds);
    }

    public static void StopMusic(float fadeSeconds = 0.8f)
    {
        Instance?.StopMusicInternal(fadeSeconds);
    }

    public static void PlayAmbience(GameSoundId id, float fadeSeconds = 1.2f)
    {
        Instance?.PlayAmbienceInternal(id, fadeSeconds);
    }

    public static void StopAmbience(float fadeSeconds = 0.8f)
    {
        Instance?.StopAmbienceInternal(fadeSeconds);
    }

    // =========================================================================
    // INTERNAL PLAYBACK
    // =========================================================================

    private void PlayInternal(GameSoundId id, bool force3D, Vector3 position, float volumeScale)
    {
        if (id == GameSoundId.None || library == null) return;
        if (!library.TryGetEntry(id, out GameAudioEntry entry) || entry.clip == null) return;

        float now = Time.unscaledTime;
        if (entry.minInterval > 0f && lastPlayedTime.TryGetValue(id, out float prev) && now - prev < entry.minInterval)
            return;
        lastPlayedTime[id] = now;

        AudioSource src = GetNextSfxSource();
        if (src == null) return;

        bool use3D = force3D && entry.spatial3D;
        src.transform.position = position;
        src.spatialBlend = use3D ? 1f : 0f;
        src.minDistance = Mathf.Max(0.5f, entry.minDistance);
        src.maxDistance = Mathf.Max(src.minDistance + 1f, entry.maxDistance);
        src.pitch = UnityEngine.Random.Range(entry.pitchMin, entry.pitchMax);

        float vol = entry.volume * Mathf.Max(0f, volumeScale) * sfxVolume * masterVolume;
        src.volume = Mathf.Clamp01(vol);
        src.clip = entry.clip;
        src.Play();
    }

    private AudioSource GetNextSfxSource()
    {
        if (sfxPool == null || sfxPool.Length == 0) return null;
        for (int i = 0; i < sfxPool.Length; i++)
        {
            int idx = (sfxPoolIndex + i) % sfxPool.Length;
            if (!sfxPool[idx].isPlaying)
            {
                sfxPoolIndex = (idx + 1) % sfxPool.Length;
                return sfxPool[idx];
            }
        }
        AudioSource fallback = sfxPool[sfxPoolIndex];
        sfxPoolIndex = (sfxPoolIndex + 1) % sfxPool.Length;
        return fallback;
    }

    private void PlayMusicInternal(GameSoundId id, float fadeSeconds)
    {
        if (id == currentMusicId) return;
        if (library == null || !library.TryGetEntry(id, out GameAudioEntry entry) || entry.clip == null) return;

        currentMusicId = id;
        musicUsingA = !musicUsingA;
        AudioSource next = musicUsingA ? musicA : musicB;
        next.clip = entry.clip;
        next.volume = 0f;
        next.Play();

        musicTargetVolume = entry.volume;
        musicFadeDuration = Mathf.Max(0.05f, fadeSeconds);
        musicFadeElapsed = 0f;
    }

    private void StopMusicInternal(float fadeSeconds)
    {
        currentMusicId = GameSoundId.None;
        musicUsingA = !musicUsingA;
        musicTargetVolume = 0f;
        musicFadeDuration = Mathf.Max(0.05f, fadeSeconds);
        musicFadeElapsed = 0f;
    }

    private void PlayAmbienceInternal(GameSoundId id, float fadeSeconds)
    {
        if (id == currentAmbienceId) return;
        if (library == null || !library.TryGetEntry(id, out GameAudioEntry entry) || entry.clip == null) return;

        currentAmbienceId = id;
        ambUsingA = !ambUsingA;
        AudioSource next = ambUsingA ? ambA : ambB;
        next.clip = entry.clip;
        next.volume = 0f;
        next.Play();

        ambTargetVolume = entry.volume;
        ambFadeDuration = Mathf.Max(0.05f, fadeSeconds);
        ambFadeElapsed = 0f;
    }

    private void StopAmbienceInternal(float fadeSeconds)
    {
        currentAmbienceId = GameSoundId.None;
        ambUsingA = !ambUsingA;
        ambTargetVolume = 0f;
        ambFadeDuration = Mathf.Max(0.05f, fadeSeconds);
        ambFadeElapsed = 0f;
    }

    // =========================================================================
    // SCENE & ONLINE MATCH AUTO-HOOKS
    // =========================================================================

    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ApplySceneAudio(scene.name);
    }

    private void ApplySceneAudio(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return;
        string lower = sceneName.ToLowerInvariant();

        if (lower.Contains("menu") || lower.Contains("login") || lower.Contains("lobby"))
        {
            PlayMusicInternal(GameSoundId.BgmMenu, 0.9f);
            StopAmbienceInternal(0.6f);
            return;
        }

        // Gameplay scenes
        PlayMusicInternal(GameSoundId.BgmGameplayStealth, 1.0f);

        // Decide day vs night ambience by directional light intensity or level index
        bool isNight = false;
        if (lower.Contains("warehouse") || lower.Contains("night"))
            isNight = true;
        else if (lower.Contains("offlinelevel_06") || lower.Contains("offlinelevel_07") ||
                 lower.Contains("offlinelevel_08") || lower.Contains("offlinelevel_09") ||
                 lower.Contains("offlinelevel_10"))
            isNight = true;

        PlayAmbienceInternal(isNight ? GameSoundId.AmbOrchardNight : GameSoundId.AmbOrchardDay, 1.2f);
    }

    private NetworkMatchPhase lastSeenPhase = NetworkMatchPhase.NotStarted;

    private void HandleNetworkPhaseChanged(NetworkMatchState state)
    {
        if (state == null) return;
        if (state.Phase == lastSeenPhase) return;
        lastSeenPhase = state.Phase;

        switch (state.Phase)
        {
            case NetworkMatchPhase.Playing:
                Play2D(GameSoundId.MatchStart);
                PlayMusicInternal(GameSoundId.BgmGameplayStealth, 0.8f);
                break;

            case NetworkMatchPhase.Finished:
                StopMusicInternal(0.6f);
                if (state.Outcome == NetworkMatchOutcome.ThievesWin || state.Outcome == NetworkMatchOutcome.OrchardOwnerWins)
                {
                    // Play Victory/Defeat based on local player's role if detectable, otherwise Victory fanfare
                    bool localWon = DidLocalPlayerWin(state.Outcome);
                    Play2D(localWon ? GameSoundId.MatchVictory : GameSoundId.MatchDefeat);
                }
                break;
        }
    }

    private static bool DidLocalPlayerWin(NetworkMatchOutcome outcome)
    {
        NetworkPlayerController[] controllers = FindObjectsByType<NetworkPlayerController>(FindObjectsSortMode.None);
        foreach (NetworkPlayerController ctrl in controllers)
        {
            if (ctrl != null && ctrl.Object != null && ctrl.Object.HasInputAuthority)
            {
                bool isThief = ctrl.IsThief;
                return (isThief && outcome == NetworkMatchOutcome.ThievesWin) ||
                       (!isThief && outcome == NetworkMatchOutcome.OrchardOwnerWins);
            }
        }
        return true;
    }

    private void HandleNetworkThiefCaptured(NetworkMatchState _, int __, string ___) => Play2D(GameSoundId.UiNotify);
    private void HandleNetworkThiefRescued(NetworkMatchState _, int __, int ___) => Play2D(GameSoundId.ThiefRescued);
    private void HandleNetworkThiefEliminated(NetworkMatchState _, int __) => Play2D(GameSoundId.ThiefEliminated);
    private void HandleNetworkGoalReached(NetworkMatchState _, int __, int ___) => Play2D(GameSoundId.MatchGoalReached);

    private void HandleNetworkEscapeAvailable(NetworkMatchState _, string __)
    {
        Play2D(GameSoundId.MatchGoalReached);
        PlayMusicInternal(GameSoundId.BgmGameplayChase, 0.8f);
    }
}
