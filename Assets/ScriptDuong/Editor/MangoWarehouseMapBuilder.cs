using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MangoThiefAI;
using GardenOwnerAI;
using ThiefPlayer;

namespace MangoWarehouse.Editor
{
    public static class MangoWarehouseMapBuilder
    {
        private const string ScenePath = "Assets/Scenes/MangoWarehouseMap.unity";
        private const string GeneratedMatFolder = "Assets/Scenes/MangoWarehouseMaterials";
        private const string RpgPrefabs = "Assets/RPGPP_LT/Prefabs";
        private const string SkillPrefabs = "Assets/GardenOwnerGenerated";

        [MenuItem("Tools/Maps/Create Mango Warehouse Map")]
        public static void BuildMangoWarehouseMap()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[MangoWarehouseMapBuilder] Exit Play Mode before building the map.");
                return;
            }

            int groundLayer = LayerMask.NameToLayer("GardenGround");
            int obstacleLayer = LayerMask.NameToLayer("GardenObstacle");
            if (groundLayer < 0) groundLayer = 0;
            if (obstacleLayer < 0) obstacleLayer = 0;

            EnsureFolder("Assets/Scenes");
            EnsureFolder(GeneratedMatFolder);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            // Remove default camera/light so our configured ones take over cleanly
            foreach (GameObject root in scene.GetRootGameObjects())
                Object.DestroyImmediate(root);

            // --- URP Materials ---
            Material warehouseFloorMat = GetOrCreateMat("WH_ConcreteFloor", new Color(0.56f, 0.54f, 0.50f), 0.25f);
            Material yardDirtMat = GetOrCreateMat("WH_LoadingYard", new Color(0.55f, 0.46f, 0.34f), 0.15f);
            Material gardenGrassMat = GetOrCreateMat("WH_GardenGrass", new Color(0.30f, 0.50f, 0.22f), 0.10f);
            Material wallBrickMat = GetOrCreateMat("WH_BrickWall", new Color(0.62f, 0.36f, 0.24f), 0.18f);
            Material wallPlasterMat = GetOrCreateMat("WH_PlasterTrim", new Color(0.84f, 0.80f, 0.72f), 0.15f);
            Material woodBeamMat = GetOrCreateMat("WH_TimberBeam", new Color(0.36f, 0.22f, 0.12f), 0.20f);
            Material roofMetalMat = GetOrCreateMat("WH_RoofTrim", new Color(0.28f, 0.33f, 0.38f), 0.45f);
            Material mangoFruitMat = GetOrCreateMat("WH_MangoFruit", new Color(1.00f, 0.76f, 0.08f), 0.50f);

            // Root organizers
            Transform envRoot = new GameObject("--- ENVIRONMENT ---").transform;
            Transform warehouseRoot = new GameObject("Warehouse_Zone").transform;
            warehouseRoot.SetParent(envRoot);
            Transform gardenRoot = new GameObject("Garden_Zone").transform;
            gardenRoot.SetParent(envRoot);
            Transform loadingYardRoot = new GameObject("LoadingYard_Zone").transform;
            loadingYardRoot.SetParent(envRoot);
            Transform backgroundRoot = new GameObject("Background_Scenery").transform;
            backgroundRoot.SetParent(envRoot);

            Transform gameplayRoot = new GameObject("--- GAMEPLAY ---").transform;
            Transform lightingRoot = new GameObject("--- LIGHTING & CAMERA ---").transform;

            // =====================================================================
            // 1. GROUND PLANES (GardenGround Layer, Top surface exactly at Y = 0)
            // Playable area: X in [-22, +24] (46m), Z in [-20, +16] (36m)
            // =====================================================================
            // Main warehouse concrete floor: X [-20..+4], Z [-12..+12]
            CreateBox("WarehouseFloor", new Vector3(-8f, -0.25f, 0f), new Vector3(24.5f, 0.5f, 24.5f),
                warehouseFloorMat, groundLayer, warehouseRoot);

            // Connected garden grass floor: X [+4..+24], Z [-12..+14]
            CreateBox("GardenGround", new Vector3(14f, -0.26f, 1f), new Vector3(20.5f, 0.5f, 26.5f),
                gardenGrassMat, groundLayer, gardenRoot);

            // South loading yard & perimeter apron: X [-22..+24], Z [-20..-12] + north strip
            CreateBox("LoadingYardGround", new Vector3(1f, -0.27f, -16f), new Vector3(47f, 0.5f, 8.5f),
                yardDirtMat, groundLayer, loadingYardRoot);
            CreateBox("NorthPathGround", new Vector3(-8f, -0.27f, 14f), new Vector3(25f, 0.5f, 4.5f),
                yardDirtMat, groundLayer, loadingYardRoot);

            // Outer decorative grass skirt (no collider needed or default layer)
            GameObject outerSkirt = CreateBox("OuterLandscapeSkirt", new Vector3(1f, -0.35f, -2f),
                new Vector3(130f, 0.5f, 110f), gardenGrassMat, 0, backgroundRoot);
            Object.DestroyImmediate(outerSkirt.GetComponent<Collider>());

            // =====================================================================
            // 2. WAREHOUSE STRUCTURE (X: -20 to +4, Z: -12 to +12)
            // Open-top with perimeter roof eaves & overhead wooden trusses so
            // camera never gets blocked while clearly feeling like a real warehouse.
            // =====================================================================
            float wallH = 4.2f;
            float wallY = wallH * 0.5f;

