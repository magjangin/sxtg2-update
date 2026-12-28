# Sixtar Gate STARTRAIL-unity-il2cpp — 설계 의도 및 우회 전략 (Rationale)

> `AGENTS.md`에서 2026-12-01에 분리한 원문입니다 (내용 무손실, 상대 링크만 `../../` 기준으로 보정). 허브: [AGENTS.md](../../AGENTS.md)

## 3. 설계 의도 및 우회 전략 (Rationale)
1. **REA 대용량 바이너리 타임아웃 우회 (`pe_slice`):** 70MB `GameAssembly.dll` 전체 대신 관심 클래스만 `pe_slice.bat`으로 분리 추출 후 Ghidra(`provider_id: "ghidra"`)로 분석.
2. **독립 "CUSTOM" 카테고리 격리:** `CategorySelectController.Categories` 및 `RhythmGameUtils.GetSelectableCategoty`에 `"CUSTOM"`을 추가하고 `TrackSelectController.GetTracks("CUSTOM")`에서만 `hwa\` 앨범을 반환해 공식 카테고리를 오염시키지 않음.
3. **오프라인 & 서버 종료 대비 (`Features/OfflineBypass.cs`, 76개 훅):** BACKND 초기화 실패 시 `HasInitialized = true`에 도달하지 못해 게임이 멈추는 문제와 BACKND 초기화 생략 시 `UnitySessionModule` 커넥터 누락 문제를 차단(리뉴얼 45개 + 레거시 24개)하고, Steam Cloud(`SteamRemoteStorage` 4종)를 `UserData\SixtarGateMod.OfflineSave\`로 로컬 리다이렉트하며 `SteamApps.IsDlcInstalled`·`SteamUtils.get_SteamUILanguage`·`FSForSteam.InitializeSteamWorks` 우회(7개)를 함께 제공.
4. **전곡 & DLC 해금 (`Features/Unlock.cs`, 8개 훅):** `ItemUnlockChecker`, `ItemProvideModule`(`IsOwned`·`GetItems`), `TrackData.IsOwned`, `TrackLoader.FindHideTracks`, `ContentsCheckerForSteam.IsContentOwned`를 로컬 해금으로 오버라이드.
5. **업데이트 내성 (`Managers/PatchResilience.cs`, `PatchSignatureCheck.cs`, `LambdaTranslator.cs`, `IcfScanner.cs`, `PatchPreflight.cs`, `UpdateGuard.cs`, `BuildFingerprint.cs`, `AtomicFile.cs`):**
   - `[assembly: HarmonyDontPatchAll]` + 부팅 시 5단계 검증: ⓪ `PatchPreflight`(패치 메서드·호출 그래프 사전 JIT 및 필드/타입/어셈블리 토큰 검사), ① `PatchSignatureCheck`(Prefix/Postfix/Finalizer 인자와 `__0`/`__1` 위치 인자를 훅 대상 시그니처와 이름·형식으로 대조, 값/포인터 형식 불일치·없는 인자·정적 대상 `__instance`·void 대상 `__result`면 스킵, 참조 형식 불일치는 경고. 인자 형식 없는 속성 대상에 업데이트로 오버로드가 생기면 패치 인자 목록으로 맞는 오버로드가 하나일 때만 골라 직접 패치, 인자 형식을 지정한 대상이 업데이트로 없어지면 같은 이름 메서드가 하나뿐이고 패치 인자와 맞을 때만 골라 직접 패치 — 대체 해석이 하나라도 있으면 `업데이트 점검 결과`가 "정상" 대신 실기 확인 요청), ② `LambdaTranslator`(`LambdaMap.json` 1단계 캐시 + `NativeLambdaScan`/`X64Decoder` 명령 단위 레지스터 추적으로 클로저·코루틴 동적 번역), ③ `IcfScanner`(모든 IL2CPP 메서드 `methodPointer`를 훑어 공유 개수가 허용치를 넘으면 스킵, 미스캔 주소 `-1` 경고, `[IcfShared]` 2개), ④ `UpdateGuard`(9개 지문 키 비교 — `loaderVersion`(MelonLoader/Il2CppInterop)은 옛 기록에 없으면 건너뛰는 선택 키 + `BinaryFingerprint`로 `BuildState.txt`·`LambdaMap.json`·`IcfCounts.txt` 캐시 무효화 통일 + `[CriticalPatch]` 23개 누락 감지 + `Renewal_Play`→`Result` 예외 0건 시 `verifiedPlay` 자동 기록).
   - **기능 묶음 게이트 (2026-11-25):** 커스텀 곡 플레이 경로 필수 패치 5개(`GetTracks`·`GotoPlayScene`·번들 콜백·`MikazukiConverter.Parse`·`RecordPlayData` 차단) 중 하나라도 안 붙으면 `Core.CustomPlayReady = false` → CUSTOM 탭을 만들지 않음(반쪽 경로로 곡을 고르면 로딩에서 멈추므로). 게이트 목록은 모두 `[CriticalPatch]`여야 함(`SourceHygieneTests`).
   - `AtomicFile`로 모든 상태/캐시/설정 파일을 `.tmp` → `File.Move` 원자적 교체.
6. **성능 원칙 (IL2CPP 네이티브 호출 최소화):**
   - `new Rect`, `new Color`, `Mathf.*` 등 Unity 값 형식 헬퍼는 전부 `il2cpp_runtime_invoke` + boxing을 유발하므로 `Overlay.Rgba`/`Box` 및 `MathF`/`Math`만 사용.
   - `Overlay`는 풀링된 uGUI `Image`/`Text` 값 캐싱 및 비플레이 씬 `OnLateUpdate` 조기 반환.
   - `NoteEffects`는 기능이 켜져 있을 때만 `NoteObject.set_HeadPosition/set_NoteLength`를 동적 패치.
   - Unity 객체 `== null`도 `op_Equality` IL2CPP 호출: 매 프레임·매 노트 경로는 `is null`(관리 비교) + 경계에서만 Unity 비교(`Overlay`는 30프레임마다 캔버스 생존·화면 크기 재조회).
7. **훅 예외 격리와 테스트 런타임 일치 (v2.7.4~v2.7.9, 2차 10회 감사):**
   - `void` Prefix/Postfix는 본문 전체를 `try` + `Core.WarnOnce(ref 플래그, 라벨, ex)`로 감싼다. 예외가 Il2CppInterop 트램펄린으로 새면 게임 원본 메서드가 반쯤 실행된 채 끝나고(목록 행·판정·노트 그리기·곡 시작), 매 프레임 훅이면 `Player.log`가 프레임마다 쌓인다. 실패하면 그 호출만 게임 원래 동작으로 둔다. `bool` Prefix는 원본 실행 여부를 직접 정하므로 자체 `try`로 `true`(원본 실행)를 돌려준다. `SourceHygieneTests.MediaHooksAreGuarded`가 자켓·BGA·음원·플레이 보조·노트 효과·해금 파일을 검사한다. `bool` Prefix는 `try` 앞에 게임 객체를 읽지 않는 가드만 둘 수 있고 `BoolPrefixesAreGuarded`가 확인한다(v2.8.1: 곡 시작·결과 화면 복귀·음원·BGA Prefix가 `try` 밖에서 게임 객체를 읽고 있었음). 예외 시 원본이 더 위험한 훅(원본이 게임을 끄는 `ContentsCheckerForSteam.IsContentOwned`, 원본이 기록을 저장하는 기록 차단)은 원본으로 넘기지 않는다.
   - 실패를 기억하지 않는 재시도는 매 프레임 병목이 된다(판정바 모양 스프라이트, v2.7.6): 실패한 키는 그 플레이 동안 대체 경로로 두고 플레이마다 비운다.
   - MelonLoader .NET 런타임은 `System.Globalization.Invariant=true`다. OS 언어·로캘은 Windows API(`GetUserDefaultUILanguage`, `GetACP`)로 읽고 문화권은 보조 값으로만 쓴다. 단위 테스트도 같은 고정 모드로 돌려(`RuntimeParityTests`) 문화권 의존 코드가 테스트에서만 통과하지 않게 한다(v2.7.7 언어 버그가 이 차이로 숨어 있었음).
   - 부팅 패치 적용도 패치 하나의 문제가 전체를 멈추지 않게 한다(v2.8.3): 패치 클래스 찾기는 `IsDefined`(속성 인자 `typeof(게임 형식)`을 해석하지 않음), 속성 읽기·대상 해석·사전 검사·ICF 준비는 패치별(단계별) `try`. 업데이트로 게임 형식 하나가 없어졌다고 오프라인 우회까지 통째로 빠지면 서버 종료 뒤 게임이 뜨지 않는다.
   - 문서 수치(줄 수·테스트 건수·버전 5곳)는 사람이 고치지 않는다: `tools/docs_sync.py`가 맞추고 `SourceHygieneTests`·CI(`--check --trx`)·`release.ps1`이 확인한다.
8. **5차 10회 감사 설계 원칙 (v2.10.1~v2.11.0):**
   - 같은 규칙은 한 곳에서: 커스텀 곡 ID 접두어는 `HwaScan.TrackIdPrefix`/`IsCustomTrackId` 하나(v2.10.5). 곡 분류(`GotoPlayScene`)·곡 선택 위치 복원·음원 이름 해석·ID 생성이 문자열을 따로 들고 있으면 한 곳만 어긋나도 커스텀 곡이 공식 곡 경로(FMOD 뱅크 조회)로 샌다.
   - 여러 위치 정리는 끝까지: `OfflineSaveStore.Delete`는 한 위치가 실패해도 나머지 위치를 지운 뒤 첫 예외를 던진다(v2.10.6). 보조 읽기 경로(옛 `{게임}\OfflineSave\`)가 지운 세이브를 되살리지 않게.
   - 정확도 비용은 필요한 곳에만: FMOD `ACCURATETIME`(열 때 파일 한 번 훑기)은 곡 끝 판정·재개 위치가 걸린 MP3 본곡에만 켜고, 곡 선택에서 자주 바뀌는 프리뷰에는 켜지 않는다(v2.10.7).
   - 파일 잠금 내성은 읽기·쓰기·삭제가 같은 판정(`AtomicFile.IsTransient`)과 간격(25·50·75ms)을 쓴다(v2.10.4·v2.10.6). 백신·색인·클라우드 동기화는 방금 쓴 파일을 잠깐 붙잡는다.
   - 1회 경고 플래그는 훅마다 따로 둔다(v2.10.6): 여러 훅이 한 플래그를 쓰면 업데이트로 둘 이상이 깨질 때 첫 번째만 로그에 남는다.
   - 하위 단계 실패는 "변경 없음"으로 정직하게 알린다: `hwa\` 재스캔 열거가 실패하면 목록·지문을 그대로 두고 `false`(v2.10.7), 마라톤 대기열 확인이 예외면 원래대로 시작(v2.10.8).
9. **15회 연속 감사 설계 원칙 (v2.11.35~v2.11.49):**
   - 게임 변환기가 예외를 던지면 곡 전체가 1노트가 되므로, 차트는 넘기기 **전에** 게임 규칙에 맞춘다(`GameBmsNormalizer`, v2.11.47). 규칙은 추측이 아니라 기계어로 확인했고 표는 [BMS_CONVERSION.md](../02-systems/BMS_CONVERSION.md) "게임용 정리"에 있다. 게임이 업데이트되면 `BMSConverter.Parse`·`CreateMarkers`·`GetPropertyValue`·`GetLaneIndex`를 다시 대조할 것.
   - 걸리는 것이 없는 차트는 받은 문자열을 그대로 돌려준다. 정리 단계가 실패하면 정리 전 내용으로 진행한다(v2.11.49). 잘 되던 곡을 새 단계가 망가뜨리지 않게.
   - "읽지 못함"과 "내용이 없음"을 구분한다(v2.11.42): 편집기·동기화가 잠근 파일을 기본값으로 읽어 캐시하면, 파일이 그대로인 한 잘못된 값이 굳는다.
   - 형식 판별은 "줄이 있다"가 아니라 "값이 있다"로 하고, 변환과 곡 길이 계산이 같은 함수(`SxtgBmsConverter.IsNativeChart`)를 쓴다(v2.11.48).
   - 차트에서 조용히 빼는 것은 모두 로그에 이유와 마디를 남긴다(v2.11.46·47·49).
   - 줄 순서가 뜻을 바꾸면 안 된다(v2.18.3): OPEN(`04`/`05`)은 여러 채널이 한 줄로 모여, 같은 위치의 시작과 끝이 파일 줄 순서대로 남는다. **열린 게이트가 있을 때만** 끝을 앞으로 옮긴다. "끝을 항상 앞에" 정렬하면 짝 없는 표시의 결과까지 바뀐다. 곡 길이(`BmsParser`의 `MaxTime`)도 같은 규칙이다(v2.18.4): 짝짓기가 변환기와 길이 계산 두 곳에 있으니 한쪽을 고치면 다른 쪽도 본다.
   - 게임은 분기를 몰라 모든 분기의 노트를 겹쳐 읽으므로 한 분기만 남겨 넘긴다(v2.18.7). 곡 길이(`BmsParser`)도 같은 분기로 재야 한다. `BmsControlFlow.cs`(분기 `#RANDOM`/`#IF`·`#SWITCH` 풀기)는 리듬게임 모드 여덟 곳이 namespace만 다른 같은 파일이다. 한 곳만 고치지 말고, 고치면 GRC2의 `AuditRound26Tests`·`AuditRound35Tests`로 먼저 확인할 것.
   - 줄바꿈은 읽는 자리(`TextDecoder.ReadAllText`) 한 곳에서만 고친다(v2.18.3): 해석기·변환기·정리 단계가 저마다 `\n`으로 줄을 나누므로, 단계마다 CR을 처리하면 하나만 빠져도 빈 곡이 된다.
