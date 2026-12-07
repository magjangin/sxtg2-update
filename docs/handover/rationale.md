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
