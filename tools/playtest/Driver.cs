using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using HarmonyLib;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using Il2Cpp;
using Il2CppSixtarGate;
using Il2CppSixtarGate.MusicSelect;
using Il2CppSixtarGate.Play;

[assembly: MelonInfo(typeof(Playtest.Driver), "playtest", "1.0", "화영왕")]
[assembly: MelonGame]

namespace Playtest;

/// <summary>
/// 타이틀 → 모드 선택 → 곡 선택 → 시험 곡 자동 연주 → 결과 화면까지 스스로 넘어가며, 게임이 판정한 노트의 시각을
/// UserData\playtest-notes.txt 에 "레인 시각(초) 판정" 줄로 남긴다. 화면 전환은 모두 게임 함수로 한다(키 입력 없음).
/// </summary>
public class Driver : MelonMod
{
    private const string Title = "000 playtest";
    private static readonly List<string> Notes = new();
    private static string _scene = "";
    private static float _enteredAt, _nextTick;
    private static int _step;
    private static bool _muted;

    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        _scene = sceneName ?? "";
        _enteredAt = Time.realtimeSinceStartup;
        LoggerInstance.Msg($"SCENE {_scene}");
    }

    public override void OnUpdate()
    {
        float now = Time.realtimeSinceStartup;
        if (now < _nextTick) return;
        _nextTick = now + 0.25f;
        float stayed = now - _enteredAt;
        try
        {
            Application.runInBackground = true;
            if (!_muted) _muted = Mute();
            if (_step == 0 && _scene.Contains("Title") && stayed > 5f)
            {
                _step = 1;
                SixtarGlobal.GotoModeSelect("");
            }
            else if (_step == 1 && _scene.Contains("ModeSelect") && stayed > 5f)
            {
                _step = 2;
                SixtarGlobal.GotoMusicSelect();
            }
            else if (_step == 2 && _scene.Contains("MusicSelect") && stayed > 5f)
            {
                var tracks = UnityEngine.Object.FindObjectOfType<TrackSelectController>()?.GetTracks("CUSTOM");
                if (tracks == null) return;
                for (int i = 0; i < tracks.Count; i++)
                {
                    if (tracks[i].DisplayName != Title) continue;
                    _step = 3;
                    SixtarGlobal.GotoPlayScene(tracks[i], ELevels.Nova, EPlayStyle.STANDARD);
                    return;
                }
                _step = 9;
                LoggerInstance.Error($"FAIL 시험 곡 '{Title}'이 CUSTOM 목록에 없음");
            }
            else if (_step == 3 && _scene == "Result" && stayed > 3f)
            {
                _step = 4;
                File.WriteAllLines(Path.Combine(MelonEnvironment.UserDataDirectory, "playtest-notes.txt"), Notes);
                LoggerInstance.Msg($"DONE {Notes.Count}");
            }
        }
        catch (Exception ex)
        {
            _nextTick = now + 2f;
            LoggerInstance.Error($"FAIL step{_step}: {ex}");
        }
    }

    private static bool Mute()
    {
        // 음원은 FMOD 로 나간다. 준비 전이면 예외가 나므로 될 때까지 다시 시도한다.
        try
        {
            Il2CppFMODUnity.RuntimeManager.CoreSystem.getMasterChannelGroup(out var group);
            group.setMute(true);
            return true;
        }
        catch { return false; }
    }

    [HarmonyPatch(typeof(JudgeProcessor), nameof(JudgeProcessor.OnTickEvent))]
    private static class OnTickEvent
    {
        private static void Postfix(JudgeResult result)
        {
            try
            {
                var tick = result?.tick;
                if (tick != null)
                    Notes.Add(string.Create(CultureInfo.InvariantCulture, $"{tick.LaneIndex} {tick.HeadTiming:R} {result.judgeID}"));
            }
            catch (Exception ex) { MelonLogger.Error($"FAIL 판정 기록: {ex.Message}"); }
        }
    }

    /// <summary>곡 시작 전에 창이 뒤로 가면 게임이 시작하자마자 일시정지해 점검이 끝나지 않는다. 다른 창을 써도 끝까지 돌도록 이 신호를 무시한다.</summary>
    [HarmonyPatch(typeof(StartrailPatternPlayer), nameof(StartrailPatternPlayer.OnApplicationFocus))]
    private static class IgnoreFocusLoss
    {
        private static bool Prefix(bool __0)
        {
            if (!__0) MelonLogger.Msg("[playtest] 창이 뒤로 감: 게임의 일시정지를 막음");
            return __0;
        }
    }
}
