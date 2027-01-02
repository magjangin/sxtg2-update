using System;
using System.Reflection;
using MelonLoader;
using HarmonyLib;
using UnityEngine;
using Il2Cpp;
using Il2CppRhythmGame;
using Il2CppSixtarGate;
using Il2CppSixtarGate.Play;
using Il2CppSixtarithm;
using Il2CppInterop.Runtime.InteropTypes;
using SixtarGateMod.Managers;
using SixtarGateMod.Features;

namespace SixtarGateMod;

public partial class Core
{
    #region --- Play Trigger, Custom Chart Injection, FinishProcessor & Custom Audio ---

    // 4. In-Game Play Trigger & Custom Chart Injection
    [HarmonyPatch(typeof(SixtarGlobal), nameof(SixtarGlobal.GotoPlayScene), new Type[] { typeof(ITrack), typeof(ELevels), typeof(EPlayStyle) })]
    [CriticalPatch("커스텀 곡 플레이 활성화 및 앨범 선택 상태 설정")]
    public static class SixtarGlobal_GotoPlayScene_Patch
    {
        public static void Prefix(ITrack track, ELevels level, EPlayStyle playStyle)
        {
            // 곡 분류·설정 리로드·마라톤 준비 예외가 GotoPlayScene 원본(곡 시작)까지 끊지 않게 전체를 가둔다(v2.7.5·v2.12.16).
            try
            {
                bool decided = false;
                try
                {
                    CurrentPlayStyleIsLunar = playStyle == EPlayStyle.LIGHT;
                    PlayAssist.EndPlay(resetSessionPointer: true);
                    // Null-safe: an exception thrown from this prefix would abort GotoPlayScene itself (no song starts).
                    // GetTracks와 같은 비교(대소문자 무시): 업데이트로 카테고리 문자열 대소문자가 바뀌어도 커스텀 곡이 공식 곡으로 새지 않게
                    // TrackID는 IL2CPP 문자열 마샬링이라 한 번만 읽는다. 접두어 판정은 HwaScan.IsCustomTrackId 한 곳(v2.10.5).
                    string? trackId = track?.TrackID;
                    if (track != null && (string.Equals(track.Category, CUSTOM_CATEGORY_NAME, StringComparison.OrdinalIgnoreCase)
                                          || HwaScan.IsCustomTrackId(trackId)))
                    {
                        IsCustomTrackActive = true;
                        if (CustomTrackManager.FindAlbum(trackId) is { } album)
                        {
                            CustomTrackManager.CurrentSelectedAlbum = album;
                            CustomMusicSelect.LastCustomTrackId = trackId;
                            Melon<Core>.Logger.Msg($"[CustomChart] 커스텀 곡 선택: '{album.Title}' - '{album.Artist}' (BMS: {album.BmsPath})");
                        }
                        else
                        {
                            CustomTrackManager.CurrentSelectedAlbum = null;
                            Melon<Core>.Logger.Msg($"[CustomChart] 기본 1노트 커스텀 곡 선택 ({track.DisplayName})");
                        }
                    }
                    else
                    {
                        IsCustomTrackActive = false;
                        CustomTrackManager.CurrentSelectedAlbum = null;
                        Melon<Core>.Logger.Msg($"[CustomChart] 일반 곡 선택 ({track?.DisplayName}), 커스텀 모드 꺼짐");
                    }
                    decided = true;
                    ModConfig.ReloadIfChanged();
                }
                catch (Exception ex)
                {
                    if (!decided)
                    {
                        IsCustomTrackActive = false;
                        CustomTrackManager.CurrentSelectedAlbum = null;
                    }
                    Melon<Core>.Logger.Warning($"[CustomChart] 곡 시작 준비 실패(게임 원래 흐름으로): {ex.Message}");
                }
                // 마라톤 대기열 구성은 부가 기능: 여기서 예외가 새면 GotoPlayScene 원본까지 끊겨 곡이 시작되지 않는다(v2.6.1).
                if (track != null)
                {
                    try { CustomMarathon.OnPlayStarting(track, level, playStyle, IsCustomTrackActive); }
                    catch (Exception ex) { Melon<Core>.Logger.Warning($"[Marathon] 대기열 준비 실패(이번 곡은 마라톤 없이 진행): {ex.Message}"); }
                }
            }
            catch (Exception ex)
            {
                Melon<Core>.Logger.Warning($"[CustomChart] 곡 시작 준비 실패(게임 원래 흐름으로): {ex.Message}");
            }
        }
    }

