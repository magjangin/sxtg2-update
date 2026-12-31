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
        if (!HasThreeCharWavHeader(content, out bool twoCharBpmOnly, out bool twoCharStopOnly)) return content;

        changed = true;
        var output = new StringBuilder(content.Length);
        int pos = 0;
        while (true)
        {
            var raw = NextLineSpan(content, ref pos, out bool hasMore);
            RewriteWidthLine(output, raw, twoCharBpmOnly, twoCharStopOnly);
            if (!hasMore) break;
        }
        return output.ToString();
    }

    private static void RewriteWidthLine(StringBuilder output, ReadOnlySpan<char> raw, bool twoCharBpmOnly, bool twoCharStopOnly)
    {
        var line = raw.Trim();
        if (TryParseThreeCharWavHeader(line, out var key, out int wavRestAt))
        {
            output.Append("#WAV");
            output.Append(key[0] == '0' ? key.Slice(1) : key);
            output.Append(line.Slice(wavRestAt)).Append('\n');
        }
        else if (TryParseExtendedBpm3(line, out var bpmKey, out int headerRestAt))
        {
            output.Append("#BPM");
            output.Append(bpmKey[0] == '0' ? bpmKey.Slice(1) : bpmKey);
            output.Append(line.Slice(headerRestAt)).Append('\n');
        }
        else if (StopKeyLength(line) == 3)
        {
            output.Append("#STOP").Append(line[5] == '0' ? line.Slice(6, 2) : line.Slice(5, 3)).Append(line.Slice(8)).Append('\n');
        }
        else if (!TryParseDataSpan(line, out int ch, out var data, out _) || ch == 2 || data.Length < 3 || data.Length % 3 != 0
            || (ch is 3 or 8 or 9 && BpmTokenWidth(ch == 3, data.Length, ch == 9 ? twoCharStopOnly : twoCharBpmOnly) == 2))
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
    }

    private static bool TryParseThreeCharWavHeader(ReadOnlySpan<char> line, out ReadOnlySpan<char> key, out int restAt)
    {
        key = ReadOnlySpan<char>.Empty;
        restAt = 0;
        if (line.Length < 7 || !line.StartsWith("#WAV", StringComparison.OrdinalIgnoreCase)) return false;
        if (!IsAsciiAlphaNum(line[4]) || !IsAsciiAlphaNum(line[5]) || !IsAsciiAlphaNum(line[6])) return false;
        if (line.Length > 7 && !char.IsWhiteSpace(line[7])) return false;
        if (IsWavCommand(line)) return false;
        key = line.Slice(4, 3);
        restAt = 7;
        return true;
    }

    private static bool TryParseExtendedBpm3(ReadOnlySpan<char> line, out ReadOnlySpan<char> key, out int restAt)
    {
        key = ReadOnlySpan<char>.Empty;
        restAt = 0;
        if (line.Length < 8 || !line.StartsWith("#BPM", StringComparison.OrdinalIgnoreCase)) return false;
        if (!IsAsciiAlphaNum(line[4]) || !IsAsciiAlphaNum(line[5]) || !IsAsciiAlphaNum(line[6])) return false;
        if (!char.IsWhiteSpace(line[7]) || IsBpmRangeCommand(line)) return false;
        key = line.Slice(4, 3);
        restAt = 7;
        return true;
    }

    /// <summary>키음 정의(<c>#WAV001</c>)와 모양만 같은 명령(<c>#WAVCMD</c>·<c>#WAVVOL</c>·<c>#WAVPAN</c>). 3자리 차트로 오인하면 노트가 거의 다 사라진다.</summary>
    internal static bool IsWavCommand(ReadOnlySpan<char> line)
    {
        if (line.Length < 7 || (line.Length > 7 && !char.IsWhiteSpace(line[7]))) return false;
        var head = line.Slice(0, 7);
        return head.Equals("#WAVCMD", StringComparison.OrdinalIgnoreCase)
            || head.Equals("#WAVVOL", StringComparison.OrdinalIgnoreCase)
            || head.Equals("#WAVPAN", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>표시용 BPM 범위(<c>#BPMMAX</c>·<c>#BPMMIN</c>)라 <c>#BPMxxx</c> 정의가 아닌 줄.</summary>
    internal static bool IsBpmRangeCommand(ReadOnlySpan<char> line)
    {
        if (line.Length < 7 || (line.Length > 7 && !char.IsWhiteSpace(line[7]))) return false;
        var head = line.Slice(0, 7);
        return head.Equals("#BPMMAX", StringComparison.OrdinalIgnoreCase)
            || head.Equals("#BPMMIN", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// 3자리 차트에서 변속·정지 줄(채널 03·08·09)의 값이 몇 글자씩인가. 03은 16진 두 글자가 규격이고, iBMSC 계열 편집기는 <c>#WAV001</c> 차트에서도
    /// 03·08·09를 늘 두 글자로 저장한다. 길이가 6의 배수인 줄은 세 글자로도 나눠떨어져, 길이만 보면 변속이 다른 자리·다른 값으로 읽혔다(v2.13.3).
    /// </summary>
    /// <param name="twoCharKeysOnly">그 채널이 참조하는 정의(<c>#BPMxx</c>·<c>#STOPxx</c>)의 이름이 전부 두 글자인가.</param>
    internal static int BpmTokenWidth(bool hexChannel, int dataLength, bool twoCharKeysOnly)
    {
        if (dataLength % 3 != 0) return 2;
        return dataLength % 2 == 0 && (hexChannel || twoCharKeysOnly) ? 2 : 3;
    }

    /// <summary><c>#BPMxx</c>(2글자)·<c>#BPMxxx</c>(3글자) 정의의 이름 길이. 정의가 아니면 0.</summary>
    internal static int BpmKeyLength(ReadOnlySpan<char> line)
    {
        return IsBpmRangeCommand(line) ? 0 : DefinitionKeyLength(line, "#BPM");
    }

    /// <summary><c>#STOPxx</c>(2글자)·<c>#STOPxxx</c>(3글자) 정의의 이름 길이. 정의가 아니거나 빈 슬롯 키(<c>00</c>·<c>000</c>)면 0.</summary>
    internal static int StopKeyLength(ReadOnlySpan<char> line)
    {
        int length = DefinitionKeyLength(line, "#STOP");
        if (length == 2 && line[5] == '0' && line[6] == '0') return 0;
        if (length == 3 && line[5] == '0' && line[6] == '0' && line[7] == '0') return 0;
        return length;
    }

    private static int DefinitionKeyLength(ReadOnlySpan<char> line, string command)
    {
        if (!line.StartsWith(command, StringComparison.OrdinalIgnoreCase)) return 0;
        int end = command.Length;
        while (end < line.Length && IsAsciiAlphaNum(line[end])) end++;
        return end < line.Length && char.IsWhiteSpace(line[end]) && end - command.Length is 2 or 3 ? end - command.Length : 0;
    }

    /// <summary>정지 정의(<c>#STOP01 48</c>, 1 = 4/4 마디의 1/192). 세 글자 이름은 <c>#BPM001</c>처럼 앞의 0을 뗀다.</summary>
    internal static bool TryParseStopDefinition(ReadOnlySpan<char> line, out string key, out double units)
    {
        key = "";
        units = 0.0;
        int length = StopKeyLength(line);
        if (length == 0 || !double.TryParse(line.Slice(5 + length).Trim(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out units)
            || !double.IsFinite(units) || units <= 0.0)
            return false;
        string parsedKey = (length == 3 && line[5] == '0' ? line.Slice(6, 2) : line.Slice(5, length)).ToString();
        if (parsedKey == "00") return false;
        key = parsedKey;
        return true;
    }

    /// <param name="twoCharBpmOnly"><c>#BPM</c> 정의의 이름이 전부 두 글자인가(<see cref="BpmTokenWidth"/>).</param>
    /// <param name="twoCharStopOnly"><c>#STOP</c> 정의의 이름이 전부 두 글자인가.</param>
    private static bool HasThreeCharWavHeader(string content, out bool twoCharBpmOnly, out bool twoCharStopOnly)
    {
        bool found = false, two = false, three = false, twoStop = false, threeStop = false;
        int pos = 0;
        while (true)
        {
            var raw = NextLineSpan(content, ref pos, out bool hasMore);
            var line = raw.Trim();
            found = found || TryParseThreeCharWavHeader(line, out _, out _);
            int keyLength = BpmKeyLength(line);
            two |= keyLength == 2;
            three |= keyLength == 3;
            int stopLength = StopKeyLength(line);
            twoStop |= stopLength == 2;
            threeStop |= stopLength == 3;
            if (!hasMore) break;
        }
        twoCharBpmOnly = two && !three;
        twoCharStopOnly = twoStop && !threeStop;
        return found;
    }

    internal static bool IsAsciiAlphaNum(char c)
        => (uint)(c - '0') <= 9 || (uint)(c - 'A') <= 25 || (uint)(c - 'a') <= 25;

    internal static int CompareMeasureFracSeq(int measureA, double fracA, int seqA, int measureB, double fracB, int seqB)
    {
        int c = measureA.CompareTo(measureB);
        if (c != 0) return c;
        c = fracA.CompareTo(fracB);
        return c != 0 ? c : seqA.CompareTo(seqB);
    }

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

    /// <summary>
    /// 게임 형식 차트인가: 게임 형식에만 있는 채널(19, 50~59)에 값이 있다. 단 채널 16에도 값이 있고 레인 값이 모두 01~05면 sxtg2 차트에
    /// 실수로 섞인 줄로 본다(v2.11.48). 채널 16은 게임 형식에 아예 없어(<c>KeyNotFoundException</c>) 둘이 함께 있는 게임 형식 차트는 없다.
    /// 전에는 19·5x 줄이 하나만 있어도, 값이 전부 00이어도 차트 전체를 게임 형식으로 읽어 레인이 모두 어긋났다.
    /// <see cref="BmsParser"/>(곡 길이)와 <see cref="IsSxtgFormat"/>(변환)이 함께 쓴다.
    /// </summary>
    internal static bool IsNativeChart(ReadOnlySpan<char> content, int width = 2)
    {
        bool nativeMarker = false, scratch = false, onlySxtgValues = true;
        while (!content.IsEmpty)
        {
            int nl = content.IndexOf('\n');
            var line = (nl < 0 ? content : content.Slice(0, nl)).Trim();
            content = nl < 0 ? default : content.Slice(nl + 1);
            if (!TryParseDataSpan(line, out int ch, out var data, out _)) continue;
            bool native = IsNativeOnlyChannel(ch);
            if (!native && !ChannelMap.ContainsKey(ch)) continue;
            for (int i = 0; i + width <= data.Length; i += width)
            {
                if (width == 3 && data[i] != '0') continue; // sxtg2가 무시하는 값
                char hi = data[i + width - 2], lo = data[i + width - 1];
                if (hi == '0' && lo == '0') continue;
                if (native) { nativeMarker = true; break; }
                scratch |= ch == 16;
                onlySxtgValues &= hi == '0' && lo is >= '1' and <= '5';
            }
        }
        return nativeMarker && !(scratch && onlySxtgValues);
    }

    private static bool IsNativeOnlyChannel(int ch) => ch == 19 || ch is >= 50 and <= 59;

    /// <summary>True when the chart uses the sxtg2 encoding rather than the game's own channel layout.</summary>
    public static bool IsSxtgFormat(string content)
    {
        if (string.IsNullOrEmpty(content) || IsNativeChart(content)) return false;
        bool usesSxtgOnly = false;
        int pos = 0;
        while (true)
        {
            var raw = NextLineSpan(content, ref pos, out bool hasMore);
            var span = raw.Trim();
            if (TryParseDataSpan(span, out int ch, out var data, out _))
            {
                if (ChannelMap.ContainsKey(ch))
                {
                    for (int i = 0; i + 1 < data.Length; i += 2)
                    {
                        if (ch == 16 && (data[i] != '0' || data[i + 1] != '0'))
                            usesSxtgOnly = true;
                        else if (data[i] == '0' && (data[i + 1] == '2' || data[i + 1] == '3' || data[i + 1] == '4' || data[i + 1] == '5'))
                            usesSxtgOnly = true;
                    }
                }
            }
            if (!hasMore) break;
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
        measure = (span[1] - '0') * 100 + (span[2] - '0') * 10 + (span[3] - '0');
        channel = (span[4] - '0') * 10 + (span[5] - '0');
        data = DataPart(span);
        return true;
    }

    /// <summary>
    /// 데이터 줄(<c>#mmmcc:값</c>)의 값 부분: 콜론 뒤 빈칸을 건너뛰고 다음 빈칸에서 끝낸다(끝 빈칸·뒤에 적은 메모 제외). 변환·곡 길이 계산·게임용 정리가
    /// 같은 값을 봐야 해서 한 곳에 둔다(v2.11.51). 전에는 변환기가 빈칸이 낀 줄을 노트 줄로 보지 않아, 그 줄만 변환되지 않은 레인으로 게임에 넘어갔다.
    /// </summary>
    internal static ReadOnlySpan<char> DataPart(ReadOnlySpan<char> line)
    {
        var data = line.Slice(7).Trim();
        for (int i = 0; i < data.Length; i++)
            if (char.IsWhiteSpace(data[i])) return data.Slice(0, i);
        return data;
    }

    public static string Convert(string content, out int convertedNotes) => Convert(content, out convertedNotes, out _);

    /// <param name="orphans">짝이 없어 뺀 롱노트·OPEN 표시: "마디(채널)" 목록(차트 만드는 사람에게 알리는 용도, v2.11.49).</param>
    public static string Convert(string content, out int convertedNotes, out List<string> orphans)
    {
        convertedNotes = 0;
        orphans = new List<string>();
        if (string.IsNullOrEmpty(content)) return content ?? "";
        var output = new StringBuilder(content.Length);
        // (measure, channel) -> list of (index, length) marker positions
        var groups = new SortedDictionary<(int measure, int channel), List<(int index, int length)>>();
        // 롱노트(02/03) 및 OPEN(04/05)은 채널별 시간순으로 짝지어야 고립된 끝·중복 시작·미닫힘 시작으로 토글 패리티가 뒤집히지 않는다.
        var longEvents = new Dictionary<int, List<(int Measure, double Frac, int Seq, int Index, int Length, bool IsEnd)>>();

        CollectConvertedEvents(content, output, groups, longEvents, ref convertedNotes);
        PairLongEvents(longEvents, groups, orphans, ref convertedNotes);
        WriteGroupedMeasures(output, groups);
        return output.ToString();
    }

    private static void CollectConvertedEvents(
        string content,
        StringBuilder output,
        SortedDictionary<(int measure, int channel), List<(int index, int length)>> groups,
        Dictionary<int, List<(int Measure, double Frac, int Seq, int Index, int Length, bool IsEnd)>> longEvents,
        ref int convertedNotes)
    {
        int seq = 0;
        int pos = 0;
        while (true)
        {
            var raw = NextLineSpan(content, ref pos, out bool hasMore);
            bool isData = TryParseDataSpan(raw.Trim(), out int ch, out var data, out int measure);
            if (!isData || !ChannelMap.TryGetValue(ch, out int shortCh))
            {
                // 실수로 섞인 게임 형식 채널(19, 5x)은 sxtg2가 읽지 않는 줄이다. 그대로 두면 게임이 엉뚱한 레인의 노트로 읽는다(v2.11.48).
                if (!isData || !IsNativeOnlyChannel(ch)) output.Append(raw).Append('\n');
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
    }

    private static void PairLongEvents(
        Dictionary<int, List<(int Measure, double Frac, int Seq, int Index, int Length, bool IsEnd)>> longEvents,
        SortedDictionary<(int measure, int channel), List<(int index, int length)>> groups,
        List<string> orphans,
        ref int convertedNotes)
    {
        foreach (var (targetCh, evList) in longEvents)
        {
            evList.Sort(static (a, b) => CompareMeasureFracSeq(a.Measure, a.Frac, a.Seq, b.Measure, b.Frac, b.Seq));

            bool open = false;
            (int Measure, int Index, int Length) startEv = default;
            for (int e = 0; e < evList.Count; e++)
            {
                if (open && !evList[e].IsEnd) MoveSamePositionEndFirst(evList, e);
                var ev = evList[e];
                if (!ev.IsEnd)
                {
                    if (!open)
                    {
                        open = true;
                        startEv = (ev.Measure, ev.Index, ev.Length);
                    }
                    else orphans.Add(Orphan(ev.Measure, targetCh, "시작"));
                }
                else if (open)
                {
                    open = false;
                    AddMarker(groups, startEv.Measure, targetCh, startEv.Index, startEv.Length);
                    AddMarker(groups, ev.Measure, targetCh, ev.Index, ev.Length);
                    convertedNotes += 2;
                }
                else orphans.Add(Orphan(ev.Measure, targetCh, "끝"));
            }
            if (open) orphans.Add(Orphan(startEv.Measure, targetCh, "시작"));
        }
    }

    private static void WriteGroupedMeasures(
        StringBuilder output,
        SortedDictionary<(int measure, int channel), List<(int index, int length)>> groups)
    {
        char[]? slotBuf = null;
        foreach (var ((measure, channel), markers) in groups)
        {
            int resolution = 1;
            foreach (var (_, len) in markers)
            {
                resolution = Lcm(resolution, len);
                if (resolution >= MaxResolution) { resolution = MaxResolution; break; }
            }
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
            AppendMeasureChannelHeader(output, measure, channel).Append(slotBuf, 0, slotLen).Append('\n');
        }
    }

    /// <summary><c>#MMMCC:</c> 머리를 숫자 문자로 직접 쓴다(마디×채널마다 ToString 할당 제거, 문화권 무관).</summary>
    internal static StringBuilder AppendMeasureChannelHeader(StringBuilder output, int measure, int channel)
        => output.Append('#')
            .Append((char)('0' + measure / 100 % 10)).Append((char)('0' + measure / 10 % 10)).Append((char)('0' + measure % 10))
            .Append((char)('0' + channel / 10 % 10)).Append((char)('0' + channel % 10))
            .Append(':');

    /// <summary>
    /// 앞 게이트가 열려 있는데 같은 위치에 시작이 끝보다 먼저 놓였으면 끝을 앞으로 옮긴다. OPEN은 여러 채널이 한 줄로 모여, 게이트가 닫히는
    /// 순간 다른 채널에서 다음 게이트를 열면 파일 줄 순서에 따라 시작이 먼저 온다(그대로면 뒤 게이트가 통째로 빠졌다).
    /// </summary>
    private static void MoveSamePositionEndFirst(List<(int Measure, double Frac, int Seq, int Index, int Length, bool IsEnd)> events, int start)
    {
        var at = events[start];
        for (int i = start + 1; i < events.Count && events[i].Measure == at.Measure && events[i].Frac == at.Frac; i++)
        {
            if (!events[i].IsEnd) continue;
            var end = events[i];
            events.RemoveAt(i);
            events.Insert(start, end);
            return;
        }
    }

    private static string Orphan(int measure, int targetChannel, string what)
    {
        // 사용자가 편집기에서 찾을 수 있게 변환 전 sxtg2 채널로 적는다(OPEN은 여러 채널이 한 줄로 모여 이름만)
        string channel = "OPEN";
        foreach (var (source, target) in ChannelMap)
            if (target + 40 == targetChannel) channel = "채널 " + source.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return $"{measure}마디 {channel} {what}";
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
        return res >= MaxResolution ? MaxResolution : (int)res;
    }

    private static int Gcd(int a, int b)
    {
        while (b != 0) (a, b) = (b, a % b);
        return a;
    }
}
