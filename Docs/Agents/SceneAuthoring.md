# SceneAuthoring

## Entry points

- [TransformEditing.cs](../../Runtime/Utility/SceneAuthoring/TransformEditing.cs)
- [TransformEditingEditor.cs](../../Editor/Utility/SceneAuthoring/TransformEditingEditor.cs)
- [User workflow and API](../Human/SceneAuthoring.md)

## When to use and how to implement

Use namespace Abyss.PrefabPalette. Implement ITransformEditProvider on the existing authoring component on the selected GameObject. Set position/rotation/scale independently. Direct delegates to Unity. Locked is editor read-only. Adapted supports Move and Scale; there is no EditRotate callback.

## Ownership and constraints

Supply EditHandlePosition/Rotation and EditUndoTargets. Map EditMove(worldPosition) and EditResize(factor) back to authoritative data and rebuild via RefreshAuthoring. Do not replace the global Transform inspector or enforce locks in Update. Configure CornerPivot for selection ownership, IEditorSelectionBoundary for stopping ascent. Route scene tools through AuthoringSceneInput.

## Verification

Test direct, locked, adapted and mixed selection, Undo/Redo and prefab overrides. Check native Hierarchy and Prefab Mode behavior. Runtime writes remain possible.

## Related work

[PrefabPalette](PrefabPalette.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
