using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SixtarGateMod.Loaders;

/// <summary>
/// 게임의 <c>SixtarGate.BMSConverter</c>가 거부하거나 잘못 읽는 차트를, 노트 시각은 그대로 두고 게임이 읽을 수 있는 모양으로 다시 쓴다(v2.11.47).
/// 예외가 나면 모드가 곡 전체를 1노트 차트로 바꾸므로(<c>MikazukiConverter_Parse_Patch</c>), BGM 줄 하나 때문에 노트가 모두 사라졌다.
///
/// 기계어로 확인한 게임 변환기의 규칙(빌드 26945073, Parse <c>0x7EDB00</c>·CreateMarkers <c>0x7ED030</c>·GetPropertyValue <c>0x7ED520</c>):
/// 1. 03·08이 아닌 모든 숫자 채널의 값(<c>00</c>·<c>0A</c>·<c>04</c> 제외)을 레인 표에서 찾는다. 표에 없으면(BGM 01, 마디 길이 02, BGA 04·06·07, 2P …)
///    <c>KeyNotFoundException</c>. 마디 길이 <c>0.75</c>도 "0.", "75" 두 값으로 본다.
/// 2. 같은 (마디, 채널)의 줄이 여럿이면 <b>첫 줄만</b> 읽는다.
/// 3. BPM 변속은 파일에 나온 순서대로 블록을 쌓는다(위치로 정렬하지 않음). 정의 없는 <c>#BPMxx</c>(대소문자 구분)나 16진수가 아닌 값은 예외.
/// 4. 기본 BPM은 <c>#BPM</c>으로 <b>시작하는</b> 첫 줄을 빈칸 하나로 나눈 둘째 조각: <c>#BPM01</c>이 앞에 있으면 그 값을 쓰고, 탭·빈칸 두 개·소문자·없음은 예외.
/// 5. 롱노트(5x)는 줄이 나온 순서대로 두 개씩 짝짓는다.
/// 6. 줄을 다듬지 않고 <c>^#(\d{3})(\d{2}):(.*)</c>로 읽는다(ParseList <c>0x7ED6B0</c>). 들여쓴 줄은 무시하고, 값 앞뒤 빈칸도 두 글자씩 끊어 "값"으로 본다
///    (끝 빈칸 두 개 = 칸이 하나 늘어 박자가 밀리고 유령 노트가 생김, 변속 줄이면 예외). <c>\d</c>는 전각 숫자도 받아 정수 변환에서 예외(v2.11.51).
/// 7. 변속 사이 길이를 32비트 정수(앞 칸 수 × 이번 칸 수 × 4 × 마디 수)로 구한다. 넘치면 예외 없이 음수가 되어 그 뒤 시각이 모두 망가진다(v2.11.51).
///
/// 정지(<c>#STOPxx</c> + 채널 09)도 게임이 모르는 명령이라, 멈추는 만큼(1 = 4/4 마디의 1/192) 뒤의 노트·변속을 밀어 같은 시각에 오게 한다(v2.14.0).
///
/// 걸리는 것이 없으면 받은 문자열을 그대로 돌려준다(이미 잘 되던 차트는 한 글자도 바뀌지 않음).
/// </summary>
public static class GameBmsNormalizer
{
    private const int MaxResolution = 3072;
    private const int MaxMeasure = 999;
    private const double MeasureLimit = MaxMeasure + 1 - 1e-6; // 999마디 안(끝자리 반올림으로 1000마디가 되지 않게)
    private const double SamePosition = 1e-9;
    private const float DefaultBpm = 150f;

    private readonly record struct Item(int Measure, double Frac, int Channel);
    private readonly record struct BpmItem(int Measure, double Frac, float Bpm);

