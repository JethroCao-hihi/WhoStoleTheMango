#if UNITY_EDITOR
using System.IO;
using MangoUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// UI/visual-only builder: URP post-processing for Menu/Lobby, falling mango
/// leaves in Menu, and the red watchtower warning vignette in OfflineCampaignHUD.
/// Re-runnable (idempotent).
/// </summary>
public static class VisualPolishBuilder
{
    const string VfxDir = "Assets/_Project/VFX";
    const string PPDir = "Assets/_Project/PostProcessing";
    const string MenuScene = "Assets/Scenes/phan MInh/MenuScene.unity";
    const string LobbyScene = "Assets/Scenes/phan MInh/LobbyScene.unity";
    const string OfflineHud = "Assets/_Project/Resources/UI_Wood/OfflineCampaignHUD.prefab";

    const string LeafTex = VfxDir + "/T_MangoLeaf.png";
    const string LeafMat = VfxDir + "/M_MangoLeaf.mat";
    const string VignetteTex = VfxDir + "/T_AlertVignette.png";

    [MenuItem("Tools/WhoStoleTheMango/UI/3. Build Visual Polish (PP + Leaves + Alert Vignette)")]
    public static void BuildAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string previous = SceneManager.GetActiveScene().path;

        Directory.CreateDirectory(VfxDir);
        Directory.CreateDirectory(PPDir);
        BuildTextures();
        var leafMat = BuildLeafMaterial();
        var ppMenu = BuildProfile($"{PPDir}/PP_Menu.asset", bloom: 0.38f, contrast: 8f, saturation: 12f, vignette: 0.26f, exposure: 0.05f);
        var ppLobby = BuildProfile($"{PPDir}/PP_Lobby.asset", bloom: 0.3f, contrast: 6f, saturation: 8f, vignette: 0.22f, exposure: 0.03f);

