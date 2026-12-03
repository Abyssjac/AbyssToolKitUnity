# AbyssToolKit

用于 Unity 项目的可复用工具包，通过 Unity Package Manager（UPM）从 GitHub 安装。

## 安装 1.0.0

在 Unity 的 Package Manager 中选择 **+ → Install package from git URL**（旧版菜单为 Add package from git URL），填写：

```text
https://github.com/Abyssjac/AbyssToolKitUnity.git#1.0.0
```

`package.json` 位于仓库根目录，不需要 `?path=`。包名为 `com.abyss.packages`，Package Manager 显示名为 Abyss Package。

也可以在使用方工程的 `Packages/manifest.json` 的 `dependencies` 中添加这一项，保留其他依赖：

```json
"com.abyss.packages": "https://github.com/Abyssjac/AbyssToolKitUnity.git#1.0.0"
```

电脑需安装 Git 并将其加入 PATH。私有仓库需提前配置 Git 凭据或 SSH 访问权限。Unity 自动更新的 `Packages/manifest.json` 与 `Packages/packages-lock.json` 应一起提交到使用方工程。

## 环境与依赖

- 当前验证环境：Unity 6000.6.7f1、Universal Render Pipeline 17.6.0。
- 清单声明的 Unity 版本为 6000.3；其他 Unity / URP 组合仍需独立验证，不能只依据此字段推定兼容。
- 包依赖：`com.unity.inputsystem` 1.20.1、`com.unity.ugui` 2.0.0、`com.unity.render-pipelines.universal` 17.6.0。实际解析结果由使用方工程的依赖共同决定。
- 使用移动模块时，按 Unity 提示启用 Input System；需要时重启编辑器。

## 目录

| 目录 | 内容 |
| --- | --- |
| Runtime | 运行时代码，程序集 Abyss.General.Runtime |
| Editor | 编辑器工具，程序集 Abyss.General.Editor，仅 Editor 平台 |
| _Others | prefab、默认资源、MovementEssential 动画与模型等 |
| _AbyssVisualToolKit | 视觉相关资源 |

MovementEssential 的脚本分别位于 `Runtime/MovementEssential` 与 `Editor/MovementEssential`，其他资源位于 `_Others/MovementEssential`。运行时程序集不应依赖使用方工程的 Assembly-CSharp。

## 新项目初始化

安装并完成编译后，可以打开 **AbyssTools → GameSetup → Create Game Setup**，生成项目自己的：

- `Assets/A_Systems/AInitGameObject Variant.prefab`
- `Assets/A_Systems/AGameSystemSingleton Variant.prefab`
- `Assets/Scenes/S_MainMenu.unity`
- `Assets/Scenes/S_MainGame.unity`

初始化工具不会覆盖已有目标资源。构建前需手动把场景加入当前 Build Profile 的场景列表。只使用独立工具时，可以跳过整套项目初始化。

移动模块的入口 prefab 位于 `Packages/com.abyss.packages/_Others/MovementEssential/Prefabs`，包括 `PlayerRootCC`、`PlayerRootRB`、FollowTarget 与 ThirdPerson 相机。角色、相机及游戏规则仍由使用方工程配置。

## 开发与升级

工具包开发工程可以继续使用本地源码仓库的 `file:` 引用；其他游戏项目建议使用固定 tag 的 Git URL。不要直接修改 `Library/PackageCache` 中的安装副本。

发布下一个版本（例如 1.0.1）：

1. 在源码仓库修改并验证代码，把 `package.json` 的 `version` 更新为 `1.0.1`。
2. 提交代码，在该提交上创建 `1.0.1` tag，并把提交及 tag 推送到 GitHub。
3. 在使用方 Package Manager 中重新通过 Git URL 安装 `https://github.com/Abyssjac/AbyssToolKitUnity.git#1.0.1`。
4. 提交使用方工程更新的 manifest 与 lock 文件。

已发布 tag 保持固定。使用 `#main` 也不会让所有工程自动跟随每次提交，Unity 会锁定解析到的 commit。

## GUID 与项目资产

脚本、prefab、材质等资源的 `.meta` 必须随源码提交，并保留其 GUID。移动目录时将资源与 `.meta` 一起移动。导入包前，先迁移使用方工程里旧版同源脚本和资源的引用，避免同时保留一份旧 Assets 副本和一份包副本。

项目需要独立维护角色 prefab 时，可把包 prefab 的实例完全解包后保存为项目自己的普通 prefab；这会解除父 prefab 的继承关系，通用移动脚本仍通过包复用。

## 参考

- [仓库](https://github.com/Abyssjac/AbyssToolKitUnity)
- [Unity Git 依赖](https://docs.unity3d.com/6000.0/Documentation/Manual/upm-git.html)
- [GitHub Desktop 创建 tag](https://docs.github.com/en/desktop/managing-commits/managing-tags-in-github-desktop)

## AudioSystem

音频模块位于 Runtime/AudioSystem、Editor/AudioSystem 和 _Others/AudioSystem，复用已有 Runtime/Editor 程序集和 PropertyDatabase。MusicCue / SfxCue 直接携带稳定 FixedId 与可编辑 StringKey，由 MusicDatabase / SfxDatabase 直接管理。通用 AudioManager Prefab、Mixer 和 Config 随工具包提供，游戏素材、Cue 实例和事件桥接留在使用方工程。

详细 API、暂停覆盖、音效池及 Mixer 路由见 [_Others/AudioSystem/README.md](_Others/AudioSystem/README.md)。播放与数据测试位于 Tests/AudioSystem；需要在使用方 manifest 的 testables 中添加 com.abyss.packages，并安装 Unity Test Framework。


## Fixed-ID Property Databases

PropertyEntry / PropertyDatabase<TEntry> replace project-specific key enums. Inspector selectors display editable StringKey labels and serialize stable FixedId strings. See [_Others/PropertyDatabase/README.md](_Others/PropertyDatabase/README.md) for creation, references, duplication rules and migration. This is a breaking API change for callers of the previous enum-keyed system.
