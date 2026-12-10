using System;
using System.Collections.Generic;
using System.Text;

namespace SixtarGateMod.Loaders;

/// <summary>
/// Rewrites sxtg2-style BMS (lane by channel 16/11/12/13/14/15/18, note type by value 01-05)
/// into the channel layout the game's SixtarGate.BMSConverter reads.
///
/// sxtg2 lanes are RhythmGame.LaneIndexOld (LL, L, R, RR, LT, RT, GATE, OPEN=9).
/// BMSConverter.GetLaneIndex maps channels to SixtarGate.Play.LaneIndex:
///   11 LL, 12 L, 18 R, 19 RR, 14 Gate, 13 LT, 15 RT; long layer 5x with the same digit; 56 = GateAlarm (99).
/// Every non-skipped value is a marker; long notes are consecutive marker pairs on the same 5x channel.
/// </summary>
public static class SxtgBmsConverter
{
    // sxtg2 channel -> game short-note channel (the long channel is +40).
    private static readonly Dictionary<int, int> ChannelMap = new()
    {
        { 16, 11 }, // LL
        { 11, 12 }, // L
        { 12, 18 }, // R
        { 13, 19 }, // RR
        { 14, 13 }, // LT
        { 15, 15 }, // RT
        { 18, 14 }, // GATE
    };

    private const int OPEN_CHANNEL = 56;
    private const int MaxResolution = 3072;

    /// <summary>
    /// sxtg2 "3자리" charts: when a #WAV key has three characters (#WAV001), every object value in the data lines is
    /// three characters wide ("001" normal, "002"/"003" long, "010" BGM ...). sxtg2's BmsParser reads such a value
    /// by dropping its leading '0'. Rewrite the chart to the usual two-character values (and #WAVxx keys) so the
    /// converter and the game's BMSConverter, which both read pairs, see the same notes.
    /// </summary>
    public static string NormalizeValueWidth(string content, out bool changed)
    {
        changed = false;
        if (string.IsNullOrEmpty(content)) return content ?? "";
        if (!HasThreeCharWavHeader(content)) return content;

        changed = true;
        var output = new StringBuilder(content.Length);
        int pos = 0;
        while (true)
        {
            var raw = NextLineSpan(content, ref pos, out bool hasMore);
            var line = raw.Trim();
            if (line.Length >= 7 && line.StartsWith("#WAV", StringComparison.OrdinalIgnoreCase)
                && IsAsciiAlphaNum(line[4]) && IsAsciiAlphaNum(line[5]) && IsAsciiAlphaNum(line[6])
                && (line.Length == 7 || char.IsWhiteSpace(line[7]))
                && !line.Slice(0, 7).Equals("#WAVCMD", StringComparison.OrdinalIgnoreCase))
            {
                var key = line.Slice(4, 3);
                output.Append("#WAV");
                output.Append(key[0] == '0' ? key.Slice(1) : key);
                output.Append(line.Slice(7)).Append('\n');
            }
            else if (TryParseExtendedBpm3(line, out var bpmKey, out int headerRestAt))
            {
                output.Append("#BPM");
                output.Append(bpmKey[0] == '0' ? bpmKey.Slice(1) : bpmKey);
                output.Append(line.Slice(headerRestAt)).Append('\n');
            }
            else if (!TryParseDataSpan(line, out int ch, out var data, out _) || ch == 2 || data.Length < 3 || data.Length % 3 != 0
                || (ch == 3 && !AllThreeCharTokensStartWithZero(data)))
            {
                output.Append(raw).Append('\n');
            }
            else
            {
                output.Append(line.Slice(0, 7));
                for (int i = 0; i + 3 <= data.Length; i += 3)
                {
                    // sxtg2 drops the leading '0'; a value without one matches no note type there, so skip it here too.
                    if (data[i] == '0')
                        output.Append(data[i + 1]).Append(data[i + 2]);
                    else
                        output.Append("00");
                }
                output.Append('\n');
            }
            if (!hasMore) break;
        }
        return output.ToString();
    }

    private static bool TryParseExtendedBpm3(ReadOnlySpan<char> line, out ReadOnlySpan<char> key, out int restAt)
    {
        key = ReadOnlySpan<char>.Empty;
        restAt = 0;
        if (line.Length < 8 || !line.StartsWith("#BPM", StringComparison.OrdinalIgnoreCase)) return false;
        if (!IsAsciiAlphaNum(line[4]) || !IsAsciiAlphaNum(line[5]) || !IsAsciiAlphaNum(line[6])) return false;
        if (!char.IsWhiteSpace(line[7])) return false;
        key = line.Slice(4, 3);
        restAt = 7;
        return true;
    }

