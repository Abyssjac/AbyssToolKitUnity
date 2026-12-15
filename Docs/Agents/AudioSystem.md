# AudioSystem

## Entry points

- [AudioManager.cs](../../Runtime/AudioSystem/AudioManager.cs)
- [AudioManager.Music.cs](../../Runtime/AudioSystem/AudioManager.Music.cs)
- [User workflow and API](../Human/AudioSystem.md)

## When to use and how to implement

Use the AudioManager prefab and a project-controlled AudioManagerConfig. Supply an AudioListener. Bind MusicDatabase and SfxDatabase as needed. MusicCue and SfxCue already inherit PropertyEntry. Resolve them by FixedId and pass the cues directly to the audio instance.

## Ownership and constraints

Keep positions, fades, pause scopes and voices in memory. Hold MusicOverrideHandle and AudioPauseHandle until the owning action ends and dispose exactly those handles. Use UiFeedback.Requested through a project bridge for semantic UI sounds. Leave clip assignment and preferences to the project.

## Verification

Test interrupted loads, overlapping requests, nested pauses, cooldown, concurrency limits, destroyed follow targets and stale handles. Check UI sound de-duplication and listener ownership.

## Related work

[PropertyDatabase](PropertyDatabase.md) · [UISystem](UISystem.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
