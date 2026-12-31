using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SixtarGateMod.Loaders;
using Xunit;

namespace SixtarGateMod.Tests;

public class GameBmsNormalizerTests
{
    /// <summary>
    /// 게임 BMSConverter를 역어셈블해 확인한 규칙 그대로의 모형(GameBmsNormalizer 설명의 1~5). 게임이 던지는 곳에서 똑같이 던진다.
    /// 노트는 (초, 채널), 롱노트는 시작·끝 짝의 초.
    /// </summary>
    private sealed class GameModel
    {
        private static readonly HashSet<int> Lanes = new() { 11, 12, 18, 19, 14, 13, 15, 51, 52, 58, 59, 54, 53, 55, 56 };
        public readonly List<(double Time, int Channel)> Notes = new();
        public readonly List<(double Start, double End, int Channel)> Longs = new();
        public float BaseBpm;

        public static GameModel Parse(string content)
        {
            var m = new GameModel();
            var lines = content.Replace("\r", "").Split('\n').Where(l => l.Length > 2).ToList();
            string? Property(string key) => lines.FirstOrDefault(l => l.StartsWith("#" + key, StringComparison.Ordinal))?.Split(' ')[1];
            m.BaseBpm = float.Parse(Property("BPM")!, NumberStyles.Number, CultureInfo.InvariantCulture);

            var parsed = new List<(int Measure, int Channel, string Data)>();
            foreach (var l in lines)
            {
                var r = Regex.Match(l, @"^#(\d{3})(\d{2}):(.*)");
                if (!r.Success) continue;
                int ms = int.Parse(r.Groups[1].Value), ch = int.Parse(r.Groups[2].Value);
                if (!parsed.Any(p => p.Measure == ms && p.Channel == ch)) parsed.Add((ms, ch, r.Groups[3].Value)); // 첫 줄만 읽힘
            }

            var blocks = new List<(double Length, float Bpm)>();
            double prev = 0;
            int prevCount = 0, prevSplit = 1;
            float bpm = m.BaseBpm;
            foreach (var (ms, ch, data) in parsed.Where(p => p.Channel is 3 or 8))
                for (int i = 0; i < data.Length - 1; i += 2)
                {
                    string token = data.Substring(i, 2);
                    if (token == "00") continue;
                    double pos = ms + (double)(i / 2) / (data.Length / 2);
                    Assert.True(pos >= prev, "변속이 시간순이 아니면 게임 블록 길이가 음수가 된다");
                    // Parse 0x7EDFA5: (이번 분자×앞 분모 - 앞 분자×이번 분모)×4 를 32비트 정수로 계산한다(넘치면 예외 없이 엉뚱한 길이)
                    int split = data.Length / 2, count = i / 2 + split * ms;
                    blocks.Add((unchecked((count * prevSplit - prevCount * split) * 4) / 4.0 / (split * prevSplit), bpm));
                    (prevCount, prevSplit) = (count, split);
                    prev = pos;
                    bpm = ch == 3 ? int.Parse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                        : float.Parse(Property("BPM" + token)!, NumberStyles.Number, CultureInfo.InvariantCulture);
                }
            double Time(double pos)
            {
                double t = 0, at = 0;
                foreach (var (length, b) in blocks)
                {
                    if (pos <= at + length) return t + (pos - at) * 240.0 / b;
                    t += length * 240.0 / b;
                    at += length;
                }
                return t + (pos - at) * 240.0 / bpm;
            }

            var open = new Dictionary<int, double>();
            foreach (var (ms, ch, data) in parsed.Where(p => p.Channel is not (3 or 8)))
                for (int i = 0; i < data.Length - 1; i += 2)
                {
                    if (data.Substring(i, 2) is "00" or "0A" or "04") continue;
                    if (!Lanes.Contains(ch)) throw new KeyNotFoundException($"채널 {ch}");
                    double t = Time(ms + (double)(i / 2) / (data.Length / 2));
                    if (ch < 50) m.Notes.Add((t, ch));
                    else if (open.Remove(ch, out double start)) m.Longs.Add((start, t, ch));
                    else open[ch] = t;
                }
            m.Notes.Sort();
            m.Longs.Sort();
            return m;
        }
    }

