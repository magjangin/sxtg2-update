[한국어](../../docs/04-game-reference/DLC.md) · [English](DLC.md) · [日本語](../../docs-ja/04-game-reference/DLC.md) · [简体中文](../../docs-zh-CN/04-game-reference/DLC.md)

> This is a translation of the Korean document.

# DLC

Cross-checked the DLC list and store descriptions from the Steam Store API (`appdetails?appids=1802720`) against game data (2026-10-30).

| AppID | Name | Release Date | Included in Store Description |
| --- | --- | --- | --- |
| 1986060 | Flower & Destiny Pack | 2022-05-20 | Songs, Theme |
| 2148660 | Touhou Project Pack 01 | 2022-10-13 | Songs, Theme |
| 2197460 | Luminous & Darkness Pack | 2022-11-04 | Songs, Theme |
| 2447170 | POCOTONE Pack | 2023-07-03 | Songs |
| 2648850 | WACCA Collaboration Pack | 2023-11-26 | Songs, Theme, **Gear Skin, Note Skin**, Emotes |
| 2648860 | yomoha's Planet Pack | 2023-10-26 | Songs |
| 2712520 | Oshiribeat Pack | 2023-12-18 | Songs |
| 2766750 | Dystopia Pack | 2024-02-20 | Songs |
| 2909210 | UNITED NETWALK Pack | 2024-08-28 | Songs |
| 3913740 | KALPA Collaboration Pack | 2025-08-06 | Songs, Theme, **Gear Skin, Note Skin** |
| 4785690 | Berry Melody Collaboration Pack | 2026-08-24 | Songs |

- Themes = mode select screen themes ([MODE_SELECT.md](MODE_SELECT.md)): Flower & Destiny, Touhou01, Luminous & Darkness, Wacca, kalpa.
- The only DLCs that include skins are WACCA and KALPA ([SKINS.md](SKINS.md)).

## How DLC Is Handled In-Game

- All 11 AppIDs are present in `sharedassets0.assets` (`DLCHashMap`). The current build knows up through Berry Melody.
- DLC content is **all included in the single base depot (`1802721`).** There are no separate DLC-only depots, so purchasing DLC does not download extra files.
- Check path: `ItemUnlockChecker.IsUnlocked(hash)` → if the hash contains `DLC`, look up AppID in `DLCHashMap` → `SteamApps.IsDlcInstalled(appID)`.
- The mod always passes this check, so the screen looks identical before and after purchase.

## How to Inspect

```bash
python -I tools/datadump/dlc_ids.py "{game}/Sixtar Gate STARTRAIL_Data"
curl -s "https://store.steampowered.com/api/appdetails?appids=1802720&filters=basic"
```
