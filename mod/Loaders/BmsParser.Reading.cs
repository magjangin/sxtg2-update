using System;
using System.Collections.Generic;
using System.Globalization;

namespace SixtarGateMod.Loaders;

// 채보 글 읽기: 헤더(#BPM·#WAV·#STOP·#TITLE …)를 먼저 모두 읽고, 그 자릿수로 마디 데이터를 자른다.
public static partial class BmsParser
{
    private const int NativeLane = 8;
    private const int GateLane = 7;

    private sealed class Header
    {
        public float BaseBpm;
        public int Width = 2; // 노트 값 자릿수. #WAV001처럼 3글자 정의가 있으면 3
        public bool IsNativeChart;
        public string Title = "";
        public string Artist = "";
        public Dictionary<string, float>? ExtBpms;
        public Dictionary<string, double>? StopUnits;
        private bool _twoCharBpm, _threeCharBpm, _twoCharStop, _threeCharStop;

        public bool OnlyTwoCharBpm => _twoCharBpm && !_threeCharBpm;
        public bool OnlyTwoCharStop => _twoCharStop && !_threeCharStop;

        public void NoteBpmKey(int length)
        {
            _twoCharBpm |= length == 2;
            _threeCharBpm |= length == 3;
        }

        public void NoteStopKey(int length)
        {
            _twoCharStop |= length == 2;
            _threeCharStop |= length == 3;
        }
    }

    private sealed class Events
    {
        // 레인 0..6: sxtg2 16/11/12/13/14/15/18, 레인 7: OPEN, 레인 8: 게임 네이티브 전용 채널(19, 51~59).
        // 각 항목은 (마디, 마디 내 비율, 등장 순번, 타입): 타입 1 일반/마커, 2/4 롱 시작, 3/5 롱 끝.
        public readonly List<(int Measure, double Frac, int Seq, int Type)>?[] NotesByLane = new List<(int, double, int, int)>?[NativeLane + 1];
        public Dictionary<int, double>? MeasureScales;
        public List<(int Measure, double Frac, int Seq, float Bpm)>? Bpms;
        public List<(int Measure, double Frac, int Seq, double Units)>? Stops;
        public int MaxMeasure;
        private int _seq;

        public void AddNote(int lane, int measure, double frac, int type)
            => (NotesByLane[lane] ??= new List<(int, double, int, int)>()).Add((measure, frac, _seq++, type));

        public void AddBpm(int measure, double frac, float bpm)
            => (Bpms ??= new List<(int, double, int, float)>()).Add((measure, frac, _seq++, bpm));

        public void AddStop(int measure, double frac, double units)
            => (Stops ??= new List<(int, double, int, double)>()).Add((measure, frac, _seq++, units));
    }

    /// <summary>다음 줄을 앞뒤 공백 없이 준다. 문자열을 만들지 않으므로 곡 목록을 읽을 때 줄마다 할당이 없다.</summary>
    private static bool NextLine(ReadOnlySpan<char> content, ref int pos, out ReadOnlySpan<char> line)
    {
        line = default;
        if (pos > content.Length) return false;
        var rest = content.Slice(pos);
        int nl = rest.IndexOf('\n');
        line = (nl < 0 ? rest : rest.Slice(0, nl)).Trim();
        pos = nl < 0 ? content.Length + 1 : pos + nl + 1;
        return true;
    }

    private static Header ReadHeader(ReadOnlySpan<char> content)
    {
        var header = new Header();
        bool hasNativeChannel = false;
        int pos = 0;
        while (NextLine(content, ref pos, out var line))
        {
            if (line.Length <= 1 || line[0] != '#') continue;
            if (IsDataLine(line))
            {
                var ch = line.Slice(4, 2);
                hasNativeChannel |= IsNativeNoteChannel(ch) || ch.Equals("50", StringComparison.Ordinal);
            }
            ReadDefinition(line, header);
            ReadSongInfo(line, header);
        }
        if (header.BaseBpm <= 0f) header.BaseBpm = DefaultBpm;
        header.IsNativeChart = hasNativeChannel && SxtgBmsConverter.IsNativeChart(content, header.Width);
        return header;
    }

