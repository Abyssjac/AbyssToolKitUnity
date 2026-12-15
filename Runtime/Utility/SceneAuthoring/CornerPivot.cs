using System.Collections.Generic;
using UnityEngine;

namespace Abyss.PrefabPalette
{
    /// <summary>Declares an item's authored editing root and the visual subtrees it owns.</summary>
    [DisallowMultipleComponent]
    public sealed class CornerPivot : MonoBehaviour, IEditorSelectionRoot
    {
        [Tooltip("Main visual subtree. The corner pivot is this GameObject's Transform; this component does not move mesh vertices.")]
        public Transform content;
        [Tooltip("Other visual subtrees which should select this editing root. Functional anchors can remain unlisted.")]
        public Transform[] additionalSelectionRoots = new Transform[0];

        // Generated visuals are transient registrations, never serialized prefab/scene references.
        readonly HashSet<Transform> generatedRoots = new HashSet<Transform>();
        public GameObject SelectionRoot => gameObject;
        public IEnumerable<Transform> SelectionVisualRoots
        {
            get
            {
                if (content != null) yield return content;
                if (additionalSelectionRoots != null)
                    foreach (var root in additionalSelectionRoots)
                        if (root != null && root != content) yield return root;
                foreach (var root in generatedRoots)
                    if (root != null) yield return root;
            }
        }

        public void RegisterGeneratedVisual(Transform root)
        {
            generatedRoots.RemoveWhere(item => item == null);
            if (root != null) generatedRoots.Add(root);
        }

        public void UnregisterGeneratedVisual(Transform root) => generatedRoots.Remove(root);

        public static void RegisterGenerated(Component owner, Transform visual)
        {
            if (owner == null || visual == null) return;
            for (var node = owner.transform; node != null; node = node.parent)
            {
                // Registration follows the nearest authored editing object, not a gameplay type.
                if (node.GetComponent<IEditorSelectionBoundary>() != null) return;
                var pivot = node.GetComponent<CornerPivot>();
                if (pivot != null) { pivot.RegisterGeneratedVisual(visual); return; }
            }
        }
    }
}
