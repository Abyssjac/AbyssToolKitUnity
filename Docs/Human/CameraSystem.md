# CameraSystem

相机模式与临时覆盖

## 快速开始

1. 为 AllCameraManager 设置非 Empty 的默认模式。将相机挂到场景并配置目标，确认相应 CameraBase 已注册。
2. 普通切换使用 SwitchCameraMode。短时过场使用 BeginCameraOverride，仅在返回成功后负责 EndCameraOverride。
3. 第三人称回到原视角时先保存 CaptureState，目标移动后可用 TryGetReturnPose 估算返回位置。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| FindCamerasByMode | 查找已注册的相机 |
| SwitchCameraMode | 切换模式，覆盖期间可能被拒绝 |
| AcquireCameraInputLock / ReleaseCameraInputLock | 按调用者控制输入 |
| CaptureState / RestoreState | 保存和恢复第三人称视角 |

## 使用示例

```csharp
var snapshot = orbit.CaptureState();
if (orbit.TryGetReturnPose(snapshot, out var position, out var rotation, out var fov))
    orbit.RestoreState(snapshot);
```

## 视角恢复

CameraThirdPerson 快照记录水平与垂直角、当前与目标距离、位置、旋转和视野。临时镜头开始前先保存快照，返回时使用 TryGetReturnPose 得到考虑目标位移的姿态，切回原相机后再 RestoreState。每个调用者保存自己的快照。

## 常见问题

orbit 是项目持有的 CameraThirdPerson。快照由调用者保存，绑定目标变化后需要放弃旧快照。

## 相关模块

[Timeline](Timeline.md) · [PlayerMovement](PlayerMovement.md)
