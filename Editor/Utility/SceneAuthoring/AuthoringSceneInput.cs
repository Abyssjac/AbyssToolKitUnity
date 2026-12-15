namespace Abyss.PrefabPalette.Editor
{
    // Input capture blocks palette placement/selection. Tool hiding is independent:
    // decoration editing hides native handles but must still allow sprite placement.
    public static class AuthoringSceneInput
    {
        public static System.Func<bool> Captured;
        public static System.Func<bool> HideTransformTools;
        public static bool IsCaptured=>Captured!=null&&Captured();
        public static bool AreTransformToolsHidden=>HideTransformTools!=null&&HideTransformTools();
    }
}
