using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using MangoHeist.Networking;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace MangoHeist.EditorTools
{
    /// <summary>
    /// Bang tien ich 1-click de test che do choi Online (Photon Fusion) bang ca
    /// Unity 6 Multiplayer Play Mode (MPPM) lan ban Build cua so (.exe) nhe may.
    /// </summary>
    public sealed class OnlineTestHelperWindow : EditorWindow
    {
        private const string MenuScenePath = "Assets/Scenes/phan MInh/MenuScene.unity";
        private const string LobbyScenePath = "Assets/Scenes/phan MInh/LobbyScene.unity";
        private const string GameScenePath = "Assets/Scenes/phan MInh/GameScene.unity";
        private const string LoginScenePath = "Assets/Scenes/phan MInh/LoginScene.unity";
        private const string BuildRelativeFolder = "Builds/OnlineTest";
        private const string BuildExeName = "WhoStoleTheMango.exe";

        private Vector2 _scrollPos;
        private int _windowWidth = 1280;
        private int _windowHeight = 720;
        private bool _developmentBuild = true;

        [MenuItem("Tools/Online Test/Bang Test Nhanh Online %#o")]
        public static void ShowWindow()
        {
            var win = GetWindow<OnlineTestHelperWindow>("Test Online");
            win.minSize = new Vector2(400f, 520f);
            win.Show();
        }

        private void OnGUI()
        {
            _scrollPos = EditorGUILayout.BeginScrollView(_scrollPos);

            DrawHeader();
            EditorGUILayout.Space(6);
            DrawReadinessChecklist();
            EditorGUILayout.Space(8);
            DrawMppmSection();
            EditorGUILayout.Space(8);
            DrawQuickExeSection();
            EditorGUILayout.Space(8);
            DrawUiShortcutSection();

            EditorGUILayout.EndScrollView();
        }

        private static void DrawHeader()
        {
            var titleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 15,
                alignment = TextAnchor.MiddleCenter
            };
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("TEST NHANH CHE DO CHOI ONLINE", titleStyle);
            EditorGUILayout.LabelField(
                $"Che do phong hien tai: {PhotonLobbyManager.RequiredPlayers} nguoi " +
                $"({PhotonLobbyManager.RequiredOwners} Chu Vuon + {PhotonLobbyManager.RequiredThieves} Trom)",
                EditorStyles.centeredGreyMiniLabel);
        }

        private static void DrawReadinessChecklist()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Trang thai san sang", EditorStyles.boldLabel);

                bool hasMenu = IsSceneEnabledInBuild(MenuScenePath);
                bool hasLobby = IsSceneEnabledInBuild(LobbyScenePath);
                bool hasGame = IsSceneEnabledInBuild(GameScenePath);
                bool hasLogin = IsSceneEnabledInBuild(LoginScenePath);
                bool allScenesReady = hasMenu && hasLobby && hasGame && hasLogin;
                bool runInBg = PlayerSettings.runInBackground;

                DrawCheckLine("Build Settings (Menu / Lobby / Game / Login)", allScenesReady);
                DrawCheckLine("Run In Background (khong rot mang khi doi cua so)", runInBg);
                DrawCheckLine("Unity 6 Multiplayer Play Mode (Play Mode Scenarios)", IsPlayModeScenariosAvailable());

                if (!allScenesReady || !runInBg)
                {
                    EditorGUILayout.Space(4);
                    if (GUILayout.Button("Tu dong sua Build Settings & Run In Background", GUILayout.Height(26)))
                    {
                        EnsureOnlineBuildSettings();
                        PlayerSettings.runInBackground = true;
                        Debug.Log("[OnlineTest] Da cap nhat Build Settings & bat Run In Background.");
                    }
                }
            }
        }

        private static void DrawCheckLine(string label, bool ok)
        {
            Color prev = GUI.color;
            GUI.color = ok ? new Color(0.55f, 0.95f, 0.55f) : new Color(1f, 0.55f, 0.45f);
            EditorGUILayout.LabelField((ok ? "[OK] " : "[CHUA XONG] ") + label, EditorStyles.miniBoldLabel);
            GUI.color = prev;
        }

        private static void DrawMppmSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Cach 1: Multiplayer Play Mode (Khong can Build lai)", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox(
                    "Phu hop nhat khi vua sua UI vua test ngay:\n" +
                    "1) Bam 'Mo MenuScene' ben duoi.\n" +
                    "2) Bam 'Mo Play Mode Scenarios' -> bam '+' tao Scenario (1 lan duy nhat), " +
                    $"them {Mathf.Max(1, PhotonLobbyManager.RequiredPlayers - 1)} Additional Editor Instances.\n" +
                    "3) Bam Play -> cac cua so tu bat! (Chuyen cua so: Ctrl+F9 / F10 / F11).\n" +
                    "4) Cua so 1 bam Tao Phong (VD ma: 1234) -> cac cua so kia Vao Phong nhap 1234 -> Chon phe -> Start!",
                    MessageType.Info);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("1. Mo MenuScene", GUILayout.Height(30)))
                    {
                        OpenSceneSafe(MenuScenePath);
                    }

                    if (GUILayout.Button("2. Mo Multiplayer Play Mode (Bat/Tat Player 2 & 3)", GUILayout.Height(30)))
                    {
                        OpenMultiplayerPlayModeWindow();
                    }
                }

                EditorGUILayout.Space(4);
                if (GUILayout.Button("3. Dong bo Fusion Config (Fix loi NetworkProjectConfigAsset o Player 2/3)", GUILayout.Height(26)))
                {
                    SyncAllFusionMppmDependencies(forceReimport: true);
                }
            }
        }

        private void DrawQuickExeSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Cach 2: Ban Build Cua So (.exe) — Nhe RAM & Quay Demo", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox(
                    "Rat nhe RAM tren may 16GB (chay 1 Editor + 2 cua so .exe muot hon 3 Editor cung luc), " +
                    "va co the gui file .exe cho ban cung nhom nhap chung ma phong de choi Online qua mang that!",
                    MessageType.None);

                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Kich thuoc cua so:", GUILayout.Width(115));
                    _windowWidth = EditorGUILayout.IntField(_windowWidth, GUILayout.Width(60));
                    EditorGUILayout.LabelField("x", GUILayout.Width(14));
                    _windowHeight = EditorGUILayout.IntField(_windowHeight, GUILayout.Width(60));
                    GUILayout.FlexibleSpace();
                    _developmentBuild = EditorGUILayout.ToggleLeft("Dev Build", _developmentBuild, GUILayout.Width(82));
                }

                string exePath = GetBuildExeFullPath();
                bool exeExists = File.Exists(exePath);
                if (exeExists)
                {
                    DateTime lastWrite = File.GetLastWriteTime(exePath);
                    EditorGUILayout.LabelField($"Ban build gan nhat: {lastWrite:HH:mm:ss dd/MM/yyyy}", EditorStyles.miniLabel);
                }
                else
                {
                    EditorGUILayout.LabelField("Chua co ban build (thu muc Builds/OnlineTest/ da duoc .gitignore).", EditorStyles.miniLabel);
                }

                EditorGUILayout.Space(4);
                GUI.backgroundColor = new Color(0.45f, 0.85f, 0.55f);
                if (GUILayout.Button("Build Nhanh Windows Cua So (.exe)", GUILayout.Height(32)))
                {
                    BuildQuickWindowedExe();
                }
                GUI.backgroundColor = Color.white;

                EditorGUILayout.Space(4);
                using (new EditorGUI.DisabledScope(!exeExists))
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Mo 1 cua so .exe", GUILayout.Height(28)))
                    {
                        LaunchExeInstances(1);
                    }

                    int neededExtra = Mathf.Max(1, PhotonLobbyManager.RequiredPlayers - 1);
                    if (GUILayout.Button($"Mo {neededExtra} cua so .exe", GUILayout.Height(28)))
                    {
                        LaunchExeInstances(neededExtra);
                    }

                    if (GUILayout.Button("Mo thu muc", GUILayout.Height(28), GUILayout.Width(90)))
                    {
                        EditorUtility.RevealInFinder(exePath);
                    }
                }
            }
        }

        private static void DrawUiShortcutSection()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField("Chi muon xem nhanh UI Win/Lose & The (khong can ghep phong)", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Mo GameScene", GUILayout.Height(26)))
                    {
                        OpenSceneSafe(GameScenePath);
                    }

                    if (GUILayout.Button("Mo Test Nhanh Win/Lose (Ctrl+Shift+W)", GUILayout.Height(26)))
                    {
                        EditorApplication.ExecuteMenuItem("Tools/UI Preview/Test Nhanh Win - Lose & Popup");
                    }
                }
            }
        }

        private static bool IsSceneEnabledInBuild(string assetPath)
        {
            return EditorBuildSettings.scenes.Any(
                s => s.enabled && string.Equals(s.path, assetPath, StringComparison.OrdinalIgnoreCase));
        }

        private static void EnsureOnlineBuildSettings()
        {
            var required = new[] { MenuScenePath, LobbyScenePath, GameScenePath, LoginScenePath };
            var result = new List<EditorBuildSettingsScene>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string path in required)
            {
                if (File.Exists(path) && seen.Add(path))
                    result.Add(new EditorBuildSettingsScene(path, true));
            }

            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (!string.IsNullOrEmpty(existing.path) && seen.Add(existing.path))
                    result.Add(existing);
            }

            EditorBuildSettings.scenes = result.ToArray();
        }

        private static void OpenSceneSafe(string scenePath)
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Dang o Play Mode", "Hay tat Play Mode truoc khi chuyen Scene.", "OK");
                return;
            }

            if (!File.Exists(scenePath))
            {
                EditorUtility.DisplayDialog("Khong tim thay Scene", $"Khong tim thay file:\n{scenePath}", "OK");
                return;
            }

            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            }
        }

        private static bool IsPlayModeScenariosAvailable()
        {
            return Type.GetType("Unity.PlayMode.Editor.PlayModeScenariosWindow, UnityEditor.PlayModeModule") != null ||
                   Type.GetType("Unity.Multiplayer.PlayMode.Editor.MultiplayerWindow, UnityEditor.MultiplayerModule") != null;
        }

        private static void OpenMultiplayerPlayModeWindow()
        {
            if (EditorApplication.ExecuteMenuItem("Window/Multiplayer/Multiplayer Play Mode"))
                return;

            Type mppmWin = Type.GetType("Unity.Multiplayer.PlayMode.Editor.MultiplayerWindow, UnityEditor.MultiplayerModule") ??
                           Type.GetType("Unity.Multiplayer.Playmode.Editor.VirtualPlayersWindow, Unity.Multiplayer.Playmode.Editor");
            if (mppmWin != null)
            {
                GetWindow(mppmWin).Show();
                return;
            }

            OpenPlayModeScenariosWindow();
        }

        private static void OpenPlayModeScenariosWindow()
        {
            Type scenariosWin = Type.GetType("Unity.PlayMode.Editor.PlayModeScenariosWindow, UnityEditor.PlayModeModule");
            if (scenariosWin != null)
            {
                MethodInfo showMethod = scenariosWin.GetMethod(
                    "ShowWindow",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (showMethod != null && showMethod.GetParameters().Length == 0)
                {
                    showMethod.Invoke(null, null);
                    return;
                }

                GetWindow(scenariosWin).Show();
                return;
            }

            Type mppmWin = Type.GetType("Unity.Multiplayer.PlayMode.Editor.MultiplayerWindow, UnityEditor.MultiplayerModule");
            if (mppmWin != null)
            {
                GetWindow(mppmWin).Show();
                return;
            }

            EditorUtility.DisplayDialog(
                "Khong mo duoc Play Mode Scenarios",
                "Hay mo thu cong tai menu Window > Multiplayer hoac dropdown ben canh nut Play.",
                "OK");
        }

        private static string GetBuildExeFullPath()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return Path.Combine(projectRoot, BuildRelativeFolder, BuildExeName);
        }

        private void BuildQuickWindowedExe()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Dang o Play Mode", "Hay tat Play Mode truoc khi Build.", "OK");
                return;
            }

            EnsureOnlineBuildSettings();
            PlayerSettings.runInBackground = true;

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled && File.Exists(s.path))
                .Select(s => s.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                EditorUtility.DisplayDialog("Loi Build", "Khong co scene nao duoc bat trong Build Settings.", "OK");
                return;
            }

            string exePath = GetBuildExeFullPath();
            string buildDir = Path.GetDirectoryName(exePath);
            if (!string.IsNullOrEmpty(buildDir))
                Directory.CreateDirectory(buildDir);

            // Tam thoi set Windowed cho ban test, sau khi build xong giu nguyen cai dat cu neu can
            FullScreenMode prevMode = PlayerSettings.fullScreenMode;
            int prevWidth = PlayerSettings.defaultScreenWidth;
            int prevHeight = PlayerSettings.defaultScreenHeight;
            bool prevResizable = PlayerSettings.resizableWindow;

            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = Mathf.Clamp(_windowWidth, 640, 1920);
            PlayerSettings.defaultScreenHeight = Mathf.Clamp(_windowHeight, 480, 1080);
            PlayerSettings.resizableWindow = true;

            try
            {
                var options = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = exePath,
                    target = BuildTarget.StandaloneWindows64,
                    options = _developmentBuild ? BuildOptions.Development : BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result == BuildResult.Succeeded)
                {
                    Debug.Log($"[OnlineTest] Build thanh cong ({report.summary.totalTime.TotalSeconds:F1}s): {exePath}");
                    EditorUtility.DisplayDialog(
                        "Build thanh cong!",
                        $"Da tao ban test cua so tai:\n{exePath}\n\n" +
                        "Gio ban co the bam 'Mo 1 / 2 cua so .exe' va bam Play trong Unity Editor de test Online!",
                        "Tuyet voi");
                }
                else
                {
                    Debug.LogError($"[OnlineTest] Build that bai: {report.summary.result} (Errors: {report.summary.totalErrors})");
                }
            }
            finally
            {
                PlayerSettings.fullScreenMode = prevMode;
                PlayerSettings.defaultScreenWidth = prevWidth;
                PlayerSettings.defaultScreenHeight = prevHeight;
                PlayerSettings.resizableWindow = prevResizable;
            }
        }

        private void LaunchExeInstances(int count)
        {
            string exePath = GetBuildExeFullPath();
            if (!File.Exists(exePath))
            {
                EditorUtility.DisplayDialog("Chua co file .exe", "Hay bam 'Build Nhanh Windows Cua So (.exe)' truoc.", "OK");
                return;
            }

            int w = Mathf.Clamp(_windowWidth, 640, 1920);
            int h = Mathf.Clamp(_windowHeight, 480, 1080);
            string args = $"-screen-fullscreen 0 -screen-width {w} -screen-height {h}";

            for (int i = 0; i < count; i++)
            {
                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = args,
                    WorkingDirectory = Path.GetDirectoryName(exePath) ?? string.Empty,
                    UseShellExecute = true
                };
                Process.Start(psi);
            }
        }

        [InitializeOnLoadMethod]
        private static void EnsureFusionMppmDependenciesOnReload()
        {
            // Only broadcast from Main Editor (never from Read-Only Virtual Players)
            if (Application.dataPath.IndexOf("/Library/VP/mppm", StringComparison.OrdinalIgnoreCase) >= 0)
                return;

            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;

                string folder = "Temp/FusionMppm";
                bool missingDeps = !Directory.Exists(folder) ||
                                   !File.Exists(Path.Combine(folder, "Dependency_Fusion.ScriptOrderDependency.json")) ||
                                   !File.Exists(Path.Combine(folder, "Dependency_Fusion.PrefabsDependency.json"));
                if (missingDeps)
                    SyncAllFusionMppmDependencies(forceReimport: false);
            };
        }

        public static void SyncAllFusionMppmDependencies(bool forceReimport)
        {
            if (Application.dataPath.IndexOf("/Library/VP/mppm", StringComparison.OrdinalIgnoreCase) >= 0)
                return;

            int refreshedCount = 0;
            Type impType = Type.GetType("Fusion.Editor.NetworkProjectConfigImporter, Fusion.Unity.Editor");
            if (impType != null)
            {
                foreach (Type t in impType.Assembly.GetTypes())
                {
                    FieldInfo[] fields = t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                    foreach (FieldInfo f in fields)
                    {
                        if (f.FieldType.Name != "FusionCustomDependency")
                            continue;

                        object dep = f.GetValue(null);
                        if (dep == null)
                            continue;

                        MethodInfo refreshMethod = dep.GetType().GetMethod("Refresh", BindingFlags.Public | BindingFlags.Instance);
                        if (refreshMethod != null)
                        {
                            refreshMethod.Invoke(dep, new object[] { true });
                            refreshedCount++;
                        }
                    }
                }
            }

            if (forceReimport)
            {
                const string fusionCfgPath = "Assets/Photon/Fusion/Resources/NetworkProjectConfig.fusion";
                AssetDatabase.ImportAsset(fusionCfgPath, ImportAssetOptions.ForceUpdate);
                AssetDatabase.SaveAssets();
            }

            AssetDatabase.Refresh();
            Debug.Log($"[OnlineTest] Da dong bo {refreshedCount} Fusion MPPM custom dependencies sang Virtual Players (Temp/FusionMppm).");
        }
    }
}
