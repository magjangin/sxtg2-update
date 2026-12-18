[한국어](../../docs/02-systems/CUSTOM_TRACKS.md) · [English](CUSTOM_TRACKS.md) · [日本語](../../docs-ja/02-systems/CUSTOM_TRACKS.md) · [简体中文](../../docs-zh-CN/02-systems/CUSTOM_TRACKS.md)

> This is a translation of the Korean document.

# Custom Songs and the CUSTOM Tab

Code: `Core.cs`, `Managers/CustomTrackManager.cs`, `Features/CustomMusicSelect.cs`

## Why a Separate Tab

Initially, custom songs were mixed into `AllTrackSelector.GetList`. That mixed them with official songs in ALL TRACKS, making them hard to find.
So the mod adds a separate **CUSTOM** tab to the category bar and returns the custom song list only when that tab is selected. Official categories remain untouched.

## Adding the Tab

| Hook | Kind | What It Does |
| --- | --- | --- |
| `CategorySelectController.LoadData` (RVA `0x605740`) | Postfix | Appends `"CUSTOM"` to static list `Categories` |
| `RhythmGameUtils.GetSelectableCategoty` (RVA `0x6B72C0`) | Postfix | Appends `"CUSTOM"` to the end of the returned array |

The tab label is automatically displayed in uppercase by the game's `CategorySelectViewer.GetCategoryDisplayName`.

## Building the List

`TrackSelectController.GetTracks(string category)` (RVA `0x617CF0`) Prefix:

```text
category == "CUSTOM" ?
  ├─ No  → run original (return true)
  └─ Yes → if not cached:
            1. Pick template from GetAllTracks(): "Starting Point" (TrackData) → first TrackData → first song (warn on fallback)
            2. CustomTrackManager.CreateCustomTrackList(template)
                 Per album: new TrackLoader.TrackData { TrackID, DisplayName, Composer, Category="CUSTOM",
                   DisplayBPM, solarLevels/lunarLevels (= info.txt difficulties), BGAOffset, VisibilityID, UnlockID,
                   UpdateData, ArtistInfos copied from template }
            3. MediaOverrideManager.PreloadAll (background jacket decoding)
          → set __result = cache, return false
```

- Why use a template: `TrackData` has many fields expected by UI screens. Creating a blank object causes NREs on several screens.
- Difficulty array length follows the template (usually 4). If `info.txt` has fewer difficulties, template values fill the gap; if still missing, `"10"`.
- Because the same list is reused, switching between tabs has no cost. On entering the `CUSTOM` tab, `RefreshIfChanged()` compares a folded hash of file lists, sizes, and modified times in `hwa\` root and immediate song folders (from enumeration attributes, no per-file stat) and rescans only when changed (checked at most once per second). Before 2026-11-20, only folder modified times were checked, so in-place saves of `info.txt` were missed.
- **Incremental rescan (v2.3.4):** Songs whose per-folder fingerprint (file names, sizes, modified times) matches the previous scan reuse their album without re-reading `info.txt` or BMS. Since v2.3.5, the overall fingerprint is computed in the same single directory traversal (previously 2 enumerations at boot, 3 on rescan).
- **Detecting `hwa\` deletion (v2.10.2):** If the `hwa\` folder is deleted or moved while the game is running, the fingerprint becomes `0` (same as an empty scan), emptying the list on the next CUSTOM tab entry. Previously, fingerprint exceptions were treated as "unchanged", leaving deleted songs behind.
- **Diagnostic logging (v2.11.46):** For each newly read song, missing notes, missing audio, or unsupported formats (`HwaScan.FindProblem`) are logged as one `확인 필요:` warning line, and folders skipped due to missing charts are listed by name. Unchanged reused songs are not re-reported.
- **Nested folders (v2.11.44):** If an immediate subfolder has no chart, the scanner checks one level deeper (`HwaStamp.InnerSongDirs`). Both scanning and change detection share the same function, so editing inner songs triggers a rescan. `__MACOSX` is skipped.
- **Locked files (v2.11.42):** If an editor or antivirus holds an exclusive lock on a chart or song info at scan time, it retries twice at 20 ms and 40 ms intervals; if still locked, it shows the previously read value (or default if first time). Such songs are excluded from the reuse cache and re-read on the next CUSTOM tab entry (up to 5 consecutive times).
- **Jacket replacement (v2.3.4):** Jacket cache key = song ID + jacket file size & modified time (`JacketStamp`). Replacing an image even with the same filename reloads it upon re-entering (rescanning) the CUSTOM tab.

## Returning to the Same Position from Result → Music Select

Problem: `SelectTrack` (RVA `0x619510`) saves the song ID into `"LastSelectedTrack"`, and `LoadData` (RVA `0x618500`) looks up that ID in the **official song list (`AllTracks`)**. Custom IDs were not found, returning the cursor to the first song.

Solution (`CustomMusicSelect.cs`):
- `SelectTrack` Postfix / `GotoPlayScene` Prefix: remember the last custom song ID (cleared when an official song is selected)
- `LoadData` Postfix: find the `ITrack` with the matching ID in the CUSTOM list and assign `SelectedTrack`

Restarting the game clears the memory and starts from the first song as usual.

## Multilingual Song Info & Metadata

`Loaders/TrackInfoParser.cs` (song info text), `Loaders/BmsParser.cs` (BMS headers), and `Loaders/TextDecoder.cs` (encoding) read title, artist, and difficulties. Issues found in the 2026-11-09 audit were fixed the same day ([AUDIT_2026-11-09.md](../03-development/AUDIT_2026-11-09.md) Chapter 1, 49 offline tests passing).

**Title/Artist precedence:** Value read from song info text → BMS `#TITLE`/`#ARTIST` → folder name (artist falls back to `Custom Artist`). BMS values are used **only when no value could be read from the text**, because most sxtg2 charts carry the template value `#TITLE test` (2026-11-08 PR #14).

