[한국어](../../docs/04-game-reference/DIFFICULTIES.md) · [English](DIFFICULTIES.md) · [日本語](../../docs-ja/04-game-reference/DIFFICULTIES.md) · [简体中文](../../docs-zh-CN/04-game-reference/DIFFICULTIES.md)

> This is a translation of the Korean document.

# Difficulties

## 5 Tiers

`SixtarGate.Play.ELevels`:

| Value | Name |
| --- | --- |
| 0 | COMET |
| 1 | NOVA |
| 2 | SUPERNOVA |
| 3 | QUASAR |
| 4 | **STARLIGHT** |

- Legacy `ELevelsOld` only has the 4 tiers COMET~QUASAR. STARLIGHT was added later.
- **STARLIGHT only exists on certain songs.** Track data has `STARLIGHT_INDEX = 4`, `HasStarlight(playStyle)`, and `GetStarlightLevel(playStyle)`, checking Solar and Lunar separately.
- Unlocking is also separate: `StarlightUnlockController` (`UnlockedStarlight`) and `StarlightUnlockPopup` on the music select screen.
- Which songs have STARLIGHT lives in the server track table (`Data_Track`), so it cannot be determined from a dump alone.

## Solar / Lunar

| Style | `EPlayStyle` | Lanes |
| --- | --- | --- |
| SOLAR | `STANDARD` (0) | 7 (LT, LL, L, GATE, R, RR, RT) |
| LUNAR | `LIGHT` (1) | 5 (LL, L, GATE, R, RR) |

`solarLevels` and `lunarLevels` on track data are each an array of difficulty numbers.

## Judgments

`EJudge`: 0 BLUESTAR, 1 WHITESTAR, 2 YELLOWSTAR, 3 REDSTAR (miss). Default judgment windows are 36 / 85 / 136 / 187 ms.

## Custom Songs

`난이도: a, b, c, d` (or `level: a, b, c, d`) in `info.txt` becomes the COMET~QUASAR numbers for both Solar and Lunar. Array length follows the template song (Starting Point).
