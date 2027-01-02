# 변경 이력

형식은 [Keep a Changelog](https://keepachangelog.com/ko/1.1.0/)를 따르고, 버전은 `mod/SixtarGateMod.csproj`의 `<Version>`입니다. 상세 기록은 `docs/CURRENT_STATUS.md`와 `docs/03-development/REVIEW_*.md`.

## [2.19.3] - 2027-01-02

10회차 풀코스 리팩토링·안정성·성능 보강(재실행) 결과입니다. 플레이 동작과 패치 대상·시그니처는 그대로입니다.

### 리팩토링
- `Core.OnSceneWasLoaded`의 씬 분류·커스텀 흐름 이탈·세션 포인터 초기화 규칙을 순수 모듈 `Managers/SceneFlow.cs`로 분리했습니다.
- `RandomNoteSkin`의 프리팹 접미사(`_red`/`_gate`)·이펙터 이름 분류를 순수 모듈 `Features/NoteSkinNames.cs`로 분리했습니다.
- `PatchResilience.Accessors`의 Expression 트리 컴파일·캐시 중복을 `GetOrCompileGetter`·`CompilePropertySetter`·`CompileSingleArgAction`·`TryCompilePropertyCopy` 헬퍼로 통합했습니다.
- `PatchResilience.ApplyAllPatches`의 요약·느린 패치 로깅을 `LogPatchSummary`·`LogSlowestPatches`로 분리하고 고정 배열 할당으로 정리했습니다.
- `LambdaTranslator.NativeScan`의 `ChooseByNativeBody`·`TranslateClosureCallback`·`TranslateMethodInType`을 `ChooseSingleOrFallback`·`ResolveOwnerGetter`·`MarkOwnerLookupUnverified`·`SelectMethodOnType` 헬퍼로 분리했습니다.
- `PatchSignatureCheck`의 인자 검사(`CheckParameter`)와 숫자 문자열 판별(`IsAllAsciiDigits`) 헬퍼를 분리했습니다.
- `tools/lambdascan/Program.cs`의 인자 파싱·PE 헤더 해석·RVA 슬라이싱을 헬퍼 함수로 분리했습니다.
- `SourceHygieneDocsTests`의 정적 정규식 생성에 `HygieneRegexTimeout`(5초)을 명시했습니다.

### 수정 · 성능 · 결정론 보강
- `Overlay.Begin`에서 화면 크기(`Screen.width`/`height`)가 0 이하일 때 기존 해상도를 유지하고, `Overlay.DestroySprite`의 텍스처 참조·파괴 예외 격리를 보강했습니다.
- `IcfScanner.Prepare`의 빈 `gameRoot` 가드와 `Scan` 딕셔너리 초기 용량 예약을 추가했습니다.
- `TextDecoder.TryDecodeFallbackCodePages`에서 중복 코드 페이지의 불필요한 재디코딩을 무할당으로 건너뛰도록 정리했습니다.
- `HwaScan`의 `FindNamedFile`·`FindFirstByExtension`에 `null`/빈 확장자 가드를 추가하고 `StampOf` 빈 경로 검사를 보강했습니다.
- `TrackInfoParser.CountKnownNativeKeys`에서 ASCII 전용 키의 `Substring` 할당을 생략하고, `PatchPreflight.Opcodes` 사전 초기 용량(256)을 예약했습니다.
- `tools/version_diff/Program.cs`의 DLL 파일 열거 순서를 `OrdinalIgnoreCase` 정렬로 고정했습니다.

### 테스트 · 확인
- `SceneFlowTests`(16건)·`NoteSkinNamesTests`(15건)·`PatchSignatureCheckTests` 경계 테스트(1건) 추가 (총 36개 테스트 파일 **854건** 통과).
- 오프라인 빌드·단위 테스트 검증(이번 회차 실기 게임 실행 점검은 미실시): Release 빌드(`mod`·`tests`·`dumpdiff`·`lambdascan`) 경고 0·오류 0, `sigcheck`(통과 133·오류 0·경고 0·런타임대조필요 6), `bodycheck` + `--self-test`, `dumpdiff --self-test`, Python/PowerShell 구문 검사, `docs_sync.py --check --trx` 통과.

## [2.19.2] - 2027-01-02

10회차 풀코스 리팩토링·안전성 보강 결과입니다. 플레이 동작과 패치 대상·시그니처는 그대로입니다.

### 리팩토링
- `PngDecoder` 행 처리·픽셀 확장을 `Loaders/PngDecoder.Rows.cs`로 분리하고 8/16/1·2·4비트 확장과 `WritePalettePixel`을 정돈했습니다.
- `ModConfig.Apply`를 `ApplyPlay`·`ApplyJudgmentBar`·`ApplyKeyViewer`·`ApplyNoteEffects`·`ApplyLaneCover`·`ApplySmokeTestOverride`로 분리했습니다.
- `CustomTrackManager`에서 차트 정규화(`BuildNormalizedChartText`), 틀 추출(`HoistTemplate`), 난이도 배열 생성(`BuildLevelArrays`)을 헬퍼로 분리했습니다.
- `MediaOverrideManager`의 7-튜플 디코딩 결과를 `DecodeOutcome` 구조체로 바꾸고 `UploadRawSprite`·`ReleaseOldJacketFlags`·`DestroyQuietly`를 분리해 `CustomNoteSkin`·`JudgmentBar`와 정리 로직을 공유했습니다.
- `CustomNoteSkin`(`DecodeSingleFile`·`TryCreateSpriteFromDecoded`)과 `CustomJackets`(`IsCurrentRowTrack`)의 중복을 정리했습니다.
- `UpdateGuard`의 순수 판정·문구·빌드 조회·첫 줄 추출을 `Managers/UpdateGuardText.cs`로, `CustomMarathon`의 씬 흐름·셔플·카운트다운·배너 포맷을 `Features/MarathonLogic.cs`로 분리했습니다.
- `tools/sigcheck/Program.cs`의 토큰 검사·예외 언래핑 중복을 헬퍼로 통합하고, `LambdaTranslator.CacheAndReflection.cs`·`IcfCacheFile.cs` 캐시 저장 `StringBuilder` 초기 크기를 예약했습니다.
- `SourceHygieneTests`의 정적 정규식에 5초 타임아웃을 명시했습니다.

### 수정 · 보강
- `OfflineSaveStore.SanitizeName`의 긴 이름 절단 경계에서 UTF-16 서로게이트 쌍이 갈라지지 않도록 가드했습니다.
- `SmokeTest`의 `playtest-notes.txt` 저장을 `AtomicFile.WriteAllLines`로 바꾸고 `Begin` 상태 초기화 및 `OnSceneLoaded(string?)` null 가드를 추가했습니다.
- `CustomTrackManager.LoadChartText`의 차트 캐시 경로 비교를 대소문자 무시(`OrdinalIgnoreCase`)로 통일했습니다.

### 테스트 · 확인
- `UpdateGuardTextTests`(11건)·`MarathonLogicTests`(15건)·`OfflineSaveStoreTests` 서로게이트 경계(1건) 추가 (총 34개 테스트 파일 **822건** 통과).
- 오프라인 빌드·단위 테스트 검증(이번 회차 실기 게임 실행 점검은 미실시): Release 빌드 경고 0·오류 0, `sigcheck`(통과 133·오류 0·경고 0·런타임대조필요 6), `bodycheck`, `dumpdiff --self-test`, `lambdascan` 빌드, Python/PowerShell 구문 검사, `docs_sync.py --check --trx` 통과.

## [2.19.1] - 2027-01-02

### 수정
- BMS 머리줄의 이름과 값 사이가 전각 공백(　)이나 줄바꿈 없는 공백이면 그 줄을 못 읽던 것을 고쳤습니다.

### 내부
- 판정바의 세로·가로 자리 계산을 `JudgmentBarFrame`으로 모으고 시험을 붙였습니다(보이는 자리는 그대로).
- 훅 사전 점검의 IL 읽기를 나눴습니다.

### 확인
- 이 버전으로 게임을 켜서 확인했습니다. 시험 곡의 노트 183개가 모두 최고 판정이고 시각 오차는 최대 0.004ms입니다. 시험 795개 통과. 손으로 직접 친 판정은 확인하지 않았습니다.

## [2.19.0] - 2027-01-02

### 추가
- 무인 점검(스모크 테스트)을 모드 안에 합쳤습니다. `config.txt`에서 `SmokeTest=1`로 두고 게임을 켜면 소리 없이 커스텀 곡 하나를 자동 연주해 결과 화면까지 가 보고, 로그에 `[SmokeTest] PASS` 또는 `FAIL`을 남깁니다. 기본은 꺼짐이고, 꺼져 있으면 훅도 붙지 않습니다. 켜져 있는 동안 기록은 저장되지 않습니다.
- 점검할 때 `Mods`에 잠깐 넣던 도우미 모드(`zz_playtest.dll`)는 없앴습니다.

### 변경
- 설정 파일 형식이 7로 올랐습니다. 처음 켤 때 값은 그대로 두고 `SmokeTest` 항목만 더해지며, 이전 파일은 `config.txt.bak`으로 남습니다.

### 확인
- 이 버전으로 게임을 켜서 확인했습니다. 시험 곡은 노트 183개가 모두 최고 판정이고 시각 오차는 최대 0.004ms, 시험 곡 없이 켰을 때는 실제 곡(513노트)이 결과 화면까지 갔습니다. 시험 785개 통과.
- 같은 날 나온 2.18.18의 변경을 모두 담고 있습니다.

## [2.18.18] - 2027-01-02

전수 점검(2회차 수정 + 잔여 파일·도구 점검) 결과입니다. 플레이 동작은 그대로입니다.

### 수정
- `ModConfigParser.IsDisabledChallengeValue`가 전각 숫자·문자(`０`, `ｏｆｆ`, `０,０`, `ｆａｌｓｅ`)도 비활성 값으로 인식하도록 정규화해, 이미 꺼진 전각 설정 때문에 부팅마다 `config.txt`를 불필요하게 다시 쓰던 문제를 수정했습니다.
- `LambdaTranslator.TryBindCachedCoroutine`에서 `<>1__state` 상태 필드가 없을 때 `WarnIfUnverified`가 함께 실행되어 `_unverifiedCount`가 중복 증가하거나 잘못된 기계어 경고 문구가 나오던 문제를 수정했습니다.
- `CustomMarathon.TryContinue`가 결과 화면 밖에서 호출될 때 일부 필드만 지우던 것을 `Abort()` 호출로 통일해 `_startingNext`·`DivertingMusicSelect`·`_banner` 잔여 상태를 방지했습니다.
- `tools/release.ps1`의 `AGENTS.md` Steam Build ID 정규식이 현재 문구 형식(날짜·이전 빌드 병기)에서도 `` `27780741` (Release 1 (1028)) ``을 정확히 읽도록 보정했습니다.

### 리팩토링
- `OfflineBypass.RankingAndSession.cs`의 `BackEndChatServer.Connect`/`ConnectLobby`/`ConnectPlay` Prefix 중복 로직을 훅별 `_warned` 플래그를 유지한 채 `ShouldAllowChatConnect` 도우미로 통합했습니다.
- `CustomNoteSkin.ApplyCustom`의 중복 내부 `try/catch`를 제거하고(호출자 `Postfix`가 같은 `_applyWarned`로 격리), `Core.PlayPatches.cs` `SixtarGlobal_GotoPlayScene_Patch.Prefix`의 중첩 블록 들여쓰기를 정리했습니다.
- `LambdaTranslator.CacheAndReflection.cs` `FieldRegex`에서 `CacheRegexTimeout` 상수를 재사용했습니다.

### 확인
- `ModConfigParserTests.ResetChallengeLines_TreatsFullWidthDisabledValuesAsAlreadyOff` 추가 (단위 테스트 785건 통과).
- Release 빌드 경고 0·오류 0, `sigcheck`(통과 133·오류 0·경고 0·런타임대조필요 6), `bodycheck`, `dumpdiff --self-test`, Python/PowerShell 구문 검사 통과.
- 게임 실행 검증은 본 회차에서 미수행(v2.18.17 기준 빌드 `27780741` 실기 검증 이력 유지).

## [2.18.17] - 2027-01-02

리팩토링 중심이며 플레이 동작은 그대로입니다.

### 리팩토링
- 람다 훅이 게임 함수를 찾을 때 쓰는 기계어 해석기(`X64Decoder`)를 긴 조건문 대신 옵코드 표(`X64Decoder.Tables`)로 바꿨습니다.
- 모드 본문 점검 도구 `tools/bodycheck`를 STARGAZER와 같은 파일로 합치고, 게임마다 다른 값만 `BodyCheckConfig.cs`에 남겼습니다. 두 쪽에 따로 들어가 있던 점검이 이제 양쪽에서 모두 돕니다.

### 확인
- 해석기를 이전 코드와 견줬습니다. 명령 조합 3,255만 개, 실제 게임 기계어 1,953만 곳, 빈 함수 판별 2,000만 건 모두 결과가 같습니다.
- 시험 784개와 `sigcheck`(훅 133개, 오류 0) 통과.

## [2.18.16] - 2027-01-01

곡 정보 파일을 더 너그럽게 읽습니다. 플레이 동작은 그대로입니다.

### 개선
- 같은 곡 폴더를 다른 커스텀 차트 모드와 함께 쓸 수 있게, `info.txt`의 이름표를 일곱 모드가 같은 목록으로 읽습니다. 이름표와 값 사이에 `=`·`＝`도 쓸 수 있습니다.

### 리팩토링
- 곡 정보 해석(`TrackInfoParser.ParseLines`)을 `TrySplitLine`·`IsOtherCredit`으로, 분기 목적지 읽기(`NativeLambdaScan`)를 표 모양으로, 노트 효과 해제·훅 사전 점검의 긴 함수를 단계별로 나눴습니다.

### 확인
- 글자·곡 정보·채보 무작위 입력 100,000건을 이전 버전과 견줘 결과가 같습니다. 시험 784개(3개 추가) 통과.

## [2.18.15] - 2027-01-01

리팩토링 중심이며 플레이 동작은 그대로입니다.

### 리팩토링
- 설정 색 읽기(`ModConfigParser.TryParseRgba`)를 색 이름 표와 `TryParseHexRgba`·`TryParseCommaRgba`로, `Core.OnLateUpdate`를 `HideOverlayOnce`·`DrawOverlay`로 나눴습니다.
- 람다 이름 대조(`LambdaTranslator`)와 멤버 찾기(`PatchResilience.Accessors`)의 긴 함수를 단계별로 나눴습니다.

### 확인
- 색·설정·채보 입력 200,152건을 이전 버전과 견줘 결과가 같습니다. 시험 781개, `sigcheck` 통과 133·오류 0.

## [2.18.14] - 2026-12-31

### 리팩토링
- `BmsControlFlow.cs`의 100줄 넘는 분기 처리 함수를 `BranchState` 클래스로 나눴습니다. `#RANDOM`·`#IF`·`#SWITCH`를 읽는 결과는 그대로입니다(이전 버전과 제어 구문 6,000개, 실제·무작위 채보 1,500여 개를 견줘 차이 0). 여덟 모드가 namespace만 다른 같은 파일을 씁니다.

## [2.18.13] - 2026-12-31

### 리팩토링
- **로더·매니저 긴 메서드 헬퍼 분리 (`HwaScan`·`GameBmsNormalizer`·`TextDecoder`·`UpdateGuard`·`PatchResilience`·`LambdaTranslator`):** `CollectAlbumSlots`/`AddAlbumEntry`, `ScanState`/`ScanLine`/`ScanNoteChannelData`, `TryDecodeFallbackCodePages`/`ShouldOverrideHeldDecode`, `LogSteamManifestWarnings`/`VerifyManifestAgainstBinary`, `TryCollectCustomTargetMethods`/`ReadHarmonyPatchAttribute`, `ResolveCurrentBuildFingerprint`/`LoadCacheOrReset` 헬퍼를 분리했습니다.
- **중복 로직·매직 상수 통합 (`ModConfigParser`·`ModConfig`·`BuildFingerprint`·`AtomicFile`·`SteamManifest`):** `SplitLines` 헬퍼로 4개 중복 줄 분리 호출을 통합하고, `BuildFingerprint`의 PE/메타데이터/FNV-1a 상수와 `AtomicFile` 공유 읽기 기본값(`DefaultReadAttempts`, `DefaultReadRetryDelayMs`, `WriteBufferSize`)을 명명된 상수로 통합했습니다.

### 수정 · 개선
- **안정성·생존 가드·정리 경로 보강 (`CustomBga`·`Overlay`·`MediaOverrideManager`):** `StartPlayer`/`HasEnded`/`PauseBGA`에 `player.Pointer != IntPtr.Zero` 생존 가드를 추가하고, `Overlay.MakeSprite`에 텍스처 크기·생성 null 가드를 추가했으며, 원시 텍스처 업로드 실패 시 정리 `Destroy`를 예외 격리했습니다.
- **업데이트 내성·진단 강화 (`PatchResilience.Accessors`·`PatchSignatureCheck`):** `ResolvePropertySetter` 및 `FindPropertyCore`의 속성 탐색에서 `AmbiguousMatchException`을 격리·경고하고, `CompareResult`의 포인터 불일치 진단 메시지를 `Compare`와 일관되게 통일했습니다.
- **성능·할당 최적화 (`HwaScan`·`UpdateGuard`·`OfflineSaveStore`):** `HwaScan.ReadFolderSlot`의 중간 `List<string>` 할당을 제거하고, `OfflineSaveStore.SanitizeName`에서 유효한 이름은 `ToCharArray` 없이 통과시키며, `UpdateGuard`의 `GameAssembly` 크기/시각 로그에 `CultureInfo.InvariantCulture`를 명시했습니다.
- **인코딩·I/O 경계 보강 (`ModConfigParser`·`OfflineSaveStore`):** `ModConfigParser.SplitLines`에 단독 CR 정규화를 적용하고, `OfflineSaveStore.PruneBackups`의 디렉터리 열거에 `IOException`/`UnauthorizedAccessException` 가드를 추가했습니다.

### 테스트
- `ModConfigParser.SplitLines`(단독 CR·CRLF·LF), `PatchSignatureCheck` `__result` 포인터 불일치 진단, `OfflineSaveStore.SanitizeName` 고속 경로 및 없는 백업 폴더 `PruneBackups` 단위 테스트 3건을 추가했습니다(총 781건).

## [2.18.12] - 2026-12-31

### 리팩토링
- **매니저·패치 준비 단계 분리 (`UpdateGuard`·`PatchResilience`·`PatchSignatureCheck`·`LambdaTranslator`):** `BuildPatchVerdict`/`FindMatchingBinaryBuild`, `PrepareSinglePatch`/`HasSignatureMismatch`, `CheckPositionalParameter`/`CheckNamedParameter`, `TryBindCachedCoroutine` 헬퍼를 분리해 긴 메서드와 중첩 분기를 정리했습니다.
- **매직 상수·중복 상수 통합 (`AtomicFile`·`ModConfig`·`CustomMarathon`):** 재시도 간격 `RetryStepMs`, 기본 점수 `DefaultMaxScore`, 키뷰어 기본 색 상수, 마라톤 결과 배너 크기/위치 상수 및 `IsPlayFlowScene` 헬퍼로 통합했습니다.

### 수정 · 개선
- **안정성·생존 가드 보강 (`CustomNoteSkin`·`CustomAudioManager`·`MediaOverrideManager`):** `TryComputeFolderStamp`로 일시 I/O 실패 시 이전 스탬프를 유지하고, `GetCorrectionVolume`의 비유한 값(`NaN`/`Infinity`)을 `1f`로 방어하며, 자켓 폴백 경로 null 가드를 보강했습니다.
- **업데이트 내성·진단 강화 (`PatchResilience.Accessors`·`LambdaTranslator.NativeScan`·`UpdateGuard`):** `CreatePropertyCloner` 실패 로그에 실제 속성 이름을 표시하고, `SafeReadableBytes`의 주소 계산을 `ulong` 오버플로 안전 연산으로 바꿨으며, `UpdateGuard` 주석의 로더 버전 표기를 최신화했습니다.
- **성능·할당 최적화 (`GameBmsNormalizer`·`LambdaTranslator.CacheAndReflection`):** BPM/STOP 채널의 `"00"` 빈칸을 `Substring` 할당 전에 스킵하고, 5x 롱노트 상쇄 검사를 무할당 `AllZero`로 바꿨으며, `SortByOrdinal`의 문자열 결합 할당을 제거했습니다.
- **인코딩·플랫폼 경계 일관화 (`TextDecoder`·`ModConfig`·`AtomicFile`):** `DecodeNormalized`를 통해 설정 마이그레이션에서도 NFD→NFC 조합과 단독 CR 정규화를 동일하게 적용하고, `AtomicFile.ReadAllTextShared`에 단독 CR 정규화를 추가했습니다.

### 문서 · 릴리스 도구
- 4개 언어 `README`의 확인된 빌드 ID 목록에 `27780741`을 반영하고, `tools/release.ps1` 릴리스 노트 설치 안내의 MelonLoader 버전을 `0.7.5`로 맞췄습니다.

### 테스트
- 단독 CR 캐시 읽기, `DecodeNormalized`(NFD+CR), `"00"` 빈 토큰 스킵·5x 롱노트 상쇄, 위치 인자 범위 초과·알 수 없는 `__` 특수 인자 경고 단위 테스트 4건을 추가했습니다(총 778건).

## [2.18.11] - 2026-12-31

### 리팩토링
- **파서·변환기·정규화기·디코더 긴 메서드 분리 (`Loaders/`):** `SxtgBmsConverter.Convert`/`NormalizeValueWidth`, `GameBmsNormalizer.Normalize`/`Rebuild`, `BmsParser.BuildTimeMapper`, `TextDecoder.Decode`를 역할별 도우미 메서드로 나눴습니다.
- **패치·미디어·판정바·노트스킨 긴 메서드 분리 (`Managers/`, `Features/`):** `PatchResilience.ApplyAllPatches`/`ResolveDeclaredTargets`, `MediaOverrideManager.LoadAsync`, `JudgmentBar.Draw`, `CustomNoteSkin.EnsureLoadedCore`, `PatchSignatureCheck.CheckMethod`를 단계별 도우미 메서드로 나눴습니다.
- **중복 코드 및 공통 유틸 통합:** `TextDecoder.TryDecodeStrict` 재사용, `Overlay.DestroySprite` 공통화, `SxtgBmsConverter.IsAsciiAlphaNum`/`CompareMeasureFracSeq` 공유로 중복 코드를 제거했습니다.

### 수정 · 개선
- **훅별 1회 경고 플래그 분리 (`CustomBga`·`CustomJackets`·`NoteEffects`·`PlayAssist`·`CustomAudioManager`):** 여러 훅이 하나의 `_hookErrorLogged` 플래그를 공유해 동시 장애 시 첫 번째 예외만 남던 문제를 각 훅별 독립 `_warned` 플래그로 고쳤습니다.
- **생존 가드 보강:** `RandomNoteSkin.EnsureCatalog`의 `prefab.name ?? ""` 및 `CustomNoteSkin.ApplyCustom`의 `note.gameObject?.name ?? "?"` null 가드를 추가했습니다.
- **성능·정규식 최적화:** `LambdaNames.StateMachineOrdinal` 정규식에 `RegexOptions.Compiled`를 추가하고, `GameBmsNormalizer.WriteRebuiltLines`의 `#MMMCC:` 헤더 작성을 `SxtgBmsConverter.AppendMeasureChannelHeader`로 통합해 마디×채널별 `ToString` 할당을 없앴습니다.
- **파일 I/O 방어 강화:** `AtomicFile.ReadAllTextShared`에 `TextDecoder.MaxTextBytes` 크기 상한 가드를 추가하고, `AtomicFile.IsTransient`에서 비일시 예외 `EndOfStreamException`을 제외했으며, `OfflineSaveStore.SanitizeName`에 `TextNormalizer.Compose` NFC 정규화를 적용했습니다.

### 테스트
- BOM 5종 디코딩, NFD→NFC 세이브명 정규화, `#MMMCC:` 헤더 포맷, `(Measure, Frac, Seq)` 정렬, `EndOfStreamException` 비일시 판정 단위 테스트 8건을 추가했습니다(총 774건, Linux·`InvariantGlobalization` 호환).

## [2.18.10] - 2026-12-30

12월 30일 게임 업데이트를 확인된 빌드로 등록했습니다. 플레이 동작은 그대로입니다.

### 변경
- **새 게임 빌드 `27780741` 등록 (`Managers/UpdateGuard.cs`):** 업데이트 뒤 나오던 "확인하지 않은 빌드" 안내가 사라집니다. 이전 빌드와 비교해 클래스·함수 목록 차이가 0줄이고, 모드가 쓰는 함수 425개의 내용도 모두 같습니다.
- 게임 업데이트 비교 도구(`tools/version_diff/check_update.ps1`)가 새 빌드의 클래스 목록을 스스로 뽑습니다. 전에는 MelonLoader가 남긴 옛 목록이 있어야 했습니다.

### 리팩토링
- 196줄짜리 PNG 읽기 함수를 단계별로 나눴습니다(`Loaders/PngDecoder.cs`). 색 형식·비트 수·필터를 섞고 일부는 망가뜨린 그림 3,000개를 네 가지 크기로 읽어 고치기 전과 결과가 모두 같습니다.

### 검증
- **게임에서 확인(2026-12-30, MelonLoader 0.7.5):** 새 빌드 `27780741`에서 시험 곡을 자동 연주해 PASS(노트 183개, 시각 오차 최대 0.004ms, 최고 판정이 아닌 노트 0개).

## [2.18.9] - 2026-12-29

플레이 동작은 그대로이고, 코드 구조만 정리한 버전입니다.

### 리팩토링
- 곡 목록용 채보 읽기를 헤더 읽기와 마디 데이터 읽기로 나눠 `Loaders/BmsParser.Reading.cs`로 옮겼습니다. 무작위 채보 3,000개, 일부러 망가뜨린 채보 1,500개, 설치된 실제 채보 29개에서 고치기 전과 결과가 모두 같습니다.
- 설정 숫자를 읽는 같은 코드 세 벌을 `TryParseValue` 하나로 합쳤습니다(`Managers/ModConfigParser.cs`).

### 검증
- **게임에서 확인(2026-12-29):** 시험 곡을 자동 연주해 PASS(노트 183개, 시각 오차 최대 0.004ms, 놓침 0).

## [2.18.8] - 2026-12-29

### 개선
- **정지(`#STOP`)와 변속이 아주 많은 채보를 여는 시간 단축 (`Loaders/GameBmsNormalizer.cs`):** 노트마다 앞의 정지를 처음부터 다시 더하던 것을 누적 합과 이분 탐색으로 바꿨습니다. 500마디 전체에 정지와 변속을 채운 시험 채보에서 변환이 9.8초 → 0.09초입니다. 보통 채보는 원래 1초도 걸리지 않아 체감 차이가 없습니다.

### 테스트
- 정지 640개가 있는 채보의 노트 시각을 따로 계산한 값과 맞추는 시험을 추가했습니다(총 766건). 무작위 채보 6,000개와 설치된 실제 채보 44개에서 고치기 전과 결과가 글자까지 같습니다.
- **게임에서 확인(2026-12-29):** 시험 곡 자동 연주 PASS(183노트, 시각 오차 최대 0.004ms). 정지가 아주 많은 채보를 여는 시간은 게임 밖에서만 쟀습니다.

## [2.18.7] - 2026-12-28

### 수정
- **`#RANDOM`/`#IF`·`#SWITCH` 분기가 있는 채보에서 모든 분기의 노트가 한꺼번에 들어가 겹치던 문제 (`Managers/CustomTrackManager.cs`):** 게임이 분기를 모르고 모든 줄을 읽으므로 이제 모드가 한 분기만 남긴 차트를 넘기고, 곡 길이도 같은 분기로 잽니다. 이제 1번 분기(`#SETRANDOM n`·`#SETSWITCH n`이면 n번)만 읽어 매번 같은 차트가 나옵니다. 분기를 푸는 `BmsControlFlow.cs`는 리듬게임 모드 여덟 곳이 같은 파일을 씁니다.

### 테스트
- 모든 분기를 곡 길이에 넣는 것을 고정하던 시험을 새 규칙으로 바꿨습니다(총 765건). 무작위로 만든 분기 구조 20만 개를 따로 계산한 답과 맞춰 모두 같았고, 짝이 깨진 입력 30만 개에서 예외가 없었습니다. 설치된 곡에는 분기가 있는 채보가 없어 지금 곡은 달라지지 않습니다.

## [2.18.6] - 2026-12-27

### 수정
- **맥에서 압축한 곡의 한글이 깨지던 문제 (`Loaders/TextNormalizer.cs`):** 맥은 한글을 자모로 풀어(`ㅂㅗㅁ`) 저장해, 폴더 이름으로 만든 제목이 깨져 보이고 `제목` 같은 낱말을 알아보지 못했습니다. 읽을 때 한 글자로 합칩니다.
- **설정값의 전각 숫자와 쉼표 소수점 (`Managers/ModConfigParser.cs`):** 일본어·한글 입력 상태로 적은 `１`·`０．６`과 `0,6`이 다른 커스텀 모드처럼 숫자로 읽힙니다. 전에는 경고를 남기고 기본값을 썼습니다.

### 테스트
- `TextNormalizerTests` 추가(총 765건). `string.Normalize`는 게임 안의 .NET에서 아무것도 바꾸지 않으므로 쓰지 말 것(클래스 설명 참고).

## [2.18.5] - 2026-12-27

> 같은 `info.txt`·`config.txt`를 커스텀 모드 일곱 곳의 해석기에 읽혀 결과가 갈리는 곳을 찾았습니다. 설치된 곡 정보는 고치기 전과 결과가 모두 같습니다.

### 수정
- **한국어·일본어 옛 인코딩의 곡 정보가 중국어 글자로 깨지던 문제 (`Loaders/TextDecoder.cs`):** Windows의 기본 코드 페이지가 UTF-8(65001)인 PC에서는 CP949·Shift-JIS `info.txt`가 늘 GBK로 "오류 없이" 풀렸습니다. 이제 풀었을 때 `곡 제목`·`歌名`·`曲名` 같은 아는 키가 나오는 쪽을 먼저 고릅니다. 중국어·일본어 Windows에서 영문 키만 쓴 파일은 예전 순서 그대로입니다.
- **위에 적은 원곡·앨범·자켓 크레딧이 곡 제목·아티스트 자리를 차지하던 문제 (`Loaders/TrackInfoParser.cs`):** `원곡 아티스트`, `Original Title`, `앨범 제목` 같은 줄은 무시합니다.
- **설정 파일의 켜기/끄기 낱말과 구분자를 다른 커스텀 모드와 맞춤 (`Managers/ModConfigParser.cs`):** 모드마다 받는 낱말이 달라, 한 모드에서 되던 `사용`·`켬`·`启用` 같은 값이 다른 모드에서는 기본값으로 돌아갔습니다. 이제 일곱 모드가 같은 낱말 목록을 쓰고, `AutoPlay: 1`과 전각 `＝`·`：`도 읽습니다.

### 테스트
- `TextDecoderTests.PickInfoCodePage_ChoosesByContent`, `TrackInfoParserTests.ParseLines_IgnoresCreditsOfOtherWorks`, `ModConfigParserTests.ParseBool_AcceptsWordsTheOtherModsAccept`·`ResetChallengeLines_AlsoResetsColonLines` 추가(총 748건).

## [2.18.4] - 2026-12-27

> 겹치지 않는 게이트를 여러 채널에 흩어 놓고 줄 순서를 섞은 채보 48,000개로 찾았습니다. 실제 커스텀 곡 31개의 곡 길이는 고치기 전과 모두 같습니다.

### 수정
- **맞닿은 게이트·롱노트가 있으면 곡 길이가 짧게 계산되던 문제 (`Loaders/BmsParser.cs`):** 앞 게이트(롱노트)가 끝나는 자리에서 다음 것이 시작하고 파일에서 시작 줄이 끝 줄보다 위에 있으면, 마지막 끝 표시를 짝 없는 것으로 보고 곡 길이에서 뺐습니다. 음원이 채보보다 짧은 곡은 마지막 게이트가 끝나기 전에 플레이가 끝날 수 있었습니다. v2.18.3이 변환기에 넣은 규칙(같은 자리에서는 끝을 먼저)을 길이 계산에도 적용했습니다.

### 테스트
- `BmsParserTests.Parse_BackToBackLongs_SongLengthIgnoresLineOrder` 추가(총 715건).

## [2.18.3] - 2026-12-27

> 같은 뜻의 채보를 줄 순서·줄바꿈·주석·빈 줄 등 10가지로 바꿔 쓴 3,226개를 읽혀 결과가 갈리는 곳을 찾았습니다. 공식 채보 2,415개는 고치기 전과 결과가 모두 같습니다.

### 수정
- **맞닿은 OPEN 게이트가 통째로 빠지던 문제 (`Loaders/SxtgBmsConverter.cs`):** 앞 게이트가 닫히는 바로 그 위치에서 다른 채널이 다음 게이트(`04`)를 열면, 파일에서 시작 줄이 끝 줄보다 위에 있을 때 뒤 게이트를 "시작이 두 번"으로 보고 버렸습니다. 이제 같은 위치에서는 열려 있는 게이트를 먼저 닫아, 줄 순서와 상관없이 둘 다 나옵니다.
- **CR 하나로 줄을 나눈 파일을 빈 곡으로 읽던 문제 (`Loaders/TextDecoder.cs`):** 옛 맥 형식(`\r`만 쓰는) 채보·곡 정보는 파일 전체가 한 줄로 읽혀 BPM 150, 노트 0개가 됐습니다. 읽는 자리 한 곳에서 `\n`으로 바꿉니다. CRLF·LF 파일은 손대지 않습니다.

### 테스트
- `SxtgBmsConverterTests.Convert_BackToBackOpenGates_KeepBothInAnyLineOrder`, `TextDecoderTests.NormalizeLoneCarriageReturns_SplitsOldMacFiles_KeepsOthersAsIs` 추가(총 713건).

## [2.18.2] - 2026-12-26

> 10회차 심층 풀코스 점검(최소 침습). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 711건, `bodycheck`, `sigcheck` 통과 133, `docs_sync --check --trx`). 실기 검증 완료 구역(5종 공유 `HudMotion.cs`, 판정·싱크·오디오 수식, `#BPMMAX`/`#BPMMIN` 선행 제거 규칙, 오프라인 우회 경로) 무변경 보존.

### 수정
- **BMS 파서·정규화 경계값 (`Loaders/GameBmsNormalizer.cs`, `Loaders/BmsParser.cs`):**
  - `GameBmsNormalizer.Normalize`에서 1자리 채널 `02`(`#00002:2` 등)를 실제로 변환할 때 `unknown.Add(2)` 조건(`data.Length >= 2`) 때문에 `"마디 길이(채널 02) ..."` 사유가 빠지고 `"모양 정리"`로 기록되던 문제를 수정했습니다.
  - `BmsParser.Parse`의 `#TITLE`·`#ARTIST` 헤더 구분자에 전각 공백(`\u3000`)도 허용했습니다.
- **로케일·문화권 무관성 (`Loaders/TrackInfoParser.cs`, `Managers/OfflineSaveStore.cs`):**
  - `TrackInfoParser`의 나머지 정규식 2종(`RegexPrefix`, `RegexMultipleSpaces`)에 `RegexOptions.CultureInvariant`를 추가하고, `text.Contains("  ")`에 `StringComparison.Ordinal`을 명시했습니다.
  - `OfflineSaveStore.SanitizeName`의 축약 해시 포맷 `Fnv1a(filename).ToString("x8")`에 `CultureInfo.InvariantCulture`를 명시했습니다.
