[한국어](README.md) · [English](../docs-en/README.md) · [日本語](../docs-ja/README.md) · [简体中文](../docs-zh-CN/README.md)

# SixtarGateMod 문서

Sixtar Gate: STARTRAIL(Unity IL2CPP)용 MelonLoader 모드 **SixtarGateMod** 문서 모음입니다.
Mono 시절 모드 `sxtg2`의 문서 구성(`sxtg2 커스텀 리드미`)을 따라 나눴습니다.

기준 시점: 2027-01-01, Steam Build `27780741` (v2.18.15), 모드 소스 `mod/`.

## 먼저 볼 문서

| 문서 | 내용 |
| --- | --- |
| [01-user-guide/FAQ.md](01-user-guide/FAQ.md) | **자주 묻는 질문** (올 퍼펙트 불빛, 난이도, DLC 스킨, 결과 화면 시이, 모드 설명 등) |
| [CURRENT_STATUS.md](CURRENT_STATUS.md) | 지금 되는 것 / 실기 확인 여부 / 최근 변경 |
| [00-overview/PROJECT_OVERVIEW.md](00-overview/PROJECT_OVERVIEW.md) | 이 모드가 하는 일 한눈에 보기 |
| [01-user-guide/INSTALL_AND_LAYOUT.md](01-user-guide/INSTALL_AND_LAYOUT.md) | 설치, `hwa` 폴더 배치 |
| [01-user-guide/CONFIG_REFERENCE.md](01-user-guide/CONFIG_REFERENCE.md) | `config.txt` 모든 키 |
| [04-game-reference/MODE_SELECT.md](04-game-reference/MODE_SELECT.md) | 게임의 모드 선택 화면 설명 |
| [03-development/IL2CPP_PITFALLS.md](03-development/IL2CPP_PITFALLS.md) | 코드 고치기 전에 꼭 읽을 함정 목록 |

## 폴더 구조

```text
docs/
├── README.md               ← 지금 이 문서
├── CURRENT_STATUS.md
├── 00-overview/            # 개요, 구조, 데이터 흐름, 용어
├── 01-user-guide/          # FAQ, 설치·폴더 배치, 설정 키, 문제 해결
├── 02-systems/             # 기능별 동작 원리 (훅 대상, 이유)
├── 03-development/         # 코드 구조, 빌드·배포, IL2CPP 함정, 분석 방법, 디버깅
├── 04-game-reference/      # 게임 자체 정보 (모드, 결과 연출, 스킨, DLC, 난이도, 이벤트)
├── handover/               # AGENTS.md에서 분리한 빌드·훅·설계 의도·실패 이력·운영 상세 문서
└── 90-archive/             # 초기 분석 메모 (최신 아님)
```

## 전체 목록

**00-overview**
- [PROJECT_OVERVIEW.md](00-overview/PROJECT_OVERVIEW.md): 목표, 기능 목록, 게임 버전
- [ARCHITECTURE.md](00-overview/ARCHITECTURE.md): 모듈 구성과 Harmony 적용 방식
- [DATA_FLOW.md](00-overview/DATA_FLOW.md): 곡 선택부터 결과까지 흐름도
- [GLOSSARY.md](00-overview/GLOSSARY.md): 용어집

**01-user-guide**
- [FAQ.md](01-user-guide/FAQ.md): 자주 묻는 질문
- [INSTALL_AND_LAYOUT.md](01-user-guide/INSTALL_AND_LAYOUT.md)
- [CONFIG_REFERENCE.md](01-user-guide/CONFIG_REFERENCE.md)
- [TROUBLESHOOTING.md](01-user-guide/TROUBLESHOOTING.md)

