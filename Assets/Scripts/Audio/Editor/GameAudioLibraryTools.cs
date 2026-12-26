#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Automatically creates and synchronizes Assets/Resources/GameAudioLibrary.asset
/// from files inside Assets/Audio/... whenever audio assets are added, moved, or replaced.
/// </summary>
[InitializeOnLoad]
public static class GameAudioLibrarySync
{
    public const string LibraryAssetPath = "Assets/Resources/GameAudioLibrary.asset";
    public const string AudioRootFolder = "Assets/Audio";
    private static readonly string[] SupportedExtensions = { ".wav", ".ogg", ".mp3", ".aiff", ".aif" };

    static GameAudioLibrarySync()
    {
        EditorApplication.delayCall += EnsureLibraryPopulated;
    }

    private static void EnsureLibraryPopulated()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        GameAudioLibrary lib = AssetDatabase.LoadAssetAtPath<GameAudioLibrary>(LibraryAssetPath);
        if (lib == null || lib.Entries.Count < GameSoundCatalog.AllSpecs.Length)
            SyncLibrary(false);
    }

    [MenuItem("Tools/DOAN3 Audio/Sync Audio Library From Assets-Audio")]
    public static void SyncLibraryMenu()
    {
        SyncLibrary(true);
    }

    public static GameAudioLibrary SyncLibrary(bool logSummary)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");

        GameAudioLibrary library = AssetDatabase.LoadAssetAtPath<GameAudioLibrary>(LibraryAssetPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<GameAudioLibrary>();
            AssetDatabase.CreateAsset(library, LibraryAssetPath);
        }

        int foundCount = 0;
        int missingCount = 0;

        foreach (GameSoundSpec spec in GameSoundCatalog.AllSpecs)
        {
            AudioClip clip = FindAudioClip(spec.RelativePathNoExt);
            GameAudioEntry existing = library.Entries.Find(e => e != null && e.id == spec.Id);

            if (existing == null)
            {
                existing = new GameAudioEntry
                {
                    id = spec.Id,
                    clip = clip,
                    volume = spec.DefaultVolume,
                    pitchMin = spec.PitchMin,
                    pitchMax = spec.PitchMax,
                    spatial3D = spec.Is3D,
                    minDistance = 1.5f,
                    maxDistance = spec.MaxDistance,
                    minInterval = spec.MinInterval,
                    category = spec.Category
                };
                library.Entries.Add(existing);
            }
            else
            {
                existing.clip = clip;
                existing.category = spec.Category;
            }

            if (clip != null) foundCount++;
            else missingCount++;
        }

        library.RebuildLookup();
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();

        if (logSummary)
            Debug.Log($"[DOAN3 Audio] Synced GameAudioLibrary: {foundCount}/{GameSoundCatalog.AllSpecs.Length} clips mapped ({missingCount} missing).");

        return library;
    }

    public static AudioClip FindAudioClip(string relativePathNoExt)
    {
        foreach (string ext in SupportedExtensions)
        {
            string fullPath = $"{AudioRootFolder}/{relativePathNoExt}{ext}";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(fullPath);
            if (clip != null)
                return clip;
        }
        return null;
    }
}

