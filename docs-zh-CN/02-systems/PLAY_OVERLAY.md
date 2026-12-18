[한국어](../../docs/02-systems/PLAY_OVERLAY.md) · [English](../../docs-en/02-systems/PLAY_OVERLAY.md) · [日本語](../../docs-ja/02-systems/PLAY_OVERLAY.md) · [简体中文](PLAY_OVERLAY.md)

> 本文档为韩语原版的翻译。

# 判定条与按键显示覆盖层

代码：`Features/Overlay.cs`、`JudgmentBar.cs`、`KeyViewer.cs`、`PauseWatch.cs`、`CustomMarathon.Draw`

## 为什么使用 uGUI

在该游戏构建中，IMGUI 绘制（`GUI.DrawTexture`、`GUI.Label`、`GUIStyle(GUIStyle)`）已被裁剪，每帧都会报错 `Method unstripping failed`。
因此在一个 `Canvas` (ScreenSpaceOverlay, sortingOrder 32000) 中对象池化 `Image`/`Text` 并像即时模式一样使用。

```text
Overlay.Begin()           画布存活、屏幕尺寸、画布缩放仅每 30 帧读取一次 (2026-11-23)
Overlay.Rect(Box, Color, Sprite?)
Overlay.Label(Box, text, Color, size, anchor, outline)
Overlay.End()             隐藏本次未使用的对象池元素，对齐绘制顺序
```

坐标 `Box` 与 IMGUI 一样以左上角为原点，单位为屏幕像素。

## 性能原则 (2026-10-30)

在此 Interop 构建中，诸如 `new Rect(...)`、`rect.x`、`Mathf.Clamp01`、`new Color(r,g,b,a)`、`Color.white`、`Rect ==` 等 **Unity 值类型辅助方法全部是原生调用** (`il2cpp_runtime_invoke`) 且会对结果装箱。覆盖层每帧曾调用数百次。

| 改动内容 | 实现方式 |
| --- | --- |
| 坐标计算 | 托管代码 `Box` record struct、`MathF` |
| 创建颜色 | `Overlay.Rgba(r,g,b,a)` = `new Color { r = … }`（字段初始化是纯托管代码） |
| 更新对象池元素 | 每个对象在托管代码中缓存位置、颜色、精灵、文字、大小、对齐、描边、激活状态 (`Item.Go` 缓存)，仅在变化时调用 IL2CPP |
| 绘制顺序 | 仅检查 `Item.SiblingOrder` 单调递增顺序，仅对逆序元素调用 `SetAsLastSibling`（消除了每次 tick 增删时触发的整体重排与画布重建，v2.4.5） |
| 判定条形状纹理 | 一次性上传 RGBA 数组，代替逐像素 `SetPixel` |
| 判定条文字 | 首次绘制时延迟创建一次并复用 (2026-11-23) |
| Unity 对象 null 检查 | 将每个 Rect/Label 的 `_root == null` (IL2CPP `op_Equality`) 改为托管标志 `_ready`。每 30 帧检查画布与已销毁字体（重新解析时同步到已有 `Text` 池），`HideAll()` 检查已销毁画布而非每帧路径 (v2.3.5, v2.4.5, v2.4.8) |
| 描边 | 当池对象从无描边 → 有描边复用时也更新 `effectColor` 透明度 (v2.3.5) |
| 马拉松横幅文字 | 仅在剩余秒数变化时重建 |

**为什么绘制顺序很重要：** 如果按调用顺序复用池对象，会与同级顺序（= 渲染顺序）不一致，导致后生成的半透明按键框盖住按键文字，使文字在灰色↔白色之间闪烁。此外，在 `Core.OnLateUpdate` 中先绘制 `KeyViewer.Draw()`（固定 35 个 `Image` 池）再绘制 `JudgmentBar.Draw(now)`，避免判定条 tick 增删挤偏按键显示池索引与缓存 (v2.4.3)。

## 判定条

- 通过订阅 `JudgeProcessor.OnNoteJudged` 接收判定。长条音符仅使用头部 tick (`TickJudgeList.Count == 1`)。
- 判定范围在会话开始时从 `JudgeRange._timings` 读取（默认 36/85/136/187ms）。
- 圆点在 1.5 秒内逐渐消失。过期 tick 会推进活跃索引，累积满 16 个以上时批量清理（最小化 `Array.Copy`）。`ShapeCache` 在 `Reset()` 时与 `Overlay.InvalidateSpriteCache()` 一起清理，并在 `Overlay.MakeSprite(tex)` 失败时立即销毁 `Texture2D`。去除 `-0.0f` 符号位，使 AutoPlay 0 ms 时也显示 `"+0.0 ms"` (v2.4.8)。

## 按键显示

- 按下状态：`JudgeProcessor.SetPressedState(int lane, bool)` Postfix。轨道顺序 LL, L, R, RR, Gate, LT, RT。
- 显示顺序：Solar `LT LL L GATE R RR RT`，Lunar `LL L GATE R RR`。
- 按键名称：翻新版输入模块 `InputListenerForUnityNewInputSystem._sixtarInputAction` 的 `PlayAction` 绑定。若无则查旧版 `InputListener`，仍无则重试约 2 秒后回退为轨道名称。
  - 每 10 帧重试一次（因为 `FindObjectOfType` 开销较大）。
- 格子名称缩写 (`KeyLabel`, v2.6.5)：仅取第一个绑定，4 个字符（按文本元素）。`GetBindingDisplayString` 选项 0 若有短名称会直接返回它，因此 `Left Shift`·`LShift` 都会变成 `LSFT`。小键盘 `Numpad 4`/`Num 4` → `N4`，`Numpad Enter` → `NENT`（此前全变成 `NUMP` 无法区分），`Enter` → `ENT`，`Page Down` → `PGDN`，鼠标 `Left Button` → `LMB`。实机日志已确认的格式只有默认键位 (`D F J K SPC S L`)，其余格式未实机验证。
- 翻新游玩场景中没有旧版 `InputListener`（实测）。

## 隐藏

在 `OnSceneWasLoaded` 中若场景不是 `Renewal_Play`，会通过 `PlayAssist.EndPlay()` → `Overlay.HideAll()` 立即停用池对象；没有马拉松结算横幅时 `OnLateUpdate` 在入口处直接返回，使非游玩场景不产生任何 IL2CPP 调用。在马拉松结算界面按 Esc 中断时也会调用 `Overlay.HideAll()` 立即撤下横幅。暂停菜单打开期间 (`PauseWatch.IsPaused`, `CommonPauseProcessor._pauseTime >= 0`) 同样会隐藏判定条·按键显示以免遮挡菜单（通过保留 `_processorObj` 托管引用防止提前 GC）。

## 判定条形状精灵失败 (v2.7.6)

胶囊·菱形形状 (`JudgmentBarShape`·`JudgmentBarRangeShape` 1·2) 由纯模块 `Features/ShapeMask.cs` 生成白色 RGBA 掩码 (`ShapeMaskTests`)，再通过原始上传 (`MediaOverrideManager.TextureFromRgba`) 创建精灵。若某个尺寸上传或 `Sprite.Create` 失败，该尺寸在本次游玩期间回退为矩形绘制（`ShapeFailed`，每次游玩清空）且不再重试。此前未记住失败，导致每帧每个形状都会重建 `w*h*4` 字节缓冲区（300×24 即 28KB）并重试上传伴随警告，而 `Sprite.Create` 异常会让整个判定条无法绘制。
