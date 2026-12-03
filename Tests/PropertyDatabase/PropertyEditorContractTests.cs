using System;
using System.Linq;
using System.Reflection;
using Abyss.Audio;
using JackyUtility;
using JackyUtility.Editor.PropertyDatabaseOverview;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Abyss.PropertyDatabase.Tests
{
    public sealed class PropertyEditorContractTests
    {
        private string folder;
        private static Assembly EditorAssembly=>typeof(PropertySOManagerWindow).Assembly;
        [SetUp] public void Setup(){folder="Assets/__FixedIdContracts_"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",folder.Substring(7));}
        [TearDown] public void Cleanup()=>AssetDatabase.DeleteAsset(folder);
        private MusicCue Cue(string name)=>(MusicCue)PropertyIdentityEditorService.Create(typeof(MusicCue),folder+"/"+name+".asset","contracts."+name);
        private MusicDatabase Database()
        {
            var db=ScriptableObject.CreateInstance<MusicDatabase>();AssetDatabase.CreateAsset(db,folder+"/Database.asset");
            var so=new SerializedObject(db);so.FindProperty("scanFolder").stringValue=folder;so.ApplyModifiedPropertiesWithoutUndo();return db;
        }
        private static bool Register(string method,ScriptableObject db,ScriptableObject entry)
        {
            var type=EditorAssembly.GetType("JackyUtility.PropertyDatabaseEntryEditorService");
            return (bool)type.GetMethod(method,BindingFlags.Public|BindingFlags.Static).Invoke(null,new object[]{db,entry,null});
        }
        private static PropertyDatabaseViewModel Build(ScriptableObject db)
        {
            const string ns="JackyUtility.Editor.PropertyDatabaseOverview.";
            var provider=EditorAssembly.GetType(ns+"PropertyDatabaseOverviewProviderRegistry").GetMethod("Resolve").Invoke(null,new object[]{db});
            return (PropertyDatabaseViewModel)EditorAssembly.GetType(ns+"PropertyDatabaseOverviewModelBuilder").GetMethod("Build").Invoke(null,new[]{db,provider});
        }
        [Test] public void RegistrationAndRemovalUpdateLookupWithoutChangingIdentity()
        {
            var cue=Cue("register");var db=Database();string id=cue.FixedId;
            Assert.IsTrue(Register("TryAdd",db,cue));Assert.AreSame(cue,db.GetById(id));
            Assert.IsTrue(Register("TryRemove",db,cue));Assert.IsNull(db.GetById(id));Assert.AreEqual(id,cue.FixedId);
        }
        [Test] public void RegistrationRejectsWrongTypeAndConflictingFixedIdentity()
        {
            var cue=Cue("first");var second=Cue("second");var db=Database();Assert.IsTrue(Register("TryAdd",db,cue));
            var fields=new SerializedObject(second);fields.FindProperty("fixedId").stringValue=cue.FixedId;fields.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsFalse(Register("TryAdd",db,second));
            var sound=PropertyIdentityEditorService.Create(typeof(SfxCue),folder+"/sound.asset","contracts.sound");
            Assert.IsFalse(Register("TryAdd",db,sound));Assert.AreEqual(1,db.Entries.Count);
        }
        [Test] public void RemovingOneEntryPreservesExistingNullDiagnostics()
        {
            var cue=Cue("remove");var db=Database();
            var so=new SerializedObject(db);var entries=so.FindProperty("entries");entries.arraySize=2;
            entries.GetArrayElementAtIndex(0).objectReferenceValue=cue;entries.GetArrayElementAtIndex(1).objectReferenceValue=null;so.ApplyModifiedPropertiesWithoutUndo();
            Assert.IsTrue(Register("TryRemove",db,cue));Assert.AreEqual(1,db.Entries.Count);Assert.IsNull(db.Entries[0]);
        }
        [Test] public void OverviewFindsUnregisteredAssetsAndKeepsFixedIdentityAfterRename()
        {
            var cue=Cue("overview");var db=Database();var before=Build(db);
            var entry=before.Entries.Single(e=>e.Asset==cue);Assert.IsTrue(entry.IsNotRegistered);string id=entry.FixedId;
            var fields=new SerializedObject(cue);fields.FindProperty("stringKey").stringValue="contracts.renamed";fields.ApplyModifiedPropertiesWithoutUndo();
            var after=Build(db).Entries.Single(e=>e.Asset==cue);Assert.AreEqual(id,after.FixedId);Assert.AreEqual("contracts.renamed",after.StringKey);
        }
        [Test] public void CreatorRejectsDuplicateDesignerNameWithoutMakingAnAsset()
        {
            var cue=Cue("unique");var db=Database();Register("TryAdd",db,cue);string path=folder+"/duplicate.asset";
            Assert.Throws<ArgumentException>(()=>PropertyIdentityEditorService.Create(typeof(MusicCue),path,"contracts.unique",db));
            Assert.IsNull(AssetDatabase.LoadMainAssetAtPath(path));
        }
    }
}
