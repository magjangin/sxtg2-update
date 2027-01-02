using SixtarGateMod.Features;
using Xunit;

namespace SixtarGateMod.Tests;

/// <summary>판정바의 자리(1920×1080). 세로·가로 계산을 한 곳으로 모으기 전의 식으로 구한 값을 고정한다.</summary>
public class JudgmentBarFrameTests
{
    private static JudgmentBarFrame Bar(bool vertical, bool left = false, bool right = false)
        => JudgmentBarFrame.Place(1920f, 1080f, vertical, left, right);

    [Theory]
    [InlineData(false, false, false, 960f)]
    [InlineData(false, true, false, 210f)]
    [InlineData(false, false, true, 1710f)]
    [InlineData(true, false, false, 60f)]
    [InlineData(true, true, false, 60f)]
    [InlineData(true, false, true, 1860f)]
    public void Place_PutsTheCenterWhereTheSettingsSay(bool vertical, bool left, bool right, float centerX)
    {
        var bar = Bar(vertical, left, right);
        Assert.Equal((centerX, 540f), (bar.CenterX, bar.CenterY));
        Assert.Equal(150f, bar.HalfLength);
        Assert.Equal(vertical && right, bar.LabelOnLeft);
    }

    [Fact]
    public void Line_MovesRightWhenHorizontal_AndUpWhenVertical()
    {
        Assert.Equal(new Box(979f, 525f, 2f, 30f), Bar(vertical: false).Line(20f, 2f, 3f));
        Assert.Equal(new Box(45f, 519f, 30f, 2f), Bar(vertical: true).Line(20f, 2f, 3f));
        Assert.Equal(new Box(910f, 529f, 100f, 22f), Bar(vertical: false).Line(0f, 100f, -1f)); // 판정 범위 상자는 1픽셀 안쪽
    }

    [Fact]
    public void LabelAndEdgeMark_StayOnOppositeSides()
    {
        var horizontal = Bar(vertical: false);
        Assert.Equal(new Box(870f, 500f, 260f, 24f), horizontal.LabelBox);
        Assert.Equal(new Box(978f, 556f, 4f, 10f), horizontal.EdgeMark(20f, 4f, 10f, 4f));

        var vertical = Bar(vertical: true);
        Assert.Equal(new Box(82f, 528f, 260f, 24f), vertical.LabelBox);
        Assert.Equal(new Box(34f, 518f, 10f, 4f), vertical.EdgeMark(20f, 4f, 10f, 4f));

        var onRight = Bar(vertical: true, right: true);
        Assert.Equal(new Box(1578f, 528f, 260f, 24f), onRight.LabelBox);
        Assert.Equal(new Box(1876f, 518f, 10f, 4f), onRight.EdgeMark(20f, 4f, 10f, 4f));
    }
}