    // GotoPlayScene loads the track's asset bundle, then b__12 -> LoadAsset<TextAsset>(trackID) -> b__13 calls
    // RuntimeManager.LoadBank(ta) and looks up "SXGTBIN_{pattern}" -> b__14 stores the pattern text and moves to Renewal_Play.
    // A custom trackID has no bank TextAsset, so b__13 throws NullReferenceException inside LoadBank and loading stalls.
    // For custom tracks skip both lookups and hand b__14 a TextAsset holding the album BMS directly.
    // Resolved structurally via PatchResilience so closure/lambda ordinal changes across game updates never break it.
    [HarmonyPatch]
    [CriticalPatch("커스텀 곡이 로딩 화면에서 멈춤 (FMOD 뱅크 조회 NRE)")]
    public static class SixtarGlobal_GotoPlayScene_LoadBundle_Patch
    {
        private static Func<Il2CppObjectBase, ITrack?>? _getTrack;
        private static Func<Il2CppObjectBase, Il2CppObjectBase?>? _getArgs;
        private static Action<Il2CppObjectBase, string>? _setBankName;
        private static Action<Il2CppObjectBase, TextAsset>? _invokePatternReady;

        public static MethodBase? TargetMethod()
        {
            // track/args를 캡처한 클로저의 번들 콜백만(다른 클로저에 같은 시그니처 람다가 생겨도 헷갈리지 않게)
            var target = PatchResilience.FindClosureMethodCapturing(
                typeof(SixtarGlobal), "_GotoPlayScene_b__", new[] { "track", "args" }, typeof(ISixtarAssetBundle));
            if (target?.DeclaringType is Type closureType)
            {
                _getTrack = PatchResilience.CreateGetter<ITrack>(closureType, "track");
                _getArgs = PatchResilience.CreateGetter<Il2CppObjectBase>(closureType, "args");
                var argsProp = PatchResilience.FindProperty(closureType, typeof(Il2CppObjectBase), "args");
                if (argsProp != null)
                    _setBankName = PatchResilience.CreateSetter<string>(argsProp.PropertyType, "BankName", "_BankName_k__BackingField");
                var patternMethod = PatchResilience.FindMethodInType(closureType, "_GotoPlayScene_b__", typeof(TextAsset));
                if (patternMethod != null)
                    _invokePatternReady = PatchResilience.CreateAction<TextAsset>(closureType, patternMethod);
            }
            // 대상은 찾았는데 필요한 접근자가 없으면 Prefix가 매번 원본으로 넘겨 커스텀 곡이 로딩에서 멈춘다.
            // 조용히 붙이지 말고 패치 실패로 보고(필수 패치 빠짐 오류로 드러남).
            if (target != null && (_getTrack == null || _invokePatternReady == null))
            {
                Melon<Core>.Logger.Error(
                    $"[CustomChart] {target.DeclaringType?.Name}.{target.Name}에서 track 접근자({_getTrack != null}) 또는 " +
                    $"패턴 콜백(TextAsset 람다, {_invokePatternReady != null})을 찾지 못함");
                return null;
            }
            if (target != null && (_getArgs == null || _setBankName == null))
            {
                Melon<Core>.Logger.Warning(
                    $"[CustomChart] {target.DeclaringType?.Name}.{target.Name}에서 args({_getArgs != null}) 또는 " +
                    $"BankName({_setBankName != null}) 접근자를 찾지 못함 — 커스텀 음원 라우팅이 빠질 수 있음");
            }
            return target;
        }

        public static bool Prefix(Il2CppObjectBase __instance)
        {
            if (__instance == null || !IsCustomTrackActive || _getTrack == null || _invokePatternReady == null) return true;
            try
            {
                // 클로저 필드 읽기도 IL2CPP 호출이다(v2.8.1: 전에는 try 밖이라 예외가 번들 콜백 원본까지 끊었다).
                var track = _getTrack(__instance);
                if (track == null) return true;

                string bmsContent = LoadCurrentAlbumBmsOrDefault("플레이 씬용 BMS 읽기 실패", logSelection: false);
                var args = _getArgs?.Invoke(__instance);
                if (args != null)
                    _setBankName?.Invoke(args, track.TrackID);
                Melon<Core>.Logger.Msg($"[CustomChart] '{track.TrackID}'의 FMOD 뱅크/SXGTBIN 조회를 건너뛰고 로컬 BMS({bmsContent.Length}자)로 Renewal_Play 진입");
                _invokePatternReady(__instance, new TextAsset(bmsContent));
                return false;
            }
            catch (Exception ex)
            {
                Melon<Core>.Logger.Error($"[CustomChart] 커스텀 곡 플레이 씬 진입 실패: {ex}");
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(SixtarGlobal), nameof(SixtarGlobal.GotoMusicSelect))]
    [CriticalPatch("곡 선택 복귀 시 커스텀 곡 활성 상태 및 플레이 세션 정리")]
    public static class SixtarGlobal_GotoMusicSelect_Patch
    {
        private static bool _errorLogged;

