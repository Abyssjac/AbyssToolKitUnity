# Property Database：FixedId 与设计者命名

FixedId 是身份，StringKey 是可编辑的设计者命名。二者初始值可以相同，但改名不会改变身份。现有记忆和题签沿用旧字符串 ID；新内容通过 `System.Guid.NewGuid().ToString("N")` 生成身份，不依赖额外 Unity Package。

## 在哪里调整

- `AbyssTools/DBManagement/Property SO Manager`：统一创建窗口，默认打开 Create Properties，另一个 Tab 为 Generate Database。独立 Database Generator 菜单已取消。
- Create Properties：选择数据库，设置 SO 输出目录，按每行一个 StringKey 创建 SO，并可登记进当前数据库。Validate Scan 有独立的扫描目录覆盖；留空使用数据库配置。查看、登记和取消登记统一在 Overview 完成。
- Generate Database：分别设置脚本和 SO 输出目录、类型名称和默认 StringKey。先生成 Property/Database 脚本，编译成功后自动创建 Database SO 与默认 Property SO，并登记默认条目、选中新数据库。任务跨 domain reload 保留；编译失败保留待处理状态，修复后可重试。取消任务保留已生成内容，现有文件不会被覆盖。
- `AbyssTools/DBManagement/Property Database Overview`：查看正式登记与扫描到的资产，按命名搜索、分组、排序，检查空 ID、重复 ID、重复命名和未登记状态。
- SO Inspector：FixedId 只读，可复制；StringKey 与业务字段可以编辑。
- `Assets/Duplicate Property As New`：明确复制成新内容。普通 Ctrl+D 的可确认副本同样会在导入后获得新身份。

Refresh Scan 只更新窗口缓存，不等于登记。Collect Entries From Folder 更新正式 entries，并保留已有条目的相对顺序；FixedId 不作为展示顺序。

## 扫描目录与 Overview 布局

Database Inspector 的 Scan Folder 留空时，扫描 Database SO 所在文件夹及其子文件夹；移动数据库资产后默认目录随之改变。手动配置请直接粘贴 `Assets/...` 或 `Packages/...`，无需去掉前缀。旧的 Assets 相对路径在目标文件夹存在时继续兼容；不识别的路径会报告无效，不会静默添加前缀改写配置。Inspector 的 Effective 行显示解析后的目录。新数据库默认不写死扫描目录。

Overview 顶部依次为 Database、Search、Filters、View 四行。Category、Tags、Tag Match 是业务筛选；Group、Then By、Sort 只改变展示。标签匹配在选择至少两个标签时启用；hover Tags 显示已选名称。Reset 清空搜索和业务筛选，保留分组排序。

Advanced 收纳 Show Missing References 与 Developer Mode；复选框在文字左侧。Show Missing References 只控制资产引用丢失的记录，不隐藏未登记或其它校验异常。每个标签与输入框保持在同一组，窄窗口按整组换行。

## 类型和引用

所有索引数据库现在共享非泛型基类 `DatabaseBase : ScriptableObject`，`PropertyDatabase<TEntry>` 继承这个基类，并继续保存具体类型的条目、索引和扫描配置。DatabaseBase 本身不增加序列化字段；FixedId 和 StringKey 仍属于 PropertyEntry。

```text
ScriptableObject
└─ DatabaseBase
   └─ PropertyDatabase<TEntry>
      ├─ MemoryDatabase : PropertyDatabase<MemoryProperty>
      └─ MusicDatabase  : PropertyDatabase<MusicCue>
```

SO Manager 与 Overview 的数据库引用和原生 ObjectField 都限制为 DatabaseBase，选择器只接受数据库资产；普通 Property SO 不再是有效候选。工具窗口可选择尚未登记的数据库。Manager 的 allDatabases 为 DatabaseBase[]，GetDatabase<T>() 的 T 也约束为 DatabaseBase；仍按具体数据库类型查询。题签等条目选择器继续从唯一登记的具体数据库读取选项。

Generator 的模板仍生成 PropertyDatabase<TEntry> 子类，新生成的数据库会自动继承 DatabaseBase。现有具体数据库脚本、资产 GUID、entries 与 scanFolder 字段保留，不需要重建数据库资产或更改 JSON。

```csharp
using JackyUtility;
using UnityEngine;

[CreateAssetMenu(menuName = "AllProperties/Example")]
public class ExampleProperty : PropertyEntry
{
    [SerializeField] private int value;
    public int Value => value;
}

[CreateAssetMenu(menuName = "AllPropertyDatabases/Example")]
public class ExampleDatabase : PropertyDatabase<ExampleProperty> { }

public class ExampleConsumer : MonoBehaviour
{
    [SerializeField, PropertyDatabaseLink(typeof(ExampleDatabase))]
    private string itemId;

    void Start()
    {
        var db = PropertyDatabaseManager.Instance.GetDatabase<ExampleDatabase>();
        if (db != null && db.TryGetById(itemId, out var entry))
            Debug.Log(entry.Value);
    }
}
```

也可使用 `[PropertyDatabaseLink(nameof(databaseField))]`，从同一对象的数据库引用字段取得候选项。下拉支持搜索、None、定位原 SO；保存的是 FixedId。失效 ID 显示 Missing 并保留原值，重复 ID 不可选择，不自动替换为第一个选项。

