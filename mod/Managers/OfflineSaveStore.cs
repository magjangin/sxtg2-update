using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace SixtarGateMod.Managers;

/// <summary>
/// Steam 미실행 시 Steam Cloud(<c>SteamRemoteStorage</c>) 파일을 로컬 폴더로 돌리는 순수 저장소 (게임 DLL 비의존, v2.6.2).
/// <para>
/// 위치는 <c>{게임}\UserData\SixtarGateMod.OfflineSave\</c>(문서에 적힌 위치). v2.6.0은 실수로 <c>{게임}\OfflineSave\</c>에
/// 썼으므로 그 폴더는 읽기·존재 확인·삭제에서만 보조로 본다(쓰기는 새 위치에만, 비파괴).
/// </para>
/// <para>
/// 게임이 쓰는 이름(<c>PlayRecordModule</c>·<c>OptionFileSystem</c>·<c>FlagFileSystem</c>·<c>TableFileSystem</c>·
/// <c>SteamTravelRankingStorage</c>)은 폴더 구분이 없는 평범한 파일 이름이지만, 업데이트로 경로가 섞여도 저장 폴더 밖으로
/// 나가지 않도록 하위 경로는 <c>_</c>로 펼치고 <c>.</c>/<c>..</c> 구간은 거부한다.
/// </para>
/// </summary>
internal static class OfflineSaveStore
{
    public const string FolderName = "SixtarGateMod.OfflineSave";
    public const string LegacyFolderName = "OfflineSave";

    /// <summary>펼친 파일 이름 최대 길이. 넘으면 앞부분 + 원래 이름의 FNV-1a 해시로 줄인다(충돌 없이 MAX_PATH 안쪽).</summary>
    public const int MaxNameLength = 180;

