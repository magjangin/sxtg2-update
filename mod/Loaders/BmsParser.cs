using System;
using System.Collections.Generic;
using System.Globalization;

namespace SixtarGateMod.Loaders;

/// <summary>
/// Reads what the song list needs from an album chart (sxtg2 layout): the base BPM and when the last note ends,
/// long notes included. Supports measure length changes (channel 02), BPM changes (channel 03 / #BPMxx + channel 08)
/// and stops (#STOPxx + channel 09, 1 = 1/192 of a 4/4 measure).
/// sxtg2 lanes are channels 16/11/12/13/14/15/18 with the note type in the value (01 normal, 02/03 long start/end,
/// 04/05 OPEN gate start/end). 3-character charts (#WAV001) use values like "002".
/// Non-UTF-8 charts are decoded as Shift-JIS first (BMS convention); a #TITLE/#ARTIST that still has U+FFFD is dropped.
/// </summary>
public static partial class BmsParser
{
    public sealed record ParseResult(float BaseBpm, float MaxTime, string Title = "", string Artist = "", bool HasNotes = false);

    private const float DefaultBpm = 150f;
    private const char Replacement = (char)0xFFFD; // undecodable byte marker

    public static ParseResult? ParseBmsFile(string filePath) => ParseBmsFile(filePath, out _);

    /// <param name="readFailed">파일이 잠겨 있는 등 나중에 다시 읽으면 될 수 있는 실패면 true(v2.11.42).</param>
    public static ParseResult? ParseBmsFile(string filePath, out bool readFailed)
    {
        readFailed = false;
        if (string.IsNullOrWhiteSpace(filePath)) return null;
        try
        {
            // 게임에 넘기는 차트(CustomTrackManager.LoadChartText)와 같은 갈래만 봐야 곡 길이가 맞는다(v2.18.7)
            return Parse(BmsControlFlow.Apply(TextDecoder.ReadAllText(filePath, TextDecoder.BmsFallback), out _).AsSpan());
        }
        catch (Exception ex)
        {
            readFailed = Managers.AtomicFile.IsTransient(ex);
            Managers.ModLog.Error($"[BmsParser] BMS 파일 해석 실패 '{filePath}': {ex.Message}");
            return null;
        }
    }

    public static ParseResult Parse(string[] rawLines)
    {
        if (rawLines == null || rawLines.Length == 0)
            return new ParseResult(DefaultBpm, 0f);
        if (rawLines.Length == 1)
            return Parse((rawLines[0] ?? "").AsSpan());
        int totalLen = rawLines.Length;
        foreach (var s in rawLines) totalLen += s?.Length ?? 0;
        var sb = new System.Text.StringBuilder(totalLen);
        for (int i = 0; i < rawLines.Length; i++)
        {
            if (i > 0) sb.Append('\n');
            sb.Append(rawLines[i] ?? "");
        }
        return Parse(BmsControlFlow.Apply(sb.ToString(), out _).AsSpan());
    }

    public static ParseResult Parse(ReadOnlySpan<char> content)
    {
        var header = ReadHeader(content);
        var events = ReadEvents(content, header);

        Func<int, double, float> toSeconds = BuildTimeMapper(header.BaseBpm, events.MaxMeasure, events.MeasureScales, events.Bpms);
        if (events.Stops != null) toSeconds = AddStops(toSeconds, header.BaseBpm, events.Bpms, events.Stops);

        float maxTime = 0f;
        bool hasNotes = false;
        foreach (var lane in events.NotesByLane)
        {
            // 레인 안의 노트는 단조 정렬되어 있고 toSeconds는 비감소이므로 레인당 마지막 유효 노트 1개만 시각을 계산한다.
            if (lane == null || LastValidNote(lane) is not { } last) continue;
            hasNotes = true;
            float t = toSeconds(last.Measure, last.Frac);
            if (float.IsFinite(t) && t > maxTime) maxTime = t;
        }
        return new ParseResult(header.BaseBpm, maxTime, header.Title, header.Artist, hasNotes);
    }

