using System.Linq;
using Abyss.Toolkit.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Abyss.PropertyDatabase.Tests
{
    public sealed class ToolkitCatalogTests
    {
        [Test]
        public void CatalogResolvesModuleLinksAndPackageAssets()
        {
            var db = AssetDatabase.LoadAssetAtPath<ToolkitModuleDatabase>(ToolkitModuleDatabase.Path);
            Assert.IsNotNull(db);
            Assert.IsNotEmpty(db.Entries);
            foreach (var entry in db.Entries)
            {
                Assert.IsNotNull(entry);
                Assert.AreSame(db, entry.catalog, entry.name);
                Assert.AreSame(entry, db.GetById(entry.FixedId), entry.name);
                Assert.IsNotEmpty(entry.folders, entry.name);
                foreach (var folder in entry.folders)
                    Assert.IsTrue(AssetDatabase.IsValidFolder(AssetDatabase.GetAssetPath(folder)), entry.name);
                foreach (var asset in entry.mainAssets)
                    Assert.IsTrue(asset != null, entry.name);
                foreach (var id in entry.dependencies.Concat(entry.optionalDependencies))
                {
                    Assert.AreNotEqual(entry.FixedId, id, entry.name);
                    Assert.IsNotNull(db.GetById(id), entry.name);
                }
                Assert.IsEmpty(entry.dependencies.Intersect(entry.optionalDependencies), entry.name);
            }
        }
    }
}
