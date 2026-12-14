# Sixtar Gate STARTRAIL IL2CPP Modding Handover & Technical Specification

> 상세 이력·시스템별 설명·전체 훅 표는 [`docs/`](docs/README.md), 현재 상태는 [`docs/CURRENT_STATUS.md`](docs/CURRENT_STATUS.md), 상세 조사 아카이브는 [`docs/03-development/HANDOVER_NOTES.md`](docs/03-development/HANDOVER_NOTES.md)를 참조하세요.

## 1. 대상 게임 정보 & 버전 고정
- **게임명:** Sixtar Gate: STARTRAIL (`Steam AppID: 1802720`)
- **Steam Build ID:** `26945073` (게임 내 표기 `Release 1 (1028)`, 2026-11-27 업데이트. 이전 기준: `26455233`, `26218612`)
  - 2026-11-30 실기 검증 완료: `tools/version_diff/check_update.ps1` 메타데이터 차이 0·`slices/` 425/425 함수 동일·`tools/sigcheck` 119/119 통과, 패치 123개 모두 적용·커스텀 곡(`il vento d'oro`, `AutoPlay=True`) 결과 화면(`Result`)까지 예외 0건(`Player.log`·`Latest.log`) 확인 및 `UpdateGuard.VerifiedBuilds` 등록 완료.
  - `.acf` `AutoUpdateBehavior=0`으로 자동 업데이트 미차단. 업데이트 시 `tools/version_diff/check_update.ps1`로 `cpp2il_out`·`slices/` diff와 패치 시그니처 대조(`tools/sigcheck`)를 확인.
  - Steam이 새 빌드 적용을 기다리는 중이면(`TargetBuildID` ≠ `buildid`, 또는 `StateFlags` 업데이트 필요·진행 비트 — v2.10.3부터 일시 중지·내려받기·적용 중도 포함) 부팅 로그에 `[UpdateGuard] Steam이 게임 업데이트(빌드 N)를 기다리고 있습니다`가 뜬다(v2.6.8, `Managers/SteamManifest.cs`). `StateFlags`에 파일 누락·손상 비트(32/128)가 있으면 다음 실행·검증 때 최신 빌드로 바뀔 수 있다는 경고도 뜬다(v2.10.3) — 그때는 게임 폴더부터 백업.
- **Unity 버전:** `2022.3.50f1` (IL2CPP 메타데이터 `v31` / 31.1)
- **모드 로더:** MelonLoader 0.7.3 (.NET 6 런타임)

