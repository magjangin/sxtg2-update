[한국어](BUILD_AND_DEPLOY.md) · [English](../../docs-en/03-development/BUILD_AND_DEPLOY.md) · [日本語](../../docs-ja/03-development/BUILD_AND_DEPLOY.md) · [简体中文](../../docs-zh-CN/03-development/BUILD_AND_DEPLOY.md)

# 빌드와 배포

## 준비물

- .NET SDK 6.0 이상
- 게임에 MelonLoader 0.7.3을 설치하고 한 번 실행 (`MelonLoader\Il2CppAssemblies` 생성)

`mod/SixtarGateMod.csproj`는 `$(GameDir)` 아래에서 MelonLoader·Interop DLL을 참조합니다(기본값 `H:\steam\steamapps\common\Sixtar Gate STARTRAIL`). 경로가 다르면 환경변수 `SIXTAR_GAME_DIR`을 설정하거나 `mod/Directory.Build.props.user`(Git 무시)에서 `<GameDir>`을 덮어쓰세요. 빌드시 `ValidateGameDir` 타깃이 먼저 `$(MelonNet6Dir)`·`$(InteropDir)` 존재를 확인하고, 결정적 빌드(`Deterministic`·`PathMap`, Release `DebugType=none`, `<LangVersion>12.0</LangVersion>`)를 사용합니다.

```text
$(GameDir)\MelonLoader\net6\MelonLoader.dll, 0Harmony.dll, Il2CppInterop.*.dll
$(GameDir)\MelonLoader\Il2CppAssemblies\Assembly-CSharp.dll 외
```

## 빌드

```powershell
dotnet build mod/SixtarGateMod.csproj
```

결과: `mod\bin\Debug\net6.0\SixtarGateMod.dll`. 경고 0 / 오류 0이 정상입니다.

## 테스트 (게임 DLL 불필요)

```powershell
dotnet test tests/SixtarGateMod.Tests/SixtarGateMod.Tests.csproj
```

테스트는 MelonLoader .NET 런타임(`MelonLoader\net6\MelonLoader.runtimeconfig.json`)과 같은 **세계화 고정 모드**(`InvariantGlobalization`·`PredefinedCulturesOnly`)로 돕니다(v2.7.8). 게임 안에서 `CultureInfo.CurrentCulture`/`CurrentUICulture`는 늘 고정 문화권(이름 `""`)이라, 일반 런타임에서만 통과하는 문화권 의존 코드를 테스트가 잡게 하려는 것입니다(v2.7.7 언어 버그는 이 차이로 놓쳤음). `RuntimeParityTests`가 이 설정이 빠지면 실패하고, `SourceHygieneTests.CurrentCultureIsOnlyAFallback`이 문화권을 OS API의 보조 값 밖에서 쓰지 못하게 막습니다.

## 모드 본체 컴파일 검사 (게임 DLL 불필요, 2026-11-23)

```powershell
dotnet run --project tools/bodycheck -c Release            # 검사
dotnet run --project tools/bodycheck -c Release -- --self-test   # 검사기가 일부러 넣은 오류를 잡는지 확인
dotnet run --project tools/bodycheck -c Release -- --interop "<게임>\MelonLoader\Il2CppAssemblies"   # 로컬 전체 검사
```

단위 테스트는 순수 모듈만 net8.0으로 컴파일하므로, 모드 본체(net6.0)에서만 깨지는 오류(.NET 7+ 전용 API, 모드 내부 메서드 이름 오타, 문법 오류)는 게임이 있는 PC에서 빌드할 때까지 보이지 않았습니다. `tools/bodycheck`는 Roslyn으로 `mod/**/*.cs` 전체를 `SixtarGateMod.csproj`와 같은 설정으로 컴파일합니다. 참조는 net6.0 참조 어셈블리와 공개 NuGet의 MelonLoader 0.7.3·HarmonyX 2.10.2·Il2CppInterop 1.5.1입니다. CI에서 단위 테스트 다음에 돌고, 실패하면 종료 코드 1입니다.

