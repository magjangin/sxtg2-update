using System;
using HarmonyLib;
using MelonLoader;
using Il2CppSixtarGate;
using Il2CppSixtarGate.Play;
using SixtarGateMod.Managers;

namespace SixtarGateMod.Features;

/// <summary>
/// Renewal play scene (Renewal_Play / StartrailPatternPlayer) hooks for the sxtg2 [플레이] options and the
/// judge / key-press feed used by the judgment bar and key viewer.
///
/// Every patched address here was checked against script.json for identical-code folding: tiny getters and
/// setters (e.g. JudgeProcessor.set_IsAutoJudge, shared by 44 methods) must not be patched, only called.
/// </summary>
public static class PlayAssist
{
    public static JudgeProcessor? CurrentJudge { get; private set; }
    public static bool IsPlaying => CurrentJudge is not null && !CurrentJudge.WasCollected;

    /// <summary>Judge window per EJudge id in ms (BlueStar, WhiteStar, YellowStar, RedStar), read from JudgeRange.</summary>
    public static readonly float[] RangeMs = { 36f, 85f, 136f, 187f };

    /// <summary>Pressed state per SixtarGate.Play.LaneIndex (LL, L, R, RR, Gate, LT, RT).</summary>
    public static readonly bool[] LanePressed = new bool[7];

    public static void EndPlay(bool resetSessionPointer = false)
    {
        // Keep _currentJudgePtr by default: if an additive scene load triggers EndPlay while the same
        // processor is still judging, EnsureSession re-arms it without subscribing OnNoteJudged twice.
        // On definite session boundaries (GotoPlayScene / MusicSelect / Result), reset it so IL2CPP
        // native address reuse on the next play cannot skip EnsureSession.
        if (resetSessionPointer)
            _currentJudgePtr = IntPtr.Zero;
        _autoJudgeApplied = false;
        _suppressFlash = false;
        CurrentJudge = null;
        Array.Clear(LanePressed, 0, LanePressed.Length);
        ScoreProcessor_UpdateScore_Patch.ResetCache();

        // EndPlay는 GotoPlayScene Prefix·GotoMusicSelect Postfix 안에서도 불린다. 여기서 예외가 새면 IL2CPP 트램펄린이
        // 원본 호출까지 끊어 곡이 시작되지 않거나 곡 선택으로 돌아가지 못한다. 또 한 모듈 정리가 실패해도 나머지
        // 모듈(노트 훅 해제·오버레이 숨김 등)은 정리돼야 다음 플레이에 이전 곡 상태가 남지 않는다(v2.6.1).
        Cleanup(PauseWatch.Reset, "PauseWatch");
        Cleanup(Overlay.HideAll, "Overlay");
        Cleanup(NoteEffects.EndPlay, "NoteEffects");
        Cleanup(CustomNoteSkin.ResetForNewPlay, "CustomNoteSkin");
        Cleanup(RandomNoteSkin.EndPlay, "RandomNoteSkin");
        Cleanup(JudgmentBar.Reset, "JudgmentBar");
        Cleanup(KeyViewer.ResetBindings, "KeyViewer");
    }

    private static readonly System.Collections.Generic.HashSet<string> CleanupErrorLogged = new(StringComparer.Ordinal);

    private static void Cleanup(Action step, string module)
    {
        try { step(); }
        catch (Exception ex)
        {
            // 같은 모듈 정리 실패는 한 번만 경고로 남긴다(씬마다 반복되므로).
            if (CleanupErrorLogged.Add(module))
                Melon<Core>.Logger.Warning($"[PlayAssist] 플레이 종료 정리 중 {module} 오류(나머지 정리는 계속, 이후 같은 오류는 생략): {ex}");
        }
    }

    // A new JudgeProcessor is built for every play (and restart). A Harmony patch on its constructor never fires in
    // this IL2CPP build, so set up lazily from the first instance call of each new processor (pointer changes).
    private static IntPtr _currentJudgePtr;
    private static bool _autoJudgeApplied;
    private static Il2CppSystem.Action<IJudgeProcessor.ISixtarJudgeData>? _onNoteJudgedHandler;

