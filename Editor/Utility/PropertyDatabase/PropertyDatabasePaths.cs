using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace JackyUtility
{
    [CustomPropertyDrawer(typeof(PropertyScanFolderAttribute))]
    internal sealed class PropertyScanFolderDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight * 2 + 4;
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            position.height = EditorGUIUtility.singleLineHeight;
            bool mixed = EditorGUI.showMixedValue;
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            string value = EditorGUI.TextField(position, label, property.stringValue);
            if (EditorGUI.EndChangeCheck()) property.stringValue = value;
            EditorGUI.showMixedValue = mixed;
            position.y += EditorGUIUtility.singleLineHeight + 3;
            string effective = property.hasMultipleDifferentValues ? "Multiple scan folders" :
                PropertyDatabaseAssetPaths.NormalizeScanFolder(property.stringValue, property.serializedObject.targetObject as ScriptableObject);
            EditorGUI.LabelField(position, new GUIContent("Effective: " + effective, effective), EditorStyles.miniLabel);
            EditorGUI.EndProperty();
        }
    }

    internal static class PropertyDatabasePaths
    {
        public static string AssetsOutput(string value)
        {
            string path = (value ?? "").Trim().Replace('\\', '/').TrimEnd('/');
            if (path != "Assets" && !path.StartsWith("Assets/", StringComparison.Ordinal))
                throw new ArgumentException("Use a project asset path beginning with Assets/.");
            string full = Path.GetFullPath(path), assets = Path.GetFullPath(Application.dataPath);
            if (full != assets && !full.StartsWith(assets + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Output must stay inside Assets.");
            // FileUtil.GetProjectRelativePath returns empty for output directories that do not exist yet.
            return ("Assets" + full.Substring(assets.Length)).Replace('\\', '/');
        }

        public static string FolderField(string label, string value)
        {
            EditorGUILayout.BeginHorizontal();
            value = EditorGUILayout.TextField(label, value);
            if (GUILayout.Button("Browse", GUILayout.Width(65)))
            {
                string selected = EditorUtility.OpenFolderPanel(label, Application.dataPath, "");
                if (!string.IsNullOrEmpty(selected))
                {
                    string full = Path.GetFullPath(selected).Replace('\\', '/').TrimEnd('/');
                    string assets = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');
                    if (string.Equals(full, assets, StringComparison.OrdinalIgnoreCase) || full.StartsWith(assets + "/", StringComparison.OrdinalIgnoreCase))
                        value = "Assets" + full.Substring(assets.Length);
                    else EditorUtility.DisplayDialog("Invalid folder", "Choose a folder inside this project's Assets directory.", "OK");
                }
            }
            EditorGUILayout.EndHorizontal();
            return value;
        }
    }
}