- **경로·곡 ID 비교 일관성 (`Managers/SteamManifest.cs`, `Features/CustomJackets.cs`):**
  - `SteamManifest.SteamAppsDir`에서 비-Windows 환경(`Path.VolumeSeparatorChar != ':'`)에서도 Windows 드라이브 단독 경로(`"C:"`, `"C:\\"`)를 안전하게 거부하도록 `:` 검사를 보강했습니다.
  - `CustomJackets`의 목록 썸네일·지연 자켓 재적용(`ApplyListThumbnail`, `ReapplyJacket`) 곡 ID 비교를 `FindAlbum`·`TrackInfoViewer_Set_Patch`와 동일하게 `StringComparison.OrdinalIgnoreCase`로 통일했습니다.

### 테스트
- `GameBmsNormalizerTests.SingleDigitMeasureLength_ReportsScaleConversionReason`, `BmsParserTests.Parse_TitleAndArtistSupportFullWidthSpaceSeparator`, `SteamManifestTests.SteamAppsDir_RejectsWindowsDriveOnlyPath`(3건) 추가(총 711건).

## [2.18.1] - 2026-12-26

> 10회차 심층 풀코스 점검(최소 침습). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 706건, `bodycheck`, `sigcheck` 통과 133, `docs_sync --check`). 실기 검증 완료 구역(5종 공유 `HudMotion.cs`, 판정·싱크·오디오 수식, BGA 경로 인코딩 분기) 무변경 보존.

### 수정
- **BMS 파서 경계값 (`Loaders/GameBmsNormalizer.cs`, `Loaders/BmsParser.cs`, `Loaders/SxtgBmsConverter.cs`):**
  - `GameBmsNormalizer.ReadBpmHeader`에서 확장 BPM 키(`sep is 6 or 7`)가 영숫자인지(`IsAlphaNumSpan`) 검증해 `#BPM-+ 120` 같은 비영숫자 키가 정의 사전에 들어가지 않도록 `BmsParser`·`SxtgBmsConverter`와 규칙을 통일했습니다.
  - `BmsParser` 채널 `03` 16진 BPM 파싱을 `NumberStyles.HexNumber`에서 공백을 허용하지 않는 `NumberStyles.AllowHexSpecifier`로 강화해 `GameBmsNormalizer`와 일치시켰습니다.
  - `SxtgBmsConverter.StopKeyLength`에서 빈 슬롯 키(`#STOP00`/`#STOP000`)를 `0`으로 반환하도록 수정해 3자리 차트에서 유효한 2자리 `#STOP01`과 `#STOP000`이 섞여 있을 때 채널 `09` 폭 판정이 3자리로 오인되지 않도록 했습니다.
- **문화권 무관 정규식 (`Loaders/TrackInfoParser.cs`):** `IgnoreCase` 정규식 3종(`RegexOClock`, `RegexRockNRoll`, `RegexContractions`)에 `RegexOptions.CultureInvariant`를 추가했습니다.
- **예외 격리 및 맨 `catch` 정리 (`Features/CustomNoteSkin.cs`, `Features/KeyViewer.cs`, `Features/PlayAssist.cs`, `Managers/UpdateGuard.cs`):** `CustomNoteSkin`의 폴더 지문 계산·스프라이트 생성 예외를 필터·디버그 로그로 정리하고, 나머지 맨 `catch` 4곳에 `Exception` 명시 및 사유 주석을 보강했습니다.

### 테스트
- `GameBmsNormalizerTests.ReadBpmHeader_IgnoresNonAlphaNumExtendedKey`, `BmsParserTests.Parse_Stop000DoesNotForceThreeCharStopWidth`, `SxtgBmsConverterTests.StopKeyLength_IgnoresZeroSlotKeys` 3건 추가(총 706건).

## [2.18.0] - 2026-12-26

> 10회차 풀코스(마이크로 인터랙션 강화). 단위 테스트 703/703, `Release` 빌드 0경고·0오류, `docs_sync --check` 통과.

### 추가 / 개선
- **키뷰어 탭 하이라이트 (`Features/HudMotion.cs`):** 키를 누른 첫 순간을 홀드 유지 단계(`KeySteps = 8`)보다 선명한 `TapSteps = 10`(흰빛 강조)으로 띄운 뒤 `TapSeconds = 0.05s` 동안 `KeySteps`로 가라앉힙니다. (`StepWhileHeld` 추가, `KeyMix` 확장, `KeyGlow.Step` 갱신)
- **판정바 평균 마커 선명도 (`Features/HudMotion.cs`, `Features/JudgmentBar.cs`):** 최근 판정 오차의 흔들림(MAD) 기반 `OffsetTrend.Tightness`(0..1)를 추가해 평균 마커의 밝기에 은은하게 반영합니다(`0.72 + 0.28 * Tightness`). 틱 위치는 움직이지 않습니다.
- **명시적 초기화 (`Reset()`):** `OffsetTrend`·`SteadyGlow`·`KeyGlow`에 `Reset()` 메서드를 추가하고 `JudgmentBar.Reset()`·`KeyViewer.ResetBindings()`에서 명시적으로 호출합니다.
- **5개 레포 공통 `HudMotion.cs` 해시 일치:** `GRC2`·`sxtg2`와 `namespace` 외 바이트 단위 동일 구현.

### 테스트
- `HudMotionTests`에 `StepWhileHeld_SettlesFromTapToHold`, `OffsetTrend_TightnessAndReset`, `SteadyGlowAndKeyGlow_ResetClearsState` 3건 추가 및 `KeyGlow_PressIsInstant_ReleaseDropsAtOnceThenFades`·`KeyMix_EndsAreExact` 갱신(총 703건).

## [2.17.0] - 2026-12-25

> 단위 테스트 700/700, `bodycheck` 통과. 게임 안 자동 점검 `PASS`: 노트 183개, 시각 오차 최대 0.004ms, 최고 판정이 아닌 노트 0개.

### 추가
- **정확한 판정이 이어질 때의 빛:** 가장 높은 판정이 이어질수록 판정바의 0ms 기준선 뒤가 은은하게 밝아집니다. 24개쯤 이어지면 가장 밝고, 빗나간 판정이 나면 바로 줄며, 1.5초 동안 판정이 없으면 서서히 사라집니다. 번쩍이지 않고, 기준선·판정 틱의 위치와 판정 자체는 그대로입니다. 판정바를 끄면 함께 꺼집니다.
- 계산은 `Features/HudMotion.cs`의 `SteadyGlow`에 있고 GRC2·sxtg2·PLATiNA·PIU 모드와 같은 파일을 씁니다.

## [2.16.0] - 2026-12-25

> 풀코스 10회차. `Release` 빌드 0경고·0오류, xUnit 699건, `bodycheck`, `sigcheck`(통과 133), `docs_sync --check` 통과. 게임(`tools/playtest`)에서 시험 곡 자동 연주 통과: 노트 183개, 시각 오차 최대 0.004ms. 화면 갈무리로 평균 표시를 확인. 직접 친 키의 반응은 확인하지 않음.

### 추가
- **최근 판정 평균 표시:** 판정바 바깥쪽 가장자리의 작은 흰 표시가 최근 판정이 빠른 쪽인지 늦은 쪽인지를 부드럽게 따라갑니다. 판정이 4개 쌓이면 나타나고, 1.5초 동안 판정이 없으면 서서히 사라집니다. 어두운 테두리가 있어 밝은 배경에서도 보입니다. 판정 틱의 위치와 판정 자체는 그대로이고, 판정바를 끄면 함께 꺼집니다.
- 계산은 `Features/HudMotion.cs`의 `OffsetTrend`에 있고 GRC2·sxtg2·PLATiNA·PIU 모드와 같은 파일을 씁니다.

### 점검
- 시각을 아는 무작위 차트 430곡에서 2ms를 넘는 차이 없음, 실제 채보 44곡은 v2.15.0과 결과가 같음, 망가뜨린 차트 300곡과 19만 노트 차트에서 예외·멈춤 없음.

## [2.15.1] - 2026-12-24

> 10회차 풀코스 전수 점검(최소 침습). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 697건, `docs_sync --check`). 실기 검증 완료 영역(Do-Not-Touch: v2.15.0 판정바·키뷰어 반응, `Overlay`, `PlayAssist`, `OfflineBypass`, `CustomAudioManager`, `NoteEffects`)은 무변경 보존.

### 수정
- **BMS 범위 명령·빈 정지 키 경계 (`Loaders/SxtgBmsConverter.cs`, `Loaders/BmsParser.cs`, `Loaders/GameBmsNormalizer.cs`):**
  - `SxtgBmsConverter.IsBpmRangeCommand`가 `IsWavCommand`와 동일하게 `#BPMMAX`/`#BPMMIN` 뒤 토큰 경계(공백 또는 줄 끝)를 확인하도록 보강해 `#BPMMAX1` 같은 확장 키 오탐을 방지했습니다.
  - `BmsParser.TryParseExtendedBpm`과 `GameBmsNormalizer.ReadBpmHeader`에서 표시용 범위 명령(`#BPMMAX`/`#BPMMIN`)이 확장 BPM 정의 사전에 들어가지 않도록 제외했습니다(`GameBmsNormalizer`의 `seenBpmKeys` 기록은 게임 파서 오인 감지용으로 유지).
  - `SxtgBmsConverter.TryParseStopDefinition`과 `BmsParser` 채널 `09` 해석에서 빈 슬롯 키 `#STOP00`/`#STOP000`을 무시하도록 `GameBmsNormalizer.ReadStops`와 규칙을 통일했습니다.
- **필드 주입 시그니처 대조 (`Managers/PatchSignatureCheck.cs`):** `FindInjectedMemberType`에서 런타임 저장소가 없는 상수(`IsLiteral`) 필드를 Harmony `___field` 주입 대상에서 제외했습니다.

### 테스트
- `BmsParserTests`, `SxtgBmsConverterTests`, `PatchSignatureCheckTests`에 위 엣지케이스 회귀 테스트 4건 추가(총 697건).

## [2.15.0] - 2026-12-24

> 풀코스 10회차. `Release` 빌드 0경고·0오류, xUnit 693건, `bodycheck`, `sigcheck`, `docs_sync --check` 통과. 게임(`tools/playtest`)에서 시험 곡 자동 연주 통과: 노트 183개, 시각 오차 최대 0.004ms. 화면 갈무리로 판정바의 새 틱을 확인. 직접 친 키의 키뷰어 반응은 확인하지 않음.

### 추가 — 판정바·키뷰어 반응 (`Features/HudMotion.cs`)
- **판정바:** 판정이 난 순간 새 틱과 글자가 밝게 보였다가 0.12초 만에 등급 색으로 돌아옵니다. 틱의 위치(오차)는 그대로입니다.
- **키뷰어:** 누르면 바로 켜지고, 떼면 바로 어두워진 뒤 남은 빛이 0.12초 동안 빠집니다.
- 순수 계산이라 단위 시험이 그대로 돌립니다. 같은 파일을 GRC2·sxtg2·PLATiNA·PIU 모드와 함께 씁니다.

### 점검
- 시각을 아는 무작위 차트 400곡에서 기준 계산과 최대 1.01ms 차이(게임이 1ms 단위로 반올림). 깨진 차트 900곡과 19만 노트 차트에서 예외·멈춤 없음.

## [2.14.0] - 2026-12-24

> 풀코스: 정확한 시각을 아는 무작위 차트(변속·변박·정지)를 리듬게임 모드 7종의 해석기에 똑같이 넣어 대조. `Release` 빌드 0경고·0오류, xUnit 686건, `bodycheck`, `sigcheck`, `docs_sync --check` 통과. **실기 확인(2026-12-24, Build `26945073`, 자동 연주):** 연음·변박·변속·정지가 섞인 시험 곡(노트 183개, 정지 9곳)을 `Result`까지 플레이해 게임이 만든 노트 시각이 계산값과 0.004ms 이내, 183개 모두 BLUESTAR, 예외 0건. 직접 친 판정은 미확인.

### 추가 — BMS 정지 지원 (`Loaders/GameBmsNormalizer.cs`, `Loaders/BmsParser.cs`, `Loaders/SxtgBmsConverter.cs`)
- **정지(`#STOPxx` + 채널 `09`):** 게임 변환기에는 정지가 없어 지금까지 버렸고, 정지가 있는 차트는 그 뒤 노트가 모두 일찍 나왔습니다(같은 차트를 쓰는 sxtg2 모드와 시각이 다름). 이제 멈추는 만큼 뒤의 노트와 변속을 밀어 같은 시각에 옵니다. 화면 스크롤은 멈추지 않고 그대로 흐릅니다.
- 단위와 순서는 sxtg2 모드와 같습니다: `#STOP01 48` = 4/4 마디의 48/192, 길이는 그 자리의 BPM으로 재고(같은 자리 변속이 먼저), 정지와 같은 자리의 노트는 멈추기 전에 칩니다. 겹쳐 적으면 뒤엣것을 씁니다. 정의가 없는 정지는 무시합니다.
- 3자리 차트(`#WAV001`)의 채널 `09`도 변속 줄과 같은 규칙으로 두 글자·세 글자를 가려 읽습니다.
- 정지가 없는 차트는 변환 결과가 한 글자도 바뀌지 않습니다.

### 추가 — 실기 자동 점검 도구 (`tools/playtest/`)
- `python tools/playtest/run.py`가 시험 곡을 만들고, 타이틀부터 결과 화면까지 게임을 스스로 넘기며 자동 연주한 뒤 게임이 쓴 노트 시각을 따로 계산한 값과 비교합니다(약 2분, 무음). 시험 곡·설정·자동 진행 모드는 끝나면 되돌립니다.

## [2.13.3] - 2026-12-23

> 풀코스 5회차: 같은 무작위 차트를 다른 모드들의 파서와 독립 기준 계산에 함께 넣어 대조. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 682건, `bodycheck`, `sigcheck`, `docs_sync --check`), **실기 미확인**.

### 수정
- **3자리 차트의 변속 줄 (`Loaders/SxtgBmsConverter.cs`, `Loaders/BmsParser.cs`):** `#WAV001`처럼 키음 이름이 3자리인 차트에서 채널 `03`·`08` 줄의 길이가 6의 배수면 값을 세 글자씩 읽어 변속이 다른 자리·다른 값으로 바뀌었습니다(무작위 차트에서 곡 끝 시각이 최대 0.7초 어긋남). 채널 `03`은 규격대로 16진 두 글자, 채널 `08`은 `#BPM` 정의 이름이 전부 두 글자면 두 글자씩 읽습니다. iBMSC 계열 편집기는 3자리 차트에서도 이 줄들을 두 글자로 저장합니다. 변속이 없는 차트는 결과가 그대로입니다.
- **명령 줄 오인 (`SxtgBmsConverter.IsWavCommand`):** `#WAVVOL`·`#WAVPAN` 줄이 있는 2자리 차트를 3자리 차트로 읽어 노트가 거의 다 사라지던 문제를 고쳤습니다(`#WAVCMD`는 v2.4.6에서 제외). `#BPMMAX`·`#BPMMIN`도 `#BPM` 정의로 세지 않습니다.
- **먼저 끝난 BGA (`Features/CustomBga.cs`):** 영상이 노래보다 짧아 먼저 끝난 뒤 일시정지했다가 풀면 영상이 처음부터 다시 나오던 문제를 고쳤습니다. 이제 마지막 화면을 그대로 둡니다(STARGAZER 모드 v1.6.4와 같은 문제).
- **Steam 폴더 찾기 (`Managers/SteamManifest.cs`):** 게임 경로가 `C:\`처럼 드라이브 이름뿐이면 그 드라이브의 '현재 폴더'가 끼어들어 엉뚱한 경로가 나오던 것을 막았습니다. 저장소를 다른 드라이브로 복사해 테스트하다 찾았습니다.

## [2.13.2] - 2026-12-21

> 풀코스 5회차 점검(최소 침습). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 677건, `bodycheck`, `sigcheck`, `docs_sync --check`), 실기 부팅 확인(2026-12-22, Build `26945073`: 패치 137개 모두 적용·커스텀 곡 15곡 인식), **플레이는 미확인**.

### 수정 · 최적화
- **노트 효과 (`Features/NoteEffects.cs`):** `ApplyLaneCover`에서 `CanvasGroup` 조회·추가 시 C# `??` 대신 Unity `== null` 비교를 쓰고 `note.gameObject` 프로퍼티를 1회만 읽도록 정리했습니다. 또한 `Hidden`·`FadeOut`이 모두 꺼진 경우(`FadeIn` 전용)에는 머리가 판정선에 닿아도 불필요한 `Cover.ReadTail`(`tailImage.anchoredPosition.y` IL2CPP 호출)을 건너뜁니다.
- **커스텀 노트 스킨 (`Features/CustomNoteSkin.cs`):** `EnsureLoadedCore`에서 대소문자만 다른 동일 이름 스프라이트가 덮어써질 때 기존 `Sprite`/`Texture2D`를 먼저 해제하도록 누수 방어를 추가했습니다.
- **ICF 스캐너 (`Managers/IcfScanner.cs`):** `Scan` 결과 기록 시 `IntPtr.Zero` 주소를 건너뛰어 잘못된 `-_base` RVA 항목이 캐시에 들어가지 않도록 방어했습니다.
- **업데이트 감시 (`Managers/UpdateGuard.cs`):** `OnUnityLog`의 예외 상한 도달 플래그(`_suppressed`) 쓰기를 `Volatile.Write`로 명시해 상한 초과 후 고속 경로의 `Volatile.Read`와 획득·해제 짝을 맞췄습니다.

## [2.13.1] - 2026-12-19

> 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 677건, `bodycheck`, `sigcheck`, `docs_sync --check`), **실기 미확인**. GitHub 릴리즈는 만들지 않았습니다.

### 수정 — 누르는 롱노트가 히든·페이드 아웃에서 안 보이던 문제 (`Features/NoteEffects.cs`, `Features/NoteCoverMath.cs`)
- 게임(`PositioningNote`)은 머리가 판정선을 지난 롱노트의 머리를 끝날 때까지 0에 고정합니다. 투명도를 머리 하나로 재고 있어서 `Hidden`/`FadeOut`을 켜면 롱노트가 **누르는 내내** 투명했습니다.
- 머리가 판정선에 닿은 뒤로는 나타나는 효과(`FadeIn`)만 머리로, 사라지는 효과(`Hidden`·`FadeOut`)는 아직 내려오는 꼬리로 재고 더 옅은 쪽을 씁니다(`NoteCoverMath.ComputeHeldAlpha`). 내려오는 동안과 단타는 전과 같습니다.
- 꼬리 위치는 `NoteLength` 훅을 새로 붙이지 않고 `tailImage`에서 읽습니다(머리가 판정선에 닿은 노트만).

## [2.13.0] - 2026-12-17

> 패치 번호 20 이상(`v2.12.20`) 마이너 버전 승격 재배포. 코드·동작 변경은 `v2.12.20`(풀코스 136~140차)과 동일합니다. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 674건, `bodycheck`, `sigcheck`, `docs_sync --check`), **실기 미확인**.

### 릴리즈
- 버전 표기(`SixtarGateMod.csproj`, `Core.cs`, `AGENTS.md`, `docs/`)를 `2.13.0`으로 일괄 승격해 `v2.13.0` 재배포.

## [2.12.20] - 2026-12-17

> 풀코스 5회 반복(136~140차) 통합 배포. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 674건, `bodycheck` + `--self-test`, `dumpdiff --self-test`, `sigcheck`, `docs_sync --check`, Python/PowerShell 구문 검사), **실기 미확인**. 상세는 [REVIEW_2026-12-17.md](docs/03-development/REVIEW_2026-12-17.md).

### 풀코스 5회차 (140차) — 로더 부속 파일 방어·도구 자체 검증·v2.12.20 배포 (`Loaders/TrackInfoParser.cs`, `tests/`, `docs/`)
- `TrackInfoParser.FindTrackInfoFile`이 직접 폴더 스캔(`preloadedFiles == null`) 시에도 macOS AppleDouble 부속 파일(`._*.txt`)을 건너뛰도록 수정하고, 확장자·파일명 비교를 `ReadOnlySpan<char>` 기반으로 바꿔 문자열 할당을 제거했습니다.
- `bodycheck --self-test`, `dumpdiff --self-test`, Python `py_compile`, PowerShell 구문 검사, `docs_sync --check` 전수 검증 및 `v2.12.20` 릴리즈 배포. xUnit 674건 통과 — **실기 미확인**.

### 풀코스 4회차 (139차) — 업데이트 내성·점수 훅 격리·예외 로그 고속 경로 (`Features/PlayAssist.cs`, `Managers/UpdateGuard.cs`, `Managers/SteamManifest.cs`, `Managers/PatchSignatureCheck.cs`)
- `ScoreProcessor.UpdateScore` Finalizer에서 `__state`가 모두 null일 때 즉시 반환하고 `__instance == null` 검사를 `try` 안으로 옮겨, 점수 래핑이 꺼진 플레이에서 매 판정 IL2CPP `op_Equality` 호출을 제거하고 예외를 완전 격리했습니다.
- `UpdateGuard.OnUnityLog`가 상한 초과 여부(`_suppressed`)를 `Volatile.Read`로 먼저 확인해, 예외 폭주 시 `FirstLine`·문자열 결합·잠금 경합을 모두 건너뛰도록 개선했습니다.
- `SteamManifest.SteamAppsDir`가 끝 구분자가 여러 개(`\\`) 붙은 경로도 올바르게 정리하도록 수정했습니다.
- `PatchSignatureCheck.CompareResult`가 값 형식 반환 대상에 `ref object __result`를 거부하도록 인자 대조(`Compare`)와 규칙을 통일했습니다. xUnit 673건 통과 — **실기 미확인**.

### 풀코스 3회차 (138차) — 미디어·음원·BGA·스캔 안정성 및 할당 개선 (`Managers/CustomAudioManager.cs`, `Managers/MediaOverrideManager.cs`, `Managers/HwaScan.cs`, `Features/CustomBga.cs`)
- `CustomAudioManager.ApplyVolumes`·`PlayLocal`이 관리 조건(`Streams.Count == 0`, `string.IsNullOrEmpty`)을 Unity `== null`보다 먼저 검사하도록 바꿔 장면 전환 페이드 중 공식 곡·메뉴의 불필요한 IL2CPP 호출을 제거했습니다.
- `MediaOverrideManager.TextureFromRgba`가 `LoadRawTextureData`에 넘기는 바이트 길이의 `int` 오버플로 상한을 명시적으로 차단했습니다.
- `CustomBga.PlayAfter` 코루틴에서 지연 대기 후 `VideoPlayer` 접근(`player != null && player.isActiveAndEnabled`)을 `try` 안으로 옮기고 관리 플래그(`_playSeq`, `IsCustomTrackActive`)를 먼저 확인하도록 보강했습니다.
- `HwaScan.FindNamedFile`·`FindFirstByExtension`을 `ReadOnlySpan<char>` 기반으로 바꿔 스캔 중 파일명·확장자 문자열 할당을 제거하고, `BuildAlbumInfo`가 폴더 끝 구분자를 정리하도록 수정했습니다. xUnit 672건 통과 — **실기 미확인**.

### 풀코스 2회차 (137차) — 오프라인 보존·설정 I/O 내성·할당 개선 (`Features/OfflineBypass.Steam.cs`, `Managers/ModConfig*.cs`, `Managers/OfflineSaveStore.cs`)
- `ClientDataProvider.InitializeModule` Finalizer의 `__instance == null` 검사를 `try` 안으로 옮기고, null일 때 예외를 조용히 삼키지 않고 `Core.WarnOnce`로 기록합니다.
- `ModConfig.MigrateIfOutdated`가 `config.txt`를 `MaxTextBytes` 상한으로 한 번만 읽어 파싱과 `.bak` 백업에 재사용하도록 바꿔 중복 I/O·TOCTOU·무상한 읽기를 제거했습니다.
- `ModConfigParser.ExtractKnownKeys`와 캐시 오버로드를 추가해 `ReloadIfChanged`의 템플릿 재파싱과 정상 설정 시 불필요한 키 정렬·할당을 없애고, `EditDistanceIgnoreCase`에 `stackalloc`을 적용했습니다.
- `OfflineSaveStore`에 64MB 읽기 상한(`MaxSaveBytes`)을 두고 백업 예외 필터에 `InvalidDataException`을 추가했으며, `Delete`의 중복 `SanitizeName` 호출을 제거했습니다. xUnit 671건 통과 — **실기 미확인**.

### 풀코스 1회차 (136차) — 이미지 파일 크기 상한 (`Loaders/TextDecoder.cs`, `Managers/MediaOverrideManager.cs`, `Features/CustomNoteSkin.cs`)
- 자켓·노트 스킨 이미지를 64MB 상한(`TextDecoder.MaxImageBytes`, `ReadImageBytesShared`)으로 읽습니다. 전에는 상한 없이 통째로 읽어, 확장자만 이미지인 큰 파일이면 작업 스레드가 최대 2GB를 잡을 수 있었습니다. 넘는 파일은 경고 한 줄을 남기고 건너뜁니다(노트 스킨은 그 한 장만).
- 자켓 미리 읽기 경과 시간을 `Stopwatch`로 잽니다.
- `SourceHygieneTests.ImageReadersUseTheSizeCappedReader` 추가(xUnit 670건). 오프라인 업데이트 점검(`check_update.ps1`) 전 단계 통과 — **실기 미확인**.

## [2.12.19] - 2026-12-16

> 135차 감사 — 116~135차(v2.12.0~v2.12.19) 20회 연속 감사 총괄 및 최종 배포. 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 669건, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 135장.

### 문서
- `REVIEW_2026-12-16.md` 135장: 116~135차 회차별 요약 표, 수치(xUnit 657 → 669건), 실기 확인 체크리스트.
- `CURRENT_STATUS.md` 94번 항목 추가.

## [2.12.18] - 2026-12-16

> 134차 감사 — 전 도구·스크립트 실측 검증(`lambdascan`·`bodycheck --self-test`·`dumpdiff --self-test`·`py_compile`·PowerShell 구문), 저장소 청소(`git gc`), `docs/handover/dead-ends.md` 신규 교훈 5건 현행화. 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 134장.

### 문서·청소
- `docs/handover/dead-ends.md`에 이번 배치에서 발견·해결한 실패 패턴 5건을 기록했습니다.
- `lambdascan`(`GameAssembly.dll`)·`bodycheck --self-test`·`dumpdiff --self-test`·Python/PowerShell 구문 검사를 전수 통과하고 `git gc`로 저장소를 정리했습니다.

## [2.12.17] - 2026-12-16

> 133차 감사 — `AGENTS.md` 분리(`d1cf8da`) 이후 문서 드리프트 전수 정비 및 `build-release-ops.md` 테스트 수 `docs_sync.py` 자동 동기화 연동. 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 133장.

### 문서·도구 (`docs/`, `tools/docs_sync.py`)
- `docs/README.md`에 `docs/handover/` 하위 문서 3개(`game-and-decompile.md`·`hooks-summary.md`·`build-release-ops.md`)를 색인했습니다.
- `tools/docs_sync.py`가 `docs/handover/build-release-ops.md`의 테스트 건수도 자동 동기화·검사하도록 연동하고, `hooks-summary.md`·`HANDOVER_NOTES.md` 분할 파일명과 `CURRENT_STATUS.md` 날짜·번호 순서를 바로잡았습니다.

## [2.12.16] - 2026-12-16

> 132차 감사 — `SourceHygieneTests` `void` 훅 예외 격리 검사를 주석 제거 + `mod/` 전체 자동 스캔으로 확장(발견된 훅 격리 보강) 및 `ParserFuzzTests` 레거시 인코딩·비-8비트 PNG 퍼징 확장. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 132장.

### 테스트·훅 격리 (`tests/SixtarGateMod.Tests/`, `Features/Core.PlayPatches.cs`, `Features/AttendancePopup.cs`, `Features/PauseWatch.cs`)
- `SourceHygieneTests.MediaHooksAreGuarded`가 주석을 벗긴 뒤 `mod/` 전체의 `void Prefix/Postfix`를 자동 검사하도록 확장하고, `FinishProcessor.Initialize` Postfix 등 `try` 앞 가드가 있던 훅들을 `try` 안으로 통일했습니다.
- `ParserFuzzTests`에 임의 바이트·6종 BOM `TextDecoder` 퍼즈 테스트 1건과 1비트·4비트 팔레트+`tRNS`·16비트 PNG 시드 3종을 추가했습니다.

## [2.12.15] - 2026-12-16

> 131차 감사 — `tools/lambdascan` 미지원 명령 거짓 통과·종료 코드 충돌 수정, `tools/sigcheck` 불필요 어셈블리 선로드 제거, CI PowerShell 구문 검사 추가. 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 131장.

### 도구·CI (`tools/lambdascan`, `tools/sigcheck`, `.github/workflows/ci.yml`)
- `tools/lambdascan/Program.cs`가 `unknownStops > 0`·`funcs == 0`을 실패로 판정하고 종료 코드를 `0`/`1`로 정규화하도록 수정했습니다.
- `tools/sigcheck/Program.cs`가 `Assembly-CSharp`를 찾을 때 앞선 무관한 참조 어셈블리를 미리 로드하지 않도록 수정했습니다.
- `.github/workflows/ci.yml` `test-windows` 잡에 `tools/**/*.ps1` PowerShell 구문 검사를 추가했습니다.

## [2.12.14] - 2026-12-16

> 130차 감사 — `PngDecoder` 스캔라인 `rowBuf` 할당·`BlockCopy` 제거 및 `OfflineSaveStore.HasSameContent` `ArrayPool<byte>.Shared` 적용. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 130장.

### 성능 (`Loaders/PngDecoder.cs`, `Managers/OfflineSaveStore.cs`)
- `PngDecoder.TryDecode`가 필터 1바이트를 먼저 읽고 `cur`에 직접 디코딩하도록 바꿔 별도 `rowBuf` 할당과 매 행 `Buffer.BlockCopy`를 제거했습니다.
- `OfflineSaveStore.HasSameContent`가 `ArrayPool<byte>.Shared`에서 버퍼를 대여·반납하도록 바꿔 `FileWrite` 호출마다 발생하던 메인 스레드 힙 할당을 제거했습니다.

## [2.12.13] - 2026-12-16

> 129차 감사 — `HwaStamp`/`CustomTrackManager` 일시 잠금 시 캐시 조기 삭제 수정, `ModConfig` 마이그레이션 공유·원자적 백업, `UpdateGuard.ReadHead` 일시 잠금 재시도. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 129장.

### 내성 (`Managers/HwaStamp.cs`, `Managers/CustomTrackManager.cs`, `Managers/ModConfig.cs`, `Managers/UpdateGuard.cs`)
- `HwaStamp.TryCompute`로 `hwa\` 루트 열거 실패를 폴더 삭제(`0`)와 구분해 일시 잠금 시 불필요한 재스캔을 막고, `RefreshIfChanged()`의 차트·자켓 실패 캐시 정리를 `ScanHwaFolder()` 성공 뒤로 옮겼습니다.
- `ModConfig.MigrateIfOutdated()`의 `.bak` 복사를 공유 읽기 + 원자적 디스크 플러시 쓰기로 바꿨습니다.
- `UpdateGuard.ReadHead()`가 일시적 공유 위반(`AtomicFile.IsTransient`)을 최대 3회 재시도하도록 보강했습니다.

## [2.12.12] - 2026-12-16

> 128차 감사 — `MediaOverrideManager` 곡 목록 스크롤 조회 문자열 할당 제거 및 핫리로드 교체 자켓 GPU 메모리 회수 허용. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 128장.

### 성능·메모리 (`Managers/MediaOverrideManager.cs`)
- 자켓 캐시 키를 문자열 결합(`TrackId + "|" + JacketStamp`)에서 값 형식 `JacketKey`로 바꿔 곡 목록 스크롤 중 `TryGetCachedSprite`·`IsLoading`의 문자열 할당을 제거했습니다.
- 자켓 그림이 교체돼 캐시에서 빠진 옛 `Sprite`와 `Texture2D`의 `HideFlags.DontUnloadUnusedAsset`을 `HideFlags.None`으로 풀어 참조 종료 후 Unity가 회수할 수 있게 했습니다.

## [2.12.11] - 2026-12-16

> 127차 감사 — `Core`/`CustomMusicSelect` 훅 격리·관리 비교 선행 및 `JudgmentBar.GetShapeSprite` 프레임당 12회 IL2CPP 호출 제거. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 127장.

### 성능·안정성 (`Core.cs`, `Features/CustomMusicSelect.cs`, `Features/JudgmentBar.cs`)
- `TrackSelectController.GetTracks`·`SelectTrack`·`LoadData` 훅에서 관리 조건을 먼저 확인하고 `MonoBehaviour` `op_Equality`를 `try` 안으로 옮겼습니다.
- `JudgmentBar.GetShapeSprite` 캐시 히트에서 `cached != null && cached.texture != null`을 `cached is not null`로 바꿔 캡슐·마름모 판정바의 매 프레임 IL2CPP 호출 12회와 래퍼 할당 4회를 제거했습니다.

## [2.12.10] - 2026-12-16

> 126차 감사 — `OfflineBypass`·`OfflineBypass.RankingAndSession` 12개 `bool Prefix`의 `MonoBehaviour`/IL2CPP 접근 예외 격리 및 `InitializeModule` 완료 플래그 복구 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 126장.

### 안정성 (`Features/OfflineBypass.cs`, `Features/OfflineBypass.RankingAndSession.cs`)
- `BackEndWebRequest.InitializeModule`에서 `__instance == null`을 `try` 안으로 옮기고 `catch`의 완료 플래그(`_init`·`HasInitialized`·`LicenseRecoveryState`) 복구를 중첩 `try/catch`로 보호했습니다.
- `LoadUserData`·`UpdateUserData`·`SaveUserProfile`·`GetRankingList`·`SubmitTravelHighScore`·`GetUserLicenseLevel`·`UpdateCheckController.Initialize`·`UpdateCheckPopup.OpenPopup`·`BackEndChatServer.Connect*` 3종의 IL2CPP 접근을 `try/catch` + `Core.WarnOnce`로 격리했습니다.

## [2.12.9] - 2026-12-16

> 125차 감사 — `CustomNoteSkin` Postfix 예외 격리 및 `NoteEffects` `SetNoteLength` `_headPatchActive` 대칭 가드·부분 부착 즉시 해제. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 125장.

### 수정 (`Features/CustomNoteSkin.cs`, `Features/NoteEffects.cs`)
- `CustomNoteSkin`의 `GetNoteObejct` Postfix 본문(`EnsureLoaded()`·`Skinned.Add`)을 `try/catch` + `Core.WarnOnce`로 감싸 예외가 게임 노트 스포너로 새지 않도록 격리했습니다.
- `NoteEffects.NoteObject_SetNoteLength_Patch`에 `_headPatchActive` 대칭 가드를 추가하고, 속도 카오스 쌍방 훅 중 한쪽만 부착되면 불필요한 나머지 훅을 즉시 해제하도록 보강했습니다.

## [2.12.8] - 2026-12-16

> 124차 감사 — `Overlay` 부분 초기화 고아 오브젝트·텍스처 누수·`NaN` 배율 수정 및 `KeyViewer` 파괴된 `MonoBehaviour` 폴백 수정. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 124장.

### 수정 (`Features/Overlay.cs`, `Features/KeyViewer.cs`)
- `Overlay.Create()`가 중간 예외 시 고아 `_root`와 `DontUnloadUnusedAsset` 텍스처를 남기던 문제를 로컬 생성·성공 후 커밋·`catch`/`finally` 정리로 수정하고, `Begin()`의 `scale`에 `float.IsFinite` 가드를 추가했습니다.
- `KeyViewer.TryBindLabels()`가 파괴된 `MonoBehaviour` 래퍼에 `??`를 써서 `FindObjectOfType` 폴백을 놓치던 문제를 Unity `== null` 검사로 수정했습니다.

## [2.12.7] - 2026-12-16

> 123차 감사 — `IcfScanner` 0메서드 빈 캐시 덮어쓰기·음수 RVA 캐시 미스 방지 및 `PatchResilience` 시그니처 예외·속성 폴백 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 123장.

### 업데이트 내성 (`Managers/IcfScanner.cs`, `Managers/IcfCacheFile.cs`, `Managers/PatchResilience*.cs`)
- `IcfScanner.Prepare`가 IL2CPP 메서드를 0개 열거했을 때 빈 캐시로 덮어쓰지 않고 `Available = false`로 폴백하도록 수정했습니다.
- `IcfCacheFile.Format`과 `IcfScanner.TryLoadCache`에서 음수 RVA(다른 모듈의 ASLR 주소)를 제외해 매 부팅 전체 재스캔을 방지했습니다.
- `PatchResilience`가 시그니처 대조 중 형식·멤버 로드 예외가 나면 미검증 패치를 건너뛰도록 하고, `FindPropertyCore`의 타입 기반 폴백에도 `[Harmony/Resolve]` 경고와 `FallbackResolved` 집계를 추가했습니다.

### 테스트
- `IcfCacheFileTests` 1건 추가(`Format_SkipsNegativeRvas`).

## [2.12.6] - 2026-12-16

> 122차 감사 — `LambdaTranslator` 접근자 누락·필터 폴백 미검증 집계 보강 및 `NativeLambdaScan.ScanLoose` `Ret`/`Jmp` 경계 정지. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 122장.

### 업데이트 내성 (`Managers/LambdaTranslator*.cs`, `Managers/NativeLambdaScan.cs`)
- 코루틴 상태 필드(`<>1__state`)·클로저 소유자 접근자가 없을 때와 필터 폴백(`degraded`)이 발생했을 때 항상 `How.UnverifiedSingle` 및 `_unverifiedCount`에 반영해 `UpdateGuard`가 정상으로 오판하지 않도록 수정했습니다.
- `NativeLambdaScan.ScanLoose`가 `Ret`/`Jmp` 경계(전방 분기 대상 밖)에서 멈추도록 보강해 leaf 람다 스캔이 다음 함수로 넘어가는 거짓 일치를 방지했습니다.

### 테스트
- `NativeLambdaScanTests` 1건 추가(`ScanLoose_StopsAtRetOrTailJmp_DoesNotCrossIntoNextFunction`).

## [2.12.5] - 2026-12-16

> 121차 감사 — 업데이트 점검 도구(`tools/version_diff/OfflineCandidates.cs`)가 제네릭 콜백·반환형(`Action<T>`·`Task<T>`)을 가진 새 서버·Steam 메서드를 모두 버리던 버그 수정. 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `dumpdiff --self-test`, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 121장.

### 도구 (`tools/version_diff/OfflineCandidates.cs`)
- 컴파일러 생성 람다·클로저 필터가 줄 전체의 `<`를 보던 것을 선언 형식·메서드 이름 구간만 보도록 수정해, `Action<...>`·`Task<...>` 시그니처의 새 `BackEnd*`/Steam 메서드를 놓치지 않게 했습니다.
- `dumpdiff --self-test`에 제네릭 콜백·클로저 람다 회귀 검증 케이스를 추가했습니다.

## [2.12.4] - 2026-12-16

> 120차 감사 — `SxtgBmsConverter.IsSxtgFormat` 빈 `#mmm16:00` 오판 수정 및 `BmsParser` 고립 끝 마커·미지원 채널 `50`/`57` 제외. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 120장.

