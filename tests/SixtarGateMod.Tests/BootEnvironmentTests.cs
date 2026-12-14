using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public class BootEnvironmentTests
{
    [Fact]
    public void Describe_WritesRuntimeLoaderAndModFile_InvariantFormat()
    {
        string line = BootEnvironment.Describe("6.0.36", "0.7.3", "SixtarGateMod.dll", new DateTime(2026, 12, 14, 9, 5, 0), 374784);
        Assert.Equal("[Boot] 실행 환경: .NET 6.0.36, MelonLoader 0.7.3, 모드 파일 SixtarGateMod.dll (2026-12-14 09:05, 374,784바이트)", line);
    }

    [Fact]
    public void Describe_UnknownValuesBecomeQuestionMarks()
        => Assert.Equal("[Boot] 실행 환경: .NET ?, MelonLoader ?, 모드 파일 ?",
            BootEnvironment.Describe(null, " ", "", null, 0));

    [Theory]
    [InlineData(6, false)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(8, true)]
    [InlineData(11, true)]
    public void RuntimeWarning_OnlyWhenMajorIsKnownAndNotSix(int major, bool warns)
    {
        string? w = BootEnvironment.RuntimeWarning(major);
        Assert.Equal(warns, w != null);
        if (warns) Assert.Contains($"주 버전이 {major}", w);
    }
}
