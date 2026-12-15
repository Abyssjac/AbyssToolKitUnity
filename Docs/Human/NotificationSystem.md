# NotificationSystem

侧边通知与世界浮字

## 快速开始

1. 放置 Others/NotificationSystem/NotificationSystem.prefab，设置对应的 Canvas、展示区域和通知样式。
2. 物品发生实际变化后调用 CreateItemDelta，任务提示使用 CreateQuestPaper，再将请求交给 Show。
3. 世界浮字需要配置 WorldFloatProfileDatabase 并传入 Profile 的 FixedId 和 WorldFloatRequest。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| Show | 提交侧边通知并返回是否接受 |
| ShowWorldFloat | 按 Profile 展示世界浮字 |
| GetActiveNotifications | 获取当前显示状态 |
| ClearAllNotificationsForDebug | 调试时清空提示 |

## 使用示例

```csharp
var notice = NotificationRequest.CreateQuestPaper("探索完成", "新区域已开放");
NotificationManager.Instance.Show(notice);
```

## 常见问题

ItemDelta 数量为 0 时请求会被拒绝。提示显示失败不应重复发奖。世界浮字与 SideToast 走不同入口。

## 相关模块

[PropertyDatabase](PropertyDatabase.md) · [ContainerSystem](ContainerSystem.md)
