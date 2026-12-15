using System.Collections.Generic;
using System.IO;
using Abyss.Toolkit.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Abyss.PropertyDatabase.Tests
{
    public class DocumentationTests
    {
        [Test]
        public void GuideIsIdempotentAndKeepsProjectText()
        {
            const string old = "\uFEFF# 项目\r\n\r\n- 保留\r\n";
            string merged = ProjectAgentGuide.Merge(old, "one\ntwo");
            Assert.IsTrue(merged.StartsWith(old, System.StringComparison.Ordinal));
            Assert.AreEqual(merged, ProjectAgentGuide.Merge(merged, "one\ntwo"));
            string next = ProjectAgentGuide.Merge(merged + "# Tail\r\n", "three");
            Assert.AreEqual(merged.Replace("one\r\ntwo", "three") + "# Tail\r\n", next);
            string fresh = ProjectAgentGuide.Merge("", "hello");
            Assert.AreEqual(fresh, ProjectAgentGuide.Merge(fresh, "hello"));
        }

        [Test]
        public void AmbiguousMarkersRejectUpdates()
        {
            string a = ProjectAgentGuide.Begin, b = ProjectAgentGuide.End;
            foreach (string malformed in new[] { a, b, b + "\n" + a, a + "\n" + b + "\n" + a + "\n" + b,
                         "bad" + a + "\n" + b, a + "bad\n" + b, a + "\nbad" + b, a + "\n" + b + "bad" })
                Assert.Throws<InvalidDataException>(() => ProjectAgentGuide.Merge(malformed,"guide"));
        }

        [Test]
        public void AllCatalogReferencesResolve()
        {
            var db = AssetDatabase.LoadAssetAtPath<ToolkitModuleDatabase>(ToolkitModuleDatabase.Path);
            var issues = new List<string>();
            ToolkitDocumentation.Validate(db, issues);
            Assert.IsEmpty(issues, string.Join("\n", issues));
            foreach (var m in db.Entries)
                Assert.AreEqual(ToolkitDocumentation.Human + m.StringKey + ".md", AssetDatabase.GetAssetPath(m.documentation));
        }
    }
}