### 수정 (`Loaders/SxtgBmsConverter.cs`, `Loaders/BmsParser.cs`)
- `SxtgBmsConverter.IsSxtgFormat`이 `00`만 있는 빈 `#mmm16:` 줄을 sxtg2 차트로 오판하지 않도록 수정했습니다.
- `BmsParser`가 짝 없는 끝 마커(`03`/`05`)만 있는 차트를 `HasNotes=true`로 보고하던 문제와 게임 미지원 채널 `50`/`57`을 네이티브 노트로 집계하던 문제를 수정했습니다.

### 테스트
- `SxtgBmsConverterTests`·`BmsParserTests` 각 1건 추가.

## [2.12.3] - 2026-12-16

> 119차 감사 — `GameBmsNormalizer` 5x 롱노트 슬롯 충돌 시 패리티 뒤집힘 수정 및 `5e-7` 미만 극소 BPM `0.1` 하한 클램프. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 119장.

### 수정 (`Loaders/GameBmsNormalizer.cs`)
- 5x 롱노트 토글 채널에서 배율 변환·중복 줄 병합으로 두 마커가 같은 슬롯에 겹칠 때 덮어쓰기 대신 상쇄(토글)해 이후 롱노트 시작·끝이 뒤집히지 않도록 수정했습니다.
- `0.1` 미만 극소 양수 BPM이 `#BPM 0`으로 반올림 출력되던 문제를 `BmsParser`와 동일한 `0.1` 하한 클램프로 수정했습니다.

### 테스트
- `GameBmsNormalizerTests` 2건 추가(5x 슬롯 충돌 패리티, 극소 BPM 클램프·멱등성).

## [2.12.2] - 2026-12-16

> 118차 감사 — `TextDecoder`에서 GBK(CP936) BMS 파일이 Shift-JIS 모지바케로 깨지던 버그 수정. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 118장.

### 수정 (`Loaders/TextDecoder.cs`)
- `BmsFallback`에서 `0x81..0x9F` 없이 반각 가타카나가 섞인 Shift-JIS 보류 결과(`heldText`)를 뒤이은 `936`/`950` 정상 CJK 한자 결과(`IsMostlyCjk`)로 덮어쓸 수 있도록 보강했습니다. 진짜 일본어 2수준 한자(`鵺`·`冥`·`卑弥呼`)와 반각 가타카나 제목은 그대로 Shift-JIS를 유지합니다.

### 테스트
- `TextDecoderTests`에 GBK BMS 디코딩·`IsMostlyCjk` 회귀 테스트 5건 추가.

## [2.12.1] - 2026-12-16

> 117차 감사 — `BlockSave=0` + Steam 미실행 시 `FSForSteam.InitializeSteamWorks` 강제종료 버그 수정 및 `AchievementModule` Finalizer 예외 격리. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 117장.

### 수정 (`Features/OfflineBypass.Steam.cs`)
- `FSForSteam_InitializeSteamWorks_Patch`가 `BlockSave=0`일 때 Steam 미실행 우회를 꺼서 게임이 강제 종료되던 버그를 수정하고, `MonoBehaviour` 접근을 `try/catch` + `Core.WarnOnce`로 격리했습니다.
- `AchievementModule_InitializeModule_Patch.Finalizer`의 완료 플래그 설정을 `try/catch`로 감싸고 예외 삼킴 시 진단 로그를 남기도록 보강했습니다.

## [2.12.0] - 2026-12-16

> 116차 감사 — 버전 롤오버 규칙(패치 50 이상 시 마이너 올림) 도입 및 `docs_sync.py --check` 버전 5곳 대조 버그 수정. 모드 DLL 동작 변경 없음(버전 표기만 `2.11.66` → `2.12.0`). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-16.md](docs/03-development/REVIEW_2026-12-16.md) 116장.

### 도구 (`tools/docs_sync.py`, `tools/release.ps1`)
- `docs_sync.py --check`가 `--bump` 없이 실행될 때 버전 5곳(`Core.cs`·`PROJECT_OVERVIEW.md`·`docs/README.md`·`CURRENT_STATUS.md`·`CODE_STRUCTURE.md`)을 `csproj`와 대조하지 않던 버그를 수정했습니다.
- 패치 번호가 50 이상이면 마이너 버전을 올리는 규칙(`--next` 자동 계산, `--bump` 시 패치 50 이상 거부)과 `release.ps1` 경고를 추가했습니다.

### 문서
- `docs/handover/build-release-ops.md`에 버전 롤오버 규칙과 `--next` 안내를 추가하고, `docs/03-development/REVIEW_2026-12-16.md`를 생성·색인했습니다.

## [2.11.66] - 2026-12-14

> 115차 감사 — 101~115차(v2.11.52~v2.11.66) 총괄. 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 657건, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 115장.

### 문서
- `REVIEW_2026-12-14.md` 115장: 회차별 요약 표, 수치(xUnit 633 → 657건, 새 테스트 파일 3개·위생 검사 3개), 실기에서 확인할 것 목록.
- `CURRENT_STATUS.md` 92번 항목.

## [2.11.65] - 2026-12-14

> 114차 감사 — 인수인계 문서 현행화(dead-ends 4건, AGENTS.md 로그·세이브 백업 안내). 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 114장.

### 문서
- `docs/handover/dead-ends.md`: 릴리즈 = 게임 반영으로 여기기, 로그 문구를 기억으로 문서에 적기, 테스트 소스의 xUnit 속성 이름 문자열이 `docs_sync` 집계를 멈추는 문제, 원자적 교체만으로 세이브가 안전하다고 여기기.
- `AGENTS.md` 6절: `[Boot] 실행 환경`·`[UpdateGuard]`로 무엇이 바뀌었는지 가르는 법, `[Harmony/Owners]`, 오프라인 세이브 날짜별 백업 위치와 되돌리는 법.

## [2.11.64] - 2026-12-14

> 113차 감사 — 문서에 적힌 로그 접두어를 코드와 대조해 고치고 검사로 묶음. 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 113장.

### 문서 정정
- `CONFIG_REFERENCE.md`: 오타 키 경고 접두어 `[ModConfig]` → 실제 `[Config]`(v2.11.63에서 잘못 적음).
- `DEBUGGING_GUIDE.md` 접두사 표: 코드에 없는 `[OfflineGuard]` → 실제 `[OfflineBypass]`·`[Unlock]`, 빠져 있던 `[Boot]`·`[Harmony/Owners]`·`[BmsParser]`·`[TrackInfoParser]`·`[BGA]`·`[JudgmentBar]`·`[CustomMarathon]`·`[PropertyCloner]` 추가.

### 테스트
- `SourceHygieneTests.LogPrefixesInDocsAndCodeAgree`: 문서가 인용한 로그 접두어는 코드에 있어야 하고, 코드의 접두어는 모두 `DEBUGGING_GUIDE.md` 표에 있어야 합니다(CI 포함).

## [2.11.63] - 2026-12-14

> 112차 감사 — `config.txt`의 알 수 없는 키(오타)를 경고하고 가까운 키를 제안. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 112장.

### 추가 (`Managers/ModConfig.cs`, `Managers/ModConfigParser.cs`)
- 키를 잘못 쓰면(`AutoPaly=1`) 경고 없이 무시돼 기본값으로 동작하던 것을, 다시 읽을 때 `알 수 없는 설정 키 'AutoPaly' — 무시됨 ('AutoPlay'의 오타?)`로 알립니다. 이 PC의 실제 `config.txt`(키 33개)는 새 경고가 없습니다.
- 모드가 읽는 키가 모두 기본 템플릿에 있는지 `SourceHygieneTests.EveryConfigKeyReadByModIsInTemplate`로 검사합니다(빠지면 정상 키가 오타 경고를 받음).

### 테스트·문서
- `ModConfigParserTests` 6건, 위생 검사 1건 추가. `CONFIG_REFERENCE.md`에 경고 문구.

## [2.11.62] - 2026-12-14

> 111차 감사 — 업데이트 내성 점검(필드 오프셋은 모두 실행 중 조회), 문서 색인 고아 검사. 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 111장.

### 문서·테스트
- 어느 문서에서도 링크되지 않던 `PROGRESS.md`(초기 작업 이력)를 `docs/README.md` 색인에 넣었습니다.
- `SourceHygieneTests.EveryMarkdownDocIsLinkedFromAnotherDoc`: 진입점(`AGENTS.md`·`CLAUDE.md`·`README.md`·`CHANGELOG.md`)을 뺀 모든 문서가 다른 문서에서 링크되는지 검사합니다(CI 포함).

### 점검
- 원시 메모리로 읽는 게임 필드 두 곳(`PauseWatch`·`NoteEffects`)은 실행 중 필드 조회로 오프셋을 구하고 범위를 벗어나면 끕니다. 고정 오프셋 의존 없음.

## [2.11.61] - 2026-12-14

> 110차 감사 — 청소: `release.ps1 -Deploy` 백업 상한(최신 5개), 저장소 정리. 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 110장.

### 도구 (`tools/release.ps1`)
- `-Deploy`가 배포할 때마다 `dist\Mods-backup\`에 쌓던 이전 DLL을 최신 5개만 남기고 정리합니다(게시한 버전은 GitHub 릴리즈에도 있음).

### 점검
- 남은 브랜치·stash·worktree 없음, CI는 v2.11.52~59 모두 성공, `hwa\` 변경 감지는 곡 목록 요청 때 1초에 한 번뿐임을 확인했습니다.

## [2.11.60] - 2026-12-14

> 109차 감사 — 로컬 세이브를 지우기 직전에도 날짜별 백업. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 109장.

### 개선 (`Managers/OfflineSaveStore.cs`)
- v2.11.59 백업은 덮어쓰기에만 걸려 게임이 세이브를 "지우고 새로 쓰기"로 초기화하면 이전 내용이 남지 않았습니다. 이제 지우기 직전에도 같은 규칙(파일마다 그날 첫 변경 직전 상태, 7일)으로 `SixtarGateMod.OfflineSave.backup\yyyy-MM-dd\`에 남깁니다.
- 점검: Steam Cloud 리다이렉트 훅 4개가 저장소 예외를 모두 잡아 실패 값으로 게임에 돌려줌을 확인했습니다.

### 테스트·문서
- `OfflineSaveStoreTests` 1건 추가. `OFFLINE_AND_UNLOCK.md` 1-2a 갱신.

## [2.11.59] - 2026-12-14

> 108차 감사 — Steam 없이 플레이할 때 쓰는 로컬 세이브에 날짜별 백업(7일). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 108장.

### 추가 (`Managers/OfflineSaveStore.cs`)
- 세이브 내용이 바뀌기 직전, 파일마다 그날 첫 변경 직전 상태를 `{게임}\UserData\SixtarGateMod.OfflineSave.backup\yyyy-MM-dd\`에 남깁니다. 같은 날 두 번째 변경부터는 건너뛰고, 날짜 폴더는 최신 7개만 남습니다. 게임이 잘못된 값을 써 버려도 게임을 끄고 그 폴더의 파일을 `SixtarGateMod.OfflineSave\`로 복사하면 되돌릴 수 있습니다. 백업 실패는 세이브 쓰기를 막지 않습니다.

### 테스트·문서
- `OfflineSaveStoreTests` 2건 추가. `OFFLINE_AND_UNLOCK.md` 1-2a에 백업 규칙과 되돌리는 법.

## [2.11.58] - 2026-12-14

> 107차 감사 — 업데이트 점검 스크립트를 지금 설치로 실행 확인하고 Steam 상태 판정을 모드와 맞춤. 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 107장.

### 도구 (`tools/version_diff/check_update.ps1`)
- 빌드 `26945073`에서 실행: 메타데이터 차이 0, `slices/` 425/425 동일, 새 서버·Steam 의존 멤버 0, sigcheck 통과 133·런타임대조필요 6, 종료 코드 0.
- Steam 적용 대기를 `TargetBuildID`로만 보던 것을, 모드(`SteamManifest`)와 같이 `StateFlags`의 업데이트 필요·진행 중 비트와 파일 누락·손상 비트(32·128)까지 보고 경고합니다.

## [2.11.57] - 2026-12-14

> 106차 감사 — 텍스트 파일(BMS·`info.txt`·`config.txt`) 32MB 크기 상한. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 106장.

### 개선 (`Loaders/TextDecoder.cs`)
- 확장자만 `.bms`인 큰 파일(이름을 잘못 붙인 음원·영상)을 통째로 읽어 문자열로 풀던 것을, 32MB(`MaxTextBytes`)를 넘으면 읽지 않고 `파일이 너무 큽니다(…)` 오류로 바꿨습니다. 일시적 실패로 치지 않아 재시도·재스캔 대기를 하지 않습니다. 자켓·노트 스킨 PNG와 오프라인 세이브를 읽는 바이트 읽기는 상한이 없습니다.

### 테스트·문서
- `TextDecoderTests.ReadAllText_RefusesFilesOverTheCap_NotTransient`(딱 상한은 읽음, 1바이트 넘으면 거부, 일시적 실패 아님, 바이트 읽기는 상한 없음).
- `TROUBLESHOOTING.md` "곡이 목록에 안 나온다"에 오류 문구와 뜻.

## [2.11.56] - 2026-12-14

> 105차 감사 — 파일 파서 퍼즈 점검(예외 0건)과 상시 회귀 테스트. 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 105장.

### 테스트 (`tests/SixtarGateMod.Tests/ParserFuzzTests.cs`)
- 파일에서 읽는 파서 12종과 PNG 디코더에 고정 시드로 변형한 입력을 넣어 예외가 밖으로 나가지 않는지 확인합니다(텍스트 1,500개·PNG 5,000개, 약 0.2초). 점검 때 더 큰 규모(텍스트 6,000개·PNG 20,000개)에서도 예외 0건이었습니다. 실패하면 재현 입력을 메시지에 적습니다.

## [2.11.55] - 2026-12-14

> 104차 감사 — `release.ps1`이 게임 `Mods\`의 DLL 버전을 확인하고 `-Deploy`로 넣기. 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 104장.

### 도구 (`tools/release.ps1`)
- 릴리즈 빌드는 게임 폴더를 건드리지 않아, 2026-12-12에는 v2.11.49까지 게시했는데 게임 `Mods\`에 v2.11.1이 남아 있었습니다. 이제 `Mods\SixtarGateMod.dll`이 이번 빌드와 다르면 설치된 버전과 함께 경고합니다.
- `-Deploy`: 게임이 꺼져 있을 때만 기존 DLL을 `dist\Mods-backup\SixtarGateMod-<버전>.dll`로 백업하고 검증한 DLL을 넣은 뒤 SHA256을 대조합니다. 게임이 실행 중이면 넣지 않고 알립니다. 게임 폴더는 csproj와 같은 순서(`-GameDir` → `SIXTAR_GAME_DIR` → `Directory.Build.props.user` → 기본 경로)로 찾습니다.

### 문서
- `BUILD_AND_DEPLOY.md`·`AGENTS.md` 6절에 게임 폴더 배포가 따로라는 점과 `-Deploy` 사용법.

## [2.11.54] - 2026-12-14

> 103차 감사 — 부팅 로그에 실행 환경(.NET 런타임·MelonLoader·모드 DLL 파일 시각) 한 줄, .NET 주 버전 6 아님 경고. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 103장.

### 추가 (`Core.cs`, `Managers/BootEnvironment.cs`, `tests/SixtarGateMod.Tests/BootEnvironmentTests.cs`)
- 부팅 첫머리에 `[Boot] 실행 환경: .NET 6.0.36, MelonLoader 0.7.3, 모드 파일 SixtarGateMod.dll (날짜 시각, 크기)`를 남깁니다. 게임 빌드(`[UpdateGuard]` 줄)와 함께 보면 게임·런타임·모드 중 무엇이 바뀌었는지 바로 가를 수 있습니다.
- .NET 런타임 주 버전이 6이 아니면 경고합니다(MelonLoader 업데이트나 `MelonLoader.runtimeconfig.json` 변경 의심).

### 문서
- `TROUBLESHOOTING.md`에 "업데이트된 것 같다 — 무엇이 바뀌었는지 가르기" 표(게임 빌드·런타임·모드 DLL 줄별 판단, `hostfxr` 번호만 바뀐 경우 설명).

## [2.11.53] - 2026-12-14

> 102차 감사 — 다른 모드가 같은 게임 메서드를 Harmony로 패치하면 부팅 끝에 경고. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 635건, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 102장.

### 추가 (`Core.cs`, `Managers/PatchOwners.cs`, `tests/SixtarGateMod.Tests/PatchOwnersTests.cs`)
- 모든 모드 초기화가 끝난 뒤(`OnLateInitializeMelon`) 이 모드가 패치한 메서드에 다른 Harmony 소유자가 있으면 `[Harmony/Owners] 다른 모드(…)도 이 모드가 패치한 게임 메서드 N개를 패치함 — 동작이 겹칠 수 있음: …`을 한 번 남깁니다. 예: `SixtarGatePractice.dll`도 `SoundModuleForFMOD.Play`를 후킹합니다.
- 판정·문구는 순수 모듈 `PatchOwners`(다른 소유자만, 이름 순·중복 제거, 메서드 8개까지 적고 나머지는 개수)로 두고 `PatchOwnersTests` 2건을 추가했습니다.

### 문서
- `TROUBLESHOOTING.md`에 "다른 모드와 함께 쓸 때" 절(경고 뜻, 네이티브 후킹은 못 잡는 한계).

## [2.11.52] - 2026-12-14

> 101차 감사 — 미릴리즈 커밋 2개(큰 파일 분할, `BmsParser` 고정 BPM 빠른 경로) 감사·릴리즈와 빠른 경로 회귀 시험. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck` 통과 133). 상세는 [REVIEW_2026-12-14.md](docs/03-development/REVIEW_2026-12-14.md) 101장.

### 바뀐 것 (v2.11.51 뒤 main 커밋, 이번에 처음 릴리즈)
- 600줄 넘는 파일을 `partial`로 나눴습니다(`Core.PlayPatches.cs`, `OfflineBypass.Legacy/RankingAndSession/Steam.cs`, `LambdaTranslator.CacheAndReflection/NativeScan.cs`, `PatchResilience.Accessors.cs`). 동작 변경 없음 — `sigcheck` 결과가 분할 전과 같습니다.
- `BmsParser`: 실제 시각을 바꾸지 않는 변속(기준 BPM과 같은 값)·배율 1.0 마디만 있는 차트는 구간 표 대신 고정 공식 `(마디 + 비율) × 240 / BPM`으로 시각을 계산합니다.

### 테스트 (`tests/SixtarGateMod.Tests/BmsParserTests.cs`)
- `Parse_NoEffectiveTempoChange_MatchesConstantFormula`(4건)·`Parse_RealTempoChangeAfterNeutralOnes_StillUsesSegments` 추가: 빠른 경로가 구간 표 경로와 같은 시각을 내고, 진짜 변속이 하나라도 있으면 빠른 경로로 가지 않는지 확인합니다.

### 문서
- `docs/03-development/REVIEW_2026-12-14.md` 신설(101~115차), `docs/README.md` 목록 추가.

## [2.11.51] - 2026-12-13

> 100차 감사 — 빈칸·들여쓰기가 있는 차트의 박자가 밀리던 문제와 먼 변속의 시각 오류. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 628건, `bodycheck`, `sigcheck`, 실제 BMS 1,008개 대조), **실기 미확인**. 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 100장.

### 고침 (`Loaders/GameBmsNormalizer.cs`)
- 게임은 차트 줄의 빈칸을 다듬지 않고 두 글자씩 끊어 읽는데, 모드는 빈칸을 뗀 값으로 검사해 다음 차트를 문제없다고 넘겼습니다. 이제 고쳐서 넘깁니다.
  - 값 뒤에 빈칸이 두 개 이상이거나 메모가 있는 줄: 유령 노트가 생기고 그 줄의 박자가 밀림. 변속 줄이면 곡 전체가 1노트
  - 앞에 빈칸이 있는 줄(들여쓰기): 그 줄의 노트가 모두 사라짐
  - 콜론 뒤 빈칸, 전각 숫자로 적힌 마디 번호
- 값이 없는 `#BPM` 줄이 진짜 `#BPM`보다 앞에 있으면 곡 전체가 1노트가 되던 문제.
- 딱 떨어지지 않는 마디 길이 뒤에서 변속 두 개가 57마디 이상 떨어지면 게임의 32비트 계산이 넘쳐 그 뒤 노트 시각이 모두 어긋나던 문제(재현 시험에서 239초).
- 고쳐 쓰는 차트에서 999마디의 첫 박 뒤 노트가 빠지던 문제.

### 고침 (`Loaders/SxtgBmsConverter.cs`, `Loaders/BmsParser.cs`)
- 값 사이에 빈칸이 낀 sxtg2 줄이 변환되지 않은 채 다른 레인의 노트로 넘어가던 문제. 변환·곡 길이·정리가 값 부분을 같은 함수(`DataPart`)로 읽습니다.

### 테스트
- `GameBmsNormalizerTests` 13건 추가. 게임 규칙 모형에 32비트 변속 계산을 넣고, 아무 데나 빈칸을 넣은 무작위 차트 600개를 깨끗한 차트와 대조합니다.

## [2.11.50] - 2026-12-12

> 출석 진단 오경보 수정. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 후속 장.

### 수정 (`Features/AttendancePopup.cs`)
- `BlockSave=1`이면 `OfflineBypass`가 출석표 요청(`BackEndRequestService.GetAttendanceEventTable`)에 null을 돌려주고, 게임 출석 코루틴(`<WaitUpdateCheck>d__6.MoveNext`, `0x53EC40`)은 state 2에서 출석표가 없으면 팝업 없이 끝납니다(역어셈블 확인). v2.6.0부터 이 정상 종료를 `… state 3을 거치지 않고 종료 … 게임 업데이트로 상태 머신 번호가 바뀌었을 수 있음` 경고로 게임을 켤 때마다 찍었습니다. 이제 출석표가 없으면 일반 메시지로 남기고, 출석표를 받고도 state 3을 거치지 않았을 때만 경고합니다.

### 문서
- `OFFLINE_AND_UNLOCK.md` 3장 코루틴 상태도를 역어셈블 결과대로 정정(state 2의 출석표 없음 종료 경로), `BlockSave=1` 동작 설명 추가.
- `docs/handover/dead-ends.md`에 "진단 경고를 원인 확인 없이 게임 업데이트로 단정" 항목 추가, `REVIEW_2026-12-12.md` 후속 장, `CURRENT_STATUS.md` 91번.

## [2.11.49] - 2026-12-12

> 99차 감사(15회 연속 감사의 마지막) — 짝 없는 롱노트 안내와 차트 정리 단계의 안전망. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 615건, `bodycheck`, `sigcheck`), 인게임 확인 전. 상세와 총괄은 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 99장.

### 추가 (`Loaders/SxtgBmsConverter.cs`, `Managers/CustomTrackManager.cs`)
- 시작이나 끝만 찍힌 롱노트·OPEN은 게임에 나오지 않습니다. 곡을 시작할 때 `짝 없는 롱노트 표시 N개를 뺌: 12마디 채널 13 시작, …`처럼 위치를 `Latest.log`에 알려 줍니다.

### 고침 (`Managers/CustomTrackManager.cs`)
- v2.11.47에서 넣은 차트 정리 단계에서 오류가 나면 정리하지 않은 원래 차트로 진행합니다. 새 단계 때문에 잘 되던 곡이 1노트가 되는 일을 막습니다.

### 문서
- 인수인계 문서(`AGENTS.md`, `docs/handover/`)에 이번 15회 감사의 설계 원칙과 실패한 접근을 정리하고, 감사 기록에 총괄과 남은 실기 확인 항목을 적었습니다.

### 테스트
- 짝 없는 롱노트 보고 1건, 무작위로 깨뜨린 차트 4,000개 시험 1건.

## [2.11.48] - 2026-12-12

> 98차 감사 — 실수로 섞인 채널 하나 때문에 sxtg2 차트 전체의 레인이 어긋나던 문제. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 613건, `bodycheck`, `sigcheck`, 실제 BMS 230개 대조), 인게임 확인 전. 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 98장.

### 고침 (`Loaders/SxtgBmsConverter.cs`, `Loaders/BmsParser.cs`)
- sxtg2 차트에 게임 형식 채널(19, 5x) 줄이 하나라도 있으면, 값이 비어 있어도 차트 전체를 게임 형식으로 읽어 레인이 모두 어긋나던 문제를 고쳤습니다. 채널 16을 쓰고 값이 01~05뿐인 차트는 sxtg2로 보고 섞인 줄만 무시합니다.
- 게임 형식 차트의 곡 길이 계산이 게임이 무시하는 값(`0A`, `04`)과 게임에 없는 채널 16까지 세어, 실제 마지막 노트보다 길어지던 문제를 고쳤습니다.

### 테스트
- 판별 검사 8건을 추가하고, 옛 판별 규칙을 고정하던 검사 1건의 입력을 새 근거에 맞춰 바꿨습니다.

## [2.11.47] - 2026-12-12

> 97차 감사 — BGM 줄이나 변박이 있는 차트가 통째로 1노트 차트로 바뀌던 문제. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 605건, `bodycheck`, `sigcheck`, 실제 BMS 230개 대조), 인게임 확인 전. 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 97장.

### 고침 (`Loaders/GameBmsNormalizer.cs`)
- 게임의 BMS 해석기는 모르는 채널에 값이 하나라도 있으면 예외를 던지고, 그러면 곡 전체가 노트 1개짜리로 바뀌었습니다. 다음이 있는 차트도 이제 원래 노트대로 나옵니다.
  - BGM(`01`)·BGA(`04`·`06`·`07`)·2P 채널 줄
  - 마디 길이(`02`, 변박): 노트와 변속을 실제 시각에 맞춰 옮깁니다
  - `#BPM`이 없거나 탭·빈칸 두 개·소문자로 적힌 경우, `#BPM01`이 `#BPM`보다 앞에 있는 경우
- 예외 없이 조용히 틀리던 경우도 고쳤습니다: 같은 마디·채널의 둘째 줄부터 사라지던 노트, 한 마디에 채널 `03`과 `08`이 섞인 변속, 마디 순서가 뒤섞인 롱노트.
- 문제가 없는 차트는 한 글자도 바꾸지 않고, 차트 파일은 고치지 않습니다. 고쳐 읽은 곡은 `Latest.log`에 이유가 남습니다.

### 테스트
- `GameBmsNormalizerTests` 27건. 역어셈블로 확인한 게임 규칙의 모형으로 다시 읽어 노트 시각을 대조합니다.

## [2.11.46] - 2026-12-12

> 96차 감사 — 노트·음원이 없는 곡과 차트 없는 폴더를 로그로 알림. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 578건, `bodycheck`, `sigcheck`, 실제 커스텀 곡 15개 스캔에서 잘못된 경고 0건). 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 96장.

### 개선 (`Managers/HwaScan.cs`)
- 곡 폴더를 새로 읽을 때 흔한 실수를 `Latest.log`에 한 줄로 알립니다: 노트를 찾지 못한 차트, 음원 없음(`.flac`·`.m4a` 등 쓸 수 없는 파일 이름 포함), `.mp4`가 아닌 영상.
- 차트가 없어 목록에서 빠진 폴더 이름을 알립니다. 예전에는 아무 안내가 없었습니다.

### 테스트
- `HwaScanTests.Scan_ReportsCommonMistakesOnce`를 추가했습니다.

## [2.11.45] - 2026-12-12

> 95차 감사 — 연달아 머지할 때 main 커밋의 CI 검사가 취소되던 문제. 모드 동작 변화 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 577건, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 95장.

### 개발 환경 (`.github/workflows/ci.yml`)
- main은 커밋마다 검사를 끝까지 돌립니다(PR만 이전 검사 취소). `v2.11.20`~`v2.11.33` 중 13개 커밋이 검사 결과 없이 `cancelled`로 남아 있었습니다.
- Node.js 20 지원 종료 경고가 뜨던 액션을 `checkout@v7`·`setup-dotnet@v6`·`cache@v6`으로 올렸습니다.

### 테스트
- 동시성 설정이 되돌아가지 않게 막는 `CiDoesNotCancelMainCommits`를 추가했습니다.

## [2.11.44] - 2026-12-12

> 94차 감사 — 압축을 풀며 폴더가 한 번 더 생긴 곡(`hwa\곡\곡\`)과 묶음 폴더(`hwa\모음\곡들\`)를 인식. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 576건, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 94장.

### 개선 (`Managers/HwaScan.cs`, `Managers/HwaStamp.cs`)
- 차트가 없는 폴더는 안쪽 폴더를 한 단계 더 봅니다. 예전에는 `hwa\곡\곡\chart.bms`처럼 풀린 곡이 아무 안내 없이 목록에서 빠졌습니다.
- 차트가 있는 폴더의 안쪽(백업 폴더 등)과 두 단계 안쪽은 보지 않습니다. 안쪽 곡을 추가·수정해도 탭에 다시 들어가면 반영됩니다.

### 테스트
- `HwaScanTests.Scan_LooksOneLevelInsideFoldersWithoutChart`를 추가했습니다(곡 순서·ID·지문 일치·재사용·변경 감지).

## [2.11.43] - 2026-12-12

> 93차 감사 — Mac에서 옮긴 곡 폴더의 `._` 파일이 진짜 차트 대신 골라지던 문제. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 575건, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 93장.

### 고침 (`Managers/HwaScan.cs`, `Features/CustomNoteSkin.cs`)
- macOS가 USB·네트워크 폴더에 만드는 `._chart.bms` 같은 부속 파일이 이름 순으로 맨 앞이라 차트·자켓·음원·영상으로 골라지고, 그 곡이 노트 없이 BPM 150으로 나오던 문제를 고쳤습니다. `CustomNotes\`의 `._*.png`도 무시합니다.

### 테스트
- `HwaScanTests.Scan_IgnoresAppleDoubleFiles`를 추가했습니다.

## [2.11.42] - 2026-12-12

> 92차 감사 — 스캔 순간 잠겨 있던 차트·곡 정보가 기본값(BPM 150, 폴더 이름)으로 굳던 문제. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 574건, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 92장.

### 고침 (`Managers/HwaScan.cs`, `Managers/CustomTrackManager.cs`, `Loaders/`)
- 차트 편집기나 백신이 파일을 잠근 순간에 CUSTOM 탭에 들어가면 그 곡이 기본 BPM·폴더 이름으로 표시되고, 파일을 다시 저장하거나 게임을 다시 켤 때까지 그대로이던 문제를 고쳤습니다. 이제 지난번에 읽은 값을 보여 주고 다음에 탭에 들어갈 때 다시 읽습니다.
- 파일 읽기가 잠깐 막히면 20·40ms 뒤 두 번 더 시도합니다(차트·곡 정보·자켓·오프라인 세이브 공통).

### 테스트
- 실제로 파일을 잠근 채 스캔하는 검사 2건을 추가했습니다.

## [2.11.41] - 2026-12-12

> 91차 감사 — `info.txt` 난이도에 읽을 수 없는 값이 섞이면 뒤 난이도가 앞자리로 밀리던 문제. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 572건, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 91장.

### 고침 (`Loaders/TrackInfoParser.cs`, `Managers/CustomTrackManager.cs`)
- `난이도: 3, 6, 9+, 12`처럼 숫자에 글자가 붙은 값이 있으면 그 값을 버려 QUASAR 12가 SUPERNOVA 자리로 밀리던 문제를 고쳤습니다. 이제 `9+`, `Lv.9`, `Comet 3 / Nova 6`을 모두 숫자로 읽습니다.
- `-`, `0`, `없음`처럼 비워 둔 자리는 순서를 유지한 채 틀 곡 값을 씁니다(예: `-, -, 9, 12`).

### 문서
- `INSTALL_AND_LAYOUT.md`·`TROUBLESHOOTING.md`·`CUSTOM_TRACKS.md`의 난이도 설명을 바뀐 규칙에 맞췄습니다.

### 테스트
- `TrackInfoParserTests.ParseLevels_KeepsDifficultyPositions` 14건을 추가했습니다.

## [2.11.40] - 2026-12-12

> 90차 감사 — CP949로 저장한 BMS의 한국어 제목이 일본어 한자·반각 가타카나로 깨지던 경우를 바로잡음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 558건, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 90장.

### 고침 (`Loaders/TextDecoder.cs`)
- 곡 정보 파일 없이 BMS `#TITLE`/`#ARTIST`를 쓰는 곡에서, UTF-8이 아닌 한국어 제목 일부(`사랑했지만`, `고래사냥`, `낭만고양이` 등)가 `ｻ邯鉎ﾟﾁｸ`처럼 깨져 보이던 문제를 고쳤습니다. v2.6.3의 규칙은 반각 가타카나만 나온 경우만 걸러, 드문 한자가 섞이면 그대로 통과했습니다. 한국 곡 제목 28개 기준 깨짐 5개 → 0개.
- 일본어 제목은 그대로 Shift-JIS로 읽습니다(2수준 한자만 있는 제목·반각 가타카나 제목 포함).

### 테스트
- `TextDecoderTests`에 한국어 제목 5건, 일본어 제목 4건을 추가했습니다.

## [2.11.39] - 2026-12-12

> 89차 감사 — `SteamManifest.Field`를 중첩 깊이를 세는 KeyValues 토큰 스캐너로 교체(하위 블록의 같은 이름 키 무시). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 549건, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 89장.

### 업데이트 내성 (`Managers/SteamManifest.cs`, `tests/SixtarGateMod.Tests/SteamManifestTests.cs`)
- 문서 주석은 "최상위 키"였지만 정규식은 문서 첫 일치를 써서, Steam이 매니페스트 키 순서를 바꿔 `UserConfig`·`InstalledDepots` 같은 하위 블록이 앞에 오면 하위 블록의 같은 이름 키(`buildid`·`StateFlags`)를 설치 빌드·상태로 읽을 수 있었습니다. 이제 최상위(`"AppState" { … }` 바로 안, 또는 감싸는 블록 없는 조각)의 키만 받습니다.
- 값 안의 `\"`·`\\` 이스케이프를 풀고, `//` 줄 주석·닫히지 않은 따옴표(깨진 파일 → null)를 처리합니다. 정규식(타임아웃 포함)이 필요 없어졌습니다.
- `SteamManifestTests.Field_IgnoresSameNamedKeysInsideNestedBlocks`, `Field_HandlesEscapesCommentsAndBrokenText`를 추가했습니다.

## [2.11.38] - 2026-12-12

> 88차 감사 — `ModConfigParser.InlineCommentStart` null 가드와 15회 연속 감사 기록 문서(`REVIEW_2026-12-12.md`) 신설. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 547건, `bodycheck`, `sigcheck`). 상세는 [REVIEW_2026-12-12.md](docs/03-development/REVIEW_2026-12-12.md) 88장.

