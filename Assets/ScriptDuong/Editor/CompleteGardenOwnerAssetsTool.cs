using System;
using System.Collections.Generic;
using System.IO;
using Fusion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ScriptDuong.EditorTools
{
    /// <summary>
    /// Integrates the newly added Slipper, Laser Alarm Trap, and Rope 3D models into
    /// both Offline (ScriptDuong / Campaign) and Online (Photon Fusion) Garden Owner prefabs & scenes.
    /// </summary>
    [InitializeOnLoad]
    public static class CompleteGardenOwnerAssetsTool
    {
        private const string SessionAutoRunKey = "DOAN3_GardenOwnerAssetsAutoSynced_v1";

        // Source FBX & Texture paths
        private const string SlipperDir = "Assets/Sprite/slipper (1)";
        private const string SlipperFbxPath = SlipperDir + "/source/model.fbx";
        private const string SlipperDiffusePath = SlipperDir + "/source/tex_u1_v1_diffuse.jpg";
        private const string SlipperDiffuseFallbackPath = SlipperDir + "/textures/tex_u1_v1_diffuse.jpeg";
        private const string SlipperNormalPath = SlipperDir + "/source/tex_u1_v1_normal.jpg";
        private const string SlipperMatDir = SlipperDir + "/Materials";
        private const string SlipperMatPath = SlipperMatDir + "/Slipper_Mat.mat";

        private const string LaserDir = "Assets/Sprite/laser-device (1)";
        private const string LaserFbxPath = LaserDir + "/source/light_low.fbx";
        private const string LaserTexDir = LaserDir + "/textures";
        private const string LaserMatDir = LaserDir + "/Materials";
        private const string LaserBodyMatPath = LaserMatDir + "/LaserDeviceBody_Mat.mat";
        private const string LaserEmitterMatPath = LaserMatDir + "/LaserDeviceEmitter_Mat.mat";

        private const string RopeDir = "Assets/Sprite/rope";
        private const string RopeFbxPath = RopeDir + "/source/RoupeWithSceleton.fbx";
        private const string RopeDiffusePath = RopeDir + "/textures/txtr.png";
        private const string RopeNormalPath = RopeDir + "/textures/nm.png";
        private const string RopeMatDir = RopeDir + "/Materials";
        private const string RopeMatPath = RopeMatDir + "/Rope_Mat.mat";

        // Target Prefabs
        private const string OfflineTrapPrefabPath = "Assets/Sprite/BuildMap/GardenOwnerGenerated/Trap.prefab";
        private const string OfflineSlipperPrefabPath = "Assets/Sprite/BuildMap/GardenOwnerGenerated/Slipper.prefab";
        private const string OnlineTrapPrefabPath = "Assets/Prefabs/Trap.prefab";
        private const string OnlineSlipperPrefabPath = "Assets/Prefabs/Slipper.prefab";
        private const string RopeResourcesPrefabPath = "Assets/Resources/RopeTie.prefab";
        private const string RopePrefabsCopyPath = "Assets/Prefabs/RopeTie.prefab";

        private const string OwnerAIPrefabPath = "Assets/Prefabs/Owner_AI.prefab";
        private const string ThiefPlayerPrefabPath = "Assets/Prefabs/Thief_Player.prefab";
        private const string OnlinePlayerPrefabPath = "Assets/Prefabs/Player.prefab";
        private const string DogPrefabPath = "Assets/Prefabs/P_GermanShepherd.prefab";

        private const float TargetSlipperLength = 0.36f;
        private const float TargetTrapSize = 0.50f;
        private const float AlarmDetectionRadius = 4.2f;

        private static readonly string[] OfflineScenePaths =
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

        static CompleteGardenOwnerAssetsTool()
        {
            EditorApplication.delayCall += TryAutoSyncPrefabsOnce;
        }

        private static void TryAutoSyncPrefabsOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode)
                return;

            if (SessionState.GetBool(SessionAutoRunKey, false))
                return;

            // Only auto-run once when RopeTie.prefab has not been generated yet.
            if (File.Exists(RopeResourcesPrefabPath))
            {
                SessionState.SetBool(SessionAutoRunKey, true);
                return;
            }

            // Wait until Unity has imported the extracted slipper FBX & rope/laser models.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SlipperFbxPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(LaserFbxPath) == null ||
                AssetDatabase.LoadAssetAtPath<GameObject>(RopeFbxPath) == null)
            {
                return;
            }

            SessionState.SetBool(SessionAutoRunKey, true);
            Debug.Log("[GardenOwnerAssets] Auto-integrating Slipper, Laser Alarm Trap & Rope models into prefabs...");
            IntegratePrefabsAndMaterialsOnly();
        }

        [MenuItem("Tools/Garden Owner/Integrate Slipper, Alarm Trap & Rope Models (Prefabs + Scenes)")]
        public static void IntegrateAllPrefabsAndScenes()
        {
            IntegratePrefabsAndMaterialsOnly();
            WireOfflineScenes();
        }

        [MenuItem("Tools/Garden Owner/Integrate Prefabs & Materials Only")]
        public static void IntegratePrefabsAndMaterialsOnly()
        {
            AssetDatabase.Refresh();

            Material slipperMat = EnsureSlipperMaterial();
            Material laserBodyMat = EnsureLaserBodyMaterial();
            Material laserEmitterMat = EnsureLaserEmitterMaterial();
            Material ropeMat = EnsureRopeMaterial();

            GameObject slipperModel = AssetDatabase.LoadAssetAtPath<GameObject>(SlipperFbxPath);
            GameObject laserModel = AssetDatabase.LoadAssetAtPath<GameObject>(LaserFbxPath);
            GameObject ropeModel = AssetDatabase.LoadAssetAtPath<GameObject>(RopeFbxPath);

            if (slipperModel == null) Debug.LogError($"[GardenOwnerAssets] Missing Slipper FBX: {SlipperFbxPath}");
            if (laserModel == null) Debug.LogError($"[GardenOwnerAssets] Missing Laser Trap FBX: {LaserFbxPath}");
            if (ropeModel == null) Debug.LogError($"[GardenOwnerAssets] Missing Rope FBX: {RopeFbxPath}");

            if (slipperModel != null)
            {
                UpdateSlipperPrefab(OfflineSlipperPrefabPath, slipperModel, slipperMat, isOnlineFusion: false);
                UpdateSlipperPrefab(OnlineSlipperPrefabPath, slipperModel, slipperMat, isOnlineFusion: true);
            }

            if (laserModel != null)
            {
                UpdateAlarmTrapPrefab(OfflineTrapPrefabPath, laserModel, laserBodyMat, laserEmitterMat, isOnlineFusion: false);
                UpdateAlarmTrapPrefab(OnlineTrapPrefabPath, laserModel, laserBodyMat, laserEmitterMat, isOnlineFusion: true);
            }

            GameObject ropePrefab = null;
            if (ropeModel != null)
            {
                ropePrefab = BuildRopePrefab(RopeResourcesPrefabPath, ropeModel, ropeMat);
                BuildRopePrefab(RopePrefabsCopyPath, ropeModel, ropeMat);
            }

            WireOwnerAndPlayerPrefabs(ropePrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GardenOwnerAssets] Completed Slipper, Laser Alarm Trap & Rope integration across prefabs!");
        }

        // =========================================================================
        // 1. MATERIALS
        // =========================================================================
        private static Material EnsureSlipperMaterial()
        {
            EnsureFolder(SlipperDir, "Materials");
            EnsureNormalMapImporter(SlipperNormalPath);

            Material mat = GetOrCreateUrpLitMaterial(SlipperMatPath);
            Texture2D diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(SlipperDiffusePath)
                             ?? AssetDatabase.LoadAssetAtPath<Texture2D>(SlipperDiffuseFallbackPath);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(SlipperNormalPath);

            if (diffuse != null) mat.SetTexture("_BaseMap", diffuse);
            mat.SetColor("_BaseColor", Color.white);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", 0.28f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureLaserBodyMaterial()
        {
            EnsureFolder(LaserDir, "Materials");
            string normalPath = LaserTexDir + "/light_low_Laser_Normal.jpeg";
            EnsureNormalMapImporter(normalPath);

            Material mat = GetOrCreateUrpLitMaterial(LaserBodyMatPath);
            Texture2D baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(LaserTexDir + "/light_low_Laser_BaseColor.jpeg");
            Texture2D normalMap = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            Texture2D metallicMap = AssetDatabase.LoadAssetAtPath<Texture2D>(LaserTexDir + "/light_low_Laser_Metallic.jpeg");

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
            mat.SetFloat("_Metallic", 0.6f);
            mat.SetFloat("_Smoothness", 0.48f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureLaserEmitterMaterial()
        {
            EnsureFolder(LaserDir, "Materials");

            Material mat = GetOrCreateUrpLitMaterial(LaserEmitterMatPath);
            Texture2D emissiveTex = AssetDatabase.LoadAssetAtPath<Texture2D>(LaserTexDir + "/light_low_laser2_Emissive.jpeg");

            Color armedGlow = new Color(0.18f, 1f, 0.48f, 1f);
            if (emissiveTex != null)
            {
                mat.SetTexture("_BaseMap", emissiveTex);
                mat.SetTexture("_EmissionMap", emissiveTex);
            }
            mat.SetColor("_BaseColor", armedGlow);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetColor("_EmissionColor", armedGlow * 2.0f);
            mat.SetFloat("_Metallic", 0.1f);
            mat.SetFloat("_Smoothness", 0.85f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material EnsureRopeMaterial()
        {
            EnsureFolder(RopeDir, "Materials");
            EnsureNormalMapImporter(RopeNormalPath);

            Material mat = GetOrCreateUrpLitMaterial(RopeMatPath);
            Texture2D diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(RopeDiffusePath);
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(RopeNormalPath);

            if (diffuse != null) mat.SetTexture("_BaseMap", diffuse);
            mat.SetColor("_BaseColor", Color.white);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }
            mat.SetFloat("_Metallic", 0.0f);
            mat.SetFloat("_Smoothness", 0.16f);

            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =========================================================================
        // 2. SLIPPER PREFABS (OFFLINE & ONLINE)
        // =========================================================================
        private static void UpdateSlipperPrefab(string prefabPath, GameObject modelFbx, Material mat, bool isOnlineFusion)
        {
            if (!File.Exists(prefabPath))
            {
                Debug.LogWarning($"[GardenOwnerAssets] Slipper prefab not found, skipping: {prefabPath}");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return;

            try
            {
                // Remove old placeholder visual children
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

                // Instantiate slipper model
                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(modelFbx, root.transform);
                if (visual == null) visual = UnityEngine.Object.Instantiate(modelFbx, root.transform);
                visual.name = "Slipper_ModelVisual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                StripStrayComponents(visual);

                MeshRenderer[] renderers = visual.GetComponentsInChildren<MeshRenderer>(true);
                foreach (MeshRenderer mr in renderers)
                    mr.sharedMaterial = mat;

                Vector3 finalSize = new Vector3(0.18f, 0.10f, 0.36f);
                if (renderers.Length > 0)
                {
                    Bounds rawBounds = CalcCombinedBounds(renderers);
                    float maxDim = Mathf.Max(0.001f, Mathf.Max(rawBounds.size.x, Mathf.Max(rawBounds.size.y, rawBounds.size.z)));
                    float scale = TargetSlipperLength / maxDim;
                    visual.transform.localScale = Vector3.one * scale;

                    // Orient longest dimension along Z (forward) and thinnest along Y (up) so it flies flat like a thrown sandal
                    Bounds scaledBounds = CalcCombinedBounds(renderers);
                    Vector3 sz = scaledBounds.size;
                    if (sz.y > sz.z && sz.y >= sz.x)
                        visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    else if (sz.x > sz.z && sz.x >= sz.y)
                        visual.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);

                    Bounds orientedBounds = CalcCombinedBounds(renderers);
                    Vector3 centerOffset = root.transform.position - orientedBounds.center;
                    visual.transform.position += centerOffset;

                    Bounds finalBounds = CalcCombinedBounds(renderers);
                    finalSize = finalBounds.size;
                    Debug.Log($"[GardenOwnerAssets] Slipper '{prefabPath}': raw={rawBounds.size:F2} -> scale={scale:F4} -> final={finalSize:F3}");
                }

                // Configure physics components
                Rigidbody rb = root.GetComponent<Rigidbody>();
                if (rb == null) rb = root.AddComponent<Rigidbody>();
                rb.mass = 0.25f;
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.interpolation = RigidbodyInterpolation.Interpolate;

                BoxCollider box = root.GetComponent<BoxCollider>();
                if (box == null) box = root.AddComponent<BoxCollider>();
                box.isTrigger = false;
                box.center = Vector3.zero;
                box.size = new Vector3(
                    Mathf.Max(0.14f, finalSize.x),
                    Mathf.Max(0.08f, finalSize.y),
                    Mathf.Max(0.24f, finalSize.z));

                // Ensure correct script namespace for Offline vs Online Fusion
                if (isOnlineFusion)
                {
                    SlipperProjectile wrongOffline = root.GetComponent<SlipperProjectile>();
                    if (wrongOffline != null)
                        UnityEngine.Object.DestroyImmediate(wrongOffline);

                    OnlineGarden.SlipperProjectile onlineSlipper = root.GetComponent<OnlineGarden.SlipperProjectile>();
                    if (onlineSlipper == null)
                        onlineSlipper = root.AddComponent<OnlineGarden.SlipperProjectile>();
                    onlineSlipper.damage = 20f;
                    onlineSlipper.lifetime = 5f;

                    SyncFusionNetworkedBehaviours(root);
                }
                else
                {
                    SlipperProjectile offlineSlipper = root.GetComponent<SlipperProjectile>();
                    if (offlineSlipper == null)
                        offlineSlipper = root.AddComponent<SlipperProjectile>();
                    offlineSlipper.damage = 20f;
                    offlineSlipper.lifetime = 5f;
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // =========================================================================
        // 3. LASER ALARM TRAP PREFABS (OFFLINE & ONLINE)
        // =========================================================================
        private static void UpdateAlarmTrapPrefab(
            string prefabPath,
            GameObject modelFbx,
            Material bodyMat,
            Material emitterMat,
            bool isOnlineFusion)
        {
            if (!File.Exists(prefabPath))
            {
                Debug.LogWarning($"[GardenOwnerAssets] Trap prefab not found, skipping: {prefabPath}");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return;

            try
            {
                // Remove old placeholder cylinder / previous generated visuals
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

                // Instantiate laser device model (unpacked so we can remove the Sketchfab floor plate)
                GameObject visual = UnityEngine.Object.Instantiate(modelFbx, root.transform);
                visual.name = "Trap_ModelVisual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;

                StripStrayComponents(visual);

                // Remove the decorative floor plane baked into light_low.fbx (crate_41_floor_low)
                List<GameObject> toDestroy = new List<GameObject>();
                foreach (Transform t in visual.GetComponentsInChildren<Transform>(true))
                {
                    if (t == visual.transform) continue;
                    if (t.name.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        t.name.IndexOf("crate", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        toDestroy.Add(t.gameObject);
                    }
                }
                foreach (GameObject go in toDestroy)
                {
                    if (go != null) UnityEngine.Object.DestroyImmediate(go);
                }

                // Assign URP materials: emitter material for laser2 slots, body material for Laser slots
                MeshRenderer[] renderers = visual.GetComponentsInChildren<MeshRenderer>(true);
                bool hasAnyEmitter = false;
                foreach (MeshRenderer mr in renderers)
                {
                    Material[] origMats = mr.sharedMaterials;
                    Material[] newMats = new Material[Mathf.Max(1, origMats.Length)];
                    for (int i = 0; i < newMats.Length; i++)
                    {
                        string origName = (i < origMats.Length && origMats[i] != null) ? origMats[i].name : string.Empty;
                        bool isEmitter = origName.IndexOf("laser2", StringComparison.OrdinalIgnoreCase) >= 0
                                      || origName.IndexOf("emiss", StringComparison.OrdinalIgnoreCase) >= 0;
                        newMats[i] = isEmitter ? emitterMat : bodyMat;
                        if (isEmitter) hasAnyEmitter = true;
                    }
                    mr.sharedMaterials = newMats;
                }

                float deviceHeight = 0.35f;
                if (renderers.Length > 0)
                {
                    Bounds rawBounds = CalcCombinedBounds(renderers);
                    float maxDim = Mathf.Max(0.001f, Mathf.Max(rawBounds.size.x, Mathf.Max(rawBounds.size.y, rawBounds.size.z)));
                    float scale = TargetTrapSize / maxDim;
                    visual.transform.localScale = Vector3.one * scale;

                    Bounds scaledBounds = CalcCombinedBounds(renderers);
                    // Seat flush on ground (y = 0) and center horizontally on root
                    Vector3 offset = new Vector3(
                        root.transform.position.x - scaledBounds.center.x,
                        root.transform.position.y - scaledBounds.min.y,
                        root.transform.position.z - scaledBounds.center.z);
                    visual.transform.position += offset;

                    Bounds finalBounds = CalcCombinedBounds(renderers);
                    deviceHeight = Mathf.Max(0.18f, finalBounds.size.y);
                    Debug.Log($"[GardenOwnerAssets] Alarm Trap '{prefabPath}': raw={rawBounds.size:F2} -> scale={scale:F4} -> final={finalBounds.size:F3}, hasEmitter={hasAnyEmitter}");
                }

                // Add a compact glowing beacon lens on top if the FBX did not expose a laser2 emitter slot
                if (!hasAnyEmitter)
                {
                    GameObject beacon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    beacon.name = "AlarmBeaconLens";
                    beacon.transform.SetParent(root.transform, false);
                    beacon.transform.localPosition = new Vector3(0f, deviceHeight + 0.03f, 0f);
                    beacon.transform.localScale = Vector3.one * 0.09f;
                    Collider col = beacon.GetComponent<Collider>();
                    if (col != null) UnityEngine.Object.DestroyImmediate(col);
                    Renderer r = beacon.GetComponent<Renderer>();
                    if (r != null) r.sharedMaterial = emitterMat;
                }

                // Add AlarmLight PointLight
                GameObject lightGo = new GameObject("AlarmLight");
                lightGo.transform.SetParent(root.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, deviceHeight + 0.14f, 0f);
                Light alarmLight = lightGo.AddComponent<Light>();
                alarmLight.type = LightType.Point;
                alarmLight.color = new Color(0.18f, 1f, 0.48f, 1f);
                alarmLight.intensity = 1.6f;
                alarmLight.range = AlarmDetectionRadius * 1.4f;
                alarmLight.shadows = LightShadows.None;

                // Configure trigger SphereCollider & Kinematic Rigidbody
                SphereCollider sphere = root.GetComponent<SphereCollider>();
                if (sphere == null) sphere = root.AddComponent<SphereCollider>();
                sphere.isTrigger = true;
                sphere.radius = AlarmDetectionRadius;
                sphere.center = new Vector3(0f, 0.45f, 0f);

                Rigidbody rb = root.GetComponent<Rigidbody>();
                if (rb == null) rb = root.AddComponent<Rigidbody>();
                rb.isKinematic = true;
                rb.useGravity = false;

                // Ensure correct Alarm Trap script for Offline vs Online Fusion
                if (isOnlineFusion)
                {
                    GardenTrap wrongOffline = root.GetComponent<GardenTrap>();
                    if (wrongOffline != null)
                        UnityEngine.Object.DestroyImmediate(wrongOffline);

                    OnlineGarden.GardenTrap onlineTrap = root.GetComponent<OnlineGarden.GardenTrap>();
                    if (onlineTrap == null)
                        onlineTrap = root.AddComponent<OnlineGarden.GardenTrap>();
                    onlineTrap.armDelay = 0.5f;
                    onlineTrap.detectionRadius = AlarmDetectionRadius;
                    onlineTrap.alarmDuration = 4.0f;
                    onlineTrap.alertCooldown = 3.5f;
                    onlineTrap.lifetime = 45f;
                    onlineTrap.consumeAfterAlarm = false;
                    onlineTrap.rootDuration = 0f;
                    onlineTrap.damage = 0f;
                    onlineTrap.alarmLight = alarmLight;
                    onlineTrap.showSensorRing = true;

                    SyncFusionNetworkedBehaviours(root);
                }
                else
                {
                    GardenTrap offlineTrap = root.GetComponent<GardenTrap>();
                    if (offlineTrap == null)
                        offlineTrap = root.AddComponent<GardenTrap>();
                    offlineTrap.armDelay = 0.5f;
                    offlineTrap.detectionRadius = AlarmDetectionRadius;
                    offlineTrap.alarmDuration = 4.0f;
                    offlineTrap.alertCooldown = 3.5f;
                    offlineTrap.lifetime = 45f;
                    offlineTrap.consumeAfterAlarm = false;
                    offlineTrap.requireLineOfSight = true;
                    offlineTrap.rootDuration = 0f;
                    offlineTrap.damage = 0f;
                    offlineTrap.alarmLight = alarmLight;
                    offlineTrap.showSensorRing = true;
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // =========================================================================
        // 4. ROPE TIE PREFAB (USED STRICTLY FOR TYING THIEF TO TREE TRUNK)
        // =========================================================================
        private static GameObject BuildRopePrefab(string outputPrefabPath, GameObject ropeFbx, Material ropeMat)
        {
            string dir = Path.GetDirectoryName(outputPrefabPath)?.Replace("\\", "/");
            if (!string.IsNullOrEmpty(dir) && !AssetDatabase.IsValidFolder(dir))
            {
                Directory.CreateDirectory(dir);
                AssetDatabase.Refresh();
            }

            GameObject root = new GameObject("RopeTie");
            try
            {
                RopeTieVisual tieVisual = root.AddComponent<RopeTieVisual>();
                tieVisual.targetRopeDiameter = 0.038f;
                tieVisual.thiefTorsoRadius = 0.22f;
                tieVisual.minWrapHeight = 0.22f;
                tieVisual.maxWrapHeight = 0.72f;
                tieVisual.wrapTurns = 2.75f;

                GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(ropeFbx, root.transform);
                if (modelInst == null) modelInst = UnityEngine.Object.Instantiate(ropeFbx, root.transform);
                modelInst.name = "Rope_Model";
                modelInst.transform.localPosition = Vector3.zero;
                modelInst.transform.localRotation = Quaternion.identity;
                modelInst.transform.localScale = Vector3.one;

                StripStrayComponents(modelInst);
                foreach (Animator anim in modelInst.GetComponentsInChildren<Animator>(true))
                    UnityEngine.Object.DestroyImmediate(anim);

                foreach (Renderer r in modelInst.GetComponentsInChildren<Renderer>(true))
                {
                    if (ropeMat != null)
                        r.sharedMaterial = ropeMat;
                    if (r is SkinnedMeshRenderer smr)
                        smr.updateWhenOffscreen = true;
                }

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, outputPrefabPath);
                Debug.Log($"[GardenOwnerAssets] Built RopeTie prefab at '{outputPrefabPath}'.");
                return saved;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        // =========================================================================
        // 5. WIRE PREFABS & SCENES
        // =========================================================================
        private static void WireOwnerAndPlayerPrefabs(GameObject ropePrefab)
        {
            // 5a. Owner_AI.prefab
            if (File.Exists(OwnerAIPrefabPath))
            {
                GameObject ownerRoot = PrefabUtility.LoadPrefabContents(OwnerAIPrefabPath);
                if (ownerRoot != null)
                {
                    try
                    {
                        gardenOwner owner = ownerRoot.GetComponent<gardenOwner>();
                        if (owner != null)
                        {
                            owner.trapPrefab = AssetDatabase.LoadAssetAtPath<GardenTrap>(OfflineTrapPrefabPath);
                            owner.slipperPrefab = AssetDatabase.LoadAssetAtPath<SlipperProjectile>(OfflineSlipperPrefabPath);
                            owner.dogPrefab = AssetDatabase.LoadAssetAtPath<GardenDog>(DogPrefabPath);
                            owner.showDebugSwingVisual = false;
                            owner.maxActiveTraps = 3;
                            owner.tieDistanceFromTrunk = 0.42f;
                            EditorUtility.SetDirty(owner);
                        }
                        PrefabUtility.SaveAsPrefabAsset(ownerRoot, OwnerAIPrefabPath);
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(ownerRoot);
                    }
                }
            }

            // 5b. Thief_Player.prefab (Offline)
            if (ropePrefab != null && File.Exists(ThiefPlayerPrefabPath))
            {
                GameObject thiefRoot = PrefabUtility.LoadPrefabContents(ThiefPlayerPrefabPath);
                if (thiefRoot != null)
                {
                    try
                    {
                        GardenPlayer gp = thiefRoot.GetComponent<GardenPlayer>();
                        if (gp != null)
                        {
                            gp.ropeVisualPrefab = ropePrefab;
                            EditorUtility.SetDirty(gp);
                        }
                        PrefabUtility.SaveAsPrefabAsset(thiefRoot, ThiefPlayerPrefabPath);
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(thiefRoot);
                    }
                }
            }

            // 5c. Player.prefab (Online Fusion)
            if (ropePrefab != null && File.Exists(OnlinePlayerPrefabPath))
            {
                GameObject playerRoot = PrefabUtility.LoadPrefabContents(OnlinePlayerPrefabPath);
                if (playerRoot != null)
                {
                    try
                    {
                        NetworkPlayerController npc = playerRoot.GetComponent<NetworkPlayerController>();
                        if (npc != null)
                        {
                            SerializedObject so = new SerializedObject(npc);
                            SerializedProperty ropeProp = so.FindProperty("ropeVisualPrefab");
                            if (ropeProp != null)
                            {
                                ropeProp.objectReferenceValue = ropePrefab;
                                so.ApplyModifiedPropertiesWithoutUndo();
                            }
                        }

                        NetworkGardenOwner ngo = playerRoot.GetComponent<NetworkGardenOwner>();
                        if (ngo != null)
                        {
                            SerializedObject so = new SerializedObject(ngo);
                            SerializedProperty trapProp = so.FindProperty("trapPrefab");
                            SerializedProperty slipperProp = so.FindProperty("slipperPrefab");
                            NetworkObject onlineTrapObj = AssetDatabase.LoadAssetAtPath<NetworkObject>(OnlineTrapPrefabPath);
                            NetworkObject onlineSlipperObj = AssetDatabase.LoadAssetAtPath<NetworkObject>(OnlineSlipperPrefabPath);
                            if (trapProp != null && onlineTrapObj != null) trapProp.objectReferenceValue = onlineTrapObj;
                            if (slipperProp != null && onlineSlipperObj != null) slipperProp.objectReferenceValue = onlineSlipperObj;
                            so.ApplyModifiedPropertiesWithoutUndo();
                        }

                        PrefabUtility.SaveAsPrefabAsset(playerRoot, OnlinePlayerPrefabPath);
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(playerRoot);
                    }
                }
            }
        }

        private static void WireOfflineScenes()
        {
            GameObject ropePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RopeResourcesPrefabPath);
            if (ropePrefab == null) return;

            string originalScenePath = SceneManager.GetActiveScene().path;
            int updatedScenes = 0;

            foreach (string scenePath in OfflineScenePaths)
            {
                if (!File.Exists(scenePath)) continue;

                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                bool dirty = false;

                GardenPlayer[] players = UnityEngine.Object.FindObjectsByType<GardenPlayer>(FindObjectsSortMode.None);
                foreach (GardenPlayer gp in players)
                {
                    if (gp != null && gp.ropeVisualPrefab != ropePrefab)
                    {
                        gp.ropeVisualPrefab = ropePrefab;
                        EditorUtility.SetDirty(gp);
                        dirty = true;
                    }
                }

                gardenOwner[] owners = UnityEngine.Object.FindObjectsByType<gardenOwner>(FindObjectsSortMode.None);
                foreach (gardenOwner ow in owners)
                {
                    if (ow != null)
                    {
                        if (ow.showDebugSwingVisual)
                        {
                            ow.showDebugSwingVisual = false;
                            dirty = true;
                        }
                        if (ow.maxActiveTraps <= 0)
                        {
                            ow.maxActiveTraps = 3;
                            dirty = true;
                        }
                        EditorUtility.SetDirty(ow);
                    }
                }

                if (dirty)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    updatedScenes++;
                }
            }

            if (!string.IsNullOrEmpty(originalScenePath) && File.Exists(originalScenePath))
                EditorSceneManager.OpenScene(originalScenePath, OpenSceneMode.Single);

            Debug.Log($"[GardenOwnerAssets] Wired ropeVisualPrefab & owner settings across {updatedScenes} offline scene(s).");
        }

        // =========================================================================
        // HELPERS
        // =========================================================================
        private static void SyncFusionNetworkedBehaviours(GameObject root)
        {
            NetworkObject netObj = root.GetComponent<NetworkObject>();
            if (netObj == null) return;

            NetworkBehaviour[] behaviours = root.GetComponentsInChildren<NetworkBehaviour>(true);
            SerializedObject so = new SerializedObject(netObj);
            SerializedProperty prop = so.FindProperty("NetworkedBehaviours");
            if (prop != null && prop.isArray)
            {
                prop.arraySize = behaviours.Length;
                for (int i = 0; i < behaviours.Length; i++)
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = behaviours[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(netObj);
        }

        private static void StripStrayComponents(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);
            foreach (Camera cam in go.GetComponentsInChildren<Camera>(true))
                UnityEngine.Object.DestroyImmediate(cam);
            foreach (Light l in go.GetComponentsInChildren<Light>(true))
                UnityEngine.Object.DestroyImmediate(l);
        }

        private static Bounds CalcCombinedBounds(Renderer[] renderers)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static void EnsureFolder(string parent, string childName)
        {
            string full = parent + "/" + childName;
            if (!AssetDatabase.IsValidFolder(full))
                AssetDatabase.CreateFolder(parent, childName);
        }

        private static void EnsureNormalMapImporter(string texturePath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static Material GetOrCreateUrpLitMaterial(string matPath)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = urpLit;
            }
            return mat;
        }
    }
}
