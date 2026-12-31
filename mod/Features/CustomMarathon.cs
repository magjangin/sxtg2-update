using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
using Il2Cpp;
using Il2CppSixtarGate;
using Il2CppSixtarGate.Play;
using SixtarGateMod.Managers;

namespace SixtarGateMod.Features;

/// <summary>
/// sxtg2 [커스텀 곡 마라톤]: starting a custom song queues every other custom song in random order; leaving the
/// result screen (Enter, or CustomMarathonAutoNext seconds) starts the next one instead of returning to the song
/// list, Esc on the result screen ends the run. The result screen leaves through SixtarGlobal.GotoMusicSelect,
/// which Core diverts through <see cref="TryContinue"/>.
/// </summary>
public static class CustomMarathon
{
    private static readonly List<ITrack> Queue = new();
    private static int _played, _total;
    private static ELevels _level;
    private static EPlayStyle _style;
    private static bool _startingNext;
    private static float _resultShownAt = -1f;
    private static bool _autoAdvanced;

    public static bool IsActive { get; private set; }
    public static bool IsShowingResultBanner => IsActive && _resultShownAt >= 0f;

    /// <summary>Set while TryContinue starts the next song, so GotoMusicSelect's postfixes keep the custom-track state.</summary>
    public static bool DivertingMusicSelect { get; set; }

    /// <summary>Called from the GotoPlayScene prefix for every play start.</summary>
    public static void OnPlayStarting(ITrack track, ELevels level, EPlayStyle style, bool isCustom)
    {
        _level = level;
        _style = style;
        _resultShownAt = -1f;
        if (_startingNext) { _startingNext = false; return; }

        IsActive = false;
        Queue.Clear();
        if (!ModConfig.CustomMarathon || !isCustom || track == null) return;

        var all = Core.TrackSelectController_GetTracks_Patch.CachedCustomTracks;
        if (all == null || all.Count < 2) return;

        var rng = new System.Random();
        // 시작 곡 ID는 한 번만 읽는다(전에는 곡마다 IL2CPP 문자열 마샬링을 다시 했다, v2.10.8).
        string? startId = track.TrackID;
        for (int i = 0; i < all.Count; i++)
        {
            var t = all[i];
            if (t != null && !string.Equals(t.TrackID, startId, StringComparison.OrdinalIgnoreCase)) Queue.Add(t);
        }
        for (int i = Queue.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (Queue[i], Queue[j]) = (Queue[j], Queue[i]);
        }
        _played = 1;
        _total = Queue.Count + 1;
        IsActive = Queue.Count > 0;
        if (IsActive)
            Melon<Core>.Logger.Msg($"[Marathon] '{track.DisplayName}'부터 시작: 커스텀 곡 {_total}곡");
    }

    private static bool _transitioning;

    public static void OnSceneLoaded(string sceneName)
    {
        _transitioning = false;
        if (!IsActive || string.IsNullOrEmpty(sceneName)) return;
        if (string.Equals(sceneName, "Result", StringComparison.OrdinalIgnoreCase))
        {
            _resultShownAt = Time.time;
            _autoAdvanced = false;
            _bannerSecond = -1;
            _banner = "";
        }
        else
        {
            _resultShownAt = -1f;
            if (!_startingNext && !IsPlayFlowScene(sceneName))
            {
                IsActive = false;
                Queue.Clear();
            }
        }
    }

    private static bool IsPlayFlowScene(string sceneName)
        => string.Equals(sceneName, "Renewal_Play", StringComparison.OrdinalIgnoreCase)
           || string.Equals(sceneName, "Loading", StringComparison.OrdinalIgnoreCase)
           || sceneName.IndexOf("PlayLoading", StringComparison.OrdinalIgnoreCase) >= 0;

    /// <summary>
    /// 마라톤을 접고 상태를 모두 비운다(Esc 중단, 다음 곡 시작 실패, Core의 GotoMusicSelect Prefix 예외). 전에는 세 곳이
    /// 각자 일부만 비워, 예컨대 Esc 중단 뒤 <c>_startingNext</c>·<c>DivertingMusicSelect</c>가 남을 여지가 있었다(v2.8.1).
    /// </summary>
    public static void Abort()
    {
        IsActive = false;
        _transitioning = false;
        _startingNext = false;
        _resultShownAt = -1f;
        _bannerSecond = -1;
        _banner = "";
        DivertingMusicSelect = false;
        Queue.Clear();
        try { Overlay.HideAll(); }
        catch (Exception ex) { Core.DebugLog($"[Marathon] 배너 숨기기 실패: {ex.Message}"); }
    }

