# CharacterVisual

## Entry points

- [CharacterVisualHost.cs](../../Runtime/MovementEssential/CharacterVisual/CharacterVisualHost.cs)
- [CharacterVisualWindow.cs](../../Editor/MovementEssential/CharacterVisual/CharacterVisualWindow.cs)
- [User workflow and API](../Human/CharacterVisual.md)

## When to use and how to implement

Reuse CharacterVisualDatabase and CharacterVisualProperty. Use AbyssTools/CharacterVisual for both Import Character and Tune Character. Keep project profiles, wrappers and source models in Assets. Use the existing CharacterVisualEditorUtility when automating application.

## Ownership and constraints

Keep profileId stable. The visual child owns offsets, scale and animation; the gameplay root keeps movement and collision. Only apply controller dimensions on explicit opt-in. CharacterVisualHost.Bind disables root motion and rebinds PlayerAnimationController. Setting profileId alone does not replace a model.

## Verification

Preview the actual Avatar, controller and a clip. Test both tabs, Undo on a scene instance, prefab overrides, collision unchanged when unchecked and visibility toggling.

## Related work

[PropertyDatabase](PropertyDatabase.md) · [PlayerMovement](PlayerMovement.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
