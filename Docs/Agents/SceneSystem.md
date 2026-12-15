# SceneSystem

## Entry points

- [MySceneManager.cs](../../Runtime/SceneSystem/MySceneManager.cs)
- [AllUIManager.cs](../../Runtime/SceneSystem/AllUIManager.cs)
- [User workflow and API](../Human/SceneSystem.md)

## When to use and how to implement

Route gameplay transitions through MySceneManager. Check the enabled Build Profile scenes, SceneEntries and main menu name. Plan a regular load for replacement and an additive load for concurrent content. Check autosave/autoload flags against the project's explicit persistence policy.

## Ownership and constraints

A panel's controller implements IGeneralPanelOwner. RequestOpen/RequestClose through AllUIManager, implement CanClosePanel via IGeneralPanelCloseGuard for drafts. Stack suspends the prior owner, Override clears the stack, Overlay keeps underlying panels visible. Release locks on close and destruction. Local gameplay transitions stay in project APIs.

## Verification

Check missing scene names, repeated additive loads, unload, returning to menu, owner veto and reopening a stacked panel. Confirm old scene objects are released.

## Related work

[GameSystem](GameSystem.md) · [UISystem](UISystem.md) · [SaveSystem](SaveSystem.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