### 안정성 (`Managers/ModConfigParser.cs`, `tests/SixtarGateMod.Tests/ModConfigParserTests.cs`)
- 공개 API `InlineCommentStart`가 null에서 `NullReferenceException`을 내던 것을 -1로 돌려주게 했습니다(호출자 `StripInlineComment`는 이미 null을 걸러 실제 경로 영향은 없음).
- `ModConfigParserTests.InlineCommentStart_HandlesNullAndEdges`(`[InlineData]` 6건)를 추가했습니다.

### 문서
- `docs/03-development/REVIEW_2026-12-12.md` 신설: 85~99차 회차 공통 절차(브랜치 → `docs_sync --bump` → `release.ps1` 드라이런 → `--no-ff` 머지·푸시 → `-Publish`), 후보 탐색 방법(리플렉션 엣지 입력 탐색), 회차별 장.
- `docs/README.md` 리뷰 목록에 추가, 51~84차는 CHANGELOG에만 있다는 점을 명시. `CURRENT_STATUS.md`의 오프라인 검증 범위 문구(`v2.4.4~v2.11.0`)를 현재 버전까지로 바로잡고 최근 변경 90번 추가.

## [2.11.37] - 2026-12-12

> 87차 감사 — `AudioMath.TryParseAudioName` 무할당 판정(스팬)과 `HwaScan.IsCustomTrackId` 스팬 오버로드 추가. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 541건, `bodycheck`, `sigcheck`).

### 성능 (`Managers/AudioMath.cs`, `Managers/HwaScan.cs`, `tests/SixtarGateMod.Tests/AudioMathTests.cs`, `tests/SixtarGateMod.Tests/HwaScanTests.cs`)
- `SoundModuleForFMOD.Play` 훅이 공식 곡 본곡·프리뷰를 재생할 때마다 부르는 `AudioMath.TryParseAudioName`이 `preview_` 접두사를 `Substring`으로 떼어 새 문자열을 만든 뒤 버리던 것을 `ReadOnlySpan<char>` 판정으로 바꿨습니다. 커스텀 곡일 때만 곡 ID 문자열을 만들고, 접두사 없는 이름은 입력 문자열을 그대로 씁니다.
- `HwaScan.IsCustomTrackId(ReadOnlySpan<char>)`를 추가했습니다(문자열판과 같은 판정, 커스텀 곡 ID 판정은 여전히 `HwaScan` 한 곳).
- `AudioMathTests.TryParseAudioName_NonPreviewCustomName_ReturnsSameInstance`를 추가하고, `HwaScanTests.IsCustomTrackId_SharedPrefixCheck`가 스팬판도 같은 결과인지 확인합니다.

## [2.11.36] - 2026-12-12

> 86차 감사 — `LambdaTranslator` 번역 사전 읽기 정규식에 1초 제한·정적 캐시 적용. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 540건, `bodycheck`, `sigcheck`).

### 업데이트 내성 · 성능 (`Managers/LambdaTranslator.cs`)
- 번역 사전(`SixtarGateMod.LambdaMap.json`) 항목 정규식 `EntryRx`와 빌드 지문 정규식에 1초 매칭 제한을 걸었습니다(필드 정규식 `FieldRegex`와 같은 값). 깨지거나 비정상적으로 큰 사전 파일에서 매칭이 길어지면 `RegexMatchTimeoutException` → 기존 호출부 처리대로 빈 사전에서 재번역합니다. 전에는 제한이 없어 그동안 부팅이 멈출 수 있었습니다.
- 빌드 지문 정규식을 정적 `Regex` 하나로 만들어, 정적 `Regex.Match` 캐시(15개)에 기대 패턴을 다시 해석하지 않게 했습니다.

## [2.11.35] - 2026-12-12

> 85차 감사 — `AtomicFile` 쓰기 인자 검사를 임시 파일 생성 전으로 당김. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 540건, `bodycheck`, `sigcheck`).

### 안정성 (`Managers/AtomicFile.cs`, `tests/SixtarGateMod.Tests/AtomicFileTests.cs`)
- `WriteAllText`/`WriteAllLines`/`WriteAllBytes`가 경로가 null·빈 문자열·공백이면 임시 파일을 만들기 전에 `ArgumentNullException`/`ArgumentException`을 냅니다. 전에는 임시 파일 이름이 `.{pid}.{guid}.tmp`가 되어 현재 폴더(게임 폴더)에 잠깐 쓰였다가 교체 단계 예외로 지워졌습니다.
- 바이트·문자열 내용이 null이면 빈 임시 파일을 만든 뒤 `NullReferenceException`이 나던 것을 인자 예외로 바꿨습니다.
- `AtomicFileTests.Write_InvalidArgumentsThrowBeforeAnyTempFile`을 추가했습니다.

## [2.11.34] - 2026-12-10

> 84차 감사 — `HwaStamp` null 요소·디렉터리·폴더명 가드 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 539건, `bodycheck`, `sigcheck`).

### 안정성 (`Managers/HwaStamp.cs`, `tests/SixtarGateMod.Tests/HwaStampTests.cs`)
- `HwaStamp.FoldFiles`, `AddFolder`, `SortedSubDirs`에 null 입력/원소 가드를 추가해 비정상 열거 결과에서도 `NullReferenceException`·`ArgumentNullException`이 발생하지 않도록 보강했습니다.
- `HwaStampTests.NullOrBlankInputs_ReturnZeroSafely`에 null 원소·디렉터리·폴더명 케이스를 추가했습니다.

## [2.11.33] - 2026-12-10

> 83차 감사 — `LambdaNames.MatchesPrefix` 무할당 스팬 비교 전환 및 `CoroutineCore` null·정규식 타임아웃 가드 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 539건).

### 성능 · 안전성 (`Managers/LambdaNames.cs`, `tests/SixtarGateMod.Tests/LambdaNamesTests.cs`)
- `LambdaNames.MatchesPrefix`에서 Roslyn 원본 이름 비교 시 문자열 연결(`altPrefix`) 할당을 제거하고 `ReadOnlySpan<char>` 직접 비교로 전환했습니다.
- `CoroutineCore`에 `null` 입력 가드를 추가하고, `OrdinalRx` 및 `CoroutineRx`에 1초 정규식 타임아웃을 지정했습니다.
- `LambdaNamesTests.NullOrEmptyInputs_DoNotThrow`에 `CoroutineCore(null)` 검증을 추가했습니다.

## [2.11.32] - 2026-12-10

> 82차 감사 — `IcfCacheFile.Parse` 스팬 기반 무할당 줄 순회 전환 및 `BuildFingerprint` 16진수 불변 문화권 포맷 통일. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 539건).

### 성능 · 일관성 (`Managers/IcfCacheFile.cs`, `Managers/BuildFingerprint.cs`)
- `IcfCacheFile.Parse`에서 `Split('\n')` 문자열 배열 할당을 제거하고 `ReadOnlySpan<char>`로 줄을 순회하도록 개선했습니다.
- `BuildFingerprint.PeTimestamp`와 `MetadataHeader`의 16진수 포맷 호출에 `CultureInfo.InvariantCulture`를 명시했습니다.
- `IcfCacheFileTests`에 null 입력 가드 검증을 추가했습니다.

## [2.11.31] - 2026-12-10

> 81차 감사 — `OfflineSaveStore` 빈 루트 경로 가드 및 `Delete`/`SteamLanguageFor` 할당 제거. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 539건).

### 안정성 · 성능 (`Managers/OfflineSaveStore.cs`, `tests/SixtarGateMod.Tests/OfflineSaveStoreTests.cs`)
- `OfflineSaveStore.ResolvePath`와 `FindExisting`에 빈/null 루트 경로 가드를 추가해 `Path.Combine` `ArgumentNullException`을 방지했습니다.
- `Delete`의 임시 2원소 배열 할당을 제거하고, `SteamLanguageFor`의 문화권 접두 비교를 `ReadOnlySpan<char>`로 전환해 `Substring` 할당을 없앴습니다.
- `OfflineSaveStoreTests`에 null 루트 경로 방어 검증을 추가했습니다.

## [2.11.30] - 2026-12-10

> 80차 감사 — `HwaScan` null/빈 입력 가드 및 불변 문화권 포맷 통일. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 539건).

### 안정성 · 일관성 (`Managers/HwaScan.cs`, `tests/SixtarGateMod.Tests/HwaScanTests.cs`)
- `HwaScan.Scan`, `FindNamedFile`, `FindFirstByExtension`에 null/빈 배열·문자열 가드를 추가했습니다.
- `HwaScan.Scan` 디버그 로그와 `StampOf` 자켓 지문 포맷을 `CultureInfo.InvariantCulture` 기반 `string.Create`로 통일했습니다.
- `HwaScanTests.ScanAndFindHelpers_HandleNullOrEmptySafely` 테스트를 추가했습니다.

## [2.11.29] - 2026-12-10

> 79차 감사 — `ModConfigParser.TryParseRgba` 스택 버퍼 전환 및 `ModLog.RunCaptured` null 가드 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 538건).

### 성능 · 안전성 (`Managers/ModConfigParser.cs`, `Managers/ModLog.cs`)
- `ModConfigParser.TryParseRgba`의 쉼표 구분 파싱에서 힙 배열 할당(`new float[4]`)을 `stackalloc float[4]`로 교체했습니다.
- `ModLog.RunCaptured`에 `work == null` 조기 반환 가드를 추가했습니다.
- `ModConfigParserTests`에 비유한 RGBA 입력(`NaN`, `Infinity`) 거부 검증을 추가했습니다.

## [2.11.28] - 2026-12-10

> 78차 감사 — `AtomicFile.ReadAllTextShared` 일시 실패 재시도 통일 및 `SteamManifest.Field` 정규식 타임아웃 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 538건).

### 안정성 (`Managers/AtomicFile.cs`, `Managers/SteamManifest.cs`)
- `AtomicFile.ReadAllTextShared`의 재시도 조건을 `IsTransient(ex)`로 통일해 일시적 `UnauthorizedAccessException`도 재시도하고 `PathTooLongException` 등 영구 실패는 즉시 반환하도록 개선했습니다.
- `AtomicFile.WriteAllLines`에 `ArgumentNullException.ThrowIfNull(lines)` 가드를 추가했습니다.
- `SteamManifest.Field`에 1초 정규식 타임아웃과 `RegexMatchTimeoutException` 폴백을 추가했습니다.
- `SteamManifestTests.SteamAppsDir_IgnoresTrailingSeparator`에 루트 경로 경계 검증을 추가했습니다.

## [2.11.27] - 2026-12-10

> 77차 감사 — `CustomAudioManager.PlayLocal` 스트림 등록 순서·실패 정리 보강 및 `AudioMath.ClampVolume` 단위 테스트 추가. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 538건).

### 안정성 · 테스트 (`Managers/CustomAudioManager.cs`, `tests/SixtarGateMod.Tests/AudioMathTests.cs`)
- `CustomAudioManager.PlayLocal`에서 `ch.setPaused(false)` 성공 후에만 `Streams[channel]`에 등록하고, 예외 시 `Streams.Remove(channel)`로 해제된 핸들이 사전에 남지 않도록 보강했습니다.
- `DebugLog` 비활성 시 문자열 할당과 `float` 박싱을 피하도록 조건부 `string.Create(CultureInfo.InvariantCulture, ...)`로 정리했습니다.
- `AudioMathTests.ClampVolume_NormalizesNegativeAndNonFinite` 5건을 추가했습니다.

## [2.11.26] - 2026-12-10

> 76차 감사 — `SxtgBmsConverter.Lcm` 해상도 상한 조기 종료 최적화 및 단위 테스트 추가. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 533건).

### 성능 · 테스트 (`Loaders/SxtgBmsConverter.cs`, `tests/SixtarGateMod.Tests/SxtgBmsConverterTests.cs`)
- `SxtgBmsConverter.Lcm`이 `MaxResolution(3072)`에 도달하면 즉시 상한을 반환하고 `Convert` 루프에서 조기 종료하도록 개선했습니다.
- `SxtgBmsConverterTests.Convert_ClampsHugeLcmResolutionToMaxResolution` 테스트를 추가했습니다.

## [2.11.25] - 2026-12-10

> 75차 감사 — `TrackInfoParser` 줄 분할·전각 숫자 변환 할당 제거 및 `BmsParser.Parse` 단일 줄 빠른 경로 추가. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 532건).

### 성능 (`Loaders/TrackInfoParser.cs`, `Loaders/BmsParser.cs`)
- `TrackInfoParser.ParseTrackInfo`에서 `Split('\n')` 배열 할당 대신 `EnumerateLines`로 줄을 순회하도록 개선했습니다.
- `TrackInfoParser.ParseLevels`에서 전각 숫자(`０`~`９`)가 없는 일반 ASCII 입력일 때 `StringBuilder` 할당을 건너뛰도록 최적화했습니다.
- `BmsParser.Parse(string[] rawLines)`에서 단일 원소 배열일 때 `StringBuilder` 할당 없이 바로 스팬 파서로 넘기도록 빠른 경로를 추가했습니다.
- `BmsParserTests`에 단일 원소 배열 빠른 경로 검증을 추가했습니다.

## [2.11.24] - 2026-12-10

> 74차 감사 — `CustomNoteSkin` 파일 I/O 실패 재시도 보강 및 `NoteEffects.OnFrame` 생존 검사·불변 문화권 로그 통일. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 532건).

### 안정성 · 일관성 (`Features/CustomNoteSkin.cs`, `Features/NoteEffects.cs`)
- `CustomNoteSkin.EnsureLoadedCore`에서 파일 I/O 실패(`anyFailed`) 시 `_loaded`를 `true`로 고정하지 않도록 수정해 다음 플레이에서 잠금 해제된 PNG를 재시도할 수 있게 했습니다.
- `NoteEffects.OnFrame`의 `_renderer` 검사를 Unity 생존 검사(`_renderer != null`)로 보강해 파괴된 네이티브 객체 접근을 방지했습니다.
- `NoteEffects.StartrailPatternRenderer_Register_Patch` 요약 로그를 `CultureInfo.InvariantCulture` 기반 `string.Create`로 통일했습니다.

## [2.11.23] - 2026-12-10

> 73차 감사 — `RandomNoteSkin.EnsureCatalog` 실패 시 매 노트 재시도·경고 스팸 방지 및 루프 인터롭 최적화. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 532건).

### 안정성 · 성능 (`Features/RandomNoteSkin.cs`)
- `EnsureCatalog`에서 `notePackage.noteObjects`가 비어 있거나 스킨이 0개일 때도 `_rendererPtr = uiPtr`을 기록해, 이후 매 노트 스폰마다 카탈로그 구성과 경고 로그가 반복되지 않도록 수정했습니다.
- `prefabs.Count`를 루프 밖으로 캐시하고 이펙터 이름 검사에 조기 `break`를 추가했습니다.
- `NoteCoverMathTests`에 `PositiveInfinity`/`NegativeInfinity` 경계 케이스 2건을 추가했습니다.

## [2.11.22] - 2026-12-10

> 72차 감사 — `KeyLabel` 빈 선행 바인딩 폴백·스택 버퍼 정규화 및 `KeyViewer` 배열 경계 가드 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건).

### 안정성 · 성능 (`Features/KeyLabel.cs`, `Features/KeyViewer.cs`)
- `KeyLabel.Shorten`이 `" | D"`처럼 첫 바인딩 슬롯이 비어 있는 경우 다음 비어 있지 않은 바인딩(`"D"`)을 선택하도록 개선하고, `Compact`에서 64자 이하 키 이름은 `stackalloc` 버퍼를 사용해 `StringBuilder` 할당을 제거했습니다.
- `KeyViewer.TryBindLabels`에서 `Labels` 대입 시 `Math.Min(actions.Length, Labels.Length)` 경계 가드를 추가했습니다.
- `KeyLabelTests.Shorten_TakesFirstBinding`에 선행 빈 바인딩 케이스를 추가했습니다.

## [2.11.21] - 2026-12-10

> 71차 감사 — `CustomMusicSelect` 루프 인터롭·디버그 로그 최적화 및 `PauseWatch` 유한값·불변 문화권 가드 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건).

### 성능 · 일관성 (`Features/CustomMusicSelect.cs`, `Features/PauseWatch.cs`)
- `CustomMusicSelect.TrackSelectController_LoadData_Patch.Postfix`에서 `tracks.Count`를 루프 밖으로 캐시하고, `DebugLog` 비활성 시 `t.DisplayName` IL2CPP 문자열 마샬링을 건너뛰도록 가드했습니다.
- `PauseWatch.IsPaused`의 `_pauseTime` 읽기에 `float.IsFinite(t)` 가드를 추가하고, `When()`·포커스 로그 포맷을 `CultureInfo.InvariantCulture` 기반 `string.Create`로 통일했습니다.

## [2.11.20] - 2026-12-10

> 70차 감사 — `CustomBga` 지연 재생 유한값 가드·조건부 불변 로그 및 `Unlock` 루프 인터롭 최적화. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안정성 · 성능 (`Features/CustomBga.cs`, `Features/Unlock.cs`)
- `CustomBga.BackgroundUIProcessor_PlayBGA_Patch.Prefix`에서 `_reservedDelayTime`에 `float.IsFinite(delay)` 가드를 추가해 비정상 부동소수점 지연 값으로 인한 코루틴 대기 이상을 방지했습니다.
- `DebugLog` 비활성 시 불필요한 문자열 할당과 `float` 박싱을 피하도록 조건부 `string.Create(CultureInfo.InvariantCulture, ...)`로 정리했습니다.
- `Unlock.ItemProvideModule_GetItems_Patch.Postfix`에서 `__result.Count`를 루프 밖으로 캐시해 반복 IL2CPP 인터롭 호출을 제거했습니다.

## [2.11.19] - 2026-12-10

> 69차 감사 — `Core.FinishProcessor_UpdatePatternTime_Patch` 매 프레임 핫패스 가드 및 불변 문화권 로그 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 성능 · 일관성 (`Core.cs`)
- `FinishProcessor_UpdatePatternTime_Patch.Prefix`에서 정적 플래그 `!IsCustomTrackActive`와 관리 코드 null(`__instance is null`)을 먼저 검사하도록 순서를 조정해 공식 곡 플레이 중 매 프레임 조기 반환을 최적화했습니다.
- 곡 종료 시점 연장 로그를 `CultureInfo.InvariantCulture` 기반 `string.Create`로 통일했습니다.

## [2.11.18] - 2026-12-10

> 68차 감사 — `UpdateGuard.OnUnityLog` 멀티스레드 동기화 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안정성 (`Managers/UpdateGuard.cs`)
- Unity의 `Application.logMessageReceived` 콜백이 작업 스레드에서도 호출될 수 있으므로 `OnUnityLog`의 `_seen`·`_suppressed` 접근을 `_logLock`으로 동기화해 동시 예외 발생 시 `HashSet` 경합을 방지했습니다.

## [2.11.17] - 2026-12-10

> 67차 감사 — `ModConfig.ReloadIfChanged` 빈 경로 가드 및 불변 문화권 로그 포맷 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안정성 · 일관성 (`Managers/ModConfig.cs`)
- `ReloadIfChanged`에 `string.IsNullOrEmpty(ConfigPath)` 가드를 추가해 초기화 전 호출 시 `FileInfo("")` 예외 로그가 남지 않도록 방어했습니다.
- 설정 로드 요약 로그를 `string.Create(CultureInfo.InvariantCulture, ...)`로 통일했습니다.

## [2.11.16] - 2026-12-10

> 66차 감사 — `OfflineSaveStore` 공유 읽기 중복 제거(`TextDecoder.ReadAllBytesShared` 재사용). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 코드 품질 · 안정성 (`Managers/OfflineSaveStore.cs`)
- `OfflineSaveStore.Read`가 중복 구현되어 있던 `ReadShared` 대신 `Loaders.TextDecoder.ReadAllBytesShared`를 직접 호출하도록 통합해 `int.MaxValue` 초과 크기 폴백 가드를 함께 적용했습니다.

## [2.11.15] - 2026-12-10

> 65차 감사 — `CustomMarathon` 배너 텍스트 예외 방어 및 중단 시 배너 상태 정리. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안정성 (`Features/CustomMarathon.cs`)
- `CustomMarathon.Draw`에서 다음 곡 `DisplayName` 읽기에 `try/catch` 폴백(`"?"`)을 추가해 트랙 래퍼가 수집된 상태에서도 마라톤 결과 배너가 정상 표시되도록 보강했습니다.
- `CustomMarathon.Abort`에서 `_banner`와 `_bannerSecond`를 함께 초기화해 중단 시 배너 캐시가 남지 않도록 정리했습니다.

## [2.11.14] - 2026-12-10

> 64차 감사 — `PlayAssist` 세션 종료 플래그 정리 및 불변 문화권 로그 포맷 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안정성 · 성능 (`Features/PlayAssist.cs`)
- `EndPlay`에서 `_suppressFlash = false`를 명시적으로 초기화해 비정상 종료 후 다음 플레이의 판정 이펙트 억제가 남지 않도록 보강했습니다.
- `EnsureSession`의 세션 포인터 일치 분기를 관리 코드 null 비교(`CurrentJudge is null`)로 정리하고, 플레이 시작 로그의 판정 범위 출력을 `CultureInfo.InvariantCulture` 기반 보간으로 바꿔 `float` 박싱을 제거했습니다.

## [2.11.13] - 2026-12-10

> 63차 감사 — `NoteEffects` 표시 범위(`renderRange`) 나눗셈 0/음수 방어 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안전성 (`Features/NoteEffects.cs`)
- `StartrailPatternRenderer.Register` 후속 처리에서 `ModConfig.NoteSpeedChaosMin`에 `Math.Max(0.1f, ...)` 하한을 적용해 0 이하 값으로 인한 `renderRange` 무한대/음수 계산을 방지했습니다.

## [2.11.12] - 2026-12-10

> 62차 감사 — `JudgmentBar.GetShapeSprite` 스프라이트 래퍼 생존 검사 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안전성 (`Features/JudgmentBar.cs`)
- `GetShapeSprite` 캐시 조회에서 `cached.texture != null` 접근 전에 `cached != null` Unity 생존 검사를 먼저 수행하도록 보강해, 파괴된 `Sprite` 래퍼의 프로퍼티 접근 예외를 방지했습니다.

## [2.11.11] - 2026-12-10

> 61차 감사 — `Overlay.Begin` 일시 예외 복구 및 `Overlay.Label` null 방어. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안정성 (`Features/Overlay.cs`)
- `Overlay.Begin`에서 씬 전환 중 일시적 예외 1회로 영구 비활성화(`_failed = true`)되지 않도록 연속 3회 실패 시에만 비활성화하고 재확인 카운트다운을 초기화하도록 보강했습니다.
- `Overlay.Label`에서 `text`가 `null`인 경우 빈 문자열로 정규화해 `UnityEngine.UI.Text.text`에 `null`이 전달되지 않도록 방어했습니다.

## [2.11.10] - 2026-12-10

> 60차 감사 — `CustomJackets.SetJacketImage` 텍스처 생존 검사 및 비동기 콜백 곡 ID 비교 정규화. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안전성 · 일관성 (`Features/CustomJackets.cs`)
- `SetJacketImage`에 `img == null || sprite == null || sprite.texture == null` 생존 검사를 추가해 비동기 콜백·재적용 시 파괴된 텍스처 할당을 방지했습니다.
- `TrackInfoViewer`와 플레이·결과 화면 비동기 자켓 콜백의 곡 ID 일치 검사에 `StringComparison.OrdinalIgnoreCase`를 적용했습니다.

## [2.11.9] - 2026-12-10

> 59차 감사 — `MediaOverrideManager` 캐시 스프라이트 `DontUnloadUnusedAsset` 보호 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안정성 · 리소스 (`Managers/MediaOverrideManager.cs`)
- `MediaOverrideManager.Store`에서 캐시되는 `Sprite`에도 `HideFlags.DontUnloadUnusedAsset`를 지정해 씬 전환 시 `Resources.UnloadUnusedAssets()`가 텍스처가 아닌 스프라이트 래퍼를 해제하지 않도록 보강했습니다.

## [2.11.8] - 2026-12-10

> 58차 감사 — `HwaStamp.Compute`·`CustomTrackManager.LoadChartText`·`HwaScan.TrackIdFor` I/O·null 방어 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안정성 (`Managers/HwaStamp.cs`, `Managers/CustomTrackManager.cs`, `Managers/HwaScan.cs`)
- `HwaStamp.Compute`의 `SortedSubDirs(root)` 호출에 `IOException`·`UnauthorizedAccessException` 가드를 추가해 루트 열거 실패 시에도 0을 안전하게 반환하도록 했습니다.
- `CustomTrackManager.LoadChartText`에서 스캔 후 삭제된 차트 파일(`!fi.Exists`)에 대해 경고 로그와 함께 빈 문자열을 반환하도록 방어했습니다.
- `HwaScan.TrackIdFor`의 `folderName` 매개변수에 null-안전 처리를 추가했습니다.

## [2.11.7] - 2026-12-10

> 57차 감사 — `AudioMath.ClampVolume` 도입 및 `CustomAudioManager` 스트림 등록 순서 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안전성 · 일관성 (`Managers/AudioMath.cs`, `Managers/CustomAudioManager.cs`)
- `AudioMath.ClampVolume`을 추가해 비유한 볼륨은 `1f`로, 음수 볼륨은 `0f`로 보정해 FMOD 위상 반전을 방지하고 `PlayLocal`·`ApplyVolumes`의 중복 볼륨 보정을 통합했습니다.
- `CustomAudioManager.PlayLocal`에서 `Streams` 등록을 `ch.setPaused(false)` 직전으로 옮겨 재생 시작 시점부터 스트림 관리 맵과 동기화되도록 정리했습니다.

## [2.11.6] - 2026-12-10

> 56차 감사 — `TrackInfoParser` 정규식 타임아웃 가드 및 `PngDecoder` `multiIdat` 스트림 해제 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안정성 · 리소스 (`Loaders/TrackInfoParser.cs`, `Loaders/PngDecoder.cs`)
- `TrackInfoParser`의 메타데이터 정규화 정규식 5종에 1초 매치 타임아웃(`TimeSpan.FromSeconds(1)`)을 추가하고 `RegexMatchTimeoutException` 시 원문 트림으로 폴백하도록 보강해 비정상 입력으로 인한 역추적 지연을 방지했습니다.
- `PngDecoder.TryDecode`에서 다중 `IDAT` 청크용 `MemoryStream`이 조기 반환(`return false`) 경로에서 누수되지 않도록 `try/finally`로 해제를 보장했습니다.

## [2.11.5] - 2026-12-10

> 55차 감사 — `SxtgBmsConverter` 3자리 `#WAV` 헤더 판별·줄 순회 헬퍼 통합. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 코드 품질 (`Loaders/SxtgBmsConverter.cs`)
- `NormalizeValueWidth`와 `HasThreeCharWavHeader`에 중복되던 3자리 `#WAVxxx` 헤더 판별을 `TryParseThreeCharWavHeader`로 통합했습니다.
- `HasThreeCharWavHeader`와 `IsSxtgFormat`의 수동 줄 분할 루프를 `NextLineSpan`으로 통합해 CR/LF 처리 일관성을 높였습니다.

## [2.11.4] - 2026-12-10

> 54차 감사 — BGA URL 비교 정규화 및 판정바 텍스처 생존 검사. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안전성 · 일관성 (`Managers/MediaOverrideManager.cs`, `Features/JudgmentBar.cs`)
- `MediaOverrideManager`의 인게임 BGA 중복 적용 방지를 `StringComparison.OrdinalIgnoreCase` 비교로 보강해 대소문자만 다른 Windows 경로에서의 불필요한 재준비를 막았습니다.
- `JudgmentBar.GetShapeSprite` 캐시 히트 시 `cached.texture != null` 생존 여부까지 확인하도록 보강했습니다.

## [2.11.3] - 2026-12-10

> 53차 감사 — `LambdaTranslator.FieldRegex` 컴파일·타임아웃·스레드 안전 보강. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안정성 · 성능 (`Managers/LambdaTranslator.cs`)
- `FieldRegex` 캐시 조회에 `lock (cache)`를 추가하고, 정규식에 `RegexOptions.Compiled` 및 1초 매치 타임아웃(`TimeSpan.FromSeconds(1)`)을 적용해 역추적 지연 및 스레드 경합을 방지했습니다.

## [2.11.2] - 2026-12-10

> 52차 감사 — `CustomNoteSkin` 풀 노트 예외 경고 1회 제한 및 `Overlay` 실패 텍스처 해제. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 안정성 · 리소스 (`Features/CustomNoteSkin.cs`, `Features/Overlay.cs`)
- `CustomNoteSkin.Apply`의 예외 경고를 `_applyWarned`로 1회 제한해 업데이트 시 풀 노트마다 경고가 반복되는 로그 폭주를 막았습니다.
- `Overlay` 초기화에서 `_whiteSprite = MakeSprite(tex)`가 null을 반환하면 생성한 `tex`를 즉시 파괴하도록 누수 방어를 추가했습니다.

## [2.11.1] - 2026-12-10

> 51차 감사 — `Overlay.MakeSprite` `FullRect` 최적화 및 null 방어. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`).

### 성능 · 안전성 (`Features/Overlay.cs`)
- `Overlay.MakeSprite`의 `Sprite.Create`에 `SpriteMeshType.FullRect`를 지정해 자켓·판정바 마스크 스프라이트 생성 시 `Tight` 알파 윤곽 메시 계산 부하를 제거했습니다.
- `tex == null` 방어 가드를 추가했습니다.

## [2.11.0] - 2026-12-10

> 5차 10회 연속 감사 10회차(50차, 총괄·인수인계 문서 정리). 모드 DLL 동작은 `v2.10.9`와 같음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`). 상세는 [REVIEW_2026-12-10.md](docs/03-development/REVIEW_2026-12-10.md) 50장·총괄.

### 문서
- `REVIEW_2026-12-10.md` 41~50차 총괄표·다음 실기 확인 목록, `docs/README.md` 링크 범위 마감.
- `CURRENT_STATUS.md` 41~50차 이력, `HANDOVER_NOTES.md` 실기 검증 현황, `rationale.md` 8항(5차 감사 설계 원칙), `AGENTS.md` 훅 요약(오디오 `ACCURATETIME`·곡 ID 접두어 단일화) 최신화.

## [2.10.9] - 2026-12-10