    private static bool AllThreeCharTokensStartWithZero(ReadOnlySpan<char> data)
    {
        for (int i = 0; i + 3 <= data.Length; i += 3)
            if (data[i] != '0') return false;
        return data.Length >= 3;
    }

    private static bool HasThreeCharWavHeader(string content)
    {
        int pos = 0;
        while (true)
        {
            int nl = content.IndexOf('\n', pos);
            int end = nl < 0 ? content.Length : nl;
            var span = content.AsSpan(pos, end - pos).Trim();
            if (span.Length >= 7 && span.StartsWith("#WAV", StringComparison.OrdinalIgnoreCase)
                && IsAsciiAlphaNum(span[4]) && IsAsciiAlphaNum(span[5]) && IsAsciiAlphaNum(span[6])
                && (span.Length == 7 || char.IsWhiteSpace(span[7]))
                && !span.Slice(0, 7).Equals("#WAVCMD", StringComparison.OrdinalIgnoreCase))
                return true;
            if (nl < 0) return false;
            pos = nl + 1;
        }
    }

    private static bool IsAsciiAlphaNum(char c)
        => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');

    private static ReadOnlySpan<char> NextLineSpan(string content, ref int pos, out bool hasMore)
    {
        int nl = content.IndexOf('\n', pos);
        int end = nl < 0 ? content.Length : nl;
        int len = end - pos;
        if (len > 0 && content[end - 1] == '\r') len--;
        var raw = content.AsSpan(pos, len);
        hasMore = nl >= 0;
        pos = nl + 1;
        return raw;
    }

    /// <summary>True when the chart uses the sxtg2 encoding rather than the game's own channel layout.</summary>
    public static bool IsSxtgFormat(string content)
    {
        if (string.IsNullOrEmpty(content)) return false;
        bool usesSxtgOnly = false;
        int pos = 0;
        while (true)
        {
            int nl = content.IndexOf('\n', pos);
            int end = nl < 0 ? content.Length : nl;
            int len = end - pos;
            if (len > 0 && content[end - 1] == '\r') len--;
            var span = content.AsSpan(pos, len).Trim();
            if (TryParseDataSpan(span, out int ch, out var data, out _))
            {
                if (ch == 19 || (ch >= 50 && ch <= 59))
                    return false; // game-native channels present
                if (ch == 16) usesSxtgOnly = true;
                if (ChannelMap.ContainsKey(ch))
                {
                    for (int i = 0; i + 1 < data.Length; i += 2)
                    {
                        if (data[i] == '0' && (data[i + 1] == '2' || data[i + 1] == '3' || data[i + 1] == '4' || data[i + 1] == '5'))
                            usesSxtgOnly = true;
                    }
                }
            }
            if (nl < 0) break;
            pos = nl + 1;
        }
        return usesSxtgOnly;
    }

    private static bool TryParseDataSpan(ReadOnlySpan<char> span, out int channel, out ReadOnlySpan<char> data, out int measure)
    {
        channel = 0;
        measure = 0;
        data = ReadOnlySpan<char>.Empty;
        if (span.Length < 7 || span[0] != '#' || span[6] != ':') return false;
        for (int i = 1; i <= 5; i++)
            if (span[i] < '0' || span[i] > '9') return false;
        var rawData = span.Slice(7);
        for (int i = 0; i < rawData.Length; i++)
            if (char.IsWhiteSpace(rawData[i])) return false;
        measure = (span[1] - '0') * 100 + (span[2] - '0') * 10 + (span[3] - '0');
        channel = (span[4] - '0') * 10 + (span[5] - '0');
        data = rawData;
        return true;
    }

