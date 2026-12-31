using SixtarGateMod.Loaders;
using Xunit;

namespace SixtarGateMod.Tests;

public class SxtgBmsConverterTests
{
    [Fact]
    public void Convert_ReportsOrphanLongNotes()
    {
        // 16: 짝 맞음 / 11: 시작이 두 번 / 12: 끝만 / 13: 시작만 / 18: OPEN 시작만
        string chart = "#BPM 120\n#00116:0203\n#00111:0202\n#00211:03\n#00312:03\n#00413:02\n#00518:04\n";
        string converted = SxtgBmsConverter.Convert(chart, out int notes, out var orphans);

        Assert.Equal(4, notes);
        Assert.Equal(new[] { "1마디 채널 11 시작", "3마디 채널 12 끝", "4마디 채널 13 시작", "5마디 OPEN 시작" }, orphans.OrderBy(o => o));
        Assert.Equal(converted, SxtgBmsConverter.Convert(chart, out _));
        SxtgBmsConverter.Convert("#BPM 120\n#00116:0203\n", out _, out var none);
        Assert.Empty(none);
    }

    // v2.11.48: BMSC에서 7번 키(19)나 롱노트 채널(5x)에 실수로 찍은 줄 하나 때문에 sxtg2 차트 전체를 게임 형식으로 읽던 경우
    [Theory]
    [InlineData("#00119:00000000")] // 값이 전부 00
    [InlineData("#00119:0100")]
    [InlineData("#00151:0001")]
    [InlineData("#00950:01")]
    public void StrayNativeChannel_DoesNotFlipSxtgChart(string stray)
    {
        const string Clean = "#BPM 120\n#00116:01\n#00111:0200\n#00112:0001\n#00211:0300\n";
        string chart = Clean + stray + "\n";

        Assert.True(SxtgBmsConverter.IsSxtgFormat(chart));
        Assert.Equal(SxtgBmsConverter.Convert(Clean, out int expected).TrimEnd(), SxtgBmsConverter.Convert(chart, out int notes).TrimEnd());
        Assert.Equal(expected, notes);
        Assert.Equal(BmsParser.Parse(Clean.AsSpan()), BmsParser.Parse(chart.AsSpan()));
    }

    // 게임 형식(19·5x에 값이 있고 16이 없음)과 일반 7키 BMS(16과 19가 함께, 값은 키음 번호)의 판정은 그대로
    [Theory]
    [InlineData("#BPM 120\n#00111:01\n#00119:01\n")]
    [InlineData("#BPM 120\n#00111:02\n#00152:0101\n")]
    [InlineData("#BPM 120\n#00116:1A\n#00111:2B\n#00119:3C\n")]
    public void NativeAndOrdinaryBms_StayNative(string chart)
    {
        Assert.True(SxtgBmsConverter.IsNativeChart(chart));
        Assert.False(SxtgBmsConverter.IsSxtgFormat(chart));
    }

    [Fact]
    public void StrayNativeChannel_IsIgnoredInThreeCharCharts()
    {
        const string Clean = "#BPM 120\n#WAV001 a\n#00116:001\n#00111:002000\n#00211:003000\n";
        string chart = Clean + "#00919:001\n";
        Assert.Equal(BmsParser.Parse(Clean.AsSpan()), BmsParser.Parse(chart.AsSpan()));
        string normalized = SxtgBmsConverter.NormalizeValueWidth(chart, out bool changed);
        Assert.True(changed);
        Assert.True(SxtgBmsConverter.IsSxtgFormat(normalized));
    }

    [Fact]
    public void IsSxtgFormat_DetectsChannel16()
    {
        string bms = "#BPM 160\n#00116:0100\n";
        Assert.True(SxtgBmsConverter.IsSxtgFormat(bms));
    }

    [Fact]
    public void IsSxtgFormat_FalseForStandardGameBms()
    {
        string bms = "#BPM 160\n#00119:0100\n#00251:0101\n";
        Assert.False(SxtgBmsConverter.IsSxtgFormat(bms));
    }

    [Fact]
    public void IsSxtgFormat_DetectsSxtgLongNotesWithCrlf()
    {
        string bms = "#BPM 160\r\n#00111:02000300\r\n#00114:0005\r\n";
        Assert.True(SxtgBmsConverter.IsSxtgFormat(bms));
    }

