using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using Il2Cpp;
using Il2CppRhythmGame;
using Il2CppSixtarGate;
using Il2CppSixtarGate.MusicSelect;
using Il2CppSixtarGate.Play;
using SixtarGateMod.Managers;

namespace SixtarGateMod.Features;

/// <summary>
/// 무인 점검(config.txt <c>SmokeTest=1</c>, 기본 꺼짐). 타이틀 → 모드 선택 → 곡 선택 → 커스텀 곡 자동 연주 → 결과 화면까지
/// 게임 함수로 스스로 넘어가고 로그에 <c>[SmokeTest] PASS</c> 또는 <c>FAIL</c> 한 줄을 남긴다.
/// 판정된 노트는 UserData\playtest-notes.txt에 "레인 시각(초) 판정" 줄로 남겨, tools/playtest/run.py가 따로 계산한 시각과 대조한다.
/// 켜져 있는 동안 자동 연주·기록 저장 차단은 <see cref="ModConfig"/>가 강제하고, 소리는 나지 않는다.
/// 훅은 켰을 때만 붙인다. [HarmonyPatch] 특성을 쓰면 꺼져 있어도 매 판정마다 불리므로 쓰지 않는다.
/// </summary>
public static class SmokeTest
{
    /// <summary>tools/playtest/run.py가 만드는 시험 곡. 없으면 hwa의 첫 곡으로 점검한다.</summary>
    private const string TestSongTitle = "000 playtest";
    private const float TickSeconds = 0.25f, SettleSeconds = 5f, ResultSeconds = 3f, ScreenTimeoutSeconds = 120f;

    private enum Step { Title, ModeSelect, MusicSelect, Playing, Done }

    private static readonly List<string> Notes = new();
    private static string _scene = "", _song = "";
    private static float _enteredAt, _nextTick;
    private static int _notBest;
    private static Step _step;
    private static bool _muted, _recordWarned;

    public static bool Enabled { get; private set; }

    public static void Begin(HarmonyLib.Harmony harmony)
    {
        if (!ModConfig.SmokeTest) return;
        try
        {
            Notes.Clear();
            _notBest = 0;
            _step = Step.Title;
            _scene = _song = "";
            _enteredAt = _nextTick = 0f;
            _muted = false;
            _recordWarned = false;
            harmony.Patch(AccessTools.Method(typeof(JudgeProcessor), nameof(JudgeProcessor.OnTickEvent)),
                postfix: new HarmonyMethod(typeof(SmokeTest), nameof(RecordTick)));
            harmony.Patch(AccessTools.Method(typeof(StartrailPatternPlayer), nameof(StartrailPatternPlayer.OnApplicationFocus)),
                prefix: new HarmonyMethod(typeof(SmokeTest), nameof(IgnoreFocusLoss)));
            Enabled = true;
            Melon<Core>.Logger.Msg("[SmokeTest] 무인 점검을 시작합니다. 소리 없이 커스텀 곡 하나를 자동 연주합니다. 평소처럼 플레이하려면 config.txt에서 SmokeTest=0으로 되돌리세요.");
        }
        catch (Exception ex)
        {
            Finish(false, $"준비 실패: {ex}");
        }
    }

    public static void OnSceneLoaded(string? sceneName)
    {
        _scene = sceneName ?? "";
        _enteredAt = Time.realtimeSinceStartup;
    }

    public static void Tick()
    {
        float now = Time.realtimeSinceStartup;
        if (now < _nextTick) return;
        _nextTick = now + TickSeconds;
        try
        {
            Application.runInBackground = true;
            if (!_muted) _muted = TryMute();
            if (_step != Step.Done) Advance(now - _enteredAt);
        }
        catch (Exception ex)
        {
            Finish(false, $"{_step} 단계에서 예외: {ex}");
        }
    }

    private static void Advance(float stayed)
    {
        if (_step == Step.Title && _scene.Contains("Title") && stayed > SettleSeconds)
        {
            _step = Step.ModeSelect;
            SixtarGlobal.GotoModeSelect("");
        }
        else if (_step == Step.ModeSelect && _scene.Contains("ModeSelect") && stayed > SettleSeconds)
        {
            _step = Step.MusicSelect;
            SixtarGlobal.GotoMusicSelect();
        }
        else if (_step == Step.MusicSelect && _scene.Contains("MusicSelect") && stayed > SettleSeconds)
        {
            var tracks = UnityEngine.Object.FindObjectOfType<TrackSelectController>()?.GetTracks(Core.CUSTOM_CATEGORY_NAME);
            if (tracks != null) StartSong(tracks);
        }
        else if (_step == Step.Playing && _scene == "Result" && stayed > ResultSeconds)
        {
            AtomicFile.WriteAllLines(Path.Combine(MelonEnvironment.UserDataDirectory, "playtest-notes.txt"), Notes);
            Finish(Notes.Count > 0 && _notBest == 0, $"'{_song}' 결과 화면까지 감, 판정된 노트 {Notes.Count}개, 최고 판정이 아닌 노트 {_notBest}개");
        }
        else if (stayed > ScreenTimeoutSeconds && _scene != "Renewal_Play")
        {
            Finish(false, $"{_step} 단계에서 '{_scene}' 화면을 벗어나지 못함");
        }
    }

    private static void StartSong(Il2CppSystem.Collections.Generic.List<ITrack> tracks)
    {
        ITrack? chosen = null;
        for (int i = 0; i < tracks.Count; i++)
        {
            var track = tracks[i];
            if (track == null) continue;
            if (track.DisplayName == TestSongTitle) { chosen = track; break; }
            // hwa에 곡이 없을 때 뜨는 1노트 자리표시 곡은 점검 대상이 아니다.
            if (chosen is null && CustomTrackManager.FindAlbum(track.TrackID) is { HasCustomBms: true }) chosen = track;
        }
        if (chosen is null)
        {
            Finish(false, "CUSTOM 목록에 점검할 곡이 없음(hwa 폴더에 곡을 넣어 주세요)");
            return;
        }
        _step = Step.Playing;
        _song = chosen.DisplayName;
        SixtarGlobal.GotoPlayScene(chosen, ELevels.Nova, EPlayStyle.STANDARD);
    }

    private static void Finish(bool ok, string detail)
    {
        _step = Step.Done;
        string line = $"[SmokeTest] {(ok ? "PASS" : "FAIL")} — {detail}";
        if (ok) Melon<Core>.Logger.Msg(line);
        else Melon<Core>.Logger.Error(line);
    }

    private static bool TryMute()
    {
        try
        {
            Il2CppFMODUnity.RuntimeManager.CoreSystem.getMasterChannelGroup(out var group);
            group.setMute(true);
            return true;
        }
        catch (Exception)
        {
            return false; // FMOD가 준비되기 전이다. 다음 차례에 다시 한다.
        }
    }

    public static void RecordTick(JudgeResult? result)
    {
        try
        {
            var tick = result?.tick;
            if (tick is null) return;
            if (result!.judgeID != 0) _notBest++;
            Notes.Add(string.Create(CultureInfo.InvariantCulture, $"{tick.LaneIndex} {tick.HeadTiming:R} {result.judgeID}"));
        }
        catch (Exception ex) { Core.WarnOnce(ref _recordWarned, "[SmokeTest] 판정 기록 실패", ex); }
    }

    /// <summary>곡 시작 전에 창이 뒤로 가면 게임이 시작하자마자 일시정지해 점검이 끝나지 않는다. 다른 창을 써도 끝까지 돌도록 이 신호를 무시한다.</summary>
    public static bool IgnoreFocusLoss(bool __0) => __0;
}
