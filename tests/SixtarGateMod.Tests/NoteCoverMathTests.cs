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

    [Fact]
    public void HeldLongNote_StaysVisible_WhileTailIsStillAbove()
    {
        // 누르는 동안 게임은 머리를 0에 고정한다. 머리로만 재면 끝날 때까지 투명하다.
        Assert.Equal(0f, NoteCoverMath.ComputeAlpha(0f, 100f, 30f, 0f, false, 0f, 0f, false, 0f, 0f), precision: 4);
        Assert.Equal(1f, NoteCoverMath.ComputeHeldAlpha(0f, 80f, 100f, 30f, 0f, false, 0f, 0f, false, 0f, 0f), precision: 4);
        Assert.Equal(1f, NoteCoverMath.ComputeHeldAlpha(0f, 80f, 100f, 0f, 0f, false, 0f, 0f, true, 40f, 20f), precision: 4);
    }

    [Fact]
    public void HeldLongNote_Disappears_WhenTailEntersTheCover()
    {
        Assert.Equal(0f, NoteCoverMath.ComputeHeldAlpha(0f, 20f, 100f, 30f, 0f, false, 0f, 0f, false, 0f, 0f), precision: 4);
        // FadeOut: start=40, length=20 -> 꼬리 30에서 0.5, 20 이하에서 0
        Assert.Equal(0.5f, NoteCoverMath.ComputeHeldAlpha(0f, 30f, 100f, 0f, 0f, false, 0f, 0f, true, 40f, 20f), precision: 4);
        Assert.Equal(0f, NoteCoverMath.ComputeHeldAlpha(0f, 10f, 100f, 0f, 0f, false, 0f, 0f, true, 40f, 20f), precision: 4);
    }

    [Fact]
    public void HeldLongNote_FadeIn_FollowsHeadNotTail()
    {
        // 꼬리가 아직 위쪽(페이드 인 구간 밖)에 있어도 이미 나타난 노트가 다시 사라지지 않는다.
        Assert.Equal(1f, NoteCoverMath.ComputeHeldAlpha(0f, 95f, 100f, 0f, 0f, true, 60f, 20f, false, 0f, 0f), precision: 4);
        Assert.Equal(1f, NoteCoverMath.ComputeHeldAlpha(0f, float.PositiveInfinity, 100f, 30f, 10f, true, 60f, 20f, true, 40f, 20f), precision: 4);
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
