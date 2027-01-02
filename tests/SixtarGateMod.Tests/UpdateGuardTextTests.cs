using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public class UpdateGuardTextTests
{
    private static readonly Dictionary<string, (long Size, string Stamp)> SampleTable = new(StringComparer.Ordinal)
    {
        ["100"] = (64_000_000, "6B34C109"),
        ["200"] = (64_000_000, "6B080821"),
    };

    [Fact]
    public void FormatBinaryFingerprint_JoinsFourParts()
    {
        Assert.Equal("27780741|64716288|6B34C109|ABCD", UpdateGuardText.FormatBinaryFingerprint("27780741", "64716288", "6B34C109", "ABCD"));
    }

    [Theory]
    [InlineData(64_000_000, "6b34c109", "100")]
    [InlineData(64_000_000, "6B080821", "200")]
    [InlineData(64_000_000, "?", null)]
    [InlineData(64_000_000, "", null)]
    [InlineData(123, "6B34C109", null)]
    public void FindMatchingBuild_ChecksSizeAndCaseInsensitiveStamp(long size, string stamp, string? expected)
    {
        Assert.Equal(expected, UpdateGuardText.FindMatchingBuild(SampleTable, size, stamp));
    }

    [Fact]
    public void BuildPatchVerdict_FollowsPriorityOrder()
    {
        string crit = UpdateGuardText.BuildPatchVerdict(false, 1, 2, 3, 2, 1, 1, false, false, true, "ok", "changed");
        Assert.Contains("필수 패치 2개", crit);

        string partial = UpdateGuardText.BuildPatchVerdict(false, 1, 2, 3, 0, 1, 1, false, false, true, "ok", "changed");
        Assert.Contains("ICF 1", partial);
        Assert.Contains("실패 3", partial);

        string fallback = UpdateGuardText.BuildPatchVerdict(true, 0, 0, 0, 0, 2, 1, false, false, true, "ok", "changed");
        Assert.Contains("2개는 업데이트로 바뀐 대상", fallback);

        string lambda = UpdateGuardText.BuildPatchVerdict(true, 0, 0, 0, 0, 0, 3, false, false, true, "ok", "changed");
        Assert.Contains("람다 3개", lambda);

        string unfp = UpdateGuardText.BuildPatchVerdict(true, 0, 0, 0, 0, 0, 0, false, true, false, "ok", "");
        Assert.Contains("지문을 충분히 읽지 못했습니다", unfp);

        string verified = UpdateGuardText.BuildPatchVerdict(true, 0, 0, 0, 0, 0, 0, true, true, false, "2027-01-01 곡", "");
        Assert.Contains("정상 (검증된 빌드", verified);
        Assert.Contains("2027-01-01 곡", verified);

        string localOnly = UpdateGuardText.BuildPatchVerdict(true, 0, 0, 0, 0, 0, 0, true, false, true, "2027-01-01 곡", "달라짐");
        Assert.Contains("이 PC에서 실기 플레이로 확인된 빌드", localOnly);

        string unverified = UpdateGuardText.BuildPatchVerdict(true, 0, 0, 0, 0, 0, 0, true, false, true, null, "메타 변경");
        Assert.Contains("검증되지 않았습니다", unverified);
        Assert.Contains("메타 변경", unverified);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("  only line  \r\nsecond", "only line")]
    [InlineData("single line", "single line")]
    public void FirstLine_TrimsAndStopsAtNewline(string? input, string expected)
    {
        Assert.Equal(expected, UpdateGuardText.FirstLine(input));
    }
}
