# ContainerSystem

背包槽位与数据视图

## 快速开始

1. 先决定容量和堆叠上限，用 Container<string> 保存物品 FixedId 和数量。物品定义单独放在项目数据库。
2. 用 SetMaxStackProvider 或构造参数提供堆叠规则。需要列表和槽位时绑定 UI_Container。
3. 监听 OnContainerChanged 刷新，用 ContainerPropertyLookup<TEntry> 查找图标和名称。退出界面时释放订阅。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| TryAddItem / TryRemoveItem | 全部成功才提交 |
| AddItemReturnExcess / RemoveItemReturnLack | 允许部分变更并返回余量 |
| GetItemCountById | 按 ID 查询总量 |
| BindUIContainer / UnBindUIContainer | 连接或释放容器显示 |

## 使用示例

```csharp
var bag = new Container<string>(24, id => 99);
if (!bag.TryAddItem(itemId, 3, out var reason))
    Debug.LogWarning(reason);
```

## 常见问题

示例 itemId 先由项目数据库校验。满包时按业务决定拒绝还是允许部分领取。别在 UI 里维护第二份数量。

## 相关模块

[PropertyDatabase](PropertyDatabase.md) · [UISystem](UISystem.md) · [NotificationSystem](NotificationSystem.md)