    private static GameModel Fixed(string chart, out string? fixes) => GameModel.Parse(GameBmsNormalizer.Normalize(chart, out fixes));

    private static void Near(double expected, double actual) => Assert.InRange(actual, expected - 0.0005, expected + 0.0005);

    [Theory]
    [InlineData("#TITLE a\r\n#BPM 150\r\n#WAV01 a.wav\r\n#00111:0100\r\n#00151:0001\r\n#00251:0100\r\n")]
    [InlineData("#BPM 150\n#BPM01 180.5\n#00108:0001\n#00203:78\n#00211:01\n#00101:0A\n#00104:04\n#00102:1\n")]
    [InlineData("")]
    public void ReadableChart_IsReturnedUnchanged(string chart)
    {
        string result = GameBmsNormalizer.Normalize(chart, out var fixes);
        Assert.Null(fixes);
        Assert.Same(chart, result);
    }

    // BGM·BGA·2P 줄 하나 때문에 게임이 예외를 던지고 곡 전체가 1노트가 되던 경우
    [Theory]
    [InlineData("#00001:01", "01")]
    [InlineData("#00004:01", "04")]
    [InlineData("#00107:02", "07")]
    [InlineData("#00116:0001", "16")]
    [InlineData("#00121:0100", "21")]
    public void UnknownChannels_AreDropped(string extra, string channel)
    {
        string chart = $"#BPM 120\n{extra}\n#00111:01000100\n#00259:01\n#00359:01\n";
        Assert.Throws<KeyNotFoundException>(() => GameModel.Parse(chart));

        var m = Fixed(chart, out var fixes);

        Assert.Contains("게임이 모르는 채널 제외: " + channel, fixes);
        Assert.Equal(new[] { (2.0, 11), (3.0, 11) }, m.Notes);
        Assert.Equal(new[] { (4.0, 6.0, 59) }, m.Longs);
    }

    [Fact]
    public void Stops_PushLaterNotesAndBpmChanges()
    {
        // 정지 48 = 1/4 마디(120BPM에서 0.5초). 같은 자리 노트는 멈추기 전에 치고, 같은 자리 변속(240)이 있으면 그 BPM으로 잰다(0.25초).
        string chart = "#BPM 120\n#STOP01 48\n#BPM01 240\n#00109:01\n#00111:0101\n#00208:01\n#00209:01\n#00211:0101\n#00258:01\n#00358:01\n";
        Assert.Throws<KeyNotFoundException>(() => GameModel.Parse(chart));

        var m = Fixed(chart, out var fixes);

        Assert.Contains("정지(채널 09) 2곳", fixes);
        Assert.DoesNotContain("모르는 채널", fixes);
        Assert.Equal(4, m.Notes.Count);
        Near(2.0, m.Notes[0].Item1);
        Near(3.5, m.Notes[1].Item1);
        Near(4.5, m.Notes[2].Item1);
        Near(5.25, m.Notes[3].Item1);
        Near(4.5, m.Longs[0].Item1);
        Near(5.75, m.Longs[0].Item2);
        Assert.Equal(5.75f, BmsParser.Parse(chart.Split('\n')).MaxTime, 3); // 곡 길이 계산도 같은 시각
    }

    [Fact]
    public void ManyStops_ShiftEachNoteByEveryStopBeforeIt()
    {
        // 정지마다 1/64 마디(120BPM에서 1/32초). 같은 자리의 정지는 세지 않고 앞의 것만 모두 더해야 한다(누적 합 + 이분 탐색).
        const int measures = 40, slots = 16;
        var chart = new System.Text.StringBuilder("#BPM 120\n#STOP01 3\n");
        for (int m = 0; m < measures; m++)
            chart.Append($"#{m:D3}09:{string.Concat(Enumerable.Repeat("01", slots))}\n#{m:D3}11:{string.Concat(Enumerable.Repeat("01", slots))}\n");
        var times = Fixed(chart.ToString(), out _).Notes.Select(n => n.Time).OrderBy(t => t).ToArray();
        Assert.Equal(measures * slots, times.Length);
        for (int i = 0; i < times.Length; i++) Near(i * 2.0 / slots + i / 32.0, times[i]);
    }

