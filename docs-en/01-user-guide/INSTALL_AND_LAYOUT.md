[한국어](../../docs/01-user-guide/INSTALL_AND_LAYOUT.md) · [English](INSTALL_AND_LAYOUT.md) · [日本語](../../docs-ja/01-user-guide/INSTALL_AND_LAYOUT.md) · [简体中文](../../docs-zh-CN/01-user-guide/INSTALL_AND_LAYOUT.md)

> This is a translation of the Korean document.

# Installation and Folder Layout

## Installation

1. Install **MelonLoader 0.7.3** into the game folder and launch the game once. `MelonLoader\Il2CppAssemblies` will be created.
2. Put `SixtarGateMod.dll` into `{game}\Mods\`.
3. When you launch the game, the following folders and files are created automatically:

```text
{game}\
├── Mods\SixtarGateMod.dll
├── hwa\                      Custom songs
├── SaveCustomKey\config.txt  Configuration (CONFIG_REFERENCE.md)
└── CustomNotes\              Custom note skin PNGs
```

While the game is running, the DLL is locked and cannot be replaced. Close the game before updating it.
To remove the mod, simply delete `Mods\SixtarGateMod.dll`. Game files are never modified.

## The `hwa` Folder

One folder per song. The song ID is `CUSTOM_` + folder name (uppercase, spaces replaced with `_`).

```text
hwa\
└── 하얀 그리움\
    ├── hwa2.bms          Chart (first file in order *.bms → *.bme → *.bml)
    ├── info.txt          Song info (optional)
    ├── music.ogg         In-game audio
    ├── demo.ogg          Music select preview (optional)
    ├── video.mp4         BGA (optional)
    └── thumbnail.png     Jacket (optional)
```

### File Selection Rules

| Purpose | Preferred Names | Fallback |
| --- | --- | --- |
| Chart | — | First `*.bms`, then `*.bme`, `*.bml` in the folder |
| Audio | `music.ogg` / `.mp3` / `.wav` | First audio file (in `.ogg`, `.mp3`, `.wav` order) |
| Preview | `demo.ogg` / `.mp3` / `.wav` | Same file as audio |
| Video | `bg.mp4`, `video.mp4` | First `.mp4` |
| Jacket | `thumbnail`, `thumb`, `jacket` (`.png` `.jpg` `.jpeg`) | First image |
| Song info | `{chart name}.txt`, `trackinfo.txt`, `info.txt` | First `.txt` |

If extracting created an extra nested folder like `hwa\song\song\`, or if you grouped songs under `hwa\pack\songs\`, that also works (v2.11.44). For folders without a chart, the scanner checks **one level** deeper; the song ID is built from the inner folder (containing the chart). It does not look inside folders that already contain a chart.

Files starting with `._` created when copying from macOS via USB are ignored (v2.11.43).

If you add or remove a song folder in `hwa\` and then switch from another tab back into the `CUSTOM` tab, changes are detected and rescanned automatically (`RefreshIfChanged`). Since 2026-11-20, the file sizes and modified times inside song folders are also checked, so editing and saving `info.txt` in place takes effect as well (checked at most once per second). Even if you replace a jacket image (including with the same filename), selecting that song after rescan loads the new image (v2.3.4). Rescans only re-read song folders that changed.

### `info.txt`

```text
곡 제목: 하얀 그리움
아티스트: 화영왕
난이도: 3, 6, 9, 12
```

- Keys only need to contain one of `곡 제목`/`제목`/`title`, `아티스트`/`작곡가`/`artist`, or `난이도`/`difficulty`/`level`. Chinese (`曲名`, `标题`, `艺术家`, `作曲`, `难度`, `等级`, etc.) and Japanese (`タイトル`, `アーティスト`, `難易度`) keys also work. See [CUSTOM_TRACKS.md](../02-systems/CUSTOM_TRACKS.md) for the full list.
- Either half-width `:` or full-width `：` works between key and value.
- Difficulties are in the order COMET, NOVA, SUPERNOVA, QUASAR. Separate with commas (`,` `，` `、`), `/`, or spaces; full-width digits are also read. Extra text such as `9+` or `Lv.9` is allowed. Write `-` or `0` for missing difficulties to preserve positions (e.g., `-, -, 9, 12`).
- If the same field appears twice, the first value is used. Keys such as `부제`/`副标题`/`subtitle`, `谱面作者`/`chart artist`, and `作词`/`작사` are ignored.
- **Saving as UTF-8 is recommended.** If not UTF-8, decoding tries this PC's "ANSI" (CP949 on Korean Windows) first, so files saved as ANSI in Notepad on this PC work, whereas files created on another locale's PC may turn into garbled text.
- If there is no song info file or no title, BMS `#TITLE` is used, and if that is also missing, the folder name is used.
- Lines starting with `#` or `//` are ignored.

### If the `hwa` folder has no songs

One test song, "Starting Point (Custom 1-Note)", appears in the CUSTOM tab. It is a single-note test chart.

## `CustomNotes` Folder

See the table in [NOTE_EFFECTS_AND_SKINS.md](../02-systems/NOTE_EFFECTS_AND_SKINS.md).
