# PropertyDatabase

## Entry points

- [GeneralDataBase.cs](../../Runtime/PropertyDatabase/GeneralDataBase.cs)
- [PropertySOManagerWindow.cs](../../Editor/PropertyDatabase/PropertySOManagerWindow.cs)
- [User workflow and API](../Human/PropertyDatabase.md)

## When to use and how to implement

Use AbyssTools/PropertyDatabase/Property SO Manager. Generate Database creates a PropertyEntry subclass, PropertyDatabase<T> and default assets after compilation. Create Properties adds records. Confirm actual entries via Property Database Overview. Drag each game database SO into the existing PropertyDatabaseManager.allDatabases on the project Variant or its nested database prefab.

## Ownership and constraints

The manager builds a map by concrete database type in Awake. Keep one database per type. Store a string FixedId selected by PropertyDatabaseLink; resolve GetDatabase<T>() then GetById or TryGetById. Keep mutable counts, progress and scene objects outside definitions. For editor tools use a sibling DB reference via nameof, without registering the tool catalog in the game.

## Verification

Test key rename, duplicate as new, missing ID and a direct scene start. Refresh Scan only populates the candidate list. Check the registered entries and runtime map separately.

## Related work

[GameSystem](GameSystem.md) · [ContainerSystem](ContainerSystem.md) · [ToolkitOverview](ToolkitOverview.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
