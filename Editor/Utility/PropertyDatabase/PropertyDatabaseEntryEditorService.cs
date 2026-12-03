using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JackyUtility
{
    /// <summary>
    /// Shared editor-only mutations for PropertyDatabase entry arrays.
    /// This service deliberately preserves null entries so diagnostics can report
    /// them without an unrelated Add/Remove operation silently changing data.
    /// </summary>
    internal static class PropertyDatabaseEntryEditorService
    {
        private const string EntriesPropertyName = "entries";

        public static bool Contains(ScriptableObject database, ScriptableObject entry)
        {
            if (database == null || entry == null)
                return false;

            var serialized = new SerializedObject(database);
            serialized.Update();
            SerializedProperty entries = serialized.FindProperty(EntriesPropertyName);
            if (entries == null || !entries.isArray)
                return false;

            for (int i = 0; i < entries.arraySize; i++)
            {
                if (entries.GetArrayElementAtIndex(i).objectReferenceValue == entry)
                    return true;
            }

            return false;
        }

        public static bool TryAdd(
            ScriptableObject database,
            ScriptableObject entry,
            out string message)
        {
            if (!TryGetEntries(database, out SerializedObject serialized,
                    out SerializedProperty entries, out message))
                return false;
            if (entry == null)
            {
                message = "Cannot add a missing ScriptableObject to the database.";
                return false;
            }

            for (int i = 0; i < entries.arraySize; i++)
            {
                if (entries.GetArrayElementAtIndex(i).objectReferenceValue != entry)
                    continue;

                message = $"{entry.name} is already in {database.name}.";
                return false;
            }

            if (!JackyUtility.Editor.PropertyDatabaseOverview.PropertyDatabaseOverviewModelBuilder.TryResolveDatabaseTypes(database.GetType(), out var expectedType)
                || !expectedType.IsInstanceOfType(entry) || !(entry is IPropertyEntry identity)
                || string.IsNullOrWhiteSpace(identity.FixedId) || string.IsNullOrWhiteSpace(identity.StringKey))
            { message = "Wrong entry type or missing identity/StringKey."; return false; }
            for (int i = 0; i < entries.arraySize; i++)
            {
                if (entries.GetArrayElementAtIndex(i).objectReferenceValue is IPropertyEntry existing
                    && (existing.FixedId == identity.FixedId || string.Equals(existing.StringKey, identity.StringKey, System.StringComparison.OrdinalIgnoreCase)))
                { message = "A different entry already uses this FixedId or StringKey."; return false; }
            }
            Undo.RecordObject(database, $"Add {entry.name} to {database.name}");
            entries.arraySize++;
            entries.GetArrayElementAtIndex(entries.arraySize - 1).objectReferenceValue = entry;

            serialized.ApplyModifiedProperties();
            database.GetType().GetMethod("InitializeDictionaries")?.Invoke(database, null);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssetIfDirty(database);

            message = $"Added {entry.name} to {database.name}.";
            return true;
        }

        public static bool TryRemove(
            ScriptableObject database,
            ScriptableObject entry,
            out string message)
        {
            if (!TryGetEntries(database, out SerializedObject serialized,
                    out SerializedProperty entries, out message))
                return false;
            if (entry == null)
            {
                message = "Cannot remove a missing ScriptableObject from the database.";
                return false;
            }

            int entryIndex = -1;
            for (int i = 0; i < entries.arraySize; i++)
            {
                if (entries.GetArrayElementAtIndex(i).objectReferenceValue == entry)
                {
                    entryIndex = i;
                    break;
                }
            }

            if (entryIndex < 0)
            {
                message = $"{entry.name} is not registered in {database.name}.";
                return false;
            }

            Undo.RecordObject(database, $"Remove {entry.name} from {database.name}");
            int previousSize = entries.arraySize;
            entries.DeleteArrayElementAtIndex(entryIndex);
            if (entries.arraySize == previousSize)
                entries.DeleteArrayElementAtIndex(entryIndex);

            serialized.ApplyModifiedProperties();
            database.GetType().GetMethod("InitializeDictionaries")?.Invoke(database, null);
            EditorUtility.SetDirty(database);
            AssetDatabase.SaveAssetIfDirty(database);

            message = $"Removed {entry.name} from {database.name}.";
            return true;
        }

        private static bool TryGetEntries(
            ScriptableObject database,
            out SerializedObject serialized,
            out SerializedProperty entries,
            out string message)
        {
            serialized = null;
            entries = null;

            if (database == null)
            {
                message = "No database is selected.";
                return false;
            }
            if (database is not DatabaseBase)
            {
                message = "Select a DatabaseBase asset.";
                return false;
            }

            serialized = new SerializedObject(database);
            serialized.Update();
            entries = serialized.FindProperty(EntriesPropertyName);
            if (entries == null || !entries.isArray)
            {
                message = $"{database.name} has no serialized '{EntriesPropertyName}' array.";
                return false;
            }

            message = string.Empty;
            return true;
        }

    }
}
