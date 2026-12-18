[한국어](IL2CPP_PITFALLS.md) · [English](../../docs-en/03-development/IL2CPP_PITFALLS.md) · [日本語](../../docs-ja/03-development/IL2CPP_PITFALLS.md) · [简体中文](../../docs-zh-CN/03-development/IL2CPP_PITFALLS.md)

# IL2CPP 함정 목록

코드를 고치기 전에 읽으세요. 전부 이 프로젝트에서 실제로 밟은 것입니다.

## 1. 동일 코드 접기 (ICF)

내용이 같은 함수들이 네이티브 주소 하나를 공유합니다. 그 주소를 패치하면 **모든 공유 함수**에서 Postfix가 돌고, 엉뚱한 클래스의 `this`로 필드를 읽어 크래시나 오작동이 납니다.

확인법:

```python
import json, collections
d = json.load(open('il2cpp_dump/script.json', encoding='utf-8'))
c = collections.Counter(m['Address'] for m in d['ScriptMethod'])
print(c[0x6772E0])   # 1이면 안전
```

실제 사례: `NoteObject.SetTickData`(102개), `JudgeProcessor.set_IsAutoJudge`(44개), `FinishProcessor.set_TrackEndTiming`(11개), `TrackInfoViewerModule._Set_b__3_1`(11개), `BackgroundUIProcessor.<Initialize>b__1`, `NoteJudgedObserver.Notify`(입력 이벤트와 공유).
작은 getter/setter, 빈 함수, 람다는 거의 다 공유된다고 보면 됩니다. 목록은 [HOOK_TABLE.md](../02-systems/HOOK_TABLE.md).

**실행 중 자동 검사 (2026-11-10, `Managers/IcfScanner.cs`):** 부팅 때 IL2CPP 런타임의 모든 메서드(이 빌드 111,731개, 약 30ms)를 훑어
훅 대상 주소의 공유 개수를 세고, 허용치(기본 1)를 넘는 패치는 건너뜁니다. 의도적으로 공유하는 대상은 패치 클래스에
`[IcfShared(n, "이유")]`를 붙입니다. 결과는 `UserData/SixtarGateMod.IcfCounts.txt`에 저장되므로 업데이트 직후 이 파일을 열면
대상별 공유 개수와 공유 메서드 이름이 보입니다. 단, 제네릭 인스턴스 코드는 세지 않으므로 새 대상을 고를 때는 위 script.json 확인도 하세요.

## 2. Unity 값 형식 헬퍼는 네이티브 호출

인터롭 빌드에서 `new Rect(...)`, `rect.x`, `rect.yMax`, `Rect ==`, `Mathf.Clamp01`, `Mathf.Lerp`, `new Color(r,g,b,a)`, `Color.white`는 전부 `IL2CPP.il2cpp_runtime_invoke` + 결과 박싱입니다(`ilspycmd -t UnityEngine.Rect`로 확인).
매 프레임 코드에서 쓰면 IL2CPP 힙에 쓰레기가 쌓입니다.

| 쓰지 말 것 | 대신 |
| --- | --- |
| `new Rect(x, y, w, h)`, `r.x` | `Box(X, Y, W, H)` (Overlay.cs) |
| `new Color(r, g, b, a)`, `Color.white` | `Overlay.Rgba(...)` = `new Color { r = … }` |
| `new Vector2(x, y)` | `new Vector2 { x = …, y = … }` |
| `Mathf.*` | `MathF.*`, `Math.*` |
| `unityObj == null` (반복문 안) | 관리 코드 쪽 캐시 |

`Color`, `Vector2`의 `r g b a`, `x y`는 public 필드라 직접 접근은 무료입니다.

**Unity 객체 null 비교도 네이티브 호출입니다.** `GameObject`, `Image`, `Sprite`, `NoteObject` 같은 `UnityEngine.Object` 파생 형식의 `==`/`!=`는 인터롭이 만든 `op_Equality`(→ `il2cpp_runtime_invoke`)라, 파괴 여부까지 보는 대신 호출마다 비용이 듭니다. 2026-11-23 감사에서 오버레이(`Overlay.Rect`/`Label`마다 `_root == null`, 키뷰어를 켜면 프레임당 약 50회), 판정바 모양 캐시, 노트 스폰 Postfix, `RandomNoteSkin.Copy`, 곡 목록 행 훅에서 찾아 아래 규칙으로 바꿨습니다.