        // Marathon: the result screen leaves through GotoMusicSelect; start the next queued custom song instead.
        public static bool Prefix()
        {
            try
            {
                return !CustomMarathon.TryContinue();
            }
            catch (Exception ex)
            {
                // 다음 곡 이름 읽기 등 GotoPlayScene 밖의 IL2CPP 호출이 던져도 결과 화면에서 나갈 수 있게(v2.8.1):
                // 마라톤을 접고 원래대로 곡 목록으로.
                CustomMarathon.Abort();
                WarnOnce(ref _errorLogged, "[Marathon] 다음 곡 준비 실패(마라톤 중단, 곡 목록으로)", ex);
                return true;
            }
        }

        private static bool _postfixErrorLogged;

        public static void Postfix()
        {
            // 플레이 세션 정리(오버레이·노트 효과·판정바·키뷰어). 전에는 PlayAssist에 같은 대상의 패치 클래스가
            // 따로 있어 Harmony 적용이 한 번 더 들었음. 마라톤으로 다음 곡에 넘어갈 때도 원래처럼 정리한다.
            // EndPlay 예외가 아래 커스텀 상태 해제를 건너뛰지 않도록 격리한다.
            try { PlayAssist.EndPlay(resetSessionPointer: true); }
            catch (Exception ex) { WarnOnce(ref _postfixErrorLogged, "[Scene] 곡 선택 복귀 시 플레이 세션 정리 실패", ex); }
            // Postfixes still run when the prefix skipped the original: keep the state GotoPlayScene just set.
            if (CustomMarathon.DivertingMusicSelect) { CustomMarathon.DivertingMusicSelect = false; return; }
            IsCustomTrackActive = false;
            CustomTrackManager.CurrentSelectedAlbum = null;
        }
    }

    [HarmonyPatch(typeof(MikazukiConverter), nameof(MikazukiConverter.Parse), new Type[] { typeof(string) })]
    [CriticalPatch("커스텀 차트 BMS 파싱 주입")]
    public static class MikazukiConverter_Parse_Patch
    {
        public static bool Prefix(ref Pattern __result)
        {
            if (!IsCustomTrackActive) return true;
            try
            {
                string bmsContent = LoadCurrentAlbumBmsOrDefault("BMS 파일 읽기 실패 (1노트 BMS로 대체)", logSelection: true);
                // 해석기 생성도 try 안에서(v2.8.1): 전에는 new BMSConverter()가 try 밖이라 업데이트로 생성자가 바뀌어 던지면
                // 1노트 대체·원본 위임 없이 예외가 PatternConverter로 새어 로딩 화면이 멈췄다.
                try
                {
                    __result = new BMSConverter().Parse(bmsContent);
                }
                catch (Exception ex)
                {
                    // A chart the game's BMSConverter rejects (unknown channel -> KeyNotFoundException, ...) used to
                    // escape into PatternConverter and leave the loading screen stuck. Play the 1-note chart instead.
                    Melon<Core>.Logger.Error($"[CustomChart] 게임 BMS 해석기가 차트를 거부함 ({ex.GetType().Name}: {ex.Message}). 1노트 BMS로 대체");
                    try { __result = new BMSConverter().Parse(DefaultBms); }
                    catch (Exception fallbackEx)
                    {
                        // 업데이트로 게임 BMS 해석기 자체가 바뀌어 1노트 차트까지 거부하면 예외가 PatternConverter로 새어
                        // 로딩 화면이 멈췄다. 원본 해석으로 넘겨 게임이 자기 오류 처리 경로를 타게 한다(v2.6.1).
                        Melon<Core>.Logger.Error($"[CustomChart] 1노트 BMS도 해석 실패 ({fallbackEx.GetType().Name}: {fallbackEx.Message}). 원본 해석기로 넘김 — 게임 업데이트로 BMSConverter가 바뀌었을 수 있음");
                        return true;
                    }
                }
                try
                {
                    Melon<Core>.Logger.Msg($"[CustomChart] BMS 패턴 해석 완료: 마커 {__result?.Markers?.Count}개, 블록 {__result?.Blocks?.Count}개");
                }
                catch (Exception ex) { WarnOnce(ref _summaryErrorLogged, "[CustomChart] 해석 결과 요약 로그 실패(결과는 그대로 씀)", ex); }
                return false;
            }
            catch (Exception ex)
            {
                WarnOnce(ref _errorLogged, "[CustomChart] 커스텀 차트 주입 실패(원본 해석기로)", ex);
                return true;
            }
        }

