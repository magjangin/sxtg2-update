[한국어](../../docs/01-user-guide/CONFIG_REFERENCE.md) · [English](../../docs-en/01-user-guide/CONFIG_REFERENCE.md) · [日本語](../../docs-ja/01-user-guide/CONFIG_REFERENCE.md) · [简体中文](CONFIG_REFERENCE.md)

> 本文档为韩语原版的翻译。

# 配置文件 (`SaveCustomKey\config.txt`)

- 与 sxtg2 相同的 `键=值` 格式。以 `#` 或 `//` 开头的行为注释。
- 可以在值后面空一格再附上 `#`·`//` 备注（`Hidden=30 # 练习用`, v2.6.6）。值最前面的 `#` 会被读取为颜色 (`#26BFD9D9`)。此前会把备注也当成值读取从而回退到默认值。启动时重置为 0 的挑战选项也会保留备注。
- 保存后**从下一首曲目开始**生效（进入游玩场景时根据文件修改时间与文件大小重新读取）。无需重启游戏。
  - `SkipAttendancePopup` 会在进入模式选择界面时读取。
- 开关值：`1/0`、`true/false`、`on/off`、`yes/no`、`켜짐/꺼짐`、`사용/미사용`、`활성화/비활성화` 等。
- 游玩过程中修改并保存文件后，会在下次进入游玩时重新读取。即使保存瞬间文件被锁定导致读取失败，也会在下次检查时重试（2026-11-20 之前该修改会被忽略直到下次保存）。
- 键名不区分大小写。模板中不存在的键（拼写错误等）会被忽略，并在重新读取时于 `Latest.log` 中发出类似 `[Config] 알 수 없는 설정 키 'AutoPaly' — 무시됨 ('AutoPlay'의 오타?)` 的警告（v2.11.63，若无相似键则不附建议）。此前会无警告直接按默认值运行。
- 文件格式版本为 `ConfigVersion`（当前为 7）。放入旧版本文件时会保留其中的值并按新模板重写，原文件备份为 `config.txt.bak`。

## [游玩]

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `AutoPlay` | 0 | 开启游戏内置自动判定 (`IsAutoJudge`) |
| `AllPerfect` | 0 | 将所有判定 tick 设为 BLUESTAR。原本为 Miss 的 tick 不会点亮轨道灯效 |
| `BlockSave` | 1 | 拦截本地记录保存。在自制曲目 / AutoPlay / AllPerfect / MaxScore 修改期间无论该值为何均始终拦截 |
| `MaxScore` | 1000000 | 满分基准值。按该比例缩放分数（上限 10 亿，≤0 或异常值修正为 `1000000`） |
| `ScoreInvertCountdown` | 1 | 开启游戏选项“分数反转”时：`1` = 按获得的分数递减并在曲终归 0，`0` = 游戏原版方式（只扣除丢失的分数） |

## [判定条]

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `EnableJudgmentBar` | 1 | 显示判定条 |
| `JudgmentBarVertical` | 1 | `1` = 纵向，`0` = 横向 |
| `JudgmentBarShape` | 0 | `0` 矩形，`1` 胶囊，`2` 菱形 |
| `JudgmentBarRangeShape` | -1 | 内部判定范围框形状。`-1` = 跟随判定条形状 |
| `JudgmentBarSide` | Center | `Left` / `Right` / `Center`（纵向默认左侧，横向默认正中）。其他值警告后回退为 `Center` (v2.6.6) |

刚产生的判定会在 0.12 秒内更亮、更长，随后恢复为等级颜色（v2.15.0）。位置不会移动。

## [按键显示]

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `EnableKeyViewer` | 1 | 显示按键显示 |
| `KeyViewerPressedColor` | `#26BFD9D9` | 按下普通按键时 |
| `KeyViewerNormalColor` | `#141414A6` | 未按下时 |
| `KeyViewerGatePressedColor` | `#FF4081E6` | 按下 GATE 按键时 |

按下时立即点亮；松开时立即变暗，余光在 0.12 秒内消失（v2.15.0）。

颜色格式：`#RRGGBB`、`#RRGGBBAA`、`R,G,B,A` (0~1 或 0~255)、颜色名称（韩文：시안, 마젠타, 노랑, 빨강, 파랑, 초록, 흰색, 검정, 주황, 보라, 분홍, 하늘, 민트 / 英文颜色名称）。

## [音符速度混乱]

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `NoteSpeedChaos` | 0 | 让每个音符的下落速度不同（不影响判定） |
| `NoteSpeedChaosMin` | 0.6 | 最小倍率 |
| `NoteSpeedChaosMax` | 1.8 | 最大倍率 |
| `NoteSpeedChaosPerLane` | 1 | `1` = 按轨道不同（同一轨道保持顺序），`0` = 按每个音符不同 |

## [自定义音符皮肤]

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `CustomNotes` | 1 | 使用 `CustomNotes\*.png` 替换音符外观 |
| `RandomNoteSkin` | 0 | 每个音符随机使用游戏内音符皮肤。开启时不使用 CustomNotes |

## [下隐] / [渐显·渐隐]

判定线 = 0%，音符出现的屏幕顶端 = 100%。**每次启动游戏时 `Hidden`、`FadeIn`、`FadeOut` 都会重置为 0**（位置与长度保留）。

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `Hidden` | 0 | 遮挡判定线一侧的比例 (%)，`0` = 关闭 |
| `LaneCoverSoftness` | 24 | 边界模糊宽度（像素） |
| `FadeIn` | 0 | 下落的音符逐渐显现 |
| `FadeInStart` / `FadeInLength` | 100 / 20 | 开始显现的位置 / 长度 |
| `FadeOut` | 0 | 靠近判定线时逐渐消失 |
| `FadeOutStart` / `FadeOutLength` | 20 / 20 | 开始消失的位置 / 长度 |

## [自制曲目马拉松]

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `CustomMarathon` | 0 | 开始一首自制曲目后，每次在结算界面按 Enter 都会随机接续尚未游玩的自制曲目。`Esc` = 中断 |
| `CustomMarathonAutoNext` | 0 | 结算界面几秒后自动进入下一首 (`0` = 仅限 Enter) |

## [界面]

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `SkipAttendancePopup` | 1 | 不在模式选择界面自动弹出签到奖励窗口。奖励保持未领取状态 |

## [诊断]

| 键 | 默认 | 说明 |
| --- | --- | --- |
| `DebugLog` | 0 | 将选曲、封面、音频、暂停 (`[Pause]`) 等高频事件也写入日志 |
| `SmokeTest` | 0 | 无人值守检查。设为 1 后启动游戏，会静音自动演奏一首自定义曲直到结算界面，并在日志中写入 `[SmokeTest] PASS`/`FAIL`。不保存记录。检查完请改回 0（仅在游戏启动时读取） |

## 本模组不处理的 sxtg2 键

这些功能游戏中已经内置或已移除，即使写在文件中也会被忽略。

| sxtg2 键 | 替代方式 |
| --- | --- |
| `NoteSway` | 游戏选项“音符抖动” (`NoteShake`, [EVENTS.md](../04-game-reference/EVENTS.md)) |
| `Sudden` | 游戏选项“Ceiling Down” |
| `LaneCoverDebug` | 无 |
