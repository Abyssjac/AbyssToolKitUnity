using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace JackyUtility
{
    public static class PropertyDatabaseLinkResolver
    {
        private static readonly Dictionary<Type,List<ScriptableObject>> Registered=new();
        static PropertyDatabaseLinkResolver()
        { EditorApplication.projectChanged+=Registered.Clear;Undo.undoRedoPerformed+=Registered.Clear; }
        public static ScriptableObject ResolveDatabase(Type type,out string error)
        {
            error=null;
            if(type==null||!typeof(DatabaseBase).IsAssignableFrom(type)){error="Database type must inherit DatabaseBase";return null;}
            if(!Registered.TryGetValue(type,out var matches))
            {
                matches=new List<ScriptableObject>();
                foreach(string guid in AssetDatabase.FindAssets("t:Prefab"))
                {
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));if(prefab==null)continue;
                    foreach(var manager in prefab.GetComponentsInChildren<PropertyDatabaseManager>(true))
                    {
                        var list=new SerializedObject(manager).FindProperty("allDatabases");if(list==null)continue;
                        for(int i=0;i<list.arraySize;i++)
                        {
                            var db=list.GetArrayElementAtIndex(i).objectReferenceValue as DatabaseBase;
                            if(db!=null&&db.GetType()==type&&!matches.Contains(db))matches.Add(db);
                        }
                    }
                }
                Registered[type]=matches;
            }
            if(matches.Count!=1){error=matches.Count==0?type.Name+" not registered":"Multiple registered "+type.Name+" assets";return null;}
            return matches[0];
        }
        public static List<PropertyEntry> Entries(ScriptableObject database)
        {
            var result=new List<PropertyEntry>();if(database is not DatabaseBase)return result;
            var entries=new SerializedObject(database).FindProperty("entries");if(entries==null)return result;
            for(int i=0;i<entries.arraySize;i++)if(entries.GetArrayElementAtIndex(i).objectReferenceValue is PropertyEntry entry&&!result.Contains(entry))result.Add(entry);
            return result;
        }
    }
}
