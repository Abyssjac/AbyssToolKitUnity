# SceneSystem

场景切换与面板栈

## 快速开始

1. 在项目 Variant 上配置 MySceneManager 的场景清单和主菜单名称，并同步 Build Profile 中启用的场景。
2. 一次只运行一个完整场景时使用 LoadScene。并行加载额外内容时用 Additive，并明确谁负责卸载。
3. 让面板控制器实现 IGeneralPanelOwner，在两个回调中处理显示、隐藏和输入锁。需要阻止关闭时实现 IGeneralPanelCloseGuard。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| LoadScene / ReloadCurrentScene | 切换或重载当前场景 |
| GoToMainMenu | 返回配置的主菜单 |
| LoadAdditiveSceneAsync / UnloadAdditiveSceneAsync | 异步加载或卸载附加场景 |
| RequestOpen / RequestClose | 按面板所有者管理开关 |
| IsPanelOpen / IsTopPanel | 查询面板状态 |

## 使用示例

```csharp
AllUIManager.Instance.RequestOpen(this, PanelOpenType.Stack);
// 在实现 IGeneralPanelOwner 的控制器内请求关闭
AllUIManager.Instance.RequestClose(this);
```

## 常见问题

Stack 先关闭顶层，返回时恢复。Override 清空旧栈。Overlay 保留底层显示。切换前检查自动存读选项，项目不需要存档时无需添加 SaveSystem。

## 相关模块

[GameSystem](GameSystem.md) · [UISystem](UISystem.md) · [SaveSystem](SaveSystem.md)
