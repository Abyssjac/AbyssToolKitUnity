# ToolkitOverview

## Entry points

- [ToolkitOverviewWindow.cs](../../Editor/ToolkitOverview/ToolkitOverviewWindow.cs)
- [ToolkitModuleDatabase.cs](../../Editor/ToolkitOverview/ToolkitModuleDatabase.cs)
- [User workflow and API](../Human/ToolkitOverview.md)

## When to use and how to implement

Open AbyssTools/Overview. Keep ToolkitModuleDatabase in Others/ToolkitOverview and out of runtime registration. Group modules by task, even when physical folders are nested. Use Manage Data in a local or embedded source package.

## Ownership and constraints

Each ToolkitModuleProperty stores FixedId links, folders, primary assets, menus and one Human TextAsset. Create both guides using the same StringKey. Used by is derived. Do not add reverse dependencies manually. Keep node positions in local preferences. Review candidate folders before creating entries.

## Verification

Validate all entries, references, local guide links, both guide types and missing folders. Test navigation and search on a read-only install. Check the catalog does not require a running game.

## Related work

[PropertyDatabase](PropertyDatabase.md) · [GameSystem](GameSystem.md)

[Development patterns](DevelopmentPatterns.md) · [Package entry](../../AGENTS.md)
