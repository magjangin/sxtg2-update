[한국어](../docs/README.md) · [English](README.md) · [日本語](../docs-ja/README.md) · [简体中文](../docs-zh-CN/README.md)

> This is a translation of the Korean document.

# SixtarGateMod Documentation

A collection of documentation for **SixtarGateMod**, a MelonLoader mod for Sixtar Gate: STARTRAIL (Unity IL2CPP).
The layout follows the structure of the Mono-era `sxtg2` mod documentation (`sxtg2 custom README`).

As of: 2026-12-17, Steam Build `26945073` (v2.13.0), mod source `mod/`.

## Start Here

| Document | Contents |
| --- | --- |
| [01-user-guide/FAQ.md](01-user-guide/FAQ.md) | **FAQ** (All Perfect light, difficulties, DLC skins, result-screen Shii, mod overview, etc.) |
| [CURRENT_STATUS.md](CURRENT_STATUS.md) | What currently works / in-game verification status / recent changes |
| [00-overview/PROJECT_OVERVIEW.md](00-overview/PROJECT_OVERVIEW.md) | At-a-glance overview of what this mod does |
| [01-user-guide/INSTALL_AND_LAYOUT.md](01-user-guide/INSTALL_AND_LAYOUT.md) | Installation and `hwa` folder layout |
| [01-user-guide/CONFIG_REFERENCE.md](01-user-guide/CONFIG_REFERENCE.md) | All `config.txt` keys |
| [04-game-reference/MODE_SELECT.md](04-game-reference/MODE_SELECT.md) | Description of the game's mode selection screen |
| [03-development/IL2CPP_PITFALLS.md](03-development/IL2CPP_PITFALLS.md) | Must-read list of pitfalls before editing code |

## Folder Structure

```text
docs-en/
├── README.md               ← This document (Korean original is ../docs/README.md)
├── CURRENT_STATUS.md
├── 00-overview/            # Overview, architecture, data flow, glossary
├── 01-user-guide/          # FAQ, install & folder layout, config keys, troubleshooting
├── 02-systems/             # How each feature works (hook targets, rationale)
├── 03-development/         # Code structure, build & deploy, IL2CPP pitfalls, RE methods, debugging
└── 04-game-reference/      # Game info itself (modes, result animations, skins, DLC, difficulties, events)
../docs/
├── handover/               # Detailed build, hook, rationale, dead-ends, and ops docs split from AGENTS.md (in Korean)
└── 90-archive/             # Early analysis notes (outdated, in Korean)
```

## Full Index

**00-overview**
- [PROJECT_OVERVIEW.md](00-overview/PROJECT_OVERVIEW.md): Goals, feature list, target game version
- [ARCHITECTURE.md](00-overview/ARCHITECTURE.md): Module layout and Harmony patching approach
- [DATA_FLOW.md](00-overview/DATA_FLOW.md): Flow diagram from song selection to result screen
- [GLOSSARY.md](00-overview/GLOSSARY.md): Glossary

**01-user-guide**
- [FAQ.md](01-user-guide/FAQ.md): Frequently Asked Questions
- [INSTALL_AND_LAYOUT.md](01-user-guide/INSTALL_AND_LAYOUT.md)
- [CONFIG_REFERENCE.md](01-user-guide/CONFIG_REFERENCE.md)
- [TROUBLESHOOTING.md](01-user-guide/TROUBLESHOOTING.md)

**02-systems**
- [CUSTOM_TRACKS.md](02-systems/CUSTOM_TRACKS.md): CUSTOM tab, track data cloning, song selection fixups
- [BMS_CONVERSION.md](02-systems/BMS_CONVERSION.md): sxtg2 BMS → game BMS, 3-digit charts
- [PLAY_PIPELINE.md](02-systems/PLAY_PIPELINE.md): Play scene entry, chart injection, song end timing
- [AUDIO_SYSTEM.md](02-systems/AUDIO_SYSTEM.md): FMOD Core streams, preview, volume
- [MEDIA_SYSTEM.md](02-systems/MEDIA_SYSTEM.md): Jackets, list thumbnails, BGA
- [PLAY_ASSIST.md](02-systems/PLAY_ASSIST.md): Auto, All Perfect, score, record blocking
- [PLAY_OVERLAY.md](02-systems/PLAY_OVERLAY.md): Judgment bar, key viewer, hide pause overlay
- [NOTE_EFFECTS_AND_SKINS.md](02-systems/NOTE_EFFECTS_AND_SKINS.md): Speed chaos, hidden/fade, note skins
- [OFFLINE_AND_UNLOCK.md](02-systems/OFFLINE_AND_UNLOCK.md): Server bypass, unlocking, attendance popup
- [HOOK_TABLE.md](02-systems/HOOK_TABLE.md): Full hook table (RVA, type, file)

