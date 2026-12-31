using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using MangoThiefAI;
using GardenOwnerAI;
using ThiefPlayer;

namespace GardenOwnerAI.Editor
{
    public static class ReverseModeDemoCreator
    {
        private const string OutputScenePath = "Assets/Scenes/ReverseModeDemo.unity";
        private const string SkillPrefabsFolder = "Assets/GardenOwnerGenerated";

        [MenuItem("Tools/Garden Owner AI/Create Reverse Mode Demo Scene")]
        public static void CreateDemoScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            // Ensure layers exist
            int groundLayer = LayerMask.NameToLayer("GardenGround");
            int obstacleLayer = LayerMask.NameToLayer("GardenObstacle");
            if (groundLayer < 0) groundLayer = 0; // fallback to Default if not defined
            if (obstacleLayer < 0) obstacleLayer = 0;

            // Create new scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Materials
            Material groundMat = GetMaterial("DemoGround_Reverse", new Color(0.28f, 0.45f, 0.22f));
            Material wallMat = GetMaterial("DemoWall_Reverse", new Color(0.4f, 0.4f, 0.45f));
            Material ownerMat = GetMaterial("DemoOwner_Reverse", new Color(0.9f, 0.25f, 0.2f)); // Red/orange for AI owner
            Material thiefMat = GetMaterial("DemoThief_Reverse", new Color(0.2f, 0.6f, 0.95f)); // Blue for Player thief
            Material barkMat = GetMaterial("DemoBark_Reverse", new Color(0.35f, 0.18f, 0.08f));
            Material leafMat = GetMaterial("DemoLeaf_Reverse", new Color(0.15f, 0.5f, 0.2f));
            Material mangoMat = GetMaterial("DemoMango_Reverse", new Color(1f, 0.8f, 0.1f));
            Material coverMat = GetMaterial("DemoCover_Reverse", new Color(0.25f, 0.35f, 0.2f));

            // 2. Ground
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.position = new Vector3(0f, -0.25f, 0f);
            ground.transform.localScale = new Vector3(36f, 0.5f, 36f);
            ground.layer = groundLayer;
            ground.GetComponent<Renderer>().sharedMaterial = groundMat;

            // Boundary Walls
            CreateWall("Wall_North", new Vector3(0f, 1f, 18f), new Vector3(36f, 2f, 1f), wallMat, obstacleLayer);
            CreateWall("Wall_South", new Vector3(0f, 1f, -18f), new Vector3(36f, 2f, 1f), wallMat, obstacleLayer);
            CreateWall("Wall_East", new Vector3(18f, 1f, 0f), new Vector3(1f, 2f, 36f), wallMat, obstacleLayer);
            CreateWall("Wall_West", new Vector3(-18f, 1f, 0f), new Vector3(1f, 2f, 36f), wallMat, obstacleLayer);

            // Central obstacles for hiding
            CreateWall("Obstacle_1", new Vector3(-4f, 1f, 2f), new Vector3(1f, 2f, 6f), wallMat, obstacleLayer);
            CreateWall("Obstacle_2", new Vector3(4f, 1f, -2f), new Vector3(1f, 2f, 6f), wallMat, obstacleLayer);

            // 3. AStarGrid
            GameObject gridObj = new GameObject("A Star Grid");
            AStarGrid grid = gridObj.AddComponent<AStarGrid>();
            grid.worldSize = new Vector2(36f, 36f);
            grid.cellSize = 1f;
            grid.groundMask = groundLayer == 0 ? ~0 : (1 << groundLayer);
            grid.obstacleMask = obstacleLayer == 0 ? 0 : (1 << obstacleLayer);
            grid.drawGrid = true;

            // 4. Mango Trees
            Vector3[] treePositions = new Vector3[]
            {
                new Vector3(-9f, 0f, 9f),
                new Vector3(9f, 0f, 9f),
                new Vector3(-9f, 0f, -9f),
                new Vector3(9f, 0f, -9f)
            };

            foreach (Vector3 treePos in treePositions)
            {
                CreateMangoTree(treePos, barkMat, leafMat, mangoMat, obstacleLayer);
            }

            // 5. Hide Spots
            CreateCoverWithSpots("Cover_Left", new Vector3(-6f, 0f, -2f), coverMat, obstacleLayer);
            CreateCoverWithSpots("Cover_Right", new Vector3(6f, 0f, 2f), coverMat, obstacleLayer);

