# AbyssToolKit

面向 Unity 的通用工具包。包名 `com.abyss.packages`，Package Manager 显示为 Abyss Package。当前源码版本为 1.2.0。

- 初次接入请看[快速开始](Docs/Human/GettingStarted.md)和[架构与生命周期](Docs/Human/Architecture.md)。
- AI 开发从 [AGENTS.md](AGENTS.md) 进入。新增功能先查[开发范式](Docs/Agents/DevelopmentPatterns.md)，其中有跨模块背包示例。
- 在 Unity 中打开 **AbyssTools > Overview**，从模块详情打开手册，或在 **Documentation** 中检索中文内容和 API 名称。

## 安装

本地开发时在 Package Manager 选择 **Install package from disk**，选本仓库根目录的 `package.json`。通过 Git 安装时选择 **Install package from git URL**，把下方占位符替换为实际已发布的 tag 或 commit。仓库根目录直接包含包清单。

```text
https://github.com/Abyssjac/AbyssToolKitUnity.git#<tag-or-commit>
```

Git 需在 PATH 中可用，私有仓库需事先配置凭据。将项目的 `Packages/manifest.json` 和 `Packages/packages-lock.json` 一起提交。开发时修改源码仓库，避免编辑 `Library/PackageCache`。

清单声明 Unity 6000.3，当前验证环境为 Unity 6000.6.7f1。依赖包括 URP 17.6.0、Input System 1.20.1、uGUI 2.0.0 和内置 Audio 模块。其他版本组合需要单独验证。使用移动模块时启用 Input System。

## 项目接入

1. 新项目在 **AbyssTools > GameSetup** 检查输出路径，执行 **Create Game Setup**，将生成的场景加入 Build Profile。已有项目先查找并复用项目的 GameSystemSingleton Variant。
2. 在 **GameSetup > AI Integration** 选择要包含的开发流程、模块索引和服务引用，点击 **Preview**。核对后用 **Setup AI Integration** 或 **Update AI Integration** 写入项目根目录 `AGENTS.md`。这一步可以单独运行，已有项目无需重建场景。
3. 项目规则放在自动维护的标记区之外。安装新版本、修改 Variant 或服务列表后，重新预览更新。包的规则和详细范式统一保存在包内。

## 模块手册

| 模块 | 主要用途 |
| --- | --- |
| [GameSystem](Docs/Human/GameSystem.md) | 项目启动和持久服务 |
| [PropertyDatabase](Docs/Human/PropertyDatabase.md) | 共享定义与稳定引用 |
| [DebugTerminal](Docs/Human/DebugTerminal.md) | 运行时命令、补全和日志 |
| [SceneSystem](Docs/Human/SceneSystem.md) | 场景切换与面板栈 |
| [SceneAuthoring](Docs/Human/SceneAuthoring.md) | 场景选择与 Transform 编辑约束 |
| [PrefabPalette](Docs/Human/PrefabPalette.md) | 场景预制体放置 |
| [ContainerSystem](Docs/Human/ContainerSystem.md) | 背包槽位与数据视图 |
| [SaveSystem](Docs/Human/SaveSystem.md) | 可选的分区存档 |
| [PlayerMovement](Docs/Human/PlayerMovement.md) | 玩家注册、移动与动作 |
| [CameraSystem](Docs/Human/CameraSystem.md) | 相机模式与临时覆盖 |
| [CharacterVisual](Docs/Human/CharacterVisual.md) | 导入模型、预览动画、微调外观 |
| [Timeline](Docs/Human/Timeline.md) | 过场播放和相机恢复 |
| [AudioSystem](Docs/Human/AudioSystem.md) | 音乐、音效和总线 |
| [UISystem](Docs/Human/UISystem.md) | UI 样式、控件和交互反馈 |
| [NotificationSystem](Docs/Human/NotificationSystem.md) | 侧边通知与世界浮字 |
| [ToolkitOverview](Docs/Human/ToolkitOverview.md) | 模块目录、依赖图与手册 |

## 维护与升级

Runtime 和 Editor 分别对应 Abyss.General.Runtime 和 Abyss.General.Editor。Others 保存 Prefab、数据及相关资源。Docs/Human 保存中文操作与 API，Docs/Agents 保存英文开发范式。_AbyssVisualToolKit 独立维护。Tests 下的程序集通过 Unity Test Framework 和使用方清单的 testables 启用。

开发新模块请查阅[模块维护流程](Docs/Agents/ModuleDevelopment.md)，同步维护 ToolkitModuleProperty、模块依赖、手册与验证。资源迁移要保留 .meta、GUID 与 FixedId，检查项目中的同源脚本、资源和 Prefab 覆盖。

### 1.2.0 迁移说明

- 目录由 _Others 改为 Others。Utility 包含 GameSystem、ContainerSystem、PrefabPalette 和 SceneAuthoring。CharacterVisual 归入 MovementEssential，角色资源位于 Others/MovementEssential/Character。UITool 与 UITools 统一为 UISystem。PropertyDatabase、SceneSystem 和 SaveSystem 为一级模块。检查代码中的固定路径。
- 从旧枚举键迁移时，改用 PropertyEntry、PropertyDatabase<T> 和稳定的 FixedId。检查数据库登记、选择器和旧数据引用。
- 将 Abyss.Terminal.Runtime 程序集引用改为 Abyss.General.Runtime。命名空间仍为 Abyss.Terminal。清理旧 DebugConsole 和 IDebuggable，改用 Terminal.prefab 的项目 Variant。项目已有 scene 或 cam 命令时关闭对应的内置注册。Player 构建策略详见 [DebugTerminal](Docs/Human/DebugTerminal.md)。
- 历史模块说明已集中到 Docs。更新使用方指向 Others 下旧 README 和 AGENTS.md 的链接。
