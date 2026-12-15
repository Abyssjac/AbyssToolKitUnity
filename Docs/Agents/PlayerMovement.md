# PlayerMovement

## Entry points

- [PlayerAgent.cs](../../Runtime/MovementEssential/Player/PlayerAgent.cs)
- [PlayerManager.cs](../../Runtime/MovementEssential/Player/PlayerManager.cs)
- [User workflow and API](../Human/PlayerMovement.md)

## When to use and how to implement

Choose PlayerRootCC or PlayerRootRB after checking existing simulation ownership. Bind project InputActionReferences and a movement reference. Register PlayerAgent through its supported lifecycle and select the active agent through PlayerManager.

## Ownership and constraints

Keep character physics, input interpretation and Animator binding distinct. Use AcquireActivePlayerMovementLock/ReleaseActivePlayerMovementLock with the same owner. When the active actor can change, track the actual locked agent for release. Avoid adding a competing movement loop.

## Verification

Verify independent movement, teleport, disabled input, overlapping locks and re-enabling the player. Check CC collision or Rigidbody contacts with and without a visual.

## Related work

[CameraSystem](CameraSystem.md) · [CharacterVisual](CharacterVisual.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
