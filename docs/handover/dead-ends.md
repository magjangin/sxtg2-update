# Sixtar Gate STARTRAIL-unity-il2cpp — 시도했다가 실패한 것들 (Dead Ends)

> `AGENTS.md`에서 2026-12-01에 분리한 원문입니다 (내용 무손실, 상대 링크만 `../../` 기준으로 보정). 허브: [AGENTS.md](../../AGENTS.md)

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
- **Steam 매니페스트를 정규식 한 줄로 `buildid`만 읽기 (2026-12-06 이전):** 업데이트를 받았지만 적용 전인 상태(`TargetBuildID` ≠ `buildid`)를 몰랐고, `Directory.GetParent("…\게임\")`는 끝 구분자 때문에 한 단계 덜 올라가 `steamapps`를 잘못 잡을 수 있었음 → 순수 모듈 `SteamManifest`(v2.6.8). 그 뒤에도 `File.ReadAllText`(쓰기 공유 안 함)로 읽어, Steam이 게임 실행 때 매니페스트를 고쳐 쓰는 순간과 겹치면 빌드 확인 전체가 예외로 끝났음 → 공유 읽기·재시도, 끝내 못 읽으면 바이너리로 판별(v2.8.4).
- **부팅 초기화 단계를 한 `try` 없이 나열 (2026-12-06 이전):** 한 단계 예외가 `OnInitializeMelon`을 끝내 Harmony 패치(오프라인 우회 포함)가 하나도 안 붙은 채 게임이 뜰 수 있었음 → `RunBootStep` 단계별 격리(v2.6.8).
- **임시 파일 → `File.Move` 단발 교체 (2026-12-06 이전):** 백신·색인·클라우드 동기화·편집기가 대상 파일을 잠깐 열면 공유 위반으로 세이브/설정 저장이 그 한 번 사라짐 → 일시 실패만 짧게 재시도, 세이브·설정은 디스크 플러시(v2.6.8).
- **게임 메서드 안 Postfix/매 프레임 Prefix를 격리 없이 두기:** 업데이트로 IL2CPP 속성 접근이 깨지면 예외가 게임 메서드로 새어 씬 초기화가 끊기거나 프레임마다 `Player.log`가 넘침 → `try` + `Core.WarnOnce`(v2.6.1·v2.6.6·v2.7.0).
- **`CultureInfo.CurrentUICulture`/`CurrentCulture`로 OS 언어·지역 판정 (v2.6.2~v2.7.6):** MelonLoader .NET 런타임은 `System.Globalization.Invariant=true`(`MelonLoader\net6\MelonLoader.runtimeconfig.json`)라 문화권이 늘 고정 문화권(이름 `""`, ANSI 1252)이다. 그래서 Steam 미실행 시 언어는 늘 `"english"`였다 → Windows API(`GetUserDefaultUILanguage`, `GetACP`)로 직접 읽기(v2.7.3 `TextDecoder`, v2.7.7 언어). 단위 테스트 러너는 고정 모드가 아니라 테스트로는 잡히지 않는다.
- **진단 경고를 원인 확인 없이 "게임 업데이트"로 단정 (v2.6.0~v2.11.49):** 출석 코루틴이 state 3을 안 거치면 "상태 머신 번호가 바뀌었을 수 있음" 경고를 냈지만, `BlockSave=1`이면 모드 자신(`OfflineBypass`)이 출석표를 null로 줘서 게임이 state 2에서 정상 종료하는 것이었음 → 게임을 켤 때마다 오경보(2026-12-12 로그 확인, 게임 빌드는 그대로 `26945073`). 경고를 띄우기 전에 원본 코드의 정상 종료 경로(`MoveNext` 역어셈블)와 모드 자신의 우회가 만드는 상태를 먼저 대조할 것.
- **기타:** `pe_slice` 네임스페이스 필수(`SixtarGate.BMSConverter`), `Cpp2IL`은 `< NUL` 리디렉션 필수, `AllTracks` 직접 주입 금지, 게임 실행 중 `Mods\SixtarGateMod.dll` 잠금.
- **문서의 "변박 반영"을 게임 동작으로 믿기 (2026-12-12 이전):** 채널 `02`는 모드의 곡 길이 계산에만 반영됐고, 게임 변환기는 `02`를 아예 몰라 `KeyNotFoundException`으로 차트를 거부했다(곡 전체 1노트). BGM `01`도 같다. 실제로 쓰던 곡들이 두 채널을 안 써서 드러나지 않았다 → `GameBmsNormalizer`(v2.11.47).
- **채널 19·5x 줄이 있으면 무조건 게임 형식으로 판정 (v2.3.5~v2.11.47):** 편집기에 남은 빈 줄(`#00119:00`) 하나로 sxtg2 차트 전체의 레인이 어긋났다 → 값이 있는지와 채널 16 사용 여부를 함께 본다(v2.11.48).
- **main 커밋에도 CI `cancel-in-progress` 적용 (v2.11.45 이전):** 연속 푸시에서 앞 커밋의 검사가 취소돼 검증되지 않은 릴리즈가 생겼다 → main은 커밋마다 별도 그룹, PR만 취소(v2.11.45).
- **게임 입력을 모드가 다듬은 값으로 검사 (v2.11.47~v2.11.50):** `GameBmsNormalizer`가 `Trim`한 줄로 "게임이 읽을 수 있음"을 판정해, 빈칸까지 값으로 읽는 게임에서 깨지는 차트를 통과시켰다 → 게임이 받는 글자 그대로(`GameSeesSameData`) 비교한다(v2.11.51). 무작위 시험도 기대값을 깨끗한 차트로 따로 만들어 대조해야 잡힌다(예외가 안 나는지만 보던 시험은 통과했다).
- **릴리즈했으니 게임에도 들어갔다고 여기기 (v2.11.2~v2.11.54):** `release.ps1`의 Release 빌드는 `-p:SkipDeploy=true`라 게임 `Mods\`를 건드리지 않는다. 2026-12-12에는 v2.11.49까지 게시했는데 `Mods\`에는 v2.11.1이 있어, 그 사이 개선이 하나도 안 들어간 로그를 보고 있었다 → `release.ps1`이 `Mods\` DLL이 다르면 경고, `-Deploy`로 넣기(v2.11.55), 부팅 로그 `[Boot] 실행 환경 … 모드 파일 …(시각, 크기)`로 실제 로드된 DLL 확인(v2.11.54).
- **문서에 로그 문구를 기억으로 적기 (v2.11.63):** 오타 키 경고를 `[ModConfig] …`로 적었지만 실제 접두어는 `[Config]`였고, 전수 대조하니 `DEBUGGING_GUIDE.md` 표의 `[OfflineGuard]`도 코드에 없었다(실제 `[OfflineBypass]`) → 문구는 코드에서 복사하고, `SourceHygieneTests.LogPrefixesInDocsAndCodeAgree`가 양방향 대조(v2.11.64).
- **테스트 소스에 xUnit 속성 이름을 문자열로 쓰기:** `tools/docs_sync.py`는 테스트 건수를 `[Fact]`+`[InlineData]` 줄로 정적 집계하고 `[MemberData]`·`[ClassData]` 글자가 보이면 집계 불가로 멈춘다. 문자열 `"[MemberData]"`에도 걸려 `--bump`가 실패했다(v2.11.64) → `"[" + "MemberData]"`처럼 쪼개 쓴다.
- **오프라인 세이브를 원자적 교체만으로 안전하다고 여기기 (v2.11.58 이전):** 원자적 교체는 쓰다 끊겨도 깨지지 않게 할 뿐, 게임이 잘못된 값을 정상적으로 쓰거나 지우면 이전 세이브는 사라진다(Steam Cloud와 합치지 않아 되돌릴 곳이 없음) → 덮어쓰기·삭제 직전 날짜별 백업 7일(v2.11.59·v2.11.60).