    [Fact]
    public void Convert_MapsShortNotesToGameChannels()
    {
        // sxtg2: 16(LL)->11, 11(L)->12, 12(R)->18, 13(RR)->19, 14(LT)->13, 15(RT)->15, 18(GATE)->14
        string sxtg = "#BPM 150\n#00116:0100\n#00111:0100\n#00112:0100\n#00113:0100\n#00114:0100\n#00115:0100\n#00118:0100\n";

        string converted = SxtgBmsConverter.Convert(sxtg, out int notes);

        Assert.Equal(7, notes);
        Assert.Contains("#00111:0100", converted);
        Assert.Contains("#00112:0100", converted);
        Assert.Contains("#00118:0100", converted);
        Assert.Contains("#00119:0100", converted);
        Assert.Contains("#00113:0100", converted);
        Assert.Contains("#00115:0100", converted);
        Assert.Contains("#00114:0100", converted);
    }

    [Fact]
    public void Convert_MapsLongNoteStartAndEndTo5xChannel()
    {
        // sxtg2 channel 16 (LL -> 11, long -> 51), value 02 (start) & 03 (end)
        string sxtg = "#BPM 120\n#00116:02000300\n";

        string converted = SxtgBmsConverter.Convert(sxtg, out int notes);

        Assert.Equal(2, notes);
        Assert.Contains("#00151:01000100", converted);
    }

    [Fact]
    public void Convert_LimitsMaxResolution()
    {
        // 같은 (마디 001, 대상 채널 11 <- 16)에 서로소 분모 7, 11, 13, 17(LCM=17,017 > 3072)이 모여도 MaxResolution(3072)을 넘지 않음
        string sxtg =
            "#00116:01" + new string('0', 6 * 2) + "\n" +
            "#00116:01" + new string('0', 10 * 2) + "\n" +
            "#00116:01" + new string('0', 12 * 2) + "\n" +
            "#00116:01" + new string('0', 16 * 2) + "\n";
        string converted = SxtgBmsConverter.Convert(sxtg, out int notes);
        Assert.Equal(4, notes);
        string? ch11 = converted.Split('\n').FirstOrDefault(l => l.StartsWith("#00111:"));
        Assert.NotNull(ch11);
        Assert.Equal(3072 * 2, ch11!.Substring("#00111:".Length).Length);
    }

    [Fact]
    public void Convert_LcmOverflow_FallsBackToMaxResolution()
    {
        // 같은 (마디, 대상 채널 56)에서 LCM이 1,000,000을 넘어도 이전 값 a(2002)로 주저앉지 않고 MaxResolution(3072)을 사용
        // 시간순 04/05 짝: line3(0.0 04, ~0.001 05) + line1(0.5 04) + line2(~0.999 05)
        string line2 = "#00112:" + new string('0', 2000) + "05";   // length 1001 -> LCM(2, 1001) = 2002
        string line3 = "#00113:0405" + new string('0', 2002);       // length 1003 -> LCM(2002, 1003) > 1,000,000 -> MaxResolution(3072)
        string sxtg = $"#00111:0004\n{line2}\n{line3}\n";

        string converted = SxtgBmsConverter.Convert(sxtg, out int notes);

        Assert.Equal(4, notes);
        string? ch56 = converted.Split('\n').FirstOrDefault(l => l.StartsWith("#00156:"));
        Assert.NotNull(ch56);
        string data = ch56!.Substring("#00156:".Length);
        Assert.Equal(3072 * 2, data.Length);
        // 0.5 지점 노트(line1)가 정확히 3072 / 2 = 1536번 슬롯에 배치되는지 확인
        Assert.Equal("01", data.Substring(1536 * 2, 2));
    }

    [Fact]
    public void Convert_BackToBackOpenGates_KeepBothInAnyLineOrder()
    {
        // 2마디 첫 박자에 앞 게이트가 닫히고(채널 13) 다른 채널(11)에서 다음 게이트가 열린다: 맞닿은 두 게이트는 한 줄(56)에서 1~3마디로 이어진다
        string startFirst = SxtgBmsConverter.Convert("#BPM 120\n#00113:04\n#00211:04\n#00213:05\n#00311:05\n", out int notes, out var orphans);
        string endFirst = SxtgBmsConverter.Convert("#BPM 120\n#00113:04\n#00213:05\n#00211:04\n#00311:05\n", out _, out _);

        Assert.Empty(orphans);
        Assert.Equal(4, notes);
        Assert.Equal(endFirst, startFirst);
        Assert.Contains("#00156:01", startFirst);
        Assert.Contains("#00356:01", startFirst);
    }

