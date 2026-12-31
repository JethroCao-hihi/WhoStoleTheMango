using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GardenOwnerAI;

namespace ScriptDuong.EditorTools
{
    public static class ReplaceWatchtowersWithSearchlightTool
    {
        private const string WatchtowerFbxPath = "Assets/Sprite/watchtower/source/Watchtower.fbx";
        private const string SearchlightFbxPath = "Assets/Sprite/old-searchlight/source/searchlight/searchlight.fbx";
        private const string TexturesDir = "Assets/Sprite/old-searchlight/textures";
        private const string SearchlightMatDir = "Assets/Sprite/old-searchlight/Materials";
        private const string SearchlightMatPath = SearchlightMatDir + "/OldSearchlight_Mat.mat";
        private const string BeamMatPath = "Assets/Material/SearchlightBeam_Mat.mat";
        private const string PoolMatPath = "Assets/Material/SearchlightGroundPool_Mat.mat";

        // Mounted searchlight size on top of the watchtower railing/platform
        private const float MountedSearchlightHeight = 1.35f;
        private const float DefaultModelYawOffset = 90f;
        private static readonly Vector3 DefaultMountLocalPos = new Vector3(0f, 5.45f, 1.35f);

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

        [MenuItem("Tools/Watchtower/Restore Watchtowers & Mount Old Searchlight Lamp")]
        public static void RestoreWatchtowersAndMountSearchlightAllScenes()
        {
            Material searchlightMat = EnsureSearchlightMaterial();
            Material beamMat = EnsureShaderMaterial(BeamMatPath, "Custom/SearchlightBeam");
            Material poolMat = EnsureShaderMaterial(PoolMatPath, "Custom/SearchlightGroundPool");

            GameObject watchtowerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WatchtowerFbxPath);
            GameObject searchlightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SearchlightFbxPath);
            if (watchtowerPrefab == null || searchlightPrefab == null)
            {
                Debug.LogError($"[WatchtowerSearchlight] Missing prefab: watchtower={watchtowerPrefab != null}, searchlight={searchlightPrefab != null}");
                return;
            }

            string originalScenePath = SceneManager.GetActiveScene().path;
            int scenesUpdated = 0;
            int towersUpdated = 0;

            foreach (string scenePath in TargetScenePaths)
            {
                if (!File.Exists(scenePath))
                {
                    Debug.LogWarning($"[WatchtowerSearchlight] Scene not found, skipping: {scenePath}");
                    continue;
                }

                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                int count = UpdateLoadedScene(watchtowerPrefab, searchlightPrefab, searchlightMat, beamMat, poolMat);
                if (count > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    scenesUpdated++;
                    towersUpdated += count;
                    Debug.Log($"[WatchtowerSearchlight] Restored {count} watchtowers with mounted searchlight in {scenePath}");
                }
            }

            if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
            {
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[WatchtowerSearchlight] Completed! Updated {towersUpdated} watchtowers across {scenesUpdated} scenes.");
        }

