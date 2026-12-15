using UnityEditor;
using UnityEngine;

namespace Abyss.PrefabPalette.Editor
{
    public sealed class GameObjectSelectionSettingsWindow : EditorWindow
    {
        [MenuItem("AbyssTools/SceneAuthoring/Selection Settings")]
        static void Open() => GetWindow<GameObjectSelectionSettingsWindow>("GameObject Selection");

        void OnGUI()
        {
            EditorSelectionRouting.PreferEditingRoot = EditorGUILayout.Toggle("Prefer editing root", EditorSelectionRouting.PreferEditingRoot);
            EditorSelectionRouting.MaxParentSteps = EditorGUILayout.IntField("Maximum parent steps", EditorSelectionRouting.MaxParentSteps);
            EditorSelectionRouting.AutoCollapseAfterRedirect = EditorGUILayout.Toggle("Auto collapse after redirect", EditorSelectionRouting.AutoCollapseAfterRedirect);
            EditorGUILayout.HelpBox("CornerPivot owns Content and Additional Selection Roots. Checks the clicked object, then up to this many parents. Region boundaries stop the search. Hierarchy and Prefab Mode keep native selection.", MessageType.None);
            EditorGUILayout.HelpBox("Auto collapse restores branches opened by the redirected Scene click. Previously expanded branches stay open. Preferences are stored per user, not in the scene.", MessageType.None);
            if (!HierarchyExpansionSnapshot.Supported)
                EditorGUILayout.HelpBox("This Unity version does not expose the expected Hierarchy expansion methods. Root selection remains available; automatic collapse is disabled.", MessageType.Warning);
        }
    }
}
