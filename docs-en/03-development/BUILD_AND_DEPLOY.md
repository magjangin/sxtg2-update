[한국어](../../docs/03-development/BUILD_AND_DEPLOY.md) · [English](BUILD_AND_DEPLOY.md) · [日本語](../../docs-ja/03-development/BUILD_AND_DEPLOY.md) · [简体中文](../../docs-zh-CN/03-development/BUILD_AND_DEPLOY.md)

> This is a translation of the Korean document.

# Build and Deploy

## Prerequisites

- .NET SDK 6.0 or later
- Install MelonLoader 0.7.3 in the game folder and launch once (`MelonLoader\Il2CppAssemblies` is generated)

`mod/SixtarGateMod.csproj` references MelonLoader and Interop DLLs under `$(GameDir)` (default `H:\steam\steamapps\common\Sixtar Gate STARTRAIL`). If your path differs, set the `SIXTAR_GAME_DIR` environment variable or override `<GameDir>` in `mod/Directory.Build.props.user` (git-ignored). During build, the `ValidateGameDir` target first verifies that `$(MelonNet6Dir)` and `$(InteropDir)` exist, and uses deterministic build settings (`Deterministic`, `PathMap`, Release `DebugType=none`, `<LangVersion>12.0</LangVersion>`).

```text
$(GameDir)\MelonLoader\net6\MelonLoader.dll, 0Harmony.dll, Il2CppInterop.*.dll
$(GameDir)\MelonLoader\Il2CppAssemblies\Assembly-CSharp.dll and others
```

## Build

```powershell
dotnet build mod/SixtarGateMod.csproj
```

Output: `mod\bin\Debug\net6.0\SixtarGateMod.dll`. 0 warnings / 0 errors is normal.

## Tests (No Game DLLs Required)

```powershell
dotnet test tests/SixtarGateMod.Tests/SixtarGateMod.Tests.csproj
```

Tests run in the same **invariant globalization mode** (`InvariantGlobalization`, `PredefinedCulturesOnly`) as MelonLoader's .NET runtime (`MelonLoader\net6\MelonLoader.runtimeconfig.json`, v2.7.8). Inside the game, `CultureInfo.CurrentCulture`/`CurrentUICulture` is always the invariant culture (name `""`), so this catches culture-dependent code that would pass only under a normal runtime (the v2.7.7 language bug was missed due to this difference). `RuntimeParityTests` fails if this setting is missing, and `SourceHygieneTests.CurrentCultureIsOnlyAFallback` blocks using `CurrentCulture` outside fallback values for OS APIs.

## Mod Body Compile Check (No Game DLLs Required, 2026-11-23)

```powershell
dotnet run --project tools/bodycheck -c Release            # Check
dotnet run --project tools/bodycheck -c Release -- --self-test   # Verify checker catches intentional errors
dotnet run --project tools/bodycheck -c Release -- --interop "<game>\MelonLoader\Il2CppAssemblies"   # Full local check
```

Because unit tests only compile pure modules targeting `net8.0`, errors that only fail in the mod body (`net6.0`)—such as .NET 7+ APIs, typos in internal mod method names, or syntax errors—previously remained unseen until built on a PC with the game. `tools/bodycheck` compiles all `mod/**/*.cs` with Roslyn using the same settings as `SixtarGateMod.csproj`. References come from `net6.0` reference assemblies and public NuGet packages MelonLoader 0.7.3, HarmonyX 2.10.2, and Il2CppInterop 1.5.1. It runs in CI right after unit tests and exits with code 1 on failure.

- Also compiles the same sources against `net8.0` references, reporting errors that happen only on `net6` as **.NET 7+ API**.
- Filters out errors caused by missing game interop (missing types/namespaces, uppercase member access on missing types like `SixtarGlobal.X`) and cascading errors on statements referencing missing game types (844 and 92 respectively as of 2026-11-23). Everything else is reported.
- **Limitations:** Cannot check member names or signatures of game APIs (handled by local build and `tools/sigcheck`). Other mistakes inside statements containing game types are masked as well, and typos in the mod's own type names get filtered as "type not found". NuGet MelonLoader/Il2CppInterop builds may differ from the game folder's. Full `--interop` checks also passed locally on the game PC (40 sources, 0 errors as of 2026-12-05).

## Deploy

