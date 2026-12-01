# 코드 구조

`mod/` 39개 파일, 11,020줄 (2026-12-01 v2.4.6 갱신). 순수 모듈 단위 테스트는 `tests/SixtarGateMod.Tests/`(13개 테스트 파일, 140건)에 있습니다. 모듈 관계는 [ARCHITECTURE.md](../00-overview/ARCHITECTURE.md), 훅 목록은 [HOOK_TABLE.md](../02-systems/HOOK_TABLE.md).

| 파일 | 줄 | 역할 |
| --- | ---: | --- |
| `Managers/LambdaTranslator.cs` | 1047 | 이중래퍼 람다 번역가: 통합 지문 캐시 직행(RVA 대조) + 후보 수집·거르기 + 기계어 대조(`SafeReadableBytes` 읽기 가능 검증·`TryCast` 폴백) |
| `Features/OfflineBypass.cs` | 1018 | 완전 오프라인·서버 종료 우회 (리뉴얼 BACKND 42개 + `sxtg2 saver test` 레거시 24개, 총 66개 훅, Travel 랭킹 `[CriticalPatch]`) |
| `Managers/PatchResilience.cs` | 871 | 업데이트 내성: `SameNameMethods` 선조회로 0-인자 오버로드 우회 차단, `BaseType` 체인 순회, `PatchPreflight` → `PatchSignatureCheck` → `IcfScanner` → `Harmony` 순서, ICF/스텁 가드, 캐시된 Expression 접근자·복제기 |
| `Core.cs` | 639 | 진입점. CUSTOM 탭(`GetTracks` 가드), 플레이 진입(`ModConfig.ReloadIfChanged`), 차트 주입(`LoadCurrentAlbumBmsOrDefault`), 곡 끝(125초 폴백), 프리뷰, `KeyViewer` 선행 오버레이 그리기 |
| `Managers/ModConfig.cs` | 493 | 설정 파일(`AtomicFile` 저장, `TextDecoder.InfoFallback` 한글 지원, `(LastWriteTimeUtc, Length)` 비교, 색상 `IsFinite`/클램프). 절반 이상이 기본 템플릿 문자열 |
| `Managers/CustomTrackManager.cs` | 460 | hwa 스캔(작업 스레드, 폴더당 1회 조회, `RefreshIfChanged` 1초 간격), 차트 텍스트 캐시(파일 크기 포함), `TrackData` 복제(템플릿 상수 호이스팅), BMS 헤더 폴백 |
| `Managers/UpdateGuard.cs` | 420 | Steam 빌드 확인(크기+PE `TimeDateStamp` 대조), 지문 비교·`BinaryFingerprint` 노출, 패치 후 점검 결과 한 줄, Unity 예외 포워딩(상한 후 조기 반환), 실기 확인 자동 기록 |
| `Loaders/BmsParser.cs` | 390 | `ReadOnlySpan<char>` 스트리밍 파싱, BPM(0/극소 방어), 변속(03/08)·변박(02)·중복 BPM 덮어쓰기, `#WAVCMD` 제외·ASCII 데이터 줄 검증, 레인당 마지막 유효 노트 시각 계산 |
| `Managers/MediaOverrideManager.cs` | 334 | 자켓 비동기/캐시(`LoadAsync` 누수/이중 디코딩 방지·fault 태스크 예외 관측), `TextureFromRgba` 인자 검증, BGA URL, 실패 시 텍스처 즉시 파괴 |
| `Features/PlayAssist.cs` | 328 | 판정 세션(확정 경계 포인터 리셋), AutoPlay(`_autoJudgeApplied`), AllPerfect(`AutoPlay` 병용 불빛 유지), 점수(`UpdateScore` 조기 반환·`Finalizer` 복원), 커스텀 곡 항상 기록 차단 |
| `Managers/X64Decoder.cs` | 324 | 최소 x64 명령 길이 해독기 + 레지스터 쓰기 마스크 (`REX.W`+`0x66`, `cmov`/`movzx` `Rm` 보존, `cmpxchg`, VEX `0x71..0x73`/GPR 쓰기 한정) |
| `Managers/PatchSignatureCheck.cs` | 313 | 패치 인자 ↔ 훅 대상 시그니처 대조(이름·값/포인터 형식·`__instance`·`__result`·대소문자/언더스코어 필드 주입), `PickOverload`, `PickChangedSignature`, `SameNameMethods`(`BaseType` 체인) |
| `Features/NoteEffects.cs` | 312 | 속도 카오스, 히든/페이드, `HeadPosition`/`NoteLength` 동적 패치 분리(`finally` 언패치 보장), 씬 종료 시 자동 언패치 및 정리 |
| `Features/CustomJackets.cs` | 273 | 곡 선택(가운데·목록 행 `isCallback` stale 덮어쓰기 방지), 로딩, 일시정지, 결과 화면 자켓 오버라이드 및 지연 재적용 |
| `Features/Overlay.cs` | 267 | uGUI 즉시모드 그리기, `Item.Go` 캐시·단조 증가 `SiblingOrder`, `Box`/`Rgba`/`White`, 재생성 시 풀 초기화, 30프레임 주기 캔버스·폰트 재확인 |
| `Managers/IcfScanner.cs` | 248 | 실행 중 ICF 검사: 훅 대상 주소 공유 수(미스캔 `-1`), `[IcfShared]`, `UpdateGuard.BinaryFingerprint` 기반 원자적 캐시(읽기 실패 시 재스캔 폴백) |
| `Managers/PatchPreflight.cs` | 246 | 패치 적용 전 사전 JIT·토큰(`Method`/`Field`/`Type`/`Tok` + 어셈블리 로드 예외 + 외부 도우미 코루틴 `MoveNext()` 및 `.cctor`) 검사, 서브그래프 메모이제이션 |
| `Loaders/SxtgBmsConverter.cs` | 237 | sxtg2 → 게임 BMS (무할당 `TryParseDataSpan`, `char[]` 슬롯, 3자리 차트 `#WAVCMD` 제외·3자리 미만 데이터 보존·채널 `02` 보존, `MaxResolution = 3072`·`Lcm` 상한) |
| `Features/RandomNoteSkin.cs` | 236 | 랜덤 노트 스킨 (프리팹 값·`ui.Pointer` 1회 읽기, 스폰 훅은 CustomNoteSkin과 공용) |
| `Features/CustomNoteSkin.cs` | 234 | PNG 노트 스킨(작업 스레드 해독, `HwaStamp.FoldFiles` 실시간 핫리로드·리로드/폴더 삭제 시 이전 GPU 텍스처 정리) + 노트 스폰 훅(`GetNoteObejct`, 랜덤 스킨 분기) |
| `Managers/CustomAudioManager.cs` | 220 | FMOD Core 스트림 재생/정지/탐색(finite/상한 클램프)·EOF `GetTimelinePosition` 길이 유지, 공식 곡 전환 시 스트림 해제, 종료 시 `ForgetAll` |
| `Features/JudgmentBar.cs` | 210 | 판정바 (인덱스 전진·16개 일괄 정리, 라벨 지연 생성, `ShapeCache`/실패 시 GPU 텍스처 파괴) |
| `Loaders/PngDecoder.cs` | 210 | 관리 코드 PNG 디코더 (`IHDR` `MaxPixels` 조기 차단, 행 단위 `ZLibStream` 스트리밍 언필터·RGBA 변환, 청크/타입/CRC/`IOException` 폴백 검증) |
| `Features/CustomMarathon.cs` | 207 | 마라톤 (`Loading` 씬 유지, 비플레이 씬 이탈·Pause→Exit 탈출 정리, 중복 `GotoMusicSelect` `DivertingMusicSelect` 유지·자동 전환 실패 1회 중단) |
| `Managers/BuildFingerprint.cs` | 180 | 지문(크기·PE 링크 시각·메타데이터 버전/헤더 해시) 비교·`SameBuild`·읽기·쓰기, `VerifiedPlayTracker` 순수 함수 |
| `Features/KeyViewer.cs` | 168 | 키뷰어 |
| `Loaders/TrackInfoParser.cs` | 166 | info.txt / trackinfo.txt (한/영/중/일 키·`"작곡"` 지원, `:`/`：`, 첫 값 채택, 부제·채보자 키 무시), `NormalizeMetadataText` Fast-Path |
| `Managers/NativeLambdaScan.cs` | 141 | 람다 x64 본문에서 클로저 → 소유자 → 대상 필드 로드를 명령 단위로 레지스터를 따라 찾는 순수 함수(단일 `0xCC` 경계 정지) |
| `Features/PauseWatch.cs` | 135 | 일시정지 상태 추적(`_pauseTime`, `_processorObj` 관리 참조 보관)으로 오버레이 숨김, `PlayStyle` 동기화, `DebugLog` 진단 (5개 훅) |
| `Features/CustomBga.cs` | 131 | 인게임 BGA URL 오버라이드 (`BackgroundUIProcessor` 초기화·콜백·`VideoSource.Url` 확인 후 PlayBGA/PauseBGA/IsVideoPlayable 대체) |
| `Loaders/TextDecoder.cs` | 107 | 텍스트 인코딩 판별: BOM(UTF-32 LE/BE·UTF-8·UTF-16 LE/BE) → 엄격 UTF-8 → 코드 페이지 동시성 캐시 순차(곡 정보·BMS·설정) |
| `Features/AttendancePopup.cs` | 82 | 출석 창 생략 (`_getState == null` 안전 가드) |
| `Features/CustomMusicSelect.cs` | 70 | 목록 복귀 위치 |
| `Managers/HwaStamp.cs` | 70 | 폴더 변경 감지 지문(파일 이름·크기·수정 시각, 폴더 시각 제외, 하위 폴더 I/O 예외 격리). `CustomTrackManager`·`CustomNoteSkin` 공용 |
| `Managers/ModLog.cs` | 61 | 작업 스레드 로그를 모았다가 메인 스레드에서 출력(hwa 스캔용) |
| `Managers/AtomicFile.cs` | 58 | 임시 파일(`.tmp`) → `File.Move` 원자적 UTF-8 쓰기 유틸 (`UpdateGuard`·`LambdaTranslator`·`IcfScanner`·`ModConfig` 공용) |
| `Managers/ScoreMath.cs` | 43 | `MaxScore` 범위 맞춤과 int 포화 점수 환산 (`NaN`/`Infinity` `0` 가드, 순수 계산) |
| `Features/Unlock.cs` | 37 | 전곡 & DLC 클라이언트 해금 오버라이드 |
| `Models/CustomAlbumInfo.cs` | 34 | 앨범 정보 |