| 상황 | 쓰는 비교 |
| --- | --- |
| 이번 플레이/세션 동안 우리가 만들거나 받아 둔 객체(풀 노트 Image, `DontUnloadUnusedAsset` 스프라이트, Harmony가 넘긴 `__result`) | `is null` / `is not null` (관리 비교, 무료) |
| 씬 전환 등으로 파괴됐을 수 있는 객체 | 경계에서 한 번(씬 로드, N프레임마다) `== null` 후 관리 플래그로 기억 |
| 파괴된 객체에 실수로 접근 | 인터롭이 예외를 던지므로 호출부 `try/catch`(오버레이는 `Core.OnLateUpdate`가 한 번만 경고) |

## 3. 패치해도 안 불리는 함수

- `JudgeProcessor` 생성자: 적용 오류는 없는데 한 번도 안 불림 → 인스턴스 메서드에서 포인터가 바뀌면 지연 초기화
- `TrackObject.LoadThumbnail`: `SetTrack`에 인라인됨 → `SetTrack`과 비동기 콜백을 패치

## 4. 빌드에서 빠진 Unity 기능

- IMGUI 그리기(`GUI.DrawTexture`, `GUI.Label`) → `Method unstripping failed`. uGUI 캔버스로
- `DownloadHandlerTexture` 생성자 → "Method not found". 자체 PNG 디코더로

## 5. Harmony 이중 적용

`HarmonyInstance.PatchAll`을 직접 부르면서 MelonLoader 자동 패치도 켜 두면 모든 훅이 두 번 돕니다.
`return false` Prefix가 두 번 돌아 씬 이동이 두 번 일어나 로딩이 멈췄습니다. → `[assembly: HarmonyDontPatchAll]`.

## 6. `AccessTools.TypeByName`

모든 어셈블리를 훑다가 `UnityEngine.CoreModule`의 손상된 형식(`LightProbesQueryDisposeJob`)에서 예외가 나 노란 `[WARNING]` 블록이 찍힙니다. → `typeof(...)`.

## 7. Transpiler 불가

네이티브 코드라 IL이 없습니다. 함수 안에 박힌 상수(예: `UpdateScore`의 1000000.0)는 Prefix/Postfix로 입력·출력·델리게이트를 바꿔 우회합니다.

## 8. 비동기 콜백이 나중에 덮어씀

번들에서 스프라이트·VideoClip을 비동기로 읽어 콜백에서 대입하는 곳이 많습니다. `Initialize` Postfix에서 바꿔도 콜백이 나중에 null을 넣습니다.
→ 콜백 자체를 Postfix(ICF 확인 후), 안 되면 0.1/0.4/1.0초 재적용 코루틴.

## 9. 문서를 믿고 코드를 지우지 말 것

2026-10-30에 "목록 행에 자켓 칸 없음"이라는 옛 기록을 믿고 훅을 지웠다가 목록 자켓이 사라졌습니다. 같은 날 "NotePackage에 button01 있음"이라는 기록도 틀린 것으로 확인됐습니다.
지우거나 "있다/없다"를 말하기 전에 게임 데이터나 실기 화면으로 확인하세요.

## 10. 상대 경로

