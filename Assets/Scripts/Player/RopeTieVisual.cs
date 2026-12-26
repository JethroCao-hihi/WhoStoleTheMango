using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Wraps the rigged rope model (RoupeWithSceleton.fbx, joint1..joint35) tightly around
/// a captured thief and the tree trunk behind them. Used strictly when tying a thief to a tree.
/// </summary>
[DisallowMultipleComponent]
public sealed class RopeTieVisual : MonoBehaviour
{
    [Header("Wrap Layout")]
    [Tooltip("Target visual diameter of the rope strand in meters.")]
    [Min(0.01f)] public float targetRopeDiameter = 0.038f;
    [Tooltip("Radius of the thief's torso wrap in meters.")]
    [Min(0.15f)] public float thiefTorsoRadius = 0.22f;
    [Tooltip("Minimum height on the sitting tied thief (local Y) where the rope starts.")]
    public float minWrapHeight = 0.22f;
    [Tooltip("Maximum height on the sitting tied thief (local Y) where the rope ends.")]
    public float maxWrapHeight = 0.72f;
    [Tooltip("How many full coils the rope wraps around the thief & trunk.")]
    [Range(1f, 4f)] public float wrapTurns = 2.75f;
    [Tooltip("Maximum distance to search for a nearby tree trunk when none is explicitly passed.")]
    [Min(0.5f)] public float autoTreeSearchRadius = 2.6f;

    private readonly List<Transform> sortedJoints = new List<Transform>();
    private Vector3 restBoneAxis = Vector3.right;
    private float restTotalLength;
    private float restDiameter = 0.05f;
    private bool rigAnalyzed;

    private Transform boundThief;
    private Transform boundTree;

    private void Awake()
    {
        AnalyzeRig();
    }

