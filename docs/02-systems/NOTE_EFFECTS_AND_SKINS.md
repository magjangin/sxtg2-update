[한국어](NOTE_EFFECTS_AND_SKINS.md) · [English](../../docs-en/02-systems/NOTE_EFFECTS_AND_SKINS.md) · [日本語](../../docs-ja/02-systems/NOTE_EFFECTS_AND_SKINS.md) · [简体中文](../../docs-zh-CN/02-systems/NOTE_EFFECTS_AND_SKINS.md)

# 노트 효과와 노트 스킨

코드: `Features/NoteEffects.cs`, `CustomNoteSkin.cs`, `RandomNoteSkin.cs`

## 노트 위치 계산 (원본)

`StartrailPatternRenderer.PositioningNote`가 매 프레임·노트마다:

```text
head = (headWeight - weight) * _scrollSpeed * _noteDistanceInterval   → NoteObject.set_HeadPosition
tail = (tailWeight - weight) * _scrollSpeed * _noteDistanceInterval   → NoteObject.set_NoteLength
headWeight <= weight + renderRange 이면 노트를 꺼냄
```

head가 판정선까지 거리라서, head와 tail에 같은 배율을 곱하면 노트 속도는 바뀌어도 판정 시각에는 정확히 0에 닿습니다.

## 속도 카오스

- `set_HeadPosition`, `set_NoteLength` Prefix에서 값에 배율을 곱합니다.
- 배율: 레인별(`PerLane=1`, 같은 레인은 추월 없음) 또는 노트별. 노트별은 풀 재사용 때문에 노트 객체가 아니라 틱 포인터(`Marshal.ReadIntPtr`로 `_tickData` 1회 오프셋 읽기, v2.3.6) 기준으로 기억합니다. 머리·길이 setter 연속 호출용 "직전 값"도 노트별 모드에서는 틱으로 비교합니다(v2.6.5; 전엔 객체 포인터라 노트가 드문 구간에서 재활용된 풀 객체가 이전 노트의 속도를 이어받음).
- 느린 노트가 갑자기 나타나지 않게 `renderRange`를 `1 / 최소배율`만큼 넓힙니다.

## 히든 / 페이드

- head를 renderRange 높이의 %로 바꿔(판정선 0, 출현 끝 100) 노트의 `CanvasGroup.alpha`를 정합니다.
- 롱노트는 내려오는 동안 머리 기준으로 같이 흐려집니다.
- **누르는 롱노트 (v2.13.1):** `PositioningNote`는 머리가 판정선을 지나면 head를 0 아래로 내리지 않아, 롱노트는 끝날 때까지 머리가 0에 붙어 있습니다. 이때부터 페이드 인은 머리로, 히든·페이드 아웃은 꼬리로 재고 더 옅은 쪽을 씁니다(`NoteCoverMath.ComputeHeldAlpha`). 전에는 머리로만 재서 누르는 내내 투명했습니다.
- 꼬리 위치는 `tailImage.anchoredPosition.y`입니다(`set_NoteLength`가 `꼬리 - 머리`로 쓰므로 머리가 0이면 꼬리 그대로, 단타는 0). 한 프레임 전 값이지만 투명도에는 충분해, 가림만 켰을 때 `set_NoteLength` 훅을 붙이지 않는 원칙(v2.4.5)을 지킵니다.

## 훅을 쓸 때만 붙이는 이유

두 setter는 화면의 모든 노트에 대해 매 프레임 불립니다. IL2CPP 디트로 비용 + 래퍼 할당이 있어서,
`StartrailPatternRenderer.Register` Postfix(플레이마다)에서 **필요한 setter만**(`set_HeadPosition`은 속도 카오스·히든·페이드 중 하나라도 켤 때, `set_NoteLength`는 속도 카오스를 켤 때만, v2.4.5) 불필요한 훅을 먼저 해제한 뒤 `HarmonyInstance.Patch`를 시도합니다. `renderRange` 확장은 두 훅이 모두 붙었을 때만 적용하고 `EndPlay()` 시 원복합니다(v2.4.8).

