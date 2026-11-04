using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using JackyUtility;

namespace JackyUtility.Editor.PropertyDatabaseOverview
{
    internal sealed class PropertyDeletionAssetTarget
    {
        public string Guid { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int EnumValue { get; set; }
    }

    internal sealed class PropertyDeletionPlan
    {
        public PropertyDatabaseViewModel Model { get; set; }
        public List<int> EnumValues { get; } = new List<int>();
        public List<string> DefinedMemberNames { get; } = new List<string>();
        public List<PropertyDeletionAssetTarget> Assets { get; } =
            new List<PropertyDeletionAssetTarget>();
        public List<string> ReferencingDatabasePaths { get; } = new List<string>();
        public List<string> BlockingReferences { get; } = new List<string>();
        public int DatabaseReferenceCount { get; set; }
        public PropertyEnumSourceInfo EnumSource { get; set; }
        public string UpdatedEnumSource { get; set; }
        public string EnumRemovalSummary { get; set; } = string.Empty;

        public bool RequiresCompilation => DefinedMemberNames.Count > 0;
        public bool IsBlocked => BlockingReferences.Count > 0;

        public string BuildConfirmationMessage()
        {
            var lines = new List<string>
            {
                $"Enum keys / values: {EnumValues.Count}",
            };

            for (int i = 0; i < EnumValues.Count && i < 12; i++)
            {
                int value = EnumValues[i];
                string name = Model?.EnumType == null
                    ? null
                    : Enum.GetName(Model.EnumType, value);
                lines.Add($"  - {(string.IsNullOrEmpty(name) ? $"Undefined ({value})" : $"{name} ({value})")}");
            }

            if (EnumValues.Count > 12)
                lines.Add($"  ... and {EnumValues.Count - 12} more");

            lines.Add(string.Empty);
            lines.Add($"SO assets moved to the Recycle Bin: {Assets.Count}");
            for (int i = 0; i < Assets.Count && i < 10; i++)
                lines.Add("  - " + Assets[i].Path);
            if (Assets.Count > 10)
                lines.Add($"  ... and {Assets.Count - 10} more");

            lines.Add(string.Empty);
            lines.Add($"Database references removed automatically: {DatabaseReferenceCount}");
            if (RequiresCompilation)
            {
                lines.Add("Compiled enum members will be removed and their numeric values kept as reserved comments.");
                lines.Add("Unity will compile once before the SO assets are moved to the Recycle Bin.");
            }
            else
            {
                lines.Add("The selected values are already undefined, so only matching SO assets will be purged.");
            }

            lines.Add(string.Empty);
            lines.Add("This operation is not available through Unity Undo.");
            return string.Join("\n", lines);
        }

        public string BuildBlockingMessage(int maxLines = 16)
        {
            var lines = new List<string>
            {
                "Purge was blocked because references still exist or the project could not be scanned safely:",
                string.Empty,
            };

            for (int i = 0; i < BlockingReferences.Count && i < maxLines; i++)
                lines.Add("- " + BlockingReferences[i]);
            if (BlockingReferences.Count > maxLines)
                lines.Add($"... and {BlockingReferences.Count - maxLines} more. See the Console for the full report.");

            return string.Join("\n", lines);
        }
    }

    internal static class PropertyDatabaseDeletionCoordinator
    {
        private const string PendingDeletionKey =
            "JackyUtility.PropertyDatabaseOverview.PendingDeletion";

        [Serializable]
        private sealed class PendingDeletionJob
        {
            public string enumTypeName;
            public string entryTypeName;
            public string[] enumMemberNames;
            public int[] enumValues;
            public string[] assetGuids;
            public string[] assetPaths;
        }

        public static bool HasPendingDeletion =>
            !string.IsNullOrEmpty(SessionState.GetString(PendingDeletionKey, string.Empty));