    [Fact]
    public void NormalizeValueWidth_RewritesThreeCharWavAndData()
    {
        string sxtg3 = "#WAV001 note.wav\n#WAV010 bgm.ogg\n#00116:001000002003\n";

        string normalized = SxtgBmsConverter.NormalizeValueWidth(sxtg3, out bool changed);

        Assert.True(changed);
        Assert.Contains("#WAV01 note.wav", normalized);
        Assert.Contains("#WAV10 bgm.ogg", normalized);
        Assert.Contains("#00116:01000203", normalized);
    }

    [Fact]
    public void NormalizeValueWidth_PreservesMeasureLengthChannel02()
    {
        string sxtg3 = "#WAV001 note.wav\n#00102:0.5\n#00202:1.5\n#00116:001000\n";

        string normalized = SxtgBmsConverter.NormalizeValueWidth(sxtg3, out bool changed);

        Assert.True(changed);
        Assert.Contains("#00102:0.5", normalized);
        Assert.Contains("#00202:1.5", normalized);
        Assert.Contains("#00116:0100", normalized);
    }

    [Fact]
    public void IsSxtgFormat_DetectsOpenStartValue04()
    {
        string bms = "#BPM 160\n#00111:0400\n";
        Assert.True(SxtgBmsConverter.IsSxtgFormat(bms));
    }

    [Fact]
    public void Convert_MapsOpenNotesToChannel56AndMergesResolutions()
    {
        // 레인 11(2분할 0.5)에 04(OPEN 시작), 레인 12(4분할 0.75)에 05(OPEN 끝) → 채널 56에 LCM=4로 병합
        string sxtg = "#BPM 150\n#00111:0004\n#00112:00000005\n";

        string converted = SxtgBmsConverter.Convert(sxtg, out int notes);

        Assert.Equal(2, notes);
        Assert.Contains("#00156:00000101", converted);
    }

    [Fact]
    public void Convert_UnicodeDigitsDoNotThrowFormatException()
    {
        string sxtg = "#BPM 120\n#００１16:0100\n#00116:0100\n";
        string converted = SxtgBmsConverter.Convert(sxtg, out int notes);
        Assert.Equal(1, notes);
        Assert.Contains("#００１16:0100", converted);
        Assert.Contains("#00111:0100", converted);
    }

    [Fact]
    public void NormalizeValueWidth_IgnoresWavCmdAndPreservesShortData()
    {
        string standard = "#WAVCMD 01 128\n#00116:0100\n";
        Assert.Equal(standard, SxtgBmsConverter.NormalizeValueWidth(standard, out bool changedStd));
        Assert.False(changedStd);

        string sxtg3 = "#WAV001 note.wav\n#WAV100 skip.wav\n#00103:78\n#00116:100001\n";
        string normalized = SxtgBmsConverter.NormalizeValueWidth(sxtg3, out bool changed3);
        Assert.True(changed3);
        Assert.Contains("#WAV01 note.wav", normalized);
        Assert.Contains("#WAV100 skip.wav", normalized);
        Assert.Contains("#00103:78", normalized);       // 3자리 미만은 빈 값(#00103:)으로 망가지지 않고 보존
        Assert.Contains("#00116:0001", normalized);     // 선행 '0'이 없는 100 -> 00, 001 -> 01
    }

    [Fact]
    public void IsSxtgFormat_ReturnsFalseWhenNativeChannelsCoexist()
    {
        // 채널 16이 없거나, 있어도 값이 sxtg2의 01~05가 아니면 게임 형식 쪽(16과 01~05만 쓰는 차트는 StrayNativeChannel_… 참고, v2.11.48)
        Assert.False(SxtgBmsConverter.IsSxtgFormat("#BPM 160\n#00111:0200\n#00251:0100\n"));
        Assert.False(SxtgBmsConverter.IsSxtgFormat("#BPM 160\n#00116:0700\n#00251:0100\n"));
    }

    [Fact]
    public void Convert_PreservesNonMappedChannelsAndHeaders()
    {
        string sxtg = "#TITLE Hello\n#00101:AA00\n#00103:78\n#00116:0100\n";
        string converted = SxtgBmsConverter.Convert(sxtg, out int notes);
        Assert.Equal(1, notes);
        Assert.Contains("#TITLE Hello", converted);
        Assert.Contains("#00101:AA00", converted);
        Assert.Contains("#00103:78", converted);
    }

