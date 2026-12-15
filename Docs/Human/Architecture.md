# 架构与生命周期

## 资源边界

Runtime 与 Editor 分别属于 Abyss.General.Runtime 和 Abyss.General.Editor。Tests 使用独立程序集。Others 存放默认资源和编辑器目录数据。Docs/Human 与 Docs/Agents 分开维护。独立视觉包按原目录管理。

## 服务与场景

| 生命周期 | 适合的对象 | 接入方式 |
| --- | --- | --- |
| 项目跨场景 | 数据库、场景管理、共用面板协调 | 放入项目 Variant 的 Services |
| 自带持久 Canvas | 跨场景通知、可选终端 | 独立子 Prefab，由根节点托管 |
| 单场景 | 关卡状态、HUD、场景交互 | 场景持有，离开时解除事件 |
| 编辑器 | 模块目录、场景编辑、资源生成 | Editor 读取，不注册到游戏服务 |

## 示例路径

背包中的物品定义由 PropertyDatabase 提供，数量由 ContainerSystem 保存。界面通过面板所有者管理开关，奖励发放完成后才通知 UI 和音频。是否需要 SaveSystem 由游戏决定。

[GameSystem](GameSystem.md) · [PropertyDatabase](PropertyDatabase.md) · [ContainerSystem](ContainerSystem.md) · [快速开始](GettingStarted.md)