        public static bool TryBuildPlan(
            PropertyDatabaseViewModel model,
            IEnumerable<int> requestedEnumValues,
            out PropertyDeletionPlan plan,
            out string error)
        {
            plan = null;
            error = null;

            if (model == null || model.Database == null || model.EntryType == null ||
                model.EnumType == null)
            {
                error = "Select and refresh a valid Property database before purging data.";
                return false;
            }

            if (PropertySOManagerWindow.HasPendingCreation())
            {
                error = "Finish or discard the pending Property SO creation task before purging enum keys.";
                return false;
            }

            var selectedValues = new HashSet<int>(requestedEnumValues ?? Enumerable.Empty<int>());
            if (selectedValues.Contains(0))
            {
                error = "Enum value 0 is protected and cannot be purged.";
                return false;
            }

            selectedValues.Remove(0);
            if (selectedValues.Count == 0)
            {
                error = "Select at least one non-zero enum key.";
                return false;
            }

            var result = new PropertyDeletionPlan { Model = model };
            result.EnumValues.AddRange(selectedValues.OrderBy(value => value));

            for (int i = 0; i < result.EnumValues.Count; i++)
            {
                string memberName = Enum.GetName(model.EnumType, result.EnumValues[i]);
                if (!string.IsNullOrEmpty(memberName))
                    result.DefinedMemberNames.Add(memberName);
            }

            result.Assets.AddRange(FindTargetAssets(model, selectedValues));
            FindReferencingDatabases(
                model.EnumType,
                result.Assets,
                result.ReferencingDatabasePaths,
                out int referenceCount);
            result.DatabaseReferenceCount = referenceCount;

            if (result.DefinedMemberNames.Count > 0)
            {
                if (!PropertyEnumSourceUtility.TryResolve(
                        model.EnumType,
                        out PropertyEnumSourceInfo enumSource,
                        out error))
                    return false;

                if (!PropertyEnumSourceUtility.TryBuildRemovedSource(
                        enumSource,
                        result.DefinedMemberNames,
                        out string updatedSource,
                        out string summary,
                        out error))
                    return false;

                result.EnumSource = enumSource;
                result.UpdatedEnumSource = updatedSource;
                result.EnumRemovalSummary = summary;
                AddEnumUsageBlockers(result, enumSource.AssetPath);
            }

            AddExternalAssetReferenceBlockers(result);
            plan = result;
            return true;
        }

        public static bool TryStart(
            PropertyDeletionPlan plan,
            out string message)
        {
            if (plan == null || plan.Model == null)
            {
                message = "No deletion plan was provided.";
                return false;
            }

            if (HasPendingDeletion)
            {
                message = "Another Property purge is already pending.";
                return false;
            }

            if (PropertySOManagerWindow.HasPendingCreation())
            {
                message = "Finish or discard the pending Property SO creation task before purging enum keys.";
                return false;
            }

            if (plan.IsBlocked)
            {
                message = plan.BuildBlockingMessage();
                return false;
            }

            var job = new PendingDeletionJob
            {
                enumTypeName = plan.Model.EnumType.AssemblyQualifiedName,
                entryTypeName = plan.Model.EntryType.AssemblyQualifiedName,
                enumMemberNames = plan.DefinedMemberNames.ToArray(),
                enumValues = plan.EnumValues.ToArray(),
                assetGuids = plan.Assets.Select(asset => asset.Guid).ToArray(),
                assetPaths = plan.Assets.Select(asset => asset.Path).ToArray(),
            };

            SessionState.SetString(PendingDeletionKey, JsonUtility.ToJson(job));

            if (plan.RequiresCompilation)
            {
                if (!PropertyEnumSourceUtility.TryWriteSource(
                        plan.EnumSource,
                        plan.UpdatedEnumSource,
                        out string error))
                {
                    SessionState.EraseString(PendingDeletionKey);
                    message = error;
                    return false;
                }

                PropertyDatabaseDeletionBootstrap.BeginPolling();
                message =
                    $"Removed {plan.DefinedMemberNames.Count} enum member(s) from compilation. " +
                    "Waiting for Unity to compile before purging SO assets.";
                return true;
            }

            return TryResumePendingDeletion(out message);
        }

