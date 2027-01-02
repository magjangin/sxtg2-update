using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using SixtarGateMod.Loaders;
using SixtarGateMod.Models;

namespace SixtarGateMod.Managers;

/// <summary>
/// hwa 폴더 스캔의 순수 부분: 곡 폴더 열거, 곡 정보·BMS 머리 해석, 미디어 파일 고르기, 곡 ID 충돌 번호, 바뀌지 않은 폴더 재사용.
/// Unity·IL2CPP를 부르지 않아 작업 스레드에서 돌고 단위 테스트(<c>HwaScanTests</c>)로 시험한다(v2.8.5에 <see cref="CustomTrackManager"/>에서
/// 떼어 냄 — 전에는 게임 형식과 같은 파일에 있어 스캔 규칙에 테스트가 하나도 없었다). 결과 교체·로그 출력은 <see cref="CustomTrackManager"/>가 한다.
/// </summary>
public static class HwaScan
{
    public static readonly string[] BmsExtensions = { ".bms", ".bme", ".bml" };
    public static readonly string[] AudioExtensions = { ".ogg", ".mp3", ".wav" };
    public static readonly string[] VideoExtensions = { ".mp4" };
    public static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg" };

    /// <summary>곡 폴더 하나의 재사용 기록: 그 폴더의 파일 지문, 충돌 번호 붙이기 전 곡 ID, 앨범.</summary>
    public readonly record struct CacheEntry(long Stamp, string BaseId, CustomAlbumInfo Album);

    public sealed class Result
    {
        /// <summary>폴더 이름 순(루트 먼저). 같은 곡 ID는 뒤의 것에 <c>_2</c>, <c>_3</c>…</summary>
        public List<CustomAlbumInfo> Albums { get; } = new();
        public Dictionary<string, CustomAlbumInfo> ById { get; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary>다음 스캔에 넘길 재사용 기록(폴더 전체 경로 → 기록).</summary>
        public Dictionary<string, CacheEntry> Cache { get; } = new(StringComparer.OrdinalIgnoreCase);
        /// <summary><see cref="HwaStamp.Compute"/>와 같은 공식의 전체 지문(변경 확인용).</summary>
        public long Stamp { get; internal set; }
        /// <summary>지문이 같아 다시 읽지 않은 곡 수.</summary>
        public int Reused { get; internal set; }
        /// <summary>곡 정보나 차트를 못 읽은(잠김 등) 곡 수. 0이 아니면 지문이 같아도 다시 스캔해야 한다(v2.11.42).</summary>
        public int ReadFailures { get; internal set; }
        /// <summary>차트가 없어 곡으로 넣지 못한 폴더 이름(안쪽에서 곡을 찾은 묶음 폴더는 제외, v2.11.46).</summary>
        public List<string> FoldersWithoutChart { get; } = new();
    }

