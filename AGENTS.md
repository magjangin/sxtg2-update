# Sixtar Gate STARTRAIL IL2CPP Modding Handover & Technical Specification

> 상세 이력·시스템별 설명·전체 훅 표는 [`docs/`](docs/README.md), 현재 상태는 [`docs/CURRENT_STATUS.md`](docs/CURRENT_STATUS.md), 상세 조사 아카이브는 [`docs/03-development/HANDOVER_NOTES.md`](docs/03-development/HANDOVER_NOTES.md)를 참조하세요.

## 1. 대상 게임 정보 & 버전 고정
- **게임명:** Sixtar Gate: STARTRAIL (`Steam AppID: 1802720`)
- **Steam Build ID:** `26945073` (게임 내 표기 `Release 1 (1028)`, 2026-11-27 업데이트. 이전 기준: `26455233`, `26218612`)
  - 2026-11-30 실기 검증 완료: `tools/version_diff/check_update.ps1` 메타데이터 차이 0·`slices/` 425/425 함수 동일·`tools/sigcheck` 119/119 통과, 패치 123개 모두 적용·커스텀 곡(`il vento d'oro`, `AutoPlay=True`) 결과 화면(`Result`)까지 예외 0건(`Player.log`·`Latest.log`) 확인 및 `UpdateGuard.VerifiedBuilds` 등록 완료.
  - `.acf` `AutoUpdateBehavior=0`으로 자동 업데이트 미차단. 업데이트 시 `tools/version_diff/check_update.ps1`로 `cpp2il_out`·`slices/` diff와 패치 시그니처 대조(`tools/sigcheck`)를 확인.
- **Unity 버전:** `2022.3.50f1` (IL2CPP 메타데이터 `v31` / 31.1)
- **모드 로더:** MelonLoader 0.7.3 (.NET 6 런타임)

