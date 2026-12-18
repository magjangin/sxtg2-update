[한국어](../../docs/04-game-reference/SKINS.md) · [English](../../docs-en/04-game-reference/SKINS.md) · [日本語](SKINS.md) · [简体中文](../../docs-zh-CN/04-game-reference/SKINS.md)

> このドキュメントは韓国語版の翻訳です。

# ギアスキンとノーツスキン

`sharedassets0.assets` の `GearPackage` / `NotePackage` とオプション定義 (`GearSkin`, `NoteSkin`) を直接読み取りました (`tools/datadump/skin_packages.py`)。

## 個数

- **ギア 22 種**、**ノーツ 11 種**。両者は互いに紐づかない別個のオプションです。
- ノーツパッケージには 11 種 × (青 `{skin}`, 赤 `{skin}_red`, ゲート `{skin}_gate`) + 基本エフェクター 3 個 (`default_barline`, `default_startline`, `default_gatealarm`) = 36 個のプレハブがあります。

## ペア

| 区分 | スキン |
| --- | --- |
| ギア・ノーツ同名（8 ペア） | default, fkns, gothic, pianist, stellar, voyager, reincarnationOfKalpa, cosmicSymphony |
| WACCA | ギア 4 個 `WaccaLily`, `WaccaLilyR`, `WaccaReverse`, `WaccaS` ↔ ノーツ `wacca` 1 個 |
| ギアのみ（10 個） | defaultna, Arch, Cat, Equalizer, HeartBeat, Oriental, Relic, Rose, StarBeat, Steampunk |
| ノーツのみ（2 個） | voyagerorigin, snowflake |

- ギアのみのスキンはフレーム形状とアニメーション (`SteampunkAnimator_New`, `EqualizerAnimatior` など) だけが変わるデザインです。
- HeartBeat、StarBeat、Relic は旧バージョンのギア名 (`RG_Gear_Heartbeat`, `RG_Gear_Starbeat`, `RG_Gear_Relic`) が残っているため、昔のギアを移植したものとみられます。

## DLC 表示

オプション定義の `_dlcHashs`:

| スキン | DLC |
| --- | --- |
| ギア `WaccaLily`, `WaccaLilyR`, `WaccaReverse`, `WaccaS` / ノーツ `wacca` | `DLC_Wacca` (WACCA Collaboration Pack) |
| ギア・ノーツ `reincarnationOfKalpa`, `cosmicSymphony` | `DLC_Kalpa` (KALPA Collaboration Pack) |

残りは表示がないため常に表示されます。MOD はアンロック確認を常に通過させるため、DLC スキンも購入前から表示されます。

## `button01` はノーツスキンではない

`button01_*` はスプライトのみでノーツプレハブはありません。すべてギア両側の**キーボタン画像**として使われます。

| 使用ギア | 場所 |
| --- | --- |
| default, defaultna, gothic, stellar, pianist, voyager | `Gear Side Object/…/KeyAnimation {レーン}/Button Released`·`Button Pressed`, `Gear Gate Mask Object/KeyAnimation GATE` |

色別（青/赤/ゲート）、状態別（active, deactive, input）、装飾（nov_bg, star_glow, gate_deco）に分かれます。確認スクリプト: `tools/datadump/sprite_users.py`。

## MOD のノーツスキン機能

- `CustomNotes\*.png` で自作したノーツ ([NOTE_EFFECTS_AND_SKINS.md](../02-systems/NOTE_EFFECTS_AND_SKINS.md))
- `RandomNoteSkin=1`: ノーツごとに上記 11 種からランダム
