using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Abyss.PrefabPalette.Editor
{
    public sealed class PrefabPlacement
    {
        public Vector3 position;
        public Quaternion rotation;
        public Transform parent;
        public object userData;
    }
    public interface IPrefabPlacementAdapter
    {
        bool Handles(GameObject prefab);
        bool TryResolve(GameObject prefab,Ray ray,out PrefabPlacement placement);
        void Configure(GameObject instance,PrefabPlacement placement);
    }
    public static class PrefabPlacementService
    {
        static IPrefabPlacementAdapter[] adapters;
        static IPrefabPlacementAdapter[] Adapters
        {
            get
            {
                if(adapters==null)
                {
                    var list=new System.Collections.Generic.List<IPrefabPlacementAdapter>();
                    foreach(var t in TypeCache.GetTypesDerivedFrom<IPrefabPlacementAdapter>())
                        if(!t.IsAbstract&&!t.IsInterface)list.Add((IPrefabPlacementAdapter)Activator.CreateInstance(t));
                    adapters=list.ToArray();
                }
                return adapters;
            }
        }
        public static bool Resolve(PrefabPaletteItem item,Ray ray,float fallbackY,out PrefabPlacement placement,out IPrefabPlacementAdapter adapter)
        {
            placement=null;adapter=null;
            if(item==null||item.prefab==null||!PrefabUtility.IsPartOfPrefabAsset(item.prefab))return false;
            foreach(var candidate in Adapters)if(candidate.Handles(item.prefab))
            {adapter=candidate;return candidate.TryResolve(item.prefab,ray,out placement);}
            Vector3 point,normal;
            Physics.SyncTransforms();
            if(Physics.Raycast(ray,out var hit,10000,~0,QueryTriggerInteraction.Ignore)){point=hit.point;normal=hit.normal;}
            else
            {
                var plane=new Plane(Vector3.up,new Vector3(0,fallbackY,0));
                if(!plane.Raycast(ray,out float distance))return false;
                point=ray.GetPoint(distance);normal=Vector3.up;
            }
            Quaternion rotation=item.prefab.transform.rotation;
            if(item.alignToNormal)rotation=Quaternion.FromToRotation(rotation*Vector3.up,normal)*rotation;
            placement=new PrefabPlacement{position=point,rotation=rotation};return true;
        }
        public static GameObject Create(PrefabPaletteItem item,PrefabPlacement placement,IPrefabPlacementAdapter adapter)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Palette authoring is only available outside Play Mode.");
            Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Place "+item.menuPath);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(item.prefab,placement.parent);
            Undo.RegisterCreatedObjectUndo(go,"Place prefab");
            go.transform.SetPositionAndRotation(placement.position,placement.rotation);
            adapter?.Configure(go,placement);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            Selection.activeGameObject=go;EditorSceneManager.MarkSceneDirty(go.scene);Undo.CollapseUndoOperations(group);
            return go;
        }
    }
}
