using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace JackyUtility.Editor.PropertyDatabaseOverview
{
    internal sealed class PropertyDeletionPlan
    {
        internal PropertyDatabaseViewModel Model;
        internal readonly List<PropertyEntry> Assets=new();
        internal readonly List<ScriptableObject> Databases=new();
        internal readonly List<string> Ids=new();
        public readonly List<string> BlockingReferences=new();
        public bool IsBlocked=>BlockingReferences.Count>0;
        public bool RequiresCompilation=>false;
        public string BuildConfirmationMessage()=>"Move "+Assets.Count+" Property assets to the Recycle Bin and remove their database registrations?\nFixed IDs are retired; no source files are changed.\n\n"+string.Join("\n",Assets.Select(a=>AssetDatabase.GetAssetPath(a)));
        public string BuildBlockingMessage(int maxLines=16)=>string.Join("\n",BlockingReferences.Take(maxLines));
    }
    /// <summary>Preflight both Unity object dependencies and serialized fixed-ID strings; never rewrite caller references.</summary>
    internal static class PropertyDatabaseDeletionCoordinator
    {
        public static bool HasPendingDeletion=>false;
        public static bool TryResumePendingDeletion(out string message){message="No fixed-ID deletion is pending.";return false;}
        public static bool TryBuildPlan(PropertyDatabaseViewModel model,IEnumerable<string> requested,out PropertyDeletionPlan plan,out string error)
        {
            plan=null;error=null;
            if(model?.Database==null){error="Select a database first.";return false;}
            var ids=new HashSet<string>((requested??Array.Empty<string>()).Where(id=>!string.IsNullOrWhiteSpace(id)),StringComparer.Ordinal);
            if(ids.Count==0){error="Select a valid FixedId.";return false;}
            var result=new PropertyDeletionPlan{Model=model};result.Ids.AddRange(ids);
            foreach(string guid in AssetDatabase.FindAssets("t:"+model.EntryType.Name))
            {
                var asset=AssetDatabase.LoadAssetAtPath<PropertyEntry>(AssetDatabase.GUIDToAssetPath(guid));
                if(asset!=null&&ids.Contains(asset.FixedId)&&!result.Assets.Contains(asset))result.Assets.Add(asset);
            }
            if(result.Assets.Count==0){error="No matching Property assets.";return false;}
            foreach(string guid in AssetDatabase.FindAssets("t:ScriptableObject"))
            {
                var db=AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                if(db!=null&&PropertyDatabaseOverviewModelBuilder.TryResolveDatabaseTypes(db.GetType(),out var entryType)&&entryType==model.EntryType)result.Databases.Add(db);
            }
            var targetPaths=new HashSet<string>(result.Assets.Select(AssetDatabase.GetAssetPath),StringComparer.OrdinalIgnoreCase);
            var dbPaths=new HashSet<string>(result.Databases.Select(AssetDatabase.GetAssetPath),StringComparer.OrdinalIgnoreCase);
            foreach(var asset in result.Assets)
                if(!AssetDatabase.IsOpenForEdit(asset))result.BlockingReferences.Add("Read-only asset: "+AssetDatabase.GetAssetPath(asset));
            var extensions=new HashSet<string>(StringComparer.OrdinalIgnoreCase){".asset",".prefab",".unity",".anim",".controller",".json"};
            foreach(string path in AssetDatabase.GetAllAssetPaths())
            {
                if(!path.StartsWith("Assets/",StringComparison.Ordinal)||!extensions.Contains(Path.GetExtension(path))||targetPaths.Contains(path)||dbPaths.Contains(path)||!File.Exists(path))continue;
                try
                {
                    if(AssetDatabase.GetDependencies(path,false).Any(targetPaths.Contains))result.BlockingReferences.Add("Asset reference: "+path);
                    else
                    {
                        string text=File.ReadAllText(path);
                        if(ids.Any(id=>text.Contains(id)))result.BlockingReferences.Add("Serialized ID reference (review before purge): "+path);
                    }
                }
                catch(Exception e){result.BlockingReferences.Add("Cannot inspect "+path+": "+e.Message);}
            }
            plan=result;return true;
        }
        public static bool TryStart(PropertyDeletionPlan plan,out string message)
        {
            message="";
            if(plan==null||plan.IsBlocked){message=plan?.BuildBlockingMessage()??"Missing plan.";return false;}
            // Recheck immediately before mutation; a previously built UI plan may be stale.
            if(!TryBuildPlan(plan.Model,plan.Ids,out var fresh,out message)||fresh.IsBlocked)
            {message=fresh?.BuildBlockingMessage()??message;return false;}
            foreach(var db in fresh.Databases)
                foreach(var asset in fresh.Assets)
                    if(PropertyDatabaseEntryEditorService.Contains(db,asset)&&!PropertyDatabaseEntryEditorService.TryRemove(db,asset,out message))return false;
            foreach(var asset in fresh.Assets)
            {
                string path=AssetDatabase.GetAssetPath(asset);
                if(!AssetDatabase.MoveAssetToTrash(path)){message="Could not move asset to Recycle Bin: "+path;return false;}
            }
            message="Purged "+fresh.Assets.Count+" Property assets; no compilation was required.";return true;
        }
    }
}
