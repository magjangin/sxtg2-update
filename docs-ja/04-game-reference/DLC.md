[한국어](../../docs/04-game-reference/DLC.md) · [English](../../docs-en/04-game-reference/DLC.md) · [日本語](DLC.md) · [简体中文](../../docs-zh-CN/04-game-reference/DLC.md)

> このドキュメントは韓国語版の翻訳です。

# DLC

Steam ストア API (`appdetails?appids=1802720`) の DLC 一覧とストア説明をゲームデータと照合しました (2026-10-30)。

| AppID | 名称 | リリース | ストア説明にある内容 |
| --- | --- | --- | --- |
| 1986060 | Flower & Destiny Pack | 2022-05-20 | 楽曲、テーマ |
| 2148660 | Touhou Project Pack 01 | 2022-10-13 | 楽曲、テーマ |
| 2197460 | Luminous & Darkness Pack | 2022-11-04 | 楽曲、テーマ |
| 2447170 | POCOTONE Pack | 2023-07-03 | 楽曲 |
| 2648850 | WACCA Collaboration Pack | 2023-11-26 | 楽曲、テーマ、**ギアスキン、ノーツスキン**、エモティコン |
| 2648860 | yomoha's Planet Pack | 2023-10-26 | 楽曲 |
| 2712520 | Oshiribeat Pack | 2023-12-18 | 楽曲 |
| 2766750 | Dystopia Pack | 2024-02-20 | 楽曲 |
| 2909210 | UNITED NETWALK Pack | 2024-08-28 | 楽曲 |
| 3913740 | KALPA Collaboration Pack | 2025-08-06 | 楽曲、テーマ、**ギアスキン、ノーツスキン** |
| 4785690 | Berry Melody Collaboration Pack | 2026-08-24 | 楽曲 |

- テーマ = モード選択画面テーマ ([MODE_SELECT.md](MODE_SELECT.md)): Flower & Destiny、Touhou01、Luminous & Darkness、Wacca、kalpa。
- スキンが付属する DLC は WACCA と KALPA のみです ([SKINS.md](SKINS.md))。

## ゲーム内の DLC 処理

- 11 個の AppID はすべて `sharedassets0.assets` (`DLCHashMap`) に存在します。現在のビルドは Berry Melody まで認識しています。
- DLC の内容は**基本デポ (1802721) 1 つにすべて含まれています。** DLC 専用デポがないため、購入しても別途ダウンロードされるファイルはありません。
- 確認経路: `ItemUnlockChecker.IsUnlocked(hash)` → ハッシュに `DLC` が含まれれば `DLCHashMap` から AppID → `SteamApps.IsDlcInstalled(appID)`。
- MOD はこの確認を常に通過させるため、購入前後で画面が変わることはありません。

## 確認方法

```bash
python -I tools/datadump/dlc_ids.py "{ゲーム}/Sixtar Gate STARTRAIL_Data"
curl -s "https://store.steampowered.com/api/appdetails?appids=1802720&filters=basic"
```
