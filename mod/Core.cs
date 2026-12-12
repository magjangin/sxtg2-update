using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using MelonLoader;
using HarmonyLib;
using UnityEngine;
using Il2Cpp;
using Il2CppRhythmGame;
using Il2CppSixtarGate;
using Il2CppSixtarGate.MusicSelect;
using Il2CppSixtarGate.Play;
using Il2CppSixtarithm;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SixtarGateMod.Managers;
using SixtarGateMod.Features;

[assembly: MelonInfo(typeof(SixtarGateMod.Core), "SixtarGateMod", "2.11.40", "화영왕 (Hwa-young-wang)")]
[assembly: MelonGame("Lyrebird Studio", "Sixtar Gate STARTRAIL")]
// OnInitializeMelon calls PatchAll itself; without this MelonLoader auto-patches too and every hook runs twice.
[assembly: HarmonyDontPatchAll]

namespace SixtarGateMod;

public class Core : MelonMod
{
    public static bool UnlockAllTracks { get; set; } = true;
    public static bool BlockServerUpload { get; set; } = true;
    public static bool SuppressMaintenancePopup { get; set; } = true;
    public static bool IsCustomTrackActive { get; set; } = false;
    /// <summary>EPlayStyle.LIGHT (Lunar, 5 lanes) vs STANDARD (Solar, 7 lanes) of the song being played.</summary>
    public static bool CurrentPlayStyleIsLunar { get; private set; }
    public static void SetPlayStyle(EPlayStyle style) => CurrentPlayStyleIsLunar = style == EPlayStyle.LIGHT;

    public const string CUSTOM_CATEGORY_NAME = "CUSTOM";

    /// <summary>Routine per-selection / per-note messages; printed only with DebugLog=1 (console output is not free).</summary>
    public static void DebugLog(string message)
    {
        if (ModConfig.DebugLog) Melon<Core>.Logger.Msg(message);
    }

    [InterpolatedStringHandler]
    public ref struct DebugLogInterpolatedStringHandler
    {
        private DefaultInterpolatedStringHandler _inner;
        public readonly bool IsEnabled;

        public DebugLogInterpolatedStringHandler(int literalLength, int formattedCount, out bool isEnabled)
        {
            isEnabled = ModConfig.DebugLog;
            IsEnabled = isEnabled;
            _inner = isEnabled ? new DefaultInterpolatedStringHandler(literalLength, formattedCount) : default;
        }

        public void AppendLiteral(string value) => _inner.AppendLiteral(value);
        public void AppendFormatted<T>(T value) => _inner.AppendFormatted(value);
        public void AppendFormatted<T>(T value, string? format) => _inner.AppendFormatted(value, format);
        public void AppendFormatted<T>(T value, int alignment) => _inner.AppendFormatted(value, alignment);
        public void AppendFormatted<T>(T value, int alignment, string? format) => _inner.AppendFormatted(value, alignment, format);
        public void AppendFormatted(string? value) => _inner.AppendFormatted(value);
        public void AppendFormatted(string? value, int alignment = 0, string? format = null) => _inner.AppendFormatted(value, alignment, format);
        public void AppendFormatted(object? value, int alignment = 0, string? format = null) => _inner.AppendFormatted(value, alignment, format);
        internal string ToStringAndClear() => _inner.ToStringAndClear();
    }

    /// <summary>DebugLog=0일 때 보간 인자 평가(IL2CPP 프로퍼티 조회 포함)와 문자열 할당을 건너뛴다.</summary>
    public static void DebugLog(ref DebugLogInterpolatedStringHandler handler)
    {
        if (handler.IsEnabled) Melon<Core>.Logger.Msg(handler.ToStringAndClear());
    }
    /// <summary>Chart for the CUSTOM tab's placeholder track (no album in hwa/): one blue note, ~128 s long.</summary>
    private const string DefaultBms = "#BPM 160\n#00211:01000000\n#08511:00000000\n";

