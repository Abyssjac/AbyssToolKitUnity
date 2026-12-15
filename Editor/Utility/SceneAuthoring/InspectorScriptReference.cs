using UnityEditor;

namespace Abyss.PrefabPalette.Editor
{
    public static class InspectorScriptReference
    {
        public static void Draw(SerializedObject serialized)
        {
            var script = serialized.FindProperty("m_Script");
            if (script == null) return;
            using (new EditorGUI.DisabledScope(true)) EditorGUILayout.PropertyField(script);
        }
    }
}
