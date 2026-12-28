[한국어](../../docs/02-systems/BMS_CONVERSION.md) · [English](BMS_CONVERSION.md) · [日本語](../../docs-ja/02-systems/BMS_CONVERSION.md) · [简体中文](../../docs-zh-CN/02-systems/BMS_CONVERSION.md)

> This is a translation of the Korean document.

# BMS Conversion

Code: `Loaders/SxtgBmsConverter.cs`, `Loaders/GameBmsNormalizer.cs`, `Loaders/BmsParser.cs`, `CustomTrackManager.LoadChartText`

Custom charts are passed as BMS text to the game's `SixtarGate.BMSConverter.Parse` (RVA `0x7EDB00`). Because the game's converter expects the game's own channel layout, sxtg2-format charts are converted first.

## Game `BMSConverter` Channel Table

Based on `BMSConverter.GetLaneIndex` (RVA `0x7ED300`, decimal channels):

| Lane (`LaneIndex`) | Normal | Long |
| --- | --- | --- |
| LL | 11 | 51 |
| L | 12 | 52 |
| R | 18 | 58 |
| RR | 19 | 59 |
| Gate | 14 | 54 |
| LT | 13 | 53 |
| RT | 15 | 55 |
| GateAlarm (OPEN) | — | 56 → Lane 99 |

- Values `00`, `0A`, and `04` are ignored; all other values are treated as "markers".
- Long notes pair two consecutive markers on the same 5x channel as start/end (paired via a per-channel buffer).
- Channels not in the table (e.g., 16) throw `KeyNotFoundException`.

## sxtg2 Chart Representation

sxtg2 uses **channels for lanes and values for note types** (`RhythmGame.LaneIndexOld` order).

| sxtg2 Channel | Lane | → Game Normal Channel |
| --- | --- | --- |
| 16 | LL | 11 |
| 11 | L | 12 |
| 12 | R | 18 |
| 13 | RR | 19 |
| 14 | LT | 13 |
| 15 | RT | 15 |
| 18 | GATE | 14 |

| sxtg2 Value | Meaning | → Game |
| --- | --- | --- |
| 01 | Normal note | Same lane normal channel |
| 02 / 03 | Long start / end | Normal channel + 40 (5x) |
| 04 / 05 | OPEN start / end | 56 |

## Auto-Detection (`IsSxtgFormat`)

- If channels 19 or 50~59 **have values**, treat as game format → use as-is. However, if channel 16 also has values and all lane values are `01`~`05`, treat those as accidental lines in an sxtg2 chart and strip only those lines (`IsNativeChart`, v2.11.48). Because channel 16 does not exist in the game format, no valid game-format chart has both.
- Otherwise, if channel 16 exists or channels 11~18 have values 02/03/04/05, treat as **sxtg2 format** → convert (since v2.3.5, OPEN start `04` is also included in detection).

## Conversion (`Convert`)

1. Read note lines (`#mmmcc:data`) and append `(position, resolution)` to each `(measure, target channel)` group per marker (full-width Unicode digits ignored; empty data lines `#00116:` stripped during conversion, v2.4.6/v2.4.9).
2. Align each group's resolution to the least common multiple and rewrite as one line (`01` as marker, max resolution cap `MaxResolution = 3072` & `Lcm` overflow cap, v2.4.0/v2.4.3).
3. Leave non-note lines (`#BPM`, `#WAV`, etc.) unchanged.

## Cleanup for the Game (`GameBmsNormalizer`, v2.11.47)

Charts are inspected one more time right before being passed to the game. If the game's converter throws an exception, the mod replaces the entire song with a 1-note chart—even a single BGM line used to wipe out all notes. Below are the game's rules verified in machine code (build `26945073`, `Parse` `0x7EDB00`, `CreateMarkers` `0x7ED030`, `GetPropertyValue` `0x7ED520`):

