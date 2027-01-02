[한국어](CONFIG_REFERENCE.md) · [English](../../docs-en/01-user-guide/CONFIG_REFERENCE.md) · [日本語](../../docs-ja/01-user-guide/CONFIG_REFERENCE.md) · [简体中文](../../docs-zh-CN/01-user-guide/CONFIG_REFERENCE.md)

# 설정 파일 (`SaveCustomKey\config.txt`)

- sxtg2와 같은 `키=값` 형식입니다. `#` 또는 `//`로 시작하는 줄은 주석입니다.
- 값 뒤에 한 칸 띄우고 `#`·`//` 메모를 붙여도 됩니다(`Hidden=30 # 연습용`, v2.6.6). 값 맨 앞의 `#`는 색(`#26BFD9D9`)으로 읽습니다. 전에는 메모까지 값으로 읽어 기본값으로 돌아갔습니다. 실행할 때 0으로 돌아가는 도전 옵션도 메모는 남깁니다.
- 저장하면 **다음 곡부터** 적용됩니다(플레이 씬에 들어갈 때 파일 수정 시각·파일 크기를 보고 다시 읽음). 게임을 다시 켤 필요 없습니다.
  - `SkipAttendancePopup`은 모드 선택 화면에 들어갈 때 읽습니다.
- 켜기/끄기 값: `1/0`, `true/false`, `on/off`, `yes/no`, `켜짐/꺼짐`, `사용/미사용`, `활성화/비활성화` 등.
- 게임 중 파일을 고쳐 저장하면 다음 플레이 진입 때 다시 읽습니다. 저장하는 순간 파일이 잠겨 읽기에 실패해도 다음 확인 때 다시 시도합니다(2026-11-20 전에는 그 변경이 다음 저장까지 무시됐음).
- 키 이름은 대소문자를 가리지 않습니다. 템플릿에 없는 키(오타 등)는 무시되고, 다시 읽을 때 `Latest.log`에 `[Config] 알 수 없는 설정 키 'AutoPaly' — 무시됨 ('AutoPlay'의 오타?)`처럼 경고합니다(v2.11.63, 비슷한 키가 없으면 제안 없이). 전에는 경고 없이 기본값으로 동작했습니다.
- 파일 형식 버전은 `ConfigVersion`입니다(현재 7). 옛 버전 파일을 넣으면 값은 살린 채 새 템플릿으로 다시 쓰고, 원래 파일은 `config.txt.bak`으로 남깁니다.

## [플레이]

| 키 | 기본 | 설명 |
| --- | --- | --- |
| `AutoPlay` | 0 | 게임 내장 오토 판정(`IsAutoJudge`)을 켬 |
| `AllPerfect` | 0 | 모든 판정 틱을 BLUESTAR로. 원래 미스였던 틱은 레인 불빛 없이 |
| `BlockSave` | 1 | 로컬 기록 저장 차단. 커스텀 곡 / AutoPlay / AllPerfect / MaxScore 변경 중에는 이 값과 무관하게 항상 차단 |
| `MaxScore` | 1000000 | 만점 기준값. 점수를 이 비율로 늘이거나 줄임(상한 10억, 0 이하·비정상 값은 `1000000`으로 보정) |
| `ScoreInvertCountdown` | 1 | 게임 옵션 "점수 반전"을 켰을 때: 1 = 얻은 점수만큼 줄어 곡 끝에 0, 0 = 게임 원래 방식(잃은 점수만 빠짐) |

## [판정바]

| 키 | 기본 | 설명 |
| --- | --- | --- |
| `EnableJudgmentBar` | 1 | 판정바 표시 |
| `JudgmentBarVertical` | 1 | 1 = 세로, 0 = 가로 |
| `JudgmentBarShape` | 0 | 0 사각, 1 알약, 2 다이아몬드 |
| `JudgmentBarRangeShape` | -1 | 안쪽 판정 범위 상자 모양. -1 = 판정바 모양 따라감 |
| `JudgmentBarSide` | Center | `Left` / `Right` / `Center` (세로는 왼쪽, 가로는 정중앙이 기본). 그 밖의 값은 경고 후 `Center`(v2.6.6) |

방금 난 판정은 0.12초 동안 밝고 길게 보인 뒤 등급 색으로 돌아옵니다(v2.15.0). 위치는 움직이지 않습니다.

## [키뷰어]