    private static string LoadCurrentAlbumBmsOrDefault(string errorContext, bool logSelection)
    {
        var album = CustomTrackManager.CurrentSelectedAlbum;
        if (album != null && album.HasCustomBms)
        {
            try
            {
                string content = CustomTrackManager.LoadChartText(album);
                if (!string.IsNullOrEmpty(content))
                {
                    if (logSelection)
                        Melon<Core>.Logger.Msg($"[CustomChart] BMS 파일 주입: '{album.BmsPath}' ({content.Length}자)");
                    return content;
                }
            }
            catch (Exception ex)
            {
                Melon<Core>.Logger.Error($"[CustomChart] {errorContext}: {ex.Message}");
            }
        }
        if (logSelection)
            Melon<Core>.Logger.Msg("[CustomChart] 기본 1노트 BMS 사용");
        return DefaultBms;
    }

    public override void OnInitializeMelon()
    {
        var ver = typeof(Core).Assembly.GetName().Version;
        string verText = ver != null ? $"{ver.Major}.{ver.Minor}.{ver.Build}" : "?";
        LoggerInstance.Msg("==========================================================");
        LoggerInstance.Msg($" Sixtar Gate: STARTRAIL 커스텀 차트 & 미디어 로더 v{verText}");
        LoggerInstance.Msg(" 제작: 화영왕 (Hwa-young-wang)");
        LoggerInstance.Msg("==========================================================");

        string gameRoot = MelonLoader.Utils.MelonEnvironment.GameRootDirectory;
        // 단계마다 예외를 가둔다(v2.6.8): 한 단계가 게임 업데이트·파일 권한 문제로 예외를 내도 Harmony 패치 적용까지는
        // 가야 한다. 전에는 첫 예외가 OnInitializeMelon을 끝내 패치가 하나도 붙지 않은 채(오프라인 우회 포함) 게임이 떴다.
        RunBootStep("UpdateGuard", () => UpdateGuard.Initialize(gameRoot));
        RunBootStep("LambdaTranslator", () => LambdaTranslator.Initialize(gameRoot));
        RunBootStep("CustomTrackManager", () => CustomTrackManager.Initialize(gameRoot));
        RunBootStep("ModConfig", () => ModConfig.Initialize(gameRoot));
        RunBootStep("CustomNoteSkin", () => CustomNoteSkin.Initialize(gameRoot));
        RunBootStep("NoteEffects", NoteEffects.RegisterDynamicTargets);

        LoggerInstance.Msg("[Harmony] 패치 적용 중...");
        try
        {
            PatchResilience.ApplyAllPatches(HarmonyInstance, LoggerInstance, gameRoot);
            // 업데이트로 커스텀 곡 경로 패치가 빠졌는지 패치 요약 바로 아래에 알린다(곡 선택 화면까지 가지 않아도 보이게).
            if (CustomPlayReady)
                LoggerInstance.Msg("[CustomCategory] 커스텀 곡 플레이 경로 패치 모두 적용됨, CUSTOM 탭 사용 가능");
        }
        finally
        {
            // hwa 스캔은 Harmony 적용(2~3초)과 겹쳐 작업 스레드에서 돌았다: 결과와 로그를 여기서 받는다.
            CustomTrackManager.CompleteScan();
        }
    }

    private void RunBootStep(string name, Action step)
    {
        try { step(); }
        catch (Exception ex)
        {
            LoggerInstance.Error($"[Boot] {name} 초기화 실패(나머지 부팅은 계속): {ex}");
        }
    }

    // 게임 종료 중에는 FMOD를 부르지 않는다: 커스텀 곡 재생(일시정지 포함) 중 창을 닫으면 FMOD RuntimeManager가 이미
    // 정리되는 중이라 Sound.release가 coreclr 접근 위반으로 크래시했다(2026-11-27 덤프). 프로세스 종료가 핸들을 회수한다.
    public override void OnDeinitializeMelon() => CustomAudioManager.ForgetAll();

