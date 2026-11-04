using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using JackyUtility;

namespace JackyUtility.Editor.PropertyDatabaseOverview
{
    internal static class PropertyDatabaseOverviewModelBuilder
    {
        private const BindingFlags PublicInstance = BindingFlags.Instance | BindingFlags.Public;

        public static PropertyDatabaseViewModel Build(
            ScriptableObject database,
            IPropertyDatabaseOverviewProvider provider)
        {
            if (database == null)
                throw new ArgumentNullException(nameof(database));
            if (provider == null)
                throw new ArgumentNullException(nameof(provider));
            if (!TryResolveDatabaseTypes(database.GetType(), out Type entryType, out Type enumType))
                throw new InvalidOperationException(
                    $"{database.GetType().Name} is not an EnumStringKeyedDatabase.");

            var model = new PropertyDatabaseViewModel
            {
                Database = database,
                EntryType = entryType,
                EnumType = enumType,
            };

            List<ScriptableObject> registeredEntries = ReadDatabaseEntries(database, model);
            List<ScriptableObject> scannedEntries = ScanEntryAssets(database, entryType, model);

            var allAssets = new HashSet<ScriptableObject>();
            for (int i = 0; i < registeredEntries.Count; i++)
                if (registeredEntries[i] != null) allAssets.Add(registeredEntries[i]);
            for (int i = 0; i < scannedEntries.Count; i++)
                if (scannedEntries[i] != null) allAssets.Add(scannedEntries[i]);

            var registeredSet = new HashSet<ScriptableObject>(registeredEntries);
            var assetsByEnum = new Dictionary<int, List<ScriptableObject>>();
            foreach (ScriptableObject asset in allAssets)
            {
                if (!TryGetEnumValue(asset, out int enumValue) || enumValue == 0)
                    continue;

                if (!assetsByEnum.TryGetValue(enumValue, out List<ScriptableObject> list))
                {
                    list = new List<ScriptableObject>();
                    assetsByEnum.Add(enumValue, list);
                }
                list.Add(asset);
            }

            foreach (List<ScriptableObject> list in assetsByEnum.Values)
            {
                list.Sort((left, right) => string.CompareOrdinal(
                    AssetDatabase.GetAssetPath(left),
                    AssetDatabase.GetAssetPath(right)));
            }

            var definedValues = new HashSet<int>();
            Array enumValues = Enum.GetValues(enumType);
            for (int i = 0; i < enumValues.Length; i++)
            {
                object enumValueObject = enumValues.GetValue(i);
                int enumValue = Convert.ToInt32(enumValueObject);
                if (enumValue == 0)
                    continue;

                definedValues.Add(enumValue);
                string enumName = Enum.GetName(enumType, enumValueObject) ?? enumValueObject.ToString();

                if (!assetsByEnum.TryGetValue(enumValue, out List<ScriptableObject> assets) ||
                    assets.Count == 0)
                {
                    var missing = new PropertyEntryViewModel
                    {
                        EnumValue = enumValue,
                        EnumKey = enumName,
                        State = PropertyEntryState.MissingAsset,
                    };
                    missing.AddIssue(
                        "missing-asset",
                        "No matching ScriptableObject was found for this enum key.",
                        PropertyIssueSeverity.Error);
                    model.AddEntry(missing);
                    continue;
                }

                for (int assetIndex = 0; assetIndex < assets.Count; assetIndex++)
                {
                    PropertyEntryViewModel entry = CreateEntryModel(
                        assets[assetIndex], enumValue, enumName, registeredSet, provider);
                    model.AddEntry(entry);
                }
            }

            foreach (KeyValuePair<int, List<ScriptableObject>> pair in assetsByEnum)
            {
                if (definedValues.Contains(pair.Key))
                    continue;

                for (int i = 0; i < pair.Value.Count; i++)
                {
                    PropertyEntryViewModel entry = CreateEntryModel(
                        pair.Value[i],
                        pair.Key,
                        $"Undefined ({pair.Key})",
                        registeredSet,
                        provider);
                    entry.State |= PropertyEntryState.UndefinedEnumValue;
                    entry.AddIssue(
                        "undefined-enum-value",
                        $"The serialized enum value {pair.Key} is not defined by {enumType.Name}.",
                        PropertyIssueSeverity.Error);
                    model.AddEntry(entry);
                }
            }

            MarkDuplicateEnumKeys(model);
            MarkDuplicateStringKeys(model);
            provider.Validate(model);

            return model;
        }

