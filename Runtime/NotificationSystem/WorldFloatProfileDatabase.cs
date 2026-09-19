using JackyUtility;
using UnityEngine;

[CreateAssetMenu(
    fileName = "WorldFloatProfileDB_",
    menuName = "AllPropertyDatabases/WorldFloatProfileDatabase")]
public class WorldFloatProfileDatabase
    : EnumStringKeyedDatabase<WorldFloatProfileProperty, Key_WorldFloatProfilePP>
{
#if UNITY_EDITOR
    [ContextMenu("Collect Entries From Folder")]
    private void CollectEntriesFromFolder()
    {
        base.EditorCollectFromFolder();
    }
#endif
}
