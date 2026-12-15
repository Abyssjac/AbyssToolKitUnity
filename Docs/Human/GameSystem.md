# GameSystem

项目启动和持久服务

## 快速开始

1. 已有项目先定位项目自己的 GameSystemSingleton Variant。新项目在 AbyssTools/GameSetup 创建一份 Variant 和两个入口场景。
2. 把同一份 Variant 拖到所有可独立 Play 的场景根节点。Services 必须是直接子节点，在 Prefab 中保持禁用。
3. 默认包含 PropertyDatabaseManager、MySceneManager 和 AllUIManager。独立 Canvas 随所属服务做成子 Prefab。关卡状态、关卡 HUD 和场景引用留给场景。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| MyGameSystem.Instance | 启动时去重并保留整个根对象 |
| managedServices | 取得根所有权后才激活的子树 |
| MyGameSystem.Owns(component) | 判断组件是否已被持久根托管 |
| allSystemPrefabSingletons | 旧项目兼容列表，和 Services 重复配置会启动两次 |

## 使用示例

```csharp
if (MyGameSystem.Owns(this)) Debug.Log("Hosted by GameSystem");
```

## AI Integration

已有工程可单独打开 GameSetup 的 AI Integration，不会创建场景。选择工作流程、模块索引和服务引用后，点击 Preview 核对整个 AGENTS.md。Setup 或 Update 只写入标记范围。服务引用来自项目中继承默认根的 Prefab，加载器自行生成的服务需另行注明。

新项目没有 AGENTS.md 时可勾选 Generate AI Development Guide。已有文件默认保留。标记损坏或预览后文件发生变化，请先核对原文件再预览。

## 常见问题

旧 InitGameObject 仍可读取。迁移旧服务时先检查 Variant 的数组覆盖和引用。缺少依赖时检查激活状态和加载时机，避免再创建一个根对象。

## 相关模块

[SceneSystem](SceneSystem.md) · [PropertyDatabase](PropertyDatabase.md) · [DebugTerminal](DebugTerminal.md)