        internal static bool TryResolveDatabaseTypes(
            Type databaseType,
            out Type entryType,
            out Type enumType)
        {
            entryType = null;
            enumType = null;

            for (Type current = databaseType;
                 current != null && current != typeof(object);
                 current = current.BaseType)
            {
                if (!current.IsGenericType ||
                    current.GetGenericTypeDefinition() != typeof(EnumStringKeyedDatabase<,>))
                    continue;

                Type[] arguments = current.GetGenericArguments();
                if (arguments.Length != 2)
                    return false;

                entryType = arguments[0];
                enumType = arguments[1];
                return enumType.IsEnum;
            }

            return false;
        }

        private static PropertyEntryViewModel CreateEntryModel(
            ScriptableObject asset,
            int enumValue,
            string enumName,
            HashSet<ScriptableObject> registeredSet,
            IPropertyDatabaseOverviewProvider provider)
        {
            var entry = new PropertyEntryViewModel
            {
                EnumValue = enumValue,
                EnumKey = enumName,
                StringKey = GetStringKey(asset),
                AssetFilename = GetAssetFilename(asset),
                Asset = asset,
                State = PropertyEntryState.Normal,
            };

            if (!registeredSet.Contains(asset))
            {
                entry.State |= PropertyEntryState.NotRegistered;
                entry.AddIssue(
                    "not-registered",
                    "The ScriptableObject exists in the scan folder but is not registered in the database.",
                    PropertyIssueSeverity.Warning);
            }

            provider.PopulateEntryModel(entry);
            return entry;
        }

        private static List<ScriptableObject> ReadDatabaseEntries(
            ScriptableObject database,
            PropertyDatabaseViewModel model)
        {
            var result = new List<ScriptableObject>();
            var serialized = new SerializedObject(database);
            serialized.Update();
            SerializedProperty entries = serialized.FindProperty("entries");
            if (entries == null || !entries.isArray)
            {
                model.AddIssue(
                    "entries-not-found",
                    "The database does not expose a serialized entries array.",
                    PropertyIssueSeverity.Error);
                return result;
            }

            for (int i = 0; i < entries.arraySize; i++)
            {
                UnityEngine.Object reference =
                    entries.GetArrayElementAtIndex(i).objectReferenceValue;
                if (reference is ScriptableObject entry)
                    result.Add(entry);
                else if (reference == null)
                    model.AddIssue(
                        $"null-entry-{i}",
                        $"Database entry index {i} is null.",
                        PropertyIssueSeverity.Warning);
            }

            return result;
        }

        private static List<ScriptableObject> ScanEntryAssets(
            ScriptableObject database,
            Type entryType,
            PropertyDatabaseViewModel model)
        {
            var result = new List<ScriptableObject>();
            string searchFolder = ResolveScanFolder(database);
            if (!AssetDatabase.IsValidFolder(searchFolder))
            {
                model.AddIssue(
                    "invalid-scan-folder",
                    $"The configured scan folder does not exist: {searchFolder}",
                    PropertyIssueSeverity.Error);
                return result;
            }

            string[] guids = AssetDatabase.FindAssets(
                $"t:{entryType.Name}",
                new[] { searchFolder });

            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                ScriptableObject asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                if (asset != null && entryType.IsInstanceOfType(asset))
                    result.Add(asset);
            }

            return result;
        }

