using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Catalog = Abyss.Toolkit.Editor.ToolkitModuleDatabase;
using Module = Abyss.Toolkit.Editor.ToolkitModuleProperty;

namespace Abyss.Toolkit.Editor
{
    public static class ToolkitDocumentation
    {
        public const string Human = Catalog.Root + "Docs/Human/";
        public const string Agents = Catalog.Root + "Docs/Agents/";
        static readonly Regex Name = new(@"^[a-zA-Z][a-zA-Z0-9_-]*$");

        public static TextAsset Find(string path) => AssetDatabase.LoadAssetAtPath<TextAsset>(path);
        public static TextAsset Page(Module m) => m.documentation ? m.documentation : Find(Human + m.StringKey + ".md");

        public static string Validate(Catalog db, List<string> issues)
        {
            int human = 0, agents = 0, refs = 0;
            foreach (var m in db.Entries)
            {
                if (!m) { issues.Add("Missing module entry"); continue; }
                string key = m.StringKey;
                var page = Page(m);
                var guide = Find(Agents + key + ".md");
                if (page && !string.IsNullOrWhiteSpace(page.text)) human++;
                else issues.Add(key + " · Human missing or empty");
                if (guide && !string.IsNullOrWhiteSpace(guide.text)) agents++;
                else issues.Add(key + " · Agents missing or empty");
                if (m.documentation && AssetDatabase.GetAssetPath(m.documentation) == Human + key + ".md") refs++;
                else issues.Add(key + " · check documentation reference");
                if (db.GetById(m.FixedId) != m || m.catalog != db) issues.Add(key + " · check catalog identity");
                foreach (var id in m.dependencies.Concat(m.optionalDependencies))
                    if (!db.GetById(id) || id == m.FixedId) issues.Add(key + " · invalid dependency " + id);
                if (m.folders.Length == 0 || m.folders.Any(f => !AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(f)))
                    || m.mainAssets.Any(a => !a)) issues.Add(key + " · check folders and assets");
                CheckLinks(page, Human, issues);
                CheckLinks(guide, Agents, issues);
            }
            foreach (var file in new[] { "GettingStarted", "Architecture" }) CheckGuide(Human, file, issues);
            foreach (var file in new[] { "Architecture", "DevelopmentPatterns", "ModuleDevelopment", "Validation" })
                CheckGuide(Agents, file, issues);
            int total = db.Entries.Count;
            return $"Human {human}/{total}    Agents {agents}/{total}    References {refs}/{total}    Issues {issues.Count}";
        }

        static void CheckGuide(string folder, string file, List<string> issues)
        {
            var page = Find(folder + file + ".md");
            if (!page || string.IsNullOrWhiteSpace(page.text)) issues.Add(folder + file + ".md missing or empty");
            else CheckLinks(page, folder, issues);
        }

        static void CheckLinks(TextAsset page, string folder, List<string> issues)
        {
            if (!page) return;
            foreach (Match link in Regex.Matches(page.text, @"\]\(([-\w]+\.md)(?:#[^)]*)?\)"))
                if (!Find(folder + link.Groups[1].Value)) issues.Add(page.name + " · broken link " + link.Groups[1].Value);
        }

        public static bool CanCreate(Module m) => Catalog.CanEdit && Name.IsMatch(m.StringKey)
            && (!m.documentation || !Find(Agents + m.StringKey + ".md"));

        public static void CreateMissing(Module m)
        {
            if (!CanCreate(m)) return;
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(Catalog.Path);
            string filename = m.StringKey + ".md";
            foreach (var folder in new[] { Human, Agents })
            {
                if (folder == Human && m.documentation) continue;
                var path = folder + filename;
                var disk = Path.Combine(package.resolvedPath, path.Substring(Catalog.Root.Length));
                if (!File.Exists(disk))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(disk));
                    using var writer = new StreamWriter(new FileStream(disk, FileMode.CreateNew, FileAccess.Write), new UTF8Encoding(false));
                    writer.WriteLine("# " + m.StringKey + "\n\n" + (folder == Human
                        ? m.description + "\n\n## 快速开始\n\n" + m.usage + "\n\n## API\n\n## 常见问题"
                        : "## When to use\n\n## Existing entry points\n\n## Implementation\n\n## Ownership and constraints\n\n## Verification"));
                }
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            if (!m.documentation)
            {
                Undo.RecordObject(m, "Link module documentation");
                m.documentation = Find(Human + filename);
                EditorUtility.SetDirty(m);
                AssetDatabase.SaveAssetIfDirty(m);
            }
        }
    }
}