> 5차 10회 연속 감사 9회차(49차, 도구·CI·위생·청소). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`(+ 자체 검사), `dumpdiff --self-test`, `sigcheck`, `docs_sync --check --trx`), 모드 동작 변경 없음. 상세는 [REVIEW_2026-12-10.md](docs/03-development/REVIEW_2026-12-10.md) 49장.

### 도구 (`tools/release.ps1`)
- 릴리즈 노트 초안은 지금 버전 하나만 남기고 지난 초안을 정리.
- 태그·`local` 미러 푸시를 `git push -q`로 — 정상 진행 메시지가 PowerShell 5.1에서 오류처럼 빨갛게 보이던 것 제거(실패 메시지·종료 코드 판정은 그대로).

### 청소
- `tools/**/__pycache__`, `dist\` 지난 노트 초안 삭제(모두 `.gitignore` 대상).

## [2.10.8] - 2026-12-10

> 5차 10회 연속 감사 8회차(48차, 플레이 보조·오버레이·노트 효과·마라톤). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-10.md](docs/03-development/REVIEW_2026-12-10.md) 48장.

### 안정성 (`Features/CustomMarathon.cs`)
- 마라톤 도중 `hwa\`에서 지운 곡(앨범·채보 파일 없음)은 다음 곡으로 넘어갈 때 건너뜀 — 전에는 채보 없는 곡으로 로딩하거나 빈 항목 하나로 마라톤 전체를 접음.
- 대기열 구성 때 시작 곡 ID를 한 번만 읽음.

## [2.10.7] - 2026-12-10

> 5차 10회 연속 감사 7회차(47차, 미디어: 자켓·BGA·오디오·곡 관리). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 530건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-10.md](docs/03-development/REVIEW_2026-12-10.md) 47장.

### 수정 (`Managers/CustomAudioManager.cs`, `Managers/AudioMath.cs`)
- 커스텀 본곡이 MP3(`.mp3`/`.mp2`)면 FMOD 스트림을 `ACCURATETIME`으로 열어, 가변 비트레이트(VBR) 파일의 곡 끝 판정과 일시정지 후 재개·시작 위치가 채보와 어긋나지 않게 함. 곡 선택 프리뷰는 여는 비용 때문에 제외.

### 안정성 (`Managers/CustomTrackManager.cs`)
- `hwa\` 변경 감지 뒤 하위 폴더 열거가 실패하면 이전 목록을 유지하면서 "다시 스캔" 로그와 목록 재구성을 하지 않음(1초 뒤 다시 확인).

### 테스트
- `AudioMathTests` +9건 (**521건 → 530건**).

## [2.10.6] - 2026-12-10

> 5차 10회 연속 감사 6회차(46차, `Features/` 오프라인 보존·해금). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 521건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-10.md](docs/03-development/REVIEW_2026-12-10.md) 46장.

### 수정 · 안정성 (`Managers/OfflineSaveStore.cs`, `Managers/AtomicFile.cs`)
- Steam 미실행 로컬 세이브 삭제: 새 위치 삭제가 잠김으로 실패해도 옛 위치(`{게임}\OfflineSave\`)는 마저 지움 — 지운 세이브가 옛 위치 보조 읽기로 되살아나던 빈틈 제거.
- `AtomicFile.DeleteWithRetry` 추가: 삭제도 쓰기와 같이 공유 위반·잠금이면 25·50·75ms 간격으로 재시도.

### 진단 (`Features/Unlock.cs`)
- 해금 훅 세 개의 1회 경고 플래그를 나눔 — 업데이트로 여러 훅이 깨져도 각각 로그에 남음.

### 테스트
- `AtomicFileTests` +1건, `OfflineSaveStoreTests` +1건 (**519건 → 521건**).

## [2.10.5] - 2026-12-10

> 5차 10회 연속 감사 5회차(45차, `Core`·진입·일시정지·곡 선택·출석 팝업). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 519건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-10.md](docs/03-development/REVIEW_2026-12-10.md) 45장.

### 업데이트 내성 (`Managers/HwaScan.cs`, `Managers/AudioMath.cs`, `Core.cs`, `Features/CustomMusicSelect.cs`)
- 커스텀 곡 ID 접두어(`CUSTOM_`)를 `HwaScan.TrackIdPrefix`·`HwaScan.IsCustomTrackId` 한 곳으로 통일 — 곡 분류·곡 선택 위치 복원·음원 이름 해석·곡 ID 생성이 따로 문자열을 들고 있어 한 곳만 어긋나면 커스텀 곡이 공식 곡 경로로 새던 위험 제거.

### 성능 (`Core.cs`)
- `OnLateUpdate`: 판정바·키뷰어를 둘 다 끄면 매 프레임 일시정지 상태 읽기(IL2CPP GC 핸들 확인 + 메모리 읽기)를 건너뜀.
- `GotoPlayScene` Prefix: `track.TrackID` 마샬링을 한 번으로.

### 테스트
- `HwaScanTests` +11건 (**508건 → 519건**).

## [2.10.4] - 2026-12-10

> 5차 10회 연속 감사 4회차(44차, `Managers/` 람다 번역·x64 해독기·ICF 스캐너). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 508건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-10.md](docs/03-development/REVIEW_2026-12-10.md) 44장.

### 성능 · 안정성 (`Managers/AtomicFile.cs`, `Managers/LambdaTranslator.cs`, `Managers/IcfScanner.cs`, `Managers/SteamManifest.cs`, `Managers/LambdaNames.cs`)
- 부팅 캐시(람다 번역 사전·ICF 결과) 읽기를 공유 읽기·재시도(`AtomicFile.ReadAllTextShared`)로 통일 — 백신·색인이 캐시를 잠깐 열어 두면 전체 재번역·IL2CPP 메서드 전체 재스캔으로 넘어가 부팅이 늦어지던 것 방지. `SteamManifest.ReadText`도 같은 구현을 공유.
- `LambdaNames.LambdaOrdinal`: `null`/빈 이름 가드.

### 테스트
- `AtomicFileTests` +1건, `LambdaNamesTests` +2건 (**505건 → 508건**).

## [2.10.3] - 2026-12-10

> 5차 10회 연속 감사 3회차(43차, `Managers/` 패치 인프라·업데이트 감시). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 505건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-10.md](docs/03-development/REVIEW_2026-12-10.md) 43장.

### 업데이트 내성 (`Managers/SteamManifest.cs`, `Managers/UpdateGuard.cs`)
- `SteamManifest.PendingBuild`: `StateFlags`의 업데이트 진행 비트(실행·일시 중지·시작·내려받기·스테이징·적용)도 "업데이트 대기"로 판정 — 내려받다 멈춘 업데이트를 "최신"으로 보던 빈틈 보강.
- `SteamManifest.FilesNeedRepair` 추가 + `UpdateGuard` 부팅 경고: Steam이 파일 누락·손상(32/128)으로 표시하면 다음 실행·검증 때 최신 빌드로 바뀔 수 있으니 게임 폴더를 백업하라고 알림.
- `StateFlags`를 `NumberStyles.None`으로 읽어 음수·부호 값이 비트 검사를 오염시키지 않게 함.

### 테스트
- `SteamManifestTests` +10건 (**495건 → 505건**).

## [2.10.2] - 2026-12-10

> 5차 10회 연속 감사 2회차(42차, `Managers/` 설정·파일·스캔·로그). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 495건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-10.md](docs/03-development/REVIEW_2026-12-10.md) 42장.

### 수정 (`Managers/HwaStamp.cs`)
- 게임 실행 중 `hwa\` 폴더를 지우거나 옮기면 지문 계산이 예외로 "안 바뀜" 처리돼 사라진 곡이 CUSTOM 탭에 계속 남던 문제 수정 — 폴더가 없으면 스캔과 같은 지문 `0`을 돌려줘 삭제가 변경으로 감지되고 목록이 비워짐.

### 성능 · 안정성 (`Managers/HwaScan.cs`, `Managers/ModLog.cs`, `Managers/OfflineSaveStore.cs`)
- `HwaScan`: `DebugLog=0`이면 곡마다 경로 6개를 보간하던 디버그 문자열을 만들지 않음(`ModLog.DebugEnabled` 추가).
- `OfflineSaveStore.SanitizeName`: 예약 장치 이름에 `COM0`·`LPT0`·`COM¹²³`·`LPT¹²³` 추가.

### 테스트
- `HwaStampTests` +1건(없는 폴더 지문 = 스캔 지문 0), `OfflineSaveStoreTests` +4건(추가 예약 이름) (**490건 → 495건**).

## [2.10.1] - 2026-12-10

> 5차 10회 연속 감사 1회차(41차, `Loaders/` 계층). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 490건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-10.md](docs/03-development/REVIEW_2026-12-10.md) 41장.

### 성능 (`Loaders/PngDecoder.cs`, `Loaders/SxtgBmsConverter.cs`, `Loaders/TrackInfoParser.cs`)
- `PngDecoder`: 축소될 자켓의 첫 2×2 축소를 해독 루프와 합쳐, 전체 해상도 RGBA 버퍼(`w*h*4`)를 잡지 않고 행 2개 + 절반 크기 결과만 할당 — 4K 자켓 기준 작업 스레드 최대 메모리 33MB → 8MB(LOH 할당·GC 부담 감소). 출력은 예전과 바이트 단위로 같고, 버려지는 홀수 맨 윗줄의 잘못된 팔레트 색인도 예전처럼 `false`(Unity 폴백).
- `SxtgBmsConverter.Convert`: 마디×채널 출력 머리(`#MMMCC:`)의 `ToString("D3")`/`("D2")` 문자열 할당 제거(숫자 문자 직접 기록).
- `TrackInfoParser.ParseLines`: 부제 키 중복 검사 제거(`SubtitleKeyParts`/`ChartAuthorKeyParts` 분리, 동작 동일).

### 테스트
- `PngDecoderTests` +6건(합친 축소 = 전체 해독 후 축소 바이트 대조 5건, 버려지는 줄의 팔레트 색인 오류 1건) (**484건 → 490건**).

## [2.10.0] - 2026-12-09

> 4차 10회 연속 감사 10회차(40차, 총괄·문서화·인수인계 최신화). 모드 DLL 동작 변경 없음(v2.9.9와 같은 코드, 버전만 올림). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 484건·테스트 빌드 0경고, `bodycheck`, `sigcheck`, `dumpdiff --self-test`, `lambdascan` 빌드, `py_compile`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-09.md](docs/03-development/REVIEW_2026-12-09.md) 40장·총괄.

### 문서
- [REVIEW_2026-12-09.md](docs/03-development/REVIEW_2026-12-09.md) 40장 및 4차 10회 감사 총괄표(31~40차, `v2.9.1 ~ v2.10.0`)·다음 실기 확인 체크리스트 정리.
- [docs/README.md](docs/README.md)에 `REVIEW_2026-12-09.md` 링크 등록 및 `REVIEW_2026-12-07.md` 버전 범위 마감.
- [CURRENT_STATUS.md](docs/CURRENT_STATUS.md)·[HANDOVER_NOTES.md](docs/03-development/HANDOVER_NOTES.md) 31~40차 변경 이력 및 실기 검증 현황 최신화.

## [2.9.9] - 2026-12-09

> 4차 10회 연속 감사 9회차(39차, 도구·CI·위생·청소). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 484건, `bodycheck --self-test`, `sigcheck`, `dumpdiff --self-test`, `lambdascan` 빌드, `py_compile`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-09.md](docs/03-development/REVIEW_2026-12-09.md) 39장.

### 위생 · 도구 · 청소 (`tests/SixtarGateMod.Tests/SourceHygieneTests.cs`, `tools/`)
- `SourceHygieneTests`: `SteamClientIsValidIsReadOnlyInsideTry` 추가(`SteamClient.IsValid`가 `try` 밖에서 직접 호출되지 않도록 영구 고정) (**483건 → 484건**).
- `tools/bodycheck --self-test`, `tools/version_diff/dumpdiff --self-test`, `tools/lambdascan` Release 빌드(0경고·0오류), `tools/**/*.py` 문법 검사(`py_compile`) 전체 검증.
- `tools/**/__pycache__` 및 `dist/` 이전 릴리즈 노트 초안 정리.

## [2.9.8] - 2026-12-09

> 4차 10회 연속 감사 8회차(38차, 플레이 보조·오버레이·마라톤). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 483건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-09.md](docs/03-development/REVIEW_2026-12-09.md) 38장.

### 안정성 (`Features/PlayAssist.cs`, `Features/JudgmentBar.cs`, `Features/CustomMarathon.cs`, `Features/KeyViewer.cs`)
- `PlayAssist`: `IsPlaying`에 `!CurrentJudge.WasCollected` 검사를 추가해 수집된 판정 처리기 참조를 즉시 감지하고, `ScoreProcessor_UpdateScore_Patch.Finalizer` 복원 경로도 `try/catch`(`Core.WarnOnce`)로 격리.
- `JudgmentBar`: `sinceLast < 0f` 역전 가드 및 오프셋 문자열 `InvariantCulture` 명시.
- `CustomMarathon`: `OnPlayStarting` 곡 ID 제외 비교를 `OrdinalIgnoreCase`로 통일하고, `OnSceneLoaded` 빈 씬 이름·`TryContinue` null 항목 방어 추가.
- `KeyViewer.LogBindingsOnce`: `actions == null` 가드 추가.

## [2.9.7] - 2026-12-09

> 4차 10회 연속 감사 7회차(37차, 미디어·스킨·노트효과). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 483건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-09.md](docs/03-development/REVIEW_2026-12-09.md) 37장.

### 안정성 (`Features/ShapeMask.cs`, `Features/NoteEffects.cs`, `Features/RandomNoteSkin.cs`, `Features/CustomNoteSkin.cs`)
- `ShapeMask`: `IsShape`에 최대 크기 상한(`MaxDimension = 4096`)을 두어 비정상 크기 입력 시 `w * h * 4` 정수 오버플로·과다 메모리 할당을 방지하고, `Clamp01`의 `NaN` 처리도 `0f`로 안전화.
- `NoteEffects`: `OnFrame`에서 `_renderer.WasCollected` 검사 추가, `TickPointer` `notePtr == IntPtr.Zero` 가드, `note.transform?.parent` null 안전화.
- `RandomNoteSkin`·`CustomNoteSkin`: `OnNoteSpawned`와 공유 스폰 Postfix에 null 가드 추가.

### 테스트
- `ShapeMaskTests` +2건(상한 초과 크기 거부) (**481건 → 483건**).

## [2.9.6] - 2026-12-09

> 4차 10회 연속 감사 6회차(36차, `OfflineBypass`·`Unlock`). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 481건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-09.md](docs/03-development/REVIEW_2026-12-09.md) 36장.

### 업데이트 내성 · 성능 (`Features/OfflineBypass.cs`)
- `OfflineBypass.IsSteamValid`: `SteamClient.IsValid` 조회를 `try/catch`(`Core.WarnOnce`)로 격리하고 `SteamRemoteStorage`(4곳)·`SteamUtils`·`SteamApps`·`FSForSteam` 7개 훅을 모두 통일해 Steamworks 초기화 실패·업데이트 변경 시에도 안전하게 오프라인(로컬 저장·미연결)으로 폴백하도록 보강.
- `OfflineSaveDir`·`LegacyOfflineSaveDir`: 경로 문자열을 최초 1회만 계산해 캐싱(매 Steam Cloud I/O 호출마다 `Path.Combine` 할당 제거).
- `ClientDataProvider_InitializeModule_Patch.Finalizer`·`UserAccountModule_LoadFavorites_Patch.Finalizer`: 폴백 경로 내부 예외도 격리해 부팅·즐겨찾기 로드가 끊기지 않도록 방어.

## [2.9.5] - 2026-12-09

> 4차 10회 연속 감사 5회차(35차, `Core`·진입·일시정지·곡 선택). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 481건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-09.md](docs/03-development/REVIEW_2026-12-09.md) 35장.

### 안정성 · 업데이트 내성 (`Core.cs`, `Features/PauseWatch.cs`, `Features/CustomMusicSelect.cs`)
- `Core`: `SixtarGlobal_GotoMusicSelect_Patch.Postfix`의 `PlayAssist.EndPlay`를 `try/catch`(`WarnOnce`)로 격리해 세션 정리 예외 시에도 `IsCustomTrackActive`/`CurrentSelectedAlbum` 해제가 누락되지 않도록 보강; `CustomSongLength` 비유한(`NaN`/`Infinity`) 방어, `LoadBundle`·`SoundModuleForFMOD.Play` null 가드 추가.
- `PauseWatch.IsPaused`: `Marshal.ReadInt32` 읽기 전에 `_processorObj is null || _processorObj.WasCollected`를 검사해 수집된 네이티브 포인터 역참조를 방지하고, `IsPaused` 폴백 경로도 `try/catch`(`WarnOnce`)로 격리.
- `CustomMusicSelect`: `TrackSelectController.LoadData` 복원에서 `Core.CustomPlayReady` 선검사 및 `TrackID` 대소문자 무시 비교(`OrdinalIgnoreCase`)로 통일.

## [2.9.4] - 2026-12-09

> 4차 10회 연속 감사 4회차(34차, `Managers/` 람다 스캔·트랙·오디오·미디어 매니저). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 481건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-09.md](docs/03-development/REVIEW_2026-12-09.md) 34장.

### 업데이트 내성 · 안정성 (`Managers/NativeLambdaScan.cs`, `Managers/CustomAudioManager.cs`, `Managers/CustomTrackManager.cs`, `Managers/MediaOverrideManager.cs`)
- `NativeLambdaScan.ScanStrict`: 스캔 버퍼 범위를 벗어나는 tail-call `jmp rel32`가 `maxBranchTarget`을 오염시켜 이후 `jmp`/`ret` 종료를 건너뛰고 인접 함수 바이트까지 읽을 수 있던 버그 수정(`target <= code.Length` 범위 제한).
- `CustomAudioManager.ApplyVolumes`: 비유한 보정 볼륨·채널 볼륨(`NaN`/`Infinity`) 시 `1f` 폴백 추가(`PlayLocal`과 일관성 맞춤).
- `CustomTrackManager`: `LoadChartText`·`CreateCustomTrackList` null 가드 및 난이도/BPM 문자열 `InvariantCulture` 명시.
- `MediaOverrideManager.LoadSpriteFromBytes`: 0바이트/null 버퍼 조기 반환으로 빈 파일에 대한 불필요한 `Texture2D` 생성·파괴 방지.

### 테스트
- `NativeLambdaScanTests` +1건(버퍼 밖 tail-call `jmp` 조기 종료 유지) (**480건 → 481건**).

## [2.9.3] - 2026-12-09

> 4차 10회 연속 감사 3회차(33차, `Managers/` 패치 인프라·업데이트 감시). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 480건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-09.md](docs/03-development/REVIEW_2026-12-09.md) 33장.

### 업데이트 내성 · 안정성 (`Managers/PatchSignatureCheck.cs`, `Managers/PatchPreflight.cs`, `Managers/PatchResilience.cs`, `Managers/BuildFingerprint.cs`, `Managers/SteamManifest.cs`, `Managers/UpdateGuard.cs`)
- `PatchSignatureCheck`: `__0`/`__1` 위치 인자 파싱에 `NumberStyles.None` + `InvariantCulture`를 명시해 부호·공백 혼입 오인식 방지, `Check`/`PickOverload`/`PickChangedSignature`/`SameNameMethods` null 입력 가드 추가.
- `UpdateGuard`: `SixtarGateMod.BuildState.txt` 읽기를 `SteamManifest.ReadText`(쓰기 공유 허용·재시도)로 통일해 백신/색인 잠금 시 지문 비교 누락 방지, 크기·시각 문자열 포맷에 `InvariantCulture` 명시.
- `SteamManifest.ReadText`: `attempts < 1`·`retryDelayMs < 0` 클램핑으로 `Thread.Sleep` 음수 예외 방지.
- `PatchResilience`·`PatchPreflight`·`BuildFingerprint`: 공개/내부 API null 입력 가드 보강.

### 테스트
- `PatchSignatureCheckTests` +1건, `BuildFingerprintTests` +1건, `SteamManifestTests` +1건 (**477건 → 480건**).

## [2.9.2] - 2026-12-09

> 4차 10회 연속 감사 2회차(32차, `Managers/` 설정·파일·스탬프·캐시·로그). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 477건·테스트 빌드 0경고, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-09.md](docs/03-development/REVIEW_2026-12-09.md) 32장.

### 안정성 · 성능 (`Managers/ModLog.cs`, `Managers/ModConfigParser.cs`, `Managers/HwaStamp.cs`, `Managers/IcfCacheFile.cs`, `Managers/OfflineSaveStore.cs`)
- `ModLog`: `[ThreadStatic]` 캡처가 `HwaScan.Scan`의 `Parallel.For` 워커 스레드에 전파되지 않아 병렬 스캔 중 `Melon<Core>.Logger`에 직접 동시 접근하던 버그 수정 — `AsyncLocal<CaptureBuffer?>` + 락 보호 버퍼로 변경해 하위 병렬 워커 로그도 안전하게 캡처·`Flush`.
- `ModConfigParser`·`HwaStamp`·`IcfCacheFile`: 공개 API에 `null`/빈 입력 가드 추가.
- `OfflineSaveStore`: `Write`의 `root`/`data` null 가드, `ReadShared` 0바이트 파일 조기 반환, `SteamLanguageFor`의 `IndexOfAny` 구분자 배열 정적 캐싱으로 매 호출 할당 제거.

### 테스트
- `AtomicFileTests.Write_RetriesWhileTargetIsBrieflyLocked`를 `async Task` + `await`로 변경해 `warning xUnit1031` 제거(테스트 빌드 경고 0개).
- `ModConfigParserTests` +1건, `HwaStampTests` +1건, `IcfCacheFileTests` +1건, `OfflineSaveStoreTests` +1건 (**473건 → 477건**).

## [2.9.1] - 2026-12-09

> 4차 10회 연속 감사 1회차(31차, `Loaders/` 계층). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 473건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-09.md](docs/03-development/REVIEW_2026-12-09.md) 31장.

### 성능 · 안정성 (`Loaders/TrackInfoParser.cs`, `Loaders/SxtgBmsConverter.cs`, `Loaders/PngDecoder.cs`, `Loaders/BmsParser.cs`, `Loaders/TextDecoder.cs`)
- `TrackInfoParser`: `IgnoredKeyParts`·`OtherCreditParts`·`ComposerParts`·`Matches`가 `string.Contains(string)`(현재 문화권 비교 + LINQ/델리게이트 할당)을 쓰던 것을 서수 비교(`StringComparison.Ordinal`) 무할당 루프(`ContainsAnyOrdinal`)로 통일하고, `ParseLevels`의 LINQ 체인(`Select`/`OfType`/`ToList`) 박싱을 제거, `ParseLines(null)` 가드 추가.
- `SxtgBmsConverter`: 마디×채널 출력 루프에서 매번 `new char[resolution * 2]`를 할당하던 것을 단일 재사용 버퍼(`slotBuf`)로 교체해 곡 변환 시 GC 할당을 줄이고, `NormalizeValueWidth`·`IsSxtgFormat`·`Convert`에 `null`/빈 문자열 가드 추가.
- `PngDecoder`: 2×2 박스 다운스케일링 핫루프의 4채널 언롤링·증분 인덱스화 및 8비트 팔레트(colorType 3) 경계 검사 최적화.
- `BmsParser`·`TextDecoder`: `Parse(string[])`·`ParseBmsFile`·`Decode`·`IsHalfWidthKanaOnly`·`IsMostlyHangul`에 `null`/빈 입력 가드 추가.

### 테스트
- `BmsParserTests` +1건, `SxtgBmsConverterTests` +1건, `TextDecoderTests` +1건, `TrackInfoParserTests` +1건 (**469건 → 473건**).

## [2.9.0] - 2026-12-07

> 3차 10회 연속 감사 10회차(30차, 총괄·인수인계 문서 정리). 모드 DLL 동작 변경 없음(v2.8.9와 같은 코드, 버전만 올림). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 469건, `bodycheck`, `sigcheck`, `dumpdiff --self-test`, `lambdascan` 빌드, `py_compile`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-07.md](docs/03-development/REVIEW_2026-12-07.md) 30장·총괄.

### 문서
- [REVIEW_2026-12-07.md](docs/03-development/REVIEW_2026-12-07.md) 30장과 3차 10회 감사 총괄(21~30차 회차별 표·다음 실기 확인 체크리스트), 제목 범위 `v2.8.1 ~ v2.9.0`.
- [CURRENT_STATUS.md](docs/CURRENT_STATUS.md) 25~30차 변경 이력 보완 및 [HANDOVER_NOTES.md](docs/03-development/HANDOVER_NOTES.md) 실기 검증 현황에 `v2.8.1~v2.9.0` 요약 추가.

## [2.8.9] - 2026-12-07

> 3차 10회 연속 감사 9회차(29차, 도구·CI·위생 검사). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 469건, `bodycheck`, `sigcheck`, `dumpdiff --self-test`, `lambdascan` 빌드, `py_compile`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-07.md](docs/03-development/REVIEW_2026-12-07.md) 29장.

### 도구 · 위생 (`tools/sigcheck/Program.cs`, `tools/release.ps1`, `tests/SixtarGateMod.Tests/SourceHygieneTests.cs`)
- `tools/sigcheck`: 동적 패치(`NoteEffects`)의 `CheckTokens`·`Check` 호출도 `TargetInvocationException` 포착으로 감싸 한 패치 예외가 전체 검증을 중단하지 않도록 보강.
- `tools/release.ps1`: 임시 TRX 디렉터리(`sxtg-release-trx-$PID`)를 `try/finally`로 항상 정리하도록 개선.
- `SourceHygieneTests`: `CriticalPatchesHaveNonEmptyImpactAndHarmonyPatch` 추가(`[CriticalPatch]` 사유 공백·비패치 클래스 부착 방지) (**468건 → 469건**).
- `tools/bodycheck`·`tools/lambdascan`·`tools/version_diff`·CI(`.github/workflows/ci.yml`) 점검 및 전체 빌드/문법 검증 통과.

## [2.8.8] - 2026-12-07

> 3차 10회 연속 감사 8회차(28차, 람다 번역·x64 해독기). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 468건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-07.md](docs/03-development/REVIEW_2026-12-07.md) 28장.

### 안정성 (`Managers/LambdaNames.cs`, `Managers/LambdaTranslator.cs`, `Managers/IcfScanner.cs`)
- `LambdaNames`: `MatchesPrefix`·`IsClosureTypeName`·`IsStateMachineTypeName`·`StateMachineOrdinal`·`UnescapeJson`에 null/빈 문자열 입력 가드 추가.
- `LambdaTranslator`: `TranslateClosureMethod`·`TranslateMethodInType`·`TranslateCoroutineMoveNext`의 null 형식 인자 가드, `EntryRx` 키 이스케이프 지원(`(?:[^"\\]|\\.)+`), `SaveCache` `updatedAt` `InvariantCulture` 명시.
- `IcfScanner`: `Prepare` `targets == null` 가드 및 `Scan`의 `il2cpp_domain_get`/`il2cpp_domain_get_assemblies` `IntPtr.Zero`/`null` 포인터 역참조 방지.

### 테스트
- `LambdaNamesTests` +1건(null/빈 입력 가드), `NativeLambdaScanTests` +1건(전방 무조건 `jmp` `ret` 건너뜀 + `MovLoad64` 레지스터 복사) (**466건 → 468건**).

## [2.8.7] - 2026-12-07

> 3차 10회 연속 감사 7회차(27차, 플레이 기능·오버레이). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 466건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-07.md](docs/03-development/REVIEW_2026-12-07.md) 27장.

### 안정성 (`Features/NoteCoverMath.cs`, `Features/NoteEffects.cs`, `Features/Overlay.cs`, `Features/JudgmentBar.cs`, `Features/PlayAssist.cs`, `Features/CustomMarathon.cs`)
- `NoteEffects`의 레인 가림(`Hidden`/`FadeIn`/`FadeOut`) 알파 계산을 순수 모듈 `Features/NoteCoverMath.cs`로 분리하고 `FadeInLength`/`FadeOutLength <= 0` 또는 비유한 값(`NaN`/`Infinity`) 입력 시 `0/0` `NaN`이 `CanvasGroup.alpha`에 흘러들지 않도록 방어. `NoteObject_SetHeadPosition_Patch`·`NoteObject_SetNoteLength_Patch`에 `__instance is null` 가드 추가.
- `Overlay.Clamp01`: `NaN` 입력 시 `NaN`을 그대로 돌려주던 것을 `0f` 반환으로 수정.
- `JudgmentBar`: `RegisterHit`에서 비유한 `deltaTimeSeconds`(`NaN`/`Infinity`) 거부, `Draw`에서 비유한 `maxMs` 기본값(`187f`) 복원.
- `PlayAssist`: `ScoreProcessor_UpdateScore_Patch.Prefix`/`Postfix`를 `try/catch`(`Core.WarnOnce`)로 격리해 IL2CPP 프로퍼티/델리게이트 변경 시 점수 처리가 끊기지 않도록 방어, `ReadJudgeRanges`에 `float.IsFinite(unit.range)` 가드 추가.
- `CustomMarathon`: `OnPlayStarting` `track == null` 가드 및 `Draw` `Queue[0]?.DisplayName ?? "?"` 방어.

### 테스트
- `NoteCoverMathTests` 11건 추가(`Hidden` 경계/소프트니스, `FadeIn`/`FadeOut`, 길이 `0`/음수/`NaN` 무오염) (**455건 → 466건**).

## [2.8.6] - 2026-12-07

> 3차 10회 연속 감사 6회차(26차, 미디어: 오디오·BGA·자켓·PNG 디코더). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 455건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-07.md](docs/03-development/REVIEW_2026-12-07.md) 26장.

