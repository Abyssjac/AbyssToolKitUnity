using UnityEditor;
using UnityEngine;
namespace Abyss.PrefabPalette.Editor
{
    [CustomEditor(typeof(PrefabPaletteProperty))]
    public sealed class PrefabPalettePropertyEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();var p=(PrefabPaletteProperty)target;
            using(new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
                EditorGUILayout.PropertyField(serializedObject.FindProperty("fixedId"));
            }
            if(GUILayout.Button("Copy Fixed ID"))GUIUtility.systemCopyBuffer=p.FixedId;
            EditorGUILayout.PropertyField(serializedObject.FindProperty("stringKey"),new GUIContent("StringKey"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("items"),true);
            serializedObject.ApplyModifiedProperties();
            var paths=new System.Collections.Generic.HashSet<string>();
            foreach(var item in p.items)
            {
                if(item.prefab==null)EditorGUILayout.HelpBox("A menu entry has no prefab.",MessageType.Warning);
                if(string.IsNullOrWhiteSpace(item.menuPath)||!paths.Add(item.menuPath.Trim('/')))
                    EditorGUILayout.HelpBox("Menu paths must be nonempty and unique within this palette.",MessageType.Warning);
            }
        }
    }
}
