using System;
using System.Collections.Generic;
using System.IO;
using MelonLoader;
using Il2Cpp;
using Il2CppRhythmGame;
using Il2CppSixtarGate;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SixtarGateMod.Loaders;
using SixtarGateMod.Models;

namespace SixtarGateMod.Managers;

public static class CustomTrackManager
{
    private const string LOG_PREFIX = "[CustomTrackManager]";

    public static string HwaFolderPath { get; private set; } = "";

    // 스캔은 작업 스레드가 이 두 필드에 채운다. 메인 스레드는 아래 속성으로만 읽고, 속성은 스캔이 끝나기를 기다린다.
    private static readonly List<CustomAlbumInfo> Albums = new();
    private static readonly Dictionary<string, CustomAlbumInfo> ById = new(StringComparer.OrdinalIgnoreCase);
    private static System.Threading.Tasks.Task<List<ModLog.Entry>>? _scan;
    private static long _lastHwaStamp;

    public static List<CustomAlbumInfo> LoadedAlbums { get { CompleteScan(); return Albums; } }
    public static Dictionary<string, CustomAlbumInfo> AlbumsByTrackId { get { CompleteScan(); return ById; } }

    public static CustomAlbumInfo? CurrentSelectedAlbum { get; set; } = null;

    /// <summary>
    /// hwa 폴더를 만들고 스캔을 작업 스레드에서 시작한다. 15곡 기준 0.1~0.4초(디스크 캐시에 따라)가 부팅 메인 스레드에서
    /// 빠지고 Harmony 적용(2~3초)과 겹친다. 결과는 <see cref="CompleteScan"/>(부팅 끝, 또는 첫 조회)에서 받는다.
    /// </summary>
    public static void Initialize(string gameRoot)
    {
        try
        {
            // Same root as every other folder of the mod (MelonEnvironment.GameRootDirectory). AppDomain.BaseDirectory
            // happened to be the game folder too, but it is the loader's choice, not a guarantee.
            HwaFolderPath = Path.GetFullPath(Path.Combine(gameRoot, "hwa"));

            if (!Directory.Exists(HwaFolderPath))
            {
                Directory.CreateDirectory(HwaFolderPath);
                Melon<Core>.Logger.Msg($"{LOG_PREFIX} 'hwa' 폴더 생성: {HwaFolderPath}");
            }

            Melon<Core>.Logger.Msg($"{LOG_PREFIX} 'hwa' 폴더에서 커스텀 곡 검색 시작 (작업 스레드)");
            _scan = System.Threading.Tasks.Task.Run(() => ModLog.RunCaptured(() => { ScanHwaFolder(); }));
        }
        catch (Exception ex)
        {
            Melon<Core>.Logger.Error($"{LOG_PREFIX} 초기화 오류: {ex}");
        }
    }

    /// <summary>스캔이 끝나기를 기다리고(보통 이미 끝남) 그동안 모은 로그를 출력한다. 메인 스레드에서만 부른다.</summary>
    public static void CompleteScan()
    {
        var scan = _scan;
        if (scan == null) return;
        try
        {
            var entries = scan.Result;
            _scan = null;
            ModLog.Flush(entries);
        }
        catch (Exception ex)
        {
            _scan = null;
            Melon<Core>.Logger.Error($"{LOG_PREFIX} 커스텀 곡 검색 실패: {ex.GetBaseException()}");
        }
    }