## 2. 런타임 백엔드 & 디컴파일/분석 경로
- **런타임 백엔드:** Unity IL2CPP (x64)
- **메타데이터 덤프:** `il2cpp_dump/` (`dump.cs`, `script.json`, `il2cpp.h`, `DummyDll/`) — `Il2CppDumper`
- **Cpp2IL DummyDll:** `cpp2il_out/` (93개 DLL, `--skip-analysis`, 빌드 `26218612`/`26455233`/`26945073` 공용 기준)
- **ilspycmd 스켈레톤:** `src_dummy/` (2,039개 `.cs` 파일)
- **Interop 어셈블리:** `{GameDir}\MelonLoader\Il2CppAssemblies\` (`Assembly-CSharp.dll` 등)

## 3. 설계 의도 및 우회 전략 (Rationale)

> 원문 전체는 [docs/handover/rationale.md](docs/handover/rationale.md)로 옮겼습니다 (2026-12-01, 무손실 분리).

## 4. 핵심 후킹 타깃 요약 (전체 표: [`docs/02-systems/HOOK_TABLE.md`](docs/02-systems/HOOK_TABLE.md))
- **커스텀 카테고리/목록 (`Core.cs`):** `CategorySelectController.LoadData` (`0x605740`), `RhythmGameUtils.GetSelectableCategoty` (`0x6B72C0`), `TrackSelectController.GetTracks` (`0x617CF0`, `hwa\` 변경 감지 재스캔 지원).
- **플레이 진입 & 차트 (`Core.cs`, `Loaders/SxtgBmsConverter.cs`, `Loaders/GameBmsNormalizer.cs`):** `SixtarGlobal.GotoPlayScene` (`0x7DBD20`), `<GotoPlayScene>b__12` (`0x7EB2E0`, FMOD 뱅크 조회 우회), `MikazukiConverter.Parse` (`0x7F0F20`, sxtg2 2/3자리 BMS 자동 변환). 넘기기 직전에 `GameBmsNormalizer`가 게임 `BMSConverter`(`0x7EDB00`)가 거부하거나 잘못 읽는 줄(BGM `01`, 변박 `02`, 같은 채널의 둘째 줄, 빈칸·들여쓰기 등)을 같은 시각으로 다시 씀(v2.11.47·v2.11.51) — 오프라인 검증만, **실기 미확인**.
- **곡 종료 시점 (`Core.cs`):** `FinishProcessor.Initialize` (`0x63FE10`) + `FinishProcessor.UpdatePatternTime` (`0x6401A0`, `max(album.Duration, FMOD 스트림 길이)`로 연장).
- **오디오 (`Core.cs`, `Managers/CustomAudioManager.cs`):** `SoundModuleForFMOD.Play` (`0x7E11E0`) → FMOD Core `createStream` 직접 재생(MP3 본곡은 `ACCURATETIME`으로 VBR 길이·재개 위치 정확화, 프리뷰 제외 — v2.10.7) 및 `Stop`/`Pause`/`Resume`/`GetTimelinePosition`/`set_CurrectionVolume`/`ChangeVolume` 연동.
- **BGA & 자켓 (`Features/CustomBga.cs`, `Features/CustomJackets.cs`):** `BackgroundUIProcessor` URL 재적용·`PlayBGA`/`PauseBGA`/`IsVideoPlayable` 대체; `TrackInfoViewer.Set`, `TrackObject.SetTrack`/`<LoadThumbnail>b__1`, `PlayLoadingManager`, `Pause.TrackInfoViewerModule`, `Result.TrackInfoModule`/`TravelBackgroundModule` 비동기/지연 자켓 적용.
- **일시정지 (`Features/PauseWatch.cs`):** `CommonPauseProcessor.Initialize` (`0x63E7C0`, 처리기 관리 참조 `_processorObj` + 포인터 기억) → 매 프레임 `_pauseTime`(0x50, ≥0 = 일시정지)을 `Marshal`로 읽어 오버레이 숨김. `DebugLog=1` 진단 로그: `Pause()` (`0x63E950`), `Pause(bool)` (`0x63EA40`), `PausePopup.Open` (`0x682450`, 세 경로 공통), `StartrailPatternPlayer.OnApplicationFocus` (`0x664030`, 씬에 플레이어 컴포넌트 4개라 `_args != null`인 것만).
- **플레이 보조 & 오버레이 (`Features/PlayAssist.cs`, `Overlay.cs`, `JudgmentBar.cs`, `KeyViewer.cs`, `NoteEffects.cs`, `CustomNoteSkin.cs`, `RandomNoteSkin.cs`, `CustomMarathon.cs`, `AttendancePopup.cs`):** `JudgeProcessor.Judge`/`OnTickEvent`/`SetPressedState`, `ScoreProcessor.UpdateScore`, `PlayRecordModule.Record*`(`RecordAdventurePlayData` 포함), `StartrailPatternRenderer.GetNoteObejct`/`Register`, `AttendanceController` 팝업 생략.
- **오프라인 보존 & 해금 (`Features/OfflineBypass.cs`, `Features/Unlock.cs`):** BACKND 45개(`BackEndChatServer.Connect*` 포함) + Steam/FSForSteam 7개(`SteamRemoteStorage` → `UserData\SixtarGateMod.OfflineSave\` 로컬 리다이렉트(`Managers/OfflineSaveStore.cs`, v2.6.2), `SteamApps.IsDlcInstalled`, `SteamUtils.get_SteamUILanguage`, `FSForSteam.InitializeSteamWorks`) + 레거시 24개 (총 76개), 해금 8개(`ItemProvideModule.GetItems`, `TrackLoader.FindHideTracks`, `ContentsCheckerForSteam.IsContentOwned` 포함) — v2.6.0 추가 훅은 오프라인 검증 완료(**실기 미확인**).
- **메타데이터 & 설정 (`Loaders/TrackInfoParser.cs`, `TextDecoder.cs`, `Managers/ModConfig.cs`):** `{게임}\hwa\` 스캔(`info.txt` → BMS `#TITLE`/`#ARTIST` → 폴더명), `{게임}\SaveCustomKey\config.txt` 동적 리로드(읽기 성공 후에만 수정 시각 기록), `hwa\` 변경 감지는 곡 폴더 안 파일 크기·수정 시각까지(1초 간격), 재스캔은 폴더 지문이 같은 곡을 재사용(증분), 자켓 캐시 키 = 곡 ID + 자켓 파일 크기·수정 시각. 커스텀 곡 ID 판정은 `HwaScan.IsCustomTrackId`(접두어 `CUSTOM_`) 한 곳(v2.10.5).

## 5. 시도했다가 실패한 것들 (Dead Ends / Failed Attempts)

> 원문 전체는 [docs/handover/dead-ends.md](docs/handover/dead-ends.md)로 옮겼습니다 (2026-12-01, 무손실 분리).

