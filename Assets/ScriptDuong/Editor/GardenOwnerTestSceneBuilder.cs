using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using GardenOwnerAI;
using MangoThiefAI;
using ThiefPlayer;

namespace ScriptDuong.EditorTools
{
    /// <summary>
    /// Creates a compact, ready-to-play test orchard scene (38m x 38m) where the player
    /// directly controls the Garden Owner to test melee attacks, laser alarm traps,
    /// slipper throws, German Shepherd dog pursuit + leash return, carrying, and tying thieves to trees with rope.
    /// </summary>
    public static class GardenOwnerTestSceneBuilder
    {
        private const string OutputScenePath = "Assets/Scenes/GardenOwnerTestScene.unity";
        private const string MatFolder = "Assets/Scenes/GardenOwnerTestMaterials";

        private const string OwnerPrefabPath = "Assets/Prefabs/Owner_AI.prefab";
        private const string ThiefPrefabPath = "Assets/Prefabs/Thief_Player.prefab";
        private const string TrapPrefabPath = "Assets/Sprite/BuildMap/GardenOwnerGenerated/Trap.prefab";
        private const string SlipperPrefabPath = "Assets/Sprite/BuildMap/GardenOwnerGenerated/Slipper.prefab";
        private const string DogPrefabPath = "Assets/Prefabs/P_GermanShepherd.prefab";
        private const string RopePrefabPath = "Assets/Resources/RopeTie.prefab";

        private const string MangoTreePrefabPath = "Assets/Prefabs/Meshy_AI_Mango_Tree_20261104_texture.prefab";
        private const string MangoFruitPrefabPath = "Assets/Prefabs/Mango/source/base/base.obj";
        private const string MangoFruitMatPath = "Assets/Prefabs/Mango/Materials/texture_diffuse.mat";
        private const string Bush1PrefabPath = "Assets/Sprite/BuildMap/Idyllic Fantasy Nature/Prefabs/Bush_01_01.prefab";
        private const string Bush2PrefabPath = "Assets/Sprite/BuildMap/Idyllic Fantasy Nature/Prefabs/Bush_02_01.prefab";
        private const string CartFbxPath = "Assets/Sprite/old-wooden-cart/source/Telega 2.fbx";
        private const string CartMatPath = "Assets/Sprite/old-wooden-cart/Materials/OldWoodenCart_Mat.mat";

        private const float YardSize = 38f;
        private const float HalfYard = YardSize * 0.5f;

        [MenuItem("Tools/Garden Owner/Create Garden Owner Test Scene")]
        public static void CreateTestScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[OwnerTestScene] Exit Play Mode before creating the test scene.");
                return;
            }

            int groundLayer = EnsureLayer("GardenGround");
            int obstacleLayer = EnsureLayer("GardenObstacle");
            int groundMask = 1 << groundLayer;
            int obstacleMask = 1 << obstacleLayer;

            EnsureFolder("Assets/Scenes");
            EnsureFolder(MatFolder);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Materials
            Material grassMat = GetOrCreateMat("TestYard_Grass", new Color(0.29f, 0.49f, 0.23f), 0.08f);
            Material outerGrassMat = GetOrCreateMat("TestYard_OuterGrass", new Color(0.24f, 0.42f, 0.19f), 0.05f);
            Material dirtPathMat = GetOrCreateMat("TestYard_DirtPath", new Color(0.56f, 0.45f, 0.31f), 0.10f);
            Material woodFenceMat = GetOrCreateMat("TestYard_WoodFence", new Color(0.42f, 0.27f, 0.15f), 0.18f);
            Material stoneWallMat = GetOrCreateMat("TestYard_StoneObstacle", new Color(0.50f, 0.49f, 0.46f), 0.15f);
            Material mangoMat = GetOrCreateMat("TestYard_MangoFallback", new Color(1f, 0.78f, 0.12f), 0.45f);

            // Organizers
            Transform envRoot = new GameObject("--- ENVIRONMENT ---").transform;
            Transform gameplayRoot = new GameObject("--- GAMEPLAY ---").transform;
            Transform lightingRoot = new GameObject("--- LIGHTING & CAMERA ---").transform;

            // 1. Flat Playable Ground (top surface at Y = 0)
            GameObject ground = CreateBox("Ground_PlayableYard", new Vector3(0f, -0.25f, 0f),
                new Vector3(YardSize, 0.5f, YardSize), grassMat, groundLayer, envRoot);