| 키 | 기본 | 설명 |
| --- | --- | --- |
| `EnableKeyViewer` | 1 | 키뷰어 표시 |
| `KeyViewerPressedColor` | `#26BFD9D9` | 일반 키 눌렀을 때 |
| `KeyViewerNormalColor` | `#141414A6` | 안 눌렀을 때 |
| `KeyViewerGatePressedColor` | `#FF4081E6` | GATE 키 눌렀을 때 |

누르면 바로 켜지고, 떼면 바로 어두워진 뒤 남은 빛이 0.12초 동안 빠집니다(v2.15.0).

색 형식: `#RRGGBB`, `#RRGGBBAA`, `R,G,B,A`(0~1 또는 0~255), 색 이름(시안, 마젠타, 노랑, 빨강, 파랑, 초록, 흰색, 검정, 주황, 보라, 분홍, 하늘, 민트 / 영어 이름).

## [노트 속도 카오스]

| 키 | 기본 | 설명 |
| --- | --- | --- |
| `NoteSpeedChaos` | 0 | 노트마다 낙하 속도를 다르게 (판정 영향 없음) |
| `NoteSpeedChaosMin` | 0.6 | 최소 배율 |
| `NoteSpeedChaosMax` | 1.8 | 최대 배율 |
| `NoteSpeedChaosPerLane` | 1 | 1 = 레인마다 다름(같은 레인은 순서 유지), 0 = 노트마다 다름 |

## [커스텀 노트 스킨]

| 키 | 기본 | 설명 |
| --- | --- | --- |
| `CustomNotes` | 1 | `CustomNotes\*.png`로 노트 모양 바꾸기 |
| `RandomNoteSkin` | 0 | 노트마다 게임 내 노트 스킨을 무작위로. 켜면 CustomNotes는 안 씀 |

## [히든] / [페이드 인·아웃]

판정선 = 0%, 노트가 나오는 화면 끝 = 100%. **게임을 켤 때마다 `Hidden`, `FadeIn`, `FadeOut`은 0으로 돌아갑니다**(위치·길이는 남음).

| 키 | 기본 | 설명 |
| --- | --- | --- |
| `Hidden` | 0 | 판정선 쪽을 가릴 비율(%), 0 = 끔 |
| `LaneCoverSoftness` | 24 | 경계 흐림 폭(픽셀) |
| `FadeIn` | 0 | 내려오는 노트가 서서히 나타남 |
| `FadeInStart` / `FadeInLength` | 100 / 20 | 나타나기 시작하는 위치 / 그 길이 |
| `FadeOut` | 0 | 판정선 가까이서 서서히 사라짐 |
| `FadeOutStart` / `FadeOutLength` | 20 / 20 | 사라지기 시작하는 위치 / 그 길이 |

누르고 있는 롱노트는 끝부분이 가려지는 구간에 들어올 때까지 계속 보입니다(v2.13.1).

## [커스텀 곡 마라톤]

| 키 | 기본 | 설명 |
| --- | --- | --- |
| `CustomMarathon` | 0 | 커스텀 곡 하나를 시작하면, 결과창 Enter마다 아직 안 친 커스텀 곡이 무작위로 이어짐. Esc = 중단 |
| `CustomMarathonAutoNext` | 0 | 결과창에서 몇 초 뒤 자동으로 다음 곡 (0 = Enter만) |

## [화면]

| 키 | 기본 | 설명 |
| --- | --- | --- |
| `SkipAttendancePopup` | 1 | 모드 선택 화면의 출석 보상 창을 자동으로 안 띄움. 보상은 안 받은 채로 남음 |

## [진단]

| 키 | 기본 | 설명 |
| --- | --- | --- |
| `DebugLog` | 0 | 곡 선택·자켓·음원·일시정지(`[Pause]`)처럼 자주 일어나는 일도 로그에 남김 |
| `SmokeTest` | 0 | 무인 점검. 1로 두고 게임을 켜면 소리 없이 커스텀 곡 하나를 자동 연주해 결과 화면까지 가 보고 로그에 `[SmokeTest] PASS`/`FAIL`을 남김. 기록은 저장되지 않음. 다 보았으면 0으로 되돌릴 것(게임을 켤 때만 읽음) |

## 모드에서 다루지 않는 sxtg2 키

게임에 이미 있는 기능이거나 빠진 키입니다. 파일에 있어도 무시합니다.

| sxtg2 키 | 대신 쓸 것 |
| --- | --- |
| `NoteSway` | 게임 옵션 "노트 흔들림" (`NoteShake`, [EVENTS.md](../04-game-reference/EVENTS.md)) |
| `Sudden` | 게임 옵션 "실링 다운" |
| `LaneCoverDebug` | 없음 |