| Game Rule | Charts That Fail | What the Mod Does |
| --- | --- | --- |
| Looks up every numeric channel value except `03`/`08` (excluding `00`/`0A`/`04`) in the lane table; throws `KeyNotFoundException` if missing | BGM `01` (when value isn't `0A`), BGA `04`/`06`/`07`, 2P `21`~ | Removes lines on those channels |
| Does not understand measure length (channel `02`). Reads `0.75` as two values `"0."` and `"75"` and throws | All time-signature-change charts | Moves notes and BPM changes to their real positions in 4/4 measures |
| Reads **only the first line** per `(measure, channel)` | Split-line charts | Merges them into one line |
| Stacks BPM changes in file order (no chronological sort). Throws on undefined `#BPMxx` (case-sensitive) | Mixed `03` and `08` in the same measure | Unifies to chronological channel `08` and fresh `#BPMxx` |
| Base BPM is the second token split by a single space from the first line **starting with** `#BPM` | `#BPM01` or empty `#BPM` before real `#BPM`, tabs, double spaces, lowercase, or missing | Writes `#BPM value` at the very top (150 if missing) |
| Pairs long notes in line appearance order | Out-of-order measures in file | Sorts by measure order |
| Matches raw lines with `^#(\d{3})(\d{2}):(.*)` without trimming (`ParseList` `0x7ED6B0`). Spaces also become 2-char "values", indented lines are ignored, full-width digits matching `\d` throw on integer parse | 2+ trailing spaces/comments after values, spaces after colon, indentation, full-width measure numbers | Rewrites keeping only the value portion (v2.11.51). A single trailing space is ignored by the game too, so it is left alone |
| Computes length between BPM changes as a 32-bit int (`prev subdivisions × curr subdivisions × 4 × measure delta`); overflows silently to wrong values | Two high-subdivision BPM changes far apart (57 measures at 3072 subdivisions) | Caps subdivision count of BPM change lines so it never overflows (v2.11.51) |

- If nothing triggers any rule, the string is returned untouched. Already working charts do not change by a single character. The chart file on disk is never modified.
- When modified, `Latest.log` records `게임이 읽을 수 있게 고쳐 씀(원본 파일은 그대로): …` and the reason.
- Subdivision count is the smallest value fitting all notes exactly, capped at 3072 (error ≤ 0.33 ms at 120 BPM).
- Notes whose real position exceeds measure 999 due to large channel `02` multipliers are dropped and their count is logged.

## 3-Digit Charts (`NormalizeValueWidth`)

Charts with 3-character `#WAV` keys (`#WAV001`) also use 3-character data values (`001` normal, `002`/`003` long, `010` BGM; `#WAVCMD` is not mistaken for a 3-digit header, v2.4.6).
sxtg2 reads them by stripping the leading `0` (ignored if not starting with `0`; 2-digit BPM lines whose data length is not a multiple of 3 are preserved as-is, v2.4.9). The mod also converts them to 2-character values and `#WAVxx` before conversion so the converter and game see the same notes (`BmsParser` also safely parses 2-digit BPM lines in 3-digit charts at 2-char width).

## Caching

`LoadChartText` returns the cached result when `(path, modified time, file size)` match, because a single play entry calls it from both `GotoPlayScene b__12` and `MikazukiConverter.Parse`.

## Song Length & BPM (`BmsParser`)

Reads only values needed for the song list:
- Base BPM: first `#BPM value` (150 if missing, `Infinity`, or ≤ 0).
- Last note end time: tick-based `time = position × 240 / bpm` accumulated per segment (guarded with `Math.Max(0.1f, curBpm)`, measure index `Math.Clamp`, and `float.IsFinite` against zero/tiny BPMs and sparse measures). Reflects BPM changes (channel `03` hex BPM, channel `08` + `#BPMxx`) and time signature changes (channel `02` measure length multiplier, v2.3.0~); long notes use the end marker time (computed once for the last valid note per lane).
- Target channels: sxtg2 lanes (16/11/12/13/14/15/18, values 01~05; OPEN is values `04`/`05` on lanes `11..18`, standard BGA channels `04`/`05` ignored, v2.4.9). Since v2.3.5, native game channels (`19`, `51`~`59`) and general WAV keys (e.g., `1A`) on channels 11~18 are also counted as notes. Ignored values `0A`/`04` and channel 16 (absent from game format) are excluded (v2.11.48), so song length matches the last note the game actually spawns (channel `02` multiplier has a `1000.0` cap guard).
- `#TITLE`/`#ARTIST` are only read when followed by a space or tab (prevents mistaking `#TITLE2` or `#ARTIST_EN`, v2.3.5).
- `album.Duration = last note end + 3 seconds`.

During the 2026-10-30 cleanup, results were verified to match the previous implementation across 15 real charts + 4 edge cases.

## BMS Commands the Game Does Not Read (verified v2.7.3)

- `#STOP` / channel `09`: The game's `BMSConverter` does not handle it (the `"#STOP"` literal `0x3884DF8` is only read by the editor message handler `MikazukiConnector.ParseMessage`). **The mod handles it instead (v2.14.0):** `GameBmsNormalizer` rewrites the chart with every later note and BPM change pushed back by the stop length (value/192 of a measure), and `BmsParser` adds the same time to the song length. Notes and BPM changes at the stop itself are not moved, so the stop is measured with the new BPM (same as sxtg2). Scrolling does not pause.
- `#RANDOM` / `#IF` / `#ENDIF`: Those literals do not exist in the binary. The game reads notes from all branches verbatim, so the mod hands the game a chart with only one branch left (v2.18.7, `Loaders/BmsControlFlow.cs`): branch n for `#SETRANDOM n`/`#SETSWITCH n`, otherwise branch 1. Song length uses the same branch.