## 6. 빌드, 테스트 및 배포 경로
- **프로젝트:** `mod/SixtarGateMod.csproj` (`<GameDir>`은 환경변수 `SIXTAR_GAME_DIR` 또는 `mod/Directory.Build.props.user`로 오버라이드, 기본 `H:\steam\steamapps\common\Sixtar Gate STARTRAIL`)
- **빌드 & 자동 배포:**
  ```powershell
  dotnet build mod/SixtarGateMod.csproj
  ```
  - 빌드 후 `$(GameDir)\Mods\`가 있으면 `SixtarGateMod.dll`을 자동 복사함(게임 실행 중 잠겨 있으면 경고만 출력). 복사 생략 시 `-p:SkipDeploy=true`.
- **순수 모듈 단위 테스트 (게임 DLL 불필요, 29개 테스트 파일 657건, GitHub Actions CI `ubuntu-latest` .NET 8 Release 연동, CI는 이어서 `tools/bodycheck`·`dumpdiff`(+ `--self-test`: 업데이트 점검 [2b] 새 서버·Steam 의존 멤버 거르기)·`lambdascan` 빌드도 실행, MelonLoader와 같은 **세계화 고정 모드**(`InvariantGlobalization`)로 실행 — 게임 안에서 `CultureInfo.Current*`는 늘 고정 문화권(v2.7.8)):**
  ```powershell
  dotnet test tests/SixtarGateMod.Tests/SixtarGateMod.Tests.csproj
  ```
- **모드 본체 net6 컴파일 검사 (게임 DLL 불필요, CI 연동):** `dotnet run --project tools/bodycheck -c Release` (`-- --self-test`로 검사기 자체 확인, `-- --interop <Il2CppAssemblies>`로 로컬 전체 검사). .NET 7+ API·모드 내부 오타를 잡고 게임 인터롭에 걸린 오류는 거름. 게임 API 검사는 못 함 → [`BUILD_AND_DEPLOY.md`](docs/03-development/BUILD_AND_DEPLOY.md).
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
  버전 올리기·문서 수치는 `python -I tools/docs_sync.py --bump X.Y.Z`(낮은 버전 거부, v2.7.9), `--check --trx <결과.trx>`로 문서 테스트 건수를 실제 실행 건수와 대조(CI·`release.ps1`).
  버전 기준은 csproj `<Version>`이며 `Core.cs` `MelonInfo`·`CHANGELOG.md` `## [<버전>]`이 다르면 중단. 릴리즈 노트 = CHANGELOG 해당 항목 + 설치 안내(게임 빌드는 1절에서 읽음) + SHA256. 이미 있는 태그면 중단하므로 먼저 세 곳의 버전을 올릴 것.
- **로그:** `{GameDir}\MelonLoader\Latest.log` (정상 기동: `[Harmony] 패치 137개 모두 적용 완료`), Unity 예외는 `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log`.
  - 부팅 첫머리 `[Boot] 실행 환경: .NET …, MelonLoader …, 모드 파일 SixtarGateMod.dll (시각, 크기)`로 실제 로드된 DLL·런타임을, `[UpdateGuard]` 줄로 게임 빌드를 가른다(v2.11.54). 다른 모드가 같은 메서드를 패치하면 `[Harmony/Owners]` 경고(v2.11.53). 접두어 전체 표: [`DEBUGGING_GUIDE.md`](docs/03-development/DEBUGGING_GUIDE.md).
- **오프라인 세이브 백업:** Steam 없이 플레이한 세이브는 `{GameDir}\UserData\SixtarGateMod.OfflineSave\`, 덮어쓰기·삭제 직전 상태는 `SixtarGateMod.OfflineSave.backup\yyyy-MM-dd\`에 하루 한 번·7일(v2.11.59·v2.11.60) — 되돌리기는 게임을 끄고 복사.

---

## GitHub 릴리스 배포 규칙

- **GitHub 릴리스에 배포할 때는 빌드된 `.dll` 파일 자체를 릴리스 에셋으로 올린다.** zip으로 묶어 올리지 않는다.
- 여러 DLL이 필요하면 각 `.dll`을 개별 에셋으로 첨부한다. (2026-12-01 사용자 지시)

---

## 주제별 상세 문서 (`docs/handover/`)

> 아래 문서는 매 세션 자동 로드되지 않습니다. 해당 작업을 하기 전에 직접 읽으세요.

| 문서 | 내용 | 언제 읽는가 |
|---|---|---|
| [rationale.md](docs/handover/rationale.md) | 설계 의도 및 우회 전략 (Rationale) | 우회 전략의 이유를 알아야 할 때 |
| [dead-ends.md](docs/handover/dead-ends.md) | 시도했다가 실패한 것들 (Dead Ends) | 새 접근을 시도하기 전 — **수정 전 반드시 확인** |
