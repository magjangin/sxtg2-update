[한국어](../../docs/02-systems/PLAY_ASSIST.md) · [English](PLAY_ASSIST.md) · [日本語](../../docs-ja/02-systems/PLAY_ASSIST.md) · [简体中文](../../docs-zh-CN/02-systems/PLAY_ASSIST.md)

> This is a translation of the Korean document.

# Play Assist

Code: `Features/PlayAssist.cs`

The renewed judgment pipeline is `SixtarGate.Play.JudgeProcessor`.

## Session Start Detection

Patching the `JudgeProcessor` constructor **is never called in this build.**
So whichever of `Judge()` / `OnTickEvent` / `SetPressedState` runs first checks if the instance pointer changed; if so, it treats it as a new play and initializes:
- Read judgment windows `_range._timings` (ms) → judgment bar ticks
- Subscribe to `add_OnNoteJudged` → judgment bar dots
- Reload config, initialize custom note skins

## Judgment Flow (Original)

```text
Judge()  (every frame)
  ├─ IsAutoJudge ? ProcessAutoJudge(tick)           judgeID 0, delta 0
  └─ JudgeLongTick(tick)                            0 if held, otherwise 3 (REDSTAR)
     CheckMissBreak(tick)                           3 if head missed
JudgeHeadTick(lane)  (key press)                    0~3 if within range
  └─ All pass through OnTickEvent(JudgeResult)
       → accumulate into JudgeData.TickJudgeList and broadcast OnNoteJudged
         → combo, score, life, result, GearObject.PlayNoteEffect (lane light)
```

## AutoPlay

Sets `IsAutoJudge = true` in `Judge()` / `EnsureSession` (applied once per session), directly using the game's built-in auto path.
Because `set_IsAutoJudge` shares code with 44 functions, it is **only called**, never patched.

## AllPerfect

Sets `result.judgeID = 0` in `OnTickEvent(JudgeResult)` Prefix. Hits, auto, and misses (3) all pass through this function, so combo, score, and results all reflect it. When `AutoPlay=1` is also on, lane lights are not suppressed (v2.4.5).

**Lane light issue (fixed 2026-10-30):** `NoteEffectObject.Play(judge)` does nothing if there is no effect for REDSTAR. Thus the original game shows no light on unpressed long-note body ticks or missed heads.
When AllPerfect turned those into BLUESTAR, BLUESTAR lights turned on, making lanes flash on every tick even when long notes were not pressed.
→ Remember in `OnTickEvent` Prefix whether the original value was 3 (cleared in Finalizer), and skip `GearObject.PlayNoteEffect` (RVA `0x6772E0`) in Prefix only in that case. `OnNoteJudged` → gear is synchronous, so the flag scope matches.

**2026-11-16 reinforcement:** "Suppress only when originally 3" was not enough—reports continued of gear buttons and lane lights illuminating on unpressed lanes (Oriental gear screenshot). So the condition was widened: under AllPerfect, suppress the light if **it was originally 3 OR that tick's lane (`result.tick.LaneIndex`) is not pressed in `PlayAssist.LanePressed` (= mirror of `SetPressedState`)**. For genuinely hit notes, the lane is pressed at the moment of judgment (`SetPressedState` arrives first, and the game delays release via `DelayReleaseLane`). Live test: 3 songs played, symptom gone, 0 crashes/exceptions. Which judgment bypassed the RedStar condition could not be identified (tracing hooks crashed; `AGENTS.md` Section 5).

- Verified facts: `GearObject.animationConnector` on Oriental and default gears only has 15 `PressLane`/`ReleaseLane` (input) animations and no `NoteJudged` animation (`tools/datadump/gear_animations.py`). `PressLane` notifications are sent only from `StartrailPatternPlayer.<SetInputMap>b__0`, and `NoteJudged` (`EJudge`) notifications only from `<RegisterIngameDataNotifier>b__0`. Lane bindings are keyboard-only (`LL='D', L='F', R='J', RR='K', GATE='Space | H', LT='S', RT='L'`, recorded once by KeyViewer at play start) — a virtual gamepad (Flydigi) on the PC is not the cause.

## MaxScore

`ScoreProcessor.UpdateScore` computes `floor(fraction / notes * 1000000.0)` with a native constant (no Transpiler available).
→ In Prefix, swap the `OnScoreUpdate` / `OnReverseScoreUpdate` delegates for `ScoreMath` scaling wrappers (capped at 1 billion, int-saturated) and restore them in `Finalizer` (v2.3.8; early-return at zero cost when `IsMaxScoreCustom == false && ScoreInvertCountdown == false` or `OnReverseScoreUpdate == null`, v2.4.5/v2.4.8).

Starting value for the Score Inversion option: `GearObject.SubscribeObserver` (RVA `0x678FE0`) creates `ReverseScoreObserver` starting at `targetNumber = 1000000f`. Postfix replaces it with MaxScore.

## Score Inversion Countdown

The game's score inversion value is `1000000 − lost points` (measured: stays `1000000` on all perfects).
When `ScoreInvertCountdown=1`, the reverse delegate is replaced with a no-op during the call, and Postfix passes `MaxScore − current score` to the original reverse delegate. It decreases by the points earned and reaches 0 at the end of the song.
(Because `UpdateScore` calls reverse before score, this is handled in Postfix.)

## Blocking Record Saving

Blocked in `PlayRecordModule.RecordPlayData / RecordCoursePlayData / RecordLicensePlayData` Prefixes.
Condition: any of **custom song play (`Core.IsCustomTrackActive`)**, `BlockSave`, AutoPlay, AllPerfect, or MaxScore ≠ 1000000 (v2.4.5).

## Judgment Offset Sign

`JudgeResult.deltaTime = inputTime − noteTime` (negative = early). Because this is opposite to sxtg2, the judgment bar flips the sign so `+` is FAST.

## Hook Exception Isolation (v2.7.5)

`JudgeProcessor.Judge` & `OnTickEvent` Prefixes and `SetPressedState` & `GearObject.SubscribeObserver` Postfixes do not let exceptions escape into game methods, logging `[PlayAssist] 플레이 보조 훅 실패` only on the first failure. Because judgment hooks run on every note, changes to `JudgeResult` fields in a game update risked breaking judgment itself or flooding `Player.log` on every note. On failure, that judgment runs the game's original logic (only AutoPlay/AllPerfect assist is skipped). The record-blocking `bool` Prefixes determine whether the original executes, so they are left as-is. `SourceHygieneTests.MediaHooksAreGuarded` also checks this file.