- 같은 소스를 net8.0 참조로도 컴파일해, net6에서만 나는 오류를 **.NET 7+ API**로 보고합니다.
- 게임 인터롭이 없어 생기는 오류(형식·네임스페이스를 못 찾음, `SixtarGlobal.X`처럼 못 찾은 대문자 이름의 멤버 접근)와, 못 찾은 게임 형식이 낀 문장에서 나는 연쇄 오류는 거릅니다(2026-11-23 기준 각각 844건, 92건). 나머지는 전부 보고합니다.
- **한계:** 게임 API의 멤버 이름·시그니처는 검사하지 못합니다(로컬 빌드와 `tools/sigcheck` 몫). 게임 형식이 낀 문장 안의 다른 실수도 같이 가려지고, 모드 자기 형식 이름의 오타는 "형식을 못 찾음"으로 분류돼 걸러집니다. NuGet의 MelonLoader/Il2CppInterop은 게임 폴더의 것과 빌드가 다를 수 있습니다. 게임 PC에서는 `--interop` 전체 검사도 로컬에서 통과 확인했습니다(2026-12-05 기준 소스 40개, 오류 0).

## 배포

`$(GameDir)\Mods` 폴더가 존재하면 빌드 후 자동으로 `SixtarGateMod.dll`을 복사합니다(게임 실행 중 DLL이 잠겨 있으면 경고만 출력하고 빌드는 성공). 자동 복사를 건너뛰려면 `-p:SkipDeploy=true`를 넘기세요.

## 릴리즈 (`tools/release.ps1`)

게임 DLL이 있어야 빌드되므로 GitHub Actions가 아니라 게임이 설치된 PC에서 실행합니다.

```powershell
.\tools\release.ps1            # 버전 일치 확인 → Release 빌드 → 단위 테스트 → bodycheck → sigcheck → dist\SixtarGateMod.dll + 노트 초안
.\tools\release.ps1 -Publish   # 위 + main = origin/main·깨끗한 트리 확인 → 태그 v<버전> 푸시(local 원격엔 main+태그) → gh release create
.\tools\release.ps1 -Deploy    # 검증한 DLL을 게임 Mods\에 넣기(게임 꺼져 있을 때만, 기존 DLL은 dist\Mods-backup\에 백업, v2.11.55). -Publish와 함께 써도 됨
```