    // Windows 예약 장치 이름(Microsoft "Naming Files, Paths, and Namespaces"): COM0/LPT0와 위 첨자 숫자(¹²³)도 장치다(v2.10.2 보강).
    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM¹", "COM²", "COM³",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT¹", "LPT²", "LPT³",
    };

    private static readonly char[] InvalidNameChars = BuildInvalidNameChars();
    private static readonly char[] LangSeparators = { '-', '_' };

    // Path.GetInvalidFileNameChars()는 실행 OS 기준이라(리눅스 CI는 '/'와 NUL뿐) Windows 규칙을 직접 쓴다.
    private static char[] BuildInvalidNameChars()
    {
        var list = new List<char> { '"', '<', '>', '|', ':', '*', '?', '\\', '/' };
        for (int c = 0; c < 32; c++) list.Add((char)c);
        return list.ToArray();
    }

    /// <summary>
    /// Steam Cloud 파일 이름 → 저장 폴더 안의 평탄한 파일 이름. 쓸 수 없는 이름이면 null.
    /// </summary>
    public static string? SanitizeName(string? filename)
    {
        if (string.IsNullOrWhiteSpace(filename)) return null;
        string[] segments = filename.Trim().Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0) return null;
        foreach (string seg in segments)
        {
            string s = seg.Trim();
            if (s.Length == 0 || s == "." || s == "..") return null;
        }

        string flat = Loaders.TextNormalizer.Compose(string.Join("_", segments));
        if (flat.IndexOfAny(InvalidNameChars) >= 0)
        {
            var chars = flat.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (Array.IndexOf(InvalidNameChars, chars[i]) >= 0) chars[i] = '_';
            flat = new string(chars);
        }

        // Windows는 끝의 점·공백을 지워 "a."와 "a"가 같은 파일이 된다: 별칭이 생기지 않게 바꾼다.
        int end = flat.Length;
        while (end > 0 && (flat[end - 1] == '.' || flat[end - 1] == ' ')) end--;
        if (end < flat.Length) flat = flat.Substring(0, end) + new string('_', flat.Length - end);
        if (flat.Trim('_').Length == 0) return null;

        // CON, NUL.txt 같은 장치 이름은 파일이 아니라 장치를 연다.
        int dot = flat.IndexOf('.');
        string stem = dot >= 0 ? flat.Substring(0, dot) : flat;
        if (ReservedDeviceNames.Contains(stem.TrimEnd(' '))) flat = "_" + flat;

        if (flat.Length > MaxNameLength)
        {
            int cut = MaxNameLength - 9;
            if (cut > 0 && char.IsHighSurrogate(flat[cut - 1])) cut--;
            flat = flat.Substring(0, cut) + "_" + Fnv1a(filename).ToString("x8", CultureInfo.InvariantCulture);
        }
        return flat;
    }

    /// <summary>저장 폴더 안 전체 경로. 쓸 수 없는 이름이나 빈 루트면 null.</summary>
    public static string? ResolvePath(string? root, string? filename)
    {
        if (string.IsNullOrWhiteSpace(root)) return null;
        string? name = SanitizeName(filename);
        return name == null ? null : Path.Combine(root, name);
    }

    public static bool Exists(string root, string? legacyRoot, string? filename)
        => FindExisting(root, legacyRoot, filename) != null;

    /// <summary>오프라인 세이브 단일 파일 읽기 상한(64MB). 실제 게임 세이브는 수 KB~수 MB로, 비정상·손상 파일의 대량 할당을 막는다.</summary>
    public const long MaxSaveBytes = 64L * 1024 * 1024;

    /// <summary>파일 내용. 어느 위치에도 없으면 null. 읽기 오류·상한 초과는 호출자에게 그대로 던진다.</summary>
    public static byte[]? Read(string root, string? legacyRoot, string? filename)
    {
        string? path = FindExisting(root, legacyRoot, filename);
        return path == null ? null : Loaders.TextDecoder.ReadAllBytesShared(path, MaxSaveBytes);
    }

    /// <summary>
    /// 새 위치에 원자적으로 쓴다(임시 파일 → 교체). 쓸 수 없는 이름이면 false.
    /// <para>
    /// 새 위치에 같은 내용이 이미 있으면 쓰지 않고 true(v2.8.2). 게임의 <c>FlagModule.Set</c>은 값이 같은지 보지 않고
    /// 플래그마다 <c>FileWrite</c>를 부르므로(빌드 26945073 기계어 확인), Steam이 없으면 곡 확정·가이드 확인 같은 반복 저장마다
    /// 메인 스레드에서 임시 파일 쓰기 + 디스크 플러시 + 교체가 일어났다. 옛 위치에만 같은 내용이 있으면 새 위치로 옮겨 쓴다.
    /// </para>
    /// </summary>
    public static bool Write(string root, string? filename, byte[] data) => Write(root, filename, data, DateTime.Now);

    internal static bool Write(string root, string? filename, byte[] data, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(root) || data == null) return false;
        string? path = ResolvePath(root, filename);
        if (path == null) return false;
        if (HasSameContent(path, data)) return true;
        BackupBeforeOverwrite(root, path, now);
        AtomicFile.WriteAllBytes(path, data, durable: true); // 세이브는 다시 만들 수 없어 디스크까지 플러시
        return true;
    }

    /// <summary>날짜별 백업 폴더를 몇 개까지 남기는지(오래된 것부터 지움).</summary>
    public const int BackupDays = 7;

    /// <summary>
    /// 백업 위치: 저장 폴더 옆 <c>{저장 폴더}.backup\yyyy-MM-dd\</c>. 저장 폴더 안에 두면 게임 파일 이름과 겹칠 수 있어 옆에 둔다.
    /// </summary>
    public static string BackupRoot(string root) => root.TrimEnd('\\', '/') + ".backup";

    /// <summary>
    /// 덮어쓰기 전 하루 한 번 이전 내용을 남긴다(v2.11.59). 원자적 교체는 쓰는 도중 끊겨도 파일이 깨지지 않게 할 뿐,
    /// 게임이 잘못된 값(초기화된 기록 등)을 정상적으로 써 버리면 이전 세이브는 사라졌다. Steam Cloud가 없는 오프라인에서는
    /// 되돌릴 곳이 없다. 파일마다 그날 첫 변경 직전 상태만 남기므로(같은 날 두 번째부터는 건너뜀) 하루에 잘못 덮여도
    /// 그날 아침 상태로 되돌릴 수 있고, 반복 저장 비용은 하루 한 번 작은 파일 복사뿐이다. 백업 실패는 저장을 막지 않는다.
    /// </summary>
    internal static void BackupBeforeOverwrite(string root, string path, DateTime now)
    {
        try
        {
            if (!File.Exists(path)) return;
            string backupRoot = BackupRoot(root);
            string dayDir = Path.Combine(backupRoot, now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            string dest = Path.Combine(dayDir, Path.GetFileName(path));
            if (File.Exists(dest)) return;
            byte[] previous = Loaders.TextDecoder.ReadAllBytesShared(path, MaxSaveBytes);
            if (previous.Length == 0) return;
            Directory.CreateDirectory(dayDir);
            AtomicFile.WriteAllBytes(dest, previous);
            PruneBackups(backupRoot, BackupDays);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // 백업은 최선 노력: 디스크·권한 문제·상한 초과(InvalidDataException은 SystemException 하위)로 실패해도 세이브 쓰기는 그대로 한다.
        }
    }

    /// <summary>이름이 <c>yyyy-MM-dd</c>인 폴더만 최신 <paramref name="keep"/>개를 남기고 지운다(다른 폴더·파일은 건드리지 않음).</summary>
    internal static void PruneBackups(string backupRoot, int keep)
    {
        if (!Directory.Exists(backupRoot)) return;
        var days = new List<string>();
        string[] dirs;
        try { dirs = Directory.GetDirectories(backupRoot); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return; }
        foreach (string dir in dirs)
        {
            string name = Path.GetFileName(dir);
            if (DateTime.TryParseExact(name, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) days.Add(dir);
        }
        if (days.Count <= keep) return;
        days.Sort(StringComparer.Ordinal); // yyyy-MM-dd는 문자열 순서 = 날짜 순서
        for (int i = 0; i < days.Count - Math.Max(keep, 0); i++)
        {
            try { Directory.Delete(days[i], recursive: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    /// <summary>파일이 있고 내용이 <paramref name="data"/>와 바이트 단위로 같은지. 없거나 못 읽으면 false(= 써야 함).</summary>
    internal static bool HasSameContent(string path, byte[] data)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (fs.Length != data.Length) return false;
            if (data.Length == 0) return true;
            int chunk = Math.Min(data.Length, 64 * 1024);
            byte[] buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(chunk);
            try
            {
                int offset = 0;
                while (offset < data.Length)
                {
                    int n = fs.Read(buffer, 0, Math.Min(chunk, data.Length - offset));
                    if (n <= 0) return false;
                    if (!buffer.AsSpan(0, n).SequenceEqual(data.AsSpan(offset, n))) return false;
                    offset += n;
                }
                return true;
            }
            finally
            {
                System.Buffers.ArrayPool<byte>.Shared.Return(buffer);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false; // 없음(FileNotFound·DirectoryNotFound도 IOException)·잠김: 평소처럼 쓴다
        }
    }

    /// <summary>
    /// 두 위치 모두에서 지운다(옛 위치에 남은 파일이 다시 읽히지 않게). 하나라도 지웠으면 true.
    /// <para>
    /// v2.10.6: 일시적 잠금은 <see cref="AtomicFile.DeleteWithRetry"/>로 다시 시도하고, 한 위치가 끝내 실패해도 나머지 위치는
    /// 마저 지운 뒤 첫 예외를 던진다. 전에는 새 위치 삭제가 예외로 끝나면 옛 위치(<c>{게임}\OfflineSave\</c>)를 건드리지 않아,
    /// 새 위치 파일이 나중에 지워져도 옛 위치의 지난 세이브가 보조 읽기로 되살아날 수 있었다.
    /// </para>
    /// </summary>
    public static bool Delete(string root, string? legacyRoot, string? filename) => Delete(root, legacyRoot, filename, DateTime.Now);

    /// <summary>
    /// v2.11.60: 지우기 전에도 덮어쓰기와 같은 규칙으로 그날 백업을 남긴다(새 위치에 없으면 옛 위치 파일). 삭제는 덮어쓰기보다
    /// 더 많이 잃는데, v2.11.59 백업은 쓰기에만 있어 "지우고 새로 쓰기"로 초기화하면 이전 세이브가 남지 않았다.
    /// </summary>
    internal static bool Delete(string root, string? legacyRoot, string? filename, DateTime now)
    {
        string? name = SanitizeName(filename);
        if (name == null) return false;
        if (!string.IsNullOrWhiteSpace(root) && FindExistingByName(root, legacyRoot, name) is { } existing)
            BackupBeforeOverwrite(root, existing, now);
        bool deleted = false;
        Exception? first = null;
        deleted |= DeleteFromDir(root, name, ref first);
        deleted |= DeleteFromDir(legacyRoot, name, ref first);
        if (first != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(first).Throw();
        return deleted;
    }

    private static bool DeleteFromDir(string? dir, string name, ref Exception? first)
    {
        if (string.IsNullOrWhiteSpace(dir)) return false;
        try
        {
            return AtomicFile.DeleteWithRetry(Path.Combine(dir, name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            first ??= ex;
            return false;
        }
    }

    private static string? FindExisting(string? root, string? legacyRoot, string? filename)
    {
        string? name = SanitizeName(filename);
        return name == null ? null : FindExistingByName(root, legacyRoot, name);
    }

    private static string? FindExistingByName(string? root, string? legacyRoot, string name)
    {
        if (!string.IsNullOrWhiteSpace(root))
        {
            string primary = Path.Combine(root, name);
            if (File.Exists(primary)) return primary;
        }
        if (!string.IsNullOrWhiteSpace(legacyRoot))
        {
            string legacy = Path.Combine(legacyRoot, name);
            if (File.Exists(legacy)) return legacy;
        }
        return null;
    }

    /// <summary>
    /// Steam 미실행 시 <c>SteamUtils.SteamUILanguage</c> 대신 돌려줄 Steam API 언어 이름. 게임의
    /// <c>DefaultBootLoader.GetSystemLanguage</c>/<c>SetFirstUserOption</c>·<c>ManagerBoot.Start</c>는 이 값을
    /// <c>"koreana"</c>·<c>"japanese"</c>와만 비교하고 나머지는 영어로 처리한다(빌드 26945073 기계어 확인). 그래서 OS UI 언어가
    /// 한국어면 <c>"koreana"</c>, 일본어면 <c>"japanese"</c>, 그 밖은 <c>"english"</c>.
    /// <para>
    /// <paramref name="uiLangId"/>는 Windows <c>GetUserDefaultUILanguage</c>(LANGID, 0 = 모름)이고 문화권 이름보다 먼저 본다.
    /// MelonLoader의 .NET 런타임은 <c>System.Globalization.Invariant=true</c>(<c>MelonLoader.runtimeconfig.json</c>)라
    /// <c>CultureInfo.CurrentUICulture</c>가 늘 고정 문화권(이름 "")이어서, 문화권만 보던 v2.6.2~v2.7.6은 실제로 늘
    /// <c>"english"</c>였다(v2.7.7).
    /// </para>
    /// </summary>
    public static string SteamLanguageFor(string? cultureName, int uiLangId = 0)
    {
        switch (uiLangId & 0x3FF) // PRIMARYLANGID
        {
            case 0x12: return "koreana";  // LANG_KOREAN
            case 0x11: return "japanese"; // LANG_JAPANESE
            case 0: break;                // 모름: 문화권 이름으로
            default: return "english";
        }
        if (string.IsNullOrEmpty(cultureName)) return "english";
        ReadOnlySpan<char> lang = cultureName.AsSpan();
        int dash = lang.IndexOfAny(LangSeparators);
        if (dash >= 0) lang = lang.Slice(0, dash);
        if (lang.Equals("ko".AsSpan(), StringComparison.OrdinalIgnoreCase)) return "koreana";
        if (lang.Equals("ja".AsSpan(), StringComparison.OrdinalIgnoreCase)) return "japanese";
        return "english";
    }

    private static uint Fnv1a(string s)
    {
        uint h = 2166136261;
        foreach (char c in s)
        {
            h ^= c;
            h *= 16777619;
        }
        return h;
    }
}