## 순수 모듈 테스트 (`tests/SixtarGateMod.Tests/`, 140건)

| 파일 | 건수 | 대상 |
| --- | ---: | --- |
| `PatchSignatureCheckTests.cs` | 21 | `PatchSignatureCheck` 정상 통과·인자 이름/값/포인터 변경·위치 인자(`__0`)·`__instance`/`__result`·`Finalizer`/생성자/속성·`PickOverload`·`PickChangedSignature`·`SameNameMethods` 상속 오버로드·언더스코어/대소문자 필드 주입 |
| `PngDecoderTests.cs` | 18 | `PngDecoder` 필터 1·2·3·4·팔레트+tRNS·박스 축소(홀수/`8×1` 포함)·인터레이스/16비트/음수 청크/누락 PLTE 거부·잘린 데이터·`MaxPixels` 조기 차단·손상 zlib 폴백 |
| `BmsParserTests.cs` | 15 | `BmsParser` BPM·0/극소 BPM·변속·변박·롱노트·중복 BPM 덮어쓰기·희소/비정상 마디 가드·유니코드 숫자 무시·`#WAVCMD` 제외·`U+FFFD` 무시·`Span` 오버로드 |
| `SxtgBmsConverterTests.cs` | 15 | `SxtgBmsConverter` 포맷 판별·채널 매핑·3자리 정규화(`#WAVCMD` 제외·3자리 미만 보존)·채널 `02` 보존·OPEN 노트·최대 해상도/`Lcm` 오버플로 상한·유니코드 숫자 무예외 |
| `X64DecoderTests.cs` | 13 | `X64Decoder` `MovLoad64`·`REX.W`+`0x66`·`cdqe`/`cdq`/`leave`/`xchg`·`cmov`/`movzx` `Rm` 보존·`cmpxchg` `RAX`·VEX `map==1` imm8 & XMM 비오염·RIP-relative·SIB·`vzeroupper`·잘린 입력 |
| `BuildFingerprintTests.cs` | 11 | `BuildFingerprint` 지문 비교·왕복·PE 타임스탬프·메타데이터 헤더·`loaderVersion` 선택 키·`VerifiedPlayTracker` |
| `NativeLambdaScanTests.cs` | 10 | `NativeLambdaScan` 레지스터 추적·`call`/`xor`/`lea`/즉값 위장/`disp32`·단일/이중 `int3` 경계·느슨 모드 |
| `ScoreMathTests.cs` | 10 | `ScoreMath` `MaxScore` 범위 맞춤, 상한에서 넘침 없음, 게임과 같은 내림, `NaN`/`Infinity` `0` 가드 |
| `TextDecoderTests.cs` | 7 | `TextDecoder` UTF-8/UTF-16/UTF-32 BOM·무BOM·CP949/Shift-JIS 판별·lossy 폴백·캐시 일관성 |
| `HwaStampTests.cs` | 6 | 스캔·변경 확인 지문 일치, 제자리/같은 크기 수정·새 폴더/빈 루트 감지, 하위 폴더 정렬 |
| `TrackInfoParserTests.cs` | 6 | `TrackInfoParser` 다국어 키(`"작곡"`/`"작사·작곡"` 포함)·전각 구분자·주석/첫 값 우선·축약형/인용부호 정규화·Fast-Path |
| `SourceHygieneTests.cs` | 5 | 이유 없는 빈 `catch` 금지, `csproj`/`MelonInfo` 버전 일치, IL2CPP 금지 패턴, 게이트 패치 `[CriticalPatch]`, `HarmonyDontPatchAll` |
| `AtomicFileTests.cs` | 3 | `AtomicFile` 상위 폴더 생성·`.tmp` 미잔류·덮어쓰기·BOM 없음 |

