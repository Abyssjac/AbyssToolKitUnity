using System;
using System.Linq;
using System.Reflection;
using Abyss.Audio;
using JackyUtility;
using JackyUtility.Editor.PropertyDatabaseOverview;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace Abyss.PropertyDatabase.Tests
{
    public sealed class DatabaseBaseTests
    {
        private string folder;
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
        [SetUp] public void Setup()
        {
            folder = "Assets/__DatabaseBase_" + Guid.NewGuid().ToString("N");
            AssetDatabase.CreateFolder("Assets", folder.Substring(7));
        }
        [TearDown] public void Cleanup() => AssetDatabase.DeleteAsset(folder);
        private MusicDatabase Database()
        {
            var db = ScriptableObject.CreateInstance<MusicDatabase>();
            AssetDatabase.CreateAsset(db, folder + "/Database.asset");
            return db;
        }
        private MusicCue Cue() => (MusicCue)PropertyIdentityEditorService.Create(typeof(MusicCue), folder + "/Cue.asset", "base.test.cue");

        [Test] public void ReimportRetainsEntriesAndFixedIdentityThroughNewBase()
        {
            var db = Database(); var cue = Cue(); string id = cue.FixedId;
            var so = new SerializedObject(db); var entries = so.FindProperty("entries");
            entries.arraySize = 1; entries.GetArrayElementAtIndex(0).objectReferenceValue = cue;
            so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssetIfDirty(db);
            string path = AssetDatabase.GetAssetPath(db), guid = AssetDatabase.AssetPathToGUID(path);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var loaded = AssetDatabase.LoadAssetAtPath<DatabaseBase>(path) as MusicDatabase;
            Assert.IsNotNull(loaded); Assert.AreEqual(guid, AssetDatabase.AssetPathToGUID(path));
            Assert.AreEqual(1, loaded.Entries.Count); Assert.AreEqual(id, loaded.GetById(id).FixedId);
        }
        [Test] public void NativeBaseTypeSearchFindsUnregisteredDatabaseAndExcludesCue()
        {
            var db = Database(); var cue = Cue();
            var paths = AssetDatabase.FindAssets("t:DatabaseBase", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            CollectionAssert.Contains(paths, AssetDatabase.GetAssetPath(db));
            CollectionAssert.DoesNotContain(paths, AssetDatabase.GetAssetPath(cue));
            string error;
            Assert.IsNull(PropertyDatabaseLinkResolver.ResolveDatabase(typeof(MusicCue), out error));
            StringAssert.Contains("DatabaseBase", error);
        }
        [Test] public void OverviewPickerRejectsOrdinaryPropertyWithoutLosingDatabase()
        {
            var db = Database(); var cue = Cue();
            var window = ScriptableObject.CreateInstance<PropertyDatabaseOverviewWindow>();
            try
            {
                var type = window.GetType();
                type.GetMethod("CreateGUI", PrivateInstance).Invoke(window, null);
                type.GetMethod("SetDatabase", PrivateInstance).Invoke(window, new object[] { db });
                var field = window.rootVisualElement.Q<ObjectField>("overview-database");
                Assert.AreEqual(typeof(DatabaseBase), field.objectType);
                type.GetMethod("SetDatabase", PrivateInstance).Invoke(window, new object[] { cue });
                Assert.AreSame(db, type.GetField("database", PrivateInstance).GetValue(window));
                Assert.AreSame(db, field.value);
                Assert.AreEqual(typeof(DatabaseBase), typeof(PropertySOManagerWindow).GetField("_databaseSO", PrivateInstance).FieldType);
            }
            finally { UnityEngine.Object.DestroyImmediate(window); }
        }
        [Test] public void ManagerRegistrationKeepsConcreteLookupWithTypedDatabaseReferences()
        {
            var db = Database(); var sfx = ScriptableObject.CreateInstance<SfxDatabase>();
            var go = new GameObject("DatabaseBase test manager"); go.SetActive(false);
            try
            {
                var manager = go.AddComponent<PropertyDatabaseManager>();
                var field = typeof(PropertyDatabaseManager).GetField("allDatabases", PrivateInstance);
                Assert.AreEqual(typeof(DatabaseBase[]), field.FieldType);
                field.SetValue(manager, new DatabaseBase[] { db, sfx });
                typeof(PropertyDatabaseManager).GetMethod("InitDatabaseMap", PrivateInstance).Invoke(manager, null);
                Assert.AreSame(db, manager.GetDatabase<MusicDatabase>());
                Assert.AreSame(sfx, manager.GetDatabase<SfxDatabase>());
            }
            finally { UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(sfx); }
        }
    }
}