### 안정성 (`Managers/MediaOverrideManager.cs`, `Managers/CustomAudioManager.cs`, `Managers/AudioMath.cs`, `Features/CustomJackets.cs`, `Features/CustomBga.cs`)
- `CustomAudioManager.TryResolve`의 `preview_`/`CUSTOM_` 접두사 분리(`AudioMath.TryParseAudioName`)와 음원 경로 선택(`AudioMath.SelectAudioPath`)을 순수 모듈 `AudioMath`로 분리해 단위 테스트 가능하게 정리. `PlayLocal`에 `module`/경로 null 가드 및 비유한 볼륨(`NaN`/`Infinity`) `1f` 폴백 추가.
- `MediaOverrideManager`: `RequestAlbumSprite` `onReady` null 가드, `PreloadAll` `albums` null 가드, `PreloadRoutine`에서 `SpriteCache.ContainsKey` 대신 `TryCached`로 파괴된/null 항목 건너뜀 방지, `OverrideBGA`에서 `File.Exists(url)` 확인으로 `hwa\` 스캔 이후 삭제된 BGA 파일로 `VideoPlayer`를 덮어쓰지 않도록 방어.
- `CustomJackets`: `ApplyListThumbnail`에서 파괴된 IL2CPP `TrackObject`(`owner.Pointer == IntPtr.Zero`)의 `_rowTrackIds` 등록 차단, `ClearRowCache()` 호출 시 `TrackInfoViewer_Set_Patch._shownTrackId`도 함께 초기화해 곡 선택 이탈 후 잔류 ID 비교 방지.
- `CustomBga.PlayAfter`: 지연 BGA `player.Play()` 호출을 `try/catch`(`Core.WarnOnce`)로 격리.

### 테스트
- `AudioMathTests` +8건(`TryParseAudioName` 7종, `SelectAudioPath`), `PngDecoderTests` +1건(선행 빈 `IDAT` + `maxWidth` 정확 일치 무축소) (**446건 → 455건**).

## [2.8.5] - 2026-12-07

> 3차 10회 연속 감사 5회차(25차, hwa 폴더 스캔 분리·병렬 읽기·테스트). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 446건, `sigcheck`), **실기 미확인**.

### 리팩토링 · 성능 (`Managers/HwaScan.cs`, `Managers/CustomTrackManager.cs`)
- `CustomTrackManager`에서 곡 폴더 열거·곡 정보/BMS 머리 해석·미디어 우선순위 선택·곡 ID 충돌 번호·지문 재사용 순수 로직을 `Managers/HwaScan.cs`로 분리.
- `HwaScan.Scan`에서 폴더 4개 이상일 때 `Parallel.For`로 폴더별 I/O 및 BMS 파싱을 병렬 수행하되, 최종 `Stamp` 누적과 곡 ID 충돌 번호(`_2`, `_3`…)는 폴더 이름 순으로 결정론적 처리.

### 테스트
- `HwaScanTests` 6건 추가(빈/누락 폴더, 메타데이터·미디어 우선순위 및 `demo.*` BGM 제외, 곡 ID 충돌 번호·경고 로그, 지문 재사용 및 변경 폴더 재파싱, 12폴더 병렬 결정론) (**440건 → 446건**).

## [2.8.4] - 2026-12-07

> 3차 10회 연속 감사 4회차(24차, 업데이트 감시·빌드 지문). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 440건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-07.md](docs/03-development/REVIEW_2026-12-07.md) 24장.

### 안정성 (`Managers/SteamManifest.cs`, `Managers/UpdateGuard.cs`)
- Steam이 게임을 켤 때 `appmanifest_1802720.acf`를 고쳐 쓰는 순간과 부팅이 겹치면 `File.ReadAllText`(쓰기 공유 안 함)가 공유 위반으로 실패해 빌드 확인이 통째로 빠지던 것(검증된 빌드도 "검증되지 않은 게임 빌드 ?"): 쓰기 공유를 허용해 읽고 공유 위반이면 두 번 더 시도(`SteamManifest.ReadText`). 끝내 못 읽으면 매니페스트 없는 설치와 같게 GameAssembly 크기·PE로 판별.
- 패치 점검 요약의 "사전 JIT" 문구를 "사전 검사(JIT·시그니처·준비)"로(v2.8.3부터 준비 단계 예외도 이 수에 들어감).

### 테스트
- `SourceHygieneTests.DocumentedGameBuildIsVerifiedInUpdateGuard`: AGENTS.md 1절의 현재 게임 빌드(`tools/release.ps1`이 릴리즈 노트에 쓰는 값)가 `UpdateGuard` 검증 목록과 GameAssembly 기록에 있는지. `SteamManifestTests`: 쓰기로 열린 파일·BOM·없는 파일 (**437건 → 440건**).

## [2.8.3] - 2026-12-07

> 3차 10회 연속 감사 3회차(23차, 패치 인프라). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 437건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-07.md](docs/03-development/REVIEW_2026-12-07.md) 23장.

### 업데이트 내성 (`Managers/PatchResilience.cs`, `tools/sigcheck`)
- 게임 업데이트로 패치가 가리키는 게임 형식(`[HarmonyPatch(typeof(X), …)]`의 `X`나 인자 형식) 하나가 없어지거나 이름이 바뀌면, 패치 클래스를 찾던 `GetCustomAttributes(typeof(HarmonyPatch))`가 `TypeLoadException`을 던져 **부팅 패치가 하나도 붙지 않던 것**(오프라인 우회 포함 — 서버 종료 뒤 게임이 뜨지 않음): 패치 찾기는 `IsDefined`(속성 인자를 해석하지 않음, 실험 확인), 패치별 준비(사전 JIT·대상 해석·시그니처 대조)와 ICF 준비를 각각 격리. 그 패치만 건너뛰고 필수 패치면 `[Harmony] 필수 패치 빠짐`으로 알림. 안내 문구에 "게임 형식이 없어지거나 이름이 바뀜".
- `tools/sigcheck`도 같은 이유로 그런 업데이트에서 예외로 죽던 것: 그 패치만 "대상 탐색 실패" 오류로 보고.
- 업데이트로 대상 반환형이 `int` → 같은 크기 열거형으로 바뀌면 `__result` 대조가 오류로 보고 패치를 건너뛰던 것: 인자 대조와 같게 같은 크기 정수·열거형은 허용.

### 테스트
- `SourceHygieneTests.HarmonyPatchAttributesAreReadOnlyInsideTry`(모드·`sigcheck`의 `HarmonyPatch` 속성 읽기는 `try` 안에서만, 옛 코드 2곳 검출 확인)와 전제 시험 `AttributeNamingRemovedType_ThrowsOnlyWhenDecoded`(동적 어셈블리), `PatchSignatureCheckTests` 열거형 반환 (**434건 → 437건**).

### 문서
- [IL2CPP_PITFALLS.md](docs/03-development/IL2CPP_PITFALLS.md) 11절 5항, [ARCHITECTURE.md](docs/00-overview/ARCHITECTURE.md) Harmony 적용 순서, [rationale.md](docs/handover/rationale.md) 7항.

## [2.8.2] - 2026-12-07

> 3차 10회 연속 감사 2회차(22차, 오프라인 보존 계층). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 434건, `bodycheck`, `sigcheck`, `check_update.ps1`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-07.md](docs/03-development/REVIEW_2026-12-07.md) 22장.

### 성능 (`Managers/OfflineSaveStore.cs`)
- Steam 미실행 시 게임이 같은 플래그를 다시 저장할 때(`FlagModule.Set`은 값이 같아도 `FileWrite`) 매번 임시 파일 쓰기·디스크 플러시·교체를 하던 것: 새 위치에 같은 내용이 있으면 쓰지 않음. 못 읽으면 평소처럼 씀.

### 업데이트 내성 (`tools/version_diff`)
- `check_update.ps1` [2b]: 새 빌드에만 있는 서버·Steam 의존 형식·메서드(BACKND·레거시 HTTP·랭킹·세션·Steamworks·`…ForSteam`)를 RVA 이동·람다·필드를 빼고 보여 주고, 있으면 경고(`-UpdateBaseline` 차단). 업데이트가 서버 호출을 `OfflineBypass`가 덮지 않는 새 메서드로 옮기면 서버 종료 뒤 멈출 수 있는 것을 미리 찾기 위함. `dumpdiff --offline-candidates`·`--self-test`(CI).
- dumpdiff 재빌드 판정이 폴더의 모든 `.cs`·csproj를 봄.

### 안정성 (`Features/OfflineBypass.cs`)
- 세션 커넥터 조회(`UnitySessionModule.IsConnect`·`UnitySessionProcessor.InitailizeViewItem`) Prefix 격리: 예외 시 솔로 플레이 분기와 같게(미연결·세션 UI 제거). 원본도 같은 조회에서 멈추므로 원본으로 넘기지 않음.
- 여행 모드 Arkk 보상 로컬 계산 실패를 첫 1회 기록(동작은 그대로 빈 보상).

### 테스트
- `OfflineSaveStoreTests`: 같은 내용 생략·바뀐 내용 쓰기·옛 위치 이동·64KB 버퍼 경계 비교 (**427건 → 434건**).

## [2.8.1] - 2026-12-07

> 3차 10회 연속 감사 1회차(21차, 곡 선택 → 플레이 진입 흐름의 `bool` Prefix 격리). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 427건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-07.md](docs/03-development/REVIEW_2026-12-07.md) 21장.

### 안정성 (`Core.cs`, `Features/CustomMarathon.cs`, `Features/CustomBga.cs`, `Features/Unlock.cs`)
- 결과 화면 → 곡 목록(`GotoMusicSelect`) Prefix에 `try`가 없어, 마라톤 다음 곡 준비 중 예외가 나면 결과 화면에서 나갈 수 없던 것: 예외 시 마라톤을 접고 곡 목록으로.
- 곡 시작 번들 콜백(클로저 `track` 읽기)·차트 주입(`new BMSConverter()`)·음원 재생(곡 해석)·CUSTOM 탭 목록 반환·BGA 재생/일시정지(재생 가능 판정) Prefix가 `try` 밖에서 게임 객체를 읽던 것을 `try` 안으로. 예외 시 게임 원래 동작.
- 해금 `FindHideTracks`·`IsContentOwned` Prefix 격리. `IsContentOwned`는 원본이 Steam 미준비 시 게임을 끄므로 예외 시에도 원본으로 넘기지 않고 "미소유"로 답함.
- 씬 로드 처리를 단계별로 격리: 한 단계가 던지면 뒤 단계(커스텀 상태 해제·마라톤·`UpdateGuard` 실기 확인 기록)가 그 씬에서 통째로 빠지던 것. 커스텀 상태 해제는 맨 앞에서.
- 마라톤 중단 정리를 `CustomMarathon.Abort()` 하나로(Esc·다음 곡 시작 실패·새 예외 경로 공용).

### 테스트
- `SourceHygieneTests.BoolPrefixesAreGuarded`: `bool` Prefix는 자체 `try`/`catch`, `try` 앞에는 게임 객체를 읽지 않는 가드만. v2.8.0 소스의 7곳을 모두 잡는 것 확인 (**426건 → 427건**).

### 문서
- 3차 감사 기록 [REVIEW_2026-12-07.md](docs/03-development/REVIEW_2026-12-07.md) 시작(21장), [docs/README.md](docs/README.md) 링크, [rationale.md](docs/handover/rationale.md) 7항에 `bool` Prefix 검사.

## [2.8.0] - 2026-12-07

> 2차 10회 연속 감사 10회차(20차, 최종 문서 정리). 모드 DLL 동작 변경 없음(v2.7.9와 같은 코드, 버전만 올림). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 426건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 20장·총괄.

### 문서
- [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 20장과 2차 총괄(회차별 표·다음 실기 때 확인할 것), 제목 범위 v2.7.1 ~ v2.8.0.
- [rationale.md](docs/handover/rationale.md) 7항: 훅 예외 격리·실패 기억·세계화 고정 모드·문서 수치 자동화 원칙.
- [HANDOVER_NOTES.md](docs/03-development/HANDOVER_NOTES.md) 실기 검증 현황에 v2.7.1~v2.8.0 요약, [AGENTS.md](AGENTS.md) 테스트 런타임·`docs_sync` 옵션·`sigcheck` 기준 갱신, [docs/README.md](docs/README.md) 링크, PROGRESS 56번 완료.

## [2.7.9] - 2026-12-07

> 2차 10회 연속 감사 9회차(19차, 도구·CI). 모드 DLL 동작 변경 없음. 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 426건, `bodycheck`, `sigcheck`, `docs_sync --check --trx`), **실기 미확인**. 상세는 [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 19장.

### 도구 (`tools/docs_sync.py`, `tools/release.ps1`, `.github/workflows/ci.yml`)
- `docs_sync.py --trx`: 문서 테스트 건수의 근거인 정적 집계(`[Fact]`+`[InlineData]` 줄 수)를 실제 xUnit 실행 건수(TRX `Counters total`)와 대조. 주석 처리한 특성·테스트가 아닌 클래스의 `[Fact]` 등으로 어긋나면 실패(전에는 문서 건수가 조용히 틀릴 수 있었음). `[MemberData]`·`[ClassData]`가 생기면 정적 집계 불가로 알림(`SourceHygieneTests`와 같은 전제).
- `docs_sync.py --bump`: 지금 버전보다 낮으면 거부(`2.7.10`을 `2.7.1`로 잘못 치면 버전 표기 5곳이 뒤로 갔음). 일부러 내릴 때만 `--allow-downgrade`.
- CI(ubuntu): 단위 테스트가 TRX를 남기고 문서 대조 단계가 `--trx`로 실행 건수까지 확인.
- `release.ps1`: 테스트 통과 건수를 로캘 의존 콘솔 출력 대신 TRX에서 읽고, 게시 전에 `docs_sync --check --trx` 실행(문서 수치가 틀리면 태그 전에 중단, `python` 없으면 경고).

### 문서
- [BUILD_AND_DEPLOY.md](docs/03-development/BUILD_AND_DEPLOY.md) `docs_sync` 새 옵션·릴리즈 노트 건수 출처, REVIEW 19장.

## [2.7.8] - 2026-12-06

> 2차 10회 연속 감사 8회차(18차, 업데이트 감시·테스트 런타임 일치). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 426건, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 18장.

### 테스트 신뢰성 (`tests/SixtarGateMod.Tests`)
- 단위 테스트를 MelonLoader .NET 런타임과 같은 **세계화 고정 모드**(`InvariantGlobalization`·`PredefinedCulturesOnly`)로 실행. 17차 언어 버그는 테스트가 일반 런타임(문화권 있음)에서 돌아 드러나지 않았음. 기존 422건은 고정 모드에서도 모두 통과.
- `RuntimeParityTests` 3건: 설정이 빠지면 실패, 고정 모드의 문화권 보조 값 기본값, CP949·Shift_JIS 해독.
- `SourceHygieneTests.CurrentCultureIsOnlyAFallback`: `CultureInfo.CurrentCulture`/`CurrentUICulture`는 OS API를 못 부를 때의 보조 값(`TextDecoder`·`OfflineBypass`)으로만 (**422건 → 426건**).

### 문서
- [BUILD_AND_DEPLOY.md](docs/03-development/BUILD_AND_DEPLOY.md) 테스트 절에 고정 모드 설명, REVIEW 18장.

## [2.7.7] - 2026-12-06

> 2차 10회 연속 감사 7회차(17차, 오프라인 세이브·해금). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 422건, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 17장.

### 버그 수정 (`Managers/OfflineSaveStore.cs`, `Features/OfflineBypass.cs`)
- Steam 없이 실행할 때 돌려주는 Steam UI 언어가 OS 언어와 무관하게 늘 `"english"`였던 것(v2.6.2 수정이 실제로는 동작하지 않음). MelonLoader의 .NET 런타임은 `System.Globalization.Invariant=true`라 `CultureInfo.CurrentUICulture`가 늘 고정 문화권(이름 `""`)이었음. 이제 Windows `GetUserDefaultUILanguage`(LANGID)를 먼저 보고, 못 읽을 때만 문화권 이름. 한국어·일본어 PC에서 Steam 없이 처음 부팅하면 게임 언어가 OS 언어로 잡힘.

### 테스트·문서
- `OfflineSaveStoreTests.SteamLanguageFor_PrefersOsUiLanguage` 8건(**414건 → 422건**).
- [OFFLINE_AND_UNLOCK.md](docs/02-systems/OFFLINE_AND_UNLOCK.md) 1-2a 언어 항목, [dead-ends.md](docs/handover/dead-ends.md) 문화권 판정 항목, REVIEW 17장.

## [2.7.6] - 2026-12-06

> 2차 10회 연속 감사 6회차(16차, 플레이 오버레이). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 414건, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 16장.

### 병목·버그 수정 (`Features/JudgmentBar.cs`)
- 판정바 모양 스프라이트(캡슐·마름모)를 만들다 원시 업로드나 `Sprite.Create`가 실패하면 그 결과를 기억하지 않아, 매 프레임 모양마다 `w*h*4`바이트 버퍼를 다시 만들고 업로드를 재시도하며 경고를 남기던 것. 이제 실패한 크기는 이번 플레이 동안 사각형으로 그림(플레이마다 다시 시도).
- `Sprite.Create` 예외가 `JudgmentBar.Draw` 밖으로 새어 판정바 전체가 그려지지 않던 것(모양만 사각형으로 대체).

### 리팩터링·테스트
- 모양 마스크 계산을 순수 모듈 `Features/ShapeMask.cs`로 분리하고 `ShapeMaskTests` 14건 추가(**400건 → 414건**).
- [PLAY_OVERLAY.md](docs/02-systems/PLAY_OVERLAY.md) 모양 스프라이트 실패 절, REVIEW 16장.

## [2.7.5] - 2026-12-06

> 2차 10회 연속 감사 5회차(15차, 플레이 보조·노트 효과·해금·곡 시작 훅). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 400건, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 15장.

### 업데이트 내성 (`Features/PlayAssist.cs`, `Features/NoteEffects.cs`, `Features/Unlock.cs`, `Core.cs`)
- 판정 훅(`JudgeProcessor.Judge`·`OnTickEvent`·`SetPressedState`, 노트마다)·`GearObject.SubscribeObserver`, 노트 그리기 훅(`Register`·`SetHeadPosition`·`SetNoteLength`, 노트·프레임마다), 아이템 목록(`ItemProvideModule.GetItems`) 훅 8개의 예외를 게임 메서드로 내보내지 않고 첫 번만 경고(`Core.WarnOnce`). 실패하면 그 판정·노트·목록은 게임 원래대로.
- `SixtarGlobal.GotoPlayScene` Prefix의 곡 분류·설정 리로드를 격리: 예외가 곡 시작 자체를 끊지 않고, 분류 전에 실패하면 지난 곡의 커스텀 상태가 남지 않게 공식 곡으로.

### 테스트·문서
- `SourceHygieneTests.MediaHooksAreGuarded` 검사 대상에 `PlayAssist`·`NoteEffects`·`Unlock` 추가(400건 유지).
- [PLAY_ASSIST.md](docs/02-systems/PLAY_ASSIST.md)·[NOTE_EFFECTS_AND_SKINS.md](docs/02-systems/NOTE_EFFECTS_AND_SKINS.md) 훅 예외 격리 절, [PLAY_PIPELINE.md](docs/02-systems/PLAY_PIPELINE.md) 0절(곡 분류), REVIEW 15장.

## [2.7.4] - 2026-12-06

> 2차 10회 연속 감사 4회차(14차, 자켓·BGA·음원 훅). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 400건, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 14장.

### 업데이트 내성 (`Features/CustomJackets.cs`, `Features/CustomBga.cs`, `Managers/CustomAudioManager.cs`)
- 자켓 훅 10개·BGA 훅 3개·음원 훅 6개의 예외를 게임 메서드로 내보내지 않고 첫 번만 경고(`Core.WarnOnce`). 특히 목록 행(`TrackObject.SetTrack`, 스크롤마다)·재생 위치(`GetTimelinePosition`, 플레이 중 매 프레임)·페이드 볼륨(`set_CurrectionVolume`, 장면 전환 중 매 프레임)은 업데이트로 인터롭이 바뀌면 곡 목록이 깨지거나 `Player.log`가 프레임마다 쌓일 수 있었음.
- 볼륨은 스트림마다 따로 적용(하나가 실패해도 나머지는 따라감).

### 버그 수정 (`Managers/CustomAudioManager.cs`)
- `Resume(time)`에 유한하지 않은 시간이 오면 위치를 못 옮긴다고 그대로 끝내, 게임 이벤트는 재개되는데 커스텀 음원만 일시정지로 남던 것을 다시 재생하도록.

### 테스트·문서
- `SourceHygieneTests.MediaHooksAreGuarded`: 세 파일의 `void` Prefix/Postfix가 `try`로 시작하는지 검사(새 훅 격리 누락 방지) (**399건 → 400건**).
- [AUDIO_SYSTEM.md](docs/02-systems/AUDIO_SYSTEM.md)·[MEDIA_SYSTEM.md](docs/02-systems/MEDIA_SYSTEM.md) 훅 예외 격리 절, REVIEW 14장.

## [2.7.3] - 2026-12-06

> 2차 10회 연속 감사 3회차(13차, 차트·메타데이터 인코딩). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 399건, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 13장.

### 버그 수정 (`Loaders/TextDecoder.cs`)
- **표시 언어가 영어이고 시스템 로캘(비유니코드 프로그램용 언어)이 한국어인 PC에서 CP949로 저장한 `info.txt`·BMS 제목이 중국어 글자로 깨지던 문제.** "시스템 ANSI"를 .NET 표시 언어의 코드 페이지로 잡아 이런 PC에서는 CP949가 후보 맨 앞에 오지 못했고, CP949 한글은 GBK(936)로도 오류 없이 풀려 그대로 쓰였음. 이제 메모장과 같은 Windows 시스템 로캘(`GetACP`)을 먼저 보고, CJK가 아니면 표시 언어 값. 한 번만 읽어 둠.

### 게임 동작 확인·문서
- 게임이 `#STOP`(채널 09)·`#RANDOM`/`#IF`를 읽지 않음을 기계어로 확인(`"#STOP"` 리터럴은 편집기 연결 메시지 해석에서만 쓰임, `#RANDOM` 리터럴 없음). 모드의 곡 길이 계산도 같으므로 회귀 테스트로 고정하고 [BMS_CONVERSION.md](docs/02-systems/BMS_CONVERSION.md)에 기록.
- [CUSTOM_TRACKS.md](docs/02-systems/CUSTOM_TRACKS.md) 인코딩 절에 "시스템 ANSI" 정의.

### 테스트
- `TextDecoderTests` +7(시스템 로캘 우선 6, CP949가 GBK보다 먼저여야 하는 이유 1), `BmsParserTests` +2 (**390건 → 399건**).

## [2.7.2] - 2026-12-06

> 2차 10회 연속 감사 2회차(12차, 패치 인프라). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 390건, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 12장.

### 업데이트 내성 (`Managers/IcfCacheFile.cs` 신규, `Managers/IcfScanner.cs`)
- 주소 공유(ICF) 검사 결과 캐시(`UserData\SixtarGateMod.IcfCounts.txt`) 읽기·쓰기를 순수 모듈 `IcfCacheFile`로 옮겨 단위 테스트로 고정. 업데이트 뒤 새 빌드에서 처음 부팅할 때 이 캐시가 "다시 훑을지"를 정한다.
- 개수 `0`·`-2` 이하처럼 기록될 수 없는 값(손상된 줄)을 "공유 없음"으로 믿던 것을 버리고, 그 주소가 훅 대상이면 다시 훑음. 이름 안의 줄바꿈은 공백으로 써서 다음 줄이 깨지지 않게.
- 파일 앞 BOM·CRLF(편집기로 열어 저장한 경우)도 같은 지문으로 인정.

### 패치 사전 검사 (`Managers/PatchPreflight.cs`)
- IL `switch` 분기 개수가 음수이거나 IL 끝을 넘으면 읽기 위치가 뒤로 가 같은 IL을 끝없이 돌 수 있던 것을, 끝까지 건너뛰도록.

### 테스트·문서
- `IcfCacheFileTests` 14건 신규 (**376건 → 390건**).
- [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 12장, `CODE_STRUCTURE.md`·`AGENTS.md`·`CURRENT_STATUS.md` 현행화.

## [2.7.1] - 2026-12-06

> 2차 10회 연속 감사 1회차(11차, 람다 번역 이름 규칙·번역 사전). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 376건, `bodycheck`, `sigcheck`), **실기 미확인**. 상세는 [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 11장.

### 업데이트 내성 (`Managers/LambdaNames.cs` 신규, `Managers/LambdaTranslator.cs`)
- 게임 업데이트 뒤 재번역이 기대는 이름 규칙(람다 번호, Interop/Roslyn 접두사, 클로저·상태머신 형식, 코루틴 이름)을 순수 모듈 `LambdaNames`로 옮겨 단위 테스트로 고정.
- 코루틴 접두사를 앞 `_` 없이 `M_d__`로 주면 `M_d`로 잘라 상태머신을 못 찾던 잠재 버그 수정(4형식 모두 받음). 코루틴 이름 정규식은 메서드별로 한 번만 만듦.
- 번역 사전 읽기가 `\uXXXX`·`\/`·`\n` 등 표준 JSON 이스케이프를 풂: 사전을 다른 JSON 도구로 다시 저장해도(`<` → `<`) 매 부팅 재번역하지 않음. 쓰기는 제어 문자도 이스케이프.
- Roslyn 접두사 변환이 메서드 이름 안의 `_b__`까지 바꾸던 것을 첫 하나만.

### 테스트·문서
- `LambdaNamesTests` 45건 신규 (**331건 → 376건**).
- [REVIEW_2026-12-06_2.md](docs/03-development/REVIEW_2026-12-06_2.md) 신설(11장), `CODE_STRUCTURE.md`·`AGENTS.md`·`CURRENT_STATUS.md`·`docs/README.md` 현행화.

## [2.7.0] - 2026-12-06

> 10회 연속 감사 10회차(마지막: 남은 파일·전체 문서·청소). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 331건, `bodycheck`, `sigcheck`), **실기 미확인**. v2.6.1~v2.7.0 10회 감사의 총괄은 [REVIEW_2026-12-06.md](docs/03-development/REVIEW_2026-12-06.md) 맨 끝 "총괄".

### 플레이 흐름 내성 (`Core.cs`)
- 곡 종료 시점 훅 3개(`FinishProcessor.Initialize` Postfix, 매 프레임 `UpdatePatternTime` Prefix, `GetGamePlayAudioLength` Postfix)와 `RhythmGameUtils.GetSelectableCategoty` Postfix에 예외 격리. 전에는 게임 업데이트로 IL2CPP 속성 접근이 실패하면 예외가 게임 메서드로 새어 플레이 씬 초기화가 끊기거나(매 프레임 훅은) `Player.log`가 같은 예외로 가득 찼음. 첫 예외만 경고(`Core.WarnOnce`)하고 그 뒤는 게임 원래 동작으로.

### 문서·청소
- [REVIEW_2026-12-06.md](docs/03-development/REVIEW_2026-12-06.md) 10장·총괄(회차별 변경·테스트 186→331건·남은 실기 확인 목록), [dead-ends.md](docs/handover/dead-ends.md) 이번 감사에서 고친 실패 방식 4건, [HANDOVER_NOTES.md](docs/03-development/HANDOVER_NOTES.md) 6절 v2.6.1~v2.7.0 요약, `AGENTS.md` 1절 업데이트 대기 경고·6절 `sigcheck` 기준 현행화, `CURRENT_STATUS.md`·`PROGRESS.md` 현행화.
- 로컬 `dist/`의 지난 릴리즈 노트 초안 정리(git 제외 파일, 각 릴리즈 본문은 GitHub에 있음). 감사 브랜치는 회차마다 머지 때 삭제돼 남은 것 없음.

## [2.6.9] - 2026-12-06

> 10회 연속 감사 9회차(도구·CI·릴리스 스크립트). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 331건, `bodycheck`, `sigcheck`, `release.ps1` 드라이런), **실기 미확인**. 모드 본체 코드는 바뀌지 않음(버전만).

### 릴리스 스크립트 (`tools/release.ps1`)
- `local` 원격(로컬 미러)에 태그만 올려 미러의 `main`이 태그 커밋보다 뒤처지던 것을, `main`과 태그를 함께 올리도록(v2.6.4~v2.6.8은 손으로 `git push local main`).
- 릴리즈 노트 `릴리즈 스크립트 검증`에 단위 테스트 통과 건수와 `bodycheck` 통과를 적음(전에는 "단위 테스트 통과"뿐이고 `bodycheck`는 돌리면서도 적지 않았음).

### CI (`.github/workflows/ci.yml`)
- `test-windows` 작업 추가: 모드는 Windows에서만 도는데 단위 테스트는 리눅스에서만 돌아, 파일 잠금(`AtomicFile` 교체 재시도)·경로 구분자 같은 Windows 동작을 CI가 시험하지 못했음.
- `python3 -I tools/docs_sync.py --check` 단계 추가(문서 수치·버전 표기, 도구 자체가 리눅스에서 도는지까지).

### 문서 게이트 (`tools/docs_sync.py`, `SourceHygieneTests`)
- 단위 테스트 건수(테스트 파일별 `[Fact]` + `[InlineData]` 줄 수 = xUnit이 세는 값)를 `CODE_STRUCTURE.md` 테스트 표·머리·절 제목과 `AGENTS.md`에 자동으로 맞춤. 회차마다 손으로 고치던 것. `SourceHygieneTests.TestCountsInDocsMatchSources`가 CI에서 같은 검사(`MemberData`/`ClassData`가 생기면 정적 집계 전제가 깨졌다고 실패).

### 업데이트 점검 (`tools/version_diff/check_update.ps1`)
- 모드의 `SteamManifest.PendingBuild`와 같은 판정으로, Steam이 새 빌드 적용을 기다리는 중이면(`TargetBuildID` ≠ `buildid`) "아직 적용 전 파일 기준" 경고.

### 테스트·문서
- `SourceHygieneTests` +1, `AtomicFileTests` 잠금 재시도 시험을 스레드 풀 지연과 무관하게 (**330건 → 331건**).
- [BUILD_AND_DEPLOY.md](docs/03-development/BUILD_AND_DEPLOY.md) 릴리즈 절, [REVIEW_2026-12-06.md](docs/03-development/REVIEW_2026-12-06.md) 9장, `CODE_STRUCTURE.md`·`AGENTS.md`·`CURRENT_STATUS.md` 현행화. `tools/lambdascan` 기준 빌드 주석 보강(26945073에서도 ALL PASS).

## [2.6.8] - 2026-12-06

> 10회 연속 감사 8회차(부팅·업데이트 감지·곡 관리). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 330건, `bodycheck`, `sigcheck`), **실기 미확인**.

### 업데이트 감지 (`Managers/SteamManifest.cs` 신규, `Managers/UpdateGuard.cs`)
- Steam이 새 빌드를 받았거나 받을 준비가 됐는데 아직 적용 전이면(`appmanifest`의 `TargetBuildID`가 `buildid`와 다르거나 `StateFlags`에 업데이트 필요 비트) 부팅 때 `[UpdateGuard] Steam이 게임 업데이트(빌드 N)를 기다리고 있습니다` 경고. `AutoUpdateBehavior=0`은 업데이트를 막지 못하므로 다음 실행 때 게임이 바뀔 수 있음을 미리 알림.
- `buildid` 읽기를 순수 모듈 `SteamManifest`로 옮김(키 정확히 일치·대소문자 무시·숫자만). 게임 폴더 경로 끝에 구분자가 붙어 있으면 `steamapps`를 한 단계 잘못 잡아 매니페스트를 못 찾던 가능성 제거.

### 부팅 (`Core.cs`)
- 초기화 단계(`UpdateGuard`·`LambdaTranslator`·`CustomTrackManager`·`ModConfig`·`CustomNoteSkin`·`NoteEffects`)마다 예외를 가둠. 전에는 한 단계의 예외가 `OnInitializeMelon`을 끝내 Harmony 패치(오프라인 우회 포함)가 하나도 붙지 않은 채 게임이 떴음. 실패하면 `[Boot] … 초기화 실패(나머지 부팅은 계속)`.

### 저장 안정성 (`Managers/AtomicFile.cs`)
- 임시 파일 → 교체(`File.Move`)가 공유 위반으로 실패하면 25·50·75ms 간격으로 최대 4번 시도. 백신·검색 색인·클라우드 동기화가 방금 쓴 파일을 잠깐 열거나 편집기로 `config.txt`를 열어 두면 오프라인 세이브 저장·설정 갱신이 그 한 번 사라지던 문제.
- 오프라인 세이브(`OfflineSaveStore`)와 설정 갱신(`ModConfig` 마이그레이션·도전 옵션 초기화)은 교체 전에 디스크까지 플러시(`durable`): 정전·강제 종료 뒤 0바이트 파일 방지. 다시 만들 수 있는 캐시는 그대로.

### 테스트·문서
- `SteamManifestTests` 9건 신규, `AtomicFileTests` +9건 (**312건 → 330건**).
- [REVIEW_2026-12-06.md](docs/03-development/REVIEW_2026-12-06.md) 8장, [BUILD_AND_DEPLOY.md](docs/03-development/BUILD_AND_DEPLOY.md) 업데이트 대기 경고, [OFFLINE_AND_UNLOCK.md](docs/02-systems/OFFLINE_AND_UNLOCK.md) 저장 재시도·플러시, `CODE_STRUCTURE.md`·`AGENTS.md`·`CURRENT_STATUS.md` 현행화.

## [2.6.7] - 2026-12-06

> 10회 연속 감사 7회차(패치 인프라·업데이트 내성). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 312건, `bodycheck`, `sigcheck`, `lambdascan` ALL PASS), **실기 미확인**.

### 업데이트 내성 (`Managers/PatchResilience.cs`, `Managers/X64Decoder.cs`)
- ICF 빈/상수 스텁 판정을 순수 함수 `X64Decoder.IsTrivialStub`로 옮기고 단위 테스트로 고정. 런타임 ICF 스캔(`IcfScanner`)이 실패했을 때 남는 마지막 보호막이라, 게임 업데이트로 훅 대상이 빈 함수가 됐을 때 패치를 건너뛰는 동작을 오프라인에서 보장. 인식 12종(`ret`·`rep ret`·`ret 0`·`xor al,al`·`xor eax,eax`·`mov al,1`·`xor rax,rax`·`xorps`·`xorpd`·`mov eax,1` 및 동의 인코딩)과 거부 8종(`ret 8`·잘린 바이트·`mov rax,rcx; ret`·보통 함수 머리 등).
- `PatchResilience.IsTrivialNativeStub`은 읽을 수 있는 바이트(최대 8)만 넘겨 판정(동작 동일).

### 부팅 병목 (`Managers/LambdaTranslator.cs`)
- 번역 사전(`SixtarGateMod.LambdaMap.json`)을 읽을 때 항목 × 필드 7개마다 정규식 패턴을 이어 붙여 정적 `Regex.Match`(캐시 15개)를 부르던 것을, 필드 이름마다 한 번 만든 정규식을 재사용하도록.

### 테스트·문서
- `X64DecoderTests` +20건 (**292건 → 312건**), `lambdascan` ALL PASS.
- [IL2CPP_PITFALLS.md](docs/03-development/IL2CPP_PITFALLS.md) 스텁 판정, [REVIEW_2026-12-06.md](docs/03-development/REVIEW_2026-12-06.md) 7장, `CODE_STRUCTURE.md`·`AGENTS.md`·`CURRENT_STATUS.md` 현행화.

## [2.6.6] - 2026-12-06

> 10회 연속 감사 6회차(설정·출석 팝업). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 292건, `bodycheck`, `sigcheck`), **실기 미확인**.

### 설정 (`Managers/ModConfigParser.cs`, `Managers/ModConfig.cs`)
- **버그 수정:** 값 뒤에 붙인 메모(`Hidden=30 # 연습용`, `JudgmentBarSide=Left // 왼쪽`)까지 값으로 읽어 숫자·불리언은 읽기 실패 경고 후 기본값, 문자열은 그대로 틀린 값이 되던 문제. 공백 뒤의 `#`·`//`부터는 줄 끝 주석으로 뗌(값 맨 앞의 `#`는 색 `#RRGGBB`로 유지).
- 게임을 켤 때 도전 옵션(`Sudden`/`Hidden`/`FadeIn`/`FadeOut`)을 0으로 되돌리면서 그 줄의 메모를 지우던 것을 메모는 남기도록.
- `JudgmentBarSide` 오타(예: `Lefft`)는 경고 없이 가운데였던 것을 경고 후 `Center`로.
- 기본 설정 파일 머리 설명에 줄 끝 메모 안내 추가(템플릿 버전은 그대로 6, 기존 파일은 다시 쓰지 않음).

### 출석 팝업 (`Features/AttendancePopup.cs`)
- 진단용 Postfix의 상태 필드 읽기를 `try`로 감쌈. 전엔 업데이트로 접근자가 어긋나면 예외가 게임 코루틴(`MoveNext`)으로 샐 수 있었음(Prefix는 이미 격리).

### 테스트·문서
- `ModConfigParserTests` +11건 (**281건 → 292건**).
- [CONFIG_REFERENCE.md](docs/01-user-guide/CONFIG_REFERENCE.md) 줄 끝 메모·`JudgmentBarSide`, [OFFLINE_AND_UNLOCK.md](docs/02-systems/OFFLINE_AND_UNLOCK.md) 출석 Postfix, [REVIEW_2026-12-06.md](docs/03-development/REVIEW_2026-12-06.md) 6장, `CODE_STRUCTURE.md`·`AGENTS.md`·`CURRENT_STATUS.md` 현행화.

## [2.6.5] - 2026-12-06

> 10회 연속 감사 5회차(오버레이·판정바·키뷰어·노트 효과·노트 스킨). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 281건, `bodycheck`, `sigcheck`), **실기 미확인**.

### 노트 효과 (`Features/NoteEffects.cs`)
- **버그 수정:** 노트별 속도 카오스(`PerLane=0`)에서 머리·길이 setter 연속 호출용 "직전 값" 캐시를 풀 객체 포인터로 비교해, 노트가 드문 구간에서 방금 판정된 노트의 풀 객체가 다음 노트로 다시 나오면(그 사이 다른 노트가 없으면) 이전 노트의 속도를 그대로 쓰던 문제. 노트별 모드는 노트 틱으로 비교(레인별 모드는 풀 객체가 레인을 바꾸지 않아 그대로 포인터).

### 키뷰어 (`Features/KeyViewer.cs`, 신규 `Features/KeyLabel.cs`)
- **개선:** 키 이름 축약을 순수 모듈 `KeyLabel`로 분리. 넘패드 키가 모두 `NUMP`로 잘려 구분되지 않던 것을 `N4`·`NENT`·`N/`로, `Enter` → `ENT`, `Page Down` → `PGDN`, `Caps Lock` → `CAPS`, 마우스 `LMB`/`RMB`/`MMB`. `GetBindingDisplayString` 옵션 0이 돌려주는 짧은 표시 이름(`LShift`·`RCtrl`·`PgUp`·`Num 4`)도 같은 결과. 4글자 자르기는 문자 요소 단위(서로게이트 쌍을 반으로 자르지 않음).

### 노트 스킨 (`Features/CustomNoteSkin.cs`)
- `CustomNotes\*.png`를 공유 모드로 읽어 이미지 편집기가 열어 둔 파일도 읽음(4회차 자켓과 같은 처리).

### 테스트·문서
- `KeyLabelTests` 30건 (**251건 → 281건**).
- [PLAY_OVERLAY.md](docs/02-systems/PLAY_OVERLAY.md) 키 이름 축약, [NOTE_EFFECTS_AND_SKINS.md](docs/02-systems/NOTE_EFFECTS_AND_SKINS.md) 직전 값 비교·공유 읽기, [REVIEW_2026-12-06.md](docs/03-development/REVIEW_2026-12-06.md) 5장, `CODE_STRUCTURE.md`·`AGENTS.md`·`CURRENT_STATUS.md` 현행화.

## [2.6.4] - 2026-12-06

> 10회 연속 감사 4회차(오디오·BGA·자켓 미디어 계층). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 251건, `bodycheck`, `sigcheck`), **실기 미확인**.

### 오디오 (`Managers/CustomAudioManager.cs`, 신규 `Managers/AudioMath.cs`)
- **개선:** 커스텀 곡 프리뷰를 반복 재생(`LOOP_NORMAL` + `setLoopCount(-1)`). 전에는 본곡과 같이 `LOOP_OFF`라 `demo.*`(보통 15~30초)가 끝나면 곡을 다시 고를 때까지 무음이었음. 곡 선택 `SoundController`는 `Play` 한 번 뒤 재생을 FMOD 이벤트에 맡기므로 반복은 스트림이 스스로 해야 함. 본곡(`Game` 채널)은 종료 판정 때문에 그대로 반복 안 함.
- `Play`의 `position`(곡 길이 비율, 원본 기계어로 확인)과 `Resume(time)`의 위치 계산을 순수 모듈 `AudioMath`로 분리해 단위 테스트. 시작 위치는 끝 1ms 앞까지로 자름(전엔 `position = 1`이면 정확히 끝으로 옮김).
- 점검만: `StopAll()`은 내부에서 `Stop(channel)`을 직접 불러 기존 훅이 처리, `SetTemporaryVolume`은 어드벤처 대사 모듈 전용(호출자 5곳 기계어 확인)이라 커스텀 곡과 무관.