    /// <summary>
    /// hwa 폴더나 직계 하위 폴더가 변경되었으면 다시 스캔하고 true를 반환한다.
    /// CUSTOM 탭 진입 시 호출되어 게임 재시작 없이 새 커스텀 곡을 인식한다.
    /// </summary>
    public static bool RefreshIfChanged()
    {
        CompleteScan();
        if (string.IsNullOrEmpty(HwaFolderPath))
            return false;
        if (!Directory.Exists(HwaFolderPath))
        {
            if (Albums.Count == 0 && _lastHwaStamp == 0) return false;
            _chart = null;
            _chartPath = null;
            Albums.Clear();
            ById.Clear();
            _folderCache.Clear();
            _lastHwaStamp = 0;
            _reusedLastScan = 0;
            // 폴더를 지웠다가 같은 이름으로 되살리면 예전 실패 기록 때문에 자켓·BGA 미리 읽기를 건너뛰지 않게(v2.6.1)
            MediaOverrideManager.ClearFailed();
            Melon<Core>.Logger.Msg($"{LOG_PREFIX} 'hwa' 폴더가 사라져 커스텀 곡 목록을 비움");
            return true;
        }

        // 곡 폴더 안 파일까지 훑으므로(아래) 탭을 연달아 바꿀 때 디스크를 반복해서 읽지 않게 1초에 한 번만 확인.
        long nowTicks = Environment.TickCount64;
        if (nowTicks - _lastStampCheck < 1000) return false;
        _lastStampCheck = nowTicks;

        long current = ComputeHwaStamp();
        if (current == _lastHwaStamp)
            return false;

        // 하위 폴더 열거가 실패하면(옮기는 중·권한) 이전 목록·차트·자켓 실패 캐시를 그대로 두고 1초 뒤 다시 본다.
        if (!ScanHwaFolder())
        {
            Core.DebugLog($"{LOG_PREFIX} 'hwa' 폴더 변경 감지했으나 하위 폴더 열거 실패 — 이전 목록 유지(다음 확인 때 다시)");
            return false;
        }
        _chart = null;
        _chartPath = null;
        MediaOverrideManager.ClearFailed();
        Melon<Core>.Logger.Msg($"{LOG_PREFIX} 'hwa' 폴더 변경 감지 → 커스텀 곡 다시 스캔 ({Albums.Count}곡, 바뀌지 않은 폴더 {_reusedLastScan}곡은 다시 읽지 않음)");
        return true;
    }

    private static long _lastStampCheck = long.MinValue / 2;

    /// <summary>
    /// hwa 폴더(루트도 곡 폴더 하나로 쓰임)와 직계 하위 폴더의 파일 목록·크기·수정 시각을 접은 값.
    /// 폴더 수정 시각만 보던 때는 파일을 만들거나 지울 때만 바뀌어서, info.txt를 제자리에서 고쳐 저장하면
    /// (메모장 등) 제목·아티스트 변경이 게임을 다시 켤 때까지 반영되지 않았다. 열거 결과의 속성(FileSystemInfo)을
    /// 쓰므로 파일마다 따로 stat하지 않는다.
    /// </summary>
    private static long ComputeHwaStamp()
    {
        try
        {
            if (HwaStamp.TryCompute(HwaFolderPath, out long stamp)) return stamp;
            Core.DebugLog($"{LOG_PREFIX} hwa 폴더 일시 접근 불가 — 이전 지문 유지(다음 확인 때 다시)");
            return _lastHwaStamp;
        }
        catch (Exception ex)
        {
            // 폴더를 지우거나 옮기는 중 등: 이번 확인은 "안 바뀜"으로 두고 다음 확인(1초 뒤)에 다시 본다.
            // (GetTracks Prefix 안이라 예외를 내보내면 CUSTOM 탭이 깨진다)
            Core.DebugLog($"{LOG_PREFIX} hwa 폴더 지문 계산 실패(다음 확인 때 다시): {ex.Message}");
            return _lastHwaStamp;
        }
    }

    /// <summary>
    /// 곡 폴더 경로 → 재사용 기록(<see cref="HwaScan.CacheEntry"/>). 다시 스캔할 때 지문이 같은 폴더는 info.txt·BMS를
    /// 다시 읽지 않고 앨범을 그대로 쓴다. 전에는 곡 하나만 추가해도 CUSTOM 탭에 들어가는 순간 메인 스레드에서 모든 곡의
    /// 곡 정보와 BMS를 다시 해석했다(2026-11-24).
    /// </summary>
    private static Dictionary<string, HwaScan.CacheEntry> _folderCache = new(StringComparer.OrdinalIgnoreCase);
    private static int _reusedLastScan;

