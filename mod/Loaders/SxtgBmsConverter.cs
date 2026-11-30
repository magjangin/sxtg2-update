using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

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
    private static readonly Regex NoteLine = new(@"^#(\d{3})(\d{2}):(\S+)\s*$", RegexOptions.Compiled);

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

    private static readonly Regex WavLine = new(@"^#WAV([0-9A-Za-z]{3})(\s.*)?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// sxtg2 "3자리" charts: when a #WAV key has three characters (#WAV001), every object value in the data lines is
    /// three characters wide ("001" normal, "002"/"003" long, "010" BGM ...). sxtg2's BmsParser reads such a value
    /// by dropping its leading '0'. Rewrite the chart to the usual two-character values (and #WAVxx keys) so the
    /// converter and the game's BMSConverter, which both read pairs, see the same notes.
    /// </summary>
    public static string NormalizeValueWidth(string content, out bool changed)
    {
        changed = false;
        if (!HasThreeCharWavHeader(content)) return content;

        changed = true;
        var output = new StringBuilder(content.Length);
        int pos = 0;
        while (true)
        {
            string raw = NextLine(content, ref pos, out bool hasMore);
            string line = raw.Trim();
            var wav = WavLine.Match(line);
            if (wav.Success)
            {
                string key = wav.Groups[1].Value;
                output.Append("#WAV").Append(key[0] == '0' ? key.Substring(1) : key).Append(wav.Groups[2].Value).Append('\n');
            }
            else
            {
                var note = NoteLine.Match(line);
                if (!note.Success || note.Groups[2].Value == "02")
                {
                    output.Append(raw).Append('\n');
                }
                else
                {
                    string data = note.Groups[3].Value;
                    output.Append('#').Append(note.Groups[1].Value).Append(note.Groups[2].Value).Append(':');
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
            }
            if (!hasMore) break;
        }
        return output.ToString();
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
                && (span.Length == 7 || char.IsWhiteSpace(span[7])))
                return true;
            if (nl < 0) return false;
            pos = nl + 1;
        }
    }

    private static bool IsAsciiAlphaNum(char c)
        => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');

    private static string NextLine(string content, ref int pos, out bool hasMore)
    {
        int nl = content.IndexOf('\n', pos);
        int end = nl < 0 ? content.Length : nl;
        int len = end - pos;
        if (len > 0 && content[end - 1] == '\r') len--;
        string raw = content.Substring(pos, len);
        hasMore = nl >= 0;
        pos = nl + 1;
        return raw;
    }

    /// <summary>True when the chart uses the sxtg2 encoding rather than the game's own channel layout.</summary>
    public static bool IsSxtgFormat(string content)
    {
        bool usesSxtgOnly = false;
        int pos = 0;
        while (true)
        {
            int nl = content.IndexOf('\n', pos);
            int end = nl < 0 ? content.Length : nl;
            int len = end - pos;
            if (len > 0 && content[end - 1] == '\r') len--;
            var span = content.AsSpan(pos, len).Trim();
            if (TryParseDataSpan(span, out int ch, out var data))
            {
                if (ch == 19 || (ch >= 50 && ch <= 59))
                    return false; // game-native channels present
                if (ch == 16) usesSxtgOnly = true;
                if (ch >= 11 && ch <= 18)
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

    private static bool TryParseDataSpan(ReadOnlySpan<char> span, out int channel, out ReadOnlySpan<char> data)
    {
        channel = 0;
        data = ReadOnlySpan<char>.Empty;
        if (span.Length < 8 || span[0] != '#' || span[6] != ':') return false;
        for (int i = 1; i <= 5; i++)
            if (span[i] < '0' || span[i] > '9') return false;
        var rawData = span.Slice(7);
        for (int i = 0; i < rawData.Length; i++)
            if (char.IsWhiteSpace(rawData[i])) return false;
        channel = (span[4] - '0') * 10 + (span[5] - '0');
        data = rawData;
        return true;
    }

    public static string Convert(string content, out int convertedNotes)
    {
        convertedNotes = 0;
        var output = new StringBuilder(content.Length);
        // (measure, channel) -> list of (index, length) marker positions
        var groups = new SortedDictionary<(int measure, int channel), List<(int index, int length)>>();

        int pos = 0;
        while (true)
        {
            string raw = NextLine(content, ref pos, out bool hasMore);
            var m = NoteLine.Match(raw.Trim());
            if (!m.Success || !ChannelMap.TryGetValue(int.Parse(m.Groups[2].Value), out int shortCh))
            {
                output.Append(raw).Append('\n');
            }
            else
            {
                int measure = int.Parse(m.Groups[1].Value);
                string data = m.Groups[3].Value;
                int length = data.Length / 2;
                for (int i = 0; i < length; i++)
                {
                    int o = i * 2;
                    int target = data[o] == '0' ? data[o + 1] switch
                    {
                        '1' => shortCh,
                        '2' or '3' => shortCh + 40,
                        '4' or '5' => OPEN_CHANNEL,
                        _ => -1,
                    } : -1;
                    if (target < 0) continue;

                    if (!groups.TryGetValue((measure, target), out var list))
                        groups[(measure, target)] = list = new List<(int, int)>();
                    list.Add((i, length));
                    convertedNotes++;
                }
            }
            if (!hasMore) break;
        }

        foreach (var ((measure, channel), markers) in groups)
        {
            int resolution = 1;
            foreach (var (_, len) in markers) resolution = Lcm(resolution, len);
            if (resolution > MaxResolution) resolution = MaxResolution;
            char[] slots = new char[resolution * 2];
            Array.Fill(slots, '0');
            foreach (var (index, length) in markers)
            {
                int slot = (resolution % length == 0)
                    ? index * (resolution / length)
                    : Math.Clamp((int)Math.Round((double)index * resolution / length), 0, resolution - 1);
                slots[slot * 2 + 1] = '1';
            }
            output.Append('#').Append(measure.ToString("D3")).Append(channel.ToString("D2")).Append(':').Append(slots).Append('\n');
        }

        return output.ToString();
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
