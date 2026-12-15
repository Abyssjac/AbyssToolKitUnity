using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace JackyUtility
{
    public partial class PropertySOManagerWindow
    {
        [SerializeField] private string _family = "New";
        [SerializeField] private string _scriptOutput = "Assets/NewToolKit/Scripts";
        [SerializeField] private string _assetOutput = "Assets/NewToolKit/Data";
        [SerializeField] private string _defaultKey = "new.default";

        private void DrawGenerator()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Generate Database", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(DatabaseGenerationService.HasPending))
            {
                string next = EditorGUILayout.TextField("Family", _family);
                if (next != _family && _defaultKey == _family.ToLowerInvariant() + ".default")
                    _defaultKey = next.ToLowerInvariant() + ".default";
                _family = next;
                _scriptOutput = PropertyDatabasePaths.FolderField("Script Output Folder", _scriptOutput);
                _assetOutput = PropertyDatabasePaths.FolderField("SO Output Folder", _assetOutput);
                _defaultKey = EditorGUILayout.TextField("Default StringKey", _defaultKey);
                EditorGUILayout.HelpBox("Creates two scripts, then waits for successful compilation before creating a database and its registered default Property. Blank database Scan Folder uses its own asset directory.", MessageType.Info);
                EditorGUILayout.LabelField(_family + "Property.cs / " + _family + "Database.cs\n" + _family + "Database.asset / SO_" + _family + "_Default.asset", EditorStyles.wordWrappedLabel);
                if (GUILayout.Button("Generate Database + Default Property"))
                {
                    try { DatabaseGenerationService.BeginGeneration(_family, _scriptOutput, _assetOutput, _defaultKey); GUIUtility.ExitGUI(); }
                    catch (ExitGUIException) { throw; }
                    catch (Exception error) { EditorUtility.DisplayDialog("Cannot Generate", error.Message, "OK"); }
                }
            }
            if (!DatabaseGenerationService.HasPending) return;
            EditorGUILayout.HelpBox(DatabaseGenerationService.Status, MessageType.Info);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Retry After Compilation")) DatabaseGenerationService.CompletePending();
            if (GUILayout.Button("Cancel Pending Creation")) DatabaseGenerationService.Cancel();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField("Cancel keeps scripts and any assets already created.", EditorStyles.wordWrappedMiniLabel);
            Repaint();
        }
    }

    // Compatibility for callers of the former standalone window; there is only one menu/window now.
    public sealed class DatabaseGeneratorWindow : EditorWindow
    {
        public static void ShowWindow() => PropertySOManagerWindow.ShowGenerator();
        private void OnEnable() => EditorApplication.delayCall += Redirect;
        private void OnDisable() => EditorApplication.delayCall -= Redirect;
        private void Redirect() { if (this == null) return; ShowWindow(); Close(); }
    }

    public partial class PropertySOManagerWindow
    {
        internal static void ShowGenerator()
        {
            var window = GetWindow<PropertySOManagerWindow>("Property SO Manager");
            window._tab = 1; window.Show();
        }
    }

    [InitializeOnLoad]
    internal static class DatabaseGenerationService
    {
        private const string PendingKey = "Abyss.PropertyDatabase.Generation.v1";
        [Serializable] private sealed class Job
        {
            public string family, propertyScript, databaseScript, propertyAsset, databaseAsset, key;
            public string databaseGuid = "", propertyGuid = "", status = "Waiting for script compilation.";
        }
        public static bool HasPending => !string.IsNullOrEmpty(SessionState.GetString(PendingKey, ""));
        private static Job Read() => JsonUtility.FromJson<Job>(SessionState.GetString(PendingKey, "{}"));
        private static void Store(Job job) => SessionState.SetString(PendingKey, JsonUtility.ToJson(job));
        public static string Status => HasPending ? Read().status : "";

        static DatabaseGenerationService()
        {
            QueueCompletion();
            CompilationPipeline.compilationFinished += _ => QueueCompletion();
        }

        private static void QueueCompletion()
        {
            EditorApplication.update -= CompleteWhenReady;
            EditorApplication.update += CompleteWhenReady;
        }
        private static void CompleteWhenReady()
        {
            if (HasPending && (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)) return;
            EditorApplication.update -= CompleteWhenReady;
            CompletePending();
        }

        public static void BeginGeneration(string family, string scripts, string assets, string key)
        {
            if (HasPending) throw new InvalidOperationException("Finish or cancel the pending generation first.");
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Generate in Edit Mode after compilation finishes.");
            if (!Regex.IsMatch(family ?? "", @"^[A-Za-z_][A-Za-z0-9_]*$")) throw new ArgumentException("Use a valid C# family name.");
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Default StringKey is required.");
            scripts = PropertyDatabasePaths.AssetsOutput(scripts); assets = PropertyDatabasePaths.AssetsOutput(assets);
            var job = new Job { family = family, propertyScript = scripts + "/" + family + "Property.cs",
                databaseScript = scripts + "/" + family + "Database.cs", propertyAsset = assets + "/SO_" + family + "_Default.asset",
                databaseAsset = assets + "/" + family + "Database.asset", key = key.Trim() };
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                if (assembly.GetType(family + "Property") != null || assembly.GetType(family + "Database") != null)
                    throw new ArgumentException("A generated type already exists. Choose another family name.");
            foreach (string path in new[] { job.propertyScript, job.databaseScript, job.propertyAsset, job.databaseAsset })
                if (File.Exists(path) || File.Exists(path + ".meta") || Directory.Exists(path))
                    throw new IOException("Output already exists; nothing was overwritten: " + path);
            Directory.CreateDirectory(scripts); Directory.CreateDirectory(assets);
            File.WriteAllText(job.propertyScript, "using UnityEngine;\nusing JackyUtility;\n[CreateAssetMenu(menuName = \"AllProperties/" + family + "Property\")]\npublic class " + family + "Property : PropertyEntry\n{\n}\n");
            File.WriteAllText(job.databaseScript, "using UnityEngine;\nusing JackyUtility;\n[CreateAssetMenu(menuName = \"AllPropertyDatabases/" + family + "Database\")]\npublic class " + family + "Database : PropertyDatabase<" + family + "Property>\n{\n}\n");
            Store(job); // SessionState survives the domain reload caused by the new scripts.
            AssetDatabase.Refresh();
            CompilationPipeline.RequestScriptCompilation();
            QueueCompletion();
        }

        public static void Cancel() => SessionState.EraseString(PendingKey);

        public static void CompletePending()
        {
            if (!HasPending || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            var job = Read();
            try
            {
                if (EditorUtility.scriptCompilationFailed) { job.status = "Compilation failed. Fix Console errors, then retry; no further assets were created."; Store(job); return; }
                var propertyType = AssetDatabase.LoadAssetAtPath<MonoScript>(job.propertyScript)?.GetClass();
                var databaseType = AssetDatabase.LoadAssetAtPath<MonoScript>(job.databaseScript)?.GetClass();
                if (propertyType == null || databaseType == null)
                { job.status = "Waiting for generated script types. Check Console if compilation has failed."; Store(job); return; }
                if (!typeof(PropertyEntry).IsAssignableFrom(propertyType) || propertyType.IsAbstract ||
                    !typeof(DatabaseBase).IsAssignableFrom(databaseType) ||
                    !typeof(PropertyDatabase<>).MakeGenericType(propertyType).IsAssignableFrom(databaseType) || databaseType.IsAbstract)
                    throw new InvalidOperationException("Generated script types do not match the requested Property/Database pair.");
                var database = LoadOwned(job.databaseAsset, job.databaseGuid);
                if (database == null)
                {
                    database = ScriptableObject.CreateInstance(databaseType);
                    AssetDatabase.CreateAsset(database, job.databaseAsset);
                    job.databaseGuid = AssetDatabase.AssetPathToGUID(job.databaseAsset); Store(job);
                }
                if (database.GetType() != databaseType) throw new InvalidOperationException("Database type changed during generation.");
                var property = LoadOwned(job.propertyAsset, job.propertyGuid) as PropertyEntry;
                if (property == null)
                {
                    property = PropertyIdentityEditorService.Create(propertyType, job.propertyAsset, job.key, database);
                    job.propertyGuid = AssetDatabase.AssetPathToGUID(job.propertyAsset); Store(job);
                }
                if (property.GetType() != propertyType) throw new InvalidOperationException("Property type changed during generation.");
                if (!PropertyDatabaseEntryEditorService.Contains(database, property) &&
                    !PropertyDatabaseEntryEditorService.TryAdd(database, property, out string error)) throw new InvalidOperationException(error);
                AssetDatabase.SaveAssetIfDirty(database);
                Cancel();
                Selection.activeObject = database;
                PropertySOManagerWindow.SelectGeneratedDatabase(database);
            }
            catch (Exception error)
            {
                job.status = "Generation paused: " + error.Message; Store(job);
                Debug.LogWarning("[Database Generator] " + job.status);
            }
        }

        private static ScriptableObject LoadOwned(string path, string guid)
        {
            if (string.IsNullOrEmpty(guid))
            {
                if (File.Exists(path) || File.Exists(path + ".meta")) throw new IOException("Output was created by something else: " + path);
                return null;
            }
            if (AssetDatabase.AssetPathToGUID(path) != guid) throw new IOException("Generated asset moved or was replaced: " + path);
            return AssetDatabase.LoadAssetAtPath<ScriptableObject>(path) ?? throw new IOException("Cannot load generated asset: " + path);
        }
    }
}
