using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using Unity.Scripting.LifecycleManagement;

namespace LanguageQuest.Client.Editor
{
    /// <summary>Keeps Build Settings in the agreed order: Boot first, then the gameplay scenes we generate.</summary>
    internal static class BuildSceneList
    {
        [NoAutoStaticsCleanup] public static readonly string[] Ordered = { BootSceneCreator.ScenePath, HomeTestSceneCreator.ScenePath };

        /// <summary>Adds <paramref name="scenePath"/> and re-orders known scenes; other scenes are kept after them.</summary>
        public static void Ensure(string scenePath)
        {
            var current = EditorBuildSettings.scenes
                .Where(s => !string.IsNullOrEmpty(s.path) && AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path) != null)
                .ToList();
            if (current.All(s => s.path != scenePath)) current.Add(new EditorBuildSettingsScene(scenePath, true));

            var ordered = new List<EditorBuildSettingsScene>();
            foreach (string path in Ordered)
            {
                var match = current.FirstOrDefault(s => s.path == path);
                if (match != null) ordered.Add(new EditorBuildSettingsScene(path, true));
            }
            ordered.AddRange(current.Where(s => !Ordered.Contains(s.path)));
            EditorBuildSettings.scenes = ordered.ToArray();
        }
    }
}