**03-development**
- [CODE_STRUCTURE.md](03-development/CODE_STRUCTURE.md)
- [BUILD_AND_DEPLOY.md](03-development/BUILD_AND_DEPLOY.md)
- [IL2CPP_PITFALLS.md](03-development/IL2CPP_PITFALLS.md)
- [REVERSE_ENGINEERING.md](03-development/REVERSE_ENGINEERING.md)
- [DEBUGGING_GUIDE.md](03-development/DEBUGGING_GUIDE.md)
- [HANDOVER_NOTES.md](03-development/HANDOVER_NOTES.md): Archive of detailed technical investigation, offsets, and dead ends
- [PROGRESS.md](../PROGRESS.md) (in Korean): Early milestone work log (date-bound status; for current status see `CURRENT_STATUS.md`)
- [AUDIT_2026-11-09.md](03-development/AUDIT_2026-11-09.md): Audit notes — Chinese metadata constraints, remaining gaps in update resilience, doc correction list
- [REVIEW_2026-11-10.md](03-development/REVIEW_2026-11-10.md): Code review — runtime ICF check (`IcfScanner`), 7 bugs, bottlenecks, live verification results
- [REVIEW_2026-11-12.md](03-development/REVIEW_2026-11-12.md): Code review — enhanced lambda discovery (outer-type lambdas, register-tracking machine-code matching `NativeLambdaScan`, pre-validation), offline test `tools/lambdascan`, 3 live boots
- [REVIEW_2026-11-14.md](03-development/REVIEW_2026-11-14.md): Code review — boot bottleneck measurements, instruction-level lambda matching (`X64Decoder`, capstone verification), pre-including `FindMethodInType`, pre-JIT check (`PatchPreflight`), 2 live boots
- [REVIEW_2026-11-15.md](03-development/REVIEW_2026-11-15.md): Code review — boot main-thread cost (module enumeration, offloading `hwa` scan & note skin decoding to worker threads), accumulation when judgment bar is off, static call analysis for legacy hooks (`xrefs.py`, decision to keep)
- [REVIEW_2026-11-16.md](03-development/REVIEW_2026-11-16.md): Code review — update fingerprint comparison (metadata & UnityPlayer size), single-line boot check summary, `BuildFingerprint` offline test
- [REVIEW_2026-11-18.md](03-development/REVIEW_2026-11-18.md): Code review — detecting changes with identical file sizes (PE link timestamp, metadata version & header hash), auto-recording live verification (`verifiedPlay`) upon reaching result screen of a custom song
- [REVIEW_2026-11-19.md](03-development/REVIEW_2026-11-19.md): Code review — patch parameter vs. hook target signature verification (`PatchSignatureCheck`), handling new overloads, offline checker `tools/sigcheck`
- [REVIEW_2026-11-22.md](03-development/REVIEW_2026-11-22.md): Cleaning up 12 empty `catch` blocks, `PngDecoder` pixel limit, 71 tests (PNG, AtomicFile, source rules), v2.3.1
- [REVIEW_2026-11-23.md](03-development/REVIEW_2026-11-23.md): Fallback signature resolution for typed hook targets (`PickChangedSignature`), boot summary warning on fallback resolution, removing per-frame/per-note Unity null comparisons, 74 tests, v2.3.2 / follow-up: loader version fingerprint, case-insensitive CUSTOM comparison, 77 tests, v2.3.3
- [REVIEW_2026-11-24.md](03-development/REVIEW_2026-11-24.md): Incremental `hwa\` rescan, jacket replacement without restart, v2.3.4 / 2nd full-file deep audit (update resilience, bottlenecks, bugs, doc updates, 94 tests), v2.3.5
- [REVIEW_2026-11-25.md](03-development/REVIEW_2026-11-25.md): 3rd full-file audit — hiding CUSTOM tab on partial track patch failure, removing wrapper allocation in note position hook, removing volume calls during fade, 95 tests, v2.3.6 / Chapter 6 second check — judgment bar shape failure cache, removing duplicate jacket decode, narrowing random note skin setter, resilient donated song selection, v2.3.7
- [REVIEW_2026-11-26.md](03-development/REVIEW_2026-11-26.md): Maintainer audit — fixing `hwa` folder fingerprint mismatch and `MaxScore` overflow, metadata normalization fast-path, v2.3.8–v2.3.9
- [REVIEW_2026-11-27.md](03-development/REVIEW_2026-11-27.md): Deep optimization — removing judgment bar memory copy, BMS max resolution 3072 guard, CJK encoding caching, case-insensitive field injection, custom note hot reload, 111 tests, v2.4.0
- [REVIEW_2026-12-01.md](03-development/REVIEW_2026-12-01.md): 2026-12-01 full audit — patch infrastructure & static tools (v2.4.4), runtime hot paths & state machines (v2.4.5), loader/tool/doc consistency (v2.4.6)
- [REVIEW_2026-12-02.md](03-development/REVIEW_2026-12-02.md): 2026-12-02 5 consecutive audits & improvements (v2.4.7 – v2.5.1)
- [REVIEW_2026-12-05.md](03-development/REVIEW_2026-12-05.md): 2026-12-05 full audit & offline preservation (Steam Cloud/DLC), patch infra, tools, and tests (184) hardening (v2.6.0)
- [REVIEW_2026-12-06.md](03-development/REVIEW_2026-12-06.md): 2026-12-06 10 consecutive audits (v2.6.1 – v2.7.0) — chapter by chapter
- [REVIEW_2026-12-06_2.md](03-development/REVIEW_2026-12-06_2.md): 2026-12-06–07 2nd batch of 10 consecutive audits (v2.7.1 – v2.8.0) — Chapters 11–20, summary at end
- [REVIEW_2026-12-07.md](03-development/REVIEW_2026-12-07.md): 2026-12-07 3rd batch of 10 consecutive audits (v2.8.1 – v2.9.0) — Chapters 21–30, summary at end
- [REVIEW_2026-12-09.md](03-development/REVIEW_2026-12-09.md): 2026-12-09 4th batch of 10 consecutive audits (v2.9.1 – v2.10.0) — Chapters 31–40, summary at end
- [REVIEW_2026-12-10.md](03-development/REVIEW_2026-12-10.md): 2026-12-10 5th batch of 10 consecutive audits (v2.10.1 – v2.11.0) — Chapters 41–50, summary at end
- [REVIEW_2026-12-12.md](03-development/REVIEW_2026-12-12.md): 2026-12-12 15 consecutive audits (v2.11.35 – v2.11.49) and follow-up (v2.11.50, 100th v2.11.51) — Chapters 85–100, common procedure & candidate search method (rounds 51–84 are only in CHANGELOG)
- [REVIEW_2026-12-14.md](03-development/REVIEW_2026-12-14.md): 2026-12-14 15 consecutive audits (v2.11.52 – v2.11.66) — Chapters 101–115
- [REVIEW_2026-12-16.md](03-development/REVIEW_2026-12-16.md): 2026-12-16 20 consecutive audits (v2.12.0 – v2.12.19) — Chapters 116–135
- [REVIEW_2026-12-17.md](03-development/REVIEW_2026-12-17.md): 2026-12-17 5 full-course iterations (v2.12.19 → v2.12.20) — Chapters 136–140

**handover** (in Korean)
- [game-and-decompile.md](../docs/handover/game-and-decompile.md): Game build & verification history, UpdateGuard, dump & decompile paths
- [hooks-summary.md](../docs/handover/hooks-summary.md): Key hook targets, RVAs, per-module behavior summary
- [rationale.md](../docs/handover/rationale.md): Design intent and workaround strategies (Rationale)
- [dead-ends.md](../docs/handover/dead-ends.md): Failed attempts (Dead Ends)
- [build-release-ops.md](../docs/handover/build-release-ops.md): Build, CI, sigcheck, release, logs, save backup, and deployment rules

**04-game-reference**
- [MODE_SELECT.md](04-game-reference/MODE_SELECT.md): 7 modes and 8 themes
- [RESULT_ANIMATIONS.md](04-game-reference/RESULT_ANIMATIONS.md): Result-screen Shii animations and special songs
- [SKINS.md](04-game-reference/SKINS.md): Gear/note skin pairs
- [DLC.md](04-game-reference/DLC.md): Breakdown of 11 DLCs
- [DIFFICULTIES.md](04-game-reference/DIFFICULTIES.md): 5 difficulty levels and Starlight
- [EVENTS.md](04-game-reference/EVENTS.md): April Fools' remnants and built-in note shake

**90-archive** (in Korean)
- [hooks_initial_candidates.md](../docs/90-archive/hooks_initial_candidates.md): Early-project hook candidate notes

## Document Reliability

- The canonical technical handover document is [AGENTS.md](../AGENTS.md) (in Korean) at the repository root. This folder expands on that material by topic. If the two ever disagree, trust `AGENTS.md` and the code.
- Values read from game data (skins, modes, result animations) were verified by directly reading `sharedassets0.assets`, `level5~12`, and `contents_assets_all_*.bundle` with UnityPy. See [REVERSE_ENGINEERING.md](03-development/REVERSE_ENGINEERING.md) for how to read them.
- Features marked "unverified in-game" were only built and deployed, not yet observed directly in the running game.
