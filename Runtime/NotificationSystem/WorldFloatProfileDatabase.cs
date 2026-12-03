using JackyUtility;
using UnityEngine;

[CreateAssetMenu(
    fileName = "WorldFloatProfileDB_",
    menuName = "AllPropertyDatabases/WorldFloatProfileDatabase")]
public class WorldFloatProfileDatabase
    : PropertyDatabase<WorldFloatProfileProperty>
{
#if UNITY_EDITOR
    [ContextMenu("Collect Entries From Folder")]
    private void CollectEntriesFromFolder()
    {
        base.EditorCollectFromFolder();
    }
#endif
}