    [Fact]
    public void Stops_WithoutDefinition_AreDropped()
    {
        var m = Fixed("#BPM 120\n#00109:0102\n#00111:0001\n", out var fixes);

        Assert.Contains("게임이 모르는 채널 제외: 09", fixes);
        Assert.Equal(new[] { (3.0, 11) }, m.Notes);
    }

    [Fact]
    public void Stops_InMeasuresWithCustomLength_UseFourFourUnits()
    {
        // 정지 길이는 마디 배율과 상관없이 4/4 마디의 n/192: 1마디(반 마디 = 1초) 가운데서 192 → 2초.
        var m = Fixed("#BPM 120\n#STOP01 192\n#00102:0.5\n#00109:0001\n#00111:00000001\n#00211:01\n", out _);

        Near(4.75, m.Notes[0].Item1);
        Near(5.0, m.Notes[1].Item1);
    }

    [Fact]
    public void MeasureLength_KeepsRealTimes()
    {
        // 1마디가 3/4: 2마디 첫 노트는 (1 + 0.75)×2초 = 3.5초. 게임은 02를 몰라 예외를 던졌다.
        string chart = "#BPM 120\n#00102:0.75\n#00111:000001\n#00211:01\n#00252:01\n#00302:0.5\n#00352:0001\n#00411:01\n";
        Assert.Throws<KeyNotFoundException>(() => GameModel.Parse(chart));

        var m = Fixed(chart, out var fixes);

        Assert.Contains("마디 길이(채널 02) 2곳", fixes);
        Assert.DoesNotContain("모르는 채널", fixes);
        Assert.Equal(3, m.Notes.Count);
        Near(3.0, m.Notes[0].Time);
        Near(3.5, m.Notes[1].Time);
        Near(6.5, m.Notes[2].Time);
        var hold = Assert.Single(m.Longs);
        Near(3.5, hold.Start);
        Near(6.0, hold.End);
    }

    [Fact]
    public void DuplicateLines_AreMerged()
    {
        string chart = "#BPM 120\n#00111:0100\n#00111:0001\n#00112:00\n#00112:01\n";
        Assert.Single(GameModel.Parse(chart).Notes); // 게임은 첫 줄만 읽어 3개 중 2개가 사라졌다

        var m = Fixed(chart, out var fixes);

        Assert.Contains("같은 마디·채널 줄 합침", fixes);
        Assert.Equal(new[] { (2.0, 11), (2.0, 12), (3.0, 11) }, m.Notes);
    }

    [Fact]
    public void LongNotesOutOfFileOrder_ArePairedInTime()
    {
        string chart = "#BPM 120\n#00351:01\n#00451:01\n#00151:01\n#00251:01\n";
        var m = Fixed(chart, out var fixes);
        Assert.Contains("롱노트 줄 순서", fixes);
        Assert.Equal(new[] { (2.0, 4.0, 51), (6.0, 8.0, 51) }, m.Longs);
    }

    [Theory]
    [InlineData("#BPM01 200\n#BPM 120\n#00111:01\n", 120f)]  // 게임은 첫 "#BPM…" 줄인 200을 기본 BPM으로 썼다
    [InlineData("#BPM\t120\n#00111:01\n", 120f)]
    [InlineData("#BPM  120\n#00111:01\n", 120f)]
    [InlineData("#bpm 120\n#00111:01\n", 120f)]
    [InlineData("#00111:01\n", 150f)]
    public void BaseBpmHeader_IsMadeReadable(string chart, float bpm)
    {
        var m = Fixed(chart, out var fixes);
        Assert.Contains("#BPM", fixes);
        Assert.Equal(bpm, m.BaseBpm);
        Near(240.0 / bpm, Assert.Single(m.Notes).Time);
    }

