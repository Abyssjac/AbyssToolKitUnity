# CameraSystem

## Entry points

- [AllCameraManager.cs](../../Runtime/MovementEssential/Camera/AllCameraManager.cs)
- [CameraThirdPerson.cs](../../Runtime/MovementEssential/Camera/CameraThirdPerson.cs)
- [User workflow and API](../Human/CameraSystem.md)

## When to use and how to implement

Find the current AllCameraManager, registered CameraBase rigs and default CameraMode. Choose a regular SwitchCameraMode for long-lived changes. Use a paired override for a temporary shot. Reuse PlayerMovementCameraBinding where applicable.

## Ownership and constraints

Check the bool result before taking ownership of an override. A second caller must never end another caller's override. Track CameraThirdPerson snapshots at the caller and restore them only for the original target. Use owner-based camera locks separately from movement.

## Verification

Exercise unavailable modes, nested override attempts, target change during a shot, cleanup after scene unload and independent movement/input unlock.

## Related work

[Timeline](Timeline.md) · [PlayerMovement](PlayerMovement.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
