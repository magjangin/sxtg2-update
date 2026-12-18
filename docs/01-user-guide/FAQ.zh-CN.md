[한국어](FAQ.md) · [English](FAQ.en.md) · [日本語](FAQ.ja.md) · [简体中文](FAQ.zh-CN.md)

> 本文档为韩语原版的翻译。

# 常见问题

汇总了实际遇到的问题 (2026-10-30)。详细依据见各回答中的链接。

## 游玩

### 开启全 Perfect 后，没按的长条音符也会一直亮着轨道灯光
已修复 (PR #1)。

- **原因：** 原版游戏在 Miss (REDSTAR) 判定时不会点亮轨道灯光。开启全 Perfect 后，由于把 Miss 变成了 BLUESTAR，未按住的长条主体每个 tick 都会触发 BLUESTAR 灯光。
- **现在：** 原本为 Miss 的 tick 仅在分数和连击上按 BLUESTAR 计算，不会点亮灯光。

→ [PLAY_ASSIST.zh-CN.md](../02-systems/PLAY_ASSIST.zh-CN.md)

### 原版曲目的难度是 4 个还是 5 个？
**默认为 4 个 (COMET, NOVA, SUPERNOVA, QUASAR)，仅部分曲目额外有第 5 个 STARLIGHT。**

- STARLIGHT 会分别判断 Solar 与 Lunar。
- 解锁也是分开进行的。

→ [DIFFICULTIES.zh-CN.md](../04-game-reference/DIFFICULTIES.zh-CN.md)

### 每天都会弹出签到奖励窗口，可以让它不弹吗？
在 `config.txt` 中保持 `SkipAttendancePopup=1`（默认值）就不会自动弹出。

- 当天的奖励 (ARKK) 会保持未领取状态。
- 想领取的那天改为 `0` 并重启游戏即可。

→ [OFFLINE_AND_UNLOCK.zh-CN.md](../02-systems/OFFLINE_AND_UNLOCK.zh-CN.md)

## 皮肤与 DLC

### 买了 DLC 后待机界面没有出现新皮肤
这不是模组的问题。

- **附带皮肤的 DLC：** 包含轨道/音符皮肤的 DLC **只有 WACCA 和 KALPA 这两个**。其余 DLC 只有曲目或主题。
- **原本就可见的皮肤：** 由于模组会让解锁检查始终通过，这些皮肤**在购买前就已经显示在列表里了**。所以购买后不会多出新的格子。
- **额外下载：** 所有 DLC 内容都已经包含在基础安装文件中，因此也不会有额外下载内容。

KALPA 包的皮肤为轨道 `Reincarnation of Kalpa`、`Cosmic Symphony` 和音符 `Reincarnation of Kalpa`、`Cosmic Symphony`。在列表顺序中为音符第 9·10 号、轨道第 11·12 号。

→ [DLC.zh-CN.md](../04-game-reference/DLC.zh-CN.md), [SKINS.zh-CN.md](../04-game-reference/SKINS.zh-CN.md)

### 轨道皮肤很多，但配套的音符皮肤好像很少
没错。**轨道 22 种、音符 11 种**，且两者是互不绑定的独立选项。

| 分类 | 皮肤 |
| --- | --- |
| 轨道·音符成对 (8 对) | default, fkns, gothic, pianist, stellar, voyager, Reincarnation of Kalpa, Cosmic Symphony |
| WACCA | 轨道 4 个 ↔ 音符 1 个 |
| 仅轨道 | defaultna, Arch, Cat, Equalizer, HeartBeat, Oriental, Relic, Rose, StarBeat, Steampunk |
| 仅音符 | voyagerorigin, snowflake |

→ [SKINS.zh-CN.md](../04-game-reference/SKINS.zh-CN.md)

### 听说有个隐藏音符皮肤叫 `button01`？
**没有。** 那是曾经的错误说法。

- `button01_*` 不是音符，而是**轨道两侧的按键按钮贴图**。
- 使用的轨道为 default, defaultna, gothic, stellar, pianist, voyager。
- 音符皮肤列表 (`NotePackage`) 只有 11 种。
- 因此它既不是彩蛋，也不是待机界面漏显示的皮肤。

→ [SKINS.zh-CN.md](../04-game-reference/SKINS.zh-CN.md)

## 结算界面

### 有些曲目在结算界面出现的不是 Shii，而是其他内容。那是愚人节或万圣节曲目吗？
不是。会变化的曲目**只有两首**。

| 曲目 ID | 结算界面 |
| --- | --- |
| （其余所有曲目） | **Shii** (`ShiiDefault`) |
| `zantetsuken` | **`Rath`** 模型 + 专属视频·音乐 + “Voyage Complete”文字 |
| `lustroustravelremix` | **`Christmas_2022`** 模型·视频·音乐（2022 圣诞节） |

- **条件：** 必须在 TRAVEL 模式下**以超过 70 万分的成绩通关**。失败或 70 万分及以下时会出现 Shii。
- **其他模式：** OUTER SPACE、LICENSE TEST 始终是 Shii 默认演出。
- **自制曲目：** 曲目 ID 不在列表中，因此始终显示 Shii。

→ [RESULT_ANIMATIONS.zh-CN.md](../04-game-reference/RESULT_ANIMATIONS.zh-CN.md)

## 模式选择界面

### 有好几个模式，分别是什么？
| 模式 | 作用 |
| --- | --- |
| **TRAVEL MODE** | 基础游玩。选择 SOLAR (7 轨) / LUNAR (5 轨) 后逐首游玩。CUSTOM 标签页也在这里 |
| **OUTER SPACE** | 组曲模式。连续游玩多首固定曲目（WACCA 主题下为 OrbitalTravel） |
| **LICENSE TEST** | 段位认定。通过考试组曲即可获得执照 |
| **ADVENTURE** | 剧情模式。章节、过场、通过曲目进行的战斗、奖励 |
| **VOYAGE REPORT** | 统计。游玩次数、通关数、各难度记录、常玩曲目 |
| **LESSON / TUTORIAL** | 教程。**仅在 Default 主题下**可进入 |
| **UNITY QUEST** | 在所有主题中均为“开发中”，无法进入 |

选择“开发中”的项目时只会播放音效并弹出开发中提示，不会跳转。

选曲界面左侧的 **UNITY SESSION (F5)** 与 UNITY QUEST 是不同的功能。

### 教程被锁定了
这是因为你当前使用的模式选择主题是 **2021 Xmas**。教程只在 Default 主题下开放。

模式选择界面的外观（主题）通过装备的道具切换，共有 8 种（Default, 2021 Xmas, Crossing Delta, Flower & Destiny, 东方 01, Luminous & Darkness, WACCA, KALPA）。

→ [MODE_SELECT.zh-CN.md](../04-game-reference/MODE_SELECT.zh-CN.md)

## 界面·日志

### 选曲界面右侧列表的封面不见了
那是在整理代码时误删导致的，已立即还原 (PR #4)。现在显示正常。

→ [MEDIA_SYSTEM.zh-CN.md](../02-systems/MEDIA_SYSTEM.zh-CN.md)

### 控制台出现黄色提示行
- **由模组引起的 2 条：** 已消除 `AccessTools.GetTypesFromAssembly … LightProbesQueryDisposeJob` 警告块 (PR #5)。
- **残留的 1 行：** `[Il2CppInterop] Class::Init signatures have been exhausted` 是 MelonLoader 自身直接输出的消息。模组无法消除它，且不影响正常运行。

→ [TROUBLESHOOTING.zh-CN.md](TROUBLESHOOTING.zh-CN.md)