    public static string Convert(string content, out int convertedNotes)
    {
        convertedNotes = 0;
        if (string.IsNullOrEmpty(content)) return content ?? "";
        var output = new StringBuilder(content.Length);
        // (measure, channel) -> list of (index, length) marker positions
        var groups = new SortedDictionary<(int measure, int channel), List<(int index, int length)>>();
        // 롱노트(02/03) 및 OPEN(04/05)은 채널별 시간순으로 짝지어야 고립된 끝·중복 시작·미닫힘 시작으로 토글 패리티가 뒤집히지 않는다.
        var longEvents = new Dictionary<int, List<(int Measure, double Frac, int Seq, int Index, int Length, bool IsEnd)>>();
        int seq = 0;

        int pos = 0;
        while (true)
        {
            var raw = NextLineSpan(content, ref pos, out bool hasMore);
            if (!TryParseDataSpan(raw.Trim(), out int ch, out var data, out int measure)
                || !ChannelMap.TryGetValue(ch, out int shortCh))
            {
                output.Append(raw).Append('\n');
            }
            else
            {
                int length = data.Length / 2;
                for (int i = 0; i < length; i++)
                {
                    int o = i * 2;
                    if (data[o] != '0') continue;
                    char code = data[o + 1];
                    if (code == '1')
                    {
                        AddMarker(groups, measure, shortCh, i, length);
                        convertedNotes++;
                    }
                    else if (code is '2' or '3' or '4' or '5')
                    {
                        int target = code <= '3' ? shortCh + 40 : OPEN_CHANNEL;
                        bool isEnd = code == '3' || code == '5';
                        if (!longEvents.TryGetValue(target, out var evList))
                            longEvents[target] = evList = new List<(int, double, int, int, int, bool)>();
                        evList.Add((measure, (double)i / length, seq++, i, length, isEnd));
                    }
                }
            }
            if (!hasMore) break;
        }

        foreach (var (targetCh, evList) in longEvents)
        {
            evList.Sort(static (a, b) =>
            {
                int c = a.Measure.CompareTo(b.Measure);
                if (c != 0) return c;
                c = a.Frac.CompareTo(b.Frac);
                return c != 0 ? c : a.Seq.CompareTo(b.Seq);
            });

            bool open = false;
            (int Measure, int Index, int Length) startEv = default;
            foreach (var ev in evList)
            {
                if (!ev.IsEnd)
                {
                    if (!open)
                    {
                        open = true;
                        startEv = (ev.Measure, ev.Index, ev.Length);
                    }
                }
                else if (open)
                {
                    open = false;
                    AddMarker(groups, startEv.Measure, targetCh, startEv.Index, startEv.Length);
                    AddMarker(groups, ev.Measure, targetCh, ev.Index, ev.Length);
                    convertedNotes += 2;
                }
            }
        }

        char[]? slotBuf = null;
        foreach (var ((measure, channel), markers) in groups)
        {
            int resolution = 1;
            foreach (var (_, len) in markers) resolution = Lcm(resolution, len);
            if (resolution > MaxResolution) resolution = MaxResolution;
            int slotLen = resolution * 2;
            if (slotBuf == null || slotBuf.Length < slotLen)
                slotBuf = new char[slotLen];
            slotBuf.AsSpan(0, slotLen).Fill('0');
            bool isToggleChannel = channel >= 50;
            foreach (var (index, length) in markers)
            {
                int slot = (resolution % length == 0)
                    ? index * (resolution / length)
                    : Math.Clamp((int)Math.Round((double)index * resolution / length), 0, resolution - 1);
                if (isToggleChannel)
                    slotBuf[slot * 2 + 1] = slotBuf[slot * 2 + 1] == '1' ? '0' : '1';
                else
                    slotBuf[slot * 2 + 1] = '1';
            }
            // "#MMMCC:" 머리를 숫자 문자로 직접 쓴다(마디×채널마다 ToString("D3")/("D2") 문자열 2개 할당 제거, 문화권 무관).
            output.Append('#')
                .Append((char)('0' + measure / 100 % 10)).Append((char)('0' + measure / 10 % 10)).Append((char)('0' + measure % 10))
                .Append((char)('0' + channel / 10 % 10)).Append((char)('0' + channel % 10))
                .Append(':').Append(slotBuf, 0, slotLen).Append('\n');
        }

        return output.ToString();
    }

    private static void AddMarker(
        SortedDictionary<(int measure, int channel), List<(int index, int length)>> groups,
        int measure, int channel, int index, int length)
    {
        if (!groups.TryGetValue((measure, channel), out var list))
            groups[(measure, channel)] = list = new List<(int, int)>();
        list.Add((index, length));
    }

    private static int Lcm(int a, int b)
    {
        if (a <= 0 || b <= 0) return Math.Max(1, Math.Max(a, b));
        long res = (long)a / Gcd(a, b) * b;
        return res > 1_000_000 ? MaxResolution : (int)res;
    }

    private static int Gcd(int a, int b)
    {
        while (b != 0) (a, b) = (b, a % b);
        return a;
    }
}
