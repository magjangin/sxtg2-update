using SixtarGateMod.Features;
using Xunit;

namespace SixtarGateMod.Tests;

public class NoteCoverMathTests
{
    [Theory]
    [InlineData(10f, 100f, 50f, 0f, 0f)]   // Hidden 50% 아래: 완전히 숨김
    [InlineData(50f, 100f, 50f, 0f, 1f)]   // 경계 이상: 완전히 보임
    [InlineData(80f, 100f, 50f, 0f, 1f)]
    public void Hidden_HardEdge_HidesBelowThreshold(float head, float fullRange, float hiddenPct, float softness, float expected)
    {
        float actual = NoteCoverMath.ComputeAlpha(head, fullRange, hiddenPct, softness, false, 0f, 0f, false, 0f, 0f);
        Assert.Equal(expected, actual, precision: 4);
    }

    [Fact]
    public void Hidden_SoftEdge_InterpolatesSmoothly()
    {
        // fullRange=100, hidden=50%, softness=20 -> 0.5 at pct=50, 0 at pct<=40, 1 at pct>=60
        Assert.Equal(0.5f, NoteCoverMath.ComputeAlpha(50f, 100f, 50f, 20f, false, 0f, 0f, false, 0f, 0f), precision: 4);
        Assert.Equal(0f, NoteCoverMath.ComputeAlpha(35f, 100f, 50f, 20f, false, 0f, 0f, false, 0f, 0f), precision: 4);
        Assert.Equal(1f, NoteCoverMath.ComputeAlpha(65f, 100f, 50f, 20f, false, 0f, 0f, false, 0f, 0f), precision: 4);
    }

    [Fact]
    public void FadeIn_AndFadeOut_ComputeExpectedVisibility()
    {
        // FadeIn: start=60, length=20 -> pct<=40: 1, pct=50: 0.5, pct>=60: 0
        Assert.Equal(1f, NoteCoverMath.ComputeAlpha(40f, 100f, 0f, 0f, true, 60f, 20f, false, 0f, 0f), precision: 4);
        Assert.Equal(0.5f, NoteCoverMath.ComputeAlpha(50f, 100f, 0f, 0f, true, 60f, 20f, false, 0f, 0f), precision: 4);
        Assert.Equal(0f, NoteCoverMath.ComputeAlpha(70f, 100f, 0f, 0f, true, 60f, 20f, false, 0f, 0f), precision: 4);

        // FadeOut: start=40, length=20 -> pct<=20: 0, pct=30: 0.5, pct>=40: 1
        Assert.Equal(0f, NoteCoverMath.ComputeAlpha(15f, 100f, 0f, 0f, false, 0f, 0f, true, 40f, 20f), precision: 4);
        Assert.Equal(0.5f, NoteCoverMath.ComputeAlpha(30f, 100f, 0f, 0f, false, 0f, 0f, true, 40f, 20f), precision: 4);
        Assert.Equal(1f, NoteCoverMath.ComputeAlpha(50f, 100f, 0f, 0f, false, 0f, 0f, true, 40f, 20f), precision: 4);
    }

    [Theory]
    [InlineData(float.NaN, 100f, 20f)]
    [InlineData(50f, float.NaN, 20f)]
    [InlineData(50f, 0.5f, 20f)]          // fullRange <= 1
    [InlineData(60f, 100f, 0f)]           // zero fade length -> no 0/0 NaN
    [InlineData(60f, 100f, -5f)]          // negative fade length
    [InlineData(60f, 100f, float.NaN)]    // NaN fade length
    [InlineData(float.PositiveInfinity, 100f, 20f)]
    [InlineData(float.NegativeInfinity, 100f, 20f)]
    public void NonFiniteOrDegenerateInputs_NeverReturnNaN(float head, float fullRange, float fadeLength)
    {
        float actual = NoteCoverMath.ComputeAlpha(head, fullRange, 0f, 0f, true, 60f, fadeLength, true, 40f, fadeLength);
        Assert.False(float.IsNaN(actual));
        Assert.InRange(actual, 0f, 1f);
    }
}
