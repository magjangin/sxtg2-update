[한국어](../../docs/02-systems/NOTE_EFFECTS_AND_SKINS.md) · [English](NOTE_EFFECTS_AND_SKINS.md) · [日本語](../../docs-ja/02-systems/NOTE_EFFECTS_AND_SKINS.md) · [简体中文](../../docs-zh-CN/02-systems/NOTE_EFFECTS_AND_SKINS.md)

> This is a translation of the Korean document.

# Note Effects and Note Skins

Code: `Features/NoteEffects.cs`, `CustomNoteSkin.cs`, `RandomNoteSkin.cs`

## Note Position Calculation (Original)

`StartrailPatternRenderer.PositioningNote` runs every frame for every note:

```text
head = (headWeight - weight) * _scrollSpeed * _noteDistanceInterval   → NoteObject.set_HeadPosition
tail = (tailWeight - weight) * _scrollSpeed * _noteDistanceInterval   → NoteObject.set_NoteLength
If headWeight <= weight + renderRange, spawn/show the note
```

Because `head` is the distance to the judgment line, multiplying `head` and `tail` by the same multiplier changes note speed while still hitting 0 at the exact judgment time.

## Speed Chaos

- Multiplies the values in `set_HeadPosition` and `set_NoteLength` Prefixes.
- Multiplier: per-lane (`PerLane=1`, no overtaking within the same lane) or per-note. Per-note tracks by tick pointer (`Marshal.ReadIntPtr` once to read the `_tickData` offset, v2.3.6) rather than note object due to pooling reuse. The "previous value" for consecutive head/length setter calls also compares by tick in per-note mode (v2.6.5; previously it used the object pointer, so in sparse note sections a recycled pool object inherited the previous note's speed).
- Expands `renderRange` by `1 / minMultiplier` so slow notes do not pop in abruptly.

## Hidden / Fade

- Converts `head` into a percentage of `renderRange` height (judgment line 0, spawn edge 100) and sets the note's `CanvasGroup.alpha`.
- Long notes fade with their head while falling. Once the head reaches the judgment line the game keeps it at 0 until the note ends, so from then on Fade In follows the head while Hidden / Fade Out follow the tail (v2.13.1).

## Why Hooks Are Attached Only When Used

Both setters are called every frame for every note on screen. Because of IL2CPP detour overhead and wrapper allocation,
in `StartrailPatternRenderer.Register` Postfix (once per play), only **the needed setters** (`set_HeadPosition` when any of speed chaos, hidden, or fade is on; `set_NoteLength` only when speed chaos is on, v2.4.5) are attached via `HarmonyInstance.Patch` after unpatching unneeded hooks first. `renderRange` expansion is applied only when both hooks are attached and restored on `EndPlay()` (v2.4.8).

2026-10-30 cleanup: lane multipliers are looked up once per note pointer, scroll multiplier once per frame (`NoteEffects.OnFrame`), and alpha is written only when its value changes.

## Custom Note Skins (`CustomNotes\*.png`)

| File | Applies To |
| --- | --- |
| `Blue.png` | LL / L / R / RR heads |
| `Red.png` | LT / RT heads |
| `Gate.png` | GATE head (falls back to Blue if missing) |
| `Hold.png`, `BlueHold.png`, `RedHold.png` | Long note body (`bodyImage`, `holdImage`) |
| `Tail.png`, `BlueTail.png`, `RedTail.png` | Long note tail (`tailImage`) |

PNGs are read in shared mode so files currently open in an image editor can still be read (v2.6.5).

Sample images are in [`docs/02-systems/note-skins/`](../../docs/02-systems/note-skins/). `blue.png`/`red.png` are default head images (rename to `Blue.png`/`Red.png` and place in `CustomNotes\`), while `눈송이` (Snowflake), `왓카` (WACCA), and `컬러풀` (Colorful) are complete skin examples (red/blue pairs).

- **Live hot-reload (v2.4.0~v2.4.8):** At boot, `.png` files (exact extension match) are decoded on a worker thread and a stamp (`HwaStamp.FoldFiles`) is snapshotted. Before each play in `PrepareForPlay()`, if the stamp changed or the folder was deleted, old `Sprite`/`Texture2D` objects are destroyed and reloaded immediately (the stamp is committed only upon successful load to guarantee retry after transient I/O errors).

Hook: `StartrailPatternRenderer.GetNoteObejct(LaneIndex, Transform)` Postfix. Because the note pool is per-lane (`Dictionary<LaneIndex, Queue<NoteObject>>`), the `lane` argument directly identifies the note's lane.
`NoteObject.SetTickData` shares code with 102 functions and must not be used.

## Random Note Skins

- `IngameUIRenderer.notePackage.noteObjects` holds all skin note prefabs as `{skin}` (blue), `{skin}_red`, `{skin}_gate` (11 types + 3 default effectors = 36 prefabs).
- The per-lane prefab is determined by `GetNoteReferance(lane)`. Head/body/hold/tail `Image` properties (`sprite`, `type`, `color`, `material`, `preserveAspect`) are copied from a random skin prefab with the matching suffix (`""`/`_red`/`_gate`).
- Shares the single `GetNoteObejct` Postfix (`CustomNoteSkin`'s spawn hook) with custom PNGs; when enabled, CustomNotes is skipped. Prefab Image values are read once per play when building the list (2026-11-14).
- Skin list, per-lane suffixes, and `ui.Pointer` check run only once per play (v2.4.5).

## Hook Exception Isolation (v2.7.5)

`StartrailPatternRenderer.Register` Postfix and `SetHeadPosition`/`SetNoteLength` Prefixes (per note, per frame) do not let exceptions escape into game methods and log `[NoteEffects] 노트 효과 훅 실패` only on the first failure. On failure, that note draws at the game's original position and length (only speed chaos and hidden are skipped).

## Features Already Built Into the Game

- **Note shake**: Game option `NoteShake` ([EVENTS.md](../04-game-reference/EVENTS.md))
- **Sudden**: Game option "Ceiling Down"