    // sxtg2 overlays (judgment bar, key viewer). IMGUI drawing is stripped from this game build
    // ("Method unstripping failed"), so they draw on a pooled uGUI canvas once per frame instead of OnGUI.
    private bool _noteEffectsErrorLogged;
    private bool _marathonUpdateErrorLogged;
    private bool _keyViewerErrorLogged;
    private bool _judgmentBarErrorLogged;
    private bool _marathonDrawErrorLogged;
    private bool _overlaySetupErrorLogged;
    private bool _inRenewalPlay;
    private bool _overlayIdle;

    // The overlays belong to the play scene only; leaving it (result screen, music select) ends the session.
    public override void OnSceneWasLoaded(int buildIndex, string sceneName)
    {
        string sName = sceneName ?? "";
        LoggerInstance.Msg($"[Scene] 씬 로드: '{sName}'");
        _inRenewalPlay = string.Equals(sName, "Renewal_Play", StringComparison.OrdinalIgnoreCase);
        // 단계마다 예외를 가둔다(v2.8.1). 전에는 한 단계(세션 정리·목록 행 캐시·마라톤)가 던지면 MelonLoader가 이 콜백
        // 전체를 끊어, 뒤 단계 — 커스텀 상태 해제, 마라톤 상태, 실기 확인 기록(UpdateGuard) — 가 그 씬에서 통째로 빠졌다.
        // 커스텀 상태 해제는 정리 실패와 무관하게 먼저 한다(남으면 다음 공식 곡이 커스텀으로 취급될 수 있음).
        if (!_inRenewalPlay)
        {
            bool leavingToMenu = sName.IndexOf("ModeSelect", StringComparison.OrdinalIgnoreCase) >= 0
                || sName.IndexOf("Title", StringComparison.OrdinalIgnoreCase) >= 0;
            bool leavingCustomFlow = leavingToMenu
                || sName.IndexOf("MusicSelect", StringComparison.OrdinalIgnoreCase) >= 0
                || sName.IndexOf("OuterSpace", StringComparison.OrdinalIgnoreCase) >= 0
                || sName.IndexOf("Adventure", StringComparison.OrdinalIgnoreCase) >= 0
                || sName.IndexOf("LicenseTest", StringComparison.OrdinalIgnoreCase) >= 0
                || sName.IndexOf("UnitySession", StringComparison.OrdinalIgnoreCase) >= 0
                || sName.IndexOf("StaffRoll", StringComparison.OrdinalIgnoreCase) >= 0;
            bool definiteBoundary = leavingCustomFlow
                || string.Equals(sName, "Result", StringComparison.OrdinalIgnoreCase)
                || sName.IndexOf("PlayLoading", StringComparison.OrdinalIgnoreCase) >= 0;
            if (leavingCustomFlow)
            {
                IsCustomTrackActive = false;
                CustomTrackManager.CurrentSelectedAlbum = null;
            }
            RunSceneStep(ref _sceneEndPlayErrorLogged, "[Scene] 플레이 세션 정리",
                () => PlayAssist.EndPlay(resetSessionPointer: definiteBoundary));
        }
        else
        {
            // Retry/FastRestart(Renewal_Play -> Loading -> Renewal_Play)는 Loading에서 CurrentJudge=null이라
            // PlayAssist.IsPlaying==false라도 _currentJudgePtr가 남아 있어 Boehm GC 주소 재사용 시 EnsureSession을 건너뛸 수 있다.
            RunSceneStep(ref _sceneEndPlayErrorLogged, "[Scene] 플레이 세션 정리",
                () => PlayAssist.EndPlay(resetSessionPointer: true));
        }
        if (sName.IndexOf("MusicSelect", StringComparison.OrdinalIgnoreCase) < 0)
            RunSceneStep(ref _sceneRowCacheErrorLogged, "[Scene] 목록 행 자켓 캐시 정리", CustomJackets.ClearRowCache);
        RunSceneStep(ref _sceneMarathonErrorLogged, "[Scene] 마라톤 씬 처리", () => CustomMarathon.OnSceneLoaded(sName));
        // 커스텀 곡 Renewal_Play → Result를 게임 내부 예외 없이 지나면 이 빌드를 실기 확인으로 기록
        // (IsCustomTrackActive는 결과 화면을 떠나는 GotoMusicSelect Postfix까지 유지됨)
        bool custom = IsCustomTrackActive;
        string? title = CustomTrackManager.CurrentSelectedAlbum?.Title ?? (custom ? "기본 1노트 곡" : null);
        RunSceneStep(ref _sceneUpdateGuardErrorLogged, "[Scene] 실기 확인 기록",
            () => UpdateGuard.OnSceneLoaded(sName, custom, title));
    }