            // West solid wall (X = -20, Z: -12..+12)
            CreateWarehouseWall("WH_Wall_West", new Vector3(-20f, wallY, 0f), new Vector3(0.8f, wallH, 24.8f),
                wallBrickMat, wallPlasterMat, obstacleLayer, warehouseRoot);

            // North wall with side escape door (gap X: -4..0)
            CreateWarehouseWall("WH_Wall_North_Left", new Vector3(-12f, wallY, 12f), new Vector3(16.4f, wallH, 0.8f),
                wallBrickMat, wallPlasterMat, obstacleLayer, warehouseRoot);
            CreateWarehouseWall("WH_Wall_North_Right", new Vector3(2f, wallY, 12f), new Vector3(4.4f, wallH, 0.8f),
                wallBrickMat, wallPlasterMat, obstacleLayer, warehouseRoot);
            CreateDoorHeader("WH_NorthDoor_Frame", new Vector3(-2f, 3.6f, 12f), new Vector3(4.2f, 1.2f, 0.9f),
                woodBeamMat, warehouseRoot);

            // South wall with WIDE main loading bay gate (gap X: -11..-5, width 6m)
            CreateWarehouseWall("WH_Wall_South_Left", new Vector3(-15.5f, wallY, -12f), new Vector3(9.4f, wallH, 0.8f),
                wallBrickMat, wallPlasterMat, obstacleLayer, warehouseRoot);
            CreateWarehouseWall("WH_Wall_South_Right", new Vector3(-0.5f, wallY, -12f), new Vector3(9.4f, wallH, 0.8f),
                wallBrickMat, wallPlasterMat, obstacleLayer, warehouseRoot);
            CreateDoorHeader("WH_SouthGate_Header", new Vector3(-8f, 3.85f, -12f), new Vector3(6.4f, 0.9f, 1.0f),
                woodBeamMat, warehouseRoot);

            // East wall connecting to Garden Yard (wide Garden Gate gap Z: -3..+3, width 6m)
            CreateWarehouseWall("WH_Wall_East_North", new Vector3(4f, wallY, 7.5f), new Vector3(0.8f, wallH, 9.4f),
                wallBrickMat, wallPlasterMat, obstacleLayer, warehouseRoot);
            CreateWarehouseWall("WH_Wall_East_South", new Vector3(4f, wallY, -7.5f), new Vector3(0.8f, wallH, 9.4f),
                wallBrickMat, wallPlasterMat, obstacleLayer, warehouseRoot);
            CreateDoorHeader("WH_GardenGate_Header", new Vector3(4f, 3.85f, 0f), new Vector3(1.0f, 0.9f, 6.4f),
                woodBeamMat, warehouseRoot);

            // Support pillars along warehouse walls & overhead timber rafters (visual only, no collider)
            float[] beamZs = { -11.8f, -6f, 0f, 6f, 11.8f };
            foreach (float bz in beamZs)
            {
                CreateVisualBox($"WH_Pillar_W_{bz}", new Vector3(-19.4f, wallY, bz), new Vector3(0.55f, wallH, 0.55f),
                    woodBeamMat, warehouseRoot);
                CreateVisualBox($"WH_Pillar_E_{bz}", new Vector3(3.4f, wallY, bz), new Vector3(0.55f, wallH, 0.55f),
                    woodBeamMat, warehouseRoot);
                // Overhead open timber beam (high up at Y = 4.35 so camera passes cleanly)
                CreateVisualBox($"WH_Rafter_{bz}", new Vector3(-8f, 4.35f, bz), new Vector3(24.6f, 0.35f, 0.35f),
                    woodBeamMat, warehouseRoot);
            }

            // Perimeter roof eaves (only 2.2m overhang on edges so center stays open for top-down visibility)
            CreateVisualBox("WH_Eave_West", new Vector3(-19.2f, 4.65f, 0f), new Vector3(3.2f, 0.25f, 26f),
                roofMetalMat, warehouseRoot);
            CreateVisualBox("WH_Eave_East", new Vector3(3.2f, 4.65f, 0f), new Vector3(3.2f, 0.25f, 26f),
                roofMetalMat, warehouseRoot);
            CreateVisualBox("WH_Eave_North", new Vector3(-8f, 4.65f, 11.2f), new Vector3(25f, 0.25f, 2.8f),
                roofMetalMat, warehouseRoot);
            CreateVisualBox("WH_Eave_South", new Vector3(-8f, 4.65f, -11.2f), new Vector3(25f, 0.25f, 2.8f),
                roofMetalMat, warehouseRoot);

