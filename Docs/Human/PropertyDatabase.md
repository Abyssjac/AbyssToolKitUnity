# PropertyDatabase

共享定义与稳定引用

## 快速开始

1. 打开 AbyssTools/PropertyDatabase/Property SO Manager，在 Generate Database 填写类型、脚本与数据目录。生成后等 Unity 编译完成。
2. Create Properties 选择数据库，每行输入一个 StringKey。在 Property Database Overview 核对正式登记的条目。
3. 将游戏数据库的 .asset 拖入项目 PropertyDatabaseManager 的 All Databases。同一具体类型只保留一份。纯编辑器工具可直接引用自己的数据库。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| PropertyEntry.FixedId | 序列化的稳定身份 |
| StringKey / DisplayLabel | 可编辑名称与下拉显示文本 |
| PropertyDatabaseLink | 显示名称，保存单个或一组 FixedId |
| GetDatabase<T>() | 按具体类型取数据库 |
| TryGetById / GetById | 通过 FixedId 解析定义 |

## 使用示例

```csharp
[SerializeField, PropertyDatabaseLink(typeof(ItemDatabase))]
private string itemId;

ItemProperty ResolveItem()
{
    var manager = PropertyDatabaseManager.Instance;
    if (manager == null) return null;
    return manager.GetDatabase<ItemDatabase>()?.GetById(itemId);
}
```

## 引用与身份管理

1. Inspector 通过 PropertyDatabaseLink 显示名称，保存字符串 FixedId。引用列表可设置 AllowDuplicates、ShowAssetLink 和 PickerTitle。编辑器专用数据库使用同一对象中的数据库字段名。
2. Scan Folder 留空会搜索数据库所在目录及子目录。也可指定 Assets/ 或 Packages/ 下的目录。Refresh Scan 仅刷新候选列表，Collect Entries From Folder 会更新正式 entries，使用前先确认范围。
3. 改名和移动保留原 .meta 与 FixedId。使用 Assets/Duplicate Property As New 复制出独立定义。普通重复操作后也应检查 ID 冲突。
4. Remove 只取消登记。Developer Mode 的 Purge 会检查对象引用和可扫描的序列化 ID，再移入回收站。外部存档和动态拼接的引用要另行检查。
5. 在项目中为不同语义建不同的具体数据库类型。Inspector 遇到多个同类型注册可能无法解析，运行时按类型保留首个有效登记。

```csharp
[SerializeField] private ItemDatabase items;
[SerializeField, PropertyDatabaseLink(nameof(items), AllowDuplicates = false)]
private string[] itemIds;
```

## 常见问题

示例使用项目生成的 ItemProperty、ItemDatabase 和 JackyUtility 命名空间。下拉为空时先检查 Manager Prefab，再检查条目是否登记。业务状态由运行时对象持有。

## 相关模块

[GameSystem](GameSystem.md) · [ContainerSystem](ContainerSystem.md) · [ToolkitOverview](ToolkitOverview.md)
