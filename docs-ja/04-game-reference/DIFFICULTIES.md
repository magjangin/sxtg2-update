[한국어](../../docs/04-game-reference/DIFFICULTIES.md) · [English](../../docs-en/04-game-reference/DIFFICULTIES.md) · [日本語](DIFFICULTIES.md) · [简体中文](../../docs-zh-CN/04-game-reference/DIFFICULTIES.md)

> このドキュメントは韓国語版の翻訳です。

# 難易度

## 5 段階

`SixtarGate.Play.ELevels`:

| 値 | 名称 |
| --- | --- |
| 0 | COMET |
| 1 | NOVA |
| 2 | SUPERNOVA |
| 3 | QUASAR |
| 4 | **STARLIGHT** |

- 旧バージョンの `ELevelsOld` は COMET~QUASAR の 4 つのみです。STARLIGHT は後から追加されました。
- **STARLIGHT は一部の楽曲にのみ存在します。** 楽曲データには `STARLIGHT_INDEX = 4`、`HasStarlight(プレイスタイル)`、`GetStarlightLevel(プレイスタイル)` があり、Solar と Lunar を別々に判定します。
- アンロックも個別に行います: 選曲画面の `StarlightUnlockController` (`UnlockedStarlight`)、`StarlightUnlockPopup`。
- どの楽曲に STARLIGHT があるかはサーバーの楽曲テーブル (`Data_Track`) にあるため、ダンプだけでは分かりません。

## Solar / Lunar

| スタイル | `EPlayStyle` | レーン |
| --- | --- | --- |
| SOLAR | `STANDARD` (0) | 7 (LT, LL, L, GATE, R, RR, RT) |
| LUNAR | `LIGHT` (1) | 5 (LL, L, GATE, R, RR) |

楽曲データの `solarLevels`、`lunarLevels` がそれぞれの難易度数値配列です。

## 判定

`EJudge`: 0 BLUESTAR、1 WHITESTAR、2 YELLOWSTAR、3 REDSTAR（ミス）。基本判定幅は 36 / 85 / 136 / 187 ms。

## カスタム楽曲

`info.txt` の `난이도: a, b, c, d`（または `level: a, b, c, d`）が COMET~QUASAR の数値となり、Solar・Lunar の両方に同じ値が入ります。配列長は雛形楽曲 (Starting Point) に従います。
