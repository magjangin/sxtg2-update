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
        Assert.Equal(new[] { 4, 11 }, info.Difficulties);
    }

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
}