        private static string ResolveScanFolder(ScriptableObject database)
        {
            var serialized = new SerializedObject(database);
            serialized.Update();
            SerializedProperty scanFolder = serialized.FindProperty("scanFolder");
            string configured = scanFolder != null ? scanFolder.stringValue : string.Empty;
            if (string.IsNullOrWhiteSpace(configured))
                return "Assets";

            configured = configured.Trim().Replace('\\', '/');
            if (string.Equals(configured, "Assets", StringComparison.Ordinal) ||
                configured.StartsWith("Assets/", StringComparison.Ordinal))
                return configured;
            return "Assets/" + configured.TrimStart('/');
        }

        private static bool TryGetEnumValue(ScriptableObject asset, out int enumValue)
        {
            enumValue = 0;
            if (asset == null)
                return false;

            PropertyInfo property = asset.GetType().GetProperty("EnumKey", PublicInstance);
            if (property == null)
                return false;

            object value = property.GetValue(asset);
            if (value == null)
                return false;

            try
            {
                enumValue = Convert.ToInt32(value);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string GetStringKey(ScriptableObject asset)
        {
            if (asset == null)
                return string.Empty;
            PropertyInfo property = asset.GetType().GetProperty("StringKey", PublicInstance);
            return property?.GetValue(asset) as string ?? string.Empty;
        }

        private static string GetAssetFilename(ScriptableObject asset)
        {
            if (asset == null)
                return string.Empty;
            string path = AssetDatabase.GetAssetPath(asset);
            return string.IsNullOrEmpty(path)
                ? asset.name
                : Path.GetFileNameWithoutExtension(path);
        }

        private static void MarkDuplicateEnumKeys(PropertyDatabaseViewModel model)
        {
            var groups = new Dictionary<int, List<PropertyEntryViewModel>>();
            for (int i = 0; i < model.Entries.Count; i++)
            {
                PropertyEntryViewModel entry = model.Entries[i];
                if (entry.IsMissing || entry.Asset == null)
                    continue;
                if (!groups.TryGetValue(entry.EnumValue, out List<PropertyEntryViewModel> list))
                {
                    list = new List<PropertyEntryViewModel>();
                    groups.Add(entry.EnumValue, list);
                }
                list.Add(entry);
            }

            foreach (List<PropertyEntryViewModel> list in groups.Values)
            {
                if (list.Count <= 1)
                    continue;
                for (int i = 0; i < list.Count; i++)
                {
                    list[i].State |= PropertyEntryState.DuplicateEnumKey;
                    list[i].AddIssue(
                        "duplicate-enum-key",
                        $"Enum key {list[i].EnumKey} is used by {list.Count} assets.",
                        PropertyIssueSeverity.Error);
                }
            }
        }

        private static void MarkDuplicateStringKeys(PropertyDatabaseViewModel model)
        {
            var groups = new Dictionary<string, List<PropertyEntryViewModel>>(StringComparer.Ordinal);
            for (int i = 0; i < model.Entries.Count; i++)
            {
                PropertyEntryViewModel entry = model.Entries[i];
                if (entry.Asset == null || string.IsNullOrWhiteSpace(entry.StringKey))
                    continue;
                if (!groups.TryGetValue(entry.StringKey, out List<PropertyEntryViewModel> list))
                {
                    list = new List<PropertyEntryViewModel>();
                    groups.Add(entry.StringKey, list);
                }
                list.Add(entry);
            }

            foreach (List<PropertyEntryViewModel> list in groups.Values)
            {
                if (list.Count <= 1)
                    continue;
                for (int i = 0; i < list.Count; i++)
                {
                    list[i].State |= PropertyEntryState.DuplicateStringKey;
                    list[i].AddIssue(
                        "duplicate-string-key",
                        $"String key '{list[i].StringKey}' is used by {list.Count} assets.",
                        PropertyIssueSeverity.Error);
                }
            }
        }
    }
}
