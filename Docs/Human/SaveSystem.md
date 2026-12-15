# SaveSystem

可选的分区存档

## 快速开始

1. 先确定项目确实需要跨会话存档，再加入 GameSaveManager。每个业务系统用 IGameSavable 提供独立分区。
2. 设置唯一 SaveKey、版本和 LoadOrder。服务可用后 RegisterSavable，销毁时 UnregisterSavable。
3. 在 CaptureSaveJson 保存运行状态和 FixedId，RestoreSaveJson 恢复，OnNoSaveData 处理首次进入。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| CaptureSections / RestoreSections | 聚合或还原内存数据 |
| Save / Load | 写入或读取单槽存档 |
| SaveExists | 查询存档是否存在 |
| Backend | 接入自定义 IGameSaveBackend |

## 使用示例

```csharp
var manager = GameSaveManager.Instance;
var snapshot = manager.CaptureSections();
manager.RestoreSections(snapshot);
```

## 常见问题

重复或空 SaveKey 会导致采集失败。SaveVersion 记录版本，旧数据的解释与迁移仍需业务明确实现。

## 相关模块

[SceneSystem](SceneSystem.md) · [PropertyDatabase](PropertyDatabase.md)