    /// <summary>A hold ends at its end marker; an end marker with no open start in its lane is ignored.</summary>
    private static (int Measure, double Frac)? LastValidNote(List<(int Measure, double Frac, int Seq, int Type)> lane)
    {
        lane.Sort(static (a, b) =>
        {
            int c = a.Measure.CompareTo(b.Measure);
            if (c != 0) return c;
            c = a.Frac.CompareTo(b.Frac);
            return c != 0 ? c : a.Seq.CompareTo(b.Seq);
        });
        bool pending = false;
        (int Measure, double Frac)? last = null;
        for (int i = 0; i < lane.Count; i++)
        {
            if (pending && (lane[i].Type == 2 || lane[i].Type == 4)) MoveSamePositionEndFirst(lane, i);
            var n = lane[i];
            bool isEnd = n.Type == 3 || n.Type == 5;
            if (isEnd && !pending) continue;
            pending = n.Type == 2 || n.Type == 4 || (pending && !isEnd);
            last = (n.Measure, n.Frac);
        }
        return last;
    }

    /// <summary>
    /// 맞닿은 롱노트·게이트(같은 자리의 끝과 다음 시작)는 줄 순서와 무관하게 끝을 먼저 읽는다. 시작이 먼저 오면 마지막 끝이 짝 없는 끝으로
    /// 버려져 곡 길이가 짧아진다(변환기 <see cref="SxtgBmsConverter"/>와 같은 규칙, v2.18.4).
    /// </summary>
    private static void MoveSamePositionEndFirst(List<(int Measure, double Frac, int Seq, int Type)> lane, int start)
    {
        var at = lane[start];
        for (int i = start + 1; i < lane.Count && lane[i].Measure == at.Measure && lane[i].Frac == at.Frac; i++)
        {
            if (lane[i].Type != at.Type + 1) continue;
            var end = lane[i];
            lane.RemoveAt(i);
            lane.Insert(start, end);
            return;
        }
    }

    /// <summary>
    /// 정지(채널 09)만큼 뒤 시각을 늦춘다. 길이는 그 자리의 BPM으로 재고(같은 자리 변속은 이미 적용된 것으로 봄), 정지와 같은 자리의 노트는
    /// 멈추기 전에 친다. 같은 자리에 겹쳐 적으면 뒤엣것(모두 sxtg2와 같음).
    /// </summary>
    private static Func<int, double, float> AddStops(Func<int, double, float> toSeconds, float baseBpm,
        List<(int Measure, double Frac, int Seq, float Bpm)>? bpmEvents, List<(int Measure, double Frac, int Seq, double Units)> stops)
    {
        const double same = 1e-9;
        bpmEvents?.Sort(static (a, b) => (a.Measure, a.Frac, a.Seq).CompareTo((b.Measure, b.Frac, b.Seq)));
        stops.Sort(static (a, b) => (a.Measure, a.Frac, a.Seq).CompareTo((b.Measure, b.Frac, b.Seq)));
        var delays = new List<(int Measure, double Frac, double Seconds)>(stops.Count);
        float bpm = Math.Max(0.1f, baseBpm);
        int ev = 0;
        foreach (var (measure, frac, _, units) in stops)
        {
            while (bpmEvents != null && ev < bpmEvents.Count
                && (bpmEvents[ev].Measure < measure || (bpmEvents[ev].Measure == measure && bpmEvents[ev].Frac <= frac + same)))
                bpm = Math.Max(0.1f, bpmEvents[ev++].Bpm);
            if (delays.Count > 0 && delays[^1].Measure == measure && frac - delays[^1].Frac < same) delays.RemoveAt(delays.Count - 1);
            delays.Add((measure, frac, units / 192.0 * 240.0 / bpm));
        }
        return (m, f) =>
        {
            double stopped = 0.0;
            foreach (var (measure, frac, seconds) in delays)
            {
                if (measure > m || (measure == m && frac >= f - same)) break;
                stopped += seconds;
            }
            return (float)(toSeconds(m, f) + stopped);
        };
    }