    /// <summary>
    /// Attaches and wraps this rope visual around the tied thief and (if available) the tree trunk behind them.
    /// </summary>
    public void BindToTree(Transform thief, Transform tree = null)
    {
        boundThief = thief;
        boundTree = tree != null ? tree : FindNearestTreeTransform(thief != null ? thief.position : transform.position);

        if (thief != null)
        {
            transform.SetParent(thief, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }

        AnalyzeRig();
        ApplyWrapPose();
    }

    private void AnalyzeRig()
    {
        if (rigAnalyzed) return;
        rigAnalyzed = true;

        sortedJoints.Clear();
        var indexed = new List<(int index, Transform bone)>();

        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t == transform) continue;
            string n = t.name;
            if (n.StartsWith("joint", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(n.Substring(5), out int idx))
            {
                indexed.Add((idx, t));
            }
        }

        indexed.Sort((a, b) => a.index.CompareTo(b.index));
        for (int i = 0; i < indexed.Count; i++)
            sortedJoints.Add(indexed[i].bone);

        if (sortedJoints.Count >= 2)
        {
            restTotalLength = 0f;
            for (int i = 0; i < sortedJoints.Count - 1; i++)
                restTotalLength += Vector3.Distance(sortedJoints[i].position, sortedJoints[i + 1].position);

            // Detect which local axis of joint[0] points toward joint[1] in bind pose.
            Vector3 toNextLocal = sortedJoints[0].InverseTransformPoint(sortedJoints[1].position);
            restBoneAxis = toNextLocal.sqrMagnitude > 1e-6f ? toNextLocal.normalized : Vector3.right;

            // Estimate rest rope thickness from renderer bounds perpendicular to length.
            Renderer rend = GetComponentInChildren<Renderer>(true);
            if (rend != null)
            {
                Vector3 sz = rend.bounds.size;
                float minA = Mathf.Min(sz.x, Mathf.Min(sz.y, sz.z));
                float midA = sz.x + sz.y + sz.z - minA - Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z));
                float est = Mathf.Max(minA, midA);
                if (est > 0.0005f && est < restTotalLength * 0.5f)
                    restDiameter = est;
            }
        }

        // Prevent frustum culling when bones are repositioned around the thief/tree.
        foreach (SkinnedMeshRenderer smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.updateWhenOffscreen = true;
        }
    }

    private void ApplyWrapPose()
    {
        // Compute tree offset in thief local space so the rope wraps around BOTH thief and trunk.
        Vector3 localTreeOffset = Vector3.zero;
        bool hasTreeBehind = false;
        float trunkRadius = 0.32f;

        if (boundThief != null && boundTree != null)
        {
            Vector3 offset = boundThief.InverseTransformPoint(boundTree.position);
            offset.y = 0f;
            float dist = offset.magnitude;
            if (dist >= 0.20f && dist <= 1.85f)
            {
                localTreeOffset = offset;
                hasTreeBehind = true;
                trunkRadius = Mathf.Clamp(dist * 0.56f, 0.20f, 0.36f);
            }
        }

        if (sortedJoints.Count < 2 || restTotalLength <= 0.0001f)
        {
            // Static mesh fallback: center on thief torso and scale reasonably.
            ApplyStaticFallbackPose(localTreeOffset, hasTreeBehind);
            return;
        }

        // Build a smooth closed-stadium / elliptical helix around the sitting thief & tree trunk behind them.
        int boneCount = sortedJoints.Count;
        Vector3[] localPts = new Vector3[boneCount];

        Vector3 centerXZ = hasTreeBehind ? localTreeOffset * 0.5f : Vector3.zero;
        Vector3 majorDir = hasTreeBehind ? localTreeOffset.normalized : Vector3.back;
        Vector3 minorDir = Vector3.Cross(Vector3.up, majorDir).normalized;

        float halfMajor = hasTreeBehind
            ? (localTreeOffset.magnitude * 0.5f + Mathf.Max(thiefTorsoRadius, trunkRadius) * 0.90f)
            : thiefTorsoRadius;
        float halfMinor = hasTreeBehind
            ? Mathf.Max(thiefTorsoRadius, trunkRadius) + 0.03f
            : thiefTorsoRadius;

        float totalAngle = wrapTurns * Mathf.PI * 2f;
        for (int i = 0; i < boneCount; i++)
        {
            float t = (float)i / (boneCount - 1);
            float angle = t * totalAngle;
            float y = Mathf.Lerp(minWrapHeight, maxWrapHeight, t);

            // Slight sinusoidal weave so coils look hand-tied rather than sterile CAD rings.
            float radiusJitter = 1f + 0.03f * Mathf.Sin(angle * 2f);
            Vector3 radial = majorDir * (Mathf.Cos(angle) * halfMajor * radiusJitter)
                           + minorDir * (Mathf.Sin(angle) * halfMinor * radiusJitter);
            localPts[i] = new Vector3(centerXZ.x + radial.x, y, centerXZ.z + radial.z);
        }

        // Measure total curve length and compute a natural uniform scale for thickness.
        float curveLength = 0f;
        for (int i = 0; i < boneCount - 1; i++)
            curveLength += Vector3.Distance(localPts[i], localPts[i + 1]);

        float lengthScale = curveLength / Mathf.Max(0.001f, restTotalLength);
        float thicknessScale = restDiameter > 0.0005f ? (targetRopeDiameter / restDiameter) : lengthScale;
        // Blend slightly toward lengthScale so bone spacing doesn't distort skinning while staying visible.
        float boneUniformScale = Mathf.Clamp(Mathf.Lerp(lengthScale, thicknessScale, 0.35f), 0.01f, 50f);

        // Pose joints strictly from root to tip in world space so child transforms follow accurately.
        Transform rootParent = transform;
        Vector3[] worldPts = new Vector3[boneCount];
        for (int i = 0; i < boneCount; i++)
            worldPts[i] = rootParent.TransformPoint(localPts[i]);

        // Set uniform scale on the first joint's parent (the FBX root) if it's a child of this RopeTieVisual.
        Transform modelRoot = transform.childCount > 0 ? transform.GetChild(0) : null;
        if (modelRoot != null)
        {
            modelRoot.localPosition = Vector3.zero;
            modelRoot.localRotation = Quaternion.identity;
            modelRoot.localScale = Vector3.one * boneUniformScale;
        }

        for (int i = 0; i < boneCount; i++)
        {
            Transform bone = sortedJoints[i];
            Vector3 tangent;
            if (i < boneCount - 1)
                tangent = worldPts[i + 1] - worldPts[i];
            else
                tangent = worldPts[i] - worldPts[i - 1];

            if (tangent.sqrMagnitude < 1e-6f)
                tangent = rootParent.right;
            tangent.Normalize();

            // Align the bone's rest axis with the curve tangent.
            Quaternion rot = Quaternion.FromToRotation(restBoneAxis, tangent);
            bone.SetPositionAndRotation(worldPts[i], rot);
        }
    }

    private void ApplyStaticFallbackPose(Vector3 localTreeOffset, bool hasTreeBehind)
    {
        Transform modelRoot = transform.childCount > 0 ? transform.GetChild(0) : null;
        if (modelRoot == null) return;

        Renderer rend = modelRoot.GetComponentInChildren<Renderer>(true);
        if (rend != null)
        {
            Vector3 sz = rend.bounds.size;
            float maxDim = Mathf.Max(0.001f, Mathf.Max(sz.x, Mathf.Max(sz.y, sz.z)));
            float targetSpan = hasTreeBehind ? (localTreeOffset.magnitude + thiefTorsoRadius * 2f) : (thiefTorsoRadius * 2.2f);
            float scale = targetSpan / maxDim;
            modelRoot.localScale = Vector3.one * scale;
        }

        Vector3 mid = hasTreeBehind ? localTreeOffset * 0.5f : Vector3.zero;
        modelRoot.localPosition = new Vector3(mid.x, (minWrapHeight + maxWrapHeight) * 0.5f, mid.z);
    }

    private Transform FindNearestTreeTransform(Vector3 worldPos)
    {
        Transform best = null;
        float bestDistSqr = autoTreeSearchRadius * autoTreeSearchRadius;

        // Check Offline MangoThiefAI.MangoTree
        foreach (MangoThiefAI.MangoTree tree in MangoThiefAI.MangoTree.ActiveTrees)
        {
            if (tree == null || !tree.isActiveAndEnabled) continue;
            Vector3 delta = tree.transform.position - worldPos;
            delta.y = 0f;
            float dSqr = delta.sqrMagnitude;
            if (dSqr < bestDistSqr)
            {
                bestDistSqr = dSqr;
                best = tree.transform;
            }
        }

        // Check Online MangoTree
        if (best == null)
        {
            MangoTree[] onlineTrees = FindObjectsByType<MangoTree>(FindObjectsSortMode.None);
            for (int i = 0; i < onlineTrees.Length; i++)
            {
                MangoTree tree = onlineTrees[i];
                if (tree == null || !tree.isActiveAndEnabled) continue;
                Vector3 delta = tree.transform.position - worldPos;
                delta.y = 0f;
                float dSqr = delta.sqrMagnitude;
                if (dSqr < bestDistSqr)
                {
                    bestDistSqr = dSqr;
                    best = tree.transform;
                }
            }
        }

        // Check ClimbableTree as final fallback
        if (best == null)
        {
            foreach (MangoThiefAI.ClimbableTree tree in MangoThiefAI.ClimbableTree.ActiveTrees)
            {
                if (tree == null || !tree.isActiveAndEnabled) continue;
                Vector3 delta = tree.transform.position - worldPos;
                delta.y = 0f;
                float dSqr = delta.sqrMagnitude;
                if (dSqr < bestDistSqr)
                {
                    bestDistSqr = dSqr;
                    best = tree.transform;
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Helper to instantiate a RopeTieVisual from an assigned prefab or Resources/RopeTie fallback.
    /// </summary>
    public static GameObject SpawnAndBind(GameObject prefabOverride, Transform thief, Transform tree = null)
    {
        if (thief == null) return null;

        GameObject sourcePrefab = prefabOverride != null
            ? prefabOverride
            : Resources.Load<GameObject>("RopeTie");

        if (sourcePrefab != null)
        {
            GameObject instance = Instantiate(sourcePrefab, thief);
            instance.name = "RopeTieVisual";
            RopeTieVisual visual = instance.GetComponent<RopeTieVisual>();
            if (visual == null) visual = instance.AddComponent<RopeTieVisual>();
            visual.BindToTree(thief, tree);
            return instance;
        }

        return null;
    }
}
