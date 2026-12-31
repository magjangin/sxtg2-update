[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> This is a translation of the Korean README.

# SixtarGateMod — Custom songs & play assist mod for Sixtar Gate: STARTRAIL

A [MelonLoader](https://github.com/LavaGang/MelonLoader) mod for **Sixtar Gate: STARTRAIL** (Steam, Unity IL2CPP).
It ports the features of **sxtg2**, the mod from the Mono era, to the current IL2CPP build. You can play the BMS charts, audio, videos and jackets on your own computer directly in the game.

> This is an unofficial fan mod made by an individual and is not affiliated with Lyrebird Studio. This repository does not contain game files, dumps or decompiled code.

## Features

**Custom songs**
- A separate **CUSTOM** tab appears on the song select screen. Custom songs are not mixed into the official categories (ALL TRACKS, etc.).
- Songs in the `hwa\` folder are read automatically. You can use charts, audio (including previews), background videos (BGA) and jackets.
- sxtg2-format BMS (lane channels 16/11/12/13/14/15/18, including charts with 3-digit `#WAV001`) is automatically converted to the game's format.
- For BMS charts with `#RANDOM`/`#IF` or `#SWITCH` branches, only branch 1 is read (branch n for `#SETRANDOM n`/`#SETSWITCH n`), so the chart is the same every time.
- Song length follows whichever is longer: the last note or the audio. Play continues until the music ends, even after the notes are over.
- Custom jackets also appear on the loading, pause and result screens.
- **Marathon**: when you start one custom song, the remaining custom songs follow in random order.

**Play assist** (`SaveCustomKey\config.txt`)
- Autoplay, All Perfect, changing the score cap (MaxScore), score inversion countdown
- Real-time judgment bar (horizontal/vertical, selectable shape) and key viewer
- Note speed chaos, hidden, fade in/out
- Custom note skins (PNG), random note skins (a random in-game skin for each note)

**Record protection**
- When you play a custom song or turn on autoplay, All Perfect or a score cap change, local record saving (including Adventure) is always blocked (`BlockSave`).
- Scores are not sent to the leaderboard server. The game does not shut down because of the server maintenance popup, and in a Steam offline environment, Steam Cloud saves are also redirected locally to `UserData\SixtarGateMod.OfflineSave\`.

## Requirements

| Item | Version |
| --- | --- |
| Game | Sixtar Gate: STARTRAIL (Steam AppID `1802720`, verified on Build ID `26218612`, `26455233`, `26945073`, `27780741`) |
| Mod loader | MelonLoader **0.7.5** or 0.7.3 (.NET 6) |
| For building | .NET SDK 8.0 or later (the mod itself targets `net6.0`; unit tests and tools target `net8.0`) |

When the game updates, function addresses and structures change, so the mod may stop working.

## Installation

1. Install MelonLoader 0.7.5 in the game folder and run the game once. `MelonLoader\Il2CppAssemblies` is created.
2. Put `SixtarGateMod.dll` in `{game folder}\Mods\`. How to build it yourself is described below.
3. When you run the game, the following folders and files are created automatically.
   - `{game folder}\hwa\` — custom song folder
   - `{game folder}\SaveCustomKey\config.txt` — configuration file
   - `{game folder}\CustomNotes\` — custom note skin folder

> While the game is running, `Mods\SixtarGateMod.dll` is locked and cannot be overwritten. Close the game before replacing it.

## Adding custom songs

Create one folder under `hwa\` for each song. The folder name becomes the song ID.

```
{game folder}\hwa\
└── 하얀 그리움\
    ├── chart.bms         ← chart (.bms / .bme / .bml, the first file in the folder)
    ├── info.txt          ← song info (optional)
    ├── music.ogg         ← in-game audio (.ogg / .mp3 / .wav)
    ├── demo.ogg          ← song select preview (optional; music is used if missing)
    ├── video.mp4         ← background video (bg.mp4 also works, optional)
    └── thumbnail.png     ← jacket (thumb / jacket .png .jpg also work, optional)
```

If a file name differs from the expected names, the first file of the same type in the folder is used.

Example `info.txt` (or `trackinfo.txt`, `{chart name}.txt`):

```
곡 제목: 하얀 그리움
아티스트: 누군가
난이도: 3, 6, 9, 12
```

English keys such as `title` / `artist` / `level` also work. Difficulties are in the order COMET, NOVA, SUPERNOVA, QUASAR.

## Configuration (`SaveCustomKey\config.txt`)

When you save the file, the changes apply **from the next song**. There is no need to restart the game. On/off values accept `1/0`, `true/false`, `켜짐/꺼짐` (Korean for on/off) and `on/off`. Each entry has a description inside the file.

| Key | Default | Description |
| --- | --- | --- |
| `AutoPlay` | 0 | Autoplay |
| `AllPerfect` | 0 | Makes every judgment BLUESTAR |
| `BlockSave` | 1 | Blocks local record saving (always blocked when an assist feature is on) |
| `MaxScore` | 1000000 | Maximum score value |
| `ScoreInvertCountdown` | 1 | When the game's "score inversion" is on, the score decreases by the points earned and ends at 0 |
| `EnableJudgmentBar` | 1 | Judgment bar (`JudgmentBarVertical`, `JudgmentBarShape`, `JudgmentBarSide` …) |
| `EnableKeyViewer` | 1 | Key viewer (`KeyViewerPressedColor`, etc., `#RRGGBB` or a color name) |
| `CustomNotes` / `RandomNoteSkin` | 1 / 0 | Custom note skins / random note skins |
| `NoteSpeedChaos` | 0 | A different fall speed for each note (`…Min`, `…Max`, `…PerLane`) |
| `Hidden`, `FadeIn`, `FadeOut` | 0 | Lane covers. Reset to 0 every time the game starts |
| `CustomMarathon` | 0 | Custom song marathon (advances automatically after `CustomMarathonAutoNext` seconds) |
| `SkipAttendancePopup` | 1 | Does not automatically open the attendance reward window on the mode select screen (the reward stays unclaimed) |
| `DebugLog` | 0 | Detailed logging |

Note shake and sudden are already in the game's options ("Note Shake Settings", "Ceiling Down"), so the mod does not handle them.

## Custom note skins (`CustomNotes\`)

| File | Applies to |
| --- | --- |
| `Blue.png` | LL / L / R / RR note heads |
| `Red.png` | LT / RT note heads |
| `Gate.png` | GATE note heads (Blue if missing) |
| `Hold.png`, `BlueHold.png`, `RedHold.png` | Long note bodies |
| `Tail.png`, `BlueTail.png`, `RedTail.png` | Long note ends |

## Building it yourself

`mod\SixtarGateMod.csproj` references the MelonLoader and Interop DLLs under `$(GameDir)` (default: `H:\steam\steamapps\common\Sixtar Gate STARTRAIL`). If your game path is different, set the `SIXTAR_GAME_DIR` environment variable or override `<GameDir>` in `mod\Directory.Build.props.user`.

```powershell
dotnet build mod\SixtarGateMod.csproj
```

If the `$(GameDir)\Mods` folder exists, `SixtarGateMod.dll` is copied there automatically after the build (use `-p:SkipDeploy=true` to skip this).

Pure-module unit tests (no game DLLs required):

```powershell
dotnet test tests\SixtarGateMod.Tests\SixtarGateMod.Tests.csproj
```

Logs are written to `{game folder}\MelonLoader\Latest.log`. If you see `[Harmony] 패치 N개 모두 적용 완료` ("all N patches applied") at startup, everything is working.

## Project structure

```
mod/
├── Core.cs                 Entry point, CUSTOM tab, entering play, chart injection, song end, preview
├── Features/               Play assist, offline workaround, unlocks, jacket/BGA, judgment bar, key viewer, pause detection, overlay, note effects, skins, marathon
├── Managers/               Custom song scan, audio (FMOD Core streams), jacket/video, config file, update resilience
├── Loaders/                BMS length/BPM reading, sxtg2 → game BMS conversion, PNG decoder, song info
└── Models/
tests/SixtarGateMod.Tests/  Pure-module xUnit unit tests (CI integrated)
AGENTS.md                   Technical handover document (hook list, design rationale, failed attempts)
docs/                       Documentation by topic (start from docs/README.md)
tools/datadump/             UnityPy scripts for inspecting game data
tools/version_diff/         Change checks after a game update (check_update.ps1, icf_check.py, dis.py, xrefs.py)
tools/bodycheck/            net6 compile check of the mod itself without game DLLs (CI integrated)
tools/playtest/             In-game auto check: plays a test song and compares note timings (`run.py`)
tools/sigcheck/             Offline comparison of patch arguments ↔ new interop signatures + IL tokens (`CheckTokens`)
tools/lambdascan/           Offline test of lambda machine code comparison
tools/release.ps1           Version check, build, tests, sigcheck, DLL preparation, GitHub release publishing
```

If you have questions, check the [FAQ](docs-en/01-user-guide/FAQ.md) first. More detailed documentation is in [docs-en/](docs-en/README.md). It is split by topic: the full list of config keys, how each feature works, the hook table, IL2CPP pitfalls, and information about the game itself (mode select, result screen sequences, skins, DLC). The original technical handover document is [AGENTS.md](AGENTS.md) (in Korean).

## Notes

- The mod does not modify game files and only works while the game is running. Deleting `Mods\SixtarGateMod.dll` restores the original game.
- Scores achieved with assist features are blocked from being saved or sent to the server. Do not change this behavior to post them to the leaderboard.
- Copyright of the audio, videos and images in custom songs belongs to their respective rights holders. Only use files you have the rights to.
