[한국어](CODE_STRUCTURE.md) · [English](../../docs-en/03-development/CODE_STRUCTURE.md) · [日本語](../../docs-ja/03-development/CODE_STRUCTURE.md) · [简体中文](../../docs-zh-CN/03-development/CODE_STRUCTURE.md)

# 코드 구조

`mod/` 72개 파일, 18,083줄 (2027-01-02 v2.19.3 갱신). 순수 모듈 단위 테스트는 `tests/SixtarGateMod.Tests/`(36개 테스트 파일, 854건; 테스트 스텁 `TestStubs.cs` 포함 `.cs` 37개)에 있습니다. 모듈 관계는 [ARCHITECTURE.md](../00-overview/ARCHITECTURE.md), 훅 목록은 [HOOK_TABLE.md](../02-systems/HOOK_TABLE.md).

| 파일 | 줄 | 역할 |
| --- | ---: | --- |
| `Managers/PatchResilience.cs` | 535 | 업데이트 내성: 패치 적용 조율(`ApplyAllPatches`), `IsDefined`·사전 JIT/시그니처/ICF 검사, 대상 해석·수동 패치 |
| `Core.cs` | 522 | 진입점. `DebugLog`(`[InterpolatedStringHandler]`), 부팅·씬 로드·`OnLateUpdate` 모듈별 격리, CUSTOM 카테고리/곡 목록 패치 |
| `Loaders/GameBmsNormalizer.cs` | 515 | 게임 `BMSConverter`가 거부하거나 잘못 읽는 차트를 노트 시각 그대로 다시 씀(모르는 채널·마디 길이·중복 줄·변속 순서·`#BPM` 줄, v2.11.47; 빈칸·들여쓰기·먼 변속의 32비트 넘침, v2.11.51). 걸리는 것이 없으면 원본 그대로 |
| `Loaders/SxtgBmsConverter.cs` | 512 | sxtg2 → 게임 BMS (`TryParseDataSpan` 빈 줄 제거, `#BPM0xx`·채널 `03` 3자리 정규화, 시간순 02/03·04/05 짝 검증 + XOR 토글, `MaxResolution = 3072`) |
| `Managers/LambdaTranslator.CacheAndReflection.cs` | 482 | 람다 번역가: 코루틴 상태머신 번역·캐시 바인딩/RVA 대조·리플렉션 인덱싱·JSON 사전 입출력 |
| `Managers/MediaOverrideManager.cs` | 478 | 자켓 비동기/캐시(`TryGetCachedSprite`, I/O 실패 시 동기 재읽기 생략, `LoadRawTextureData` `w*h*4`, 임시 `Texture2D` `finally` 파괴), BGA URL |
| `Managers/ModConfig.cs` | 468 | 설정 파일 I/O(`FileShare.ReadWrite`, `AtomicFile`, `TextDecoder.InfoFallback`, `(LastWriteTimeUtc, Length)` 비교, `MaxScore` `double`). 순수 파싱/마이그레이션은 `ModConfigParser`에 위임 |
| `Managers/UpdateGuard.cs` | 457 | Steam 빌드 확인(크기+PE `TimeDateStamp`, 매니페스트를 못 읽으면 바이너리로 판별), `HasRequiredBinaryKeys` 신뢰 지문 비교, `Il2CppDataDirectory` 우선 탐색, 패치 점검 요약 한 줄, Unity 예외 포워딩 |
| `Managers/PatchResilience.Accessors.cs` | 447 | 업데이트 내성: 네이티브 포인터/빈 스텁 가드, 오타 허용 메서드·클로저·코루틴 해석, 캐시된 Expression 접근자·복제기 |
| `Features/OfflineBypass.cs` | 436 | 완전 오프라인·서버 종료 우회 (공통 헬퍼·리뉴얼 BACKND 웹/요청/유저데이터 서비스) |
| `Loaders/TextDecoder.cs` | 422 | 텍스트 인코딩 판별: BOM(UTF-32 캐시 LE/BE·UTF-8·UTF-16) → 엄격 UTF-8 → 코드 페이지 동시성 캐시(`FileShare.ReadWrite \| Delete`) |
| `Features/Core.PlayPatches.cs` | 409 | `Core` 분할: 플레이 진입(`GotoPlayScene`·번들 콜백·복귀), BMS 차트 주입(`MikazukiConverter`), 곡 종료 연장(`FinishProcessor`), 커스텀 오디오 라우팅 |
| `Features/PlayAssist.cs` | 409 | 판정 세션(확정 경계 포인터 리셋, `EndPlay` 모듈별 `Cleanup` 격리, 곡마다 판정 범위 기본값 복원), AutoPlay, AllPerfect, 점수(`UpdateScore`·카운트다운·`Finalizer`), 커스텀/보조 시 항상 기록 차단 (`RecordAdventurePlayData` `[CriticalPatch]` 포함) |
| `Loaders/BmsControlFlow.cs` | 409 | `#RANDOM`/`#IF`·`#SWITCH` 갈래를 풀어 한 갈래만 남김(여덟 모드 공용 파일) |
| `Managers/HwaScan.cs` | 402 | hwa 폴더 순수 스캔(곡 폴더 열거·4개 이상 병렬 읽기, 곡 정보·BMS 머리 해석, 미디어 파일 선택, 곡 ID 충돌 번호, 지문 재사용) (순수 모듈) |
| `Features/OfflineBypass.RankingAndSession.cs` | 391 | 오프라인 우회: 리뉴얼 상점/랭킹(`Travel` `[CriticalPatch]`)·모드 선택 버전 체크·UnitySession 커넥터 격리 |
| `Features/NoteEffects.cs` | 380 | 속도 카오스, 히든/페이드, `HeadPosition`/`NoteLength` 동적 패치 분리(`SetNotePatches`·동일 노트 포인터 캐시·`renderRange` 복구) |
| `Managers/LambdaTranslator.cs` | 373 | 이중래퍼 람다 번역가 핵심: 지문 캐시 초기화·요약·클로저 메서드 번역 진입점 |
| `Managers/LambdaTranslator.NativeScan.cs` | 369 | 람다 번역가: x64 기계어 대조(`SafeReadableBytes`·`RtlLookupFunctionEntry`)·후보 필터링·콜백/내부 메서드 번역 |
| `Managers/CustomTrackManager.cs` | 367 | hwa 스캔 조율(작업 스레드·원자적 스왑, `IsFavorite` 제외 복제, `RefreshIfChanged` 1초 간격, 폴더 삭제 시 미디어 실패 기록 초기화), 차트 텍스트 캐시(크기 포함) — 순수 스캔은 `HwaScan` 위임 |
| `Features/CustomJackets.cs` | 365 | 곡 선택(`TryGetCachedSprite`·목록 행 stale 방지), 로딩(`IsApplied` 무할당 체크·중복 재적용 생략), 일시정지, 결과 화면 자켓 오버라이드 |
| `Managers/PatchSignatureCheck.cs` | 358 | 패치 인자 ↔ 훅 대상 시그니처 대조(이름·값/구조체/포인터 형식·위치 인자·`__instance`·`CompareResult` `IsAssignableFrom`·같은 크기 정수/열거형 반환·정확 대소문자 `FieldInfo`+`___0`), `PickOverload`, `PickChangedSignature`, `SameNameMethods` |
| `Loaders/BmsParser.cs` | 335 | `ReadOnlySpan<char>` 스트리밍 파싱, `#BPM0xx` 3자리 헤더·0/극소·위치 0 BPM, 변속(03/08)·변박(02 상한 1000)·네이티브 `03`/`05` WAV 키 반영, 레인별 마지막 노트 시각 |
| `Features/CustomNoteSkin.cs` | 334 | PNG 노트 스킨(스테이징 로드 실패 시 기존 유지, 작업 스레드 해독, 정확 `.png` 필터, `HwaStamp.FoldFiles` 실시간 핫리로드) + 스폰 훅(`GetNoteObejct`) |
| `Managers/ModConfigParser.cs` | 329 | `config.txt` 순수 파싱·색상 정규화·v7~v14 대소문자 무시 마이그레이션·숫자 파싱 경고·초기화 헬퍼 (게임 DLL 비의존 순수 모듈) |
| `Features/Overlay.cs` | 327 | uGUI 즉시모드 그리기, `Item.Go` 캐시·단조 증가 `SiblingOrder`, `Box`/`Rgba`/`White`, `InvalidateSpriteCache`, `ForceRecheck`, 폰트 재해석 풀 전파 |
| `Managers/OfflineSaveStore.cs` | 325 | Steam 미실행 시 Steam Cloud → `UserData\SixtarGateMod.OfflineSave\` 로컬 저장소(이름 펼침·`..` 거부·장치 이름·끝 점·180자 해시, 옛 `OfflineSave\` 읽기 보조, 원자적 쓰기·같은 내용이면 쓰기 생략), OS 언어 → Steam 언어 이름 (순수 모듈) |
| `Features/OfflineBypass.Legacy.cs` | 321 | 오프라인 우회: 레거시 파이프라인 (`ManagerWebRequest`, `UpdateChecker`, `UserAccountModule`, `ItemHelper`) |
| `Loaders/TrackInfoParser.cs` | 309 | info.txt / trackinfo.txt (한/영/중/일 키, `LevelKeys` 우선순위, 첫 값 채택), `NormalizeMetadataText` Fast-Path(`:`/`-` 예외) |
| `Managers/PatchPreflight.cs` | 291 | 패치 적용 전 사전 JIT(`Check`·`ResolveSignatureTypes`·`InlineField` `.cctor`) 및 JIT 없는 IL 토큰 검사(`CheckTokens`, `tools/sigcheck` 공용)·외부 코루틴 `MoveNext()` 검사 |
| `Managers/CustomAudioManager.cs` | 279 | FMOD Core 스트림 재생/정지/탐색(`LocalStream.LengthMs` 캐시·`getMasterChannelGroup` 결과 확인·`ChangeVolume` 정확한 시그니처·`ApplyVolumes` null 가드·`ForgetAll`) |
| `Features/HudMotion.cs` | 274 | 판정바·키뷰어의 짧은 반응 계산: 새 판정 강조(0.12초), 키를 뗀 뒤 남은 빛 단계(`KeyGlow`), 색 섞기. GRC2·sxtg2·PLATiNA·PIU 모드와 같은 파일 (순수 모듈) |
| `Managers/X64Decoder.cs` | 266 | 최소 x64 명령 길이 해독기 + 레지스터 쓰기 마스크 (접두사·ModRM·즉값 읽는 순서, `/reg` 그룹, VEX `blsr`/`mulx`) |
| `Features/CustomMarathon.cs` | 253 | 마라톤 (`Queue.Count == 0` 완료 배너·`Loading` 유지·Pause→Exit·예외 가드, 중단 정리는 `Abort()` 하나) |
| `Features/OfflineBypass.Steam.cs` | 246 | 오프라인 우회: Steam 미실행 시 `ClientDataProvider` 폴백·Steam Cloud 4종 로컬 리다이렉트·OS 언어·DLC/업적 가드 |
| `Loaders/BmsParser.Reading.cs` | 244 | 채보 글 읽기: 헤더(#BPM·#WAV·#STOP·#TITLE)를 먼저 모두 읽고 그 자릿수로 마디 데이터(02·03·08·09·노트)를 자름. 줄마다 문자열을 만들지 않음(`NextLine`) |
| `Features/RandomNoteSkin.cs` | 238 | 랜덤 노트 스킨 (지연 `_getNoteRef`·프리팹 값 1회 읽기·빈 캐시 고착 방지, 스폰 훅은 CustomNoteSkin과 공용) |
| `Managers/IcfScanner.cs` | 237 | 실행 중 ICF 검사: 훅 대상 주소 공유 수(미스캔 `-1`, `_base == IntPtr.Zero` 메모리 스캔 폴백), `[IcfShared]`, 원자적 캐시(불변 로케일) |
| `Features/JudgmentBar.cs` | 225 | 판정바 (인덱스 전진·16개 일괄 정리, `maxMs <= 0` 방어, `-0.0f`·`0.0 ms (FAST)` 정리, `ShapeCache` `Reset` 일괄 정리) |
| `Loaders/PngDecoder.Rows.cs` | 222 | `PngDecoder` 행 처리 분할: 스트리밍 언필터(`bpp`)·2×2 평균·8/16/1·2·4비트 RGBA 확장(`WritePalettePixel` 공통화) |
| `Managers/BuildFingerprint.cs` | 213 | 지문(크기·PE 링크 시각·메타데이터 버전/헤더 해시) 비교·`HasRequiredBinaryKeys`·`SameBuild`, `VerifiedPlayTracker`(`PlayLoading` 예외 추적 포함) 순수 로직 |
| `Managers/X64Decoder.Tables.cs` | 209 | 옵코드마다 뒤따르는 바이트와 덮는 레지스터를 적은 표 (한 바이트·`0F`·`0F 38`/`0F 3A`/`F3 0F 7E`), ICF 빈/상수 스텁 표 `IsTrivialStub` |
| `Features/CustomBga.cs` | 207 | 인게임 BGA URL 오버라이드 (`BackgroundUIProcessor` 초기화·콜백·예외 가드·`bgaPlayer` 캐시·`VideoSource.Url` 확인 후 PlayBGA/PauseBGA/IsVideoPlayable 대체) |
| `Managers/NativeLambdaScan.cs` | 183 | 람다 x64 본문에서 클로저 → 소유자 → 대상 필드 로드를 명령 단위로 레지스터 추적(`DefaultScanBytes=256`, 전방 분기 `i > maxBranchTarget`, 단일 `0xCC` 정지) |
| `Loaders/PngDecoder.cs` | 179 | 관리 코드 PNG 디코더 (청크·`IHDR`/`PLTE`/`tRNS`/`MaxPixels` 검증, 단일 `IDAT` 무복사 스트림, 2×2 축소 조율) |
| `Features/SmokeTest.cs` | 175 | 무인 점검(`SmokeTest=1`): 타이틀 → 곡 선택 → 커스텀 곡 자동 연주 → 결과 화면, `[SmokeTest] PASS/FAIL`. 훅은 켰을 때만 수동으로 붙임 |
| `Managers/AtomicFile.cs` | 168 | 임시 파일(`ProcessId`+`Guid`) → `File.Move` 원자적 UTF-8/바이트 쓰기 유틸, 공유 위반 시 교체 재시도(최대 4회·150ms), `durable`이면 디스크 플러시 (`UpdateGuard`·`LambdaTranslator`·`IcfScanner`·`ModConfig`·`OfflineSaveStore` 공용) |
| `Managers/SteamManifest.cs` | 165 | Steam `appmanifest` 읽기: Steam이 쓰는 중에도 공유 읽기·재시도(`ReadText`), `buildid`(정확한 키·대소문자 무시), 업데이트 대기(`TargetBuildID` 불일치·`StateFlags` 업데이트 필요 비트), 끝 구분자 무시한 `steamapps` 경로 (순수 모듈) |
| `Managers/LambdaNames.cs` | 156 | 람다·클로저·코루틴 상태머신 이름 규칙(람다 번호, Interop/Roslyn 접두사, `M_d__`까지 받는 코루틴 이름, 메서드별 정규식 캐시)과 번역 사전 JSON 이스케이프(`\uXXXX`·제어 문자) (순수 모듈) |
| `Features/PauseWatch.cs` | 153 | 일시정지 상태 추적(`_pauseTime`, `_processorObj` 관리 참조 + `CommonPauseProcessor.IsPaused` 폴백)으로 오버레이 숨김, `PlayStyle` 동기화 (5개 훅) |
| `Features/KeyViewer.cs` | 151 | 키뷰어 (`InputListenerForUnityNewInputSystem` 우선, `SixtarInputAction` `NoInlining` 격리, `ResetBindings` `Array.Clear`) |
| `Loaders/TextNormalizer.cs` | 149 | 글자 표기 맞춤(순수): 맥이 풀어 쓴 한글·가나·악센트 합치기, 설정값의 전각→반각·쉼표 소수점. 게임 안의 .NET은 Invariant라 `string.Normalize`가 아무것도 바꾸지 않아 직접 처리한다. DEFLATE 모드의 같은 파일에서 옮김 |
| `Features/KeyLabel.cs` | 130 | 키뷰어 키 이름 축약: 긴/짧은 표시 이름(`Left Shift`/`LShift`) 모두, 넘패드 `N4`/`NENT`, 마우스 `LMB`, 문자 요소 단위 4글자 자르기 (순수 모듈) |
| `Features/AttendancePopup.cs` | 118 | 출석 창 생략 (`moveNext == null` 우선 검사, `_setState != null`, `LambdaTranslator.LogWarning` 및 누락 state 3 경고) |
| `Managers/HwaStamp.cs` | 111 | 폴더 변경 감지 지문(파일 이름·크기·수정 시각, 루트·하위 폴더 I/O 예외 격리). `CustomTrackManager`·`CustomNoteSkin` 공용 |
| `Features/Unlock.cs` | 110 | 전곡·DLC·아이템 보유(`GetItems`/`IsOwned`)·숨김 곡(`FindHideTracks`)·스팀(`ContentsCheckerForSteam.IsContentOwned`) 해금 오버라이드 (8개 훅) |
| `Managers/ModLog.cs` | 95 | 작업 스레드 로그 버퍼 (`DebugLog=0` 시 메인 로거 생략, `RunCaptured` 예외 보존) |
| `Managers/AudioMath.cs` | 91 | 커스텀 음원 대상 해석(`TryParseAudioName`·`SelectAudioPath`) 및 스트림 위치 계산(`StartMs`·`TrySeekMs`) (순수 모듈) |
| `Managers/IcfCacheFile.cs` | 89 | `IcfScanner` 결과 캐시 형식(`fingerprint=…`, `0xRVA=개수|이름`): 지문 비교, CRLF·BOM, 깨진 줄·개수 0/-2 이하 버림, 새 훅 대상이면 다시 훑기(`Covers`) (순수 모듈) |
| `Features/NoteCoverMath.cs` | 80 | 노트 레인 가림(Hidden/FadeIn/FadeOut) 알파 계산 및 0 이하/비유한 길이 `NaN` 방어 (순수 모듈) |
| `Features/CustomMusicSelect.cs` | 77 | 목록 복귀 위치 (`CUSTOM_` 접두사 검증 및 이탈 시 stale ID 정리) |
| `Managers/SceneFlow.cs` | 73 | `Core.OnSceneWasLoaded`의 씬 분류·커스텀 흐름 이탈·세션 포인터 초기화 판정 (순수 모듈) |
| `Managers/UpdateGuardText.cs` | 66 | `UpdateGuard`의 순수 판정·문구·바이너리 빌드 조회·스택 첫 줄 추출 헬퍼 (순수 모듈) |
| `Managers/PatchOwners.cs` | 58 | 다른 모드가 같은 게임 메서드를 Harmony로 패치했는지 정리·경고 문구(부팅 끝 `OnLateInitializeMelon`, v2.11.53) (순수 모듈) |
| `Features/ShapeMask.cs` | 56 | 판정바 모양 마스크(캡슐·마름모, 흰색 RGBA·0.5px 안티에일리어싱), 모양 여부 판정 (순수 모듈) |
| `Managers/ScoreMath.cs` | 51 | `MaxScore` 범위 맞춤(`< 1` 기본값 정규화, `double` 오버로드) 및 int 포화 점수 환산 |
| `Features/JudgmentBarFrame.cs` | 43 | 판정바의 자리와 방향(순수 계산): 세로·가로를 여기서만 가르고, 그리는 쪽은 기준선에서 몇 픽셀인지만 넘긴다 |
| `Features/MarathonLogic.cs` | 42 | `CustomMarathon`의 순수 씬 흐름 판정·셔플·카운트다운·배너 포맷 (순수 모듈) |
| `Managers/BootEnvironment.cs` | 42 | 부팅 로그 실행 환경 한 줄(.NET 런타임·MelonLoader 버전·모드 DLL 파일 시각·크기), .NET 주 버전 6 아님 경고 (순수 모듈, v2.11.54) |
| `Models/CustomAlbumInfo.cs` | 38 | 앨범 정보 |
| `Features/NoteSkinNames.cs` | 36 | `RandomNoteSkin`의 노트 프리팹 접미사(`_red`/`_gate`)·이펙터 이름 분류 (순수 모듈) |
| `Features/Box.cs` | 8 | 화면 사각형 값 형식(왼쪽 위 기준 픽셀, Unity 형식 없이) |

## 순수 모듈 테스트 (`tests/SixtarGateMod.Tests/`, 854건)

| 파일 | 건수 | 대상 |
| --- | ---: | --- |
| `LambdaNamesTests.cs` | 48 | `LambdaNames` 람다 번호·Interop/Roslyn 접두사·클로저/상태머신 형식 판정, 코루틴 접두사 4형식(`M_d__` 포함)·정확한 이름만, JSON 이스케이프 왕복·`\u003C`·잘린 `\u` |
| `PatchSignatureCheckTests.cs` | 31 | `PatchSignatureCheck` 정상 통과·인자/값/구조체/포인터 변경·위치 인자(`__0`)·`__instance`/`__result`(`CompareResult`, 열거형 반환을 같은 크기 정수로)·정확 `FieldInfo`+`___0`·인덱서·`PickOverload`·`PickChangedSignature`·`SameNameMethods` |
| `PngDecoderTests.cs` | 32 | `PngDecoder` 필터 1·2·3·4·팔레트+tRNS(길이 가드)·16비트(0/2/4/6, `bpp` 8바이트 Sub)·1/2/4비트 회색조·팔레트·규격 밖 깊이 조합 거부·박스 축소(가로/세로)·null 입력·`IHDR`/`PLTE`/`MaxPixels`/손상 zlib |
| `BmsParserTests.cs` | 36 | `BmsParser` BPM·`#BPM0xx`·0/극소·위치 0 BPM·변속·변박(상한 1000)·네이티브 `03`/`05` WAV 키·3자리 차트 2자리 BPM·롱노트·`Span` |
| `GameBmsNormalizerTests.cs` | 50 | `GameBmsNormalizer`. 역어셈블로 확인한 게임 변환기 규칙의 모형(`GameModel`)으로 다시 읽어 노트 시각을 대조(무작위 차트 포함) |
| `SxtgBmsConverterTests.cs` | 42 | `SxtgBmsConverter` 포맷 판별·채널 매핑(17 제외)·빈 줄 제거·`#BPM0xx`/채널 `03` 3자리 정규화·시간순 02/03·04/05 짝 검증·`MaxResolution`/`Lcm` |
| `ModConfigParserTests.cs` | 62 | `ModConfigParser` 불리언/정수/실수 경고·색상 정규화·단일 줄 적용·v7~v14 대소문자 무시 마이그레이션·챌린지 별칭 초기화·줄 끝 주석(`#`/`//`, 색 `#` 보존, 초기화 시 메모 유지) |
| `X64DecoderTests.cs` | 36 | `X64Decoder` ICF 빈/상수 스텁 판정(`IsTrivialStub` 인식 12·거부 8)·`MovLoad64`·`0F 38`/`0F 3A`/`F3 0F 7E`·고바이트 `AH..BH`·`blsr`/`mulx`·`REX.W`+`0x66`·`cdqe`/`cdq`/`leave`/`xchg`·`cmov`/`movzx`/`cmpxchg`·잘못된 VEX 거부 |
| `IcfCacheFileTests.cs` | 16 | `IcfCacheFile` 왕복·RVA 정렬·이름 줄바꿈, 다른 지문·빈 파일 거부, CRLF·BOM, 깨진 줄 7종 버림, 새 훅 대상 감지 |
| `ShapeMaskTests.cs` | 16 | `ShapeMask` 모양 아님(0·모르는 값·2px 미만) null, 버퍼 크기·흰색, 가운데 불투명·모서리 투명, 캡슐 곧은 부분, 좌우·상하 대칭 |
| `NoteCoverMathTests.cs` | 16 | `NoteCoverMath` `Hidden` 경계/소프트니스, `FadeIn`/`FadeOut`, 길이 `0`/음수/`NaN` 무오염 |
| `BuildFingerprintTests.cs` | 14 | `BuildFingerprint` 지문 비교·`HasRequiredBinaryKeys`·왕복·PE 타임스탬프·메타데이터 헤더·`loaderVersion`·`VerifiedPlayTracker`(`PlayLoading` 포함) |
| `NativeLambdaScanTests.cs` | 14 | `NativeLambdaScan` 레지스터 추적·`call`/`xor`/`lea`/즉값 위장/`disp32`·전방 분기 `ret` 통과(`i > maxBranchTarget`)·단일/이중 `int3`·느슨 모드 |
| `ScoreMathTests.cs` | 11 | `ScoreMath` `MaxScore` 범위 맞춤(`< 1` 정규화), `double` 정밀도, 상한에서 넘침 없음, 게임과 같은 내림, `NaN`/`Infinity` `0` 가드 |
| `AudioMathTests.cs` | 39 | `AudioMath` `Play` 시작 비율 → ms(0 이하·NaN·1 이상·길이 0·uint 끝 근처), `Resume(time)` 이동 ms(음수·길이 초과·길이 모름·비유한 거부) |
| `KeyLabelTests.cs` | 30 | `KeyLabel` 이름 있는 키(긴/짧은 형식)·넘패드 구분(`Num Lock` 제외)·빈 값·첫 바인딩·서로게이트 쌍 보존 자르기 |
| `HudMotionTests.cs` | 13 | `HudMotion` 강조 시작·끝과 이상한 시각, 색 범위, 누른 순간 최대·뗀 순간 바로 어두워짐, 색을 다시 칠하는 횟수 상한 |
| `JudgmentBarFrameTests.cs` | 8 | `JudgmentBarFrame` 설정별 가운데 자리, 가로는 오른쪽·세로는 위쪽이 빠름, 라벨과 평균 표시는 서로 반대쪽 |
| `MarathonLogicTests.cs` | 15 | `MarathonLogic` 플레이 흐름 씬 판정·결정론 셔플·카운트다운·배너 문구 |
| `NoteSkinNamesTests.cs` | 15 | `NoteSkinNames` 노트 프리팹 접미사(`_red`/`_gate`)·이펙터 이름 판정 |
| `SourceHygieneTests.cs` | 11 | 코드/훅 위생 규칙: 이유 없는 빈 `catch` 금지, IL2CPP 금지 패턴(+ 보간 문자열 렉서), `HarmonyDontPatchAll`, 훅 예외 격리(`MediaHooksAreGuarded`, `BoolPrefixesAreGuarded`), `HarmonyPatch` 속성 `try` 보호, `CultureInfo.Current*` 보조 제한 |
| `SourceHygieneDocsTests.cs` | 14 | 문서/버전/패치 규칙: 버전 일치, `CODE_STRUCTURE.md` 줄 수·테스트 건수 일치(`tools/docs_sync.py`), 상대 마크다운 링크, AGENTS.md 빌드 ↔ `UpdateGuard`, CI 동시성, `DefaultTemplate`, `[CriticalPatch]`, `SteamClient.IsValid` `try` 보호 |
| `TextDecoderTests.cs` | 57 | `TextDecoder` UTF-8/UTF-16/UTF-32 BOM·무BOM·GBK/Big5/CP949/Shift-JIS 판별·짧은 CP949 한글의 반각 가타카나 오독 방지·진짜 반각 가타카나 유지·`ReadAllBytesShared` 공유 읽기·ANSI 중복 생략·lossy 폴백·캐시 일관성 |
| `TextNormalizerTests.cs` | 17 | 자모·가나·악센트 합치기, 전각·쉼표 소수점 설정값, 맥에서 압축한 곡의 제목 |
| `TrackInfoParserTests.cs` | 34 | `TrackInfoParser` 다국어 키·`LevelKeys` 우선순위·전각 구분자·주석/첫 값 우선·축약형(`:`/`-` 예외)/정상 따옴표 보존·Fast-Path |
| `HwaStampTests.cs` | 8 | 스캔·변경 확인 지문 일치, 제자리/같은 크기 수정·새 폴더/빈 루트 감지, 하위 폴더 정렬 |
| `PatchOwnersTests.cs` | 2 | 다른 소유자만 골라 이름 순·중복 제거, null·빈 소유자 무시, 경고 문구 메서드 개수 상한 |
| `BootEnvironmentTests.cs` | 7 | 실행 환경 줄 불변 문화권 형식·모르는 값 "?", 런타임 주 버전 경고 조건 |
| `UpdateGuardTextTests.cs` | 11 | `UpdateGuardText` 지문 조립·빌드 조회(대소문자 무시·`?` 거부)·패치 판정 우선순위·첫 줄 추출 |
| `SceneFlowTests.cs` | 16 | `SceneFlow` 씬 전환 분류·커스텀 흐름 이탈·세션 포인터 초기화·`MusicSelect` 판정 |
| `ParserFuzzTests.cs` | 3 | 고정 시드 변형 입력으로 파일 파서 12종(BMS·sxtg 변환·게임 정규화·info.txt·config·지문·ICF 캐시·.acf·텍스트 디코더)과 PNG 디코더가 예외를 내지 않는지 |
| `HwaScanTests.cs` | 23 | 빈/누락 폴더, 메타데이터·미디어 우선순위(`demo.*` 제외), 곡 ID 충돌 번호, 지문 재사용·변경 재파싱, 12폴더 병렬 결정론 |
| `OfflineSaveStoreTests.cs` | 59 | `OfflineSaveStore` 이름 펼침·`..`/`.` 거부·금지 문자·장치 이름·끝 점·긴 이름 해시·루트 밖 차단·쓰기/읽기/삭제 왕복·옛 폴더 보조 읽기·같은 내용 쓰기 생략·버퍼 경계 비교·언어 이름 |
| `AtomicFileTests.cs` | 17 | `AtomicFile` 상위 폴더 생성·`.tmp` 미잔류·덮어쓰기·BOM 없음·줄 끝 줄바꿈, `durable` 바이트, 잠깐 잠긴 대상 재시도, 영구 실패 예외·임시 파일 정리, 일시 실패 분류 |
| `SteamManifestTests.cs` | 28 | `SteamManifest` `buildid`(앞에 `TargetBuildID`가 있어도·대소문자·숫자 아님 거부), 업데이트 대기(`TargetBuildID` 불일치·0·`StateFlags` 6/1026/4), `steamapps` 경로 끝 구분자, 다른 핸들이 쓰기로 연 파일·BOM·없는 파일 읽기 |
| `RuntimeParityTests.cs` | 3 | 테스트 런타임이 MelonLoader와 같은 세계화 고정 모드인지(문화권 `""`, 이름 있는 문화권 생성 불가), 고정 모드에서 문화권 보조 값의 기본값(영어·CJK 없음), CP949·932 해독 가능 |

