using JackyUtility;
using UnityEngine;

namespace Abyss.Audio
{
    [CreateAssetMenu(menuName = "AllPropertyDatabases/SfxDatabase", fileName = "SfxDB_")]
    public sealed class SfxDatabase : EnumStringKeyedDatabase<SfxCue, Key_Sfx>
    {
        public bool ValidateKeys(bool report = true) => AudioDatabaseValidation.Validate<SfxCue, Key_Sfx>(Entries, report, this);
#if UNITY_EDITOR
        protected override void OnValidate() { base.OnValidate(); ValidateKeys(); }
        [ContextMenu("Collect Entries From Folder")]
        private void Collect() { EditorCollectFromFolder(); ValidateKeys(); }
#endif
    }
}
