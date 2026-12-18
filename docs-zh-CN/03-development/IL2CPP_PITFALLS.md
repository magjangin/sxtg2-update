[한국어](../../docs/03-development/IL2CPP_PITFALLS.md) · [English](../../docs-en/03-development/IL2CPP_PITFALLS.md) · [日本語](../../docs-ja/03-development/IL2CPP_PITFALLS.md) · [简体中文](IL2CPP_PITFALLS.md)

> 本文档为韩语原版的翻译。

# IL2CPP 陷阱清单

修改代码前请务必阅读。这里列出的每一条都是本项目实际踩过的坑。

## 1. 相同代码折叠 (ICF)

内容相同的函数会共享同一个原生地址。对该地址打补丁会导致**所有共享函数**都触发 Postfix，用错类的 `this` 去读字段从而崩溃或出错。

检查方法：

```python
import json, collections
d = json.load(open('il2cpp_dump/script.json', encoding='utf-8'))
c = collections.Counter(m['Address'] for m in d['ScriptMethod'])
print(c[0x6772E0])   # 为 1 才安全
```

实际案例：`NoteObject.SetTickData` (102 个)、`JudgeProcessor.set_IsAutoJudge` (44 个)、`FinishProcessor.set_TrackEndTiming` (11 个)、`TrackInfoViewerModule._Set_b__3_1` (11 个)、`BackgroundUIProcessor.<Initialize>b__1`、`NoteJudgedObserver.Notify`（与输入事件共享）。
可以认为小型 getter/setter、空函数、Lambda 几乎都会被共享。列表见 [HOOK_TABLE.md](../02-systems/HOOK_TABLE.md)。

**运行时自动检查 (2026-11-10, `Managers/IcfScanner.cs`)：** 启动时遍历 IL2CPP 运行时的全部方法（本构建共 111,731 个，约 30ms），
统计 Hook 目标地址的共享数，并跳过超过允许值（默认 1）的补丁。刻意共享的目标需在补丁类上标注
`[IcfShared(n, "原因")]`。结果会保存到 `UserData/SixtarGateMod.IcfCounts.txt`，更新后打开该文件即可看到
各目标的共享数与共享方法名。不过它不统计泛型实例代码，因此挑选新目标时仍需执行上面的 `script.json` 检查。

## 2. Unity 值类型辅助方法是原生调用

在 Interop 构建中，`new Rect(...)`、`rect.x`、`rect.yMax`、`Rect ==`、`Mathf.Clamp01`、`Mathf.Lerp`、`new Color(r,g,b,a)`、`Color.white` 全都是 `IL2CPP.il2cpp_runtime_invoke` + 结果装箱（已通过 `ilspycmd -t UnityEngine.Rect` 确认）。
在每帧代码中使用会在 IL2CPP 堆上不断制造垃圾。

| 不要使用 | 改用 |
| --- | --- |
| `new Rect(x, y, w, h)`, `r.x` | `Box(X, Y, W, H)` (Overlay.cs) |
| `new Color(r, g, b, a)`, `Color.white` | `Overlay.Rgba(...)` = `new Color { r = … }` |
| `new Vector2(x, y)` | `new Vector2 { x = …, y = … }` |
| `Mathf.*` | `MathF.*`, `Math.*` |
| `unityObj == null`（循环内） | 托管侧缓存 |

`Color`、`Vector2` 的 `r g b a`、`x y` 是 public 字段，直接访问零开销。

**Unity 对象 null 比较也是原生调用。** `GameObject`、`Image`、`Sprite`、`NoteObject` 等 `UnityEngine.Object` 派生类型的 `==`/`!=` 会走 Interop 生成的 `op_Equality` (→ `il2cpp_runtime_invoke`)，以顺便检查对象是否已销毁，每次调用都有开销。2026-11-23 审计中在覆盖层（每个 `Overlay.Rect`/`Label` 调 `_root == null`，开按键显示时每帧约 50 次）、判定条形状缓存、音符生成 Postfix、`RandomNoteSkin.Copy`、曲目列表行 Hook 中发现了此类调用，并改为以下规则：

