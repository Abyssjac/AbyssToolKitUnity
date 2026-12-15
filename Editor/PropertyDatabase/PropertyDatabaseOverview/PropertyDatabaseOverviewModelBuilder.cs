using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JackyUtility.Editor.PropertyDatabaseOverview
{
    internal static class PropertyDatabaseOverviewModelBuilder
    {
        public static PropertyDatabaseViewModel Build(ScriptableObject database,IPropertyDatabaseOverviewProvider provider)
        {
            if(database==null||provider==null)throw new ArgumentNullException();
            if(!TryResolveDatabaseTypes(database.GetType(),out Type entryType))throw new InvalidOperationException("Not a PropertyDatabase.");
            var model=new PropertyDatabaseViewModel{Database=database,EntryType=entryType};
            var registered=ReadDatabaseEntries(database,model);
            var assets=new List<ScriptableObject>();
            foreach(var entry in registered)if(entry!=null&&!assets.Contains(entry))assets.Add(entry);
            string folder=ResolveScanFolder(database);
            if(AssetDatabase.IsValidFolder(folder))
            {
                foreach(string guid in AssetDatabase.FindAssets("t:"+entryType.Name,new[]{folder}).OrderBy(g=>AssetDatabase.GUIDToAssetPath(g),StringComparer.Ordinal))
                {
                    var entry=AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                    if(entry!=null&&entryType.IsInstanceOfType(entry)&&!assets.Contains(entry))assets.Add(entry);
                }
            }
            else model.AddIssue("invalid-folder","Scan folder not found: "+folder,PropertyIssueSeverity.Error);
            for(int i=0;i<assets.Count;i++)
            {
                var asset=assets[i];
                if(!(asset is IPropertyEntry identity))continue;
                var entry=new PropertyEntryViewModel
                {
                    FixedId=identity.FixedId??"",StringKey=identity.StringKey??"",Asset=asset,SourceOrder=i,
                    AssetFilename=Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(asset)),State=PropertyEntryState.Normal
                };
                if(!registered.Contains(asset))
                {
                    entry.State|=PropertyEntryState.NotRegistered;
                    entry.AddIssue("not-registered","Asset exists but is not registered in this database.",PropertyIssueSeverity.Warning);
                }
                if(string.IsNullOrWhiteSpace(entry.FixedId))
                {
                    entry.State|=PropertyEntryState.MissingFixedId;
                    entry.AddIssue("missing-fixed-id","FixedId is empty; use creation/import identity tools.",PropertyIssueSeverity.Error);
                }
                if(string.IsNullOrWhiteSpace(entry.StringKey))entry.AddIssue("missing-string-key","StringKey is required.",PropertyIssueSeverity.Error);
                provider.PopulateEntryModel(entry);model.AddEntry(entry);
            }
            foreach(var group in model.Entries.Where(e=>!string.IsNullOrEmpty(e.FixedId)).GroupBy(e=>e.FixedId,StringComparer.Ordinal).Where(g=>g.Count()>1))
                foreach(var entry in group)
                {entry.State|=PropertyEntryState.DuplicateFixedId;entry.AddIssue("duplicate-fixed-id","FixedId is shared by multiple assets: "+group.Key,PropertyIssueSeverity.Error);}
            foreach(var group in model.Entries.Where(e=>!string.IsNullOrWhiteSpace(e.StringKey)).GroupBy(e=>e.StringKey,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1))
                foreach(var entry in group)
                {entry.State|=PropertyEntryState.DuplicateStringKey;entry.AddIssue("duplicate-string-key","StringKey is duplicated: "+group.Key,PropertyIssueSeverity.Error);}
            provider.Validate(model);return model;
        }
        internal static bool TryResolveDatabaseTypes(Type databaseType,out Type entryType)
        {
            entryType=null;
            if(databaseType==null||!typeof(DatabaseBase).IsAssignableFrom(databaseType))return false;
            for(Type type=databaseType;type!=null;type=type.BaseType)
                if(type.IsGenericType&&type.GetGenericTypeDefinition()==typeof(PropertyDatabase<>))
                {entryType=type.GetGenericArguments()[0];return typeof(IPropertyEntry).IsAssignableFrom(entryType);}
            return false;
        }
        private static List<ScriptableObject> ReadDatabaseEntries(ScriptableObject database,PropertyDatabaseViewModel model)
        {
            var result=new List<ScriptableObject>();var list=new SerializedObject(database).FindProperty("entries");
            if(list==null){model.AddIssue("missing-entries","Missing entries array.",PropertyIssueSeverity.Error);return result;}
            for(int i=0;i<list.arraySize;i++)
            {
                var asset=list.GetArrayElementAtIndex(i).objectReferenceValue as ScriptableObject;
                if(asset!=null)result.Add(asset);else model.AddIssue("null-"+i,"Database entry "+i+" is null.",PropertyIssueSeverity.Warning);
            }
            return result;
        }
        private static string ResolveScanFolder(ScriptableObject database)
        {
            return PropertyDatabaseAssetPaths.ResolveScanFolder(database);
        }
    }
}
