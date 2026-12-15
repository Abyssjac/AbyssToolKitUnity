using System.Linq;
using JackyUtility;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Abyss.Toolkit.Editor
{
    public sealed class ToolkitModuleDatabase : PropertyDatabase<ToolkitModuleProperty>, IPropertyAuthoringTarget
    {
        public const string Root = "Packages/com.abyss.packages/";
        public const string Directory = Root + "Others/ToolkitOverview/Modules";
        public const string Path = Root + "Others/ToolkitOverview/ToolkitModuleDatabase.asset";

        public static bool CanEdit
        {
            get
            {
                var source = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(Path)?.source;
                return (source == PackageSource.Local || source == PackageSource.Embedded)
                    && AssetDatabase.IsOpenForEdit(Path);
            }
        }

        string IPropertyAuthoringTarget.OutputDirectory => CanEdit ? Directory
            : throw new System.InvalidOperationException("Open the local toolkit source to edit this catalog.");

        void IPropertyAuthoringTarget.InitializeEntry(PropertyEntry entry)
        {
            ((ToolkitModuleProperty)entry).catalog = this;
            EditorUtility.SetDirty(entry);
            AssetDatabase.SaveAssetIfDirty(entry);
        }

        internal ToolkitModuleProperty CreateModule(string key, string[] paths)
        {
            if (!CanEdit) throw new System.InvalidOperationException("Open the local toolkit source to edit modules.");
            var path = AssetDatabase.GenerateUniqueAssetPath(Directory + "/" + key + ".asset");
            var entry = (ToolkitModuleProperty)PropertyIdentityEditorService.Create(typeof(ToolkitModuleProperty), path, key, this);
            entry.catalog = this;
            entry.folders = paths.Select(AssetDatabase.LoadAssetAtPath<DefaultAsset>).ToArray();
            entry.category = paths.Any(p => p.Contains("/MovementEssential/")) ? "MovementEssential"
                : paths.Any(p => p.Contains("/Utility/")) ? "Utility" : "Foundation";
            EditorUtility.SetDirty(entry);
            EditorRegisterEntry(entry);
            AssetDatabase.SaveAssetIfDirty(entry);
            AssetDatabase.SaveAssetIfDirty(this);
            return entry;
        }
    }
}
