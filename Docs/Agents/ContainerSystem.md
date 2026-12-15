# ContainerSystem

## Entry points

- [GeneralContainer.cs](../../Runtime/Utility/ContainerSystem/GeneralContainer.cs)
- [UI_Container.cs](../../Runtime/Utility/ContainerSystem/UI/UI_Container.cs)
- [User workflow and API](../Human/ContainerSystem.md)

## When to use and how to implement

Choose the project's existing container implementation first. For a new FixedId inventory use Container<string> for counts, separate PropertyEntry definitions, and ContainerPropertyLookup<TEntry> for resolution. Configure stack limits from definition data.

## Ownership and constraints

Use TryAddItem/TryRemoveItem for all-or-nothing changes, or the explicit excess/lack variants for partial transactions. Update UI through OnContainerChanged or an existing lookup binding. Have the project own capacity, reward policy, events, filtering and optional persistence.

## Verification

Try invalid IDs, full inventory, partial stacks, failed removals, repeated bind/unbind and an item rename. Emit feedback only for a committed change.

## Related work

[PropertyDatabase](PropertyDatabase.md) · [UISystem](UISystem.md) · [NotificationSystem](NotificationSystem.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
