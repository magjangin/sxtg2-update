# Sixtar Gate STARTRAIL-unity-il2cpp (AGENTS.md)

**Sixtar Gate: STARTRAIL**(`Steam AppID: 1802720`, **Steam Build ID:** `27780741`(2026-12-30 업데이트. 이전 `26945073`, 게임 내 표기 `Release 1 (1028)`))용 MelonLoader 0.7.5(.NET 6) 커스텀 곡·오프라인 보존·플레이 보조 모드.
Unity `2022.3.50f1` IL2CPP(x64) 타깃이며, 2026-11-30 기준 실기 검증(`slices/` 425/425, `sigcheck` 통과, 커스텀 곡 `Result`까지 예외 0건) 및 `UpdateGuard.VerifiedBuilds` 등록 완료.

> **게시 대기 (2027-01-02):** `v2.19.1`은 코드만 `main`에 있다. 빌드와 오프라인 시험은 통과했지만 게임 점검을 못 해서 태그·릴리스·설치본 교체를 하지 않았다. 지금 게시본은 `v2.19.0`이다. 게임 점검을 통과한 DLL을 다시 빌드하지 말고 그대로 게시한 뒤 이 줄을 지울 것.

## 핵심 불변 규칙 (Always-On Invariants)
1. **패치 안전성 & ICF 금지:** `[assembly: HarmonyDontPatchAll]`을 유지하고 부팅 5단계 검증(`PatchPreflight`·`PatchSignatureCheck`·`LambdaTranslator`·`IcfScanner`·`UpdateGuard`)을 거친다. ICF 공유 주소 패치 및 덤프 분석 없는 매 노트 훅은 금지한다.
2. **훅 예외 격리:** `void` Prefix/Postfix는 본문 전체를 `try` + `Core.WarnOnce`로 감싸고, `bool` Prefix는 `try` 앞에서 게임 객체를 읽지 않는다. 실패 상태는 플레이 중 캐시(`MediaOverrideManager` 등)한다.
3. **IL2CPP 성능 & 로캘:** `new Rect`/`new Color`/`Mathf.*`/`== null` 남발을 피하고 `Overlay.Rgba`/`Box`·`MathF`/`Math`·`is null`을 쓴다. MelonLoader 런타임은 `InvariantGlobalization`이므로 OS 언어·코드페이지는 Win32 API로 읽는다.
4. **커스텀 곡 게이트 & 차트 정규화:** 커스텀 곡 ID 판정은 `HwaScan.IsCustomTrackId`(`CUSTOM_`)로 일원화하고, 필수 5개 패치가 모두 붙었을 때만(`Core.CustomPlayReady`) CUSTOM 탭을 연다. 게임 `BMSConverter` 전달 전 `GameBmsNormalizer`로 정리한다.
5. **실기 검증 & 오프라인 보존:** `OfflineBypass`·차트·플레이 경로 수정 후에는 커스텀 곡을 `Result` 화면까지 실기 플레이하고 `Player.log`·`Latest.log` 예외 0건을 확인한다. 오프라인 세이브는 `UserData\SixtarGateMod.OfflineSave\`에 저장·7일 백업한다.
6. **버전 동기화 & 릴리스 자산:** 버전·테스트 수·문서는 `tools/docs_sync.py`로 동기화한다. GitHub 릴리스에는 zip 대신 빌드된 개별 `.dll` 파일을 에셋으로 직접 첨부한다.

## 보호 구역 (Do-Not-Touch)
- **오프라인·해금·부팅 우회:** `OfflineBypass*.cs`(76개 훅, `FSForSteam.InitializeSteamWorks`는 `BlockSave`와 무관하게 `IsSteamValid()`만 기준), `Unlock.cs`(8개 훅), `AttendancePopup.cs` state 2 정상 종료 경로, `UpdateGuard.VerifiedBuilds`·`VerifiedGameAssemblies`, `CustomPlayReady` 필수 5개 패치 게이트 및 `[CriticalPatch]` 23개.
- **판정·싱크·채보 규격:** `GameBmsNormalizer.cs`(바이트 단위 `GameSeesSameData`·5x 토글 패리티), `SxtgBmsConverter.cs`·`BmsParser.cs`(OPEN `04`/`05` 순서·`MaxResolution = 3072`), `PlayAssist.cs`·`NoteEffects.cs`(동적 `set_HeadPosition`/`set_NoteLength`·`TickPointer`), `PauseWatch.cs`(`_pauseTime` 0x50 읽기), `CustomAudioManager.cs`(MP3 본곡 전용 `ACCURATETIME`·종료 시 `ForgetAll`).
- **공용 동기화 파일 & CI/릴리스 가드:** `mod/Loaders/BmsControlFlow.cs`·`mod/Features/HudMotion.cs`(다수 리듬게임 모드 공용 — 단독 수정 금지), `.github/workflows/ci.yml` 동시성 설정(`main` 커밋별 그룹), `tools/release.ps1` `Invoke-Native` stderr 판정 및 `Steam Build ID` 정규식.

## 빌드 · 테스트 · 실행
- **빌드 & 자동 배포 (`$(GameDir)\Mods\SixtarGateMod.dll`, 생략 시 `-p:SkipDeploy=true`):**
  ```powershell
  dotnet build mod/SixtarGateMod.csproj
  ```
- **단위 테스트 (32개 테스트 파일 795건, 게임 DLL 불필요, `InvariantGlobalization` 실행):**
  ```powershell
  dotnet test tests/SixtarGateMod.Tests/SixtarGateMod.Tests.csproj
  ```
- **오프라인 검증 & 릴리스:** `dotnet run --project tools/bodycheck -c Release` · `dotnet run --project tools/sigcheck` · `.\tools\release.ps1 [-Publish [-Deploy]]` · `python -I tools/docs_sync.py --check`
- **실기 자동 점검(약 2분, 무음):** `python tools/playtest/run.py --dll mod/bin/Release/net6.0/SixtarGateMod.dll` — 연음·변박·변속·정지가 섞인 시험 곡을 자동 연주해 노트 시각을 대조하고, 끝나면 시험 곡·설정을 되돌린다. 도는 동안 다른 창을 써도 된다(창이 뒤로 갈 때 게임이 일시정지하는 신호를 점검 중에는 무시한다). 화면을 넘기고 연주하는 일은 `v2.19.0`부터 모드 안의 `Features/SmokeTest.cs`가 하며, 스크립트는 설정 `SmokeTest=1`만 켠다. v2.18.10은 2026-12-30에 새 빌드 `27780741`·MelonLoader 0.7.5에서 게시 전에 PASS(183노트, 최대 오차 0.004ms), v2.18.9는 2026-12-29 게시 전에 PASS(183노트, 최대 오차 0.004ms), v2.18.8은 2026-12-29 게시 전에 PASS(183노트, 최대 오차 0.004ms), v2.18.7은 2026-12-28 게시 전에 PASS(183노트, 최대 오차 0.004ms), v2.18.6은 2026-12-27에 전각 설정값(`AutoPlay=１`)과 맥 부속 파일(`._hwa2.bms`)을 섞어 넣고도 PASS(183노트, 최대 오차 0.004ms). 해석기만 따로 대조한 결과: 무작위 채보 7,700개를 따로 만든 기준 계산과 비교해 최대 0.25ms, 공식 채보 2,247개 중 7개만 다름(원본의 길이 0·겹친 게이트). v2.18.0의 첫 시도는 큰 빌드를 함께 돌리는 중에 곡 시작 뒤 로그가 멈춰 FAIL이었고, 부하를 줄이자 재현되지 않았다(원인 미확정).
- **로그:** `{GameDir}\MelonLoader\Latest.log` (`[Boot]`, `[UpdateGuard]`, `[Harmony]`), Unity 예외 `%USERPROFILE%\AppData\LocalLow\Lyrebird Studio\Sixtar Gate STARTRAIL\Player.log`

## 상세 문서 라우팅 (docs/handover/)
> 아래 문서는 매 세션 자동 로드되지 않으므로 해당 작업 전 직접 읽는다.

| 문서 | 내용 | 언제 읽는가 |
|---|---|---|
| [game-and-decompile.md](docs/handover/game-and-decompile.md) | 게임 빌드·검증 이력, UpdateGuard, 덤프·디컴파일 경로 | 빌드 고정, 업데이트 대응, 분석 경로 확인 시 |
| [hooks-summary.md](docs/handover/hooks-summary.md) | 핵심 후킹 타깃·RVA·모듈별 동작 요약 | 훅 수정·추가, 기능별 진입점 파악 시 |
| [rationale.md](docs/handover/rationale.md) | 설계 의도 및 우회 전략 (Rationale) | 우회 전략·아키텍처 원칙 확인 시 |
| [dead-ends.md](docs/handover/dead-ends.md) | 시도했다가 실패한 것들 (Dead Ends) | **코드 수정·새 접근 시도 전 반드시 확인** |
| [build-release-ops.md](docs/handover/build-release-ops.md) | 빌드·CI·sigcheck·릴리스·로그·세이브 백업·배포 규칙 | 릴리스, CI, 트러블슈팅, 로그 분석 시 |
| [docs/README.md](docs/README.md) | 전체 문서 색인 (`00-overview` ~ `90-archive`) | 시스템별 심층 문서 탐색 시 |
| [docs/CURRENT_STATUS.md](docs/CURRENT_STATUS.md) | 현재 프로젝트 상태 및 최근 변경 이력 | 작업 현황 파악 시 |
| [docs/02-systems/HOOK_TABLE.md](docs/02-systems/HOOK_TABLE.md) | 전체 Harmony 훅 목록 | 전체 패치 목록 조회 시 |
| [docs/03-development/HANDOVER_NOTES.md](docs/03-development/HANDOVER_NOTES.md) | 상세 조사 아카이브 및 심층 인수인계 노트 | 과거 조사 경위 상세 확인 시 |