If `$(GameDir)\Mods` exists, `SixtarGateMod.dll` is automatically copied there after building (if the DLL is locked while the game is running, it prints only a warning and the build succeeds). Pass `-p:SkipDeploy=true` to skip automatic deployment.

## Release (`tools/release.ps1`)

Must be run on a PC with the game installed rather than GitHub Actions, since building requires game DLLs.

```powershell
.\tools\release.ps1            # Version match check → Release build → unit tests → bodycheck → sigcheck → dist\SixtarGateMod.dll + release notes draft
.\tools\release.ps1 -Publish   # Above + verify main == origin/main & clean tree → push tag v<version> (main+tag to local remote) → gh release create
.\tools\release.ps1 -Deploy    # Copy verified DLL to game Mods\ (only when game is closed; backs up existing DLL to dist\Mods-backup\, v2.11.55). Can combine with -Publish
```

- Version source of truth is `<Version>` in `.csproj`. Aborts if any of `Core.cs` `MelonInfo`, `docs/00-overview/PROJECT_OVERVIEW.md`, or `CHANGELOG.md` `## [<version>]` disagrees (`SourceHygieneTests` also enforces consistency).
- **Game folder deploy is separate.** Release builds pass `-p:SkipDeploy=true` and do not touch `Mods\`. That is why on 2026-12-12 releases had reached v2.11.49 while `Mods\` still held v2.11.1. Since v2.11.55, `release.ps1` warns if `Mods\SixtarGateMod.dll` differs from the current build version, and deploys if `-Deploy` is given (refuses and notifies if the game is running; verifies SHA256 after copy). Previous DLLs are backed up to `dist\Mods-backup\SixtarGateMod-<version>.dll`, keeping only the latest 5 (v2.11.61; published versions are also on GitHub Releases). Game folder lookup order: `-GameDir` → `SIXTAR_GAME_DIR` → `mod\Directory.Build.props.user` → default path (matching csproj).
- Aborts if the tag already exists, so bump the version first: `python -I tools/docs_sync.py --bump X.Y.Z` updates csproj, `MelonInfo`, `PROJECT_OVERVIEW.md`, `docs/README.md` reference date, and `CURRENT_STATUS.md` line 1 in one shot, and syncs `CODE_STRUCTURE.md` line counts (v2.6.1). Test counts (`CODE_STRUCTURE.md` test table/header, `AGENTS.md`) are also synced from `[Fact]`+`[InlineData]` counts in test files (v2.6.9). Write the `CHANGELOG.md` `## [X.Y.Z]` entry manually. `--check` does not write and only reports mismatches (exit code 1; same check as `DocsVersionHeadersMatchCsproj`, `CodeStructureLineCountsMatchSources`, and `TestCountsInDocsMatchSources` in `SourceHygieneTests`, also run in CI). Since v2.7.9, `--bump` rejects versions lower than the current csproj version (typo prevention; pass `--allow-downgrade` only when intentionally downgrading), and `--trx <result.trx>` cross-checks static counts (`[Fact]`+`[InlineData]`) against actual xUnit execution counts (used by CI and `release.ps1`). Warns if `[MemberData]` or `[ClassData]` is introduced where static counting cannot work.
- Release notes' `릴리즈 스크립트 검증` section includes unit test pass count, `bodycheck` pass, one-line `sigcheck` summary, and DLL SHA256 (v2.6.9). Since v2.7.9, pass count is read from the TRX result file rather than console output (locale-dependent Korean `통과:` / English `Passed:`), and the same TRX runs `docs_sync.py --check --trx` to stop before publishing if doc numbers are wrong (warns only if `python` is missing). If a `local` remote (local mirror) exists, `main` is pushed alongside the tag (until v2.6.8 only tags were pushed, leaving the mirror's `main` behind).
- Keeps only one release notes draft `dist\notes-v<version>.md`: deletes previous drafts after writing the new one (v2.10.9; published notes are on GitHub Releases). Tag and `local` mirror pushes use `git push -q` so normal progress does not go to stderr (which Windows PowerShell 5.1 rendered red as `NativeCommandError` when captured with `2>&1`; failure messages still print).
- Native commands are judged solely by exit code (avoiding Windows PowerShell 5.1 turning normal stderr into exceptions, v2.3.3/v2.3.5). Without `-Publish`, `git fetch` and `git ls-remote` failures are skipped offline (v2.4.4).
- `tools/sigcheck` resolves the game folder in order: CLI argument (`args[1]`) → `SIXTAR_GAME_DIR` → `<GameDir>` from `mod/Directory.Build.props.user` at build time (assembly metadata) → default `H:\` (v2.4.4).

## Verification

1. Launch the game
2. Look for `[Harmony] 패치 N개 모두 적용 완료` in `MelonLoader\Latest.log`
3. Verify the changed feature directly in-game
4. Check `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log` for internal game errors

## Repository Workflow

- Remote: `https://github.com/magjangin/sxtg2-update` (public)
- Per feature: branch → PR → merge → delete remote & local branch
- Not committed (`.gitignore`): `mod/bin`, `mod/obj`, `mod/Directory.Build.props.user`, `tests/*/bin`, `tests/*/obj`, `tools/*/bin`, `tools/*/obj`, `il2cpp_dump/`, `cpp2il_out/`, `src_dummy/`, `slices/`, `logs/`, `input/`, `*.dll`, `.reatool/`, `dist/`, `.vs/`, `.idea/`, `*.pdb`, `caplens*.txt`, `*.user`

