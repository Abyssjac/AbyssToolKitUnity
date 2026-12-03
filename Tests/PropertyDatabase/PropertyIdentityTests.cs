using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Abyss.Audio;
using JackyUtility;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Abyss.PropertyDatabase.Tests
{
    public sealed class PropertyIdentityTests
    {
        private string folder;
        [SetUp] public void Setup(){folder="Assets/__FixedIdTests_"+Guid.NewGuid().ToString("N");AssetDatabase.CreateFolder("Assets",folder.Substring(7));}
        [TearDown] public void Cleanup(){AssetDatabase.DeleteAsset(folder);}
        private MusicCue Create(string name="original")=>(MusicCue)PropertyIdentityEditorService.Create(typeof(MusicCue),folder+"/"+name+".asset","music."+name);
        [Test] public void CreateAssignsAnIdAndCanonicalAssetOrigin()
        {
            var cue=Create();Assert.IsTrue(Guid.TryParseExact(cue.FixedId,"N",out _));
            Assert.AreEqual(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(cue)),new SerializedObject(cue).FindProperty("sourceAssetGuid").stringValue);
        }
        [Test] public void ReimportAndRenameNeverRegenerateIdentity()
        {
            var cue=Create();string id=cue.FixedId,path=AssetDatabase.GetAssetPath(cue);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);PropertyIdentityEditorService.ProcessImportedAsset(path);
            Assert.AreEqual("",AssetDatabase.RenameAsset(path,"renamed"));path=folder+"/renamed.asset";
            PropertyIdentityEditorService.ProcessImportedAsset(path);Assert.AreEqual(id,AssetDatabase.LoadAssetAtPath<MusicCue>(path).FixedId);
        }
        [Test] public void ProvenDuplicateChangesOnlyTheNewCopy()
        {
            var original=Create();string id=original.FixedId;
            string path=folder+"/copy.asset";Assert.IsTrue(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original),path));
            PropertyIdentityEditorService.ProcessImportedAsset(path);var copy=AssetDatabase.LoadAssetAtPath<MusicCue>(path);
            Assert.AreEqual(id,original.FixedId);Assert.AreNotEqual(id,copy.FixedId);Assert.AreNotEqual(original.StringKey,copy.StringKey);
            string copiedId=copy.FixedId;PropertyIdentityEditorService.ProcessImportedAsset(path);Assert.AreEqual(copiedId,copy.FixedId);
        }
        [Test] public void BusyImportQueueRetainsWorkAndFixesCopyWhenReady()
        {
            var original=Create();string id=original.FixedId,path=folder+"/queued.asset";
            Assert.IsTrue(AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original),path));
            var type=typeof(PropertySOManagerWindow).Assembly.GetType("JackyUtility.PropertyIdentityPostprocessor");
            var flags=System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic;
            type.GetMethod("Enqueue",flags).Invoke(null,new object[]{new[]{path}});
            type.GetMethod("FlushIfReady",flags).Invoke(null,new object[]{true});
            Assert.AreEqual(id,AssetDatabase.LoadAssetAtPath<MusicCue>(path).FixedId);
            StringAssert.Contains(path,SessionState.GetString("Abyss.PropertyIdentity.Pending.v1",""));
            type.GetMethod("FlushIfReady",flags).Invoke(null,new object[]{false});
            Assert.AreEqual(id,original.FixedId);Assert.AreNotEqual(id,AssetDatabase.LoadAssetAtPath<MusicCue>(path).FixedId);
        }
        [Test] public void AmbiguousOriginReportsConflictWithoutChangingIdentity()
        {
            var cue=Create();string id=cue.FixedId;var so=new SerializedObject(cue);so.FindProperty("sourceAssetGuid").stringValue=Guid.NewGuid().ToString("N");so.ApplyModifiedPropertiesWithoutUndo();
            LogAssert.Expect(LogType.Warning,new Regex("Asset origin changed; identity retained"));
            Assert.IsFalse(PropertyIdentityEditorService.ProcessImportedAsset(AssetDatabase.GetAssetPath(cue)));Assert.AreEqual(id,cue.FixedId);
        }
        [Test] public void RenamingStringKeyPreservesPersistedId()
        {
            var cue=Create();string id=cue.FixedId;var so=new SerializedObject(cue);so.FindProperty("stringKey").stringValue="renamed.key";so.ApplyModifiedPropertiesWithoutUndo();AssetDatabase.SaveAssetIfDirty(cue);
            PropertyIdentityEditorService.ProcessImportedAsset(AssetDatabase.GetAssetPath(cue));Assert.AreEqual(id,cue.FixedId);
        }
        [Test] public void DesignerIdentityPropertiesHaveNoPublicSetters()
        {Assert.IsFalse(typeof(PropertyEntry).GetProperty("FixedId").CanWrite);Assert.IsFalse(typeof(PropertyEntry).GetProperty("StringKey").CanWrite);}
    }
}
