using SixtarGateMod.Features;
using Xunit;

namespace SixtarGateMod.Tests;

public class ShapeMaskTests
{
    private static byte Alpha(byte[] rgba, int w, int x, int y) => rgba[(y * w + x) * 4 + 3];

    [Theory]
    [InlineData(0, 300, 24)]   // 사각형
    [InlineData(3, 300, 24)]   // 모르는 모양
    [InlineData(1, 1, 24)]     // 너무 좁음
    [InlineData(2, 300, 1)]    // 너무 낮음
    [InlineData(1, 4097, 24)]  // 상한 초과(int 오버플로/OOM 방어)
    [InlineData(2, 24, 5000)]  // 상한 초과
    public void NotAShape_ReturnsNull(int shape, int w, int h)
    {
        Assert.False(ShapeMask.IsShape(shape, w, h));
        Assert.Null(ShapeMask.Build(shape, w, h));
    }

    [Theory]
    [InlineData(ShapeMask.Capsule, 300, 24)]
    [InlineData(ShapeMask.Capsule, 24, 300)]
    [InlineData(ShapeMask.Diamond, 300, 24)]
    [InlineData(ShapeMask.Diamond, 2, 2)]
    public void Build_IsWhiteRgbaOfTheRightSize(int shape, int w, int h)
    {
        var rgba = ShapeMask.Build(shape, w, h)!;
        Assert.Equal(w * h * 4, rgba.Length);
        for (int i = 0; i < rgba.Length; i += 4)
        {
            Assert.Equal(255, rgba[i]);
            Assert.Equal(255, rgba[i + 1]);
            Assert.Equal(255, rgba[i + 2]);
        }
    }

    [Theory]
    [InlineData(ShapeMask.Capsule)]
    [InlineData(ShapeMask.Diamond)]
    public void Build_CenterOpaque_CornersTransparent(int shape)
    {
        const int w = 300, h = 24;
        var rgba = ShapeMask.Build(shape, w, h)!;
        Assert.Equal(255, Alpha(rgba, w, w / 2, h / 2));
        Assert.Equal(0, Alpha(rgba, w, 0, 0));
        Assert.Equal(0, Alpha(rgba, w, w - 1, 0));
        Assert.Equal(0, Alpha(rgba, w, 0, h - 1));
        Assert.Equal(0, Alpha(rgba, w, w - 1, h - 1));
    }

    [Fact]
    public void Capsule_StraightPartIsFullHeight()
    {
        const int w = 300, h = 24;
        var rgba = ShapeMask.Build(ShapeMask.Capsule, w, h)!;
        // 둥근 끝(반지름 12px) 사이의 곧은 부분은 위아래 끝 줄까지 거의 불투명(경계 0.5px 안티에일리어싱).
        Assert.True(Alpha(rgba, w, w / 2, 0) >= 254);
        Assert.True(Alpha(rgba, w, w / 2, h - 1) >= 254);
    }

    [Theory]
    [InlineData(ShapeMask.Capsule, 300, 24)]
    [InlineData(ShapeMask.Diamond, 300, 24)]
    [InlineData(ShapeMask.Capsule, 24, 300)]
    public void Build_IsMirrorSymmetric(int shape, int w, int h)
    {
        var rgba = ShapeMask.Build(shape, w, h)!;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                byte a = Alpha(rgba, w, x, y);
                Assert.Equal(a, Alpha(rgba, w, w - 1 - x, y));
                Assert.Equal(a, Alpha(rgba, w, x, h - 1 - y));
            }
    }
}
