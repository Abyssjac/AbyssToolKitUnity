# GameSystem

## Entry points

- [MyGameSystem.cs](../../Runtime/Utility/GameSystem/MyGameSystem.cs)
- [AbyssGameSetupWindow.cs](../../Editor/Utility/GameSystem/AbyssGameSetupWindow.cs)
- [User workflow and API](../Human/GameSystem.md)

## When to use and how to implement

Find all existing bootstrap prefabs and launch scenes before creating anything. Resolve the connected parent Variant, its managedServices reference and nested overrides. New project only: use AbyssTools/GameSetup. Use the same Variant as a scene root for every independent entry. The base prefab already carries MyGameSystem.

## Ownership and constraints

Keep the assigned Services direct child inactive in the asset. MyGameSystem claims the root at -10000 and activates that subtree. Put persistent canvas services on individual child prefabs. Keep scene HUD, cameras with scene references and run state with their scene. Hosted services can use MyGameSystem.Owns(this) to defer persistence. Never duplicate a legacy array entry as a managed child.

## Verification

Play each entry alone and round-trip A → B → A. Check one root, one enabled instance per service, stable object identity and clean scene-owned listeners. Re-run AI Setup and diff outside its markers.

## Related work

[SceneSystem](SceneSystem.md) · [PropertyDatabase](PropertyDatabase.md) · [DebugTerminal](DebugTerminal.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
