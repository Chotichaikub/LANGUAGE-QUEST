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

            // Create the scene FIRST: NewScene(Single) unloads unused assets, which can leave a
            // settings reference loaded before it stale (the field then saves as None).
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            LoadOrCreateSettings();
            var settings = AssetDatabase.LoadAssetAtPath<ApiClientSettings>(SettingsPath);
            if (settings == null)
            {
                Debug.LogError("[Language Quest] Could not load " + SettingsPath + ". Boot scene not created.");
                return;
            }

            var boot = new GameObject("Boot");
            var check = boot.AddComponent<BootHealthCheck>();

            var so = new SerializedObject(check);
            so.FindProperty("settings").objectReferenceValue = settings;
            so.ApplyModifiedPropertiesWithoutUndo();

            if (new SerializedObject(check).FindProperty("settings").objectReferenceValue == null)
            {
                Debug.LogError("[Language Quest] ApiClientSettings was not assigned to Boot. Drag "
                               + SettingsPath + " onto the Boot object's Settings field and save the scene.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);

            var others = EditorBuildSettings.scenes.Where(s => s.path != ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(others).ToArray();

            AssetDatabase.SaveAssets();
            Debug.Log("[Language Quest] Created " + ScenePath + " and set it as the first scene in Build Settings.");
        }

        private static void LoadOrCreateSettings()
        {
            if (AssetDatabase.LoadAssetAtPath<ApiClientSettings>(SettingsPath) != null) return;

            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            var created = ScriptableObject.CreateInstance<ApiClientSettings>();
            AssetDatabase.CreateAsset(created, SettingsPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(SettingsPath, ImportAssetOptions.ForceSynchronousImport);
        }
    }
}
