using JackyUtility.Editor.PropertyDatabaseOverview;
using UnityEditor;
using UnityEngine;

namespace JackyUtility
{
    public partial class PropertySOManagerWindow
    {
        private void DrawDatabaseOverviewSection()
        {
            EditorGUILayout.LabelField("Database Overview", EditorStyles.boldLabel);
            EditorGUILayout.LabelField(
                "Inspect, group, sort, validate, and edit the selected database entries.",
                EditorStyles.wordWrappedMiniLabel);

            using (new EditorGUI.DisabledScope(
                       _databaseSO == null || _entryType == null || _enumType == null))
            {
                if (GUILayout.Button("Open Database Overview"))
                    PropertyDatabaseOverviewWindow.Open(_databaseSO);
            }
        }
    }
}
