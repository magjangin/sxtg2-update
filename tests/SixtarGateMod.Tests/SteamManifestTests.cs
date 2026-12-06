using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public class SteamManifestTests
{
    // 실제 appmanifest_1802720.acf 모양(2026-12-06, 빌드 26945073, 업데이트 대기 없음)
    private const string Installed = "\"AppState\"\n{\n\t\"appid\"\t\t\"1802720\"\n\t\"StateFlags\"\t\t\"4\"\n" +
        "\t\"buildid\"\t\t\"26945073\"\n\t\"TargetBuildID\"\t\t\"26945073\"\n\t\"AutoUpdateBehavior\"\t\t\"0\"\n" +
        "\t\"InstalledDepots\"\n\t{\n\t\t\"1802721\"\n\t\t{\n\t\t\t\"manifest\"\t\t\"948081192978049028\"\n\t\t}\n\t}\n}\n";

    [Fact]
    public void BuildId_ReadsInstalledBuild_NotTargetBuild()
    {
        // TargetBuildID가 buildid보다 앞에 있어도 "buildid" 키만 집는다
        string acf = "\"AppState\"\n{\n\t\"TargetBuildID\"\t\t\"27000000\"\n\t\"buildid\"\t\t\"26945073\"\n}\n";
        Assert.Equal("26945073", SteamManifest.BuildId(acf));
        Assert.Equal("26945073", SteamManifest.BuildId(Installed));
    }

    [Fact]
    public void BuildId_IsCaseInsensitive_AndRejectsNonDigits()
    {
        Assert.Equal("123", SteamManifest.BuildId("\"BuildID\" \"123\""));
        Assert.Null(SteamManifest.BuildId("\"buildid\"\t\"12a\""));
        Assert.Null(SteamManifest.BuildId("\"buildid\"\t\"\""));
        Assert.Null(SteamManifest.BuildId(null));
        Assert.Null(SteamManifest.BuildId(""));
    }

    [Fact]
    public void PendingBuild_NullWhenUpToDate()
        => Assert.Null(SteamManifest.PendingBuild(Installed));

    [Fact]
    public void PendingBuild_TargetDiffers()
    {
        string acf = Installed.Replace("\"TargetBuildID\"\t\t\"26945073\"", "\"TargetBuildID\"\t\t\"27100000\"");
        Assert.Equal("27100000", SteamManifest.PendingBuild(acf));
    }

    [Theory]
    [InlineData("6", "?")]    // 설치됨 + 업데이트 필요
    [InlineData("1026", "?")] // 업데이트 중 비트들 + 업데이트 필요
    [InlineData("4", null)]
    public void PendingBuild_StateFlagsUpdateRequired(string flags, string? expected)
    {
        string acf = Installed.Replace("\"StateFlags\"\t\t\"4\"", $"\"StateFlags\"\t\t\"{flags}\"");
        Assert.Equal(expected, SteamManifest.PendingBuild(acf));
    }

    [Fact]
    public void PendingBuild_ZeroTargetIsNotPending()
    {
        string acf = Installed.Replace("\"TargetBuildID\"\t\t\"26945073\"", "\"TargetBuildID\"\t\t\"0\"");
        Assert.Null(SteamManifest.PendingBuild(acf));
    }

    [Fact]
    public void SteamAppsDir_IgnoresTrailingSeparator()
    {
        string root = Path.Combine(Path.GetTempPath(), "lib", "steamapps", "common", "Game");
        string expected = Path.Combine(Path.GetTempPath(), "lib", "steamapps");
        Assert.Equal(expected, SteamManifest.SteamAppsDir(root));
        Assert.Equal(expected, SteamManifest.SteamAppsDir(root + Path.DirectorySeparatorChar));
        Assert.Null(SteamManifest.SteamAppsDir(""));
        Assert.Null(SteamManifest.SteamAppsDir(null));
    }
}