**02-systems**
- [CUSTOM_TRACKS.md](02-systems/CUSTOM_TRACKS.md): CUSTOM 탭, 트랙 데이터 복제, 곡 선택 보정
- [BMS_CONVERSION.md](02-systems/BMS_CONVERSION.md): sxtg2 BMS → 게임 BMS, 3자리 차트
- [PLAY_PIPELINE.md](02-systems/PLAY_PIPELINE.md): 플레이 씬 진입, 차트 주입, 곡 종료 시점
- [AUDIO_SYSTEM.md](02-systems/AUDIO_SYSTEM.md): FMOD Core 스트림, 프리뷰, 볼륨
- [MEDIA_SYSTEM.md](02-systems/MEDIA_SYSTEM.md): 자켓, 목록 썸네일, BGA
- [PLAY_ASSIST.md](02-systems/PLAY_ASSIST.md): 오토, 올 퍼펙트, 점수, 기록 차단
- [PLAY_OVERLAY.md](02-systems/PLAY_OVERLAY.md): 판정바, 키뷰어, 일시정지 숨김
- [NOTE_EFFECTS_AND_SKINS.md](02-systems/NOTE_EFFECTS_AND_SKINS.md): 속도 카오스, 히든/페이드, 노트 스킨
- [OFFLINE_AND_UNLOCK.md](02-systems/OFFLINE_AND_UNLOCK.md): 서버 차단, 해금, 출석 창
- [HOOK_TABLE.md](02-systems/HOOK_TABLE.md): 훅 전체 표 (RVA, 종류, 파일)