    private static Func<int, double, float> BuildTimeMapper(
        float baseBpm,
        int maxMeasure,
        Dictionary<int, double>? measureScales,
        List<(int Measure, double Frac, int Seq, float Bpm)>? bpmEvents)
    {
        baseBpm = Math.Max(0.1f, baseBpm);

        bool hasCustomScale = false;
        if (measureScales != null)
        {
            foreach (double s in measureScales.Values)
            {
                if (Math.Abs(s - 1.0) > 1e-9) { hasCustomScale = true; break; }
            }
        }

        bool hasEffectiveBpmChange = false;
        if (bpmEvents != null)
        {
            for (int i = 0; i < bpmEvents.Count; i++)
            {
                if (Math.Abs(Math.Max(0.1f, bpmEvents[i].Bpm) - baseBpm) > 1e-6f)
                {
                    hasEffectiveBpmChange = true;
                    break;
                }
            }
        }

        // 비변속·비변박 곡은 기존 고정 공식((마디 + 비율) * 240 / baseBpm) 직접 사용
        if (!hasCustomScale && !hasEffectiveBpmChange)
            return (m, f) => (float)((m + f) * 240.0 / baseBpm);

        var (measureStartPos, segPos, segTime, segBpm) = BuildTimeSegments(baseBpm, maxMeasure, measureScales, bpmEvents);

        return (m, f) =>
        {
            int safeM = Math.Clamp(m, 0, measureStartPos.Length - 1);
            double scale = measureScales != null && measureScales.TryGetValue(safeM, out double s) ? s : 1.0;
            double targetPos = measureStartPos[safeM] + f * scale;
            int idx = Array.BinarySearch(segPos, targetPos);
            if (idx < 0) idx = (~idx) - 1;
            if (idx < 0) idx = 0;
            float bpm = Math.Max(0.1f, segBpm[idx]);
            return (float)(segTime[idx] + (targetPos - segPos[idx]) * 240.0 / bpm);
        };
    }

    private static (double[] MeasureStartPos, double[] SegPos, double[] SegTime, float[] SegBpm) BuildTimeSegments(
        float baseBpm,
        int maxMeasure,
        Dictionary<int, double>? measureScales,
        List<(int Measure, double Frac, int Seq, float Bpm)>? bpmEvents)
    {
        bpmEvents?.Sort(static (a, b) =>
        {
            int c = a.Measure.CompareTo(b.Measure);
            if (c != 0) return c;
            c = a.Frac.CompareTo(b.Frac);
            return c != 0 ? c : a.Seq.CompareTo(b.Seq);
        });

        var segments = new List<(double Pos, double Time, float Bpm)>();
        var measureStartPos = new double[maxMeasure + 2];
        double curPos = 0.0;
        double curTime = 0.0;
        float curBpm = baseBpm;
        int evIdx = 0;

        for (int m = 0; m <= maxMeasure; m++)
        {
            measureStartPos[m] = curPos;
            double scale = measureScales != null && measureScales.TryGetValue(m, out double s) ? s : 1.0;
            double mStartPos = curPos;
            double mFracPos = 0.0;

            while (bpmEvents != null && evIdx < bpmEvents.Count && bpmEvents[evIdx].Measure == m)
            {
                var ev = bpmEvents[evIdx++];
                double deltaFrac = ev.Frac - mFracPos;
                if (deltaFrac > 0.0)
                    curTime += deltaFrac * scale * 240.0 / curBpm;
                mFracPos = ev.Frac;
                curBpm = Math.Max(0.1f, ev.Bpm);
                double evPos = mStartPos + ev.Frac * scale;
                if (evPos == 0.0)
                    baseBpm = curBpm;
                else if (segments.Count > 0 && segments[^1].Pos == evPos)
                    segments[^1] = (evPos, curTime, curBpm);
                else
                    segments.Add((evPos, curTime, curBpm));
            }

            curTime += (1.0 - mFracPos) * scale * 240.0 / curBpm;
            curPos = mStartPos + scale;
        }
        measureStartPos[maxMeasure + 1] = curPos;

        // 각 마디 시작 시점의 (Pos, Time, Bpm)을 빠르게 찾기 위해 세그먼트 테이블 구성
        var segPos = new double[segments.Count + 1];
        var segTime = new double[segments.Count + 1];
        var segBpm = new float[segments.Count + 1];
        segPos[0] = 0.0;
        segTime[0] = 0.0;
        segBpm[0] = baseBpm;
        for (int i = 0; i < segments.Count; i++)
        {
            segPos[i + 1] = segments[i].Pos;
            segTime[i + 1] = segments[i].Time;
            segBpm[i + 1] = segments[i].Bpm;
        }
        return (measureStartPos, segPos, segTime, segBpm);
    }