### 자켓 (`Managers/MediaOverrideManager.cs`)
- **버그 수정:** 자켓 파일을 `File.ReadAllBytes`로 읽어, 이미지 편집기가 쓰기로 열어 둔 자켓은 읽기 실패가 실패 기록에 남아 다음 `hwa\` 재스캔 전까지 기본 자켓으로 보이던 문제. 공유 모드(`TextDecoder.ReadAllBytesShared`)로 읽음(작업 스레드·동기 경로 모두).
- **개선:** 자켓 미리 읽기(`PreloadAll`) 도중 `hwa\` 재스캔이 일어나면 새 곡 목록의 미리 읽기 요청을 버리던 것을, 진행 중인 것이 끝난 뒤 새 목록으로 이어서 읽도록(이미 캐시된 자켓은 건너뜀).

### 테스트·문서
- `AudioMathTests` 16건 (**235건 → 251건**).
- [AUDIO_SYSTEM.md](docs/02-systems/AUDIO_SYSTEM.md) 프리뷰 반복·`position` 의미·훅하지 않는 함수, [MEDIA_SYSTEM.md](docs/02-systems/MEDIA_SYSTEM.md) 공유 읽기·미리 읽기 대기열, [REVIEW_2026-12-06.md](docs/03-development/REVIEW_2026-12-06.md) 4장, `CODE_STRUCTURE.md`·`AGENTS.md`·`CURRENT_STATUS.md` 현행화.

## [2.6.3] - 2026-12-06

> 10회 연속 감사 3회차(차트·메타데이터·이미지 로더). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 235건, `bodycheck`, `sigcheck`), **실기 미확인**.

### 인코딩 (`Loaders/TextDecoder.cs`)
- **버그 수정:** CP949(한국어 메모장 "ANSI")로 저장한 BMS의 짧은 한글 제목(바이트가 모두 `0xA1~0xDF`, 예: `봄날`)이 Shift-JIS로도 오류 없이 풀려 반각 가타카나(`ｺｽｳｯ`)로 표시되던 문제. Shift-JIS 결과에 반각 가타카나만 있고 전각 가나·한자가 하나도 없으면 그 결과는 보류하고, 뒤 후보(시스템 ANSI → CP949 → GBK) 중 한글이 대부분(⅔ 이상)인 결과가 나오면 그것을 씀. 진짜 반각 가타카나 제목은 한글로 풀리지 않으므로 보류한 Shift-JIS 결과가 그대로 쓰임.
- **병목:** `ReadAllText`가 `FileStream → MemoryStream → ToArray()`로 파일 내용을 두 번 복사하던 것을 크기만큼 한 번에 읽는 `ReadAllBytesShared`로. `ModConfig.ReadConfigLines`의 같은 중복 코드도 이 함수로 통일.

### 자켓·노트 스킨 PNG (`Loaders/PngDecoder.cs`)
- **병목:** 16비트 PNG(색 형식 0/2/4/6, 상위 바이트 사용)와 1/2/4비트 회색조·팔레트 PNG(`pngquant`·`optipng` 결과에 흔함)를 작업 스레드에서 해독. 전에는 모두 메인 스레드 `ImageConversion.LoadImage`로 넘어가 자켓 한 장마다 50~100ms 끊김이 있었음. 필터의 왼쪽 픽셀 간격을 채널 수가 아니라 바이트 단위(`bpp`)로 계산하도록 일반화. 인터레이스·회색조/RGB `tRNS`는 계속 `LoadImage`로 대체.

### 곡 정보 (`Loaders/TrackInfoParser.cs`)
- 주석 줄 판별 `StartsWith("#")`/`StartsWith("//")`가 문화권 비교(ICU에서 보이지 않는 문자를 건너뜀)였던 것을 서수 비교로.

### 테스트·문서
- `PngDecoderTests` 4건(16비트 RGBA/RGB/회색조/회색조+알파, 1·2비트 회색조 확대, 4비트 팔레트+`tRNS`·범위 밖 색인, 규격 밖 깊이 조합 거부), `TextDecoderTests` 14건(짧은 CP949 BMS, 진짜 반각 가타카나 유지, 판별 함수, 공유 읽기) (**217건 → 235건**).
- [CUSTOM_TRACKS.md](docs/02-systems/CUSTOM_TRACKS.md) 인코딩 절, [MEDIA_SYSTEM.md](docs/02-systems/MEDIA_SYSTEM.md) PNG 지원 범위, [REVIEW_2026-12-06.md](docs/03-development/REVIEW_2026-12-06.md) 3장, `CODE_STRUCTURE.md`·`AGENTS.md`·`CURRENT_STATUS.md` 현행화.

## [2.6.2] - 2026-12-06

> 10회 연속 감사 2회차(오프라인 보존 계층). 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 217건, `bodycheck`, `sigcheck`), **실기 미확인**.

### Steam 미실행 오프라인 저장 (`Features/OfflineBypass.cs`, 신규 `Managers/OfflineSaveStore.cs`)
- **저장 위치 버그 수정:** 문서·인수인계에는 `{게임}\UserData\SixtarGateMod.OfflineSave\`로 적혀 있었으나 v2.6.0 코드는 `{게임}\OfflineSave\`에 썼음. 문서대로 `UserData\SixtarGateMod.OfflineSave\`에 쓰고, 옛 폴더는 읽기·존재 확인·삭제에서만 보조로 봄(새 위치 우선, 비파괴). 처음 로컬로 돌릴 때 위치를 로그 한 줄로 알림.
- **Steam UI 언어 대체값 수정:** v2.6.0은 Steam이 없으면 늘 `"english"`를 돌려 한국어 PC의 첫 부팅 언어가 영어로 잡혔음. 게임(`DefaultBootLoader.GetSystemLanguage`·`SetFirstUserOption`, `ManagerBoot.Start`)이 `"koreana"`/`"japanese"`와만 비교함을 기계어로 확인하고, OS UI 언어에 따라 `"koreana"`/`"japanese"`/`"english"`를 돌려줌.
- **이름 규칙 강화:** `..`가 들어간 정상 이름(`a..b.dat`)까지 거부하던 것을 `.`/`..` 경로 구간만 거부로 좁히고, Windows 장치 이름(`CON`·`NUL.txt`·`COM1`…)·끝의 점/공백 별칭·180자 초과(FNV-1a 해시) 처리, Windows 금지 문자 고정 목록(실행 OS와 무관) 적용.
- **병목:** `FileWrite`가 IL2CPP 배열을 인덱서로 한 바이트씩(바이트마다 `Span` 생성·길이 조회) 복사하던 것을 `AsSpan().ToArray()` 한 번으로. 읽기는 공유 모드(`FileShare.ReadWrite | Delete`)로 게임의 동시 쓰기와 충돌하지 않게. 네 훅 모두 예외를 경고로 격리.
- 게임이 직접 부르는 `SteamRemoteStorage` 멤버를 호출 검색으로 전수 확인(위 4개 + `FSForSteam`의 `Files`·`QuotaBytes`·`QuotaRemainingBytes` — Steam 없으면 원본이 예외로 끝나 아무것도 지우지 않으므로 훅하지 않음).

### 테스트·도구·문서
- `OfflineSaveStoreTests` 신설(31건: 이름 펼침·`..`/`.` 거부·장치 이름·끝 점·긴 이름 해시·루트 밖 차단·쓰기/읽기/삭제 왕복·옛 폴더 보조 읽기·언어 이름) (**186건 → 217건**).
- `tools/docs_sync.py`: `CODE_STRUCTURE.md` 소스 표를 줄 수 내림차순으로 자동 재정렬.
- [OFFLINE_AND_UNLOCK.md](docs/02-systems/OFFLINE_AND_UNLOCK.md) 1-2a절(로컬 세이브 규칙·Steam Cloud와 따로 저장됨·언어), [REVIEW_2026-12-06.md](docs/03-development/REVIEW_2026-12-06.md) 2장, `CODE_STRUCTURE.md`·`AGENTS.md`·`CURRENT_STATUS.md` 현행화.

## [2.6.1] - 2026-12-06

> 2026-12-06 10회 연속 감사 1회차. 변경분은 오프라인 검증 완료(`Release` 빌드 0경고·0오류, xUnit 186건, `bodycheck`, `sigcheck`), **실기 미확인**.

### 플레이 흐름 안정성 (`Core.cs`, `Features/PlayAssist.cs`)
- `PlayAssist.EndPlay`: 정리 단계 7개(`PauseWatch`·`Overlay`·`NoteEffects`·`CustomNoteSkin`·`RandomNoteSkin`·`JudgmentBar`·`KeyViewer`)를 모듈별 `Cleanup`으로 격리. `GotoPlayScene` Prefix·`GotoMusicSelect` Postfix 안에서 한 모듈 정리가 예외를 내면 IL2CPP 트램펄린이 원본 호출까지 끊어 곡이 시작되지 않거나 곡 선택으로 돌아가지 못하던 위험과, 뒤 모듈 정리(노트 훅 해제 등)가 빠지던 문제 제거(모듈별 경고 1회).
- `SixtarGlobal_GotoPlayScene_Patch`: `CustomMarathon.OnPlayStarting`(부가 기능) 예외를 격리해 곡 시작이 막히지 않게 함.
- `MikazukiConverter_Parse_Patch`: 대체 1노트 차트 해석까지 실패하면(게임 `BMSConverter` 변경) 예외를 새지 않고 원본 해석기로 넘김(로딩 화면 멈춤 방지, 원인 로그).
- `PlayAssist.ReadJudgeRanges`: 판정 범위를 곡마다 기본값(`36/85/136/187ms`)으로 되돌린 뒤 읽어, 새 판정 처리기 범위 목록에 빠진 판정이 이전 곡 값으로 그려지던 문제 수정.

### 커스텀 곡 관리 (`Managers/CustomTrackManager.cs`)
- `hwa\` 폴더가 사라졌을 때 `_reusedLastScan` 초기화·`MediaOverrideManager.ClearFailed()`·비움 로그 추가(같은 이름으로 되살린 폴더의 자켓·BGA 미리 읽기가 예전 실패 기록으로 건너뛰어지지 않게).

### 문서 정합성 게이트·도구
- `SourceHygieneTests`: `DocsVersionHeadersMatchCsproj`(`docs/README.md` 기준 시점·`CURRENT_STATUS.md` 첫 줄 버전 = csproj), `CodeStructureLineCountsMatchSources`(`CODE_STRUCTURE.md` 파일별 줄 수·파일 수·총 줄 수 = 실제 소스, 누락 행 검출) 추가 (**184건 → 186건**).
- `tools/docs_sync.py` 신설: `CODE_STRUCTURE.md` 줄 수 자동 갱신, `--bump X.Y.Z`로 버전 표기 5곳(csproj·`MelonInfo`·`PROJECT_OVERVIEW`·`docs/README` 기준 시점·`CURRENT_STATUS` 첫 줄) 일괄 갱신, `--check`는 쓰지 않고 차이만 보고(종료 코드 1).
- [REVIEW_2026-12-06.md](docs/03-development/REVIEW_2026-12-06.md) 1장, `CODE_STRUCTURE.md`·`BUILD_AND_DEPLOY.md`·`CURRENT_STATUS.md`·`AGENTS.md` 현행화.

## [2.6.0] - 2026-12-05

> 모든 변경분은 오프라인 검증 완료 (`Release`/`Debug` 빌드 0경고·0오류, xUnit 184건, `bodycheck` `--self-test`/무인터롭/`--interop`, `sigcheck` 통과 133·오류 0·경고 0·런타임대조필요 6, `lambdascan`, `icf_check.py` 139/139, `check_update.ps1`), **실기 미확인**.

### 오프라인 보존·해금·기록 보호 확장
- `Features/OfflineBypass.cs` (`#nullable disable` 제거, 훅 66개 → 76개, 전부 `ICF=1`): Steam Cloud(`SteamRemoteStorage` `FileExists`/`FileRead`/`FileWrite`/`FileDelete`)를 로컬 `UserData\SixtarGateMod.OfflineSave\`로 리다이렉트, `SteamApps.IsDlcInstalled`·`SteamUtils.get_SteamUILanguage`·`FSForSteam.InitializeSteamWorks` 및 `BackEndChatServer` `Connect`/`ConnectLobby`/`ConnectPlay` 오프라인 우회 추가, `BackEndRankingService.GetUserLicenseLevel` `SolarLevel`/`LunarLevel` 초기화.
- `Features/Unlock.cs` (훅 5개 → 8개, 전부 `ICF=1`): `ItemProvideModule.GetItems` Postfix(`SixtarItemData.IsOwned = true`), `TrackLoader.FindHideTracks` Prefix(숨김 곡 노출), `ContentsCheckerForSteam.IsContentOwned` Prefix(스팀 DLC/팩 보유 판정) 추가.
- `Features/PlayAssist.cs`: Adventure 모드 기록 저장 차단 `PlayRecordModule.RecordAdventurePlayData`(`[CriticalPatch]`, `ICF=1`) 추가, `JudgeProcessor.SubscribeObserver` `_onNoteJudgedHandler`를 `EnableJudgmentBar`일 때만 생성, `Judge` null 가드 및 `IsTickLanePressed` 단락 평가.

### 패치 인프라·업데이트 내성·x64 디코더 강화
- `Managers/X64Decoder.cs`: `0F 38`/`0F 3A` SSE/BMI2 정밀 쓰기 마스크, `F3 0F 7E` / `VEX.F3.0F 7E` `pp==1` 조건, REX 없는 8비트 고바이트 레지스터(`AH`~`BH`) `MapByteReg` 보정.
- `Managers/NativeLambdaScan.cs` / `LambdaTranslator.cs`: `DefaultScanBytes` 192 → 256 및 전방 분기(`TryGetForwardBranchTarget`) 추적 시 `i > maxBranchTarget` 경계 보정, `RtlLookupFunctionEntry` 크기 상한 활용 및 `UnverifiedCount` 추적(오프라인 안전 `LogWarning`, `HasReliableBinaryFingerprint` 선확인).
- `Managers/PatchSignatureCheck.cs` / `PatchPreflight.cs` / `PatchResilience.cs`: `FindInjectedMemberType`을 HarmonyX 실동작과 동일하게 대소문자 정확 일치 필드 + 숫자 인덱스(`___0`)로 엄격화, `CompareResult` `IsAssignableFrom` + `ref ValueType` 차단, `ResolveSignatureTypes` 및 `InlineField` `.cctor` 추적, `PatchResilience.IsApplied` 무할당 상태 확인, `PatchManually` 전체 null 방어 및 0 포인터 경고, `_name_k__BackingField` 폴백 제거.
- `Managers/UpdateGuard.cs` / `BuildFingerprint.cs` / `IcfScanner.cs` / `AtomicFile.cs` / `ModLog.cs`: `HasRequiredBinaryKeys` 신뢰 지문 검증 및 `PlayLoading` 구간 예외 추적, `Il2CppDataDirectory\Metadata\global-metadata.dat` 우선 탐색, `IcfScanner` `_base == IntPtr.Zero` 메모리 스캔 폴백, `AtomicFile` `ProcessId`+`Guid` 임시 파일 통일 및 `WriteAllBytes`, `ModLog` `DebugLog=0` 무할당·캡처 예외 보존.

### 런타임 안정성·병목·로더/파서 개선
- `Core.cs` / `Features/*`: Retry/FastRestart 및 `"LicenseTest"`/`"UnitySession"`/`"StaffRoll"` 복귀 시 `EndPlay` 상태 정리, `OnLateUpdate` 모듈별 독립 `try/catch` 및 `finally { Overlay.End(); }`·`ForceRecheck()`, `NoteEffects` `HeadPosition`/`NoteLength` 분리 및 동일 프레임/노트 포인터 캐시, `CustomNoteSkin` 스테이징 로드(실패 시 기존 스프라이트 보존), `RandomNoteSkin` 지연 `_getNoteRef` 바인딩 및 null 캐시 고착 방지, `CustomMarathon` 완료 배너/`catch` 정리, `CustomJackets` `PlayLoading` 중복 재적용 생략 및 `IsApplied` 전환, `CustomBga` 예외 가드, `AttendancePopup`·`PauseWatch`·`CustomMusicSelect`·`KeyViewer`·`JudgmentBar` 보강.
- `Loaders/SxtgBmsConverter.cs` / `BmsParser.cs` / `TrackInfoParser.cs` / `PngDecoder.cs` / `TextDecoder.cs`: `#BPM0xx` 3자리 헤더 및 채널 `03` 일관 판별, sxtg2 `02`/`03`·`04`/`05` 시간순 짝 검증 및 XOR 토글, 네이티브 차트(`19`/`50..59`) `03`/`05` 키 정상 반영, `LevelKeys` 우선순위 및 `RegexContractions` `:`/`-` 뒤 공백 제거 예외, `PngDecoder` null/`tRNS > 256`/가로 초과 축소 보강.
- `Managers/CustomTrackManager.cs` / `MediaOverrideManager.cs` / `CustomAudioManager.cs` / `ScoreMath.cs` / `ModConfig.cs` / `ModConfigParser.cs` / `HwaStamp.cs`: `demo.*` BGM 폴백 제외, `ScanHwaFolder` 원자적 스왑 및 `IsFavorite` 복제 제외, `Texture2D` 누수 `finally` 해제, `getMasterChannelGroup` 결과 확인 및 `LengthMs` 캐시, `ScoreMath` `< 1` 거부·`double` 오버로드, `ModConfig.MaxScore` `double` 정밀도·숫자 파싱 경고·대소문자 무시 마이그레이션, `HwaStamp` 루트 I/O 가드.

### 도구·CI·테스트·문서
- `tools/*` & `.github/workflows/ci.yml`: `tools/sigcheck`에 `CheckTokens` 선실행·`NoteEffects` 2개 검사·`런타임대조필요` 카운트·`LambdaTranslator.UnverifiedCount` 누수 초기화 추가, `tools/bodycheck` net6 SDK 존재 확인·메타데이터 참조 정리, `tools/lambdascan` `--self-test` 및 capstone 길이 비교 개선, `tools/release.ps1` `GameDir`·`local` 미러 푸시 검증, `tools/version_diff/*` 및 `tools/datadump/*.py` 5종 경계/순환/인자 가드 보강.
- `tests/SixtarGateMod.Tests`: `PatchSignatureCheckTests`·`SxtgBmsConverterTests`·`SourceHygieneTests`(`'...'`/`"""..."""`/보간 중첩 인용구 파싱, `Vector2`/`Vector3`/`Color.<상수>` 금지 규칙, `DefaultTemplate` 검증)·`BmsParserTests`·`TrackInfoParserTests`·`ScoreMathTests`·`ModConfigParserTests`·`PngDecoderTests`·`BuildFingerprintTests`·`X64DecoderTests`·`NativeLambdaScanTests` 보강 (**170건 → 184건**).
- `docs/`: `HOOK_TABLE.md`(139개, `icf_check.py` 139/139), [REVIEW_2026-12-05.md](docs/03-development/REVIEW_2026-12-05.md) 작성 및 `CODE_STRUCTURE.md`·`BUILD_AND_DEPLOY.md`·`OFFLINE_AND_UNLOCK.md`·`CURRENT_STATUS.md`·`AGENTS.md` 등 전체 문서 현행화.

## [2.5.1] - 2026-12-02

### 문서·위생 게이트·저장소 정리
- `SourceHygieneTests`: 저장소 전체 마크다운 상대 링크 유효성 검사(`AllRelativeMarkdownLinksResolve`) 및 `PROJECT_OVERVIEW.md` ↔ `.csproj` 버전 동기화 검사(`ProjectOverviewVersionMatchesCsproj`) 추가로 순수 단위 테스트 **170건**(14개 파일) 달성.
- `.gitignore`: 개별 도구별 `bin/`·`obj/` 규칙을 `tools/*/bin/`·`tools/*/obj/` 와일드카드로 통합하고 `*.tmp` 추가.
- 전체 문서 현행화: `CODE_STRUCTURE.md` 실측 파일·줄 수(`mod/` 40개 파일 11,345줄, 테스트 14개 파일 170건)와 `ModConfigParser.cs` 반영, `PROJECT_OVERVIEW.md`·`PROGRESS.md`·`HANDOVER_NOTES.md`·`docs/README.md`(`handover/`·`REVIEW_2026-12-02.md` 추가)·`README.md`(.NET SDK 8.0+/.NET 6 타깃 명시)·`AGENTS.md`(`AttendancePopup.cs`·`-- --self-test`/`-- --interop`·`CheckTokens`·테스트 170건 반영)·`REVIEW_2026-12-02.md`(5차 장 및 5회차 요약 표)·`CURRENT_STATUS.md` 동기화.

## [2.5.0] - 2026-12-02

### 도구·오프라인 검증 강화
- `PatchPreflight` / `tools/sigcheck`: JIT(`PrepareMethod`) 없이 IL 토큰(메서드·필드·형식) 해석만 정적으로 검증하는 `PatchPreflight.CheckTokens`를 신설하고 `tools/sigcheck`에 연동해 업데이트 시 사라진 인터롭 멤버를 게임 실행 전에 검출. `sigcheck`에 `FindRepoRoot()`·`Type.EmptyTypes` 탐색을 적용하고 도달 불가능한 `AmbiguousMatchException` catch 블록 제거.
- `tools/version_diff/check_update.ps1`: `Compare-Object` O(N²) 병목을 정렬 두 포인터 선형 diff로 교체하고 `[2]` 필터링 선형화, `mod/Directory.Build.props.user` `<GameDir>` 자동 인식, 스테일 Release DLL 경고, `-p:GameDir=$Game` 전달, `python -I -B`, 원자적 `-UpdateBaseline`(경고 시 `-Force` 없으면 중단), 경고 시 종료 코드 `1` 반환 추가.
- `tools/version_diff` 도구군: `dumpdiff`(`Program.cs`)에 인자 검증·기반 형식/인터페이스(`T`)·`static`/`inst`·파라미터 개수(`arity`) 추가, `slicecmp.py` 차이 발생 시 종료 코드 `1`, `icf_check.py` 일반 메서드 누락 구분 및 종료 코드 `1`, `dis.py` 대소문자 무관 `0x`/`0X` 및 인자 검증, `xrefs.py` 클래스 경계 정규식(`meta_match`) 적용.
- `tools/release.ps1` / `tools/bodycheck` / `tools/lambdascan`: `release.ps1`의 `$GameDir` 후행 역슬래시 제거·`sigcheck` `-p:GameDir` 전달·`Invoke-Native` `finally` 복구·오프라인 `rev-parse` 가드·CHANGELOG 누락 시 로그 교정; `bodycheck` 엄격한 CLI 옵션 검증·인터페이스(`AllInterfaces`) 오염 검사·TFM `Split('.')` 처리; `lambdascan` `<RollForward>Major</RollForward>`·PE 헤더/섹션 테이블 경계 검증·`--lengths` 옵션 지원.
- `tools/datadump/*.py` 7종: CLI 인자 검증, `prefab_tree.py` 마지막 PPtr 슬롯 누락(`len(raw)-11`) 보완, `result_animation_map.py`/`gear_animations.py`/`mode_items.py`/`skin_packages.py`/`sprite_users.py` `fid == 0`·길이·`struct.error` 가드, `dlc_ids.py` 컨텍스트 매니저(`with open`) 적용.

### 빌드·CI·문서
- `mod/SixtarGateMod.csproj`: 미사용 Unity 참조 6종(`InputLegacyModule`, `InputModule`, `AudioModule`, `UnityWebRequest*`) 정리, `ValidateGameDir` 사전 검증 타깃·`Deterministic`·`PathMap`·Release `DebugType=none`·`LangVersion=12.0`·`CheckEolTargetFramework=false` 추가.
- `.github/workflows/ci.yml`: 최소 권한(`contents: read`), `concurrency`, `timeout-minutes: 15`, NuGet 캐시, `dumpdiff`·`lambdascan` Release 빌드 단계 추가.
- [REVIEW_2026-12-02.md](docs/03-development/REVIEW_2026-12-02.md) 4차 장 추가, `BUILD_AND_DEPLOY.md`·`CURRENT_STATUS.md` 현행화.

## [2.4.9] - 2026-12-02

### 버그 수정·로더/파서 정확도
- `SxtgBmsConverter`: `TryParseDataSpan` 최소 길이 가드(`span.Length < 8` → `< 7`) 교정으로 빈 채널 데이터 줄(`#00116:`)을 정상 제거하고, `NormalizeValueWidth`에서 3의 배수가 아닌 2자리 레거시 줄(`#00103:78F0` 등)은 원본을 보존하도록 수정.
- `BmsParser`: 표준 BGA/Poor 채널(`04`/`05`)이 노트로 오인되던 판별 제거(OPEN은 레인 `11..18`의 값 `04`/`05`), 3자리 차트의 2자리 BPM 줄은 2문자 너비로 안전 파싱, 채널 `02` 변박 배율 상한(`<= 1000.0`) 추가, 마디 0.0 위치 BPM 이벤트를 `baseBpm`에 즉시 반영, `rawLines[i]` null 가드 추가.
- `TrackInfoParser`: `RegexPrefix`에 부정 후방/다단어 인용 lookaround를 적용해 `"Don't 'Give Up'"`·`"M 'Hello World'"` 같은 정상 따옴표가 훼손되지 않으면서 `"D ' Arc"` 계열만 결합하도록 교정하고, 중복된 `ArtistExactKeys` 제거 및 XML 문서 주석 동기화.
- `PngDecoder`: `IHDR` 선행·유일성·13바이트 길이 검증 및 `PLTE` 크기(`1..768`, 3의 배수) 검증 추가, 청크별 ASCII 문자열 할당을 상수 비교로 대체, 단일 `IDAT` 청크에 대해 중간 복사 없는 직접 `MemoryStream` 경로 도입.
- `TextDecoder`: `UTF32Encoding(bigEndian: true)` 정적 캐싱 및 시스템 기본 ANSI 코드 페이지가 후보 목록 앞쪽에서 이미 실패한 경우 중복 디코딩 생략.
- `ModConfig` / `ModConfigParser`: 순수 설정 파싱·색상 정규화·v7~v14 마이그레이션·초기화 로직을 게임 DLL 비의존 `Managers/ModConfigParser.cs`로 분리하고 `MigrateIfOutdated`의 로케일 안전(`CultureInfo.InvariantCulture`)·원자적 쓰기(`AtomicFile`) 적용.

### 테스트·품질 게이트·문서
- `tests/SixtarGateMod.Tests`: `ModConfigParserTests` 신설, `SxtgBmsConverterTests`·`BmsParserTests`·`TrackInfoParserTests`·`PngDecoderTests`·`TextDecoderTests` 회귀 케이스 확충 및 `Convert_LimitsMaxResolution` 어설션 교정(145건 → 168건 통과, 불필요한 `System.Text.Encoding.CodePages` 패키지 참조 제거).
- `SourceHygieneTests`: `.csproj` ↔ `Core.cs` semver 및 `CHANGELOG.md` 일치 검사 추가, 명명된 `catch` 변수·문자열/주석 스트리핑 기반 규칙·다중 `[CriticalPatch]` 검사 정확도 강화.
- [REVIEW_2026-12-02.md](docs/03-development/REVIEW_2026-12-02.md) 3차 장 추가, `CUSTOM_TRACKS.md`·`BMS_CONVERSION.md`·`CONFIG_REFERENCE.md`·`CURRENT_STATUS.md` 현행화.

## [2.4.8] - 2026-12-02

### 버그 수정·안정성
- `JudgmentBar` / `Overlay`: `ShapeCache` 초과 정리 시점을 `Draw()` 프레임 중간에서 `Reset()`으로 옮기고 `Overlay.InvalidateSpriteCache()`를 선행해 같은 프레임에 할당된 스프라이트 파괴 방지, `RegisterHit`/`Draw`의 `-0.0f` 정규화로 `"+-0.0 ms"` 출력 수정, `Overlay.Begin` 폰트 재해석 시 기존 풀 `Text` 컴포넌트 갱신, `Overlay.Create`의 1×1 흰 텍스처 중복 생성 방지.
- `NoteEffects`: `SetNotePatches` 성공 여부를 확인한 뒤에만 `renderRange`를 확장하고 `EndPlay` 시 복구, 한쪽 훅 해제 후 다른 쪽 부착 실패 시에도 해제가 누락되지 않도록 순서 교정, `HeadPosition` 속도 배율에 `_lengthPatchActive` 조건 추가.
- `Core` / `CustomMarathon` / `PauseWatch` / `AttendancePopup` / `RandomNoteSkin`: `MusicSelect`/`OuterSpace`/`Adventure` 씬 진입 시에도 `IsCustomTrackActive` 정리, 마라톤 결과 배너 Esc·자동전환 직후 같은 프레임 재그리기 방지, `PauseWatch.IsPaused` 오프셋 실패 시 `CommonPauseProcessor.IsPaused` 폴백, `AttendancePopup` `moveNext`/`_setState` null 순서 교정, `RandomNoteSkin` null `notePackage` 재시도 무한 루프 차단.
- `CustomNoteSkin` / `MediaOverrideManager` / `CustomTrackManager` / `CustomAudioManager`: `CustomNoteSkin` 로드 성공 후에만 `_loaded`/`_lastNotesStamp` 커밋 및 확장자 `.png` 정확 일치 필터 적용, `MediaOverrideManager` `LoadRawTextureData`에 `w * h * 4` 정확한 크기 전달 및 I/O 실패 시 메인 스레드 동기 재읽기 생략, `CustomTrackManager` `hwa\` 삭제 시 캐시 정리, `CustomAudioManager.PlayLocal` 로그를 등록 `try/catch` 밖으로 이동.

### 성능·업데이트 내성
- `Core.DebugLog`: C# 10 `[InterpolatedStringHandler]` 오버로드 도입으로 `DebugLog=0` 시 보간 인자(`player.isPrepared`, `t.DisplayName` 등) IL2CPP 호출·문자열 할당 완전 제거.
- `PlayAssist`: `ScoreProcessor.UpdateScore`에서 `ScoreInvertCountdown=0 && MaxScore=1000000`일 때 `OnReverseScoreUpdate` IL2CPP 조회까지 건너뛰고, `OnScoreUpdate == null` 시 반전 점수가 삼켜지지 않게 수정, `SubscribeObserver` 조기 반환을 `score` 조회 이전으로 이동.
- `CustomJackets` / `MediaOverrideManager` / `CustomBga`: `TryGetCachedSprite`로 목록·가운데 자켓 캐시 히트 시 클로저 할당 및 중복 `op_Equality` 제거, `IsCustomBgaPlayable` `bgaPlayer` 1회 조회.
- `CustomJackets` / `OfflineBypass` / `Core`: 미사용 훅 인자 8개 제거 및 `__instance == null` 가드 보강으로 업데이트 시 시그니처 변경 내성 강화.

### 문서·정리
- [REVIEW_2026-12-02.md](docs/03-development/REVIEW_2026-12-02.md) 2차 장 추가, `PLAY_OVERLAY.md`·`PLAY_ASSIST.md`·`MEDIA_SYSTEM.md`·`NOTE_EFFECTS_AND_SKINS.md`·`CURRENT_STATUS.md` 현행화, 미사용 `using` 및 실수로 추적된 `0.0f` 파일 제거.

## [2.4.7] - 2026-12-02

### 업데이트 내성·안정성
- `PatchSignatureCheck`: `SameNameMethods`의 비가상 기반 메서드(`new`/은폐) 시그니처 중복 제거, 구조체 간 `__instance` 불일치 오류 판정, 정적 훅 대상의 `___field` 인스턴스 멤버·인덱서 매칭 차단, `Check` 리플렉션 호이스팅.
- `PatchResilience`: `InstanceDeclared` 도입으로 `FindPropertyCore`/`CreatePropertyCloner` 정적 프로퍼티·인덱서 제외, 도달 불가 `AmbiguousMatchException` catch 및 중복 조회 정리.
- `X64Decoder`: BMI1 `blsr`/`blsmsk`/`blsi`(`VEX.vvvv` 목적지) 및 BMI2 `mulx`(`reg` + `vvvv`) 레지스터 쓰기 마스크 교정, 잘못된 VEX 맵(`0`/`4+`)·선행 프리픽스(`66`/`F2`/`F3`/`REX`)·음수 오프셋 거부.
- `BuildFingerprint` / `UpdateGuard`: `HasRequiredBinaryKeys` 검증 추가로 `"?"` 지문이 `BuildState.txt`의 `verifiedPlay` 기록을 덮어쓰지 않도록 방어.
- `LambdaTranslator` / `IcfScanner`: `How.UnverifiedSingle`로 단일 후보 필터 폴백·`OwnerOnly` 경고 유지, `TryCastCache<TOwner>` 캐싱, `buildFingerprint` `Unescape`, `CultureInfo.InvariantCulture` 정수 입출력 통일.

### 테스트·문서
- xUnit 테스트 140건 → **145건** (`PatchSignatureCheckTests` +2, `X64DecoderTests` +2, `BuildFingerprintTests` +1).
- [REVIEW_2026-12-02.md](docs/03-development/REVIEW_2026-12-02.md) 1차 장 작성 및 `docs/handover/rationale.md` 부팅 검증 순서 교정, `docs/CURRENT_STATUS.md` 갱신.

## [2.4.6] - 2026-12-01

### 버그 수정·안정성·성능
- `TrackInfoParser`: `"작곡"` / `"작사·작곡"` / `"작사/작곡"` 아티스트 키 누락 수정 및 `ParseLevels` `CultureInfo.InvariantCulture` 지정.
- `BmsParser` / `SxtgBmsConverter`: 데이터 줄의 유니코드 전각 숫자(`０`–`９`) 거대 배열 할당·`FormatException` 차단(ASCII 숫자 한정 + 무할당 `TryParseDataSpan` 재사용), `#WAVCMD` 헤더의 3자리 차트 오탐 제외, 3자리 미만 데이터 줄 빈 페이로드 방어, `BmsParser.Parse(ReadOnlySpan<char>)` 오버로드 도입으로 `.Split('\n')` 제거 및 레인별 마지막 유효 노트 1회 시각 계산 최적화.
- `TextDecoder` / `PngDecoder`: UTF-32 LE/BE 4바이트 BOM 선행 판별 추가, `PngDecoder` `IHDR` 직후 `MaxPixels` 조기 검증 및 `ZLibStream` 행 단위 스트리밍 디코딩으로 피크 메모리 절반 절감.
- `HwaStamp` / `ScoreMath`: 읽기 권한 없는 하위 폴더가 다른 폴더 변경 감지를 막지 않도록 폴더별 예외 격리, `ScoreMath.Scale`/`Total`의 `NaN`/`Infinity` 입력 `0` 반환 가드.
- `MediaOverrideManager` / `ModConfig` / `CustomTrackManager` / `CustomAudioManager`: `TextureFromRgba` 입력 인자 선검증, `MelonCoroutines.Start` 예외 시 `Pending`/`_preloading` 복구, `_rawUploadBroken` 시 중복 디코딩·이중 디스크 읽기 제거, `ModConfig` ANSI/CP949 한글 설정 값 디코딩·`FileShare.ReadWrite` 통일·`(LastWriteTimeUtc, Length)` 비교, `CustomTrackManager` 차트 캐시 크기 포함 및 템플릿 상수 루프 밖 호이스팅, `CustomAudioManager` 재생 완료 후 `GetTimelinePosition` 길이 유지 및 `ResumeAt` finite/상한 클램프.

### 도구·테스트·문서
- `tools/version_diff` / `tools/lambdascan`: `check_update.ps1` `dumpdiff.exe` 자동 재빌드·임시 파일/종료 코드 검증·`sigcheck -c Release` 호출, `Program.cs` `SigProvider` 중첩 타입/`TypeSpecification` 디코딩, `icf_check.py` O(N) 베어 메서드 인덱싱·오버로드 `moved` 카운트 수정, `slicecmp.py` 음수/길이 불일치 차분 보강, `dis.py` 캐시 mtime 무효화·RIP 조회 보강, `xrefs.py` ICF 다중 이름·실행 섹션별 스캔·`seg[:-4]` 교정, `lambdascan` 인자·섹션 원시 크기 클램프 추가.
- xUnit 테스트 120건 → **140건** (`TrackInfoParserTests` +3, `TextDecoderTests` +3, `BmsParserTests` +4, `SxtgBmsConverterTests` +4, `PngDecoderTests` +4, `ScoreMathTests` +1, `HwaStampTests` +1).
- [REVIEW_2026-12-01.md](docs/03-development/REVIEW_2026-12-01.md) 3차 장 완성, `ARCHITECTURE.md`·`TROUBLESHOOTING.md`·`CUSTOM_TRACKS.md`·`AUDIO_SYSTEM.md`·`BMS_CONVERSION.md`·`CODE_STRUCTURE.md`·`CURRENT_STATUS.md`·`docs/README.md`·`README.md`·`AGENTS.md` 최종 현행화.

## [2.4.5] - 2026-12-01

### 버그 수정·안정성
- `CustomMarathon`: `TryContinue()` 중복 호출(`_transitioning == true`) 시 `DivertingMusicSelect = true`가 빠지면서 후속 `Postfix`가 `IsCustomTrackActive`를 지워 로딩이 멈추던 버그 수정, 결과 화면 밖(일시정지 → 나가기)에서는 마라톤을 접고 정상 복귀하도록 수정.
- `PlayAssist`: `BlockSave=0`일 때도 `Core.IsCustomTrackActive`면 `Record*PlayData` 저장을 항상 차단하도록 수정(`CUSTOM_*` ID 저장 방지), `AllPerfect=1` + `AutoPlay=1` 동시 활성화 시 노트 히트 불빛이 꺼지던 문제 수정, `EnsureSession`의 중복 `CustomNoteSkin.ResetForNewPlay()` 제거.
- `CustomJackets`: 목록 스크롤 중 재활용된 `TrackObject` 행에 이전 곡의 `<LoadThumbnail>b__1` 콜백이 늦게 도착해도 `_rowTrackIds`를 덮어쓰지 않고 무시하도록 경합 수정.
- `Core`: `OnSceneWasLoaded` `definiteBoundary`에 `ModeSelect`/`Title`/`OuterSpace`/`Adventure` 추가 및 메뉴 복귀 시 커스텀 곡 상태 초기화, `Renewal_Play` 직접 재로드 시 잔여 세션 정리, `PauseWatch.CommonPauseProcessor_Initialize_Patch`에서도 `Core.SetPlayStyle(playArgs.PlayStyle)` 갱신, `CustomSongLength`의 `CUSTOM_1NOTE_DEFAULT` 125초 폴백 유지, `GetTracks` null/예외 안전 가드 및 `LoadBundle` `args`/`BankName` 바인딩 누락 경고 추가.
- `CustomNoteSkin` / `CustomBga` / `AttendancePopup` / `OfflineBypass`: `CustomNotes/` 삭제 시 기존 스프라이트 비우기, `CustomBga` `VideoSource.Url` 검증 후 자켓 숨김, `AttendancePopup` `_getState == null` 시 `null` 반환, `OfflineBypass` Travel 랭킹 업로드 차단 2개 `[CriticalPatch]` 지정(총 22개).

