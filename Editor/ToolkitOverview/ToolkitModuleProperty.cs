using JackyUtility;
using UnityEngine;
using UnityEditor;

namespace Abyss.Toolkit.Editor
{
    public sealed class ToolkitModuleProperty : PropertyEntry
    {
        [HideInInspector] public ToolkitModuleDatabase catalog;
        public string category;
        [TextArea(2, 6)] public string description;
        [TextArea(3, 10)] public string usage;
        public TextAsset documentation;
        [PropertyDatabaseLink(nameof(catalog), AllowDuplicates = false)] public string[] dependencies = {};
        [PropertyDatabaseLink(nameof(catalog), AllowDuplicates = false)] public string[] optionalDependencies = {};
        public string[] menuPaths = {};
        public DefaultAsset[] folders = {};
        public Object[] mainAssets = {};
    }
}