## 코드 규칙

- **패치 클래스 하나 = 훅 하나.** `[HarmonyPatch(typeof(대상), nameof(메서드))]`를 단 `public static class`. 이름은 `{대상}_{메서드}_Patch`.
- **핵심 패치는 `[CriticalPatch("누락 시 영향")]` 표시.** 부팅 시 누락되면 `[UpdateGuard]`가 즉시 `문제 있음`으로 경고합니다(현재 22개).
- **오버로드가 생길 수 있는 대상은 인자 형식까지 지정.** `[HarmonyPatch(typeof(X), nameof(X.M), new[] { typeof(int) })]`. 인자 형식 없이 이름만 주면 업데이트로 같은 이름 오버로드가 생겼을 때 `AmbiguousMatchException`이 납니다(2026-11-20부터는 패치 인자 목록으로 맞는 오버로드가 하나면 골라 붙이지만, 여럿이 맞으면 빠짐; 0-인자 오버로드 존재 시에도 `SameNameMethods` 선조회로 차단). 반대로 인자 형식을 지정한 대상이 업데이트로 인자가 늘거나 형식이 바뀌어 없어지면, 같은 이름 메서드가 하나뿐이고 패치 인자와 맞을 때만 골라 붙입니다(2026-11-23, `[Harmony/Resolve]` 경고 + `업데이트 점검 결과`가 "정상" 대신 실기 확인 요청). 패치 인자는 대상과 **같은 이름·같은 형식**으로 받습니다(부팅 시 `PatchSignatureCheck`가 대조, 값 형식이 다르면 건너뜀).
- **빈 `catch`는 이유 없이 쓰지 않음.** 예외 필터로 좁히거나(`when (ex is IOException)`), 본문/줄 끝에 이유 주석을 달거나, `Core.DebugLog`로 남깁니다. `SourceHygieneTests`가 CI에서 강제합니다. 작업 스레드(`ModLog.RunCaptured` 밖)에서는 로그를 직접 못 부르므로 결과 값으로 실패를 알리고 메인 스레드에서 보고합니다.
- **대상은 `typeof`로.** `AccessTools.TypeByName` 금지 (노란 경고).
- **패치 전에 ICF 확인.** `script.json`에서 주소 중복 개수를 셉니다 ([IL2CPP_PITFALLS.md](IL2CPP_PITFALLS.md)). 일부러 공유 주소를 패치하면 `[IcfShared(n, "안전한 이유")]`를 붙입니다(없으면 실행 중 검사가 건너뜀).
- **매 프레임 코드에 Unity 값 형식 헬퍼 금지.** `Box`, `Overlay.Rgba`, `MathF`만.
- **매 프레임·매 노트 코드에서 Unity 객체 `== null`/`!= null` 금지.** `UnityEngine.Object.op_Equality`도 IL2CPP 호출입니다. 이 플레이·이 세션에서 우리가 쥔 객체면 `is null`/`is not null`(관리 비교), 파괴됐을 수 있는 객체는 경계(씬 전환·N프레임마다)에서만 Unity 비교.
- **작업 스레드에서는 Unity/IL2CPP를 부르지 않고 로그는 `ModLog`로.** `ModLog.RunCaptured` 안의 로그는 메인 스레드에서 `Flush`할 때 찍힙니다.