2026-10-30 정리: 레인 배율은 노트 포인터별로 한 번만 찾고, 스크롤 배율은 프레임당 한 번(`NoteEffects.OnFrame`), alpha는 값이 바뀔 때만 씁니다.

## 커스텀 노트 스킨 (`CustomNotes\*.png`)

| 파일 | 적용 |
| --- | --- |
| `Blue.png` | LL / L / R / RR 머리 |
| `Red.png` | LT / RT 머리 |
| `Gate.png` | GATE 머리 (없으면 Blue) |
| `Hold.png`, `BlueHold.png`, `RedHold.png` | 롱노트 몸통 (`bodyImage`, `holdImage`) |
| `Tail.png`, `BlueTail.png`, `RedTail.png` | 롱노트 끝 (`tailImage`) |

PNG는 공유 모드로 읽어 이미지 편집기가 열어 둔 파일도 읽습니다(v2.6.5).

샘플 이미지는 [`note-skins/`](note-skins/)에 있습니다. `blue.png`/`red.png`는 기본 머리 이미지(`Blue.png`/`Red.png`로 이름을 맞춰 `CustomNotes\`에 넣으면 됨)이고, `눈송이`·`왓카`·`컬러풀`은 완성 스킨 예시(레드/블루 한 쌍)입니다.

- **실시간 핫리로드 (v2.4.0~v2.4.8):** 부팅 시 작업 스레드에서 `.png`(정확한 확장자 일치)를 해독하고 스탬프(`HwaStamp.FoldFiles`)를 스냅샷해 둔 뒤, 매 플레이 `PrepareForPlay()`에서 스탬프가 달라졌거나 폴더가 삭제되면 이전 `Sprite`/`Texture2D`를 파괴하고 즉시 다시 로드합니다(로드 성공 시에만 스탬프를 커밋해 일시적 I/O 오류 후 재시도 보장).

훅: `StartrailPatternRenderer.GetNoteObejct(LaneIndex, Transform)` Postfix. 노트 풀이 레인별(`Dictionary<LaneIndex, Queue<NoteObject>>`)이라 lane 인자가 곧 노트 레인입니다.
`NoteObject.SetTickData`는 102개 함수와 코드를 공유해서 쓰면 안 됩니다.

## 랜덤 노트 스킨

- `IngameUIRenderer.notePackage.noteObjects`에 모든 스킨의 노트 프리팹이 `{skin}`(파랑), `{skin}_red`, `{skin}_gate`로 들어 있습니다(11종 + 기본 이펙터 3개 = 36개).
- 레인별 프리팹은 `GetNoteReferance(lane)`가 정합니다. 그 접미사(`""`/`_red`/`_gate`)와 같은 무작위 스킨 프리팹의 head/body/hold/tail `Image`(sprite, type, color, material, preserveAspect)를 복사합니다.
- `GetNoteObejct` Postfix 하나(`CustomNoteSkin`의 스폰 훅)를 커스텀 PNG와 함께 쓰며, 켜면 CustomNotes는 건너뜁니다. 프리팹 Image 값은 플레이마다 목록을 만들 때 한 번 읽어 둡니다(2026-11-14).
- 스킨 목록과 레인별 접미사, `ui.Pointer` 확인은 플레이당 한 번만 실행합니다(v2.4.5).

## 훅 예외 격리 (v2.7.5)

`StartrailPatternRenderer.Register` Postfix와 `SetHeadPosition`·`SetNoteLength` Prefix(노트마다·프레임마다)는 예외를 게임 메서드로 내보내지 않고 첫 번만 `[NoteEffects] 노트 효과 훅 실패` 경고를 남깁니다. 실패하면 그 노트는 게임 원래 위치·길이로 그려집니다(속도 카오스·히든만 빠짐).

## 게임에 이미 있는 것

- **노트 흔들림**: 게임 옵션 `NoteShake` ([EVENTS.md](../04-game-reference/EVENTS.md))
- **서든**: 게임 옵션 "실링 다운"
