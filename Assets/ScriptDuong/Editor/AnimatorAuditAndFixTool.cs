using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MangoThiefAI.Editor
{
    public static class AnimatorAuditAndFixTool
    {
        private const string ThiefControllerPath = "Assets/ThiefAIGenerated/ThiefLocomotion.controller";
        private const string OwnerControllerPath = "Assets/Sprite/BuildMap/GardenOwnerGenerated/GardenOwner.controller";

        private const string ThiefClimbUpFbx = "Assets/Animation/trom/Climbing.fbx";
        private const string ThiefClimbDownFbx = "Assets/Animation/trom/Climbing Down Wall.fbx";
        private const string ThiefClimbUpInPlaceAnim = "Assets/Animation/trom/Climbing_InPlace.anim";
        private const string ThiefClimbDownInPlaceAnim = "Assets/Animation/trom/ClimbingDown_InPlace.anim";
        private const string ThiefJumpFbx = "Assets/Animation/trom/Jump.fbx";
        private const string ThiefJumpInPlaceAnim = "Assets/Animation/trom/Jump_InPlace.anim";

        private const string OwnerThrowFbx = "Assets/Animation/ChuVuon/Throw Object.fbx";
        private const string OwnerJumpFbx = "Assets/Animation/ChuVuon/Jumping (1).fbx";
        private const string OwnerJumpInPlaceAnim = "Assets/Animation/ChuVuon/Jumping_InPlace.anim";

        [MenuItem("Tools/Animation/Full Project Animation Audit")]
        public static void FullProjectAnimationAudit()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== FULL PROJECT ANIMATION, RIG & ROOT-MOTION AUDIT ===");

            AuditControllerAgainstPrefab(
                "THIEF",
                ThiefControllerPath,
                "Assets/Prefabs/Thief_Player.prefab",
                sb);

            AuditControllerAgainstPrefab(
                "GARDEN OWNER",
                OwnerControllerPath,
                "Assets/Prefabs/Owner_AI.prefab",
                sb);

            AuditControllerAgainstPrefab(
                "DOG (P_GermanShepherd)",
                "Assets/Sprite/BuildMap/RSG_DogsPack/HDRP/Animations/P_GermanShepherd.controller",
                "Assets/Sprite/BuildMap/GardenOwnerGenerated/Dog.prefab",
                sb);

            string outPath = @"C:\Users\ADMIN\.gemini\antigravity\brain\c0f3dbc8-fc88-4924-a515-fe2fa85882e1\scratch\animation_audit_report.txt";
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(outPath));
            System.IO.File.WriteAllText(outPath, sb.ToString());
            Debug.Log($"[FULL AUDIT] Report written to {outPath}");
        }

        private static void AuditControllerAgainstPrefab(string label, string controllerPath, string prefabPath, StringBuilder sb)
        {
            sb.AppendLine($"\n==================== {label} ====================");
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            if (controller == null)
            {
                sb.AppendLine($"[ERROR] Controller not found: {controllerPath}");
                return;
            }
            if (prefab == null)
            {
                sb.AppendLine($"[ERROR] Prefab not found: {prefabPath}");
                return;
            }

            // Find Animator root transform inside prefab
            Animator prefabAnim = prefab.GetComponent<Animator>() ?? prefab.GetComponentInChildren<Animator>(true);
            Transform animRoot = prefabAnim != null ? prefabAnim.transform : prefab.transform;
            HashSet<string> validPaths = new HashSet<string> { "" };
            CollectTransformPaths(animRoot, "", validPaths);
            sb.AppendLine($"Controller: {controllerPath}");
            sb.AppendLine($"Prefab: {prefabPath} | AnimatorRoot='{animRoot.name}' | BonePaths={validPaths.Count}");
            sb.AppendLine("Parameters: " + string.Join(", ", controller.parameters.Select(p => $"{p.name}({p.type})")));

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState cs in sm.states)
            {
                AnimatorState st = cs.state;
                sb.AppendLine($"\n  [STATE] '{st.name}' | speed={st.speed:F2} | speedParam={(st.speedParameterActive ? st.speedParameter : "none")} | exits={st.transitions.Length}");
                if (st.motion is AnimationClip clip)
                {
                    AuditSingleClip(clip, validPaths, sb, "    ");
                }
                else if (st.motion is BlendTree bt)
                {
                    sb.AppendLine($"    BlendTree '{bt.name}' (children={bt.children.Length})");
                    foreach (ChildMotion child in bt.children)
                    {
                        if (child.motion is AnimationClip childClip)
                            AuditSingleClip(childClip, validPaths, sb, "      ");
                    }
                }
                else
                {
                    sb.AppendLine("    [ISSUE] NULL or unsupported Motion!");
                }
            }
        }

        private static void CollectTransformPaths(Transform root, string prefix, HashSet<string> paths)
        {
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                string path = string.IsNullOrEmpty(prefix) ? child.name : prefix + "/" + child.name;
                paths.Add(path);
                CollectTransformPaths(child, path, paths);
            }
        }

        private static void AuditSingleClip(AnimationClip clip, HashSet<string> validPaths, StringBuilder sb, string indent)
        {
            string clipAssetPath = AssetDatabase.GetAssetPath(clip);
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);

            HashSet<string> uniqueBonePaths = new HashSet<string>();
            int matchedBones = 0;
            float maxKeyTime = 0f;

            foreach (EditorCurveBinding b in bindings)
            {
                uniqueBonePaths.Add(b.path);
                AnimationCurve c = AnimationUtility.GetEditorCurve(clip, b);
                if (c != null && c.length > 0)
                {
                    float lastT = c.keys[c.length - 1].time;
                    if (lastT > maxKeyTime) maxKeyTime = lastT;
                }
            }
            foreach (string bp in uniqueBonePaths)
            {
                if (validPaths.Contains(bp)) matchedBones++;
            }

            string rigStatus = matchedBones == 0 ? "RIG_MISMATCH_0%" : (matchedBones < uniqueBonePaths.Count ? $"PARTIAL_RIG({matchedBones}/{uniqueBonePaths.Count})" : $"OK({matchedBones}/{uniqueBonePaths.Count})");
            string stopTimeStatus = Mathf.Abs(settings.stopTime - maxKeyTime) > 0.06f ? $" | [STOPTIME_MISMATCH: stopTime={settings.stopTime:F2}s vs lastKey={maxKeyTime:F2}s]" : "";
            sb.AppendLine($"{indent}Clip='{clip.name}' ({clipAssetPath}) | len={clip.length:F2}s | loop={clip.isLooping} | rig={rigStatus}{stopTimeStatus}");

            // Check root/pelvis position displacement
            foreach (EditorCurveBinding b in bindings)
            {
                if (!b.propertyName.StartsWith("m_LocalPosition.", StringComparison.Ordinal)) continue;
                AnimationCurve c = AnimationUtility.GetEditorCurve(clip, b);
                if (c == null || c.length < 2) continue;

                float minV = float.MaxValue, maxV = float.MinValue;
                float startV = c.Evaluate(0f);
                float endV = c.Evaluate(clip.length);
                for (int i = 0; i <= 50; i++)
                {
                    float v = c.Evaluate(clip.length * i / 50f);
                    if (v < minV) minV = v;
                    if (v > maxV) maxV = v;
                }
                float range = maxV - minV;
                float delta = Mathf.Abs(endV - startV);
                if (range > 0.12f || delta > 0.08f)
                {
                    sb.AppendLine($"{indent}  [POS] {b.path}.{b.propertyName}: start={startV:F3}, min={minV:F3}, max={maxV:F3}, end={endV:F3} (range={range:F2}m, drift={delta:F2}m)");
                }
            }
        }

        [MenuItem("Tools/Animation/Update Thief Jump Animation")]
        public static void UpdateThiefJumpOnly()
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("=== UPDATE THIEF JUMP ANIMATION ===");

            AnimationClip climbUpClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ThiefClimbUpInPlaceAnim)
                ?? PrepareLoopingClimbClip(ThiefClimbUpFbx, ThiefClimbUpInPlaceAnim, "mixamorig:Hips", report);
            AnimationClip climbDownClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ThiefClimbDownInPlaceAnim)
                ?? PrepareLoopingClimbClip(ThiefClimbDownFbx, ThiefClimbDownInPlaceAnim, "mixamorig:Hips", report);
            AnimationClip thiefJumpClip = PrepareThiefCleanJumpClip(ThiefJumpFbx, ThiefJumpInPlaceAnim, report);

            RebuildThiefController(climbUpClip, climbDownClip, thiefJumpClip, report);
            SyncThiefPrefabAndActiveSceneJumpSettings(report);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            AuditController(
                ThiefControllerPath,
                new Dictionary<string, AnimatorControllerParameterType>
                {
                    { "Speed", AnimatorControllerParameterType.Float },
                    { "isWalk", AnimatorControllerParameterType.Bool },
                    { "isRun", AnimatorControllerParameterType.Bool },
                    { "isCrouch", AnimatorControllerParameterType.Bool },
                    { "isJumping", AnimatorControllerParameterType.Bool },
                    { "isSitting", AnimatorControllerParameterType.Bool },
                    { "StandUp", AnimatorControllerParameterType.Trigger },
                    { "Action", AnimatorControllerParameterType.Int },
                    { "AIState", AnimatorControllerParameterType.Int },
                    { "CrouchSpeed", AnimatorControllerParameterType.Float },
                    { "JumpSpeed", AnimatorControllerParameterType.Float },
                    { "PickFruit", AnimatorControllerParameterType.Trigger },
                },
                new HashSet<string> { "Idle", "Walk", "Run", "CrouchWalk", "Climb", "ClimbDown" },
                report);

            Debug.Log(report.ToString());
        }

        [MenuItem("Tools/Animation/Update Garden Owner Jump Animation")]
        public static void UpdateOwnerJumpOnly()
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("=== UPDATE GARDEN OWNER JUMP ANIMATION ===");
            AnimationClip throwClip = InspectOneShotClip(OwnerThrowFbx, "Bip001", report);
            AnimationClip jumpClip = PrepareCleanJumpClip(OwnerJumpFbx, OwnerJumpInPlaceAnim, report);
            RebuildOwnerController(throwClip, jumpClip, report);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            AuditController(
                OwnerControllerPath,
                new Dictionary<string, AnimatorControllerParameterType>
                {
                    { "isWalk", AnimatorControllerParameterType.Bool },
                    { "isRun", AnimatorControllerParameterType.Bool },
                    { "isJumping", AnimatorControllerParameterType.Bool },
                    { "isCarrying", AnimatorControllerParameterType.Bool },
                    { "isAttack", AnimatorControllerParameterType.Bool },
                    { "Attack", AnimatorControllerParameterType.Trigger },
                    { "PlaceTrap", AnimatorControllerParameterType.Trigger },
                    { "TieThief", AnimatorControllerParameterType.Trigger },
                    { "Throw", AnimatorControllerParameterType.Trigger },
                },
                new HashSet<string> { "Idle", "Walk", "Run", "CarryIdle", "CarryWalk" },
                report);
            Debug.Log(report.ToString());
        }

        [MenuItem("Tools/Animation/Fix & Audit Thief and Owner Animators")]
        public static void FixAndAuditAll()
        {
            StringBuilder report = new StringBuilder();
            report.AppendLine("=== ANIMATOR FIX & AUDIT REPORT ===");

            // 1. Inspect and prepare new FBX clips (looping + in-place baking if root drifts)
            AnimationClip climbUpClip = PrepareLoopingClimbClip(ThiefClimbUpFbx, ThiefClimbUpInPlaceAnim, "mixamorig:Hips", report);
            AnimationClip climbDownClip = PrepareLoopingClimbClip(ThiefClimbDownFbx, ThiefClimbDownInPlaceAnim, "mixamorig:Hips", report);
            AnimationClip thiefJumpClip = PrepareThiefCleanJumpClip(ThiefJumpFbx, ThiefJumpInPlaceAnim, report);
            AnimationClip throwClip = InspectOneShotClip(OwnerThrowFbx, "Bip001", report);
            AnimationClip jumpClip = PrepareCleanJumpClip(OwnerJumpFbx, OwnerJumpInPlaceAnim, report);

            // 2. Rebuild ThiefLocomotion.controller cleanly
            RebuildThiefController(climbUpClip, climbDownClip, thiefJumpClip, report);

            // 3. Rebuild GardenOwner.controller cleanly
            RebuildOwnerController(throwClip, jumpClip, report);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 4. Full verification audit on both controllers
            AuditController(
                ThiefControllerPath,
                new Dictionary<string, AnimatorControllerParameterType>
                {
                    { "Speed", AnimatorControllerParameterType.Float },
                    { "isWalk", AnimatorControllerParameterType.Bool },
                    { "isRun", AnimatorControllerParameterType.Bool },
                    { "isCrouch", AnimatorControllerParameterType.Bool },
                    { "isJumping", AnimatorControllerParameterType.Bool },
                    { "isSitting", AnimatorControllerParameterType.Bool },
                    { "StandUp", AnimatorControllerParameterType.Trigger },
                    { "Action", AnimatorControllerParameterType.Int },
                    { "AIState", AnimatorControllerParameterType.Int },
                    { "CrouchSpeed", AnimatorControllerParameterType.Float },
                    { "JumpSpeed", AnimatorControllerParameterType.Float },
                    { "PickFruit", AnimatorControllerParameterType.Trigger },
                },
                new HashSet<string> { "Idle", "Walk", "Run", "CrouchWalk", "Climb", "ClimbDown" },
                report);

            AuditController(
                OwnerControllerPath,
                new Dictionary<string, AnimatorControllerParameterType>
                {
                    { "isWalk", AnimatorControllerParameterType.Bool },
                    { "isRun", AnimatorControllerParameterType.Bool },
                    { "isJumping", AnimatorControllerParameterType.Bool },
                    { "isCarrying", AnimatorControllerParameterType.Bool },
                    { "isAttack", AnimatorControllerParameterType.Bool },
                    { "Attack", AnimatorControllerParameterType.Trigger },
                    { "PlaceTrap", AnimatorControllerParameterType.Trigger },
                    { "TieThief", AnimatorControllerParameterType.Trigger },
                    { "Throw", AnimatorControllerParameterType.Trigger },
                },
                new HashSet<string> { "Idle", "Walk", "Run", "CarryIdle", "CarryWalk" },
                report);

            Debug.Log(report.ToString());
        }

        private static AnimationClip LoadMainClipFromAsset(string assetPath)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            foreach (UnityEngine.Object obj in assets)
            {
                if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                    return clip;
            }
            return null;
        }

        private static AnimationClip PrepareLoopingClimbClip(string fbxPath, string inPlaceOutPath, string rootBonePath, StringBuilder report)
        {
            // Ensure FBX clip has loopTime = true
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer != null)
            {
                ModelImporterClipAnimation[] clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0)
                    clips = importer.defaultClipAnimations;

                bool changed = false;
                for (int i = 0; i < clips.Length; i++)
                {
                    if (!clips[i].loopTime)
                    {
                        clips[i].loopTime = true;
                        clips[i].keepOriginalPositionY = true;
                        changed = true;
                    }
                }
                if (changed)
                {
                    importer.clipAnimations = clips;
                    importer.SaveAndReimport();
                }
            }

            AnimationClip srcClip = LoadMainClipFromAsset(fbxPath);
            if (srcClip == null)
            {
                report.AppendLine($"[ERROR] Could not load AnimationClip from {fbxPath}");
                return null;
            }

            Vector3 delta = MeasureRootPositionDelta(srcClip, rootBonePath, out Vector3 startPos, out Vector3 endPos);
            report.AppendLine($"[CLIP] {fbxPath}: len={srcClip.length:F2}s, loop={srcClip.isLooping}, rootDelta=({delta.x:F3}, {delta.y:F3}, {delta.z:F3})");

            // Mixamo climb clips typically translate Hips linearly up/down/forward.
            // Because ThiefPlayerController/ThiefClimber already moves transform.position smoothly along the tree,
            // strip only the linear drift (start->end trend) while preserving cyclical body sway/bob!
            if (delta.magnitude > 0.15f)
            {
                AnimationClip baked = BakeInPlaceClip(srcClip, inPlaceOutPath, rootBonePath, startPos, endPos);
                report.AppendLine($"  -> Root drift detected ({delta.magnitude:F2}m). Baked in-place looping clip: {inPlaceOutPath}");
                return baked;
            }

            return srcClip;
        }

        private static AnimationClip InspectOneShotClip(string fbxPath, string rootBonePath, StringBuilder report)
        {
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer != null)
            {
                ModelImporterClipAnimation[] clips = importer.clipAnimations;
                if (clips != null && clips.Length > 0)
                {
                    bool changed = false;
                    for (int i = 0; i < clips.Length; i++)
                    {
                        if (clips[i].loopTime)
                        {
                            clips[i].loopTime = false;
                            changed = true;
                        }
                    }
                    if (changed)
                    {
                        importer.clipAnimations = clips;
                        importer.SaveAndReimport();
                    }
                }
            }

            AnimationClip clip = LoadMainClipFromAsset(fbxPath);
            if (clip == null)
            {
                report.AppendLine($"[ERROR] Could not load AnimationClip from {fbxPath}");
                return null;
            }

            Vector3 delta = MeasureRootPositionDelta(clip, rootBonePath, out _, out _);
            report.AppendLine($"[CLIP] {fbxPath}: len={clip.length:F2}s, loop={clip.isLooping}, rootDelta=({delta.x:F3}, {delta.y:F3}, {delta.z:F3})");
            return clip;
        }

        /// <summary>
        /// Prepares a clean airborne jump clip for CharacterController-driven jumps:
        /// 1) Detects the root/pelvis bone with the vertical jump curve (e.g. mixamorig:Hips / Bip001).
        /// 2) Trims off the pre-jump ground crouch wind-up and post-landing stand-up so liftoff starts immediately on frame 0.
        /// 3) Flattens vertical & horizontal root translation so CharacterController alone drives the jump arc (eliminating double-jump pop!).
        /// </summary>
        private static AnimationClip PrepareCleanJumpClip(string fbxPath, string outAnimPath, StringBuilder report)
        {
            AnimationClip srcClip = InspectOneShotClip(fbxPath, "Bip001", report);
            if (srcClip == null) return null;

            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(srcClip);

            // Find the bone with the largest m_LocalPosition.y excursion (the animated root/pelvis)
            string rootPath = null;
            AnimationCurve rootYCurve = null;
            float bestYRange = 0f;
            foreach (EditorCurveBinding b in bindings)
            {
                if (b.propertyName != "m_LocalPosition.y") continue;
                AnimationCurve c = AnimationUtility.GetEditorCurve(srcClip, b);
                if (c == null || c.length < 2) continue;
                float minV = float.MaxValue, maxV = float.MinValue;
                foreach (Keyframe k in c.keys)
                {
                    if (k.value < minV) minV = k.value;
                    if (k.value > maxV) maxV = k.value;
                }
                if (maxV - minV > bestYRange)
                {
                    bestYRange = maxV - minV;
                    rootPath = b.path;
                    rootYCurve = c;
                }
            }

            float trimStart = 0f;
            float trimEnd = srcClip.length;
            float restRootY = 0f;

            if (rootYCurve != null && bestYRange > 0.08f)
            {
                restRootY = rootYCurve.Evaluate(0f);
                const int samples = 120;
                float maxY = float.MinValue;
                float peakT = srcClip.length * 0.5f;
                for (int i = 0; i <= samples; i++)
                {
                    float t = srcClip.length * i / samples;
                    float y = rootYCurve.Evaluate(t);
                    if (y > maxY) { maxY = y; peakT = t; }
                }

                // Walk backward from peakT to find the exact liftoff moment where hips cross back through standing restRootY
                float liftoffThreshold = restRootY - bestYRange * 0.04f;
                trimStart = 0f;
                for (float t = peakT; t >= 0f; t -= 0.01f)
                {
                    if (rootYCurve.Evaluate(t) <= liftoffThreshold)
                    {
                        trimStart = t;
                        break;
                    }
                }

                // Walk forward from peakT to find touchdown where hips descend back to restRootY
                trimEnd = srcClip.length;
                for (float t = peakT; t <= srcClip.length; t += 0.01f)
                {
                    if (rootYCurve.Evaluate(t) <= liftoffThreshold)
                    {
                        trimEnd = Mathf.Min(srcClip.length, t + 0.06f);
                        break;
                    }
                }

                if (trimEnd - trimStart < 0.25f)
                {
                    trimStart = 0f;
                    trimEnd = srcClip.length;
                }

                report.AppendLine($"  -> Detected root='{rootPath}' Y-range={bestYRange:F3} (restY={restRootY:F3}, maxY={maxY:F3}@{peakT:F2}s). Trimmed airborne window: [{trimStart:F2}s .. {trimEnd:F2}s] (dur={(trimEnd - trimStart):F2}s)");
            }
            else
            {
                report.AppendLine($"  -> No large root Y-excursion detected (bestYRange={bestYRange:F3}). Using full clip.");
                return srcClip;
            }

            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(outAnimPath);
            AnimationClip dst = existing != null ? existing : new AnimationClip();
            if (existing != null) dst.ClearCurves();
            dst.frameRate = srcClip.frameRate;

            float newDur = Mathf.Max(0.1f, trimEnd - trimStart);
            int frameSamples = Mathf.Max(12, Mathf.CeilToInt(newDur * srcClip.frameRate) + 1);

            foreach (EditorCurveBinding b in bindings)
            {
                AnimationCurve srcCurve = AnimationUtility.GetEditorCurve(srcClip, b);
                if (srcCurve == null) continue;

                bool isRootPos = !string.IsNullOrEmpty(rootPath)
                    && b.path == rootPath
                    && b.propertyName.StartsWith("m_LocalPosition.", StringComparison.Ordinal);

                Keyframe[] newKeys = new Keyframe[frameSamples];
                float rootAnchor = srcCurve.Evaluate(0f);

                for (int i = 0; i < frameSamples; i++)
                {
                    float u = (float)i / (frameSamples - 1);
                    float srcT = Mathf.Lerp(trimStart, trimEnd, u);
                    float dstT = u * newDur;
                    float val = srcCurve.Evaluate(srcT);

                    if (isRootPos)
                    {
                        // Lock X/Z to anchor, and flatten Y lift so CharacterController handles 100% of vertical arc
                        // (keep only 8% subtle vertical hip spring so knees/torso stay grounded to capsule)
                        val = b.propertyName == "m_LocalPosition.y"
                            ? Mathf.Lerp(restRootY, val, 0.08f)
                            : rootAnchor;
                    }

                    newKeys[i] = new Keyframe(dstT, val);
                }

                AnimationCurve bakedCurve = new AnimationCurve(newKeys);
                for (int i = 0; i < bakedCurve.length; i++)
                    AnimationUtility.SetKeyLeftTangentMode(bakedCurve, i, AnimationUtility.TangentMode.Auto);
                dst.SetCurve(b.path, b.type, b.propertyName, bakedCurve);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(srcClip);
            settings.startTime = 0f;
            settings.stopTime = newDur;
            settings.loopTime = false;
            settings.keepOriginalPositionY = true;
            AnimationUtility.SetAnimationClipSettings(dst, settings);

            if (existing == null) AssetDatabase.CreateAsset(dst, outAnimPath);
            else EditorUtility.SetDirty(dst);

            report.AppendLine($"  -> Baked clean in-place jump clip: {outAnimPath} (len={newDur:F2}s, zero double-jump lift)");
            return dst;
        }

        /// <summary>
        /// Bakes Thief's Mixamo Jump.fbx (mixamorig:Hips) into a grounded, zero-drift In-Place jump clip:
        /// - Eliminates the +2.87m Z root translation so CharacterController owns horizontal motion.
        /// - Preserves natural knee-bend hip dip below standingRootY (~0.68m) during takeoff push-off (0..0.09s)
        ///   and landing absorption (0.70..0.84s) so feet stay planted on the ground.
        /// - Strips airborne vertical root lift above standingRootY (+0.66m) so the visual mesh never flies above
        ///   its CharacterController capsule.
        /// - Trims off the post-landing walking step (0.85..1.00s) so standing jumps recover cleanly into Idle.
        /// </summary>
        private static AnimationClip PrepareThiefCleanJumpClip(string fbxPath, string outAnimPath, StringBuilder report)
        {
            AnimationClip srcClip = InspectOneShotClip(fbxPath, "mixamorig:Hips", report);
            if (srcClip == null)
            {
                report.AppendLine($"[WARN] {fbxPath} not found, falling back to Assets/Animation/trom/Jumping (2).fbx");
                return PrepareCleanJumpClip("Assets/Animation/trom/Jumping (2).fbx", outAnimPath, report);
            }

            // Measure standing hip height from Walk/Idle on the same Ch46 thief rig (~0.685m)
            float standingRootY = 0.685f;
            AnimationClip refWalk = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/Walking_InPlace.anim");
            if (refWalk != null)
            {
                foreach (EditorCurveBinding wb in AnimationUtility.GetCurveBindings(refWalk))
                {
                    if (wb.path == "mixamorig:Hips" && wb.propertyName == "m_LocalPosition.y")
                    {
                        AnimationCurve wc = AnimationUtility.GetEditorCurve(refWalk, wb);
                        if (wc != null && wc.length > 0)
                            standingRootY = wc.Evaluate(0f);
                        break;
                    }
                }
            }

            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(srcClip);
            const string rootPath = "mixamorig:Hips";
            AnimationCurve rootYCurve = null;
            foreach (EditorCurveBinding b in bindings)
            {
                if (b.path == rootPath && b.propertyName == "m_LocalPosition.y")
                {
                    rootYCurve = AnimationUtility.GetEditorCurve(srcClip, b);
                    break;
                }
            }

            // Determine peak and touchdown + landing absorption window
            float trimStart = 0f;
            float trimEnd = Mathf.Min(srcClip.length, 0.84f);
            if (rootYCurve != null)
            {
                float maxY = float.MinValue;
                float peakT = srcClip.length * 0.37f;
                const int samples = 120;
                for (int i = 0; i <= samples; i++)
                {
                    float t = srcClip.length * i / samples;
                    float y = rootYCurve.Evaluate(t);
                    if (y > maxY) { maxY = y; peakT = t; }
                }

                // Find lowest landing compression point after peakT, then include ~0.08s recovery
                float minLandY = float.MaxValue;
                float minLandT = peakT;
                for (float t = peakT; t <= srcClip.length; t += 0.01f)
                {
                    float y = rootYCurve.Evaluate(t);
                    if (y < minLandY)
                    {
                        minLandY = y;
                        minLandT = t;
                    }
                }
                trimEnd = Mathf.Clamp(minLandT + 0.09f, peakT + 0.25f, srcClip.length);
                report.AppendLine($"  -> Thief Jump analysis: standingRootY={standingRootY:F3}, startY={rootYCurve.Evaluate(0f):F3}, peakY={maxY:F3}@{peakT:F2}s, landMinY={minLandY:F3}@{minLandT:F2}s -> window=[{trimStart:F2}s..{trimEnd:F2}s]");
            }

            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(outAnimPath);
            AnimationClip dst = existing != null ? existing : new AnimationClip();
            if (existing != null) dst.ClearCurves();
            dst.frameRate = srcClip.frameRate;

            float newDur = Mathf.Max(0.2f, trimEnd - trimStart);
            int frameSamples = Mathf.Max(16, Mathf.CeilToInt(newDur * srcClip.frameRate) + 1);

            foreach (EditorCurveBinding b in bindings)
            {
                AnimationCurve srcCurve = AnimationUtility.GetEditorCurve(srcClip, b);
                if (srcCurve == null) continue;

                bool isRootPos = b.path == rootPath && b.propertyName.StartsWith("m_LocalPosition.", StringComparison.Ordinal);
                Keyframe[] newKeys = new Keyframe[frameSamples];

                for (int i = 0; i < frameSamples; i++)
                {
                    float u = (float)i / (frameSamples - 1);
                    float srcT = Mathf.Lerp(trimStart, trimEnd, u);
                    float dstT = u * newDur;
                    float val = srcCurve.Evaluate(srcT);

                    if (isRootPos)
                    {
                        if (b.propertyName == "m_LocalPosition.x" || b.propertyName == "m_LocalPosition.z")
                        {
                            // Lock horizontal root in place (removes +2.87m Z forward drift)
                            val = 0f;
                        }
                        else if (b.propertyName == "m_LocalPosition.y")
                        {
                            // Below standingRootY: preserve knee-bend crouch dip so feet plant firmly on ground at takeoff & landing.
                            // Above standingRootY: strip Mixamo's airborne vertical translation so CharacterController drives 100% of jump height.
                            if (val > standingRootY)
                                val = standingRootY + (val - standingRootY) * 0.05f;
                        }
                    }

                    newKeys[i] = new Keyframe(dstT, val);
                }

                AnimationCurve bakedCurve = new AnimationCurve(newKeys);
                for (int i = 0; i < bakedCurve.length; i++)
                    AnimationUtility.SetKeyLeftTangentMode(bakedCurve, i, AnimationUtility.TangentMode.Auto);
                dst.SetCurve(b.path, b.type, b.propertyName, bakedCurve);
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(srcClip);
            settings.startTime = 0f;
            settings.stopTime = newDur;
            settings.loopTime = false;
            settings.keepOriginalPositionY = true;
            AnimationUtility.SetAnimationClipSettings(dst, settings);

            if (existing == null) AssetDatabase.CreateAsset(dst, outAnimPath);
            else EditorUtility.SetDirty(dst);

            report.AppendLine($"  -> Baked Thief In-Place jump clip: {outAnimPath} (len={newDur:F2}s, X/Z locked, airborne Y lift stripped)");
            return dst;
        }

        private static void SyncThiefPrefabAndActiveSceneJumpSettings(StringBuilder report)
        {
            const string prefabPath = "Assets/Prefabs/Thief_Player.prefab";
            GameObject prefabRoot = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefabRoot != null)
            {
                var ctrl = prefabRoot.GetComponent<ThiefPlayer.ThiefPlayerController>();
                if (ctrl != null)
                {
                    ctrl.jumpHeight = 1.25f;
                    ctrl.jumpTakeoffDelay = 0.09f;
                    ctrl.jumpLandHoldDuration = 0.08f;
                    EditorUtility.SetDirty(ctrl);
                    PrefabUtility.SavePrefabAsset(prefabRoot);
                    report.AppendLine($"[OK] Updated {prefabPath}: jumpHeight=1.25, takeoffDelay=0.09s, landHold=0.08s");
                }
            }

            // Update any unpacked ThiefPlayerController instances across offline scenes
            string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" });
            string activeScenePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            int updatedSceneInstances = 0;

            foreach (var ctrl in UnityEngine.Object.FindObjectsByType<ThiefPlayer.ThiefPlayerController>(FindObjectsSortMode.None))
            {
                if (ctrl == null) continue;
                ctrl.jumpHeight = 1.25f;
                ctrl.jumpTakeoffDelay = 0.09f;
                ctrl.jumpLandHoldDuration = 0.08f;
                EditorUtility.SetDirty(ctrl);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(ctrl.gameObject.scene);
                updatedSceneInstances++;
            }
            if (!string.IsNullOrEmpty(activeScenePath) && updatedSceneInstances > 0)
            {
                UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
                report.AppendLine($"[OK] Updated & saved active scene '{activeScenePath}' ({updatedSceneInstances} ThiefPlayerController instance(s)).");
            }
        }

        private static Vector3 MeasureRootPositionDelta(AnimationClip clip, string rootBonePath, out Vector3 startPos, out Vector3 endPos)
        {
            startPos = Vector3.zero;
            endPos = Vector3.zero;
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
            foreach (EditorCurveBinding b in bindings)
            {
                if (b.path != rootBonePath || !b.propertyName.StartsWith("m_LocalPosition.", StringComparison.Ordinal))
                    continue;
                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null || curve.length == 0) continue;
                float v0 = curve.keys[0].value;
                float v1 = curve.keys[curve.length - 1].value;
                if (b.propertyName.EndsWith(".x")) { startPos.x = v0; endPos.x = v1; }
                else if (b.propertyName.EndsWith(".y")) { startPos.y = v0; endPos.y = v1; }
                else if (b.propertyName.EndsWith(".z")) { startPos.z = v0; endPos.z = v1; }
            }
            return endPos - startPos;
        }

        private static AnimationClip BakeInPlaceClip(AnimationClip srcClip, string outPath, string rootBonePath, Vector3 startPos, Vector3 endPos)
        {
            AnimationClip existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
            AnimationClip dst;
            bool isNew = existing == null;
            if (isNew)
            {
                dst = new AnimationClip();
            }
            else
            {
                dst = existing;
                dst.ClearCurves();
            }

            dst.frameRate = srcClip.frameRate;
            float duration = Mathf.Max(0.001f, srcClip.length);
            Vector3 drift = endPos - startPos;

            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(srcClip);
            foreach (EditorCurveBinding b in bindings)
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(srcClip, b);
                if (curve == null) continue;

                if (b.path == rootBonePath && b.propertyName.StartsWith("m_LocalPosition.", StringComparison.Ordinal))
                {
                    // Remove linear progression (t/duration * drift) so start and end match seamlessly in-place
                    float axisDrift = b.propertyName.EndsWith(".x") ? drift.x
                        : b.propertyName.EndsWith(".y") ? drift.y
                        : drift.z;

                    Keyframe[] keys = curve.keys;
                    for (int i = 0; i < keys.Length; i++)
                    {
                        float tNorm = Mathf.Clamp01(keys[i].time / duration);
                        keys[i].value -= axisDrift * tNorm;
                    }
                    AnimationCurve fixedCurve = new AnimationCurve(keys);
                    dst.SetCurve(b.path, b.type, b.propertyName, fixedCurve);
                }
                else
                {
                    dst.SetCurve(b.path, b.type, b.propertyName, curve);
                }
            }

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(srcClip);
            settings.loopTime = true;
            settings.keepOriginalPositionY = true;
            AnimationUtility.SetAnimationClipSettings(dst, settings);

            if (isNew)
                AssetDatabase.CreateAsset(dst, outPath);
            else
                EditorUtility.SetDirty(dst);

            return dst;
        }

        private static void RebuildThiefController(AnimationClip climbUpClip, AnimationClip climbDownClip, AnimationClip jumpClip, StringBuilder report)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ThiefControllerPath);
            if (controller == null)
            {
                report.AppendLine($"[ERROR] Missing controller: {ThiefControllerPath}");
                return;
            }

            // Load all existing Thief clips
            AnimationClip idleClip = LoadMainClipFromAsset("Assets/Sprite/Cheft/Breathing Idle (2).fbx");
            AnimationClip walkClip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/Walking_InPlace.anim");
            AnimationClip runClip = LoadMainClipFromAsset("Assets/Sprite/Cheft/Fast Run (3).fbx");
            if (jumpClip == null)
                jumpClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ThiefJumpInPlaceAnim)
                    ?? LoadMainClipFromAsset(ThiefJumpFbx)
                    ?? LoadMainClipFromAsset("Assets/Animation/Jumping.fbx");
            AnimationClip crouchClip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/trom/CrouchedWalking_InPlace.anim");
            AnimationClip sitClip = LoadMainClipFromAsset("Assets/Animation/trom/Male Sitting Pose.fbx");
            AnimationClip standUpClip = LoadMainClipFromAsset("Assets/Animation/trom/Standing Up.fbx");
            AnimationClip pickFruitClip = LoadMainClipFromAsset("Assets/Animation/Pick Fruit.fbx");

            // Ensure core locomotion clips loop
            EnsureFbxLoops("Assets/Sprite/Cheft/Breathing Idle (2).fbx", true);
            EnsureFbxLoops("Assets/Sprite/Cheft/Fast Run (3).fbx", true);

            ResetControllerBaseLayer(controller);

            // Parameters
            AddParam(controller, "Speed", AnimatorControllerParameterType.Float, 0f);
            AddParam(controller, "isWalk", AnimatorControllerParameterType.Bool, 0f);
            AddParam(controller, "isRun", AnimatorControllerParameterType.Bool, 0f);
            AddParam(controller, "isCrouch", AnimatorControllerParameterType.Bool, 0f);
            AddParam(controller, "isJumping", AnimatorControllerParameterType.Bool, 0f);
            AddParam(controller, "isSitting", AnimatorControllerParameterType.Bool, 0f);
            AddParam(controller, "StandUp", AnimatorControllerParameterType.Trigger, 0f);
            AddParam(controller, "Action", AnimatorControllerParameterType.Int, 0f);
            AddParam(controller, "AIState", AnimatorControllerParameterType.Int, 0f);
            AddParam(controller, "CrouchSpeed", AnimatorControllerParameterType.Float, 1f);
            AddParam(controller, "JumpSpeed", AnimatorControllerParameterType.Float, 1f);
            AddParam(controller, "PickFruit", AnimatorControllerParameterType.Trigger, 0f);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState idle = CreateState(sm, "Idle", idleClip, 1f, new Vector3(260, 40, 0));
            AnimatorState walk = CreateState(sm, "Walk", walkClip, 1f, new Vector3(560, -60, 0));
            AnimatorState run = CreateState(sm, "Run", runClip, 1f, new Vector3(560, 40, 0));
            AnimatorState jump = CreateState(sm, "Jump", jumpClip, 1f, new Vector3(260, -150, 0));
            jump.speedParameterActive = true;
            jump.speedParameter = "JumpSpeed";
            AnimatorState crouchWalk = CreateState(sm, "CrouchWalk", crouchClip, 1f, new Vector3(560, 160, 0));
            crouchWalk.speedParameterActive = true;
            crouchWalk.speedParameter = "CrouchSpeed";
            AnimatorState sitHide = CreateState(sm, "SitHide", sitClip, 1f, new Vector3(260, 220, 0));
            AnimatorState standUp = CreateState(sm, "StandUp", standUpClip, 1.6f, new Vector3(-20, 160, 0));
            AnimatorState pickFruit = CreateState(sm, "PickFruit", pickFruitClip, 1.4f, new Vector3(-20, 40, 0));
            AnimatorState climb = CreateState(sm, "Climb", climbUpClip, 1.15f, new Vector3(-20, -60, 0));
            AnimatorState climbDown = CreateState(sm, "ClimbDown", climbDownClip, 1.15f, new Vector3(-20, -150, 0));

            sm.defaultState = idle;

            // AnyState transitions (0.04s crisp transition into Jump push-off pose)
            AddAnyTransition(sm, jump, 0.04f, false, (AnimatorConditionMode.If, 0f, "isJumping"), (AnimatorConditionMode.IfNot, 0f, "isSitting"), (AnimatorConditionMode.Equals, 0f, "Action"));
            AddAnyTransition(sm, standUp, 0.10f, false, (AnimatorConditionMode.If, 0f, "StandUp"));
            AddAnyTransition(sm, climb, 0.10f, false, (AnimatorConditionMode.Equals, 3f, "Action"));
            AddAnyTransition(sm, climbDown, 0.10f, false, (AnimatorConditionMode.Equals, 5f, "Action"));
            AddAnyTransition(sm, pickFruit, 0.08f, true, (AnimatorConditionMode.If, 0f, "PickFruit"));
            AddAnyTransition(sm, pickFruit, 0.10f, false, (AnimatorConditionMode.Equals, 1f, "Action"));

            // Idle exits
            AddTransition(idle, sitHide, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isSitting"));
            AddTransition(idle, crouchWalk, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"));
            AddTransition(idle, run, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isRun"), (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"));
            AddTransition(idle, walk, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"), (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"));

            // Walk exits
            AddTransition(walk, sitHide, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isSitting"));
            AddTransition(walk, crouchWalk, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"));
            AddTransition(walk, run, 0.10f, false, 0f, (AnimatorConditionMode.If, 0f, "isRun"), (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"));
            AddTransition(walk, idle, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"), (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"));

            // Run exits
            AddTransition(run, sitHide, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isSitting"));
            AddTransition(run, crouchWalk, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"));
            AddTransition(run, walk, 0.10f, false, 0f, (AnimatorConditionMode.If, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"), (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"));
            AddTransition(run, idle, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isRun"), (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"));

            // CrouchWalk exits
            AddTransition(crouchWalk, sitHide, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isSitting"));
            AddTransition(crouchWalk, run, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"), (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(crouchWalk, walk, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"), (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(crouchWalk, idle, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"), (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"));

            // SitHide exits
            AddTransition(sitHide, crouchWalk, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isSitting"), (AnimatorConditionMode.If, 0f, "isCrouch"));
            AddTransition(sitHide, run, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isSitting"), (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(sitHide, walk, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isSitting"), (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(sitHide, idle, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isSitting"), (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"));

            // Jump exits
            AddTransition(jump, sitHide, 0.10f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isJumping"), (AnimatorConditionMode.If, 0f, "isSitting"));
            AddTransition(jump, crouchWalk, 0.10f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isJumping"), (AnimatorConditionMode.If, 0f, "isCrouch"));
            AddTransition(jump, run, 0.10f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isJumping"), (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(jump, walk, 0.10f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isJumping"), (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(jump, idle, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isJumping"), (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"), (AnimatorConditionMode.IfNot, 0f, "isCrouch"), (AnimatorConditionMode.IfNot, 0f, "isSitting"));

            // Climb (Up) exits
            AddTransition(climb, sitHide, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isSitting"));
            AddTransition(climb, idle, 0.12f, false, 0f, (AnimatorConditionMode.Equals, 0f, "Action"), (AnimatorConditionMode.IfNot, 0f, "isSitting"));

            // ClimbDown exits
            AddTransition(climbDown, sitHide, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isSitting"));
            AddTransition(climbDown, idle, 0.12f, false, 0f, (AnimatorConditionMode.Equals, 0f, "Action"), (AnimatorConditionMode.IfNot, 0f, "isSitting"));

            // StandUp exit
            AddTransition(standUp, idle, 0.15f, true, 0.85f);

            // PickFruit exits
            AddTransition(pickFruit, run, 0.10f, false, 0f, (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(pickFruit, sitHide, 0.12f, true, 0.85f, (AnimatorConditionMode.If, 0f, "isSitting"));
            AddTransition(pickFruit, walk, 0.12f, true, 0.45f, (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(pickFruit, crouchWalk, 0.12f, true, 0.45f, (AnimatorConditionMode.If, 0f, "isCrouch"));
            AddTransition(pickFruit, idle, 0.15f, true, 0.90f);

            PurgeOrphanSubAssets(controller, ThiefControllerPath, report);
            EditorUtility.SetDirty(controller);
            report.AppendLine("[OK] Rebuilt ThiefLocomotion.controller with separate Climb & ClimbDown states.");
        }

        private static void RebuildOwnerController(AnimationClip throwClip, AnimationClip jumpClip, StringBuilder report)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(OwnerControllerPath);
            if (controller == null)
            {
                report.AppendLine($"[ERROR] Missing controller: {OwnerControllerPath}");
                return;
            }

            AnimationClip idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/mixamo.com 2.anim");
            AnimationClip walkClip = LoadMainClipFromAsset("Assets/Animation/Walking.fbx");
            AnimationClip runClip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/mixamo.com.anim");
            if (jumpClip == null)
                jumpClip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Animation/mixamo.com 3.anim");
            AnimationClip carryIdleClip = LoadMainClipFromAsset("Assets/Animation/ChuVuon/Carrying.fbx");
            AnimationClip carryWalkClip = LoadMainClipFromAsset("Assets/Animation/ChuVuon/Walking (1).fbx");
            AnimationClip attackClip = LoadMainClipFromAsset("Assets/Animation/ChuVuon/Cross Punch.fbx");
            AnimationClip placeTrapClip = LoadMainClipFromAsset("Assets/Animation/ChuVuon/DatTrap.fbx");
            AnimationClip tieThiefClip = LoadMainClipFromAsset("Assets/Animation/ChuVuon/TróiChom.fbx");

            ResetControllerBaseLayer(controller);

            // Parameters
            AddParam(controller, "isWalk", AnimatorControllerParameterType.Bool, 0f);
            AddParam(controller, "isRun", AnimatorControllerParameterType.Bool, 0f);
            AddParam(controller, "isJumping", AnimatorControllerParameterType.Bool, 0f);
            AddParam(controller, "isCarrying", AnimatorControllerParameterType.Bool, 0f);
            AddParam(controller, "isAttack", AnimatorControllerParameterType.Bool, 0f);
            AddParam(controller, "Attack", AnimatorControllerParameterType.Trigger, 0f);
            AddParam(controller, "PlaceTrap", AnimatorControllerParameterType.Trigger, 0f);
            AddParam(controller, "TieThief", AnimatorControllerParameterType.Trigger, 0f);
            AddParam(controller, "Throw", AnimatorControllerParameterType.Trigger, 0f);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            // Match trimmed airborne clip cleanly to CharacterController's ~0.69s jump airtime
            float jumpStateSpeed = jumpClip != null && jumpClip.length > 0.15f
                ? Mathf.Clamp(jumpClip.length / 0.68f, 0.85f, 1.6f)
                : 1.0f;

            AnimatorState idle = CreateState(sm, "Idle", idleClip, 1f, new Vector3(260, 40, 0));
            AnimatorState walk = CreateState(sm, "Walk", walkClip, 1f, new Vector3(560, -60, 0));
            AnimatorState run = CreateState(sm, "Run", runClip, 1f, new Vector3(560, 40, 0));
            AnimatorState jump = CreateState(sm, "Jump", jumpClip, jumpStateSpeed, new Vector3(260, -140, 0));
            AnimatorState carryIdle = CreateState(sm, "CarryIdle", carryIdleClip, 1f, new Vector3(260, 200, 0));
            AnimatorState carryWalk = CreateState(sm, "CarryWalk", carryWalkClip, 1f, new Vector3(560, 200, 0));
            AnimatorState attack = CreateState(sm, "Attack", attackClip, 1.6f, new Vector3(-20, -140, 0));
            AnimatorState throwState = CreateState(sm, "Throw", throwClip, 2.6f, new Vector3(-20, -40, 0));
            AnimatorState placeTrap = CreateState(sm, "PlaceTrap", placeTrapClip, 1.8f, new Vector3(-20, 60, 0));
            AnimatorState tieThief = CreateState(sm, "TieThief", tieThiefClip, 1.6f, new Vector3(-20, 160, 0));

            sm.defaultState = idle;

            // AnyState transitions
            AddAnyTransition(sm, jump, 0.05f, false, (AnimatorConditionMode.If, 0f, "isJumping"), (AnimatorConditionMode.IfNot, 0f, "isCarrying"));
            AddAnyTransition(sm, attack, 0.08f, true, (AnimatorConditionMode.If, 0f, "Attack"));
            AddAnyTransition(sm, throwState, 0.08f, true, (AnimatorConditionMode.If, 0f, "Throw"));
            AddAnyTransition(sm, placeTrap, 0.10f, false, (AnimatorConditionMode.If, 0f, "PlaceTrap"));
            AddAnyTransition(sm, tieThief, 0.10f, false, (AnimatorConditionMode.If, 0f, "TieThief"));

            // Idle exits (Carry checks first, then standing locomotion with isCarrying==false)
            AddTransition(idle, carryWalk, 0.14f, false, 0f, (AnimatorConditionMode.If, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(idle, carryWalk, 0.14f, false, 0f, (AnimatorConditionMode.If, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(idle, carryIdle, 0.14f, false, 0f, (AnimatorConditionMode.If, 0f, "isCarrying"), (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"));
            AddTransition(idle, run, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(idle, walk, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"));

            // Walk exits (fixed: all standing exits require isCarrying==false!)
            AddTransition(walk, carryWalk, 0.14f, false, 0f, (AnimatorConditionMode.If, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(walk, carryWalk, 0.14f, false, 0f, (AnimatorConditionMode.If, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(walk, carryIdle, 0.14f, false, 0f, (AnimatorConditionMode.If, 0f, "isCarrying"), (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"));
            AddTransition(walk, run, 0.10f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(walk, idle, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"));

            // Run exits (fixed: all standing exits require isCarrying==false!)
            AddTransition(run, carryWalk, 0.14f, false, 0f, (AnimatorConditionMode.If, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(run, carryWalk, 0.14f, false, 0f, (AnimatorConditionMode.If, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(run, carryIdle, 0.14f, false, 0f, (AnimatorConditionMode.If, 0f, "isCarrying"), (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"));
            AddTransition(run, walk, 0.10f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"));
            AddTransition(run, idle, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.IfNot, 0f, "isRun"), (AnimatorConditionMode.IfNot, 0f, "isWalk"));

            // CarryIdle exits (fixed: CarryWalk requires isCarrying==true; release goes straight to Idle/Walk/Run)
            AddTransition(carryIdle, run, 0.14f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(carryIdle, walk, 0.14f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(carryIdle, idle, 0.14f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"));
            AddTransition(carryIdle, carryWalk, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(carryIdle, carryWalk, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isRun"));

            // CarryWalk exits (fixed: CarryIdle requires isCarrying==true!)
            AddTransition(carryWalk, run, 0.14f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(carryWalk, walk, 0.14f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(carryWalk, idle, 0.14f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"));
            AddTransition(carryWalk, carryIdle, 0.12f, false, 0f, (AnimatorConditionMode.If, 0f, "isCarrying"), (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"));

            // Jump exits
            AddTransition(jump, carryIdle, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isJumping"), (AnimatorConditionMode.If, 0f, "isCarrying"));
            AddTransition(jump, run, 0.10f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isJumping"), (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(jump, walk, 0.10f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isJumping"), (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(jump, idle, 0.12f, false, 0f, (AnimatorConditionMode.IfNot, 0f, "isJumping"), (AnimatorConditionMode.IfNot, 0f, "isCarrying"), (AnimatorConditionMode.IfNot, 0f, "isWalk"), (AnimatorConditionMode.IfNot, 0f, "isRun"));

            // Action exits
            AddTransition(attack, run, 0.10f, true, 0.75f, (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(attack, walk, 0.10f, true, 0.75f, (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(attack, idle, 0.12f, true, 0.85f);

            AddTransition(throwState, run, 0.10f, true, 0.55f, (AnimatorConditionMode.If, 0f, "isRun"));
            AddTransition(throwState, walk, 0.10f, true, 0.55f, (AnimatorConditionMode.If, 0f, "isWalk"));
            AddTransition(throwState, idle, 0.12f, true, 0.75f);

            AddTransition(placeTrap, idle, 0.15f, true, 0.85f);
            AddTransition(tieThief, idle, 0.15f, true, 0.85f);

            PurgeOrphanSubAssets(controller, OwnerControllerPath, report);
            EditorUtility.SetDirty(controller);
            report.AppendLine("[OK] Rebuilt GardenOwner.controller with Throw state and fixed Carry transition conflicts.");
        }

        private static void EnsureFbxLoops(string fbxPath, bool shouldLoop)
        {
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
                clips = importer.defaultClipAnimations;
            bool changed = false;
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i].loopTime != shouldLoop)
                {
                    clips[i].loopTime = shouldLoop;
                    changed = true;
                }
            }
            if (changed)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        private static void ResetControllerBaseLayer(AnimatorController controller)
        {
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (AnimatorStateTransition t in sm.anyStateTransitions.ToArray())
                sm.RemoveAnyStateTransition(t);
            foreach (ChildAnimatorState cs in sm.states.ToArray())
                sm.RemoveState(cs.state);
            foreach (AnimatorControllerParameter p in controller.parameters.ToArray())
                controller.RemoveParameter(p);
        }

        private static void AddParam(AnimatorController controller, string name, AnimatorControllerParameterType type, float defaultFloat)
        {
            AnimatorControllerParameter p = new AnimatorControllerParameter
            {
                name = name,
                type = type,
                defaultFloat = defaultFloat
            };
            controller.AddParameter(p);
        }

        private static AnimatorState CreateState(AnimatorStateMachine sm, string name, Motion motion, float speed, Vector3 pos)
        {
            AnimatorState state = sm.AddState(name, pos);
            state.motion = motion;
            state.speed = speed;
            return state;
        }

        private static void AddAnyTransition(AnimatorStateMachine sm, AnimatorState dst, float duration, bool canTransitionToSelf,
            params (AnimatorConditionMode mode, float threshold, string param)[] conditions)
        {
            AnimatorStateTransition t = sm.AddAnyStateTransition(dst);
            t.hasExitTime = false;
            t.duration = duration;
            t.hasFixedDuration = true;
            t.canTransitionToSelf = canTransitionToSelf;
            foreach (var c in conditions)
                t.AddCondition(c.mode, c.threshold, c.param);
        }

        private static void AddTransition(AnimatorState src, AnimatorState dst, float duration, bool hasExitTime, float exitTime,
            params (AnimatorConditionMode mode, float threshold, string param)[] conditions)
        {
            AnimatorStateTransition t = src.AddTransition(dst);
            t.hasExitTime = hasExitTime;
            t.exitTime = exitTime;
            t.duration = duration;
            t.hasFixedDuration = true;
            foreach (var c in conditions)
                t.AddCondition(c.mode, c.threshold, c.param);
        }

        private static void PurgeOrphanSubAssets(AnimatorController controller, string controllerPath, StringBuilder report)
        {
            HashSet<UnityEngine.Object> referenced = new HashSet<UnityEngine.Object> { controller };
            foreach (AnimatorControllerLayer layer in controller.layers)
            {
                AnimatorStateMachine sm = layer.stateMachine;
                if (sm == null) continue;
                referenced.Add(sm);
                foreach (var t in sm.anyStateTransitions) if (t != null) referenced.Add(t);
                foreach (var t in sm.entryTransitions) if (t != null) referenced.Add(t);
                foreach (var cs in sm.states)
                {
                    if (cs.state == null) continue;
                    referenced.Add(cs.state);
                    foreach (var t in cs.state.transitions) if (t != null) referenced.Add(t);
                }
            }

            UnityEngine.Object[] allSubAssets = AssetDatabase.LoadAllAssetsAtPath(controllerPath);
            int removed = 0;
            foreach (UnityEngine.Object obj in allSubAssets)
            {
                if (obj != null && !referenced.Contains(obj))
                {
                    UnityEngine.Object.DestroyImmediate(obj, true);
                    removed++;
                }
            }
            if (removed > 0)
                report.AppendLine($"  -> Purged {removed} orphan sub-assets from {controllerPath}");
        }

        private static void AuditController(
            string path,
            Dictionary<string, AnimatorControllerParameterType> expectedParams,
            HashSet<string> expectedLoopingStates,
            StringBuilder report)
        {
            report.AppendLine($"\n--- AUDIT: {path} ---");
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                report.AppendLine("[FAIL] Controller not found!");
                return;
            }

            int issues = 0;

            // 1. Check parameters
            Dictionary<string, AnimatorControllerParameterType> actualParams = controller.parameters
                .ToDictionary(p => p.name, p => p.type);
            foreach (var kv in expectedParams)
            {
                if (!actualParams.TryGetValue(kv.Key, out var actualType))
                {
                    report.AppendLine($"[ISSUE] Missing parameter: {kv.Key} ({kv.Value})");
                    issues++;
                }
                else if (actualType != kv.Value)
                {
                    report.AppendLine($"[ISSUE] Parameter type mismatch for {kv.Key}: expected {kv.Value}, got {actualType}");
                    issues++;
                }
            }

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            HashSet<AnimatorState> allStates = new HashSet<AnimatorState>(sm.states.Select(s => s.state));
            HashSet<AnimatorState> reachable = new HashSet<AnimatorState>();
            if (sm.defaultState != null) reachable.Add(sm.defaultState);

            // BFS reachability from defaultState + AnyState
            Queue<AnimatorState> queue = new Queue<AnimatorState>();
            if (sm.defaultState != null) queue.Enqueue(sm.defaultState);
            foreach (var t in sm.anyStateTransitions)
            {
                if (t.destinationState != null && reachable.Add(t.destinationState))
                    queue.Enqueue(t.destinationState);
            }
            while (queue.Count > 0)
            {
                AnimatorState cur = queue.Dequeue();
                foreach (var t in cur.transitions)
                {
                    if (t.destinationState != null && reachable.Add(t.destinationState))
                        queue.Enqueue(t.destinationState);
                }
            }

            // 2. Check every state
            foreach (ChildAnimatorState cs in sm.states)
            {
                AnimatorState s = cs.state;
                AnimationClip clip = s.motion as AnimationClip;
                if (clip == null)
                {
                    report.AppendLine($"[ISSUE] State '{s.name}' has NULL motion clip!");
                    issues++;
                }
                else
                {
                    if (expectedLoopingStates.Contains(s.name) && !clip.isLooping)
                    {
                        report.AppendLine($"[ISSUE] Looping state '{s.name}' clip '{clip.name}' has isLooping=FALSE!");
                        issues++;
                    }
                    report.AppendLine($"  State '{s.name}': clip='{clip.name}' ({clip.length:F2}s, loop={clip.isLooping}), speed={s.speed}, exits={s.transitions.Length}");
                }

                if (!reachable.Contains(s))
                {
                    report.AppendLine($"[ISSUE] Unreachable state: '{s.name}'");
                    issues++;
                }

                if (s.transitions.Length == 0)
                {
                    report.AppendLine($"[ISSUE] Dead-end state (0 exits): '{s.name}'");
                    issues++;
                }

                issues += CheckTransitionList(s.name, s.transitions, actualParams, report);
            }

            issues += CheckTransitionList("AnyState", sm.anyStateTransitions, actualParams, report);

            // 3. Check orphan sub-assets
            HashSet<UnityEngine.Object> referenced = new HashSet<UnityEngine.Object> { controller, sm };
            foreach (var t in sm.anyStateTransitions) referenced.Add(t);
            foreach (var t in sm.entryTransitions) referenced.Add(t);
            foreach (var cs in sm.states)
            {
                referenced.Add(cs.state);
                foreach (var t in cs.state.transitions) referenced.Add(t);
            }
            int orphans = AssetDatabase.LoadAllAssetsAtPath(path).Count(o => o != null && !referenced.Contains(o));
            if (orphans > 0)
            {
                report.AppendLine($"[ISSUE] Found {orphans} orphan sub-assets!");
                issues++;
            }

            string verdict = issues == 0
                ? $"[ANIMATOR PASS] {path}: 0 issues found ({sm.states.Length} states, {sm.anyStateTransitions.Length} AnyState transitions, 0 orphans, 0 duplicates)."
                : $"[ANIMATOR FAIL] {path}: {issues} issue(s) found!";
            report.AppendLine(verdict);
            Debug.Log(verdict);
        }

        private static int CheckTransitionList(
            string srcName,
            AnimatorStateTransition[] transitions,
            Dictionary<string, AnimatorControllerParameterType> actualParams,
            StringBuilder report)
        {
            int issues = 0;
            HashSet<string> seenKeys = new HashSet<string>();
            foreach (AnimatorStateTransition t in transitions)
            {
                if (t == null)
                {
                    report.AppendLine($"[ISSUE] Null transition on {srcName}");
                    issues++;
                    continue;
                }
                string dstName = t.destinationState != null ? t.destinationState.name : "EXIT/NULL";
                var condStrings = new List<string>();
                foreach (AnimatorCondition c in t.conditions)
                {
                    if (!actualParams.ContainsKey(c.parameter))
                    {
                        report.AppendLine($"[ISSUE] Transition {srcName}->{dstName} references unknown param '{c.parameter}'");
                        issues++;
                    }
                    condStrings.Add($"{c.parameter}:{c.mode}:{c.threshold}");
                }
                condStrings.Sort();
                string key = $"{dstName}|{string.Join("&", condStrings)}";
                if (!seenKeys.Add(key))
                {
                    report.AppendLine($"[ISSUE] Duplicate transition on {srcName} -> {dstName} with conditions [{string.Join(", ", condStrings)}]");
                    issues++;
                }
            }
            return issues;
        }
    }
}
