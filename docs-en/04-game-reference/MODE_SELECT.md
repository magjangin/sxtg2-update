[한국어](../../docs/04-game-reference/MODE_SELECT.md) · [English](MODE_SELECT.md) · [日本語](../../docs-ja/04-game-reference/MODE_SELECT.md) · [简体中文](../../docs-zh-CN/04-game-reference/MODE_SELECT.md)

> This is a translation of the Korean document.

# Mode Select Screen

Compiled directly by reading game data (`ModeItemController` in `level5~12`) and code (`ModeItemController.Confirm/OnConfirm/OnDevelop`).

## What Happens When You Select One

```text
ModeItemController.Confirm
  ├─ isDevelop = 1 → OnDevelop: SFX + "Under Development" panel (ModeDevelopViewer). Cannot enter
  └─ isDevelop = 0 → OnConfirm
        Flag "LastSelectedModeName" = mode name (cursor stays here next time)
        Target scene = targetSceneName (or mode name if empty)
        Use PlayLoadingController if present, otherwise SceneLoader
TRAVEL MODE (MusicSelectItemController / Kalpa uses PlayStyleSelectItemController)
  └─ Choose SOLAR / LUNAR first → Music Select
```

## 7 Modes

| Mode (`modeName`) | Screen Name | Target Scene | What It Does |
| --- | --- | --- | --- |
| `TravelMode` | TRAVEL MODE | `MusicSelect` | **Standard play.** Choose Solar (7 lanes) / Lunar (5 lanes), then pick a song and difficulty to play one song at a time. The mod's CUSTOM tab is here too. Shii appears on the result screen ([RESULT_ANIMATIONS.md](RESULT_ANIMATIONS.md)) |
| `OuterSpace` | OUTER SPACE (WACCA theme: OrbitalTravel) | `OuterSpace` | **Course mode.** Pick a course that strings together fixed songs. Course sorting (name, score, updated), high score per course, DLC indicator |
| `LicenseTest` | LICENSE TEST | `LicenseTest` | **Dan/rank test (License Test).** Pass a test course to earn a license. Some songs are picked from candidates. Judgment conditions, progress, recent records, view my licenses |
| `Adventure` | ADVENTURE (MODE) | `AdventureTitle` → `Adventure` | **Story mode.** Episode progression, cutscenes, dialogue, character staging, battles (song play), difficulty select, rewards |
| `VoyageReport` | VOYAGE REPORT | `Statistics` | **Statistics.** Play count, clear count, lamp bars by difficulty, most played songs, rankings, license & Outer Space records |
| `Lesson` | LESSON MODE / TUTORIAL | (Play loading) | **Tutorial.** Lesson play (`PlaySceneMode.Lesson`). Blocked as "Under Development" depending on theme |
| `UnityQuest` | UNITY QUEST | — | **"Under Development" in all themes**, cannot be entered. The scene `UnityQuest_Lobby` exists in the game |

> **UNITY SESSION** (F5) on the left of the music select screen is a different feature. It is an online session display used during music select.

## 8 Themes and Item Differences

The appearance of the mode select screen changes according to the equipped **theme** item (`ThemeChangeController`). Each theme is a separate scene.

| Theme (Scene) | TRAVEL | OUTER SPACE | LICENSE | ADVENTURE | VOYAGE REPORT | LESSON | UNITY QUEST |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Default (`level5`) | ○ | ○ | ○ | ○ | ○ | **○ Enterable** | Under Dev |
| 2021 Xmas (`level6`) | ○ | ○ | ○ | ○ | ○ | Under Dev (TUTORIAL) | Under Dev |
| Crossing Delta (`level7`) | ○ | ○ | ○ | ○ | ○ | Under Dev | Under Dev |
| Flower & Destiny (`level8`) | ○ | ○ | ○ | ○ | ○ | Under Dev | Under Dev |
| Touhou Project 01 (`level9`) | ○ | ○ | ○ | ○ | ○ | Under Dev | None |
| Luminous & Darkness (`level10`) | ○ | ○ | ○ | ○ | ○ | Under Dev | Under Dev |
| WACCA (`level11`) | ○ | ○ (OrbitalTravel) | ○ | ○ | ○ | Under Dev | Under Dev |
| KALPA (`level12`) | ○ | ○ | ○ | ○ | ○ | None | None |

- According to logs, the currently used theme is **2021 Xmas** (`ModeSelect_2021Xmas`). In this theme, Tutorial is blocked.
- The KALPA theme handles Solar/Lunar selection for TRAVEL on its own screen (`KalpaPlayStyleSelectViewer`, `KalpaPreviewGear`).
- The Flower & Destiny and WACCA themes also use their own mode transition and play-loading animations.
- Equipped themes are items and do not change by date ([EVENTS.md](EVENTS.md)).

## Modes and Play Scene

All play happens in the same `Renewal_Play` scene, with the entry path distinguished by `PlaySceneMode`.

| `PlaySceneMode` | Entry Path |
| --- | --- |
| `Default` | Travel, Outer Space, Adventure |
| `Lesson` | Tutorial |
| `LicenseTest` | License Test |
| `MultiPlay` | Multiplayer |
| `ContentTest` | Development |

The result screen also differs by entry path. Travel has song-specific special animations, whereas Outer Space and License Test always use the default animation ([RESULT_ANIMATIONS.md](RESULT_ANIMATIONS.md)).