    [Fact]
    public void Convert_StripsEmptySxtgChannel16Lines_AndNormalizePreservesTwoCharBpmLines()
    {
        string sxtg = "#BPM 120\n#00116:\n#00216:0100\n";
        string converted = SxtgBmsConverter.Convert(sxtg, out int notes);
        Assert.Equal(1, notes);
        Assert.DoesNotContain("#00116:", converted);
        Assert.Contains("#00211:0100", converted);

        string sxtg3 = "#WAV001 note.wav\n#00103:78F0\n#00116:001000\n";
        string normalized = SxtgBmsConverter.NormalizeValueWidth(sxtg3, out bool changed);
        Assert.True(changed);
        Assert.Contains("#00103:78F0", normalized);
        Assert.Contains("#00116:0100", normalized);
    }

    [Fact]
    public void Convert_LongOpenPairs_IgnoreStrayDuplicatesUnclosedAndChannel17()
    {
        // 짝 없는 03/05, 이미 열린 상태에서 중복 02/04, 닫히지 않은 02/04, 17번 채널은 모두 무시돼야 함
        string sxtg = "#BPM 120\n"
            + "#00116:03020200\n" // 03(홀로 끝), 02(시작), 02(중복 시작) -> 02 하나만 열리고 미종료로 버려짐
            + "#00111:05040405\n" // 05(홀로 끝), 04(시작), 04(중복 시작 무시), 05(끝) -> 유효 쌍 1개(2노트)
            + "#00117:0100\n";    // 17번 채널 제외
        string converted = SxtgBmsConverter.Convert(sxtg, out int notes);
        Assert.Equal(2, notes);
        Assert.DoesNotContain("#00151:", converted);
        Assert.Contains("#00156:00010001", converted);
    }

    [Fact]
    public void NormalizeValueWidth_RewritesBpm3CharHeadersAndChannel03()
    {
        // 2로 나눠떨어지지 않는 03 줄만 3자리로 본다. 짝수 길이는 규격대로 2자리(16진)다.
        string sxtg3 = "#WAV001 hit.wav\n#BPM00A 200\n#00103:0000F0000\n#00108:00000A\n#00116:001000\n";
        string normalized = SxtgBmsConverter.NormalizeValueWidth(sxtg3, out bool changed);
        Assert.True(changed);
        Assert.Contains("#BPM0A 200", normalized);
        Assert.Contains("#00103:00F000", normalized);
        Assert.Contains("#00108:000A", normalized);
    }

    [Fact]
    public void NormalizeValueWidth_KeepsTwoCharBpmLinesOfThreeCharChart()
    {
        // iBMSC 계열 편집기는 #WAV001 차트에서도 03/08을 두 글자로 저장한다. 길이가 6의 배수면 세 글자로도 나눠떨어져 다른 자리로 바뀌었다(v2.13.3).
        string sxtg3 = "#WAV001 hit.wav\n#BPM 120\n#BPM01 240\n#00103:000078\n#00208:000001\n#00316:001000\n";
        string normalized = SxtgBmsConverter.NormalizeValueWidth(sxtg3, out bool changed);
        Assert.True(changed);
        Assert.Contains("#00103:000078\n", normalized);
        Assert.Contains("#00208:000001\n", normalized);
        Assert.Contains("#00316:0100", normalized);

        // 3자리 이름(#BPM001)으로 적은 차트의 08 줄은 그대로 3자리로 읽는다
        string wide = SxtgBmsConverter.NormalizeValueWidth("#WAV001 a.wav\n#BPM001 240\n#00208:000001\n", out _);
        Assert.Contains("#00208:0001", wide);
    }

    [Theory]
    [InlineData("#WAVCMD 00 01 60")]
    [InlineData("#WAVVOL 100")]
    [InlineData("#wavpan 01 20")]
    public void WavCommands_DoNotMakeThreeCharChart(string command)
    {
        string bms = "#BPM 120\n" + command + "\n#WAV01 a.wav\n#00116:0100\n#00211:0001\n";
        Assert.Equal(bms, SxtgBmsConverter.NormalizeValueWidth(bms, out bool changed));
        Assert.False(changed);
        Assert.Equal(5.0f, BmsParser.Parse(bms.Split('\n')).MaxTime, 3);
    }

    [Fact]
    public void NullOrEmptyInputs_DoNotThrow()
    {
        Assert.Equal("", SxtgBmsConverter.NormalizeValueWidth(null!, out bool ch1));
        Assert.False(ch1);
        Assert.Equal("", SxtgBmsConverter.NormalizeValueWidth("", out bool ch2));
        Assert.False(ch2);
        Assert.False(SxtgBmsConverter.IsSxtgFormat(null!));
        Assert.False(SxtgBmsConverter.IsSxtgFormat(""));
        Assert.Equal("", SxtgBmsConverter.Convert(null!, out int n1));
        Assert.Equal(0, n1);
        Assert.Equal("", SxtgBmsConverter.Convert("", out int n2));
        Assert.Equal(0, n2);
    }

