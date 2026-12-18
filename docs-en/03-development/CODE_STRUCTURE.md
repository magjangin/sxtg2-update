[한국어](../../docs/03-development/CODE_STRUCTURE.md) · [English](CODE_STRUCTURE.md) · [日本語](../../docs-ja/03-development/CODE_STRUCTURE.md) · [简体中文](../../docs-zh-CN/03-development/CODE_STRUCTURE.md)

> This is a translation of the Korean document.

# Code Structure

59 files in `mod/`, 15,774 lines (updated 2026-12-17 v2.13.0). Pure-module unit tests are in `tests/SixtarGateMod.Tests/` (29 test files, 674 cases; 30 `.cs` files including test stubs `TestStubs.cs`). Module relationships: [ARCHITECTURE.md](../00-overview/ARCHITECTURE.md); hook list: [HOOK_TABLE.md](../02-systems/HOOK_TABLE.md).

| File | Lines | Role |
| --- | ---: | --- |
| `Core.cs` | 527 | Entry point. `DebugLog` (`[InterpolatedStringHandler]`), per-module isolation for boot / scene load / `OnLateUpdate`, CUSTOM category & track list patches |
| `Managers/UpdateGuard.cs` | 476 | Steam build check (size + PE `TimeDateStamp`, binary fallback if manifest unreadable), `HasRequiredBinaryKeys` trusted fingerprint check, `Il2CppDataDirectory`-first lookup, one-line patch check summary, Unity exception forwarding |
| `Loaders/BmsParser.cs` | 470 | `ReadOnlySpan<char>` streaming parser, `#BPM0xx` 3-digit headers, 0/tiny/position-0 BPM, BPM changes (`03`/`08`), time signature (`02` cap 1000), native `03`/`05` WAV keys, last note time per lane |
| `Managers/LambdaTranslator.CacheAndReflection.cs` | 464 | Lambda translator: coroutine state-machine translation, cache binding / RVA matching, reflection indexing, JSON map I/O |
| `Managers/PatchResilience.cs` | 456 | Update resilience: patch orchestration (`ApplyAllPatches`), `IsDefined`, pre-JIT/signature/ICF checks, target resolution & manual patching |
| `Managers/MediaOverrideManager.cs` | 443 | Async/cached jackets (`TryGetCachedSprite`, skip sync re-read on I/O failure, `LoadRawTextureData` `w*h*4`, destroy temp `Texture2D` in `finally`), BGA URL |
| `Features/OfflineBypass.cs` | 436 | Full offline & server shutdown bypass (shared helpers, renewed BACKND web / request / user-data services) |
| `Managers/PatchResilience.Accessors.cs` | 424 | Update resilience: native pointer / empty stub guard, typo-tolerant method/closure/coroutine resolution, cached Expression accessors & cloner |
| `Managers/ModConfig.cs` | 423 | Config file I/O (`FileShare.ReadWrite`, `AtomicFile`, `TextDecoder.InfoFallback`, `(LastWriteTimeUtc, Length)` check, `MaxScore` `double`). Delegates pure parsing/migration to `ModConfigParser` |
| `Managers/X64Decoder.cs` | 415 | Minimal x64 instruction length decoder + register write mask (`0F 38`/`0F 3A`/`F3 0F 7E`, high-byte `AH..BH`, `blsr`/`mulx`, `REX.W`+`0x66`, `cmov`/`movzx`/`cmpxchg`) |
| `Features/Core.PlayPatches.cs` | 409 | `Core` split: play entry (`GotoPlayScene`, bundle callback, return), BMS chart injection (`MikazukiConverter`), song end extension (`FinishProcessor`), custom audio routing |
| `Features/OfflineBypass.RankingAndSession.cs` | 406 | Offline bypass: renewed shop/ranking (`Travel` `[CriticalPatch]`), mode select version check, UnitySession connector isolation |
| `Features/PlayAssist.cs` | 406 | Judgment session (reset pointer on confirmed boundary, per-module `Cleanup` isolation in `EndPlay`, restore default judgment windows per song), AutoPlay, AllPerfect, score (`UpdateScore`, countdown, `Finalizer`), always block saving when custom/assisted (including `RecordAdventurePlayData` `[CriticalPatch]`) |
| `Managers/HwaScan.cs` | 390 | Pure `hwa` folder scan (song folder enumeration, parallel read when ≥ 4, song info & BMS header parsing, media file selection, song ID collision numbering, fingerprint reuse) (pure module) |
| `Loaders/SxtgBmsConverter.cs` | 382 | sxtg2 → game BMS (`TryParseDataSpan` empty line removal, `#BPM0xx` & channel `03` 3-digit normalization, chronological `02/03` & `04/05` pair validation + XOR toggle, `MaxResolution = 3072`) |
| `Loaders/GameBmsNormalizer.cs` | 373 | Rewrites charts rejected or misread by game `BMSConverter` preserving exact note times (unknown channels, measure length, duplicate lines, BPM change order, `#BPM` line, v2.11.47; spaces, indentation, 32-bit overflow across distant BPM changes, v2.11.51). Untouched if clean |
| `Loaders/PngDecoder.cs` | 362 | Managed PNG decoder (8-bit 0/2/3/4/6 + 16-bit 0/2/4/6 + 1/2/4-bit grayscale/palette, null/`tRNS <= 256`/`IHDR`/`PLTE`/`MaxPixels` checks, zero-copy single `IDAT` stream, row unfilter (`bpp`), horizontal/vertical box downscale) |
| `Features/CustomJackets.cs` | 356 | Music select (`TryGetCachedSprite`, stale list-row guard), loading (`IsApplied` allocation-free check, skip duplicate reapply), pause, result screen jacket overrides |
| `Managers/LambdaTranslator.cs` | 354 | Double-wrapper lambda translator core: fingerprint cache init, summary, closure method translation entry point |
| `Features/NoteEffects.cs` | 353 | Speed chaos, hidden/fade, split `HeadPosition`/`NoteLength` dynamic patching (`SetNotePatches`, same-note pointer cache, `renderRange` restore) |
| `Managers/CustomTrackManager.cs` | 347 | `hwa` scan orchestration (worker thread, atomic swap, clone excluding `IsFavorite`, `RefreshIfChanged` 1s interval, clear media failure records on folder deletion), chart text cache (with size) — delegates pure scan to `HwaScan` |
| `Managers/PatchSignatureCheck.cs` | 342 | Patch arg ↔ hook target signature check (name, value/struct/pointer type, positional args `__0`, `__instance`, `CompareResult` `IsAssignableFrom`, same-size int/enum return, exact-case `FieldInfo`+`___0`), `PickOverload`, `PickChangedSignature`, `SameNameMethods` |
| `Managers/LambdaTranslator.NativeScan.cs` | 341 | Lambda translator: x64 machine code matching (`SafeReadableBytes`, `RtlLookupFunctionEntry`), candidate filtering, callback/inner method translation |
| `Managers/ModConfigParser.cs` | 334 | Pure `config.txt` parsing, color normalization, case-insensitive v7~v14 migration, numeric parse warnings, init helpers (pure module without game DLLs) |
| `Features/OfflineBypass.Legacy.cs` | 321 | Offline bypass: legacy pipeline (`ManagerWebRequest`, `UpdateChecker`, `UserAccountModule`, `ItemHelper`) |
| `Managers/OfflineSaveStore.cs` | 315 | Local store for Steam Cloud → `UserData\SixtarGateMod.OfflineSave\` when Steam is off (name flattening, reject `..`, device names, trailing dots, 180-char hash, secondary read from old `OfflineSave\`, atomic write, skip write on identical content), OS language → Steam language name (pure module) |
| `Features/Overlay.cs` | 313 | uGUI immediate-mode drawing, `Item.Go` cache, monotonic `SiblingOrder`, `Box`/`Rgba`/`White`, `InvalidateSpriteCache`, `ForceRecheck`, propagate re-resolved font to pool |
| `Features/CustomNoteSkin.cs` | 312 | PNG note skins (preserve existing on staging load failure, worker-thread decode, exact `.png` filter, live hot-reload via `HwaStamp.FoldFiles`) + spawn hook (`GetNoteObejct`) |
| `Managers/PatchPreflight.cs` | 305 | Pre-patch JIT (`Check`, `ResolveSignatureTypes`, `InlineField` `.cctor`), JIT-free IL token check (`CheckTokens`, shared with `tools/sigcheck`), external helper coroutine `MoveNext()` check |
| `Loaders/TextDecoder.cs` | 303 | Text encoding detection: BOM (UTF-32 cached LE/BE, UTF-8, UTF-16) → strict UTF-8 → concurrent code-page cache (`FileShare.ReadWrite \| Delete`) |
| `Managers/CustomAudioManager.cs` | 273 | FMOD Core stream play/stop/seek (`LocalStream.LengthMs` cache, `getMasterChannelGroup` result check, exact `ChangeVolume` signature, `ApplyVolumes` null guard, `ForgetAll`) |
| `Loaders/TrackInfoParser.cs` | 270 | `info.txt` / `trackinfo.txt` (KO/EN/ZH/JA keys, `LevelKeys` priority, first value wins), `NormalizeMetadataText` Fast-Path (`:`/`-` exceptions) |
| `Features/CustomMarathon.cs` | 263 | Marathon (`Queue.Count == 0` completion banner, preserve `Loading`, Pause→Exit, exception guard, single `Abort()` cleanup) |
| `Features/RandomNoteSkin.cs` | 251 | Random note skins (lazy `_getNoteRef`, one-time prefab value read, avoid sticky empty cache; shares spawn hook with `CustomNoteSkin`) |
| `Features/OfflineBypass.Steam.cs` | 246 | Offline bypass: `ClientDataProvider` fallback when Steam is off, 4 Steam Cloud local redirects, OS language, DLC/achievement guards |
| `Managers/IcfScanner.cs` | 236 | Runtime ICF inspection (hook target address share count; unscanned `-1`, `_base == IntPtr.Zero` memory-scan fallback), `[IcfShared]`, atomic cache (invariant locale) |
| `Managers/BuildFingerprint.cs` | 207 | Fingerprint comparison (size, PE link time, metadata version/header hash), `HasRequiredBinaryKeys`, `SameBuild`, `VerifiedPlayTracker` (including `PlayLoading` exception tracking) pure logic |
| `Features/JudgmentBar.cs` | 205 | Judgment bar (index advance & 16-item batch compact, `maxMs <= 0` guard, `-0.0f` / `0.0 ms (FAST)` cleanup, `ShapeCache` `Reset` batch cleanup) |
| `Managers/NativeLambdaScan.cs` | 193 | Instruction-level register tracking in lambda x64 body for closure → owner → target field load (`DefaultScanBytes=256`, forward branch `i > maxBranchTarget`, stop on single `0xCC`) |
| `Features/CustomBga.cs` | 176 | In-game BGA URL override (`BackgroundUIProcessor` init, callback, exception guard, `bgaPlayer` cache, replace PlayBGA/PauseBGA/IsVideoPlayable after verifying `VideoSource.Url`) |
| `Managers/SteamManifest.cs` | 164 | Steam `appmanifest` reader: shared read & retry even while Steam writes (`ReadText`), `buildid` (exact key, case-insensitive), pending update (`TargetBuildID` mismatch, `StateFlags` update-required bits), `steamapps` path ignoring trailing separators (pure module) |
| `Managers/AtomicFile.cs` | 158 | Temp file (`ProcessId`+`Guid`) → `File.Move` atomic UTF-8/byte write utility, retry on sharing violation (up to 4×, 150ms), disk flush when `durable` (shared by `UpdateGuard`, `LambdaTranslator`, `IcfScanner`, `ModConfig`, `OfflineSaveStore`) |
| `Managers/LambdaNames.cs` | 155 | Lambda/closure/coroutine state-machine naming rules (lambda index, Interop/Roslyn prefixes, coroutine names including `M_d__`, per-method regex cache) & translation map JSON escaping (`\uXXXX`, control chars) (pure module) |
| `Features/PauseWatch.cs` | 153 | Pause state tracking (`_pauseTime`, managed `_processorObj` ref + `CommonPauseProcessor.IsPaused` fallback) to hide overlay, sync `PlayStyle` (5 hooks) |
| `Features/KeyViewer.cs` | 143 | Key viewer (`InputListenerForUnityNewInputSystem` first, `SixtarInputAction` `NoInlining` isolation, `ResetBindings` `Array.Clear`) |
| `Features/KeyLabel.cs` | 130 | Key viewer label abbreviation: both long/short display names (`Left Shift`/`LShift`), numpad `N4`/`NENT`, mouse `LMB`, 4-char truncation by text element (pure module) |
| `Features/AttendancePopup.cs` | 118 | Skip attendance popup (`moveNext == null` check first, `_setState != null`, `LambdaTranslator.LogWarning` & missing state 3 warning) |
| `Managers/HwaStamp.cs` | 111 | Folder change-detection fingerprint (file name, size, modified time; I/O exception isolation for root/subfolders). Shared by `CustomTrackManager` & `CustomNoteSkin` |
| `Features/Unlock.cs` | 110 | Unlock overrides for all songs, DLC, item ownership (`GetItems`/`IsOwned`), hidden songs (`FindHideTracks`), and Steam (`ContentsCheckerForSteam.IsContentOwned`) (8 hooks) |
| `Managers/ModLog.cs` | 95 | Worker-thread log buffer (omit main logger when `DebugLog=0`, preserve `RunCaptured` exceptions) |
| `Managers/AudioMath.cs` | 91 | Custom audio target resolution (`TryParseAudioName`, `SelectAudioPath`) and stream position math (`StartMs`, `TrySeekMs`) (pure module) |
| `Managers/IcfCacheFile.cs` | 89 | `IcfScanner` result cache format (`fingerprint=…`, `0xRVA=count|name`): fingerprint comparison, CRLF/BOM, discard malformed lines & counts `0`/`<= -2`, rescan on new hook targets (`Covers`) (pure module) |
| `Features/CustomMusicSelect.cs` | 77 | Music select cursor restoration (`CUSTOM_` prefix check & clear stale ID on exit) |
| `Managers/PatchOwners.cs` | 58 | Summarize & warn if other mods Harmony-patch the same game methods (at end of boot `OnLateInitializeMelon`, v2.11.53) (pure module) |
| `Features/NoteCoverMath.cs` | 57 | Note lane cover (Hidden/FadeIn/FadeOut) alpha math & `NaN` guard for `<= 0` / non-finite length (pure module) |
| `Features/ShapeMask.cs` | 56 | Judgment bar shape masks (capsule, diamond; white RGBA, 0.5px anti-aliasing) & shape check (pure module) |
| `Managers/ScoreMath.cs` | 51 | `MaxScore` range clamping (`< 1` default normalization, `double` overload) and int-saturated score scaling |
| `Managers/BootEnvironment.cs` | 42 | One-line boot environment log (.NET runtime, MelonLoader version, mod DLL timestamp & size), warn if .NET major != 6 (pure module, v2.11.54) |
| `Models/CustomAlbumInfo.cs` | 38 | Album info |

## Pure-Module Unit Tests (`tests/SixtarGateMod.Tests/`, 674 cases)

| File | Cases | Target |
| --- | ---: | --- |
| `LambdaNamesTests.cs` | 48 | `LambdaNames` lambda index, Interop/Roslyn prefixes, closure/state-machine type checks, 4 coroutine prefix forms (including `M_d__`), exact name only, JSON escape round-trip, `\u003C`, truncated `\u` |
| `PatchSignatureCheckTests.cs` | 27 | `PatchSignatureCheck` valid pass, arg/value/struct/pointer change, positional arg (`__0`), `__instance`/`__result` (`CompareResult`, enum return as same-size int), exact `FieldInfo`+`___0`, indexer, `PickOverload`, `PickChangedSignature`, `SameNameMethods` |
| `PngDecoderTests.cs` | 32 | `PngDecoder` filters 1/2/3/4, palette+tRNS (length guard), 16-bit (0/2/4/6, `bpp` 8-byte Sub), 1/2/4-bit grayscale/palette, reject invalid bit-depth combos, box downscale (H/V), null input, `IHDR`/`PLTE`/`MaxPixels`/corrupt zlib |
| `BmsParserTests.cs` | 27 | `BmsParser` BPM, `#BPM0xx`, 0/tiny/position-0 BPM, BPM changes, time signature (cap 1000), native `03`/`05` WAV keys, 2-digit BPM in 3-digit chart, long notes, `Span` |
| `GameBmsNormalizerTests.cs` | 43 | `GameBmsNormalizer`. Re-parses with a model (`GameModel`) of the game's converter rules verified by disassembly and compares note times (including random charts) |
| `SxtgBmsConverterTests.cs` | 30 | `SxtgBmsConverter` format detection, channel mapping (excluding 17), empty line removal, `#BPM0xx`/channel `03` 3-digit normalization, chronological `02/03` & `04/05` pair validation, `MaxResolution`/`Lcm` |
| `ModConfigParserTests.cs` | 42 | `ModConfigParser` bool/int/float warnings, color normalization, single-line apply, case-insensitive v7~v14 migration, challenge alias reset, end-of-line comments (`#`/`//`, preserve color `#`, keep comment on reset) |
| `X64DecoderTests.cs` | 36 | `X64Decoder` ICF empty/constant stub detection (`IsTrivialStub`: 12 accepted, 8 rejected), `MovLoad64`, `0F 38`/`0F 3A`/`F3 0F 7E`, high-byte `AH..BH`, `blsr`/`mulx`, `REX.W`+`0x66`, `cdqe`/`cdq`/`leave`/`xchg`, `cmov`/`movzx`/`cmpxchg`, reject invalid VEX |
| `IcfCacheFileTests.cs` | 16 | `IcfCacheFile` round-trip, RVA sort, name line-breaks, reject different fingerprint/empty file, CRLF/BOM, discard 7 malformed line types, detect new hook targets |
| `ShapeMaskTests.cs` | 16 | `ShapeMask` non-shapes (`0`/unknown/`< 2px`) null, buffer size & white, opaque center/transparent corners, capsule straight section, H/V symmetry |
| `NoteCoverMathTests.cs` | 13 | `NoteCoverMath` `Hidden` boundary/softness, `FadeIn`/`FadeOut`, zero/negative/`NaN` length safety |
| `BuildFingerprintTests.cs` | 14 | `BuildFingerprint` comparison, `HasRequiredBinaryKeys`, round-trip, PE timestamp, metadata header, `loaderVersion`, `VerifiedPlayTracker` (including `PlayLoading`) |
| `NativeLambdaScanTests.cs` | 14 | `NativeLambdaScan` register tracking, `call`/`xor`/`lea`/immediate disguise/`disp32`, skip forward-branch `ret` (`i > maxBranchTarget`), single/double `int3`, loose mode |
| `ScoreMathTests.cs` | 11 | `ScoreMath` `MaxScore` range clamp (`< 1` normalization), `double` precision, no overflow at cap, floor matching game, `NaN`/`Infinity` `0` guard |
| `AudioMathTests.cs` | 39 | `AudioMath` `Play` start ratio → ms (`<= 0`, `NaN`, `>= 1`, length 0, near uint max), `Resume(time)` seek ms (negative, past length, unknown length, reject non-finite) |
| `KeyLabelTests.cs` | 30 | `KeyLabel` named keys (long/short formats), numpad distinction (excluding `Num Lock`), empty values, first binding, surrogate-pair-safe truncation |
| `SourceHygieneTests.cs` | 11 | Code/hook hygiene rules: no unjustified empty `catch`, forbidden IL2CPP patterns (+ interpolated string lexer), `HarmonyDontPatchAll`, hook exception isolation (`MediaHooksAreGuarded`, `BoolPrefixesAreGuarded`), `HarmonyPatch` attribute `try` guard, `CultureInfo.Current*` fallback restriction |
| `SourceHygieneDocsTests.cs` | 14 | Doc/version/patch rules: version sync, `CODE_STRUCTURE.md` line & test counts sync (`tools/docs_sync.py`), relative markdown links, `AGENTS.md` builds ↔ `UpdateGuard`, CI concurrency, `DefaultTemplate`, `[CriticalPatch]`, `SteamClient.IsValid` `try` guard |
| `TextDecoderTests.cs` | 46 | `TextDecoder` UTF-8/UTF-16/UTF-32 BOM, no-BOM, GBK/Big5/CP949/Shift-JIS detection, prevent misreading short CP949 Hangul as half-width Katakana, preserve genuine half-width Katakana, `ReadAllBytesShared`, omit duplicate ANSI, lossy fallback, cache consistency |
| `TrackInfoParserTests.cs` | 24 | `TrackInfoParser` multilingual keys, `LevelKeys` priority, full-width delimiters, comments/first-value-first, contraction (`:`/`-` exceptions) & normal quote preservation, Fast-Path |
| `HwaStampTests.cs` | 8 | Scan/change-check fingerprint match, detect in-place/same-size edits, new folders, empty root, subfolder sorting |
| `PatchOwnersTests.cs` | 2 | Pick only other owners sorted & deduplicated, ignore null/empty owner, warning method count cap |
| `BootEnvironmentTests.cs` | 7 | Boot environment line invariant-culture format, unknown `"?"`, runtime major version warning condition |
| `ParserFuzzTests.cs` | 3 | Fixed-seed mutated inputs ensure 12 file parsers (BMS, sxtg convert, game normalizer, info.txt, config, fingerprint, ICF cache, `.acf`, text decoder) and PNG decoder never throw unhandled exceptions |
| `HwaScanTests.cs` | 23 | Empty/missing folder, metadata/media priority (excluding `demo.*`), song ID collision numbering, fingerprint reuse & reparse on change, 12-folder parallel determinism |
| `OfflineSaveStoreTests.cs` | 55 | `OfflineSaveStore` name flattening, reject `..`/`.`, forbidden chars, device names, trailing dots, long name hash, block escape outside root, write/read/delete round-trip, secondary read from old folder, skip identical writes, buffer boundary compare, language names |
| `AtomicFileTests.cs` | 15 | `AtomicFile` parent dir creation, no leftover `.tmp`, overwrite, no BOM, trailing newline, `durable` bytes, retry briefly locked target, permanent failure exception & temp cleanup, transient failure classification |
| `SteamManifestTests.cs` | 25 | `SteamManifest` `buildid` (even with `TargetBuildID` ahead, case-insensitive, reject non-numeric), pending update (`TargetBuildID` mismatch, `0`, `StateFlags` 6/1026/4), `steamapps` trailing separators, reading files open for writing by another handle, BOM, missing file |
| `RuntimeParityTests.cs` | 3 | Verify test runtime runs in same invariant globalization mode as MelonLoader (culture `""`, named cultures cannot be created), default fallback in invariant mode (English, no CJK), CP949 & 932 decodable |