    /// <summary>GotoMusicSelect prefix: returns true when the next marathon song was started instead.</summary>
    public static bool TryContinue()
    {
        if (!IsActive) return false;
        if (_transitioning)
        {
            // 첫 진입에서 이미 다음 곡으로 넘기는 중: 후속 Postfix가 IsCustomTrackActive를 지우지 않게 유지
            DivertingMusicSelect = true;
            return true;
        }
        if (_resultShownAt < 0f)
        {
            // 결과 화면 밖(예: 일시정지 → 나가기)에서 호출되면 마라톤을 접고 정상적으로 목록으로 복귀
            IsActive = false;
            _transitioning = false;
            Queue.Clear();
            return false;
        }
        if (Queue.Count == 0)
        {
            Melon<Core>.Logger.Msg("[Marathon] 커스텀 곡을 모두 플레이함, 곡 목록으로 돌아감");
            IsActive = false;
            return false;
        }

        // 마라톤 도중 hwa\에서 지운 곡(앨범이 없거나 채보 파일이 사라짐)은 건너뛴다(v2.10.8). 전에는 그대로 GotoPlayScene에
        // 넘겨 채보 없는 커스텀 곡으로 로딩하거나, 빈 항목 하나로 마라톤 전체를 접었다.
        ITrack? next = null;
        while (Queue.Count > 0)
        {
            var candidate = Queue[0];
            Queue.RemoveAt(0);
            if (candidate != null && IsStillPlayable(candidate)) { next = candidate; break; }
            _total--;
        }
        if (next == null)
        {
            Melon<Core>.Logger.Msg("[Marathon] 남은 커스텀 곡이 없어(지워진 곡 건너뜀) 곡 목록으로 돌아감");
            IsActive = false;
            return false;
        }
        _played++;
        _transitioning = true;
        _startingNext = true;
        DivertingMusicSelect = true;
        try
        {
            Melon<Core>.Logger.Msg($"[Marathon] 다음 곡 ({_played}/{_total}): '{next.DisplayName}'");
            SixtarGlobal.GotoPlayScene(next, _level, _style);
            return true;
        }
        catch (Exception ex)
        {
            Abort();
            Melon<Core>.Logger.Warning($"[Marathon] 다음 곡 시작 실패: {ex.Message}");
            return false;
        }
    }

    /// <summary>대기열 곡의 앨범과 채보 파일이 아직 있는가. 확인 자체가 실패하면 원래대로 시작해 본다(게임이 판단).</summary>
    private static bool IsStillPlayable(ITrack track)
    {
        string? id = null;
        try
        {
            id = track.TrackID;
            var album = CustomTrackManager.FindAlbum(id);
            if (album != null && !string.IsNullOrEmpty(album.BmsPath) && System.IO.File.Exists(album.BmsPath)) return true;
            Melon<Core>.Logger.Warning($"[Marathon] 곡 파일이 사라져 건너뜀: '{id}'");
            return false;
        }
        catch (Exception ex)
        {
            Core.DebugLog($"[Marathon] 대기열 곡 확인 실패('{id}'), 그대로 시작: {ex.Message}");
            return true;
        }
    }

    private static bool _escReadFailed;

    public static void Update(float now)
    {
        if (!IsActive || _resultShownAt < 0f) return;
        try
        {
            var kb = Keyboard.current;
            if (kb?.escapeKey?.wasPressedThisFrame == true)
            {
                Abort();
                Melon<Core>.Logger.Msg("[Marathon] 결과 화면에서 Esc로 중단");
                return;
            }
        }
        catch (Exception ex)
        {
            // 입력 모듈이 없거나 아직 준비 전이면 Esc 중단만 못 쓴다. 프레임마다 반복되므로 한 번만 알림.
            if (!_escReadFailed)
            {
                _escReadFailed = true;
                Melon<Core>.Logger.Warning($"[Marathon] Esc 입력을 읽지 못해 Esc 중단을 쓸 수 없음 (이후 같은 오류는 생략): {ex.Message}");
            }
        }

        float auto = ModConfig.CustomMarathonAutoNext;
        if (auto > 0f && Queue.Count > 0 && !_autoAdvanced && now - _resultShownAt >= auto)
        {
            _autoAdvanced = true;
            try
            {
                SixtarGlobal.GotoMusicSelect(); // diverted to the next song by Core's prefix
            }
            catch (Exception ex)
            {
                // 한 번만 경고하고 자동 전환을 멈춰 매 프레임 재시도·로그 폭주를 막는다(수동 Enter / Esc는 그대로 동작).
                Melon<Core>.Logger.Warning($"[Marathon] 다음 곡 자동 전환 호출 실패 (자동 전환 중단): {ex.Message}");
            }
        }
    }

    private const float ResultBannerWidth = 640f;
    private const float ResultBannerHeight = 34f;
    private const float ResultBannerY = 18f;
    private const int ResultBannerFontSize = 16;
    private static readonly Color BannerBack = Overlay.Rgba(0.05f, 0.05f, 0.08f, 0.75f), BannerText = Overlay.Rgba(1f, 1f, 1f, 0.95f);
    private static int _bannerSecond = -1;
    private static string _banner = "";

    /// <summary>Result-screen banner, drawn on the Overlay. The text is rebuilt only when the countdown second changes.</summary>
    public static void Draw(float now)
    {
        if (!IsActive || _resultShownAt < 0f) return;
        float autoNext = Queue.Count > 0 ? ModConfig.CustomMarathonAutoNext : 0f;
        int second = autoNext > 0f ? (int)MathF.Ceiling(Math.Max(0f, autoNext - (now - _resultShownAt))) : -1;
        if (second != _bannerSecond || _banner.Length == 0)
        {
            _bannerSecond = second;
            if (Queue.Count > 0)
            {
                string next = "?";
                try { next = Queue[0]?.DisplayName ?? "?"; }
                catch (Exception ex) { Core.DebugLog($"[Marathon] 다음 곡 이름 읽기 실패: {ex.Message}"); }
                _banner = $"MARATHON {_played}/{_total}  ·  NEXT: {next}  ·  [Enter] next  [Esc] stop{(second >= 0 ? $"  ·  auto {second}s" : "")}";
            }
            else
            {
                _banner = $"MARATHON {_played}/{_total}  ·  COMPLETE  ·  [Enter] menu  [Esc] stop";
            }
        }
        var box = new Box(Overlay.ScreenWidth / 2f - ResultBannerWidth / 2f, ResultBannerY, ResultBannerWidth, ResultBannerHeight);
        Overlay.Rect(box, BannerBack);
        Overlay.Label(box, _banner, BannerText, ResultBannerFontSize, TextAnchor.MiddleCenter, outline: true);
    }
}