            // =====================================================================
            // 3. WAREHOUSE INTERIOR PROPS, STORAGE AISLES, MANGO STATIONS & HIDE SPOTS
            // =====================================================================
            // Wooden pathway planks from South Gate to center, and center to East Garden Gate
            PlacePrefab(RpgPrefabs + "/Exterior/Wood_path/rpgpp_lt_wood_path_01a.prefab",
                new Vector3(-8f, 0.02f, -9.5f), Quaternion.identity, Vector3.one * 1.3f, warehouseRoot, groundLayer, false);
            PlacePrefab(RpgPrefabs + "/Exterior/Wood_path/rpgpp_lt_wood_path_01b.prefab",
                new Vector3(-8f, 0.02f, -5.5f), Quaternion.identity, Vector3.one * 1.3f, warehouseRoot, groundLayer, false);
            PlacePrefab(RpgPrefabs + "/Exterior/Wood_path/rpgpp_lt_wood_path_01a.prefab",
                new Vector3(-1.5f, 0.02f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.3f, warehouseRoot, groundLayer, false);
            PlacePrefab(RpgPrefabs + "/Exterior/Wood_path/rpgpp_lt_wood_path_01b.prefab",
                new Vector3(3.5f, 0.02f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.3f, warehouseRoot, groundLayer, false);

            // 4 Mango Storage Stations inside Warehouse (each has MangoTree script so Thief can steal mangoes!)
            List<Transform> patrolPoints = new List<Transform>();
            patrolPoints.Add(CreateMangoStorageStation("MangoStorage_NW", new Vector3(-15f, 0f, 7f),
                new Vector3(-12.8f, 0f, 7f), mangoFruitMat, obstacleLayer, warehouseRoot));
            patrolPoints.Add(CreateMangoStorageStation("MangoStorage_SW", new Vector3(-15f, 0f, -6.5f),
                new Vector3(-12.8f, 0f, -6.5f), mangoFruitMat, obstacleLayer, warehouseRoot));
            patrolPoints.Add(CreateMangoStorageStation("MangoStorage_CenterNorth", new Vector3(-7.5f, 0f, 6.5f),
                new Vector3(-7.5f, 0f, 4.3f), mangoFruitMat, obstacleLayer, warehouseRoot));
            patrolPoints.Add(CreateMangoStorageStation("MangoStorage_EastSorting", new Vector3(-1.5f, 0f, -6.5f),
                new Vector3(-1.5f, 0f, -4.3f), mangoFruitMat, obstacleLayer, warehouseRoot));

            // Storage Crate Stacks & Barrel Clusters (Warehouse cover + HideSpots)
            CreateCrateClusterWithHideSpot("CrateStack_WestMid", new Vector3(-14.5f, 0f, 0.5f),
                new Vector3(-16.5f, 0f, 0.5f), obstacleLayer, warehouseRoot);
            CreateCrateClusterWithHideSpot("CrateStack_CenterMid", new Vector3(-8f, 0f, -0.5f),
                new Vector3(-10.2f, 0f, -0.5f), obstacleLayer, warehouseRoot);
            CreateCrateClusterWithHideSpot("CrateStack_EastNorth", new Vector3(-0.5f, 0f, 6.5f),
                new Vector3(1.5f, 0f, 6.5f), obstacleLayer, warehouseRoot);

            // Decorative warehouse shelves/barrels/sacks/ladders along walls
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_barrel_01.prefab",
                new Vector3(-18.2f, 0f, 10f), Quaternion.identity, Vector3.one * 1.25f, obstacleLayer, warehouseRoot);
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_barrel_02.prefab",
                new Vector3(-16.8f, 0f, 10.2f), Quaternion.Euler(0f, 35f, 0f), Vector3.one * 1.25f, obstacleLayer, warehouseRoot);
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_sack_02_set.prefab",
                new Vector3(-18.2f, 0f, -10f), Quaternion.Euler(0f, 20f, 0f), Vector3.one * 1.3f, obstacleLayer, warehouseRoot);
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_crate_02.prefab",
                new Vector3(2.2f, 0f, -10.2f), Quaternion.Euler(0f, 10f, 0f), Vector3.one * 1.3f, obstacleLayer, warehouseRoot);
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_crate_03.prefab",
                new Vector3(2.2f, 1.05f, -10.2f), Quaternion.Euler(0f, 22f, 0f), Vector3.one * 1.1f, obstacleLayer, warehouseRoot);
            PlaceObstacleProp(RpgPrefabs + "/Props/Items/rpgpp_lt_ladder_01.prefab",
                new Vector3(-19.2f, 0f, -3f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.3f, obstacleLayer, warehouseRoot);
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_sack_open_01.prefab",
                new Vector3(-3.2f, 0f, -10.2f), Quaternion.identity, Vector3.one * 1.3f, obstacleLayer, warehouseRoot);
            PlaceObstacleProp(RpgPrefabs + "/Props/Benches/rpgpp_lt_bench_wood_01.prefab",
                new Vector3(-11.5f, 0f, 10.6f), Quaternion.identity, Vector3.one * 1.2f, obstacleLayer, warehouseRoot);

            // Warm interior warehouse point lights
            CreateWarehouseLight("WH_Light_NW", new Vector3(-14f, 4.0f, 6f), new Color(1.0f, 0.85f, 0.62f), 14f, 3.0f, lightingRoot);
            CreateWarehouseLight("WH_Light_SW", new Vector3(-14f, 4.0f, -6f), new Color(1.0f, 0.85f, 0.62f), 14f, 3.0f, lightingRoot);
            CreateWarehouseLight("WH_Light_NE", new Vector3(-2f, 4.0f, 6f), new Color(1.0f, 0.85f, 0.62f), 14f, 3.0f, lightingRoot);
            CreateWarehouseLight("WH_Light_SE", new Vector3(-2f, 4.0f, -6f), new Color(1.0f, 0.85f, 0.62f), 14f, 3.0f, lightingRoot);

            // =====================================================================
            // 4. CONNECTED GARDEN YARD (East: X +4 to +24, Z -12 to +14)
            // =====================================================================
            // Dirt/wood path entering the garden from East Warehouse Gate
            PlacePrefab(RpgPrefabs + "/Exterior/Wood_path/rpgpp_lt_wood_path_01a.prefab",
                new Vector3(7.5f, 0.02f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.3f, gardenRoot, groundLayer, false);
            PlacePrefab(RpgPrefabs + "/Exterior/Wood_path/rpgpp_lt_wood_path_01b.prefab",
                new Vector3(11.5f, 0.02f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.3f, gardenRoot, groundLayer, false);

            // Real Mango Trees (Assets/Prefabs/xoai.prefab) in the connected orchard
            Vector3[] orchardTrees =
            {
                new Vector3(10.5f, 0f, 8.0f),
                new Vector3(18.5f, 0f, 7.5f),
                new Vector3(11.5f, 0f, -7.5f),
                new Vector3(19.0f, 0f, -6.5f)
            };
            for (int i = 0; i < orchardTrees.Length; i++)
            {
                Transform pt = PlaceMangoTreePrefab($"GardenMangoTree_{i + 1}", orchardTrees[i], obstacleLayer, gardenRoot);
                if (pt != null) patrolPoints.Add(pt);
            }

            // Garden Shed, Well, Awning, and Bushes (HideSpots)
            PlaceObstacleProp(RpgPrefabs + "/Exterior/Wood_path/rpgpp_lt_shed_wood_01.prefab",
                new Vector3(20.5f, 0f, 0.5f), Quaternion.Euler(0f, -90f, 0f), Vector3.one * 1.15f, obstacleLayer, gardenRoot);
            PlaceObstacleProp(RpgPrefabs + "/Props/Misc/rpgpp_lt_well_01.prefab",
                new Vector3(14.5f, 0f, 1.0f), Quaternion.identity, Vector3.one * 1.2f, obstacleLayer, gardenRoot);

            // Garden Bushes with ThiefHideSpot
            CreateGardenBushHideSpot("GardenBush_North", new Vector3(14.5f, 0f, 9.5f),
                new Vector3(14.5f, 0f, 11.2f), obstacleLayer, gardenRoot);
            CreateGardenBushHideSpot("GardenBush_South", new Vector3(15.5f, 0f, -8.5f),
                new Vector3(15.5f, 0f, -10.2f), obstacleLayer, gardenRoot);
            CreateGardenBushHideSpot("GardenBush_MidEast", new Vector3(7.5f, 0f, -5.5f),
                new Vector3(7.5f, 0f, -7.2f), obstacleLayer, gardenRoot);

            // Garden decorative rocks, flowers, grass tufts (non-blocking tiny visuals)
            PlaceVisualProp(RpgPrefabs + "/Nature/Vegetation/Flowers/rpgpp_lt_flower_01.prefab", new Vector3(8.5f, 0f, 4.5f), 0f, 1.3f, gardenRoot);
            PlaceVisualProp(RpgPrefabs + "/Nature/Vegetation/Flowers/rpgpp_lt_flower_02.prefab", new Vector3(16.5f, 0f, 4.0f), 45f, 1.3f, gardenRoot);
            PlaceVisualProp(RpgPrefabs + "/Nature/Vegetation/Flowers/rpgpp_lt_flower_03.prefab", new Vector3(12.5f, 0f, -3.5f), 90f, 1.3f, gardenRoot);
            PlaceVisualProp(RpgPrefabs + "/Nature/Vegetation/Grass/rpgpp_lt_grass_small_01a.prefab", new Vector3(9.5f, 0f, -2.5f), 15f, 1.4f, gardenRoot);
            PlaceVisualProp(RpgPrefabs + "/Nature/Vegetation/Grass/rpgpp_lt_grass_small_01b.prefab", new Vector3(17.5f, 0f, -2.0f), 70f, 1.4f, gardenRoot);
            PlaceObstacleProp(RpgPrefabs + "/Nature/Rocks/rpgpp_lt_rock_small_01.prefab",
                new Vector3(21.5f, 0f, 11.5f), Quaternion.Euler(0f, 30f, 0f), Vector3.one * 1.4f, obstacleLayer, gardenRoot);

            // Wooden Fences enclosing the Garden & Perimeter (Obstacle layer so AI/Dog stay in bounds)
            BuildPerimeterFences(obstacleLayer, gardenRoot);

            // =====================================================================
            // 5. SOUTH LOADING YARD & THIEF CART (Wagon)
            // =====================================================================
            // Awning & crates near main loading gate
            PlaceObstacleProp(RpgPrefabs + "/Exterior/Wood_path/rpgpp_lt_awning_standing_01a.prefab",
                new Vector3(-16.5f, 0f, -15.6f), Quaternion.Euler(0f, 180f, 0f), Vector3.one * 1.0f, obstacleLayer, loadingYardRoot);
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_crate_01.prefab",
                new Vector3(-1.5f, 0f, -14.2f), Quaternion.Euler(0f, 12f, 0f), Vector3.one * 1.3f, obstacleLayer, loadingYardRoot);
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_barrel_01.prefab",
                new Vector3(-0.2f, 0f, -14.0f), Quaternion.identity, Vector3.one * 1.2f, obstacleLayer, loadingYardRoot);
            CreateGardenBushHideSpot("YardBush_SouthEast", new Vector3(6.5f, 0f, -15.5f),
                new Vector3(6.5f, 0f, -17.3f), obstacleLayer, loadingYardRoot);

            // ThiefCart using RPGPP_LT Wooden Wagon!
            GameObject cartRoot = new GameObject("ThiefCart");
            cartRoot.transform.SetParent(gameplayRoot);
            cartRoot.transform.position = new Vector3(-14.5f, 0f, -17.0f);
            PlacePrefab(RpgPrefabs + "/Props/Misc/rpgpp_lt_wagon_01.prefab",
                cartRoot.transform.position, Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.15f, cartRoot.transform, 0, false);
            GameObject deliveryPt = new GameObject("DeliveryPoint");
            deliveryPt.transform.SetParent(cartRoot.transform);
            deliveryPt.transform.localPosition = new Vector3(2.2f, 0f, 0.8f);
            ThiefCart cart = cartRoot.AddComponent<ThiefCart>();
            cart.deliveryPoint = deliveryPt.transform;

            // =====================================================================
            // 6. OUTER BACKGROUND SCENERY (Houses & Pine Trees outside fences)
            // =====================================================================
            PlaceVisualProp(RpgPrefabs + "/Buildings/Bld_closed/rpgpp_lt_building_01.prefab", new Vector3(-28f, 0f, 8f), 90f, 1.25f, backgroundRoot);
            PlaceVisualProp(RpgPrefabs + "/Buildings/Bld_closed/rpgpp_lt_building_03.prefab", new Vector3(-28f, 0f, -8f), 85f, 1.2f, backgroundRoot);
            PlaceVisualProp(RpgPrefabs + "/Nature/Vegetation/Trees/rpgpp_lt_tree_01.prefab", new Vector3(29f, 0f, 6f), 0f, 1.5f, backgroundRoot);
            PlaceVisualProp(RpgPrefabs + "/Nature/Vegetation/Trees/rpgpp_lt_tree_02.prefab", new Vector3(29f, 0f, -4f), 40f, 1.5f, backgroundRoot);
            PlaceVisualProp(RpgPrefabs + "/Nature/Vegetation/Trees/rpgpp_lt_tree_pine_01.prefab", new Vector3(-26f, 0f, 18f), 10f, 1.6f, backgroundRoot);
            PlaceVisualProp(RpgPrefabs + "/Nature/Vegetation/Trees/rpgpp_lt_tree_pine_01.prefab", new Vector3(-12f, 0f, 22f), 75f, 1.5f, backgroundRoot);
            PlaceVisualProp(RpgPrefabs + "/Nature/Vegetation/Trees/rpgpp_lt_tree_01.prefab", new Vector3(14f, 0f, 22f), 30f, 1.6f, backgroundRoot);
            PlaceVisualProp(RpgPrefabs + "/Nature/Vegetation/Trees/rpgpp_lt_tree_02.prefab", new Vector3(28f, 0f, -18f), 120f, 1.5f, backgroundRoot);

            // =====================================================================
            // 7. A* NAVIGATION GRID (Covers Warehouse + Garden + Loading Yard)
            // =====================================================================
            GameObject gridObj = new GameObject("A Star Grid");
            gridObj.transform.SetParent(gameplayRoot);
            gridObj.transform.position = new Vector3(1f, 0f, -2f);
            AStarGrid grid = gridObj.AddComponent<AStarGrid>();
            grid.worldSize = new Vector2(50f, 40f);
            grid.cellSize = 1f;
            grid.probeHeight = 4f;
            grid.groundMask = groundLayer == 0 ? ~0 : (1 << groundLayer);
            grid.obstacleMask = obstacleLayer == 0 ? 0 : (1 << obstacleLayer);
            grid.drawGrid = false;

            // =====================================================================
            // 8. GARDEN OWNER (Farmer 3D model + GardenOwner.controller + OwnerAI)
            // =====================================================================
            GameObject ownerObj = CreateOwnerCharacter(new Vector3(-6f, 0.05f, 2f), grid, patrolPoints.ToArray(), gameplayRoot);
            gardenOwner ownerComp = ownerObj.GetComponent<gardenOwner>();

            // =====================================================================
            // 9. THIEF (Ch46 3D model + ThiefPlayerController + ThiefAI)
            // =====================================================================
            GameObject thiefObj = CreateThiefCharacter(new Vector3(-11f, 0.05f, -16.5f), grid, cart, gameplayRoot);
            ThiefAI thiefAI = thiefObj.GetComponent<ThiefAI>();
            ThiefPlayerController thiefPlayer = thiefObj.GetComponent<ThiefPlayerController>();

            // =====================================================================
            // 10. CAMERA, DIRECTIONAL LIGHT & GAME MODE MANAGER
            // =====================================================================
            GameObject camObj = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camObj.transform.SetParent(lightingRoot);
            camObj.tag = "MainCamera";
            camObj.transform.position = thiefObj.transform.position + new Vector3(0f, 9f, -10f);
            camObj.transform.LookAt(thiefObj.transform.position);

            CameraFollow camFollow = camObj.AddComponent<CameraFollow>();
            camFollow.target = thiefObj.transform;
            camFollow.offset = new Vector3(0f, 8.5f, -9.5f);

            ownerComp.movementCamera = camObj.transform;
            thiefPlayer.movementCamera = camObj.transform;

            GameObject sunObj = new GameObject("Directional Light", typeof(Light));
            sunObj.transform.SetParent(lightingRoot);
            Light sun = sunObj.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.0f, 0.95f, 0.86f);
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;
            sunObj.transform.rotation = Quaternion.Euler(48f, -38f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.65f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.42f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.22f, 0.18f);

            // GameModeManager (Press F1 to switch between Thief Player / Owner AI and Owner Player / Thief AI)
            GameObject modeObj = new GameObject("GameModeManager");
            modeObj.transform.SetParent(gameplayRoot);
            GameModeManager modeMgr = modeObj.AddComponent<GameModeManager>();
            modeMgr.currentMode = GameRoleMode.PlayerIsThief_AIIsOwner;
            modeMgr.owner = ownerComp;
            modeMgr.thiefAI = thiefAI;
            modeMgr.cameraFollow = camFollow;
            modeMgr.allowRuntimeToggle = true;
            modeMgr.showModeUI = true;

            // Rebuild A* Grid after all colliders are placed
            Physics.SyncTransforms();
            grid.Rebuild();

            // Save Scene
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[MangoWarehouseMapBuilder] Built Mango Warehouse + Connected Garden map at '{ScenePath}'. " +
                      "Press Play (F1 to switch between Thief / Garden Owner).");
        }

        // =========================================================================
        // HELPER METHODS
        // =========================================================================

        private static GameObject CreateOwnerCharacter(Vector3 pos, AStarGrid grid, Transform[] patrolWaypoints, Transform parent)
        {
            GameObject farmerModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Sprite/farmer-t-pose/source/f test 2.fbx");
            GameObject ownerObj;
            if (farmerModel != null)
            {
                ownerObj = (GameObject)PrefabUtility.InstantiatePrefab(farmerModel);
                PrefabUtility.UnpackPrefabInstance(ownerObj, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            }
            else
            {
                ownerObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            }

            ownerObj.name = "ChuVuon_AI";
            ownerObj.transform.SetParent(parent);
            ownerObj.transform.position = pos;
            ownerObj.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            ownerObj.transform.localScale = Vector3.one;

            // Remove any stray colliders on mesh children so CharacterController handles collision
            foreach (Collider c in ownerObj.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(c);

            CharacterController cc = ownerObj.GetComponent<CharacterController>();
            if (cc == null) cc = ownerObj.AddComponent<CharacterController>();
            cc.radius = 0.42f;
            cc.height = 1.9f;
            cc.center = new Vector3(0f, 0.95f, 0f);
            cc.stepOffset = 0.35f;

            Animator anim = ownerObj.GetComponent<Animator>();
            if (anim == null) anim = ownerObj.AddComponent<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/GardenOwnerGenerated/GardenOwner.controller");
            anim.applyRootMotion = false;

            GardenPlayer gp = ownerObj.AddComponent<GardenPlayer>();
            gp.maxHealth = 100f;
            gp.knockoutOnZeroHealth = false;

            gardenOwner owner = ownerObj.AddComponent<gardenOwner>();
            owner.readKeyboardInput = false;
            owner.animator = anim;
            owner.navigationGrid = grid;
            owner.groundMask = grid.groundMask;
            owner.trapPrefab = AssetDatabase.LoadAssetAtPath<GardenTrap>(SkillPrefabs + "/Trap.prefab");
            owner.dogPrefab = AssetDatabase.LoadAssetAtPath<GardenDog>("Assets/Prefabs/P_GermanShepherd.prefab");
            if (owner.dogPrefab == null)
                owner.dogPrefab = AssetDatabase.LoadAssetAtPath<GardenDog>(SkillPrefabs + "/Dog.prefab");
            owner.slipperPrefab = AssetDatabase.LoadAssetAtPath<SlipperProjectile>(SkillPrefabs + "/Slipper.prefab");

            OwnerAI ai = ownerObj.AddComponent<OwnerAI>();
            ai.patrolWaypoints = patrolWaypoints;
            ai.loopPatrol = true;
            ai.idleDuration = 2.0f;
            ai.logStateChanges = true;

            return ownerObj;
        }

        private static GameObject CreateThiefCharacter(Vector3 pos, AStarGrid grid, ThiefCart cart, Transform parent)
        {
            GameObject thiefModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Sprite/Cheft/Ch46_nonPBR.fbx");
            GameObject thiefObj;
            if (thiefModel != null)
            {
                thiefObj = (GameObject)PrefabUtility.InstantiatePrefab(thiefModel);
                PrefabUtility.UnpackPrefabInstance(thiefObj, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            }
            else
            {
                thiefObj = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            }

            thiefObj.name = "Thief_Player";
            thiefObj.transform.SetParent(parent);
            thiefObj.transform.position = pos;
            thiefObj.transform.rotation = Quaternion.identity;
            thiefObj.transform.localScale = Vector3.one;

            foreach (Collider c in thiefObj.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(c);

            CharacterController cc = thiefObj.GetComponent<CharacterController>();
            if (cc == null) cc = thiefObj.AddComponent<CharacterController>();
            cc.radius = 0.4f;
            cc.height = 1.85f;
            cc.center = new Vector3(0f, 0.925f, 0f);
            cc.stepOffset = 0.35f;

            Animator anim = thiefObj.GetComponent<Animator>();
            if (anim == null) anim = thiefObj.AddComponent<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/ThiefAIGenerated/ThiefLocomotion.controller");
            anim.applyRootMotion = false;

            GardenPlayer gp = thiefObj.AddComponent<GardenPlayer>();
            gp.maxHealth = 100f;
            gp.knockoutOnZeroHealth = true;
            gp.knockoutDuration = 12f;

            thiefObj.AddComponent<ThiefInventory>();
            ThiefAnimationDriver driver = thiefObj.AddComponent<ThiefAnimationDriver>();
            ThiefMotor motor = thiefObj.AddComponent<ThiefMotor>();
            motor.navigationGrid = grid;
            thiefObj.AddComponent<ThiefPerception>();
            thiefObj.AddComponent<ThiefClimber>();
            thiefObj.AddComponent<ThiefTactics>();

            ThiefAI ai = thiefObj.AddComponent<ThiefAI>();
            ai.cartTarget = cart.transform;
            ai.logStateChanges = true;
            ai.aiStruggleWhenKnockedOut = true;
            ai.enabled = false;

            ThiefPlayerController controller = thiefObj.AddComponent<ThiefPlayerController>();
            controller.animationDriver = driver;
            controller.cartTarget = cart;

            return thiefObj;
        }

        private static Transform CreateMangoStorageStation(string name, Vector3 pos, Vector3 harvestPos,
            Material mangoMat, int obstacleLayer, Transform parent)
        {
            GameObject station = new GameObject(name);
            station.transform.SetParent(parent);
            station.transform.position = pos;

            // Sorting table + crates + mango basket
            PlaceObstacleProp(RpgPrefabs + "/Props/Tables/rpgpp_lt_table_01.prefab",
                pos, Quaternion.identity, Vector3.one * 1.3f, obstacleLayer, station.transform);
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_crate_01.prefab",
                pos + new Vector3(-1.1f, 0f, 0.5f), Quaternion.Euler(0f, 15f, 0f), Vector3.one * 1.15f, obstacleLayer, station.transform);
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_basket_01.prefab",
                pos + new Vector3(0.95f, 0f, -0.4f), Quaternion.identity, Vector3.one * 1.25f, obstacleLayer, station.transform);

            // Visual mangoes stacked on the table (linked to MangoTree.fruitVisuals so they disappear when stolen!)
            GameObject[] fruits = new GameObject[6];
            Vector3[] fruitOffsets =
            {
                new Vector3(-0.35f, 1.15f, -0.20f),
                new Vector3( 0.00f, 1.15f, -0.15f),
                new Vector3( 0.35f, 1.15f, -0.20f),
                new Vector3(-0.20f, 1.15f,  0.22f),
                new Vector3( 0.20f, 1.15f,  0.22f),
                new Vector3( 0.00f, 1.38f,  0.02f)
            };
            for (int i = 0; i < fruits.Length; i++)
            {
                GameObject mango = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                mango.name = $"Mango_{i + 1}";
                mango.transform.SetParent(station.transform);
                mango.transform.localPosition = fruitOffsets[i];
                mango.transform.localScale = new Vector3(0.24f, 0.30f, 0.22f);
                mango.GetComponent<Renderer>().sharedMaterial = mangoMat;
                Object.DestroyImmediate(mango.GetComponent<Collider>());
                fruits[i] = mango;
            }

            GameObject hp = new GameObject("HarvestPoint");
            hp.transform.SetParent(station.transform);
            hp.transform.position = harvestPos;

            MangoThiefAI.MangoTree mt = station.AddComponent<MangoThiefAI.MangoTree>();
            mt.harvestPoint = hp.transform;
            mt.capacity = 6;
            mt.startingMangoes = 6;
            mt.interactionRange = 2.0f;
            mt.regrowInterval = 18f;
            mt.fruitVisuals = fruits;

            return hp.transform;
        }

        private static Transform PlaceMangoTreePrefab(string name, Vector3 pos, int obstacleLayer, Transform parent)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/xoai.prefab");
            GameObject treeObj;
            if (prefab != null)
            {
                treeObj = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            }
            else
            {
                treeObj = new GameObject(name);
            }

            treeObj.name = name;
            treeObj.transform.SetParent(parent);
            treeObj.transform.position = pos;

            // Ensure trunk has obstacle collider so AI/Dog path around it
            if (treeObj.GetComponentInChildren<Collider>() == null)
            {
                CapsuleCollider col = treeObj.AddComponent<CapsuleCollider>();
                col.radius = 0.6f;
                col.height = 4f;
                col.center = new Vector3(0f, 2f, 0f);
            }
            SetLayerRecursively(treeObj, obstacleLayer);

            MangoThiefAI.MangoTree mt = treeObj.GetComponent<MangoThiefAI.MangoTree>();
            if (mt == null) mt = treeObj.AddComponent<MangoThiefAI.MangoTree>();
            if (mt.harvestPoint == null)
            {
                GameObject hp = new GameObject("HarvestPoint");
                hp.transform.SetParent(treeObj.transform);
                hp.transform.localPosition = new Vector3(-1.8f, 0f, 0f);
                mt.harvestPoint = hp.transform;
            }
            mt.interactionRange = Mathf.Max(mt.interactionRange, 2.0f);

            return mt.harvestPoint;
        }

        private static void CreateCrateClusterWithHideSpot(string name, Vector3 pos, Vector3 standPos, int obstacleLayer, Transform parent)
        {
            GameObject cluster = new GameObject(name);
            cluster.transform.SetParent(parent);
            cluster.transform.position = pos;

            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_crate_01.prefab",
                pos + new Vector3(0f, 0f, -0.7f), Quaternion.identity, Vector3.one * 1.35f, obstacleLayer, cluster.transform);
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_crate_02.prefab",
                pos + new Vector3(0f, 0f, 0.7f), Quaternion.Euler(0f, 8f, 0f), Vector3.one * 1.35f, obstacleLayer, cluster.transform);
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_box_wood_01.prefab",
                pos + new Vector3(0f, 1.15f, -0.55f), Quaternion.Euler(0f, 20f, 0f), Vector3.one * 1.1f, obstacleLayer, cluster.transform);
            PlaceObstacleProp(RpgPrefabs + "/Props/Containers/rpgpp_lt_barrel_02.prefab",
                pos + new Vector3(0.95f, 0f, 0.1f), Quaternion.identity, Vector3.one * 1.2f, obstacleLayer, cluster.transform);

            GameObject hideObj = new GameObject("HideSpot");
            hideObj.transform.SetParent(cluster.transform);
            hideObj.transform.position = standPos;
            ThiefHideSpot spot = hideObj.AddComponent<ThiefHideSpot>();
            spot.standPoint = hideObj.transform;
        }

        private static void CreateGardenBushHideSpot(string name, Vector3 pos, Vector3 standPos, int obstacleLayer, Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;

            PlaceObstacleProp(RpgPrefabs + "/Nature/Vegetation/Bushes/rpgpp_lt_bush_01.prefab",
                pos, Quaternion.identity, Vector3.one * 1.6f, obstacleLayer, root.transform);
            PlaceObstacleProp(RpgPrefabs + "/Nature/Vegetation/Bushes/rpgpp_lt_bush_02.prefab",
                pos + new Vector3(1.1f, 0f, 0.2f), Quaternion.Euler(0f, 55f, 0f), Vector3.one * 1.4f, obstacleLayer, root.transform);

            GameObject hideObj = new GameObject("HideSpot");
            hideObj.transform.SetParent(root.transform);
            hideObj.transform.position = standPos;
            ThiefHideSpot spot = hideObj.AddComponent<ThiefHideSpot>();
            spot.standPoint = hideObj.transform;
        }

        private static void BuildPerimeterFences(int obstacleLayer, Transform parent)
        {
            Transform fenceRoot = new GameObject("PerimeterFences").transform;
            fenceRoot.SetParent(parent);

            string fencePath = RpgPrefabs + "/Exterior/Wood_path/rpgpp_lt_fence_wood_01a.prefab";

            // East border of garden (X = 23.5, Z: -18..+13)
            for (float z = -18f; z <= 12f; z += 3.2f)
                PlaceObstacleProp(fencePath, new Vector3(23.5f, 0f, z), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.25f, obstacleLayer, fenceRoot);

            // North border of garden + north path (Z = 14.5, X: -20..+23)
            for (float x = -19.5f; x <= 22f; x += 3.2f)
                PlaceObstacleProp(fencePath, new Vector3(x, 0f, 14.5f), Quaternion.identity, Vector3.one * 1.25f, obstacleLayer, fenceRoot);

            // South border of loading yard (Z = -19.5, X: -20..+23)
            for (float x = -19.5f; x <= 22f; x += 3.2f)
                PlaceObstacleProp(fencePath, new Vector3(x, 0f, -19.5f), Quaternion.identity, Vector3.one * 1.25f, obstacleLayer, fenceRoot);

            // West border of loading yard (X = -21, Z: -19..-12) and north strip (Z: 12..14.5)
            for (float z = -18.5f; z <= -12.5f; z += 3.0f)
                PlaceObstacleProp(fencePath, new Vector3(-21f, 0f, z), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.25f, obstacleLayer, fenceRoot);
            PlaceObstacleProp(fencePath, new Vector3(-21f, 0f, 13.2f), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 1.25f, obstacleLayer, fenceRoot);
        }

        private static void CreateWarehouseWall(string name, Vector3 pos, Vector3 scale, Material brickMat, Material trimMat, int layer, Transform parent)
        {
            GameObject wall = CreateBox(name, pos, scale, brickMat, layer, parent);
            // Plaster upper accent band for visual depth
            GameObject trim = CreateVisualBox(name + "_Trim",
                new Vector3(pos.x, pos.y + scale.y * 0.35f, pos.z),
                new Vector3(scale.x + 0.08f, 0.35f, scale.z + 0.08f), trimMat, wall.transform);
            trim.transform.localScale = new Vector3(
                (scale.x + 0.08f) / scale.x,
                0.35f / scale.y,
                (scale.z + 0.08f) / scale.z);
        }

        private static void CreateDoorHeader(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
        {
            CreateVisualBox(name, pos, scale, mat, parent);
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

        private static GameObject CreateVisualBox(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject PlaceObstacleProp(string assetPath, Vector3 pos, Quaternion rot, Vector3 scale, int obstacleLayer, Transform parent)
        {
            GameObject go = PlacePrefab(assetPath, pos, rot, scale, parent, obstacleLayer, true);
            if (go != null && go.GetComponentInChildren<Collider>() == null)
            {
                Renderer r = go.GetComponentInChildren<Renderer>();
                BoxCollider bc = go.AddComponent<BoxCollider>();
                if (r != null)
                {
                    Bounds b = r.bounds;
                    bc.center = go.transform.InverseTransformPoint(b.center);
                    bc.size = new Vector3(
                        b.size.x / Mathf.Max(0.01f, scale.x),
                        b.size.y / Mathf.Max(0.01f, scale.y),
                        b.size.z / Mathf.Max(0.01f, scale.z));
                }
            }
            return go;
        }

        private static void PlaceVisualProp(string assetPath, Vector3 pos, float yaw, float uniformScale, Transform parent)
        {
            GameObject go = PlacePrefab(assetPath, pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * uniformScale, parent, 0, false);
            if (go != null)
            {
                foreach (Collider c in go.GetComponentsInChildren<Collider>())
                    Object.DestroyImmediate(c);
            }
        }

        private static GameObject PlacePrefab(string assetPath, Vector3 pos, Quaternion rot, Vector3 scale, Transform parent, int layer, bool setLayer)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogWarning($"[MangoWarehouseMapBuilder] Missing prefab: {assetPath}");
                return null;
            }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetParent(parent);
            inst.transform.position = pos;
            inst.transform.rotation = rot;
            inst.transform.localScale = scale;
            if (setLayer) SetLayerRecursively(inst, layer);
            return inst;
        }

        private static void CreateWarehouseLight(string name, Vector3 pos, Color color, float range, float intensity, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(Light));
            go.transform.SetParent(parent);
            go.transform.position = pos;
            Light l = go.GetComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursively(child.gameObject, layer);
        }

        private static Material GetOrCreateMat(string matName, Color color, float smoothness)
        {
            string path = $"{GeneratedMatFolder}/{matName}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void EnsureFolder(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            int idx = folderPath.LastIndexOf('/');
            string parent = folderPath.Substring(0, idx);
            string name = folderPath.Substring(idx + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }
}
