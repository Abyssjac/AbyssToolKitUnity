using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Abyss.PrefabPalette.Editor
{
    // Isolate Unity's internal Hierarchy APIs. Supports both legacy IMGUI and Unity 6.6's
    // UI Toolkit Hierarchy. Unsupported windows keep normal selection without restoration.
    public sealed class HierarchyExpansionSnapshot
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly MethodInfo ObjectId = typeof(UnityEngine.Object).GetMethod("GetEntityId")
            ?? typeof(UnityEngine.Object).GetMethod("GetInstanceID");
        static readonly MethodInfo SetExpanded = typeof(EditorWindow).Assembly.GetType("UnityEditor.IHierarchyWindow")
            ?.GetMethod("SetExpanded", Flags);
        static readonly Dictionary<Type, Backend> Backends = new Dictionary<Type, Backend>();

        sealed class Backend
        {
            public MethodInfo legacyRead, getNode, isExpanded;
            public PropertyInfo viewProperty, sourceProperty;
            public bool Valid => SetExpanded != null && ObjectId != null
                && (legacyRead != null || viewProperty != null && sourceProperty != null && getNode != null && isExpanded != null);

            public bool TryRead(EditorWindow window, GameObject item, out bool expanded)
            {
                expanded = false;
                if (!Valid || window == null || item == null) return false;
                var id = ObjectId.Invoke(item, null);
                if (legacyRead != null)
                {
                    if (!(legacyRead.Invoke(window, null) is Array ids)) return false;
                    foreach (var value in ids) if (value.Equals(id)) { expanded = true; break; }
                    return true;
                }
                var view = viewProperty.GetValue(window, null);
                if (view == null) return false;
                var source = sourceProperty.GetValue(view, null);
                if (source == null) return false;
                var node = getNode.Invoke(source, new[] { id });
                expanded = (bool)isExpanded.Invoke(view, new[] { node });
                return true;
            }
        }

        sealed class WindowState
        {
            public EditorWindow window;
            public readonly Dictionary<GameObject, bool> expanded = new Dictionary<GameObject, bool>();
        }
        readonly List<WindowState> windows = new List<WindowState>();
        readonly List<GameObject> clickPath = new List<GameObject>();

        static Backend For(Type type)
        {
            if (Backends.TryGetValue(type, out var backend)) return backend;
            backend = new Backend();
            if (SetExpanded != null && SetExpanded.DeclaringType.IsAssignableFrom(type))
            {
                backend.legacyRead = type.GetMethod("GetExpandedIDs", Flags);
                backend.viewProperty = type.GetProperty("View", Flags);
                backend.sourceProperty = backend.viewProperty?.PropertyType.GetProperty("Source", Flags);
                if (ObjectId != null && backend.sourceProperty != null)
                {
                    backend.getNode = backend.sourceProperty.PropertyType.GetMethod("GetNodeFromEntityId", Flags, null, new[] { ObjectId.ReturnType }, null);
                    if (backend.getNode != null)
                        backend.isExpanded = backend.viewProperty.PropertyType.GetMethod("IsExpanded", Flags, null, new[] { backend.getNode.ReturnType.MakeByRefType() }, null);
                }
            }
            Backends.Add(type, backend);
            return backend;
        }

        public static bool Supported
        {
            get
            {
                foreach (var window in Resources.FindObjectsOfTypeAll<EditorWindow>())
                    if (For(window.GetType()).Valid) return true;
                return false;
            }
        }

        public static HierarchyExpansionSnapshot Capture(GameObject clicked, int maxParentSteps)
        {
            if (clicked == null) return null;
            var snapshot = new HierarchyExpansionSnapshot();
            for (var node = clicked.transform; node != null && snapshot.clickPath.Count <= maxParentSteps; node = node.parent)
                snapshot.clickPath.Add(node.gameObject);
            foreach (var window in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                var backend = For(window.GetType());
                if (!backend.Valid) continue;
                var state = new WindowState { window = window };
                try
                {
                    foreach (var item in snapshot.clickPath)
                        if (backend.TryRead(window, item, out bool expanded)) state.expanded.Add(item, expanded);
                    if (state.expanded.Count > 0) snapshot.windows.Add(state);
                }
                catch (Exception) { /* Closing or uninitialized windows must not affect selection. */ }
            }
            return snapshot.windows.Count > 0 ? snapshot : null;
        }

        public void Restore(GameObject editingRoot)
        {
            if (editingRoot == null) return;
            int end = clickPath.IndexOf(editingRoot);
            if (end < 0) return;
            foreach (var state in windows)
            {
                if (state.window == null) continue;
                try
                {
                    // Only nodes on the original click path which were closed before the click.
                    // Single-node collapse preserves descendants' own expansion flags.
                    for (int i = 0; i <= end; i++)
                    {
                        var item = clickPath[i];
                        if (item != null && state.expanded.TryGetValue(item, out bool wasExpanded) && !wasExpanded)
                            SetExpanded.Invoke(state.window, new[] { ObjectId.Invoke(item, null), (object)false });
                    }
                    state.window.Repaint();
                }
                catch (Exception) { /* Graceful fallback when Unity changes internal APIs. */ }
            }
        }
    }
}
