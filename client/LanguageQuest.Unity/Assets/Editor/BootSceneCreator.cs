using System.IO;
using System.Linq;
using LanguageQuest.Client.Api;
using LanguageQuest.Client.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LanguageQuest.Client.Editor
{
    /// <summary>
    /// Menu: Language Quest > Create Boot Scene.
    /// Generates Assets/Scenes/Boot.unity (+ ApiClientSettings asset) and puts it first in Build Settings,
    /// so the scene is reproducible from source instead of hand-edited YAML.
    /// </summary>
    public static class BootSceneCreator
    {
        public const string ScenePath = "Assets/Scenes/Boot.unity";
        public const string SettingsPath = "Assets/ScriptableObjects/Config/ApiClientSettings.asset";

        [MenuItem("Language Quest/Create Boot Scene")]
        public static void CreateBootScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var settings = LoadOrCreateSettings();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var boot = new GameObject("Boot");
            var check = boot.AddComponent<BootHealthCheck>();

            var so = new SerializedObject(check);
            so.FindProperty("settings").objectReferenceValue = settings;
            so.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);

            var others = EditorBuildSettings.scenes.Where(s => s.path != ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(others).ToArray();

            AssetDatabase.SaveAssets();
            Debug.Log("[Language Quest] Created " + ScenePath + " and set it as the first scene in Build Settings.");
        }

        private static ApiClientSettings LoadOrCreateSettings()
        {
            var existing = AssetDatabase.LoadAssetAtPath<ApiClientSettings>(SettingsPath);
            if (existing != null) return existing;

            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            var created = ScriptableObject.CreateInstance<ApiClientSettings>();
            AssetDatabase.CreateAsset(created, SettingsPath);
            AssetDatabase.SaveAssets();
            return created;
        }
    }
}