`AppDomain.BaseDirectory` 기준 상대 경로는 VideoPlayer가 `*_Data\` 아래에서 찾습니다. 미디어 경로는 `Path.GetFullPath`로 절대경로화.

## 11. 업데이트 내성 (`Managers/PatchResilience.cs`)

게임이 업데이트되면 아래 네 가지가 가장 먼저 깨집니다:
1. **컴파일러 생성 클로저·코루틴 순번 변경:** 메서드나 람다가 하나만 추가·삭제돼도 `__c__DisplayClass54_0`, `_WaitUpdateCheck_d__6`, `_GotoPlayScene_b__12`의 번호가 밀립니다. 컴파일 시점에 이 타입들을 직접 참조하면 업데이트 후 `TypeLoadException`이 나거나 엉뚱한 클로저가 패치됩니다. → `PatchResilience.FindClosureMethod` / `FindClosureCallback` / `FindCoroutineMoveNext`로 `(외부 타입, 부모 메서드 접두사, 파라미터 시그니처)` 기준 동적 탐색하고, 필드 접근은 패치 시점에 `Expression.Lambda`로 1회 컴파일된 델리게이트(`CreateGetter`/`CreateSetter`)를 씁니다.
2. **게임 코드 오타 수정:** `GetNoteObejct`, `GetSelectableCategoty`, `ReqeustSessionPlayingCount`, `UnlockReqeustAchievement`, `CurrectionVolume`, `GetNoteReferance` 등 원본 오타가 업데이트에서 수정될 수 있습니다. → `PatchResilience.ResolveMethod` / `ResolvePropertySetter`에 오타·정상 철자를 함께 등록해 양쪽 모두 자동 대응합니다.
3. **업데이트 후 빈 스텁화로 인한 ICF 폴딩:** 패치 대상 함수가 추후 업데이트에서 빈 함수(`ret` / `rep ret` / `ret 0`)나 상수 반환(`xor al,al; ret` / `xor eax,eax; ret` / `xor rax,rax; ret` / `mov al,1; ret` / `mov eax,1; ret` / `xorps`/`xorpd` 0 반환)으로 바뀌면 수천 개 함수와 주소를 공유하게 됩니다. → `PatchResilience.ApplyAllPatches`가 패치 직전 `LambdaTranslator.SafeReadableBytes`로 읽기 가능 범위를 확인한 뒤 `Il2CppMethodInfo::methodPointer`의 첫 바이트 기계어를 검사해 공유 자명 스텁이면 자동으로 패치를 건너뛰고 경고를 남깁니다. 패턴 판정은 순수 함수 `X64Decoder.IsTrivialStub`이고 `X64DecoderTests`가 인식할 스텁 12종과 거부할 코드 8종(`ret 8`, 잘린 바이트, `mov rax,rcx; ret`, 보통 함수 머리 등)을 고정합니다(v2.6.7). 내용 있는 함수끼리 접힌 경우는 `IcfScanner`가 공유 개수로 잡습니다(1장).
4. **훅 대상 인자 형식 변경 (2026-11-19 ~ 12-01):** Harmony는 Prefix/Postfix 인자를 **이름으로만** 대상 인자에 묶고 형식은 보지 않습니다. 업데이트로 `int lane`이 `long lane`이 되거나 `Action<int>`가 `Action<long>`이 되면 패치는 문제없이 붙고, 첫 호출에서 크기가 다른 값을 읽어 쓰레기 값·스택 손상·네이티브 크래시가 납니다. 컴파일은 옛 인터롭으로 했으니 컴파일 오류도 없고, `PatchPreflight`(사라진 멤버)·ICF 검사로도 안 잡힙니다. → `PatchSignatureCheck`가 부팅 시 패치 인자·위치 인자(`__0` 등)·필드 주입(`___field`, 언더스코어/대소문자 변형 포함)·`__instance`/`__result`/`ref object` 값 형식 거부(`bool`↔`byte`·`char`↔`short` 별개 취급)·포인터 형식을 대상 시그니처와 대조해 값/포인터 형식 불일치·없는 인자·정적 대상 `__instance`·void 대상 `__result`면 건너뛰고, 참조 형식 불일치는 경고합니다. 게임을 켜기 전에는 `tools/sigcheck`로 같은 판정을 오프라인으로 봅니다. 같은 이유로 `ResolveMethod`가 정확한 시그니처로 못 찾아 이름·개수로 대체하면 `[Harmony/Resolve]` 경고를 남기고, 업데이트로 같은 이름 오버로드가 생기면(0-인자 오버로드 추가 시 `AccessTools.Method(..., null)`이 `AmbiguousMatchException`을 삼키는 함정까지 `SameNameMethods` 선조회로 차단) 아무거나 고르지 않고 패치 인자 목록과 맞는 오버로드가 **하나일 때만** 골라 직접 붙입니다. 반대로 인자 형식을 지정한 대상이 없어지면 `PickChangedSignature`가 같은 이름 하나뿐이고 패치 인자와 맞는 메서드를 골라 붙입니다. **새 패치를 쓸 때 대상에 오버로드가 생길 여지가 있으면 `[HarmonyPatch(typeof(X), nameof(X.M), new[] { typeof(...) })]`로 인자 형식을 지정하세요.**
5. **훅 대상 형식이 없어짐 (2026-12-07, v2.8.3):** `[HarmonyPatch(typeof(X), …)]`의 `typeof(X)`(와 인자 형식 배열)는 속성 blob에 형식 이름으로 들어 있다가 `GetCustomAttributes(typeof(HarmonyPatch))` 때 해석됩니다. 업데이트로 `X`가 없어지거나 이름이 바뀌면 그 자리에서 `TypeLoadException` — v2.8.2까지는 패치 클래스를 찾는 반복문에서 이 예외가 나 **패치가 하나도 붙지 않았습니다**(오프라인 우회 포함, `tools/sigcheck`도 죽음). `IsDefined(typeof(HarmonyPatch), false)`는 속성 형식만 보고 인자를 해석하지 않으므로(실험 확인) 패치 찾기는 그것으로 하고, 속성 읽기·대상 해석·사전 검사는 패치별 `try` 안에서 합니다. 그 패치만 "대상 메서드를 찾지 못해 건너뜀"(필수 패치면 `[Harmony] 필수 패치 빠짐`)으로 남습니다. `SourceHygieneTests.HarmonyPatchAttributesAreReadOnlyInsideTry`가 `try` 밖 속성 읽기를 막습니다.