    [Fact]
    public void Convert_ClampsHugeLcmResolutionToMaxResolution()
    {
        // 서로소 분할(7, 11, 13, 17 -> LCM=17017)이 합쳐져도 MaxResolution(3072)에서 즉시 상한 고정된다.
        string bms = string.Join("\n",
            "#00116:" + "01" + new string('0', 12),
            "#00116:" + "01" + new string('0', 20),
            "#00116:" + "01" + new string('0', 24),
            "#00116:" + "01" + new string('0', 32));
        string converted = SxtgBmsConverter.Convert(bms, out int count);
        Assert.Equal(4, count);
        Assert.Contains("#00111:" + "01" + new string('0', 3072 * 2 - 2), converted);
    }

    [Fact]
    public void IsSxtgFormat_IgnoresEmptyChannel16Lines()
    {
        Assert.False(SxtgBmsConverter.IsSxtgFormat("#BPM 120\n#00111:01\n#00116:0000\n#00216:\n"));
        Assert.True(SxtgBmsConverter.IsSxtgFormat("#BPM 120\n#00111:01\n#00116:0001\n"));
    }

    [Fact]
    public void IsBpmRangeCommand_ChecksTokenBoundary()
    {
        Assert.True(SxtgBmsConverter.IsBpmRangeCommand("#BPMMAX 200".AsSpan()));
        Assert.True(SxtgBmsConverter.IsBpmRangeCommand("#bpmmin\t90".AsSpan()));
        Assert.True(SxtgBmsConverter.IsBpmRangeCommand("#BPMMAX".AsSpan()));
        Assert.False(SxtgBmsConverter.IsBpmRangeCommand("#BPMMAX1 200".AsSpan()));
        Assert.False(SxtgBmsConverter.IsBpmRangeCommand("#BPM001 120".AsSpan()));
    }

    [Fact]
    public void TryParseStopDefinition_RejectsZeroSlotKey()
    {
        Assert.False(SxtgBmsConverter.TryParseStopDefinition("#STOP00 48".AsSpan(), out _, out _));
        Assert.False(SxtgBmsConverter.TryParseStopDefinition("#STOP000 48".AsSpan(), out _, out _));
        Assert.True(SxtgBmsConverter.TryParseStopDefinition("#STOP01 48".AsSpan(), out string key, out double units));
        Assert.Equal("01", key);
        Assert.Equal(48.0, units);
    }

    [Fact]
    public void StopKeyLength_IgnoresZeroSlotKeys()
    {
        Assert.Equal(0, SxtgBmsConverter.StopKeyLength("#STOP00 48".AsSpan()));
        Assert.Equal(0, SxtgBmsConverter.StopKeyLength("#STOP000 48".AsSpan()));
        Assert.Equal(2, SxtgBmsConverter.StopKeyLength("#STOP01 48".AsSpan()));
        Assert.Equal(3, SxtgBmsConverter.StopKeyLength("#STOP001 48".AsSpan()));
    }

    [Theory]
    [InlineData(0, 11, "#00011:")]
    [InlineData(12, 56, "#01256:")]
    [InlineData(999, 8, "#99908:")]
    public void AppendMeasureChannelHeader_FormatsExpectedPrefix(int measure, int channel, string expected)
    {
        var sb = new System.Text.StringBuilder();
        SxtgBmsConverter.AppendMeasureChannelHeader(sb, measure, channel);
        Assert.Equal(expected, sb.ToString());
    }

    [Fact]
    public void CompareMeasureFracSeq_OrdersByMeasureThenFracThenSeq()
    {
        Assert.True(SxtgBmsConverter.CompareMeasureFracSeq(1, 0.5, 9, 2, 0.0, 0) < 0);
        Assert.True(SxtgBmsConverter.CompareMeasureFracSeq(1, 0.25, 9, 1, 0.5, 0) < 0);
        Assert.True(SxtgBmsConverter.CompareMeasureFracSeq(1, 0.5, 1, 1, 0.5, 2) < 0);
        Assert.Equal(0, SxtgBmsConverter.CompareMeasureFracSeq(3, 0.75, 4, 3, 0.75, 4));
    }
}
