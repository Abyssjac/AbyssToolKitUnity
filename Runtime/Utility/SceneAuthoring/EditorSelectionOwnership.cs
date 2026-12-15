using System.Collections.Generic;
using UnityEngine;
namespace Abyss.PrefabPalette
{
    // A manager/container may mark a boundary without becoming a selection target.
    public interface IEditorSelectionBoundary { }
    public interface IEditorSelectionRoot
    {
        GameObject SelectionRoot { get; }
        IEnumerable<Transform> SelectionVisualRoots { get; }
    }
}
