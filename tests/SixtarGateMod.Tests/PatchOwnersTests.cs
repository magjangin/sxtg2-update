using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public class PatchOwnersTests
{
    private const string Self = "SixtarGateMod";

    [Fact]
    public void Foreign_KeepsOnlyMethodsWithOtherOwners_SortedAndDeduplicated()
    {
        var shared = PatchOwners.Foreign(new (string?, IEnumerable<string?>?)[]
        {
            ("SoundModuleForFMOD.Play", new[] { Self, "SixtarGatePractice", "SixtarGatePractice" }),
            ("JudgeProcessor.Judge", new[] { Self }),
            ("AlbumData.Duration", new[] { "Zeta", Self, "Alpha", null, "" }),
            (null, new[] { "Other" }),
            ("Nothing.Here", null),
        }, Self);

        Assert.Equal(2, shared.Count);
        Assert.Equal("AlbumData.Duration", shared[0].Method);
        Assert.Equal(new[] { "Alpha", "Zeta" }, shared[0].OtherOwners);
        Assert.Equal("SoundModuleForFMOD.Play", shared[1].Method);
        Assert.Equal(new[] { "SixtarGatePractice" }, shared[1].OtherOwners);
    }

    [Fact]
    public void Format_NullWhenNothingShared_AndCapsMethodList()
    {
        Assert.Null(PatchOwners.Format(null));
        Assert.Null(PatchOwners.Format(PatchOwners.Foreign(null, Self)));
        Assert.Empty(PatchOwners.Foreign(new (string?, IEnumerable<string?>?)[] { ("A.B", new[] { Self }) }, Self));

        var many = new List<PatchOwners.Shared>();
        for (int i = 0; i < 5; i++) many.Add(new PatchOwners.Shared($"T.M{i}", new[] { i % 2 == 0 ? "P" : "Q" }));
        string? line = PatchOwners.Format(many, maxMethods: 2);
        Assert.NotNull(line);
        Assert.Contains("다른 모드(P, Q)", line);
        Assert.Contains("5개를 패치함", line);
        Assert.Contains("T.M0, T.M1 외 3개", line);
        Assert.Contains("T.M0 외 4개", PatchOwners.Format(many, maxMethods: 0)); // 0 이하는 1개로
    }
}
