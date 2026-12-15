using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEditor.PackageManager;
using Package = UnityEditor.PackageManager.PackageInfo;

namespace Abyss.Toolkit.Editor
{
    public static class ProjectAgentGuide
    {
        public const string Begin = "<!-- ABYSS_TOOLKIT_BEGIN -->";
        public const string End = "<!-- ABYSS_TOOLKIT_END -->";
        static readonly UTF8Encoding Utf8 = new(false, true);
        public static string FilePath => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "AGENTS.md");
        public static Package Installed => Package.FindForAssetPath(ToolkitModuleDatabase.Root + "package.json");

        public static string Merge(string original, string body)
        {
            int first = original.IndexOf(Begin, StringComparison.Ordinal);
            int last = original.IndexOf(End, StringComparison.Ordinal);
            string nl = original.Contains("\r\n") ? "\r\n" : "\n";
            if (body.Contains(Begin) || body.Contains(End)) throw new InvalidDataException("Nested markers in generated text.");
            string block = Begin + nl + body.Trim().Replace("\r\n", "\n").Replace("\n", nl) + nl + End;
            if (first < 0 && last < 0)
                return original + (original.Length == 0 ? "" : original.EndsWith("\n") ? nl : nl + nl) + block + nl;
            if (first < 0 || last < first || original.LastIndexOf(Begin, StringComparison.Ordinal) != first
                || original.LastIndexOf(End, StringComparison.Ordinal) != last
                || !Standalone(original, first, Begin) || !Standalone(original, last, End))
                throw new InvalidDataException("AGENTS.md 标记残缺、重复或位置异常。请先核对原文件。");
            return original.Substring(0, first) + block + original.Substring(last + End.Length);
        }