## 2. 런타임 백엔드 & 디컴파일/분석 경로
- **런타임 백엔드:** Unity IL2CPP (x64)
- **메타데이터 덤프:** `il2cpp_dump/` (`dump.cs`, `script.json`, `il2cpp.h`, `DummyDll/`) — `Il2CppDumper`
- **Cpp2IL DummyDll:** `cpp2il_out/` (93개 DLL, `--skip-analysis`, 빌드 `26218612`/`26455233`/`26945073` 공용 기준)
- **ilspycmd 스켈레톤:** `src_dummy/` (2,039개 `.cs` 파일)
- **Interop 어셈블리:** `{GameDir}\MelonLoader\Il2CppAssemblies\` (`Assembly-CSharp.dll` 등)

## 3. 설계 의도 및 우회 전략 (Rationale)
1. **REA 대용량 바이너리 타임아웃 우회 (`pe_slice`):** 70MB `GameAssembly.dll` 전체 대신 관심 클래스만 `pe_slice.bat`으로 분리 추출 후 Ghidra(`provider_id: "ghidra"`)로 분석.
2. **독립 "CUSTOM" 카테고리 격리:** `CategorySelectController.Categories` 및 `RhythmGameUtils.GetSelectableCategoty`에 `"CUSTOM"`을 추가하고 `TrackSelectController.GetTracks("CUSTOM")`에서만 `hwa\` 앨범을 반환해 공식 카테고리를 오염시키지 않음.
3. **오프라인 & 서버 종료 대비 (`Features/OfflineBypass.cs`, 66개 훅):** BACKND 초기화 실패 시 `HasInitialized = true`에 도달하지 못해 게임이 멈추는 문제와, BACKND 초기화 생략 시 `UnitySessionModule` 커넥터가 누락되어 곡 시작·종료가 멈추는 문제를 함께 차단(`BackEndChatServer.Initialize` 우회 포함 리뉴얼 42개 + 레거시 24개).
4. **전곡 & DLC 해금 (`Features/Unlock.cs`):** `ItemUnlockChecker`, `ItemProvideModule`, `TrackData.IsOwned`를 일괄 `true`로 오버라이드.
5. **업데이트 내성 (`Managers/PatchResilience.cs`, `PatchSignatureCheck.cs`, `LambdaTranslator.cs`, `IcfScanner.cs`, `PatchPreflight.cs`, `UpdateGuard.cs`, `BuildFingerprint.cs`, `AtomicFile.cs`):**
   - `[assembly: HarmonyDontPatchAll]` + 부팅 시 5단계 검증: ⓪ `PatchSignatureCheck`(Prefix/Postfix/Finalizer 인자와 `__0`/`__1` 위치 인자를 훅 대상 시그니처와 이름·형식으로 대조, 값/포인터 형식 불일치·없는 인자·정적 대상 `__instance`·void 대상 `__result`면 스킵, 참조 형식 불일치는 경고. 인자 형식 없는 속성 대상에 업데이트로 오버로드가 생기면 패치 인자 목록으로 맞는 오버로드가 하나일 때만 골라 직접 패치, 인자 형식을 지정한 대상이 업데이트로 없어지면 같은 이름 메서드가 하나뿐이고 패치 인자와 맞을 때만 골라 직접 패치 — 대체 해석이 하나라도 있으면 `업데이트 점검 결과`가 "정상" 대신 실기 확인 요청), ① `IcfScanner`(모든 IL2CPP 메서드 `methodPointer`를 훑어 공유 개수가 허용치를 넘으면 스킵, 미스캔 주소 `-1` 경고, `[IcfShared]` 2개), ② `PatchPreflight`(패치 메서드·호출 그래프 사전 JIT 및 필드/타입/어셈블리 토큰 검사), ③ `LambdaTranslator`(`LambdaMap.json` 1단계 캐시 + `NativeLambdaScan`/`X64Decoder` 명령 단위 레지스터 추적으로 클로저·코루틴 동적 번역), ④ `UpdateGuard`(9개 지문 키 비교 — `loaderVersion`(MelonLoader/Il2CppInterop)은 옛 기록에 없으면 건너뛰는 선택 키 + `BinaryFingerprint`로 `BuildState.txt`·`LambdaMap.json`·`IcfCounts.txt` 캐시 무효화 통일 + `[CriticalPatch]` 22개 누락 감지 + `Renewal_Play`→`Result` 예외 0건 시 `verifiedPlay` 자동 기록).
   - **기능 묶음 게이트 (2026-11-25):** 커스텀 곡 플레이 경로 필수 패치 5개(`GetTracks`·`GotoPlayScene`·번들 콜백·`MikazukiConverter.Parse`·`RecordPlayData` 차단) 중 하나라도 안 붙으면 `Core.CustomPlayReady = false` → CUSTOM 탭을 만들지 않음(반쪽 경로로 곡을 고르면 로딩에서 멈추므로). 게이트 목록은 모두 `[CriticalPatch]`여야 함(`SourceHygieneTests`).
   - `AtomicFile`로 모든 상태/캐시/설정 파일을 `.tmp` → `File.Move` 원자적 교체.
6. **성능 원칙 (IL2CPP 네이티브 호출 최소화):**
   - `new Rect`, `new Color`, `Mathf.*` 등 Unity 값 형식 헬퍼는 전부 `il2cpp_runtime_invoke` + boxing을 유발하므로 `Overlay.Rgba`/`Box` 및 `MathF`/`Math`만 사용.
   - `Overlay`는 풀링된 uGUI `Image`/`Text` 값 캐싱 및 비플레이 씬 `OnLateUpdate` 조기 반환.
   - `NoteEffects`는 기능이 켜져 있을 때만 `NoteObject.set_HeadPosition/set_NoteLength`를 동적 패치.
   - Unity 객체 `== null`도 `op_Equality` IL2CPP 호출: 매 프레임·매 노트 경로는 `is null`(관리 비교) + 경계에서만 Unity 비교(`Overlay`는 30프레임마다 캔버스 생존·화면 크기 재조회).

## 4. 핵심 후킹 타깃 요약 (전체 표: [`docs/02-systems/HOOK_TABLE.md`](docs/02-systems/HOOK_TABLE.md))
- **커스텀 카테고리/목록 (`Core.cs`):** `CategorySelectController.LoadData` (`0x605740`), `RhythmGameUtils.GetSelectableCategoty` (`0x6B72C0`), `TrackSelectController.GetTracks` (`0x617CF0`, `hwa\` 변경 감지 재스캔 지원).
- **플레이 진입 & 차트 (`Core.cs`, `Loaders/SxtgBmsConverter.cs`):** `SixtarGlobal.GotoPlayScene` (`0x7DBD20`), `<GotoPlayScene>b__12` (`0x7EB2E0`, FMOD 뱅크 조회 우회), `MikazukiConverter.Parse` (`0x7F0F20`, sxtg2 2/3자리 BMS 자동 변환).
- **곡 종료 시점 (`Core.cs`):** `FinishProcessor.Initialize` (`0x63FE10`) + `FinishProcessor.UpdatePatternTime` (`0x6401A0`, `max(album.Duration, FMOD 스트림 길이)`로 연장).
- **오디오 (`Core.cs`, `Managers/CustomAudioManager.cs`):** `SoundModuleForFMOD.Play` (`0x7E11E0`) → FMOD Core `createStream` 직접 재생 및 `Stop`/`Pause`/`Resume`/`GetTimelinePosition`/`set_CurrectionVolume`/`ChangeVolume` 연동.
- **BGA & 자켓 (`Features/CustomBga.cs`, `Features/CustomJackets.cs`):** `BackgroundUIProcessor` URL 재적용·`PlayBGA`/`PauseBGA`/`IsVideoPlayable` 대체; `TrackInfoViewer.Set`, `TrackObject.SetTrack`/`<LoadThumbnail>b__1`, `PlayLoadingManager`, `Pause.TrackInfoViewerModule`, `Result.TrackInfoModule`/`TravelBackgroundModule` 비동기/지연 자켓 적용.
- **일시정지 (`Features/PauseWatch.cs`):** `CommonPauseProcessor.Initialize` (`0x63E7C0`, 처리기 관리 참조 `_processorObj` + 포인터 기억) → 매 프레임 `_pauseTime`(0x50, ≥0 = 일시정지)을 `Marshal`로 읽어 오버레이 숨김. `DebugLog=1` 진단 로그: `Pause()` (`0x63E950`), `Pause(bool)` (`0x63EA40`), `PausePopup.Open` (`0x682450`, 세 경로 공통), `StartrailPatternPlayer.OnApplicationFocus` (`0x664030`, 씬에 플레이어 컴포넌트 4개라 `_args != null`인 것만).
- **플레이 보조 & 오버레이 (`Features/PlayAssist.cs`, `Overlay.cs`, `JudgmentBar.cs`, `KeyViewer.cs`, `NoteEffects.cs`, `CustomNoteSkin.cs`, `RandomNoteSkin.cs`, `CustomMarathon.cs`):** `JudgeProcessor.Judge`/`OnTickEvent`/`SetPressedState`, `ScoreProcessor.UpdateScore`, `PlayRecordModule.Record*`, `StartrailPatternRenderer.GetNoteObejct`/`Register`, `AttendanceController` 팝업 생략.
- **메타데이터 & 설정 (`Loaders/TrackInfoParser.cs`, `TextDecoder.cs`, `Managers/ModConfig.cs`):** `{게임}\hwa\` 스캔(`info.txt` → BMS `#TITLE`/`#ARTIST` → 폴더명), `{게임}\SaveCustomKey\config.txt` 동적 리로드(읽기 성공 후에만 수정 시각 기록), `hwa\` 변경 감지는 곡 폴더 안 파일 크기·수정 시각까지(1초 간격), 재스캔은 폴더 지문이 같은 곡을 재사용(증분), 자켓 캐시 키 = 곡 ID + 자켓 파일 크기·수정 시각.

