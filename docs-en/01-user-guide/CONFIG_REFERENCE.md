[한국어](../../docs/01-user-guide/CONFIG_REFERENCE.md) · [English](CONFIG_REFERENCE.md) · [日本語](../../docs-ja/01-user-guide/CONFIG_REFERENCE.md) · [简体中文](../../docs-zh-CN/01-user-guide/CONFIG_REFERENCE.md)

> This is a translation of the Korean document.

# Configuration File (`SaveCustomKey\config.txt`)

- Uses the same `key=value` format as sxtg2. Lines starting with `#` or `//` are comments.
- You can append an inline `#` or `//` note after a space following the value (`Hidden=30 # for practice`, v2.6.6). A `#` at the very start of the value is read as a color (`#26BFD9D9`). Previously, the note was read as part of the value and fell back to the default. Challenge options that reset to 0 on startup still preserve their comments.
- Changes apply **from the next song** after saving (re-read by checking the file's modified time and size when entering the play scene). No need to restart the game.
  - `SkipAttendancePopup` is read when entering the mode select screen.
- On/off values: `1/0`, `true/false`, `on/off`, `yes/no`, `켜짐/꺼짐`, `사용/미사용`, `활성화/비활성화`, etc.
- If you edit and save the file while the game is running, it is reloaded on the next play entry. Even if reading fails because the file is locked at the exact moment of saving, it retries on the next check (before 2026-11-20, that change was ignored until the next save).
- Key names are case-insensitive. Keys not in the template (e.g., typos) are ignored, and on reload a warning is written to `Latest.log` such as `[Config] 알 수 없는 설정 키 'AutoPaly' — 무시됨 ('AutoPlay'의 오타?)` (v2.11.63; without a suggestion if no similar key exists). Previously, it silently used the default without warning.
- The file format version is `ConfigVersion` (currently 7). If you place an older version file, it preserves your values, rewrites using the new template, and saves the original file as `config.txt.bak`.

## [Play]

| Key | Default | Description |
| --- | --- | --- |
| `AutoPlay` | 0 | Enables the game's built-in auto judgment (`IsAutoJudge`) |
| `AllPerfect` | 0 | Turns all judgment ticks into BLUESTAR. Ticks that were originally misses do not light up the lane |
| `BlockSave` | 1 | Blocks local record saving. Always blocked while playing custom songs / AutoPlay / AllPerfect / MaxScore override regardless of this value |
| `MaxScore` | 1000000 | Full score baseline. Scales scores by this ratio (capped at 1 billion; values ≤ 0 or invalid fall back to `1000000`) |
| `ScoreInvertCountdown` | 1 | When the game option "Score Inversion" is on: `1` = subtracts earned points to end at 0, `0` = original game behavior (subtracts only missed points) |

## [Judgment Bar]

| Key | Default | Description |
| --- | --- | --- |
| `EnableJudgmentBar` | 1 | Show judgment bar |
| `JudgmentBarVertical` | 1 | `1` = vertical, `0` = horizontal |
| `JudgmentBarShape` | 0 | `0` rectangle, `1` pill, `2` diamond |
| `JudgmentBarRangeShape` | -1 | Inner judgment range box shape. `-1` = match judgment bar shape |
| `JudgmentBarSide` | Center | `Left` / `Right` / `Center` (default is Left for vertical, Center for horizontal). Other values warn and fall back to `Center` (v2.6.6) |

The newest judgment is brighter and longer for 0.12 s, then returns to its grade color (v2.15.0). Its position never moves.

## [Key Viewer]

| Key | Default | Description |
| --- | --- | --- |
| `EnableKeyViewer` | 1 | Show key viewer |
| `KeyViewerPressedColor` | `#26BFD9D9` | Color when normal keys are pressed |
| `KeyViewerNormalColor` | `#141414A6` | Color when not pressed |
| `KeyViewerGatePressedColor` | `#FF4081E6` | Color when GATE key is pressed |

A key lights up at once when pressed. On release it dims at once, then the rest of the glow fades over 0.12 s (v2.15.0).

Color formats: `#RRGGBB`, `#RRGGBBAA`, `R,G,B,A` (0~1 or 0~255), or color names (Korean: 시안, 마젠타, 노랑, 빨강, 파랑, 초록, 흰색, 검정, 주황, 보라, 분홍, 하늘, 민트 / English color names).

## [Note Speed Chaos]

| Key | Default | Description |
| --- | --- | --- |
| `NoteSpeedChaos` | 0 | Give each note a different fall speed (does not affect judgment) |
| `NoteSpeedChaosMin` | 0.6 | Minimum multiplier |
| `NoteSpeedChaosMax` | 1.8 | Maximum multiplier |
| `NoteSpeedChaosPerLane` | 1 | `1` = differs per lane (preserves order within the same lane), `0` = differs per note |

## [Custom Note Skins]

| Key | Default | Description |
| --- | --- | --- |
| `CustomNotes` | 1 | Replace note appearance using `CustomNotes\*.png` |
| `RandomNoteSkin` | 0 | Random in-game note skin per note. When on, CustomNotes is not used |

## [Hidden] / [Fade In·Out]

Judgment line = 0%, top edge where notes spawn = 100%. **Every time the game starts, `Hidden`, `FadeIn`, and `FadeOut` reset to 0** (positions and lengths are preserved).

| Key | Default | Description |
| --- | --- | --- |
| `Hidden` | 0 | Percentage (%) to cover from the judgment line side, `0` = off |
| `LaneCoverSoftness` | 24 | Edge blur width (pixels) |
| `FadeIn` | 0 | Descending notes gradually fade in |
| `FadeInStart` / `FadeInLength` | 100 / 20 | Position where fade-in begins / its length |
| `FadeOut` | 0 | Notes gradually fade out near the judgment line |
| `FadeOutStart` / `FadeOutLength` | 20 / 20 | Position where fade-out begins / its length |

## [Custom Song Marathon]

| Key | Default | Description |
| --- | --- | --- |
| `CustomMarathon` | 0 | Starting one custom song chains unplayed custom songs in random order each time you press Enter on the result screen. `Esc` = stop |
| `CustomMarathonAutoNext` | 0 | Seconds before auto-advancing to the next song on the result screen (`0` = Enter only) |

## [Screen]

| Key | Default | Description |
| --- | --- | --- |
| `SkipAttendancePopup` | 1 | Do not auto-open the attendance reward popup on the mode select screen. The reward remains unclaimed |

## [Diagnostics]

| Key | Default | Description |
| --- | --- | --- |
| `DebugLog` | 0 | Also log frequent events such as song select, jackets, audio, and pause (`[Pause]`) |
| `SmokeTest` | 0 | Unattended check. Set to 1 and start the game: the muted game auto-plays one custom song through to the result screen and logs `[SmokeTest] PASS`/`FAIL`. No record is saved. Set it back to 0 afterwards (read only at game start) |

## sxtg2 Keys Not Handled by This Mod

These are already built into the game or removed. Even if present in the file, they are ignored.

| sxtg2 Key | What to Use Instead |
| --- | --- |
| `NoteSway` | Game option "Note Shake" (`NoteShake`, [EVENTS.md](../04-game-reference/EVENTS.md)) |
| `Sudden` | Game option "Ceiling Down" |
| `LaneCoverDebug` | None |
