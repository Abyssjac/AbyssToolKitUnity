using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Abyss.PrefabPalette.Editor
{
    [InitializeOnLoad]
    public static class EditorSelectionRouting
    {
        const string Prefix = "Abyss.PrefabPalette.Selection.";
        public static bool PreferEditingRoot
        { get => EditorPrefs.GetBool(Prefix + "Enabled", true); set => EditorPrefs.SetBool(Prefix + "Enabled", value); }
        public static int MaxParentSteps
        { get => Mathf.Clamp(EditorPrefs.GetInt(Prefix + "Depth", 5), 1, 32); set => EditorPrefs.SetInt(Prefix + "Depth", Mathf.Clamp(value, 1, 32)); }
        public static bool AutoCollapseAfterRedirect
        { get => EditorPrefs.GetBool(Prefix + "RestoreExpansion", true); set => EditorPrefs.SetBool(Prefix + "RestoreExpansion", value); }

        static SceneView gestureView;
        static GameObject hit;
        static Vector2 down;
        static bool armed, dragged, multi;
        static Object[] previous;
        static int generation;
        static HierarchyExpansionSnapshot expansion;

        static EditorSelectionRouting() { SceneView.beforeSceneGui += Observe; }

        public static GameObject Resolve(GameObject clicked, int maxParentSteps = -1)
        {
            if (clicked == null) return null;
            int limit = maxParentSteps < 0 ? MaxParentSteps : Mathf.Clamp(maxParentSteps, 0, 32);
            var path = new HashSet<Transform>();
            var node = clicked.transform;
            for (int step = 0; node != null && step <= limit; step++, node = node.parent)
            {
                path.Add(node);
                var components = node.GetComponents<MonoBehaviour>();
                foreach (var component in components)
                    if (component is IEditorSelectionBoundary) return clicked;
                bool hasOwner = false;
                foreach (var component in components)
                {
                    if (!(component is IEditorSelectionRoot owner)) continue;
                    hasOwner = true;
                    if (owner.SelectionRoot == null) continue;
                    if (node == clicked.transform && owner.SelectionRoot == clicked) return clicked;
                    var roots = owner.SelectionVisualRoots;
                    if (roots != null)
                        foreach (var root in roots)
                            if (root != null && path.Contains(root)) return owner.SelectionRoot;
                }
                if (hasOwner) return clicked;
            }
            return clicked;
        }

        static void Observe(SceneView view)
        {
            var e = Event.current;
            if (e == null) return;
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                generation++;
                armed = false;
                expansion = null;
                if (Application.isPlaying || e.alt || e.clickCount > 1 || PrefabStageUtility.GetCurrentPrefabStage() != null
                    || AuthoringSceneInput.IsCaptured || GUIUtility.hotControl != 0) return;
                hit = HandleUtility.PickGameObject(e.mousePosition, false);
                if (hit == null || EditorUtility.IsPersistent(hit)) return;
                down = e.mousePosition;
                gestureView = view;
                dragged = false;
                armed = true;
                multi = e.shift || e.control || e.command;
                previous = Selection.objects;
                if (PreferEditingRoot && AutoCollapseAfterRedirect)
                    expansion = HierarchyExpansionSnapshot.Capture(hit, MaxParentSteps);
            }
            if (!armed || gestureView != view) return;
            if (e.type == EventType.MouseDrag && (e.mousePosition - down).sqrMagnitude > 16) dragged = true;
            if (e.type != EventType.MouseUp || e.button != 0) return;
            armed = false;
            if (dragged || AuthoringSceneInput.IsCaptured) return;
            var clicked = hit;
            var source = view;
            var old = previous;
            var snapshot = expansion;
            bool multiple = multi;
            int token = generation;
            EditorApplication.delayCall += () =>
            {
                if (token != generation || source == null || !source.hasFocus || clicked == null
                    || Application.isPlaying || AuthoringSceneInput.IsCaptured) return;
                var target = PreferEditingRoot ? Resolve(clicked) : clicked;
                if (PreferEditingRoot && target == clicked) return;
                // Native selection must have performed an object pick; leave handle clicks alone.
                var native = Selection.objects;
                var prefabRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(clicked);
                bool picked = System.Array.IndexOf(native, clicked) >= 0 || System.Array.IndexOf(native, target) >= 0
                    || (prefabRoot != null && System.Array.IndexOf(native, prefabRoot) >= 0);
                if (!picked && multiple)
                {
                    picked = native.Length != (old?.Length ?? 0);
                    if (!picked) foreach (var item in native)
                        if (System.Array.IndexOf(old, item) < 0) { picked = true; break; }
                }
                if (!picked) return;
                if (multiple)
                {
                    var objects = new List<Object>(old ?? new Object[0]);
                    if (objects.Contains(target)) objects.Remove(target); else objects.Add(target);
                    Selection.objects = objects.ToArray();
                }
                else Selection.activeGameObject = target;
                if (PreferEditingRoot && target != clicked && AutoCollapseAfterRedirect && snapshot != null)
                    EditorApplication.delayCall += () =>
                    {
                        if (token == generation && target != null && AutoCollapseAfterRedirect
                            && System.Array.IndexOf(Selection.objects, target) >= 0)
                            snapshot.Restore(target);
                    };
            };
        }
    }
}
