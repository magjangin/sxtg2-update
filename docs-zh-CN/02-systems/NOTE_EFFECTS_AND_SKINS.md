[한국어](../../docs/02-systems/NOTE_EFFECTS_AND_SKINS.md) · [English](../../docs-en/02-systems/NOTE_EFFECTS_AND_SKINS.md) · [日本語](../../docs-ja/02-systems/NOTE_EFFECTS_AND_SKINS.md) · [简体中文](NOTE_EFFECTS_AND_SKINS.md)

> 本文档为韩语原版的翻译。

# 音符效果与音符皮肤

代码：`Features/NoteEffects.cs`、`CustomNoteSkin.cs`、`RandomNoteSkin.cs`

## 音符位置计算（原版）

`StartrailPatternRenderer.PositioningNote` 每帧对每个音符执行：

```text
head = (headWeight - weight) * _scrollSpeed * _noteDistanceInterval   → NoteObject.set_HeadPosition
tail = (tailWeight - weight) * _scrollSpeed * _noteDistanceInterval   → NoteObject.set_NoteLength
若 headWeight <= weight + renderRange 则取出音符
```

由于 head 是到判定线的距离，将 head 和 tail 乘以相同倍率时，即使音符速度改变，在判定时刻依然会准确到达 0。

## 速度混乱

- 在 `set_HeadPosition`、`set_NoteLength` Prefix 中为数值乘以倍率。
- 倍率：按轨道 (`PerLane=1`，同一轨道不会超车) 或按音符。按音符时由于对象池复用，改按 tick 指针（通过 `Marshal.ReadIntPtr` 读取一次 `_tickData` 偏移，v2.3.6）而非音符对象记忆。用于连续调用头/长度 setter 的“上一次值”在按音符模式下也按 tick 比对（v2.6.5；此前用对象指针，导致音符稀疏区间中复用的池对象会继承上一个音符的速度）。
- 为避免慢速音符突然闪现，将 `renderRange` 扩大 `1 / 最小倍率`。

## 下隐 / 渐显渐隐

- 将 head 换算为 renderRange 高度的百分比（判定线 0，出现端 100），设置音符的 `CanvasGroup.alpha`。
- 长条音符下落时以头部为基准一起变淡。头部到达判定线后，游戏会把头部固定在 0 直到音符结束，因此此后淡入按头部计算，下隐与淡出按尾部计算 (v2.13.1)。

## 仅在使用时挂载 Hook 的原因

两个 setter 每一帧都会对画面上的所有音符调用。考虑到 IL2CPP detour 开销和包装器分配，
在 `StartrailPatternRenderer.Register` Postfix（每次游玩）中仅先卸载不需要的 Hook，再对**所需的 setter**（`set_HeadPosition` 在速度混乱·下隐·渐显渐隐任一开启时；`set_NoteLength` 仅在速度混乱开启时，v2.4.5）尝试 `HarmonyInstance.Patch`。`renderRange` 扩展仅在两个 Hook 都挂载时应用，并在 `EndPlay()` 时还原 (v2.4.8)。

2026-10-30 整理：轨道倍率按音符指针仅查找一次，滚动倍率每帧一次 (`NoteEffects.OnFrame`)，alpha 仅在数值变化时写入。

## 自定义音符皮肤 (`CustomNotes\*.png`)

| 文件 | 应用 |
| --- | --- |
| `Blue.png` | LL / L / R / RR 音符头 |
| `Red.png` | LT / RT 音符头 |
| `Gate.png` | GATE 音符头（无则用 Blue） |
| `Hold.png`, `BlueHold.png`, `RedHold.png` | 长条主体 (`bodyImage`, `holdImage`) |
| `Tail.png`, `BlueTail.png`, `RedTail.png` | 长条尾部 (`tailImage`) |

PNG 以共享模式读取，因此图片编辑器正在打开的文件也能读取 (v2.6.5)。

示例图片位于 [`docs/02-systems/note-skins/`](../../docs/02-systems/note-skins/)。`blue.png`/`red.png` 是默认头部图片（改名为 `Blue.png`/`Red.png` 放入 `CustomNotes\` 即可），`눈송이`·`왓카`·`컬러풀` 为完整皮肤示例（红/蓝一对）。

- **实时热重载 (v2.4.0~v2.4.8)：** 启动时在工作线程解码 `.png`（精确扩展名匹配）并快照时间戳 (`HwaStamp.FoldFiles`)，每次游玩 `PrepareForPlay()` 时若时间戳变化或文件夹被删，则销毁旧 `Sprite`/`Texture2D` 并立即重新加载（仅在加载成功时提交时间戳，确保临时 I/O 错误后可重试）。

Hook：`StartrailPatternRenderer.GetNoteObejct(LaneIndex, Transform)` Postfix。由于音符池按轨道划分 (`Dictionary<LaneIndex, Queue<NoteObject>>`)，lane 参数即音符所属轨道。
`NoteObject.SetTickData` 与 102 个函数共享代码，不能使用。

## 随机音符皮肤

- `IngameUIRenderer.notePackage.noteObjects` 中存有所有皮肤的音符预制体，分别为 `{skin}`（蓝）、`{skin}_red`、`{skin}_gate`（11 种 + 基础效果器 3 个 = 36 个）。
- 各轨道预制体由 `GetNoteReferance(lane)` 决定。从相同后缀 (`""`/`_red`/`_gate`) 的随机皮肤预制体复制 head/body/hold/tail `Image` (sprite, type, color, material, preserveAspect)。
- 与自定义 PNG 共用同一个 `GetNoteObejct` Postfix（`CustomNoteSkin` 的生成 Hook），开启后会跳过 CustomNotes。预制体 Image 值在每次游玩构建列表时读取一次 (2026-11-14)。
- 皮肤列表、各轨道后缀以及 `ui.Pointer` 检查每次游玩仅执行一次 (v2.4.5)。

## Hook 异常隔离 (v2.7.5)

`StartrailPatternRenderer.Register` Postfix 与 `SetHeadPosition`·`SetNoteLength` Prefix（按音符·每帧）不会把异常泄漏到游戏方法中，仅在首次失败时留下 `[NoteEffects] 노트 효과 훅 실패` 警告。失败时该音符会按游戏原本的位置与长度绘制（仅缺失速度混乱·下隐）。

## 游戏内已有的功能

- **音符抖动**：游戏选项 `NoteShake` ([EVENTS.md](../04-game-reference/EVENTS.md))
- **上隐**：游戏选项“Ceiling Down”