    private bool _sceneEndPlayErrorLogged, _sceneRowCacheErrorLogged, _sceneMarathonErrorLogged, _sceneUpdateGuardErrorLogged;

    private void RunSceneStep(ref bool logged, string label, Action step)
    {
        try { step(); }
        catch (Exception ex) { LogOnce(ref logged, label + " 실패(나머지 씬 처리는 계속)", ex); }
    }

    public override void OnLateUpdate()
    {
        // Also check PlayAssist.IsPlaying so overlays keep working if a future update renames the play scene.
        if (!_inRenewalPlay && !PlayAssist.IsPlaying && !CustomMarathon.IsShowingResultBanner) return;

        try { NoteEffects.OnFrame(); }
        catch (Exception ex) { LogOnce(ref _noteEffectsErrorLogged, "[NoteEffects] 프레임 처리 오류", ex); }

        bool showingBanner = CustomMarathon.IsShowingResultBanner;
        // 설정 플래그(정적 필드)를 먼저 본다: 판정바·키뷰어를 둘 다 끄면 매 프레임 일시정지 상태 읽기
        // (GC 핸들 확인 + 처리기 메모리 읽기)를 건너뛴다(v2.10.5).
        bool playOverlay = PlayAssist.IsPlaying
            && (ModConfig.EnableJudgmentBar || ModConfig.EnableKeyViewer)
            && !PauseWatch.IsPaused;
        float now = (showingBanner || (playOverlay && ModConfig.EnableJudgmentBar)) ? Time.time : 0f;

        // 마라톤 Esc 중단·자동 진행은 오버레이 캔버스 성공 여부와 무관하게 동작해야 하며,
        // 자동 진행 시 GotoMusicSelect()가 Overlay.Begin()~End() 중간에 끼어들지 않도록 먼저 실행한다.
        if (showingBanner)
        {
            try
            {
                CustomMarathon.Update(now);
                showingBanner = CustomMarathon.IsShowingResultBanner;
            }
            catch (Exception ex) { LogOnce(ref _marathonUpdateErrorLogged, "[CustomMarathon] 업데이트 오류", ex); }
        }

        // 판정바·키뷰어를 둘 다 끄고 마라톤 배너도 없으면 그릴 것이 없다: 캔버스 생성과 매 프레임
        // 화면 크기·배율 조회(IL2CPP 호출 3번)를 건너뛰고, 전에 그린 것만 한 번 숨긴다.
        // 일시정지 메뉴가 열려 있으면 판정바·키뷰어를 숨긴다(메뉴를 가림).
        if (!playOverlay && !showingBanner)
        {
            if (!_overlayIdle)
            {
                try { Overlay.HideAll(); }
                catch (Exception ex) { LogOnce(ref _overlaySetupErrorLogged, "[Overlay] 숨기기 오류", ex); }
                _overlayIdle = true;
            }
            return;
        }
        _overlayIdle = false;

        bool begun = false;
        try
        {
            begun = Overlay.Begin();
            if (!begun) return;

            // KeyViewer(고정 35 Image 풀)를 먼저 그려 JudgmentBar 틱 추가/만료가 풀 인덱스를 밀어 캐시를 무효화하지 않게 한다.
            try { KeyViewer.Draw(); }
            catch (Exception ex) { LogOnce(ref _keyViewerErrorLogged, "[KeyViewer] 그리기 오류", ex); }

            try { JudgmentBar.Draw(now); }
            catch (Exception ex) { LogOnce(ref _judgmentBarErrorLogged, "[JudgmentBar] 그리기 오류", ex); }

            try { CustomMarathon.Draw(now); }
            catch (Exception ex) { LogOnce(ref _marathonDrawErrorLogged, "[CustomMarathon] 배너 그리기 오류", ex); }
        }
        catch (Exception ex)
        {
            Overlay.ForceRecheck();
            LogOnce(ref _overlaySetupErrorLogged, "[Overlay] 그리기 오류", ex);
        }
        finally
        {
            if (begun)
            {
                try { Overlay.End(); }
                catch (Exception ex)
                {
                    Overlay.ForceRecheck();
                    LogOnce(ref _overlaySetupErrorLogged, "[Overlay] End 오류", ex);
                }
            }
        }
    }

