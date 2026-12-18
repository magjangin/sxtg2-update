[한국어](../../docs/00-overview/ARCHITECTURE.md) · [English](ARCHITECTURE.md) · [日本語](../../docs-ja/00-overview/ARCHITECTURE.md) · [简体中文](../../docs-zh-CN/00-overview/ARCHITECTURE.md)

> This is a translation of the Korean document.

# Architecture

## Module Structure

```text
mod/
├── Core.cs                   Entry point (MelonMod). CUSTOM tab, chart injection, audio wiring, song end timing
├── Features/
│   ├── OfflineBypass.cs      Full offline / server shutdown bypass (45 renewed BACKND + 7 Steam/FSForSteam + 24 legacy, 76 total)
│   ├── Unlock.cs             Unlock overrides for all songs, DLC, item ownership, and hidden songs (8 hooks)
│   ├── CustomBga.cs          In-game custom BGA URL override and play/pause (5 hooks)
│   ├── CustomJackets.cs      Async/deferred jacket overrides for music select, list rows, loading, pause, and result (10 hooks)
│   ├── PlayAssist.cs         Judgment pipeline: AutoPlay, AllPerfect, MaxScore, score inversion, save blocking
│   ├── PauseWatch.cs         Pause state (_pauseTime) tracking → overlay hiding, DebugLog diagnostics (5 hooks)
│   ├── Overlay.cs            uGUI immediate-mode drawing (Box/Rgba, value caching)
│   ├── JudgmentBar.cs        Judgment bar
│   ├── KeyViewer.cs          Key viewer
│   ├── NoteEffects.cs        Speed chaos, hidden, fade (patched only when used)
│   ├── CustomNoteSkin.cs     CustomNotes\*.png note skins
│   ├── RandomNoteSkin.cs     Random in-game note skin per note
│   ├── CustomMarathon.cs     Continuous custom song marathon play
│   ├── CustomMusicSelect.cs  Cursor restoration when returning from result → music select
│   └── AttendancePopup.cs    Disable auto-opening of attendance reward popup
├── Managers/
│   ├── AtomicFile.cs         Atomic .tmp → File.Move write (cleans up .tmp on failure)
│   ├── BuildFingerprint.cs   Game file fingerprint comparison (size, PE timestamp, metadata header, loader version) and live-verification tracking (pure logic)
│   ├── CustomTrackManager.cs hwa scan (worker thread) & change-detected rescan, album info, chart text (cached), TrackData cloning
│   ├── HwaStamp.cs           hwa/CustomNotes folder change-detection fingerprint (file name, size, modified time, pure logic)
│   ├── CustomAudioManager.cs FMOD Core stream play/pause/volume
│   ├── ScoreMath.cs          MaxScore range clamping and int-saturated score conversion (pure logic)
│   ├── MediaOverrideManager.cs Async jacket loading, BGA URL override
│   ├── ModConfig.cs          SaveCustomKey\config.txt reading/migration
│   ├── ModConfigParser.cs    Pure config.txt parsing, color normalization, v7~v14 migration helpers (pure logic)
│   ├── PatchResilience.cs    Update resilience (dynamic closure/coroutine lookup, bidirectional typo resolution, skipping patches via ICF guard)
│   ├── IcfScanner.cs         Runtime ICF inspection (count of IL2CPP methods sharing hook target address, cached per build)
│   ├── LambdaTranslator.cs   Double-wrapper lambda translator (Fast-Path cache + x64 native offset smart translation)
│   ├── NativeLambdaScan.cs   Find owner → target field load in lambda machine code (instruction-level register tracking, pure function)
│   ├── X64Decoder.cs         Minimal x64 instruction length decoder (for NativeLambdaScan, tested against capstone)
│   ├── PatchPreflight.cs     Pre-patch JIT check (including external helper coroutine MoveNext(), skips patches referencing missing interop members)
│   ├── PatchSignatureCheck.cs Patch parameter ↔ hook target signature matching, picking overloads/changed signatures (pure reflection)
│   ├── ModLog.cs             Worker-thread log buffer (flushed on main thread)
│   └── UpdateGuard.cs        Steam Build ID / PE timestamp verification and Unity internal exception forwarding
├── Loaders/
│   ├── BmsParser.cs          BPM, last note end time, #TITLE/#ARTIST
│   ├── SxtgBmsConverter.cs   sxtg2 channels → game channels, 3-digit value normalization
│   ├── PngDecoder.cs         Managed PNG decoder (worker thread)
│   ├── TextDecoder.cs        Non-UTF-8 encoding detection (song info, BMS)
│   └── TrackInfoParser.cs    info.txt / trackinfo.txt, title/artist normalization
└── Models/CustomAlbumInfo.cs Paths and metadata for a single album
```