    /// <param name="fixes">고친 내용(로그용). 고칠 것이 없으면 null이고 반환값은 <paramref name="content"/> 그대로.</param>
    public static string Normalize(string content, out string? fixes)
    {
        fixes = null;
        if (string.IsNullOrEmpty(content)) return content ?? "";

        var state = new ScanState();
        foreach (var raw in Lines(content))
            ScanLine(raw, state);

        var bpms = new List<BpmItem>();
        bool bpmBroken = ReadBpmEvents(state.BpmLines, state.Definitions, state.ExactDefinitions, bpms);
        var stops = ReadStops(state.StopLines, state.StopDefinitions, state.Scaled ? state.Scales : null, out bool undefinedStop);
        if (undefinedStop) state.Unknown.Add(9);
        bool headerBroken = !state.BpmHeaderOk || state.BaseBpm <= 0f;
        if (state.Unknown.Count == 0 && stops.Count == 0 && !state.Scaled && !state.Duplicated
            && !state.LongOutOfOrder && !state.Misread && !bpmBroken && !headerBroken)
            return content;

        string result = Rebuild(content, state.BaseBpm > 0f ? state.BaseBpm : DefaultBpm,
            state.Notes, bpms, state.Scaled ? state.Scales : null, stops, out int dropped);
        fixes = FormatFixes(headerBroken, state.BaseBpm, state.Scaled, state.Scales.Count, stops.Count,
            state.Unknown, state.Duplicated, state.LongOutOfOrder, state.Misread, bpmBroken, dropped);
        return result;
    }

    private sealed class ScanState
    {
        public readonly List<Item> Notes = new();
        public readonly List<(int Measure, int Channel, string Data)> BpmLines = new();
        public readonly Dictionary<string, double> StopDefinitions = new(StringComparer.OrdinalIgnoreCase);
        public readonly List<(int Measure, string Data)> StopLines = new();
        public readonly Dictionary<string, float> Definitions = new(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> ExactDefinitions = new(StringComparer.Ordinal);
        public readonly HashSet<string> SeenBpmKeys = new(StringComparer.Ordinal);
        public readonly Dictionary<int, double> Scales = new();
        public readonly SortedSet<int> Unknown = new();
        public readonly HashSet<(int, int)> SeenLines = new();
        public readonly Dictionary<int, int> LastLongMeasure = new();
        public float BaseBpm;
        public bool BpmHeaderOk, SawBpmLine;
        public bool Scaled, Duplicated, LongOutOfOrder, Misread;
    }

    private static void ScanLine(string raw, ScanState state)
    {
        var line = raw.AsSpan().Trim();
        if (line.Length < 3 || line[0] != '#') return;

        if (line.StartsWith("#BPM", StringComparison.OrdinalIgnoreCase))
        {
            ReadBpmHeader(raw, line, state.Definitions, state.ExactDefinitions, state.SeenBpmKeys,
                ref state.BaseBpm, ref state.BpmHeaderOk, ref state.SawBpmLine);
            return;
        }
        if (SxtgBmsConverter.TryParseStopDefinition(line, out string stopKey, out double stopUnits))
        {
            state.StopDefinitions[stopKey] = stopUnits;
            return;
        }
        if (!TryParseData(line, out int measure, out int channel, out var data))
        {
            state.Misread |= IsDataShape(raw) && char.IsDigit(raw[4]) && char.IsDigit(raw[5]); // 전각 숫자: 게임은 데이터 줄로 보고 예외
            return;
        }
        state.Misread |= !GameSeesSameData(raw, data);

        if (channel == 2)
        {
            if (double.TryParse(data, NumberStyles.Float, CultureInfo.InvariantCulture, out double scale)
                && double.IsFinite(scale) && scale > 0.0 && scale <= 1000.0)
            {
                state.Scales[measure] = scale;
                state.Scaled |= scale != 1.0;
            }
            if (data.Length >= 2) state.Unknown.Add(2); // 한 글자("1")면 게임이 읽을 값이 없어 그대로 둬도 된다
            return;
        }
        if (channel is 3 or 8)
        {
            state.BpmLines.Add((measure, channel, data.ToString()));
            return;
        }
        if (channel == 9)
        {
            state.StopLines.Add((measure, data.ToString()));
            return;
        }

        ScanNoteChannelData(measure, channel, data, state);
    }

