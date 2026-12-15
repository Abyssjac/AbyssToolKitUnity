# SceneAuthoring

场景选择与 Transform 编辑约束

## 快速开始

1. 需要编辑根时挂 CornerPivot，设置 Content 和 Additional Selection Roots。Scene 中点视觉子树会定位到对应根。
2. 在现有业务组件实现 ITransformEditProvider，按位置、旋转、缩放分别返回编辑规则。命名空间仍为 Abyss.PrefabPalette。
3. 用 EditUndoTargets 列出真正会被修改的对象。移动接收世界坐标，缩放接收倍率。修改源数据后通过 RefreshAuthoring 刷新表现。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| Direct / Locked / Adapted | 原生、只读、映射到业务数据 |
| EditHandlePosition / EditHandleRotation | 自定义操作中心与朝向 |
| EditMove / EditResize | 自定义移动和缩放 |
| CornerPivot.RegisterGenerated | 登记临时生成的视觉子树 |
| IEditorSelectionRoot / IEditorSelectionBoundary | 选择归属与向上查找边界 |

## 使用示例

```csharp
public TransformEditRules TransformRules => new TransformEditRules(
    TransformEditMode.Adapted, TransformEditMode.Locked, TransformEditMode.Locked);
```

## 选择与输入协调

AbyssTools/SceneAuthoring/Selection Settings 控制优先选根、向上检查步数和层级折叠。Hierarchy 点击、Prefab Mode 和拖拽保持原生行为。CornerPivot 声明选择归属，角点由 Prefab 层级制作。运行时生成的视觉通过 CornerPivot.RegisterGenerated(owner, visual) 登记，不写入场景。

普通对象委托原生 Inspector。受控对象的非 Direct 属性显示为只读，多选取共同允许的行为。编辑器按 EditUndoTargets 记录 Undo、Prefab overrides 和场景修改。自定义 Scene 编辑工具统一协调 AuthoringSceneInput.Captured 与 HideTransformTools，输入占用和隐藏手柄分别判断。

## 常见问题

当前自定义手柄支持 Move 和 Scale。Rotation 用 Direct 或 Locked。这里的锁只约束编辑入口，运行时代码仍可赋值。

## 相关模块

[PrefabPalette](PrefabPalette.md)