        private static bool _summaryErrorLogged, _errorLogged;
    }

    // 5. FinishProcessor Hook: Extend track play duration for custom tracks
    [HarmonyPatch(typeof(FinishProcessor), nameof(FinishProcessor.Initialize))]
    public static class FinishProcessor_Initialize_Patch
    {
        private static bool _errorLogged;

        public static void Postfix(FinishProcessor __instance)
        {
            try
            {
                FinishProcessor_UpdatePatternTime_Patch.InvalidateCache();
                if (!IsCustomTrackActive || __instance == null) return;
                float customDuration = CustomSongLength();
                if (customDuration <= 0f) customDuration = 125.0f;

                __instance.TrackEndTiming = customDuration;
                __instance.LatestNoteTiming = Math.Max(0f, customDuration - 3.0f);

                Melon<Core>.Logger.Msg($"[FinishProcessor] 커스텀 곡 종료 시점 설정: TrackEndTiming = {__instance.TrackEndTiming:F1}초");
            }
            catch (Exception ex)
            {
                // 게임 Initialize 원본은 이미 끝났다: 예외를 내보내면 호출한 플레이 씬 초기화가 끊긴다.
                // 종료 시점은 UpdatePatternTime Prefix가 매 프레임 다시 맞춘다.
                WarnOnce(ref _errorLogged, "[FinishProcessor] 커스텀 곡 종료 시점 설정 실패", ex);
            }
        }
    }

    // 5b. Song length for custom tracks. FinishProcessor.UpdatePatternTime finishes once
    // patternTime >= TrackEndOffset + TrackEndTiming + _finishOffset, and TrackEndTiming is (re)assigned after
    // Initialize from SoundModuleForFMOD.GetGamePlayAudioLength(), i.e. the length of the FMOD event on the Game
    // channel. With CustomAudioManager that event is the generic programmer-sound event, not the song, so the play
    // ended ~186 s into a 294 s track. (FinishProcessor.set_TrackEndTiming is folded with 10 other setters: not patchable.)
    // album.Duration is the chart's last note + 3 s; a song whose audio/BGA runs past its last note (하얀 그리움: last
    // note 237.5 s, audio 257.8 s) ended right after the notes, so take the longer of that and the streaming song.
    private static float CustomSongLength()
    {
        if (!IsCustomTrackActive) return 0f;
        var album = CustomTrackManager.CurrentSelectedAlbum;
        if (album == null) return 125.0f;
        float dur = float.IsFinite(album.Duration) && album.Duration > 0f ? album.Duration : 0f;
        float stream = CustomAudioManager.GetStreamLength(ISoundModule.SoundChannel.Game);
        if (!float.IsFinite(stream) || stream < 0f) stream = 0f;
        return Math.Max(dur, stream);
    }

    [HarmonyPatch(typeof(SoundModuleForFMOD), nameof(SoundModuleForFMOD.GetGamePlayAudioLength))]
    public static class SoundModuleForFMOD_GetGamePlayAudioLength_Patch
    {
        private static bool _errorLogged;

        public static void Postfix(ref float __result)
        {
            try
            {
                float length = CustomSongLength();
                if (length > 0f)
                {
                    __result = length;
                    FinishProcessor_UpdatePatternTime_Patch.InvalidateCache();
                }
            }
            catch (Exception ex) { WarnOnce(ref _errorLogged, "[FinishProcessor] 커스텀 곡 길이 조회 실패(게임 값 사용)", ex); }
        }
    }

