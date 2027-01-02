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

[assembly: MelonInfo(typeof(SixtarGateMod.Core), "SixtarGateMod", "2.19.2", "화영왕 (Hwa-young-wang)")]
[assembly: MelonGame("Lyrebird Studio", "Sixtar Gate STARTRAIL")]
// OnInitializeMelon calls PatchAll itself; without this MelonLoader auto-patches too and every hook runs twice.
[assembly: HarmonyDontPatchAll]

namespace SixtarGateMod;

public partial class Core : MelonMod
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
        RunBootStep("BootEnvironment", LogBootEnvironment);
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
        RunBootStep("SmokeTest", () => SmokeTest.Begin(HarmonyInstance));
    }

    // 실제 .NET 런타임·MelonLoader 버전·로드된 모드 DLL 시각(v2.11.54): 게임·런타임·모드 중 무엇이 바뀌었는지 로그만으로 가른다.
    private void LogBootEnvironment()
    {
        string? loader = typeof(MelonMod).Assembly.GetName().Version?.ToString(3);
        string path = typeof(Core).Assembly.Location;
        if (string.IsNullOrEmpty(path))
            path = System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.ModsDirectory, "SixtarGateMod.dll");
        var file = new System.IO.FileInfo(path);
        bool exists = file.Exists;
        LoggerInstance.Msg(BootEnvironment.Describe(Environment.Version.ToString(), loader, file.Name,
            exists ? file.LastWriteTime : null, exists ? file.Length : 0));
        if (BootEnvironment.RuntimeWarning(Environment.Version.Major) is { } warn) LoggerInstance.Warning(warn);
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

    // 모든 모드의 OnInitializeMelon과 Unity 첫 Start가 끝난 뒤: 다른 모드가 같은 게임 메서드를 패치했는지 한 번 알린다(v2.11.53).
    public override void OnLateInitializeMelon() => RunBootStep("PatchOwners", ReportForeignPatches);

    private void ReportForeignPatches()
    {
        var patched = new List<(string?, IEnumerable<string?>?)>();
        foreach (var m in HarmonyInstance.GetPatchedMethods())
        {
            if (m == null) continue;
            var info = HarmonyLib.Harmony.GetPatchInfo(m);
            patched.Add(($"{m.DeclaringType?.Name}.{m.Name}", info?.Owners));
        }
        string? line = PatchOwners.Format(PatchOwners.Foreign(patched, HarmonyInstance.Id));
        if (line != null) LoggerInstance.Warning(line);
    }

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
        if (SmokeTest.Enabled) SmokeTest.OnSceneLoaded(sName);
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

    public override void OnUpdate()
    {
        if (SmokeTest.Enabled) SmokeTest.Tick();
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
            HideOverlayOnce();
            return;
        }
        _overlayIdle = false;
        DrawOverlay(now);
    }

    private void HideOverlayOnce()
    {
        if (_overlayIdle) return;
        try { Overlay.HideAll(); }
        catch (Exception ex) { LogOnce(ref _overlaySetupErrorLogged, "[Overlay] 숨기기 오류", ex); }
        _overlayIdle = true;
    }

    private void DrawOverlay(float now)
    {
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
            if (!string.Equals(category, CUSTOM_CATEGORY_NAME, StringComparison.OrdinalIgnoreCase)) return true;
            try
            {
                if (__instance == null) return true;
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

    #endregion

    // Play trigger, chart injection, FinishProcessor & audio patches are in Features/Core.PlayPatches.cs.
    // All Songs & DLC Unlock hooks are in Features/Unlock.cs.
    // Offline Guard & Server Sync Block patches are consolidated in Features/OfflineBypass.cs.
}