## 코드 규칙

- **패치 클래스 하나 = 훅 하나.** `[HarmonyPatch(typeof(대상), nameof(메서드))]`를 단 `public static class`. 이름은 `{대상}_{메서드}_Patch`.
- **핵심 패치는 `[CriticalPatch("누락 시 영향")]` 표시.** 부팅 시 누락되면 `[UpdateGuard]`가 즉시 `문제 있음`으로 경고합니다(현재 23개).
- **오버로드가 생길 수 있는 대상은 인자 형식까지 지정.** `[HarmonyPatch(typeof(X), nameof(X.M), new[] { typeof(int) })]`. 인자 형식 없이 이름만 주면 업데이트로 같은 이름 오버로드가 생겼을 때 `AmbiguousMatchException`이 납니다(2026-11-20부터는 패치 인자 목록으로 맞는 오버로드가 하나면 골라 붙이지만, 여럿이 맞으면 빠짐; 0-인자 오버로드 존재 시에도 `SameNameMethods` 선조회로 차단). 반대로 인자 형식을 지정한 대상이 업데이트로 인자가 늘거나 형식이 바뀌어 없어지면, 같은 이름 메서드가 하나뿐이고 패치 인자와 맞을 때만 골라 붙입니다(2026-11-23, `[Harmony/Resolve]` 경고 + `업데이트 점검 결과`가 "정상" 대신 실기 확인 요청). 패치 인자는 대상과 **같은 이름·같은 형식**으로 받습니다(부팅 시 `PatchSignatureCheck`가 대조, 값 형식이 다르면 건너뜀).
- **빈 `catch`는 이유 없이 쓰지 않음.** 예외 필터로 좁히거나(`when (ex is IOException)`), 본문/줄 끝에 이유 주석을 달거나, `Core.DebugLog`로 남깁니다. `SourceHygieneTests`가 CI에서 강제합니다. 작업 스레드(`ModLog.RunCaptured` 밖)에서는 로그를 직접 못 부르므로 결과 값으로 실패를 알리고 메인 스레드에서 보고합니다.
- **대상은 `typeof`로.** `AccessTools.TypeByName` 금지 (노란 경고).
- **패치 전에 ICF 확인.** `script.json`에서 주소 중복 개수를 셉니다 ([IL2CPP_PITFALLS.md](IL2CPP_PITFALLS.md)). 일부러 공유 주소를 패치하면 `[IcfShared(n, "안전한 이유")]`를 붙입니다(없으면 실행 중 검사가 건너뜀).
- **매 프레임 코드에 Unity 값 형식 헬퍼 금지.** `Box`, `Overlay.Rgba`, `MathF`만.
- **매 프레임·매 노트 코드에서 Unity 객체 `== null`/`!= null` 금지.** `UnityEngine.Object.op_Equality`도 IL2CPP 호출입니다. 이 플레이·이 세션에서 우리가 쥔 객체면 `is null`/`is not null`(관리 비교), 파괴됐을 수 있는 객체는 경계(씬 전환·N프레임마다)에서만 Unity 비교.
- **작업 스레드에서는 Unity/IL2CPP를 부르지 않고 로그는 `ModLog`로.** `ModLog.RunCaptured` 안의 로그는 메인 스레드에서 `Flush`할 때 찍힙니다.