**Song info text** (`{chart name}.txt` → `trackinfo.txt` → `info.txt` → first `.txt`):
- One `key: value` per line. Delimiter is whichever of half-width `:` or full-width `：` appears first (colons inside the value remain intact).
- Keys are lowercased before matching. If the same field appears multiple times, the **first value** is used.
  - Title: `곡 제목`, `곡제목`, `title`, `曲名`, `歌名`, `标题`, `標題`, `タイトル` (substring match); `제목`, `曲目` (exact match)
  - Artist: `아티스트`, `artist`, `composer`, `艺术家`, `藝術家`, `曲师`, `曲師`, `작곡`, `作曲`, `作者`, `アーティスト` (substring match)
  - Difficulty: `난이도`, `difficulty`, `level`, `难度`, `難度`, `等级`, `等級`, `難易度`, `レベル` (substring match)
- Ignored keys: subtitle / charter (contains `sub`, `副`, `부제`, `谱`, `譜`, `chart`, `채보`), lyrics / arrangement / video / art credits (contains `作词`, `作詞`, `작사`, `lyric`, `编曲`, `編曲`, `편곡`, `arrange`, `bga`, `illust`, `イラスト`, `jacket` — except if `作曲`/`composer`/`작곡` is also present, e.g., `作词/作曲`, it is read as artist). The bug where `BGA作者` matched `作者` as artist was fixed in v2.3.5.
- Difficulty delimiters: `,` `，` `、` `/` `／` `;` `；` space, tab, full-width space. Full-width digits like `１０` are also read. Text attached to numbers is ignored (`9+`, `Lv.9`, `Comet 3 / Nova 6`). Unreadable slots (`-`, `0`, negative, `없음`) **keep their slot** and use the template song's value (v2.11.41). In v2.3.5~v2.11.40, dropping such values shifted QUASAR 12 into the SUPERNOVA slot in `3, 6, 9+, 12`.

