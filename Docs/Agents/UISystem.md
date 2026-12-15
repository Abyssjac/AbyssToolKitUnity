# UISystem

## Entry points

- [UIStyleProperty.cs](../../Runtime/UISystem/UIStyleProperty.cs)
- [UIStyleBuilderWindow.cs](../../Editor/UISystem/UIStyleBuilderWindow.cs)
- [User workflow and API](../Human/UISystem.md)

## When to use and how to implement

Use AbyssTools/UISystem/UI Style Builder for project styles and UI Track Manager for existing widgets. Inspect UIStyleDatabase, UIVisualStyleLibrary and CustomUIComponentLibrary before creating controls. Prefer existing BetterButton or UiButtonClickRelay where appropriate.

## Ownership and constraints

The project controller implements IGeneralPanelOwner through SceneSystem. UI renders authoritative state. Use UiFeedback.BeginOperation and Emit for semantic requests and a single project listener for audio. Avoid duplicate native-click and business-event feedback.

## Verification

Test mouse and submit, one gesture producing one intended sound, style fallback, close veto, nested Stack/Overlay panels and recovery after unexpected disable.

## Related work

[SceneSystem](SceneSystem.md) · [AudioSystem](AudioSystem.md) · [PropertyDatabase](PropertyDatabase.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
