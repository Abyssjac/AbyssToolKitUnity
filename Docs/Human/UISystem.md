# UISystem

UI 样式、控件和交互反馈

## 快速开始

1. 打开 AbyssTools/UISystem/UI Style Builder，选择样式、控件库和项目输出位置。通过 UI Track Manager 检查已有界面。
2. 选择合适的控件或 BetterButton，分配视觉定义。面板生命周期交给 SceneSystem 的 AllUIManager。
3. 项目可订阅 UiFeedback.Requested，将语义反馈映射到音效或其他表现。销毁时解除订阅。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| UIStyleDatabase | 索引 UIStyleProperty |
| UIVisualStyleLibrary | 提供按钮等状态贴图 |
| CustomUIComponentLibrary | 按控件类型取模板 |
| UiButtonClickRelay.Configure | 配置按钮触发方式 |
| UiFeedback.Emit | 发送语义反馈 |

## 使用示例

```csharp
using (JackyUIEssential.UiFeedback.BeginOperation(button))
{
    JackyUIEssential.UiFeedback.Emit(JackyUIEssential.UiFeedbackKind.Confirm, button);
}
```

## 常见问题

同时使用按钮点击音和成功提示时，把同一次同步操作放入同一作用域，避免重复播放。面板打开与关闭请查 SceneSystem。

## 相关模块

[SceneSystem](SceneSystem.md) · [AudioSystem](AudioSystem.md) · [PropertyDatabase](PropertyDatabase.md)