    // 작업 스레드에서도 돈다: 스캔 규칙은 순수 모듈 HwaScan(단위 테스트, v2.8.5), 여기서는 결과를 원자적으로 교체하고 요약만 남긴다.
    /// <returns>목록을 새 스캔 결과로 바꿨으면 true, 하위 폴더 열거 실패로 이전 목록을 유지했으면 false.</returns>
    private static bool ScanHwaFolder()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var result = HwaScan.Scan(HwaFolderPath, _folderCache);
        if (result == null) return false; // 하위 폴더 열거 실패: 이전 목록 유지(다음 확인 때 다시)

        Albums.Clear();
        Albums.AddRange(result.Albums);
        ById.Clear();
        foreach (var kv in result.ById) ById[kv.Key] = kv.Value;
        _reusedLastScan = result.Reused;
        _lastHwaStamp = result.Stamp;
        _folderCache = result.Cache;
        // 잠겨 있어 못 읽은 곡이 있으면 지문이 같아도 다음 확인 때 다시 스캔한다(나머지 곡은 재사용이라 싸다). 계속 못 읽는
        // 파일(권한 없음 등) 때문에 탭에 들어갈 때마다 목록을 다시 만들지 않게 연달아 5번까지만(v2.11.42).
        if (result.ReadFailures == 0) _readRetries = 0;
        else if (_readRetries < MaxReadRetries)
        {
            _readRetries++;
            _lastHwaStamp = ~result.Stamp;
        }
        if (!Directory.Exists(HwaFolderPath)) return true;
        ModLog.Msg($"{LOG_PREFIX} 검색 완료: 커스텀 곡 {result.Albums.Count}곡 발견 ({sw.Elapsed.TotalMilliseconds:F0}ms" +
                   (result.Reused > 0 ? $", {result.Reused}곡은 바뀌지 않아 재사용)" : ")"));
        return true;
    }

    private const int MaxListedOrphans = 8;
    private const int MaxReadRetries = 5;
    private static int _readRetries;

    private static string? _chartPath, _chart;
    private static DateTime _chartWrite;
    private static long _chartLength = -1;

    /// <summary>
    /// Reads the album chart and, when it uses the sxtg2 encoding, rewrites it for the game's BMSConverter.
    /// The play-scene bootstrap and MikazukiConverter.Parse both ask for it on one load, so the result is kept until
    /// another chart is requested or the file changes.
    /// </summary>
    public static string LoadChartText(CustomAlbumInfo album)
    {
        if (album == null || string.IsNullOrEmpty(album.BmsPath)) return "";
        string path = album.BmsPath!;
        var fi = new FileInfo(path);
        if (!fi.Exists)
        {
            ModLog.Warning($"{LOG_PREFIX} 차트 파일이 사라져 읽을 수 없습니다: '{path}'");
            return "";
        }
        var write = fi.LastWriteTimeUtc;
        long len = fi.Length;
        if (_chart != null && string.Equals(_chartPath, path, StringComparison.OrdinalIgnoreCase) && _chartWrite == write && _chartLength == len) return _chart;

        string content = BuildNormalizedChartText(path);
        (_chartPath, _chartWrite, _chartLength, _chart) = (path, write, len, content);
        return content;
    }

    private static string BuildNormalizedChartText(string path)
    {
        string fileName = Path.GetFileName(path);
        // 게임은 #RANDOM/#IF를 몰라 모든 갈래의 노트를 겹쳐 읽는다: 한 갈래만 남겨 넘긴다(v2.18.7)
        string rawText = BmsControlFlow.Apply(TextDecoder.ReadAllText(path, TextDecoder.BmsFallback), out var branches);
        if (branches.HasControlFlow)
            ModLog.Warning($"{LOG_PREFIX} '{fileName}' {branches.Describe()}");
        string content = SxtgBmsConverter.NormalizeValueWidth(rawText, out bool widened);
        if (widened)
            Core.DebugLog($"{LOG_PREFIX} '{fileName}'는 3자리 값(#WAV001) 차트라 2자리 값으로 변환해 읽음");
        if (SxtgBmsConverter.IsSxtgFormat(content))
        {
            content = SxtgBmsConverter.Convert(content, out int notes, out var orphans);
            if (orphans.Count > 0)
                ModLog.Warning($"{LOG_PREFIX} '{fileName}' 짝 없는 롱노트 표시 {orphans.Count}개를 뺌: " +
                    string.Join(", ", orphans.GetRange(0, Math.Min(MaxListedOrphans, orphans.Count))) + (orphans.Count > MaxListedOrphans ? " …" : ""));
            Core.DebugLog($"{LOG_PREFIX} sxtg2 차트 '{fileName}'를 게임 BMS 형식으로 변환 (마커 {notes}개)");
        }
        try
        {
            content = GameBmsNormalizer.Normalize(content, out string? fixes);
            if (fixes != null)
                ModLog.Msg($"{LOG_PREFIX} '{fileName}'를 게임이 읽을 수 있게 고쳐 씀(원본 파일은 그대로): {fixes}");
        }
        catch (Exception ex)
        {
            // 정리 단계의 오류로 원래 잘 되던 차트까지 1노트가 되면 안 된다: 정리 전 내용을 그대로 넘긴다(v2.11.49)
            ModLog.Warning($"{LOG_PREFIX} '{fileName}' 정리 실패(정리 없이 진행): {ex.Message}");
        }
        return content;
    }

    public static CustomAlbumInfo? FindAlbum(string? trackId)
        => !string.IsNullOrEmpty(trackId) && AlbumsByTrackId.TryGetValue(trackId, out var album) ? album : null;

    /// <summary>
    /// Builds the list of ITrack objects to present in the "CUSTOM" category tab.
    /// Uses template TrackData (Starting Point) as donor for required Unity structures.
    /// </summary>
    private sealed class TemplateHoist
    {
        public TrackLoader.TrackData? Data;
        public string[]? Levels;
        public float BgaOffset;
        public string? VisibilityId;
        public string? UnlockId;
        public int UpdateData;
        public Il2CppSystem.Collections.Generic.Dictionary<string, string>? ArtistInfos;
    }

    private static TemplateHoist HoistTemplate(ITrack template)
    {
        var templateData = template.TryCast<TrackLoader.TrackData>();
        var rawLevels = templateData?.solarLevels;
        string[]? levels = null;
        if (rawLevels != null && rawLevels.Length > 0)
        {
            levels = new string[rawLevels.Length];
            for (int i = 0; i < rawLevels.Length; i++) levels[i] = rawLevels[i];
        }
        return new TemplateHoist
        {
            Data = templateData,
            Levels = levels,
            BgaOffset = template.BGAOffset,
            VisibilityId = template.VisibilityID,
            UnlockId = template.UnlockID,
            UpdateData = template.UpdateData,
            ArtistInfos = template.ArtistInfos,
        };
    }

    public static Il2CppSystem.Collections.Generic.List<ITrack> CreateCustomTrackList(ITrack template)
    {
        var resultList = new Il2CppSystem.Collections.Generic.List<ITrack>();
        if (template == null) return resultList;
        var hoist = HoistTemplate(template);

        // With no album in hwa/ yet, the tab still shows a 1-note Starting Point so the pipeline can be tried out.
        if (LoadedAlbums.Count == 0)
            resultList.Add(CloneTrackData(hoist, "CUSTOM_1NOTE_DEFAULT", "Starting Point (Custom 1-Note)", "Starting Point Custom", "LucaProject", 160f, null).Cast<ITrack>());

        foreach (var album in Albums)
            resultList.Add(CloneTrackData(hoist, album.TrackId, album.Title, album.Title, album.Artist, album.Bpm, album.Difficulties).Cast<ITrack>());

        return resultList;
    }

    private static readonly Action<TrackLoader.TrackData, TrackLoader.TrackData> CopyTemplateTrackProperties =
        PatchResilience.CreatePropertyCloner<TrackLoader.TrackData>(
            "TrackID", "_TrackID_k__BackingField",
            "DisplayName", "_DisplayName_k__BackingField",
            "DisplayNameEN", "_DisplayNameEN_k__BackingField",
            "Composer", "_Composer_k__BackingField",
            "Category", "_Category_k__BackingField",
            "LicenseCopy", "_LicenseCopy_k__BackingField",
            "DisplayBPM", "_DisplayBPM_k__BackingField",
            "BGAOffset", "_BGAOffset_k__BackingField",
            "VisibilityID", "_VisibilityID_k__BackingField",
            "UnlockID", "_UnlockID_k__BackingField",
            "UpdateData", "_UpdateData_k__BackingField",
            "ArtistInfos", "_ArtistInfos_k__BackingField",
            "IsFavorite", "_IsFavorite_k__BackingField",
            "solarLevels", "lunarLevels");

    private static (Il2CppStringArray Solar, Il2CppStringArray Lunar) BuildLevelArrays(string[]? templateLevels, List<int>? difficulties)
    {
        // Level array size follows the template (typically 4: Comet, Nova, SuperNova, Quasar).
        int levelCount = templateLevels != null && templateLevels.Length > 0 ? templateLevels.Length : 4;
        var solarArr = new Il2CppStringArray(levelCount);
        var lunarArr = new Il2CppStringArray(levelCount);
        for (int i = 0; i < levelCount; i++)
        {
            // 0은 "그 자리를 읽지 못함"(TrackInfoParser.ParseLevels): 틀 값을 쓴다
            string level = difficulties != null && i < difficulties.Count && difficulties[i] > 0 ? difficulties[i].ToString("D2", System.Globalization.CultureInfo.InvariantCulture)
                : templateLevels != null && i < templateLevels.Length ? templateLevels[i]
                : "10";
            solarArr[i] = level;
            lunarArr[i] = level;
        }
        return (solarArr, lunarArr);
    }

    private static TrackLoader.TrackData CloneTrackData(
        TemplateHoist hoist, string trackId, string displayName, string displayNameEN,
        string composer, float bpm, List<int>? difficulties)
    {
        var (solarArr, lunarArr) = BuildLevelArrays(hoist.Levels, difficulties);

        var cloned = new TrackLoader.TrackData();
        // Copy all properties from the donor TrackData first so any new fields added in future game updates are preserved.
        if (hoist.Data != null)
            CopyTemplateTrackProperties(hoist.Data, cloned);

        cloned._TrackID_k__BackingField = trackId;
        cloned._DisplayName_k__BackingField = displayName;
        cloned._DisplayNameEN_k__BackingField = displayNameEN;
        cloned._Composer_k__BackingField = composer;
        cloned._Category_k__BackingField = Core.CUSTOM_CATEGORY_NAME;
        cloned._LicenseCopy_k__BackingField = "";
        cloned._DisplayBPM_k__BackingField = bpm.ToString("F0", System.Globalization.CultureInfo.InvariantCulture);
        cloned._BGAOffset_k__BackingField = hoist.BgaOffset;
        cloned._VisibilityID_k__BackingField = hoist.VisibilityId;
        cloned._UnlockID_k__BackingField = hoist.UnlockId;
        cloned._UpdateData_k__BackingField = hoist.UpdateData;
        cloned._ArtistInfos_k__BackingField = hoist.ArtistInfos;
        cloned.solarLevels = solarArr;
        cloned.lunarLevels = lunarArr;
        return cloned;
    }
}