- 버전 기준은 csproj `<Version>`. `Core.cs` `MelonInfo`, `docs/00-overview/PROJECT_OVERVIEW.md`, `CHANGELOG.md` `## [<버전>]` 중 하나라도 다르면 중단합니다(`SourceHygieneTests`도 일치를 강제).
- **게임 폴더 배포는 따로입니다.** 릴리즈 빌드는 `-p:SkipDeploy=true`라 `Mods\`를 건드리지 않습니다. 그래서 2026-12-12에는 v2.11.49까지 릴리즈했는데 게임 `Mods\`에는 v2.11.1이 남아 있었습니다. v2.11.55부터 `release.ps1`은 `Mods\SixtarGateMod.dll`의 버전이 이번 빌드와 다르면 경고하고, `-Deploy`를 주면 넣습니다(게임 실행 중이면 넣지 않고 알림, 넣은 뒤 SHA256 대조). 바꾸기 전 DLL은 `dist\Mods-backup\SixtarGateMod-<버전>.dll`로 남기고 최신 5개만 유지합니다(v2.11.61, 게시한 버전은 GitHub 릴리즈에도 있음). 게임 폴더는 `-GameDir` → `SIXTAR_GAME_DIR` → `mod\Directory.Build.props.user` → 기본 경로 순(csproj와 같음).
- 이미 있는 태그면 중단하므로 먼저 버전을 올립니다: `python -I tools/docs_sync.py --bump X.Y.Z`가 csproj·`MelonInfo`·`PROJECT_OVERVIEW.md`·`docs/README.md` 기준 시점·`CURRENT_STATUS.md` 첫 줄을 한 번에 바꾸고 `CODE_STRUCTURE.md` 줄 수도 맞춥니다(v2.6.1). 테스트 건수(`CODE_STRUCTURE.md` 테스트 표·머리, `AGENTS.md`)도 테스트 파일의 `[Fact]`+`[InlineData]` 줄 수로 맞춥니다(v2.6.9). `CHANGELOG.md` `## [X.Y.Z]` 항목은 직접 씁니다. `--check`는 쓰지 않고 차이만 보고합니다(종료 코드 1, `SourceHygieneTests`의 `DocsVersionHeadersMatchCsproj`·`CodeStructureLineCountsMatchSources`·`TestCountsInDocsMatchSources`와 같은 검사, CI도 실행). v2.7.9부터 `--bump`는 지금 csproj 버전보다 낮은 버전을 거부하고(오타 방지, 일부러 내릴 때만 `--allow-downgrade`), `--trx <결과.trx>`를 주면 문서 건수의 근거인 정적 집계(`[Fact]`+`[InlineData]` 줄 수)를 실제 xUnit 실행 건수와 대조합니다(CI와 `release.ps1`이 사용). `[MemberData]`·`[ClassData]`가 생기면 정적 집계가 불가능하다고 알립니다.
- 릴리즈 노트의 `릴리즈 스크립트 검증`에는 단위 테스트 통과 건수, `bodycheck` 통과, `sigcheck` 요약 한 줄, DLL SHA256이 들어갑니다(v2.6.9). 통과 건수는 v2.7.9부터 콘솔 출력(한국어 `통과:`/영어 `Passed:` 로캘 의존) 대신 TRX 결과 파일에서 읽고, 같은 TRX로 `docs_sync.py --check --trx`를 돌려 문서 수치가 틀리면 게시 전에 멈춥니다(`python`이 없으면 경고만). `local` 원격(로컬 미러)이 있으면 태그와 함께 `main`도 올립니다(v2.6.8까지는 태그만 올라가 미러의 `main`이 뒤처졌음).
- 노트 초안은 `dist\notes-v<버전>.md` 하나만 남깁니다: 새 초안을 쓴 뒤 지난 버전 초안을 지웁니다(v2.10.9, 게시된 노트는 GitHub 릴리즈에 있음). 태그·`local` 미러 푸시는 `git push -q`로 정상 진행 메시지를 stderr로 내지 않습니다(호출자가 `2>&1`로 받으면 5.1이 `NativeCommandError`처럼 빨갛게 보이던 것, 실패 메시지는 그대로).
- 네이티브 명령은 종료 코드로만 판정합니다(Windows PowerShell 5.1이 정상 stderr를 예외로 바꾸는 문제, v2.3.3·v2.3.5). `-Publish` 없이 돌릴 때는 오프라인이어도 `git fetch`와 `git ls-remote` 실패를 건너뜁니다(v2.4.4).
- `tools/sigcheck`는 실행 인자(`args[1]`) → `SIXTAR_GAME_DIR` → 빌드 시 `mod/Directory.Build.props.user`의 `<GameDir>`(어셈블리 메타데이터) → 기본 `H:\` 순으로 게임 폴더를 찾습니다(v2.4.4).

## 확인

1. 게임 실행
2. `MelonLoader\Latest.log`에서 `[Harmony] 패치 N개 모두 적용 완료`
3. 바꾼 기능을 게임에서 직접 확인
4. 게임 내부 오류는 `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log`

## 저장소 작업 흐름

- 원격: `https://github.com/magjangin/sxtg2-update` (공개)
- 기능마다 브랜치 → PR → merge → 원격·로컬 브랜치 삭제
- 커밋하지 않는 것(`.gitignore`): `mod/bin`, `mod/obj`, `mod/Directory.Build.props.user`, `tests/*/bin`, `tests/*/obj`, `tools/*/bin`, `tools/*/obj`, `il2cpp_dump/`, `cpp2il_out/`, `src_dummy/`, `slices/`, `logs/`, `input/`, `*.dll`, `.reatool/`, `dist/`, `.vs/`, `.idea/`, `*.pdb`, `caplens*.txt`, `*.user`

## 게임 버전 고정

Steam Build `26218612`에서 만들고 `26455233`·`26945073`(`Release 1 (1028)`)·`27780741`에서 실기 검증했습니다. 게임이 업데이트되면 함수 주소와 구조가 바뀌어 일부 패치가 실패할 수 있습니다.