    /// <summary>
    /// <paramref name="hwaFolder"/>(루트도 곡 폴더 하나로 쓰임)와 직계 하위 폴더를 훑는다. 직계 하위 폴더에 차트가 없으면 그 안쪽 폴더를
    /// 한 단계 더 본다(<see cref="HwaStamp.InnerSongDirs"/>, v2.11.44). <paramref name="previous"/>에 지문이 같은
    /// 폴더가 있으면 곡 정보·BMS를 다시 읽지 않는다. 폴더가 없으면 빈 결과, 하위 폴더 열거 자체가 실패하면 null(이전 결과 유지).
    /// </summary>
    public static Result? Scan(string hwaFolder, IReadOnlyDictionary<string, CacheEntry>? previous)
    {
        var result = new Result();
        if (string.IsNullOrEmpty(hwaFolder) || !Directory.Exists(hwaFolder)) return result;

        var root = new DirectoryInfo(hwaFolder);
        DirectoryInfo[] subDirs;
        try
        {
            subDirs = HwaStamp.SortedSubDirs(root);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ModLog.Warning($"{LogPrefix} hwa 하위 폴더 열거 실패: {ex.Message}");
            return null;
        }
        var albumFolders = new List<DirectoryInfo>(1 + subDirs.Length) { root };
        albumFolders.AddRange(subDirs);

        var slots = new SlotResult[albumFolders.Count];
        if (albumFolders.Count >= 4)
            Parallel.For(0, albumFolders.Count, di => slots[di] = ReadFolderSlot(albumFolders[di], previous, lookInside: di > 0));
        else
        {
            for (int di = 0; di < albumFolders.Count; di++)
                slots[di] = ReadFolderSlot(albumFolders[di], previous, lookInside: di > 0);
        }

        // 단일 순회에서 HwaStamp.Compute와 같은 공식으로 전체 지문을 함께 계산해 중복 디렉터리 열거를 없앤다.
        result.Stamp = CollectAlbumSlots(albumFolders, slots, subDirs.Length, previous, result);
        if (result.FoldersWithoutChart.Count > 0)
            ModLog.Warning($"{LogPrefix} 차트(.bms/.bme/.bml)가 없어 건너뛴 폴더 {result.FoldersWithoutChart.Count}개: " +
                string.Join(", ", result.FoldersWithoutChart.GetRange(0, Math.Min(MaxListedFolders, result.FoldersWithoutChart.Count))) +
                (result.FoldersWithoutChart.Count > MaxListedFolders ? " …" : ""));
        return result;
    }

    private static long CollectAlbumSlots(
        List<DirectoryInfo> albumFolders, SlotResult[] slots, int subDirCount,
        IReadOnlyDictionary<string, CacheEntry>? previous, Result result)
    {
        long totalStamp = 0;
        for (int di = 0; di < slots.Length; di++)
        {
            var slot = slots[di];
            totalStamp = di == 0 ? HwaStamp.Begin(slot.Stamp, subDirCount) : HwaStamp.AddFolder(totalStamp, albumFolders[di].Name, slot.Stamp);
            AddAlbumEntry(albumFolders[di].FullName, slot, previous, result);
            bool hasSong = di == 0 || slot.Album != null || slot.ErrorMessage != null;
            if (slot.Inner != null)
                foreach (var (dir, inner) in slot.Inner)
                {
                    totalStamp = HwaStamp.AddFolder(totalStamp, HwaStamp.InnerKey(albumFolders[di], dir), inner.Stamp);
                    AddAlbumEntry(dir.FullName, inner, previous, result);
                    hasSong |= inner.Album != null || inner.ErrorMessage != null;
                }
            if (!hasSong) result.FoldersWithoutChart.Add(albumFolders[di].Name);
        }
        return totalStamp;
    }