    [Theory]
    [InlineData("#BPM 120\n#BPMaa 240\n#00108:AA\n#00211:01\n")]           // 대소문자가 다른 정의
    [InlineData("#BPM 120\n#BPM01 60\n#BPM01 240\n#00108:01\n#00211:01\n")] // 두 번 정의: 나중 값
    [InlineData("#BPM 120\n#BPM01 60\n#00103:00F0\n#00108:0100\n#00211:01\n", 2.0 + 2.0 + 0.5)] // 03이 08보다 앞줄이지만 뒤 시각
    [InlineData("#BPM 120\n#BPM01 240\n#00108:01ZZ\n#00211:01\n")]         // 정의 없는 값은 무시
    [InlineData("#BPM 120\n#00103:F0\n#00103:00\n#00211:01\n#00001:01\n")] // 변속이 있는 차트를 다른 이유로 다시 쓸 때
    public void BpmChanges_AreReadInTimeOrder(string chart, double expected = 2.0 + 1.0)
    {
        var m = Fixed(chart, out var fixes);
        Assert.NotNull(fixes);
        Near(expected, Assert.Single(m.Notes).Time);
    }

    /// <summary>마디 길이·변속·BGM·중복 줄을 섞은 무작위 차트: 게임 모형이 읽은 시각이 BMS 정의대로 따로 계산한 시각과 같아야 한다.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void RandomCharts_KeepEveryNoteTime(int seed)
    {
        var rnd = new Random(seed);
        double[] lengths = { 1, 0.75, 0.5, 1.25, 0.875, 1.5, 0.6875, 2 };
        int[] divisions = { 1, 2, 3, 4, 6, 8, 12, 16, 24, 32, 48 };
        for (int round = 0; round < 40; round++)
        {
            var sb = new StringBuilder("#TITLE r\n#BPM 137.5\n#BPM01 90\n#BPM02 211.25\n#BPM03 60.5\n");
            float[] defs = { 90f, 211.25f, 60.5f };
            double pos = 0;
            var changes = new List<(double Pos, float Bpm)> { (0, 137.5f) };
            var notes = new List<(double Pos, int Channel)>();
            for (int ms = 0; ms < 20; ms++)
            {
                double length = lengths[rnd.Next(lengths.Length)];
                if (length != 1) sb.Append($"#{ms:D3}02:{length.ToString(CultureInfo.InvariantCulture)}\n");
                sb.Append($"#{ms:D3}01:0100\n");
                if (rnd.Next(3) == 0)
                {
                    int n = divisions[rnd.Next(divisions.Length)], at = rnd.Next(n), key = rnd.Next(3);
                    sb.Append($"#{ms:D3}08:").Append(string.Concat(Enumerable.Range(0, n).Select(i => i == at ? $"0{key + 1}" : "00"))).Append('\n');
                    changes.Add((pos + length * at / n, defs[key]));
                }
                foreach (int ch in new[] { 11, 12, 18, 19, 11 })
                {
                    int n = divisions[rnd.Next(divisions.Length)];
                    var hit = Enumerable.Range(0, n).Where(_ => rnd.Next(4) == 0).ToHashSet();
                    sb.Append($"#{ms:D3}{ch:D2}:").Append(string.Concat(Enumerable.Range(0, n).Select(i => hit.Contains(i) ? "01" : "00"))).Append('\n');
                    notes.AddRange(hit.Select(i => (pos + length * i / n, ch)));
                }
                pos += length;
            }
            double Time(double p)
            {
                double t = 0;
                for (int i = 0; i < changes.Count && changes[i].Pos < p; i++)
                    t += (Math.Min(p, i + 1 < changes.Count ? changes[i + 1].Pos : p) - changes[i].Pos) * 240.0 / changes[i].Bpm;
                return t;
            }
            var expected = notes.Select(n => (Ms: (long)Math.Round(Time(n.Pos) * 1000), n.Channel)).Distinct().OrderBy(x => x).ToList();

            string fixedChart = GameBmsNormalizer.Normalize(sb.ToString(), out _);
            var actual = GameModel.Parse(fixedChart).Notes.OrderBy(n => n).ToList();

            Assert.Equal(expected.Count, actual.Count);
            foreach (var perLane in expected.GroupBy(e => e.Channel))
                foreach (var (e, a) in perLane.Zip(actual.Where(a => a.Channel == perLane.Key)))
                    Assert.InRange(a.Time * 1000, e.Ms - 1.0, e.Ms + 1.0);
            // 이미 고친 차트는 다시 고치지 않고, 곡 길이 계산도 원본과 같다
            Assert.Same(fixedChart, GameBmsNormalizer.Normalize(fixedChart, out var again));
            Assert.Null(again);
            Assert.Equal(BmsParser.Parse(sb.ToString().AsSpan()).MaxTime, BmsParser.Parse(fixedChart.AsSpan()).MaxTime, 2);
        }
    }

