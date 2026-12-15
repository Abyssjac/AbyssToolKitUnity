using JackyUtility;
using UnityEngine;
namespace Abyss.PrefabPalette
{
    [CreateAssetMenu(menuName="AbyssTools/PrefabPalette/Database",fileName="PrefabPaletteDB")]
    public sealed class PrefabPaletteDatabase : PropertyDatabase<PrefabPaletteProperty>
    {
#if UNITY_EDITOR
        public void Add(PrefabPaletteProperty palette){EditorRegisterEntry(palette);}
#endif
    }
}