업데이트 후 점검 순서:
1. 게임을 한 번 실행합니다(MelonLoader가 interop과 Cpp2IL 출력을 다시 만듦). 업데이트 전에 실행했다면 `[UpdateGuard] Steam이 게임 업데이트(빌드 N)를 기다리고 있습니다` 경고가 먼저 보입니다(`appmanifest`의 `TargetBuildID`·`StateFlags`, v2.6.8). 시작 로그의 `[UpdateGuard]`가 검증되지 않은 빌드라고 경고하고, `지난 실행과 달라진 것: … A → B`로 `GameAssembly.dll`·`global-metadata.dat`·`UnityPlayer.dll`의 크기·PE 링크 시각·메타데이터 버전/헤더 변화와 MelonLoader/Il2CppInterop 버전(`loaderVersion`, 2026-11-23~, 옛 기록에 없으면 비교 안 함) 변화를 알립니다(2026-11-18부터 크기가 같은 재빌드도 잡음. `UserData\SixtarGateMod.BuildState.txt`와 비교. 메타데이터·Unity 런타임·모드 로더가 바뀌면 인터롭 형식·필드 오프셋이 달라졌을 수 있으니 2~3단계를 특히 꼼꼼히). 패치 적용 뒤 `업데이트 점검 결과:` 한 줄이 정상/일부 빠짐/필수 빠짐/검증 안 됨을 요약합니다. 지문은 패치가 전부 붙었을 때만 갱신됩니다.
2. `powershell -ExecutionPolicy Bypass -File tools\version_diff\check_update.ps1` — 기준 `cpp2il_out`과 새 출력의 형식(`T`)·필드(`F`)·메서드(`M`) 차이(정렬 선형 비교), 그중 모드가 훅하는 형식에 걸린 줄, **[2b] 새 빌드에만 있는 서버·Steam 의존 형식·메서드**(`dumpdiff --offline-candidates`, RVA만 바뀐 줄·람다·필드 제외, 있으면 경고 — `OfflineBypass`가 아직 덮지 않는 새 BACKND·Steam 호출 후보로, 서버가 꺼진 뒤 콜백 대기 멈춤을 막으려면 콜백 즉시 호출 훅을 추가, v2.8.2), `slices/` 함수 바이트 비교를 출력합니다(`SIXTAR_GAME_DIR` 미지정 시 `mod/Directory.Build.props.user`의 `<GameDir>`도 자동 탐색). Release 빌드된 모드 DLL이 있으면 5단계로 `tools/sigcheck`를 돌려 모든 패치(`NoteEffects` 동적 훅 2개 포함 총 139개)의 Prefix/Postfix/Finalizer 인자 일치 여부와 `PatchPreflight.CheckTokens` IL 토큰 해석(게임 미실행 상태에서 사라진 인터롭 멤버 검출)을 **새** `Il2CppAssemblies` 기준으로 대조합니다(종료 코드 1 = 부팅 시 건너뛰어질 패치 있음, 경고/실패 시 `check_update.ps1`도 종료 코드 1 반환 및 `-UpdateBaseline` 차단 — 강제 교체 시 `-Force`). 단독 실행: `dotnet run --project tools\sigcheck -- [모드 DLL] [게임 폴더]`. 빌드 `26945073` (v2.6.0) 기준 통과 133·오류 0·경고 0·런타임대조필요 6·오버로드로 고름 0·바뀐 시그니처로 고름 0(이전 `26455233` 기준 통과 114). 클로저 콜백 6개는 IL2CPP 런타임이 있어야 대상을 찾으므로 `런타임대조필요`로 집계되며, 파라미터·IL 토큰 검사는 오프라인에서도 동일하게 수행됩니다.
3. 모드를 다시 빌드하고(컴파일 오류 = 시그니처 변경), 로그의 `[Harmony] 패치 '...' 실패`, `[Harmony/Preflight] … 건너뜀`(인터롭에서 사라진 멤버 — 컴파일은 옛 interop으로 했거나 이름은 같고 형식이 바뀐 경우), `[Harmony/Signature] … 건너뜀`(훅 대상 인자의 이름·값/포인터 형식이 바뀜 — Harmony는 이름으로만 묶어 그대로 붙이면 잘못된 값·크래시), `[Harmony/Signature] … 참조 형식 불일치`(경고만), `[Harmony/Resolve]`(오타 대응 메서드를 정확한 시그니처로 못 찾아 이름·개수로 대체했거나, 속성 대상에 오버로드가 생겨 패치 인자로 자동 선택/보류했거나, 인자 형식을 지정한 대상이 없어져 같은 이름 하나뿐인 메서드를 패치 인자로 확인해 골랐음 — 하나라도 고르면 `업데이트 점검 결과`가 "정상" 대신 실기 확인을 요청. sigcheck에서는 `오버로드`/`시그니처변경` 줄), `[Harmony/ICFGuard] … 건너뜀`, `[Harmony] 필수 패치 빠짐` 줄을 확인합니다. `[ICFScan]`이 새 빌드에서 공유 개수를 다시 세어 `UserData/SixtarGateMod.IcfCounts.txt`에 남깁니다(대상별 `0xRVA=개수|공유 메서드`). 메타데이터가 바뀌었으면 `il2cpp_dump`도 다시 만듭니다([REVERSE_ENGINEERING.md](REVERSE_ENGINEERING.md)).
   - **ICF 개수 재확인:** 새 `GameAssembly.dll`로 Il2CppDumper를 돌려 얻은 `script.json`을 `check_update.ps1 -ScriptJson <경로>`에 주면(또는 `python -I tools\version_diff\icf_check.py <script.json> docs\02-systems\HOOK_TABLE.md`) 정적 패치 137개(+ 동적 2개 = 139개)의 주소 공유 개수를 다시 셉니다. `[ICF 증가]`가 나온 대상은 업데이트로 다른 함수와 접힌 것이라 패치하면 엉뚱한 `this`로 실행됩니다(실행 중 `IcfScanner`도 같은 것을 자동으로 잡아 건너뛰지만, 제네릭 인스턴스 코드는 세지 않으므로 이 스크립트를 보조로 씀). 2026-12-05 빌드 `26945073` (v2.6.0) 기준 139개 결과: 증가 0, 못 찾음 0, RVA 바뀜 0.
   - **람다 번역:** 빌드가 바뀌면 `[LambdaTranslator] 게임 빌드 변경 감지 -> … 재번역`과 `번역 완료: 새로 번역 10개`가 나옵니다(2026-11-14 전에는 9개). `'…' 기계어 대조 실패`, `필드 '…'를 읽는 후보가 n개`, `유일한 후보 …의 본문에서 소유자는 읽지만` 경고가 있으면 그 람다(대개 자켓 콜백)를 `dis.py`로 열어 어느 필드를 읽는지 보고, `config.txt`의 `DebugLog=1`로 `how=` 값을 확인합니다. 기계어 대조 코드를 고쳤다면 `dotnet run --project tools\lambdascan -- "<게임>\GameAssembly.dll"`(RVA는 빌드 `26455233` 기준이라 새 빌드에선 `dis.py`로 찾은 RVA로 바꿔야 함)로 확인합니다. 새 빌드에서 `X64Decoder`가 모든 명령을 읽는지는 `python -I tools\lambdascan\capstone_lengths.py <GameAssembly.dll> <새 script.json> caplens.txt` 후 lambdascan 두 번째 인자로 `caplens.txt`를 주면 확인됩니다(`길이 다름 0, 미지원에서 멈춤 0`이어야 함).