### 성능·병목
- `Overlay`: `Item.Go` 캐시 및 단조 증가 `SiblingOrder` 도입으로 판정바 틱 추가/만료마다 발생하던 50~80+회 `SetAsLastSibling()`·`get_gameObject` 폭풍 제거, 파괴된 씬 폰트 30프레임 주기 재해석.
- `PlayAssist`: 기본 설정(`IsMaxScoreCustom == false && OnReverseScoreUpdate == null`)에서 `ScoreProcessor.UpdateScore` 대리자 교체 조기 반환, `_autoJudgeApplied` 플래그로 매 프레임 `IsAutoJudge` IL2CPP getter 제거.
- `NoteEffects` / `RandomNoteSkin` / `Core`: `SetNotePatches(needHead, needLength)` 분리로 Hidden/Fade 전용 플레이에서 `set_NoteLength` 훅 미부착, `RandomNoteSkin` 매 스폰 `ui.Pointer` 호출 제거, `Core.OnLateUpdate` `Time.time` 조건부 호출.

### 문서
- [REVIEW_2026-12-01.md](docs/03-development/REVIEW_2026-12-01.md) 2차 장 추가, `DATA_FLOW.md`·`PLAY_ASSIST.md`·`PLAY_OVERLAY.md`·`NOTE_EFFECTS_AND_SKINS.md`·`OFFLINE_AND_UNLOCK.md`·`CONFIG_REFERENCE.md`·`HANDOVER_NOTES.md`·`CODE_STRUCTURE.md`·`CURRENT_STATUS.md`·`docs/README.md`·`AGENTS.md` 최신화.

## [2.4.4] - 2026-12-01

### 버그 수정·안정성
- `LambdaTranslator`: `SafeReadableBytes`가 `VirtualQuery` 실패/예외 시 `maxBytes` 대신 `0`을 반환하고 명시적 읽기 가능 페이지 플래그(`PAGE_READONLY` 등)만 허용하도록 수정(미매핑 포인터 `AccessViolationException` 크래시 차단). `this`-only 람다 `TranslateClosureCallback`에 `Il2CppObjectBase.TryCast<TOwner>()` 폴백 추가, `ownerType != outerType`일 때 `ChooseByNativeBody`/`RecordTranslation` 소유자 형식 불일치 교정, `_Foo_k__BackingField` 오프셋 언맹글링 지원, `Unescape` `\\"` 이스케이프 버그 수정, 코루틴 접두사 길이 가드 추가.
- `IcfScanner`: `TryLoadCache`를 독립 `try/catch`로 분리해 캐시 파일 읽기 실패 시 전체 런타임 ICF 스캔이 비활성화되지 않고 즉시 재스캔으로 폴백하도록 수정.
- `UpdateGuard`: `OnUnityLog` 상한 초과(`_suppressed > 0`) 후 예외 폭풍에서 불필요한 문자열 할당 조기 반환, `ReportBuild` `.acf` `"buildid"` 누락 시 `binaryMatch` 폴백 및 `GameAssembly.dll` 헤더 1회 읽기로 통합.

### 업데이트 내성·성능·도구
- `PatchResilience` / `PatchSignatureCheck`: `AccessTools.Method(type, name, null)`이 0-인자 오버로드 존재 시 `AmbiguousMatchException`을 삼켜 다른 오버로드 패치를 깨뜨리던 문제 수정(`SameNameMethods` 선조회로 일원화). `SameNameMethods`·`ResolveMethod`·`FindPropertyCore`·`CreatePropertyCloner`가 `BaseType` 체인을 순회하도록 확장, `CreateAction<TArg>` 형식 변환으로 리플렉션 폴백 제거, `IsTrivialNativeStub` 읽기 안전 가드 및 MSVC x64 상수 스텁 패턴 확장(`31 C0 C3`, `48 31 C0 C3`, `F3 C3`, `0F 57 C0 C3` 등).
- `PatchPreflight`: 외부 도우미 클래스의 정적 생성자(`.cctor`)도 사전 JIT·토큰 검사 그래프에 포함.
- `X64Decoder` / `NativeLambdaScan`: `0x98`/`0x99`/`0xC9`/`41 90` 레지스터 쓰기 반영, `cmov`/`movzx`/`movsx` 등 `Reg`-전용 쓰기 명령의 소스 `Rm` 보존, `cmpxchg` `RAX` 쓰기 추가, VEX `0x71..0x73` imm8 길이·`C4` `REX.X` 및 XMM/YMM 명령 GPR 비오염 교정, 단일 `0xCC` 패딩 경계 정지.
- `tools/sigcheck` / `tools/bodycheck` / `tools/release.ps1`: `sigcheck.csproj` `<GameDir>` 메타데이터 주입, 속성 기반 대상 탐색 실패의 `unresolved` 오분류 수정 및 `FallbackResolved` 추적, `bodycheck` 클래스 상속 오염 판정 범위 한정, `release.ps1` 오프라인 드라이런 `git ls-remote` 예외 방어.

### 테스트·문서
- xUnit 테스트 115건 → **120건** (`X64DecoderTests` +3, `NativeLambdaScanTests` +2, `PatchSignatureCheckTests` 보강).
- [REVIEW_2026-12-01.md](docs/03-development/REVIEW_2026-12-01.md) 추가, `IL2CPP_PITFALLS.md`·`BUILD_AND_DEPLOY.md`·`HANDOVER_NOTES.md`·`CODE_STRUCTURE.md`·`CURRENT_STATUS.md`·`docs/README.md`·`AGENTS.md` 최신화.

## [2.4.3] - 2026-11-30

### 버그 수정·성능
- `Core`: `Overlay.Begin()` 이후 `KeyViewer.Draw()`를 `JudgmentBar.Draw(now)`보다 먼저 그려 판정바 틱 추가/만료가 키뷰어 35개 `Image` 풀 인덱스와 캐시를 흔들지 않도록 수정.
- `Core`: `SixtarGlobal.GotoPlayScene` Prefix에서 `CustomMarathon.OnPlayStarting` 직전에 `ModConfig.ReloadIfChanged()`를 호출해 `config.txt`의 `CustomMarathon=1` 수정이 다음 곡부터 즉시 반영되도록 수정.
- `CustomNoteSkin`: `EnsureLoaded(forceReload: true)` 시 이전 `Sprite`/`Texture2D`를 파괴하고 `Sprites`를 비워 삭제된 PNG 잔존·GPU 텍스처 누수 차단, `ComputeFolderStamp`를 `HwaStamp.FoldFiles`로 교체해 파일명 포함 감지, `Initialize()`에서 부팅 스탬프를 스냅샷해 부팅~첫 플레이 사이 수정도 `PrepareForPlay()`에서 감지.
- `CustomMarathon`: 결과 화면 자동 전환(`GotoMusicSelect()`) 실패 시 1회 경고 후 자동 전환을 멈춰 프레임당 재시도/로그 폭주 차단(수동 Enter/Esc 전환은 유지).
- `PauseWatch`: `CommonPauseProcessor? _processorObj` 관리 참조를 함께 보관(`Reset()` 시 해제)해 Boehm GC 조기 회수 방지, 진단 로그(`[Pause]`)를 `ModConfig.DebugLog` 뒤로 게이트.
- `NoteEffects`: `SetNotePatches(false)`의 `Unpatch` 실패 시에도 `finally`에서 `_notePatchesActive = false` 보장.
- `MediaOverrideManager`: 비동기 자켓 디코드 태스크 fault 시 `decode.Exception`을 관측해 파이널라이저 미관측 예외 차단.
- `JudgmentBar`: `Overlay.MakeSprite(tex)` 예외 시 생성한 `Texture2D` 파괴로 GPU 텍스처 누수 차단.
- `SxtgBmsConverter`: `Lcm` 오버플로(`> 1_000_000`) 시 이전 값 `a` 대신 `MaxResolution`(`3072`)을 반환하도록 수정.

### 업데이트 내성·도구·정리
- `UpdateGuard`: `GameAssembly.dll` 크기(`64_716_288`)와 함께 PE `TimeDateStamp`(`26455233`=`6AEC46B0`, `26945073`=`6B080821`)를 대조해 동일 크기 빌드 구별.
- 오타 허용 `ResolveMethod` 5곳(`RhythmGameUtils.GetSelectableCategoty`, `StartrailPatternRenderer.GetNoteObejct`, `UnitySessionLegacyConnector.ReqeustSessionPlayingCount`, `UnitySessionProcessor.InitailizeViewItem`, `AchievementModule.UnlockReqeustAchievement`)에 `paramTypes` 명시.
- `PatchPreflight`: 패치 메서드에서 호출된 외부 도우미 클래스의 코루틴(`IEnumerator`) 상태 머신 `MoveNext()`도 큐에 넣어 사전 JIT·토큰 검사.
- `tools/release.ps1`: `AGENTS.md` Steam Build ID 정규식을 `Release 1 (1028)` 형식까지 매칭되도록 수정.
- `HOOK_TABLE.md`: `PauseWatch.cs` 5개 훅 추가(정적 123 + 동적 2 = 총 125개) 및 `OnTickEvent`(`Prefix/Finalizer`)·`Resume(float, SoundChannel)` 표기 수정(`icf_check.py` 125/125 전수 검사).
- 정리: 미사용 `PatchResilience.IsApplied` 및 `FindClosureMethod` 오버로드 3개, `MediaOverrideManager.cs`·`CustomTrackManager.cs` 미사용 `using` 제거, `.gitignore` 보강, `SxtgBmsConverter` `Lcm` 오버플로 단위 테스트 추가.

## [2.4.2] - 2026-11-28

### 버그 수정
- 일시정지 메뉴가 열려 있는 동안 판정바·키뷰어를 숨김(`Features/PauseWatch.cs`). Esc 입력 경로(`CommonPauseProcessor.<SetInput>b__27_0`)는 `Pause()` 본문을 인라인으로 품어 `Pause` 훅을 거치지 않으므로, `CommonPauseProcessor.Initialize`에서 처리기 포인터를 기억하고 매 프레임 `_pauseTime`(≥0 = 일시정지)을 `Marshal`로 직접 읽음.
- 커스텀 곡 재생(일시정지 포함) 중 게임을 닫으면 크래시하던 문제: `OnDeinitializeMelon`에서 FMOD `Sound.release`를 부르던 `StopAll`을 FMOD 호출 없는 `ForgetAll`로 교체(종료 중 FMOD가 이미 정리돼 coreclr 접근 위반).

### 안정성·내성
- `PngDecoder`: `ZLibStream` 압축 해제 시 `InvalidDataException`뿐만 아니라 스트림 손상/I/O 중단으로 발생할 수 있는 `IOException`까지 포괄적으로 필터링하여 안전하게 `false` 반환 및 Unity `LoadImage` 폴백 보장.

### 진단
- `[Pause]` 로그: 일시정지 메뉴 열림(`PausePopup.Open`, 세 경로 공통), `Pause()`/`Pause(bool)` 호출, 재생 중 플레이어의 창 포커스 변화(곡 시작 전 여부). 게임은 곡 시작 전 포커스를 잃으면 시작하자마자 일시정지함(`StartrailPatternPlayer.OnApplicationFocus` → `StartAndPause`).

### 검증
- 게임 빌드 `26945073`에서 Esc 일시정지 메뉴 오버레이 숨김·커스텀 곡 재생 중 종료 무크래시 실기 확인. 패치 123개 적용, `tools/sigcheck` 통과 119·오류 0, xUnit 114건, `tools/bodycheck` 통과.

## [2.4.1] - 2026-11-27

### 내성·안정성
- `BmsParser`: `BuildTimeMapper`의 0/극소 BPM 이벤트(0 나누기 및 `Infinity`/`NaN` 발생 가능성) 원천 방어(`Math.Max(0.1f, curBpm)` 적용). 비정상 마디 번호나 희소 마디 차트 파싱 시 `measureStartPos` 배열 인덱스 초과 예외를 방어하도록 `Math.Clamp` 안전 가드 추가.
- `CustomMarathon`: 결과 화면 자동 진행(`SixtarGlobal.GotoMusicSelect()`) 실패 시 예외 가드(`try-catch`) 추가 및 상태 플래그(`_autoAdvanced = false`) 복구(연쇄 진행 차단 고착 방지).

### 테스트·문서
- 단위 테스트 111건 → **113건** 통과(`BmsParserTests.Parse_ZeroOrNearZeroBpm_DoesNotProduceInfiniteOrCrash`, `BmsParserTests.Parse_InvalidOrSparseMeasureIndex_DoesNotThrowIndexOutOfRange` 추가).
- `CURRENT_STATUS.md` 및 `AGENTS.md` 현행화.

### 검증
- Release/Debug 빌드 경고/오류 0, xUnit 113건, `tools/bodycheck` 통과, `tools/sigcheck` 통과 114·오류 0·경고 0·대체 해석 0.

## [2.4.0] - 2026-11-27

### 성능·병목
- `JudgmentBar`: 매 프레임 `HitHistory.RemoveRange(0, expired)`로 발생하던 `Array.Copy` 메모리 이동 병목 제거. 활성 틱 인덱스를 전진시키고 만료 항목이 16개 이상 누적되었을 때만 일괄 정리하도록 최적화.
- `TextDecoder`: 자주 쓰이는 CJK 코드페이지(Shift-JIS 932, CP949 949, GBK 936, Big5 950)에 대한 `Encoding` 인스턴스를 동시성 캐시에 보관하여 반복 팩토리 조회 및 예외 생성 오버헤드 제거.
- `SxtgBmsConverter`: 비정상적인 분모 누적으로 인한 과대 해상도(resolution) 폭증을 방지하도록 최대 마디 해상도 상한(`MaxResolution = 3072`) 적용(마디당 거대 `char[]` 할당 방어).

### 기능·업데이트 내성
- `CustomNoteSkin`: `CustomNotes/` 폴더 실시간 지문 감지 및 자동 핫리로드 지원. 부팅 시 폴더가 비어 있었거나 게임 실행 중 노트를 추가/수정한 경우에도 다음 플레이 준비 시 자동 반영.
- `PatchSignatureCheck`: `___fieldName` 필드 주입 인자 대조 시 언더스코어 접두사뿐 아니라 대소문자 무시(case-insensitive) 폴백을 추가하여 게임 업데이트 시 프로퍼티/필드 명명 규칙 차이에 대한 내성 극대화.

### 테스트·문서
- 단위 테스트 109건 → **111건** 통과(`SxtgBmsConverterTests.Convert_LimitsMaxResolution`, `TextDecoderTests.Decode_CachedEncoding_ConsistentOnMultipleCalls` 추가).
- [`REVIEW_2026-11-27.md`](docs/03-development/REVIEW_2026-11-27.md) 추가, `CURRENT_STATUS.md`·`HANDOVER_NOTES.md`·`AGENTS.md`·`docs/README.md` 현행화.

### 검증
- Release/Debug 빌드 경고/오류 0, xUnit 111건, `tools/bodycheck` 통과, `tools/sigcheck` 통과 114·오류 0·경고 0·대체 해석 0.

## [2.3.9] - 2026-11-26

### 성능·병목
- `TrackInfoParser.NormalizeMetadataText`: 아포스트로피류·전각 공백·탭·다중 공백이 없는 일반 제목·아티스트 문자열에 대해 5개 정규식을 건너뛰는 Fast-Path 추가(수백 곡 대량 스캔 시 정규식 5회 및 불필요한 문자열 복사·GC 부하 제거).
- `CustomAudioManager.StopAll`: 채널 정지 순회 시 `new List<...>` 힙 할당을 제거하고 내부 사전 순회 해제 루프로 최적화.

### 업데이트 내성·안정성
- `Core.OnSceneWasLoaded`: `sceneName` null 방어 처리(`sceneName ?? ""`). 특수 씬 전환이나 언로드 시 NRE로 후속 정리/마라톤/UpdateGuard 호출이 중단되는 문제 방어.
- `PatchSignatureCheck`: 필드 주입 `___fieldName` 확인 시 대상 클래스의 언더스코어 접두사 변형(`_foo` ↔ `foo`) 자동 감지 지원으로 Il2CppInterop 필드/속성 매핑 내성 강화.
- `BmsParser`: 마지막 노트 시각 계산 시 `float.IsFinite` 검사 추가(비정상 배율/마디로 인한 `NaN`/`Infinity` 오염 방지).

### 테스트·문서
- 단위 테스트 109건 유지 및 정규화 Fast-Path/언더스코어 필드 주입 케이스 보강.
- [`REVIEW_2026-11-26.md`](docs/03-development/REVIEW_2026-11-26.md) 2차 감사 항목 갱신, `CURRENT_STATUS.md`·`HANDOVER_NOTES.md`·`AGENTS.md` 현행화.

### 검증
- Release/Debug 빌드 경고/오류 0, xUnit 109건, `tools/bodycheck` 통과, `tools/sigcheck` 통과 114·오류 0·경고 0·대체 해석 0.

## [2.3.8] - 2026-11-26

### 수정
- hwa 폴더 지문: 곡 폴더 자체의 수정 시각을 빼고 계산을 `HwaStamp` 하나로 통일. Windows가 하위 폴더 시각을 부모 색인에 늦게 반영해 스캔과 CUSTOM 탭 진입 확인이 다른 지문을 낼 수 있었고, 그러면 불필요한 재스캔과 증분 재사용 실패(BMS 재해석)가 났음. 변경 확인 중 예외는 모두 잡음.
- 큰 `MaxScore`(예: 1e10)에서 점수가 int 범위를 넘어 음수로 나오던 문제: 상한 10억, 0 이하·비정상 값은 1,000,000, 고치면 경고(`ScoreMath`).

### 테스트·문서
- 단위 테스트 95건 → **109건**(`HwaStampTests` 5, `ScoreMathTests` 9).
- [`REVIEW_2026-11-26.md`](docs/03-development/REVIEW_2026-11-26.md) 추가, `AGENTS.md`·`CURRENT_STATUS.md`·`HANDOVER_NOTES.md`·`CODE_STRUCTURE.md`·`docs/README.md` 현행화.

### 검증
- Release/Debug 빌드 경고/오류 0, xUnit 109건, `tools/bodycheck` 통과, `tools/sigcheck` 통과 114·오류 0·경고 0·대체 해석 0, `tools/lambdascan` `ALL PASS`. 게임 실기는 미실행.

## [2.3.7] - 2026-11-25

### 업데이트 내성
- CUSTOM 곡을 만들 기증 곡을 `"Starting Point"`(TrackData) → 첫 TrackData → 첫 곡 순으로 고름. 전에는 이름이 안 맞으면 목록 첫 곡을 그대로 써서, 업데이트로 그 곡이 다른 `ITrack` 구현이면 곡 속성을 복사하지 못한 커스텀 곡이 조용히 만들어졌음. 대체 시 경고 한 번.

### 성능
- `JudgmentBar`: 원시 텍스처 업로드를 못 쓰는 환경에서 모양 스프라이트 버퍼(모양 4개 × w×h×4바이트)를 매 프레임 다시 만들던 것 제거(사각형으로 그림).
- 플레이 흐름 자켓(로딩·일시정지·결과·배경): 곡 선택 화면에서 시작한 비동기 해독이 진행 중이면 동기 해독을 또 하지 않고 그 결과를 기다림(같은 PNG 이중 해독, 1080p 50~100ms 제거).
- `RandomNoteSkin`: 풀 노트에 지난번 입힌 스킨을 기억해 배치 속성(`type`·`preserveAspect`)이 같으면 건너뜀(스폰당 Image setter 5 → 3).

### 문서
- [`REVIEW_2026-11-25.md`](docs/03-development/REVIEW_2026-11-25.md) 6장 추가, `CURRENT_STATUS.md`·`HANDOVER_NOTES.md`·`CODE_STRUCTURE.md`·`docs/README.md`·`AGENTS.md` 현행화.

### 검증
- Release/Debug 빌드 경고/오류 0, xUnit 95건, `tools/bodycheck` 통과, `tools/sigcheck` 통과 114·오류 0·경고 0·대체 해석 0, `tools/lambdascan` `ALL PASS`. 게임 실기는 미실행.

## [2.3.6] - 2026-11-25

### 업데이트 내성
- 게임 업데이트로 커스텀 곡 플레이 경로의 필수 패치(`GetTracks`·`GotoPlayScene`·번들 콜백·`MikazukiConverter.Parse`·기록 저장 차단) 중 하나라도 빠지면 CUSTOM 탭을 만들지 않음. 전에는 탭이 그대로 생겨 곡을 고르면 로딩 화면에서 멈춰 강제 종료해야 했음. 공식 곡은 그대로 플레이 가능, 빠진 패치 이름은 부팅 로그 패치 요약 바로 아래에 표시(`PatchResilience.IsApplied`/`MissingOf`, `Core.CustomPlayReady`).

### 성능
- `NoteEffects`(속도 카오스·히든·페이드를 켠 플레이의 노트 위치 훅): 노트·프레임마다 만들던 `_tickData` 인터롭 래퍼(GC 핸들 할당)를 없애고 필드 오프셋으로 포인터만 읽음, `Pointer`(네이티브 호출)를 호출당 최대 4번 → 1번.
- `RandomNoteSkin`: 노트 스폰마다 렌더러·노트 `Pointer`를 한 번씩만 읽음.
- `CustomAudioManager.ApplyVolumes`: 장면 페이드 중 매 프레임 불리는데 커스텀 스트림이 없으면 보정 볼륨 getter(IL2CPP 호출)도 부르지 않음.

### 문서·테스트
- 단위 테스트 94건 → **95건**(`SourceHygieneTests.CustomPlayGatePatchesAreCritical`: CUSTOM 탭 게이트의 패치가 모두 `[CriticalPatch]`인지 고정).
- [`REVIEW_2026-11-25.md`](docs/03-development/REVIEW_2026-11-25.md) 추가, `AGENTS.md`·`CURRENT_STATUS.md`·`HANDOVER_NOTES.md`·`CODE_STRUCTURE.md`·`ARCHITECTURE.md`·`docs/README.md` 현행화.

### 검증
- Release/Debug 빌드 경고/오류 0, xUnit 95건, `tools/bodycheck` 통과, `tools/sigcheck` 통과 114·오류 0·경고 0·대체 해석 0, `tools/lambdascan` `ALL PASS`. 게임 실기는 미실행(다음 실기 때 확인).

## [2.3.5] - 2026-11-24

### 업데이트 내성
- `CustomAudioManager`: `PlayLocal`/`ApplyVolumes`의 `module.CurrectionVolume` 직접 참조를 `PatchResilience.CreateValueGetter<float>(..., "CurrectionVolume", "CorrectionVolume")`로 통일(게임 업데이트로 오타가 수정돼도 커스텀 오디오가 깨지지 않음).
- `UpdateGuard`: `VerifiedBuilds` 목록에 있는 빌드에서 메타데이터·UnityPlayer·로더가 바뀐 경우, 실기 플레이 통과 전까지 `BuildState.txt`를 덮어쓰지 않음(2번째 부팅부터 실기 확인 없이 "검증된 빌드"로 통과하던 문제 수정). 대체 해석(`fallbackResolved > 0`) 시에도 실기 확인 기록 차단.
- `PatchPreflight`: 닫힌 제네릭 메서드를 오픈 정의로 바꾸지 않고 실제 타입 인자로 사전 JIT(`PrepareMethod`) 실행.
- `PatchSignatureCheck`: `ref object`로 값 형식 받기 차단, `bool`↔`byte`·`char`↔`short` 동일 크기 정수 오판 제거, `___field` 주입 필드 존재·형식 검사 추가. `NoteEffects` 동적 패치 부착 시에도 `PatchSignatureCheck` 실행.
- `IcfScanner`: 스캔 루프에서 발견되지 않은 주소(닫힌 제네릭 클래스 등)를 `0`(안전) 대신 `-1`(미발견 경고)로 기록, 빈 지문 시 캐시 생략.
- `X64Decoder` / `LambdaTranslator`: `vzeroupper`/`vzeroall` ModRM 없음 처리, SIB 인덱스 레지스터 존재 시 `BaseReg = -1`, `0x3C`(`cmp al, imm8`) RAX 쓰기 오판 제거, `ScanNative`에 Windows `VirtualQuery` 페이지 경계 제한 추가(섹션 끝 AV 크래시 방지).
- `PatchResilience.LogResolveWarning`: 오프라인 `tools/sigcheck`에서 MelonLoader 런타임 부재로 대체 해석 경고가 예외로 묻히지 않도록 방어.

### 성능
- `PngDecoder`: 가장 흔한 RGBA(`colorType == 6`) 출력을 픽셀당 `Buffer.BlockCopy`(1080p당 약 207만 회)에서 행 단위 1회(1,080회)로 최적화, `filter == 0` 스킵 및 `switch (filter)`/`switch (colorType)` 루프 외부화.
- `CustomTrackManager.ScanHwaFolder`: 단일 디렉터리 순회에서 `_lastHwaStamp`를 함께 계산(부팅 2회·갱신 3회 → 1회 열거).
- `MediaOverrideManager.LoadAsync`: 작업 스레드가 읽은 비-PNG(JPG 등) 바이트를 메인 스레드 `ImageConversion.LoadImage`로 재사용해 이중 파일 읽기 제거.
- `RandomNoteSkin.ImagesOf` Unity `op_Equality` 및 LINQ `.ToArray()` 제거, `CustomJackets` `track.TrackID` 중복 조회·무자켓 코루틴 제거, `NoteEffects.ApplyLaneCover` 딕셔너리 중복 조회 제거, `KeyViewer._actions` 필드 제거.

### 수정
- `Overlay.HideAll()`: 파괴된 캔버스(`_root == null`) 가드 추가(씬 전환 시 `OnSceneWasLoaded` 후속 정리 중단 방지), `Overlay.Label()` 풀 재사용 시 `Outline.effectColor` 알파 갱신 누락 수정.
- `Core.OnLateUpdate()`: `CustomMarathon.Update(now)`를 `Overlay.Begin()` 이전으로 분리(오버레이 생성 실패 시에도 Esc 중단·자동 진행 동작, 프레임 중간 `HideAll` 꼬임 방지).
- `CustomBga`: 세대 카운터(`_playSeq`)로 일시정지/재개 뒤 이전 지연 재생 코루틴(`PlayAfter`)의 강제 재생 차단.
- `MediaOverrideManager`: 비동기/동기 자켓 로드 경쟁 시 중복 GPU 텍스처 누수 방지 및 `MakeSprite` 예외 시 `Texture2D` 파괴.
- `PngDecoder`: 손상된 zlib(`IDAT`)에서 `InvalidDataException` 대신 `false` 반환(`Try*` 계약 준수), `IHDR` compression/filter 0 검증.
- `BmsParser` / `SxtgBmsConverter` / `TrackInfoParser`: `#TITLE`/`#ARTIST` 공백 구분자 확인, `Infinity` 차단, 게임 네이티브 BMS 채널(`19`, `51`~`59`, 일반 WAV 키) `MaxTime` 반영, `IsSxtgFormat`에 OPEN `'04'` 추가, `BGA作者`/`Jacket` 크레딧 필터링 및 0 이하 난이도 제외.
- `RandomNoteSkin.EnsureCatalog` null 재시도 차단 수정, `PlayAssist.OnTickEvent` `Finalizer` 전환, `CustomAudioManager.StopAll` 예외 격리, `AtomicFile` 실패 시 `.tmp` 정리.
- `tools/release.ps1`·`tools/version_diff/check_update.ps1`: PowerShell 5.1 stderr 안전 처리, `tools/sigcheck` `Directory.Build.props.user` 연동 및 `SameNameMethods` 중복 제거.

### 문서·테스트
- 단위 테스트 77건 → **94건**(`SourceHygieneTests` IL2CPP/MelonLoader 금지 패턴 6종 + `HarmonyDontPatchAll`, `PngDecoder`·`BmsParser`·`SxtgBmsConverter`·`PatchSignatureCheck`·`X64Decoder`·`TrackInfoParser` 회귀 테스트 추가).
- 전체 문서 감사 및 현행화(`HANDOVER_NOTES.md` `[CriticalPatch]` 클래스명 오류 정정, `CODE_STRUCTURE.md` 줄 수·테스트 건수 일치, `BMS_CONVERSION.md`·`CUSTOM_TRACKS.md`·`ARCHITECTURE.md`·`PLAY_OVERLAY.md`·`MEDIA_SYSTEM.md`·`BUILD_AND_DEPLOY.md`·`README.md`).

### 검증
- Release/Debug 빌드 경고/오류 0, xUnit 94건, `tools/bodycheck`(`--self-test` 포함) 통과, `tools/sigcheck` 통과 114·오류 0·경고 0·대체 해석 0, `tools/lambdascan` `ALL PASS`. 게임 실기는 미실행.

## [2.3.4] - 2026-11-24

### 성능
- `hwa\` 변경 감지 재스캔이 바뀐 곡 폴더만 다시 읽음: 폴더별 지문(파일 이름·크기·수정 시각)이 지난 스캔과 같으면 곡 정보·BMS를 다시 해석하지 않고 앨범을 재사용. 전에는 곡 하나만 추가해도 CUSTOM 탭 진입 순간 메인 스레드에서 모든 곡을 다시 해석했음.
- 자켓 캐시 조회의 Unity `!= null`(IL2CPP `op_Equality`) 제거(곡 목록 스크롤 중 커스텀 곡 행마다 2회).

### 수정
- 커스텀 곡 자켓 그림을 바꿔도(같은 파일명 포함) 게임을 다시 켜야 반영되던 한계: 자켓 캐시 키에 파일 크기·수정 시각(`CustomAlbumInfo.JacketStamp`)을 넣어 CUSTOM 탭 재진입(재스캔) 뒤 새로 읽음.
- 곡 폴더를 읽지 못하면 조용히 건너뛰던 것을 `[CustomTrackManager] 폴더 읽기 실패` 경고로.
- `tools/release.ps1`: 출력을 `2>&1`/파이프로 받으면 `git push`의 정상 stderr를 오류로 보고 "태그 푸시 실패"로 로컬 태그를 지우던 문제(Windows PowerShell 5.1). 종료 코드로만 판정. 모드 DLL은 바뀌지 않음.

### 검증
- Release/Debug 빌드 경고/오류 0, xUnit 77건, `tools/bodycheck` 통과, `tools/sigcheck` 통과 114·오류 0·대체 해석 0, `tools/lambdascan` `ALL PASS`. 게임 실기는 미실행.

## [2.3.3] - 2026-11-23

### 업데이트 내성
- 게임 파일 지문에 `loaderVersion`(MelonLoader·Il2CppInterop 어셈블리 버전) 추가. 로더가 바뀌면 인터롭 어셈블리가 다시 만들어져 게임 파일이 그대로여도 동작이 달라질 수 있으므로, "이 PC 실기 확인" 기록을 이어받지 않고 위험 변경으로 경고. 옛 기록에 없는 이 키는 비교하지 않아(선택 키) 업데이트만으로 기존 확인 기록이 사라지지 않음.
- CUSTOM 카테고리 판정을 `GetTracks`와 같은 대소문자 무시 비교로 통일(`GotoPlayScene`·`CategorySelectController.LoadData`·`GetSelectableCategoty`). 업데이트로 카테고리 문자열 대소문자가 달라져도 커스텀 곡이 공식 곡으로 처리되거나 탭이 두 번 생기지 않음.

### 성능
- `CustomNoteSkin.Apply`: 풀 노트마다 Unity `==`/`!=`(IL2CPP `op_Equality`) 3회 → 관리 null 비교.

### 추가
- `tools/bodycheck`: 게임 DLL 없이 모드 본체를 net6.0으로 컴파일해 .NET 7+ 전용 API·모드 내부 이름 오타·문법 오류를 잡는 검사(Roslyn, 공개 NuGet의 MelonLoader/HarmonyX/Il2CppInterop 참조). 게임 인터롭이 없어 나는 오류와 그 연쇄 오류는 거름. CI에서 단위 테스트 다음에 실행하고 `--self-test`로 검사기 자체도 확인. 모드 DLL은 바뀌지 않음.
- `tools/release.ps1`: csproj 버전 기준으로 빌드·테스트·시그니처 대조 후 zip을 만들고, `-Publish`면 태그 `v<버전>`과 GitHub 릴리즈(zip 업로드, CHANGELOG 항목을 노트로)를 만듦.
- 단위 테스트 74건 → 77건(선택 키 무시·로더 버전 변경 위험 판정·필수 키 유지).

### 검증
- Release/Debug 빌드 경고/오류 0, xUnit 77건 통과, `tools/sigcheck` 통과 114·오류 0·경고 0·대체 해석 0, `tools/lambdascan` `ALL PASS`. 게임 실기는 미실행.

## [2.3.2] - 2026-11-23

### 업데이트 내성
- 인자 형식을 지정한 `[HarmonyPatch]` 대상이 업데이트로 인자가 늘거나 형식이 바뀌어 없어지면, 같은 이름 메서드가 하나뿐이고 패치 인자와 맞을 때만 골라 직접 붙임(`PatchSignatureCheck.PickChangedSignature`). 전에는 필수 패치(`GetTracks`·`GotoPlayScene`·`Parse`·`Play`)도 그대로 빠졌음.
- 대체 해석(오버로드 고름·바뀐 시그니처 고름·이름/개수 대체)이 하나라도 있으면 `업데이트 점검 결과`가 "정상" 대신 실기 확인을 요청.
- `tools/sigcheck`도 같은 해석을 재현(`시그니처변경` 줄, `바뀐 시그니처로 고름 N`).

### 성능
- 오버레이: Unity 객체 `== null`(IL2CPP `op_Equality`)을 그리기 호출마다 하던 것을 관리 플래그로, 캔버스 생존·화면 크기·배율 조회를 30프레임마다로(키뷰어를 켜면 프레임당 약 50회 → 0회).
- 판정바 라벨 문자열을 판정마다가 아니라 그릴 때 한 번, 모양 캐시 null 비교를 관리 비교로.
- 노트 스폰(`CustomNoteSkin`/`RandomNoteSkin`)·`NoteEffects.OnFrame`·곡 목록 행 자켓 훅의 Unity null 비교 제거, 공식 곡 행은 `thumbnail` 필드를 읽지 않음.

### 추가
- 단위 테스트 71건 → 74건(`PickChangedSignature`·`SameNameMethods`).
- `docs/03-development/REVIEW_2026-11-23.md`.

### 검증
- Release/Debug 빌드 경고/오류 0, xUnit 74건 통과, `tools/sigcheck` 통과 114·오류 0·경고 0·대체 해석 0. 게임 실기는 미실행.

## [2.3.1] - 2026-11-22

### 변경
- 이유 없이 예외를 삼키던 빈 `catch { }` 12곳을 로그·예외 필터·이유 주석으로 정리 (마라톤 Esc 입력 오류는 한 번만 경고).
- `PngDecoder`에 픽셀 상한(`MaxPixels`, 4천만 픽셀) 추가: 아주 큰 PNG는 해독하지 않고 Unity `LoadImage`로 넘김(작업 스레드 메모리 부족 방지).

### 추가
- 단위 테스트 57건 → 71건: `PngDecoder`, `AtomicFile`, 소스 규칙(`SourceHygieneTests`: 빈 `catch` 금지, `csproj`/`MelonInfo` 버전 일치).
- `docs/03-development/REVIEW_2026-11-22.md`.

### 검증
- Release 빌드 경고/오류 0, xUnit 71건 통과. 게임 실기는 미실행.
- 게임 빌드 `26455233` (ver 1.1.007) 기준.

## [2.3.0] - 2026-11-18

- `Core.cs`를 `Features/CustomBga.cs`·`CustomJackets.cs`·`Unlock.cs`로 분리, `hwa\` 변경 감지 재스캔.
- `csproj` `<GameDir>`(환경변수 `SIXTAR_GAME_DIR`)와 빌드 후 `Mods\` 자동 복사, xUnit 테스트와 GitHub Actions CI.
- `AGENTS.md` 슬림화, `BmsParser` 변속·변박 지원, 자켓 디코딩 상한 1024.
- 이후 2026-11-19~20: 패치 시그니처 대조(`PatchSignatureCheck`), 오버로드 자동 선택, `AtomicFile`, 업데이트 지문 통합.
