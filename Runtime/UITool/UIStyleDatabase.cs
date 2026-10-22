#if UNITY_EDITOR
using System;
using UnityEditor;
#endif
using JackyUtility;
using UnityEngine;

namespace JackyUIEssential
{
    /// <summary>
    /// Database of complete UI style pairings. Its main asset must be
    /// registered once with PropertyDatabaseManager so editor Property links
    /// and style tools can resolve their selected Key_UIStylePP values.
    /// </summary>
    [CreateAssetMenu(fileName = "UIStyleDB_", menuName = "AllPropertyDatabases/UIStyleDatabase")]
    public class UIStyleDatabase : EnumStringKeyedDatabase<UIStyleProperty, Key_UIStylePP>
    {
#if UNITY_EDITOR
        [ContextMenu("Collect Entries From Folder")]
        private void CollectEntriesFromFolder()
        {
            EditorCollectEntriesFromFolder();
        }

        /// <summary>
        /// Retains a valid project-specific scan folder, otherwise assigns the supplied
        /// Assets-relative default. The resulting folder is always recollected so the
        /// database immediately reflects the current UI Style Property assets.
        /// </summary>
        public bool EditorEnsureScanFolder(string defaultAssetsRelativeFolder)
        {
            SerializedObject serializedDatabase = new SerializedObject(this);
            SerializedProperty scanFolderProperty = serializedDatabase.FindProperty("scanFolder");
            if (scanFolderProperty == null)
            {
                Debug.LogError($"[{nameof(UIStyleDatabase)}] Could not find the inherited scanFolder property.", this);
                return false;
            }

            bool changed = false;
            if (!IsValidScanFolder(scanFolderProperty.stringValue)
                && TryNormalizeScanFolder(defaultAssetsRelativeFolder, out string normalizedDefaultFolder))
            {
                scanFolderProperty.stringValue = normalizedDefaultFolder;
                serializedDatabase.ApplyModifiedPropertiesWithoutUndo();
                changed = true;
            }

            EditorCollectEntriesFromFolder();
            return changed;
        }

        /// <summary>
        /// Exposes the existing protected collection implementation to editor setup
        /// tools without changing the general PropertyDatabase base API.
        /// </summary>
        public void EditorCollectEntriesFromFolder()
        {
            base.EditorCollectFromFolder();
        }

        private static bool IsValidScanFolder(string scanFolder)
        {
            return TryNormalizeScanFolder(scanFolder, out _);
        }

        private static bool TryNormalizeScanFolder(string value, out string normalizedFolder)
        {
            normalizedFolder = string.Empty;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            string normalizedValue = value.Replace("\\", "/").Trim().Trim('/');
            if (normalizedValue.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                normalizedValue = normalizedValue.Substring("Assets/".Length);
            }

            if (string.IsNullOrWhiteSpace(normalizedValue))
            {
                return false;
            }

            string assetPath = "Assets/" + normalizedValue;
            if (!AssetDatabase.IsValidFolder(assetPath))
            {
                return false;
            }

            normalizedFolder = normalizedValue;
            return true;
        }
#endif
    }
}