    private static void ScanNoteChannelData(int measure, int channel, ReadOnlySpan<char> data, ScanState state)
    {
        bool known = IsLaneChannel(channel);
        bool first = state.SeenLines.Add((measure, channel));
        if (known && channel >= 50)
        {
            if (state.LastLongMeasure.TryGetValue(channel, out int last) && measure < last) state.LongOutOfOrder = true;
            state.LastLongMeasure[channel] = measure;
        }
        int count = data.Length / 2;
        for (int i = 0; i < count; i++)
        {
            if (!IsMarker(data.Slice(i * 2, 2))) continue;
            if (!known) { state.Unknown.Add(channel); break; }
            state.Notes.Add(new Item(measure, (double)i / count, channel));
            if (!first) state.Duplicated = true;
        }
    }

    private static string FormatFixes(
        bool headerBroken, float baseBpm, bool scaled, int scaleCount, int stopCount,
        SortedSet<int> unknown, bool duplicated, bool longOutOfOrder, bool misread, bool bpmBroken, int dropped)
    {
        var why = new List<string>();
        if (headerBroken) why.Add(baseBpm > 0f ? "#BPM 줄 정리" : $"#BPM 없음({DefaultBpm:0}으로)");
        if (scaled) why.Add($"마디 길이(채널 02) {scaleCount}곳을 실제 위치로 변환");
        unknown.Remove(2);
        if (stopCount > 0) why.Add($"정지(채널 09) {stopCount}곳만큼 뒤 노트를 옮김");
        if (unknown.Count > 0) why.Add("게임이 모르는 채널 제외: " + string.Join(", ", ChannelNames(unknown)));
        if (duplicated) why.Add("같은 마디·채널 줄 합침");
        if (longOutOfOrder) why.Add("롱노트 줄 순서 정렬");
        if (misread) why.Add("빈칸·들여쓰기 정리");
        if (bpmBroken) why.Add("BPM 변속 정리");
        if (dropped > 0) why.Add($"{MaxMeasure}마디를 넘는 노트 {dropped}개 제외");
        return why.Count > 0 ? string.Join(", ", why) : "모양 정리";
    }

    // ---- 읽기 ----

