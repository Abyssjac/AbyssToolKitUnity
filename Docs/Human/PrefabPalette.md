# PrefabPalette

场景预制体放置

## 快速开始

1. 创建 PrefabPaletteDatabase 和 PrefabPaletteProperty，在数据库中登记面板并分配 Prefab。
2. 打开 AbyssTools/PrefabPalette，选择数据库并启用一个或多个面板。Scene 中短按右键，再从菜单选择条目。
3. Menu Path 使用相对路径。需要创建在墙面、格子等特殊位置时，在项目 Editor 中实现放置适配器。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| IPrefabPlacementAdapter.Handles | 判断适用的 Prefab |
| TryResolve | 用射线计算位置、旋转、父节点和用户数据 |
| Configure | 配置新实例的业务字段 |
| PrefabPlacementService.Create | 按放置结果创建并登记 Undo |

## 使用示例

```csharp
public bool Handles(GameObject prefab) => prefab.GetComponent<GridItem>() != null;
```

## 适配器流程

面板搜索仅过滤列表。路径使用相对菜单名，例如 ground/stone。按下右键时捕获落点，拖动保持 Scene 导航。Align To Normal 用于按法线放置。Play Mode 和窗口关闭时不会接管右键。

适配器在 Abyss.PrefabPalette.Editor 下实现 IPrefabPlacementAdapter。TryResolve 计算 position、rotation、parent 和 userData。Configure 将特殊坐标或网格数据写入新实例。使用共享服务创建实例以保留 Undo。

## 常见问题

示例 GridItem 由项目定义。适配器由 TypeCache 发现。没有命中碰撞体时默认走水平面。输入被其他工具占用时检查 AuthoringSceneInput。

## 相关模块

[SceneAuthoring](SceneAuthoring.md) · [PropertyDatabase](PropertyDatabase.md)
