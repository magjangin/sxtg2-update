[한국어](../../docs/02-systems/PLAY_ASSIST.md) · [English](../../docs-en/02-systems/PLAY_ASSIST.md) · [日本語](../../docs-ja/02-systems/PLAY_ASSIST.md) · [简体中文](PLAY_ASSIST.md)

> 本文档为韩语原版的翻译。

# 游玩辅助

代码：`Features/PlayAssist.cs`

翻新版判定管线为 `SixtarGate.Play.JudgeProcessor`。

## 检测会话开始

`JudgeProcessor` 构造函数补丁在此构建中**一次也不会被调用**。
因此在 `Judge()` / `OnTickEvent` / `SetPressedState` 中最先被调用的位置若发现实例指针发生变化，就视为新一局游玩并初始化：
- 读取判定范围 `_range._timings` (ms) → 判定条刻度
- 订阅 `add_OnNoteJudged` → 判定条圆点
- 重新读取 config、初始化自定义音符皮肤

## 判定流程（原版）

```text
Judge()  (每帧)
  ├─ IsAutoJudge ? ProcessAutoJudge(tick)           judgeID 0, delta 0
  └─ JudgeLongTick(tick)                            按住则为 0，否则为 3 (REDSTAR)
     CheckMissBreak(tick)                           漏掉头部则为 3
JudgeHeadTick(lane)  (按键输入)                      在范围内则为 0~3
  └─ 全部经过 OnTickEvent(JudgeResult)
       → 写入 JudgeData.TickJudgeList 并广播 OnNoteJudged
         → 连击、分数、生命、结算、GearObject.PlayNoteEffect（轨道灯光）
```

## AutoPlay

在 `Judge()` / `EnsureSession` 中设置 `IsAutoJudge = true`（每次游玩应用 1 次），直接复用游戏内置自动路径。
`set_IsAutoJudge` 与 44 个函数共享代码，因此**仅调用**而不打补丁。

## AllPerfect

在 `OnTickEvent(JudgeResult)` Prefix 中将 `result.judgeID = 0`。击打、自动、Miss (3) 都会经过此函数，因此连击·分数·结算都会生效。若同时开启 `AutoPlay=1` 则不关闭轨道灯光 (v2.4.5)。

**轨道灯光问题（2026-10-30 修复）：** `NoteEffectObject.Play(judge)` 在没有 REDSTAR 对应特效时什么都不会点亮。因此原版游戏在未按住的长条主体 tick 或漏掉的头部上没有灯光。
AllPerfect 将其改为 BLUESTAR 后会点亮 BLUESTAR 灯光，导致没按长条时每个 tick 也像按下轨道一样闪烁。
→ 在 `OnTickEvent` Prefix 中记住原值是否为 3（在 Finalizer 中清除），并在 `GearObject.PlayNoteEffect` (RVA `0x6772E0`) Prefix 中仅在该情况跳过。从 `OnNoteJudged` → 轨道是同步调用，因此标志作用域吻合。

**2026-11-16 强化：** 仅“原本为 3 时关闭”还不够，仍有报告称未按下的轨道亮起了轨道按钮和轨道灯光（Oriental 轨道截图）。因此放宽了条件：开启 AllPerfect 时，**只要原本为 3，或者该 tick 所在轨道 (`result.tick.LaneIndex`) 在 `PlayAssist.LanePressed`（= `SetPressedState` 镜像）中未处于按下状态**，就关闭灯光。真正击打的音符在判定瞬间轨道是按下的（`SetPressedState` 先到达，游戏通过 `DelayReleaseLane` 延迟松开）。实机测试：游玩 3 首曲目，症状消失，崩溃·异常 0 次。未能查明是哪种判定绕过了 RedStar 条件（追踪 Hook 会导致崩溃，`AGENTS.md` 第 5 章）。

- 已确认信息：Oriental·default 轨道的 `GearObject.animationConnector` 只有 15 个 `PressLane`/`ReleaseLane`（输入）动画，没有 `NoteJudged` 动画 (`tools/datadump/gear_animations.py`)。`PressLane` 通知仅由 `StartrailPatternPlayer.<SetInputMap>b__0` 发送，`NoteJudged` (`EJudge`) 通知仅由 `<RegisterIngameDataNotifier>b__0` 发送。轨道键位绑定仅限键盘（`LL='D', L='F', R='J', RR='K', GATE='Space | H', LT='S', RT='L'`，由按键显示在游玩开始时记录一次） — 电脑上的虚拟手柄 (Flydigi) 不是原因。

## MaxScore

`ScoreProcessor.UpdateScore` 使用原生常量计算 `floor(fraction / notes * 1000000.0)`（无法使用 Transpiler）。
→ 在 Prefix 中将 `OnScoreUpdate` / `OnReverseScoreUpdate` 委托替换为 `ScoreMath` 倍率包装器（上限 10 亿·int 饱和），并在 `Finalizer` 中还原（v2.3.8；若 `IsMaxScoreCustom == false && ScoreInvertCountdown == false` 或 `OnReverseScoreUpdate == null` 则提前返回实现零开销通过，v2.4.5/v2.4.8）。

分数反转选项的初始值：`GearObject.SubscribeObserver` (RVA `0x678FE0`) 创建 `ReverseScoreObserver` 并以 `targetNumber = 1000000f` 开始。在 Postfix 中将其替换为 MaxScore。

## 分数反转倒计时

游戏的分数反转值为 `1000000 − 丢失分数`（实测：全 Perfect 时始终保持 1000000）。
若 `ScoreInvertCountdown=1`，则先将 reverse 委托替换为空函数，并在 Postfix 中向原本的 reverse 传入 `满分 − 本次分数`。随着获得分数递减，曲终归 0。
（由于 `UpdateScore` 先调用 reverse 再调用 score，因此在 Postfix 中处理。）

## 拦截记录保存

在 `PlayRecordModule.RecordPlayData / RecordCoursePlayData / RecordLicensePlayData` Prefix 中拦截。
条件：满足**自制曲目游玩 (`Core.IsCustomTrackActive`)**、`BlockSave`、AutoPlay、AllPerfect、MaxScore ≠ 1000000 中的任一项 (v2.4.5)。

## 判定偏移符号

`JudgeResult.deltaTime = inputTime − noteTime`（负数 = 偏快）。与 sxtg2 相反，因此判定条会翻转符号使 `+` 表示 FAST。

## Hook 异常隔离 (v2.7.5)

`JudgeProcessor.Judge`·`OnTickEvent` Prefix 与 `SetPressedState`·`GearObject.SubscribeObserver` Postfix 不会把异常泄漏到游戏方法中，仅在首次失败时留下 `[PlayAssist] 플레이 보조 훅 실패` 警告。判定 Hook 每个音符都会调用，若更新改变了 `JudgeResult` 字段等，曾存在导致判定本身中断或每个音符都刷写 `Player.log` 的风险。失败时该判定按游戏原版逻辑走（仅缺少 AutoPlay·AllPerfect 辅助）。拦截记录的 `bool` Prefix 决定原函数是否执行，因此保留原样。`SourceHygieneTests.MediaHooksAreGuarded` 也会检查此文件。
