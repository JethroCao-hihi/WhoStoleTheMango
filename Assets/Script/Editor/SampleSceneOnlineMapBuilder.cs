using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SampleSceneOnlineMapBuilder
{
    [MenuItem("Tools/SampleScene/Complete 4-Island Online Map")]
    public static void BuildCompleteOnlineMap()
    {
        var scene = EditorSceneManager.GetActiveScene();
        var sb = new StringBuilder();
        sb.AppendLine($"Building 4-Island Online Map in scene: {scene.path}");

        int groundLayer = LayerMask.NameToLayer("GardenGround");
        if (groundLayer < 0) groundLayer = 0;
        int obstacleLayer = LayerMask.NameToLayer("GardenObstacle");
        if (obstacleLayer < 0) obstacleLayer = 0;

        // 1. Inspect the 4 island chunks under MAP and unify their ground layer
        GameObject mapRoot = GameObject.Find("MAP");
        if (mapRoot == null || mapRoot.transform.childCount < 4)
        {
            Debug.LogError("[SampleSceneBuilder] Could not find 'MAP' with 4 island chunks!");
            return;
        }

        var islandBounds = new List<Bounds>();
        foreach (Transform chunk in mapRoot.transform)
        {
            chunk.gameObject.layer = groundLayer;
            // Find the largest MeshRenderer inside this chunk (the actual island ground terrain mesh!)
            Renderer bestGroundRenderer = null;
            float bestArea = -1f;
            foreach (Renderer r in chunk.GetComponentsInChildren<Renderer>(false))
            {
                float area = r.bounds.size.x * r.bounds.size.z;
                if (area > bestArea)
                {
                    bestArea = area;
                    bestGroundRenderer = r;
                }
            }

            Bounds b;
            if (bestGroundRenderer != null)
            {
                bestGroundRenderer.gameObject.layer = groundLayer;
                MeshFilter mf = bestGroundRenderer.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && bestGroundRenderer.GetComponent<Collider>() == null)
                {
                    var mc = bestGroundRenderer.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
                else if (bestGroundRenderer.GetComponent<Collider>() != null)
                {
                    bestGroundRenderer.GetComponent<Collider>().enabled = true;
                }
                b = bestGroundRenderer.bounds;
                sb.AppendLine($"Island '{chunk.name}' ground mesh='{bestGroundRenderer.name}': X=[{b.min.x:F2} .. {b.max.x:F2}], Y=[{b.min.y:F2} .. {b.max.y:F2}], Z=[{b.min.z:F2} .. {b.max.z:F2}]");
            }
            else
            {
                b = CalcRendererBounds(chunk.gameObject);
                sb.AppendLine($"Island '{chunk.name}' fallback bounds: X=[{b.min.x:F2} .. {b.max.x:F2}], Y=[{b.min.y:F2} .. {b.max.y:F2}], Z=[{b.min.z:F2} .. {b.max.z:F2}]");
            }
            islandBounds.Add(b);
        }

        // Sort islands into SW, SE, NW, NE by center X and Z
        islandBounds.Sort((a, b) => a.center.z.CompareTo(b.center.z));
        Bounds southA = islandBounds[0], southB = islandBounds[1];
        Bounds northA = islandBounds[2], northB = islandBounds[3];

        Bounds sw = southA.center.x < southB.center.x ? southA : southB;
        Bounds se = southA.center.x < southB.center.x ? southB : southA;
        Bounds nw = northA.center.x < northB.center.x ? northA : northB;
        Bounds ne = northA.center.x < northB.center.x ? northB : northA;

        // Compute exact cross-river centerlines and channel widths!
        float westBankX  = Mathf.Min(sw.max.x, nw.max.x);
        float eastBankX  = Mathf.Max(se.min.x, ne.min.x);
        float riverCenterX = (westBankX + eastBankX) * 0.5f;
        float riverGapX  = Mathf.Max(4f, eastBankX - westBankX);

        float southBankZ = Mathf.Min(sw.max.z, se.max.z);
        float northBankZ = Mathf.Max(nw.min.z, ne.min.z);
        float riverCenterZ = (southBankZ + northBankZ) * 0.5f;
        float riverGapZ  = Mathf.Max(4f, northBankZ - southBankZ);

        Bounds totalMap = sw;
        totalMap.Encapsulate(se);
        totalMap.Encapsulate(nw);
        totalMap.Encapsulate(ne);

        sb.AppendLine($"Cross-River X center={riverCenterX:F2} (gap={riverGapX:F2}m, banks={westBankX:F2}..{eastBankX:F2})");
        sb.AppendLine($"Cross-River Z center={riverCenterZ:F2} (gap={riverGapZ:F2}m, banks={southBankZ:F2}..{northBankZ:F2})");

        // Clean up any previous generated root so re-running is idempotent
        GameObject oldGen = GameObject.Find("OnlineMap_Additions");
        if (oldGen != null) Object.DestroyImmediate(oldGen);

        GameObject root       = new GameObject("OnlineMap_Additions");
        GameObject gBridges   = new GameObject("01_River_Bridges");      gBridges.transform.SetParent(root.transform);
        GameObject gBuildings = new GameObject("02_House_And_Towers");   gBuildings.transform.SetParent(root.transform);
        GameObject gLamps     = new GameObject("03_Lamps");              gLamps.transform.SetParent(root.transform);
        GameObject gFences    = new GameObject("04_Fences_And_Gates");   gFences.transform.SetParent(root.transform);
        GameObject gMango     = new GameObject("05_MangoTrees");         gMango.transform.SetParent(root.transform);
        GameObject gRocks     = new GameObject("06_Cover_Rocks");        gRocks.transform.SetParent(root.transform);
        GameObject gBushes    = new GameObject("07_Hiding_Bushes");      gBushes.transform.SetParent(root.transform);
        GameObject gBackdrop  = new GameObject("08_Horizon_Backdrop");   gBackdrop.transform.SetParent(root.transform);

        Physics.SyncTransforms();

        // Helper: sample exact ground Y on the 4 islands
        int groundMask = 1 << groundLayer;
        System.Func<float, float, float> sampleGroundY = (x, z) =>
        {
            Vector3 origin = new Vector3(x, totalMap.max.y + 40f, z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 150f, groundMask, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hitAny, 150f, ~0, QueryTriggerInteraction.Ignore))
                return hitAny.point.y;
            return 0f;
        };

        var prefabCache = new Dictionary<string, GameObject>();
        System.Func<string, Vector3, float, float, Transform, float, bool, GameObject> spawn =
        (path, xzPos, rotY, scaleMult, parent, yOffset, groundByBounds) =>
        {
            if (!prefabCache.ContainsKey(path))
                prefabCache[path] = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject prefab = prefabCache[path];
            if (prefab == null) return null;

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.transform.SetParent(parent);
            inst.transform.localScale = prefab.transform.localScale * scaleMult;
            inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f) * prefab.transform.localRotation;

            float gy = sampleGroundY(xzPos.x, xzPos.z);
            inst.transform.position = new Vector3(xzPos.x, gy + yOffset, xzPos.z);

            if (groundByBounds)
            {
                Bounds ib = CalcRendererBounds(inst);
                inst.transform.position += new Vector3(0f, (gy + yOffset) - ib.min.y, 0f);
            }
            return inst;
        };

        System.Action<GameObject, int> addMeshCollidersAndLayer = (go, layer) =>
        {
            if (go == null) return;
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(false))
            {
                if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }
        };

        System.Action<Transform, Vector3, float, float> addWarmLight = (parent, worldPos, range, intensity) =>
        {
            var lgo = new GameObject("WarmLight");
            lgo.transform.SetParent(parent);
            lgo.transform.position = worldPos;
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.76f, 0.40f);
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
        };

        // =====================================================================
        // 2. SIX WOODEN BRIDGES CONNECTING ALL 4 ISLANDS ACROSS THE CROSS RIVER
        // =====================================================================
        string bridgePath = "Assets/Holotna/Mountain/Prefabs/Bridge01.prefab";
        GameObject bridgeAsset = AssetDatabase.LoadAssetAtPath<GameObject>(bridgePath);
        Material woodMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Idyllic Fantasy Nature/Materials/Branches/Branch.mat");

        // Measure Bridge01 native orientation once
        bool bridgeSpansLocalZ = true;
        Vector3 bridgeNativeSize = new Vector3(4f, 2f, 10f);
        if (bridgeAsset != null)
        {
            GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(bridgeAsset);
            probe.transform.position = Vector3.zero;
            probe.transform.rotation = bridgeAsset.transform.localRotation;
            Bounds pb = CalcRendererBounds(probe);
            bridgeNativeSize = pb.size;
            bridgeSpansLocalZ = pb.size.z >= pb.size.x;
            Object.DestroyImmediate(probe);
            sb.AppendLine($"Bridge01 native size=({bridgeNativeSize.x:F2}, {bridgeNativeSize.y:F2}, {bridgeNativeSize.z:F2}), spansZ={bridgeSpansLocalZ}");
        }

        System.Action<string, Vector3, bool, float> placeRiverBridge = (bName, centerXZ, spanAlongX, gapWidth) =>
        {
            // Sample bank ground height on BOTH sides of the river so bridge sits flush on the banks!
            Vector3 bankA = spanAlongX
                ? new Vector3(westBankX - 2.5f, 0f, centerXZ.z)
                : new Vector3(centerXZ.x, 0f, southBankZ - 2.5f);
            Vector3 bankB = spanAlongX
                ? new Vector3(eastBankX + 2.5f, 0f, centerXZ.z)
                : new Vector3(centerXZ.x, 0f, northBankZ + 2.5f);

            float yA = sampleGroundY(bankA.x, bankA.z);
            float yB = sampleGroundY(bankB.x, bankB.z);
            float bankY = Mathf.Max(yA, yB);

            float desiredSpan = gapWidth + 6.0f; // 3m solid landing onto both grass banks!
            float desiredWidth = 4.8f;

            GameObject holder = new GameObject(bName);
            holder.transform.SetParent(gBridges.transform);
            holder.transform.position = new Vector3(centerXZ.x, bankY, centerXZ.z);
            holder.transform.rotation = Quaternion.Euler(0f, spanAlongX ? 90f : 0f, 0f);

            if (bridgeAsset != null)
            {
                GameObject br = (GameObject)PrefabUtility.InstantiatePrefab(bridgeAsset);
                br.name = "BridgeModel";
                br.transform.SetParent(holder.transform, false);
                float rotAdjust = bridgeSpansLocalZ ? 0f : 90f;
                br.transform.localRotation = Quaternion.Euler(0f, rotAdjust, 0f) * bridgeAsset.transform.localRotation;

                float nativeLen = Mathf.Max(0.5f, bridgeSpansLocalZ ? bridgeNativeSize.z : bridgeNativeSize.x);
                float nativeWid = Mathf.Max(0.5f, bridgeSpansLocalZ ? bridgeNativeSize.x : bridgeNativeSize.z);
                float sLen = desiredSpan / nativeLen;
                float sWid = desiredWidth / nativeWid;

                Vector3 baseScale = bridgeAsset.transform.localScale;
                br.transform.localScale = bridgeSpansLocalZ
                    ? new Vector3(baseScale.x * sWid, baseScale.y * Mathf.Clamp(sWid, 0.8f, 1.35f), baseScale.z * sLen)
                    : new Vector3(baseScale.x * sLen, baseScale.y * Mathf.Clamp(sWid, 0.8f, 1.35f), baseScale.z * sWid);

                // Align visual bottom/deck nicely with bankY
                Bounds bb = CalcRendererBounds(br);
                float targetTopY = bankY + 0.55f;
                br.transform.position += new Vector3(0f, targetTopY - bb.max.y + 0.55f, 0f);
                addMeshCollidersAndLayer(br, groundLayer);
            }

            // Add smooth invisible/wood walkable deck collider + end ramps on GardenGround layer so players never snag on steps!
            GameObject walkDeck = new GameObject("WalkableDeckCollider");
            walkDeck.layer = groundLayer;
            walkDeck.transform.SetParent(holder.transform, false);
            walkDeck.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            var box = walkDeck.AddComponent<BoxCollider>();
            box.size = new Vector3(desiredWidth * 0.88f, 0.35f, desiredSpan - 1.5f);

            for (int side = -1; side <= 1; side += 2)
            {
                GameObject ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ramp.name = side < 0 ? "Ramp_Start" : "Ramp_End";
                ramp.layer = groundLayer;
                ramp.transform.SetParent(holder.transform, false);
                ramp.transform.localPosition = new Vector3(0f, -0.05f, side * (desiredSpan * 0.5f - 0.4f));
                ramp.transform.localRotation = Quaternion.Euler(side * 10f, 0f, 0f);
                ramp.transform.localScale = new Vector3(desiredWidth * 0.86f, 0.25f, 3.2f);
                if (woodMat != null) ramp.GetComponent<Renderer>().sharedMaterial = woodMat;
            }
        };

        float swMidZ = Mathf.Lerp(sw.min.z + 10f, southBankZ - 8f, 0.68f);
        float swOuterZ = Mathf.Lerp(sw.min.z + 12f, southBankZ - 10f, 0.28f);
        float nwMidZ = Mathf.Lerp(northBankZ + 8f, nw.max.z - 10f, 0.32f);
        float nwOuterZ = Mathf.Lerp(northBankZ + 10f, nw.max.z - 12f, 0.72f);
        float westMidX = Mathf.Lerp(sw.min.x + 12f, westBankX - 8f, 0.62f);
        float eastMidX = Mathf.Lerp(eastBankX + 8f, se.max.x - 12f, 0.38f);

        placeRiverBridge("Bridge_South_Inner", new Vector3(riverCenterX, 0f, swMidZ),   true,  riverGapX);
        placeRiverBridge("Bridge_South_Outer", new Vector3(riverCenterX, 0f, swOuterZ), true,  riverGapX);
        placeRiverBridge("Bridge_North_Inner", new Vector3(riverCenterX, 0f, nwMidZ),   true,  riverGapX);
        placeRiverBridge("Bridge_North_Outer", new Vector3(riverCenterX, 0f, nwOuterZ), true,  riverGapX);
        placeRiverBridge("Bridge_West_Main",   new Vector3(westMidX, 0f, riverCenterZ), false, riverGapZ);
        placeRiverBridge("Bridge_East_Main",   new Vector3(eastMidX, 0f, riverCenterZ), false, riverGapZ);

        // =====================================================================
        // 3. OWNER HOUSE (NW Inner Homestead), SHED (SE Dropoff), & 4 WATCHTOWERS (1 per Island)
        // =====================================================================
        string housePath = "Assets/Sprite/suburban-house/source/house.fbx";
        string shedPath  = "Assets/RPGPP_LT/Prefabs/Exterior/Wood_path/rpgpp_lt_shed_wood_01.prefab";
        string towerPath = "Assets/Sprite/watchtower/source/Watchtower.fbx";
        string hangLampPath   = "Assets/Sprite/gothic-light/source/Gothic_Light_003.fbx";
        string streetLampPath = "Assets/Sprite/street-light-lamp-spotlight-10mb/source/02.fbx";

        // Place Owner House prominently on NW Island overlooking the crossroads
        Vector3 houseTarget = new Vector3(
            Mathf.Lerp(nw.min.x, westBankX, 0.62f),
            0f,
            Mathf.Lerp(northBankZ, nw.max.z, 0.36f));

        GameObject house = spawn(housePath, houseTarget, 155f, 0.9f, gBuildings.transform, 0f, false);
        if (house != null)
        {
            house.name = "Owner_House";
            Bounds hb = CalcRendererBounds(house);
            float hGround = sampleGroundY(houseTarget.x, houseTarget.z);
            house.transform.position += new Vector3(houseTarget.x - hb.center.x, (hGround - 0.12f) - hb.min.y, houseTarget.z - hb.center.z);
            addMeshCollidersAndLayer(house, obstacleLayer);

            // 2 Hanging Lamps on House porch
            Bounds hb2 = CalcRendererBounds(house);
            Vector3 porchFront = new Vector3(hb2.center.x, 0f, hb2.min.z + 1.2f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 lp = porchFront + new Vector3(s * 3.0f, 0f, 0f);
                var hl = spawn(hangLampPath, lp, 180f, 1.0f, gLamps.transform, 3.0f, false);
                if (hl != null)
                {
                    hl.name = $"HouseLamp_{(s < 0 ? "L" : "R")}";
                    addWarmLight(hl.transform, hl.transform.position + Vector3.down * 0.35f, 14f, 4.0f);
                }
            }
        }

        // Place Wooden Shed / Thief Storage Landmark on SE Island
        Vector3 shedTarget = new Vector3(
            Mathf.Lerp(eastBankX, se.max.x, 0.58f),
            0f,
            Mathf.Lerp(se.min.z, southBankZ, 0.35f));
        GameObject shed = spawn(shedPath, shedTarget, -45f, 1.25f, gBuildings.transform, -0.05f, true);
        if (shed != null)
        {
            shed.name = "Thief_StorageShed";
            addMeshCollidersAndLayer(shed, obstacleLayer);
        }

        // 4 Watchtowers - 1 on EACH of the 4 islands overlooking the groves & river!
        Vector3[] towerTargets =
        {
            new Vector3(Mathf.Lerp(sw.min.x, westBankX, 0.35f), 0f, Mathf.Lerp(sw.min.z, southBankZ, 0.65f)), // SW Tower
            new Vector3(Mathf.Lerp(eastBankX, se.max.x, 0.38f), 0f, Mathf.Lerp(se.min.z, southBankZ, 0.68f)), // SE Tower
            new Vector3(Mathf.Lerp(nw.min.x, westBankX, 0.30f), 0f, Mathf.Lerp(northBankZ, nw.max.z, 0.72f)), // NW Tower
            new Vector3(Mathf.Lerp(eastBankX, ne.max.x, 0.55f), 0f, Mathf.Lerp(northBankZ, ne.max.z, 0.52f))  // NE Tower
        };
        float[] towerRots = { 45f, -45f, 135f, -135f };
        for (int i = 0; i < 4; i++)
        {
            GameObject tw = spawn(towerPath, towerTargets[i], towerRots[i], 0.92f, gBuildings.transform, 0f, false);
            if (tw != null)
            {
                tw.name = $"Watchtower_Island_{i + 1:00}";
                Transform planeChild = tw.transform.Find("Plane");
                if (planeChild != null) planeChild.gameObject.SetActive(false);

                Bounds tb = CalcRendererBounds(tw);
                float ty = sampleGroundY(towerTargets[i].x, towerTargets[i].z);
                tw.transform.position += new Vector3(0f, (ty - 0.12f) - tb.min.y, 0f);
                addMeshCollidersAndLayer(tw, obstacleLayer);

                Vector3 toCenter = (new Vector3(riverCenterX, 0f, riverCenterZ) - towerTargets[i]).normalized;
                Vector3 lp = towerTargets[i] + toCenter * 1.4f;
                var hl = spawn(hangLampPath, lp, towerRots[i], 1.0f, gLamps.transform, 4.7f, false);
                if (hl != null)
                {
                    hl.name = $"TowerLamp_{i + 1:00}";
                    addWarmLight(hl.transform, hl.transform.position + Vector3.down * 0.35f, 15f, 4.2f);
                }
            }
        }

        // Street Lamps at every main bridge approach (12 lamps lighting the crossroads & bridges!)
        Vector3[] bridgeLampPos =
        {
            new Vector3(westBankX - 3.5f, 0f, swMidZ + 3.2f), new Vector3(eastBankX + 3.5f, 0f, swMidZ + 3.2f),
            new Vector3(westBankX - 3.5f, 0f, swOuterZ - 3.2f), new Vector3(eastBankX + 3.5f, 0f, swOuterZ - 3.2f),
            new Vector3(westBankX - 3.5f, 0f, nwMidZ - 3.2f), new Vector3(eastBankX + 3.5f, 0f, nwMidZ - 3.2f),
            new Vector3(westBankX - 3.5f, 0f, nwOuterZ + 3.2f), new Vector3(eastBankX + 3.5f, 0f, nwOuterZ + 3.2f),
            new Vector3(westMidX - 3.2f, 0f, southBankZ - 3.5f), new Vector3(westMidX - 3.2f, 0f, northBankZ + 3.5f),
            new Vector3(eastMidX + 3.2f, 0f, southBankZ - 3.5f), new Vector3(eastMidX + 3.2f, 0f, northBankZ + 3.5f)
        };
        for (int i = 0; i < bridgeLampPos.Length; i++)
        {
            var sl = spawn(streetLampPath, bridgeLampPos[i], (i % 2 == 0) ? 90f : -90f, 0.95f, gLamps.transform, 0f, true);
            if (sl != null)
            {
                sl.name = $"BridgeLamp_{i + 1:00}";
                sl.layer = obstacleLayer;
                var col = sl.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 2.4f, 0f);
                col.radius = 0.22f;
                col.height = 4.8f;
                addWarmLight(sl.transform, sl.transform.position + Vector3.up * 4.3f, 14f, 4.0f);
            }
        }

        // Wooden Fence & Gate around Owner Homestead courtyard + riverside safety rails
        string fencePath = "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Fence_Wood_01.prefab";
        string gatePath  = "Assets/Polytope Studio/Lowpoly_Village/Prefabs/Modular/Fence/PT_Modular_Gate_Wood_01.prefab";
        var frontGate = spawn(gatePath, houseTarget + new Vector3(0f, 0f, -11.5f), 0f, 1f, gFences.transform, 0.05f, false);
        if (frontGate != null) { frontGate.name = "Homestead_Gate"; frontGate.layer = obstacleLayer; }
        for (float dx = -12f; dx <= 12f; dx += 2.2f)
        {
            if (Mathf.Abs(dx) < 3.0f) continue;
            var f = spawn(fencePath, houseTarget + new Vector3(dx, 0f, -11.5f), 0f, 1f, gFences.transform, 0.05f, false);
            if (f != null) f.layer = obstacleLayer;
        }

        // =====================================================================
        // 4. UPRIGHT MANGO TREES, COVER ROCKS & HIDING BUSHES ACROSS ALL 4 ISLANDS
        // =====================================================================
        // Ensure existing 2 mango trees ('xoai', 'xoai (1)') sit cleanly grounded on SW island
        foreach (string existingMango in new[] { "xoai", "xoai (1)" })
        {
            GameObject em = GameObject.Find(existingMango);
            if (em != null)
            {
                Bounds eb = CalcRendererBounds(em);
                float gy = sampleGroundY(em.transform.position.x, em.transform.position.z);
                em.transform.position += new Vector3(0f, (gy - 0.15f) - eb.min.y, 0f);
                EditorUtility.SetDirty(em.transform);
            }
        }

        string mangoPath = "Assets/Prefabs/xoai.prefab";
        string[] rockPaths =
        {
            "Assets/InnerverseInteractive/Ultimate Nature – Starter/Environment/Rocks/Cliffs/Prefabs/UNS_Rock_Cliff_01.prefab",
            "Assets/InnerverseInteractive/Ultimate Nature – Starter/Environment/Rocks/Cliffs/Prefabs/UNS_Rock_Cliff_02.prefab",
            "Assets/InnerverseInteractive/Ultimate Nature – Starter/Environment/Rocks/Forest/Prefabs/UNS_Standard_Rock_01.prefab",
            "Assets/InnerverseInteractive/Ultimate Nature – Starter/Environment/Rocks/Forest/Prefabs/UNS_Standard_Rock_02.prefab",
            "Assets/InnerverseInteractive/Ultimate Nature – Starter/Environment/Rocks/Forest/Prefabs/UNS_Standard_Rock_03.prefab"
        };
        string bushPath = "Assets/InnerverseInteractive/Ultimate Nature – Starter/Environment/Vegetation/Bushes/Prefabs/UNS_Bush.prefab";
        string idyBush1 = "Assets/Idyllic Fantasy Nature/Prefabs/Bush_01_01.prefab";
        string idyBush2 = "Assets/Idyllic Fantasy Nature/Prefabs/Bush_02_01.prefab";

        var placedPoints = new List<Vector2>();
        // Register important landmarks so trees/rocks never overlap House, Shed, Towers, or existing Mango Trees
        placedPoints.Add(new Vector2(houseTarget.x, houseTarget.z));
        placedPoints.Add(new Vector2(shedTarget.x, shedTarget.z));
        foreach (var tp in towerTargets) placedPoints.Add(new Vector2(tp.x, tp.z));
        foreach (string emName in new[] { "xoai", "xoai (1)" })
        {
            var em = GameObject.Find(emName);
            if (em != null) placedPoints.Add(new Vector2(em.transform.position.x, em.transform.position.z));
        }

        var rng = new System.Random(20261221);

        System.Func<Bounds, float, float, Vector3?> pickIslandSpot = (ib, margin, minSpacing) =>
        {
            float minX = ib.min.x + margin, maxX = ib.max.x - margin;
            float minZ = ib.min.z + margin, maxZ = ib.max.z - margin;
            if (maxX <= minX || maxZ <= minZ) return null;

            for (int attempt = 0; attempt < 40; attempt++)
            {
                float x = Mathf.Lerp(minX, maxX, (float)rng.NextDouble());
                float z = Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble());
                Vector2 cand = new Vector2(x, z);

                // Keep extra clearance around Owner House courtyard
                if (Vector2.Distance(cand, new Vector2(houseTarget.x, houseTarget.z)) < 14f) continue;

                bool tooClose = false;
                foreach (var pt in placedPoints)
                {
                    if (Vector2.Distance(cand, pt) < minSpacing) { tooClose = true; break; }
                }
                if (tooClose) continue;

                placedPoints.Add(cand);
                return new Vector3(x, 0f, z);
            }
            return null;
        };

        Bounds[] allIslands = { sw, se, nw, ne };
        string[] islandLabels = { "SW", "SE", "NW", "NE" };
        int[] extraMangoesPerIsland = { 3, 5, 5, 5 }; // SW already has 2 -> 5 per island = 20 Mango Trees total!
        int[] extraRocksPerIsland   = { 2, 6, 6, 6 }; // SW already has 7 -> balanced cover boulders on all 4 islands!
        int[] extraBushesPerIsland  = { 4, 8, 8, 8 }; // SW already has 6 -> 34 hiding bushes across all 4 islands!

        int mangoIdx = 1, rockIdx = 1, bushIdx = 1;
        for (int q = 0; q < 4; q++)
        {
            Bounds ib = allIslands[q];

            // Spawn Upright Mango Trees
            for (int m = 0; m < extraMangoesPerIsland[q]; m++)
            {
                Vector3? spot = pickIslandSpot(ib, 9.5f, 12.5f);
                if (!spot.HasValue) continue;
                var mt = spawn(mangoPath, spot.Value, (float)rng.NextDouble() * 360f, 0.92f, gMango.transform, -0.15f, true);
                if (mt != null) mt.name = $"MangoTree_{islandLabels[q]}_{mangoIdx++:00}";
            }

            // Spawn Cover Rocks (juke / line-of-sight blockers)
            for (int r = 0; r < extraRocksPerIsland[q]; r++)
            {
                Vector3? spot = pickIslandSpot(ib, 7.5f, 9.5f);
                if (!spot.HasValue) continue;
                string rp = rockPaths[(q + r) % rockPaths.Length];
                float sc = rp.Contains("Cliff") ? 0.65f + (float)rng.NextDouble() * 0.25f : 1.35f + (float)rng.NextDouble() * 0.45f;
                var rk = spawn(rp, spot.Value, (float)rng.NextDouble() * 360f, sc, gRocks.transform, -0.35f, true);
                if (rk != null)
                {
                    rk.name = $"CoverRock_{islandLabels[q]}_{rockIdx++:00}";
                    addMeshCollidersAndLayer(rk, obstacleLayer);
                }
            }

            // Spawn Hiding Bushes
            for (int b = 0; b < extraBushesPerIsland[q]; b++)
            {
                Vector3? spot = pickIslandSpot(ib, 6.5f, 6.5f);
                if (!spot.HasValue) continue;
                bool useUns = (b % 3 != 2);
                string bp = useUns ? bushPath : (b % 2 == 0 ? idyBush1 : idyBush2);
                float sc = useUns ? (2.6f + (float)rng.NextDouble() * 0.6f) : (1.25f + (float)rng.NextDouble() * 0.25f);
                var bu = spawn(bp, spot.Value, (float)rng.NextDouble() * 360f, sc, gBushes.transform, -0.12f, false);
                if (bu != null) bu.name = $"HideBush_{islandLabels[q]}_{bushIdx++:00}";
            }
        }

        // =====================================================================
        // 5. HORIZON BACKDROP CLIFFS & SKYBOX / LIGHTING
        // =====================================================================
        string cliffPath = "Assets/Idyllic Fantasy Nature/Prefabs/Cliff_01.prefab";
        Vector3 mapCenter = totalMap.center;
        float outerRadius = Mathf.Max(totalMap.extents.x, totalMap.extents.z) + 18f;
        for (int i = 0; i < 24; i++)
        {
            float ang = (i / 24f) * Mathf.PI * 2f;
            Vector3 pos = new Vector3(
                mapCenter.x + Mathf.Cos(ang) * outerRadius,
                totalMap.min.y + 4f,
                mapCenter.z + Mathf.Sin(ang) * outerRadius);
            GameObject bg = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(cliffPath));
            if (bg != null)
            {
                bg.name = $"Backdrop_{i + 1:00}";
                bg.transform.SetParent(gBackdrop.transform);
                bg.transform.position = pos;
                bg.transform.rotation = Quaternion.Euler(0f, ang * Mathf.Rad2Deg + 90f, 0f) * bg.transform.localRotation;
                bg.transform.localScale = Vector3.one * 2.0f;
            }
        }

        // Skybox, Warm Golden Sunlight & Subtle Fog
        Material skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Idyllic Fantasy Nature/Materials/Skybox/Skybox.mat");
        if (skyMat != null) RenderSettings.skybox = skyMat;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.0022f;
        RenderSettings.fogColor = new Color(0.62f, 0.84f, 0.94f, 1f);

        GameObject dirLightGO = GameObject.Find("Directional Light");
        if (dirLightGO != null)
        {
            dirLightGO.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
            var dl = dirLightGO.GetComponent<Light>();
            if (dl != null)
            {
                dl.color = new Color(1.0f, 0.94f, 0.82f);
                dl.intensity = 1.25f;
                dl.shadows = LightShadows.Soft;
            }
        }

        // Position Main Camera to frame the completed 4-island crossroads nicely
        GameObject mainCam = GameObject.Find("Main Camera");
        if (mainCam != null)
        {
            mainCam.transform.position = new Vector3(riverCenterX, totalMap.max.y + 38f, totalMap.min.z - 18f);
            mainCam.transform.LookAt(new Vector3(riverCenterX, totalMap.center.y, riverCenterZ));
        }

        // Tidy old offline test objects (disable safely without deleting user's objects!)
        string[] oldTestObjects = { "Cube", "thieft", "thiefPlayer", "chuvuonAI", "ChuVuonPlayer", "gardenOwner", "P_GermanShepherd", "ThiefCart" };
        foreach (string tn in oldTestObjects)
        {
            GameObject to = GameObject.Find(tn);
            if (to != null && to.activeSelf)
            {
                to.SetActive(false);
                EditorUtility.SetDirty(to);
                sb.AppendLine($"Disabled old offline test object: {tn}");
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);
        sb.AppendLine($"Completed! ExtraMangoes={mangoIdx - 1}, ExtraRocks={rockIdx - 1}, ExtraBushes={bushIdx - 1}, Saved={saved}");

        File.WriteAllText("Temp/sample_scene_report.txt", sb.ToString());
        Debug.Log("[SampleSceneBuilder] 4-Island Online Map completed and saved!");
    }

    private static Bounds CalcRendererBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}
