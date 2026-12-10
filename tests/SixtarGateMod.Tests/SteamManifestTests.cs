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
    [InlineData("516", "?")]      // 설치됨 + 업데이트 일시 중지(512), 업데이트 필요 비트 없음
    [InlineData("1048580", "?")]  // 설치됨 + 내려받는 중
    [InlineData("4194308", "?")]  // 설치됨 + 적용(커밋) 중
    [InlineData("68", null)]      // 설치됨 + 실행 중(64): 업데이트 아님
    [InlineData("-2", null)]      // 음수·비정상 값은 무시
    public void PendingBuild_StateFlagsUpdateRequired(string flags, string? expected)
    {
        string acf = Installed.Replace("\"StateFlags\"\t\t\"4\"", $"\"StateFlags\"\t\t\"{flags}\"");
        Assert.Equal(expected, SteamManifest.PendingBuild(acf));
    }

    [Theory]
    [InlineData("36", true)]   // 설치됨 + 파일 누락(32)
    [InlineData("132", true)]  // 설치됨 + 파일 손상(128)
    [InlineData("4", false)]
    [InlineData("6", false)]   // 업데이트 필요만: 누락·손상 아님
    [InlineData("x", false)]
    public void FilesNeedRepair_ReadsMissingOrCorruptBits(string flags, bool expected)
    {
        string acf = Installed.Replace("\"StateFlags\"\t\t\"4\"", $"\"StateFlags\"\t\t\"{flags}\"");
        Assert.Equal(expected, SteamManifest.FilesNeedRepair(acf));
        Assert.False(SteamManifest.FilesNeedRepair(null));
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
        Assert.Null(SteamManifest.SteamAppsDir(Path.GetPathRoot(Path.GetTempPath())));
    }

    [Fact]
    public void ReadText_MissingFileOrDirectory_IsNull()
    {
        string dir = Path.Combine(Path.GetTempPath(), "sxtg-acf-" + Guid.NewGuid().ToString("N"));
        Assert.Null(SteamManifest.ReadText(Path.Combine(dir, "appmanifest_1802720.acf")));
        Assert.Null(SteamManifest.ReadText(""));
        Assert.Null(SteamManifest.ReadText(null));
    }

    // Steam이 매니페스트를 쓰기로 열어 둔 동안에도 읽는다(v2.8.4: 전에는 File.ReadAllText의 공유 위반으로 빌드 확인이 통째로 빠짐).
    [Fact]
    public void ReadText_ReadsWhileAnotherHandleHoldsTheFileForWriting()
    {
        string path = Path.Combine(Path.GetTempPath(), "sxtg-acf-" + Guid.NewGuid().ToString("N") + ".acf");
        File.WriteAllText(path, "\uFEFF" + Installed);
        try
        {
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
            {
                string? text = SteamManifest.ReadText(path);
                Assert.Equal(Installed, text); // BOM은 떼고 읽음
                Assert.Equal("26945073", SteamManifest.BuildId(text));
            }
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ReadText_ClampsInvalidAttemptsAndDelay()
    {
        Assert.Null(SteamManifest.ReadText(Path.Combine(Path.GetTempPath(), "sxtg-missing-" + Guid.NewGuid().ToString("N") + ".acf"), attempts: 0, retryDelayMs: -10));
    }
}