            // Decorative dirt cross paths (visual only, slightly raised 0.01m, no collider)
            CreateDecorativeStrip("DirtPath_NS", new Vector3(0f, 0.01f, 0f), new Vector3(3.2f, 0.02f, YardSize - 2f), dirtPathMat, envRoot);
            CreateDecorativeStrip("DirtPath_EW", new Vector3(0f, 0.01f, 0f), new Vector3(YardSize - 2f, 0.02f, 3.2f), dirtPathMat, envRoot);

            // Outer decorative ground skirt so edges look natural
            GameObject outerSkirt = CreateBox("Ground_OuterSkirt", new Vector3(0f, -0.32f, 0f),
                new Vector3(120f, 0.5f, 120f), outerGrassMat, 0, envRoot);
            UnityEngine.Object.DestroyImmediate(outerSkirt.GetComponent<Collider>());

            // 2. Wooden Perimeter Fence (compact 38m x 38m arena, low enough not to block camera)
            Transform fenceRoot = new GameObject("Perimeter_Fence").transform;
            fenceRoot.SetParent(envRoot);
            BuildFenceSide("Fence_North", new Vector3(0f, 0f, HalfYard), YardSize, 0f, woodFenceMat, obstacleLayer, fenceRoot);
            BuildFenceSide("Fence_South", new Vector3(0f, 0f, -HalfYard), YardSize, 0f, woodFenceMat, obstacleLayer, fenceRoot);
            BuildFenceSide("Fence_East", new Vector3(HalfYard, 0f, 0f), YardSize, 90f, woodFenceMat, obstacleLayer, fenceRoot);
            BuildFenceSide("Fence_West", new Vector3(-HalfYard, 0f, 0f), YardSize, 90f, woodFenceMat, obstacleLayer, fenceRoot);

            // 3. Low Stone Obstacles / Dividers (great for testing Dog A* cornering & line-of-sight traps)
            Transform obstacleRoot = new GameObject("Obstacles").transform;
            obstacleRoot.SetParent(envRoot);
            CreateBox("GardenWall_West", new Vector3(-5.5f, 0.7f, 1.5f), new Vector3(1.1f, 1.4f, 5.2f), stoneWallMat, obstacleLayer, obstacleRoot);
            CreateBox("GardenWall_East", new Vector3(5.5f, 0.7f, -1.5f), new Vector3(1.1f, 1.4f, 5.2f), stoneWallMat, obstacleLayer, obstacleRoot);
            CreateBox("GardenWall_NorthCenter", new Vector3(0f, 0.7f, 7.5f), new Vector3(4.5f, 1.4f, 1.1f), stoneWallMat, obstacleLayer, obstacleRoot);

