# Verification checklist

Choose checks that match the change. Report what ran, what failed and what remains unverified.

- Before editor actions pin the intended instance. Inspect active scenes, unsaved state, play mode and Prefab Stage. Avoid overwriting work. Use a disposable project for write tests.
- Wait for compilation and domain reload. Read Console errors and distinguish existing warnings from regressions. Inspect moved assets for lost GUIDs, broken prefab overrides, script references and hard-coded menu paths.
- Runtime services — direct scene start and a round trip. Check one persistent root, activation order, owner cleanup and absent optional managers.
- UI and input — open, nested panel action, veto, close, restoration frame and scene exit. Include keyboard, gamepad or pointer paths affected by the change.
- Authoring — Undo/Redo, multi-selection, Prefab Mode, disabled tools, invalid selections and project adapter handling.
- Data — verify FixedId stability, actual registration, picker resolution, missing and duplicate entries. Do not purge user assets in a test.
- Documentation — check that module guides resolve from the catalog, open Documentation, test search and links, and preview AI Integration. Assert idempotence and preservation of project instructions.
- In a test project add com.abyss.packages to manifest testables. Run Abyss.PropertyDatabase.Editor.Tests in Edit Mode and Abyss.Audio.Tests in Play Mode as relevant. Test an independent Player when build behavior changes. For Terminal verify both symbol states and inspect packed scenes and types.
