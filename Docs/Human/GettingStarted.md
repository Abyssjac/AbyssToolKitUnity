# 快速开始

## 安装

开发包时在 Package Manager 选择 Install package from disk，选源码根目录 package.json。已发布版本可使用 Git URL 加实际的 tag 或 commit。确认包名为 com.abyss.packages，并检查 Input System、uGUI、URP 和音频依赖。测试过的编辑器版本为 Unity 6000.6.7f1。

## 首次搭建

1. 新项目运行 AbyssTools/GameSetup，检查生成路径，创建基础 Variant 和两个场景。将场景加入 Build Profile。已有项目请先定位正在使用的 Variant。
2. 每个可独立运行的入口场景根部放同一份 Variant。Services 子树中的运行时数据库、场景和 UI 服务由 MyGameSystem 激活。
3. 如需 AI 入口，使用 GameSetup 的 AI Integration 预览和合并项目规则。它可独立使用。
4. 打开 AbyssTools/Overview，选中模块后查看手册、依赖和主要资源。项目的游戏数据和 Prefab Variant 放在 Assets 中。

## 按功能查阅

- [GameSystem](GameSystem.md) — 项目启动和持久服务
- [PropertyDatabase](PropertyDatabase.md) — 共享定义与稳定引用
- [DebugTerminal](DebugTerminal.md) — 运行时命令、补全和日志
- [SceneSystem](SceneSystem.md) — 场景切换与面板栈
- [SceneAuthoring](SceneAuthoring.md) — 场景选择与 Transform 编辑约束
- [PrefabPalette](PrefabPalette.md) — 场景预制体放置
- [ContainerSystem](ContainerSystem.md) — 背包槽位与数据视图
- [SaveSystem](SaveSystem.md) — 可选的分区存档
- [PlayerMovement](PlayerMovement.md) — 玩家注册、移动与动作
- [CameraSystem](CameraSystem.md) — 相机模式与临时覆盖
- [CharacterVisual](CharacterVisual.md) — 导入模型、预览动画、微调外观
- [Timeline](Timeline.md) — 过场播放和相机恢复
- [AudioSystem](AudioSystem.md) — 音乐、音效和总线
- [UISystem](UISystem.md) — UI 样式、控件和交互反馈
- [NotificationSystem](NotificationSystem.md) — 侧边通知与世界浮字
- [ToolkitOverview](ToolkitOverview.md) — 模块目录、依赖图与手册

[架构与生命周期](Architecture.md)