| 场景 | 使用的比较方式 |
| --- | --- |
| 本次游玩/会话期间由我们创建或持有的对象（池化音符 Image、`DontUnloadUnusedAsset` 精灵、Harmony 传入的 `__result`） | `is null` / `is not null`（托管比较，零开销） |
| 可能因场景切换等被销毁的对象 | 仅在边界处做一次 `== null`（场景加载、每隔 N 帧）后用托管标志记住 |
| 意外访问到已销毁对象 | Interop 会抛异常，由调用方 `try/catch`（覆盖层由 `Core.OnLateUpdate` 仅警告一次） |

## 3. 打了补丁也不会被调用的函数

- `JudgeProcessor` 构造函数：挂载不报错但从未被调用 → 在实例方法中当指针变化时延迟初始化
- `TrackObject.LoadThumbnail`：已内联进 `SetTrack` → 对 `SetTrack` 与异步回调打补丁

## 4. 从构建中移除的 Unity 功能

- IMGUI 绘制 (`GUI.DrawTexture`, `GUI.Label`) → `Method unstripping failed`。改用 uGUI 画布
- `DownloadHandlerTexture` 构造函数 → “Method not found”。改用自研 PNG 解码器

## 5. Harmony 重复应用

手动调用 `HarmonyInstance.PatchAll` 的同时若未关闭 MelonLoader 自动补丁，所有 Hook 会执行两次。
`return false` 的 Prefix 执行两次导致触发两次场景跳转从而卡死加载。→ `[assembly: HarmonyDontPatchAll]`。

## 6. `AccessTools.TypeByName`

遍历所有程序集时会在 `UnityEngine.CoreModule` 中损坏的类型 (`LightProbesQueryDisposeJob`) 上抛异常，打印黄色 `[WARNING]` 块。→ 改用 `typeof(...)`。

## 7. 无法使用 Transpiler

因为是原生代码，没有 IL。硬编码在函数内部的常量（如 `UpdateScore` 中的 1000000.0）只能通过 Prefix/Postfix 修改输入、输出或委托来绕过。

## 8. 异步回调稍后会覆盖

很多地方从资源包异步读取精灵或 VideoClip 并在回调中赋值。即使在 `Initialize` Postfix 中替换，回调稍后也会写入 null。
→ 直接 Postfix 回调本身（先查 ICF），若不行则使用 0.1/0.4/1.0 秒重新应用协程。

## 9. 不要轻信文档而删代码

2026-10-30 轻信了“列表行没有封面格”的旧记录删掉了 Hook，结果列表封面消失。同一天“NotePackage 中有 button01”的记录也被证实有误。
删代码或断言“有/没有”之前，务必对照游戏数据或实机画面确认。

## 10. 相对路径

