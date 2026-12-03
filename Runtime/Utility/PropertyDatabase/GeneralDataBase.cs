using System;
using System.Collections.Generic;
using UnityEngine;

namespace JackyUtility
{
    public interface IPropertyEntry
    {
        string FixedId { get; }
        string StringKey { get; }
    }
    /// <summary>Fixed identity is serialized once. StringKey is an editable designer label.</summary>
    public abstract class PropertyEntry : ScriptableObject, IPropertyEntry
    {
        [SerializeField] private string fixedId = "";
        [SerializeField] private string stringKey = "";
#if UNITY_EDITOR
        [SerializeField, HideInInspector] private string sourceAssetGuid = "";
#endif
        public string FixedId => fixedId;
        public string StringKey => stringKey;
        public virtual string DisplayLabel => StringKey;
        /// <summary>Bind a transient runtime view; never generate identity on read.</summary>
        protected void BindIdentity(string id, string designerKey)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("A property requires a fixed ID.", nameof(id));
            if (!string.IsNullOrEmpty(fixedId) && !string.Equals(fixedId, id, StringComparison.Ordinal))
                throw new InvalidOperationException("An existing property cannot be rebound to another identity.");
            fixedId = id; stringKey = designerKey ?? "";
        }
    }
    public abstract class PropertyDatabase<TEntry> : DatabaseBase
        where TEntry : ScriptableObject, IPropertyEntry
    {
        [SerializeField] private List<TEntry> entries = new();
        private Dictionary<string, TEntry> byId;
        public IReadOnlyList<TEntry> Entries => entries;
        public void InitializeDictionaries()
        {
            byId = new Dictionary<string, TEntry>(StringComparer.Ordinal);
            var duplicates = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.FixedId) || duplicates.Contains(entry.FixedId)) continue;
                if (byId.ContainsKey(entry.FixedId)) { byId.Remove(entry.FixedId); duplicates.Add(entry.FixedId); }
                else byId.Add(entry.FixedId, entry);
            }
        }
        public bool TryGetById(string id, out TEntry entry)
        {
            entry = null;
            if (string.IsNullOrEmpty(id)) return false;
            if (byId == null) InitializeDictionaries();
            return byId.TryGetValue(id, out entry);
        }
        public TEntry GetById(string id) => TryGetById(id, out var entry) ? entry : null;
        public bool ValidateKeys(bool report = true)
        {
            bool valid = true;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in entries)
            {
                if (entry == null) { valid = false; continue; }
                bool bad = string.IsNullOrWhiteSpace(entry.FixedId) || !ids.Add(entry.FixedId);
                bad |= string.IsNullOrWhiteSpace(entry.StringKey) || !names.Add(entry.StringKey.Trim());
                if (!bad) continue;
                valid = false;
                if (report) Debug.LogWarning("[Property Database] Empty or duplicate identity/name: " + entry.name, this);
            }
            return valid;
        }
#if UNITY_EDITOR
        [SerializeField, PropertyScanFolder, Tooltip("Blank scans this Database asset's folder. Otherwise paste a complete Assets/... or Packages/... folder path. Legacy Assets-relative folders remain supported.")]
        private string scanFolder = "";
        protected virtual void OnValidate() => InitializeDictionaries();
        [ContextMenu("Collect Entries From Folder")]
        protected void EditorCollectFromFolder()
        {
            string folder = PropertyDatabaseAssetPaths.NormalizeScanFolder(scanFolder, this);
            if (!UnityEditor.AssetDatabase.IsValidFolder(folder)) { Debug.LogWarning("Invalid property scan folder: " + folder, this); return; }
            var paths = new List<string>();
            foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:" + typeof(TEntry).Name, new[] { folder })) paths.Add(UnityEditor.AssetDatabase.GUIDToAssetPath(guid));
            paths.Sort(StringComparer.Ordinal);
            var discovered = new List<TEntry>();
            foreach (var path in paths)
            {
                var entry = UnityEditor.AssetDatabase.LoadAssetAtPath<TEntry>(path);
                if (entry != null && !discovered.Contains(entry)) discovered.Add(entry);
            }
            // Preserve authored order; fixed IDs never define presentation order.
            entries.RemoveAll(e => e == null || !discovered.Contains(e));
            foreach (var entry in discovered) if (!entries.Contains(entry)) entries.Add(entry);
            InitializeDictionaries(); UnityEditor.EditorUtility.SetDirty(this);
        }
        protected void EditorRegisterEntry(TEntry entry)
        {
            if (entry == null || entries.Contains(entry)) return;
            entries.Add(entry); InitializeDictionaries(); UnityEditor.EditorUtility.SetDirty(this);
        }
        protected bool EditorUnregisterEntry(TEntry entry)
        {
            if (entry == null || !entries.Remove(entry)) return false;
            InitializeDictionaries(); UnityEditor.EditorUtility.SetDirty(this); return true;
        }
#endif
    }
#if UNITY_EDITOR
    public sealed class PropertyScanFolderAttribute : PropertyAttribute { }

    /// <summary>Shared by database scans and editor tools; no implicit project-wide scan for saved databases.</summary>
    public static class PropertyDatabaseAssetPaths
    {
        public static string ResolveScanFolder(ScriptableObject database)
        {
            string value = database == null ? "" : new UnityEditor.SerializedObject(database).FindProperty("scanFolder")?.stringValue;
            return NormalizeScanFolder(value, database);
        }

        public static string NormalizeScanFolder(string value, ScriptableObject database)
        {
            string folder = (value ?? "").Trim().Replace('\\', '/').TrimEnd('/');
            if (folder.Length == 0)
            {
                string assetPath = UnityEditor.AssetDatabase.GetAssetPath(database);
                return string.IsNullOrEmpty(assetPath) ? "Assets" : System.IO.Path.GetDirectoryName(assetPath).Replace('\\', '/');
            }
            if (folder == "Assets" || folder.StartsWith("Assets/", StringComparison.Ordinal) || folder.StartsWith("Packages/", StringComparison.Ordinal))
                return folder;
            // Retain old serialized Assets-relative configurations only when that directory exists.
            string legacy = "Assets/" + folder;
            return UnityEditor.AssetDatabase.IsValidFolder(legacy) ? legacy : folder;
        }
    }
#endif
}
