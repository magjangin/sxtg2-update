[한국어](../../docs/04-game-reference/EVENTS.md) · [English](EVENTS.md) · [日本語](../../docs-ja/04-game-reference/EVENTS.md) · [简体中文](../../docs-zh-CN/04-game-reference/EVENTS.md)

> This is a translation of the Korean document.

# Event Remnants and Built-in Options

## April Fools'

Only the following April Fools' remnants remain in this build. Checked string literals, `dump.cs`, the Addressables catalog, and general data files.

| Remnant | Details |
| --- | --- |
| Steam achievements | `APRIL_FOOLS_START`, `APRIL_FOOLS_COMPLETE`. Awarded in `TitleManager.Start` and `PlayManager.<Start>d__10` when the date is 4/1 |
| Note shake option | `NoteShake` (below) |
| Profile icon | `aprilfools2022_icon` |

- There is no code hiding options by date (verified all call sites of `DateTime.get_Month`).
- Spoofing the date to 4/1 only unlocks achievements. That goes to Steam servers, so don't do it.
- The songs whose result screens change are not April Fools' songs, but `zantetsuken` and `lustroustravelremix` (2022 Christmas) ([RESULT_ANIMATIONS.md](RESULT_ANIMATIONS.md)).

### 2023 April Fools' "Lami's Rebellion" (EA 0.2.039)

At the time, the mode select screen switched to a doodle style, and clicking Lami entered the event song `It's RAMIx`.
The current build no longer has that doodle theme (only 8 mode select scenes). The song itself remains (`itsramix_assets_all_*.bundle`, bank `itsramix.bytes`, SOLAR 04/07/11/14, LUNAR 03/06/11/14, preview).

## Note Shake (`NoteShake`)

Built-in game option. The mod directs users to use this rather than porting `sxtg2`'s `NoteSway`.

```text
NoteObject.GetPosX / set_HeadPosition (RVA 0x67EC40 / 0x67F470)
  If option "NoteShake" is not "Disable":
  x offset = sin(head / 1000 * freq) * amp * sign
  Once initially per note: freq = Random(2.22, 6.66), amp = Random(20, 44), sign = ±1
  Because head is the distance to the judgment line, it converges to 0 at the judgment line
```

- Option definition (`sharedassets0.assets`): `NoteShake`, OnOff, 0 = Enable / 1 = Disable, pre-song option thumbnail `StandbyThumb_NoteShake`
- Save location: `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\options` (`NoteShake=1` is off)

## Seasonal Themes

Mode select themes (2021 Xmas, etc.) are equipped items. They do not change automatically by date ([MODE_SELECT.md](MODE_SELECT.md)).

## Attendance Rewards

An attendance calendar that resets at 00:00 (KST/JST) on the 1st of each month and awards ARKK. The mod can only disable the automatic popup ([OFFLINE_AND_UNLOCK.md](../02-systems/OFFLINE_AND_UNLOCK.md)).
