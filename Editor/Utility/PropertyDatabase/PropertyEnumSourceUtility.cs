using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.PackageManager;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace JackyUtility
{
    public sealed class PropertyEnumMember
    {
        public string Name { get; internal set; }
        public long Value { get; internal set; }
    }

    public sealed class PropertyEnumSourceInfo
    {
        public Type EnumType { get; internal set; }
        public string AssetPath { get; internal set; }
        public string SourceText { get; internal set; }
        public string SourceHash { get; internal set; }
        public int BodyOpenIndex { get; internal set; }
        public int BodyCloseIndex { get; internal set; }
        public string NewLine { get; internal set; }
        public bool IsEditable { get; internal set; }
        public string EditabilityMessage { get; internal set; }
        public IReadOnlyList<PropertyEnumMember> Members { get; internal set; }
    }

    public enum PropertyEnumUsageKind
    {
        ScriptableObject,
        Prefab,
        Scene,
        Code
    }

    public sealed class PropertyEnumUsage
    {
        public PropertyEnumUsageKind Kind { get; internal set; }
        public string AssetPath { get; internal set; }
        public string ObjectPath { get; internal set; }
        public string PropertyPath { get; internal set; }
        public string MemberName { get; internal set; }
        public long Value { get; internal set; }
        public int LineNumber { get; internal set; }

        public string GetDisplayLabel()
        {
            if (Kind == PropertyEnumUsageKind.Code)
                return $"[Code] {AssetPath}:{LineNumber}  {MemberName}";

            string objectLabel = string.IsNullOrEmpty(ObjectPath) ? string.Empty : $"  {ObjectPath}";
            return $"[{Kind}] {AssetPath}{objectLabel}  {PropertyPath} = {MemberName} ({Value})";
        }
    }

    public sealed class PropertyEnumUsageReport
    {
        public List<PropertyEnumUsage> SerializedUsages { get; } = new List<PropertyEnumUsage>();
        public List<PropertyEnumUsage> CodeUsages { get; } = new List<PropertyEnumUsage>();
        public List<string> ScanWarnings { get; } = new List<string>();
        public int TotalUsageCount => SerializedUsages.Count + CodeUsages.Count;
    }

    /// <summary>
    /// Locates enum declarations through Unity's compilation source map, edits stable
    /// enum members, and scans serialized project data before a member is removed.
    /// </summary>
    public static class PropertyEnumSourceUtility
    {
        public const string ReservedMarker = "PropertySOManager Reserved:";

        private static readonly HashSet<string> CSharpKeywords = new HashSet<string>(StringComparer.Ordinal)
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

        public static bool TryResolve(Type enumType, out PropertyEnumSourceInfo info, out string error)
        {
            info = null;
            error = null;

            if (enumType == null || !enumType.IsEnum)
            {
                error = "The selected Database does not resolve to an enum key type.";
                return false;
            }

            string assemblyName = enumType.Assembly.GetName().Name;
            UnityEditor.Compilation.Assembly compilationAssembly = CompilationPipeline.GetAssemblies()
                .FirstOrDefault(candidate => string.Equals(candidate.name, assemblyName, StringComparison.Ordinal));

            if (compilationAssembly == null)
            {
                error = $"Unity compilation data did not contain assembly '{assemblyName}'.";
                return false;
            }

            var matches = new List<PropertyEnumSourceInfo>();
            string declarationPattern = @"\benum\s+" + Regex.Escape(enumType.Name) + @"\b";

            foreach (string rawPath in compilationAssembly.sourceFiles.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string assetPath = NormalizeAssetPath(rawPath);
                if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath))
                    continue;

                string source;
                try
                {
                    source = File.ReadAllText(assetPath);
                }
                catch
                {
                    continue;
                }

                string masked = MaskNonCode(source);
                MatchCollection declarations = Regex.Matches(masked, declarationPattern);
                foreach (Match declaration in declarations)
                {
                    string containingNamespace = GetNearestNamespace(masked, declaration.Index);
                    string expectedNamespace = enumType.Namespace ?? string.Empty;
                    if (!string.Equals(containingNamespace, expectedNamespace, StringComparison.Ordinal))
                        continue;

                    int openIndex = masked.IndexOf('{', declaration.Index + declaration.Length);
                    if (openIndex < 0)
                        continue;

                    int closeIndex = FindMatchingBrace(masked, openIndex);
                    if (closeIndex < 0)
                        continue;

                    matches.Add(BuildSourceInfo(enumType, assetPath, source, openIndex, closeIndex));
                }
            }

            if (matches.Count == 0)
            {
                error = $"Could not locate the source declaration for enum '{enumType.FullName}'. " +
                        "Enums compiled only from a DLL cannot be edited by this tool.";
                return false;
            }

            if (matches.Count > 1)
            {
                string paths = string.Join("\n", matches.Select(match => "  " + match.AssetPath));
                error = $"More than one source declaration matched '{enumType.FullName}':\n{paths}\n" +
                        "Keep one declaration or move the enum into a uniquely named Key file.";
                return false;
            }

            info = matches[0];
            return true;
        }

        public static bool TryBuildAddedSource(
            PropertyEnumSourceInfo info,
            string batchInput,
            out string updatedSource,
            out string summary,
            out string error)
        {
            updatedSource = null;
            summary = null;
            error = null;

            if (!ValidateEditableInfo(info, out error))
                return false;

            var requests = new List<KeyValuePair<string, long?>>();
            var requestNames = new HashSet<string>(StringComparer.Ordinal);
            string[] lines = (batchInput ?? string.Empty)
                .Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);

            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (line.Length == 0)
                    continue;

                Match match = Regex.Match(line, @"^(?<name>[A-Za-z_][A-Za-z0-9_]*)(?:\s*=\s*(?<value>-?\d+))?$" );
                if (!match.Success)
                {
                    error = $"'{line}' is invalid. Use one 'KeyName' or 'KeyName = number' per line.";
                    return false;
                }

                string name = match.Groups["name"].Value;
                if (CSharpKeywords.Contains(name))
                {
                    error = $"'{name}' is a reserved C# keyword.";
                    return false;
                }

                if (!requestNames.Add(name))
                {
                    error = $"'{name}' appears more than once in the batch.";
                    return false;
                }

                long explicitValue;
                long? requestedValue = match.Groups["value"].Success
                    ? (long.TryParse(match.Groups["value"].Value, out explicitValue) ? explicitValue : (long?)null)
                    : null;

                if (match.Groups["value"].Success && !requestedValue.HasValue)
                {
                    error = $"The value in '{line}' is outside the supported 64-bit range.";
                    return false;
                }

                requests.Add(new KeyValuePair<string, long?>(name, requestedValue));
            }

            if (requests.Count == 0)
            {
                error = "Enter at least one enum key.";
                return false;
            }

            var occupiedNames = new HashSet<string>(info.Members.Select(member => member.Name), StringComparer.Ordinal);
            var occupiedValues = new HashSet<long>(info.Members.Select(member => member.Value));
            foreach (ReservedValue reserved in ReadReservedValues(info.SourceText, info.BodyOpenIndex, info.BodyCloseIndex))
            {
                occupiedNames.Add(reserved.Name);
                occupiedValues.Add(reserved.Value);
            }

            long minValue;
            long maxValue;
            if (!TryGetUnderlyingRange(info.EnumType, out minValue, out maxValue, out error))
                return false;

            long nextValue = occupiedValues.Count == 0 ? 1 : occupiedValues.Max() + 1;
            var additions = new List<PropertyEnumMember>();
            foreach (KeyValuePair<string, long?> request in requests)
            {
                if (occupiedNames.Contains(request.Key))
                {
                    error = $"'{request.Key}' already exists or is reserved by a removed key.";
                    return false;
                }

                long value = request.Value ?? FindNextAvailableValue(occupiedValues, ref nextValue, maxValue);
                if (value == 0)
                {
                    error = "Value 0 is reserved for the empty/default enum key.";
                    return false;
                }

                if (value < minValue || value > maxValue)
                {
                    error = $"Value {value} does not fit enum underlying type {Enum.GetUnderlyingType(info.EnumType).Name}.";
                    return false;
                }

                if (!occupiedValues.Add(value))
                {
                    error = $"Value {value} is already used or reserved.";
                    return false;
                }

                occupiedNames.Add(request.Key);
                if (value >= nextValue && value < long.MaxValue)
                    nextValue = value + 1;

                additions.Add(new PropertyEnumMember { Name = request.Key, Value = value });
            }

            int insertionIndex = FindLineStart(info.SourceText, info.BodyCloseIndex);
            string closingIndent = info.SourceText.Substring(insertionIndex, info.BodyCloseIndex - insertionIndex);
            Match indentMatch = Regex.Match(closingIndent, @"^[ \t]*");
            string memberIndent = indentMatch.Value + "    ";
            string insertion = string.Join(info.NewLine, additions.Select(member =>
                $"{memberIndent}{member.Name} = {member.Value},")) + info.NewLine;

            updatedSource = info.SourceText.Insert(insertionIndex, insertion);
            summary = string.Join("\n", additions.Select(member => $"{member.Name} = {member.Value}"));
            return true;
        }

        public static bool TryBuildRemovedSource(
            PropertyEnumSourceInfo info,
            IEnumerable<string> memberNames,
            out string updatedSource,
            out string summary,
            out string error)
        {
            updatedSource = null;
            summary = null;
            error = null;

            if (!ValidateEditableInfo(info, out error))
                return false;

            var selectedNames = new HashSet<string>(memberNames ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            if (selectedNames.Count == 0)
            {
                error = "Select at least one enum key to remove.";
                return false;
            }

            var membersByName = info.Members.ToDictionary(member => member.Name, StringComparer.Ordinal);
            var replacements = new List<SourceReplacement>();
            string masked = MaskNonCode(info.SourceText);

            foreach (string name in selectedNames)
            {
                PropertyEnumMember member;
                if (!membersByName.TryGetValue(name, out member))
                {
                    error = $"'{name}' is no longer present in {info.EnumType.Name}. Refresh the source and try again.";
                    return false;
                }

                if (member.Value == 0)
                {
                    error = $"'{name}' has value 0 and is protected as the empty/default key.";
                    return false;
                }

                int lineStart;
                int lineEnd;
                string indent;
                if (!TryFindSimpleMemberLine(masked, info.BodyOpenIndex, info.BodyCloseIndex, name,
                        out lineStart, out lineEnd, out indent))
                {
                    error = $"'{name}' is not written as one enum member per line. " +
                            "This source cannot be changed safely by the automatic remover.";
                    return false;
                }

                string replacement = $"{indent}// {ReservedMarker} {name} = {member.Value}{info.NewLine}";
                replacements.Add(new SourceReplacement(lineStart, lineEnd, replacement));
            }

            updatedSource = info.SourceText;
            foreach (SourceReplacement replacement in replacements.OrderByDescending(item => item.Start))
                updatedSource = updatedSource.Remove(replacement.Start, replacement.End - replacement.Start)
                    .Insert(replacement.Start, replacement.Text);

            summary = string.Join("\n", selectedNames
                .OrderBy(name => membersByName[name].Value)
                .Select(name => $"{name} = {membersByName[name].Value}"));
            return true;
        }

        public static bool TryWriteSource(PropertyEnumSourceInfo info, string updatedSource, out string error)
        {
            error = null;
            if (!ValidateEditableInfo(info, out error))
                return false;

            string currentSource;
            try
            {
                currentSource = File.ReadAllText(info.AssetPath);
            }
            catch (Exception exception)
            {
                error = $"Could not read '{info.AssetPath}': {exception.Message}";
                return false;
            }

            if (!string.Equals(ComputeHash(currentSource), info.SourceHash, StringComparison.Ordinal))
            {
                error = "The enum source changed after it was scanned. Refresh the Database selection and try again.";
                return false;
            }

            if (string.Equals(currentSource, updatedSource, StringComparison.Ordinal))
            {
                error = "The generated enum source is unchanged.";
                return false;
            }

            if (!AssetDatabase.MakeEditable(info.AssetPath))
            {
                error = $"Unity could not make '{info.AssetPath}' editable.";
                return false;
            }

            try
            {
                byte[] originalBytes = File.ReadAllBytes(info.AssetPath);
                bool hasUtf8Bom = originalBytes.Length >= 3 && originalBytes[0] == 0xEF &&
                                  originalBytes[1] == 0xBB && originalBytes[2] == 0xBF;
                File.WriteAllText(info.AssetPath, updatedSource, new UTF8Encoding(hasUtf8Bom));
                AssetDatabase.ImportAsset(info.AssetPath, ImportAssetOptions.ForceUpdate);
                return true;
            }
            catch (Exception exception)
            {
                error = $"Could not write '{info.AssetPath}': {exception.Message}";
                return false;
            }
        }

        public static PropertyEnumUsageReport ScanUsages(
            Type enumType,
            IEnumerable<string> memberNames,
            string enumSourcePath)
        {
            var report = new PropertyEnumUsageReport();
            if (enumType == null || !enumType.IsEnum)
            {
                report.ScanWarnings.Add("The requested key type is not an enum.");
                return report;
            }

            Dictionary<long, string> selectedValues = BuildSelectedValueMap(enumType, memberNames);
            if (selectedValues.Count == 0)
                return report;

            try
            {
                ScanScriptableObjects(enumType, selectedValues, report, false, 0);
                ScanPrefabs(enumType, selectedValues, report, false, 0);
                ScanScenes(enumType, selectedValues, report);
                ScanCode(enumType, selectedValues.Values, enumSourcePath, report);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            return report;
        }

        public static bool TryReplaceSerializedUsages(
            Type enumType,
            IEnumerable<string> memberNames,
            long replacementValue,
            out int replacementCount,
            out string error)
        {
            replacementCount = 0;
            error = null;
            Dictionary<long, string> selectedValues = BuildSelectedValueMap(enumType, memberNames);
            if (selectedValues.Count == 0)
            {
                error = "No valid enum members were selected.";
                return false;
            }

            if (selectedValues.ContainsKey(replacementValue))
            {
                error = "The replacement key is also selected for removal.";
                return false;
            }

            try
            {
                replacementCount += ScanScriptableObjects(enumType, selectedValues, null, true, replacementValue);
                replacementCount += ScanPrefabs(enumType, selectedValues, null, true, replacementValue);
                replacementCount += ReplaceSceneUsages(enumType, selectedValues, replacementValue);
                AssetDatabase.SaveAssets();
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static PropertyEnumSourceInfo BuildSourceInfo(
            Type enumType,
            string assetPath,
            string source,
            int openIndex,
            int closeIndex)
        {
            bool editable = true;
            string message = "Ready";

            if (enumType.GetCustomAttributes(typeof(FlagsAttribute), false).Length > 0)
            {
                editable = false;
                message = "[Flags] enums are not supported by the Property key editor.";
            }
            else if (Regex.IsMatch(source.Substring(openIndex + 1, closeIndex - openIndex - 1), @"(?m)^\s*#"))
            {
                editable = false;
                message = "Conditional compilation directives inside the enum body are not supported.";
            }
            else if (assetPath.StartsWith("Packages/", StringComparison.OrdinalIgnoreCase))
            {
                UnityEditor.PackageManager.PackageInfo package =
                    UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
                if (package == null || (package.source != PackageSource.Local && package.source != PackageSource.Embedded))
                {
                    editable = false;
                    message = "Only Local or Embedded package source files can be edited.";
                }
            }

            if (editable)
            {
                FileInfo file = new FileInfo(assetPath);
                if (file.Exists && file.IsReadOnly)
                {
                    editable = false;
                    message = "The enum source file is read-only.";
                }
            }

            string[] names = Enum.GetNames(enumType);
            var members = new List<PropertyEnumMember>(names.Length);
            for (int index = 0; index < names.Length; index++)
            {
                object value = Enum.Parse(enumType, names[index]);
                members.Add(new PropertyEnumMember
                {
                    Name = names[index],
                    Value = Convert.ToInt64(value)
                });
            }

            return new PropertyEnumSourceInfo
            {
                EnumType = enumType,
                AssetPath = assetPath,
                SourceText = source,
                SourceHash = ComputeHash(source),
                BodyOpenIndex = openIndex,
                BodyCloseIndex = closeIndex,
                NewLine = source.Contains("\r\n") ? "\r\n" : "\n",
                IsEditable = editable,
                EditabilityMessage = message,
                Members = members
            };
        }

        private static bool ValidateEditableInfo(PropertyEnumSourceInfo info, out string error)
        {
            if (info == null)
            {
                error = "No enum source is resolved.";
                return false;
            }

            if (!info.IsEditable)
            {
                error = info.EditabilityMessage;
                return false;
            }

            error = null;
            return true;
        }

        private static long FindNextAvailableValue(HashSet<long> occupiedValues, ref long nextValue, long maxValue)
        {
            if (nextValue < 1)
                nextValue = 1;

            while (occupiedValues.Contains(nextValue) && nextValue < maxValue)
                nextValue++;

            return nextValue;
        }

        private static bool TryGetUnderlyingRange(Type enumType, out long min, out long max, out string error)
        {
            error = null;
            switch (Type.GetTypeCode(Enum.GetUnderlyingType(enumType)))
            {
                case TypeCode.SByte: min = sbyte.MinValue; max = sbyte.MaxValue; return true;
                case TypeCode.Byte: min = byte.MinValue; max = byte.MaxValue; return true;
                case TypeCode.Int16: min = short.MinValue; max = short.MaxValue; return true;
                case TypeCode.UInt16: min = ushort.MinValue; max = ushort.MaxValue; return true;
                case TypeCode.Int32: min = int.MinValue; max = int.MaxValue; return true;
                case TypeCode.UInt32: min = 0; max = int.MaxValue; return true;
                case TypeCode.Int64: min = int.MinValue; max = int.MaxValue; return true;
                default:
                    min = 0;
                    max = 0;
                    error = $"Underlying type {Enum.GetUnderlyingType(enumType).Name} is not supported.";
                    return false;
            }
        }

        private static Dictionary<long, string> BuildSelectedValueMap(Type enumType, IEnumerable<string> memberNames)
        {
            var result = new Dictionary<long, string>();
            if (enumType == null || !enumType.IsEnum)
                return result;

            foreach (string name in memberNames ?? Enumerable.Empty<string>())
            {
                if (!Enum.IsDefined(enumType, name))
                    continue;
                long value = Convert.ToInt64(Enum.Parse(enumType, name));
                result[value] = name;
            }
            return result;
        }

        private static int ScanScriptableObjects(
            Type enumType,
            Dictionary<long, string> selectedValues,
            PropertyEnumUsageReport report,
            bool replace,
            long replacementValue)
        {
            string[] paths = AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            int changed = 0;

            for (int index = 0; index < paths.Length; index++)
            {
                EditorUtility.DisplayProgressBar("Property Enum Usage Scan", "ScriptableObjects", Progress(index, paths.Length, 0f, 0.3f));
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(paths[index]))
                {
                    if (!(asset is ScriptableObject))
                        continue;
                    changed += InspectSerializedObject(asset, paths[index], asset.name,
                        PropertyEnumUsageKind.ScriptableObject, enumType, selectedValues, report, replace, replacementValue);
                }
            }

            return changed;
        }

        private static int ScanPrefabs(
            Type enumType,
            Dictionary<long, string> selectedValues,
            PropertyEnumUsageReport report,
            bool replace,
            long replacementValue)
        {
            HashSet<string> componentScriptGuids = FindComponentScriptGuids(enumType);
            if (componentScriptGuids.Count == 0)
                return 0;

            string[] paths = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            int changed = 0;

            for (int index = 0; index < paths.Length; index++)
            {
                EditorUtility.DisplayProgressBar("Property Enum Usage Scan", "Prefabs", Progress(index, paths.Length, 0.3f, 0.3f));
                if (!AssetFileReferencesAnyScript(paths[index], componentScriptGuids))
                    continue;

                GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(paths[index]);
                if (root == null)
                    continue;

                int prefabChanges = 0;
                foreach (Component component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component == null)
                        continue;
                    prefabChanges += InspectSerializedObject(component, paths[index], GetObjectPath(component),
                        PropertyEnumUsageKind.Prefab, enumType, selectedValues, report, replace, replacementValue);
                }

                if (replace && prefabChanges > 0)
                    PrefabUtility.SavePrefabAsset(root);
                changed += prefabChanges;
            }

            return changed;
        }

        private static void ScanScenes(
            Type enumType,
            Dictionary<long, string> selectedValues,
            PropertyEnumUsageReport report)
        {
            HashSet<string> componentScriptGuids = FindComponentScriptGuids(enumType);
            if (componentScriptGuids.Count == 0)
                return;

            string[] paths = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            for (int index = 0; index < paths.Length; index++)
            {
                EditorUtility.DisplayProgressBar("Property Enum Usage Scan", "Scenes", Progress(index, paths.Length, 0.6f, 0.2f));
                if (!AssetFileReferencesAnyScript(paths[index], componentScriptGuids))
                    continue;

                Scene previewScene = default(Scene);
                try
                {
                    previewScene = EditorSceneManager.OpenPreviewScene(paths[index]);
                    foreach (GameObject root in previewScene.GetRootGameObjects())
                    {
                        foreach (Component component in root.GetComponentsInChildren<Component>(true))
                        {
                            if (component == null)
                                continue;
                            InspectSerializedObject(component, paths[index], GetObjectPath(component),
                                PropertyEnumUsageKind.Scene, enumType, selectedValues, report, false, 0);
                        }
                    }
                }
                catch (Exception exception)
                {
                    report.ScanWarnings.Add($"Could not scan scene '{paths[index]}': {exception.Message}");
                }
                finally
                {
                    if (previewScene.IsValid())
                        EditorSceneManager.ClosePreviewScene(previewScene);
                }
            }
        }

        private static int ReplaceSceneUsages(
            Type enumType,
            Dictionary<long, string> selectedValues,
            long replacementValue)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                throw new OperationCanceledException("Scene saving was cancelled. No enum source changes were made.");

            SceneSetup[] originalSetup = EditorSceneManager.GetSceneManagerSetup();
            HashSet<string> componentScriptGuids = FindComponentScriptGuids(enumType);
            if (componentScriptGuids.Count == 0)
                return 0;

            string[] paths = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            int changed = 0;

            try
            {
                for (int index = 0; index < paths.Length; index++)
                {
                    EditorUtility.DisplayProgressBar("Replacing Property Enum References", "Scenes", Progress(index, paths.Length, 0.7f, 0.3f));
                    if (!AssetFileReferencesAnyScript(paths[index], componentScriptGuids))
                        continue;

                    Scene scene = SceneManager.GetSceneByPath(paths[index]);
                    bool wasAlreadyLoaded = scene.IsValid() && scene.isLoaded;
                    if (!wasAlreadyLoaded)
                        scene = EditorSceneManager.OpenScene(paths[index], OpenSceneMode.Additive);
                    int sceneChanges = 0;
                    foreach (GameObject root in scene.GetRootGameObjects())
                    {
                        foreach (Component component in root.GetComponentsInChildren<Component>(true))
                        {
                            if (component == null)
                                continue;
                            sceneChanges += InspectSerializedObject(component, paths[index], GetObjectPath(component),
                                PropertyEnumUsageKind.Scene, enumType, selectedValues, null, true, replacementValue);
                        }
                    }

                    if (sceneChanges > 0)
                    {
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                    }
                    changed += sceneChanges;
                    if (!wasAlreadyLoaded)
                        EditorSceneManager.CloseScene(scene, true);
                }
            }
            finally
            {
                EditorSceneManager.RestoreSceneManagerSetup(originalSetup);
            }

            return changed;
        }

        private static HashSet<string> FindComponentScriptGuids(Type enumType)
        {
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] scriptGuids = AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets" });
            foreach (string guid in scriptGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                Type scriptType = script == null ? null : script.GetClass();
                if (scriptType == null || !typeof(MonoBehaviour).IsAssignableFrom(scriptType))
                    continue;
                if (SerializedTypeContainsEnum(scriptType, enumType, new HashSet<Type>(), 0))
                    result.Add(guid);
            }
            return result;
        }

        private static bool SerializedTypeContainsEnum(
            Type inspectedType,
            Type enumType,
            HashSet<Type> visited,
            int depth)
        {
            if (inspectedType == null || depth > 6 || !visited.Add(inspectedType))
                return false;

            for (Type current = inspectedType;
                 current != null && current != typeof(MonoBehaviour) && current != typeof(ScriptableObject);
                 current = current.BaseType)
            {
                FieldInfo[] fields = current.GetFields(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                foreach (FieldInfo field in fields)
                {
                    if (!IsUnitySerializedField(field))
                        continue;

                    Type fieldType = field.FieldType;
                    if (fieldType == enumType)
                        return true;

                    Type elementType = GetCollectionElementType(fieldType);
                    if (elementType != null)
                        fieldType = elementType;

                    if (fieldType == enumType)
                        return true;
                    if (fieldType == typeof(string) || fieldType.IsPrimitive || fieldType.IsEnum ||
                        typeof(UnityEngine.Object).IsAssignableFrom(fieldType) || !fieldType.IsSerializable)
                        continue;

                    if (SerializedTypeContainsEnum(fieldType, enumType, visited, depth + 1))
                        return true;
                }
            }

            // This is a recursion-path guard, not a global "already inspected" cache.
            // The same serializable helper type can legitimately occur in multiple branches.
            visited.Remove(inspectedType);
            return false;
        }

        private static bool IsUnitySerializedField(FieldInfo field)
        {
            if (field.IsStatic || field.IsNotSerialized)
                return false;
            return field.IsPublic || field.GetCustomAttributes(typeof(SerializeField), true).Length > 0 ||
                   field.GetCustomAttributes(typeof(SerializeReference), true).Length > 0;
        }

        private static bool AssetFileReferencesAnyScript(string assetPath, HashSet<string> scriptGuids)
        {
            string source;
            try { source = File.ReadAllText(assetPath); }
            catch { return true; }

            foreach (string guid in scriptGuids)
                if (source.IndexOf("guid: " + guid, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        private static int InspectSerializedObject(
            UnityEngine.Object target,
            string assetPath,
            string objectPath,
            PropertyEnumUsageKind kind,
            Type enumType,
            Dictionary<long, string> selectedValues,
            PropertyEnumUsageReport report,
            bool replace,
            long replacementValue)
        {
            SerializedObject serialized;
            try
            {
                serialized = new SerializedObject(target);
            }
            catch
            {
                return 0;
            }

            SerializedProperty property = serialized.GetIterator();
            bool enterChildren = true;
            int changed = 0;
            while (property.NextVisible(enterChildren))
            {
                enterChildren = true;
                if (property.propertyType != SerializedPropertyType.Enum)
                    continue;

                Type propertyType = ResolveSerializedPropertyType(target.GetType(), property.propertyPath);
                if (propertyType != enumType)
                    continue;

                long value = property.intValue;
                string memberName;
                if (!selectedValues.TryGetValue(value, out memberName))
                    continue;

                if (replace)
                {
                    property.intValue = checked((int)replacementValue);
                    changed++;
                }
                else if (report != null)
                {
                    report.SerializedUsages.Add(new PropertyEnumUsage
                    {
                        Kind = kind,
                        AssetPath = assetPath,
                        ObjectPath = objectPath,
                        PropertyPath = property.propertyPath,
                        MemberName = memberName,
                        Value = value
                    });
                }
            }

            if (replace && changed > 0)
            {
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(target);
            }
            return changed;
        }

        private static void ScanCode(
            Type enumType,
            IEnumerable<string> memberNames,
            string enumSourcePath,
            PropertyEnumUsageReport report)
        {
            string typeNamePattern = string.IsNullOrEmpty(enumType.Namespace)
                ? Regex.Escape(enumType.Name)
                : @"(?:" + Regex.Escape(enumType.Name) + "|" + Regex.Escape(enumType.FullName) + @")";
            string[] names = memberNames.Distinct(StringComparer.Ordinal).ToArray();
            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            UnityEditor.Compilation.Assembly[] assemblies = CompilationPipeline.GetAssemblies();
            int totalFiles = assemblies.Sum(assembly => assembly.sourceFiles.Length);
            int currentFile = 0;
            foreach (UnityEditor.Compilation.Assembly assembly in assemblies)
            {
                foreach (string rawPath in assembly.sourceFiles)
                {
                    currentFile++;
                    string path = NormalizeAssetPath(rawPath);
                    if (!visited.Add(path) || string.Equals(path, enumSourcePath, StringComparison.OrdinalIgnoreCase) ||
                        !File.Exists(path))
                        continue;

                    EditorUtility.DisplayProgressBar("Property Enum Usage Scan", "C# references", Progress(currentFile, totalFiles, 0.8f, 0.2f));
                    string source;
                    try { source = File.ReadAllText(path); }
                    catch { continue; }

                    // Most project/package files cannot contain a reference to this enum.
                    // Avoid the more expensive comment/string masking and regex pass for them.
                    if (source.IndexOf(enumType.Name, StringComparison.Ordinal) < 0 ||
                        !names.Any(name => source.IndexOf(name, StringComparison.Ordinal) >= 0))
                        continue;

                    string masked = MaskNonCode(source);

                    foreach (string memberName in names)
                    {
                        string pattern = @"\b" + typeNamePattern + @"\s*\.\s*" + Regex.Escape(memberName) + @"\b";
                        foreach (Match match in Regex.Matches(masked, pattern))
                        {
                            report.CodeUsages.Add(new PropertyEnumUsage
                            {
                                Kind = PropertyEnumUsageKind.Code,
                                AssetPath = path,
                                MemberName = memberName,
                                LineNumber = GetLineNumber(masked, match.Index)
                            });
                        }
                    }
                }
            }
        }

        private static Type ResolveSerializedPropertyType(Type rootType, string propertyPath)
        {
            Type currentType = rootType;
            string[] segments = propertyPath.Split('.');
            for (int index = 0; index < segments.Length; index++)
            {
                string segment = segments[index];
                if (segment == "Array" && index + 1 < segments.Length && segments[index + 1].StartsWith("data[", StringComparison.Ordinal))
                {
                    currentType = GetCollectionElementType(currentType);
                    index++;
                    if (currentType == null)
                        return null;
                    continue;
                }

                FieldInfo field = FindField(currentType, segment);
                if (field == null)
                    return null;
                currentType = field.FieldType;
            }
            return currentType;
        }

        private static FieldInfo FindField(Type type, string fieldName)
        {
            while (type != null)
            {
                FieldInfo field = type.GetField(fieldName,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null)
                    return field;
                type = type.BaseType;
            }
            return null;
        }

        private static Type GetCollectionElementType(Type collectionType)
        {
            if (collectionType == null)
                return null;
            if (collectionType.IsArray)
                return collectionType.GetElementType();
            if (collectionType.IsGenericType && collectionType.GetGenericTypeDefinition() == typeof(List<>))
                return collectionType.GetGenericArguments()[0];
            return null;
        }

        private static bool TryFindSimpleMemberLine(
            string masked,
            int bodyOpen,
            int bodyClose,
            string memberName,
            out int lineStart,
            out int lineEnd,
            out string indent)
        {
            lineStart = -1;
            lineEnd = -1;
            indent = string.Empty;
            int cursor = FindLineStart(masked, bodyOpen + 1);
            while (cursor < bodyClose)
            {
                int end = FindLineEndIncludingNewLine(masked, cursor);
                int contentEnd = end;
                while (contentEnd > cursor && (masked[contentEnd - 1] == '\r' || masked[contentEnd - 1] == '\n'))
                    contentEnd--;
                string line = masked.Substring(cursor, contentEnd - cursor);
                Match match = Regex.Match(line, @"^(?<indent>[ \t]*)" + Regex.Escape(memberName) + @"\s*(?:=|,|$)");
                if (match.Success)
                {
                    lineStart = cursor;
                    lineEnd = end;
                    indent = match.Groups["indent"].Value;
                    return true;
                }
                cursor = end;
            }
            return false;
        }

        private static IEnumerable<ReservedValue> ReadReservedValues(string source, int bodyOpen, int bodyClose)
        {
            string body = source.Substring(bodyOpen + 1, bodyClose - bodyOpen - 1);
            string pattern = Regex.Escape(ReservedMarker) + @"\s*(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*=\s*(?<value>-?\d+)";
            foreach (Match match in Regex.Matches(body, pattern))
            {
                long value;
                if (long.TryParse(match.Groups["value"].Value, out value))
                    yield return new ReservedValue(match.Groups["name"].Value, value);
            }
        }

        private static string NormalizeAssetPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return null;

            string normalized = path.Replace('\\', '/');
            if (!Path.IsPathRooted(normalized))
                return normalized;

            string projectRoot = Directory.GetParent(Application.dataPath).FullName.Replace('\\', '/').TrimEnd('/');
            if (normalized.StartsWith(projectRoot + "/", StringComparison.OrdinalIgnoreCase))
                return normalized.Substring(projectRoot.Length + 1);
            return normalized;
        }

        private static string GetNearestNamespace(string maskedSource, int declarationIndex)
        {
            if (declarationIndex <= 0)
                return string.Empty;

            string prefix = maskedSource.Substring(0, declarationIndex);
            MatchCollection matches = Regex.Matches(prefix,
                @"\bnamespace\s+(?<name>[A-Za-z_][A-Za-z0-9_.]*)\s*(?:\{|;)");
            return matches.Count == 0
                ? string.Empty
                : matches[matches.Count - 1].Groups["name"].Value;
        }

        private static string MaskNonCode(string source)
        {
            var chars = source.ToCharArray();
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inChar = false;
            bool verbatimString = false;
            bool escape = false;

            for (int index = 0; index < chars.Length; index++)
            {
                char current = chars[index];
                char next = index + 1 < chars.Length ? chars[index + 1] : '\0';

                if (inLineComment)
                {
                    if (current == '\n') inLineComment = false;
                    else if (current != '\r') chars[index] = ' ';
                    continue;
                }
                if (inBlockComment)
                {
                    if (current == '*' && next == '/')
                    {
                        chars[index] = chars[index + 1] = ' ';
                        index++;
                        inBlockComment = false;
                    }
                    else if (current != '\r' && current != '\n') chars[index] = ' ';
                    continue;
                }
                if (inString)
                {
                    if (verbatimString && current == '"' && next == '"')
                    {
                        chars[index] = chars[index + 1] = ' ';
                        index++;
                        continue;
                    }
                    bool closes = current == '"' && (verbatimString || !escape);
                    if (current != '\r' && current != '\n') chars[index] = ' ';
                    if (closes) inString = false;
                    escape = !verbatimString && current == '\\' && !escape;
                    if (current != '\\') escape = false;
                    continue;
                }
                if (inChar)
                {
                    bool closes = current == '\'' && !escape;
                    if (current != '\r' && current != '\n') chars[index] = ' ';
                    if (closes) inChar = false;
                    escape = current == '\\' && !escape;
                    if (current != '\\') escape = false;
                    continue;
                }

                if (current == '/' && next == '/')
                {
                    chars[index] = chars[index + 1] = ' ';
                    index++;
                    inLineComment = true;
                }
                else if (current == '/' && next == '*')
                {
                    chars[index] = chars[index + 1] = ' ';
                    index++;
                    inBlockComment = true;
                }
                else if (current == '@' && next == '"')
                {
                    chars[index] = chars[index + 1] = ' ';
                    index++;
                    inString = true;
                    verbatimString = true;
                }
                else if (current == '"')
                {
                    chars[index] = ' ';
                    inString = true;
                    verbatimString = false;
                    escape = false;
                }
                else if (current == '\'')
                {
                    chars[index] = ' ';
                    inChar = true;
                    escape = false;
                }
            }
            return new string(chars);
        }

        private static int FindMatchingBrace(string maskedSource, int openIndex)
        {
            int depth = 0;
            for (int index = openIndex; index < maskedSource.Length; index++)
            {
                if (maskedSource[index] == '{') depth++;
                else if (maskedSource[index] == '}')
                {
                    depth--;
                    if (depth == 0) return index;
                }
            }
            return -1;
        }

        private static int FindLineStart(string source, int index)
        {
            int start = Mathf.Clamp(index, 0, source.Length);
            while (start > 0 && source[start - 1] != '\n' && source[start - 1] != '\r')
                start--;
            return start;
        }

        private static int FindLineEndIncludingNewLine(string source, int start)
        {
            int end = start;
            while (end < source.Length && source[end] != '\r' && source[end] != '\n')
                end++;
            if (end < source.Length && source[end] == '\r') end++;
            if (end < source.Length && source[end] == '\n') end++;
            return end;
        }

        private static int GetLineNumber(string source, int index)
        {
            int line = 1;
            for (int cursor = 0; cursor < index && cursor < source.Length; cursor++)
                if (source[cursor] == '\n') line++;
            return line;
        }

        private static string GetObjectPath(Component component)
        {
            string path = component.gameObject.name;
            Transform current = component.transform.parent;
            while (current != null)
            {
                path = current.name + "/" + path;
                current = current.parent;
            }
            return path + " (" + component.GetType().Name + ")";
        }

        private static float Progress(int index, int count, float offset, float range)
        {
            return offset + (count <= 0 ? 0f : Mathf.Clamp01(index / (float)count) * range);
        }

        private static string ComputeHash(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? string.Empty));
                return BitConverter.ToString(bytes).Replace("-", string.Empty);
            }
        }

        private sealed class ReservedValue
        {
            public ReservedValue(string name, long value) { Name = name; Value = value; }
            public string Name { get; }
            public long Value { get; }
        }

        private sealed class SourceReplacement
        {
            public SourceReplacement(int start, int end, string text) { Start = start; End = end; Text = text; }
            public int Start { get; }
            public int End { get; }
            public string Text { get; }
        }
    }
}