    private static bool IsAsciiDigit(char c) => (uint)(c - '0') <= 9;

    private static bool IsDataLine(ReadOnlySpan<char> line)
    {
        if (line.Length < 7 || line[0] != '#' || line[6] != ':') return false;
        return IsAsciiDigit(line[1]) && IsAsciiDigit(line[2]) && IsAsciiDigit(line[3])
            && IsAlphaNum(line[4]) && IsAlphaNum(line[5]);
    }

    private static bool IsAlphaNum(char c)
        => (uint)(c - '0') <= 9 || (uint)(c - 'A') <= 25 || (uint)(c - 'a') <= 25;

    private static int LaneIndexOf(ReadOnlySpan<char> ch)
    {
        if (ch.Length != 2 || ch[0] != '1') return -1;
        return ch[1] switch
        {
            '6' => 0,
            '1' => 1,
            '2' => 2,
            '3' => 3,
            '4' => 4,
            '5' => 5,
            '8' => 6,
            _ => -1,
        };
    }

    private static bool IsNativeNoteChannel(ReadOnlySpan<char> ch)
        => ch.Length == 2 && ((ch[0] == '1' && ch[1] == '9')
            || (ch[0] == '5' && ((ch[1] >= '1' && ch[1] <= '6') || ch[1] == '8' || ch[1] == '9')));

    private static int FirstTokenLength(ReadOnlySpan<char> line)
    {
        int sep = line.IndexOfAny(' ', '\t');
        return sep < 0 ? line.Length : sep;
    }

    private static bool TryParseBpm(ReadOnlySpan<char> line, out float bpm)
    {
        bpm = 0f;
        var rest = line.Slice(1);
        int sep = rest.IndexOfAny(' ', '\t');
        if (sep <= 0 || !rest.Slice(0, sep).Equals("BPM", StringComparison.OrdinalIgnoreCase))
            return false;
        return float.TryParse(rest.Slice(sep + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out bpm) && float.IsFinite(bpm) && bpm > 0f;
    }

    private static bool TryParseExtendedBpm(ReadOnlySpan<char> line, out string key, out float bpm)
    {
        key = "";
        bpm = 0f;
        // #BPM01 180.5 또는 3자리 #BPM001 180.5 형태 모두 지원 (#BPMMAX/#BPMMIN 표시용 명령은 제외)
        if (line.Length < 8 || !line.StartsWith("#BPM", StringComparison.OrdinalIgnoreCase) || SxtgBmsConverter.IsBpmRangeCommand(line))
            return false;
        int valStart;
        ReadOnlySpan<char> rawKey;
        if (IsAlphaNum(line[4]) && IsAlphaNum(line[5]) && (line[6] == ' ' || line[6] == '\t'))
        {
            rawKey = line.Slice(4, 2);
            valStart = 7;
        }
        else if (line.Length >= 9 && IsAlphaNum(line[4]) && IsAlphaNum(line[5]) && IsAlphaNum(line[6]) && (line[7] == ' ' || line[7] == '\t'))
        {
            rawKey = line[4] == '0' ? line.Slice(5, 2) : line.Slice(4, 3);
            valStart = 8;
        }
        else
        {
            return false;
        }
        if (!float.TryParse(line.Slice(valStart).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out bpm) || !float.IsFinite(bpm) || bpm <= 0f)
            return false;
        key = rawKey.ToString();
        return true;
    }
}
