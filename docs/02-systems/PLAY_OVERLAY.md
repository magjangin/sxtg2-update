[한국어](PLAY_OVERLAY.md) · [English](../../docs-en/02-systems/PLAY_OVERLAY.md) · [日本語](../../docs-ja/02-systems/PLAY_OVERLAY.md) · [简体中文](../../docs-zh-CN/02-systems/PLAY_OVERLAY.md)

# 판정바와 키뷰어 오버레이

코드: `Features/Overlay.cs`, `JudgmentBar.cs`, `KeyViewer.cs`, `PauseWatch.cs`, `CustomMarathon.Draw`

## 왜 uGUI인가

이 게임 빌드에서 IMGUI 그리기(`GUI.DrawTexture`, `GUI.Label`, `GUIStyle(GUIStyle)`)가 빠져 있어 `Method unstripping failed`가 매 프레임 납니다.
그래서 `Canvas`(ScreenSpaceOverlay, sortingOrder 32000) 하나에 `Image`/`Text`를 풀링해 즉시모드처럼 씁니다.

```text
Overlay.Begin()           캔버스 생존·화면 크기·캔버스 배율은 30프레임마다만 읽음(2026-11-23)
Overlay.Rect(Box, Color, Sprite?)
Overlay.Label(Box, text, Color, size, anchor, outline)
Overlay.End()             이번에 안 쓴 풀 객체 숨기기, 그리기 순서 맞추기
```

좌표 `Box`는 IMGUI처럼 왼쪽 위 원점, 화면 픽셀입니다.

## 성능 원칙 (2026-10-30)

이 인터롭 빌드에서는 `new Rect(...)`, `rect.x`, `Mathf.Clamp01`, `new Color(r,g,b,a)`, `Color.white`, `Rect ==` 같은 **Unity 값 형식 헬퍼가 전부 네이티브 호출**(`il2cpp_runtime_invoke`)이고 결과를 박싱합니다. 오버레이가 이걸 프레임마다 수백 번 하고 있었습니다.

| 바꾼 것 | 방법 |
| --- | --- |
| 좌표 계산 | 관리 코드 `Box` record struct, `MathF` |
| 색 만들기 | `Overlay.Rgba(r,g,b,a)` = `new Color { r = … }` (필드 초기화는 순수 관리 코드) |
| 풀 객체 갱신 | 각 객체가 위치·색·스프라이트·글자·크기·정렬·외곽선·활성 상태(`Item.Go` 캐시)를 관리 코드로 기억, 바뀔 때만 IL2CPP 호출 |
| 그리기 순서 | `Item.SiblingOrder` 단조 증가 순서만 검사해 역전된 요소만 `SetAsLastSibling` (틱 추가/만료마다 발생하던 전체 재정렬·캔버스 재빌드 제거, v2.4.5) |
| 판정바 모양 텍스처 | 픽셀당 `SetPixel` 대신 RGBA 배열 한 번 업로드 |
| 판정바 글자 | 그릴 때 한 번 지연 생성하고 재사용(2026-11-23) |
| Unity 객체 null 비교 | Rect/Label마다의 `_root == null`(IL2CPP `op_Equality`)을 관리 플래그 `_ready`로. 30프레임마다 캔버스·파괴된 폰트(재해석 시 기존 `Text` 풀에 전파)를 확인하고, `HideAll()`은 매 프레임 경로가 아니라 파괴된 캔버스를 확인(v2.3.5, v2.4.5, v2.4.8) |
| 외곽선 | 풀 객체가 외곽선 없음 → 있음으로 재사용될 때도 `effectColor` 알파를 갱신(v2.3.5) |
| 마라톤 배너 글자 | 남은 초가 바뀔 때만 다시 만듦 |

**그리기 순서가 왜 중요한가:** 풀 객체를 호출 순서대로 재사용하면 형제 순서(=렌더 순서)와 어긋나서, 나중에 생긴 반투명 키 상자가 키 글자를 덮어 글자가 회색↔흰색으로 깜빡였습니다. 또한 `Core.OnLateUpdate`에서 `KeyViewer.Draw()`(고정 35개 `Image` 풀)를 `JudgmentBar.Draw(now)`보다 먼저 그려 판정바 틱 추가/만료가 키뷰어 풀 인덱스와 캐시를 밀지 않도록 합니다(v2.4.3).

