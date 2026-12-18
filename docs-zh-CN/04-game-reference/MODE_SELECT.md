[한국어](../../docs/04-game-reference/MODE_SELECT.md) · [English](../../docs-en/04-game-reference/MODE_SELECT.md) · [日本語](../../docs-ja/04-game-reference/MODE_SELECT.md) · [简体中文](MODE_SELECT.md)

> 本文档为韩语原版的翻译。

# 模式选择界面

直接读取游戏数据（`level5~12` 的 `ModeItemController`）与代码（`ModeItemController.Confirm/OnConfirm/OnDevelop`）整理而成。

## 选择后会发生什么

```text
ModeItemController.Confirm
  ├─ isDevelop = 1 → OnDevelop：音效 + “开发中”面板 (ModeDevelopViewer)。无法进入
  └─ isDevelop = 0 → OnConfirm
        标志 "LastSelectedModeName" = 模式名（下次光标停留于此）
        目标场景 = targetSceneName（为空则取模式名）
        若有 PlayLoadingController 则通过它跳转，否则使用 SceneLoader
TRAVEL MODE (MusicSelectItemController / Kalpa 为 PlayStyleSelectItemController)
  └─ 先选择 SOLAR / LUNAR → 选曲
```

## 7 种模式

| 模式 (`modeName`) | 界面名称 | 目标场景 | 作用 |
| --- | --- | --- | --- |
| `TravelMode` | TRAVEL MODE | `MusicSelect` | **基础游玩。** 选择 Solar (7 轨) / Lunar (5 轨) 后挑选曲目与难度逐首游玩。模组的 CUSTOM 标签页也在此处。结算界面会出现 Shii ([RESULT_ANIMATIONS.md](RESULT_ANIMATIONS.md)) |
| `OuterSpace` | OUTER SPACE (WACCA 主题: OrbitalTravel) | `OuterSpace` | **组曲模式。** 选择连续游玩多首固定曲目的组曲。组曲排序（名称、分数、更新时间）、各组曲最高分、DLC 标记 |
| `LicenseTest` | LICENSE TEST | `LicenseTest` | **段位认定（执照考试）。** 通过考试组曲即可获得执照。部分曲目从候选中选取。判定条件、进度、近期记录、查看我的执照 |
| `Adventure` | ADVENTURE (MODE) | `AdventureTitle` → `Adventure` | **剧情模式。** 章节推进、过场·对话·角色演出、战斗（曲目游玩）、难度选择、奖励 |
| `VoyageReport` | VOYAGE REPORT | `Statistics` | **统计。** 游玩次数、通关数、各难度通关灯条、常玩曲目、排名、执照与 Outer Space 记录 |
| `Lesson` | LESSON MODE / TUTORIAL | （游玩加载） | **教程。** 教学游玩 (`PlaySceneMode.Lesson`)。视主题而定可能显示“开发中”被锁定 |
| `UnityQuest` | UNITY QUEST | — | **在所有主题中均为“开发中”**，无法进入。场景 `UnityQuest_Lobby` 已包含在游戏内 |

> 选曲界面左侧的 **UNITY SESSION** (F5) 是另一项功能，用于在选曲过程中显示联机房间。

## 8 种主题与项目差异

模式选择界面的外观会根据装备的**主题**（道具）发生变化 (`ThemeChangeController`)。每个主题对应一个独立场景。

| 主题 (场景) | TRAVEL | OUTER SPACE | LICENSE | ADVENTURE | VOYAGE REPORT | LESSON | UNITY QUEST |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Default (`level5`) | ○ | ○ | ○ | ○ | ○ | **○ 可进入** | 开发中 |
| 2021 Xmas (`level6`) | ○ | ○ | ○ | ○ | ○ | 开发中 (TUTORIAL) | 开发中 |
| Crossing Delta (`level7`) | ○ | ○ | ○ | ○ | ○ | 开发中 | 开发中 |
| Flower & Destiny (`level8`) | ○ | ○ | ○ | ○ | ○ | 开发中 | 开发中 |
| 东方 Project 01 (`level9`) | ○ | ○ | ○ | ○ | ○ | 开发中 | 无 |
| Luminous & Darkness (`level10`) | ○ | ○ | ○ | ○ | ○ | 开发中 | 开发中 |
| WACCA (`level11`) | ○ | ○ (OrbitalTravel) | ○ | ○ | ○ | 开发中 | 开发中 |
| KALPA (`level12`) | ○ | ○ | ○ | ○ | ○ | 无 | 无 |

- 从日志来看，当前使用的主题是 **2021 Xmas** (`ModeSelect_2021Xmas`)。该主题下教程处于锁定状态。
- KALPA 主题会在专属界面 (`KalpaPlayStyleSelectViewer`, `KalpaPreviewGear`) 中进行 TRAVEL 的 Solar/Lunar 选择。
- Flower & Destiny、WACCA 主题在模式切换与游玩加载演出上也使用各自的资源。
- 主题装备属于道具，不会随日期变化 ([EVENTS.md](EVENTS.md))。

## 模式与游玩场景

所有游玩均在同一个 `Renewal_Play` 场景中进行，入口路径通过 `PlaySceneMode` 区分。

| `PlaySceneMode` | 路径 |
| --- | --- |
| `Default` | Travel、Outer Space、Adventure |
| `Lesson` | 教程 |
| `LicenseTest` | 执照考试 |
| `MultiPlay` | 多人游玩 |
| `ContentTest` | 开发用 |

结算界面也按路径区分。Travel 具有分曲目的特殊演出，而 Outer Space 和 License Test 始终使用默认演出 ([RESULT_ANIMATIONS.md](RESULT_ANIMATIONS.md))。