**Encoding (`TextDecoder`):** Uses BOM (UTF-32/UTF-8/UTF-16) if present, otherwise strict UTF-8. If not UTF-8, tries candidates in order and picks the first that decodes without error.
- "System ANSI" is the Windows system locale matching Notepad's ANSI (Control Panel "Language for non-Unicode programs", `GetACP`). Until v2.7.2, .NET UI language code page was used, so on a PC with English UI and Korean system locale, CP949 files decoded as GBK first and turned into Chinese characters (fixed in v2.7.3). If system locale is not CJK, falls back to UI language; if neither is CJK, it is omitted from candidates.
- Song info: System ANSI (Korean Windows = CP949, Chinese = GBK; only when CJK double-byte code page) → GBK (936) → Big5 (950) → Shift-JIS (932) → CP949.
- BMS: Shift-JIS (932, BMS convention) → System ANSI → CP949 → GBK. If replacement characters (U+FFFD) still remain in `#TITLE`/`#ARTIST`, that value is discarded and the folder name is used.
- Half-width Katakana deferral (v2.6.3): If a candidate yields only half-width Katakana (`ｱ`~`ﾟ`) with zero full-width Kana or CJK ideographs, it may be CP949 Hangul (e.g., `봄날` → `ｺｽｳｯ`) misdecoded as Shift-JIS, so it is deferred. If a later candidate produces ≥ ⅔ Hangul, that is used; otherwise the deferred result is used. Since v2.11.40, even if Shift-JIS output contains kanji, it is similarly deferred if the raw bytes have zero bytes in `0x81~0x9F` (cases like `사랑했지만` → `ｻ邯鉎ﾟﾁｸ` slipping through with rare kanji; re-testing 28 Korean song titles dropped garbled results from 5 to 0).
- Limitation: CJK double-byte encodings overlap in byte ranges, so "decodes without error" alone cannot distinguish them. On a Korean PC, a GBK file decodes as CP949 into gibberish Hangul. Save files received from others as UTF-8.
- Because the game only supports Korean, Japanese, and English, Simplified-Chinese-only characters may render as □ (unverified live).

**`NormalizeMetadataText` (applied to title, artist, and folder names):**
- Full-width space `　` → half-width space, collapse consecutive spaces to one, trim leading/trailing spaces. Hangul, CJK ideographs, and Kana are untouched.
- Remove spaces inside contractions: `you'  re` → `you're`, `don ' t` → `don't`, `it ' s` → `it's`, `I ’ m` → `I'm`, `rock '  n '  roll`/`Rock ‘n’ Roll` → `rock 'n' roll`, `3 o ' clock` → `3 o'clock`, `D ' Arc` → `D'Arc`.
- Quote characters `'` `’` `‘` `` ` `` `＇` `′` are normalized to `'` only when matched by these patterns (quotes outside the pattern remain untouched).
- Preserved untouched (false-positive prevention, tested): `Guns N' Roses` (no space before quote → not treated as prefix), `Mister 'T'`, `the 'S' Club`, `M 'Hello'` (quoted text), `Livin' On A Prayer`, `L'Arc~en~Ciel`.

## Identifying Custom Songs

In `SixtarGlobal.GotoPlayScene` Prefix, a song is custom if either holds:
- `track.Category` is `"CUSTOM"` (case-insensitive, v2.3.3~)
- `track.TrackID` starts with `CUSTOM_` (case-insensitive). Determined solely by `HwaScan.IsCustomTrackId`, while song ID generation (`HwaScan.TrackIdFor`), cursor restoration (`CustomMusicSelect`), and audio name parsing (`AudioMath.TryParseAudioName`) all share the same prefix constant `HwaScan.TrackIdPrefix` (v2.10.5).
- The empty-hwa-folder test song (`Starting Point (Custom 1-Note)`) has ID `CUSTOM_1NOTE_DEFAULT`, so it is recognized by the prefix rule above (display name is not checked).

When matched, `Core.IsCustomTrackActive = true` and `CustomTrackManager.CurrentSelectedAlbum` = that album.
Because `GotoPlayScene` Prefix calls `ModConfig.ReloadIfChanged()` right before `CustomMarathon.OnPlayStarting`, changes to `CustomMarathon` in `config.txt` apply immediately from the next song.
Both are cleared in `GotoMusicSelect` Postfix (kept when advancing to the next song in marathon).
