# PlayerMovement

玩家注册、移动与动作

## 快速开始

1. 从 Others/MovementEssential/Prefabs 中选择 PlayerRootCC 或 PlayerRootRB 创建项目 Variant。配置碰撞层、速度和输入动作。
2. 通过 PlayerAgent 注册玩家，用 PlayerManager 选择当前玩家。已有独立模拟器时先确认移动写入权。
3. 用角色 Animator 绑定动画驱动。面板或过场申请移动锁，结束和禁用时都要释放自身的锁。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| TryGetActivePlayer / SetActivePlayer | 读取和切换活动玩家 |
| AcquireMovementLock / ReleaseMovementLock | 按拥有者控制移动 |
| TeleportToPosition | 通过移动组件传送 |
| SetMovementReference | 为 CC 绑定移动参考方向 |

## 使用示例

```csharp
if (PlayerManager.Instance.TryGetActivePlayer(out var player))
    player.AcquireMovementLock(this);
// 退出时对同一个 player 调用 ReleaseMovementLock(this)
```

## 动画接入

角色根可使用 PlayerAnimationController、PlayerLocalAnimationDriver 和 PlayerOneTimeAnimation。ApplyLocomotion 驱动移动参数，TryPlay 与 TryPlaySequence 请求动作，CancelAllActions 处理取消。Root Motion 策略和输入源要与游戏模拟方式一致。仅需外观时可独立使用 CharacterVisual。

## 常见问题

锁住移动并不会自动锁住相机输入。多角色时保存被锁住的玩家引用，切换活动玩家后仍对原实例释放。

## 相关模块

[CameraSystem](CameraSystem.md) · [CharacterVisual](CharacterVisual.md)
