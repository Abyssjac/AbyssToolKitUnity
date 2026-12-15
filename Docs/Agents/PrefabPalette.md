# PrefabPalette

## Entry points

- [PrefabPaletteProperty.cs](../../Runtime/Utility/PrefabPalette/PrefabPaletteProperty.cs)
- [PrefabPlacement.cs](../../Editor/Utility/PrefabPalette/PrefabPlacement.cs)
- [User workflow and API](../Human/PrefabPalette.md)

## When to use and how to implement

Use AbyssTools/PrefabPalette, choose a PrefabPaletteDatabase and enable the relevant palettes. Store the actual project's assets and menu definitions in Assets. Keep menu paths relative to their palette key.

## Ownership and constraints

Implement IPrefabPlacementAdapter in the project Editor assembly for grids, surfaces or attachment rules. Supply a public parameterless constructor for TypeCache discovery. Handles claims a prefab; TryResolve captures a PrefabPlacement; Configure applies project data after creation. Avoid overlapping claims. Respect AuthoringSceneInput.IsCaptured.

## Verification

Test short right-click versus drag, ray hit and fallback, invalid targets, parent, normal alignment, Undo/Redo, and native behavior after closing the window.

## Related work

[SceneAuthoring](SceneAuthoring.md) · [PropertyDatabase](PropertyDatabase.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