相对于 `AppDomain.BaseDirectory` 的相对路径会让 VideoPlayer 去 `*_Data\` 下查找。媒体路径要用 `Path.GetFullPath` 转为绝对路径。

## 11. 更新耐受 (`Managers/PatchResilience.cs`)

游戏更新时，以下四类问题最先坏掉：
1. **编译器生成的闭包·协程序号变化：** 只要增删一个方法或 Lambda，`__c__DisplayClass54_0`、`_WaitUpdateCheck_d__6`、`_GotoPlayScene_b__12` 的编号就会顺移。编译期直接引用这些类型会在更新后报 `TypeLoadException` 或打到错误的闭包上。→ 通过 `PatchResilience.FindClosureMethod` / `FindClosureCallback` / `FindCoroutineMoveNext` 按 `(外层类型, 父方法前缀, 参数签名)` 动态搜索，字段访问则在打补丁时用 `Expression.Lambda` 编译一次委托 (`CreateGetter`/`CreateSetter`)。
2. **游戏代码拼写错误被修复：** `GetNoteObejct`、`GetSelectableCategoty`、`ReqeustSessionPlayingCount`、`UnlockReqeustAchievement`、`CurrectionVolume`、`GetNoteReferance` 等原版拼写错误可能在更新中被修正。→ 在 `PatchResilience.ResolveMethod` / `ResolvePropertySetter` 中同时登记错误拼写与正确拼写，自动兼容两边。
3. **更新后变为空桩引起的 ICF 折叠：** 若补丁目标在后续更新中变成空函数 (`ret` / `rep ret` / `ret 0`) 或常量返回 (`xor al,al; ret` / `xor eax,eax; ret` / `xor rax,rax; ret` / `mov al,1; ret` / `mov eax,1; ret` / `xorps`/`xorpd` 返回 0)，会与数千个函数共享地址。→ `PatchResilience.ApplyAllPatches` 在打补丁前先用 `LambdaTranslator.SafeReadableBytes` 检查可读范围，再检查 `Il2CppMethodInfo::methodPointer` 开头字节机器码，若是共享的平凡桩则自动跳过并留下警告。模式判定由纯函数 `X64Decoder.IsTrivialStub` 完成，`X64DecoderTests` 固定了 12 种识别桩与 8 种拒绝代码（`ret 8`、截断字节、`mov rax,rcx; ret`、正常函数头等）(v2.6.7)。有实际内容的函数折叠在一起时由 `IcfScanner` 通过共享数捕获（第 1 章）。
4. **Hook 目标参数类型变更 (2026-11-19 ~ 12-01)：** Harmony 仅**按名称**把 Prefix/Postfix 参数绑定到目标参数而不看类型。更新后即使 `int lane` 变成 `long lane` 或 `Action<int>` 变成 `Action<long>`，补丁也会无报错挂载并在首次调用时按错误大小读值，导致垃圾数据、栈破坏或原生崩溃。由于用旧 Interop 编译没有编译错误，`PatchPreflight`（消失的成员）和 ICF 检查也抓不到。→ `PatchSignatureCheck` 在启动时将补丁参数、位置参数 (`__0` 等)、字段注入 (`___field`，含下划线/大小写变体)、`__instance`/`__result`、`ref object` 拒绝值类型（`bool`↔`byte`·`char`↔`short` 单独区分）、指针类型与目标签名比对；遇到值/指针类型不匹配、不存在的参数、静态目标 `__instance`、void 目标 `__result` 则跳过，引用类型不匹配则警告。启动游戏前可用 `tools/sigcheck` 离线执行同样判定。出于同样原因，当 `ResolveMethod` 未按精确签名找到而改用名称·参数个数替代时会输出 `[Harmony/Resolve]` 警告；若更新新增同名重载（包括通过 `SameNameMethods` 预查询阻断新增 0 参数重载时 `AccessTools.Method(..., null)` 吞掉 `AmbiguousMatchException` 的陷阱），不随便挑选，仅当与补丁参数列表匹配的重载**只有一个**时才选中挂载。反之若指定了参数类型的目标消失，`PickChangedSignature` 仅在同名方法只有一个且匹配补丁参数时选中挂载。**编写新补丁时，如果目标以后可能出现重载，请用 `[HarmonyPatch(typeof(X), nameof(X.M), new[] { typeof(...) })]` 指定参数类型。**
5. **Hook 目标类型消失 (2026-12-07, v2.8.3)：** `[HarmonyPatch(typeof(X), …)]` 中的 `typeof(X)`（及参数类型数组）以类型名称形式保存在特性 blob 中，在 `GetCustomAttributes(typeof(HarmonyPatch))` 时解析。若更新移除了 `X` 或改名，当场就会抛 `TypeLoadException` — 直到 v2.8.2 为止，这会发生在查找补丁类的循环中，导致**一个补丁都挂不上**（包括离线绕过，`tools/sigcheck` 也会崩溃）。由于 `IsDefined(typeof(HarmonyPatch), false)` 只检查特性类型而不解析参数（经实验确认），因此改用它来搜索补丁类，而把读取特性、解析目标和预检全部放进按补丁划分的 `try` 块中。只有该补丁会记为“未找到目标方法而跳过”（若是关键补丁则报 `[Harmony] 필수 패치 빠짐`）。`SourceHygieneTests.HarmonyPatchAttributesAreReadOnlyInsideTry` 禁止在 `try` 之外读取特性。