        public static bool TryResumePendingDeletion(out string message)
        {
            if (!TryLoadPendingJob(out PendingDeletionJob job, out message))
                return false;

            Type enumType = Type.GetType(job.enumTypeName, false);
            if (enumType == null || !enumType.IsEnum)
            {
                message = "The enum type is not currently available. Resolve compilation errors and try again.";
                return false;
            }

            for (int i = 0; i < job.enumMemberNames.Length; i++)
            {
                if (Enum.IsDefined(enumType, job.enumMemberNames[i]))
                {
                    message =
                        $"Waiting for Unity to compile removed enum member '{job.enumMemberNames[i]}'.";
                    return false;
                }
            }

            var targetObjects = new HashSet<ScriptableObject>();
            var remainingPaths = new List<string>();
            for (int i = 0; i < job.assetPaths.Length; i++)
            {
                string path = i < job.assetGuids.Length
                    ? AssetDatabase.GUIDToAssetPath(job.assetGuids[i])
                    : string.Empty;
                if (string.IsNullOrEmpty(path))
                    path = job.assetPaths[i];
                path = NormalizePath(path);

                if (string.IsNullOrEmpty(path) || AssetDatabase.LoadMainAssetAtPath(path) == null)
                    continue;

                remainingPaths.Add(path);
                ScriptableObject asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                if (asset != null)
                    targetObjects.Add(asset);
            }

            int removedDatabaseReferences = RemoveReferencesFromAllDatabases(enumType, targetObjects);
            var failures = new List<string>();
            int trashedAssets = 0;
            for (int i = 0; i < remainingPaths.Count; i++)
            {
                string path = remainingPaths[i];
                if (AssetDatabase.MoveAssetToTrash(path))
                    trashedAssets++;
                else
                    failures.Add("Could not move asset to the Recycle Bin: " + path);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (failures.Count > 0)
            {
                message =
                    $"Removed {removedDatabaseReferences} database reference(s) and moved " +
                    $"{trashedAssets} asset(s) to the Recycle Bin, but {failures.Count} action(s) failed:\n" +
                    string.Join("\n", failures);
                return false;
            }

            SessionState.EraseString(PendingDeletionKey);
            message =
                $"Purge completed. Removed {job.enumMemberNames.Length} enum member(s), " +
                $"{removedDatabaseReferences} database reference(s), and moved " +
                $"{trashedAssets} SO asset(s) to the Recycle Bin.";
            return true;
        }

        private static List<PropertyDeletionAssetTarget> FindTargetAssets(
            PropertyDatabaseViewModel model,
            HashSet<int> selectedValues)
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var result = new List<PropertyDeletionAssetTarget>();

            for (int i = 0; i < model.Entries.Count; i++)
            {
                PropertyEntryViewModel entry = model.Entries[i];
                if (entry.Asset != null && selectedValues.Contains(entry.EnumValue))
                    AddTargetAsset(entry.Asset, entry.EnumValue, paths, result);
            }

            string[] guids = AssetDatabase.FindAssets(
                $"t:{model.EntryType.Name}",
                new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                ScriptableObject asset =
                    AssetDatabase.LoadAssetAtPath(path, model.EntryType) as ScriptableObject;
                if (asset == null || !model.EntryType.IsInstanceOfType(asset))
                    continue;

                int enumValue = ReadEnumValue(asset);
                if (selectedValues.Contains(enumValue))
                    AddTargetAsset(asset, enumValue, paths, result);
            }

            result.Sort((left, right) =>
            {
                int comparison = left.EnumValue.CompareTo(right.EnumValue);
                return comparison != 0
                    ? comparison
                    : string.CompareOrdinal(left.Path, right.Path);
            });
            return result;
        }

        private static void AddTargetAsset(
            ScriptableObject asset,
            int enumValue,
            HashSet<string> paths,
            List<PropertyDeletionAssetTarget> targets)
        {
            string path = NormalizePath(AssetDatabase.GetAssetPath(asset));
            if (string.IsNullOrEmpty(path) || !paths.Add(path))
                return;

            targets.Add(new PropertyDeletionAssetTarget
            {
                Guid = AssetDatabase.AssetPathToGUID(path),
                Path = path,
                Name = asset.name,
                EnumValue = enumValue,
            });
        }

        private static int ReadEnumValue(ScriptableObject asset)
        {
            if (asset == null)
                return 0;
            SerializedProperty property = new SerializedObject(asset).FindProperty("enumKey");
            return property != null ? property.intValue : 0;
        }