    /// <summary>
    /// 정적 패치용 한 번만 경고(v2.7.0). 곡 종료·카테고리 훅은 게임 메서드 안에서 돌아, 예외가 새면 원본까지 끊긴다
    /// (매 프레임 훅이면 Player.log가 같은 예외로 가득 참). 첫 예외만 남기고 그 뒤는 조용히 원본 동작에 맡긴다.
    /// </summary>
    internal static void WarnOnce(ref bool logged, string label, Exception ex)
    {
        if (logged) return;
        logged = true;
        Melon<Core>.Logger.Warning($"{label} (이후 같은 오류는 생략): {ex}");
    }

    private void LogOnce(ref bool logged, string label, Exception ex)
    {
        if (logged) return;
        logged = true;
        LoggerInstance.Warning($"{label} (이후 같은 오류는 생략): {ex}");
    }

    #region --- Dedicated CUSTOM Category & Custom 1-Note Chart Injection ---

    private static bool? _customPlayReady;

    /// <summary>
    /// 커스텀 곡을 끝까지 플레이하는 데 꼭 필요한 패치가 모두 붙었는지. 게임 업데이트로 이 중 하나라도 빠지면
    /// CUSTOM 탭 자체를 만들지 않는다: 탭이 있으면 곡을 고르는 순간 로딩 화면에서 멈춰(FMOD 뱅크 조회 NRE,
    /// 게임 BMS 해석기 거부) 게임을 강제 종료해야 했다. 탭을 숨기면 공식 곡은 그대로 플레이할 수 있다.
    /// 패치 적용이 끝난 뒤(카테고리 화면)에 처음 불리므로 한 번만 계산해 기억한다.
    /// </summary>
    internal static bool CustomPlayReady
    {
        get
        {
            if (_customPlayReady is bool ready) return ready;
            string[] missing = PatchResilience.MissingOf(
                typeof(TrackSelectController_GetTracks_Patch),
                typeof(SixtarGlobal_GotoPlayScene_Patch),
                typeof(SixtarGlobal_GotoPlayScene_LoadBundle_Patch),
                typeof(MikazukiConverter_Parse_Patch),
                typeof(PlayAssist.PlayRecordModule_RecordPlayData_Patch));
            ready = missing.Length == 0;
            if (!ready)
                Melon<Core>.Logger.Error($"[CustomCategory] 커스텀 곡 플레이에 필요한 패치가 빠져 CUSTOM 탭을 만들지 않음 " +
                    $"(곡을 고르면 로딩 화면에서 멈추거나 기록이 저장되므로): {string.Join(", ", missing)}. 공식 곡은 그대로 플레이할 수 있음");
            _customPlayReady = ready;
            return ready;
        }
    }

