using System.Collections.Generic;
using System.Reflection;
using JackyUtility;
using NUnit.Framework;
using UnityEngine;

namespace Abyss.Audio.Tests
{
    public sealed class AudioDatabaseTests
    {
        private readonly List<Object> created = new List<Object>();
        private T Asset<T>() where T : ScriptableObject
        { var value = ScriptableObject.CreateInstance<T>(); created.Add(value); return value; }
        private static void Set(object target, string name, object value)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field == null) continue;
                field.SetValue(target, value); return;
            }
            throw new System.MissingFieldException(name);
        }
        [TearDown]
        public void Cleanup() { foreach (var item in created) Object.DestroyImmediate(item); created.Clear(); }

        [Test]
        public void MusicCueIsDirectKeyedPropertyAndDatabaseReturnsTheSameCue()
        {
            var cue = Asset<MusicCue>(); Set(cue, "enumKey", Key_Music.Exploration); Set(cue, "stringKey", "bgm.test");
            var db = Asset<MusicDatabase>(); Set(db, "entries", new List<MusicCue> { cue }); db.InitializeDictionaries();
            Assert.IsInstanceOf<EnumStringKeyedProperty<Key_Music>>(cue);
            Assert.AreSame(cue, db.GetByEnum(Key_Music.Exploration)); Assert.AreSame(cue, db.GetByString("bgm.test"));
            Assert.IsTrue(db.ValidateKeys(false));
        }
        [Test]
        public void SfxCueIsDirectKeyedPropertyAndDatabaseReturnsTheSameCue()
        {
            var cue = Asset<SfxCue>(); Set(cue, "enumKey", Key_Sfx.Click); Set(cue, "stringKey", "sfx.test");
            var db = Asset<SfxDatabase>(); Set(db, "entries", new List<SfxCue> { cue }); db.InitializeDictionaries();
            Assert.IsInstanceOf<EnumStringKeyedProperty<Key_Sfx>>(cue);
            Assert.AreSame(cue, db.GetByEnum(Key_Sfx.Click)); Assert.AreSame(cue, db.GetByString("sfx.test"));
            Assert.IsTrue(db.ValidateKeys(false));
        }
        [Test]
        public void DuplicateEnumOrStringKeysAreRejectedByValidation()
        {
            var first = Asset<MusicCue>(); var second = Asset<MusicCue>();
            Set(first, "enumKey", Key_Music.Exploration); Set(first, "stringKey", "music.first");
            Set(second, "enumKey", Key_Music.Exploration); Set(second, "stringKey", "music.second");
            var db = Asset<MusicDatabase>(); Set(db, "entries", new List<MusicCue> { first, second });
            Assert.IsFalse(db.ValidateKeys(false));
            Set(second, "enumKey", Key_Music.ReadingPreview); Set(second, "stringKey", "music.first");
            Assert.IsFalse(db.ValidateKeys(false));
        }
        [Test]
        public void MissingKeyDoesNotResolveAndEmptyKeysAreFlagged()
        {
            var cue = Asset<SfxCue>(); var db = Asset<SfxDatabase>(); Set(db, "entries", new List<SfxCue> { cue });
            Assert.IsFalse(db.ValidateKeys(false));
            Assert.IsNull(db.GetByString("")); Assert.IsNull(db.GetByString("unknown"));
        }
        [Test]
        public void KeyNumericValuesRemainCompatibleWithExistingAssets()
        {
            Assert.AreEqual(1, (int)Key_Music.Exploration); Assert.AreEqual(2, (int)Key_Music.ReadingPreview);
            Assert.AreEqual(1, (int)Key_Sfx.Click); Assert.AreEqual(9, (int)Key_Sfx.MemoryEnter); Assert.AreEqual(10, (int)Key_Sfx.MemoryExit);
        }
    }
}
