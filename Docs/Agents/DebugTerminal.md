# DebugTerminal

## Entry points

- [TerminalManager.cs](../../Runtime/DebugTerminal/TerminalManager.cs)
- [TerminalInput.cs](../../Runtime/DebugTerminal/TerminalInput.cs)
- [User workflow and API](../Human/DebugTerminal.md)

## When to use and how to implement

Place Others/DebugTerminal/Prefabs/Terminal.prefab once at a scene root or in Services. Make a project Variant for font, shortcuts and command switches. Register project commands in one project commands class after TerminalManager.Awake (-500). Gate project references with UNITY_EDITOR || ABYSS_TERMINAL_PLAYER.

## Ownership and constraints

Use TerminalCommand callbacks returning TerminalCommandResult. Resolve services at invocation, return the actual outcome and keep business APIs independent. Disable the bundled scene/cam switch before replacing that ID. Do not bring back IDebuggable or a second console. Project listeners own cursor, gameplay locks and restoration. Keep TMP onSubmit as the only dispatch path; retain bounded multiline output.

## Verification

Check mixed case, duplicate registration, missing services, completion, single submit per frame, focus recovery, search isolation, close and transition. Verify both Player configurations and strip scene references on exclusion.

## Related work

[SceneSystem](SceneSystem.md) · [CameraSystem](CameraSystem.md) · [GameSystem](GameSystem.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
