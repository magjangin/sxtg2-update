[한국어](../../docs/04-game-reference/DLC.md) · [English](../../docs-en/04-game-reference/DLC.md) · [日本語](../../docs-ja/04-game-reference/DLC.md) · [简体中文](DLC.md)

> 本文档为韩语原版的翻译。

# DLC

将 Steam 商店 API (`appdetails?appids=1802720`) 的 DLC 列表、商店说明与游戏数据进行了核对 (2026-10-30)。

| AppID | 名称 | 发售日期 | 商店说明中包含的内容 |
| --- | --- | --- | --- |
| 1986060 | Flower & Destiny Pack | 2022-05-20 | 曲目、主题 |
| 2148660 | Touhou Project Pack 01 | 2022-10-13 | 曲目、主题 |
| 2197460 | Luminous & Darkness Pack | 2022-11-04 | 曲目、主题 |
| 2447170 | POCOTONE Pack | 2023-07-03 | 曲目 |
| 2648850 | WACCA Collaboration Pack | 2023-11-26 | 曲目、主题、**轨道皮肤、音符皮肤**、表情 |
| 2648860 | yomoha's Planet Pack | 2023-10-26 | 曲目 |
| 2712520 | Oshiribeat Pack | 2023-12-18 | 曲目 |
| 2766750 | Dystopia Pack | 2024-02-20 | 曲目 |
| 2909210 | UNITED NETWALK Pack | 2024-08-28 | 曲目 |
| 3913740 | KALPA Collaboration Pack | 2025-08-06 | 曲目、主题、**轨道皮肤、音符皮肤** |
| 4785690 | Berry Melody Collaboration Pack | 2026-08-24 | 曲目 |

- 主题 = 模式选择界面主题 ([MODE_SELECT.md](MODE_SELECT.md))：Flower & Destiny、Touhou01、Luminous & Darkness、Wacca、kalpa。
- 附带皮肤的 DLC 只有 WACCA 和 KALPA ([SKINS.md](SKINS.md))。

## 游戏内的 DLC 处理

- 11 个 AppID 全部存在于 `sharedassets0.assets` (`DLCHashMap`) 中。当前构建已包含至 Berry Melody。
- DLC 内容**全部包含在同一个基础 Depot (1802721) 中**。没有专门的 DLC Depot，因此购买后也不会额外下载文件。
- 检查路径：`ItemUnlockChecker.IsUnlocked(hash)` → 若哈希中含有 `DLC`，则从 `DLCHashMap` 查 AppID → `SteamApps.IsDlcInstalled(appID)`。
- 模组会让该检查始终通过，因此购买前后的界面表现没有差异。

## 检查方法

```bash
python -I tools/datadump/dlc_ids.py "{游戏}/Sixtar Gate STARTRAIL_Data"
curl -s "https://store.steampowered.com/api/appdetails?appids=1802720&filters=basic"
```