            // 4. Real Mango Trees (5 trees spaced cleanly across the compact yard)
            Transform treesRoot = new GameObject("MangoTrees").transform;
            treesRoot.SetParent(gameplayRoot);
            GameObject treePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MangoTreePrefabPath);
            GameObject fruitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MangoFruitPrefabPath);

            Vector3[] treePositions =
            {
                new Vector3(-11f, 0f, 11f),
                new Vector3( 11f, 0f, 11f),
                new Vector3(-12f, 0f, -3f),
                new Vector3( 12f, 0f, -4f),
                new Vector3(  0f, 0f, 13f)
            };

            for (int i = 0; i < treePositions.Length; i++)
            {
                CreateMangoTree($"MangoTree_{i + 1:00}", treePositions[i], treePrefab, fruitPrefab, mangoMat, obstacleLayer, treesRoot);
            }

            // 5. Hiding Bushes for Thief AI stealth
            Transform bushesRoot = new GameObject("HidingBushes").transform;
            bushesRoot.SetParent(gameplayRoot);
            GameObject bush1 = AssetDatabase.LoadAssetAtPath<GameObject>(Bush1PrefabPath);
            GameObject bush2 = AssetDatabase.LoadAssetAtPath<GameObject>(Bush2PrefabPath);
            Vector3[] bushPositions =
            {
                new Vector3(-8.5f, 0f, 5.5f),
                new Vector3( 8.5f, 0f, 4.5f),
                new Vector3(-7.0f, 0f, -9.0f),
                new Vector3( 7.5f, 0f, -9.5f)
            };
            for (int i = 0; i < bushPositions.Length; i++)
            {
                CreateHidingBush($"Bush_{i + 1:00}", bushPositions[i], (i % 2 == 0) ? bush1 : bush2, grassMat, bushesRoot);
            }

            // 6. Thief Cart (South-West corner)
            ThiefCart thiefCart = CreateThiefCart(new Vector3(-13.5f, 0f, -13.5f), woodFenceMat, gameplayRoot);

            // 7. AStarGrid covering the whole compact yard
            GameObject gridObj = new GameObject("AStarGrid");
            gridObj.transform.SetParent(gameplayRoot);
            gridObj.transform.position = Vector3.zero;
            AStarGrid grid = gridObj.AddComponent<AStarGrid>();
            grid.worldSize = new Vector2(YardSize, YardSize);
            grid.cellSize = 1f;
            grid.probeHeight = 4f;
            grid.agentRadius = 0.45f;
            grid.agentHeight = 1.6f;
            grid.groundMask = groundMask;
            grid.obstacleMask = obstacleMask;
            grid.drawGrid = false;

            // 8. Garden Owner (PLAYER-CONTROLLED!)
            gardenOwner owner = SpawnGardenOwnerPlayer(new Vector3(0f, 0.05f, -11f), grid, groundMask, gameplayRoot);

            // 9. Thief (AI-CONTROLLED — actively steals mangoes, flees, hides, triggers alarm traps, can be KO'd & tied to trees!)
            ThiefAI thiefAI = SpawnThiefAI(new Vector3(-9.5f, 0.05f, 8.5f), grid, thiefCart, gameplayRoot);

            // 10. Third-Person Camera following Garden Owner
            GameObject camObj = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camObj.transform.SetParent(lightingRoot);
            camObj.tag = "MainCamera";
            Camera cam = camObj.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 250f;
            camObj.transform.position = owner.transform.position + new Vector3(0f, 4.5f, -6f);
            camObj.transform.LookAt(owner.transform.position + Vector3.up * 1.4f);

            CameraFollow camFollow = camObj.AddComponent<CameraFollow>();
            camFollow.target = owner.transform;
            camFollow.freeLookThirdPerson = true;
            camFollow.distance = 5.6f;
            camFollow.defaultPitch = 20f;
            camFollow.targetHeight = 1.45f;
            camFollow.shoulderOffset = 0.35f;
            camFollow.collisionLayers = groundMask | obstacleMask;
            camFollow.lockCursorInGameplay = true;

            owner.movementCamera = cam.transform;
            ThiefPlayerController thiefCtrl = thiefAI.GetComponent<ThiefPlayerController>();
            if (thiefCtrl != null) thiefCtrl.movementCamera = cam.transform;

            // 11. Bright Afternoon Sunlight + Skybox
            GameObject lightObj = new GameObject("Directional Light", typeof(Light));
            lightObj.transform.SetParent(lightingRoot);
            Light sun = lightObj.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.35f;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.shadows = LightShadows.Soft;
            lightObj.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.60f, 0.62f);
            RenderSettings.fog = false;

            // 12. GameModeManager defaulting to Player = Garden Owner, AI = Thief
            GameObject modeObj = new GameObject("GameModeManager");
            modeObj.transform.SetParent(gameplayRoot);
            GameModeManager modeMgr = modeObj.AddComponent<GameModeManager>();
            modeMgr.currentMode = GameRoleMode.PlayerIsOwner_AIIsThief;
            modeMgr.owner = owner;
            modeMgr.thiefAI = thiefAI;
            modeMgr.cameraFollow = camFollow;
            modeMgr.allowRuntimeToggle = true;
            modeMgr.showModeUI = true;

            // Ensure Physics transforms & A* grid are baked cleanly
            Physics.SyncTransforms();
            grid.Rebuild();

            EditorSceneManager.SaveScene(scene, OutputScenePath);
            AssetDatabase.SaveAssets();

            Selection.activeGameObject = owner.gameObject;
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(OutputScenePath));
            Debug.Log($"[OwnerTestScene] Created playable Garden Owner test scene at '{OutputScenePath}'!\n"
                + "Controls (Player = Garden Owner): WASD move, Shift run, Space jump, LeftClick/F punch, "
                + "G grab knocked-out thief / tie to tree with rope, Q laser alarm trap, E summon dog, R throw slipper, Tab unlock cursor, F1 switch role.");
        }

        private static gardenOwner SpawnGardenOwnerPlayer(Vector3 pos, AStarGrid grid, int groundMask, Transform parent)
        {
            GameObject ownerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(OwnerPrefabPath);
            GameObject ownerObj;
            if (ownerPrefab != null)
            {
                ownerObj = (GameObject)PrefabUtility.InstantiatePrefab(ownerPrefab);
                ownerObj.name = "GardenOwner_Player";
            }
            else
            {
                ownerObj = new GameObject("GardenOwner_Player", typeof(CharacterController), typeof(GardenPlayer), typeof(gardenOwner));
            }

            ownerObj.transform.SetParent(parent);
            ownerObj.transform.position = pos;
            ownerObj.transform.rotation = Quaternion.identity;

            gardenOwner owner = ownerObj.GetComponent<gardenOwner>();
            if (owner == null) owner = ownerObj.AddComponent<gardenOwner>();

            owner.readKeyboardInput = true;
            owner.navigationGrid = grid;
            owner.groundMask = groundMask;
            owner.trapPrefab = AssetDatabase.LoadAssetAtPath<GardenTrap>(TrapPrefabPath);
            owner.slipperPrefab = AssetDatabase.LoadAssetAtPath<SlipperProjectile>(SlipperPrefabPath);
            owner.dogPrefab = AssetDatabase.LoadAssetAtPath<GardenDog>(DogPrefabPath);
            owner.showDebugSwingVisual = false;
            owner.maxActiveTraps = 3;
            owner.tieDistanceFromTrunk = 0.42f;

            OwnerAI ownerAI = ownerObj.GetComponent<OwnerAI>();
            if (ownerAI != null) ownerAI.enabled = false;

            return owner;
        }

        private static ThiefAI SpawnThiefAI(Vector3 pos, AStarGrid grid, ThiefCart cart, Transform parent)
        {
            GameObject thiefPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ThiefPrefabPath);
            GameObject thiefObj;
            if (thiefPrefab != null)
            {
                thiefObj = (GameObject)PrefabUtility.InstantiatePrefab(thiefPrefab);
                thiefObj.name = "Thief_AI";
            }
            else
            {
                thiefObj = new GameObject("Thief_AI", typeof(CharacterController), typeof(GardenPlayer), typeof(ThiefAI));
            }

            thiefObj.transform.SetParent(parent);
            thiefObj.transform.position = pos;
            thiefObj.transform.rotation = Quaternion.Euler(0f, 160f, 0f);

            GardenPlayer gp = thiefObj.GetComponent<GardenPlayer>();
            if (gp != null)
            {
                gp.knockoutOnZeroHealth = true;
                gp.ropeVisualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RopePrefabPath);
            }

            ThiefMotor motor = thiefObj.GetComponent<ThiefMotor>();
            if (motor != null) motor.navigationGrid = grid;

            ThiefInventory inv = thiefObj.GetComponent<ThiefInventory>();
            if (inv != null && inv.capacity <= 0) inv.capacity = 3;

            ThiefAI ai = thiefObj.GetComponent<ThiefAI>();
            if (ai == null) ai = thiefObj.AddComponent<ThiefAI>();
            ai.enableMangoMission = true;
            ai.cartTarget = cart != null ? cart.transform : null;
            ai.deliveryCount = 3;
            ai.aiStruggleWhenKnockedOut = true;
            ai.enabled = true;

            ThiefPlayerController ctrl = thiefObj.GetComponent<ThiefPlayerController>();
            if (ctrl != null)
            {
                ctrl.cartTarget = cart;
                ctrl.enabled = false;
            }

            return ai;
        }

        private static void CreateMangoTree(
            string name,
            Vector3 pos,
            GameObject treePrefab,
            GameObject fruitPrefab,
            Material fallbackFruitMat,
            int obstacleLayer,
            Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;

            // Visual 3D mango tree model (preserve prefab's native -90 X rotation and 500x import scale!)
            if (treePrefab != null)
            {
                GameObject visual = UnityEngine.Object.Instantiate(treePrefab, root.transform);
                visual.name = "Tree_Visual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * treePrefab.transform.localRotation;
                visual.transform.localScale = treePrefab.transform.localScale;

                // Remove inner MangoTree script (the parent MangoTree_0X root owns it) and messy mesh colliders
                foreach (MangoThiefAI.MangoTree innerMt in visual.GetComponentsInChildren<MangoThiefAI.MangoTree>(true))
                    UnityEngine.Object.DestroyImmediate(innerMt);
                foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);

                Renderer[] rends = visual.GetComponentsInChildren<Renderer>(true);
                if (rends.Length > 0)
                {
                    Bounds b = CalcBounds(rends);
                    float targetHeight = 6.2f;
                    if (b.size.y > 0.0001f)
                    {
                        float ratio = targetHeight / b.size.y;
                        visual.transform.localScale *= ratio;
                        Bounds sb = CalcBounds(rends);
                        visual.transform.position += new Vector3(pos.x - sb.center.x, pos.y - sb.min.y, pos.z - sb.center.z);
                        Bounds finalB = CalcBounds(rends);
                        Debug.Log($"[OwnerTestScene] {name} bounds={finalB.size:F2}, minY={finalB.min.y:F2}, maxY={finalB.max.y:F2}");
                    }
                }
            }

            // Clean trunk collider on GardenObstacle layer (for A* obstacle & tree-tying anchor)
            GameObject trunkCol = new GameObject("TrunkCollider");
            trunkCol.transform.SetParent(root.transform, false);
            trunkCol.layer = obstacleLayer;
            CapsuleCollider cap = trunkCol.AddComponent<CapsuleCollider>();
            cap.radius = 0.52f;
            cap.height = 3.2f;
            cap.center = new Vector3(0f, 1.6f, 0f);

            // Harvest Point facing yard center
            Vector3 toCenter = (Vector3.zero - pos);
            toCenter.y = 0f;
            Vector3 harvestDir = toCenter.sqrMagnitude > 0.01f ? toCenter.normalized : Vector3.forward;

            GameObject harvestPt = new GameObject("HarvestPoint");
            harvestPt.transform.SetParent(root.transform, false);
            harvestPt.transform.localPosition = harvestDir * 1.45f;

            // MangoTree gameplay component + 6 visible mangoes in canopy
            MangoThiefAI.MangoTree mangoTree = root.AddComponent<MangoThiefAI.MangoTree>();
            mangoTree.harvestPoint = harvestPt.transform;
            mangoTree.capacity = 6;
            mangoTree.startingMangoes = 6;
            mangoTree.interactionRange = 2.0f;
            mangoTree.regrowInterval = 14f;

            GameObject[] fruits = new GameObject[6];
            Material fruitMat = AssetDatabase.LoadAssetAtPath<Material>(MangoFruitMatPath);
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f * Mathf.Deg2Rad;
                Vector3 localFruitPos = new Vector3(Mathf.Cos(ang) * 1.15f, 2.75f + (i % 2) * 0.35f, Mathf.Sin(ang) * 1.15f);
                GameObject f;
                if (fruitPrefab != null)
                {
                    f = (GameObject)PrefabUtility.InstantiatePrefab(fruitPrefab, root.transform);
                    if (f == null) f = UnityEngine.Object.Instantiate(fruitPrefab, root.transform);
                    foreach (Collider c in f.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(c);
                    foreach (Rigidbody rb in f.GetComponentsInChildren<Rigidbody>(true))
                        UnityEngine.Object.DestroyImmediate(rb);
                    if (fruitMat != null)
                    {
                        foreach (Renderer r in f.GetComponentsInChildren<Renderer>(true))
                            r.sharedMaterial = fruitMat;
                    }
                    f.transform.localScale = Vector3.one * 0.35f;
                }
                else
                {
                    f = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    f.transform.SetParent(root.transform, false);
                    f.transform.localScale = Vector3.one * 0.28f;
                    UnityEngine.Object.DestroyImmediate(f.GetComponent<Collider>());
                    f.GetComponent<Renderer>().sharedMaterial = fallbackFruitMat;
                }
                f.name = $"Fruit_{i + 1}";
                f.transform.localPosition = localFruitPos;
                fruits[i] = f;
            }
            mangoTree.fruitVisuals = fruits;
        }

        private static void CreateHidingBush(string name, Vector3 pos, GameObject bushPrefab, Material fallbackMat, Transform parent)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent);
            root.transform.position = pos;

            if (bushPrefab != null)
            {
                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(bushPrefab, root.transform);
                if (visual == null) visual = UnityEngine.Object.Instantiate(bushPrefab, root.transform);
                visual.name = "Bush_Visual";
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localScale = Vector3.one * 1.35f;
                foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
            }
            else
            {
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.transform.SetParent(root.transform, false);
                sphere.transform.localPosition = Vector3.up * 0.7f;
                sphere.transform.localScale = new Vector3(2.2f, 1.4f, 2.2f);
                UnityEngine.Object.DestroyImmediate(sphere.GetComponent<Collider>());
                sphere.GetComponent<Renderer>().sharedMaterial = fallbackMat;
            }

            root.AddComponent<ThiefHideSpot>();
        }

        private static ThiefCart CreateThiefCart(Vector3 pos, Material fallbackMat, Transform parent)
        {
            GameObject root = new GameObject("ThiefCart");
            root.transform.SetParent(parent);
            root.transform.position = pos;

            GameObject cartFbx = AssetDatabase.LoadAssetAtPath<GameObject>(CartFbxPath);
            Material cartMat = AssetDatabase.LoadAssetAtPath<Material>(CartMatPath);
            if (cartFbx != null)
            {
                GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(cartFbx, root.transform);
                if (vis == null) vis = UnityEngine.Object.Instantiate(cartFbx, root.transform);
                vis.name = "Cart_ModelVisual";
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localRotation = Quaternion.Euler(0f, 35f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                vis.transform.localScale = Vector3.one;
                foreach (Collider c in vis.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);

                MeshRenderer[] rends = vis.GetComponentsInChildren<MeshRenderer>(true);
                foreach (MeshRenderer mr in rends)
                    if (cartMat != null) mr.sharedMaterial = cartMat;

                if (rends.Length > 0)
                {
                    Bounds raw = CalcBounds(rends);
                    float maxH = Mathf.Max(0.01f, Mathf.Max(raw.size.x, raw.size.z));
                    vis.transform.localScale = Vector3.one * (3.2f / maxH);
                    Bounds scaled = CalcBounds(rends);
                    vis.transform.position += new Vector3(pos.x - scaled.center.x, pos.y - scaled.min.y, pos.z - scaled.center.z);
                }
            }
            else
            {
                GameObject box = CreateBox("Cart_Box", Vector3.up * 0.45f, new Vector3(1.8f, 0.9f, 2.4f), fallbackMat, 0, root.transform);
                UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
            }

            ThiefCart cart = root.AddComponent<ThiefCart>();
            cart.deliveryRadius = 3.0f;
            cart.enableCarryBeacon = false;
            return cart;
        }

        private static void BuildFenceSide(
            string name,
            Vector3 centerPos,
            float length,
            float yaw,
            Material mat,
            int obstacleLayer,
            Transform parent)
        {
            GameObject side = new GameObject(name);
            side.transform.SetParent(parent);
            side.transform.position = centerPos;
            side.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Invisible solid collision barrier for consistent A* & CharacterController blocking
            GameObject barrier = new GameObject("BarrierCollider");
            barrier.transform.SetParent(side.transform, false);
            barrier.layer = obstacleLayer;
            BoxCollider bc = barrier.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 1.0f, 0f);
            bc.size = new Vector3(length, 2.0f, 0.5f);

            // Two horizontal rails
            CreateVisualBox("Rail_Low", new Vector3(0f, 0.45f, 0f), new Vector3(length, 0.14f, 0.10f), mat, side.transform);
            CreateVisualBox("Rail_High", new Vector3(0f, 1.05f, 0f), new Vector3(length, 0.14f, 0.10f), mat, side.transform);

            // Fence posts every 3.8m
            int posts = Mathf.RoundToInt(length / 3.8f);
            for (int i = 0; i <= posts; i++)
            {
                float x = Mathf.Lerp(-length * 0.5f, length * 0.5f, (float)i / posts);
                CreateVisualBox($"Post_{i}", new Vector3(x, 0.65f, 0f), new Vector3(0.20f, 1.35f, 0.20f), mat, side.transform);
            }
        }

        private static GameObject CreateBox(string name, Vector3 pos, Vector3 scale, Material mat, int layer, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.layer = layer;
            go.GetComponent<Renderer>().sharedMaterial = mat;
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

        private static void CreateDecorativeStrip(string name, Vector3 pos, Vector3 scale, Material mat, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Bounds CalcBounds(Renderer[] renderers)
        {
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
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

        private static Material GetOrCreateMat(string name, Color color, float smoothness)
        {
            string path = MatFolder + "/" + name + ".mat";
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
            EditorUtility.SetDirty(mat);
            return mat;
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
