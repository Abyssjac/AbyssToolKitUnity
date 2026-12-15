# CharacterVisual

导入模型、预览动画、微调外观

## 快速开始

1. 先导入模型并配置 Rig。在 AbyssTools/CharacterVisual 选择数据库，打开 Import Character，指定来源 Prefab、输出目录、名称、Avatar 和 Animator Controller。
2. 在预览中检查动画、朝向和脚底位置。创建 Profile 后进入 Tune Character，选择已有条目微调，再应用到目标实例或 Prefab。
3. 需要修改 CharacterController 时才启用碰撞参数。项目运行时查询 Profile 需要登记 CharacterVisualDatabase。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| Visual Prefab | 外观子树的来源 |
| Avatar | 骨架与动画重定向定义 |
| Animator Controller | 状态机与动作控制 |
| Local Position / Euler / Scale | 相对脚底的偏移、旋转和缩放 |
| Radius / Height / Center | 可选的角色控制器碰撞尺寸与中心 |
| Bind / SetVisible | 重新连接 Animator 或切换外观显示 |

## 使用示例

```csharp
var host = GetComponent<Abyss.CharacterVisual.CharacterVisualHost>();
host.Bind();
host.SetVisible(true);
```

## 常见问题

只改 profileId 不会自动换模。预览异常先检查 Rig、Avatar 与 Clip 兼容性。调整外观时保持玩法根节点比例不变。

## 相关模块

[PropertyDatabase](PropertyDatabase.md) · [PlayerMovement](PlayerMovement.md)
