using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MangoThiefAI;
using OfflineCampaign;
using ThiefPlayer;

namespace ScriptDuong.EditorTools
{
    public static class ReplaceThiefCartModelTool
    {
        private const string CartFbxPath = "Assets/Sprite/old-wooden-cart/source/Telega 2.fbx";
        private const string CartTexturesDir = "Assets/Sprite/old-wooden-cart/textures";
        private const string CartMatDir = "Assets/Sprite/old-wooden-cart/Materials";
        private const string CartMatPath = CartMatDir + "/OldWoodenCart_Mat.mat";
        private const string BeaconBeamMatPath = "Assets/Material/CartBeaconBeam_Mat.mat";
        private const string BeaconGroundMatPath = "Assets/Material/CartBeaconGround_Mat.mat";
        private const string ThiefPlayerPrefabPath = "Assets/Prefabs/Thief_Player.prefab";

        // Realistic wooden hand-cart target footprint (longest horizontal dimension including handles)
        private const float TargetCartLength = 3.65f;
        private const float CartPitchFix = -90f;
        private const float CartYawOffset = -30f;

        // Open playable spot right inside the South entrance fence (replaces old buried-in-boulder (20, y, -58))
        private static readonly Vector3 OldBuriedCartPos = new Vector3(20f, 2.36f, -58f);
        private static readonly Vector2 NewPlayableCartXZ = new Vector2(7.5f, -42.5f);

        private static readonly string[] TargetScenePaths =
        {
            "Assets/Scenes/MangoOrchardMap.unity",
            "Assets/Scenes/OfflineLevels/OfflineLevel_01.unity",
            "Assets/Scenes/OfflineLevels/OfflineLevel_02.unity",
            "Assets/Scenes/OfflineLevels/OfflineLevel_03.unity",
            "Assets/Scenes/OfflineLevels/OfflineLevel_04.unity",
            "Assets/Scenes/OfflineLevels/OfflineLevel_05.unity",
            "Assets/Scenes/OfflineLevels/OfflineLevel_06.unity",
            "Assets/Scenes/OfflineLevels/OfflineLevel_07.unity",
            "Assets/Scenes/OfflineLevels/OfflineLevel_08.unity",
            "Assets/Scenes/OfflineLevels/OfflineLevel_09.unity",
            "Assets/Scenes/OfflineLevels/OfflineLevel_10.unity"
        };

        [MenuItem("Tools/Offline Campaign/Replace ThiefCart With Wooden Cart & Setup Beacon")]
        public static void ReplaceCartAndSetupBeaconAllScenes()
        {
            Material cartMat = EnsureCartMaterial();
            Material beaconMat = EnsureShaderMaterial(BeaconBeamMatPath, "Custom/CartBeaconBeam");
            Material groundMat = EnsureShaderMaterial(BeaconGroundMatPath, "Custom/SearchlightGroundPool");

            GameObject cartPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CartFbxPath);
            if (cartPrefab == null)
            {
                Debug.LogError($"[ReplaceThiefCart] Could not load FBX at '{CartFbxPath}'.");
                return;
            }

            UpdateThiefPlayerPrefabDefaults();

            string originalScenePath = SceneManager.GetActiveScene().path;
            int scenesUpdated = 0;
            int cartsUpdated = 0;

            foreach (string scenePath in TargetScenePaths)
            {
                if (!File.Exists(scenePath))
                {
                    Debug.LogWarning($"[ReplaceThiefCart] Scene not found, skipping: {scenePath}");
                    continue;
                }

                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                bool modified = false;

                int cartCount = ReplaceCartsInLoadedScene(cartPrefab, cartMat, beaconMat, groundMat);
                if (cartCount > 0)
                {
                    cartsUpdated += cartCount;
                    modified = true;
                }

                if (UpdateCampaignCarryLimitsInLoadedScene())
                    modified = true;

                if (modified)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    scenesUpdated++;
                    Debug.Log($"[ReplaceThiefCart] Updated {cartCount} cart(s) and carry config in {scenePath}");
                }
            }

