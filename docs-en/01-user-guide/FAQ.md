[한국어](../../docs/01-user-guide/FAQ.md) · [English](FAQ.md) · [日本語](../../docs-ja/01-user-guide/FAQ.md) · [简体中文](../../docs-zh-CN/01-user-guide/FAQ.md)

> This is a translation of the Korean document.

# Frequently Asked Questions

A collection of questions that actually came up (2026-10-30). Detailed evidence is linked in each answer.

## Play

### I turned on All Perfect, and the lane light stays lit on unpressed long notes
Fixed (PR #1).

- **Cause:** Originally, the game does not turn on lane lights on miss (REDSTAR) judgments. Because All Perfect turned misses into BLUESTAR, every tick of an unpressed long note body lit up with a BLUESTAR flash.
- **Now:** Ticks that were originally misses only count as BLUESTAR for score and combo, without lighting up the lane.

→ [PLAY_ASSIST.md](../02-systems/PLAY_ASSIST.md)

### Do official songs have 4 difficulties or 5?
**4 by default (COMET, NOVA, SUPERNOVA, QUASAR), and only certain songs have a 5th difficulty, STARLIGHT.**

- STARLIGHT is checked separately for Solar and Lunar.
- Unlocking is also separate.

→ [DIFFICULTIES.md](../04-game-reference/DIFFICULTIES.md)

### The daily attendance reward window pops up every day. Can I stop it from appearing?
With `SkipAttendancePopup=1` (default) in `config.txt`, it will not pop up automatically.

- That day's reward (ARKK) remains unclaimed.
- On days you want to claim it, change it to `0` and restart the game.

→ [OFFLINE_AND_UNLOCK.md](../02-systems/OFFLINE_AND_UNLOCK.md)

## Skins and DLC

### I bought a DLC, but no new skins appeared in Standby
It is not a mod bug.

- **DLCs that include skins:** **Only two DLCs—WACCA and KALPA—include gear/note skins.** The remaining DLCs only contain songs or themes.
- **Already-visible skins:** Because the mod always passes unlock checks, these skins were **already in the list before you bought them.** So buying them does not add new slots.
- **Additional downloads:** All DLC content is already included in the base installation files, so nothing extra is downloaded.

The skins in the KALPA pack are gears `Reincarnation of Kalpa`, `Cosmic Symphony` and notes `Reincarnation of Kalpa`, `Cosmic Symphony`. In list order, they are notes #9 and #10, and gears #11 and #12.

→ [DLC.md](../04-game-reference/DLC.md), [SKINS.md](../04-game-reference/SKINS.md)

### There are many gear skins, yet fewer matching note skins
Correct. There are **22 gears and 11 notes**, and the two are separate options not tied to each other.

| Category | Skins |
| --- | --- |
| Gear & note pairs (8 pairs) | default, fkns, gothic, pianist, stellar, voyager, Reincarnation of Kalpa, Cosmic Symphony |
| WACCA | 4 gears ↔ 1 note |
| Gear only | defaultna, Arch, Cat, Equalizer, HeartBeat, Oriental, Relic, Rose, StarBeat, Steampunk |
| Note only | voyagerorigin, snowflake |

→ [SKINS.md](../04-game-reference/SKINS.md)

### I heard there's a hidden note skin called `button01`?
**There isn't.** That was incorrect information shared at one point.

- `button01_*` are not notes, but **key button graphics on both sides of the gear**.
- Gears that use them: default, defaultna, gothic, stellar, pianist, voyager.
- The note skin list (`NotePackage`) only has 11 types.
- So it is neither an Easter egg nor something missing from Standby.

→ [SKINS.md](../04-game-reference/SKINS.md)

## Result Screen

### On some songs, someone other than Shii appears on the result screen. Are those April Fools' or Halloween songs?
No. **Only two songs** change.

| Song ID | Result Screen |
| --- | --- |
| (All other songs) | **Shii** (`ShiiDefault`) |
| `zantetsuken` | **`Rath`** model + dedicated video/BGM + "Voyage Complete" text |
| `lustroustravelremix` | **`Christmas_2022`** model, video, and music (2022 Christmas) |

- **Condition:** You must **clear with over 700,000 points** in TRAVEL mode. If you fail or score 700,000 or less, Shii appears.
- **Other modes:** OUTER SPACE and LICENSE TEST always use the default Shii animation.
- **Custom songs:** Song IDs are not in the list, so Shii always appears.

→ [RESULT_ANIMATIONS.md](../04-game-reference/RESULT_ANIMATIONS.md)

## Mode Select Screen

### There are several modes—what is each one?
| Mode | What It Does |
| --- | --- |
| **TRAVEL MODE** | Standard play. Choose SOLAR (7 lanes) / LUNAR (5 lanes) and play one song at a time. The CUSTOM tab is also here |
| **OUTER SPACE** | Course mode. Play a fixed sequence of songs in a row (called OrbitalTravel in the WACCA theme) |
| **LICENSE TEST** | Dan/rank test. Pass a test course to receive a license |
| **ADVENTURE** | Story mode. Episodes, cutscenes, song battles, and rewards |
| **VOYAGE REPORT** | Statistics. Play counts, clear counts, records by difficulty, most played songs |
| **LESSON / TUTORIAL** | Tutorial. Only enterable in the **Default theme** |
| **UNITY QUEST** | Marked "Under Development" in all themes and cannot be entered |

Selecting an item marked "Under Development" only plays a sound effect and shows an "Under Development" message without entering.

**UNITY SESSION (F5)** on the left of the music select screen is a different feature from UNITY QUEST.

### Tutorial is locked
That happens because your current mode select theme is **2021 Xmas**. Tutorial is only unlocked in the Default theme.

The appearance (theme) of the mode select screen changes via equipped items, and there are 8 themes (Default, 2021 Xmas, Crossing Delta, Flower & Destiny, Touhou 01, Luminous & Darkness, WACCA, KALPA).

→ [MODE_SELECT.md](../04-game-reference/MODE_SELECT.md)

## Screen & Logs

### Jackets in the right-hand list on music select disappeared
They were accidentally removed during code cleanup and immediately restored (PR #4). They display normally now.

→ [MEDIA_SYSTEM.md](../02-systems/MEDIA_SYSTEM.md)

### Yellow lines appear in the console
- **Two caused by the mod:** The `AccessTools.GetTypesFromAssembly … LightProbesQueryDisposeJob` warning block was eliminated (PR #5).
- **One remaining line:** `[Il2CppInterop] Class::Init signatures have been exhausted` is emitted directly by MelonLoader itself. It cannot be removed by the mod and does not affect functionality.

→ [TROUBLESHOOTING.md](TROUBLESHOOTING.md)