    private static bool ContainsIgnoreCase(Il2CppSystem.Collections.Generic.List<string> list, string value)
    {
        for (int i = 0; i < list.Count; i++)
            if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    // 1. CategorySelectController: Register "CUSTOM" category to category tabs list
    [HarmonyPatch(typeof(CategorySelectController), nameof(CategorySelectController.LoadData))]
    [CriticalPatch("곡 선택 상단 CUSTOM 카테고리 탭 생성")]
    public static class CategorySelectController_LoadData_Patch
    {
        public static void Postfix()
        {
            try
            {
                if (!CustomPlayReady) return;
                var categories = CategorySelectController.Categories;
                if (categories != null && !ContainsIgnoreCase(categories, CUSTOM_CATEGORY_NAME))
                {
                    categories.Add(CUSTOM_CATEGORY_NAME);
                    Melon<Core>.Logger.Msg($"[CustomCategory] 카테고리 목록에 '{CUSTOM_CATEGORY_NAME}' 탭 추가 완료");
                }
            }
            catch (Exception ex)
            {
                Melon<Core>.Logger.Error($"[CustomCategory] 카테고리 추가 중 오류: {ex}");
            }
        }
    }

    // 2. RhythmGameUtils: Also register "CUSTOM" to legacy/utility category dictionary and selectable array.
    // Typo-tolerant: resolves "GetSelectableCategoty" or "GetSelectableCategory" if fixed in a future update.
    [HarmonyPatch]
    [CriticalPatch("선택 가능 카테고리 목록에 CUSTOM 탭 등록")]
    public static class RhythmGameUtils_GetSelectableCategoty_Patch
    {
        public static MethodBase? TargetMethod()
            => PatchResilience.ResolveMethod(typeof(RhythmGameUtils), Type.EmptyTypes, "GetSelectableCategoty", "GetSelectableCategory");

        private static bool _errorLogged;

        public static void Postfix(ref Il2CppStringArray __result)
        {
            try
            {
                if (__result == null || !CustomPlayReady) return;
                for (int i = 0; i < __result.Length; i++)
                {
                    if (string.Equals(__result[i], CUSTOM_CATEGORY_NAME, StringComparison.OrdinalIgnoreCase)) return;
                }

                var newArr = new Il2CppStringArray(__result.Length + 1);
                for (int i = 0; i < __result.Length; i++)
                {
                    newArr[i] = __result[i];
                }
                newArr[__result.Length] = CUSTOM_CATEGORY_NAME;
                __result = newArr;
            }
            catch (Exception ex)
            {
                // 원래 배열은 그대로 둔다(공식 카테고리 선택은 계속 동작)
                WarnOnce(ref _errorLogged, "[CustomCategory] 선택 가능 카테고리에 CUSTOM 추가 실패", ex);
            }
        }
    }

    // 3. TrackSelectController.GetTracks: Feed custom tracks ONLY when category is "CUSTOM"
    [HarmonyPatch(typeof(TrackSelectController), nameof(TrackSelectController.GetTracks), new Type[] { typeof(string) })]
    [CriticalPatch("CUSTOM 카테고리 커스텀 곡 목록 반환")]
    public static class TrackSelectController_GetTracks_Patch
    {
        private static Il2CppSystem.Collections.Generic.List<ITrack>? cachedCustomTracks = null;
        public static Il2CppSystem.Collections.Generic.List<ITrack>? CachedCustomTracks => cachedCustomTracks;

        public static bool Prefix(TrackSelectController __instance, string category, ref Il2CppSystem.Collections.Generic.List<ITrack> __result)
        {
            // For ALL TRACKS or any official category: Let original code execute untouched.
            // Custom tracks will NOT appear in ALL TRACKS or other categories!
            if (__instance == null || !string.Equals(category, CUSTOM_CATEGORY_NAME, StringComparison.OrdinalIgnoreCase)) return true;
            try
            {
                try
                {
                    if (CustomTrackManager.RefreshIfChanged())
                        cachedCustomTracks = null;

                    if (cachedCustomTracks == null)
                    {
                        var template = PickTemplate(__instance.GetAllTracks());

                        if (template != null)
                        {
                            cachedCustomTracks = CustomTrackManager.CreateCustomTrackList(template);
                            Melon<Core>.Logger.Msg($"[CustomCategory] CUSTOM 탭에 커스텀 곡 {cachedCustomTracks.Count}곡 등록");
                            MediaOverrideManager.PreloadAll(CustomTrackManager.LoadedAlbums);
                        }
                    }
                }
                catch (Exception ex)
                {
                    Melon<Core>.Logger.Error($"[CustomCategory] 커스텀 곡 목록 생성 실패: {ex.Message}");
                }

                __result = cachedCustomTracks ?? new Il2CppSystem.Collections.Generic.List<ITrack>();
                return false; // Skip original filtering, return our isolated custom list
            }
            catch (Exception ex)
            {
                // 빈 목록조차 못 만들면(인터롭 문제) 원본 필터에 맡긴다: CUSTOM 카테고리 공식 곡은 없어 빈 탭이 된다.
                WarnOnce(ref _resultErrorLogged, "[CustomCategory] CUSTOM 탭 목록 반환 실패(원본 필터로)", ex);
                return true;
            }
        }

        private static bool _resultErrorLogged;

        private static bool _templateFallbackWarned;

        /// <summary>
        /// 커스텀 곡 복제의 기증 곡: "Starting Point"(TrackData) → 첫 TrackData → 첫 곡. 전에는 이름이 맞지 않으면
        /// 무조건 목록 첫 곡을 썼는데, 업데이트로 그 곡이 다른 ITrack 구현(TryCast 실패)이면 TrackData 속성(레벨 배열 등)을
        /// 하나도 복사하지 못한 곡이 만들어졌다. 기증 곡이 바뀌면 한 번 경고해 로그로 알 수 있게 한다.
        /// </summary>
        private static ITrack? PickTemplate(Il2CppSystem.Collections.Generic.List<ITrack>? allTracks)
        {
            if (allTracks == null || allTracks.Count == 0) return null;
            ITrack? firstData = null, first = null;
            for (int i = 0; i < allTracks.Count; i++)
            {
                var t = allTracks[i];
                if (t == null) continue;
                first ??= t;
                bool isData = t.TryCast<TrackLoader.TrackData>() != null;
                if (isData && string.Equals(t.DisplayName, "Starting Point", StringComparison.OrdinalIgnoreCase)) return t;
                if (isData) firstData ??= t;
            }
            var pick = firstData ?? first;
            if (pick != null && !_templateFallbackWarned)
            {
                _templateFallbackWarned = true;
                Melon<Core>.Logger.Warning($"[CustomCategory] 기증 곡 'Starting Point'(TrackData)를 찾지 못해 '{pick.DisplayName}'을 대신 씀" +
                    (firstData == null ? " — TrackData 형식 곡이 없어 곡 속성 일부가 기본값" : "") + " (게임 업데이트로 곡 목록이 바뀌었을 수 있음)");
            }
            return pick;
        }
    }

    // 4. In-Game Play Trigger & Custom Chart Injection
    [HarmonyPatch(typeof(SixtarGlobal), nameof(SixtarGlobal.GotoPlayScene), new Type[] { typeof(ITrack), typeof(ELevels), typeof(EPlayStyle) })]
    [CriticalPatch("커스텀 곡 플레이 활성화 및 앨범 선택 상태 설정")]
    public static class SixtarGlobal_GotoPlayScene_Patch
    {
        public static void Prefix(ITrack track, ELevels level, EPlayStyle playStyle)
        {
            CurrentPlayStyleIsLunar = playStyle == EPlayStyle.LIGHT;
            // 곡 분류·설정 리로드 예외가 GotoPlayScene 원본(곡 시작)까지 끊지 않게 가둔다(v2.7.5). 분류를 끝내기 전에
            // 실패하면 지난 곡의 커스텀 상태가 남지 않도록 공식 곡으로 둔다.
            bool decided = false;
            try
            {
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
            FinishProcessor_UpdatePatternTime_Patch.InvalidateCache();
            if (__instance == null || !IsCustomTrackActive) return;
            try
            {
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
            if (!IsCustomTrackActive || __instance is null) return;
            try { Extend(__instance); }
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

    // All Songs & DLC Unlock hooks are in Features/Unlock.cs.
    // Offline Guard & Server Sync Block patches are consolidated in Features/OfflineBypass.cs.
}
