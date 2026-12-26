using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Fusion;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ScriptDuong.EditorTools
{
    /// <summary>
    /// Rebuilds the German Shepherd Animator Controller with a smooth 2D Freeform Cartesian Blend Tree
    /// (Idle Breathing, Walk, Walk Turn L/R, Run, Run Lean L/R), fixes clip looping, removes duplicate
    /// mismatched root Animators, and upgrades Offline + Online Dog prefabs with balanced leash defaults.
    /// </summary>
    [InitializeOnLoad]
    public static class CompleteDogAnimationAndPrefabsTool
    {
        private const string SessionAutoRunKey = "DOAN3_DogAnimAndPrefabsSynced_v1";

        private const string DogAnimDir = "Assets/Sprite/BuildMap/RSG_DogsPack/HDRP/Animations";
        private const string DogControllerPath = DogAnimDir + "/P_GermanShepherd.controller";
        private const string DogModelFbxPath = "Assets/Sprite/BuildMap/RSG_DogsPack/HDRP/Models/SK_GermanShepherd_01.fbx";
        private const string DogUrpMatPath = "Assets/Sprite/BuildMap/RSG_DogsPack/HDRP/Materials/T_GermanShepherd_B 1.mat";

        private const string ClipIdlePath = DogAnimDir + "/1 type_Idle Breathing.anim";
        private const string ClipWalkPath = DogAnimDir + "/1 type_Walk_Loop.anim";
        private const string ClipWalkLeftPath = DogAnimDir + "/1 type_Walk_Turn_Left.anim";
        private const string ClipWalkRightPath = DogAnimDir + "/1 type_Walk_Turn_Right.anim";
        private const string ClipRunPath = DogAnimDir + "/1 type_Run Loop.anim";
        private const string ClipRunLeftPath = DogAnimDir + "/1 type_Run Lean Left.anim";
        private const string ClipRunRightPath = DogAnimDir + "/1 type_Run Lean Right.anim";

        private const string OfflineShepherdPrefabPath = "Assets/Prefabs/P_GermanShepherd.prefab";
        private const string OnlineDogPrefabPath = "Assets/Prefabs/Dog.prefab";
        private const string OfflineDemoDogPrefabPath = "Assets/Sprite/BuildMap/GardenOwnerGenerated/Dog.prefab";

        static CompleteDogAnimationAndPrefabsTool()
        {
            EditorApplication.delayCall += TryAutoSyncOnce;
        }

        private static void TryAutoSyncOnce()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode)
                return;

            if (SessionState.GetBool(SessionAutoRunKey, false))
                return;

            AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(DogControllerPath);
            if (existing != null && existing.parameters.Any(p => p.name == "Speed" && p.type == AnimatorControllerParameterType.Float) &&
                existing.parameters.Any(p => p.name == "Turn" && p.type == AnimatorControllerParameterType.Float))
            {
                SessionState.SetBool(SessionAutoRunKey, true);
                return;
            }

            SessionState.SetBool(SessionAutoRunKey, true);
            Debug.Log("[DogAnimTool] Auto-rebuilding P_GermanShepherd.controller (2D Blend Tree) and upgrading Dog prefabs...");
            RebuildDogAnimationsAndPrefabs();
        }

        [MenuItem("Tools/Garden Owner/Fix Dog Animations & Upgrade Dog Prefabs")]
        public static void RebuildDogAnimationsAndPrefabs()
        {
            // 1. Ensure all locomotion clips loop cleanly (fixes 1 type_Idle Breathing.anim loop=0!)
            AnimationClip idleClip = EnsureLoopingClip(ClipIdlePath);
            AnimationClip walkClip = EnsureLoopingClip(ClipWalkPath);
            AnimationClip walkLeftClip = EnsureLoopingClip(ClipWalkLeftPath);
            AnimationClip walkRightClip = EnsureLoopingClip(ClipWalkRightPath);
            AnimationClip runClip = EnsureLoopingClip(ClipRunPath);
            AnimationClip runLeftClip = EnsureLoopingClip(ClipRunLeftPath);
            AnimationClip runRightClip = EnsureLoopingClip(ClipRunRightPath);

            // 2. Rebuild P_GermanShepherd.controller with a single smooth 2D Blend Tree
            AnimatorController controller = RebuildShepherdController(
                idleClip, walkClip, walkLeftClip, walkRightClip, runClip, runLeftClip, runRightClip);

            if (controller == null)
            {
                Debug.LogError($"[DogAnimTool] Failed to load/build controller at '{DogControllerPath}'.");
                return;
            }

            GameObject dogFbx = AssetDatabase.LoadAssetAtPath<GameObject>(DogModelFbxPath);
            Material dogMat = AssetDatabase.LoadAssetAtPath<Material>(DogUrpMatPath);

            // 3. Upgrade Offline P_GermanShepherd.prefab (fix duplicate root Animator + balanced defaults)
            UpgradeOfflineShepherdPrefab(OfflineShepherdPrefabPath, controller, dogFbx, dogMat);

            // 4. Upgrade Online Fusion Assets/Prefabs/Dog.prefab (replace 6 cubes with real model + OnlineGarden.GardenDog)
            UpgradeOnlineDogPrefab(OnlineDogPrefabPath, controller, dogFbx, dogMat);

            // 5. Upgrade Offline Demo Assets/Sprite/BuildMap/GardenOwnerGenerated/Dog.prefab
            UpgradeOfflineShepherdPrefab(OfflineDemoDogPrefabPath, controller, dogFbx, dogMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DogAnimTool] Completed smooth 2D Blend Tree animation setup and balanced Dog prefabs!");
        }

        private static AnimationClip EnsureLoopingClip(string path)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null)
            {
                Debug.LogWarning($"[DogAnimTool] Missing dog clip at '{path}'.");
                return null;
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            if (!settings.loopTime)
            {
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                EditorUtility.SetDirty(clip);
                Debug.Log($"[DogAnimTool] Enabled LoopTime on '{clip.name}'.");
            }
            return clip;
        }

        private static AnimatorController RebuildShepherdController(
            AnimationClip idleClip,
            AnimationClip walkClip,
            AnimationClip walkLeftClip,
            AnimationClip walkRightClip,
            AnimationClip runClip,
            AnimationClip runLeftClip,
            AnimationClip runRightClip)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(DogControllerPath);
            if (controller == null)
                controller = AnimatorController.CreateAnimatorControllerAtPath(DogControllerPath);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (AnimatorStateTransition t in sm.anyStateTransitions.ToArray())
                sm.RemoveAnyStateTransition(t);
            foreach (ChildAnimatorState cs in sm.states.ToArray())
                sm.RemoveState(cs.state);
            foreach (AnimatorControllerParameter p in controller.parameters.ToArray())
                controller.RemoveParameter(p);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Turn", AnimatorControllerParameterType.Float);
            controller.AddParameter("isRunning", AnimatorControllerParameterType.Bool);
            controller.AddParameter("isWalking", AnimatorControllerParameterType.Bool);

            BlendTree locomotionTree = new BlendTree
            {
                name = "DogLocomotionBlendTree",
                blendType = BlendTreeType.FreeformCartesian2D,
                blendParameter = "Turn",
                blendParameterY = "Speed",
                useAutomaticThresholds = false
            };

            if (idleClip != null) locomotionTree.AddChild(idleClip, new Vector2(0f, 0f));
            if (walkClip != null) locomotionTree.AddChild(walkClip, new Vector2(0f, 0.48f));
            if (walkLeftClip != null) locomotionTree.AddChild(walkLeftClip, new Vector2(-1f, 0.48f));
            if (walkRightClip != null) locomotionTree.AddChild(walkRightClip, new Vector2(1f, 0.48f));
            if (runClip != null) locomotionTree.AddChild(runClip, new Vector2(0f, 1f));
            if (runLeftClip != null) locomotionTree.AddChild(runLeftClip, new Vector2(-1f, 1f));
            if (runRightClip != null) locomotionTree.AddChild(runRightClip, new Vector2(1f, 1f));

            AssetDatabase.AddObjectToAsset(locomotionTree, controller);

            AnimatorState locomotionState = sm.AddState("Locomotion", new Vector3(300f, 60f, 0f));
            locomotionState.motion = locomotionTree;
            locomotionState.speed = 1f;
            sm.defaultState = locomotionState;

            PurgeOrphanSubAssets(controller, DogControllerPath, locomotionTree);
            EditorUtility.SetDirty(locomotionTree);
            EditorUtility.SetDirty(controller);
            Debug.Log($"[DogAnimTool] Rebuilt '{DogControllerPath}' with 2D FreeformCartesian BlendTree ({locomotionTree.children.Length} motions).");
            return controller;
        }

        private static void UpgradeOfflineShepherdPrefab(
            string prefabPath,
            AnimatorController controller,
            GameObject dogFbx,
            Material dogMat)
        {
            if (!File.Exists(prefabPath)) return;

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return;

            try
            {
                Transform rigChild = EnsureGermanShepherdModelChild(root, dogFbx, dogMat);

                // Remove any broken root Animator (clips bind "Group/Rig_1 type/..." under SK_GermanShepherd_01!)
                Animator rootAnim = root.GetComponent<Animator>();
                if (rootAnim != null && rigChild != null && rigChild != root.transform)
                    UnityEngine.Object.DestroyImmediate(rootAnim);

                Animator rigAnim = ConfigureRigAnimator(rigChild != null ? rigChild.gameObject : root, controller);

                // Configure CharacterController cleanly
                CharacterController cc = root.GetComponent<CharacterController>();
                if (cc == null) cc = root.AddComponent<CharacterController>();
                cc.height = 0.58f;
                cc.radius = 0.48f;
                cc.center = new Vector3(0f, 0.25f, 0f);
                cc.stepOffset = 0.30f;
                cc.minMoveDistance = 0f;

                // Configure balanced GardenDog component
                GardenDog dog = root.GetComponent<GardenDog>();
                if (dog == null) dog = root.AddComponent<GardenDog>();
                dog.moveSpeed = 4.8f;
                dog.walkSpeedMultiplier = 0.58f;
                dog.returnSpeedMultiplier = 0.85f;
                dog.detectionRadius = 16f;
                dog.repathInterval = 0.45f;
                dog.lifetime = 22f;
                dog.maxDistanceFromOwner = 16f;
                dog.returnStopDistance = 2.6f;
                dog.followOwnerDistance = 4.5f;
                dog.reengageCooldown = 1.5f;
                dog.patrolLeashRadius = 22f;
                dog.attackRange = 1.6f;
                dog.attackCooldown = 1.8f;
                dog.damage = 12f;
                dog.rotationSpeed = 10f;

                AssignSerializedAnimator(dog, rigAnim);
                EditorUtility.SetDirty(dog);

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log($"[DogAnimTool] Updated Offline Dog prefab: '{prefabPath}' (rigAnimator on '{rigAnim?.name}').");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void UpgradeOnlineDogPrefab(
            string prefabPath,
            AnimatorController controller,
            GameObject dogFbx,
            Material dogMat)
        {
            if (!File.Exists(prefabPath)) return;

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return;

            try
            {
                Transform rigChild = EnsureGermanShepherdModelChild(root, dogFbx, dogMat);

                Animator rootAnim = root.GetComponent<Animator>();
                if (rootAnim != null && rigChild != null && rigChild != root.transform)
                    UnityEngine.Object.DestroyImmediate(rootAnim);

                Animator rigAnim = ConfigureRigAnimator(rigChild != null ? rigChild.gameObject : root, controller);

                CharacterController cc = root.GetComponent<CharacterController>();
                if (cc == null) cc = root.AddComponent<CharacterController>();
                cc.height = 0.58f;
                cc.radius = 0.48f;
                cc.center = new Vector3(0f, 0.25f, 0f);
                cc.stepOffset = 0.30f;
                cc.minMoveDistance = 0f;

                // Remove offline GardenDog if mistakenly attached on Fusion prefab
                GardenDog wrongOffline = root.GetComponent<GardenDog>();
                if (wrongOffline != null)
                    UnityEngine.Object.DestroyImmediate(wrongOffline);

                OnlineGarden.GardenDog onlineDog = root.GetComponent<OnlineGarden.GardenDog>();
                if (onlineDog == null)
                    onlineDog = root.AddComponent<OnlineGarden.GardenDog>();

                onlineDog.moveSpeed = 4.8f;
                onlineDog.walkSpeedMultiplier = 0.58f;
                onlineDog.returnSpeedMultiplier = 0.85f;
                onlineDog.detectionRadius = 16f;
                onlineDog.repathInterval = 0.45f;
                onlineDog.lifetime = 22f;
                onlineDog.maxDistanceFromOwner = 16f;
                onlineDog.returnStopDistance = 2.6f;
                onlineDog.followOwnerDistance = 4.5f;
                onlineDog.reengageCooldown = 1.5f;
                onlineDog.attackRange = 1.6f;
                onlineDog.attackCooldown = 1.8f;
                onlineDog.damage = 12f;
                onlineDog.rotationSpeed = 10f;

                AssignSerializedAnimator(onlineDog, rigAnim);
                EditorUtility.SetDirty(onlineDog);

                // Sync Fusion NetworkObject.NetworkedBehaviours array
                NetworkObject netObj = root.GetComponent<NetworkObject>();
                if (netObj != null)
                {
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

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Debug.Log($"[DogAnimTool] Updated Online Fusion Dog prefab: '{prefabPath}' (model=SK_GermanShepherd_01, OnlineGarden.GardenDog).");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Transform EnsureGermanShepherdModelChild(GameObject root, GameObject dogFbx, Material dogMat)
        {
            // Reuse existing SK_GermanShepherd_01 child if already present and valid
            Transform existingRig = null;
            for (int i = 0; i < root.transform.childCount; i++)
            {
                Transform child = root.transform.GetChild(i);
                if (child.Find("Group") != null || child.name.IndexOf("GermanShepherd", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    existingRig = child;
                    break;
                }
            }

            if (existingRig == null && dogFbx != null)
            {
                // Remove placeholder cubes
                for (int i = root.transform.childCount - 1; i >= 0; i--)
                    UnityEngine.Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(dogFbx, root.transform);
                if (model == null) model = UnityEngine.Object.Instantiate(dogFbx, root.transform);
                model.name = "SK_GermanShepherd_01";
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;

                foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);

                existingRig = model.transform;
            }

            if (existingRig != null && dogMat != null)
            {
                foreach (Renderer r in existingRig.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int m = 0; m < mats.Length; m++) mats[m] = dogMat;
                    r.sharedMaterials = mats;
                    if (r is SkinnedMeshRenderer smr)
                        smr.updateWhenOffscreen = true;
                }
            }

            return existingRig;
        }

        private static Animator ConfigureRigAnimator(GameObject targetGo, AnimatorController controller)
        {
            Animator anim = targetGo.GetComponent<Animator>();
            if (anim == null) anim = targetGo.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            EditorUtility.SetDirty(anim);
            return anim;
        }

        private static void AssignSerializedAnimator(Component comp, Animator anim)
        {
            SerializedObject so = new SerializedObject(comp);
            SerializedProperty prop = so.FindProperty("animator");
            if (prop != null)
            {
                prop.objectReferenceValue = anim;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void PurgeOrphanSubAssets(AnimatorController controller, string path, BlendTree keepTree)
        {
            HashSet<UnityEngine.Object> keep = new HashSet<UnityEngine.Object> { controller };
            if (keepTree != null) keep.Add(keepTree);

            foreach (AnimatorControllerLayer layer in controller.layers)
            {
                AnimatorStateMachine sm = layer.stateMachine;
                if (sm == null) continue;
                keep.Add(sm);
                foreach (var t in sm.anyStateTransitions) if (t != null) keep.Add(t);
                foreach (var t in sm.entryTransitions) if (t != null) keep.Add(t);
                foreach (var cs in sm.states)
                {
                    if (cs.state == null) continue;
                    keep.Add(cs.state);
                    foreach (var t in cs.state.transitions) if (t != null) keep.Add(t);
                }
            }

            foreach (UnityEngine.Object obj in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (obj != null && !keep.Contains(obj))
                    UnityEngine.Object.DestroyImmediate(obj, true);
            }
        }
    }
}