        static bool Standalone(string text, int start, string marker)
        {
            int end = start + marker.Length;
            return (start == 0 || text[start - 1] == '\n' || (start == 1 && text[0] == '\uFEFF'))
                && (end == text.Length || text[end] == '\n' || (text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n'));
        }

        internal static string Generate(bool workflow, bool index, bool systems)
        {
            var pkg = Installed ?? throw new InvalidOperationException("找不到 com.abyss.packages");
            var text = new StringBuilder();
            text.AppendLine("## AbyssToolKit integration").AppendLine();
            text.AppendLine("Generated for `com.abyss.packages` " + pkg.version + ". Read the installed package's `AGENTS.md` first. Follow this project's specific rules for game behavior.");
            text.AppendLine("Use Unity PackageInfo.resolvedPath for `Packages/com.abyss.packages`. Outside Unity check the embedded folder, then resolve the `file:` dependency in `Packages/manifest.json` relative to Packages or by absolute path. For Git match `Packages/packages-lock.json` to the installed `Library/PackageCache/com.abyss.packages@*` package. Verify package.json name and version. Never edit the cache.");
            if (workflow)
            {
                text.AppendLine().AppendLine("Read `Docs/Agents/DevelopmentPatterns.md` and the relevant module guides. Check existing project assets and Toolkit APIs first, then configuration, interfaces, events, inheritance or Prefab Variants, project adapters and finally new systems.");
                text.AppendLine("For significant features explain reuse, new work, ownership, alternatives and checks before implementing. Respect the user's decision to discuss first or proceed directly.");
            }
            if (index)
            {
                text.AppendLine().AppendLine("Use `Docs/Agents/Architecture.md` for ownership and `Docs/Agents/Validation.md` for verification. Module guides under `Docs/Agents/` include");
                var catalog = AssetDatabase.LoadAssetAtPath<ToolkitModuleDatabase>(ToolkitModuleDatabase.Path);
                if (!catalog) throw new InvalidDataException("Toolkit catalog missing.");
                text.AppendLine(string.Join(", ", catalog.Entries.Where(m => m).Select(m => "`" + m.StringKey + ".md`").OrderBy(x => x, StringComparer.Ordinal)) + ".");
            }
            if (systems)
            {
                text.AppendLine().AppendLine("### Project service references").AppendLine();
                text.AppendLine("Reuse the project's GameSystemSingleton Variant in each launch scene. Register game databases in PropertyDatabaseManager.allDatabases. Check scene ownership before adding persistent services.");
                foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })
                             .Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x, StringComparer.Ordinal))
                {
                    if (!AssetDatabase.GetDependencies(path, false).Contains(ToolkitModuleDatabase.Root + "Others/Utility/GameSystem/Prefabs/GameSystemSingleton.prefab")) continue;
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (!go || !go.TryGetComponent<MyGameSystem>(out var system)) continue;
                    text.AppendLine("- `" + path + "`");
                    if (system.managedServices)
                        foreach (var type in system.managedServices.GetComponentsInChildren<MonoBehaviour>(true)
                                     .Where(c => c && (c.GetType().Name.EndsWith("Manager") || c.transform.parent == system.managedServices.transform))
                                     .Select(c => c.GetType().Name).Distinct().OrderBy(x => x, StringComparer.Ordinal))
                            text.AppendLine("  - `" + type + "`");
                }
            }
            return text.ToString();
        }

        internal static string Read(string path)
        {
            // Keep the UTF-8 preamble in the string so existing bytes round-trip.
            return File.Exists(path) ? Utf8.GetString(File.ReadAllBytes(path)) : "";
        }

        internal static void Apply(string path, string expected, string body)
        {
            if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("AGENTS.md is a link. Review the target before editing.");
            if (Read(path) != expected) throw new IOException("文件已变更，请重新预览。");
            var result = Merge(expected, body);
            if (expected == result) return;
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, result, Utf8);
                if (Read(path) != expected) throw new IOException("文件已变更，请重新预览。");
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    internal sealed class AgentSetupPanel
    {
        bool workflow = true, index = true, systems = true;
        string original, body, preview, message, status;
        Vector2 scroll;
        public void Draw()
        {
            EditorGUILayout.LabelField("AI Integration", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Toolkit", ProjectAgentGuide.Installed?.version ?? "Unavailable");
            EditorGUILayout.LabelField("Project AGENTS.md", status ?? (File.Exists(ProjectAgentGuide.FilePath) ? "Detected" : "Not created"));
            EditorGUILayout.HelpBox("只写项目根目录 AGENTS.md。已有文件只更新 Toolkit 标记区，其他规则保持原样。每次预览重新扫描服务。", MessageType.Info);
            EditorGUI.BeginChangeCheck();
            workflow = EditorGUILayout.ToggleLeft("Development workflow", workflow);
            index = EditorGUILayout.ToggleLeft("Module documentation index", index);
            systems = EditorGUILayout.ToggleLeft("Project service references", systems);
            if (EditorGUI.EndChangeCheck()) preview = message = status = null;
            if (GUILayout.Button("Preview")) Prepare();
            if (preview != null)
            {
                scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.MinHeight(160));
                EditorGUILayout.SelectableLabel(preview, EditorStyles.wordWrappedLabel,
                    GUILayout.Height(EditorStyles.wordWrappedLabel.CalcHeight(new GUIContent(preview), Mathf.Max(200, EditorGUIUtility.currentViewWidth - 50)) + 30));
                EditorGUILayout.EndScrollView();
                using (new EditorGUI.DisabledScope(preview == original))
                    if (GUILayout.Button(original.Contains(ProjectAgentGuide.Begin) ? "Update AI Integration" : "Setup AI Integration", GUILayout.Height(30)))
                        Save();
            }
            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);
        }

        public void Prepare()
        {
            message = preview = null;
            try
            {
                original = ProjectAgentGuide.Read(ProjectAgentGuide.FilePath);
                body = ProjectAgentGuide.Generate(workflow, index, systems);
                preview = ProjectAgentGuide.Merge(original, body);
                status = preview == original ? "Up to date" : original.Contains(ProjectAgentGuide.Begin) ? "Update available" : "Missing integration";
            }
            catch (Exception e) { message = e.Message; status = "Review required"; }
        }

        public void Save()
        {
            if (preview == null) return;
            try
            {
                ProjectAgentGuide.Apply(ProjectAgentGuide.FilePath, original, body);
                original = preview;
                message = "已更新 " + ProjectAgentGuide.FilePath;
                status = "Up to date";
            }
            catch (Exception e) { message = e.Message; preview = null; status = "Review required"; }
        }
    }
}
