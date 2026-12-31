using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MangoHeist.EditorTools
{
    /// <summary>
    /// Builds a standalone 5-player Canal Orchard map (1 Garden Owner vs 4 Thieves)
    /// in a brand-new empty scene (Assets/Scenes/OnlineCanalOrchardMap.unity).
    /// Does NOT modify Build Settings, GameScene.unity, or any online networking scripts.
    /// </summary>
    public static class OnlineCanalOrchardMapBuilder
    {
        private const string OutputScenePath = "Assets/Scenes/OnlineCanalOrchardMap.unity";
        private const string MatFolder = "Assets/Scenes/OnlineCanalOrchardMaterials";

        private const string IdyllicPrefabs = "Assets/Sprite/BuildMap/Idyllic Fantasy Nature/Prefabs";
        private const string PinePrefabs = "Assets/Sprite/BuildMap/PolyRonin/Pine Forest Pack/Prefabs";
        private const string VillagePrefabs = "Assets/Sprite/BuildMap/Polytope Studio/Lowpoly_Village/Prefabs/Modular";

        private const string MangoTreePrefabPath = "Assets/Prefabs/Meshy_AI_Mango_Tree_20261104_texture.prefab";
        private const string HouseFbxPath = "Assets/Sprite/suburban-house/source/house.fbx";
        private const string WatchtowerFbxPath = "Assets/Sprite/watchtower/source/Watchtower.fbx";
        private const string WatchtowerDiffTexPath = "Assets/Sprite/watchtower/textures/watchtower_Diffuse.png";
        private const string WatchtowerNormTexPath = "Assets/Sprite/watchtower/textures/watchtower_Normal_1.png";
        private const string CartFbxPath = "Assets/Sprite/old-wooden-cart/source/Telega 2.fbx";
        private const string CartDiffTexPath = "Assets/Sprite/old-wooden-cart/textures/Telega_Base_Color.png";
        private const string StreetLampFbxPath = "Assets/Sprite/street-light-lamp-spotlight-10mb/source/02.fbx";
        private const string BridgePrefabPath = VillagePrefabs + "/Bridge/PT_Wooden_Bridge_02.prefab";
        private const string Fence1PrefabPath = VillagePrefabs + "/Fence/PT_Modular_Fence_Wood_01.prefab";
        private const string Fence2PrefabPath = VillagePrefabs + "/Fence/PT_Modular_Fence_Wood_02.prefab";
        private const string GatePrefabPath = VillagePrefabs + "/Fence/PT_Modular_Gate_Wood_01.prefab";
        private const string SkyboxMatPath = "Assets/Sprite/BuildMap/Idyllic Fantasy Nature/Materials/Skybox/Skybox.mat";
        private const string PostProfilePath = "Assets/Settings/OrchardEyeFriendlyProfile.asset";
        private const string GroundGrassTexPath = "Assets/Sprite/BuildMap/Idyllic Fantasy Nature/Textures/Ground/Grass/Ground_Grass.png";
        private const string GroundDirtTexPath = "Assets/Sprite/BuildMap/Idyllic Fantasy Nature/Textures/Ground/Dirt/Ground_Dirt.png";
        private const string GroundCobbleTexPath = "Assets/Sprite/BuildMap/Idyllic Fantasy Nature/Textures/Ground/Cobblestone/Ground_Cobblestone.png";
        private const string GroundSandTexPath = "Assets/Sprite/BuildMap/Idyllic Fantasy Nature/Textures/Ground/Sand/Ground_Sand.png";
        private const string WaterNormalTexPath = "Assets/Sprite/BuildMap/Idyllic Fantasy Nature/Textures/Water/Water_Normal_01.png";

        private const float CanalBedY = -0.80f;
        private const float WaterSurfaceY = -0.32f;

        [MenuItem("Tools/Online Map/Build 5P Canal Orchard Map")]
        public static void BuildOnlineCanalOrchardMap()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[OnlineCanalMap] Exit Play Mode before building the map.");
                return;
            }

            int groundLayer = EnsureLayer("GardenGround");
            int obstacleLayer = EnsureLayer("GardenObstacle");

            EnsureFolder("Assets/Scenes");
            EnsureFolder(MatFolder);

            // Create a brand-new standalone empty scene (completely independent of GameScene & Lobby)
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var report = new StringBuilder();
            report.AppendLine($"Building standalone 5-Player Canal Orchard Map at {OutputScenePath}");

            // Rich, natural sunlit URP materials
            Material islandGrassMat = GetOrCreateLitMat("Canal_IslandGrass", new Color(0.56f, 0.72f, 0.44f), 0.06f, GroundGrassTexPath, null, new Vector2(10f, 10f));
            Material outerMeadowMat = GetOrCreateLitMat("Canal_OuterMeadow", new Color(0.38f, 0.54f, 0.30f), 0.05f, GroundGrassTexPath, null, new Vector2(45f, 45f));
            Material autumnGrassMat = GetOrCreateLitMat("Canal_AutumnGrass", new Color(0.76f, 0.67f, 0.40f), 0.06f, GroundGrassTexPath, null, new Vector2(8f, 14f));
            Material dockDirtMat = GetOrCreateLitMat("Canal_DockDirt", new Color(0.68f, 0.56f, 0.42f), 0.08f, GroundDirtTexPath, null, new Vector2(10f, 5f));
            Material courtyardStoneMat = GetOrCreateLitMat("Canal_CourtyardStone", new Color(0.68f, 0.66f, 0.61f), 0.14f, GroundCobbleTexPath, null, new Vector2(6f, 6f));
            Material canalBedMat = GetOrCreateLitMat("Canal_SandBed", new Color(0.22f, 0.40f, 0.46f), 0.10f, GroundSandTexPath, null, new Vector2(24f, 24f));
            Material bankEarthMat = GetOrCreateLitMat("Canal_BankEarth", new Color(0.42f, 0.34f, 0.23f), 0.05f, GroundDirtTexPath, null, new Vector2(6f, 2f));
            Material woodDeckMat = GetOrCreateLitMat("Canal_WoodDeck", new Color(0.45f, 0.31f, 0.18f), 0.15f, null, null, Vector2.one);
            Material stoneStepMat = GetOrCreateLitMat("Canal_StoneStep", new Color(0.56f, 0.56f, 0.53f), 0.18f, GroundCobbleTexPath, null, new Vector2(2f, 2f));
            Material hurdleStoneMat = GetOrCreateLitMat("Canal_HurdleStone", new Color(0.50f, 0.49f, 0.45f), 0.14f, GroundCobbleTexPath, null, new Vector2(2f, 1f));
            Material watchtowerMat = GetOrCreateLitMat("Canal_WatchtowerWood", Color.white, 0.14f, WatchtowerDiffTexPath, WatchtowerNormTexPath, Vector2.one);
            Material cartMat = GetOrCreateLitMat("Canal_WoodenCart", Color.white, 0.18f, CartDiffTexPath, null, Vector2.one);
            Material canalWaterMat = GetOrCreateCanalWaterMat("Canal_SunlitWater");
            Material deliveryGlowMat = GetOrCreateEmissiveMat("Canal_DeliveryGlow", new Color(0.95f, 0.72f, 0.14f), new Color(1.0f, 0.68f, 0.08f) * 1.15f);
            Material escapeGlowMat = GetOrCreateEmissiveMat("Canal_EscapeGlow", new Color(0.14f, 0.88f, 0.46f), new Color(0.12f, 0.95f, 0.46f) * 1.8f);

            // Root organizers
            Transform envRoot = new GameObject("--- CANAL ORCHARD ENVIRONMENT ---").transform;
            Transform gTerrain = CreateGroup("01_Islands_And_Canals", envRoot);
            Transform gBridges = CreateGroup("02_Bridges_And_JumpDitches", envRoot);
            Transform gStructures = CreateGroup("03_House_Towers_And_Fences", envRoot);
            Transform gNature = CreateGroup("04_Trees_Rocks_And_Waterplants", envRoot);
            Transform gBackdrop = CreateGroup("05_Horizon_Backdrop", envRoot);

            Transform markersRoot = new GameObject("--- MAP POINTS & LANDMARKS ---").transform;
            Transform gSpawns = CreateGroup("01_SpawnPoint_Markers", markersRoot);
            Transform gMangoTrees = CreateGroup("02_MangoTrees", markersRoot);
            Transform gHidingBushes = CreateGroup("03_HidingBushes", markersRoot);
            Transform gObjectives = CreateGroup("04_Delivery_And_Escape_Landmarks", markersRoot);

            Transform lightingRoot = new GameObject("--- LIGHTING & CAMERA ---").transform;

            // =====================================================================
            // 1. CANAL BED & SUNLIT WATER SURFACE (Playable: X[-40..40], Z[-38..38])
            // =====================================================================
            CreateBox("Canal_WalkableBed", new Vector3(0f, CanalBedY - 0.35f, 0f), new Vector3(96f, 0.70f, 92f),
                canalBedMat, groundLayer, gTerrain);

            GameObject outerSkirt = CreateBox("Outer_MeadowSkirt", new Vector3(0f, -1.65f, 0f), new Vector3(440f, 0.5f, 440f),
                outerMeadowMat, 0, gBackdrop);
            UnityEngine.Object.DestroyImmediate(outerSkirt.GetComponent<Collider>());

            BuildWaterSurface(gTerrain, canalWaterMat);

            // Water volume marker (BoxCollider trigger ready if online team attaches WaterZone later)
            GameObject waterVolume = new GameObject("Canal_WaterBounds");
            waterVolume.transform.SetParent(gTerrain);
            waterVolume.transform.position = new Vector3(0f, WaterSurfaceY - 0.60f, 0f);
            BoxCollider waterBox = waterVolume.AddComponent<BoxCollider>();
            waterBox.isTrigger = true;
            waterBox.size = new Vector3(84f, 1.20f, 80f);

            // =====================================================================
            // 2. FIVE DISTINCT ISLANDS WITH GENTLE SHORELINE RAMPS (top Y = 0.0)
            // =====================================================================
            BuildIsland("Island_Core_Homestead", new Vector3(0f, 0f, 1f), new Vector2(26f, 22f),
                islandGrassMat, bankEarthMat, groundLayer, gTerrain, true);

            CreateVisualStrip("Core_CourtyardPlaza", new Vector3(0f, 0.015f, -0.5f), new Vector3(13f, 0.03f, 10f), courtyardStoneMat, gTerrain);
            CreateVisualStrip("Core_Path_NS", new Vector3(0f, 0.012f, 1f), new Vector3(3.4f, 0.024f, 21f), courtyardStoneMat, gTerrain);
            CreateVisualStrip("Core_Path_EW_N", new Vector3(0f, 0.012f, 6.5f), new Vector3(25f, 0.024f, 2.6f), courtyardStoneMat, gTerrain);
            CreateVisualStrip("Core_Path_EW_S", new Vector3(0f, 0.012f, -6.5f), new Vector3(25f, 0.024f, 2.6f), courtyardStoneMat, gTerrain);

            BuildIsland("Island_West_WillowOrchard", new Vector3(-29f, 0f, 10f), new Vector2(18f, 48f),
                islandGrassMat, bankEarthMat, groundLayer, gTerrain, true);
            CreateVisualStrip("West_DirtPath", new Vector3(-27.5f, 0.012f, 10f), new Vector3(2.8f, 0.024f, 42f), dockDirtMat, gTerrain);

            BuildIsland("Island_East_AutumnOrchard", new Vector3(29f, 0f, 10f), new Vector2(18f, 48f),
                autumnGrassMat, bankEarthMat, groundLayer, gTerrain, true);
            CreateVisualStrip("East_DirtPath", new Vector3(27.5f, 0.012f, 10f), new Vector3(2.8f, 0.024f, 42f), dockDirtMat, gTerrain);

            BuildIsland("Island_North_Grove", new Vector3(0f, 0f, 27f), new Vector2(28f, 16f),
                islandGrassMat, bankEarthMat, groundLayer, gTerrain, true);
            CreateVisualStrip("North_DirtPath", new Vector3(0f, 0.012f, 25.5f), new Vector3(24f, 0.024f, 2.8f), dockDirtMat, gTerrain);

            BuildIsland("Island_South_CartDock", new Vector3(0f, 0f, -27f), new Vector2(44f, 18f),
                dockDirtMat, bankEarthMat, groundLayer, gTerrain, true);
            CreateVisualStrip("South_CartPlaza", new Vector3(0f, 0.015f, -28.0f), new Vector3(13f, 0.03f, 10f), courtyardStoneMat, gTerrain);

            // =====================================================================
            // 3. SIX WOODEN BRIDGES + FOUR NARROW JUMP DITCHES
            // =====================================================================
            GameObject bridgePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BridgePrefabPath);
            MeasureBridgeNative(bridgePrefab, out Vector3 bridgeNativeSize, out bool bridgeNativeSpansZ);

            BuildCanalBridge("Bridge_CoreWest_North", new Vector3(-16.5f, 0f, 6.5f), true, 7.0f, bridgePrefab, bridgeNativeSize, bridgeNativeSpansZ, woodDeckMat, groundLayer, gBridges);
            BuildCanalBridge("Bridge_CoreWest_South", new Vector3(-16.5f, 0f, -6.5f), true, 7.0f, bridgePrefab, bridgeNativeSize, bridgeNativeSpansZ, woodDeckMat, groundLayer, gBridges);
            BuildCanalBridge("Bridge_CoreEast_North", new Vector3(16.5f, 0f, 6.5f), true, 7.0f, bridgePrefab, bridgeNativeSize, bridgeNativeSpansZ, woodDeckMat, groundLayer, gBridges);
            BuildCanalBridge("Bridge_CoreEast_South", new Vector3(16.5f, 0f, -6.5f), true, 7.0f, bridgePrefab, bridgeNativeSize, bridgeNativeSpansZ, woodDeckMat, groundLayer, gBridges);
            BuildCanalBridge("Bridge_CoreNorth_Main", new Vector3(0f, 0f, 15.5f), false, 7.0f, bridgePrefab, bridgeNativeSize, bridgeNativeSpansZ, woodDeckMat, groundLayer, gBridges);
            BuildCanalBridge("Bridge_CoreSouth_Dock", new Vector3(0f, 0f, -14.0f), false, 8.0f, bridgePrefab, bridgeNativeSize, bridgeNativeSpansZ, woodDeckMat, groundLayer, gBridges);

            BuildJumpDitch("JumpDitch_NW", new Vector3(-20f, 0f, 26f), new Vector3(-14f, 0f, 26f), stoneStepMat, groundLayer, gBridges);
            BuildJumpDitch("JumpDitch_NE", new Vector3(14f, 0f, 26f), new Vector3(20f, 0f, 26f), stoneStepMat, groundLayer, gBridges);
            BuildJumpDitch("JumpDitch_SW", new Vector3(-22f, 0f, -14f), new Vector3(-20f, 0f, -18.2f), stoneStepMat, groundLayer, gBridges);
            BuildJumpDitch("JumpDitch_SE", new Vector3(22f, 0f, -14f), new Vector3(20f, 0f, -18.2f), stoneStepMat, groundLayer, gBridges);

            // =====================================================================
            // 4. STRUCTURES: OWNER HOUSE, 2 WATCHTOWERS, LAMPS, HURDLES & FENCES
            // =====================================================================
            PlaceNormalizedStructure("Owner_House", HouseFbxPath, new Vector3(0f, 0f, 5.2f), 180f, 7.2f, obstacleLayer, gStructures, true, null);

            GameObject coreTower = PlaceNormalizedStructure("Watchtower_CoreNW", WatchtowerFbxPath, new Vector3(-9.2f, 0f, 7.8f), 135f, 7.4f, obstacleLayer, gStructures, true, watchtowerMat);
            DisablePlaneChild(coreTower);
            GameObject northTower = PlaceNormalizedStructure("Watchtower_NorthGrove", WatchtowerFbxPath, new Vector3(0f, 0f, 31.8f), 180f, 7.4f, obstacleLayer, gStructures, true, watchtowerMat);
            DisablePlaneChild(northTower);

            Vector3[] lampPositions =
            {
                new Vector3(-11.2f, 0f, 9.0f), new Vector3(11.2f, 0f, 9.0f),
                new Vector3(-11.2f, 0f, -9.0f), new Vector3(11.2f, 0f, -9.0f),
                new Vector3(-3.2f, 0f, -19.2f), new Vector3(3.2f, 0f, -19.2f),
                new Vector3(-35.2f, 0f, 15.2f), new Vector3(35.2f, 0f, 15.2f)
            };
            for (int i = 0; i < lampPositions.Length; i++)
            {
                GameObject lamp = PlaceNormalizedStructure($"CanalLamp_{i + 1:00}", StreetLampFbxPath, lampPositions[i], (i % 2 == 0) ? 90f : -90f, 4.4f, obstacleLayer, gStructures, false, null);
                if (lamp != null)
                {
                    CapsuleCollider cap = lamp.AddComponent<CapsuleCollider>();
                    cap.center = new Vector3(0f, 2.0f, 0f);
                    cap.radius = 0.22f;
                    cap.height = 4.0f;
                    lamp.layer = obstacleLayer;
                }
            }

            BuildVaultHurdle("VaultWall_Core_W", new Vector3(-6.2f, 0f, -1.2f), new Vector3(0.75f, 1.05f, 4.2f), hurdleStoneMat, obstacleLayer, gStructures);
            BuildVaultHurdle("VaultWall_Core_E", new Vector3(6.2f, 0f, -1.2f), new Vector3(0.75f, 1.05f, 4.2f), hurdleStoneMat, obstacleLayer, gStructures);
            BuildVaultHurdle("VaultWall_West_Loop1", new Vector3(-28.5f, 0f, 16.5f), new Vector3(5.0f, 1.05f, 0.75f), hurdleStoneMat, obstacleLayer, gStructures);
            BuildVaultHurdle("VaultWall_West_Loop2", new Vector3(-28.0f, 0f, 0.5f), new Vector3(5.0f, 1.05f, 0.75f), hurdleStoneMat, obstacleLayer, gStructures);
            BuildVaultHurdle("VaultWall_East_Loop1", new Vector3(28.5f, 0f, 16.5f), new Vector3(5.0f, 1.05f, 0.75f), hurdleStoneMat, obstacleLayer, gStructures);
            BuildVaultHurdle("VaultWall_East_Loop2", new Vector3(28.0f, 0f, 0.5f), new Vector3(5.0f, 1.05f, 0.75f), hurdleStoneMat, obstacleLayer, gStructures);
            BuildVaultHurdle("VaultWall_South_Left", new Vector3(-8.5f, 0f, -25.0f), new Vector3(0.75f, 1.05f, 4.8f), hurdleStoneMat, obstacleLayer, gStructures);
            BuildVaultHurdle("VaultWall_South_Right", new Vector3(8.5f, 0f, -25.0f), new Vector3(0.75f, 1.05f, 4.8f), hurdleStoneMat, obstacleLayer, gStructures);

            BuildOuterPerimeterFence(obstacleLayer, gStructures);

            // =====================================================================
            // 5. SPAWN POINT MARKERS (1 OWNER AT CORE + 4 THIEVES AT OUTER CORNERS)
            // Pure Transform markers — ready for any spawner system to reference later.
            // =====================================================================
            CreateSpawnMarker("Owner_Spawn_Core", new Vector3(0f, 0.15f, -3.5f), 180f, gSpawns);
            CreateSpawnMarker("Thief_Spawn_01_NW", new Vector3(-34.0f, 0.15f, 29.5f), 135f, gSpawns);
            CreateSpawnMarker("Thief_Spawn_02_SW", new Vector3(-33.5f, 0.15f, -10.5f), 55f, gSpawns);
            CreateSpawnMarker("Thief_Spawn_03_NE", new Vector3(34.0f, 0.15f, 29.5f), -135f, gSpawns);
            CreateSpawnMarker("Thief_Spawn_04_SE", new Vector3(33.5f, 0.15f, -10.5f), -55f, gSpawns);

            // =====================================================================
            // 6. TWELVE MANGO TREES WITH MARKER POINTS (42 MANGO POINTS TOTAL)
            // =====================================================================
            GameObject mangoTreePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MangoTreePrefabPath);
            var treeSpecs = new (string name, Vector3 pos, int mangoCount, Vector3 openDir)[]
            {
                ("MangoTree_Core_West",  new Vector3(-9.2f, 0f, -5.2f), 4, new Vector3(1f, 0f, 0.3f)),
                ("MangoTree_Core_East",  new Vector3( 9.2f, 0f, -5.2f), 4, new Vector3(-1f, 0f, 0.3f)),

                ("MangoTree_West_North", new Vector3(-28.5f, 0f, 24.5f), 4, new Vector3(1f, 0f, -0.4f)),
                ("MangoTree_West_Mid",   new Vector3(-26.5f, 0f,  8.5f), 3, new Vector3(1f, 0f, 0f)),
                ("MangoTree_West_South", new Vector3(-31.0f, 0f, -6.5f), 3, new Vector3(1f, 0f, 0.5f)),

                ("MangoTree_East_North", new Vector3( 28.5f, 0f, 24.5f), 4, new Vector3(-1f, 0f, -0.4f)),
                ("MangoTree_East_Mid",   new Vector3( 26.5f, 0f,  8.5f), 3, new Vector3(-1f, 0f, 0f)),
                ("MangoTree_East_South", new Vector3( 31.0f, 0f, -6.5f), 3, new Vector3(-1f, 0f, 0.5f)),

                ("MangoTree_North_West", new Vector3(-7.8f, 0f, 26.8f), 4, new Vector3(0.3f, 0f, -1f)),
                ("MangoTree_North_East", new Vector3( 7.8f, 0f, 26.8f), 4, new Vector3(-0.3f, 0f, -1f)),

                ("MangoTree_South_West", new Vector3(-15.5f, 0f, -27.5f), 3, new Vector3(0.8f, 0f, 0.5f)),
                ("MangoTree_South_East", new Vector3( 15.5f, 0f, -27.5f), 3, new Vector3(-0.8f, 0f, 0.5f)),
            };

            int totalMangoPts = 0;
            for (int i = 0; i < treeSpecs.Length; i++)
            {
                var spec = treeSpecs[i];
                CreateMapMangoTree(spec.name, spec.pos, spec.mangoCount, spec.openDir.normalized, mangoTreePrefab, obstacleLayer, gMangoTrees);
                totalMangoPts += spec.mangoCount;
            }
            report.AppendLine($"Created {treeSpecs.Length} MangoTrees with {totalMangoPts} MangoPoint markers.");

            // =====================================================================
            // 7. EIGHTEEN HIDING BUSHES
            // =====================================================================
            string[] bushPrefabs =
            {
                IdyllicPrefabs + "/Bush_01_01.prefab",
                IdyllicPrefabs + "/Bush_02_01.prefab",
                IdyllicPrefabs + "/Bush_03_01.prefab"
            };
            Vector3[] coverPositions =
            {
                new Vector3(-9.5f, 0f, 1.5f),
                new Vector3( 9.5f, 0f, 1.5f),

                new Vector3(-23.5f, 0f, 29.0f),
                new Vector3(-33.5f, 0f, 19.5f),
                new Vector3(-23.5f, 0f, 12.5f),
                new Vector3(-33.5f, 0f,  2.5f),
                new Vector3(-23.5f, 0f, -9.5f),

                new Vector3( 23.5f, 0f, 29.0f),
                new Vector3( 33.5f, 0f, 19.5f),
                new Vector3( 23.5f, 0f, 12.5f),
                new Vector3( 33.5f, 0f,  2.5f),
                new Vector3( 23.5f, 0f, -9.5f),

                new Vector3(-11.5f, 0f, 22.0f),
                new Vector3(  0.0f, 0f, 23.0f),
                new Vector3( 11.5f, 0f, 22.0f),

                new Vector3(-11.5f, 0f, -32.0f),
                new Vector3(  0.0f, 0f, -33.8f),
                new Vector3( 11.5f, 0f, -32.0f)
            };
            for (int i = 0; i < coverPositions.Length; i++)
                CreateHidingBush($"HideBush_{i + 1:00}", coverPositions[i], bushPrefabs[i % bushPrefabs.Length], gHidingBushes);
            report.AppendLine($"Created {coverPositions.Length} HidingBushes.");

            // =====================================================================
            // 8. LANDMARKS: DELIVERY CART (SOUTH DOCK) + 2 ESCAPE GATES (WEST & EAST)
            // =====================================================================
            BuildDeliveryCartLandmark(new Vector3(0f, 0f, -28.0f), cartMat, deliveryGlowMat, gObjectives);
            BuildEscapeGateLandmark("EscapeGate_West", new Vector3(-37.0f, 0f, 12.0f), 90f, escapeGlowMat, woodDeckMat, gObjectives);
            BuildEscapeGateLandmark("EscapeGate_East", new Vector3(37.0f, 0f, 12.0f), -90f, escapeGlowMat, woodDeckMat, gObjectives);

            // =====================================================================
            // 9. ZONE-SPECIFIC NATURE DRESSING
            // =====================================================================
            PopulateNatureDressing(obstacleLayer, gNature, gBackdrop);

            // =====================================================================
            // 10. STANDARD CAMERA & SUNNY DAYLIGHT ATMOSPHERE
            // =====================================================================
            GameObject camObj = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(lightingRoot);
            camObj.transform.position = new Vector3(0f, 34f, -48f);
            camObj.transform.LookAt(new Vector3(0f, 0f, 2f));
            Camera cam = camObj.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 450f;

            SetupSunnyDaylightAtmosphere(lightingRoot);

            Physics.SyncTransforms();

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, OutputScenePath);
            AssetDatabase.SaveAssets();

            report.AppendLine($"Saved={saved} (Standalone scene only, Build Settings untouched)");
            Debug.Log("[OnlineCanalMap] " + report.ToString().Replace("\n", " | "));
        }

        // =========================================================================
        // ISLANDS, RAMPS & WATER
        // =========================================================================

        private static void BuildIsland(
            string name,
            Vector3 centerXZ,
            Vector2 sizeXZ,
            Material topMat,
            Material bankMat,
            int groundLayer,
            Transform parent,
            bool addShoreRamps)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = new Vector3(centerXZ.x, 0f, centerXZ.z);

            float thickness = 1.10f;
            CreateBox("TopGround", new Vector3(centerXZ.x, -thickness * 0.5f, centerXZ.z),
                new Vector3(sizeXZ.x, thickness, sizeXZ.y), topMat, groundLayer, root.transform);

            if (!addShoreRamps) return;

            float bankRun = 2.0f;
            float drop = Mathf.Abs(CanalBedY);
            float slopeLen = Mathf.Sqrt(bankRun * bankRun + drop * drop) + 0.3f;
            float pitchDeg = Mathf.Atan2(drop, bankRun) * Mathf.Rad2Deg;
            float midY = -drop * 0.5f - 0.12f;

            CreateBankRamp("Bank_North",
                new Vector3(centerXZ.x, midY, centerXZ.z + sizeXZ.y * 0.5f + bankRun * 0.45f),
                Quaternion.Euler(pitchDeg, 0f, 0f),
                new Vector3(sizeXZ.x + 1.2f, 0.28f, slopeLen), bankMat, groundLayer, root.transform);

            CreateBankRamp("Bank_South",
                new Vector3(centerXZ.x, midY, centerXZ.z - sizeXZ.y * 0.5f - bankRun * 0.45f),
                Quaternion.Euler(-pitchDeg, 0f, 0f),
                new Vector3(sizeXZ.x + 1.2f, 0.28f, slopeLen), bankMat, groundLayer, root.transform);

            CreateBankRamp("Bank_East",
                new Vector3(centerXZ.x + sizeXZ.x * 0.5f + bankRun * 0.45f, midY, centerXZ.z),
                Quaternion.Euler(0f, 0f, -pitchDeg),
                new Vector3(slopeLen, 0.28f, sizeXZ.y + 1.2f), bankMat, groundLayer, root.transform);

            CreateBankRamp("Bank_West",
                new Vector3(centerXZ.x - sizeXZ.x * 0.5f - bankRun * 0.45f, midY, centerXZ.z),
                Quaternion.Euler(0f, 0f, pitchDeg),
                new Vector3(slopeLen, 0.28f, sizeXZ.y + 1.2f), bankMat, groundLayer, root.transform);
        }

        private static void CreateBankRamp(string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, int layer, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = scale;
            go.layer = layer;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void BuildWaterSurface(Transform parent, Material waterMat)
        {
            GameObject waterPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            waterPlane.name = "Canal_WaterSurface";
            waterPlane.transform.SetParent(parent);
            waterPlane.transform.position = new Vector3(0f, WaterSurfaceY, 0f);
            waterPlane.transform.localScale = new Vector3(9.4f, 1f, 9.0f);
            UnityEngine.Object.DestroyImmediate(waterPlane.GetComponent<Collider>());
            Renderer r = waterPlane.GetComponent<Renderer>();
            r.sharedMaterial = waterMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // =========================================================================
        // BRIDGES & JUMP DITCHES
        // =========================================================================

        private static void MeasureBridgeNative(GameObject bridgePrefab, out Vector3 nativeSize, out bool spansLocalZ)
        {
            nativeSize = new Vector3(3.5f, 1.5f, 8.0f);
            spansLocalZ = true;
            if (bridgePrefab == null) return;

            GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(bridgePrefab);
            probe.transform.position = Vector3.zero;
            probe.transform.rotation = Quaternion.identity;
            probe.transform.localScale = bridgePrefab.transform.localScale;
            Renderer[] rends = probe.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = CalcBounds(rends);
                nativeSize = b.size;
                spansLocalZ = b.size.z >= b.size.x;
            }
            UnityEngine.Object.DestroyImmediate(probe);
        }

        private static void BuildCanalBridge(
            string name,
            Vector3 centerXZ,
            bool spanAlongX,
            float canalGap,
            GameObject bridgePrefab,
            Vector3 nativeSize,
            bool nativeSpansZ,
            Material deckMat,
            int groundLayer,
            Transform parent)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent);
            holder.transform.position = new Vector3(centerXZ.x, 0f, centerXZ.z);
            holder.transform.rotation = Quaternion.Euler(0f, spanAlongX ? 90f : 0f, 0f);

            float totalSpan = canalGap + 3.6f;
            float deckWidth = 4.2f;

            GameObject deck = new GameObject("WalkableDeckCollider");
            deck.layer = groundLayer;
            deck.transform.SetParent(holder.transform, false);
            deck.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            BoxCollider box = deck.AddComponent<BoxCollider>();
            box.size = new Vector3(deckWidth * 0.90f, 0.28f, totalSpan);

            for (int end = -1; end <= 1; end += 2)
            {
                GameObject ramp = new GameObject(end < 0 ? "RampCollider_A" : "RampCollider_B");
                ramp.layer = groundLayer;
                ramp.transform.SetParent(holder.transform, false);
                ramp.transform.localPosition = new Vector3(0f, 0.04f, end * (totalSpan * 0.5f + 0.55f));
                ramp.transform.localRotation = Quaternion.Euler(end * 10f, 0f, 0f);
                BoxCollider rbc = ramp.AddComponent<BoxCollider>();
                rbc.size = new Vector3(deckWidth * 0.90f, 0.20f, 1.8f);
            }

            if (bridgePrefab != null)
            {
                GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(bridgePrefab);
                vis.name = "Bridge_Visual";
                vis.transform.SetParent(holder.transform, false);
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localRotation = Quaternion.Euler(0f, nativeSpansZ ? 0f : 90f, 0f);
                foreach (Collider c in vis.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);

                float nativeLen = Mathf.Max(0.5f, nativeSpansZ ? nativeSize.z : nativeSize.x);
                float nativeWid = Mathf.Max(0.5f, nativeSpansZ ? nativeSize.x : nativeSize.z);
                float lenScale = totalSpan / nativeLen;
                float widScale = deckWidth / nativeWid;
                Vector3 baseS = bridgePrefab.transform.localScale;
                vis.transform.localScale = nativeSpansZ
                    ? new Vector3(baseS.x * widScale, baseS.y * 0.85f, baseS.z * lenScale)
                    : new Vector3(baseS.x * lenScale, baseS.y * 0.85f, baseS.z * widScale);

                Renderer[] rends = vis.GetComponentsInChildren<Renderer>(true);
                if (rends.Length > 0)
                {
                    Bounds b = CalcBounds(rends);
                    vis.transform.position += new Vector3(0f, -0.32f - b.min.y, 0f);
                }
            }
            else
            {
                CreateVisualBox("FallbackDeck", new Vector3(0f, 0.14f, 0f), new Vector3(deckWidth, 0.24f, totalSpan), deckMat, holder.transform);
            }
        }

        private static void BuildJumpDitch(
            string name,
            Vector3 bankA,
            Vector3 bankB,
            Material stoneMat,
            int groundLayer,
            Transform parent)
        {
            GameObject holder = new GameObject(name);
            holder.transform.SetParent(parent);
            Vector3 mid = (bankA + bankB) * 0.5f;
            holder.transform.position = new Vector3(mid.x, 0f, mid.z);

            Vector3 dir = bankB - bankA;
            dir.y = 0f;
            float dist = dir.magnitude;
            if (dist < 0.5f) return;
            dir.Normalize();

            float targetGap = 4.1f;
            float pierExtend = Mathf.Max(0.5f, (dist - targetGap) * 0.5f);
            Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);

            Vector3 pierAPos = bankA + dir * (pierExtend * 0.45f);
            Vector3 pierBPos = bankB - dir * (pierExtend * 0.45f);

            CreateBoxRotated("TakeoffLedge_A", new Vector3(pierAPos.x, -0.30f, pierAPos.z), rot,
                new Vector3(3.4f, 0.62f, pierExtend + 1.4f), stoneMat, groundLayer, holder.transform);
            CreateBoxRotated("TakeoffLedge_B", new Vector3(pierBPos.x, -0.30f, pierBPos.z), rot,
                new Vector3(3.4f, 0.62f, pierExtend + 1.4f), stoneMat, groundLayer, holder.transform);

            Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 markerA = bankA + dir * (pierExtend * 0.8f) + right * (side * 1.80f);
                Vector3 markerB = bankB - dir * (pierExtend * 0.8f) + right * (side * 1.80f);
                CreateVisualBoxWorld($"MarkerA_{(side < 0 ? "L" : "R")}", new Vector3(markerA.x, 0.40f, markerA.z),
                    new Vector3(0.32f, 0.80f, 0.32f), stoneMat, holder.transform);
                CreateVisualBoxWorld($"MarkerB_{(side < 0 ? "L" : "R")}", new Vector3(markerB.x, 0.40f, markerB.z),
                    new Vector3(0.32f, 0.80f, 0.32f), stoneMat, holder.transform);
            }
        }

        // =========================================================================
        // PURE MAP MANGO TREES, HIDING BUSHES & LANDMARKS (NO ONLINE SCRIPTS)
        // =========================================================================

        private static void CreateMapMangoTree(
            string name,
            Vector3 pos,
            int mangoCount,
            Vector3 openDir,
            GameObject treePrefab,
            int obstacleLayer,
            Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;

            if (treePrefab != null)
            {
                GameObject visual = UnityEngine.Object.Instantiate(treePrefab, root.transform);
                visual.name = "Tree_Visual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * treePrefab.transform.localRotation;
                visual.transform.localScale = treePrefab.transform.localScale;

                foreach (MonoBehaviour mb in visual.GetComponentsInChildren<MonoBehaviour>(true))
                    UnityEngine.Object.DestroyImmediate(mb);
                foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);

                Renderer[] rends = visual.GetComponentsInChildren<Renderer>(true);
                if (rends.Length > 0)
                {
                    Bounds b = CalcBounds(rends);
                    if (b.size.y > 0.001f)
                    {
                        float ratio = 6.2f / b.size.y;
                        visual.transform.localScale *= ratio;
                        Bounds sb = CalcBounds(rends);
                        visual.transform.position += new Vector3(pos.x - sb.center.x, pos.y - sb.min.y - 0.08f, pos.z - sb.center.z);
                    }
                }
            }

            GameObject trunkCol = new GameObject("TrunkCollider");
            trunkCol.transform.SetParent(root.transform, false);
            trunkCol.layer = obstacleLayer;
            CapsuleCollider cap = trunkCol.AddComponent<CapsuleCollider>();
            cap.radius = 0.55f;
            cap.height = 3.4f;
            cap.center = new Vector3(0f, 1.7f, 0f);

            // Clean Transform markers (no gameplay scripts attached)
            GameObject climbStart = new GameObject("ClimbStartPoint");
            climbStart.transform.SetParent(root.transform, false);
            climbStart.transform.localPosition = openDir * 1.35f + Vector3.up * 0.10f;

            GameObject climbEnd = new GameObject("ClimbEndPoint");
            climbEnd.transform.SetParent(root.transform, false);
            climbEnd.transform.localPosition = openDir * 0.90f + Vector3.up * 3.55f;

            Vector3 captureDir = Vector3.Cross(Vector3.up, openDir).normalized;
            GameObject capturePt = new GameObject("CapturePoint");
            capturePt.transform.SetParent(root.transform, false);
            capturePt.transform.localPosition = captureDir * 1.15f + Vector3.up * 0.05f;
            capturePt.transform.localRotation = Quaternion.LookRotation(captureDir, Vector3.up);

            for (int i = 0; i < mangoCount; i++)
            {
                float angle = (i / (float)mangoCount) * Mathf.PI * 2f + 0.35f;
                Vector3 localPos = new Vector3(
                    openDir.x * 0.35f + Mathf.Cos(angle) * 1.05f,
                    3.55f + (i % 2) * 0.42f,
                    openDir.z * 0.35f + Mathf.Sin(angle) * 1.05f);

                GameObject mp = new GameObject($"MangoPoint_{i + 1:00}");
                mp.transform.SetParent(root.transform, false);
                mp.transform.localPosition = localPos;
            }
        }

        private static void CreateHidingBush(string name, Vector3 pos, string bushPrefabPath, Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;

            GameObject bushPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(bushPrefabPath);
            if (bushPrefab != null)
            {
                GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(bushPrefab);
                vis.name = "Bush_Visual";
                vis.transform.SetParent(root.transform, false);
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localRotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                vis.transform.localScale = Vector3.one * 1.55f;
                foreach (Collider c in vis.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
            }

            BoxCollider trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 0.9f, 0f);
            trigger.size = new Vector3(2.5f, 1.8f, 2.5f);
        }

        private static void BuildDeliveryCartLandmark(Vector3 pos, Material cartMat, Material glowMat, Transform parent)
        {
            GameObject root = new GameObject("DeliveryCart_Zone");
            root.transform.SetParent(parent);
            root.transform.position = pos;

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 1.1f, 0f);
            col.size = new Vector3(6.2f, 2.4f, 6.2f);

            GameObject cartFbx = AssetDatabase.LoadAssetAtPath<GameObject>(CartFbxPath);
            if (cartFbx != null)
            {
                GameObject vis = UnityEngine.Object.Instantiate(cartFbx, root.transform);
                vis.name = "DeliveryCart_Visual";
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localRotation = Quaternion.Euler(0f, 22f, 0f) * cartFbx.transform.localRotation;
                vis.transform.localScale = Vector3.one;
                foreach (Collider c in vis.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);

                MeshRenderer[] rends = vis.GetComponentsInChildren<MeshRenderer>(true);
                foreach (MeshRenderer mr in rends)
                    if (cartMat != null) mr.sharedMaterial = cartMat;

                if (rends.Length > 0)
                {
                    Bounds raw = CalcBounds(rends);
                    float maxHoriz = Mathf.Max(0.01f, Mathf.Max(raw.size.x, raw.size.z));
                    vis.transform.localScale = Vector3.one * (4.2f / maxHoriz);
                    Bounds scaled = CalcBounds(rends);
                    vis.transform.position += new Vector3(pos.x - scaled.center.x, pos.y - scaled.min.y + 0.02f, pos.z - scaled.center.z);
                }
            }

            float half = 3.2f;
            float thick = 0.24f;
            CreateVisualBox("DeliveryBorder_N", new Vector3(0f, 0.04f,  half), new Vector3(half * 2f + thick, 0.04f, thick), glowMat, root.transform);
            CreateVisualBox("DeliveryBorder_S", new Vector3(0f, 0.04f, -half), new Vector3(half * 2f + thick, 0.04f, thick), glowMat, root.transform);
            CreateVisualBox("DeliveryBorder_E", new Vector3( half, 0.04f, 0f), new Vector3(thick, 0.04f, half * 2f), glowMat, root.transform);
            CreateVisualBox("DeliveryBorder_W", new Vector3(-half, 0.04f, 0f), new Vector3(thick, 0.04f, half * 2f), glowMat, root.transform);
        }

        private static void BuildEscapeGateLandmark(
            string name,
            Vector3 pos,
            float rotY,
            Material escapeGlowMat,
            Material woodMat,
            Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, rotY, 0f);

            GameObject gatePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GatePrefabPath);
            if (gatePrefab != null)
            {
                GameObject gateVis = (GameObject)PrefabUtility.InstantiatePrefab(gatePrefab);
                gateVis.name = "EscapeGate_Visual";
                gateVis.transform.SetParent(root.transform, false);
                gateVis.transform.localPosition = Vector3.zero;
                gateVis.transform.localRotation = Quaternion.identity;
                gateVis.transform.localScale = Vector3.one * 1.45f;
                foreach (Collider c in gateVis.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
            }

            CreateVisualBox("GateArch_PostL", new Vector3(-2.1f, 1.7f, 0f), new Vector3(0.32f, 3.4f, 0.32f), woodMat, root.transform);
            CreateVisualBox("GateArch_PostR", new Vector3( 2.1f, 1.7f, 0f), new Vector3(0.32f, 3.4f, 0.32f), woodMat, root.transform);
            CreateVisualBox("GateArch_Beam",  new Vector3( 0.0f, 3.35f, 0f), new Vector3(4.8f, 0.36f, 0.42f), woodMat, root.transform);
            CreateVisualBox("GateSign_Gem",   new Vector3( 0.0f, 3.72f, 0f), new Vector3(1.4f, 0.28f, 0.28f), escapeGlowMat, root.transform);

            BoxCollider col = root.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 1.4f, 1.6f);
            col.size = new Vector3(5.2f, 3.0f, 4.2f);
        }

        // =========================================================================
        // FENCES, VAULT HURDLES & NATURE DRESSING
        // =========================================================================

        private static void BuildVaultHurdle(string name, Vector3 pos, Vector3 scale, Material mat, int obstacleLayer, Transform parent)
        {
            CreateBox(name, new Vector3(pos.x, scale.y * 0.5f, pos.z), scale, mat, obstacleLayer, parent);
        }

        private static void BuildOuterPerimeterFence(int obstacleLayer, Transform parent)
        {
            Transform fenceRoot = CreateGroup("OuterPerimeterFences", parent);
            GameObject fence1 = AssetDatabase.LoadAssetAtPath<GameObject>(Fence1PrefabPath);
            GameObject fence2 = AssetDatabase.LoadAssetAtPath<GameObject>(Fence2PrefabPath);

            CreateInvisibleBarrier("Boundary_North", new Vector3(0f, 2f, 36.2f), new Vector3(80f, 4f, 1.0f), obstacleLayer, fenceRoot);
            CreateInvisibleBarrier("Boundary_South", new Vector3(0f, 2f, -37.2f), new Vector3(80f, 4f, 1.0f), obstacleLayer, fenceRoot);
            CreateInvisibleBarrier("Boundary_West",  new Vector3(-39.2f, 2f, -0.5f), new Vector3(1.0f, 4f, 75f), obstacleLayer, fenceRoot);
            CreateInvisibleBarrier("Boundary_East",  new Vector3( 39.2f, 2f, -0.5f), new Vector3(1.0f, 4f, 75f), obstacleLayer, fenceRoot);

            if (fence1 == null) return;

            float step = 3.0f;
            for (float x = -37f; x <= 37f; x += step)
            {
                if ((x > -19.5f && x < -14.5f) || (x > 14.5f && x < 19.5f)) continue;
                PlaceFenceVisual((Mathf.RoundToInt(x) % 2 == 0) ? fence1 : (fence2 ?? fence1),
                    new Vector3(x, 0f, 34.6f), 0f, fenceRoot);
            }
            for (float x = -21f; x <= 21f; x += step)
                PlaceFenceVisual(fence1, new Vector3(x, 0f, -35.6f), 0f, fenceRoot);

            for (float z = -13f; z <= 33f; z += step)
            {
                if (Mathf.Abs(z - 12f) < 3.2f) continue;
                PlaceFenceVisual(fence1, new Vector3(-37.6f, 0f, z), 90f, fenceRoot);
            }
            for (float z = -13f; z <= 33f; z += step)
            {
                if (Mathf.Abs(z - 12f) < 3.2f) continue;
                PlaceFenceVisual(fence1, new Vector3(37.6f, 0f, z), 90f, fenceRoot);
            }
        }

        private static void PopulateNatureDressing(int obstacleLayer, Transform natureRoot, Transform backdropRoot)
        {
            var rng = new System.Random(55052026);

            string[] westWillows =
            {
                IdyllicPrefabs + "/WillowTree_01_Green.prefab",
                IdyllicPrefabs + "/WillowTree_02_Green.prefab",
                IdyllicPrefabs + "/WillowTree_03_Green.prefab"
            };
            Vector3[] westTreePts =
            {
                new Vector3(-35.0f, 0f, 32.0f), new Vector3(-22.5f, 0f, 32.5f),
                new Vector3(-35.2f, 0f, 18.5f), new Vector3(-35.2f, 0f, -1.5f),
                new Vector3(-35.5f, 0f, -12.5f), new Vector3(-22.5f, 0f, -12.5f)
            };
            for (int i = 0; i < westTreePts.Length; i++)
                PlaceDecorTree($"WestWillow_{i + 1:00}", westWillows[i % westWillows.Length], westTreePts[i], (float)rng.NextDouble() * 360f, 0.92f, obstacleLayer, natureRoot);

            string[] eastTrees =
            {
                IdyllicPrefabs + "/BroadleafTree_01_Red.prefab",
                IdyllicPrefabs + "/BroadleafTree_02_Red.prefab",
                PinePrefabs + "/Pine1.prefab",
                PinePrefabs + "/Pine2.prefab"
            };
            Vector3[] eastTreePts =
            {
                new Vector3(35.0f, 0f, 32.0f), new Vector3(22.5f, 0f, 32.5f),
                new Vector3(35.2f, 0f, 18.5f), new Vector3(35.2f, 0f, -1.5f),
                new Vector3(35.5f, 0f, -12.5f), new Vector3(22.5f, 0f, -12.5f)
            };
            for (int i = 0; i < eastTreePts.Length; i++)
                PlaceDecorTree($"EastAutumnTree_{i + 1:00}", eastTrees[i % eastTrees.Length], eastTreePts[i], (float)rng.NextDouble() * 360f, 0.95f, obstacleLayer, natureRoot);

            PlaceNormalizedRockOrProp("EastLog_01", PinePrefabs + "/Log1.prefab", new Vector3(24.0f, 0f, 19.5f), 32f, 0.95f, obstacleLayer, natureRoot);
            PlaceNormalizedRockOrProp("EastLog_02", PinePrefabs + "/Log2.prefab", new Vector3(33.2f, 0f, -2.0f), -25f, 0.95f, obstacleLayer, natureRoot);

            string[] rockPaths =
            {
                IdyllicPrefabs + "/Rock_Medium_01.prefab",
                IdyllicPrefabs + "/Rock_Medium_02.prefab",
                IdyllicPrefabs + "/Rock_Medium_03.prefab",
                PinePrefabs + "/Rock1.prefab",
                PinePrefabs + "/Rock2.prefab"
            };
            Vector3[] rockPts =
            {
                new Vector3(-10.5f, 0f, -1.2f), new Vector3(10.5f, 0f, -1.2f),
                new Vector3(-32.0f, 0f, 13.5f), new Vector3(-24.2f, 0f, 1.5f), new Vector3(-25.8f, 0f, -9.5f),
                new Vector3(32.0f, 0f, 13.5f), new Vector3(24.2f, 0f, 1.5f), new Vector3(25.8f, 0f, -9.5f),
                new Vector3(-4.5f, 0f, 29.8f), new Vector3(4.5f, 0f, 29.8f),
                new Vector3(-17.8f, 0f, -21.5f), new Vector3(17.8f, 0f, -21.5f),
                new Vector3(-6.8f, 0f, -33.2f), new Vector3(6.8f, 0f, -33.2f)
            };
            for (int i = 0; i < rockPts.Length; i++)
            {
                float targetH = 1.55f + (i % 3) * 0.25f;
                PlaceNormalizedRockOrProp($"CoverBoulder_{i + 1:00}", rockPaths[i % rockPaths.Length], rockPts[i], (float)rng.NextDouble() * 360f, targetH, obstacleLayer, natureRoot);
            }

            string[] waterPlants =
            {
                IdyllicPrefabs + "/LilyPads_01.prefab",
                IdyllicPrefabs + "/LilyPads_02.prefab",
                IdyllicPrefabs + "/Waterlily_01.prefab",
                IdyllicPrefabs + "/Waterlily_02.prefab"
            };
            Vector3[] canalWaterPts =
            {
                new Vector3(-16.5f, WaterSurfaceY + 0.03f,  0.0f),
                new Vector3(-16.5f, WaterSurfaceY + 0.03f, 13.5f),
                new Vector3(-16.5f, WaterSurfaceY + 0.03f, -12.5f),
                new Vector3( 16.5f, WaterSurfaceY + 0.03f,  0.0f),
                new Vector3( 16.5f, WaterSurfaceY + 0.03f, 13.5f),
                new Vector3( 16.5f, WaterSurfaceY + 0.03f, -12.5f),
                new Vector3( -7.5f, WaterSurfaceY + 0.03f, 15.5f),
                new Vector3(  7.5f, WaterSurfaceY + 0.03f, 15.5f),
                new Vector3( -8.5f, WaterSurfaceY + 0.03f, -14.0f),
                new Vector3(  8.5f, WaterSurfaceY + 0.03f, -14.0f),
                new Vector3(-16.5f, WaterSurfaceY + 0.03f, 20.5f),
                new Vector3( 16.5f, WaterSurfaceY + 0.03f, 20.5f)
            };
            for (int i = 0; i < canalWaterPts.Length; i++)
                PlacePureVisual($"WaterPlant_{i + 1:00}", waterPlants[i % waterPlants.Length], canalWaterPts[i], (float)rng.NextDouble() * 360f, 1.35f, natureRoot);

            string[] reedPaths =
            {
                IdyllicPrefabs + "/Reeds_01.prefab",
                IdyllicPrefabs + "/Reeds_02.prefab",
                IdyllicPrefabs + "/Cattail_01.prefab",
                IdyllicPrefabs + "/Cattail_02.prefab"
            };
            Vector3[] shoreReedPts =
            {
                new Vector3(-19.4f, -0.55f, 1.5f), new Vector3(-13.6f, -0.55f, -1.5f),
                new Vector3( 19.4f, -0.55f, 1.5f), new Vector3( 13.6f, -0.55f, -1.5f),
                new Vector3(-19.4f, -0.55f, 14.0f), new Vector3(19.4f, -0.55f, 14.0f),
                new Vector3( -8.5f, -0.55f, 12.6f), new Vector3( 8.5f, -0.55f, 12.6f),
                new Vector3( -9.0f, -0.55f, -17.4f), new Vector3( 9.0f, -0.55f, -17.4f),
                new Vector3(-29.0f, -0.55f, -14.8f), new Vector3(29.0f, -0.55f, -14.8f)
            };
            for (int i = 0; i < shoreReedPts.Length; i++)
                PlacePureVisual($"CanalReeds_{i + 1:00}", reedPaths[i % reedPaths.Length], shoreReedPts[i], (float)rng.NextDouble() * 360f, 1.3f, natureRoot);

            string[] floraPaths =
            {
                IdyllicPrefabs + "/Grass_01.prefab",
                IdyllicPrefabs + "/Grass_02.prefab",
                IdyllicPrefabs + "/Flower_Yellow.prefab",
                IdyllicPrefabs + "/Flower_White.prefab",
                IdyllicPrefabs + "/Plant_01.prefab"
            };
            Rect[] grassZones =
            {
                new Rect(-11f, -8f, 22f, 18f),
                new Rect(-36f, -12f, 14f, 44f),
                new Rect( 22f, -12f, 14f, 44f),
                new Rect(-12f,  21f, 24f, 12f),
                new Rect(-19f, -34f, 38f, 14f)
            };
            int floraIdx = 1;
            foreach (Rect rz in grassZones)
            {
                for (int k = 0; k < 14; k++)
                {
                    float fx = Mathf.Lerp(rz.xMin, rz.xMax, (float)rng.NextDouble());
                    float fz = Mathf.Lerp(rz.yMin, rz.yMax, (float)rng.NextDouble());
                    if (Mathf.Abs(fx) < 6f && fz > 0f && fz < 10f) continue;
                    if (Mathf.Abs(fx) < 6f && fz < -23f && fz > -33f) continue;
                    PlacePureVisual($"Flora_{floraIdx++:000}", floraPaths[rng.Next(floraPaths.Length)],
                        new Vector3(fx, 0f, fz), (float)rng.NextDouble() * 360f, 0.9f + (float)rng.NextDouble() * 0.4f, natureRoot);
                }
            }

            string[] cliffPaths =
            {
                IdyllicPrefabs + "/Cliff_01.prefab",
                IdyllicPrefabs + "/Cliff_02.prefab",
                IdyllicPrefabs + "/Cliff_03.prefab"
            };
            string[] backdropTrees =
            {
                PinePrefabs + "/Pine1.prefab",
                PinePrefabs + "/Pine2.prefab",
                IdyllicPrefabs + "/Fir_01.prefab",
                IdyllicPrefabs + "/BroadleafTree_01_Green.prefab",
                IdyllicPrefabs + "/WillowTree_01_Green.prefab"
            };

            for (int i = 0; i < 32; i++)
            {
                float ang = (i / 32f) * Mathf.PI * 2f;
                float rx = 60f + (i % 3) * 6f;
                float rz = 56f + (i % 2) * 6f;
                Vector3 cpos = new Vector3(Mathf.Cos(ang) * rx, -1.6f, Mathf.Sin(ang) * rz);
                PlacePureVisual($"HorizonCliff_{i + 1:00}", cliffPaths[i % cliffPaths.Length], cpos, ang * Mathf.Rad2Deg + 90f, 1.95f, backdropRoot);

                Vector3 tpos = new Vector3(Mathf.Cos(ang + 0.08f) * (rx - 9f), -1.0f, Mathf.Sin(ang + 0.08f) * (rz - 8f));
                PlacePureVisual($"HorizonTree_{i + 1:00}", backdropTrees[i % backdropTrees.Length], tpos, (float)rng.NextDouble() * 360f, 1.5f, backdropRoot);
            }

            PlacePureVisual("Butterflies_West", IdyllicPrefabs + "/ButterflySpawnArea.prefab", new Vector3(-28f, 1.5f, 10f), 0f, 1f, natureRoot);
            PlacePureVisual("Butterflies_East", IdyllicPrefabs + "/ButterflySpawnArea.prefab", new Vector3(28f, 1.5f, 10f), 0f, 1f, natureRoot);
            PlacePureVisual("PollenFX_Center", IdyllicPrefabs + "/Particles.prefab", new Vector3(0f, 2.0f, 0f), 0f, 1.2f, natureRoot);
        }

        // =========================================================================
        // WARM SUNNY DAYLIGHT ATMOSPHERE
        // =========================================================================

        private static void SetupSunnyDaylightAtmosphere(Transform lightingRoot)
        {
            GameObject sunObj = new GameObject("Directional Light", typeof(Light));
            sunObj.transform.SetParent(lightingRoot);
            sunObj.transform.rotation = Quaternion.Euler(46f, -36f, 0f);

            Light sun = sunObj.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.00f, 0.95f, 0.85f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.72f;

            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMatPath);
            if (skyMat != null)
                RenderSettings.skybox = skyMat;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.60f, 0.76f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.52f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.27f, 0.18f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = new Color(0.68f, 0.84f, 0.95f);
            RenderSettings.fogDensity = 0.0020f;

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostProfilePath);
            if (profile != null)
            {
                GameObject volObj = new GameObject("PostProcessing_GlobalVolume");
                volObj.transform.SetParent(lightingRoot);
                Volume vol = volObj.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }

            DynamicGI.UpdateEnvironment();
        }

        // =========================================================================
        // GENERAL HELPERS
        // =========================================================================

        private static Transform CreateGroup(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            return go.transform;
        }

        private static Transform CreateSpawnMarker(string name, Vector3 pos, float rotY, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            return go.transform;
        }

        private static GameObject PlaceNormalizedStructure(
            string name,
            string assetPath,
            Vector3 pos,
            float rotY,
            float targetHeight,
            int obstacleLayer,
            Transform parent,
            bool addBoxCollider,
            Material overrideMat)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return null;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = name;
            inst.transform.SetParent(parent);
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f) * prefab.transform.localRotation;

            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);

            Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
            if (overrideMat != null)
            {
                foreach (Renderer r in rends)
                    r.sharedMaterial = overrideMat;
            }

            if (rends.Length > 0)
            {
                Bounds b = CalcBounds(rends);
                if (b.size.y > 0.01f && targetHeight > 0f)
                    inst.transform.localScale *= (targetHeight / b.size.y);
                Bounds sb = CalcBounds(rends);
                inst.transform.position += new Vector3(pos.x - sb.center.x, pos.y - sb.min.y - 0.08f, pos.z - sb.center.z);

                if (addBoxCollider)
                {
                    Bounds fb = CalcBounds(rends);
                    GameObject colHost = new GameObject(name + "_Collider");
                    colHost.transform.SetParent(inst.transform);
                    colHost.transform.position = fb.center;
                    colHost.transform.rotation = Quaternion.identity;
                    colHost.layer = obstacleLayer;
                    BoxCollider bc = colHost.AddComponent<BoxCollider>();
                    bc.size = new Vector3(fb.size.x * 0.82f, fb.size.y, fb.size.z * 0.82f);
                }
            }

            SetLayerRecursively(inst, obstacleLayer);
            return inst;
        }

        private static void PlaceNormalizedRockOrProp(
            string name,
            string assetPath,
            Vector3 pos,
            float rotY,
            float targetHeight,
            int obstacleLayer,
            Transform parent)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = name;
            inst.transform.SetParent(parent);
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f) * prefab.transform.localRotation;

            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);

            Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = CalcBounds(rends);
                if (b.size.y > 0.01f && targetHeight > 0f)
                    inst.transform.localScale *= (targetHeight / b.size.y);
                Bounds sb = CalcBounds(rends);
                inst.transform.position += new Vector3(pos.x - sb.center.x, pos.y - sb.min.y - 0.12f, pos.z - sb.center.z);

                Bounds fb = CalcBounds(rends);
                GameObject colHost = new GameObject("PropCol");
                colHost.transform.SetParent(inst.transform);
                colHost.transform.position = fb.center;
                colHost.transform.rotation = Quaternion.identity;
                colHost.layer = obstacleLayer;
                BoxCollider bc = colHost.AddComponent<BoxCollider>();
                bc.size = new Vector3(fb.size.x * 0.82f, fb.size.y, fb.size.z * 0.82f);
            }
            SetLayerRecursively(inst, obstacleLayer);
        }

        private static void DisablePlaneChild(GameObject go)
        {
            if (go == null) return;
            Transform planeChild = go.transform.Find("Plane");
            if (planeChild != null) planeChild.gameObject.SetActive(false);
        }

        private static void PlaceFenceVisual(GameObject prefab, Vector3 pos, float rotY, Transform parent)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetParent(parent);
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
            inst.transform.localScale = Vector3.one * 1.15f;
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);
        }

        private static void PlaceDecorTree(string name, string assetPath, Vector3 pos, float rotY, float scale, int obstacleLayer, Transform parent)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = name;
            inst.transform.SetParent(parent);
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f) * prefab.transform.localRotation;
            inst.transform.localScale = prefab.transform.localScale * scale;

            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);

            Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds b = CalcBounds(rends);
                inst.transform.position += new Vector3(0f, pos.y - b.min.y - 0.12f, 0f);
            }

            GameObject trunk = new GameObject("TrunkCol");
            trunk.transform.SetParent(inst.transform);
            trunk.transform.position = new Vector3(pos.x, pos.y + 1.5f, pos.z);
            trunk.layer = obstacleLayer;
            CapsuleCollider cap = trunk.AddComponent<CapsuleCollider>();
            cap.radius = 0.48f;
            cap.height = 3.0f;
        }

        private static void PlacePureVisual(string name, string assetPath, Vector3 pos, float rotY, float scale, Transform parent)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null) return;
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = name;
            inst.transform.SetParent(parent);
            inst.transform.position = pos;
            inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f) * prefab.transform.localRotation;
            inst.transform.localScale = prefab.transform.localScale * scale;
            foreach (Collider c in inst.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(c);
        }

        private static GameObject CreateBox(string name, Vector3 pos, Vector3 scale, Material mat, int layer, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.layer = layer;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static GameObject CreateBoxRotated(string name, Vector3 pos, Quaternion rot, Vector3 scale, Material mat, int layer, Transform parent)
        {
            GameObject go = CreateBox(name, pos, scale, mat, layer, parent);
            go.transform.rotation = rot;
            return go;
        }

        private static void CreateVisualBox(string name, Vector3 localPos, Vector3 scale, Material mat, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void CreateVisualBoxWorld(string name, Vector3 worldPos, Vector3 scale, Material mat, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = worldPos;
            go.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void CreateVisualStrip(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void CreateInvisibleBarrier(string name, Vector3 pos, Vector3 size, int layer, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.layer = layer;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.size = size;
        }

        private static Bounds CalcBounds(Renderer[] renderers)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursively(child.gameObject, layer);
        }

        private static Material GetOrCreateLitMat(string name, Color color, float smoothness, string texPath, string normalPath, Vector2 tiling)
        {
            string path = $"{MatFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (!string.IsNullOrEmpty(texPath))
            {
                Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap"))
                    {
                        mat.SetTexture("_BaseMap", tex);
                        mat.SetTextureScale("_BaseMap", tiling);
                    }
                    else
                    {
                        mat.mainTexture = tex;
                        mat.mainTextureScale = tiling;
                    }
                }
            }

            if (!string.IsNullOrEmpty(normalPath))
            {
                Texture2D norm = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (norm != null && mat.HasProperty("_BumpMap"))
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", norm);
                    mat.SetTextureScale("_BumpMap", tiling);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.65f);
                }
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateCanalWaterMat(string name)
        {
            Material mat = GetOrCreateLitMat(name, new Color(0.14f, 0.56f, 0.72f, 0.84f), 0.88f, null, WaterNormalTexPath, new Vector2(18f, 18f));
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material GetOrCreateEmissiveMat(string name, Color baseColor, Color emissionColor)
        {
            Material mat = GetOrCreateLitMat(name, baseColor, 0.35f, null, null, Vector2.one);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
                mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string name = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        private static int EnsureLayer(string name)
        {
            int existing = LayerMask.NameToLayer(name);
            if (existing >= 0) return existing;
            SerializedObject tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tags.FindProperty("layers");
            for (int i = 8; i < 32; i++)
            {
                SerializedProperty layer = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(layer.stringValue)) continue;
                layer.stringValue = name;
                tags.ApplyModifiedProperties();
                return i;
            }
            return 0;
        }
    }
}