            if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[ReplaceThiefCart] Completed! Updated {cartsUpdated} ThiefCart(s) across {scenesUpdated} scenes.");
        }

        private static int ReplaceCartsInLoadedScene(
            GameObject cartPrefab,
            Material cartMat,
            Material beaconMat,
            Material groundMat)
        {
            ThiefCart[] carts = Object.FindObjectsByType<ThiefCart>();
            int updated = 0;

            foreach (ThiefCart cart in carts)
            {
                if (cart == null) continue;
                Transform root = cart.transform;

                // Relocate cart out of the old boulder/behind-fence spot (20, y, -58) onto flat playable ground
                Vector2 rootXZ = new Vector2(root.position.x, root.position.z);
                Vector2 oldXZ = new Vector2(OldBuriedCartPos.x, OldBuriedCartPos.z);
                if (Vector2.Distance(rootXZ, oldXZ) < 4f)
                {
                    float groundY = root.position.y;
                    Terrain terrain = Terrain.activeTerrain;
                    if (terrain != null)
                    {
                        Vector3 probe = new Vector3(NewPlayableCartXZ.x, 0f, NewPlayableCartXZ.y);
                        groundY = terrain.SampleHeight(probe) + terrain.transform.position.y;
                    }
                    root.position = new Vector3(NewPlayableCartXZ.x, groundY, NewPlayableCartXZ.y);
                    root.rotation = Quaternion.identity;
                }

                // Clean up placeholder cube and any previous generated cart/beacon children
                string[] toRemove =
                {
                    "Cart_CrateVisual",
                    "Cart_ModelVisual",
                    "Cart_Collider",
                    "Cart_SkyBeacon"
                };
                foreach (string childName in toRemove)
                {
                    Transform existing = root.Find(childName);
                    while (existing != null)
                    {
                        Object.DestroyImmediate(existing.gameObject);
                        existing = root.Find(childName);
                    }
                }

                // Instantiate the wooden cart FBX and lay it flat on its wheels
                GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(cartPrefab);
                if (modelInst == null) modelInst = Object.Instantiate(cartPrefab);
                modelInst.name = "Cart_ModelVisual";
                modelInst.transform.SetParent(root, false);
                modelInst.transform.localPosition = Vector3.zero;
                modelInst.transform.localRotation = Quaternion.Euler(0f, CartYawOffset, 0f) * Quaternion.Euler(CartPitchFix, 0f, 0f);
                modelInst.transform.localScale = Vector3.one;

                // Remove any stray colliders/cameras/lights imported inside the FBX
                foreach (Collider c in modelInst.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(c);
                foreach (Camera cam in modelInst.GetComponentsInChildren<Camera>(true))
                    Object.DestroyImmediate(cam);
                foreach (Light l in modelInst.GetComponentsInChildren<Light>(true))
                    Object.DestroyImmediate(l);

                MeshRenderer[] renderers = modelInst.GetComponentsInChildren<MeshRenderer>(true);
                foreach (MeshRenderer mr in renderers)
                {
                    if (cartMat != null)
                        mr.sharedMaterial = cartMat;
                }

                // Measure bounds and normalize scale + ground alignment
                if (renderers.Length > 0)
                {
                    Bounds rawBounds = CalculateCombinedBounds(renderers);
                    float maxHoriz = Mathf.Max(0.01f, Mathf.Max(rawBounds.size.x, rawBounds.size.z));
                    float uniformScale = TargetCartLength / maxHoriz;
                    modelInst.transform.localScale = Vector3.one * uniformScale;

                    Bounds scaledBounds = CalculateCombinedBounds(renderers);
                    // Center horizontally on ThiefCart root and place wheels flush on ground (root.position.y)
                    Vector3 offsetWorld = new Vector3(
                        root.position.x - scaledBounds.center.x,
                        root.position.y - scaledBounds.min.y,
                        root.position.z - scaledBounds.center.z);
                    modelInst.transform.position += offsetWorld;

                    Bounds finalBounds = CalculateCombinedBounds(renderers);
                    Debug.Log($"[ReplaceThiefCart] '{cart.name}' raw={rawBounds.size:F2} -> scale={uniformScale:F3} -> final={finalBounds.size:F2}");

                    // Add a clean fitted BoxCollider around the cart body
                    GameObject colGo = new GameObject("Cart_Collider");
                    colGo.transform.SetParent(root, false);
                    colGo.transform.localPosition = Vector3.zero;
                    colGo.transform.localRotation = Quaternion.identity;
                    BoxCollider box = colGo.AddComponent<BoxCollider>();
                    box.center = root.InverseTransformPoint(finalBounds.center);
                    box.size = new Vector3(
                        Mathf.Max(0.5f, finalBounds.size.x * 0.82f),
                        Mathf.Max(0.5f, finalBounds.size.y * 0.90f),
                        Mathf.Max(0.5f, finalBounds.size.z * 0.82f));
                }

                // Configure ThiefCart beacon and delivery zone
                cart.deliveryRadius = 3.5f;
                cart.enableCarryBeacon = true;
                cart.beaconMaterial = beaconMat;
                cart.groundRingMaterial = groundMat;
                cart.beaconHeight = 46f;
                cart.beaconOuterRadius = 1.25f;
                cart.beaconInnerRadius = 0.40f;
                cart.groundRingRadius = 3.2f;
                cart.enableBeaconLight = true;

                EditorUtility.SetDirty(cart);
                updated++;
            }

            return updated;
        }

        private static bool UpdateCampaignCarryLimitsInLoadedScene()
        {
            OfflineCampaignManager mgr = Object.FindAnyObjectByType<OfflineCampaignManager>();
            if (mgr == null || mgr.levels == null || mgr.levels.Length == 0)
                return false;

            OfflineLevelConfig[] defaults = OfflineLevelConfig.CreateDefault10Levels();
            for (int i = 0; i < mgr.levels.Length; i++)
            {
                OfflineLevelConfig cfg = mgr.levels[i];
                if (cfg == null) continue;
                cfg.maxCarryMangoes = OfflineLevelConfig.GetDefaultCarryLimit(cfg.levelNumber);
                if (cfg.levelNumber == 1 && defaults.Length > 0)
                    cfg.description = defaults[0].description;
            }

            EditorUtility.SetDirty(mgr);
            return true;
        }

        private static void UpdateThiefPlayerPrefabDefaults()
        {
            if (!File.Exists(ThiefPlayerPrefabPath)) return;

            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(ThiefPlayerPrefabPath);
            if (prefabRoot == null) return;

            bool dirty = false;
            ThiefPlayerController controller = prefabRoot.GetComponent<ThiefPlayerController>();
            if (controller != null && controller.defaultCapacityIfUnlimited != 3)
            {
                controller.defaultCapacityIfUnlimited = 3;
                dirty = true;
            }

            ThiefInventory inv = prefabRoot.GetComponent<ThiefInventory>();
            if (inv != null && inv.capacity == 0)
            {
                inv.capacity = 3;
                dirty = true;
            }

            if (dirty)
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, ThiefPlayerPrefabPath);

            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        private static Bounds CalculateCombinedBounds(MeshRenderer[] renderers)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static Material EnsureCartMaterial()
        {
            if (!AssetDatabase.IsValidFolder(CartMatDir))
            {
                AssetDatabase.CreateFolder("Assets/Sprite/old-wooden-cart", "Materials");
            }

            string normalPath = CartTexturesDir + "/Telega_Normal_DirectX.png";
            TextureImporter normImporter = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (normImporter != null && normImporter.textureType != TextureImporterType.NormalMap)
            {
                normImporter.textureType = TextureImporterType.NormalMap;
                normImporter.SaveAndReimport();
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(CartMatPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, CartMatPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(CartTexturesDir + "/Telega_Base_Color.png");
            Texture2D normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            Texture2D metallicMap = AssetDatabase.LoadAssetAtPath<Texture2D>(CartTexturesDir + "/Telega_Metallic.png");
            Texture2D aoMap = AssetDatabase.LoadAssetAtPath<Texture2D>(CartTexturesDir + "/Telega_Mixed_AO.png");

            if (baseMap != null) mat.SetTexture("_BaseMap", baseMap);
            mat.SetColor("_BaseColor", Color.white);

            if (normalMap != null)
            {
                mat.SetTexture("_BumpMap", normalMap);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (metallicMap != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallicMap);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            mat.SetFloat("_Metallic", 0.25f);
            mat.SetFloat("_Smoothness", 0.28f);

            if (aoMap != null)
            {
                mat.SetTexture("_OcclusionMap", aoMap);
                mat.SetFloat("_OcclusionStrength", 1.0f);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureShaderMaterial(string matPath, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[ReplaceThiefCart] Shader '{shaderName}' not found yet.");
                return null;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