## Code Rules

- **One patch class = one hook.** `public static class` with `[HarmonyPatch(typeof(Target), nameof(Method))]`. Named `{Target}_{Method}_Patch`.
- **Mark critical patches `[CriticalPatch("impact if missing")]`.** If missing at boot, `[UpdateGuard]` immediately warns `문제 있음` (currently 23).
- **Specify parameter types on targets that may become overloaded.** `[HarmonyPatch(typeof(X), nameof(X.M), new[] { typeof(int) })]`. Passing only the name causes `AmbiguousMatchException` if an update adds an overload with the same name (since 2026-11-20, if a single overload matches the patch parameter list it is selected automatically, but if multiple match it is skipped; `SameNameMethods` pre-lookup also blocks the trap where `0`-arg overloads return silently). Conversely, if a typed target vanishes in an update, it is matched only when a single same-name method exists and matches the patch parameters (2026-11-23, `[Harmony/Resolve]` warning + `업데이트 점검 결과` asks for live verification instead of "OK"). Receive patch parameters with the **exact same name and type** as the target (checked at boot by `PatchSignatureCheck`; skipped on value-type mismatch).
- **Never write an empty `catch` without a reason.** Narrow with an exception filter (`when (ex is IOException)`), add a reason comment in the body/end-of-line, or log via `Core.DebugLog`. `SourceHygieneTests` enforces this in CI. On worker threads (outside `ModLog.RunCaptured`), do not log directly; signal failure via return value and report on the main thread.
- **Specify targets with `typeof`.** No `AccessTools.TypeByName` (yellow warnings).
- **Check ICF before patching.** Count duplicate addresses in `script.json` ([IL2CPP_PITFALLS.md](IL2CPP_PITFALLS.md)). If intentionally patching a shared address, attach `[IcfShared(n, "why it is safe")]` (otherwise the runtime check skips it).
- **No Unity value-type helpers in per-frame code.** Use only `Box`, `Overlay.Rgba`, and `MathF`.
- **No Unity object `== null` / `!= null` in per-frame or per-note code.** `UnityEngine.Object.op_Equality` is also an IL2CPP call. If the object is owned by us for this play/session, use `is null` / `is not null` (managed comparison); for objects that might be destroyed, use Unity comparison only at boundaries (scene transition, every N frames).
- **Never call Unity/IL2CPP from worker threads; log via `ModLog`.** Logs inside `ModLog.RunCaptured` print when flushed on the main thread.