## 판정바

- 판정은 `JudgeProcessor.OnNoteJudged` 구독으로 받습니다. 롱노트는 머리 틱(`TickJudgeList.Count == 1`)만 씁니다.
- 판정 범위는 세션 시작 때 `JudgeRange._timings`에서 읽습니다(기본 36/85/136/187ms).
- 점은 1.5초 동안 서서히 사라집니다. 만료 틱은 활성 인덱스를 전진시키고 16개 이상 쌓였을 때 일괄 정리하며(`Array.Copy` 최소화), `ShapeCache` 정리는 `Reset()` 시 `Overlay.InvalidateSpriteCache()`와 함께 수행하고 `Overlay.MakeSprite(tex)` 실패 시 `Texture2D`를 즉시 파괴합니다. `-0.0f` 부호 비트를 제거해 AutoPlay 0 ms에서도 `"+0.0 ms"`로 표시합니다(v2.4.8).

## 키뷰어

- 눌림 상태: `JudgeProcessor.SetPressedState(int lane, bool)` Postfix. 레인 순서 LL, L, R, RR, Gate, LT, RT.
- 표시 순서: Solar `LT LL L GATE R RR RT`, Lunar `LL L GATE R RR`.
- 키 이름: 리뉴얼 입력 모듈 `InputListenerForUnityNewInputSystem._sixtarInputAction`의 `PlayAction` 바인딩. 없으면 구버전 `InputListener`, 그것도 없으면 약 2초 재시도 후 레인 이름.
  - 재시도는 10프레임마다 (`FindObjectOfType`이 무거워서).
- 칸 이름 축약(`KeyLabel`, v2.6.5): 첫 바인딩만, 4글자(문자 요소 단위). `GetBindingDisplayString` 옵션 0은 짧은 표시 이름이 있으면 그것을 주므로 `Left Shift`·`LShift` 둘 다 `LSFT`. 넘패드는 `Numpad 4`/`Num 4` → `N4`, `Numpad Enter` → `NENT`(전엔 모두 `NUMP`로 구분 불가), `Enter` → `ENT`, `Page Down` → `PGDN`, 마우스 `Left Button` → `LMB`. 실기 로그로 확인된 형식은 기본 키(`D F J K SPC S L`)뿐이라 나머지 형식은 실기 미확인.
- 리뉴얼 플레이 씬에는 구버전 `InputListener`가 없습니다(실측).

## 숨기기

`OnSceneWasLoaded`에서 씬이 `Renewal_Play`가 아니면 `PlayAssist.EndPlay()` → `Overlay.HideAll()`로 풀 객체를 즉시 비활성화하고, 마라톤 결과 배너도 없을 때는 `OnLateUpdate` 초입에서 바로 반환해 비플레이 씬에서 IL2CPP 호출이 일어나지 않습니다. 마라톤 결과 화면에서 Esc로 중단할 때도 `Overlay.HideAll()`을 불러 배너를 즉시 내립니다. 일시정지 메뉴가 열려 있는 동안(`PauseWatch.IsPaused`, `CommonPauseProcessor._pauseTime >= 0`)에도 판정바·키뷰어를 숨겨 메뉴를 가리지 않습니다(`_processorObj` 관리 참조 보관으로 조기 GC 방지).

## 판정바 모양 스프라이트 실패 (v2.7.6)

캡슐·마름모 모양(`JudgmentBarShape`·`JudgmentBarRangeShape` 1·2)은 순수 모듈 `Features/ShapeMask.cs`가 흰색 RGBA 마스크를 만들고(`ShapeMaskTests`), 원시 업로드(`MediaOverrideManager.TextureFromRgba`)로 스프라이트를 만듭니다. 한 크기에서 업로드·`Sprite.Create`가 실패하면 그 크기는 이번 플레이 동안 사각형으로 그리고(`ShapeFailed`, 플레이마다 비움) 다시 시도하지 않습니다. 전에는 실패를 기억하지 않아 매 프레임 모양마다 `w*h*4`바이트(300×24면 28KB) 버퍼를 다시 만들고 업로드를 재시도하며 경고를 남겼고, `Sprite.Create` 예외는 판정바 전체를 그리지 못하게 했습니다.
