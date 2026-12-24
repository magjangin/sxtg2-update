# Sixtar Gate STARTRAIL-unity-il2cpp — 빌드 · 테스트 · 배포 · 릴리스

> `AGENTS.md`에서 분리한 상세 문서입니다 (내용 무손실, 상대 링크는 `../`·`../../` 기준). 허브: [AGENTS.md](../../AGENTS.md)

## 6. 빌드, 테스트 및 배포 경로
- **프로젝트:** `mod/SixtarGateMod.csproj` (`<GameDir>`은 환경변수 `SIXTAR_GAME_DIR` 또는 `mod/Directory.Build.props.user`로 오버라이드, 기본 `H:\steam\steamapps\common\Sixtar Gate STARTRAIL`)
- **빌드 & 자동 배포:**
  ```powershell
  dotnet build mod/SixtarGateMod.csproj
  ```
  - 빌드 후 `$(GameDir)\Mods\`가 있으면 `SixtarGateMod.dll`을 자동 복사함(게임 실행 중 잠겨 있으면 경고만 출력). 복사 생략 시 `-p:SkipDeploy=true`.
- **순수 모듈 단위 테스트 (게임 DLL 불필요, 30개 테스트 파일 697건, GitHub Actions CI `ubuntu-latest` + `windows-latest` .NET 8 Release 연동, CI는 이어서 `tools/bodycheck`·`dumpdiff`(+ `--self-test`: 업데이트 점검 [2b] 새 서버·Steam 의존 멤버 거르기)·`lambdascan` 빌드·Python/PowerShell 구문 검사도 실행, MelonLoader와 같은 **세계화 고정 모드**(`InvariantGlobalization`)로 실행 — 게임 안에서 `CultureInfo.Current*`는 늘 고정 문화권(v2.7.8)):**
  ```powershell
  dotnet test tests/SixtarGateMod.Tests/SixtarGateMod.Tests.csproj
  ```
- **모드 본체 net6 컴파일 검사 (게임 DLL 불필요, CI 연동):** `dotnet run --project tools/bodycheck -c Release` (`-- --self-test`로 검사기 자체 확인, `-- --interop <Il2CppAssemblies>`로 로컬 전체 검사). .NET 7+ API·모드 내부 오타를 잡고 게임 인터롭에 걸린 오류는 거름. 게임 API 검사는 못 함 → [`BUILD_AND_DEPLOY.md`](../03-development/BUILD_AND_DEPLOY.md).
- **기계어 대조 오프라인 시험 (`GameAssembly.dll` 필요):**
  ```powershell
  dotnet run --project tools/lambdascan -- "<게임>\GameAssembly.dll" [caplens.txt]
  ```
- **패치 시그니처 + IL 토큰 오프라인 대조 (Release 빌드 + 게임 `Il2CppAssemblies` 필요, 종료 코드 1 = 부팅 시 건너뛰어질 패치 있음):**
  ```powershell
  dotnet run --project tools/sigcheck -- [mod/bin/Release/net6.0/SixtarGateMod.dll] [게임 폴더]
  ```
  `PatchSignatureCheck` + `PatchPreflight.CheckTokens`를 함께 실행한다. 빌드 `26945073` 기준(v2.7.9, 2026-12-07 릴리즈 게시 때): 통과 133, 오류 0, 경고 0, 런타임대조필요 6(클로저 콜백 6개 — IL2CPP 런타임 필요, 파라미터·IL 토큰은 오프라인에서도 검사). 이전 빌드 `26455233` 기준(2026-11-23): 통과 114, 오류 0, 경고 0, 대상 미확인 4, 오버로드로 고름 0, 바뀐 시그니처로 고름 0.
- **릴리즈 (`tools/release.ps1`, 게임 설치 PC에서 실행 — 빌드에 게임 DLL이 필요해 GitHub Actions에서는 불가):**
  ```powershell
  .\tools\release.ps1            # 드라이런: 버전 일치 확인 + Release 빌드 + 단위 테스트 + sigcheck → dist\SixtarGateMod.dll, 노트 초안
  .\tools\release.ps1 -Publish   # 실제 게시: 위 + main=origin/main·깨끗한 트리 확인 → 태그 v<버전> 푸시 → gh release create
  .\tools\release.ps1 -Publish -Deploy   # 위 + 검증한 DLL을 게임 Mods\에 넣기(게임 꺼져 있을 때, 기존 DLL은 dist\Mods-backup\에 백업) — 릴리즈 빌드만으로는 Mods\가 안 바뀜
  ```
  버전 올리기·문서 수치는 `python -I tools/docs_sync.py --next`(또는 `--bump X.Y.Z`, 낮은 버전 거부, **패치 번호가 50 이상이면 마이너 버전을 올려 `X.(Y+1).0`으로 롤오버** — 예: `2.11.66` → `2.12.0`), `--check --trx <결과.trx>`로 문서 테스트 건수·버전 표기 5곳을 실제 실행 건수·csproj와 대조(CI·`release.ps1`).
  버전 기준은 csproj `<Version>`이며 `Core.cs` `MelonInfo`·`PROJECT_OVERVIEW.md`·`CHANGELOG.md` `## [<버전>]`이 다르면 중단. 릴리즈 노트 = CHANGELOG 해당 항목 + 설치 안내(게임 빌드는 `AGENTS.md` 머릿말에서 읽음) + SHA256. 이미 있는 태그면 중단하므로 먼저 `docs_sync.py --next`와 `CHANGELOG.md`로 버전을 올릴 것.
- **로그:** `{GameDir}\MelonLoader\Latest.log` (정상 기동: `[Harmony] 패치 137개 모두 적용 완료`), Unity 예외는 `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log`.
  - 부팅 첫머리 `[Boot] 실행 환경: .NET …, MelonLoader …, 모드 파일 SixtarGateMod.dll (시각, 크기)`로 실제 로드된 DLL·런타임을, `[UpdateGuard]` 줄로 게임 빌드를 가른다(v2.11.54). 다른 모드가 같은 메서드를 패치하면 `[Harmony/Owners]` 경고(v2.11.53). 접두어 전체 표: [`DEBUGGING_GUIDE.md`](../03-development/DEBUGGING_GUIDE.md).
  - 창 없이 부팅만 확인하려면 `-batchmode -nographics --melonloader.hideconsole`로 띄운다(2026-12-22 확인: 패치 137개 적용·곡 검색·`Splash` 씬까지 진행됨). 소리는 나므로 볼륨 믹서에서 그 프로세스를 음소거할 것.
- **오프라인 세이브 백업:** Steam 없이 플레이한 세이브는 `{GameDir}\UserData\SixtarGateMod.OfflineSave\`, 덮어쓰기·삭제 직전 상태는 `SixtarGateMod.OfflineSave.backup\yyyy-MM-dd\`에 하루 한 번·7일(v2.11.59·v2.11.60) — 되돌리기는 게임을 끄고 복사.

## GitHub 릴리스 배포 규칙
- **GitHub 릴리스에 배포할 때는 빌드된 `.dll` 파일 자체를 릴리스 에셋으로 올린다.** zip으로 묶어 올리지 않는다.
- 여러 DLL이 필요하면 각 `.dll`을 개별 에셋으로 첨부한다. (2026-12-01 사용자 지시)
