# Timeline

## Entry points

- [TimelineManager.cs](../../Runtime/MovementEssential/Timeline/TimelineManager.cs)
- [TimelineManagerEditorWindow.cs](../../Editor/MovementEssential/Timeline/TimelineManagerEditorWindow.cs)
- [User workflow and API](../Human/Timeline.md)

## When to use and how to implement

Use TimelineMgr.prefab and TimelineManager with a PlayableDirector. Bind a valid PlayableAsset, scene tracks, AllCameraManager and the intended cutscene CameraMode. Call PlayTimeline only after camera registration.

## Ownership and constraints

PlayTimeline can reject an empty asset, missing director, an active timeline or failed camera override. Gate follow-up actions on the returned bool. Let TimelineManager own the override. Define project input locks and skip behavior separately.

## Verification

Verify natural completion, StopTimeline, a repeated play request and exits while the cutscene is active. Check camera restoration and actor input independently.

## Related work

[CameraSystem](CameraSystem.md) · [PlayerMovement](PlayerMovement.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
