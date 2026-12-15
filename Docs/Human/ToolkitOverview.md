# ToolkitOverview

模块目录、依赖图与手册

## 快速开始

1. 打开 AbyssTools/Overview。Modules 中按名称、介绍或分类查找，点击目录、资源或工具按钮进行定位。
2. Dependency Graph 的箭头指向依赖项，实线表示必需，虚线表示可选。滚轮缩放，中键拖动，双击节点进入详情。
3. 在 Documentation 查阅手册、按章节搜索、复制代码或外部打开。Validate 检查登记状态。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| Manage Data | 通过 Property SO Manager 维护模块 |
| Used by | 根据其他模块的依赖反查 |
| Related only | 显示选中模块及其上下游 |
| Fit / Reset layout | 适配视野或重置个人布局 |
| Refresh | 重新读取目录和文档 |

## 使用示例

```csharp
// Editor 下打开总览
Abyss.Toolkit.Editor.ToolkitOverviewWindow.Open();
```

## 常见问题

Git 安装的包仅供浏览。维护者使用本地源码或 Embedded 包。新条目应设置实际目录和资源，并点击 Create / link missing guides 后补全模板。

## 相关模块

[PropertyDatabase](PropertyDatabase.md) · [GameSystem](GameSystem.md)
