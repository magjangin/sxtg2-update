[한국어](../../docs/04-game-reference/DIFFICULTIES.md) · [English](../../docs-en/04-game-reference/DIFFICULTIES.md) · [日本語](../../docs-ja/04-game-reference/DIFFICULTIES.md) · [简体中文](DIFFICULTIES.md)

> 本文档为韩语原版的翻译。

# 难度

## 5 个等级

`SixtarGate.Play.ELevels`:

| 值 | 名称 |
| --- | --- |
| 0 | COMET |
| 1 | NOVA |
| 2 | SUPERNOVA |
| 3 | QUASAR |
| 4 | **STARLIGHT** |

- 旧版 `ELevelsOld` 只有 COMET~QUASAR 这 4 个等级。STARLIGHT 是后来新增的。
- **STARLIGHT 仅部分曲目拥有。** 曲目数据中有 `STARLIGHT_INDEX = 4`、`HasStarlight(游玩风格)`、`GetStarlightLevel(游玩风格)`，并分别判断 Solar 与 Lunar。
- 解锁也是单独进行的：选曲界面的 `StarlightUnlockController` (`UnlockedStarlight`)、`StarlightUnlockPopup`。
- 哪些曲目拥有 STARLIGHT 记录在服务器曲目表 (`Data_Track`) 中，因此仅靠转储无法得知。

## Solar / Lunar

| 风格 | `EPlayStyle` | 轨道 |
| --- | --- | --- |
| SOLAR | `STANDARD` (0) | 7 (LT, LL, L, GATE, R, RR, RT) |
| LUNAR | `LIGHT` (1) | 5 (LL, L, GATE, R, RR) |

曲目数据的 `solarLevels`、`lunarLevels` 分别为难度数值数组。

## 判定

`EJudge`：0 BLUESTAR、1 WHITESTAR、2 YELLOWSTAR、3 REDSTAR（Miss）。默认判定范围为 36 / 85 / 136 / 187 ms。

## 自制曲目

`info.txt` 中的 `난이도: a, b, c, d`（或 `level: a, b, c, d`）会作为 COMET~QUASAR 数值同时填入 Solar 和 Lunar 两侧。数组长度沿用模板曲目 (Starting Point)。