    private static void AddAlbumEntry(
        string folder, SlotResult slot, IReadOnlyDictionary<string, CacheEntry>? previous, Result result)
    {
        if (slot.ErrorMessage != null)
        {
            ModLog.Warning($"{LogPrefix} 곡 폴더 로드 실패 '{Path.GetFileName(folder)}': {slot.ErrorMessage}");
            return;
        }
        if (slot.Album == null)
            return;

        var album = slot.Album;
        string baseId = slot.BaseId!;
        if (slot.Reused)
        {
            album.TrackId = baseId; // 충돌 번호는 아래에서 이번 스캔 순서로 다시 붙인다
            result.Reused++;
        }
        else if (slot.Problem != null)
        {
            // 새로 읽은 곡만: 재사용한 곡은 처음 읽을 때 이미 알렸다
            ModLog.Warning($"{LogPrefix} '{Path.GetFileName(folder)}' 확인 필요: {slot.Problem}");
        }
        // 못 읽은 곡을 재사용 기록에 넣으면 파일이 풀려도 지문이 그대로라, 기본값(BPM 150·폴더 이름)이 파일을 다시 저장할 때까지 남는다.
        // 지난번에 읽은 기록은 남겨 둔다(지문이 달라 재사용되지는 않고, 연달아 못 읽어도 지난 값을 계속 보여 주는 데 쓴다).
        if (!album.ReadFailed) result.Cache[folder] = new CacheEntry(slot.Stamp, baseId, album);
        else
        {
            result.ReadFailures++;
            if (previous != null && previous.TryGetValue(folder, out var old)) result.Cache[folder] = old;
        }
        // "A B" and "A_B" folders map to the same ID; keep both by numbering the later one.
        if (result.ById.ContainsKey(album.TrackId))
        {
            int n = 2;
            while (result.ById.ContainsKey($"{baseId}_{n}")) n++;
            album.TrackId = $"{baseId}_{n}";
            ModLog.Warning($"{LogPrefix} 곡 ID '{baseId}'가 겹쳐 '{Path.GetFileName(folder)}'는 '{album.TrackId}'로 등록");
        }
        result.Albums.Add(album);
        result.ById[album.TrackId] = album;
        // DebugLog=0(기본)이면 곡마다 긴 경로 6개를 붙인 문자열을 만들지 않는다(재스캔·대형 라이브러리에서 곡 수만큼 할당되던 것, v2.10.2).
        if (ModLog.DebugEnabled)
            ModLog.Debug(string.Create(CultureInfo.InvariantCulture,
                $"{LogPrefix} 커스텀 곡 로드: '{album.Title}' - '{album.Artist}' (BPM: {album.Bpm}, 노트 길이: {album.Duration:F1}초, 자켓: {album.JacketPath}, BGA: {album.BgaPath}, 음원: {album.BgmPath}, 프리뷰: {album.PreviewPath})"));
    }

    // 안쪽 폴더 결과를 품으므로 구조체가 아니라 클래스(자기 자신을 담은 제네릭 필드가 있는 구조체는 런타임마다 형식 로드가 까다롭다).
    private sealed record SlotResult(long Stamp, CustomAlbumInfo? Album, string? BaseId, bool Reused, string? ErrorMessage,
        List<(DirectoryInfo Dir, SlotResult Slot)>? Inner = null, string? Problem = null);

    private const int MaxListedFolders = 10;

    private static SlotResult ReadFolderSlot(DirectoryInfo dir, IReadOnlyDictionary<string, CacheEntry>? previous, bool lookInside)
    {
        // 폴더당 1회만 디렉터리를 읽고 정렬된 파일 목록을 메모리에서 재사용(곡 정보·차트·미디어 탐색·폴더 지문 공용).
        FileInfo[] infos = GetSortedFiles(dir);
        long stamp = HwaStamp.FoldFiles(infos);

        // 지문은 위에서 모든 파일로 계산했다(HwaStamp.Compute와 같아야 함). 고르는 목록에서만 부속 파일을 뺀다.
        int usableCount = 0;
        for (int i = 0; i < infos.Length; i++)
            if (!IsAppleDouble(infos[i].Name)) usableCount++;
        string[] files = new string[usableCount];
        for (int i = 0, w = 0; i < infos.Length; i++)
            if (!IsAppleDouble(infos[i].Name)) files[w++] = infos[i].FullName;
        string? bmsFile = FindFirstByExtension(files, BmsExtensions);
        if (string.IsNullOrEmpty(bmsFile))
        {
            List<(DirectoryInfo, SlotResult)>? inner = null;
            if (lookInside)
                foreach (var sub in HwaStamp.InnerSongDirs(dir, infos))
                    (inner ??= new()).Add((sub, ReadFolderSlot(sub, previous, lookInside: false)));
            return new SlotResult(stamp, null, null, false, null, inner);
        }

        try
        {
            if (previous != null && previous.TryGetValue(dir.FullName, out var hit) && hit.Stamp == stamp)
                return new SlotResult(stamp, hit.Album, hit.BaseId, true, null);

            var album = BuildAlbumInfo(dir.FullName, bmsFile!, files);
            album.JacketStamp = StampOf(infos, album.JacketPath);
            // 저장 중이라 못 읽은 곡은 지난번에 읽은 값을 그대로 보여 준다(미디어 파일은 이번 목록 기준).
            if (album.ReadFailed && previous != null && previous.TryGetValue(dir.FullName, out var old))
                KeepPreviousText(album, old.Album);
            return new SlotResult(stamp, album, album.TrackId, false, null, Problem: FindProblem(album, files));
        }
        catch (Exception ex)
        {
            return new SlotResult(stamp, null, null, false, ex.Message);
        }
    }

