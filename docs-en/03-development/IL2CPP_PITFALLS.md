[한국어](../../docs/03-development/IL2CPP_PITFALLS.md) · [English](IL2CPP_PITFALLS.md) · [日本語](../../docs-ja/03-development/IL2CPP_PITFALLS.md) · [简体中文](../../docs-zh-CN/03-development/IL2CPP_PITFALLS.md)

> This is a translation of the Korean document.

# IL2CPP Pitfalls

Read before modifying code. Every item here was actually hit in this project.

## 1. Identical Code Folding (ICF)

Functions with identical bodies share a single native address. Patching that address causes your Postfix to run for **all sharing functions**, reading fields using the wrong class's `this` and causing crashes or misbehavior.

How to check:

```python
import json, collections
d = json.load(open('il2cpp_dump/script.json', encoding='utf-8'))
c = collections.Counter(m['Address'] for m in d['ScriptMethod'])
print(c[0x6772E0])   # Safe if 1
```

Real cases: `NoteObject.SetTickData` (102), `JudgeProcessor.set_IsAutoJudge` (44), `FinishProcessor.set_TrackEndTiming` (11), `TrackInfoViewerModule._Set_b__3_1` (11), `BackgroundUIProcessor.<Initialize>b__1`, `NoteJudgedObserver.Notify` (shared with input events).
Assume almost all small getters/setters, empty functions, and lambdas are shared. List: [HOOK_TABLE.md](../02-systems/HOOK_TABLE.md).

**Runtime auto-check (2026-11-10, `Managers/IcfScanner.cs`):** At boot, scans all methods in the IL2CPP runtime (111,731 in this build, ~30 ms),
counts address sharing for hook targets, and skips patches exceeding the threshold (default 1). Targets shared intentionally carry
`[IcfShared(n, "reason")]` on their patch class. Results are saved to `UserData/SixtarGateMod.IcfCounts.txt`, so opening that file right after an update shows
per-target share counts and sharing method names. However, generic instantiation code is not counted, so still run the `script.json` check above when picking new targets.

## 2. Unity Value-Type Helpers Are Native Calls

In interop builds, `new Rect(...)`, `rect.x`, `rect.yMax`, `Rect ==`, `Mathf.Clamp01`, `Mathf.Lerp`, `new Color(r,g,b,a)`, and `Color.white` are all `IL2CPP.il2cpp_runtime_invoke` + result boxing (verified with `ilspycmd -t UnityEngine.Rect`).
Using them in per-frame code piles up garbage on the IL2CPP heap.

| Do Not Use | Instead |
| --- | --- |
| `new Rect(x, y, w, h)`, `r.x` | `Box(X, Y, W, H)` (`Overlay.cs`) |
| `new Color(r, g, b, a)`, `Color.white` | `Overlay.Rgba(...)` = `new Color { r = … }` |
| `new Vector2(x, y)` | `new Vector2 { x = …, y = … }` |
| `Mathf.*` | `MathF.*`, `Math.*` |
| `unityObj == null` (inside loops) | Managed-side cache |

`r g b a` on `Color` and `x y` on `Vector2` are public fields, so direct access is free.

**Unity object null comparisons are also native calls.** `==`/`!=` on `UnityEngine.Object` subclasses (`GameObject`, `Image`, `Sprite`, `NoteObject`, etc.) go through interop-generated `op_Equality` (→ `il2cpp_runtime_invoke`) to also check destruction, incurring call overhead every time. During the 2026-11-23 audit, these were found in the overlay (`_root == null` per `Overlay.Rect`/`Label`, ~50× per frame with KeyViewer on), judgment bar shape cache, note spawn Postfix, `RandomNoteSkin.Copy`, and list row hooks, and replaced with these rules:

| Situation | Comparison to Use |
| --- | --- |
| Objects created or held by us for this play/session (pooled note Image, `DontUnloadUnusedAsset` sprite, `__result` passed by Harmony) | `is null` / `is not null` (managed comparison, free) |
| Objects that may have been destroyed by scene transitions, etc. | `== null` once at boundaries (scene load, every N frames), then remember in managed flag |
| Accidental access to a destroyed object | Interop throws an exception, so `try/catch` at call site (overlay logs once via `Core.OnLateUpdate`) |

## 3. Functions That Never Fire Even When Patched

- `JudgeProcessor` constructor: no patch error, yet never called → lazy-initialize from instance methods when the pointer changes
- `TrackObject.LoadThumbnail`: inlined into `SetTrack` → patch `SetTrack` and its async callback

## 4. Unity Features Stripped From the Build

- IMGUI drawing (`GUI.DrawTexture`, `GUI.Label`) → `Method unstripping failed`. Use a uGUI Canvas
- `DownloadHandlerTexture` constructor → "Method not found". Use our own PNG decoder

## 5. Double Harmony Application

Calling `HarmonyInstance.PatchAll` manually while MelonLoader auto-patching is also on runs every hook twice.
A `return false` Prefix ran twice, triggering two scene transitions and freezing loading. → `[assembly: HarmonyDontPatchAll]`.

## 6. `AccessTools.TypeByName`

Scanning every assembly hits a broken type (`LightProbesQueryDisposeJob`) in `UnityEngine.CoreModule` and prints yellow `[WARNING]` blocks. → Use `typeof(...)`.

## 7. No Transpiler

Because it is native code, there is no IL. Constants baked inside functions (e.g., `1000000.0` in `UpdateScore`) are bypassed via Prefix/Postfix modifying inputs, outputs, or delegates.

## 8. Async Callbacks Overwrite Later