类型模式解析登记在 PropertyDatabaseManager Prefab 中的数据库；多个不同的同类型登记会报告歧义。运行时 Manager 仍按具体数据库类型提供数据库，未改成多个同类型库的全局目录。

## 身份生命周期

| 操作 | FixedId |
| --- | --- |
| 新建 SO 或运行时记录 | 生成一次 |
| 改 StringKey、标题、描述、图标 | 保留 |
| 移动、改文件名、重新导入 | 保留 |
| 复制为新内容 | 原件保留，副本获得新 ID |
| 读取或保存存档 | 使用已有 ID，不重新生成 |

PropertyEntry 在编辑器中额外序列化 sourceAssetGuid。它记录身份所属资产的 Unity GUID，辅助确认普通复制的来源，不参与运行时索引。副本的新资产 GUID 与来源不同，并且原资产仍能被确认时，才更新副本身份和复制命名。来源不明时报告警告并保留原 ID；不会按扫描顺序任意改写重复项。

复制检查在资产导入后的编辑器更新中进行，不由“加入数据库”触发。待处理路径保存在 SessionState，遇到编译、导入或 Play Mode 时保留；跨 domain reload 恢复后，等 Edit Mode 稳定再处理。新 ID 写回后，后续重复检查不再更换身份。

`PropertyIdentityEditorService` 只在创建和导入阶段处理资产，运行时读取不会生成 ID。PropertyDatabase 的重复 FixedId 会使该身份无法解析，避免静默使用第一条。StringKey 重复会被校验报告；业务仍只根据 FixedId 定位。

## 记忆 JSON 兼容

SO.FixedId 对应 MemoryData.id / MemoryTagData.id。MemoryData.categoryId 和 tagIds 保存目标记录的 id，不是另外生成的新身份。运行时展示 SO 从记录 id 绑定 FixedId，显示仍使用 title/displayName。

已有 JSON 的字段名、记录 ID、媒体关联和忆藏 ID 保留。新记忆、题签、自定义分卷在创建记录时生成 GUID；保存仅序列化现有身份。内置分卷和未定分卷保留稳定的预定义 ID。初始 SO 导入改用 FixedId，不会因 StringKey 改名生成另一条记录。

容器保留对键类型的通用支持，字段/方法命名使用 ItemId / GetItemCountById；数据库查询适配器使用 `ContainerPropertyLookup<TEntry>` 和 `Container<string>`。

## MemorySO 的题签选择

MemoryProperty 使用 `List<string> tagIds` 保存题签 FixedId，Inspector 通过 PropertyDatabaseLink 从登记的 MemoryTagDatabase 选择名称。题签以四字显示名为主，StringKey 用于搜索和辅助识别；不展示 SO 拖拽框和资产跳转按钮。列表的 + Add 从下拉中添加题签，已选 ID 不可重复选择；Missing ID 保留在原位置，可重新选择或移除。

通用 PropertyEntry.DisplayLabel 默认返回 StringKey，MemoryTagProperty 覆盖为 EffectiveDisplayName。PropertyDatabaseLink 可配置 AllowDuplicates、ShowAssetLink 与 PickerTitle，并对整个集合绘制。其它调用仍默认允许重复和资产跳转。

MemoryProperty.TagIds 是存储身份，Tags 是用于显示的已解析题签视图。编辑器解析使用与下拉相同的登记数据库，并在项目变化、Undo 或内容变更后失效缓存；运行时忆藏直接向展示 SO 注入已解析题签，不在点击记忆时扫描资产。MemoryDatabase 的题签索引以及 Overview 的题签筛选使用 FixedId；旧 Overview 标签筛选偏好中的资产 GUID 会转换为题签 FixedId。

现有 15 个 MemorySO 的 31 条题签关联已按原选择顺序迁移。初始内容导入直接复制 tagIds，未知 ID 会由原有忆藏校验报告，不会静默丢弃。已有 JSON 的 tagIds 和题签记录 ID 无需转换。

## 删除与校验

Remove 只取消数据库登记，不删除 SO。Developer Mode 的 Purge 先检查 Unity 对象引用和项目内序列化 ID 文本，存在引用或无法检查的文件时阻止；通过检查后清理登记，将 SO 移入回收站。Purge 不再修改任何枚举源码，也不需要跨编译恢复。外部 JSON/代码动态拼接的引用不在项目内扫描保证范围内，应由调用方检查。

## 源码阅读顺序

1. Runtime/Utility/PropertyDatabase/DatabaseBase.cs 与 GeneralDataBase.cs：数据库共同类型、PropertyEntry、泛型 PropertyDatabase、固定身份查询。
2. Editor/Utility/PropertyDatabase/PropertyIdentityEditorService.cs：创建、复制判断、只读 Inspector。
3. PropertyDatabaseLinkDrawer.cs / PropertyDatabaseLinkResolver.cs：显示命名、保存 ID 的选择器。
4. PropertySOManagerWindow.cs / .CreateSO.cs：扫描、创建、登记。
5. PropertyDatabaseOverview：模型、策略、展示和删除协调。

测试程序集：`Abyss.Audio.Tests`（Play Mode）与 `Abyss.PropertyDatabase.Editor.Tests`（Edit Mode）。使用方 manifest 的 testables 需要包含 com.abyss.packages。