## Pinning Game Version

Built on Steam Build `26218612` and live-verified on `26455233` and `26945073` (`Release 1 (1028)`). When the game updates, function addresses and structures change and some patches may fail.

Post-update check procedure:
1. Launch the game once (MelonLoader regenerates interop and Cpp2IL output). If launched before an update applies, `[UpdateGuard] Steam이 게임 업데이트(빌드 N)를 기다리고 있습니다` warns first (`TargetBuildID` / `StateFlags` in `appmanifest`, v2.6.8). `[UpdateGuard]` in the startup log warns of an unverified build, and `지난 실행과 달라진 것: … A → B` reports changes in size, PE link timestamp, metadata version/header of `GameAssembly.dll`, `global-metadata.dat`, and `UnityPlayer.dll`, as well as MelonLoader/Il2CppInterop version (`loaderVersion`, 2026-11-23~, skipped if absent in old records) (since 2026-11-18, even same-size rebuilds are caught; compared against `UserData\SixtarGateMod.BuildState.txt`. If metadata, Unity runtime, or mod loader changed, interop types and field offsets may have shifted, so check steps 2~3 thoroughly). After patching, one line `업데이트 점검 결과:` summarizes OK / partial / critical missing / unverified. Fingerprints are updated only when all patches apply.
2. `powershell -ExecutionPolicy Bypass -File tools\version_diff\check_update.ps1` — outputs type (`T`), field (`F`), and method (`M`) diffs between baseline `cpp2il_out` and new output (sorted linear comparison), lines hitting hooked types, **[2b] server/Steam-dependent types/methods new in this build** (`dumpdiff --offline-candidates`, excluding RVA-only changes, lambdas, and fields; warns if any — candidates for new BACKND/Steam calls not yet covered by `OfflineBypass`, where immediate-callback hooks prevent stalls if servers are down, v2.8.2), and byte comparisons of `slices/` functions (automatically checks `<GameDir>` in `mod/Directory.Build.props.user` when `SIXTAR_GAME_DIR` is unset). If a Release-built mod DLL exists, step 5 runs `tools/sigcheck` to verify Prefix/Postfix/Finalizer argument matches across all patches (139 total including 2 dynamic `NoteEffects` hooks) and `PatchPreflight.CheckTokens` IL token resolution (detecting vanished interop members without running the game) against the **new** `Il2CppAssemblies` (exit code 1 = patches would be skipped at boot; on warnings/failures `check_update.ps1` also exits 1 and blocks `-UpdateBaseline` — use `-Force` to override). Standalone: `dotnet run --project tools\sigcheck -- [mod DLL] [game folder]`. On build `26945073` (v2.6.0): 133 passed, 0 errors, 0 warnings, 6 runtime-check-needed, 0 overload-picked, 0 signature-changed (previously 114 passed on `26455233`). The 6 closure callbacks need the IL2CPP runtime to locate targets so they report as `런타임대조필요`, while parameter and IL token checks still run identically offline.
3. Rebuild the mod (compile error = signature change) and check the log for `[Harmony] 패치 '...' 실패`, `[Harmony/Preflight] … 건너뜀` (missing interop member — either compiled against old interop or name stayed the same with changed type), `[Harmony/Signature] … 건너뜀` (hook target parameter name or value/pointer type changed — Harmony binds by name only, so attaching anyway reads wrong values/crashes), `[Harmony/Signature] … 참조 형식 불일치` (warning only), `[Harmony/Resolve]` (typo-tolerant method wasn't found by exact signature and fell back to name/count, a property target gained overloads and auto-picked/deferred by patch args, or a typed target vanished and matched the sole same-name method via patch args — if any fallback resolved, `업데이트 점검 결과` asks for live verification instead of "OK"; shown as `오버로드`/`시그니처변경` lines in sigcheck), `[Harmony/ICFGuard] … 건너뜀`, and `[Harmony] 필수 패치 빠짐`. `[ICFScan]` recounts sharing counts on the new build and writes `UserData/SixtarGateMod.IcfCounts.txt` (`0xRVA=count|shared methods` per target). If metadata changed, regenerate `il2cpp_dump` too ([REVERSE_ENGINEERING.md](REVERSE_ENGINEERING.md)).
   - **Recheck ICF counts:** Passing `script.json` generated by Il2CppDumper on the new `GameAssembly.dll` to `check_update.ps1 -ScriptJson <path>` (or `python -I tools\version_diff\icf_check.py <script.json> docs\02-systems\HOOK_TABLE.md`) recounts address sharing across the 137 static (+ 2 dynamic = 139) patches. Any target showing `[ICF 증가]` was folded with another function by the update and would execute with the wrong `this` if patched (runtime `IcfScanner` catches and skips the same cases automatically, though it does not count generic instantiations, so keep this script as a companion). Result on 2026-12-05 build `26945073` (v2.6.0) across 139 targets: 0 increased, 0 missing, 0 RVA changed.
   - **Lambda translation:** When the build changes, `[LambdaTranslator] 게임 빌드 변경 감지 -> … 재번역` and `번역 완료: 새로 번역 10개` appear (9 before 2026-11-14). If warnings like `'…' 기계어 대조 실패`, `필드 '…'를 읽는 후보가 n개`, or `유일한 후보 …의 본문에서 소유자는 읽지만` appear, inspect that lambda (usually a jacket callback) with `dis.py` to see which field it reads, and check `how=` with `DebugLog=1` in `config.txt`. If you modify the machine-code scanner, verify with `dotnet run --project tools\lambdascan -- "<game>\GameAssembly.dll"` (RVAs are for build `26455233`, so update them with RVAs found via `dis.py` on a new build). To verify `X64Decoder` decodes every instruction on a new build, run `python -I tools\lambdascan\capstone_lengths.py <GameAssembly.dll> <new script.json> caplens.txt` and pass `caplens.txt` as the second argument to `lambdascan` (must report `길이 다름 0, 미지원에서 멈춤 0`).
4. **Play 1 custom song through to the result screen** and check `Latest.log` for `[UpdateGuard] 게임 내부 예외` warnings (Unity exceptions previously logged only to `Player.log`). Do not stop after checking boot or music select. Reaching the result screen with zero internal exceptions logs `[UpdateGuard] … 이 PC에서 실기 확인된 지문으로 기록했습니다` and writes `verifiedPlay=` to `BuildState.txt` (suppressing the "unverified" warning on this PC from the next boot; automatically discarded if game files change). If exceptions occurred, `플레이 중 게임 내부 예외 N건` warns instead.
5. If everything is clean, add the Build ID to `VerifiedBuilds` and that build's `GameAssembly.dll` size (bytes) and PE `TimeDateStamp` to `VerifiedGameAssemblies` in `mod/Managers/UpdateGuard.cs` (auto-recording stays local to this PC, so record it in source for other installs), then update the baseline with `check_update.ps1 -UpdateBaseline`. Size and PE timestamp records allow identifying the build even when `.acf` was edited to block updates, manifest is absent, or two builds share the exact same file size.

To inspect a function body, use `python -I tools\version_diff\dis.py <GameAssembly.dll> il2cpp_dump\script.json <partial name or 0xRVA>` (displays call target names). Conversely, to see who calls a class, use `python -I tools\version_diff\xrefs.py <GameAssembly.dll> il2cpp_dump\script.json <full class name>` (direct call/jmp + TypeInfo/MethodInfo references; virtual/interface calls and scene MonoBehaviour messages are not shown).
