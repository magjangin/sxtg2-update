[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md)

> This is a translation of the Korean document.

# SixtarGateMod Documentation

A collection of documentation for **SixtarGateMod**, a MelonLoader mod for Sixtar Gate: STARTRAIL (Unity IL2CPP).
The layout follows the structure of the Mono-era `sxtg2` mod documentation (`sxtg2 custom README`).

As of: 2026-12-17, Steam Build `26945073` (v2.13.0), mod source `mod/`.

## Start Here

| Document | Contents |
| --- | --- |
| [01-user-guide/FAQ.en.md](01-user-guide/FAQ.en.md) | **FAQ** (All Perfect light, difficulties, DLC skins, result-screen Shii, mod overview, etc.) |
| [CURRENT_STATUS.en.md](CURRENT_STATUS.en.md) | What currently works / in-game verification status / recent changes |
| [00-overview/PROJECT_OVERVIEW.en.md](00-overview/PROJECT_OVERVIEW.en.md) | At-a-glance overview of what this mod does |
| [01-user-guide/INSTALL_AND_LAYOUT.en.md](01-user-guide/INSTALL_AND_LAYOUT.en.md) | Installation and `hwa` folder layout |
| [01-user-guide/CONFIG_REFERENCE.en.md](01-user-guide/CONFIG_REFERENCE.en.md) | All `config.txt` keys |
| [04-game-reference/MODE_SELECT.en.md](04-game-reference/MODE_SELECT.en.md) | Description of the game's mode selection screen |
| [03-development/IL2CPP_PITFALLS.en.md](03-development/IL2CPP_PITFALLS.en.md) | Must-read list of pitfalls before editing code |

## Folder Structure

```text
docs/
├── README.md               ← Korean original (this doc's English translation is README.en.md)
├── CURRENT_STATUS.md
├── 00-overview/            # Overview, architecture, data flow, glossary
├── 01-user-guide/          # FAQ, install & folder layout, config keys, troubleshooting
├── 02-systems/             # How each feature works (hook targets, rationale)
├── 03-development/         # Code structure, build & deploy, IL2CPP pitfalls, RE methods, debugging
├── 04-game-reference/      # Game info itself (modes, result animations, skins, DLC, difficulties, events)
├── handover/               # Detailed build, hook, rationale, dead-ends, and ops docs split from AGENTS.md (in Korean)
└── 90-archive/             # Early analysis notes (outdated, in Korean)
```

## Full Index

**00-overview**
- [PROJECT_OVERVIEW.en.md](00-overview/PROJECT_OVERVIEW.en.md): Goals, feature list, target game version
- [ARCHITECTURE.en.md](00-overview/ARCHITECTURE.en.md): Module layout and Harmony patching approach
- [DATA_FLOW.en.md](00-overview/DATA_FLOW.en.md): Flow diagram from song selection to result screen
- [GLOSSARY.en.md](00-overview/GLOSSARY.en.md): Glossary

**01-user-guide**
- [FAQ.en.md](01-user-guide/FAQ.en.md): Frequently Asked Questions
- [INSTALL_AND_LAYOUT.en.md](01-user-guide/INSTALL_AND_LAYOUT.en.md)
- [CONFIG_REFERENCE.en.md](01-user-guide/CONFIG_REFERENCE.en.md)
- [TROUBLESHOOTING.en.md](01-user-guide/TROUBLESHOOTING.en.md)

**02-systems**
- [CUSTOM_TRACKS.en.md](02-systems/CUSTOM_TRACKS.en.md): CUSTOM tab, track data cloning, song selection fixups
- [BMS_CONVERSION.en.md](02-systems/BMS_CONVERSION.en.md): sxtg2 BMS → game BMS, 3-digit charts
- [PLAY_PIPELINE.en.md](02-systems/PLAY_PIPELINE.en.md): Play scene entry, chart injection, song end timing
- [AUDIO_SYSTEM.en.md](02-systems/AUDIO_SYSTEM.en.md): FMOD Core streams, preview, volume
- [MEDIA_SYSTEM.en.md](02-systems/MEDIA_SYSTEM.en.md): Jackets, list thumbnails, BGA
- [PLAY_ASSIST.en.md](02-systems/PLAY_ASSIST.en.md): Auto, All Perfect, score, record blocking
- [PLAY_OVERLAY.en.md](02-systems/PLAY_OVERLAY.en.md): Judgment bar, key viewer, hide pause overlay
- [NOTE_EFFECTS_AND_SKINS.en.md](02-systems/NOTE_EFFECTS_AND_SKINS.en.md): Speed chaos, hidden/fade, note skins
- [OFFLINE_AND_UNLOCK.en.md](02-systems/OFFLINE_AND_UNLOCK.en.md): Server bypass, unlocking, attendance popup
- [HOOK_TABLE.en.md](02-systems/HOOK_TABLE.en.md): Full hook table (RVA, type, file)

