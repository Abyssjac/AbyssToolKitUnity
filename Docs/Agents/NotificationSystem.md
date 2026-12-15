# NotificationSystem

## Entry points

- [NotificationManager.cs](../../Runtime/NotificationSystem/NotificationManager.cs)
- [NotificationRequest.cs](../../Runtime/NotificationSystem/NotificationRequest.cs)
- [User workflow and API](../Human/NotificationSystem.md)

## When to use and how to implement

Submit display-only NotificationRequest objects after a business transaction succeeds. Use CreateItemDelta or CreateQuestPaper for side toasts. Use ShowWorldFloat with a registered WorldFloatProfileProperty ID and WorldFloatRequest for world-space feedback.

## Ownership and constraints

Let NotificationManager select the view. A rejected display request must not roll back the transaction. Consumers should not instantiate a parallel toast stack. Keep positioning, localized content and the timing of triggers in the project.

## Verification

Test zero delta, rapid requests at capacity, priorities, invalid world profiles and disappearing anchors. Confirm a declined toast never duplicates a reward.

## Related work

[PropertyDatabase](PropertyDatabase.md) · [ContainerSystem](ContainerSystem.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
