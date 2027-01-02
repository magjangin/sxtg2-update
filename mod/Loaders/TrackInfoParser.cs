using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace SixtarGateMod.Loaders;

/// <summary>
/// Album metadata from a "key: value" text file: {chart name}.txt, else trackinfo.txt / info.txt, else the first .txt.
/// Separator: half-width ':' or full-width '：' (whichever comes first). The first value read for each field wins.
/// Keys (lower-cased, substring match unless noted):
///   title    곡 제목/title/曲名/歌名/标题/標題/タイトル, exact 제목/曲目
///   artist   아티스트/artist/composer/艺术家/藝術家/曲师/曲師/작곡/作曲/作者/アーティスト
///   level    난이도/difficulty/level/难度/難度/等级/等級/難易度/レベル ("1, 4, 7, 10"; ，、/; and full-width digits accepted;
///            a slot without a readable number stays as 0 = use the template track's level)
/// Keys for other things (subtitle 副标题/부제, charter 谱面作者/채보/chart, lyricist 作词/작사/lyric, original work 원곡/original,
/// album 앨범) are ignored.
/// Files that are not UTF-8 are decoded with <see cref="TextDecoder.InfoFallback"/>.
/// </summary>
public static class TrackInfoParser
{
    // Apostrophe-like characters a title may carry: ' ’ ‘ ` ＇ ′
    private const string Q = "['’‘`＇′]";
    private static readonly char[] ApostrophesAndSpaces = { '\'', '’', '‘', '`', '＇', '′', '　' };
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
    private static readonly Regex RegexOClock = new($@"\b([Oo])\s*{Q}\s*(clock)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
    // French/Italian elision with a space before the quote ("D ' Arc", "L ' amour"). Preceded by no letter/quote so
    // English contractions ("Don't 'Give Up'") don't match, and lookahead blocks opening a multi-word quoted phrase ("M 'Hello World'").
    private static readonly Regex RegexPrefix = new($@"(?<![A-Za-z'’‘`＇′])([CcDdJjLlMmNnTtSs])\s+{Q}\s*([A-Za-z]{{2,}})\b(?!(?:\s+[A-Za-z0-9']+)*\s*{Q}(?![A-Za-z]))", RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex RegexRockNRoll = new($@"\b([A-Za-z]+)\s*{Q}\s*n\s*{Q}\s*([A-Za-z]+)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
    // Contraction tail not followed by another quote, ':' or '-', so quoted phrases ("Mister 'T'", "'Re:Zero'", "'S-Class'", "'T-Shirt'") stay.
    private static readonly Regex RegexContractions = new($@"\b([A-Za-z]+)\s*{Q}\s*(re|ve|ll|t|s|d|m)\b(?![:\-]|\s*{Q})", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex RegexMultipleSpaces = new(@"[ \t]+", RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    // Subtitle keys are never title, artist or level; chart author keys are never title or artist
    // ("谱面难度", "채보 난이도"처럼 난이도를 함께 적은 키는 난이도로 먼저 받는다).
    private static readonly string[] SubtitleKeyParts = { "sub", "副", "부제" };
    private static readonly string[] ChartAuthorKeyParts = { "谱", "譜", "chart", "채보" };
    // Lyricist / arranger / visual credit keys are skipped unless the key also names the composer ("作词/作曲", "작사·작곡").
    private static readonly string[] OtherCreditParts = { "作词", "作詞", "작사", "lyric", "編曲", "编曲", "편곡", "arrange", "bga", "illust", "イラスト", "jacket", "일러스트", "자켓", "재킷" };
    // 원곡·앨범의 제목과 아티스트는 이 곡의 것이 아니다. 먼저 나온 값을 쓰므로, 위에 적으면 진짜 값이 버려졌다.
    private static readonly string[] OtherWorkParts = { "original", "원곡", "原曲", "album", "앨범", "url" };
    private static readonly string[] ComposerParts = { "作曲", "composer", "작곡" };
    private static readonly string[] TitleKeys = { "곡 제목", "곡제목", "title", "曲名", "歌名", "标题", "標題", "タイトル" };
    private static readonly string[] TitleExactKeys = { "제목", "曲目" };
    private static readonly string[] ArtistKeys = { "아티스트", "artist", "composer", "작곡", "艺术家", "藝術家", "曲师", "曲師", "作曲", "作者", "アーティスト" };
    private static readonly string[] LevelKeys = { "난이도", "difficulty", "level", "难度", "難度", "等级", "等級", "難易度", "レベル" };
    private static readonly char[] KeyValueSeparators = { ':', '：', '=', '＝' };
    private static readonly char[] LevelPositionSeparators = { ',', '，', '、', '/', '／', ';', '；' };
    private static readonly char[] LevelSpaces = { ' ', '\t', '　' };

    /// <summary>
    /// Normalizes metadata text from external BMS charts or user info.txt:
    /// - Replaces full-width CJK ideographic space (U+3000) with ASCII space.
    /// - Removes stray spaces inside English contractions: "you'  re" -> "you're", "don ' t" -> "don't",
    ///   "rock '  n '  roll" -> "rock 'n' roll", "3 o ' clock" -> "3 o'clock", "D ' Arc" -> "D'Arc".
    ///   A matched quote becomes '. Quoted letters ("Mister 'T'") and "Guns N' Roses" are left alone.
    /// - Collapses runs of spaces and trims. Hangul, kana and Han characters are not changed.
    /// </summary>
    public static string NormalizeMetadataText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        // Fast-path: 아포스트로피류, 전각 공백, 탭, 연속 공백이 없으면 5개 정규식 검사를 건너뛰어 대량 스캔 시 GC/CPU 낭비를 없앰
        if (text.IndexOfAny(ApostrophesAndSpaces) < 0 && text.IndexOf('\t') < 0 && !text.Contains("  ", StringComparison.Ordinal))
            return text.Trim();

        string s = text.Replace('　', ' ');
        try
        {
            s = RegexOClock.Replace(s, "$1'$2");
            s = RegexPrefix.Replace(s, "$1'$2");
            s = RegexRockNRoll.Replace(s, "$1 'n' $2");
            s = RegexContractions.Replace(s, "$1'$2");
            s = RegexMultipleSpaces.Replace(s, " ");
        }
        catch (RegexMatchTimeoutException)
        {
            // 비정상 입력으로 역추적이 길어지면 정규화를 중단하고 원문(전각 공백 치환·트림만 적용)을 반환
        }
        return s.Trim();
    }

    public class TrackInfo
    {
        public string Title { get; set; } = "";
        public string Artist { get; set; } = "";
        public List<int> Difficulties { get; set; } = new();
        /// <summary>파일이 있는데 잠겨 있는 등으로 못 읽음(나중에 다시 읽으면 될 수 있음, v2.11.42).</summary>
        public bool ReadFailed { get; set; }
    }

    public static TrackInfo ParseTrackInfo(string albumFolder, string chartName)
        => ParseTrackInfo(albumFolder, chartName, null);

    public static TrackInfo ParseTrackInfo(string albumFolder, string chartName, string[]? preloadedFiles)
    {
        try
        {
            string? file = FindTrackInfoFile(albumFolder, chartName, preloadedFiles);
            if (file == null) return new TrackInfo();
            return ParseLines(EnumerateLines(TextDecoder.ReadAllText(file, TextDecoder.InfoFallback)));
        }
        catch (Exception ex)
        {
            Managers.ModLog.Error($"[TrackInfoParser] '{albumFolder}'의 곡 정보 해석 오류: {ex.Message}");
            return new TrackInfo { ReadFailed = Managers.AtomicFile.IsTransient(ex) };
        }
    }

    /// <summary>"키: 값" 한 줄을 나눈다. 주석·빈 줄·값이 없는 줄이면 false. 키는 소문자다.</summary>
    private static bool TrySplitLine(string? raw, out string key, out string value)
    {
        key = value = "";
        if (raw == null) return false;
        string line = raw.Trim();
        // 문화권 비교(string.StartsWith(string))는 ICU에서 보이지 않는 문자를 건너뛰므로 서수 비교로 판별한다.
        if (line.Length == 0 || line[0] == '#' || line.StartsWith("//", StringComparison.Ordinal)) return false;
        int separator = SeparatorIndex(line);
        if (separator <= 0) return false;
        key = line.Substring(0, separator).Trim().ToLowerInvariant();
        value = line.Substring(separator + 1).Trim();
        return value.Length > 0;
    }

    /// <summary>채보 제작자·작사·원작처럼 제목·아티스트로 읽으면 안 되는 줄인가("작곡"이 들어 있으면 아티스트로 본다).</summary>
    private static bool IsOtherCredit(string key) =>
        ContainsAnyOrdinal(key, ChartAuthorKeyParts)
        || (ContainsAnyOrdinal(key, OtherCreditParts) && !ContainsAnyOrdinal(key, ComposerParts))
        || ContainsAnyOrdinal(key, OtherWorkParts);

    public static TrackInfo ParseLines(IEnumerable<string> lines)
    {
        var info = new TrackInfo();
        if (lines == null) return info;
        foreach (var raw in lines)
        {
            if (!TrySplitLine(raw, out string key, out string value)) continue;
            if (ContainsAnyOrdinal(key, SubtitleKeyParts)) continue;
            // "谱面难度", "채보 난이도", "Chart Level" 등 난이도 키는 차트 접두사 거부 전에 먼저 허용한다.
            if (Matches(key, LevelKeys, Array.Empty<string>()))
            {
                if (info.Difficulties.Count == 0) info.Difficulties = ParseLevels(value);
                continue;
            }
            if (IsOtherCredit(key)) continue;

            if (Matches(key, TitleKeys, TitleExactKeys))
            {
                if (info.Title.Length == 0) info.Title = NormalizeMetadataText(value);
            }
            else if (Matches(key, ArtistKeys, Array.Empty<string>()))
            {
                if (info.Artist.Length == 0) info.Artist = NormalizeMetadataText(value);
            }
        }
        return info;
    }

    /// <summary>
    /// 한글·한자·가나로 적은, 이 해석기가 아는 키가 몇 줄인지. info.txt의 인코딩을 고를 때 쓴다(<see cref="TextDecoder.InfoFallback"/>):
    /// 잘못된 코드 페이지로 풀면 키가 깨져 0이 된다. 영문 키는 어느 코드 페이지로 풀어도 같아 세지 않는다.
    /// </summary>
    internal static int CountKnownNativeKeys(string text)
    {
        int count = 0;
        foreach (string raw in EnumerateLines(text))
        {
            string line = raw.Trim();
            int colon = SeparatorIndex(line);
            if (colon <= 0) continue;
            ReadOnlySpan<char> keySpan = line.AsSpan(0, colon).Trim();
            bool native = false;
            foreach (char c in keySpan)
            {
                if (c >= 0x80) { native = true; break; }
            }
            if (!native) continue;
            string key = keySpan.ToString();
            if (Matches(key, LevelKeys, Array.Empty<string>()) || Matches(key, TitleKeys, TitleExactKeys) || Matches(key, ArtistKeys, Array.Empty<string>()))
                count++;
        }
        return count;
    }

    /// <summary>키와 값을 나누는 첫 기호. 다른 커스텀 모드의 info.txt처럼 <c>제목 = 값</c>도 받는다.</summary>
    private static int SeparatorIndex(string line) => line.IndexOfAny(KeyValueSeparators);

    private static bool ContainsAnyOrdinal(string key, string[] parts)
    {
        foreach (string part in parts)
            if (key.Contains(part, StringComparison.Ordinal)) return true;
        return false;
    }

    private static bool Matches(string key, string[] parts, string[] exact)
    {
        foreach (string ex in exact)
            if (string.Equals(key, ex, StringComparison.Ordinal)) return true;
        return ContainsAnyOrdinal(key, parts);
    }

    private static IEnumerable<string> EnumerateLines(string text)
    {
        if (string.IsNullOrEmpty(text)) yield break;
        int pos = 0;
        while (pos <= text.Length)
        {
            int nl = text.IndexOf('\n', pos);
            if (nl < 0)
            {
                yield return text.Substring(pos);
                yield break;
            }
            yield return text.Substring(pos, nl - pos);
            pos = nl + 1;
        }
    }

    /// <summary>
    /// 난이도 값을 자리 순서(COMET, NOVA, SUPERNOVA, QUASAR)대로 읽는다. 읽을 수 없는 자리는 0(= 틀 곡 값 사용)으로 남겨
    /// 뒤 난이도가 앞으로 밀리지 않게 한다(v2.11.41). 전에는 정수가 아닌 조각을 버려 "3, 6, 9+, 12"가 3/6/12가 됐다.
    /// 숫자 앞뒤에 붙은 글자("Lv.9", "9+", "Comet 3 / Nova 6")는 무시한다. 쓸 수 있는 값이 하나도 없으면 빈 목록.
    /// </summary>
    internal static List<int> ParseLevels(string value)
    {
        var result = new List<int>();
        if (string.IsNullOrWhiteSpace(value)) return result;
        if (value.IndexOfAny(LevelPositionSeparators) >= 0)
        {
            foreach (string part in value.Split(LevelPositionSeparators))
            {
                if (string.IsNullOrWhiteSpace(part)) continue; // 겹친 구분자·줄 끝 쉼표
                int before = result.Count;
                foreach (string token in part.Split(LevelSpaces, StringSplitOptions.RemoveEmptyEntries))
                    if (TryReadLevel(token, out int d)) result.Add(d);
                if (result.Count == before) result.Add(0); // "-", "없음", "?"
            }
        }
        else
        {
            string[] tokens = value.Split(LevelSpaces, StringSplitOptions.RemoveEmptyEntries);
            bool hasWord = false; // "Comet 3 Nova 6"처럼 이름을 적은 줄의 기호는 자리표시가 아니다
            foreach (string token in tokens)
                hasWord |= !TryReadLevel(token, out _) && ContainsLetter(token);
            foreach (string token in tokens)
            {
                if (TryReadLevel(token, out int d)) result.Add(d);
                else if (!hasWord) result.Add(0);
            }
        }
        if (!result.Exists(static d => d > 0)) result.Clear();
        return result;
    }

    /// <summary>조각 안의 첫 숫자(전각 포함). 음수·범위 밖은 0. 숫자가 없으면 false.</summary>
    private static bool TryReadLevel(string token, out int level)
    {
        level = 0;
        int i = 0;
        while (i < token.Length && DigitOf(token[i]) < 0) i++;
        if (i == token.Length) return false;
        if (i == 1 && (token[0] == '-' || token[0] == '－' || token[0] == '−')) return true;
        long value = 0;
        for (; i < token.Length && DigitOf(token[i]) is >= 0 and var digit; i++)
        {
            value = value * 10 + digit;
            if (value > int.MaxValue) return true;
        }
        level = (int)value;
        return true;
    }

    private static int DigitOf(char c)
        => c >= '0' && c <= '9' ? c - '0' : c >= '０' && c <= '９' ? c - '０' : -1;

    private static bool ContainsLetter(string token)
    {
        foreach (char c in token)
            if (char.IsLetter(c)) return true;
        return false;
    }

    private static string? FindTrackInfoFile(string albumFolder, string chartName, string[]? preloadedFiles)
    {
        string[] source = preloadedFiles ?? Directory.GetFiles(albumFolder, "*", SearchOption.TopDirectoryOnly);
        if (preloadedFiles == null)
            Array.Sort(source, StringComparer.OrdinalIgnoreCase);
        string? chartTxt = null, trackInfoTxt = null, infoTxt = null, firstTxt = null;
        string? chartTarget = !string.IsNullOrEmpty(chartName) ? chartName + ".txt" : null;

        foreach (string f in source)
        {
            if (string.IsNullOrEmpty(f)) continue;
            ReadOnlySpan<char> fSpan = f.AsSpan();
            if (!Path.GetExtension(fSpan).Equals(".txt", StringComparison.OrdinalIgnoreCase)) continue;
            ReadOnlySpan<char> name = Path.GetFileName(fSpan);
            // macOS AppleDouble 부속 파일(._*.txt)은 직접 ParseTrackInfo(folder, chart) 호출에서도 제외한다.
            if (name.StartsWith("._", StringComparison.Ordinal)) continue;
            firstTxt ??= f;
            if (chartTarget != null && chartTxt == null && name.Equals(chartTarget.AsSpan(), StringComparison.OrdinalIgnoreCase))
                chartTxt = f;
            else if (trackInfoTxt == null && name.Equals("trackinfo.txt", StringComparison.OrdinalIgnoreCase))
                trackInfoTxt = f;
            else if (infoTxt == null && name.Equals("info.txt", StringComparison.OrdinalIgnoreCase))
                infoTxt = f;
        }
        return chartTxt ?? trackInfoTxt ?? infoTxt ?? firstTxt;
    }
}
