using SixtarGateMod.Features;
using Xunit;

namespace SixtarGateMod.Tests;

public class NoteSkinNamesTests
{
    [Theory]
    [InlineData("Basic_red", "_red")]
    [InlineData("BASIC_RED", "_red")]
    [InlineData("Galaxy_gate", "_gate")]
    [InlineData("Galaxy_GATE", "_gate")]
    [InlineData("Basic", "")]
    [InlineData("Basic_red_v2", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void SuffixOf_ClassifiesPrefabSuffix(string? name, string expected)
    {
        Assert.Equal(expected, NoteSkinNames.SuffixOf(name));
    }

    [Theory]
    [InlineData("Default_BarLine", true)]
    [InlineData("startline_red", true)]
    [InlineData("GateAlarm", true)]
    [InlineData("Basic_blue", false)]
    [InlineData("Galaxy_gate", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsEffector_MatchesEffectorTokens(string? name, bool expected)
    {
        Assert.Equal(expected, NoteSkinNames.IsEffector(name));
    }
}
