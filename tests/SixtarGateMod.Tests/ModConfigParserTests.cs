using System.Collections.Generic;
using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public class ModConfigParserTests
{
    // 다른 커스텀 모드의 config.txt에서 되던 표기가 여기서도 돼야 한다.
    [Theory]
    [InlineData("켬", true)]
    [InlineData("사용", true)]
    [InlineData("활성", true)]
    [InlineData("예", true)]
    [InlineData("开", true)]
    [InlineData("启用", true)]
    [InlineData("有効", true)]
    [InlineData("t", true)]
    [InlineData("끔", false)]
    [InlineData("사용안함", false)]
    [InlineData("사용 안 함", false)]
    [InlineData("미사용", false)]
    [InlineData("아니오", false)]
    [InlineData("关", false)]
    [InlineData("禁用", false)]
    [InlineData("無効", false)]
    [InlineData("f", false)]
    public void ParseBool_AcceptsWordsTheOtherModsAccept(string raw, bool expected)
    {
        foreach (string separator in new[] { "=", ": ", "＝", "：" })
        {
            var parsed = ModConfigParser.ParseLines(new[] { "AutoPlay" + separator + raw + " # 메모" });
            Assert.True(ModConfigParser.TryParseBool(parsed, "AutoPlay", !expected, out bool value, out _));
            Assert.Equal(expected, value);
        }
    }

    [Fact]
    public void ResetChallengeLines_AlsoResetsColonLines()
        => Assert.Equal(new[] { "Hidden=0 # 히든" }, ModConfigParser.ResetChallengeLines(new[] { "Hidden: 30 # 히든" }, new[] { "Hidden" }, out _));

    [Fact]
    public void UnknownKeys_ReportsTyposWithClosestTemplateKey()
    {
        const string template = "# 주석\nConfigVersion=6\nAutoPlay=0\nAllPerfect=0\nHidden=0\nFadeIn=0\nFadeOut=0\n";
        var parsed = ModConfigParser.ParseLines(new[] { "autoplay=1", "AutoPaly=1", "Hiden=30", "FadeOt=1", "Volume=3", "Hid=1" });
        var unknown = ModConfigParser.UnknownKeys(parsed, template);
        Assert.Equal(new (string, string?)[]
        {
            ("AutoPaly", "AutoPlay"), // 글자 바뀜(편집 거리 2)
            ("FadeOt", "FadeOut"),
            ("Hid", null),            // 짧은 키는 거리 1까지만: Hidden은 3이라 제안 없음
            ("Hiden", "Hidden"),
            ("Volume", null),
        }, unknown);
        Assert.Empty(ModConfigParser.UnknownKeys(ModConfigParser.ParseLines(new[] { "AUTOPLAY=1", "configversion=6" }), template)); // 대소문자 무시
        Assert.Empty(ModConfigParser.UnknownKeys(null, template));
        Assert.Empty(ModConfigParser.UnknownKeys(parsed, (string?)null));
    }

    [Fact]
    public void ExtractKnownKeys_MatchesTemplateOverloadAndHandlesLongEditDistance()
    {
        const string template = "# 주석\nConfigVersion=6\nAutoPlay=0\nHidden=0\n";
        var known = ModConfigParser.ExtractKnownKeys(template);
        Assert.Contains("autoplay", known);
        Assert.Contains("Hidden", known);
        Assert.Equal(3, known.Count);

        var parsed = ModConfigParser.ParseLines(new[] { "AutoPaly=1", "Hidden=0" });
        Assert.Equal(ModConfigParser.UnknownKeys(parsed, template), ModConfigParser.UnknownKeys(parsed, known));
        Assert.Empty(ModConfigParser.UnknownKeys(parsed, (IReadOnlySet<string>?)null));

        // 128자 초과 문자열(힙 할당 폴백 경로)에서도 편집 거리 계산이 정확해야 함
        string longA = new string('a', 140);
        string longB = new string('a', 139) + "b";
        Assert.Equal(1, ModConfigParser.EditDistanceIgnoreCase(longA, longB, 2));
    }

    [Theory]
    [InlineData("AutoPlay", "autoplay", 2, 0)]
    [InlineData("AutoPaly", "AutoPlay", 2, 2)]
    [InlineData("Hiden", "Hidden", 2, 1)]
    [InlineData("Volume", "AutoPlay", 2, 3)] // 한도 2를 넘으면 한도 + 1
    [InlineData("", "abc", 5, 3)]
    public void EditDistanceIgnoreCase_RespectsLimit(string a, string b, int limit, int expected)
        => Assert.Equal(expected, ModConfigParser.EditDistanceIgnoreCase(a, b, limit));

    [Fact]
    public void ParseLines_IgnoresCommentsAndParsesCaseInsensitiveKeys()
    {
        var map = ModConfigParser.ParseLines(new[]
        {
            "# comment",
            "// another comment",
            "AutoPlay = 1",
            "autoplay=0",
            "MaxScore = 500000",
            "NoEqualsLine",
            "=NoKey",
        });

        Assert.Equal("0", map["AutoPlay"]);
        Assert.Equal("500000", map["maxscore"]);
        Assert.Equal(2, map.Count);
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("true", true)]
    [InlineData("on", true)]
    [InlineData("yes", true)]
    [InlineData("켜짐", true)]
    [InlineData("활성화", true)]
    [InlineData("0", false)]
    [InlineData("false", false)]
    [InlineData("off", false)]
    [InlineData("꺼짐", false)]
    [InlineData("비활성화", false)]
    public void TryParseBool_SupportsKoreanAndEnglishAliases(string raw, bool expected)
    {
        var map = new Dictionary<string, string> { ["Flag"] = raw };
        Assert.True(ModConfigParser.TryParseBool(map, "Flag", !expected, out bool val, out string? bad));
        Assert.Equal(expected, val);
        Assert.Null(bad);
    }

    [Fact]
    public void TryParseBool_AndParseFloat_GuardInvalidNanAndInfinity()
    {
        var map = new Dictionary<string, string>
        {
            ["BadBool"] = "maybe",
            ["NanVal"] = "NaN",
            ["InfVal"] = "Infinity",
            ["GoodFloat"] = "1.75",
            ["BadInt"] = "abc",
            ["GoodInt"] = "-1",
        };

        Assert.False(ModConfigParser.TryParseBool(map, "BadBool", true, out bool bVal, out string? bad));
        Assert.True(bVal);
        Assert.Equal("maybe", bad);

        Assert.Equal(24f, ModConfigParser.ParseFloat(map, "NanVal", 24f));
        Assert.Equal(24f, ModConfigParser.ParseFloat(map, "InfVal", 24f));
        Assert.Equal(1.75f, ModConfigParser.ParseFloat(map, "GoodFloat", 0f));
        Assert.Equal(2, ModConfigParser.ParseInt(map, "BadInt", 2));
        Assert.Equal(-1, ModConfigParser.ParseInt(map, "GoodInt", 0));
    }

    [Fact]
    public void TryParseRgba_ParsesNamedHexAndCsvFormats()
    {
        Assert.True(ModConfigParser.TryParseRgba("시안", out var cyan));
        Assert.Equal(0.15f, cyan.R, 3);

        Assert.True(ModConfigParser.TryParseRgba("#FF8000", out var hex6));
        Assert.Equal(1f, hex6.R, 2);
        Assert.Equal(1f, hex6.A, 2);

        Assert.True(ModConfigParser.TryParseRgba("#141414A6", out var hex8));
        Assert.InRange(hex8.A, 0.64f, 0.66f);

        Assert.True(ModConfigParser.TryParseRgba("255, 128, 0, 255", out var csv255));
        Assert.Equal(1f, csv255.R, 2);
        Assert.Equal(1f, csv255.A, 2);

        Assert.True(ModConfigParser.TryParseRgba("0.5, 0.25, 0.75", out var csv01));
        Assert.Equal(0.5f, csv01.R, 3);
        Assert.Equal(1f, csv01.A, 3);

        Assert.False(ModConfigParser.TryParseRgba("NaN,0,0", out _));
        Assert.False(ModConfigParser.TryParseRgba("not_a_color", out _));
    }

    [Fact]
    public void BuildMigratedLines_KeepsUserValuesAndSkipsConfigVersion()
    {
        string template = "# header\nConfigVersion=6\nAutoPlay=0\nMaxScore=1000000\n";
        var old = new Dictionary<string, string>
        {
            ["ConfigVersion"] = "2",
            ["AutoPlay"] = "1",
            ["DroppedKey"] = "99",
        };

        var migrated = ModConfigParser.BuildMigratedLines(template, old, out int kept);

        Assert.Equal(1, kept);
        Assert.Contains("ConfigVersion=6", migrated);
        Assert.Contains("AutoPlay=1", migrated);
        Assert.Contains("MaxScore=1000000", migrated);
        Assert.DoesNotContain(migrated, l => l.Contains("DroppedKey"));
    }

    [Fact]
    public void ResetChallengeLines_ResetsActiveKeysWithoutTouchingComments()
    {
        var input = new[]
        {
            "# Hidden=1 comment",
            "// FadeIn=1 comment",
            "Hidden=30",
            "FadeIn=1",
            "FadeOut=0",
            "AutoPlay=1",
        };

        var reset = ModConfigParser.ResetChallengeLines(input, new[] { "Sudden", "Hidden", "FadeIn", "FadeOut" }, out bool changed);

        Assert.True(changed);
        Assert.Equal("# Hidden=1 comment", reset[0]);
        Assert.Equal("// FadeIn=1 comment", reset[1]);
        Assert.Equal("Hidden=0", reset[2]);
        Assert.Equal("FadeIn=0", reset[3]);
        Assert.Equal("FadeOut=0", reset[4]);
        Assert.Equal("AutoPlay=1", reset[5]);
    }

    [Fact]
    public void TryParseNumericAndChallengeResetAliases_WorkCorrectly()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["BadInt"] = "abc",
            ["BadDbl"] = "Infinity",
            ["GoodDbl"] = "123456789",
            ["autoplay"] = "1",
        };
        Assert.False(ModConfigParser.TryParseInt(map, "BadInt", 5, out int iv, out string? iBad));
        Assert.Equal(5, iv);
        Assert.Equal("abc", iBad);
        Assert.False(ModConfigParser.TryParseDouble(map, "BadDbl", 10d, out double dv, out _));
        Assert.Equal(10d, dv);
        Assert.True(ModConfigParser.TryParseDouble(map, "GoodDbl", 0d, out double dvOk, out _));
        Assert.Equal(123456789d, dvOk);

        var reset = ModConfigParser.ResetChallengeLines(new[] { "FadeIn=false", "Hidden=끄기", "FadeOut=off" },
            new[] { "Hidden", "FadeIn", "FadeOut" }, out bool chg);
        Assert.False(chg);
        Assert.Equal(3, reset.Length);

        var migrated = ModConfigParser.BuildMigratedLines("ConfigVersion=6\nAutoPlay=0\n", map, out int kept);
        Assert.Equal(1, kept);
        Assert.Contains("AutoPlay=1", migrated);
    }

    [Theory]
    [InlineData("30 # 히든", "30")]
    [InlineData("30	// 히든", "30")]
    [InlineData("Left // 왼쪽", "Left")]
    [InlineData("#26BFD9D9", "#26BFD9D9")]               // 값 맨 앞 #는 색
    [InlineData("#26BFD9D9 # 시안", "#26BFD9D9")]
    [InlineData("0.1,0.2,0.3", "0.1,0.2,0.3")]
    [InlineData("a#b", "a#b")]                            // 공백 뒤가 아니면 주석 아님
    [InlineData("http://x", "http://x")]
    [InlineData("", "")]
    public void StripInlineComment_RemovesTrailingComment(string value, string expected)
        => Assert.Equal(expected, ModConfigParser.StripInlineComment(value));

    [Theory]
    [InlineData(null, -1)]
    [InlineData("", -1)]
    [InlineData("#", -1)]
    [InlineData("1 # c", 1)]
    [InlineData("a // b", 1)]
    [InlineData("a/b", -1)]
    public void InlineCommentStart_HandlesNullAndEdges(string? value, int expected)
        => Assert.Equal(expected, ModConfigParser.InlineCommentStart(value)); // null은 -1(v2.11.38, 전엔 NullReferenceException)

    [Fact]
    public void ParseLines_InlineCommentDoesNotBreakValues()
    {
        var m = ModConfigParser.ParseLines(new[] { "Hidden=30 # 히든", "KeyViewerPressedColor=#FF0000 // 빨강", "AutoPlay = 1   # 켬" });
        Assert.True(ModConfigParser.TryParseFloat(m, "Hidden", 0f, out float hidden, out _));
        Assert.Equal(30f, hidden);
        Assert.True(ModConfigParser.TryParseRgba(m["KeyViewerPressedColor"], out var c));
        Assert.Equal((1f, 0f, 0f, 1f), c);
        Assert.True(ModConfigParser.TryParseBool(m, "AutoPlay", false, out bool auto, out _));
        Assert.True(auto);
    }

    [Fact]
    public void ResetChallengeLines_KeepsInlineComment()
    {
        var reset = ModConfigParser.ResetChallengeLines(new[] { "Hidden=30 # 내 설정", "FadeIn=0 # 꺼짐" }, new[] { "Hidden", "FadeIn" }, out bool changed);
        Assert.True(changed);
        Assert.Equal("Hidden=0 # 내 설정", reset[0]);
        Assert.Equal("FadeIn=0 # 꺼짐", reset[1]);
    }

    [Fact]
    public void ResetChallengeLines_TreatsFullWidthDisabledValuesAsAlreadyOff()
    {
        var unchanged = ModConfigParser.ResetChallengeLines(
            new[] { "Hidden=０", "FadeIn=ｏｆｆ", "FadeOut=０,０", "Sudden=ｆａｌｓｅ" },
            new[] { "Sudden", "Hidden", "FadeIn", "FadeOut" }, out bool changedOff);
        Assert.False(changedOff);
        Assert.Equal("Hidden=０", unchanged[0]);

        var reset = ModConfigParser.ResetChallengeLines(
            new[] { "Hidden=３０ # 전각" },
            new[] { "Hidden" }, out bool changedOn);
        Assert.True(changedOn);
        Assert.Equal("Hidden=0 # 전각", reset[0]);
    }

    [Fact]
    public void NullInputs_ReturnDefaultsWithoutThrowing()
    {
        Assert.Empty(ModConfigParser.ParseLines(null!));
        Assert.True(ModConfigParser.TryParseBool(null!, "k", true, out bool b, out _));
        Assert.True(b);
        Assert.True(ModConfigParser.TryParseInt(null!, "k", 7, out int i, out _));
        Assert.Equal(7, i);
        Assert.True(ModConfigParser.TryParseFloat(null!, "k", 1.5f, out float f, out _));
        Assert.Equal(1.5f, f);
        Assert.True(ModConfigParser.TryParseDouble(null!, "k", 2.5d, out double d, out _));
        Assert.Equal(2.5d, d);
        Assert.Empty(ModConfigParser.BuildMigratedLines(null!, null!, out int kept));
        Assert.Equal(0, kept);
        Assert.Empty(ModConfigParser.ResetChallengeLines(null!, null!, out bool changed));
        Assert.False(changed);
        Assert.False(ModConfigParser.TryParseRgba("NaN, 0, 0", out _));
        Assert.False(ModConfigParser.TryParseRgba("1, Infinity, 0, 1", out _));
    }

    [Fact]
    public void SplitLines_NormalizesLoneCrCrlfAndLf()
    {
        Assert.Empty(ModConfigParser.SplitLines(null));
        Assert.Empty(ModConfigParser.SplitLines(""));
        Assert.Equal(new[] { "a=1", "b=2", "c=3" }, ModConfigParser.SplitLines("a=1\rb=2\r\nc=3"));
        Assert.Equal(new[] { "a=1", "b=2" }, ModConfigParser.SplitLines("a=1\nb=2"));

        var keys = ModConfigParser.ExtractKnownKeys("ConfigVersion=6\rAutoPlay=0\r\nHidden=0");
        Assert.Contains("ConfigVersion", keys);
        Assert.Contains("AutoPlay", keys);
        Assert.Contains("Hidden", keys);
    }
}