    /// <summary>
    /// 플레이해 보기 전에는 알 수 없던 흔한 실수를 한 줄로(v2.11.46): 노트가 하나도 안 읽히는 차트, 음원 없음, 지원하지 않는 형식의 음원·영상만 있음.
    /// 문제가 없으면 null. 차트를 못 읽은(잠김 등) 곡은 해석기가 이미 오류를 남기므로 노트 여부를 말하지 않는다.
    /// </summary>
    internal static string? FindProblem(CustomAlbumInfo album, string[] files)
    {
        var problems = new List<string>(2);
        if (!album.HasNotes && !album.ReadFailed)
            problems.Add($"'{Path.GetFileName(album.BmsPath)}'에서 노트를 찾지 못함(지원 채널: sxtg2 11~16·18, 게임 형식 11~15·18·19와 51~59)");
        if (album.BgmPath == null)
            problems.Add("음원 없음(.ogg/.mp3/.wav" + UnsupportedNote(files, OtherAudioExtensions) + ")");
        if (album.BgaPath == null && UnsupportedNote(files, OtherVideoExtensions) is { Length: > 0 } video)
            problems.Add("영상은 .mp4만 지원" + video);
        return problems.Count == 0 ? null : string.Join(", ", problems);
    }

    private static readonly string[] OtherAudioExtensions = { ".flac", ".m4a", ".aac", ".wma", ".opus" };
    private static readonly string[] OtherVideoExtensions = { ".webm", ".avi", ".mkv", ".wmv", ".mpg", ".mpeg", ".mov", ".m4v", ".flv" };

    private static string UnsupportedNote(string[] files, string[] extensions)
        => FindFirstByExtension(files, extensions) is { } other ? $", '{Path.GetFileName(other)}'은 쓸 수 없음" : "";

    private static void KeepPreviousText(CustomAlbumInfo album, CustomAlbumInfo old)
    {
        album.Title = old.Title;
        album.Artist = old.Artist;
        album.Bpm = old.Bpm;
        album.Duration = old.Duration;
        album.Difficulties = new List<int>(old.Difficulties);
    }

    private const string LogPrefix = "[CustomTrackManager]";

    /// <summary>
    /// 커스텀 곡 ID 접두어. 곡 분류(<c>GotoPlayScene</c>)·곡 선택 위치 복원·음원 이름 해석이 모두 이 값 하나를 본다
    /// (v2.10.5 전에는 세 곳에 문자열이 따로 있었다). 게임 저장 기록(즐겨찾기 등)의 키 일부라 바꾸지 않는다.
    /// </summary>
    public const string TrackIdPrefix = "CUSTOM_";

