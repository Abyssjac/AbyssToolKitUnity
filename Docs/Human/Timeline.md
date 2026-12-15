# Timeline

过场播放和相机恢复

## 快速开始

1. 将 TimelineMgr.prefab 放入场景，配置 PlayableDirector、轨道绑定和过场相机模式。
2. 准备已注册的过场相机。在 PlayTimeline 返回成功后才进入项目的过场状态。
3. 用 StopTimeline 提前停止。需要自动恢复相机时启用 Restore Camera On Stop。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| PlayTimeline(PlayableAsset) | 尝试开始播放 |
| IsPlayingTimeline | 查询当前状态 |
| StopTimeline() | 停止 Director |
| Restart Director Before Play | 播放前重置时间并求值 |

## 使用示例

```csharp
if (!TimelineManager.Instance.PlayTimeline(asset))
    Debug.LogWarning("过场未启动，保持当前输入状态");
```

## 常见问题

确认 Director、PlayableAsset 和 AllCameraManager 都已就绪，且相机没有被其他调用者临时覆盖。

## 相关模块

[CameraSystem](CameraSystem.md) · [PlayerMovement](PlayerMovement.md)
