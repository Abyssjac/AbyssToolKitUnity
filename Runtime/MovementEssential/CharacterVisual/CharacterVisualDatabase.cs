using JackyUtility;
using UnityEngine;
namespace Abyss.CharacterVisual
{
    [CreateAssetMenu(menuName="AbyssTools/CharacterVisual/Database",fileName="CharacterVisualDB")]
    public sealed class CharacterVisualDatabase : PropertyDatabase<CharacterVisualProperty>
    {
#if UNITY_EDITOR
        public void Add(CharacterVisualProperty entry) { EditorRegisterEntry(entry); }
#endif
    }
}
