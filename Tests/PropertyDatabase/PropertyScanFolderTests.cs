using System;
using System.Reflection;
using Abyss.Audio;
using JackyUtility;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Abyss.PropertyDatabase.Tests
{
    public sealed class PropertyScanFolderTests
    {
        private string folder;
        [SetUp] public void Setup()
        {
            folder = "Assets/__DatabasePaths_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", folder.Substring(7));
        }
        [TearDown] public void Cleanup() => AssetDatabase.DeleteAsset(folder);
        private MusicDatabase Database()
        {
            var database = ScriptableObject.CreateInstance<MusicDatabase>();
            AssetDatabase.CreateAsset(database, folder + "/Database.asset");
            return database;
        }
        [Test] public void BlankScanFollowsDatabaseAfterMove()
        {
            var database = Database();
            Assert.AreEqual(folder, PropertyDatabaseAssetPaths.ResolveScanFolder(database));
            AssetDatabase.CreateFolder(folder, "Moved");
            Assert.IsEmpty(AssetDatabase.MoveAsset(folder + "/Database.asset", folder + "/Moved/Database.asset"));
            Assert.AreEqual(folder + "/Moved", PropertyDatabaseAssetPaths.ResolveScanFolder(database));
        }
        [Test] public void FullAndLegacyFoldersResolveWithoutDuplicatingAssetsPrefix()
        {
            var database = Database();
            Assert.AreEqual(folder, PropertyDatabaseAssetPaths.NormalizeScanFolder(folder, database));
            Assert.AreEqual(folder, PropertyDatabaseAssetPaths.NormalizeScanFolder(folder.Substring(7), database));
            Assert.AreEqual("not/a/real/folder", PropertyDatabaseAssetPaths.NormalizeScanFolder("not/a/real/folder", database));
        }
        [Test] public void GeneratorOutputRejectsTraversalAndNonAssetPaths()
        {
            var helper = typeof(PropertySOManagerWindow).Assembly.GetType("JackyUtility.PropertyDatabasePaths");
            var method = helper.GetMethod("AssetsOutput", BindingFlags.Public | BindingFlags.Static);
            Assert.AreEqual(folder, method.Invoke(null, new object[] { folder }));
            Assert.AreEqual(folder + "/NotCreated/Scripts", method.Invoke(null, new object[] { folder + "/NotCreated/Scripts" }));
            foreach (string bad in new[] { "Assets/../../Outside", "Packages/ReadOnly", "RelativeFolder" })
            {
                var error = Assert.Throws<TargetInvocationException>(() => method.Invoke(null, new object[] { bad }));
                Assert.IsInstanceOf<ArgumentException>(error.InnerException);
            }
        }
    }
}