            // 6. Thief Cart
            GameObject cartObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cartObj.name = "ThiefCart";
            cartObj.transform.position = new Vector3(-13f, 0.5f, -13f);
            cartObj.transform.localScale = new Vector3(1.4f, 1f, 1.4f);
            ThiefCart cart = cartObj.AddComponent<ThiefCart>();
            cartObj.GetComponent<Renderer>().sharedMaterial = mangoMat;

            // 7. Thief (Player Character + AI components for F1 role switching)
            GameObject thiefObj = CreateCharacter("Thief (Player)", new Vector3(-11f, 0.05f, -11f), thiefMat);
            GardenPlayer thiefGardenPlayer = thiefObj.GetComponent<GardenPlayer>();
            thiefGardenPlayer.knockoutOnZeroHealth = true;
            thiefGardenPlayer.knockoutDuration = 12f;
            thiefGardenPlayer.struggleBoostPerPress = 0.75f;
            thiefGardenPlayer.recoveryHealthPercent = 0.6f;
            thiefGardenPlayer.wakeUpOwnerStunDuration = 3f;
            thiefGardenPlayer.wakeUpStunRadius = 5f;

            ThiefInventory inventory = thiefObj.AddComponent<ThiefInventory>();
            ThiefAnimationDriver animDriver = thiefObj.AddComponent<ThiefAnimationDriver>();
            ThiefMotor thiefMotor = thiefObj.AddComponent<ThiefMotor>();
            thiefMotor.navigationGrid = grid;
            thiefObj.AddComponent<ThiefPerception>();
            thiefObj.AddComponent<ThiefClimber>();
            thiefObj.AddComponent<ThiefTactics>();
            ThiefAI thiefAI = thiefObj.AddComponent<ThiefAI>();
            thiefAI.cartTarget = cart.transform;
            thiefAI.logStateChanges = true;
            thiefAI.aiStruggleWhenKnockedOut = true;
            thiefAI.enabled = false;

            ThiefPlayerController thiefPlayer = thiefObj.AddComponent<ThiefPlayerController>();
            thiefPlayer.animationDriver = animDriver;
            thiefPlayer.cartTarget = cart;

            // 8. Garden Owner (AI + Player-ready for F1 role switching)
            GameObject ownerObj = CreateCharacter("Garden Owner (AI)", new Vector3(0f, 0.05f, 0f), ownerMat);
            GardenPlayer ownerGardenPlayer = ownerObj.GetComponent<GardenPlayer>();
            ownerGardenPlayer.knockoutOnZeroHealth = false;

            gardenOwner owner = ownerObj.AddComponent<gardenOwner>();
            owner.readKeyboardInput = false;
            owner.navigationGrid = grid;
            owner.groundMask = grid.groundMask;
            owner.attackDamage = 35f;
            owner.attackRange = 2.3f;
            owner.attackArc = 130f;
            owner.attackCooldown = 1.2f;
            owner.pickupRange = 2.5f;
            owner.tieToTreeRange = 3.2f;
            owner.trapPrefab = AssetDatabase.LoadAssetAtPath<GardenTrap>(SkillPrefabsFolder + "/Trap.prefab");
            owner.dogPrefab = AssetDatabase.LoadAssetAtPath<GardenDog>(SkillPrefabsFolder + "/Dog.prefab");
            owner.slipperPrefab = AssetDatabase.LoadAssetAtPath<SlipperProjectile>(SkillPrefabsFolder + "/Slipper.prefab");

            OwnerAI ownerAI = ownerObj.AddComponent<OwnerAI>();
            ownerAI.logStateChanges = true;

            // 9. Camera with CameraFollow
            GameObject camObj = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            Camera cam = camObj.GetComponent<Camera>();
            camObj.tag = "MainCamera";
            camObj.transform.position = thiefObj.transform.position + new Vector3(0f, 8f, -9f);
            camObj.transform.LookAt(thiefObj.transform.position);

            CameraFollow camFollow = camObj.AddComponent<CameraFollow>();
            camFollow.target = thiefObj.transform;
            camFollow.offset = new Vector3(0f, 7f, -8f);

            thiefPlayer.movementCamera = cam.transform;
            owner.movementCamera = cam.transform;

            // 10. Directional Light
            GameObject lightObj = new GameObject("Sun", typeof(Light));
            Light sun = lightObj.GetComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // 11. GameModeManager
            GameObject managerObj = new GameObject("GameModeManager");
            GameModeManager manager = managerObj.AddComponent<GameModeManager>();
            manager.currentMode = GameRoleMode.PlayerIsThief_AIIsOwner;
            manager.owner = owner;
            manager.thiefAI = thiefAI;
            manager.cameraFollow = camFollow;
            manager.allowRuntimeToggle = true;