    // ---- v2.11.51: 게임은 줄을 다듬지 않고 ^#(\d{3})(\d{2}):(.*) 로 읽는다(ParseList 0x7ED6B0) ----

    [Theory]
    [InlineData("#BPM 120\n#00111:0100  \n#00211:01\n")]             // 끝 빈칸 2개: "01","00","  " 세 칸으로 읽혀 유령 노트·박자 어긋남
    [InlineData("#BPM 120\n#00111:0100\t\t\n#00211:01\n")]
    [InlineData("#BPM 120\n  #00111:0100\n#00211:01\n")]             // 들여쓴 줄: 게임이 통째로 무시
    [InlineData("#BPM 120\n#00111: 0100\n#00211:01\n")]              // 콜론 뒤 빈칸
    [InlineData("#BPM 120\n#00111:0100 // 메모\n#00211:01\n")]       // 값 뒤 메모
    [InlineData("#BPM 120\n#00111:01\n#00211:01\n#\uFF10\uFF10\uFF1111:01\n")] // 전각 숫자: \d에는 걸리고 int.Parse에서 예외
    public void Whitespace_DoesNotShiftOrDropNotes(string chart)
    {
        var m = Fixed(chart, out var fixes);
        Assert.NotNull(fixes);
        Assert.Equal(new[] { (2.0, 11), (4.0, 11) }, m.Notes);
        Assert.Equal(4.0, BmsParser.Parse(chart.AsSpan()).MaxTime, 3);
    }

    [Fact]
    public void Whitespace_AfterBpmChange_IsNotReadAsUndefinedBpm()
    {
        string chart = "#BPM 120\n#BPM01 240\n#00108:01  \n#00211:01\n";
        Assert.ThrowsAny<Exception>(() => GameModel.Parse(chart)); // "#BPM  " 정의를 찾다가 예외 → 곡 전체 1노트
        Near(3.0, Assert.Single(Fixed(chart, out _).Notes).Time);
    }

    [Theory]
    [InlineData("#BPM\n#BPM 120\n#00111:01\n")]
    [InlineData("#BPM:120\n#BPM 120\n#00111:01\n")]
    public void BpmHeaderWithoutValue_BeforeRealOne(string chart)
    {
        Assert.ThrowsAny<Exception>(() => GameModel.Parse(chart));
        var m = Fixed(chart, out _);
        Assert.Equal(120f, m.BaseBpm);
        Near(2.0, Assert.Single(m.Notes).Time);
    }

    [Fact]
    public void LastMeasure_KeepsNotesAfterItsStart()
    {
        var m = Fixed("#BPM 120\n#00001:01\n#99911:0101\n", out var fixes);
        Assert.DoesNotContain("넘는", fixes);
        Assert.Equal(2, m.Notes.Count);
    }

