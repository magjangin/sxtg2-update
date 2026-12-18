[한국어](../../docs/00-overview/PROJECT_OVERVIEW.md) · [English](PROJECT_OVERVIEW.md) · [日本語](../../docs-ja/00-overview/PROJECT_OVERVIEW.md) · [简体中文](../../docs-zh-CN/00-overview/PROJECT_OVERVIEW.md)

> This is a translation of the Korean document.

# Project Overview

## What This Mod Does

**SixtarGateMod** is a MelonLoader mod running on the current IL2CPP build of Sixtar Gate: STARTRAIL.
Its starting point is reimplementing what the Mono-era mod `sxtg2` did for IL2CPP.

It centers on three pillars:

1. **Custom song play**: Play BMS charts, audio, videos, and jackets from `{game}\hwa\` in a separate **CUSTOM** tab inside the game.
2. **Play assist**: Autoplay, All Perfect, score cap, judgment bar, key viewer, note speed chaos, hidden/fade, custom and random note skins, and marathon.
3. **Offline protection**: Prevent the game from closing due to server maintenance popups, block scores from being sent to the server, and block saving records earned with assist features enabled.

## Target Version

| Item | Value |
| --- | --- |
| Game | Sixtar Gate: STARTRAIL (Steam AppID `1802720`) |
| Steam Build | `26945073` (`Release 1 (1028)`, 2026-11-27. Previous: `26455233`, `26218612`) |
| Engine | Unity `2022.3.50f1`, IL2CPP x64, metadata v31 |
| Mod loader | MelonLoader 0.7.3 (.NET 6) |
| Mod version | 2.13.0 (`MelonInfo` in `mod/Core.cs`, `<Version>` in `mod/SixtarGateMod.csproj`) |

## Differences from sxtg2

| Item | sxtg2 (Mono) | SixtarGateMod (IL2CPP) |
| --- | --- | --- |
| Code access | Direct reference to game C# | Interop assemblies (`Il2Cpp*`) + native function analysis |
| Patching | Prefix / Postfix / Transpiler | Prefix / Postfix only (Transpiler not available) |
| Play scene | Legacy `ManagerPlay` | Renewed `Renewal_Play` (`StartrailPatternPlayer`) |
| Audio | Replace game BGM player | Direct playback via FMOD Core stream |
| Overlay | IMGUI (`OnGUI`) | uGUI Canvas (IMGUI is stripped from the build) |
| Charts | Direct injection of game note data | Pass BMS text to the game's `BMSConverter` |

## What Is Not in the Repository

Because this is a public repository, files extracted from the game are not uploaded: `il2cpp_dump/`, `cpp2il_out/`, `src_dummy/`, `slices/`, `logs/`.
Instructions for generating them locally are in [REVERSE_ENGINEERING.md](../03-development/REVERSE_ENGINEERING.md).
