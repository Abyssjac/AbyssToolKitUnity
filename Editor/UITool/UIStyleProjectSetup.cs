using System;
using System.Collections.Generic;
using AbyssToolKitUnity.Utility;
using UnityEditor;
using UnityEngine;

namespace JackyUIEssential.Editor
{
    /// <summary>
    /// Creates the project-owned folders and editor assets required by the UI
    /// style builder. Package assets are used only as immutable defaults.
    /// </summary>
    public static class UIStyleProjectSetup
    {
        private const string _menuPath = "AbyssTools/UIEssential/Setup Project UI Tool";
        private const string _projectRoot = "Assets/_CustomUI";
        private const string _settingsFolder = _projectRoot + "/_settings";
        private const string _uiAssetsFolder = _projectRoot + "/UIAssets";
        private const string _uiPrefabsFolder = _projectRoot + "/UIPrefabs";
        private const string _styleLibraryFolder = _projectRoot + "/UIStyleLibrarySO";
        private const string _settingsAssetPath = _settingsFolder + "/UIStyleToolSettings_main.asset";
        private const string _databaseAssetPath = _styleLibraryFolder + "/UIStyleDB_main.asset";
        private const string _styleLibraryScanFolder = "_CustomUI/UIStyleLibrarySO";

        private const string _highDefSchemaPath =
            "Packages/com.abyss.packages/_Others/UITools/Setting/UIStyleAssemblySchema_HighDef.asset";

        private const string _gibiliArtComponentLibraryPath =
            "Packages/com.abyss.packages/_Others/UITools/StyleDefinitions/GibiliArt/CustomUIComponentLibrary_GibiliArt.asset";

        [MenuItem(_menuPath, false, 30)]
        private static void SetupProjectUITool()
        {
            if (!TryGetPackageDefaults(
                    out UIStyleAssemblySchema highDefSchema,
                    out CustomUIComponentLibrary gibiliArtComponentLibrary))
            {
                return;
            }

            var report = new List<string>();
            DefaultAsset settingsFolder = EnsureFolder(_settingsFolder, report);
            EnsureFolder(_uiAssetsFolder, report);
            DefaultAsset prefabOutputFolder = EnsureFolder(_uiPrefabsFolder, report);
            DefaultAsset styleLibraryFolder = EnsureFolder(_styleLibraryFolder, report);
            if (settingsFolder == null || prefabOutputFolder == null || styleLibraryFolder == null)
            {
                Debug.LogError($"[{nameof(UIStyleProjectSetup)}] Could not create the required _CustomUI folders.");
                return;
            }

            UIStyleToolSettings settings = GetOrCreateAsset<UIStyleToolSettings>(
                _settingsAssetPath,
                "UIStyleToolSettings_main",
                report);
            UIStyleDatabase database = GetOrCreateAsset<UIStyleDatabase>(
                _databaseAssetPath,
                "UIStyleDB_main",
                report);

            bool settingsUpdated = settings.EditorEnsureDefaults(
                highDefSchema,
                gibiliArtComponentLibrary,
                prefabOutputFolder,
                styleLibraryFolder,
                styleLibraryFolder,
                prefabOutputFolder);

            bool databaseUpdated = database.EditorEnsureScanFolder(_styleLibraryScanFolder);
            if (settingsUpdated)
            {
                report.Add("Completed missing UIStyleToolSettings_main defaults.");
            }

            if (databaseUpdated)
            {
                report.Add("Configured the missing UIStyleDB_main scan folder.");
            }

            AssetDatabase.SaveAssets();
            Selection.activeObject = settings;
            EditorGUIUtility.PingObject(settings);

            string details = report.Count > 0
                ? string.Join("\n", report)
                : "Existing _CustomUI setup was already complete.";
            Debug.Log($"[{nameof(UIStyleProjectSetup)}] Project UI setup complete.\n{details}", settings);
        }

        private static bool TryGetPackageDefaults(
            out UIStyleAssemblySchema highDefSchema,
            out CustomUIComponentLibrary gibiliArtComponentLibrary)
        {
            highDefSchema = AssetDatabase.LoadAssetAtPath<UIStyleAssemblySchema>(_highDefSchemaPath);
            gibiliArtComponentLibrary = AssetDatabase.LoadAssetAtPath<CustomUIComponentLibrary>(
                _gibiliArtComponentLibraryPath);

            if (highDefSchema != null && gibiliArtComponentLibrary != null)
            {
                return true;
            }

            var missingAssets = new List<string>();
            if (highDefSchema == null)
            {
                missingAssets.Add(_highDefSchemaPath);
            }

            if (gibiliArtComponentLibrary == null)
            {
                missingAssets.Add(_gibiliArtComponentLibraryPath);
            }

            string message = "Package defaults could not be resolved:\n" + string.Join("\n", missingAssets);
            Debug.LogError($"[{nameof(UIStyleProjectSetup)}] {message}");
            EditorUtility.DisplayDialog("UI Tool Setup", message, "OK");
            return false;
        }

        private static DefaultAsset EnsureFolder(string assetPath, ICollection<string> report)
        {
            if (string.IsNullOrWhiteSpace(assetPath)
                || (!string.Equals(assetPath, "Assets", StringComparison.Ordinal)
                    && !assetPath.StartsWith("Assets/", StringComparison.Ordinal)))
            {
                return null;
            }

            string[] segments = assetPath.Split('/');
            string currentPath = "Assets";
            for (int index = 1; index < segments.Length; index++)
            {
                string nextPath = currentPath + "/" + segments[index];
                if (!AssetDatabase.IsValidFolder(nextPath))
                {
                    AssetDatabase.CreateFolder(currentPath, segments[index]);
                    report.Add("Created folder: " + nextPath);
                }

                currentPath = nextPath;
            }

            return AssetDatabase.LoadAssetAtPath<DefaultAsset>(assetPath);
        }

        private static T GetOrCreateAsset<T>(string assetPath, string assetName, ICollection<string> report)
            where T : ScriptableObject
        {
            T existingAsset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (existingAsset != null)
            {
                return existingAsset;
            }

            T createdAsset = ScriptableObject.CreateInstance<T>();
            createdAsset.name = assetName;
            AssetDatabase.CreateAsset(createdAsset, assetPath);
            report.Add("Created asset: " + assetPath);
            return createdAsset;
        }
    }
}
