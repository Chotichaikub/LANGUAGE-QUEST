using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace LanguageQuest.Client.Editor
{
    /// <summary>
    /// Phase 8B release: Language Quest → Build Windows (x64). Builds the scenes in Build Settings (Boot first) to
    /// &lt;repo&gt;/Builds/Windows/LanguageQuest.exe (git-ignored), windowed 1280×720, version from Player Settings.
    /// The player talks to the API at the URL in ApiClientSettings (HTTPS; development: https://localhost:7250).
    /// </summary>
    internal static class WindowsBuild
    {
        public const string Version = "2.0.0"; // MVP2
        public const string ExeName = "LanguageQuest.exe";

        public static string OutputFolder =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "Builds", "Windows"));

        [MenuItem("Language Quest/Build Windows (x64)", priority = 100)]
        public static void Build()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled && !string.IsNullOrEmpty(s.path)).Select(s => s.path).ToArray();
            if (scenes.Length == 0 || scenes[0] != BootSceneCreator.ScenePath)
            {
                EditorUtility.DisplayDialog("Build Windows", "Build Settings must start with the Boot scene. Run Language Quest → Create Boot Scene and Create Home Test Scene first.", "OK");
                return;
            }

            PlayerSettings.companyName = "Language Quest";
            PlayerSettings.productName = "Language Quest";
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            Directory.CreateDirectory(OutputFolder);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = Path.Combine(OutputFolder, ExeName),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });

            var summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log("[Language Quest] Windows build " + Version + " succeeded: " + summary.outputPath +
                          " (" + (summary.totalSize / (1024 * 1024)) + " MB, " + summary.totalTime.TotalSeconds.ToString("0") + " s)");
                EditorUtility.RevealInFinder(summary.outputPath);
            }
            else
            {
                Debug.LogError("[Language Quest] Windows build failed: " + summary.result + ", " + summary.totalErrors + " error(s). See the Console.");
            }
        }
    }
}
