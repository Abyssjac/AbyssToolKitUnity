# AbyssToolKit development entry point

Read the consuming project's instructions first. This file covers the reusable package `com.abyss.packages`. Use the installed source and current project assets to resolve differences with documentation. Keep game rules in the consuming project.

## Decide before building

1. Inspect existing project behavior, variants, scenes, registered databases and command registrars.
2. Read [Development patterns](Docs/Agents/DevelopmentPatterns.md) and [Architecture](Docs/Agents/Architecture.md). Select the relevant guides below and inspect their source links.
3. Prefer existing project behavior and Toolkit APIs, then configuration, interfaces or events, subclasses or Prefab Variants, thin project adapters and finally a new system. Explain the missing capability that justifies new infrastructure.
4. For significant new features discuss reuse, new code, state ownership, alternatives with trade-offs and verification with the user. Respect requests to discuss only. When implementation is already authorized, proceed within that scope.
5. Check [Validation](Docs/Agents/Validation.md), update affected guides and report what actually ran.

## Common implementation choices

- Reuse the project's GameSystemSingleton Prefab Variant at the root of each independently playable entry scene. For a new project use AbyssTools/GameSetup. MyGameSystem owns startup, deduplication and persistence. Keep managed Services inactive in the prefab. Keep scene state and local UI in their scene. Check legacy InitGameObject and allSystemPrefabSingletons overrides before migration.
- Use Property SO Manager for indexed definitions. Register entries in the correct PropertyDatabase<T> and assign the game database to PropertyDatabaseManager.allDatabases. Use PropertyDatabaseLink for authoring and GetById with FixedId for runtime reads. Keep editor catalogs out of game registration.
- Register project TerminalCommand instances through the project's registrar and TerminalManager. Use public gameplay APIs. Check built-in command names first.
- For hierarchy selection, CornerPivot and Transform restrictions, check SceneAuthoring's existing providers and editor integration. For placement customization inspect IPrefabPlacementAdapter.

## Task guides

- [GameSystem](Docs/Agents/GameSystem.md) — MyGameSystem.cs and AbyssGameSetupWindow.cs
- [PropertyDatabase](Docs/Agents/PropertyDatabase.md) — GeneralDataBase.cs and PropertySOManagerWindow.cs
- [DebugTerminal](Docs/Agents/DebugTerminal.md) — TerminalManager.cs and TerminalInput.cs
- [SceneSystem](Docs/Agents/SceneSystem.md) — MySceneManager.cs and AllUIManager.cs
- [SceneAuthoring](Docs/Agents/SceneAuthoring.md) — TransformEditing.cs and TransformEditingEditor.cs
- [PrefabPalette](Docs/Agents/PrefabPalette.md) — PrefabPaletteProperty.cs and PrefabPlacement.cs
- [ContainerSystem](Docs/Agents/ContainerSystem.md) — GeneralContainer.cs and UI_Container.cs
- [SaveSystem](Docs/Agents/SaveSystem.md) — GameSaveManager.cs and IGameSavable.cs
- [PlayerMovement](Docs/Agents/PlayerMovement.md) — PlayerAgent.cs and PlayerManager.cs
- [CameraSystem](Docs/Agents/CameraSystem.md) — AllCameraManager.cs and CameraThirdPerson.cs
- [CharacterVisual](Docs/Agents/CharacterVisual.md) — CharacterVisualHost.cs and CharacterVisualWindow.cs
- [Timeline](Docs/Agents/Timeline.md) — TimelineManager.cs and TimelineManagerEditorWindow.cs
- [AudioSystem](Docs/Agents/AudioSystem.md) — AudioManager.cs and AudioManager.Music.cs
- [UISystem](Docs/Agents/UISystem.md) — UIStyleProperty.cs and UIStyleBuilderWindow.cs
- [NotificationSystem](Docs/Agents/NotificationSystem.md) — NotificationManager.cs and NotificationRequest.cs
- [ToolkitOverview](Docs/Agents/ToolkitOverview.md) — ToolkitOverviewWindow.cs and ToolkitModuleDatabase.cs

## Package maintenance

Follow [Module development](Docs/Agents/ModuleDevelopment.md). Keep production code in Runtime and Editor, tests separate, non-code assets in Others and guides in Docs. Preserve .meta files, GUIDs, FixedIds and prefab overrides. Runtime stays independent of consuming projects. Keep editor menus under AbyssTools. Leave _AbyssVisualToolKit untouched unless explicitly requested.

Use [README](README.md) for installation and [Human guides](Docs/Human/GettingStarted.md) for the Unity workflow. Edit the Toolkit source repository. Never patch Library/PackageCache.