public sealed class GameAudioAssetPostprocessor : AssetPostprocessor
{
    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (TouchesAudioFolder(importedAssets) ||
            TouchesAudioFolder(deletedAssets) ||
            TouchesAudioFolder(movedAssets) ||
            TouchesAudioFolder(movedFromAssetPaths))
        {
            EditorApplication.delayCall += () => GameAudioLibrarySync.SyncLibrary(false);
        }
    }

    private static bool TouchesAudioFolder(string[] paths)
    {
        if (paths == null) return false;
        for (int i = 0; i < paths.Length; i++)
        {
            if (!string.IsNullOrEmpty(paths[i]) &&
                paths[i].StartsWith(GameAudioLibrarySync.AudioRootFolder, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}

/// <summary>
/// Editor window allowing the user to preview (Play/Stop) all 47 sounds directly in the Unity Editor,
/// inspect their exact file paths, ping files to replace them, and tune volumes.
/// Open via: Tools -> DOAN3 Audio -> Sound Catalog & Preview
/// </summary>
public sealed class GameAudioPreviewWindow : EditorWindow
{
    private GameAudioLibrary library;
    private Vector2 scrollPos;
    private string searchQuery = string.Empty;
    private int categoryFilterIndex;
    private readonly string[] categoryTabs = { "All", "Thief", "Owner", "Match", "UI", "Music", "Ambience" };

    private static MethodInfo playPreviewMethod;
    private static MethodInfo stopAllPreviewMethod;

    [MenuItem("Tools/DOAN3 Audio/Sound Catalog & Preview")]
    public static void OpenWindow()
    {
        GameAudioPreviewWindow win = GetWindow<GameAudioPreviewWindow>("DOAN3 Sound Catalog");
        win.minSize = new Vector2(720f, 460f);
        win.Show();
    }

    private void OnEnable()
    {
        library = AssetDatabase.LoadAssetAtPath<GameAudioLibrary>(GameAudioLibrarySync.LibraryAssetPath);
        if (library == null)
            library = GameAudioLibrarySync.SyncLibrary(false);
        CacheAudioUtilMethods();
    }

    private void OnDisable()
    {
        StopAllPreviewClips();
    }

    private static void CacheAudioUtilMethods()
    {
        if (playPreviewMethod != null && stopAllPreviewMethod != null) return;
        Assembly unityEditorAssembly = typeof(AudioImporter).Assembly;
        Type audioUtilClass = unityEditorAssembly.GetType("UnityEditor.AudioUtil");
        if (audioUtilClass == null) return;

        playPreviewMethod = audioUtilClass.GetMethod(
            "PlayPreviewClip",
            BindingFlags.Static | BindingFlags.Public,
            null,
            new[] { typeof(AudioClip), typeof(int), typeof(bool) },
            null);

        stopAllPreviewMethod = audioUtilClass.GetMethod(
            "StopAllPreviewClips",
            BindingFlags.Static | BindingFlags.Public);
    }

    private static void PlayPreviewClip(AudioClip clip, bool loop)
    {
        if (clip == null) return;
        CacheAudioUtilMethods();
        StopAllPreviewClips();
        playPreviewMethod?.Invoke(null, new object[] { clip, 0, loop });
    }

    private static void StopAllPreviewClips()
    {
        CacheAudioUtilMethods();
        stopAllPreviewMethod?.Invoke(null, null);
    }

    private void OnGUI()
    {
        if (library == null)
            library = GameAudioLibrarySync.SyncLibrary(false);

        EditorGUILayout.Space(6);
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        if (GUILayout.Button("Sync Assets/Audio", EditorStyles.toolbarButton, GUILayout.Width(130)))
            library = GameAudioLibrarySync.SyncLibrary(true);
        if (GUILayout.Button("■ Stop Preview", EditorStyles.toolbarButton, GUILayout.Width(100)))
            StopAllPreviewClips();
        if (GUILayout.Button("Ping Library Asset", EditorStyles.toolbarButton, GUILayout.Width(120)) && library != null)
            EditorGUIUtility.PingObject(library);
        GUILayout.FlexibleSpace();
        GUILayout.Label("Tìm:", GUILayout.Width(30));
        searchQuery = EditorGUILayout.TextField(searchQuery, EditorStyles.toolbarSearchField, GUILayout.Width(200));
        EditorGUILayout.EndHorizontal();

        categoryFilterIndex = GUILayout.Toolbar(categoryFilterIndex, categoryTabs);
        EditorGUILayout.Space(4);

        EditorGUILayout.HelpBox(
            "Bấm ▶ để nghe thử trực tiếp. Muốn thay âm thanh nào, bấm 'File' để mở đúng file trong Assets/Audio/... rồi ghi đè file mới cùng tên (.wav / .ogg / .mp3).",
            MessageType.Info);

        scrollPos = EditorGUILayout.BeginScrollView(scrollPos);
        string selectedCat = categoryTabs[categoryFilterIndex];
        string q = searchQuery.Trim().ToLowerInvariant();

        int idx = 0;
        foreach (GameSoundSpec spec in GameSoundCatalog.AllSpecs)
        {
            idx++;
            if (categoryFilterIndex > 0 && !string.Equals(spec.CategoryLabel, selectedCat, StringComparison.OrdinalIgnoreCase))
                continue;

            if (!string.IsNullOrEmpty(q) &&
                !spec.RelativePathNoExt.ToLowerInvariant().Contains(q) &&
                !spec.Description.ToLowerInvariant().Contains(q) &&
                !spec.Id.ToString().ToLowerInvariant().Contains(q))
                continue;

            library.TryGetEntry(spec.Id, out GameAudioEntry entry);
            AudioClip clip = entry != null ? entry.clip : null;

            EditorGUILayout.BeginHorizontal("box");
            GUILayout.Label($"#{idx:00}", GUILayout.Width(30));

            GUI.enabled = clip != null;
            if (GUILayout.Button("▶", GUILayout.Width(28)))
                PlayPreviewClip(clip, false);
            GUI.enabled = true;

            EditorGUILayout.BeginVertical(GUILayout.Width(230));
            EditorGUILayout.LabelField(spec.Description, EditorStyles.boldLabel);
            string displayPath = clip != null ? AssetDatabase.GetAssetPath(clip) : $"Assets/Audio/{spec.RelativePathNoExt}.*";
            EditorGUILayout.LabelField(displayPath, EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();

            GUILayout.Label(spec.Is3D ? "3D" : "2D", GUILayout.Width(28));

            if (entry != null)
            {
                EditorGUI.BeginChangeCheck();
                float newVol = EditorGUILayout.Slider(entry.volume, 0f, 1.2f, GUILayout.Width(130));
                if (EditorGUI.EndChangeCheck())
                {
                    Undo.RecordObject(library, "Change Audio Volume");
                    entry.volume = newVol;
                    EditorUtility.SetDirty(library);
                }
            }

            if (clip != null)
            {
                if (GUILayout.Button("File", GUILayout.Width(48)))
                {
                    EditorGUIUtility.PingObject(clip);
                    Selection.activeObject = clip;
                }
            }
            else
            {
                GUI.color = Color.red;
                GUILayout.Label("MISSING", GUILayout.Width(60));
                GUI.color = Color.white;
            }

            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.EndScrollView();
    }
}
#endif
