using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JackyUtility
{
    /// <summary>
    /// Shared editor-only mutations for EnumStringKeyedDatabase entry arrays.
    /// This service deliberately preserves null entries so diagnostics can report
    /// them without an unrelated Add/Remove operation silently changing data.
    /// </summary>
    internal static class PropertyDatabaseEntryEditorService
    {
        private const string EntriesPropertyName = "entries";
        private const string EnumKeyPropertyName = "enumKey";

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

            Undo.RecordObject(database, $"Add {entry.name} to {database.name}");
            entries.arraySize++;
            entries.GetArrayElementAtIndex(entries.arraySize - 1).objectReferenceValue = entry;
            SortEntries(entries);
            serialized.ApplyModifiedProperties();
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
            entries.DeleteArrayElementAtIndex(entryIndex);
            if (entryIndex < entries.arraySize &&
                entries.GetArrayElementAtIndex(entryIndex).objectReferenceValue == null)
                entries.DeleteArrayElementAtIndex(entryIndex);

            serialized.ApplyModifiedProperties();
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

        private static void SortEntries(SerializedProperty entries)
        {
            var sorted = new List<SortableEntry>(entries.arraySize);
            for (int i = 0; i < entries.arraySize; i++)
            {
                Object asset = entries.GetArrayElementAtIndex(i).objectReferenceValue;
                sorted.Add(new SortableEntry(asset, GetEnumValue(asset), i));
            }

            sorted.Sort((left, right) =>
            {
                int result = left.EnumValue.CompareTo(right.EnumValue);
                return result != 0 ? result : left.OriginalIndex.CompareTo(right.OriginalIndex);
            });

            for (int i = 0; i < sorted.Count; i++)
                entries.GetArrayElementAtIndex(i).objectReferenceValue = sorted[i].Asset;
        }

        private static int GetEnumValue(Object asset)
        {
            if (asset == null)
                return int.MinValue;

            var serialized = new SerializedObject(asset);
            SerializedProperty enumKey = serialized.FindProperty(EnumKeyPropertyName);
            return enumKey != null ? enumKey.intValue : 0;
        }

        private readonly struct SortableEntry
        {
            public SortableEntry(Object asset, int enumValue, int originalIndex)
            {
                Asset = asset;
                EnumValue = enumValue;
                OriginalIndex = originalIndex;
            }

            public Object Asset { get; }
            public int EnumValue { get; }
            public int OriginalIndex { get; }
        }
    }
}
