using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class GameAudioEntry
{
    public GameSoundId id;
    public AudioClip clip;
    [Range(0f, 1.5f)] public float volume = 0.85f;
    [Range(0.5f, 1.5f)] public float pitchMin = 0.96f;
    [Range(0.5f, 1.5f)] public float pitchMax = 1.04f;
    public bool spatial3D = true;
    public float minDistance = 1.5f;
    public float maxDistance = 28f;
    public float minInterval = 0.05f;
    public GameAudioCategory category = GameAudioCategory.Sfx;
}

/// <summary>
/// Holds all AudioClip mappings for the game.
/// Stored at Assets/Resources/GameAudioLibrary.asset and auto-populated from Assets/Audio/...
/// </summary>
[CreateAssetMenu(fileName = "GameAudioLibrary", menuName = "DOAN3/Audio/Game Audio Library")]
public class GameAudioLibrary : ScriptableObject
{
    public const string ResourcesPath = "GameAudioLibrary";

    [SerializeField] private List<GameAudioEntry> entries = new List<GameAudioEntry>();

    private Dictionary<GameSoundId, GameAudioEntry> lookup;

    public List<GameAudioEntry> Entries => entries;

    private void OnEnable()
    {
        RebuildLookup();
    }

    public void RebuildLookup()
    {
        lookup = new Dictionary<GameSoundId, GameAudioEntry>(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            GameAudioEntry entry = entries[i];
            if (entry != null && entry.id != GameSoundId.None)
                lookup[entry.id] = entry;
        }
    }

    public bool TryGetEntry(GameSoundId id, out GameAudioEntry entry)
    {
        if (lookup == null || lookup.Count == 0)
            RebuildLookup();
        return lookup.TryGetValue(id, out entry) && entry != null;
    }

    public AudioClip GetClip(GameSoundId id)
    {
        return TryGetEntry(id, out GameAudioEntry entry) ? entry.clip : null;
    }
}
