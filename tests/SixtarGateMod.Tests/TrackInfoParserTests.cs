using SixtarGateMod.Loaders;
using Xunit;

namespace SixtarGateMod.Tests;

public class TrackInfoParserTests
{
    [Fact]
    public void ParseLines_SupportsCjkKeysAndFullwidthColon()
    {
        var info = TrackInfoParser.ParseLines(new[]
        {
            "曲名：測試曲",
            "副标题：ignore me",
            "曲师：作曲家",
            "难度：3，7，12"
        });

        Assert.Equal("測試曲", info.Title);
        Assert.Equal("作曲家", info.Artist);
        Assert.Equal(new[] { 3, 7, 12 }, info.Difficulties);
    }

    // 먼저 나온 값을 쓰므로, 위에 적은 원곡·앨범·자켓 크레딧이 곡 제목·아티스트 자리를 차지했다.
    [Theory]
    [InlineData("원곡 아티스트")]
    [InlineData("Original Artist")]
    [InlineData("자켓 아티스트")]
    [InlineData("Album Artist")]
    [InlineData("원곡 제목")]
    [InlineData("Original Title")]
    [InlineData("앨범 제목")]
    public void ParseLines_IgnoresCreditsOfOtherWorks(string otherKey)
    {
        var info = TrackInfoParser.ParseLines(new[] { otherKey + " : C", "제목 : A", "아티스트 : B" });

        Assert.Equal("A", info.Title);
        Assert.Equal("B", info.Artist);
    }

    [Fact]
    public void NormalizeMetadataText_FixesBrokenContractionsWithoutTouchingValidApostrophes()
    {
        Assert.Equal("you're", TrackInfoParser.NormalizeMetadataText("you'  re"));
        Assert.Equal("don't", TrackInfoParser.NormalizeMetadataText("don ' t"));
        Assert.Equal("rock 'n' roll", TrackInfoParser.NormalizeMetadataText("rock '  n '  roll"));
        Assert.Equal("Guns N' Roses", TrackInfoParser.NormalizeMetadataText("Guns N' Roses"));
        Assert.Equal("Starting Point", TrackInfoParser.NormalizeMetadataText("  Starting Point  "));
        Assert.Equal("3 o'clock", TrackInfoParser.NormalizeMetadataText("3 o ' clock"));
        Assert.Equal("D'Arc", TrackInfoParser.NormalizeMetadataText("D ' Arc"));
        Assert.Equal("Hello World", TrackInfoParser.NormalizeMetadataText("Hello　World"));
        Assert.Equal("A B C", TrackInfoParser.NormalizeMetadataText("A   B\tC"));
    }

    [Fact]
    public void ParseLines_IgnoresVisualCreditsAndNonPositiveLevels()
    {
        var info = TrackInfoParser.ParseLines(new[]
        {
            "BGA作者: VideoMaker",
            "Jacket Artist: Illustrator",
            "作曲: RealComposer",
            "난이도: 0, -2, 4, 11",
        });

        Assert.Equal("RealComposer", info.Artist);
        Assert.Equal(new[] { 0, 0, 4, 11 }, info.Difficulties); // 0 = 틀 곡 값, 자리는 유지(v2.11.41)
    }

    // 난이도는 COMET/NOVA/SUPERNOVA/QUASAR 자리 순서라, 못 읽는 자리를 버리면 뒤 난이도가 앞으로 밀린다(v2.11.41).
    [Theory]
    [InlineData("3, 6, 9+, 12", "3,6,9,12")]
    [InlineData("Lv.3 / Lv.6 / Lv.9 / Lv.12", "3,6,9,12")]
    [InlineData("Comet 3 / Nova 6 / SuperNova 9 / Quasar 12", "3,6,9,12")]
    [InlineData("Comet 3 Nova 6 SuperNova 9 Quasar 12", "3,6,9,12")]
    [InlineData("COMET - 3, NOVA - 6", "3,6")]
    [InlineData("-, -, -, 12", "0,0,0,12")]
    [InlineData("- - 9 12", "0,0,9,12")]
    [InlineData("없음, 6, ?, 12", "0,6,0,12")]
    [InlineData("3 6 9 12", "3,6,9,12")]
    [InlineData("3,, 6, 9, 12,", "3,6,9,12")]
    [InlineData("10.5, 11", "10,11")]
    [InlineData("99999999999, 4", "0,4")]
    [InlineData("-, -", "")]
    [InlineData("미정", "")]
    public void ParseLevels_KeepsDifficultyPositions(string value, string expected)
        => Assert.Equal(expected, string.Join(",", TrackInfoParser.ParseLevels(value)));

    [Fact]
    public void ParseLines_SupportsKoreanComposerAndCombinedCreditKeys()
    {
        var a = TrackInfoParser.ParseLines(new[] { "작곡: 화영왕" });
        Assert.Equal("화영왕", a.Artist);

        var b = TrackInfoParser.ParseLines(new[] { "작사·작곡: 홍길동" });
        Assert.Equal("홍길동", b.Artist);

        var c = TrackInfoParser.ParseLines(new[] { "作词/作曲: 作曲家A" });
        Assert.Equal("作曲家A", c.Artist);
    }

