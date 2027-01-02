using System;
using System.Collections.Generic;
using System.Globalization;
using SixtarGateMod.Loaders;

namespace SixtarGateMod.Managers;

/// <summary>
/// <see cref="ModConfig"/>의 순수 파싱·색 변환·마이그레이션·초기화 로직(Unity/MelonLoader 의존 없음 → xUnit 단위 테스트 대상).
/// </summary>
public static class ModConfigParser
{
    // info.txt와 같은 구분자. "AutoPlay: 1"은 전에 조용히 무시됐다.
    private static readonly char[] KeyValueSeparators = { '=', ':', '＝', '：' };

    /// <summary>커스텀 모드들이 같은 뜻으로 읽는 낱말. 한 모드의 config.txt에서 되던 낱말이 다른 모드에서 "알 수 없는 값"이 되지 않게 목록을 맞춘다.</summary>
    private static readonly HashSet<string> TrueWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "1", "true", "t", "on", "yes", "y", "enable", "enabled", "켜기", "켜짐", "켬", "사용", "활성", "활성화", "참", "트루", "예", "是", "开", "开启", "启用", "对", "オン", "有効"
    };

    private static readonly HashSet<string> FalseWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "0", "false", "f", "off", "no", "n", "disable", "disabled", "끄기", "꺼짐", "끔", "미사용", "사용안함", "사용 안함", "사용 안 함", "비활성", "비활성화", "거짓", "폴스", "아니오", "아니요", "否", "关", "关闭", "禁用", "错", "オフ", "無効"
    };

    public static Dictionary<string, string> ParseLines(IEnumerable<string> lines)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (lines == null) return map;
        foreach (var raw in lines)
        {
            if (raw == null) continue;
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal) || line.StartsWith("//", StringComparison.Ordinal))
                continue;
            int eq = line.IndexOfAny(KeyValueSeparators);
            if (eq <= 0) continue;
            map[line.Substring(0, eq).Trim()] = StripInlineComment(line.Substring(eq + 1).Trim());
        }
        return map;
    }

    /// <summary>
    /// 값 뒤에 붙인 주석을 뗀다: 공백 뒤의 <c>#</c> 또는 <c>//</c>부터 끝까지(v2.6.6). 전에는 <c>Hidden=30 # 히든</c>의 값이
    /// <c>30 # 히든</c>이라 읽기에 실패해 기본값(0)으로 돌아갔다. 값 맨 앞의 <c>#</c>(색 <c>#26BFD9D9</c>)는 주석이 아니다.
    /// </summary>
    public static string StripInlineComment(string value)
    {
        if (string.IsNullOrEmpty(value)) return value;
        int cut = InlineCommentStart(value);
        return cut < 0 ? value : value.Substring(0, cut).TrimEnd();
    }

    /// <summary>값 안의 줄 끝 주석 시작 위치(공백 바로 뒤의 <c>#</c>·<c>//</c>), 없으면 -1. null·빈 문자열도 -1(v2.11.38).</summary>
    public static int InlineCommentStart(string? value)
    {
        if (string.IsNullOrEmpty(value)) return -1;
        for (int i = 1; i < value.Length; i++)
        {
            if (!char.IsWhiteSpace(value[i - 1])) continue;
            if (value[i] == '#') return i - 1;
            if (value[i] == '/' && i + 1 < value.Length && value[i + 1] == '/') return i - 1;
        }
        return -1;
    }

    public static bool TryParseBool(IReadOnlyDictionary<string, string> m, string key, bool def, out bool value, out string? unrecognizedRaw)
    {
        unrecognizedRaw = null;
        if (m == null || string.IsNullOrEmpty(key) || !m.TryGetValue(key, out var v) || v.Length == 0)
        {
            value = def;
            return true;
        }
        string word = TextNormalizer.ToHalfWidth(v).Trim();
        value = TrueWords.Contains(word);
        if (value || FalseWords.Contains(word)) return true;
        unrecognizedRaw = v;
        value = def;
        return false;
    }

    private delegate bool ValueReader<T>(string text, out T value);

    /// <summary>없거나 빈 값은 기본값(true). 적혀 있는데 읽지 못하면 기본값 + 원문(false).</summary>
    private static bool TryParseValue<T>(IReadOnlyDictionary<string, string> m, string key, T def, ValueReader<T> read, out T value, out string? unrecognizedRaw)
    {
        unrecognizedRaw = null;
        value = def;
        if (m == null || string.IsNullOrEmpty(key) || !m.TryGetValue(key, out var text) || string.IsNullOrWhiteSpace(text))
            return true;
        if (read(text, out T parsed))
        {
            value = parsed;
            return true;
        }
        unrecognizedRaw = text;
        return false;
    }

    public static int ParseInt(IReadOnlyDictionary<string, string> m, string key, int def)
        => TryParseInt(m, key, def, out int val, out _) ? val : def;

    public static bool TryParseInt(IReadOnlyDictionary<string, string> m, string key, int def, out int value, out string? unrecognizedRaw)
        => TryParseValue(m, key, def, static (string v, out int r) => int.TryParse(TextNormalizer.ToHalfWidth(v).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out r), out value, out unrecognizedRaw);

    public static float ParseFloat(IReadOnlyDictionary<string, string> m, string key, float def)
        => TryParseFloat(m, key, def, out float val, out _) ? val : def;

    public static bool TryParseFloat(IReadOnlyDictionary<string, string> m, string key, float def, out float value, out string? unrecognizedRaw)
        => TryParseValue(m, key, def, static (string v, out float r) => float.TryParse(TextNormalizer.ToNumberText(v), NumberStyles.Float, CultureInfo.InvariantCulture, out r) && float.IsFinite(r), out value, out unrecognizedRaw);

    public static double ParseDouble(IReadOnlyDictionary<string, string> m, string key, double def)
        => TryParseDouble(m, key, def, out double val, out _) ? val : def;

    public static bool TryParseDouble(IReadOnlyDictionary<string, string> m, string key, double def, out double value, out string? unrecognizedRaw)
        => TryParseValue(m, key, def, static (string v, out double r) => double.TryParse(TextNormalizer.ToNumberText(v), NumberStyles.Float, CultureInfo.InvariantCulture, out r) && double.IsFinite(r), out value, out unrecognizedRaw);

    public static bool TryParseRgba(string? raw, out (float R, float G, float B, float A) rgba)
    {
        rgba = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        string v = raw.Trim().ToLowerInvariant();
        if (NamedColors.TryGetValue(v, out rgba)) return true;
        return TryParseHexRgba(v.TrimStart('#'), out rgba) || TryParseCommaRgba(v, out rgba);
    }

    private static readonly Dictionary<string, (float R, float G, float B, float A)> NamedColors = BuildNamedColors(
        ("cyan 시안 청록 청록색 민트 민트색", (0.15f, 0.75f, 0.85f, 0.85f)),
        ("magenta pink 마젠타 분홍 분홍색 핫핑크", (1f, 0.25f, 0.5f, 0.9f)),
        ("yellow 노랑 노란색 황색", (1f, 0.85f, 0.2f, 0.9f)),
        ("red 빨강 빨간색 적색", (0.95f, 0.25f, 0.25f, 0.9f)),
        ("blue 파랑 파란색 청색", (0.2f, 0.5f, 0.85f, 0.9f)),
        ("green 초록 초록색 녹색", (0.25f, 0.85f, 0.35f, 0.9f)),
        ("white 흰색 하양 백색", (0.95f, 0.95f, 0.95f, 0.9f)),
        ("black 검정 검은색 흑색", (0.08f, 0.08f, 0.08f, 0.85f)),
        ("orange 주황 주황색", (1f, 0.55f, 0.15f, 0.9f)),
        ("purple violet 보라 보라색 자색", (0.65f, 0.35f, 0.85f, 0.9f)),
        ("sky skyblue 하늘 하늘색", (0.4f, 0.75f, 1f, 0.9f)));

    private static Dictionary<string, (float, float, float, float)> BuildNamedColors(params (string Names, (float, float, float, float) Color)[] rows)
    {
        var table = new Dictionary<string, (float, float, float, float)>(StringComparer.Ordinal);
        foreach (var (names, color) in rows)
            foreach (string name in names.Split(' '))
                table.Add(name, color);
        return table;
    }

    /// <summary>RRGGBB 또는 RRGGBBAA.</summary>
    private static bool TryParseHexRgba(string hex, out (float R, float G, float B, float A) rgba)
    {
        rgba = default;
        if ((hex.Length != 6 && hex.Length != 8) || !uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint packed))
            return false;
        if (hex.Length == 6) packed = (packed << 8) | 0xFF;
        rgba = (((packed >> 24) & 0xFF) / 255f, ((packed >> 16) & 0xFF) / 255f, ((packed >> 8) & 0xFF) / 255f, (packed & 0xFF) / 255f);
        return true;
    }

    /// <summary>"r,g,b" 또는 "r,g,b,a". 하나라도 1을 넘으면 0~255로 적은 것으로 본다.</summary>
    private static bool TryParseCommaRgba(string text, out (float R, float G, float B, float A) rgba)
    {
        rgba = default;
        var parts = text.Split(',');
        if (parts.Length != 3 && parts.Length != 4) return false;

        Span<float> f = stackalloc float[4] { 0, 0, 0, 1 };
        for (int i = 0; i < parts.Length; i++)
            if (!float.TryParse(parts[i].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out f[i]) || !float.IsFinite(f[i]))
                return false;

        if (f[0] > 1f || f[1] > 1f || f[2] > 1f || f[3] > 1f)
        {
            for (int i = 0; i < 3; i++) f[i] /= 255f;
            if (f[3] > 1f) f[3] /= 255f;
        }
        rgba = (Math.Clamp(f[0], 0f, 1f), Math.Clamp(f[1], 0f, 1f), Math.Clamp(f[2], 0f, 1f), Math.Clamp(f[3], 0f, 1f));
        return true;
    }

    internal static string[] SplitLines(string? text)
        => string.IsNullOrEmpty(text)
            ? Array.Empty<string>()
            : Loaders.TextDecoder.NormalizeLoneCarriageReturns(text).Replace("\r\n", "\n").Split('\n');

    /// <summary>템플릿 문자열에서 대소문자 무시 키 집합을 추출한다.</summary>
    public static HashSet<string> ExtractKnownKeys(string? template)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(template)) return keys;
        foreach (var k in ParseLines(SplitLines(template)).Keys)
            keys.Add(k);
        return keys;
    }

    /// <summary>
    /// 템플릿에 없는 키(오타 등)와 가장 가까운 템플릿 키 제안(v2.11.63). 전에는 <c>AutoPaly=1</c>처럼 키를 잘못 쓰면 경고 없이
    /// 무시돼 기본값으로 동작했다. 제안은 대소문자 무시 편집 거리 2 이하(짧은 키는 1)인 키 중 가장 가까운 것, 없으면 null.
    /// 결과는 키 이름 순.
    /// </summary>
    public static List<(string Key, string? Suggestion)> UnknownKeys(IReadOnlyDictionary<string, string>? parsed, string? template)
    {
        if (parsed == null || parsed.Count == 0 || string.IsNullOrEmpty(template)) return new List<(string, string?)>();
        return UnknownKeys(parsed, ExtractKnownKeys(template));
    }

    /// <summary>미리 추출한 템플릿 키 집합(<see cref="ExtractKnownKeys"/>)으로 알 수 없는 키를 찾는다(매 재로드 템플릿 재파싱 방지).</summary>
    public static List<(string Key, string? Suggestion)> UnknownKeys(IReadOnlyDictionary<string, string>? parsed, IReadOnlySet<string>? known)
    {
        var result = new List<(string, string?)>();
        if (parsed == null || parsed.Count == 0 || known == null || known.Count == 0) return result;
        List<string>? unknown = null;
        foreach (var key in parsed.Keys)
        {
            if (!known.Contains(key))
                (unknown ??= new List<string>()).Add(key);
        }
        if (unknown == null) return result;
        unknown.Sort(StringComparer.Ordinal);
        var knownKeys = new List<string>(known);
        knownKeys.Sort(StringComparer.Ordinal); // 거리가 같으면 이름 순으로 앞선 키
        foreach (var key in unknown)
        {
            int limit = key.Length <= 4 ? 1 : 2;
            string? best = null;
            int bestDist = limit + 1;
            foreach (var k in knownKeys)
            {
                int d = EditDistanceIgnoreCase(key, k, limit);
                if (d < bestDist) { best = k; bestDist = d; }
            }
            result.Add((key, best));
        }
        return result;
    }

    /// <summary>대소문자 무시 레벤슈타인 거리. <paramref name="limit"/>를 넘으면 limit + 1.</summary>
    internal static int EditDistanceIgnoreCase(string a, string b, int limit)
    {
        if (Math.Abs(a.Length - b.Length) > limit) return limit + 1;
        int len = b.Length + 1;
        Span<int> prev = len <= 128 ? stackalloc int[len] : new int[len];
        Span<int> cur = len <= 128 ? stackalloc int[len] : new int[len];
        for (int j = 0; j < len; j++) prev[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            int rowMin = cur[0];
            char ca = char.ToUpperInvariant(a[i - 1]);
            for (int j = 1; j < len; j++)
            {
                int cost = ca == char.ToUpperInvariant(b[j - 1]) ? 0 : 1;
                cur[j] = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + cost);
                if (cur[j] < rowMin) rowMin = cur[j];
            }
            if (rowMin > limit) return limit + 1;
            var tmp = prev;
            prev = cur;
            cur = tmp;
        }
        return Math.Min(prev[b.Length], limit + 1);
    }

    public static string[] BuildMigratedLines(string template, IReadOnlyDictionary<string, string> oldValues, out int kept)
    {
        kept = 0;
        if (string.IsNullOrEmpty(template)) return Array.Empty<string>();
        var lookup = oldValues != null
            ? new Dictionary<string, string>(oldValues, StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var lines = SplitLines(template);
        for (int i = 0; i < lines.Length; i++)
        {
            string t = lines[i].Trim();
            if (t.Length == 0 || t.StartsWith("#", StringComparison.Ordinal) || t.StartsWith("//", StringComparison.Ordinal))
                continue;
            int eq = t.IndexOf('=');
            if (eq <= 0) continue;
            string key = t.Substring(0, eq).Trim();
            if (key.Equals("ConfigVersion", StringComparison.OrdinalIgnoreCase)) continue;
            if (lookup.TryGetValue(key, out var value))
            {
                lines[i] = $"{key}={value}";
                kept++;
            }
        }
        return lines;
    }

    public static string[] ResetChallengeLines(string[] lines, IReadOnlyList<string> keys, out bool changed)
    {
        changed = false;
        if (lines == null || lines.Length == 0) return Array.Empty<string>();
        var copy = (string[])lines.Clone();
        if (keys == null || keys.Count == 0) return copy;
        for (int i = 0; i < copy.Length; i++)
        {
            if (copy[i] == null) continue;
            string t = copy[i].Trim();
            if (t.Length == 0 || t.StartsWith("#", StringComparison.Ordinal) || t.StartsWith("//", StringComparison.Ordinal))
                continue;
            int eq = t.IndexOfAny(KeyValueSeparators);
            if (eq <= 0) continue;
            string k = t.Substring(0, eq).Trim();
            for (int ki = 0; ki < keys.Count; ki++)
            {
                string key = keys[ki];
                if (!string.Equals(k, key, StringComparison.OrdinalIgnoreCase)) continue;
                string raw = t.Substring(eq + 1).Trim();
                int c = InlineCommentStart(raw);
                string v = c < 0 ? raw : raw.Substring(0, c).TrimEnd();
                // 줄 끝 주석은 남긴다(전에는 0으로 되돌리며 지웠다)
                if (!IsDisabledChallengeValue(v)) { copy[i] = key + "=0" + (c < 0 ? "" : raw.Substring(c)); changed = true; }
                break;
            }
        }
        return copy;
    }

    private static bool IsDisabledChallengeValue(string v)
    {
        if (v.Length == 0) return true;
        string numberText = TextNormalizer.ToNumberText(v);
        if (double.TryParse(numberText, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) && d == 0.0) return true;
        return FalseWords.Contains(TextNormalizer.ToHalfWidth(v).Trim());
    }
}