**03-development**
- [CODE_STRUCTURE.md](03-development/CODE_STRUCTURE.md)
- [BUILD_AND_DEPLOY.md](03-development/BUILD_AND_DEPLOY.md)
- [IL2CPP_PITFALLS.md](03-development/IL2CPP_PITFALLS.md)
- [REVERSE_ENGINEERING.md](03-development/REVERSE_ENGINEERING.md)
- [DEBUGGING_GUIDE.md](03-development/DEBUGGING_GUIDE.md)
- [HANDOVER_NOTES.md](03-development/HANDOVER_NOTES.md): 상세 기술 조사·오프셋·실패 이력 아카이브
- [PROGRESS.md](../PROGRESS.md): 초기 단계별 작업 이력(날짜 기준 상태라 지금 상태는 `CURRENT_STATUS.md`)
- [AUDIT_2026-11-09.md](03-development/AUDIT_2026-11-09.md): 감사 기록 — 중국어 메타데이터 제약, 업데이트 내성의 남은 구멍, 문서 정정 목록
- [REVIEW_2026-11-10.md](03-development/REVIEW_2026-11-10.md): 코드 리뷰 — 실행 중 ICF 검사(`IcfScanner`), 버그 7건, 병목, 실기 검증 결과
- [REVIEW_2026-11-12.md](03-development/REVIEW_2026-11-12.md): 코드 리뷰 — 람다 찾기 강화(바깥 형식 람다, 레지스터 추적 기계어 대조 `NativeLambdaScan`, 사전 검증), 오프라인 시험 `tools/lambdascan`, 실기 부팅 3회
- [REVIEW_2026-11-14.md](03-development/REVIEW_2026-11-14.md): 코드 리뷰 — 부팅 병목 실측, 람다 기계어 대조를 명령 단위로(`X64Decoder`, capstone 대조), `FindMethodInType` 사전 편입, 사전 JIT 검사(`PatchPreflight`), 실기 부팅 2회
- [REVIEW_2026-11-15.md](03-development/REVIEW_2026-11-15.md): 코드 리뷰 — 부팅 메인 스레드 비용(모듈 열거, hwa 스캔·노트 스킨 해독을 작업 스레드로), 판정바 끈 플레이의 누적, 레거시 훅 정적 호출 분석(`xrefs.py`, 유지 결정)
- [REVIEW_2026-11-16.md](03-development/REVIEW_2026-11-16.md): 코드 리뷰 — 업데이트 지문 비교(메타데이터·UnityPlayer 크기), 부팅 끝 점검 결과 한 줄, `BuildFingerprint` 오프라인 시험
- [REVIEW_2026-11-18.md](03-development/REVIEW_2026-11-18.md): 코드 리뷰 — 크기가 같은 변경 감지(PE 링크 시각, 메타데이터 버전·헤더 해시), 커스텀 곡 결과 화면 도달 시 실기 확인 자동 기록(`verifiedPlay`)
- [REVIEW_2026-11-19.md](03-development/REVIEW_2026-11-19.md): 코드 리뷰 — 패치 인자 ↔ 훅 대상 시그니처 대조(`PatchSignatureCheck`), 오버로드 생김 대응, 오프라인 대조 도구 `tools/sigcheck`
- [REVIEW_2026-11-22.md](03-development/REVIEW_2026-11-22.md): 빈 `catch` 12곳 정리, `PngDecoder` 픽셀 상한, 테스트 71건(PNG·AtomicFile·소스 규칙), v2.3.1
- [REVIEW_2026-11-23.md](03-development/REVIEW_2026-11-23.md): 인자 형식을 지정한 훅 대상의 시그니처 변경 대체 해석(`PickChangedSignature`), 대체 해석 시 점검 결과 경고, 매 프레임·매 노트 Unity null 비교 제거, 테스트 74건, v2.3.2 / 추가 점검: 로더 버전 지문, CUSTOM 대소문자 무시 비교, 테스트 77건, v2.3.3
- [REVIEW_2026-11-24.md](03-development/REVIEW_2026-11-24.md): `hwa\` 증분 재스캔, 자켓 교체 재시작 없이 반영, v2.3.4 / 2차 전 파일 심층 감사(업데이트 내성·병목·버그·문서 현행화, 테스트 94건), v2.3.5
- [REVIEW_2026-11-25.md](03-development/REVIEW_2026-11-25.md): 3차 전 파일 감사 — 커스텀 곡 경로 패치가 반쪽이면 CUSTOM 탭 숨김, 노트 위치 훅 래퍼 할당 제거, 페이드 중 볼륨 호출 제거, 테스트 95건, v2.3.6 / 6장 2차 점검 — 판정바 모양 실패 캐시, 자켓 이중 해독 제거, 랜덤 노트 스킨 setter 축소, 기증 곡 선택 내성, v2.3.7
- [REVIEW_2026-11-26.md](03-development/REVIEW_2026-11-26.md): 관리자 점검 — hwa 폴더 지문 불일치와 `MaxScore` 넘침 수정, 메타데이터 정규화 Fast-Path, v2.3.8~v2.3.9
- [REVIEW_2026-11-27.md](03-development/REVIEW_2026-11-27.md): 심층 최적화 — 판정바 메모리 복사 제거, BMS 최대 해상도 3072 가드, CJK 인코딩 캐싱, 필드 주입 대소문자 내성, 커스텀 노트 핫리로드, 테스트 111건, v2.4.0
- [REVIEW_2026-12-01.md](03-development/REVIEW_2026-12-01.md): 2026-12-01 전수 감사 — 패치 인프라·정적 도구(v2.4.4), 런타임 핫패스·상태 머신(v2.4.5), 로더·도구·문서 정합성(v2.4.6)
- [REVIEW_2026-12-02.md](03-development/REVIEW_2026-12-02.md): 2026-12-02 5회 연속 감사 및 개선 (v2.4.7 ~ v2.5.1)
- [REVIEW_2026-12-05.md](03-development/REVIEW_2026-12-05.md): 2026-12-05 전수 감사 및 오프라인 보존(Steam Cloud/DLC)·패치 인프라·도구·테스트(184건) 보강 (v2.6.0)
- [REVIEW_2026-12-06.md](03-development/REVIEW_2026-12-06.md): 2026-12-06 10회 연속 감사 (v2.6.1 ~ v2.7.0) — 회차별 장
- [REVIEW_2026-12-06_2.md](03-development/REVIEW_2026-12-06_2.md): 2026-12-06~07 2차 10회 연속 감사 (v2.7.1 ~ v2.8.0) — 11~20장, 끝에 총괄
- [REVIEW_2026-12-07.md](03-development/REVIEW_2026-12-07.md): 2026-12-07 3차 10회 연속 감사 (v2.8.1 ~ v2.9.0) — 21~30장, 끝에 총괄
- [REVIEW_2026-12-09.md](03-development/REVIEW_2026-12-09.md): 2026-12-09 4차 10회 연속 감사 (v2.9.1 ~ v2.10.0) — 31~40장, 끝에 총괄
- [REVIEW_2026-12-10.md](03-development/REVIEW_2026-12-10.md): 2026-12-10 5차 10회 연속 감사 (v2.10.1 ~ v2.11.0) — 41~50장, 끝에 총괄
- [REVIEW_2026-12-12.md](03-development/REVIEW_2026-12-12.md): 2026-12-12 15회 연속 감사 (v2.11.35 ~ v2.11.49)와 후속(v2.11.50, 100차 v2.11.51) — 85~100장, 회차 공통 절차·후보 탐색 방법 (51~84차는 CHANGELOG에만)
- [REVIEW_2026-12-14.md](03-development/REVIEW_2026-12-14.md): 2026-12-14 15회 연속 감사 (v2.11.52 ~ v2.11.66) — 101~115장
- [REVIEW_2026-12-16.md](03-development/REVIEW_2026-12-16.md): 2026-12-16 20회 연속 감사 (v2.12.0 ~ v2.12.19) — 116~135장
- [REVIEW_2026-12-17.md](03-development/REVIEW_2026-12-17.md): 2026-12-17 풀코스 5회 반복 (v2.12.19 → v2.12.20) — 136~140장

**handover**
- [game-and-decompile.md](handover/game-and-decompile.md): 게임 빌드·검증 이력, UpdateGuard, 덤프·디컴파일 경로
- [hooks-summary.md](handover/hooks-summary.md): 핵심 후킹 타깃·RVA·모듈별 동작 요약
- [rationale.md](handover/rationale.md): 설계 의도 및 우회 전략 (Rationale)
- [dead-ends.md](handover/dead-ends.md): 시도했다가 실패한 것들 (Dead Ends)
- [build-release-ops.md](handover/build-release-ops.md): 빌드·CI·sigcheck·릴리스·로그·세이브 백업·배포 규칙

**04-game-reference**
- [MODE_SELECT.md](04-game-reference/MODE_SELECT.md): 모드 7종과 테마 8종
- [RESULT_ANIMATIONS.md](04-game-reference/RESULT_ANIMATIONS.md): 결과 화면 시이(Shii) 연출과 특수 곡
- [SKINS.md](04-game-reference/SKINS.md): 기어/노트 스킨 짝
- [DLC.md](04-game-reference/DLC.md): DLC 11종 구성
- [DIFFICULTIES.md](04-game-reference/DIFFICULTIES.md): 난이도 5단계와 Starlight
- [EVENTS.md](04-game-reference/EVENTS.md): 만우절 흔적, 게임 내장 노트 흔들림

**90-archive**
- [hooks_initial_candidates.md](90-archive/hooks_initial_candidates.md): 프로젝트 초기 후킹 후보 메모

## 문서 신뢰도

- 기술 인수인계의 원본은 저장소 루트의 [AGENTS.md](../AGENTS.md)입니다. 이 폴더는 그 내용을 주제별로 풀어 쓴 것입니다. 둘이 다르면 AGENTS.md와 코드를 믿으세요.
- 게임 데이터에서 읽은 값(스킨, 모드, 결과 연출)은 `sharedassets0.assets`, `level5~12`, `contents_assets_all_*.bundle`을 UnityPy로 직접 읽어 확인했습니다. 읽는 방법은 [REVERSE_ENGINEERING.md](03-development/REVERSE_ENGINEERING.md)에 있습니다.
- "실기 미확인" 표시가 붙은 기능은 빌드·배포만 했고 게임에서 직접 보지 않은 것입니다.
