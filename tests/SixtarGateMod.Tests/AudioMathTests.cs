using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public class AudioMathTests
{
    [Theory]
    [InlineData(0f, 180_000u, 0u)]
    [InlineData(-0.5f, 180_000u, 0u)]
    [InlineData(float.NaN, 180_000u, 0u)]
    [InlineData(0.5f, 180_000u, 90_000u)]
    [InlineData(1f, 180_000u, 179_999u)]                    // 끝 위치로 옮기면 비반복 스트림은 바로 끝남
    [InlineData(float.PositiveInfinity, 180_000u, 179_999u)]
    [InlineData(0.5f, 0u, 0u)]                              // 길이를 모르면 처음부터
    public void StartMs_IsFractionOfLength(float fraction, uint lengthMs, uint expected)
        => Assert.Equal(expected, AudioMath.StartMs(fraction, lengthMs));

    [Fact]
    public void StartMs_LongStream_DoesNotOverflow()
        => Assert.Equal(2_147_483_647u, AudioMath.StartMs(0.5f, uint.MaxValue - 1));

    [Theory]
    [InlineData(12.3456f, 180_000u, 12_345u)]
    [InlineData(-3f, 180_000u, 0u)]
    [InlineData(500f, 180_000u, 179_999u)]
    [InlineData(500f, 0u, 500_000u)]                        // 길이를 모르면 자르지 않음
    [InlineData(1e12f, 0u, uint.MaxValue)]
    public void TrySeekMs_ClampsToStream(float seconds, uint lengthMs, uint expected)
    {
        Assert.True(AudioMath.TrySeekMs(seconds, lengthMs, out uint ms));
        Assert.Equal(expected, ms);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void TrySeekMs_RejectsNonFinite(float seconds)
        => Assert.False(AudioMath.TrySeekMs(seconds, 180_000u, out _));
}
