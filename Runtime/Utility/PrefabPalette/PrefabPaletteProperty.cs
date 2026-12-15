using System;
using System.Collections.Generic;
using JackyUtility;
using UnityEngine;

namespace Abyss.PrefabPalette
{
    [Serializable]
    public sealed class PrefabPaletteItem
    {
        [Tooltip("Relative path below the palette StringKey, e.g. ground or platforms/long. Do not repeat the root key.")]
        public string menuPath="item";
        public GameObject prefab;
        public bool alignToNormal;
    }

    [CreateAssetMenu(menuName="AbyssTools/PrefabPalette/Palette",fileName="Palette_")]
    public sealed class PrefabPaletteProperty : PropertyEntry
    {
        public List<PrefabPaletteItem> items=new List<PrefabPaletteItem>();
    }
}