    private static void ReadBpmHeader(string raw, ReadOnlySpan<char> line, Dictionary<string, float> definitions,
        HashSet<string> exactDefinitions, HashSet<string> seenBpmKeys, ref float baseBpm, ref bool headerOk, ref bool sawBpmLine)
    {
        // 게임은 "#BPMxx"로 시작하는 첫 줄만 본다: 값 없는 줄이나 "#BPMxxx"가 앞에 있으면 뒤의 올바른 정의는 쓰이지 않는다
        bool firstForKey = raw.Length >= 6 && raw.StartsWith("#BPM", StringComparison.Ordinal) && seenBpmKeys.Add(raw.Substring(4, 2));
        int sep = line.IndexOfAny(' ', '\t');
        if (sep < 4)
        {
            sawBpmLine = true; // 값이 없는 "#BPM"·"#BPM:120": 게임은 이 줄에서 예외가 난다(v2.11.51)
            return;
        }
        bool valid = float.TryParse(line.Slice(sep + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
            && float.IsFinite(value) && value > 0f;
        bool tinyBpm = valid && value < 0.1f;
        if (tinyBpm) value = 0.1f; // BmsParser와 동일 하한: 5e-7 미만은 Number()가 "0"으로 반올림해 게임에서 240/0=Infinity 유발
        bool gameReadable = valid && !tinyBpm && raw.StartsWith("#BPM", StringComparison.Ordinal) && HasGameValueShape(line, sep);
        if (sep == 4)
        {
            if (baseBpm > 0f) return; // 첫 유효 값만(BmsParser와 같음)
            if (valid) baseBpm = value;
            headerOk = gameReadable && !sawBpmLine;
        }
        else if (sep is 6 or 7 && valid && !SxtgBmsConverter.IsBpmRangeCommand(line) && IsAlphaNumSpan(line.Slice(4, sep - 4)))
        {
            // 3자리 키(#BPM001)는 NormalizeValueWidth가 먼저 줄인다. 남아 있으면 BmsParser처럼 앞의 0을 뗀다.
            string key = (sep == 7 && line[4] == '0' ? line.Slice(5, 2) : line.Slice(4, sep - 4)).ToString();
            if (gameReadable && sep == 6 && firstForKey && !definitions.ContainsKey(key)) exactDefinitions.Add(key);
            else if (definitions.TryGetValue(key, out float old) && old != value) exactDefinitions.Remove(key); // 게임은 첫 정의, BmsParser는 마지막 정의
            definitions[key] = value;
        }
        sawBpmLine = true;
    }

    /// <summary>게임이 보는 모양: 이름과 값 사이는 빈칸 정확히 하나, 값은 지수 표기 없는 수(줄 맨 앞의 대문자 "#BPM"은 부르는 쪽이 본다).</summary>
    private static bool HasGameValueShape(ReadOnlySpan<char> line, int sep) =>
        line[sep] == ' ' && sep + 1 < line.Length && line[sep + 1] != ' ' && line[sep + 1] != '\t'
        && line.Slice(sep + 1).IndexOfAny('e', 'E') < 0;

    /// <returns>게임이 그대로 읽으면 틀리거나 예외가 나는 변속이 있으면 true.</returns>
    private static bool ReadBpmEvents(List<(int Measure, int Channel, string Data)> lines, Dictionary<string, float> definitions,
        HashSet<string> exactDefinitions, List<BpmItem> events)
    {
        bool broken = false;
        var seen = new HashSet<(int, int)>();
        double lastPos = -1.0;
        long lastNumerator = 0, lastCount = 1;
        foreach (var (measure, channel, data) in lines)
        {
            bool first = seen.Add((measure, channel));
            int count = data.Length / 2;
            for (int i = 0; i < count; i++)
            {
                int at = i * 2;
                if (data[at] == '0' && data[at + 1] == '0') continue;
                string token = data.Substring(at, 2);
                float bpm = 0f;
                if (channel == 3)
                {
                    if (int.TryParse(token, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int hex)) bpm = hex;
                }
                else if (definitions.TryGetValue(token, out float found))
                {
                    bpm = found;
                    if (!exactDefinitions.Contains(token)) broken = true;
                }
                if (bpm <= 0f) { broken = true; continue; }
                double pos = measure + (double)i / count;
                if (!first || pos <= lastPos) broken = true;
                long numerator = (long)measure * count + i;
                if ((numerator * lastCount - lastNumerator * count) * 4 > int.MaxValue) broken = true; // 규칙 7
                (lastNumerator, lastCount) = (numerator, count);
                lastPos = Math.Max(lastPos, pos);
                events.Add(new BpmItem(measure, (double)i / count, bpm));
            }
        }
        return broken;
    }

    /// <summary>정지 자리(4/4 한 마디 = 1)와 길이(마디). 같은 자리에 겹쳐 적으면 뒤엣것을 쓴다(sxtg2와 같음).</summary>
    /// <param name="undefined"><c>#STOPxx</c> 정의가 없는 값이 있으면 true: 그대로 두면 게임이 예외를 낸다.</param>
    private static List<(double Pos, double Length)> ReadStops(List<(int Measure, string Data)> lines, Dictionary<string, double> definitions,
        Dictionary<int, double>? scales, out bool undefined)
    {
        undefined = false;
        var stops = new List<(double Pos, double Length)>();
        if (lines.Count == 0) return stops;
        int lastMeasure = 0;
        foreach (var (measure, _) in lines) lastMeasure = Math.Max(lastMeasure, measure);
        var starts = MeasureStarts(lastMeasure, scales);
        var found = new List<(double Pos, int Order, double Length)>();
        foreach (var (measure, data) in lines)
        {
            int count = data.Length / 2;
            for (int i = 0; i < count; i++)
            {
                int at = i * 2;
                if (data[at] == '0' && data[at + 1] == '0') continue;
                string token = data.Substring(at, 2);
                if (definitions.TryGetValue(token, out double units))
                    found.Add((Position(starts, scales, measure, (double)i / count), found.Count, units / 192.0));
                else undefined = true;
            }
        }
        found.Sort(static (a, b) =>
        {
            int c = a.Pos.CompareTo(b.Pos);
            return c != 0 ? c : a.Order.CompareTo(b.Order);
        });
        foreach (var (pos, _, length) in found)
        {
            if (stops.Count > 0 && pos - stops[^1].Pos < SamePosition) stops[^1] = (stops[^1].Pos, length);
            else stops.Add((pos, length));
        }
        return stops;
    }

    /// <summary>
    /// 정지 때문에 뒤로 밀리는 양. 노트마다 정지를 처음부터 더하면 정지가 많은 채보에서 노트 수 × 정지 수만큼 걸려,
    /// 누적 합을 한 번만 만들고 이분 탐색한다. 더하는 순서가 같아 결과는 하나씩 더한 값과 비트까지 같다.
    /// </summary>
    private sealed class StopShift
    {
        private readonly List<(double Pos, double Length)> _stops;
        private readonly double[] _totals; // _totals[n] = 앞에서부터 n개를 더한 길이

        public StopShift(List<(double Pos, double Length)> stops)
        {
            _stops = stops;
            _totals = new double[stops.Count + 1];
            for (int i = 0; i < stops.Count; i++) _totals[i + 1] = _totals[i] + stops[i].Length;
        }

        /// <summary>이 자리보다 앞에 있는 정지를 모두 더한 길이. 정지와 같은 자리의 노트·변속은 밀지 않는다(멈추기 전에 치고, 정지 길이는 바뀐 BPM으로 잰다).</summary>
        public double Before(double position)
        {
            double limit = position - SamePosition;
            int low = 0, high = _stops.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (_stops[middle].Pos >= limit) high = middle;
                else low = middle + 1;
            }
            return _totals[low];
        }
    }

    // ---- 다시 쓰기 ----

    private static string Rebuild(string content, float baseBpm, List<Item> notes, List<BpmItem> bpms,
        Dictionary<int, double>? scales, List<(double Pos, double Length)> stops, out int dropped)
    {
        dropped = 0;
        int lastMeasure = 0;
        foreach (var n in notes) lastMeasure = Math.Max(lastMeasure, n.Measure);
        foreach (var b in bpms) lastMeasure = Math.Max(lastMeasure, b.Measure);
        var starts = MeasureStarts(lastMeasure, scales);
        var shift = new StopShift(stops);

        // (마디, 채널) → 마디 안 위치. 같은 자리의 노트는 하나로(BMS에서 겹친 줄은 덮어쓰기)
        var groups = new SortedDictionary<(int Measure, int Channel), SortedDictionary<double, int>>();
        void Put(double position, int channel, int value)
        {
            double snapped = Math.Round(position * (MaxResolution * 5040.0)) / (MaxResolution * 5040.0); // 배율 곱셈의 끝자리 오차 제거
            int measure = (int)Math.Floor(snapped);
            if (!groups.TryGetValue((measure, channel), out var slots))
                groups[(measure, channel)] = slots = new SortedDictionary<double, int>();
            double frac = snapped - measure;
            if (channel >= 50 && slots.ContainsKey(frac)) slots.Remove(frac); // 5x 토글 채널은 같은 자리 2개가 상쇄돼야 뒤 롱노트 짝이 안 뒤집힘
            else slots[frac] = value;
        }

        foreach (var n in notes)
        {
            double pos = Position(starts, scales, n.Measure, n.Frac);
            pos += shift.Before(pos);
            if (pos >= MeasureLimit) dropped++;
            else Put(pos, n.Channel, 1);
        }

        // 변속은 모두 채널 08 + 새 #BPMxx로 통일한다(값이 같으면 키를 함께 씀). 같은 자리면 나중 것이 이긴다(BmsParser와 같음).
        var keys = new Dictionary<float, int>();
        foreach (var b in bpms)
        {
            double pos = Position(starts, scales, b.Measure, b.Frac);
            pos += shift.Before(pos);
            if (pos >= MeasureLimit) continue;
            if (!keys.TryGetValue(b.Bpm, out int key))
            {
                if (keys.Count >= 36 * 36 - 1) continue; // 서로 다른 BPM 1295가지: 실제 차트에서는 나오지 않음
                keys[b.Bpm] = key = keys.Count + 1;
            }
            Put(pos, 8, key);
        }

        return WriteRebuiltLines(content, baseBpm, keys, groups);
    }

    private static string WriteRebuiltLines(
        string content,
        float baseBpm,
        Dictionary<float, int> keys,
        SortedDictionary<(int Measure, int Channel), SortedDictionary<double, int>> groups)
    {
        var sb = new StringBuilder(content.Length + 64);
        foreach (var raw in Lines(content))
        {
            var line = raw.AsSpan().Trim();
            if (line.StartsWith("#BPM", StringComparison.OrdinalIgnoreCase) || IsDataShape(line)) continue;
            sb.Append(raw).Append('\n');
        }
        sb.Append("#BPM ").Append(Number(Math.Max(0.1f, baseBpm))).Append('\n');
        foreach (var (bpm, key) in keys)
            AppendBase36(sb.Append("#BPM"), key).Append(' ').Append(Number(Math.Max(0.1f, bpm))).Append('\n');

        // SortedDictionary 순서 = 마디, 채널 오름차순 → 게임이 롱노트 짝과 변속을 시간순으로 읽는다
        int lastBpmMeasure = 0, lastBpmResolution = 1;
        foreach (var ((measure, channel), slots) in groups)
        {
            if (slots.Count == 0) continue;
            int limit = MaxResolution;
            if (channel == 8) // 규칙 7: 앞 변속과의 거리 × 두 줄의 칸 수 × 4가 32비트를 넘지 않는 만큼만 잘게
                limit = (int)Math.Min(limit, int.MaxValue / (4L * (measure - lastBpmMeasure + 1) * lastBpmResolution));
            int resolution = FindResolution(slots.Keys, limit);
            if (channel == 8) (lastBpmMeasure, lastBpmResolution) = (measure, resolution);
            var line = new int[resolution];
            foreach (var (frac, value) in slots)
            {
                int idx = Math.Min(resolution - 1, (int)Math.Round(frac * resolution));
                line[idx] = channel >= 50 && line[idx] != 0 ? 0 : value;
            }
            if (channel >= 50 && AllZero(line)) continue;
            SxtgBmsConverter.AppendMeasureChannelHeader(sb, measure, channel);
            foreach (int value in line) AppendBase36(sb, value);
            sb.Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>마디마다 시작 위치(4/4 한 마디 = 1). 배율이 없으면 null(위치 = 마디 번호 + 비율).</summary>
    private static double[]? MeasureStarts(int max, Dictionary<int, double>? scales)
    {
        if (scales == null) return null;
        var starts = new double[max + 1];
        for (int m = 1; m <= max; m++)
            starts[m] = starts[m - 1] + (scales.TryGetValue(m - 1, out double s) ? s : 1.0);
        return starts;
    }

    private static double Position(double[]? starts, Dictionary<int, double>? scales, int measure, double frac)
        => starts == null ? measure + frac
            : starts[measure] + frac * (scales!.TryGetValue(measure, out double s) ? s : 1.0);

    /// <summary>모든 위치가 칸에 정확히 들어맞는 가장 작은 칸 수. 없으면 상한(120BPM에서 오차 0.33ms 이하).</summary>
    private static int FindResolution(IEnumerable<double> fractions, int limit)
    {
        for (int r = 1; r < limit; r++)
        {
            bool fits = true;
            foreach (double f in fractions)
            {
                double x = f * r;
                if (Math.Abs(x - Math.Round(x)) <= 1e-4 && Math.Round(x) < r) continue;
                fits = false;
                break;
            }
            if (fits) return r;
        }
        return limit;
    }

    // ---- 도우미 ----

    /// <summary>게임 <c>GetLaneIndex</c>(<c>0x7ED300</c>)의 레인 표에 있는 채널.</summary>
    private static bool IsLaneChannel(int channel)
        => channel is 11 or 12 or 13 or 14 or 15 or 18 or 19 or 51 or 52 or 53 or 54 or 55 or 56 or 58 or 59;

    private static bool IsMarker(ReadOnlySpan<char> token)
        => !(token[0] == '0' && (token[1] == '0' || token[1] == 'A' || token[1] == '4'));

    /// <summary>마디 번호가 있는 데이터 줄 모양(게임의 <c>\d</c>처럼 전각 숫자도 포함). 다시 쓸 때 원본에서 빼는 줄이다.</summary>
    private static bool IsDataShape(ReadOnlySpan<char> line)
        => line.Length >= 7 && line[0] == '#' && line[6] == ':' && char.IsDigit(line[1]) && char.IsDigit(line[2]) && char.IsDigit(line[3]);

    /// <summary>다듬지 않은 줄에서 게임이 두 글자씩 끊어 읽는 값이 <paramref name="data"/>와 같은가(끝 빈칸 하나는 짝이 없어 무시되므로 같음).</summary>
    private static bool GameSeesSameData(string raw, ReadOnlySpan<char> data)
    {
        if (raw[0] != '#') return false;
        var seen = raw.AsSpan(7);
        return seen.Length / 2 == data.Length / 2 && seen.StartsWith(data, StringComparison.Ordinal);
    }

    private static bool TryParseData(ReadOnlySpan<char> line, out int measure, out int channel, out ReadOnlySpan<char> data)
    {
        measure = channel = 0;
        data = default;
        if (line.Length < 7 || line[0] != '#' || line[6] != ':') return false;
        for (int i = 1; i <= 5; i++)
            if (!IsDigit(line[i])) return false;
        measure = (line[1] - '0') * 100 + (line[2] - '0') * 10 + (line[3] - '0');
        channel = (line[4] - '0') * 10 + (line[5] - '0');
        data = SxtgBmsConverter.DataPart(line);
        return true;
    }

    private static bool AllZero(int[] values)
    {
        for (int i = 0; i < values.Length; i++)
            if (values[i] != 0) return false;
        return true;
    }

    private static bool IsDigit(char c) => (uint)(c - '0') <= 9;

    private static bool IsAlphaNumSpan(ReadOnlySpan<char> span)
    {
        for (int i = 0; i < span.Length; i++)
        {
            if (!SxtgBmsConverter.IsAsciiAlphaNum(span[i]))
                return false;
        }
        return span.Length > 0;
    }

    private static IEnumerable<string> ChannelNames(IEnumerable<int> channels)
    {
        foreach (int c in channels) yield return c.ToString("D2", CultureInfo.InvariantCulture);
    }

    private static IEnumerable<string> Lines(string content)
    {
        int pos = 0;
        while (pos < content.Length)
        {
            int nl = content.IndexOf('\n', pos);
            int end = nl < 0 ? content.Length : nl;
            yield return content.Substring(pos, end - pos).TrimEnd('\r');
            pos = end + 1;
        }
    }

    private static string Number(float value) => value.ToString("0.######", CultureInfo.InvariantCulture);

    private static StringBuilder AppendBase36(StringBuilder sb, int value) => sb.Append(Digit(value / 36)).Append(Digit(value % 36));

    private static char Digit(int v) => (char)(v < 10 ? '0' + v : 'A' + v - 10);
}
