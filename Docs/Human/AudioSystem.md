# AudioSystem

音乐、音效和总线

## 快速开始

1. 把 Others/AudioSystem/Prefabs/AudioManager.prefab 放入项目，确认场景有唯一有效 AudioListener。检查配置中的 MixerGroup 和音量参数。
2. 用 Property SO Manager 创建 MusicCue、SfxCue，并分别登记到对应数据库。通过序列化的 AudioManager 引用播放。
3. 短时音乐覆盖与暂停要保存句柄，退出该功能时释放。音量设置是否持久化由项目决定。

## 常用 API 与配置

| 接口或字段 | 用途 |
| --- | --- |
| PlayMusic / StopBaseMusic | 控制基础音乐 |
| PushMusic / GetMusicStatus | 临时覆盖和状态查询 |
| PlaySfx / PlaySfxAt / PlaySfxFollowing | 普通、空间或跟随音效 |
| AcquirePause | 取得指定总线的暂停句柄 |
| SetVolume / SetMuted | 独立控制音量和静音 |

## 使用示例

```csharp
audio.PlayMusic(exploration);
var reading = audio.PushMusic(readingCue);
// 阅读结束时释放自己的覆盖
reading.Dispose();
```

## 优先级与资源回收

1. MusicCue 配置音频、增益、循环、淡入淡出。每次覆盖获得独立句柄。被覆盖的音乐一般暂停保留，声源紧张时记录采样位置再回收。压缩与流式播放的恢复精度取决于平台。
2. 使用 PrepareMusicAsync 预加载。切换目标尚未就绪时保留当前音乐。需要临时覆盖时用 PushMusic 和 MusicRequestOptions 控制优先级与过渡。
3. SfxCue 可以配置候选音频、总线、音高、空间参数、冷却与并发上限。池满时只能抢占优先级更低的声源。已结束或被抢占的句柄失效，不会控制复用后的声源。
4. Master 下有 Music、SFX，SFX 下有 WorldSFX、UI。使用 AcquirePause 获得独立暂停句柄，解除时 Dispose。跨帧保存句柄，赋空不会释放。音量偏好由项目保存。
5. AudioSfxPlayer 可在 Inspector 连接 UnityEvent。UI 语义反馈通过项目监听 UiFeedback.Requested 映射到音效。

```csharp
var loop = audio.PlaySfxFollowing(engineCue, vehicleTransform);
loop.Pause();
loop.Resume();
loop.Stop(fadeOut: 0.2f);
```

## 常见问题

使用 Abyss.Audio。长时间播放请把句柄保存在字段中。音效无声时检查 Cue、冷却、并发上限、总线和监听器。

## 相关模块

[PropertyDatabase](PropertyDatabase.md) · [UISystem](UISystem.md)
