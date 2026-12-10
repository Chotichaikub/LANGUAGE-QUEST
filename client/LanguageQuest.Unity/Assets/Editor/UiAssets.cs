using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LanguageQuest.Client.Editor
{
    /// <summary>Shared UI Toolkit assets for generated scenes: PanelSettings + default theme + Thai font.</summary>
    internal static class UiAssets
    {
        public const string UiFolder = "Assets/UI";
        public const string ThemePath = UiFolder + "/LanguageQuestTheme.tss";
        public const string PanelSettingsPath = UiFolder + "/LanguageQuestPanelSettings.asset";
        public const string FontPath = "Assets/Art/Fonts/Sarabun-Regular.ttf";

        public static Font LoadFont()
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            if (font == null) Debug.LogWarning("[Language Quest] Thai font not found at " + FontPath + "; Thai text may not render.");
            return font;
        }

        public static PanelSettings GetOrCreatePanelSettings()
        {
            var existing = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (existing != null) return existing;

            EnsureFolder(UiFolder);
            if (!File.Exists(ThemePath))
            {
                // Same content as the theme Unity generates for new runtime UI: the built-in default theme.
                File.WriteAllText(ThemePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(ThemePath, ImportAssetOptions.ForceSynchronousImport);
            }

            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.match = 0.5f;
            AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            return AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
        }

        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        public static void SetReference(Object component, string field, Object value)
        {
            var so = new SerializedObject(component);
            var property = so.FindProperty(field);
            if (property == null)
            {
                Debug.LogError("[Language Quest] Field '" + field + "' not found on " + component.GetType().Name);
                return;
            }
            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