            // Rebuild AStarGrid
            grid.Rebuild();

            // Save Scene
            EditorSceneManager.SaveScene(scene, OutputScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log($"[ReverseModeDemoCreator] Successfully created demo scene at: {OutputScenePath}\n"
                + "Role: Player = THIEF (WASD to move, Shift to run, E to harvest mangoes near trees, deliver to cart).\n"
                + "AI = GARDEN OWNER (Patrols, detects you, throws slippers, places traps, and calls dogs).\n"
                + "Press F1 at any time to switch roles!");

            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(OutputScenePath));
        }

        private static GameObject CreateCharacter(string name, Vector3 position, Material mat)
        {
            GameObject root = new GameObject(name);
            root.transform.position = position;

            CharacterController cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = Vector3.up * 0.9f;
            cc.stepOffset = 0.35f;

            root.AddComponent<GardenPlayer>();

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "Model Visual";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.up * 0.9f;
            visual.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.GetComponent<Renderer>().sharedMaterial = mat;

            return root;
        }

        private static void CreateWall(string name, Vector3 pos, Vector3 scale, Material mat, int layer)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = name;
            wall.transform.position = pos;
            wall.transform.localScale = scale;
            wall.layer = layer;
            wall.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static void CreateMangoTree(Vector3 pos, Material bark, Material leaf, Material fruit, int obstacleLayer)
        {
            GameObject tree = new GameObject("Mango Tree");
            tree.transform.position = pos;

            // Trunk
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = Vector3.up * 1.5f;
            trunk.transform.localScale = new Vector3(0.8f, 1.5f, 0.8f);
            trunk.layer = obstacleLayer;
            trunk.GetComponent<Renderer>().sharedMaterial = bark;

            // Canopy
            GameObject canopy = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            canopy.name = "Canopy";
            canopy.transform.SetParent(tree.transform, false);
            canopy.transform.localPosition = Vector3.up * 3.5f;
            canopy.transform.localScale = new Vector3(3.6f, 2.2f, 3.6f);
            Object.DestroyImmediate(canopy.GetComponent<Collider>());
            canopy.GetComponent<Renderer>().sharedMaterial = leaf;

            // MangoTree component
            MangoThiefAI.MangoTree mango = tree.AddComponent<MangoThiefAI.MangoTree>();
            GameObject harvestPoint = new GameObject("Harvest Point");
            harvestPoint.transform.SetParent(tree.transform, false);
            harvestPoint.transform.localPosition = Vector3.forward * 1.6f;
            mango.harvestPoint = harvestPoint.transform;

            // Fruits visuals
            mango.fruitVisuals = new GameObject[4];
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.PI / 2f;
                Vector3 fruitPos = new Vector3(Mathf.Cos(angle) * 1.3f, 2.6f, Mathf.Sin(angle) * 1.3f);
                GameObject f = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                f.name = $"Mango_{i}";
                f.transform.SetParent(tree.transform, false);
                f.transform.localPosition = fruitPos;
                f.transform.localScale = Vector3.one * 0.35f;
                Object.DestroyImmediate(f.GetComponent<Collider>());
                f.GetComponent<Renderer>().sharedMaterial = fruit;
                mango.fruitVisuals[i] = f;
            }
        }

        private static void CreateCoverWithSpots(string name, Vector3 pos, Material mat, int obstacleLayer)
        {
            GameObject cover = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cover.name = name;
            cover.transform.position = pos + Vector3.up * 0.8f;
            cover.transform.localScale = new Vector3(2f, 1.6f, 2f);
            cover.layer = obstacleLayer;
            cover.GetComponent<Renderer>().sharedMaterial = mat;

            Vector3[] offsets = new Vector3[]
            {
                Vector3.forward * 1.6f,
                Vector3.back * 1.6f,
                Vector3.left * 1.6f,
                Vector3.right * 1.6f
            };

            foreach (Vector3 offset in offsets)
            {
                GameObject spot = new GameObject("HideSpot");
                spot.transform.SetParent(cover.transform, false);
                spot.transform.localPosition = offset;
                spot.AddComponent<ThiefHideSpot>();
            }
        }

        private static Material GetMaterial(string name, Color color)
        {
            string matPath = $"Assets/GardenOwnerGenerated/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                mat.color = color;
                AssetDatabase.CreateAsset(mat, matPath);
            }
            return mat;
        }
    }
}