        private static void AddEnumUsageBlockers(
            PropertyDeletionPlan plan,
            string enumSourcePath)
        {
            PropertyEnumUsageReport report = PropertyEnumSourceUtility.ScanUsages(
                plan.Model.EnumType,
                plan.DefinedMemberNames,
                enumSourcePath);

            var targetPaths = new HashSet<string>(
                plan.Assets.Select(asset => NormalizePath(asset.Path)),
                StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < report.SerializedUsages.Count; i++)
            {
                PropertyEnumUsage usage = report.SerializedUsages[i];
                if (targetPaths.Contains(NormalizePath(usage.AssetPath)))
                    continue;
                plan.BlockingReferences.Add(usage.GetDisplayLabel());
            }

            for (int i = 0; i < report.CodeUsages.Count; i++)
                plan.BlockingReferences.Add(report.CodeUsages[i].GetDisplayLabel());
            for (int i = 0; i < report.ScanWarnings.Count; i++)
                plan.BlockingReferences.Add("[Scan Warning] " + report.ScanWarnings[i]);
        }

        private static void FindReferencingDatabases(
            Type enumType,
            IReadOnlyList<PropertyDeletionAssetTarget> targets,
            List<string> databasePaths,
            out int referenceCount)
        {
            referenceCount = 0;
            if (targets == null || targets.Count == 0)
                return;

            var targetObjects = new HashSet<UnityEngine.Object>();
            for (int i = 0; i < targets.Count; i++)
            {
                UnityEngine.Object target = AssetDatabase.LoadMainAssetAtPath(targets[i].Path);
                if (target != null)
                    targetObjects.Add(target);
            }

            string[] guids = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                ScriptableObject candidate = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                if (!IsDatabaseForEnum(candidate, enumType))
                    continue;

                var serialized = new SerializedObject(candidate);
                SerializedProperty entries = serialized.FindProperty("entries");
                if (entries == null || !entries.isArray)
                    continue;

                int localCount = 0;
                for (int entryIndex = 0; entryIndex < entries.arraySize; entryIndex++)
                {
                    if (targetObjects.Contains(
                            entries.GetArrayElementAtIndex(entryIndex).objectReferenceValue))
                        localCount++;
                }

                if (localCount <= 0)
                    continue;

                databasePaths.Add(NormalizePath(path));
                referenceCount += localCount;
            }
        }

