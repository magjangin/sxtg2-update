[한국어](../../docs/04-game-reference/EVENTS.md) · [English](../../docs-en/04-game-reference/EVENTS.md) · [日本語](../../docs-ja/04-game-reference/EVENTS.md) · [简体中文](EVENTS.md)

> 本文档为韩语原版的翻译。

# 活动痕迹与游戏内置选项

## 愚人节

当前构建中残留的愚人节痕迹仅有以下几处。已检查了所有字符串字面量、`dump.cs`、Addressables 目录及普通数据文件。

| 痕迹 | 内容 |
| --- | --- |
| Steam 成就 | `APRIL_FOOLS_START`、`APRIL_FOOLS_COMPLETE`。在 `TitleManager.Start` 和 `PlayManager.<Start>d__10` 中当日期为 4/1 时授予 |
| 音符抖动选项 | `NoteShake`（见下） |
| 头像图标 | `aprilfools2022_icon` |

- 没有按日期隐藏选项的代码（已全面检查 `DateTime.get_Month` 调用点）。
- 把日期改为 4/1 也只会解锁成就，且会发送到 Steam 服务器，请勿这么做。
- 会改变结算界面的曲目并非愚人节曲目，而是 `zantetsuken` 和 `lustroustravelremix`（2022 圣诞）([RESULT_ANIMATIONS.md](RESULT_ANIMATIONS.md))。

### 2023 愚人节 “拉米的叛乱” (EA 0.2.039)

当时模式选择界面会变成涂鸦风格，点击拉米即可进入活动曲目 `It's RAMIx`。
当前构建中已经没有该涂鸦主题（模式选择场景仅有 8 个）。曲目本身仍在（`itsramix_assets_all_*.bundle`、音频库 `itsramix.bytes`、SOLAR 04/07/11/14、LUNAR 03/06/11/14、试听）。

## 音符抖动 (`NoteShake`)

这是游戏内置选项。模组未移植 sxtg2 的 `NoteSway`，而是引导直接使用此选项。

```text
NoteObject.GetPosX / set_HeadPosition (RVA 0x67EC40 / 0x67F470)
  若选项 "NoteShake" 的值不为 "Disable"
  x 偏移 = sin(head / 1000 * freq) * amp * sign
  每个音符最初执行一次：freq = Random(2.22, 6.66), amp = Random(20, 44), sign = ±1
  由于 head 为到判定线的距离，因此在判定线处会收敛到 0
```

- 选项定义 (`sharedassets0.assets`)：`NoteShake`，OnOff，0 = Enable / 1 = Disable，开场前选项缩略图 `StandbyThumb_NoteShake`
- 保存位置：`%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\options`（`NoteShake=1` 为关闭）

## 季节主题

模式选择主题（2021 Xmas 等）属于装备道具，不会随日期变化 ([MODE_SELECT.md](MODE_SELECT.md))。

## 签到奖励

每月 1 日凌晨 0 点 (KST/JST) 重置的签到表，会奖励 ARKK。模组只能关闭其窗口的自动弹出 ([OFFLINE_AND_UNLOCK.md](../02-systems/OFFLINE_AND_UNLOCK.md))。
