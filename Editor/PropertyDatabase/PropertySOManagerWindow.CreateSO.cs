using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JackyUtility
{
    // A package-owned database can opt into authoring within its own fixed directory.
    internal interface IPropertyAuthoringTarget
    {
        string OutputDirectory { get; }
        void InitializeEntry(PropertyEntry entry);
    }

    public partial class PropertySOManagerWindow
    {
        [SerializeField] private bool _foldCreateNewSO=true;
        [SerializeField] private string _keyBatchInput="";
        [SerializeField] private bool _addCreatedToCurrentDatabase=true;
        internal static bool HasPendingCreation()=>DatabaseGenerationService.HasPending;
        private void DrawCreateNewSOSection()
        {
            _foldCreateNewSO=EditorGUILayout.Foldout(_foldCreateNewSO,"Create New SO",true);if(!_foldCreateNewSO)return;
            EditorGUILayout.LabelField("One editable StringKey per line. Fixed IDs are generated automatically.",EditorStyles.wordWrappedMiniLabel);
            _keyBatchInput=EditorGUILayout.TextArea(_keyBatchInput,GUILayout.MinHeight(75));
            _addCreatedToCurrentDatabase=EditorGUILayout.ToggleLeft("Add to current database",_addCreatedToCurrentDatabase);
            if(GUILayout.Button("Create SO Data"))
            {
                try
                {
                    var target = _databaseSO as IPropertyAuthoringTarget;
                    string output = target?.OutputDirectory ?? PropertyDatabasePaths.AssetsOutput(_outputFolder);
                    if(!AssetDatabase.IsValidFolder(output))throw new InvalidOperationException("Choose an existing Assets output folder.");
                    string[] keys=_keyBatchInput.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(k=>k.Trim()).Where(k=>k.Length>0).ToArray();
                    if(keys.Length==0)throw new InvalidOperationException("Enter at least one StringKey.");
                    var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (_addCreatedToCurrentDatabase)
                    {
                        var entries = new SerializedObject(_databaseSO).FindProperty("entries");
                        for (int i = 0; entries != null && i < entries.arraySize; i++)
                            if (entries.GetArrayElementAtIndex(i).objectReferenceValue is PropertyEntry existing) names.Add(existing.StringKey);
                    }
                    foreach(string key in keys)if(!names.Add(key))throw new InvalidOperationException("Duplicate StringKey: "+key);
                    foreach(string key in keys)
                    {
                        string filename=key;foreach(char invalid in Path.GetInvalidFileNameChars())filename=filename.Replace(invalid,'_');
                        string path=AssetDatabase.GenerateUniqueAssetPath(output+"/SO_"+filename+".asset");
                        var entry=PropertyIdentityEditorService.Create(_entryType,path,key,_addCreatedToCurrentDatabase?_databaseSO:null);
                        target?.InitializeEntry(entry);
                        if(_addCreatedToCurrentDatabase)ManageAddSO(entry);
                        Selection.activeObject=entry;
                    }
                    _keyBatchInput="";RefreshSharedCache();ShowNotification(new GUIContent("Property creation complete; no compilation required."));
                }
                catch(Exception error){EditorUtility.DisplayDialog("Cannot Create Property",error.Message,"OK");}
            }
        }
    }
}
