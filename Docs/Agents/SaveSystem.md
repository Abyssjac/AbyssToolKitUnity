# SaveSystem

## Entry points

- [GameSaveManager.cs](../../Runtime/SaveSystem/GameSaveManager.cs)
- [IGameSavable.cs](../../Runtime/SaveSystem/IGameSavable.cs)
- [User workflow and API](../Human/SaveSystem.md)

## When to use and how to implement

Confirm that disk persistence is required. Reuse GameSaveManager and a project-owned IGameSavable per section. Register when the manager and owner are ready; unregister on teardown. Use an explicit IGameSaveBackend when replacing file storage.

## Ownership and constraints

Use a unique stable SaveKey, SaveVersion and deliberate LoadOrder. CaptureSaveJson serializes runtime state with FixedId references. RestoreSaveJson receives the payload, so plan version conversion explicitly. Handle OnNoSaveData. Never silently enable storage for a scene-only feature.

## Verification

Use a disposable backend for round-trip tests. Verify a new game, missing section, duplicate keys, ordering, old data and cleanup. Never delete user saves during verification.

## Related work

[SceneSystem](SceneSystem.md) · [PropertyDatabase](PropertyDatabase.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
