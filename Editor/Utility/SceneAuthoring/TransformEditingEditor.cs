using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Abyss.PrefabPalette.Editor
{
    [InitializeOnLoad]
    public static class TransformEditing
    {
        static Vector3 scaleValue=Vector3.one;
        static TransformEditing(){SceneView.duringSceneGui+=SceneGUI;Selection.selectionChanged+=ReleaseTools;AssemblyReloadEvents.beforeAssemblyReload+=ReleaseTools;}
        static void ReleaseTools(){Tools.hidden=AuthoringSceneInput.AreTransformToolsHidden;scaleValue=Vector3.one;}
        public static ITransformEditProvider Provider(Transform t)
        {foreach(var c in t.GetComponents<MonoBehaviour>())if(c is ITransformEditProvider p)return p;return null;}
        public static void Record(ITransformEditProvider p,string label){Undo.RecordObjects(p.EditUndoTargets.Where(x=>x!=null).Distinct().ToArray(),label);}
        public static void Changed(ITransformEditProvider p)
        {
            var component=p as Component;bool persistent=component!=null&&EditorUtility.IsPersistent(component);
            if(!persistent)p.RefreshAuthoring();
            foreach(var o in p.EditUndoTargets)if(o!=null){EditorUtility.SetDirty(o);if(!EditorUtility.IsPersistent(o))PrefabUtility.RecordPrefabInstancePropertyModifications(o);}
            var c=p as Component;if(c!=null&&c.gameObject.scene.IsValid())EditorSceneManager.MarkSceneDirty(c.gameObject.scene);SceneView.RepaintAll();
        }
        static TransformEditMode Mode(ITransformEditProvider p,Tool t)
        {if(p==null)return TransformEditMode.Direct;var r=p.TransformRules;return t==Tool.Move?r.position:t==Tool.Rotate?r.rotation:t==Tool.Scale?r.scale:TransformEditMode.Locked;}
        static void SceneGUI(SceneView view)
        {
            if(Application.isPlaying){Tools.hidden=false;return;}
            if(AuthoringSceneInput.AreTransformToolsHidden||AuthoringSceneInput.IsCaptured){Tools.hidden=true;return;}
            var transforms=Selection.transforms.Where(t=>!EditorUtility.IsPersistent(t)&&t.gameObject.scene.IsValid()).ToArray();if(transforms.Length==0){Tools.hidden=false;return;}
            var providers=transforms.Select(Provider).ToArray();if(providers.All(p=>p==null)){Tools.hidden=false;return;}
            // Mixed ordinary/authored selection must not let a native group handle bypass authored rules.
            var tool=Tools.current;
            if(tool==Tool.Rect||tool==Tool.Transform){Tools.current=Tool.Move;tool=Tool.Move;}
            bool managed=providers.Any(p=>Mode(p,tool)!=TransformEditMode.Direct);Tools.hidden=managed;
            if(!managed||providers.Any(p=>p==null||Mode(p,tool)!=TransformEditMode.Adapted))return;
            var active=Provider(Selection.activeTransform);if(active==null)active=providers[0];
            var origin=active.EditHandlePosition;var rotation=active.EditHandleRotation;
            if(tool!=Tool.Scale||GUIUtility.hotControl==0)scaleValue=Vector3.one;
            var previousScale=scaleValue;
            EditorGUI.BeginChangeCheck();Vector3 value;
            if(tool==Tool.Move)value=Handles.PositionHandle(origin,rotation);
            else if(tool==Tool.Scale)value=Handles.ScaleHandle(previousScale,origin,rotation,HandleUtility.GetHandleSize(origin));
            else return;
            if(!EditorGUI.EndChangeCheck())return;
            Vector3 factor=Vector3.one;
            if(tool==Tool.Scale){scaleValue=Vector3.Max(value,Vector3.one*.02f);factor=new Vector3(scaleValue.x/previousScale.x,scaleValue.y/previousScale.y,scaleValue.z/previousScale.z);}
            foreach(var p in providers)
            {Record(p,tool==Tool.Move?"Move authored object":"Resize authored object");if(tool==Tool.Move)p.EditMove(p.EditHandlePosition+value-origin);else p.EditResize(factor);Changed(p);}
        }
    }
    [CustomEditor(typeof(Transform)),CanEditMultipleObjects]
    public sealed class AuthoredTransformInspector : UnityEditor.Editor
    {
        UnityEditor.Editor native;
        void OnEnable()
        {
            var type=typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.TransformInspector");
            if(type!=null)native=CreateEditor(targets,type);
        }
        void OnDisable(){if(native!=null)DestroyImmediate(native);}
        public override void OnInspectorGUI()
        {
            var ts=targets.Cast<Transform>().ToArray();var ps=ts.Select(TransformEditing.Provider).ToArray();
            if(ps.All(p=>p==null)){if(native!=null)native.OnInspectorGUI();else DrawDefaultInspector();return;}
            serializedObject.Update();
            bool move=ps.All(p=>p==null||p.TransformRules.position==TransformEditMode.Direct);
            bool rotate=ps.All(p=>p==null||p.TransformRules.rotation==TransformEditMode.Direct);
            bool scale=ps.All(p=>p==null||p.TransformRules.scale==TransformEditMode.Direct);
            using(new EditorGUI.DisabledScope(!move))EditorGUILayout.PropertyField(serializedObject.FindProperty("m_LocalPosition"),new GUIContent("Position"));
            using(new EditorGUI.DisabledScope(!rotate))
            {
                var property=serializedObject.FindProperty("m_LocalRotation");
                float height=EditorGUIUtility.wideMode?EditorGUIUtility.singleLineHeight:EditorGUIUtility.singleLineHeight*2+EditorGUIUtility.standardVerticalSpacing;
                var rect=EditorGUILayout.GetControlRect(true,height);
                EditorGUI.BeginProperty(rect,new GUIContent("Rotation"),property);EditorGUI.showMixedValue=property.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();var euler=EditorGUI.Vector3Field(rect,"Rotation",ts[0].localEulerAngles);
                if(EditorGUI.EndChangeCheck()){Undo.RecordObjects(ts,"Rotate objects");foreach(var t in ts){t.localEulerAngles=euler;PrefabUtility.RecordPrefabInstancePropertyModifications(t);}}
                EditorGUI.showMixedValue=false;EditorGUI.EndProperty();
            }
            using(new EditorGUI.DisabledScope(!scale))EditorGUILayout.PropertyField(serializedObject.FindProperty("m_LocalScale"),new GUIContent("Scale"));
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.HelpBox("Authored fields are read-only here. Use the component parameters or the permitted Scene handles. Scripts can still update Transform.",MessageType.None);
        }
    }
}
