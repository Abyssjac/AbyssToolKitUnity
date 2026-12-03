using System.Collections.Generic;
using System.Reflection;
using JackyUtility;
using NUnit.Framework;
using UnityEngine;

namespace Abyss.Audio.Tests
{
    public sealed class AudioDatabaseTests
    {
        private readonly List<Object> created=new();
        private T Asset<T>()where T:ScriptableObject {var item=ScriptableObject.CreateInstance<T>();created.Add(item);return item;}
        private static void Set(object target,string name,object value)
        {
            for(var type=target.GetType();type!=null;type=type.BaseType)
            {var field=type.GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);if(field!=null){field.SetValue(target,value);return;}}
            throw new System.MissingFieldException(name);
        }
        [TearDown] public void Cleanup(){foreach(var item in created)Object.DestroyImmediate(item);created.Clear();}
        [Test] public void MusicAndSfxDatabasesReturnOriginalCueByFixedId()
        {
            var music=Asset<MusicCue>();Set(music,"fixedId","music-id");Set(music,"stringKey","music.label");
            var db=Asset<MusicDatabase>();Set(db,"entries",new List<MusicCue>{music});
            Assert.IsInstanceOf<PropertyEntry>(music);Assert.AreSame(music,db.GetById("music-id"));Assert.IsTrue(db.ValidateKeys(false));
            var sound=Asset<SfxCue>();Set(sound,"fixedId","sound-id");Set(sound,"stringKey","sound.label");
            var sounds=Asset<SfxDatabase>();Set(sounds,"entries",new List<SfxCue>{sound});Assert.AreSame(sound,sounds.GetById("sound-id"));
        }
        [Test] public void RenamingDesignerKeyDoesNotBreakExistingLookup()
        {
            var cue=Asset<MusicCue>();Set(cue,"fixedId","stable-id");Set(cue,"stringKey","before");
            var db=Asset<MusicDatabase>();Set(db,"entries",new List<MusicCue>{cue});Assert.AreSame(cue,db.GetById("stable-id"));
            Set(cue,"stringKey","after");Assert.AreSame(cue,db.GetById("stable-id"));Assert.IsNull(db.GetById("after"));
        }
        [Test] public void DuplicateFixedIdsFailClosedInsteadOfSelectingFirstAsset()
        {
            var a=Asset<MusicCue>();var b=Asset<MusicCue>();Set(a,"fixedId","duplicate");Set(b,"fixedId","duplicate");Set(a,"stringKey","a");Set(b,"stringKey","b");
            var db=Asset<MusicDatabase>();Set(db,"entries",new List<MusicCue>{a,b});
            Assert.IsFalse(db.ValidateKeys(false));Assert.IsNull(db.GetById("duplicate"));
        }
        [Test] public void DuplicateNamesAreInvalidButCannotRedirectFixedIdentity()
        {
            var a=Asset<SfxCue>();var b=Asset<SfxCue>();Set(a,"fixedId","a");Set(b,"fixedId","b");Set(a,"stringKey","same");Set(b,"stringKey","SAME");
            var db=Asset<SfxDatabase>();Set(db,"entries",new List<SfxCue>{a,b});Assert.IsFalse(db.ValidateKeys(false));Assert.AreSame(b,db.GetById("b"));
        }
        [Test] public void MissingIdsStayMissingOnRead()
        {
            var cue=Asset<SfxCue>();var db=Asset<SfxDatabase>();Set(db,"entries",new List<SfxCue>{cue});
            Assert.IsNull(db.GetById(""));Assert.IsNull(db.GetById("unknown"));Assert.IsTrue(string.IsNullOrEmpty(cue.FixedId));Assert.IsFalse(db.ValidateKeys(false));
        }
        [Test] public void ExistingHumanReadableIdsRemainValidFixedIds()
        {
            var cue=Asset<MusicCue>();Set(cue,"fixedId","memory.love.legacy");Set(cue,"stringKey","new.designer.name");
            var db=Asset<MusicDatabase>();Set(db,"entries",new List<MusicCue>{cue});Assert.AreSame(cue,db.GetById("memory.love.legacy"));
        }
        [Test] public void ContainersAcceptStableStringIdentityAndPreserveCounts()
        {
            var container=new Container<string>(3,_=>2);
            Assert.IsTrue(container.TryAddItem("fixed-id",3,out _));Assert.AreEqual(3,container.GetItemCountById("fixed-id"));
            Assert.AreEqual("fixed-id",container.GetItemInfoByIndex(0).ItemId);
            Assert.IsTrue(container.TryRemoveItem("fixed-id",2,out _));Assert.AreEqual(1,container.GetItemCountById("fixed-id"));
        }
    }
}