        var menu = EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Single);
        SetupVolume(ppMenu);
        SetupLeaves(leafMat);
        EditorSceneManager.MarkSceneDirty(menu);
        EditorSceneManager.SaveScene(menu);

        var lobby = EditorSceneManager.OpenScene(LobbyScene, OpenSceneMode.Single);
        SetupVolume(ppLobby);
        EditorSceneManager.MarkSceneDirty(lobby);
        EditorSceneManager.SaveScene(lobby);

        SetupAlertVignette();

        if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();
        Debug.Log("[VisualPolish] Done: PP_Menu/PP_Lobby, Menu_FallingMangoLeaves, WatchtowerAlertVignette.");
    }

    // ---------------------------------------------------------------- textures
    static void BuildTextures()
    {
        WritePng(LeafTex, DrawLeaf(256, 128));
        WritePng(VignetteTex, DrawVignette(256));
        AssetDatabase.ImportAsset(LeafTex, ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(VignetteTex, ImportAssetOptions.ForceUpdate);

        var li = (TextureImporter)AssetImporter.GetAtPath(LeafTex);
        li.textureType = TextureImporterType.Default;
        li.alphaIsTransparency = true;
        li.wrapMode = TextureWrapMode.Clamp;
        li.mipmapEnabled = true;
        li.maxTextureSize = 256;
        li.SaveAndReimport();

        var vi = (TextureImporter)AssetImporter.GetAtPath(VignetteTex);
        vi.textureType = TextureImporterType.Sprite;
        vi.spriteImportMode = SpriteImportMode.Single;
        vi.alphaIsTransparency = true;
        vi.wrapMode = TextureWrapMode.Clamp;
        vi.mipmapEnabled = false;
        vi.maxTextureSize = 256;
        vi.SaveAndReimport();
    }

    static void WritePng(string path, Texture2D tex)
    {
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    static Texture2D DrawLeaf(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var dark = new Color(0.16f, 0.42f, 0.13f);
        var light = new Color(0.47f, 0.74f, 0.25f);
        var rib = new Color(0.82f, 0.9f, 0.5f);
        var outline = new Color(0.08f, 0.24f, 0.07f);
        const float u0 = 0.08f, u1 = 0.97f;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float px = (x + 0.5f) / w, py = (y + 0.5f) / h;
            float v = (py - 0.5f);                 // -0.5..0.5 across
            float u = (px - u0) / (u1 - u0);       // 0..1 along the blade
            Color c = Color.clear;
            float aa = 1.5f / h;

            if (u >= 0f && u <= 1f)
            {
                float half = 0.40f * Mathf.Pow(Mathf.Sin(Mathf.PI * u), 0.85f) * (1f - 0.3f * u);
                float edge = half - Mathf.Abs(v);
                if (edge > -aa)
                {
                    float a = Mathf.Clamp01((edge + aa) / (2f * aa));
                    float across = half > 0.0001f ? Mathf.Abs(v) / half : 1f;
                    Color body = Color.Lerp(light, dark, Mathf.SmoothStep(0f, 1f, across));
                    // side veins
                    float vein = Mathf.Repeat((u * 1.0f + Mathf.Abs(v) * 1.6f) * 11f, 1f);
                    if (vein < 0.08f && across < 0.85f) body = Color.Lerp(body, rib, 0.35f);
                    // midrib
                    if (Mathf.Abs(v) < 0.012f + 0.01f * (1f - u)) body = rib;
                    // cartoon outline
                    if (edge < 0.025f) body = Color.Lerp(outline, body, Mathf.Clamp01(edge / 0.025f));
                    c = body; c.a = a;
                }
            }
            else if (u < 0f && px > 0.015f && Mathf.Abs(v) < 0.018f) // petiole
            {
                c = Color.Lerp(outline, rib, 0.4f);
                c.a = 1f;
            }
            tex.SetPixel(x, y, c);
        }
        tex.Apply();
        return tex;
    }

    static Texture2D DrawVignette(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float px = (x + 0.5f) / size, py = (y + 0.5f) / size;
            float d = Mathf.Min(Mathf.Min(px, 1f - px), Mathf.Min(py, 1f - py));
            float a = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d / 0.24f));
            a = Mathf.Pow(a, 1.7f);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        tex.Apply();
        return tex;
    }

    static Material BuildLeafMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(LeafMat);
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, LeafMat); }
        mat.shader = shader;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(LeafTex);
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f);   // transparent
        mat.SetFloat("_Blend", 0f);     // alpha
        mat.SetFloat("_Cull", 0f);      // two-sided
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ------------------------------------------------------------ post process
    static VolumeProfile BuildProfile(string path, float bloom, float contrast, float saturation, float vignette, float exposure)
    {
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        var b = profile.Add<Bloom>(true);
        b.threshold.value = 1.0f;
        b.intensity.value = bloom;
        b.scatter.value = 0.6f;
        b.tint.value = new Color(1f, 0.93f, 0.82f);
        b.highQualityFiltering.value = false;
        b.downscale.value = BloomDownscaleMode.Half;

        var ca = profile.Add<ColorAdjustments>(true);
        ca.postExposure.value = exposure;
        ca.contrast.value = contrast;
        ca.colorFilter.value = new Color(1f, 0.95f, 0.87f);
        ca.saturation.value = saturation;
        ca.hueShift.overrideState = false;

        var v = profile.Add<Vignette>(true);
        v.color.value = new Color(0.25f, 0.12f, 0.04f);
        v.center.overrideState = false;
        v.intensity.value = vignette;
        v.smoothness.value = 0.5f;
        v.rounded.value = false;

        var tm = profile.Add<Tonemapping>(true);
        tm.mode.value = TonemappingMode.Neutral;

        foreach (var comp in profile.components)
        {
            comp.name = comp.GetType().Name;
            comp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(comp, profile);
        }
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    static void SetupVolume(VolumeProfile profile)
    {
        var existing = GameObject.Find("Global Volume (UI PostFX)");
        if (existing != null) Object.DestroyImmediate(existing);
        var go = new GameObject("Global Volume (UI PostFX)");
        var vol = go.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 0f;
        vol.weight = 1f;
        vol.sharedProfile = profile;

        var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
        if (cam != null)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            EditorUtility.SetDirty(data);
        }
    }

    // ------------------------------------------------------------------ leaves
    static void SetupLeaves(Material mat)
    {
        var existing = GameObject.Find("Menu_FallingMangoLeaves");
        if (existing != null) Object.DestroyImmediate(existing);
        var cam = Camera.main;
        if (cam == null) { Debug.LogWarning("[VisualPolish] No main camera in Menu."); return; }

        var go = new GameObject("Menu_FallingMangoLeaves");
        var ct = cam.transform;
        go.transform.position = ct.position + ct.forward * 7.5f + Vector3.up * 4.8f;
        go.transform.rotation = Quaternion.Euler(0f, ct.eulerAngles.y, 0f);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 10f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(13f, 16f);
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(0.55f, 0.8f);
        main.startSizeY = new ParticleSystem.MinMaxCurve(0.28f, 0.4f);
        main.startSizeZ = 1f;
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(1f, 0.9f, 0.6f));
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 40;
        main.playOnAwake = true;

        var em = ps.emission;
        em.rateOverTime = 2.4f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(16f, 0.5f, 7f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.45f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.95f, -0.6f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.55f;
        noise.frequency = 0.35f;
        noise.scrollSpeed = 0.2f;
        noise.damping = true;
        noise.quality = ParticleSystemNoiseQuality.Low;

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.separateAxes = true;
        rot.x = new ParticleSystem.MinMaxCurve(-2.2f, 2.2f);
        rot.y = new ParticleSystem.MinMaxCurve(-1.4f, 1.4f);
        rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(1f, 0.85f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        r.alignment = ParticleSystemRenderSpace.World;
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        ps.Play();
    }

    // -------------------------------------------------------- alert vignette
    static void SetupAlertVignette()
    {
        var root = PrefabUtility.LoadPrefabContents(OfflineHud);
        var old = root.transform.Find("WatchtowerAlertVignette");
        if (old != null) Object.DestroyImmediate(old.gameObject);

        var go = new GameObject("WatchtowerAlertVignette", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(root.transform, false);
        rt.SetAsFirstSibling(); // behind HUD widgets & modals, in front of the 3D world
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var img = go.GetComponent<Image>();
        img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(VignetteTex);
        img.type = Image.Type.Simple;
        img.preserveAspect = false;
        img.raycastTarget = false;
        img.color = new Color(1f, 0.12f, 0.08f, 0f);
        img.enabled = false;

        go.AddComponent<WatchtowerAlertVignetteUI>();

        PrefabUtility.SaveAsPrefabAsset(root, OfflineHud);
        PrefabUtility.UnloadPrefabContents(root);
    }
}
#endif