    private static void ReadDefinition(ReadOnlySpan<char> line, Header header)
    {
        if (header.BaseBpm <= 0f && TryParseBpm(line, out float parsedBpm))
            header.BaseBpm = parsedBpm;
        else if (TryParseExtendedBpm(line, out string extKey, out float extVal))
            (header.ExtBpms ??= new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase))[extKey] = extVal;

        if (header.Width == 2 && line.Length >= 7 && line.StartsWith("#WAV", StringComparison.OrdinalIgnoreCase)
            && FirstTokenLength(line) == 7
            && IsAlphaNum(line[4]) && IsAlphaNum(line[5]) && IsAlphaNum(line[6])
            && !SxtgBmsConverter.IsWavCommand(line))
            header.Width = 3;

        header.NoteBpmKey(SxtgBmsConverter.BpmKeyLength(line));
        int stopKeyLength = SxtgBmsConverter.StopKeyLength(line);
        header.NoteStopKey(stopKeyLength);
        if (stopKeyLength > 0 && SxtgBmsConverter.TryParseStopDefinition(line, out string stopKey, out double units))
            (header.StopUnits ??= new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase))[stopKey] = units;
    }

    private static void ReadSongInfo(ReadOnlySpan<char> line, Header header)
    {
        if (header.Title.Length == 0 && TryReadText(line, "#TITLE", out string title))
            header.Title = title;
        else if (header.Artist.Length == 0 && TryReadText(line, "#ARTIST", out string artist))
            header.Artist = artist;
    }

    /// <summary>"#TITLE 값"의 값. 깨진 글자(U+FFFD)가 남은 값은 쓰지 않는다.</summary>
    private static bool TryReadText(ReadOnlySpan<char> line, string key, out string text)
    {
        text = "";
        if (line.Length <= key.Length || !line.StartsWith(key, StringComparison.OrdinalIgnoreCase)
            || line[key.Length] is not (' ' or '\t' or '\u3000'))
            return false;
        var value = line.Slice(key.Length).Trim();
        if (value.Length == 0 || value.IndexOf(Replacement) >= 0) return false;
        text = TrackInfoParser.NormalizeMetadataText(value.ToString());
        return true;
    }

    private static Events ReadEvents(ReadOnlySpan<char> content, Header header)
    {
        var events = new Events();
        int pos = 0;
        while (NextLine(content, ref pos, out var line))
        {
            if (!IsDataLine(line)) continue;
            int measure = (line[1] - '0') * 100 + (line[2] - '0') * 10 + (line[3] - '0');
            if (measure > events.MaxMeasure) events.MaxMeasure = measure;
            var ch = line.Slice(4, 2);
            var data = SxtgBmsConverter.DataPart(line);

            if (ch.Equals("02", StringComparison.Ordinal))
                ReadMeasureScale(events, measure, data);
            else if (ch.Equals("03", StringComparison.Ordinal))
                ReadHexBpms(events, header, measure, data);
            else if (ch.Equals("08", StringComparison.Ordinal))
                ReadExtendedBpms(events, header, measure, data);
            else if (ch.Equals("09", StringComparison.Ordinal))
                ReadStops(events, header, measure, data);
            else
                ReadNotes(events, header, measure, ch, data);
        }
        return events;
    }

    // 채널 02: 마디 길이 배율 (비정상적인 초대형 scale로 float Overflow가 나는 것을 막기 위해 상한 1000 적용)
    private static void ReadMeasureScale(Events events, int measure, ReadOnlySpan<char> data)
    {
        if (double.TryParse(data, NumberStyles.Float, CultureInfo.InvariantCulture, out double scale)
            && double.IsFinite(scale) && scale > 0.0 && scale <= 1000.0)
            (events.MeasureScales ??= new Dictionary<int, double>())[measure] = scale;
    }

    /// <summary>i번째 값의 뒤 두 글자. 3글자 폭이면 앞 글자가 0일 때만 값으로 본다("00"은 빈칸).</summary>
    private static bool TryReadToken(ReadOnlySpan<char> data, int index, int width, out ReadOnlySpan<char> token)
    {
        int at = index * width;
        token = default;
        if (width == 3 && data[at++] != '0') return false;
        token = data.Slice(at, 2);
        return token[0] != '0' || token[1] != '0';
    }

    // 채널 03 (16진수 BPM)
    private static void ReadHexBpms(Events events, Header header, int measure, ReadOnlySpan<char> data)
    {
        int width = header.Width == 3 ? SxtgBmsConverter.BpmTokenWidth(true, data.Length, header.OnlyTwoCharBpm) : header.Width;
        int count = data.Length / width;
        for (int i = 0; i < count; i++)
        {
            if (TryReadToken(data, i, width, out var token)
                && int.TryParse(token, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int bpm) && bpm > 0)
                events.AddBpm(measure, (double)i / count, bpm);
        }
    }

    // 채널 08 (#BPMxx 참조)
    private static void ReadExtendedBpms(Events events, Header header, int measure, ReadOnlySpan<char> data)
    {
        if (header.ExtBpms == null) return;
        int width = header.Width == 3 ? SxtgBmsConverter.BpmTokenWidth(false, data.Length, header.OnlyTwoCharBpm) : header.Width;
        int count = data.Length / width;
        for (int i = 0; i < count; i++)
        {
            if (TryReadToken(data, i, width, out var token) && header.ExtBpms.TryGetValue(token.ToString(), out float bpm) && bpm > 0f)
                events.AddBpm(measure, (double)i / count, bpm);
        }
    }

    // 채널 09 (#STOPxx 참조)
    private static void ReadStops(Events events, Header header, int measure, ReadOnlySpan<char> data)
    {
        if (header.StopUnits == null) return;
        int width = header.Width == 3 ? SxtgBmsConverter.BpmTokenWidth(false, data.Length, header.OnlyTwoCharStop) : header.Width;
        int count = data.Length / width;
        for (int i = 0; i < count; i++)
        {
            if (TryReadToken(data, i, width, out var token) && header.StopUnits.TryGetValue(token.ToString(), out double units))
                events.AddStop(measure, (double)i / count, units);
        }
    }

    private static void ReadNotes(Events events, Header header, int measure, ReadOnlySpan<char> ch, ReadOnlySpan<char> data)
    {
        int lane = LaneIndexOf(ch);
        bool nativeOnly = header.IsNativeChart && IsNativeNoteChannel(ch);
        // 게임 형식에는 채널 16이 없다(GameBmsNormalizer가 빼는 줄): 곡 길이에도 넣지 않는다(v2.11.48)
        if ((lane < 0 && !nativeOnly) || (header.IsNativeChart && lane == 0)) return;

        int count = data.Length / header.Width;
        for (int i = 0; i < count; i++)
        {
            if (!TryReadToken(data, i, header.Width, out var token)) continue;
            // 게임 변환기는 0A와 04도 무시한다(CreateMarkers 0x7ED030): 곡 길이에 넣지 않는다(v2.11.48)
            if (header.IsNativeChart && token[0] == '0' && token[1] is 'A' or '4') continue;

            double frac = (double)i / count;
            // 게임 네이티브 채널(19, 51~59): 00이 아닌 모든 마커가 노트 시작/끝 시각을 나타냄
            if (nativeOnly)
            {
                events.AddNote(NativeLane, measure, frac, 1);
                continue;
            }
            // 01~05가 아닌 값(게임 네이티브 BMS의 1A, ZZ 같은 일반 WAV 키)은 일반 노트로 본다
            int type = !header.IsNativeChart && token[0] == '0' && token[1] is >= '1' and <= '5' ? token[1] - '0' : 1;
            events.AddNote(type >= 4 ? GateLane : lane, measure, frac, type);
        }
    }
}
