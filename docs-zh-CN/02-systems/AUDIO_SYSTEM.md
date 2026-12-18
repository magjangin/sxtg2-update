[한국어](../../docs/02-systems/AUDIO_SYSTEM.md) · [English](../../docs-en/02-systems/AUDIO_SYSTEM.md) · [日本語](../../docs-ja/02-systems/AUDIO_SYSTEM.md) · [简体中文](AUDIO_SYSTEM.md)

> 本文档为韩语原版的翻译。

# 音频 (FMOD Core 流)

代码：`Managers/CustomAudioManager.cs`、`Core.SoundModuleForFMOD_Play_Patch`

## 游戏发声方式

| 场景 | 调用 |
| --- | --- |
| 选曲试听 | `ISoundModule.Play("preview_" + trackID, BGM)` |
| 游玩 | `ISoundModule.Play(trackID, Game)` |

`SoundModuleForFMOD.Play` (RVA `0x7E11E0`) 会创建 `event:/{audioName}` FMOD Studio 事件。自制 ID 没有对应事件，因此会抛出 `EventNotFoundException` 并静音。

## 模组所做的处理

在 `Play` Prefix 中，如果名称为 `CUSTOM_…`（或 `preview_CUSTOM_…`）：

```text
module.Stop(channel)                                    清理上一个流
RuntimeManager.CoreSystem.createStream(path, CREATESTREAM | (试听 ? LOOP_NORMAL : LOOP_OFF) | (正曲 .mp3/.mp2 ? ACCURATETIME : 0))
core.playSound(sound, masterGroup, paused: true)
channel.setVolume(module.GetVolume(ch) * CurrectionVolume(动态 getter))
若 position（占曲长比例）> 0，则 setPosition(AudioMath.StartMs: 长度 × position，至末尾前 1ms)
若为试听，则 channel.setLoopCount(-1)
channel.setPaused(false)
return false
```

试听文件：`demo.*` → `music.*` → 第一个音频文件。路径使用 `Path.GetFullPath`。

- `position` 不是秒数，而是占曲长的比例。原版也是把 `EventDescription.getLength × position` 传给 `setTimelinePosition`（2026-12-06 反汇编确认）。
- **试听会循环播放（v2.6.4，未实机验证）。** 选曲 `SoundController` 在调用一次 `Play` 后不再关注位置，而是交给 FMOD 事件播放。此前试听也使用 `LOOP_OFF`，因此 `demo.*`（通常 15~30 秒）播完后就会一直静音直到重新选曲。正曲（`Game` 通道）出于曲长与结束判定 (`GetStreamLength`) 考虑不循环。
- **MP3 正曲以 `ACCURATETIME` 打开（v2.10.7，未实机验证）。** 不启用该模式打开 MPEG 音频时，长度 (`Sound.getLength`) 与位置跳转 (`Channel.setPosition`) 是按码率估算的，动态码率 (VBR) 文件会导致曲终判定 (`max(最后音符 + 3秒, 流长度)`) 过晚或过早，暂停后 `Resume(time)` 与起始位置也可能和谱面错位。由于打开时需要扫描一遍文件，仅对正曲（不循环的流、加载界面）开启，选曲试听不开启。由 `AudioMath.NeedsAccurateTime` 判断（单元测试）。开启 `DebugLog=1` 时播放日志会附带 `, 정확 시간`。

## 联动驱动的函数

由于该通道位于游戏的 `_soundChannels`（Studio 事件字典）之外，在原版忽略的情况下也必须同步驱动。五个原版方法均有 `ContainsKey` 防护且地址唯一（无 ICF）。

| 原版 | 模组 |
| --- | --- |
| `Stop(channel)` | Prefix：停止并释放流 |
| `Play`（官方曲目） | Prefix：若已有自制流正在运行，为防泄漏/串音立即调用 `StopLocal(channel)` |
| `Pause(channel)` | Prefix：`setPaused(true)` |
| `Resume(channel)` | Prefix：`setPaused(false)` |
| `Resume(time, channel)` | Prefix：经 `AudioMath.TrySeekMs`（有限性、负数归 0、至长度前 1ms）后执行 `setPosition` 并恢复 |
| `GetTimelinePosition(channel)` | Postfix：返回流位置（播放完成后保持 `LengthSeconds`, v2.4.6） |
| `GetGamePlayAudioLength` | Postfix：返回曲长 ([PLAY_PIPELINE.md](PLAY_PIPELINE.md)) |

不单独 Hook 的方法（2026-12-06 机器码确认）：`StopAll()` 会对每个通道枚举值直接调用 `Stop(channel)`，从而经过上述 `Stop` Hook。`SetTemporaryVolume(channel, volume)` 会直接覆盖事件音量，但调用方仅有剧情模式对话模块 (`Adventure.Module.SoundModule`·`Dialogue.PlayBGM`) 5 处，与自制曲目无关。`PlayPreviewSound`·`SetPreviewVolume`·`StopPreviewSound` 专用于选项界面的音量滑块。

## 音量跟随与退出处理

- 场景切换：`SceneLoader.<FadeIn>` / `<FadeOut>` 每帧将 `CurrectionVolume` 从 1→0 / 0→1 变化
- 选项更改：`ChangeVolume` (RVA `0x7DF860`)

两处原版都只对 Studio 事件调用 `setVolume`。在 `set_CurrectionVolume` (RVA `0x7E27B0`，附带 `CorrectionVolume` 回退以防拼写修正) 与 `ChangeVolume` Postfix 中，仅当存在活跃自制流时（`Streams.Count > 0` 提前返回，v2.3.6）乘以通过 `PatchResilience.CreateValueGetter` 读取的 `CurrectionVolume` 重新应用。
若没有这一步，在进入选曲淡入期间开始的试听就会锁定在当时的低音量。
此外，游戏退出 (`OnDeinitializeMelon`) 时 FMOD 已在清理中，因此调用仅清空托管列表而不调用 `Sound.release` 的 `ForgetAll()` 以避免退出崩溃 (v2.4.2)。

## Hook 异常隔离 (v2.7.4)

上述 `Pause`·`Resume`·`Resume(time)`·`GetTimelinePosition`（游玩中每帧）·`set_CurrectionVolume`（场景切换淡入淡出中每帧）·`ChangeVolume` Hook 不会将异常漏出到游戏方法中，仅在首次发生时记录 `[CustomAudio] 커스텀 음원 훅 실패` 警告。即使游戏更新导致 FMOD Interop 变化，暂停/恢复也不会中断或每帧刷爆 `Player.log`。音量按流分别应用，即使某一个失败其余也会继续跟随。`Resume(time)` 即使时间非有限值无法跳转位置也会恢复播放（此前仅自制流停留在暂停状态）。`SourceHygieneTests.MediaHooksAreGuarded` 会检查新 Hook 是否遗漏隔离。

## 失败过的方案

使用 `SoundModuleForFMOD.PlayLocalSound`（programmer sound 事件）播放：该事件的时间轴固定约 3 分钟，长曲目播到一半就会静音，且该长度会通过 `GetGamePlayAudioLength` 漏出导致在 186 秒跳转到结算界面。
