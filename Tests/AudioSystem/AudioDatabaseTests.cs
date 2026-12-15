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
        [Test] public void ExistingHumanReadableIdsRemainValidFixedIds()
        {
            var cue=Asset<MusicCue>();Set(cue,"fixedId","memory.love.legacy");Set(cue,"stringKey","new.designer.name");
            var db=Asset<MusicDatabase>();Set(db,"entries",new List<MusicCue>{cue});Assert.AreSame(cue,db.GetById("memory.love.legacy"));
        }
    }
}
