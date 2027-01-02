using SixtarGateMod.Features;
using Xunit;

namespace SixtarGateMod.Tests;

public class MarathonLogicTests
{
    [Theory]
    [InlineData("Renewal_Play", true)]
    [InlineData("renewal_play", true)]
    [InlineData("Loading", true)]
    [InlineData("PlayLoading_Renewal", true)]
    [InlineData("Result", false)]
    [InlineData("MusicSelect", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsPlayFlowScene_RecognizesOnlyPlayFlowScenes(string? sceneName, bool expected)
    {
        Assert.Equal(expected, MarathonLogic.IsPlayFlowScene(sceneName));
    }

    [Fact]
    public void Shuffle_PreservesAllElementsAndIsDeterministicWithSeed()
    {
        var items = new List<int> { 1, 2, 3, 4, 5, 6, 7, 8 };
        MarathonLogic.Shuffle(items, new Random(42));
        Assert.Equal(8, items.Count);
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, items.OrderBy(x => x));
    }

    [Theory]
    [InlineData(false, 5f, 10f, 9f, -1)]
    [InlineData(true, 0f, 10f, 9f, -1)]
    [InlineData(true, 5f, 10f, 9f, 4)]
    [InlineData(true, 5f, 13.1f, 9f, 1)]
    [InlineData(true, 5f, 20f, 9f, 0)]
    public void CountdownSeconds_ComputesCeilingOrDisabled(bool hasNext, float autoNext, float now, float shownAt, int expected)
    {
        Assert.Equal(expected, MarathonLogic.CountdownSeconds(hasNext, autoNext, now, shownAt));
    }

    [Fact]
    public void FormatBanner_CoversNextCountdownAndComplete()
    {
        Assert.Equal("MARATHON 1/4  ·  NEXT: Song A  ·  [Enter] next  [Esc] stop  ·  auto 3s",
            MarathonLogic.FormatBanner(1, 4, true, "Song A", 3));
        Assert.Equal("MARATHON 2/4  ·  NEXT: ?  ·  [Enter] next  [Esc] stop",
            MarathonLogic.FormatBanner(2, 4, true, null, -1));
        Assert.Equal("MARATHON 4/4  ·  COMPLETE  ·  [Enter] menu  [Esc] stop",
            MarathonLogic.FormatBanner(4, 4, false, "Ignored", 2));
    }
}