**03-development**
- [CODE_STRUCTURE.en.md](03-development/CODE_STRUCTURE.en.md)
- [BUILD_AND_DEPLOY.en.md](03-development/BUILD_AND_DEPLOY.en.md)
- [IL2CPP_PITFALLS.en.md](03-development/IL2CPP_PITFALLS.en.md)
- [REVERSE_ENGINEERING.en.md](03-development/REVERSE_ENGINEERING.en.md)
- [DEBUGGING_GUIDE.en.md](03-development/DEBUGGING_GUIDE.en.md)
- [HANDOVER_NOTES.en.md](03-development/HANDOVER_NOTES.en.md): Archive of detailed technical investigation, offsets, and dead ends
- [PROGRESS.md](../PROGRESS.md) (in Korean): Early milestone work log (date-bound status; for current status see `CURRENT_STATUS.en.md`)
- [AUDIT_2026-11-09.en.md](03-development/AUDIT_2026-11-09.en.md): Audit notes — Chinese metadata constraints, remaining gaps in update resilience, doc correction list
- [REVIEW_2026-11-10.en.md](03-development/REVIEW_2026-11-10.en.md): Code review — runtime ICF check (`IcfScanner`), 7 bugs, bottlenecks, live verification results
- [REVIEW_2026-11-12.en.md](03-development/REVIEW_2026-11-12.en.md): Code review — enhanced lambda discovery (outer-type lambdas, register-tracking machine-code matching `NativeLambdaScan`, pre-validation), offline test `tools/lambdascan`, 3 live boots
- [REVIEW_2026-11-14.en.md](03-development/REVIEW_2026-11-14.en.md): Code review — boot bottleneck measurements, instruction-level lambda matching (`X64Decoder`, capstone verification), pre-including `FindMethodInType`, pre-JIT check (`PatchPreflight`), 2 live boots
- [REVIEW_2026-11-15.en.md](03-development/REVIEW_2026-11-15.en.md): Code review — boot main-thread cost (module enumeration, offloading `hwa` scan & note skin decoding to worker threads), accumulation when judgment bar is off, static call analysis for legacy hooks (`xrefs.py`, decision to keep)
- [REVIEW_2026-11-16.en.md](03-development/REVIEW_2026-11-16.en.md): Code review — update fingerprint comparison (metadata & UnityPlayer size), single-line boot check summary, `BuildFingerprint` offline test
- [REVIEW_2026-11-18.en.md](03-development/REVIEW_2026-11-18.en.md): Code review — detecting changes with identical file sizes (PE link timestamp, metadata version & header hash), auto-recording live verification (`verifiedPlay`) upon reaching result screen of a custom song
- [REVIEW_2026-11-19.en.md](03-development/REVIEW_2026-11-19.en.md): Code review — patch parameter vs. hook target signature verification (`PatchSignatureCheck`), handling new overloads, offline checker `tools/sigcheck`
- [REVIEW_2026-11-22.en.md](03-development/REVIEW_2026-11-22.en.md): Cleaning up 12 empty `catch` blocks, `PngDecoder` pixel limit, 71 tests (PNG, AtomicFile, source rules), v2.3.1
- [REVIEW_2026-11-23.en.md](03-development/REVIEW_2026-11-23.en.md): Fallback signature resolution for typed hook targets (`PickChangedSignature`), boot summary warning on fallback resolution, removing per-frame/per-note Unity null comparisons, 74 tests, v2.3.2 / follow-up: loader version fingerprint, case-insensitive CUSTOM comparison, 77 tests, v2.3.3
- [REVIEW_2026-11-24.en.md](03-development/REVIEW_2026-11-24.en.md): Incremental `hwa\` rescan, jacket replacement without restart, v2.3.4 / 2nd full-file deep audit (update resilience, bottlenecks, bugs, doc updates, 94 tests), v2.3.5
- [REVIEW_2026-11-25.en.md](03-development/REVIEW_2026-11-25.en.md): 3rd full-file audit — hiding CUSTOM tab on partial track patch failure, removing wrapper allocation in note position hook, removing volume calls during fade, 95 tests, v2.3.6 / Chapter 6 second check — judgment bar shape failure cache, removing duplicate jacket decode, narrowing random note skin setter, resilient donated song selection, v2.3.7
- [REVIEW_2026-11-26.en.md](03-development/REVIEW_2026-11-26.en.md): Maintainer audit — fixing `hwa` folder fingerprint mismatch and `MaxScore` overflow, metadata normalization fast-path, v2.3.8–v2.3.9
- [REVIEW_2026-11-27.en.md](03-development/REVIEW_2026-11-27.en.md): Deep optimization — removing judgment bar memory copy, BMS max resolution 3072 guard, CJK encoding caching, case-insensitive field injection, custom note hot reload, 111 tests, v2.4.0
- [REVIEW_2026-12-01.en.md](03-development/REVIEW_2026-12-01.en.md): 2026-12-01 full audit — patch infrastructure & static tools (v2.4.4), runtime hot paths & state machines (v2.4.5), loader/tool/doc consistency (v2.4.6)
- [REVIEW_2026-12-02.en.md](03-development/REVIEW_2026-12-02.en.md): 2026-12-02 5 consecutive audits & improvements (v2.4.7 – v2.5.1)
- [REVIEW_2026-12-05.en.md](03-development/REVIEW_2026-12-05.en.md): 2026-12-05 full audit & offline preservation (Steam Cloud/DLC), patch infra, tools, and tests (184) hardening (v2.6.0)
- [REVIEW_2026-12-06.en.md](03-development/REVIEW_2026-12-06.en.md): 2026-12-06 10 consecutive audits (v2.6.1 – v2.7.0) — chapter by chapter
- [REVIEW_2026-12-06_2.en.md](03-development/REVIEW_2026-12-06_2.en.md): 2026-12-06–07 2nd batch of 10 consecutive audits (v2.7.1 – v2.8.0) — Chapters 11–20, summary at end
- [REVIEW_2026-12-07.en.md](03-development/REVIEW_2026-12-07.en.md): 2026-12-07 3rd batch of 10 consecutive audits (v2.8.1 – v2.9.0) — Chapters 21–30, summary at end
- [REVIEW_2026-12-09.en.md](03-development/REVIEW_2026-12-09.en.md): 2026-12-09 4th batch of 10 consecutive audits (v2.9.1 – v2.10.0) — Chapters 31–40, summary at end
- [REVIEW_2026-12-10.en.md](03-development/REVIEW_2026-12-10.en.md): 2026-12-10 5th batch of 10 consecutive audits (v2.10.1 – v2.11.0) — Chapters 41–50, summary at end
- [REVIEW_2026-12-12.en.md](03-development/REVIEW_2026-12-12.en.md): 2026-12-12 15 consecutive audits (v2.11.35 – v2.11.49) and follow-up (v2.11.50, 100th v2.11.51) — Chapters 85–100, common procedure & candidate search method (rounds 51–84 are only in CHANGELOG)
- [REVIEW_2026-12-14.en.md](03-development/REVIEW_2026-12-14.en.md): 2026-12-14 15 consecutive audits (v2.11.52 – v2.11.66) — Chapters 101–115
- [REVIEW_2026-12-16.en.md](03-development/REVIEW_2026-12-16.en.md): 2026-12-16 20 consecutive audits (v2.12.0 – v2.12.19) — Chapters 116–135
- [REVIEW_2026-12-17.en.md](03-development/REVIEW_2026-12-17.en.md): 2026-12-17 5 full-course iterations (v2.12.19 → v2.12.20) — Chapters 136–140

**handover** (in Korean)
- [game-and-decompile.md](handover/game-and-decompile.md): Game build & verification history, UpdateGuard, dump & decompile paths
- [hooks-summary.md](handover/hooks-summary.md): Key hook targets, RVAs, per-module behavior summary
- [rationale.md](handover/rationale.md): Design intent and workaround strategies (Rationale)
- [dead-ends.md](handover/dead-ends.md): Failed attempts (Dead Ends)
- [build-release-ops.md](handover/build-release-ops.md): Build, CI, sigcheck, release, logs, save backup, and deployment rules

**04-game-reference**
- [MODE_SELECT.en.md](04-game-reference/MODE_SELECT.en.md): 7 modes and 8 themes
- [RESULT_ANIMATIONS.en.md](04-game-reference/RESULT_ANIMATIONS.en.md): Result-screen Shii animations and special songs
- [SKINS.en.md](04-game-reference/SKINS.en.md): Gear/note skin pairs
- [DLC.en.md](04-game-reference/DLC.en.md): Breakdown of 11 DLCs
- [DIFFICULTIES.en.md](04-game-reference/DIFFICULTIES.en.md): 5 difficulty levels and Starlight
- [EVENTS.en.md](04-game-reference/EVENTS.en.md): April Fools' remnants and built-in note shake

**90-archive** (in Korean)
- [hooks_initial_candidates.md](90-archive/hooks_initial_candidates.md): Early-project hook candidate notes

## Document Reliability

- The canonical technical handover document is [AGENTS.md](../AGENTS.md) (in Korean) at the repository root. This folder expands on that material by topic. If the two ever disagree, trust `AGENTS.md` and the code.
- Values read from game data (skins, modes, result animations) were verified by directly reading `sharedassets0.assets`, `level5~12`, and `contents_assets_all_*.bundle` with UnityPy. See [REVERSE_ENGINEERING.en.md](03-development/REVERSE_ENGINEERING.en.md) for how to read them.
- Features marked "unverified in-game" were only built and deployed, not yet observed directly in the running game.