4. **커스텀 곡 1곡을 결과 화면까지 플레이**하고, `Latest.log`의 `[UpdateGuard] 게임 내부 예외` 경고(원래 `Player.log`에만 찍히던 Unity 예외)를 확인합니다. 부팅·곡 선택만 보고 넘어가면 안 됩니다. 결과 화면까지 게임 내부 예외 없이 가면 모드가 `[UpdateGuard] … 이 PC에서 실기 확인된 지문으로 기록했습니다`를 찍고 `BuildState.txt`에 `verifiedPlay=`를 남깁니다(다음 부팅부터 이 PC에서는 "검증 안 됨" 경고가 사라짐, 게임 파일이 바뀌면 자동으로 버려짐). 예외가 있었으면 `플레이 중 게임 내부 예외 N건` 경고가 대신 나옵니다.
5. 문제가 없으면 `mod/Managers/UpdateGuard.cs`의 `VerifiedBuilds`에 빌드 ID를, `VerifiedGameAssemblies`에 그 빌드의 `GameAssembly.dll` 크기(바이트)와 PE `TimeDateStamp`를 추가하고(자동 기록은 이 PC에만 남으므로 다른 설치를 위해 소스에도 적음), `check_update.ps1 -UpdateBaseline`으로 기준을 교체합니다. 크기·PE 타임스탬프 기록은 `.acf`를 고쳐 업데이트를 막았거나 매니페스트 없이 설치한 경우(및 동일 크기 빌드 구별)에도 빌드를 맞게 판별하는 데 씁니다.

함수 본문 확인은 `python -I tools\version_diff\dis.py <GameAssembly.dll> il2cpp_dump\script.json <이름 일부 또는 0xRVA>`(call 대상 이름 표시)로 할 수 있습니다. 반대로 어떤 클래스를 누가 부르는지는 `python -I tools\version_diff\xrefs.py <GameAssembly.dll> il2cpp_dump\script.json <클래스 전체 이름>`(직접 call/jmp + TypeInfo/MethodInfo 참조. 가상·인터페이스 호출과 씬의 MonoBehaviour 메시지는 안 보임).
