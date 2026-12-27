#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Independent Editor-only batchmode build runner for QA Windows Standalone verification.
/// Does not modify any project scenes, prefabs, build settings, or runtime gameplay code.
/// </summary>
public static class QABuildRunner
{
    [MenuItem("QA/Build Windows Standalone QA")]
    public static void BuildWindowsQAFromMenu()
    {
        BuildWindowsQACore(exitOnComplete: false);
    }

    public static void BuildWindowsQA()
    {
        BuildWindowsQACore(exitOnComplete: true);
    }

    private static void BuildWindowsQACore(bool exitOnComplete)
    {
        string projectRoot = Directory.GetCurrentDirectory();
        string buildDir = Path.Combine(projectRoot, "QA_Report", "Build");
        Directory.CreateDirectory(buildDir);

        string exePath = Path.Combine(buildDir, "WhoStoleTheMango_QA.exe");
        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
            .Select(s => s.path)
            .ToArray();

        Debug.Log($"[QABuildRunner] Starting Windows64 build -> {exePath}");
        Debug.Log($"[QABuildRunner] Scenes ({scenes.Length}): {string.Join(", ", scenes)}");

        if (scenes.Length == 0)
        {
            Debug.LogError("[QABuildRunner] No enabled scenes found in EditorBuildSettings.");
            if (exitOnComplete) EditorApplication.Exit(1);
            return;
        }

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        Debug.Log(
            $"[QABuildRunner] BuildResult={summary.result} | Errors={summary.totalErrors} | " +
            $"Warnings={summary.totalWarnings} | Size={summary.totalSize} bytes | Time={summary.totalTime}");

        if (summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"[QABuildRunner] Build FAILED: {summary.result}");
            if (exitOnComplete) EditorApplication.Exit(1);
            return;
        }

        if (exitOnComplete) EditorApplication.Exit(0);
    }
}
#endif
