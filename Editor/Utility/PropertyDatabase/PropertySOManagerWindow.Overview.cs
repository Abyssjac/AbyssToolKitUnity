using JackyUtility.Editor.PropertyDatabaseOverview;
using UnityEngine;

namespace JackyUtility
{
    public partial class PropertySOManagerWindow
    {
        private void DrawDatabaseOverviewSection()
        {
            if (GUILayout.Button("Open Overview", GUILayout.Width(110)))
                PropertyDatabaseOverviewWindow.Open(_databaseSO);
        }
    }
}