    private static void EnsureSession(JudgeProcessor jp)
    {
        if (jp == null) return;
        if (jp.Pointer == _currentJudgePtr)
        {
            if (CurrentJudge is null) CurrentJudge = jp;
            return;
        }
        _currentJudgePtr = jp.Pointer;
        _autoJudgeApplied = false;
        try
        {
            ModConfig.ReloadIfChanged();
            CurrentJudge = jp;
            Array.Clear(LanePressed, 0, LanePressed.Length);
            ReadJudgeRanges(jp);
            if (ModConfig.AutoPlay)
            {
                jp.IsAutoJudge = true;
                _autoJudgeApplied = true;
            }

            if (ModConfig.EnableJudgmentBar)
            {
                _onNoteJudgedHandler ??= new Action<IJudgeProcessor.ISixtarJudgeData>(OnNoteJudged);
                jp.add_OnNoteJudged(_onNoteJudgedHandler);
            }

            Melon<Core>.Logger.Msg(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                $"[PlayAssist] 플레이 시작: AutoPlay={ModConfig.AutoPlay}, AllPerfect={ModConfig.AllPerfect}, MaxScore={ModConfig.MaxScore:0}, 판정 범위(ms)={RangeMs[0]:0}/{RangeMs[1]:0}/{RangeMs[2]:0}/{RangeMs[3]:0}"));
        }
        catch (Exception ex)
        {
            Melon<Core>.Logger.Error($"[PlayAssist] 판정 처리기 초기화 실패: {ex}");
        }
    }

    /// <summary>게임 기본 판정 범위(ms). 새 판정 처리기의 JudgeRange에 빠진 id가 있으면 이전 곡의 값이 아니라 이 값을 쓴다.</summary>
    private static readonly float[] DefaultRangeMs = { 36f, 85f, 136f, 187f };

    private static void ReadJudgeRanges(JudgeProcessor jp)
    {
        // 판정 범위는 곡(판정 처리기)마다 다시 읽는다: 전에는 이전 곡에서 읽은 값이 남아, 새 처리기의 범위 목록에
        // 빠진 판정이 있거나 읽기에 실패하면 판정바 눈금이 이전 곡 기준으로 그려졌다(v2.6.1).
        Array.Copy(DefaultRangeMs, RangeMs, RangeMs.Length);
        var timings = jp._range?._timings;
        if (timings == null) return;
        for (int i = 0; i < timings.Count; i++)
        {
            var unit = timings[i];
            if (unit != null && unit.id >= 0 && unit.id < RangeMs.Length && float.IsFinite(unit.range) && unit.range > 0f)
                RangeMs[unit.id] = unit.range * 1000f;
        }
    }

    private static void OnNoteJudged(IJudgeProcessor.ISixtarJudgeData data)
    {
        // 판정바를 끈 플레이: 전에는 그래도 판정마다 IL2CPP 속성 3~4개를 읽고 문자열을 만들어 HitHistory에 쌓았고,
        // 그리지 않으니 오래된 틱도 지워지지 않아 곡 끝까지 판정 수만큼 늘어났다.
        if (!ModConfig.EnableJudgmentBar) return;
        try
        {
            // Long notes report every tick; only the head tick carries a real input offset.
            var ticks = data?.TickJudgeList;
            if (data == null || ticks == null || ticks.Count != 1) return;
            JudgmentBar.RegisterHit(data.DeltaTime, (int)data.Taken);
        }
        catch (Exception ex) { Core.DebugLog($"[PlayAssist] OnNoteJudged 처리 실패: {ex.Message}"); }
    }

    // AutoPlay: the renewal JudgeProcessor already has an auto-judge path (ProcessAutoJudge, judgeID 0, delta 0).
    [HarmonyPatch(typeof(JudgeProcessor), nameof(JudgeProcessor.Judge))]
    public static class JudgeProcessor_Judge_Patch
    {
        private static bool _warned;
        public static void Prefix(JudgeProcessor? __instance)
        {
            try
            {
                if (__instance == null) return;
                EnsureSession(__instance);
                if (ModConfig.AutoPlay && !_autoJudgeApplied)
                {
                    __instance.IsAutoJudge = true;
                    _autoJudgeApplied = true;
                }
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[PlayAssist] Judge 훅 실패(게임 판정대로)", ex); }
        }
    }

    // AllPerfect: every tick result (hit, auto or Missbreak's judgeID 3) funnels through OnTickEvent before it is
    // appended to the note's TickJudgeList and broadcast, so forcing judgeID 0 here turns it into BlueStar everywhere.
    [HarmonyPatch(typeof(JudgeProcessor), nameof(JudgeProcessor.OnTickEvent))]
    public static class JudgeProcessor_OnTickEvent_Patch
    {
        private static bool _warned;
        public static void Prefix(JudgeProcessor? __instance, JudgeResult? result)
        {
            try
            {
                if (__instance == null) return;
                EnsureSession(__instance);
                _suppressFlash = false;
                if (ModConfig.AllPerfect && !ModConfig.AutoPlay && result != null)
                {
                    // 원래 RedStar(놓침)였거나, 그 노트 레인이 지금 눌려 있지 않으면 불빛만 끈다. 진짜 친 노트는 판정 시점에
                    // 레인이 눌려 있다(SetPressedState는 판정보다 먼저 오고, 게임이 떼기를 DelayReleaseLane으로 늦춤).
                    // AutoPlay는 SetPressedState를 거치지 않으므로 AutoPlay 중에는 불빛을 끄지 않는다.
                    bool miss = result.judgeID == (int)EJudge.RedStar;
                    result.judgeID = 0;
                    _suppressFlash = !__instance.IsAutoJudge && (miss || !IsTickLanePressed(result));
                }
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[PlayAssist] OnTickEvent 훅 실패(게임 판정대로)", ex); }
        }

        public static void Finalizer() => _suppressFlash = false;
    }

    private static bool IsTickLanePressed(JudgeResult result)
    {
        try
        {
            var tick = result.tick;
            if (tick == null) return true; // 모르면 원래대로 불빛 재생
            int lane = (int)tick.LaneIndex;
            return lane < 0 || lane >= LanePressed.Length || LanePressed[lane];
        }
        catch (Exception) { return true; } // 틱·레인 정보 조회 실패 시 기본 불빛 재생 유지
    }

    // Set while OnTickEvent broadcasts a tick that AllPerfect turned into BlueStar but no key was pressed for:
    // an unpressed long-note tick from JudgeLongTick, a missed head from CheckMissBreak/Missbreak, or any other
    // judgement on a lane that is not held. OnNoteJudged reaches the gear synchronously.
    private static bool _suppressFlash;

    // GearObject.PlayNoteEffect -> NoteEffectObject.Play(judge) skips RedStar (no effect entry), so vanilla shows no
    // hit flash for missed ticks. Converted to BlueStar they lit the lane and the gear button as if the key were
    // pressed. Keep the BlueStar for score/combo, drop only the flash.
    // (2026-11-16: RedStar 조건만으로는 안 누른 레인 불빛이 계속 보고돼 "레인이 안 눌림" 조건을 추가.)
    [HarmonyPatch(typeof(GearObject), nameof(GearObject.PlayNoteEffect))]
    public static class GearObject_PlayNoteEffect_Patch
    {
        public static bool Prefix() => !_suppressFlash;
    }

    // Key viewer feed: LaneComposer press/release events land here (lane = LaneIndex value).
    [HarmonyPatch(typeof(JudgeProcessor), nameof(JudgeProcessor.SetPressedState))]
    public static class JudgeProcessor_SetPressedState_Patch
    {
        private static bool _warned;
        public static void Postfix(JudgeProcessor __instance, int lane, bool pressed)
        {
            try
            {
                EnsureSession(__instance);
                if (lane >= 0 && lane < LanePressed.Length)
                    LanePressed[lane] = pressed;
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[PlayAssist] SetPressedState 훅 실패(게임 판정대로)", ex); }
        }
    }

    /// <summary>Score at a full combo of BLUESTARs: MaxScore, or the game's 1,000,000.</summary>
    private static int MaxScoreTotal => ModConfig.IsMaxScoreCustom ? ScoreMath.Total(ModConfig.MaxScore) : ScoreProcessor.MAX_SCORE;

    // UpdateScore computes floor(fraction / notes * 1000000.0) natively (no IL to transpile), then raises
    // OnReverseScoreUpdate (1000000 - points lost so far, for the game's ScoreInvert option) and OnScoreUpdate.
    // The delegates are swapped for the duration of the call:
    //   MaxScore: both values scaled to MaxScore.
    //   ScoreInvertCountdown: the reverse value becomes MaxScore - score (counts down by every point earned and
    //   reaches 0 at a perfect end) and is raised from the postfix, after OnScoreUpdate gave this call's score.
    [HarmonyPatch(typeof(ScoreProcessor), nameof(ScoreProcessor.UpdateScore))]
    public static class ScoreProcessor_UpdateScore_Patch
    {
        private static IntPtr _cachedScorePtr, _cachedReversePtr;
        private static Il2CppSystem.Action<int>? _cachedScoreWrapper, _cachedReverseWrapper, _noOp;
        private static int _lastScore;
        private static bool _scored;
        private static bool _prefixWarned, _postfixWarned, _finalizerWarned;

        private static int Scale(int v) => ModConfig.IsMaxScoreCustom ? ScoreMath.Scale(v, ModConfig.MaxScore) : v;

        public static void Prefix(ScoreProcessor __instance, out (Il2CppSystem.Action<int>? score, Il2CppSystem.Action<int>? reverse) __state)
        {
            __state = (null, null);
            try
            {
                if (__instance == null) return;
                bool customMax = ModConfig.IsMaxScoreCustom;
                bool wantCountdown = ModConfig.ScoreInvertCountdown;
                if (!customMax && !wantCountdown) return;

                var reverse = __instance.OnReverseScoreUpdate;
                if (!customMax && reverse == null) return;

                var score = __instance.OnScoreUpdate;
                bool countdown = wantCountdown && reverse != null && score != null;
                if (!customMax && !countdown) return;

                __state = (score, reverse);
                _scored = false;
                if (score != null) __instance.OnScoreUpdate = ScoreWrapper(score);
                if (reverse != null)
                    __instance.OnReverseScoreUpdate = countdown ? NoOp() : ReverseWrapper(reverse);
            }
            catch (Exception ex) { Core.WarnOnce(ref _prefixWarned, "[PlayAssist] 점수 훅 Prefix 실패(게임 점수대로)", ex); }
        }

        public static void Postfix((Il2CppSystem.Action<int>? score, Il2CppSystem.Action<int>? reverse) __state)
        {
            try
            {
                if (ModConfig.ScoreInvertCountdown && __state.reverse != null && _scored)
                    __state.reverse.Invoke(Math.Max(0, MaxScoreTotal - _lastScore));
            }
            catch (Exception ex) { Core.WarnOnce(ref _postfixWarned, "[PlayAssist] 점수 훅 Postfix 실패(게임 점수대로)", ex); }
        }

        public static void Finalizer(ScoreProcessor __instance, (Il2CppSystem.Action<int>? score, Il2CppSystem.Action<int>? reverse) __state)
        {
            if (__state.score is null && __state.reverse is null) return;
            try
            {
                if (__instance == null) return;
                if (__state.score != null) __instance.OnScoreUpdate = __state.score;
                if (__state.reverse != null) __instance.OnReverseScoreUpdate = __state.reverse;
            }
            catch (Exception ex) { Core.WarnOnce(ref _finalizerWarned, "[PlayAssist] 점수 훅 복원 실패", ex); }
        }

        private static Il2CppSystem.Action<int> ScoreWrapper(Il2CppSystem.Action<int> original)
        {
            if (_cachedScoreWrapper != null && _cachedScorePtr == original.Pointer) return _cachedScoreWrapper;
            Action<int> wrapper = v =>
            {
                _lastScore = Scale(v);
                _scored = true;
                original.Invoke(_lastScore);
            };
            _cachedScoreWrapper = wrapper;
            _cachedScorePtr = original.Pointer;
            return _cachedScoreWrapper;
        }

        private static Il2CppSystem.Action<int> ReverseWrapper(Il2CppSystem.Action<int> original)
        {
            if (_cachedReverseWrapper != null && _cachedReversePtr == original.Pointer) return _cachedReverseWrapper;
            Action<int> wrapper = v => original.Invoke(Scale(v));
            _cachedReverseWrapper = wrapper;
            _cachedReversePtr = original.Pointer;
            return _cachedReverseWrapper;
        }

        private static Il2CppSystem.Action<int> NoOp()
        {
            if (_noOp == null)
            {
                Action<int> nothing = _ => { };
                _noOp = nothing;
            }
            return _noOp;
        }

        public static void ResetCache()
        {
            _cachedScoreWrapper = null;
            _cachedScorePtr = IntPtr.Zero;
            _cachedReverseWrapper = null;
            _cachedReversePtr = IntPtr.Zero;
            _lastScore = 0;
            _scored = false;
        }
    }

    // MaxScore with the game's ScoreInvert option: SubscribeObserver builds the ReverseScoreObserver inline with a
    // hard-coded start of 1000000 (score.targetNumber = 1000000f, StartUpdater(0, 0)); the scaled
    // OnReverseScoreUpdate only arrives with the first judged note, so the counter started at 1,000,000.
    [HarmonyPatch(typeof(GearObject), nameof(GearObject.SubscribeObserver))]
    public static class GearObject_SubscribeObserver_Patch
    {
        private static bool _warned;
        public static void Postfix(GearObject __instance)
        {
            try
            {
                if (!ModConfig.IsMaxScoreCustom || __instance == null) return;
                var score = __instance.score;
                if (score == null || Math.Abs(score.targetNumber - ScoreProcessor.MAX_SCORE) > 0.5f) return;
                score.targetNumber = MaxScoreTotal;
                score.StartUpdater(0f, 0f);
            }
            catch (Exception ex) { Core.WarnOnce(ref _warned, "[PlayAssist] SubscribeObserver 훅 실패(게임 판정대로)", ex); }
        }
    }

    private static bool ShouldBlockRecord => Core.IsCustomTrackActive || ModConfig.ShouldBlockRecord;

    // BlockSave: PlayRecordModule writes the local best-score / play-count files after the result screen.
    [HarmonyPatch(typeof(PlayRecordModule), nameof(PlayRecordModule.RecordPlayData))]
    [CriticalPatch("커스텀/AllPerfect/어시스트 플레이 시 로컬·서버 기록 저장 차단")]
    public static class PlayRecordModule_RecordPlayData_Patch
    {
        public static bool Prefix(ref bool __result)
        {
            if (!ShouldBlockRecord) return true;
            Melon<Core>.Logger.Msg("[PlayAssist] 플레이 기록 저장 차단 (CustomTrack/BlockSave/AutoPlay/AllPerfect/MaxScore)");
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(PlayRecordModule), nameof(PlayRecordModule.RecordCoursePlayData))]
    [CriticalPatch("커스텀/AllPerfect/어시스트 코스 플레이 기록 저장 차단")]
    public static class PlayRecordModule_RecordCoursePlayData_Patch
    {
        public static bool Prefix() => !ShouldBlockRecord;
    }

    [HarmonyPatch(typeof(PlayRecordModule), nameof(PlayRecordModule.RecordLicensePlayData))]
    [CriticalPatch("커스텀/AllPerfect/어시스트 라이선스 플레이 기록 저장 차단")]
    public static class PlayRecordModule_RecordLicensePlayData_Patch
    {
        public static bool Prefix() => !ShouldBlockRecord;
    }

    // RVA 0x7C1360, ICF=1
    [HarmonyPatch(typeof(PlayRecordModule), nameof(PlayRecordModule.RecordAdventurePlayData))]
    [CriticalPatch("커스텀/AllPerfect/어시스트 어드벤처 플레이 기록 저장 차단")]
    public static class PlayRecordModule_RecordAdventurePlayData_Patch
    {
        public static bool Prefix() => !ShouldBlockRecord;
    }

    // 곡 목록으로 돌아갈 때의 EndPlay는 Core.SixtarGlobal_GotoMusicSelect_Patch.Postfix에서 부른다(같은 대상 패치 통합).
}