    /// <summary>
    /// 게임은 변속 사이 길이를 (칸 수×칸 수×4×마디 수)인 32비트 정수로 구한다. 딱 떨어지지 않는 마디 길이 때문에 칸 수가 상한이면
    /// 변속 두 개가 57마디만 떨어져도 넘쳐서 길이가 음수가 되고 그 뒤 시각이 모두 망가진다.
    /// </summary>
    [Fact]
    public void FarApartBpmChangesAtOddPositions_DoNotOverflowGameArithmetic()
    {
        string chart = "#BPM 120\n#BPM01 180\n#BPM02 90\n#00002:0.70710678\n#00508:01\n#00602:0.61803399\n#20008:02\n#30011:01\n";
        var m = Fixed(chart, out _);
        Assert.InRange(Assert.Single(m.Notes).Time, BmsParser.Parse(chart.AsSpan()).MaxTime - 0.005, BmsParser.Parse(chart.AsSpan()).MaxTime + 0.005);
    }

    /// <summary>들여쓰기·콜론 뒤 빈칸·끝 빈칸·메모를 아무 데나 넣어도, 깨끗한 차트와 같은 노트·같은 곡 길이가 나와야 한다(변환기 포함).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RandomWhitespace_GivesSameNotesAsCleanChart(bool sxtg)
    {
        var rnd = new Random(51);
        int[] channels = sxtg ? new[] { 16, 11, 12, 13, 18, 8 } : new[] { 11, 12, 19, 51, 59, 8 };
        for (int round = 0; round < 300; round++)
        {
            var clean = new StringBuilder("#BPM 150\n#BPM01 75\n");
            var messy = new StringBuilder("#BPM 150\n#BPM01 75\n");
            for (int ms = 0; ms < 6; ms++)
                foreach (int ch in channels)
                {
                    string data = string.Concat(Enumerable.Range(0, rnd.Next(1, 9)).Select(_ => rnd.Next(3) > 0 ? "00" : ch == 8 || !sxtg ? "01" : "0" + rnd.Next(1, 6)));
                    string line = $"#{ms:D3}{ch:D2}:";
                    clean.Append(line).Append(data).Append('\n');
                    string lead = rnd.Next(8) == 0 ? "  " : "", gap = rnd.Next(8) == 0 ? " " : "";
                    string tail = rnd.Next(8) switch { 0 => " ", 1 => "  ", 2 => "\t\t\t", 3 => " ;01 메모", _ => "" };
                    messy.Append(lead).Append(line).Append(gap).Append(data).Append(tail).Append('\n');
                }
            string Prepare(string c) => GameBmsNormalizer.Normalize(SxtgBmsConverter.IsSxtgFormat(c) ? SxtgBmsConverter.Convert(c, out _) : c, out _);
            var a = GameModel.Parse(Prepare(clean.ToString()));
            var b = GameModel.Parse(Prepare(messy.ToString()));
            Assert.Equal(a.Notes, b.Notes);
            Assert.Equal(a.Longs, b.Longs);
            Assert.Equal(BmsParser.Parse(clean.ToString().AsSpan()).MaxTime, BmsParser.Parse(messy.ToString().AsSpan()).MaxTime);
        }
    }

    /// <summary>깨진 차트를 넣어도 예외 없이, 게임 모형이 거부하지 않는 차트가 나와야 한다.</summary>
    [Fact]
    public void BrokenCharts_NeverThrow_AndStayReadable()
    {
        var rnd = new Random(20261212);
        string[] pieces = { "#", "BPM", "bpm", "01", "00", "0A", "ZZ", " ", "\t", ":", "#BPM", "#BPM01", "150", "-5", "0", "1e3", "NaN", "0.75", "999", "001", "02", "03", "08",
            "11", "16", "51", "59", "\r\n", "\n", "\n", "#00102:", "#00111:", "#99951:", "#00108:", "#00103:", "#99902:1000", "가", "１", "*" };
        for (int i = 0; i < 4000; i++)
        {
            var sb = new StringBuilder();
            for (int n = rnd.Next(60); n >= 0; n--) sb.Append(pieces[rnd.Next(pieces.Length)]);
            string chart = sb.ToString();
            string result = GameBmsNormalizer.Normalize(chart, out var fixes);
            if (chart.Length == 0) continue;
            var ex = Record.Exception(() => GameModel.Parse(result));
            Assert.True(ex == null, $"{ex?.GetType().Name}: {ex?.Message}\n고침: {fixes}\n입력: {chart}\n결과: {result}");
        }
    }

