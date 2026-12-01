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
    }
}