## How Harmony Is Applied

```text
[assembly: HarmonyDontPatchAll]          ← Disables MelonLoader auto PatchAll (if enabled, every hook runs twice)
Core.OnInitializeMelon
  ├─ CustomTrackManager.Initialize: starts hwa scan on worker thread (CustomNoteSkin PNG decoding also on worker thread)
  ├─ PatchResilience.ApplyAllPatches(HarmonyInstance, LoggerInstance, gameRoot)
       → Patch class discovery uses IsDefined (does not resolve attribute argument typeof(game type) — remaining patches still apply if a type disappears), preparation wrapped per-patch in try
       → PatchPreflight.Check: pre-JITs patch code and call graph (skips if interop member is missing)
       → Target resolution (TargetMethod / [HarmonyPatch]; overloads and changed signatures selected by patch parameters → ManualTargets)
       → PatchSignatureCheck.Check: patch parameter ↔ target signature (skips on value-type mismatch)
       → Native address collection (+ NoteEffects dynamic targets) → IcfScanner.Prepare (cached in UserData for same build)
       → Per target: skips if empty stub (1~3 byte ret/xor/mov) or shared count > allowed ([IcfShared], default 1)
       → Applies remaining via CreateClassProcessor(type).Patch() or PatchManually
       → Even if one fails, the rest apply; logs "[Harmony] 패치 N개 모두 적용 완료" ("all N patches applied")
       → UpdateGuard.ReportPatchSummary: prints one-line "업데이트 점검 결과:" + saves fingerprint
  ├─ Core.CustomPlayReady: checks all 5 required custom-song path patches applied (if any is missing, CUSTOM tab is not created, v2.3.6)
  └─ (finally) CustomTrackManager.CompleteScan: receives scan results and logs on the main thread
```

Two exceptions:
- `NoteObject.set_HeadPosition` / `set_NoteLength` in `NoteEffects` are called every frame per note, so they do not carry `[HarmonyPatch]`; at play start they are attached via `HarmonyInstance.Patch` if needed, or `Unpatch`ed otherwise.
- Patch targets are always specified via `typeof(...)`. `AccessTools.TypeByName` scans every assembly and emits yellow warnings.

## Per-Frame Code

Runs only in `Core.OnLateUpdate`, and only when in the play scene (`Renewal_Play`) or while the marathon result banner is visible (returns immediately at the top in all other scenes).

```text
OnLateUpdate (only in Renewal_Play or while marathon result banner is shown)
  ├─ NoteEffects.OnFrame()        Reads renderer scroll multiplier once (for hidden/fade)
  ├─ CustomMarathon.Update(now)   Result screen Esc / auto-advance (v2.3.5: runs first regardless of overlay)
  ├─ Overlay.Begin()              Checks canvas survival, screen size, and scale only every 30 frames
  ├─ KeyViewer.Draw()             Fixed 35-Image pool (drawn first to prevent index shifts from judgment bar tick changes)
  ├─ JudgmentBar.Draw(now)
  ├─ CustomMarathon.Draw(now)
  └─ Overlay.End()                Hides unused pool objects; reorders only on frames where order changed
```

Other per-frame hooks: `JudgeProcessor.Judge` Prefix (session detection, AutoPlay), `FinishProcessor.UpdatePatternTime` Prefix (song end time).
Both do no more than dictionary lookups.
