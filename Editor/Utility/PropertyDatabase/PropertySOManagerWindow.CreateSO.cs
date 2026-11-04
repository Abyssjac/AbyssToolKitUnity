using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace JackyUtility
{
    public partial class PropertySOManagerWindow
    {
        private const string PendingCreationKey = "JackyUtility.PropertySOManager.PendingCreation";

        private static readonly HashSet<string> CSharpKeywords =
            new HashSet<string>(StringComparer.Ordinal)
            {
                "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
                "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
                "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
                "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
                "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
                "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
                "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true",
                "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual",
                "void", "volatile", "while"
            };

        [Serializable]
        private sealed class PendingCreationJob
        {
            public string databaseGuid;
            public string outputFolder;
            public bool addToCurrentDatabase;
            public string enumTypeName;
            public string entryTypeName;
            public string[] enumKeys;
            public int requestedNewKeyCount;
        }

        private sealed class CreationPreviewRow
        {
            public string EnumKey;
            public string AssetPath;
            public string StringKey;
            public string Status;
        }

        private sealed class CreationPlan
        {
            public PendingCreationJob Job;
            public readonly List<string> NewEnumKeys = new List<string>();
            public readonly List<CreationPreviewRow> Rows = new List<CreationPreviewRow>();
        }

        [SerializeField] private bool _foldCreateNewSO = true;
        [SerializeField] private string _enumBatchInput = string.Empty;
        [SerializeField] private bool _addCreatedToCurrentDatabase = true;
        [SerializeField] private Vector2 _creationPreviewScroll;

        private PropertyEnumSourceInfo _enumSource;
        private string _enumSourceError;
        private string _creationStatusMessage;

        internal static bool HasPendingCreation()
        {
            return !string.IsNullOrEmpty(SessionState.GetString(PendingCreationKey, string.Empty));
        }

        internal static void ResumePendingCreationFromBootstrap()
        {
            if (!HasPendingCreation())
                return;
            PropertySOManagerWindow window =
                Resources.FindObjectsOfTypeAll<PropertySOManagerWindow>().FirstOrDefault();
            if (window == null)
                window = GetWindow<PropertySOManagerWindow>("Property SO Manager");
            window.TryResumePendingCreation(false);
        }

        private void OnEnable()
        {
            EditorApplication.delayCall += RestoreWindowAfterReload;
        }

        private void OnDisable()
        {
            EditorApplication.delayCall -= RestoreWindowAfterReload;
        }

        private void RestoreWindowAfterReload()
        {
            if (this == null)
                return;

            if (_databaseSO != null)
                OnDatabaseChanged();

            TryResumePendingCreation(false);
            Repaint();
        }

        private void RefreshEnumSource()
        {
            _enumSource = null;
            _enumSourceError = null;

            if (_enumType == null)
                return;

            if (!PropertyEnumSourceUtility.TryResolve(_enumType, out _enumSource, out _enumSourceError))
                _enumSource = null;
        }

        private void DrawCreateNewSOSection()
        {
            _foldCreateNewSO = EditorGUILayout.BeginFoldoutHeaderGroup(_foldCreateNewSO, "Create New SO");
            if (!_foldCreateNewSO)
            {
                EditorGUILayout.EndFoldoutHeaderGroup();
                return;
            }

            EditorGUI.indentLevel++;

            PendingCreationJob pendingJob;
            if (TryLoadPendingCreation(out pendingJob))
            {
                EditorGUILayout.HelpBox(
                    $"A creation task is waiting to finish ({pendingJob.enumKeys.Length} item(s)). " +
                    "This usually means Unity has just recompiled or the previous run was interrupted.",
                    MessageType.Warning);

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Resume Pending Creation", GUILayout.Height(24f)))
                {
                    TryResumePendingCreation(true);
                    GUIUtility.ExitGUI();
                }

                if (GUILayout.Button("Discard Pending Task", GUILayout.Width(150f), GUILayout.Height(24f)))
                {
                    bool discard = EditorUtility.DisplayDialog(
                        "Discard Pending Creation",
                        "This only discards the pending SO creation task. Enum keys already written to source code will remain.",
                        "Discard Task", "Cancel");
                    if (discard)
                    {
                        SessionState.EraseString(PendingCreationKey);
                        _creationStatusMessage = "Pending creation task discarded. Existing enum keys were not removed.";
                        GUIUtility.ExitGUI();
                    }
                }
                EditorGUILayout.EndHorizontal();

                if (!string.IsNullOrEmpty(_creationStatusMessage))
                    EditorGUILayout.HelpBox(_creationStatusMessage, MessageType.Info);

                EditorGUI.indentLevel--;
                EditorGUILayout.EndFoldoutHeaderGroup();
                return;
            }

            EditorGUILayout.LabelField("Enum Keys", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Enter one key per line. Asset file names and string keys are generated automatically.",
                EditorStyles.wordWrappedMiniLabel);
            _enumBatchInput = EditorGUILayout.TextArea(_enumBatchInput ?? string.Empty, GUILayout.MinHeight(82f));

            _addCreatedToCurrentDatabase = EditorGUILayout.ToggleLeft(
                "Add created or recovered SOs to the current Database",
                _addCreatedToCurrentDatabase);

            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField("Output Folder", _sharedScanFolder);

            CreationPlan plan = null;
            string error = null;
            bool hasInput = !string.IsNullOrWhiteSpace(_enumBatchInput);
            bool planValid = hasInput && TryBuildCreationPlan(out plan, out error);

            if (hasInput)
            {
                if (planValid)
                    DrawCreationPreview(plan);
                else
                    EditorGUILayout.HelpBox(error, MessageType.Error);
            }
            else
            {
                plan = null;
                EditorGUILayout.HelpBox(
                    "Example: Item_Fish_EmberfinGoldFish\n" +
                    "Asset: SO_Item_Fish_EmberfinGoldFish.asset\n" +
                    "String key: item.fish.emberfingoldfish",
                    MessageType.None);
            }

            using (new EditorGUI.DisabledScope(!planValid))
            {
                if (GUILayout.Button("Create SO Data", GUILayout.Height(28f)))
                    StartCreation(plan);
            }

            if (!string.IsNullOrEmpty(_creationStatusMessage))
                EditorGUILayout.HelpBox(_creationStatusMessage, MessageType.Info);

            EditorGUI.indentLevel--;
            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void DrawCreationPreview(CreationPlan plan)
        {
            int newKeyCount = plan.NewEnumKeys.Count;
            EditorGUILayout.HelpBox(
                $"Ready: {plan.Rows.Count} item(s), {newKeyCount} new enum key(s). " +
                (newKeyCount > 0 ? "Unity will compile once before creating assets." : "No compilation is required."),
                MessageType.Info);

            float height = Mathf.Min(190f, Mathf.Max(58f, plan.Rows.Count * 54f));
            _creationPreviewScroll = EditorGUILayout.BeginScrollView(
                _creationPreviewScroll, GUILayout.Height(height));
            foreach (CreationPreviewRow row in plan.Rows)
            {
                EditorGUILayout.LabelField(row.EnumKey, EditorStyles.boldLabel);
                EditorGUILayout.LabelField(Path.GetFileName(row.AssetPath) + "  |  " + row.StringKey,
                    EditorStyles.wordWrappedMiniLabel);
                EditorGUILayout.LabelField(row.Status, EditorStyles.miniLabel);
                EditorGUILayout.Space(3f);
            }
            EditorGUILayout.EndScrollView();
        }

        private bool TryBuildCreationPlan(out CreationPlan plan, out string error)
        {
            plan = null;
            error = null;

            if (_databaseSO == null || _entryType == null || _enumType == null)
            {
                error = "Select a valid EnumStringKeyed Database first.";
                return false;
            }

            if (!AssetDatabase.IsValidFolder(_sharedScanFolder))
            {
                error = $"The Shared Property SO Scan folder does not exist: {_sharedScanFolder}";
                return false;
            }

            string databasePath = AssetDatabase.GetAssetPath(_databaseSO);
            string databaseGuid = AssetDatabase.AssetPathToGUID(databasePath);
            if (string.IsNullOrEmpty(databaseGuid))
            {
                error = "The selected Database must be saved as a project asset before creating data.";
                return false;
            }

            List<string> keys;
            if (!TryParseDesignerKeys(_enumBatchInput, out keys, out error))
                return false;

            if (!_hasScannedSharedFolder)
                RefreshSharedCache();
            if (!_hasScannedSharedFolder)
            {
                error = "Refresh the Shared Property SO Scan before creating data.";
                return false;
            }

            var result = new CreationPlan();
            var generatedAssetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var generatedStringKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (string key in keys)
            {
                bool enumExists = Enum.IsDefined(_enumType, key);
                int enumValue = 0;
                ScriptableObject existingAsset = null;

                if (enumExists)
                {
                    enumValue = Convert.ToInt32(Enum.Parse(_enumType, key));
                    if (enumValue == 0)
                    {
                        error = $"'{key}' is the protected default value 0 and cannot be used to create data.";
                        return false;
                    }

                    List<ScriptableObject> assets;
                    if (_cachedAssetsByEnumInt.TryGetValue(enumValue, out assets))
                    {
                        List<ScriptableObject> validAssets = assets.Where(asset => asset != null).ToList();
                        if (validAssets.Count > 1)
                        {
                            error = $"'{key}' already has {validAssets.Count} SO assets in the shared folder. " +
                                    "Resolve the duplicate before continuing.";
                            return false;
                        }
                        if (validAssets.Count == 1)
                            existingAsset = validAssets[0];
                    }
                }
                else
                {
                    result.NewEnumKeys.Add(key);
                }

                string expectedPath = BuildGeneratedAssetPath(_sharedScanFolder, key);
                string stringKey = BuildGeneratedStringKey(key);
                string assetPath = expectedPath;

                if (existingAsset != null)
                {
                    assetPath = AssetDatabase.GetAssetPath(existingAsset);
                }
                else
                {
                    UnityEngine.Object pathOccupant = AssetDatabase.LoadMainAssetAtPath(expectedPath);
                    if (pathOccupant != null)
                    {
                        ScriptableObject pathSO = pathOccupant as ScriptableObject;
                        bool sameEntry = enumExists && pathSO != null && _entryType.IsInstanceOfType(pathSO) &&
                                         GetEnumIntFromSO(pathSO) == enumValue;
                        if (!sameEntry)
                        {
                            error = $"Cannot create '{key}' because the generated path is already occupied:\n{expectedPath}";
                            return false;
                        }
                        existingAsset = pathSO;
                    }
                }

                if (existingAsset == null)
                {
                    if (!generatedAssetPaths.Add(expectedPath))
                    {
                        error = $"More than one input would generate the same asset path: {expectedPath}";
                        return false;
                    }
                    if (!generatedStringKeys.Add(stringKey))
                    {
                        error = $"More than one input would generate string key '{stringKey}'.";
                        return false;
                    }

                    ScriptableObject stringKeyOwner = _cachedEntryAssets.FirstOrDefault(asset =>
                        asset != null && string.Equals(GetStringKeyFromSO(asset), stringKey, StringComparison.Ordinal));
                    if (stringKeyOwner != null)
                    {
                        error = $"String key '{stringKey}' is already used by '{stringKeyOwner.name}'.";
                        return false;
                    }
                }

                string status;
                if (existingAsset == null)
                {
                    status = enumExists ? "Create SO for existing enum key" : "Create enum key and SO";
                }
                else if (_addCreatedToCurrentDatabase && !IsSoInDatabase(existingAsset))
                {
                    status = "Reuse existing SO and add it to the current Database";
                }
                else
                {
                    status = "Already complete; no asset will be duplicated";
                }

                result.Rows.Add(new CreationPreviewRow
                {
                    EnumKey = key,
                    AssetPath = assetPath,
                    StringKey = existingAsset == null ? stringKey : GetStringKeyFromSO(existingAsset),
                    Status = status
                });
            }

            if (result.NewEnumKeys.Count > 0)
            {
                if (_enumSource == null)
                {
                    error = string.IsNullOrEmpty(_enumSourceError)
                        ? "The enum source file could not be resolved."
                        : _enumSourceError;
                    return false;
                }
                if (!_enumSource.IsEditable)
                {
                    error = _enumSource.EditabilityMessage;
                    return false;
                }

                string ignoredSource;
                string ignoredSummary;
                if (!PropertyEnumSourceUtility.TryBuildAddedSource(
                        _enumSource,
                        string.Join("\n", result.NewEnumKeys.ToArray()),
                        out ignoredSource,
                        out ignoredSummary,
                        out error))
                    return false;
            }

            result.Job = new PendingCreationJob
            {
                databaseGuid = databaseGuid,
                outputFolder = _sharedScanFolder,
                addToCurrentDatabase = _addCreatedToCurrentDatabase,
                enumTypeName = _enumType.AssemblyQualifiedName,
                entryTypeName = _entryType.AssemblyQualifiedName,
                enumKeys = keys.ToArray(),
                requestedNewKeyCount = result.NewEnumKeys.Count
            };

            plan = result;
            return true;
        }

        private void StartCreation(CreationPlan plan)
        {
            if (plan == null || plan.Job == null)
                return;

            string updatedSource = null;
            string addedSummary = null;
            string error = null;
            if (plan.NewEnumKeys.Count > 0 &&
                !PropertyEnumSourceUtility.TryBuildAddedSource(
                    _enumSource,
                    string.Join("\n", plan.NewEnumKeys.ToArray()),
                    out updatedSource,
                    out addedSummary,
                    out error))
            {
                EditorUtility.DisplayDialog("Cannot Create SO Data", error, "OK");
                return;
            }

            string preview = string.Join("\n", plan.Rows.Select(row =>
                $"{row.EnumKey}  ->  {Path.GetFileName(row.AssetPath)}").ToArray());
            bool confirmed = EditorUtility.DisplayDialog(
                "Create SO Data",
                $"Create or recover {plan.Rows.Count} item(s)?\n\n{preview}\n\n" +
                (plan.Job.addToCurrentDatabase
                    ? "Matching SOs will be added to the current Database."
                    : "Matching SOs will not be added to the current Database."),
                "Create", "Cancel");
            if (!confirmed)
                return;

            SessionState.SetString(PendingCreationKey, JsonUtility.ToJson(plan.Job));

            if (plan.NewEnumKeys.Count > 0)
            {
                if (!PropertyEnumSourceUtility.TryWriteSource(_enumSource, updatedSource, out error))
                {
                    SessionState.EraseString(PendingCreationKey);
                    EditorUtility.DisplayDialog("Enum Source Write Failed", error, "OK");
                    return;
                }

                _creationStatusMessage =
                    $"Added {plan.NewEnumKeys.Count} enum key(s). Waiting for Unity compilation before creating SO assets.";
                GUIUtility.ExitGUI();
                return;
            }

            TryResumePendingCreation(true);
            GUIUtility.ExitGUI();
        }

        private bool TryResumePendingCreation(bool showDialog)
        {
            PendingCreationJob job;
            if (!TryLoadPendingCreation(out job))
                return false;

            string databasePath = AssetDatabase.GUIDToAssetPath(job.databaseGuid);
            ScriptableObject database = AssetDatabase.LoadAssetAtPath<ScriptableObject>(databasePath);
            if (database == null)
            {
                _creationStatusMessage = "Pending creation cannot continue because its Database asset is missing.";
                if (showDialog)
                    EditorUtility.DisplayDialog("Creation Paused", _creationStatusMessage, "OK");
                return false;
            }

            _databaseSO = database;
            OnDatabaseChanged();
            _sharedScanFolder = job.outputFolder;
            RefreshSharedCache();

            if (_enumType == null || _entryType == null ||
                !string.Equals(_enumType.AssemblyQualifiedName, job.enumTypeName, StringComparison.Ordinal) ||
                !string.Equals(_entryType.AssemblyQualifiedName, job.entryTypeName, StringComparison.Ordinal))
            {
                _creationStatusMessage = "Pending creation no longer matches the selected Database types.";
                if (showDialog)
                    EditorUtility.DisplayDialog("Creation Paused", _creationStatusMessage, "OK");
                return false;
            }

            string missingKey = job.enumKeys.FirstOrDefault(key => !Enum.IsDefined(_enumType, key));
            if (!string.IsNullOrEmpty(missingKey))
            {
                _creationStatusMessage =
                    $"Waiting for Unity to compile enum key '{missingKey}'. Resolve any Console compile errors, then resume.";
                if (showDialog)
                    EditorUtility.DisplayDialog("Creation Waiting For Compilation", _creationStatusMessage, "OK");
                return false;
            }

            string result;
            bool completed = CompletePendingCreation(job, out result);
            _creationStatusMessage = result;

            if (completed)
            {
                SessionState.EraseString(PendingCreationKey);
                _enumBatchInput = string.Empty;
                ShowNotification(new GUIContent("SO data creation completed."), 5d);
                Debug.Log("[PropertySOManager] " + result);
            }
            else
            {
                Debug.LogWarning("[PropertySOManager] " + result);
            }

            if (showDialog)
                EditorUtility.DisplayDialog(completed ? "Creation Complete" : "Creation Incomplete", result, "OK");

            Repaint();
            return completed;
        }

        private bool CompletePendingCreation(PendingCreationJob job, out string result)
        {
            int createdCount = 0;
            int reusedCount = 0;
            int addedToDatabaseCount = 0;
            int skippedCount = 0;
            var failures = new List<string>();
            ScriptableObject lastAsset = null;

            if (!AssetDatabase.IsValidFolder(job.outputFolder))
            {
                result = $"Output folder does not exist: {job.outputFolder}";
                return false;
            }

            foreach (string key in job.enumKeys)
            {
                try
                {
                    if (!Enum.IsDefined(_enumType, key))
                    {
                        failures.Add($"{key}: enum key is not compiled yet");
                        continue;
                    }

                    int enumValue = Convert.ToInt32(Enum.Parse(_enumType, key));
                    List<ScriptableObject> assets;
                    ScriptableObject asset = null;
                    if (_cachedAssetsByEnumInt.TryGetValue(enumValue, out assets))
                    {
                        List<ScriptableObject> validAssets = assets.Where(item => item != null).ToList();
                        if (validAssets.Count > 1)
                        {
                            failures.Add($"{key}: multiple SO assets use this enum key");
                            continue;
                        }
                        if (validAssets.Count == 1)
                            asset = validAssets[0];
                    }

                    if (asset == null)
                    {
                        string assetPath = BuildGeneratedAssetPath(job.outputFolder, key);
                        UnityEngine.Object occupant = AssetDatabase.LoadMainAssetAtPath(assetPath);
                        if (occupant != null)
                        {
                            ScriptableObject occupantSO = occupant as ScriptableObject;
                            if (occupantSO == null || !_entryType.IsInstanceOfType(occupantSO) ||
                                GetEnumIntFromSO(occupantSO) != enumValue)
                            {
                                failures.Add($"{key}: generated asset path is occupied by another asset");
                                continue;
                            }
                            asset = occupantSO;
                        }
                    }

                    bool created = false;
                    if (asset == null)
                    {
                        string stringKey = BuildGeneratedStringKey(key);
                        ScriptableObject stringOwner = _cachedEntryAssets.FirstOrDefault(item =>
                            item != null && string.Equals(GetStringKeyFromSO(item), stringKey, StringComparison.Ordinal));
                        if (stringOwner != null)
                        {
                            failures.Add($"{key}: string key '{stringKey}' is already used by {stringOwner.name}");
                            continue;
                        }

                        string assetPath = BuildGeneratedAssetPath(job.outputFolder, key);
                        ScriptableObject instance = ScriptableObject.CreateInstance(_entryType);
                        instance.name = Path.GetFileNameWithoutExtension(assetPath);
                        SerializedObject serialized = new SerializedObject(instance);
                        SerializedProperty enumKeyProperty = serialized.FindProperty("enumKey");
                        SerializedProperty stringKeyProperty = serialized.FindProperty("stringKey");
                        if (enumKeyProperty == null || stringKeyProperty == null)
                        {
                            DestroyImmediate(instance);
                            failures.Add($"{key}: entry type does not expose enumKey/stringKey serialized fields");
                            continue;
                        }

                        enumKeyProperty.intValue = enumValue;
                        stringKeyProperty.stringValue = stringKey;
                        serialized.ApplyModifiedPropertiesWithoutUndo();
                        AssetDatabase.CreateAsset(instance, assetPath);
                        EditorUtility.SetDirty(instance);
                        asset = instance;
                        created = true;
                        createdCount++;
                        AddAssetToSharedCache(asset);
                    }
                    else
                    {
                        reusedCount++;
                    }

                    bool addedToDatabase = false;
                    if (job.addToCurrentDatabase && !IsSoInDatabase(asset))
                    {
                        ManageAddSO(asset);
                        addedToDatabase = true;
                        addedToDatabaseCount++;
                    }

                    if (!created && !addedToDatabase)
                        skippedCount++;

                    lastAsset = asset;
                }
                catch (Exception exception)
                {
                    failures.Add($"{key}: {exception.Message}");
                }
            }

            AssetDatabase.SaveAssets();
            RefreshSharedCache();

            if (lastAsset != null)
            {
                EditorGUIUtility.PingObject(lastAsset);
                Selection.activeObject = lastAsset;
            }

            string summary =
                $"Enum keys added: {job.requestedNewKeyCount}\n" +
                $"SO assets created: {createdCount}\n" +
                $"Existing SOs reused: {reusedCount}\n" +
                $"Added to current Database: {addedToDatabaseCount}\n" +
                $"Already complete / skipped: {skippedCount}";

            if (failures.Count == 0)
            {
                result = summary;
                return true;
            }

            result = summary + $"\nFailed: {failures.Count}\n\n" + string.Join("\n", failures.ToArray()) +
                     "\n\nThe pending task was kept and can be retried safely.";
            return false;
        }

        private static bool TryParseDesignerKeys(string input, out List<string> keys, out string error)
        {
            keys = new List<string>();
            error = null;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            string[] lines = (input ?? string.Empty)
                .Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.RemoveEmptyEntries);

            foreach (string rawLine in lines)
            {
                string key = rawLine.Trim();
                if (key.Length == 0)
                    continue;

                if (!Regex.IsMatch(key, @"^[A-Za-z_][A-Za-z0-9_]*$") ||
                    key.StartsWith("_", StringComparison.Ordinal) ||
                    key.EndsWith("_", StringComparison.Ordinal) ||
                    key.Contains("__"))
                {
                    error = $"'{key}' is invalid. Use words joined by single underscores, for example Item_Fish_EmberfinGoldFish.";
                    return false;
                }

                if (CSharpKeywords.Contains(key))
                {
                    error = $"'{key}' is a reserved C# keyword.";
                    return false;
                }

                if (!seen.Add(key))
                {
                    error = $"'{key}' appears more than once in the batch.";
                    return false;
                }

                keys.Add(key);
            }

            if (keys.Count == 0)
            {
                error = "Enter at least one enum key.";
                return false;
            }

            return true;
        }

        private static string BuildGeneratedAssetPath(string folder, string enumKey)
        {
            return folder.TrimEnd('/') + "/SO_" + enumKey + ".asset";
        }

        private static string BuildGeneratedStringKey(string enumKey)
        {
            return enumKey.Replace('_', '.').ToLowerInvariant();
        }

        private static string GetStringKeyFromSO(ScriptableObject asset)
        {
            if (asset == null)
                return string.Empty;
            SerializedProperty property = new SerializedObject(asset).FindProperty("stringKey");
            return property == null ? string.Empty : property.stringValue;
        }

        private static bool TryLoadPendingCreation(out PendingCreationJob job)
        {
            job = null;
            string json = SessionState.GetString(PendingCreationKey, string.Empty);
            if (string.IsNullOrEmpty(json))
                return false;

            try
            {
                job = JsonUtility.FromJson<PendingCreationJob>(json);
            }
            catch
            {
                SessionState.EraseString(PendingCreationKey);
                return false;
            }

            if (job == null || job.enumKeys == null || job.enumKeys.Length == 0)
            {
                SessionState.EraseString(PendingCreationKey);
                job = null;
                return false;
            }

            return true;
        }
    }

    [InitializeOnLoad]
    internal static class PropertySOManagerCreationBootstrap
    {
        private const int MaxPollFrames = 180;
        private static int _remainingFrames;

        static PropertySOManagerCreationBootstrap()
        {
            _remainingFrames = MaxPollFrames;
            EditorApplication.update -= PollForPendingCreation;
            EditorApplication.update += PollForPendingCreation;
        }

        private static void PollForPendingCreation()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            if (PropertySOManagerWindow.HasPendingCreation())
            {
                EditorApplication.update -= PollForPendingCreation;
                PropertySOManagerWindow.ResumePendingCreationFromBootstrap();
                return;
            }

            _remainingFrames--;
            if (_remainingFrames <= 0)
                EditorApplication.update -= PollForPendingCreation;
        }
    }
}
