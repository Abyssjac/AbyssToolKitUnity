using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JackyUtility
{
    internal enum PropertyDatabaseLinkStatus
    {
        Resolved,
        DatabaseTypeInvalid,
        DatabaseReferenceMissing,
        DatabaseNotRegistered,
        DatabaseRegistrationAmbiguous,
        EntriesUnavailable,
        EntryMissing,
        DuplicateEntries,
    }

    internal readonly struct PropertyDatabaseLinkResolution
    {
        public PropertyDatabaseLinkStatus Status { get; }
        public ScriptableObject Database { get; }
        public IReadOnlyList<ScriptableObject> Candidates { get; }

        public PropertyDatabaseLinkResolution(
            PropertyDatabaseLinkStatus status,
            ScriptableObject database,
            IReadOnlyList<ScriptableObject> candidates)
        {
            Status = status;
            Database = database;
            Candidates = candidates ?? Array.Empty<ScriptableObject>();
        }
    }

    /// <summary>
    /// Editor-only resolver for <see cref="PropertyDatabaseLinkAttribute"/>.
    /// Type-based links read PropertyDatabaseManager registration from project prefabs;
    /// direct-field links receive their serialized Database asset from the drawer.
    /// </summary>
    [InitializeOnLoad]
    internal static class PropertyDatabaseLinkResolver
    {
        private static readonly Dictionary<Type, List<ScriptableObject>> RegisteredDatabasesByType = new();

        static PropertyDatabaseLinkResolver()
        {
            EditorApplication.projectChanged += ClearDatabaseCache;
            Undo.undoRedoPerformed += ClearDatabaseCache;
        }

        public static PropertyDatabaseLinkResolution Resolve(Type databaseType, int enumValue)
        {
            if (databaseType == null || !typeof(ScriptableObject).IsAssignableFrom(databaseType))
            {
                return new PropertyDatabaseLinkResolution(
                    PropertyDatabaseLinkStatus.DatabaseTypeInvalid,
                    null,
                    Array.Empty<ScriptableObject>());
            }

            List<ScriptableObject> registeredDatabases = GetRegisteredDatabases(databaseType);
            if (registeredDatabases.Count == 0)
            {
                return new PropertyDatabaseLinkResolution(
                    PropertyDatabaseLinkStatus.DatabaseNotRegistered,
                    null,
                    Array.Empty<ScriptableObject>());
            }

            if (registeredDatabases.Count > 1)
            {
                return new PropertyDatabaseLinkResolution(
                    PropertyDatabaseLinkStatus.DatabaseRegistrationAmbiguous,
                    null,
                    registeredDatabases);
            }

            return ResolveDatabaseEntries(registeredDatabases[0], enumValue);
        }

        public static PropertyDatabaseLinkResolution Resolve(ScriptableObject database, int enumValue)
        {
            if (database == null)
            {
                return new PropertyDatabaseLinkResolution(
                    PropertyDatabaseLinkStatus.DatabaseReferenceMissing,
                    null,
                    Array.Empty<ScriptableObject>());
            }

            return ResolveDatabaseEntries(database, enumValue);
        }

        private static PropertyDatabaseLinkResolution ResolveDatabaseEntries(
            ScriptableObject database,
            int enumValue)
        {
            SerializedProperty entries = new SerializedObject(database).FindProperty("entries");
            if (entries == null || !entries.isArray)
            {
                return new PropertyDatabaseLinkResolution(
                    PropertyDatabaseLinkStatus.EntriesUnavailable,
                    database,
                    Array.Empty<ScriptableObject>());
            }

            List<ScriptableObject> matches = new();
            for (int index = 0; index < entries.arraySize; index++)
            {
                ScriptableObject entry = entries.GetArrayElementAtIndex(index).objectReferenceValue as ScriptableObject;
                if (entry == null)
                    continue;

                SerializedProperty enumKey = new SerializedObject(entry).FindProperty("enumKey");
                if (enumKey == null
                    || (enumKey.propertyType != SerializedPropertyType.Enum
                        && enumKey.propertyType != SerializedPropertyType.Integer)
                    || enumKey.intValue != enumValue)
                {
                    continue;
                }

                if (!matches.Contains(entry))
                    matches.Add(entry);
            }

            PropertyDatabaseLinkStatus status = matches.Count switch
            {
                0 => PropertyDatabaseLinkStatus.EntryMissing,
                1 => PropertyDatabaseLinkStatus.Resolved,
                _ => PropertyDatabaseLinkStatus.DuplicateEntries,
            };

            return new PropertyDatabaseLinkResolution(status, database, matches);
        }

        private static List<ScriptableObject> GetRegisteredDatabases(Type databaseType)
        {
            if (RegisteredDatabasesByType.TryGetValue(databaseType, out List<ScriptableObject> cachedDatabases))
                return cachedDatabases;

            List<ScriptableObject> databases = new();
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab");
            for (int prefabIndex = 0; prefabIndex < prefabGuids.Length; prefabIndex++)
            {
                string prefabPath = AssetDatabase.GUIDToAssetPath(prefabGuids[prefabIndex]);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null)
                    continue;

                PropertyDatabaseManager[] managers = prefab.GetComponentsInChildren<PropertyDatabaseManager>(true);
                for (int managerIndex = 0; managerIndex < managers.Length; managerIndex++)
                    AddRegisteredDatabases(managers[managerIndex], databaseType, databases);
            }

            RegisteredDatabasesByType.Add(databaseType, databases);
            return databases;
        }

        private static void AddRegisteredDatabases(
            PropertyDatabaseManager manager,
            Type databaseType,
            List<ScriptableObject> databases)
        {
            if (manager == null)
                return;

            SerializedProperty allDatabases = new SerializedObject(manager).FindProperty("allDatabases");
            if (allDatabases == null || !allDatabases.isArray)
                return;

            for (int databaseIndex = 0; databaseIndex < allDatabases.arraySize; databaseIndex++)
            {
                ScriptableObject database = allDatabases.GetArrayElementAtIndex(databaseIndex).objectReferenceValue as ScriptableObject;
                if (database != null && database.GetType() == databaseType && !databases.Contains(database))
                    databases.Add(database);
            }
        }

        private static void ClearDatabaseCache()
        {
            RegisteredDatabasesByType.Clear();
        }
    }
}