## 5. 시도했다가 실패한 것들 (Dead Ends / Failed Attempts)
- **IL2CPP 동일 코드 접기(ICF) 미확인 패치:** 공유 주소 패치 시 엉뚱한 `this`로 실행됨 (`OpenPopup` 5192개, `SetTickData` 102개, `set_IsAutoJudge` 44개, `set_TrackEndTiming` 11개, `_Set_b__3_1` 11개 등). 반드시 `IcfScanner`/`script.json` 확인.
- **`SoundModuleForFMOD.PlayLocalSound` 사용:** 타임라인 약 3분 고정으로 긴 곡이 중간에 끊김 → FMOD Core `createStream` 사용.
- **`JudgeProcessor` 생성자 패치:** 빌드에서 호출되지 않음 → 인스턴스 메서드에서 지연 초기화.
- **IMGUI (`OnGUI`) 오버레이:** `Method unstripping failed` 발생 → uGUI 풀링 캔버스 사용.
- **자켓 PNG 동기 디코딩 (`ImageConversion.LoadImage`):** 1080p PNG당 50~100ms 스터터링 → 작업 스레드 `PngDecoder` + `TextureFromRgba`.
- **매 프레임/매 노트 훅 상시 부착:** `NoteObject.set_HeadPosition/set_NoteLength`는 필요할 때만 동적 부착/해제.
- **`AccessTools.TypeByName` 사용:** `LightProbesQueryDisposeJob`에서 `ReflectionTypeLoadException` 경고 다발 → `typeof(...)` 직접 지정.
- **`TrackObject.LoadThumbnail` 직접 패치:** `SetTrack`에 인라인되어 호출되지 않음 → `SetTrack` + `<LoadThumbnail>b__1` 사용.
- **`HarmonyInstance.PatchAll` + MelonLoader 자동 패치 중복:** 모든 훅 2회 실행 → `[assembly: HarmonyDontPatchAll]` 필수.
- **BGA URL 상대 경로:** `"file://" + 상대경로`는 `*_Data/` 기준으로 탐색 실패 → `Path.GetFullPath` 절대 경로화.
- **오프라인 우회 후 부팅만 확인:** `OfflineBypass`가 `UnitySession` 커넥터를 막아 플레이가 깨졌음 → 서버 훅 수정 후 반드시 커스텀 곡 1곡 결과 화면까지 플레이 + `Player.log` 예외 0 확인.
- **기계어 바이트 단위 스캔 & `dump.cs` 오프셋/임의 폴백 신뢰:** `dump.cs` 오프셋(`trackThumbnail` 0x48 vs 실제 0x40)이 틀릴 수 있고 클로저 소유자 오프셋을 `0x18`로 임의 추측하면 거짓 Hit 발생 → `il2cpp_field_get_offset`(실패 시 `-1` → `Inconclusive`) + `X64Decoder` 명령 단위 추적.
- **미스캔 ICF 주소 0 처리 & `JudgeProcessor` 포인터 재사용:** 부팅 ICF 스캔에 없던 동적 주소는 `-1`로 구분해 경고해야 하며, `PlayAssist.EnsureSession`의 `_currentJudgePtr`은 확정 씬 경계(`Result`/`MusicSelect`/`PlayLoading`)에서 초기화하지 않으면 다음 플레이에서 IL2CPP 포인터 재사용 시 판정바·설정이 누락됨.
- **마라톤 씬 흐름(`Loading`) 누락 & 지연 BGA의 `IsPlaying` 체크:** 실제 씬 전환은 `PlayLoading → Renewal_Play → Loading → Result`이므로 마라톤 유지 조건에 `Loading`을 포함해야 하며, `CustomBga.PlayAfter`는 `EnsureSession` 이전에도 불릴 수 있으므로 `PlayAssist.IsPlaying` 대신 `player.isActiveAndEnabled && Core.IsCustomTrackActive`로 가드.
- **판정/입력 경로 매 노트 신규 진단 훅 (`ISixtarJudgeData` 인자 등):** 네이티브 크래시 유발(원인 미확인) → 덤프 분석 없이 매 노트 훅 실험 금지.
- **매 프레임 Unity 객체 `== null` 가드:** `Overlay.Rect`/`Label`이 호출마다 `_root == null`을 보느라 키뷰어를 켜면 프레임당 약 50번 `op_Equality` IL2CPP 호출 → 관리 플래그 + 30프레임마다 확인(2026-11-23).
- **Harmony 인자 바인딩을 믿고 시그니처 변경을 방치:** Harmony는 패치 인자를 **이름으로만** 묶고 형식을 확인하지 않아, 업데이트로 `int`→`long`처럼 값 형식이 바뀌어도 패치가 붙은 뒤 첫 호출에서 잘못된 값·크래시가 남. `PatchPreflight`(사라진 멤버)와 ICF 검사로는 안 잡힘 → `PatchSignatureCheck`(부팅) + `tools/sigcheck`(오프라인). `ResolveMethod`의 이름·개수 대체 경로도 이제 `[Harmony/Resolve]` 경고를 남김(전에는 조용히 대체).
- **`tools/release.ps1`의 네이티브 stderr 오판 (2026-11-23):** Windows PowerShell 5.1에서 출력을 `2>&1`/파이프로 받으면 `git push`의 정상 stderr(`To https://…`)가 `ErrorActionPreference=Stop` 아래 예외가 되어, 태그는 원격에 올라갔는데 "푸시 실패"로 로컬 태그를 지움 → `Invoke-Native`는 함수 안에서 `Continue`로 두고 종료 코드로만 판정. 같은 증상이면 `git ls-remote --tags origin v<버전>`으로 확인 후 `gh release create`만 다시.
- **필수 패치가 빠져도 기능 입구(CUSTOM 탭)를 열어 둠 (2026-11-25 이전):** 업데이트로 `GotoPlayScene`/번들 콜백 패치만 빠져도 탭이 생겨 곡을 고르면 로딩 화면에서 멈춤 → 기능 묶음이 모두 붙었을 때만 입구를 연다(`PatchResilience.MissingOf`).
- **인터롭 필드 읽기를 매 노트 경로에서 사용:** `note._tickData` 같은 참조 필드 읽기는 호출마다 `il2cpp_field_get_offset` + 새 래퍼(GC 핸들)를 만듦 → 오프셋을 한 번 구해 `Marshal.ReadIntPtr`(`NoteEffects.TickPointer`).
- **실패 결과를 기억하지 않는 매 프레임 생성 경로 (2026-11-25):** `JudgmentBar` 모양 스프라이트는 원시 업로드가 막히면 null인데 기억하지 않아 프레임마다 RGBA 버퍼를 다시 만들었음 → 실패 상태(`MediaOverrideManager.RawUploadAvailable`)를 먼저 확인. 같은 이유로 동기 자켓 경로는 진행 중인 비동기 해독(`IsLoading`)을 먼저 확인.
- **기증 곡을 이름 하나로만 찾기 (2026-11-25 이전):** `"Starting Point"`가 없으면 목록 첫 곡을 그대로 써서 `TryCast<TrackData>` 실패 시 속성 없는 커스텀 곡이 조용히 생김 → `Core.PickTemplate`(TrackData 우선, 대체 시 경고).
- **변경 감지 지문에 폴더 수정 시각 사용 (2026-11-26 이전):** Windows는 하위 폴더 시각을 부모 폴더 색인에 늦게 반영해, `GetDirectories()`로 얻은 값과 새로 연 값이 다름(실측 약 1ms) → 스캔과 탭 진입 확인의 지문이 어긋나 불필요한 재스캔. 지문은 파일 이름·크기·수정 시각만(`Managers/HwaStamp.cs`), 두 계산 경로는 한 곳에서.
- **설정값을 int 점수 계산에 그대로 곱하기 (2026-11-26 이전):** 큰 `MaxScore`에서 double→int 변환이 넘쳐 음수 점수 → `ScoreMath`(상한 10억, int 포화).
- **메타데이터 정규화 시 일반 문자열에도 5개 정규식 무조건 실행 (2026-11-26 이전):** 특수 아포스트로피류·전각 공백이 없는 일반 곡명에도 정규식 5개가 실행되어 대량 스캔 시 병목 → Fast-Path 분기 추가.
- **판정바 만료 틱을 매 프레임 RemoveRange로 삭제 (2026-11-27 이전):** 매 프레임 `Array.Copy`가 일어나 메모리 대역폭 낭비 → 활성 인덱스 전진 및 16개 이상 모였을 때 일괄 정리.
- **BMS 변환 시 무제한 해상도(resolution) 확장 (2026-11-27 이전):** 분모 최소공배수가 커지면 마디당 거대 char[] 할당 → `MaxResolution = 3072` 상한 설정.
- **일시정지를 `CommonPauseProcessor.Pause` 훅으로만 감지 (2026-11-27):** Esc 입력 람다 `<SetInput>b__27_0`이 `Pause()` 본문을 인라인으로 품고 있어 훅을 안 거침 → 메뉴가 열려도 판정바·키뷰어가 남음. 경로를 쫓지 말고 상태 필드(`_pauseTime`)를 읽을 것.
- **종료 시(`OnDeinitializeMelon`) FMOD 핸들 해제 (2026-11-27 이전):** 커스텀 곡 재생 중 창을 닫으면 FMOD가 이미 정리되는 중이라 `Sound.release`가 coreclr 접근 위반 크래시(덤프 `%LOCALAPPDATA%\CrashDumps`) → 종료 중엔 FMOD를 부르지 않고 관리 목록만 비움(`CustomAudioManager.ForgetAll`).
- **"곡 시작 시 저절로 일시정지"를 모드 버그로 단정:** 게임 원래 동작으로, 곡 시작 전(`_startTime < 0`) 창 포커스를 잃으면 `Started`에 `StartAndPause`를 걸어 시작 즉시 일시정지함. `[Pause] 창 포커스 잃음 (곡 시작 전=True)` 로그로 구분.
- **기타:** `pe_slice` 네임스페이스 필수(`SixtarGate.BMSConverter`), `Cpp2IL`은 `< NUL` 리디렉션 필수, `AllTracks` 직접 주입 금지, 게임 실행 중 `Mods\SixtarGateMod.dll` 잠금.

