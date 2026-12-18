[한국어](../../docs/04-game-reference/SKINS.md) · [English](../../docs-en/04-game-reference/SKINS.md) · [日本語](../../docs-ja/04-game-reference/SKINS.md) · [简体中文](SKINS.md)

> 本文档为韩语原版的翻译。

# 轨道皮肤与音符皮肤

直接读取了 `sharedassets0.assets` 中的 `GearPackage` / `NotePackage` 以及选项定义 (`GearSkin`, `NoteSkin`) (`tools/datadump/skin_packages.py`)。

## 数量

- **轨道 22 种**、**音符 11 种**。两者是互不绑定的独立选项。
- 音符包中包含 11 种 × (蓝 `{skin}`, 红 `{skin}_red`, 门 `{skin}_gate`) + 基础效果器 3 个 (`default_barline`, `default_startline`, `default_gatealarm`) = 36 个预制体。

## 对应关系

| 分类 | 皮肤 |
| --- | --- |
| 轨道·音符同名（8 对） | default, fkns, gothic, pianist, stellar, voyager, reincarnationOfKalpa, cosmicSymphony |
| WACCA | 轨道 4 个 `WaccaLily`, `WaccaLilyR`, `WaccaReverse`, `WaccaS` ↔ 音符 `wacca` 1 个 |
| 仅轨道（10 个） | defaultna, Arch, Cat, Equalizer, HeartBeat, Oriental, Relic, Rose, StarBeat, Steampunk |
| 仅音符（2 个） | voyagerorigin, snowflake |

- 仅轨道的皮肤只有边框造型和动画 (`SteampunkAnimator_New`, `EqualizerAnimatior` 等) 发生变化。
- HeartBeat、StarBeat、Relic 保留了旧版轨道名称 (`RG_Gear_Heartbeat`, `RG_Gear_Starbeat`, `RG_Gear_Relic`)，推测是从早期轨道迁移过来的。

## DLC 标记

选项定义中的 `_dlcHashs`：

| 皮肤 | DLC |
| --- | --- |
| 轨道 `WaccaLily`, `WaccaLilyR`, `WaccaReverse`, `WaccaS` / 音符 `wacca` | `DLC_Wacca` (WACCA Collaboration Pack) |
| 轨道·音符 `reincarnationOfKalpa`, `cosmicSymphony` | `DLC_Kalpa` (KALPA Collaboration Pack) |

其余没有标记，因此始终可见。由于模组会让解锁检查始终通过，DLC 皮肤在购买前也会显示。

## `button01` 不是音符皮肤

`button01_*` 只有精灵图而没有音符预制体，全部用作轨道两侧的**按键按钮贴图**。

| 使用的轨道 | 位置 |
| --- | --- |
| default, defaultna, gothic, stellar, pianist, voyager | `Gear Side Object/…/KeyAnimation {轨道}/Button Released`·`Button Pressed`, `Gear Gate Mask Object/KeyAnimation GATE` |

按颜色（蓝/红/门）、状态（active, deactive, input）、装饰（nov_bg, star_glow, gate_deco）分类。检查脚本：`tools/datadump/sprite_users.py`。

## 模组的音符皮肤功能

- 通过 `CustomNotes\*.png` 自绘音符 ([NOTE_EFFECTS_AND_SKINS.md](../02-systems/NOTE_EFFECTS_AND_SKINS.md))
- `RandomNoteSkin=1`：每个音符从上述 11 种中随机抽取
