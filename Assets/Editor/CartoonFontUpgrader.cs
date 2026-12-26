#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

/// <summary>
/// UI-only tool: builds Baloo 2 / Nunito TMP SDF font assets (Vietnamese ready)
/// and swaps every LiberationSans TMP text in the project UI scenes/prefabs.
/// Baloo 2  -> titles, headers, buttons, big numbers.
/// Nunito   -> body / small text, input fields.
/// </summary>
public static class CartoonFontUpgrader
{
    const string FontDir = "Assets/_Project/Fonts";
    const string LiberationGuid = "8f586378b4e144a9851e7b34d9b748ee";

    static readonly string[] Prefabs =
    {
        "Assets/Prefabs/UI/RoleHUD.prefab",
        "Assets/_Project/Resources/UI_Wood/OfflineCampaignHUD.prefab",
    };

    static readonly string[] Scenes =
    {
        "Assets/Scenes/phan MInh/LoginScene.unity",
        "Assets/Scenes/phan MInh/MenuScene.unity",
        "Assets/Scenes/phan MInh/LobbyScene.unity",
        "Assets/Scenes/phan MInh/GameScene.unity",
    };

    static readonly Regex TitleName = new Regex("title|header|heading|logo|banner|tieude|tieu_de", RegexOptions.IgnoreCase);

    public static TMP_FontAsset BalooExtraBold => Load("Baloo2-ExtraBold SDF");
    public static TMP_FontAsset BalooBold => Load("Baloo2-Bold SDF");
    public static TMP_FontAsset NunitoBold => Load("Nunito-Bold SDF");
    public static TMP_FontAsset NunitoSemiBold => Load("Nunito-SemiBold SDF");

    static TMP_FontAsset Load(string n) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"{FontDir}/{n}.asset");

    [MenuItem("Tools/WhoStoleTheMango/UI/1. Build Cartoon Font Assets")]
    public static void BuildFontAssets()
    {
        var liberation = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(LiberationGuid));
        string chars = CharacterSet();
        foreach (var name in new[] { "Baloo2-ExtraBold", "Baloo2-Bold", "Nunito-Bold", "Nunito-SemiBold" })
        {
            string assetPath = $"{FontDir}/{name} SDF.asset";
            var font = AssetDatabase.LoadAssetAtPath<Font>($"{FontDir}/{name}.ttf");
            if (font == null) { Debug.LogError($"[FontUpgrader] Missing {name}.ttf"); continue; }
            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath) != null) AssetDatabase.DeleteAsset(assetPath);

            var fa = TMP_FontAsset.CreateFontAsset(font, 72, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = $"{name} SDF";
            fa.TryAddCharacters(chars, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log($"[FontUpgrader] {name} missing glyphs: {missing}");
            if (liberation != null) fa.fallbackFontAssetTable = new List<TMP_FontAsset> { liberation };

            AssetDatabase.CreateAsset(fa, assetPath);
            for (int i = 0; i < fa.atlasTextures.Length; i++)
            {
                fa.atlasTextures[i].name = $"{name} Atlas {i}";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[i], fa);
            }
            fa.material.name = $"{name} SDF Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            EditorUtility.SetDirty(fa);
        }

        // Chain: Nunito -> Baloo -> LiberationSans so no tofu ever shows.
        var nb = NunitoBold; var bb = BalooBold;
        if (nb != null && bb != null && liberation != null)
        {
            nb.fallbackFontAssetTable = new List<TMP_FontAsset> { bb, liberation };
            NunitoSemiBold.fallbackFontAssetTable = new List<TMP_FontAsset> { bb, liberation };
            EditorUtility.SetDirty(nb); EditorUtility.SetDirty(NunitoSemiBold);
        }

        // Default font for newly created TMP texts.
        var settings = TMP_Settings.instance;
        if (settings != null && nb != null)
        {
            var so = new SerializedObject(settings);
            so.FindProperty("m_defaultFontAsset").objectReferenceValue = nb;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[FontUpgrader] Font assets built.");
    }

    static string CharacterSet()
    {
        var sb = new StringBuilder();
        for (int c = 32; c < 127; c++) sb.Append((char)c);
        sb.Append("ÀÁÂÃÈÉÊÌÍÒÓÔÕÙÚÝàáâãèéêìíòóôõùúýĂăĐđĨĩŨũƠơƯư");
        for (int c = 0x1EA0; c <= 0x1EF9; c++) sb.Append((char)c);
        sb.Append("•–—…“”‘’«»×÷°±©®™€£¥·¿¡");
        return sb.ToString();
    }

    [MenuItem("Tools/WhoStoleTheMango/UI/2. Swap LiberationSans -> Baloo2/Nunito")]
    public static void SwapAll()
    {
        if (BalooExtraBold == null || NunitoBold == null) { Debug.LogError("[FontUpgrader] Run step 1 first."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string previous = SceneManager.GetActiveScene().path;
        var report = new StringBuilder();

        foreach (var p in Prefabs)
        {
            var root = PrefabUtility.LoadPrefabContents(p);
            int n = SwapIn(root.GetComponentsInChildren<TMP_Text>(true));
            PrefabUtility.SaveAsPrefabAsset(root, p);
            PrefabUtility.UnloadPrefabContents(root);
            report.AppendLine($"{p}: {n}");
        }

        foreach (var s in Scenes)
        {
            var scene = EditorSceneManager.OpenScene(s, OpenSceneMode.Single);
            var list = new List<TMP_Text>();
            foreach (var go in scene.GetRootGameObjects()) list.AddRange(go.GetComponentsInChildren<TMP_Text>(true));
            int n = SwapIn(list);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report.AppendLine($"{s}: {n}");
        }

        if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        Debug.Log("[FontUpgrader] Swapped TMP fonts:\n" + report);
    }

    static bool IsLiberation(TMP_FontAsset f)
    {
        if (f == null) return false;
        return AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out string guid, out long _) && guid == LiberationGuid;
    }

    static int SwapIn(IEnumerable<TMP_Text> texts)
    {
        int count = 0;
        foreach (var t in texts)
        {
            if (!IsLiberation(t.font)) continue;
            var target = Pick(t, out bool heavy);
            t.font = target;
            t.fontSharedMaterial = target.material;
            if (heavy) t.fontStyle &= ~FontStyles.Bold; // Baloo 2 is already heavy; avoid fake-bold blobs
            EditorUtility.SetDirty(t);
            if (PrefabUtility.IsPartOfPrefabInstance(t)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            count++;
        }
        return count;
    }

    static TMP_FontAsset Pick(TMP_Text t, out bool heavy)
    {
        heavy = true;
        if (t.GetComponentInParent<TMP_InputField>(true) != null) { heavy = false; return NunitoBold; }
        float size = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
        // Long descriptive copy (card descriptions, hints) stays readable in Nunito even inside buttons.
        bool longCopy = !string.IsNullOrEmpty(t.text) && t.text.Length > 40 && size < 32f;
        if (!longCopy && (t.GetComponentInParent<Button>(true) != null || t.GetComponentInParent<Toggle>(true) != null)) return BalooExtraBold;
        if (TitleName.IsMatch(t.gameObject.name) || size >= 44f) return BalooExtraBold;
        if (size >= 32f) return BalooBold;
        heavy = false;
        return size < 22f ? NunitoSemiBold : NunitoBold;
    }
}
#endif
