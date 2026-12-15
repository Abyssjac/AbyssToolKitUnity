using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JackyUtility
{
    public partial class PropertySOManagerWindow : EditorWindow
    {
        [SerializeField] private DatabaseBase _databaseSO;
        [SerializeField] private int _tab;
        [SerializeField] private string _scanFolder = "", _outputFolder = "";
        private Type _entryType;
        private readonly List<PropertyEntry> _cachedEntryAssets = new();
        private readonly Dictionary<string, List<PropertyEntry>> _cachedAssetsById = new(StringComparer.Ordinal);
        private bool _hasScannedSharedFolder, _foldValidate = true;
        private Vector2 _scroll;
        private readonly List<string> _validateResults = new();

        [MenuItem("AbyssTools/PropertyDatabase/Property SO Manager")]
        public static void ShowWindow()
        {
            var window = GetWindow<PropertySOManagerWindow>("Property SO Manager");
            window._tab = 0;
            window.Show();
        }

        internal static void SelectGeneratedDatabase(ScriptableObject database, bool created = true)
        {
            if (database is not DatabaseBase typedDatabase) throw new ArgumentException("Select a DatabaseBase asset.", nameof(database));
            var window = GetWindow<PropertySOManagerWindow>("Property SO Manager");
            window._tab = 0;
            window._databaseSO = typedDatabase;
            window.OnDatabaseChanged();
            window.Show();
            if (created) window.ShowNotification(new GUIContent("Database and default Property created."));
        }

        private void OnEnable() => EditorApplication.delayCall += Restore;
        private void OnDisable() => EditorApplication.delayCall -= Restore;
        private void Restore()
        {
            if (this == null || _databaseSO == null) return;
            ResolveEntryType();
            if (string.IsNullOrWhiteSpace(_outputFolder)) _outputFolder = PropertyDatabaseAssetPaths.ResolveScanFolder(_databaseSO);
        }

        private void OnGUI()
        {
            minSize = new Vector2(460, 380);
            _tab = GUILayout.Toolbar(_tab, new[] { "Create Properties", "Generate Database" });
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            if (_tab == 1) DrawGenerator();
            else DrawPropertyCreation();
            EditorGUILayout.EndScrollView();
        }

        private void DrawPropertyCreation()
        {
            EditorGUILayout.Space();
            EditorGUI.BeginChangeCheck();
            _databaseSO = (DatabaseBase)EditorGUILayout.ObjectField("Database", _databaseSO, typeof(DatabaseBase), false);
            if (EditorGUI.EndChangeCheck()) OnDatabaseChanged();
            if (_databaseSO == null || _entryType == null)
            {
                EditorGUILayout.HelpBox("Select a PropertyDatabase asset, or generate one in the second tab.", MessageType.Info);
                return;
            }
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Entry: " + _entryType.Name, EditorStyles.miniLabel);
            DrawDatabaseOverviewSection();
            EditorGUILayout.EndHorizontal();
            if (_databaseSO is IPropertyAuthoringTarget)
                EditorGUILayout.LabelField("Package folder", _outputFolder);
            else
                _outputFolder = PropertyDatabasePaths.FolderField("SO Output Folder", _outputFolder);
            DrawCreateNewSOSection();
            EditorGUILayout.Space(12);
            DrawValidateSection();
        }

        private void ResolveEntryType()
        {
            _entryType = null;
            if (_databaseSO == null) return;
            for (Type t = _databaseSO.GetType(); t != null; t = t.BaseType)
                if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(PropertyDatabase<>))
                { _entryType = t.GetGenericArguments()[0]; break; }
        }

        private void OnDatabaseChanged()
        {
            ResolveEntryType();
            _scanFolder = "";
            _outputFolder = _databaseSO == null ? "Assets" : PropertyDatabaseAssetPaths.ResolveScanFolder(_databaseSO);
            RefreshSharedCache();
        }

        private string ResolvedScanFolder => string.IsNullOrWhiteSpace(_scanFolder)
            ? PropertyDatabaseAssetPaths.ResolveScanFolder(_databaseSO)
            : PropertyDatabaseAssetPaths.NormalizeScanFolder(_scanFolder, _databaseSO);

        private void RefreshSharedCache()
        {
            _cachedEntryAssets.Clear(); _cachedAssetsById.Clear(); _validateResults.Clear(); _hasScannedSharedFolder = false;
            string folder = ResolvedScanFolder;
            if (_entryType == null || !AssetDatabase.IsValidFolder(folder)) return;
            foreach (string guid in AssetDatabase.FindAssets("t:" + _entryType.Name, new[] { folder }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<PropertyEntry>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset == null || !_entryType.IsInstanceOfType(asset)) continue;
                _cachedEntryAssets.Add(asset);
                if (!_cachedAssetsById.TryGetValue(asset.FixedId ?? "", out var group)) _cachedAssetsById[asset.FixedId ?? ""] = group = new();
                group.Add(asset);
            }
            _cachedEntryAssets.Sort((a, b) => string.Compare(a.StringKey, b.StringKey, StringComparison.OrdinalIgnoreCase));
            _hasScannedSharedFolder = true;
        }

        private void ManageAddSO(ScriptableObject entry)
        {
            if (!PropertyDatabaseEntryEditorService.TryAdd(_databaseSO, entry, out string message))
                throw new InvalidOperationException(message);
        }

        private void DrawValidateSection()
        {
            _foldValidate = EditorGUILayout.Foldout(_foldValidate, "Validate Scan", true);
            if (!_foldValidate) return;
            EditorGUI.BeginChangeCheck();
            _scanFolder = PropertyDatabasePaths.FolderField("Scan Folder Override", _scanFolder);
            if (EditorGUI.EndChangeCheck()) { _hasScannedSharedFolder = false; _validateResults.Clear(); }
            EditorGUILayout.LabelField("Effective folder: " + ResolvedScanFolder, EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField("Blank uses the database scan configuration. Scanning never registers assets.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh Scan")) RefreshSharedCache();
            if (GUILayout.Button("Run Validate")) ValidateScan();
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.LabelField(_hasScannedSharedFolder ? "Scanned assets: " + _cachedEntryAssets.Count : "Scan not ready.", EditorStyles.miniLabel);
            foreach (string message in _validateResults) EditorGUILayout.LabelField(message, EditorStyles.wordWrappedLabel);
        }

        private void ValidateScan()
        {
            RefreshSharedCache();
            if (!_hasScannedSharedFolder) { _validateResults.Add("Invalid scan folder: " + ResolvedScanFolder); return; }
            foreach (var asset in _cachedEntryAssets)
                if (string.IsNullOrWhiteSpace(asset.FixedId) || string.IsNullOrWhiteSpace(asset.StringKey)) _validateResults.Add("Empty ID or StringKey: " + asset.name);
            foreach (var group in _cachedAssetsById.Where(g => g.Value.Count > 1)) _validateResults.Add("Duplicate FixedId: " + group.Key);
            foreach (var group in _cachedEntryAssets.GroupBy(e => e.StringKey, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)) _validateResults.Add("Duplicate StringKey: " + group.Key);
            if (_validateResults.Count == 0) _validateResults.Add("No identity/name conflicts in the scanned assets.");
        }
    }
}