    /// <summary>곡 ID가 커스텀 곡 ID 형식인가(<see cref="TrackIdPrefix"/>로 시작, 대소문자 무시). null·빈 문자열은 false.</summary>
    public static bool IsCustomTrackId(string? trackId)
        => !string.IsNullOrEmpty(trackId) && trackId.StartsWith(TrackIdPrefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// <see cref="IsCustomTrackId(string?)"/>의 스팬판(v2.11.37). 음원 이름에서 <c>preview_</c>를 떼기 전에 부분 문자열을 만들지 않고
    /// 판정한다(<see cref="AudioMath.TryParseAudioName"/>: 공식 곡 재생·프리뷰마다 할당이 생기던 것).
    /// </summary>
    public static bool IsCustomTrackId(ReadOnlySpan<char> trackId)
        => trackId.StartsWith(TrackIdPrefix.AsSpan(), StringComparison.OrdinalIgnoreCase);

    /// <summary>폴더 이름으로 만든 곡 ID(<c>CUSTOM_</c> + 대문자, 공백은 <c>_</c>). 게임 저장 기록(즐겨찾기 등)의 키라 바꾸지 않는다.</summary>
    public static string TrackIdFor(string? folderName) => TrackIdPrefix + (folderName ?? "").ToUpperInvariant().Replace(" ", "_");

    public static CustomAlbumInfo BuildAlbumInfo(string folder, string bmsFile, string[] files)
    {
        string trimmedFolder = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string albumName = Path.GetFileName(trimmedFolder);
        var album = new CustomAlbumInfo
        {
            TrackId = TrackIdFor(albumName),
            AlbumFolder = folder,
            BmsPath = bmsFile,
            Title = TrackInfoParser.NormalizeMetadataText(TextNormalizer.Compose(albumName)), // 맥에서 압축한 폴더는 한글 이름이 자모로 풀려 있다
            Artist = "Custom Artist"
        };

        // 1. Parse trackinfo.txt / info.txt
        var info = TrackInfoParser.ParseTrackInfo(folder, Path.GetFileNameWithoutExtension(bmsFile), files);
        if (!string.IsNullOrEmpty(info.Title))
            album.Title = info.Title;
        if (!string.IsNullOrEmpty(info.Artist))
            album.Artist = info.Artist;
        if (info.Difficulties != null && info.Difficulties.Count > 0)
            album.Difficulties = new List<int>(info.Difficulties);

        // 2. Parse BMS headers for BPM & Duration (and fallback Title/Artist)
        var bmsResult = BmsParser.ParseBmsFile(bmsFile, out bool chartReadFailed);
        album.ReadFailed = info.ReadFailed || chartReadFailed;
        if (bmsResult != null)
        {
            album.HasNotes = bmsResult.HasNotes;
            if (bmsResult.BaseBpm > 0)
                album.Bpm = bmsResult.BaseBpm;
            if (bmsResult.MaxTime > 0)
                album.Duration = bmsResult.MaxTime + 3.0f; // buffer 3s
            // info.txt wins even when its title equals the folder name; sxtg2 charts usually carry "#TITLE test".
            if (string.IsNullOrEmpty(info.Title) && !string.IsNullOrEmpty(bmsResult.Title))
                album.Title = bmsResult.Title;
            if (string.IsNullOrEmpty(info.Artist) && !string.IsNullOrEmpty(bmsResult.Artist))
                album.Artist = bmsResult.Artist;
        }

        // 3. Resolve Media files from preloaded folder file list (demo.*는 프리뷰 전용이므로 본곡 폴백에서 제외)
        string? demoPreview = FindNamedFile(files, "demo", AudioExtensions);
        album.BgmPath = FindNamedFile(files, "music", AudioExtensions)
            ?? FindFirstByExtension(files, AudioExtensions, excludedNameWithoutExt: "demo");
        album.PreviewPath = demoPreview ?? album.BgmPath;
        album.BgaPath = FindNamedFile(files, "bg", VideoExtensions)
            ?? FindNamedFile(files, "video", VideoExtensions)
            ?? FindFirstByExtension(files, VideoExtensions);
        album.JacketPath = FindNamedFile(files, "thumbnail", ImageExtensions)
            ?? FindNamedFile(files, "thumb", ImageExtensions)
            ?? FindNamedFile(files, "jacket", ImageExtensions)
            ?? FindFirstByExtension(files, ImageExtensions);

        return album;
    }

    private static string StampOf(FileInfo[] infos, string? path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        foreach (var f in infos)
            if (string.Equals(f.FullName, path, StringComparison.OrdinalIgnoreCase))
                return string.Create(CultureInfo.InvariantCulture, $"{f.Length}:{f.LastWriteTimeUtc.Ticks}");
        return "";
    }

    private static FileInfo[] GetSortedFiles(DirectoryInfo dir)
    {
        try
        {
            // 열거 결과의 FileInfo가 크기·수정 시각을 이미 들고 있어 폴더·자켓 지문에 파일별 stat이 따로 들지 않는다.
            FileInfo[] files = dir.GetFiles("*", SearchOption.TopDirectoryOnly);
            // Directory order is only alphabetical on NTFS (exFAT/FAT32 return creation order): sort once here.
            Array.Sort(files, (a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.FullName, b.FullName));
            return files;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ModLog.Warning($"{LogPrefix} 폴더 읽기 실패 '{dir.Name}': {ex.Message}");
            return Array.Empty<FileInfo>();
        }
    }

    /// <summary>
    /// macOS가 exFAT USB·네트워크 폴더에 복사할 때 파일마다 만드는 부속 파일(<c>._이름</c>). 확장자는 원본과 같고 이름 순으로는 맨 앞이라,
    /// <c>._chart.bms</c>가 진짜 차트 대신 골라졌다(내용은 텍스트가 아니라 노트 0개·BPM 150인 곡이 됨, v2.11.43).
    /// </summary>
    public static bool IsAppleDouble(string? fileName)
        => fileName != null && fileName.StartsWith("._", StringComparison.Ordinal);

    /// <summary>폴더에 차트 파일(<see cref="BmsExtensions"/>)이 있는가. 스캔이 고르는 규칙과 같다(<c>._</c> 부속 파일 제외).</summary>
    public static bool HasChart(IEnumerable<FileInfo>? files)
    {
        if (files == null) return false;
        foreach (var f in files)
        {
            if (f == null || IsAppleDouble(f.Name)) continue;
            foreach (var ext in BmsExtensions)
                if (f.Extension.Equals(ext, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    public static string? FindNamedFile(string[] files, string baseName, string[] extensions)
    {
        if (files == null || files.Length == 0 || string.IsNullOrEmpty(baseName) || extensions == null || extensions.Length == 0)
            return null;
        ReadOnlySpan<char> baseSpan = baseName.AsSpan();
        foreach (var ext in extensions)
        {
            if (string.IsNullOrEmpty(ext)) continue;
            ReadOnlySpan<char> extSpan = ext.AsSpan();
            int expectedLen = baseSpan.Length + extSpan.Length;
            foreach (var file in files)
            {
                if (file == null) continue;
                ReadOnlySpan<char> name = Path.GetFileName(file.AsSpan());
                if (name.Length == expectedLen
                    && name.Slice(0, baseSpan.Length).Equals(baseSpan, StringComparison.OrdinalIgnoreCase)
                    && name.Slice(baseSpan.Length).Equals(extSpan, StringComparison.OrdinalIgnoreCase))
                    return file;
            }
        }
        return null;
    }

    public static string? FindFirstByExtension(string[] files, string[] extensions, string? excludedNameWithoutExt = null)
    {
        if (files == null || files.Length == 0 || extensions == null || extensions.Length == 0)
            return null;
        ReadOnlySpan<char> excludedSpan = excludedNameWithoutExt.AsSpan();
        foreach (var ext in extensions)
        {
            if (string.IsNullOrEmpty(ext)) continue;
            ReadOnlySpan<char> extSpan = ext.AsSpan();
            foreach (var file in files)
            {
                if (file == null) continue;
                ReadOnlySpan<char> fileSpan = file.AsSpan();
                // Exact extension match only (Windows "*.bms" wildcards also match ".bmson").
                if (!Path.GetExtension(fileSpan).Equals(extSpan, StringComparison.OrdinalIgnoreCase)) continue;
                if (excludedNameWithoutExt != null &&
                    Path.GetFileNameWithoutExtension(fileSpan).Equals(excludedSpan, StringComparison.OrdinalIgnoreCase))
                    continue;
                return file;
            }
        }
        return null;
    }
}