        private static int UpdateLoadedScene(
            GameObject watchtowerPrefab,
            GameObject searchlightPrefab,
            Material searchlightMat,
            Material beamMat,
            Material poolMat)
        {
            int obstacleLayer = LayerMask.NameToLayer("GardenObstacle");
            if (obstacleLayer < 0) obstacleLayer = 0;

            // Remove old hanging TowerLamp_01..04 from 02_Lamps since they are replaced by the searchlight
            GameObject lampsGroup = GameObject.Find("Orchard_Environment/02_Lamps");
            if (lampsGroup != null)
            {
                for (int i = lampsGroup.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = lampsGroup.transform.GetChild(i);
                    if (child.name.StartsWith("TowerLamp_"))
                    {
                        Object.DestroyImmediate(child.gameObject);
                    }
                }
            }

            WatchtowerAlert[] alerts = Object.FindObjectsByType<WatchtowerAlert>(FindObjectsSortMode.None);
            int updated = 0;

            foreach (WatchtowerAlert alert in alerts)
            {
                if (alert == null) continue;
                Transform root = alert.transform;

                // Clean up previous searchlight/watchtower children before rebuilding cleanly
                string[] toRemove =
                {
                    "Watchtower",
                    "Plane",
                    "Watchtower_SearchlightModel",
                    "Watchtower_GroundPool"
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

                // 1. Restore original Watchtower.fbx mesh children (Watchtower + disabled Plane)
                GameObject wtInst = (GameObject)PrefabUtility.InstantiatePrefab(watchtowerPrefab);
                if (wtInst == null) wtInst = Object.Instantiate(watchtowerPrefab);
                wtInst.transform.SetParent(root, false);
                wtInst.transform.localPosition = Vector3.zero;
                wtInst.transform.localRotation = Quaternion.identity;
                wtInst.transform.localScale = Vector3.one;

                // Unpack so we can keep the exact original Watchtower child structure under Watchtower_01..04
                if (PrefabUtility.IsPartOfPrefabInstance(wtInst))
                    PrefabUtility.UnpackPrefabInstance(wtInst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

                for (int i = wtInst.transform.childCount - 1; i >= 0; i--)
                {
                    Transform wtChild = wtInst.transform.GetChild(i);
                    wtChild.SetParent(root, true);
                    wtChild.gameObject.layer = obstacleLayer;

                    if (wtChild.name == "Plane")
                    {
                        wtChild.gameObject.SetActive(false);
                    }
                    else
                    {
                        if (wtChild.GetComponent<MeshFilter>() != null && wtChild.GetComponent<MeshCollider>() == null)
                            wtChild.gameObject.AddComponent<MeshCollider>();
                    }
                }
                Object.DestroyImmediate(wtInst);

                // 2. Mount the new old-searchlight model on top of the watchtower platform front edge
                GameObject pivotGo = new GameObject("Watchtower_SearchlightModel");
                pivotGo.layer = obstacleLayer;
                pivotGo.transform.SetParent(root, false);
                pivotGo.transform.localPosition = DefaultMountLocalPos;
                pivotGo.transform.localRotation = Quaternion.Euler(0f, DefaultModelYawOffset, 0f);
                pivotGo.transform.localScale = Vector3.one;

                GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(searchlightPrefab);
                if (modelInst == null) modelInst = Object.Instantiate(searchlightPrefab);
                modelInst.name = "OldSearchlight_Mesh";
                modelInst.transform.SetParent(pivotGo.transform, false);
                modelInst.transform.localPosition = Vector3.zero;
                modelInst.transform.localScale = Vector3.one;

                foreach (Transform t in modelInst.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = obstacleLayer;

                MeshRenderer[] renderers = modelInst.GetComponentsInChildren<MeshRenderer>(true);
                foreach (MeshRenderer mr in renderers)
                {
                    if (searchlightMat != null)
                        mr.sharedMaterial = searchlightMat;
                }

                if (renderers.Length > 0)
                {
                    Bounds b = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++)
                        b.Encapsulate(renderers[i].bounds);

                    float currentHeight = Mathf.Max(0.01f, b.size.y);
                    float uniformScale = MountedSearchlightHeight / currentHeight;
                    modelInst.transform.localScale = Vector3.one * uniformScale;

                    // Sit the searchlight base flush on pivotGo.transform.position.y
                    Bounds scaledB = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++)
                        scaledB.Encapsulate(renderers[i].bounds);

                    float yOffsetWorld = pivotGo.transform.position.y - scaledB.min.y;
                    modelInst.transform.position += new Vector3(0f, yOffsetWorld, 0f);
                }

                // 3. Configure WatchtowerAlert for mounted searchlight + guard on platform
                alert.searchlightHead = pivotGo.transform;
                alert.modelYawOffset = DefaultModelYawOffset;
                alert.spawnGuardVisual = true;
                alert.guardPlatformHeight = 5.45f;
                alert.headLensHeightOffset = MountedSearchlightHeight * 0.68f;
                alert.eyeHeight = DefaultMountLocalPos.y + alert.headLensHeightOffset;
                alert.lensForwardOffset = 0.45f;
                alert.fovAngle = 32f;
                alert.sweepRotation = true;
                alert.sweepAngle = 48f;
                alert.minPitchAngle = 16f;
                alert.maxPitchAngle = 36f;
                alert.pitchSweepRatio = 0.53f;
                alert.scanInterval = 0.12f;
                alert.alertCooldown = 2.5f;
                alert.alertTrackDuration = 1.6f;
                alert.idleLightIntensity = 260f;
                alert.alertLightIntensity = 420f;
                alert.idleLightColor = new Color(1f, 0.90f, 0.62f, 1f);
                alert.alertLightColor = new Color(1f, 0.20f, 0.16f, 1f);
                alert.beamMaterial = beamMat;
                alert.groundPoolMaterial = poolMat;
                alert.showVolumetricBeam = true;
                alert.showGroundPool = true;

                // 4. Configure Spot Light at the searchlight lens
                Transform lightTr = root.Find("Watchtower_SearchLight");
                Light spot = lightTr != null ? lightTr.GetComponent<Light>() : null;
                if (spot == null)
                {
                    GameObject lgo = new GameObject("Watchtower_SearchLight");
                    lgo.transform.SetParent(root, false);
                    spot = lgo.AddComponent<Light>();
                }
                spot.transform.localPosition = new Vector3(
                    DefaultMountLocalPos.x,
                    DefaultMountLocalPos.y + alert.headLensHeightOffset,
                    DefaultMountLocalPos.z + alert.lensForwardOffset);
                spot.transform.localRotation = Quaternion.Euler(24f, 0f, 0f);
                spot.type = LightType.Spot;
                spot.spotAngle = alert.fovAngle;
                spot.innerSpotAngle = alert.fovAngle * 0.62f;
                spot.range = alert.detectionRange + 10f;
                spot.intensity = alert.idleLightIntensity;
                spot.color = alert.idleLightColor;
                spot.shadows = LightShadows.None;
                spot.enabled = alert.watchtowerActive;
                alert.searchLight = spot;

                Transform oldBeam = spot.transform.Find("Watchtower_BeamMesh");
                if (oldBeam != null)
                    Object.DestroyImmediate(oldBeam.gameObject);

                EditorUtility.SetDirty(alert);
                updated++;
            }

            return updated;
        }

        private static Material EnsureSearchlightMaterial()
        {
            if (!AssetDatabase.IsValidFolder(SearchlightMatDir))
            {
                AssetDatabase.CreateFolder("Assets/Sprite/old-searchlight", "Materials");
            }

            string normalPath = TexturesDir + "/base_material_Normal_OpenGL.png";
            TextureImporter normImporter = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (normImporter != null && normImporter.textureType != TextureImporterType.NormalMap)
            {
                normImporter.textureType = TextureImporterType.NormalMap;
                normImporter.SaveAndReimport();
            }

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SearchlightMatPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, SearchlightMatPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/base_material_Base_color.png");
            Texture2D normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            Texture2D metallicMap = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/base_material_Metallic.png");
            Texture2D aoMap = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/base_material_Mixed_AO.png");
            Texture2D emissiveMap = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturesDir + "/base_material_Emissive.png");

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
            mat.SetFloat("_Metallic", 0.65f);
            mat.SetFloat("_Smoothness", 0.55f);

            if (aoMap != null)
            {
                mat.SetTexture("_OcclusionMap", aoMap);
                mat.SetFloat("_OcclusionStrength", 1.0f);
            }

            if (emissiveMap != null)
            {
                mat.SetTexture("_EmissionMap", emissiveMap);
                mat.SetColor("_EmissionColor", new Color(2.2f, 1.9f, 1.25f, 1f));
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureShaderMaterial(string matPath, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[WatchtowerSearchlight] Shader '{shaderName}' not found yet.");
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