    [Fact]
    public void ParseLines_SkipsCommentsUsesFirstValueAndParsesFullWidthDigits()
    {
        var info = TrackInfoParser.ParseLines(new[]
        {
            "# 제목: 주석",
            "// title: ignored",
            "제목: 첫 번째 제목",
            "title: 두 번째 제목",
            "작곡가: 첫 작곡가",
            "level: １，４，７",
        });

        Assert.Equal("첫 번째 제목", info.Title);
        Assert.Equal("첫 작곡가", info.Artist);
        Assert.Equal(new[] { 1, 4, 7 }, info.Difficulties);
    }

    [Fact]
    public void NormalizeMetadataText_PreservesQuotedLettersAndHandlesEmpty()
    {
        Assert.Equal("", TrackInfoParser.NormalizeMetadataText(null));
        Assert.Equal("", TrackInfoParser.NormalizeMetadataText("   \t  "));
        Assert.Equal("Mister 'T'", TrackInfoParser.NormalizeMetadataText("Mister 'T'"));
        Assert.Equal("the 'S' Club", TrackInfoParser.NormalizeMetadataText("the 'S' Club"));
        Assert.Equal("don't", TrackInfoParser.NormalizeMetadataText("don ’ t"));
        Assert.Equal("Don't 'Give Up'", TrackInfoParser.NormalizeMetadataText("Don't 'Give Up'"));
        Assert.Equal("Let's 'Dance Now'", TrackInfoParser.NormalizeMetadataText("Let's 'Dance Now'"));
        Assert.Equal("It's 'My Life'", TrackInfoParser.NormalizeMetadataText("It's 'My Life'"));
        Assert.Equal("I'm 'Coming Home'", TrackInfoParser.NormalizeMetadataText("I'm 'Coming Home'"));
        Assert.Equal("M 'Hello World'", TrackInfoParser.NormalizeMetadataText("M 'Hello World'"));
        Assert.Equal("D'Arc - you're", TrackInfoParser.NormalizeMetadataText("D ' Arc - you ' re"));
    }

    [Fact]
    public void ParseTrackInfo_RespectsFilePrecedenceOnDiskAndPreloaded()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"sxtg_info_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            string aTxt = Path.Combine(dir, "a_first.txt");
            string infoTxt = Path.Combine(dir, "info.txt");
            string trackInfoTxt = Path.Combine(dir, "trackinfo.txt");
            string chartTxt = Path.Combine(dir, "mychart.txt");

            File.WriteAllText(aTxt, "title: FirstAlpha");
            Assert.Equal("FirstAlpha", TrackInfoParser.ParseTrackInfo(dir, "mychart").Title);

            File.WriteAllText(infoTxt, "title: InfoTitle");
            Assert.Equal("InfoTitle", TrackInfoParser.ParseTrackInfo(dir, "mychart").Title);

            File.WriteAllText(trackInfoTxt, "title: TrackInfoTitle");
            Assert.Equal("TrackInfoTitle", TrackInfoParser.ParseTrackInfo(dir, "mychart").Title);

            File.WriteAllText(chartTxt, "title: ChartSpecificTitle");
            Assert.Equal("ChartSpecificTitle", TrackInfoParser.ParseTrackInfo(dir, "mychart").Title);
            Assert.Equal("ChartSpecificTitle", TrackInfoParser.ParseTrackInfo(dir, "mychart", new[] { aTxt, infoTxt, trackInfoTxt, chartTxt }).Title);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void ParseLines_LevelKeysWinOverChartPrefix_AndNormalizePreservesColonDashAfterSingleLetter()
    {
        var info = TrackInfoParser.ParseLines(new[]
        {
            "Difficulty (HD): 5, 9, 13",
            "Title: you ' re - O'Clock",
        });
        Assert.Equal(new[] { 5, 9, 13 }, info.Difficulties);
        Assert.Equal("you're - O'Clock", info.Title);
    }

    [Fact]
    public void ParseLines_NullEnumerable_ReturnsEmptyTrackInfo()
    {
        var info = TrackInfoParser.ParseLines(null!);
        Assert.Equal("", info.Title);
        Assert.Equal("", info.Artist);
        Assert.Empty(info.Difficulties);
    }

    [Theory]
    [InlineData("제목 = A:B", "A:B")]
    [InlineData("タイトル＝A = B", "A = B")]
    [InlineData("title : A = B", "A = B")]
    public void ParseLines_AcceptsEqualsAsSeparator(string line, string expected)
    {
        Assert.Equal(expected, TrackInfoParser.ParseLines(new[] { line }).Title);
    }

    [Fact]
    public void ParseTrackInfo_IgnoresAppleDoubleFilesOnDirectScan()
    {
        string dir = Path.Combine(Path.GetTempPath(), "sxtg-appledouble-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllBytes(Path.Combine(dir, "._readme.txt"), new byte[] { 0, 5, 0x16, 7, 0, 2, 0, 0 });
            File.WriteAllText(Path.Combine(dir, "notes.txt"), "title: Real Song\nartist: Composer");
            var info = TrackInfoParser.ParseTrackInfo(dir, "mychart");
            Assert.Equal("Real Song", info.Title);
            Assert.Equal("Composer", info.Artist);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
