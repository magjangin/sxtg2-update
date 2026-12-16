using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public class IcfCacheFileTests
{
    private const string Fp = "26945073|1234|5678";

    [Fact]
    public void FormatThenParse_RoundTrips()
    {
        var map = new Dictionary<long, IcfCacheFile.Entry>
        {
            [0x63FE10] = new(1, "Il2CppSixtarGate.FinishProcessor.Initialize"),
            [0x605740] = new(3, "A.B, C.D, E.F"),
            [0x7DBD20] = new(-1, ""),
        };
        var parsed = IcfCacheFile.Parse(IcfCacheFile.Format(Fp, map), Fp);
        Assert.NotNull(parsed);
        Assert.Equal(map.Count, parsed!.Count);
        foreach (var kv in map) Assert.Equal(kv.Value, parsed[kv.Key]);
    }

    [Fact]
    public void Format_SortsByRvaAndKeepsOneLinePerEntry()
    {
        var map = new Dictionary<long, IcfCacheFile.Entry>
        {
            [0x20] = new(2, "x\ny"),   // 이름 안 줄바꿈은 공백으로
            [0x10] = new(1, ""),
        };
        Assert.Equal("fingerprint=" + Fp + "\n0x10=1\n0x20=2|x y\n", IcfCacheFile.Format(Fp, map));
    }

    [Theory]
    [InlineData("fingerprint=other\n0x10=1\n")]   // 다른 빌드
    [InlineData("")]
    [InlineData("0x10=1\n")]                      // 지문 줄 없음
    public void Parse_RejectsOtherFingerprint(string text)
        => Assert.Null(IcfCacheFile.Parse(text, Fp));

    [Fact]
    public void Parse_AcceptsCrlfAndBom()
    {
        var map = IcfCacheFile.Parse("﻿fingerprint=" + Fp + "\r\n0x10=2|A.B\r\n", Fp);
        Assert.NotNull(map);
        Assert.Equal(new IcfCacheFile.Entry(2, "A.B"), map![0x10]);
    }

    [Theory]
    [InlineData("0x10=0")]        // 0은 기록되지 않는 값(손상)
    [InlineData("0x10=-2")]
    [InlineData("0x10=abc")]
    [InlineData("0xZZ=1")]
    [InlineData("10=1")]
    [InlineData("0x=1")]
    [InlineData("0x-10=1")]
    public void Parse_DropsBrokenLines(string line)
    {
        var map = IcfCacheFile.Parse("fingerprint=" + Fp + "\n" + line + "\n0x20=1\n", Fp);
        Assert.NotNull(map);
        Assert.False(map!.ContainsKey(0x10));
        Assert.True(map.ContainsKey(0x20));
    }

    [Fact]
    public void Covers_RequiresEveryTarget()
    {
        var map = IcfCacheFile.Parse("fingerprint=" + Fp + "\n0x10=1\n0x20=-1\n", Fp)!;
        Assert.True(IcfCacheFile.Covers(map, new long[] { 0x10, 0x20 }));
        Assert.False(IcfCacheFile.Covers(map, new long[] { 0x10, 0x30 }));   // 새 훅 대상 → 다시 훑음
        Assert.True(IcfCacheFile.Covers(map, Array.Empty<long>()));
    }

    [Fact]
    public void FormatAndCovers_HandleNullInputsSafely()
    {
        Assert.Equal("fingerprint=fp\n", IcfCacheFile.Format("fp", null!));
        Assert.False(IcfCacheFile.Covers(null!, new long[] { 0x10 }));
        var map = IcfCacheFile.Parse("fingerprint=" + Fp + "\n0x10=1\n", Fp)!;
        Assert.False(IcfCacheFile.Covers(map, null!));
        Assert.Null(IcfCacheFile.Parse(null, Fp));
        Assert.Null(IcfCacheFile.Parse("fingerprint=" + Fp, null));
    }

    [Fact]
    public void Format_SkipsNegativeRvas()
    {
        var input = new Dictionary<long, IcfCacheFile.Entry>
        {
            [-0x100] = new(1, "OtherModule.Fn"),
            [0x200] = new(2, "Game.Fn"),
        };
        string text = IcfCacheFile.Format(Fp, input);
        Assert.DoesNotContain("FFFFFFFF", text);
        var parsed = IcfCacheFile.Parse(text, Fp)!;
        Assert.Single(parsed);
        Assert.True(parsed.ContainsKey(0x200));
    }
}