    [Fact]
    public void Headers_AndNonChartLines_AreKept()
    {
        string chart = "#TITLE 제목\n*---- HEADER\n#BPM 120\n#WAV01 a.ogg\n#00001:01\n#00111:01\n";
        string result = GameBmsNormalizer.Normalize(chart, out _);
        Assert.Contains("#TITLE 제목\n*---- HEADER\n#WAV01 a.ogg\n#BPM 120\n", result);
        Assert.DoesNotContain("#00001:", result);
    }

    [Fact]
    public void LongNote5xSlotCollision_CancelsPairInsteadOfFlippingParity()
    {
        // 같은 자리(0길이)에 겹치는 51 마커 2개(중복 줄) + 뒤의 정상 롱노트(0.5~0.75) → 짝수 패리티 유지
        string chart = "#BPM 120\n#00102:1\n#00151:01000101\n#00151:01000000\n";
        string result = GameBmsNormalizer.Normalize(chart, out _);
        var model = GameModel.Parse(result);
        Assert.Single(model.Longs);
        Assert.Equal(51, model.Longs[0].Channel);
    }

    [Fact]
    public void TinyPositiveBpm_ClampsToMinimumInsteadOfZero()
    {
        string chart = "#BPM 0.0000001\n#BPM01 1e-8\n#00108:01\n#00111:01\n";
        string result = GameBmsNormalizer.Normalize(chart, out _);
        Assert.Contains("#BPM 0.1\n", result);
        Assert.DoesNotContain("#BPM 0\n", result);
        Assert.DoesNotContain(" 0\n", result);
        // 멱등성: 다시 Normalize해도 동일하게 유지
        Assert.Equal(result, GameBmsNormalizer.Normalize(result, out _));
        var model = GameModel.Parse(result);
        Assert.Single(model.Notes);
    }

    [Fact]
    public void ReadBpmHeader_IgnoresNonAlphaNumExtendedKey()
    {
        // #BPM-+ 120 같은 비영숫자 확장 키는 정의 사전에 들어가지 않고 채널 08 참조 시 정의 없음으로 처리되어야 한다.
        string chart = "#BPM 120\n#BPM-+ 240\n#00108:01\n#00111:01\n";
        string result = GameBmsNormalizer.Normalize(chart, out var fixes);
        Assert.NotNull(fixes);
        Assert.DoesNotContain("#BPM-+", result);
        var model = GameModel.Parse(result);
        Assert.Single(model.Notes);
    }

    [Fact]
    public void SingleDigitMeasureLength_ReportsScaleConversionReason()
    {
        // 한 글자 채널 02(#00002:2)도 실제 마디 길이를 바꾸므로 로그 사유가 "모양 정리"로 빠지지 않아야 한다.
        string chart = "#BPM 120\n#00002:2\n#00111:01\n";
        var model = Fixed(chart, out var fixes);
        Assert.Contains("마디 길이(채널 02) 1곳", fixes);
        Near(4.0, Assert.Single(model.Notes).Time);
    }

    [Fact]
    public void DenseEmptySlotsInBpmAndStop_NormalizeCorrectlyAndCancelZeroLengthLongPair()
    {
        // "00" 빈칸이 많은 BPM(08)·STOP(09) 줄과 같은 자리 5x 롱노트 상쇄(AllZero) 경로 검증
        string chart = "#BPM 120\n#BPM01 180\n#STOP01 48\n"
            + "#00108:00000000000000000100000000000000\n"
            + "#00109:00000000000000000100000000000000\n"
            + "#00251:01\n#00251:01\n"
            + "#00211:01\n";
        string result = GameBmsNormalizer.Normalize(chart, out var fixes);
        Assert.NotNull(fixes);
        Assert.DoesNotContain("#00251:", result);
        Assert.Equal(result, GameBmsNormalizer.Normalize(result, out _));
        var model = GameModel.Parse(result);
        Assert.Single(model.Notes);
    }
}
