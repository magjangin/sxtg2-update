using SixtarGateMod.Loaders;
using Xunit;

namespace SixtarGateMod.Tests;

public class SxtgBmsConverterTests
{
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
        string line2 = "#00112:05" + new string('0', 2000);           // length 1001 -> LCM(2, 1001) = 2002
        string line3 = "#00113:0004" + new string('0', 2002);         // length 1003 -> LCM(2002, 1003) > 1,000,000 -> MaxResolution(3072)
        string sxtg = $"#00111:0004\n{line2}\n{line3}\n";

        string converted = SxtgBmsConverter.Convert(sxtg, out int notes);

        Assert.Equal(3, notes);
        string? ch56 = converted.Split('\n').FirstOrDefault(l => l.StartsWith("#00156:"));
        Assert.NotNull(ch56);
        string data = ch56!.Substring("#00156:".Length);
        Assert.Equal(3072 * 2, data.Length);
        // 0.5 지점 노트(line1)가 정확히 3072 / 2 = 1536번 슬롯에 배치되는지 확인
        Assert.Equal("01", data.Substring(1536 * 2, 2));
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
        string bms = "#BPM 160\n#00116:0100\n#00251:0100\n";
        Assert.False(SxtgBmsConverter.IsSxtgFormat(bms));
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
}