    [HarmonyPatch(typeof(FinishProcessor), nameof(FinishProcessor.UpdatePatternTime))]
    public static class FinishProcessor_UpdatePatternTime_Patch
    {
        private static IntPtr _verifiedInstance;
        private static float _verifiedLength;
        private static IntPtr _loggedFor;

        public static void InvalidateCache() => _verifiedInstance = IntPtr.Zero;

        // Runs every frame of every play: bail out before touching the IL2CPP properties when not a custom song
        // or once the current FinishProcessor instance has already been verified for this song length.
        private static bool _errorLogged;

        public static void Prefix(FinishProcessor? __instance)
        {
            try
            {
                if (!IsCustomTrackActive || __instance is null) return;
                Extend(__instance);
            }
            catch (Exception ex)
            {
                // 매 프레임 호출: 같은 예외로 로그가 넘치지 않게 첫 번만. 이 프레임은 게임 원래 종료 판정대로.
                WarnOnce(ref _errorLogged, "[FinishProcessor] 곡 종료 시점 연장 실패", ex);
            }
        }

        private static void Extend(FinishProcessor __instance)
        {
            float length = CustomSongLength();
            if (length <= 0f) return;

            IntPtr ptr = __instance.Pointer;
            if (ptr == _verifiedInstance && Math.Abs(length - _verifiedLength) < 0.01f) return;

            // Finish fires at TrackEndOffset + TrackEndTiming + _finishOffset: only the sum has to reach the song length.
            float offset = __instance.TrackEndOffset;
            float current = __instance.TrackEndTiming;
            if (offset + current < length - 0.05f)
            {
                if (_loggedFor != ptr) // once per play (a new FinishProcessor per play)
                {
                    _loggedFor = ptr;
                    Melon<Core>.Logger.Msg(string.Create(System.Globalization.CultureInfo.InvariantCulture,
                        $"[FinishProcessor] 종료 시점이 오프셋 {offset:F1}초 + {current:F1}초라서 곡 길이 {length:F1}초로 연장"));
                }
                __instance.TrackEndTiming = Math.Max(0f, length - offset);
            }
            _verifiedInstance = ptr;
            _verifiedLength = length;
        }
    }

    // BGA patches live in Features/CustomBga.cs, jacket/thumbnail patches in Features/CustomJackets.cs.

    // 9. Preview & In-Game BGM: route custom track audio names to the album's local audio file.
    // MusicSelect.SoundController plays ISoundModule.Play("preview_" + trackID, BGM); no FMOD event exists
    // for "event:/preview_CUSTOM_...", so without this the preview is silent (or keeps the previous track).
    [HarmonyPatch(typeof(SoundModuleForFMOD), nameof(SoundModuleForFMOD.Play), new Type[] { typeof(string), typeof(ISoundModule.SoundChannel), typeof(float) })]
    [CriticalPatch("커스텀 곡 FMOD 오디오 스트림 재생")]
    public static class SoundModuleForFMOD_Play_Patch
    {
        public static bool Prefix(SoundModuleForFMOD __instance, string audioName, ISoundModule.SoundChannel channel, float position)
        {
            try
            {
                if (channel == ISoundModule.SoundChannel.Game)
                    FinishProcessor_UpdatePatternTime_Patch.InvalidateCache();
                // 곡 해석(첫 호출이면 hwa 스캔 대기)도 try 안에서(v2.8.1): 모든 공식 곡 재생이 이 훅을 지난다.
                if (!CustomAudioManager.TryResolve(audioName, out var album, out var filePath, out var isPreview))
                {
                    CustomAudioManager.StopLocal(channel);
                    return true;
                }

                DebugLog($"[CustomAudio] Play('{audioName}', {channel}, {position:F2}) -> '{album!.Title}'의 {(isPreview ? "프리뷰" : "본곡")}");
                if (filePath == null)
                {
                    Melon<Core>.Logger.Warning($"[CustomAudio] '{album!.AlbumFolder}'에 음원 파일이 없음. {channel} 채널 정지");
                    __instance?.Stop(channel);
                    return false;
                }

                CustomAudioManager.PlayLocal(__instance, filePath, channel, position, loop: isPreview);
                return false;
            }
            catch (Exception ex)
            {
                Melon<Core>.Logger.Error($"[CustomAudio] 로컬 음원 재생 실패, 원래 재생 함수로 대체: {ex}");
                return true;
            }
        }
    }

    #endregion
}
