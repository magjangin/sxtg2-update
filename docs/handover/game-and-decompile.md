# Sixtar Gate STARTRAIL-unity-il2cpp — 대상 게임 정보 & 디컴파일/분석 경로

> `AGENTS.md`에서 분리한 상세 문서입니다 (내용 무손실, 상대 링크는 `../`·`../../` 기준). 허브: [AGENTS.md](../../AGENTS.md)
> 상세 이력·시스템별 설명은 [`docs/README.md`](../README.md), 현재 상태는 [`docs/CURRENT_STATUS.md`](../CURRENT_STATUS.md), 상세 조사 아카이브는 [`docs/03-development/HANDOVER_NOTES.md`](../03-development/HANDOVER_NOTES.md)를 참조하세요.

## 1. 대상 게임 정보 & 버전 고정
- **게임명:** Sixtar Gate: STARTRAIL (`Steam AppID: 1802720`)
- **Steam Build ID:** `27780741` (2026-12-30 업데이트. 모드가 쓰는 함수 425개와 메타데이터가 이전 빌드와 같음. 이전 기준: `26945073`(게임 내 표기 `Release 1 (1028)`), `26455233`, `26218612`)
  - 2026-11-30 실기 검증 완료: `tools/version_diff/check_update.ps1` 메타데이터 차이 0·`slices/` 425/425 함수 동일·`tools/sigcheck` 119/119 통과, 패치 123개 모두 적용·커스텀 곡(`il vento d'oro`, `AutoPlay=True`) 결과 화면(`Result`)까지 예외 0건(`Player.log`·`Latest.log`) 확인 및 `UpdateGuard.VerifiedBuilds` 등록 완료.
  - `.acf` `AutoUpdateBehavior=0`으로 자동 업데이트 미차단. 업데이트 시 `tools/version_diff/check_update.ps1`로 `cpp2il_out`·`slices/` diff와 패치 시그니처 대조(`tools/sigcheck`)를 확인.
  - Steam이 새 빌드 적용을 기다리는 중이면(`TargetBuildID` ≠ `buildid`, 또는 `StateFlags` 업데이트 필요·진행 비트 — v2.10.3부터 일시 중지·내려받기·적용 중도 포함) 부팅 로그에 `[UpdateGuard] Steam이 게임 업데이트(빌드 N)를 기다리고 있습니다`가 뜬다(v2.6.8, `Managers/SteamManifest.cs`). `StateFlags`에 파일 누락·손상 비트(32/128)가 있으면 다음 실행·검증 때 최신 빌드로 바뀔 수 있다는 경고도 뜬다(v2.10.3) — 그때는 게임 폴더부터 백업.
- **Unity 버전:** `2022.3.50f1` (IL2CPP 메타데이터 `v31` / 31.1)
- **모드 로더:** MelonLoader 0.7.5 (.NET 6 런타임. 0.7.3도 확인됨)

## 2. 런타임 백엔드 & 디컴파일/분석 경로
- **런타임 백엔드:** Unity IL2CPP (x64)
- **메타데이터 덤프:** `il2cpp_dump/` (`dump.cs`, `script.json`, `il2cpp.h`, `DummyDll/`) — `Il2CppDumper`
- **Cpp2IL DummyDll:** `cpp2il_out/` (93개 DLL, `--skip-analysis`, 빌드 `26218612`/`26455233`/`26945073` 공용 기준)
- **ilspycmd 스켈레톤:** `src_dummy/` (2,039개 `.cs` 파일)
- **Interop 어셈블리:** `{GameDir}\MelonLoader\Il2CppAssemblies\` (`Assembly-CSharp.dll` 등)
