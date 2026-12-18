[한국어](../../docs/04-game-reference/SKINS.md) · [English](SKINS.md) · [日本語](../../docs-ja/04-game-reference/SKINS.md) · [简体中文](../../docs-zh-CN/04-game-reference/SKINS.md)

> This is a translation of the Korean document.

# Gear Skins and Note Skins

Read directly from `GearPackage` / `NotePackage` and option definitions (`GearSkin`, `NoteSkin`) in `sharedassets0.assets` (`tools/datadump/skin_packages.py`).

## Counts

- **22 gears**, **11 notes**. The two are separate options not tied to each other.
- The note package contains 11 types × (blue `{skin}`, red `{skin}_red`, gate `{skin}_gate`) + 3 default effectors (`default_barline`, `default_startline`, `default_gatealarm`) = 36 prefabs.

## Pairings

| Category | Skins |
| --- | --- |
| Same name for gear & note (8 pairs) | default, fkns, gothic, pianist, stellar, voyager, reincarnationOfKalpa, cosmicSymphony |
| WACCA | 4 gears `WaccaLily`, `WaccaLilyR`, `WaccaReverse`, `WaccaS` ↔ 1 note `wacca` |
| Gear-only (10) | defaultna, Arch, Cat, Equalizer, HeartBeat, Oriental, Relic, Rose, StarBeat, Steampunk |
| Note-only (2) | voyagerorigin, snowflake |

- Gear-only skins only change frame shapes and animations (`SteampunkAnimator_New`, `EqualizerAnimatior`, etc.).
- HeartBeat, StarBeat, and Relic appear to be ported from older gears, as legacy gear names (`RG_Gear_Heartbeat`, `RG_Gear_Starbeat`, `RG_Gear_Relic`) remain.

## DLC Markers

`_dlcHashs` in option definitions:

| Skin | DLC |
| --- | --- |
| Gear `WaccaLily`, `WaccaLilyR`, `WaccaReverse`, `WaccaS` / Note `wacca` | `DLC_Wacca` (WACCA Collaboration Pack) |
| Gear & Note `reincarnationOfKalpa`, `cosmicSymphony` | `DLC_Kalpa` (KALPA Collaboration Pack) |

The rest have no marker and are always visible. Because the mod always passes unlock checks, DLC skins are visible even before purchase.

## `button01` Is Not a Note Skin

`button01_*` only has sprites and no note prefabs. All of them are used as **key button graphics** on both sides of the gear.

| Gears Using It | Location |
| --- | --- |
| default, defaultna, gothic, stellar, pianist, voyager | `Gear Side Object/…/KeyAnimation {lane}/Button Released`·`Button Pressed`, `Gear Gate Mask Object/KeyAnimation GATE` |

Categorized by color (blue/red/gate), state (active, deactive, input), and decoration (nov_bg, star_glow, gate_deco). Inspection script: `tools/datadump/sprite_users.py`.

## Mod Note Skin Features

- Hand-drawn notes via `CustomNotes\*.png` ([NOTE_EFFECTS_AND_SKINS.md](../02-systems/NOTE_EFFECTS_AND_SKINS.md))
- `RandomNoteSkin=1`: random choice among the 11 types above per note