        private static void AddExternalAssetReferenceBlockers(PropertyDeletionPlan plan)
        {
            if (plan.Assets.Count == 0)
                return;

            var targetPaths = new HashSet<string>(
                plan.Assets.Select(asset => NormalizePath(asset.Path)),
                StringComparer.OrdinalIgnoreCase);
            var databasePaths = new HashSet<string>(
                plan.ReferencingDatabasePaths.Select(NormalizePath),
                StringComparer.OrdinalIgnoreCase);
            var blockers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // ScriptableObjects, prefabs, scenes and animation clips are the
            // authored asset types that can realistically hold a serialized
            // reference to a Property SO. Scanning every imported texture,
            // model and package file made this destructive preflight needlessly
            // expensive on large projects.
            var candidatePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddAssetPathsOfType("ScriptableObject", candidatePaths);
            AddAssetPathsOfType("Prefab", candidatePaths);
            AddAssetPathsOfType("Scene", candidatePaths);
            AddAssetPathsOfType("AnimationClip", candidatePaths);
            AddAssetPathsOfType("AnimatorController", candidatePaths);
            string[] allPaths = candidatePaths.OrderBy(path => path).ToArray();

            try
            {
                for (int i = 0; i < allPaths.Length; i++)
                {
                    string path = NormalizePath(allPaths[i]);
                    if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                        targetPaths.Contains(path) || databasePaths.Contains(path) ||
                        AssetDatabase.IsValidFolder(path))
                        continue;

                    if (i % 40 == 0)
                    {
                        EditorUtility.DisplayProgressBar(
                            "Property SO Reference Scan",
                            path,
                            allPaths.Length == 0 ? 1f : (float)i / allPaths.Length);
                    }

                    string[] dependencies;
                    try
                    {
                        dependencies = AssetDatabase.GetDependencies(path, false);
                    }
                    catch
                    {
                        continue;
                    }

                    for (int dependencyIndex = 0;
                         dependencyIndex < dependencies.Length;
                         dependencyIndex++)
                    {
                        if (!targetPaths.Contains(NormalizePath(dependencies[dependencyIndex])))
                            continue;

                        blockers.Add("[Asset Reference] " + path);
                        break;
                    }
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            plan.BlockingReferences.AddRange(blockers.OrderBy(path => path));
        }

        private static void AddAssetPathsOfType(
            string typeName,
            HashSet<string> paths)
        {
            string[] guids = AssetDatabase.FindAssets($"t:{typeName}", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = NormalizePath(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (!string.IsNullOrEmpty(path))
                    paths.Add(path);
            }
        }

        private static int RemoveReferencesFromAllDatabases(
            Type enumType,
            HashSet<ScriptableObject> targets)
        {
            if (targets == null || targets.Count == 0)
                return 0;

            int removed = 0;
            string[] guids = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                ScriptableObject database = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                if (!IsDatabaseForEnum(database, enumType))
                    continue;

                var serialized = new SerializedObject(database);
                serialized.Update();
                SerializedProperty entries = serialized.FindProperty("entries");
                if (entries == null || !entries.isArray)
                    continue;

                bool changed = false;
                for (int entryIndex = entries.arraySize - 1; entryIndex >= 0; entryIndex--)
                {
                    if (!(entries.GetArrayElementAtIndex(entryIndex).objectReferenceValue
                          is ScriptableObject entry) || !targets.Contains(entry))
                        continue;

                    entries.DeleteArrayElementAtIndex(entryIndex);
                    if (entryIndex < entries.arraySize &&
                        entries.GetArrayElementAtIndex(entryIndex).objectReferenceValue == null)
                        entries.DeleteArrayElementAtIndex(entryIndex);
                    removed++;
                    changed = true;
                }

                if (!changed)
                    continue;

                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(database);
                AssetDatabase.SaveAssetIfDirty(database);
            }

            return removed;
        }

        private static bool IsDatabaseForEnum(ScriptableObject candidate, Type enumType)
        {
            return candidate != null &&
                   PropertyDatabaseOverviewModelBuilder.TryResolveDatabaseTypes(
                       candidate.GetType(), out _, out Type candidateEnumType) &&
                   candidateEnumType == enumType;
        }

        private static bool TryLoadPendingJob(
            out PendingDeletionJob job,
            out string error)
        {
            job = null;
            error = null;
            string json = SessionState.GetString(PendingDeletionKey, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                error = "There is no pending Property deletion job.";
                return false;
            }

            try
            {
                job = JsonUtility.FromJson<PendingDeletionJob>(json);
            }
            catch (Exception exception)
            {
                error = "Could not read the pending Property deletion job: " + exception.Message;
                return false;
            }

            if (job == null || string.IsNullOrEmpty(job.enumTypeName) ||
                job.enumMemberNames == null || job.enumValues == null ||
                job.assetGuids == null || job.assetPaths == null)
            {
                error = "The pending Property deletion job is incomplete.";
                return false;
            }

            return true;
        }

        private static string NormalizePath(string path)
        {
            return string.IsNullOrEmpty(path) ? string.Empty : path.Replace('\\', '/');
        }
    }

    [InitializeOnLoad]
    internal static class PropertyDatabaseDeletionBootstrap
    {
        private const int MaxPollFrames = 900;
        private const int PollIntervalFrames = 30;
        private static int remainingFrames;
        private static int intervalFrames;
        private static string lastMessage;

        static PropertyDatabaseDeletionBootstrap()
        {
            BeginPolling();
        }

        internal static void BeginPolling()
        {
            if (!PropertyDatabaseDeletionCoordinator.HasPendingDeletion)
                return;

            remainingFrames = MaxPollFrames;
            intervalFrames = 0;
            lastMessage = null;
            EditorApplication.update -= Poll;
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            if (!PropertyDatabaseDeletionCoordinator.HasPendingDeletion)
            {
                EditorApplication.update -= Poll;
                return;
            }

            if (intervalFrames-- > 0)
                return;
            intervalFrames = PollIntervalFrames;

            if (PropertyDatabaseDeletionCoordinator.TryResumePendingDeletion(out string message))
            {
                Debug.LogFormat("[PropertyDatabaseOverview] {0}", message);
                EditorApplication.update -= Poll;
                return;
            }

            if (!string.Equals(lastMessage, message, StringComparison.Ordinal))
            {
                lastMessage = message;
                Debug.LogWarningFormat("[PropertyDatabaseOverview] {0}", message);
            }

            remainingFrames -= PollIntervalFrames;
            if (remainingFrames > 0)
                return;

            Debug.LogWarning(
                "[PropertyDatabaseOverview] Pending purge is still incomplete. Resolve compilation or asset errors, then use Resume Pending Purge in Developer Mode.");
            EditorApplication.update -= Poll;
        }
    }
}
