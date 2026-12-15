# Development patterns

## Before proposing work

Inspect project instructions, scene roots, existing data and prefab overrides. Resolve the matching modules through [Architecture](Architecture.md). For new systems and cross-module changes first discuss what can be reused, who owns new state, the implementation options with trade-offs and how to verify the result. Ask only about decisions that change the design. Respect explicit instructions to implement, including previously approved plans. A discussion-only request authorizes no edits.

## Typical feature plan

1. Map user needs to existing project behavior and Toolkit APIs.
2. Identify missing business rules and the smallest project-specific additions.
3. Separate shared definitions, live state, presentation, scene references and persistence.
4. Compare practical options. Recommend one and specify the open decisions.
5. After authorization implement, verify the actual affected path and update the relevant docs.

## Worked example — inventory and rewards

- Inspect existing inventory, item IDs, HUD, input routing and save policy. Decide whether capacity, stacking, partial pickup and cross-scene retention are required.
- [PropertyDatabase](PropertyDatabase.md) supplies ItemProperty definitions keyed by FixedId. Use the existing database or generate one in Property SO Manager. Confirm entry registration and the game database slot independently.
- [ContainerSystem](ContainerSystem.md) owns slot counts. A project inventory controller validates IDs, applies stack limits and handles reward transactions. TryAddItem rejects overflow atomically. Use AddItemReturnExcess only if a world remainder is part of the design.
- Bind UI_Container through ContainerPropertyLookup or the project's existing presenter. The controller implements IGeneralPanelOwner through [SceneSystem](SceneSystem.md). Open through AllUIManager and release the same movement and camera lock owners on close, disable or scene exit.
- Emit [notifications](NotificationSystem.md) and [audio](AudioSystem.md) for the committed amount. A rejected toast must not grant the reward again. Add an inventory command through [DebugTerminal](DebugTerminal.md) that calls the same transaction.
- Introduce [SaveSystem](SaveSystem.md) only when requested. Store IDs and counts, handle missing definitions and verify pickup, overflow, retries, panel nesting, respawn and a scene round trip.

## Foundation and data

| Request | Reuse first | Project decision |
| --- | --- | --- |
| New project | [GameSystem](GameSystem.md) via GameSetup | Build Profile entries and optional services |
| Existing scene or project | Locate the project's Variant, reuse it as a root | Which entry scenes support direct play |
| Persistent manager with or without Canvas | Initially disabled Services, nested prefab for UI | Keep local HUD and run state in the scene |
| Dependencies not ready | Serialized reference, explicit binding or late lookup | Required dependencies report errors, optional ones degrade cleanly |
| New indexed definitions | [PropertyDatabase](PropertyDatabase.md), Generate Database then Create Properties | Output folder, concrete type, registration |
| Inspector picker and cross-DB links | PropertyDatabaseLink and FixedId | Missing-ID behavior, list duplicates, readable display labels |
| Editor-only catalog | Explicit sibling database, TypeCache where applicable | Keep out of game registration and Player |

## Gameplay

- Character and movement — [PlayerMovement](PlayerMovement.md) plus [CharacterVisual](CharacterVisual.md). Choose one simulation authority. Import or tune a profile, preserve root collision unless explicitly changing it, then bind animation and verify input ownership.
- Interactable world object — reuse an existing project trigger and action contract. Keep shared labels in definitions, availability on the instance and interaction reach in the project. Use [SceneAuthoring](SceneAuthoring.md) for editing and [PrefabPalette](PrefabPalette.md) for placement.
- Skill — use PropertyEntry for costs and authored effects. The project owns targeting, cooldowns, validation and execution. Commit before presenting sound and visual feedback. The package does not ship a complete skill system.
- Quest — define objectives and reward references in a database. The project owns progression, branching, idempotent rewards and outstanding claims. Discuss parallel quests, automatic versus manual claims and lifetime. Reuse inventory, HUD, notification and command integrations above.
- Camera or cutscene — [CameraSystem](CameraSystem.md) for normal modes and temporary overrides, [Timeline](Timeline.md) for Director playback. Only the owner that acquired an override restores it. Handle skips and destroyed targets.
- Sound and notifications — supply project Cues and profile IDs. Keep handles for temporary audio, send display requests after state changes and unsubscribe on teardown.

## UI and scene tools

- [UISystem](UISystem.md) supplies style libraries, widgets and semantic feedback. The controller owns panel behavior. Choose Stack, Override or Overlay deliberately. Coordinate fallback panels, close vetoes and input recovery frames in the project.
- For selection roots, locked axes and adapted movement read [SceneAuthoring](SceneAuthoring.md). Reuse the existing inspector. TransformEditRules distinguishes position, rotation and scale as channels. Per-axis restrictions inside a channel need project logic.
- For new placement rules implement IPrefabPlacementAdapter in the project Editor assembly. For a SceneView tool coordinate capture and hiding with AuthoringSceneInput. Preserve Undo, prefab overrides, multi-selection and ordinary editor navigation.
- For an EditorWindow, CustomEditor or PropertyDrawer, search existing editors first. Keep runtime interfaces independent from editor assemblies. For debug commands use [DebugTerminal](DebugTerminal.md).

## Package work

To extract a reusable feature or add a module, use [ModuleDevelopment](ModuleDevelopment.md). Apply the relevant [validation](Validation.md) checks.
