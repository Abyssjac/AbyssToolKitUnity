# DebugTerminal

运行时命令、补全和日志

## 快速开始

1. 将 Terminal.prefab 放入场景根或持久 Services。启用 Input System，按反引号打开，Esc 或手柄返回关闭。
2. 使用 help、ls、scene ls 或 cam。项目已占用同名命令时，在 Variant 中关闭对应通用命令。
3. 方向键选择补全，Tab 接受，Enter 提交。项目通过 OpenChanged 管理输入锁和光标，必要时通过 TerminalUI.ApplyFont 替换字体。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| RegisterCommand | 注册命令，重复 ID 保留原回调 |
| ExecuteCommand | 执行并返回明确成败 |
| GetSuggestions | 读取补全模板 |
| SetOpen / OpenChanged | 控制或监听开关 |
| TerminalOutput.Entries | 读取受容量限制的日志 |

## 使用示例

```csharp
terminal.RegisterCommand(new TerminalCommand(
    "demo.ping", "Check the terminal",
    args => args.Length == 0 ? TerminalCommandResult.Success("pong")
                            : TerminalCommandResult.Failure("Usage: demo.ping")));
```

## 扩展和排错

1. 在项目命令类中集中注册，回调执行时再访问对应 Manager。ID 忽略大小写，参数按空白分隔。构造函数可传完整补全模板或动态生成函数。
2. 默认 TerminalManager 执行顺序为 -500。继承时重写 RegisterCommands 并调用基类方法，CanOpen 控制打开条件，OnTerminalOpened 和 OnTerminalClosed 扩展行为。
3. 命令输入框只监听 TMP onSubmit，同帧防重复提交，下一帧恢复焦点。搜索框不会执行命令。日志区独立占底部三分之一，可筛选、搜索、滚动、复制、清空。默认保留 500 条。
4. 示例中的 terminal 是当前 TerminalManager。项目回调返回完整结果，避免自行重复打印。项目适配器与命令使用相同的条件编译开关。

```csharp
#if UNITY_EDITOR || ABYSS_TERMINAL_PLAYER
using Abyss.Terminal;
#endif
```

## 常见问题

使用 Abyss.Terminal。编译 Player 需要 ABYSS_TERMINAL_PLAYER，关闭时项目构建处理器也要剔除场景终端引用。运行时默认借用已有 EventSystem，缺少时由 TerminalInput 临时提供。

## 相关模块

[SceneSystem](SceneSystem.md) · [CameraSystem](CameraSystem.md) · [GameSystem](GameSystem.md)
