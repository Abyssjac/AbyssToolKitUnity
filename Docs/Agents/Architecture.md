# Package architecture

Read the consuming project's AGENTS.md and the [package rules](../../AGENTS.md) first. Resolve the installed package version. Separate work in a consuming project from changes to the reusable package. Project rules own gameplay decisions.

## Responsibility map

| Task | First place to inspect |
| --- | --- |
| Initialize a project or integrate AI guidance | GameSetup, ProjectAgentGuide |
| Claim persistent services | GameSystemSingleton Variant, MyGameSystem.managedServices |
| Register game databases | PropertyDatabaseManager.allDatabases |
| Create definitions and inspect registration | PropertySOManagerWindow, PropertyDatabaseOverviewWindow |
| Load scenes or manage a panel stack | MySceneManager, AllUIManager, IGeneralPanelOwner |
| Register gameplay commands | TerminalManager and a single project command registrar |
| Register an actor or switch cameras | PlayerManager, AllCameraManager |
| Edit model / animation bindings | CharacterVisualWindow, CharacterVisualHost |
| Select an editing root or restrict Transform editing | CornerPivot, ITransformEditProvider |
| Place prefabs with custom context | PrefabPaletteWindow, IPrefabPlacementAdapter |
| Manage sound, notifications, item counts | AudioManager, NotificationManager, Container<TKey> |
| Explicitly requested persistence | GameSaveManager and IGameSavable |
| Discover modules and guides | ToolkitOverviewWindow, ToolkitModuleDatabase |

## Lifecycle

Check the active scene, project Variant, nested prefab overrides, initial activation and all independently playable entry scenes. The root owns persistence. Persistent services may bind to scene objects only for their lifetime. Store event sources so a replacement can be unbound. Scene and region state belongs to those scopes. A singleton access path alone does not determine lifetime. DefaultExecutionOrder orders participating callbacks, it cannot create a missing or inactive instance.

## Module map

| Guide | Primary source | Related source |
| --- | --- | --- |
| [GameSystem](GameSystem.md) | MyGameSystem.cs | AbyssGameSetupWindow.cs |
| [PropertyDatabase](PropertyDatabase.md) | GeneralDataBase.cs | PropertySOManagerWindow.cs |
| [DebugTerminal](DebugTerminal.md) | TerminalManager.cs | TerminalInput.cs |
| [SceneSystem](SceneSystem.md) | MySceneManager.cs | AllUIManager.cs |
| [SceneAuthoring](SceneAuthoring.md) | TransformEditing.cs | TransformEditingEditor.cs |
| [PrefabPalette](PrefabPalette.md) | PrefabPaletteProperty.cs | PrefabPlacement.cs |
| [ContainerSystem](ContainerSystem.md) | GeneralContainer.cs | UI_Container.cs |
| [SaveSystem](SaveSystem.md) | GameSaveManager.cs | IGameSavable.cs |
| [PlayerMovement](PlayerMovement.md) | PlayerAgent.cs | PlayerManager.cs |
| [CameraSystem](CameraSystem.md) | AllCameraManager.cs | CameraThirdPerson.cs |
| [CharacterVisual](CharacterVisual.md) | CharacterVisualHost.cs | CharacterVisualWindow.cs |
| [Timeline](Timeline.md) | TimelineManager.cs | TimelineManagerEditorWindow.cs |
| [AudioSystem](AudioSystem.md) | AudioManager.cs | AudioManager.Music.cs |
| [UISystem](UISystem.md) | UIStyleProperty.cs | UIStyleBuilderWindow.cs |
| [NotificationSystem](NotificationSystem.md) | NotificationManager.cs | NotificationRequest.cs |
| [ToolkitOverview](ToolkitOverview.md) | ToolkitOverviewWindow.cs | ToolkitModuleDatabase.cs |

Read [DevelopmentPatterns](DevelopmentPatterns.md) for multi-system decisions. A project can omit optional modules. Logical module relationships are distinct from the two production assemblies.