Many places load sprites or `VideoClip`s asynchronously from bundles and assign them in callbacks. Even if replaced in `Initialize` Postfix, the callback later writes `null`.
→ Postfix the callback itself (after checking ICF), or use a 0.1/0.4/1.0s reapply coroutine if not possible.

## 9. Do Not Trust Docs and Delete Code

On 2026-10-30, trusting an old note saying "list rows have no jacket slot" and deleting the hook caused list jackets to vanish. The same day, a note claiming "`NotePackage` contains `button01`" was also found false.
Verify against game data or the live screen before deleting code or claiming something exists/doesn't exist.

## 10. Relative Paths

Relative paths from `AppDomain.BaseDirectory` cause `VideoPlayer` to search under `*_Data\`. Convert media paths to absolute paths with `Path.GetFullPath`.

## 11. Update Resilience (`Managers/PatchResilience.cs`)

When the game updates, these four things break first:
1. **Compiler-generated closure/coroutine numbering shifts:** Adding or removing even a single method or lambda shifts the numbers in `__c__DisplayClass54_0`, `_WaitUpdateCheck_d__6`, and `_GotoPlayScene_b__12`. Referencing these types directly at compile time causes `TypeLoadException` or patches the wrong closure after an update. → Resolve dynamically by `(outer type, parent method prefix, parameter signature)` via `PatchResilience.FindClosureMethod` / `FindClosureCallback` / `FindCoroutineMoveNext`, and access fields via delegates compiled once at patch time with `Expression.Lambda` (`CreateGetter`/`CreateSetter`).
2. **Typos in game code get fixed:** Original typos such as `GetNoteObejct`, `GetSelectableCategoty`, `ReqeustSessionPlayingCount`, `UnlockReqeustAchievement`, `CurrectionVolume`, and `GetNoteReferance` may be corrected in an update. → Register both typo and corrected spellings in `PatchResilience.ResolveMethod` / `ResolvePropertySetter` to handle both automatically.
3. **ICF folding from functions becoming empty stubs after an update:** If a patched target turns into an empty stub (`ret` / `rep ret` / `ret 0`) or constant return (`xor al,al; ret` / `xor eax,eax; ret` / `xor rax,rax; ret` / `mov al,1; ret` / `mov eax,1; ret` / `xorps`/`xorpd` returning 0) in a later update, it shares an address with thousands of functions. → Right before patching, `PatchResilience.ApplyAllPatches` checks readable bytes via `LambdaTranslator.SafeReadableBytes`, inspects the opening machine code bytes at `Il2CppMethodInfo::methodPointer`, and automatically skips patching with a warning if it is a shared trivial stub. Pattern matching is done by pure function `X64Decoder.IsTrivialStub`, pinned by `X64DecoderTests` with 12 accepted stub patterns and 8 rejected code patterns (`ret 8`, truncated bytes, `mov rax,rcx; ret`, normal function prologue, etc.) (v2.6.7). Non-empty functions folded together are caught by `IcfScanner` via share counts (Section 1).
4. **Hook target parameter type changes (2026-11-19 ~ 12-01):** Harmony binds Prefix/Postfix parameters to target parameters **by name only** without checking types. If an update changes `int lane` to `long lane` or `Action<int>` to `Action<long>`, the patch attaches without error and reads the wrong size on the first call, causing garbage values, stack corruption, or native crashes. Because the mod compiled against old interop, there is no compile error, and neither `PatchPreflight` (missing members) nor ICF checks catch it. → At boot, `PatchSignatureCheck` compares patch arguments, positional args (`__0`, etc.), field injections (`___field`, including underscore/case variants), `__instance`/`__result`, `ref object` rejecting value types (`bool`↔`byte` and `char`↔`short` treated separately), and pointer types against the target signature; skips on value/pointer mismatch, missing args, `__instance` on static targets, or `__result` on void targets, and warns on reference type mismatches. Before launching the game, `tools/sigcheck` runs the same check offline. For the same reason, when `ResolveMethod` falls back to name+count matching instead of exact signature, it logs `[Harmony/Resolve]`, and if an update adds an overload with the same name (including blocking the `0`-arg silent-return trap in `AccessTools.Method(..., null)` via `SameNameMethods` pre-lookup), it refuses to guess arbitrarily and attaches only when **one** overload matches the patch parameter list. Conversely, if a typed target disappears, `PickChangedSignature` selects and attaches only if one same-name method exists and matches the patch parameters. **When writing new patches, specify parameter types via `[HarmonyPatch(typeof(X), nameof(X.M), new[] { typeof(...) })]` if the target could ever gain overloads.**
5. **Hook target type disappears (2026-12-07, v2.8.3):** `typeof(X)` (and parameter type arrays) in `[HarmonyPatch(typeof(X), …)]` are stored as type names inside the attribute blob and resolved during `GetCustomAttributes(typeof(HarmonyPatch))`. If `X` is removed or renamed in an update, `TypeLoadException` is thrown on the spot — until v2.8.2, this happened inside the loop discovering patch classes, causing **not a single patch to attach** (including offline bypass; `tools/sigcheck` also crashed). Because `IsDefined(typeof(HarmonyPatch), false)` checks only the attribute type without resolving its arguments (verified experimentally), patch discovery uses that, and reading attributes, resolving targets, and preflight checks all happen inside per-patch `try` blocks. Only that patch reports "skipped because target method was not found" (`[Harmony] 필수 패치 빠짐` if critical). `SourceHygieneTests.HarmonyPatchAttributesAreReadOnlyInsideTry` forbids reading attributes outside `try`.