## 6. 빌드, 테스트 및 배포 경로
- **프로젝트:** `mod/SixtarGateMod.csproj` (`<GameDir>`은 환경변수 `SIXTAR_GAME_DIR` 또는 `mod/Directory.Build.props.user`로 오버라이드, 기본 `H:\steam\steamapps\common\Sixtar Gate STARTRAIL`)
- **빌드 & 자동 배포:**
  ```powershell
  dotnet build mod/SixtarGateMod.csproj
  ```
  - 빌드 후 `$(GameDir)\Mods\`가 있으면 `SixtarGateMod.dll`을 자동 복사함(게임 실행 중 잠겨 있으면 경고만 출력). 복사 생략 시 `-p:SkipDeploy=true`.
- **순수 모듈 단위 테스트 (게임 DLL 불필요, 13개 파일 120건, GitHub Actions CI `ubuntu-latest` .NET 8 Release 연동, CI는 이어서 `tools/bodycheck`도 실행):**
  ```powershell
  dotnet test tests/SixtarGateMod.Tests/SixtarGateMod.Tests.csproj
  ```
- **모드 본체 net6 컴파일 검사 (게임 DLL 불필요, CI 연동):** `dotnet run --project tools/bodycheck -c Release` (`--self-test`로 검사기 자체 확인, `--interop <Il2CppAssemblies>`로 로컬 전체 검사). .NET 7+ API·모드 내부 오타를 잡고 게임 인터롭에 걸린 오류는 거름. 게임 API 검사는 못 함 → [`BUILD_AND_DEPLOY.md`](docs/03-development/BUILD_AND_DEPLOY.md).
- **기계어 대조 오프라인 시험 (`GameAssembly.dll` 필요):**
  ```powershell
  dotnet run --project tools/lambdascan -- "<게임>\GameAssembly.dll" [caplens.txt]
  ```
- **패치 시그니처 오프라인 대조 (Release 빌드 + 게임 `Il2CppAssemblies` 필요, 종료 코드 1 = 부팅 시 건너뛰어질 패치 있음):**
  ```powershell
  dotnet run --project tools/sigcheck -- [mod/bin/Release/net6.0/SixtarGateMod.dll] [게임 폴더]
  ```
  빌드 `26945073` 기준(2026-11-28~30): 통과 119, 오류 0, 경고 0, 대상 미확인 4. 이전 빌드 `26455233` 기준(2026-11-23): 통과 114, 오류 0, 경고 0, 대상 미확인 4(LambdaTranslator 클로저 콜백 — IL2CPP 런타임 필요, 모두 `Il2CppObjectBase __instance`만 받음), 오버로드로 고름 0, 바뀐 시그니처로 고름 0.
- **릴리즈 (`tools/release.ps1`, 게임 설치 PC에서 실행 — 빌드에 게임 DLL이 필요해 GitHub Actions에서는 불가):**
  ```powershell
  .\tools\release.ps1            # 버전 일치 확인 + Release 빌드 + 단위 테스트 + sigcheck → dist\SixtarGateMod-v<버전>.zip, 노트 초안
  .\tools\release.ps1 -Publish   # 위 + main=origin/main·깨끗한 트리 확인 → 태그 v<버전> 푸시 → gh release create
  ```
  버전 기준은 csproj `<Version>`이며 `Core.cs` `MelonInfo`·`CHANGELOG.md` `## [<버전>]`이 다르면 중단. 릴리즈 노트 = CHANGELOG 해당 항목 + 설치 안내(게임 빌드는 1절에서 읽음) + SHA256. 이미 있는 태그면 중단하므로 먼저 세 곳의 버전을 올릴 것.
- **로그:** `{GameDir}\MelonLoader\Latest.log` (정상 기동: `[Harmony] 패치 123개 모두 적용 완료`), Unity 예외는 `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log`.
