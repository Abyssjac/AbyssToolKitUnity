using System.Collections.Generic;
using JackyUtility;
using UnityEngine;

namespace Abyss.Audio
{
    [CreateAssetMenu(menuName = "AllPropertyDatabases/MusicDatabase", fileName = "MusicDB_")]
    public sealed class MusicDatabase : EnumStringKeyedDatabase<MusicCue, Key_Music>
    {
        public bool ValidateKeys(bool report = true) => AudioDatabaseValidation.Validate<MusicCue, Key_Music>(Entries, report, this);
#if UNITY_EDITOR
        protected override void OnValidate() { base.OnValidate(); ValidateKeys(); }
        [ContextMenu("Collect Entries From Folder")]
        private void Collect() { EditorCollectFromFolder(); ValidateKeys(); }
#endif
    }

    internal static class AudioDatabaseValidation
    {
        internal static bool Validate<T, TKey>(IReadOnlyList<T> entries, bool report, Object context)
            where T : ScriptableObject, IEnumStringKeyedEntry<TKey> where TKey : struct
        {
            bool valid = true;
            var enums = new HashSet<TKey>(); var strings = new HashSet<string>();
            foreach (var entry in entries)
            {
                if (entry == null) { valid = false; continue; }
                bool duplicate = !enums.Add(entry.EnumKey) || string.IsNullOrWhiteSpace(entry.StringKey);
                duplicate |= !strings.Add(entry.StringKey ?? "");
                if (!duplicate) continue;
                valid = false;
                if (report) Debug.LogWarning("[Audio Database] Empty or duplicate key: " + entry.name, context);
            }
            return valid;
        }
    }
}
