using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JackyUtility
{
    /// <summary>Initialize new assets and proven copies only; retain ambiguous imported identities.</summary>
    public static class PropertyIdentityEditorService
    {
        public static void Initialize(PropertyEntry entry, string key)
        {
            if (entry == null || string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Property and StringKey are required.");
            string path = AssetDatabase.GetAssetPath(entry);
            Write(entry, string.IsNullOrWhiteSpace(entry.FixedId) ? Guid.NewGuid().ToString("N") : entry.FixedId,
                key.Trim(), string.IsNullOrEmpty(path) ? "" : AssetDatabase.AssetPathToGUID(path));
        }
        public static PropertyEntry Create(Type type, string path, string key, ScriptableObject database = null)
        {
            if (!typeof(PropertyEntry).IsAssignableFrom(type) || type.IsAbstract) throw new ArgumentException("Invalid Property type.");
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("StringKey is required.");
            if (database != null)
            {
                var entries = new SerializedObject(database).FindProperty("entries");
                if (entries == null) throw new ArgumentException("Invalid database.");
                for (int i = 0; i < entries.arraySize; i++)
                    if (entries.GetArrayElementAtIndex(i).objectReferenceValue is PropertyEntry existing
                        && string.Equals(existing.StringKey, key.Trim(), StringComparison.OrdinalIgnoreCase))
                        throw new ArgumentException("StringKey already exists in this database: " + key);
            }
            var entry = (PropertyEntry)ScriptableObject.CreateInstance(type);
            Write(entry, Guid.NewGuid().ToString("N"), key.Trim(), "");
            AssetDatabase.CreateAsset(entry, path);
            Write(entry, entry.FixedId, entry.StringKey, AssetDatabase.AssetPathToGUID(path));
            AssetDatabase.SaveAssetIfDirty(entry); return entry;
        }
        private static string Origin(PropertyEntry entry) => new SerializedObject(entry).FindProperty("sourceAssetGuid").stringValue;
        private static void Write(PropertyEntry entry, string id, string key, string owner)
        {
            var so = new SerializedObject(entry);
            so.FindProperty("fixedId").stringValue = id;
            so.FindProperty("stringKey").stringValue = key;
            so.FindProperty("sourceAssetGuid").stringValue = owner;
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(entry);
        }
        public static bool ProcessImportedAsset(string path)
        {
            var entry = AssetDatabase.LoadAssetAtPath<PropertyEntry>(path);
            if (entry == null || !AssetDatabase.IsOpenForEdit(entry)) return false;
            string actual = AssetDatabase.AssetPathToGUID(path), origin = Origin(entry);
            if (string.IsNullOrEmpty(actual)) return false;
            if (string.IsNullOrWhiteSpace(entry.FixedId))
                Write(entry, Guid.NewGuid().ToString("N"), UniqueKey(entry.GetType(), entry.StringKey, entry), actual);
            else if (string.IsNullOrEmpty(origin))
                Write(entry, entry.FixedId, entry.StringKey, actual);
            else if (origin == actual) return false;
            else
            {
                var original = AssetDatabase.LoadAssetAtPath<PropertyEntry>(AssetDatabase.GUIDToAssetPath(origin));
                if (original == null || original == entry || Origin(original) != origin || original.FixedId != entry.FixedId)
                {
                    Debug.LogWarning("[Property Identity] Asset origin changed; identity retained. Resolve provenance manually: " + path, entry);
                    return false;
                }
                Write(entry, Guid.NewGuid().ToString("N"), UniqueKey(entry.GetType(), entry.StringKey + ".copy", entry), actual);
            }
            AssetDatabase.SaveAssetIfDirty(entry); return true;
        }
        public static string UniqueKey(Type type, string desired, PropertyEntry except = null)
        {
            string stem = string.IsNullOrWhiteSpace(desired) ? "new.property" : desired.Trim();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var guid in AssetDatabase.FindAssets("t:" + type.Name))
            {
                var entry = AssetDatabase.LoadAssetAtPath<PropertyEntry>(AssetDatabase.GUIDToAssetPath(guid));
                if (entry != null && entry != except) used.Add(entry.StringKey);
            }
            string key = stem; int index = 2;
            while (used.Contains(key)) key = stem + "." + index++;
            return key;
        }
        [MenuItem("Assets/Duplicate Property As New", true)]
        private static bool CanDuplicate() => Selection.activeObject is PropertyEntry;
        [MenuItem("Assets/Duplicate Property As New")]
        private static void Duplicate()
        {
            var original = (PropertyEntry)Selection.activeObject;
            string path = AssetDatabase.GenerateUniqueAssetPath(AssetDatabase.GetAssetPath(original));
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original), path)) return;
            var copy = AssetDatabase.LoadAssetAtPath<PropertyEntry>(path);
            Write(copy, Guid.NewGuid().ToString("N"), UniqueKey(copy.GetType(), original.StringKey + ".copy", copy), AssetDatabase.AssetPathToGUID(path));
            AssetDatabase.SaveAssetIfDirty(copy); Selection.activeObject = copy;
        }
    }
    [InitializeOnLoad]
    internal sealed class PropertyIdentityPostprocessor : AssetPostprocessor
    {
        private const string PendingKey = "Abyss.PropertyIdentity.Pending.v1";
        [Serializable] private sealed class PendingDocument { public string[] paths = Array.Empty<string>(); }
        private static readonly HashSet<string> Pending = new(StringComparer.Ordinal);
        static PropertyIdentityPostprocessor()
        {
            var document = JsonUtility.FromJson<PendingDocument>(SessionState.GetString(PendingKey, "{}"));
            if (document?.paths != null) foreach (string path in document.paths) Pending.Add(path);
            QueueUpdate();
        }
        private static void Persist()
        {
            if (Pending.Count == 0) SessionState.EraseString(PendingKey);
            else SessionState.SetString(PendingKey, JsonUtility.ToJson(new PendingDocument { paths = Pending.ToArray() }));
        }
        private static void QueueUpdate()
        {
            EditorApplication.update -= Flush;
            if (Pending.Count > 0) EditorApplication.update += Flush;
        }
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom) => Enqueue(imported);
        internal static void Enqueue(IEnumerable<string> paths)
        {
            foreach (string path in paths)
                if (path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)) Pending.Add(path);
            Persist(); QueueUpdate();
        }
        private static void Flush() => FlushIfReady(EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode);
        internal static void FlushIfReady(bool busy)
        {
            if (busy) return; // Keep both the work and its SessionState snapshot until Edit Mode is stable.
            string[] paths = Pending.ToArray();
            Pending.Clear(); Persist();
            foreach (string path in paths)
            {
                try { PropertyIdentityEditorService.ProcessImportedAsset(path); }
                catch (Exception error) { Debug.LogWarning("[Property Identity] Could not process " + path + ": " + error.Message); }
            }
            // Saving can enqueue another import; process that on the next editor update, not recursively.
            QueueUpdate();
        }
    }
    [CustomEditor(typeof(PropertyEntry), true), CanEditMultipleObjects]
    internal sealed class PropertyEntryInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("fixedId"));
            }
            if (GUILayout.Button("Copy Fixed ID")) GUIUtility.systemCopyBuffer = ((PropertyEntry)target).FixedId;
            DrawPropertiesExcluding(serializedObject, "m_Script", "fixedId", "sourceAssetGuid");
            serializedObject.ApplyModifiedProperties();
            if (string.IsNullOrWhiteSpace(((PropertyEntry)target).FixedId)) EditorGUILayout.HelpBox("Missing FixedId. Use the property creation tools or import this asset.", MessageType.Error);
        }
    }
}
