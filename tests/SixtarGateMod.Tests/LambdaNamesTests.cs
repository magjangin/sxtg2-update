using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public class LambdaNamesTests
{
    [Theory]
    [InlineData("_GotoPlayScene_b__12_0", 0)]      // <>c 정적 람다: b__{메서드}_{람다}
    [InlineData("_GotoPlayScene_b__3", 3)]         // DisplayClass 람다: b__{람다}
    [InlineData("<LoadThumbnail>b__1", 1)]
    [InlineData("<Show>b__7_12", 12)]
    [InlineData("MoveNext", int.MaxValue)]
    [InlineData("_Show_b__", int.MaxValue)]
    [InlineData("", int.MaxValue)]
    [InlineData(null, int.MaxValue)]                // 이름 없는 메서드 정보도 예외 없이 "번호 없음"
    public void LambdaOrdinal_ReadsSourceOrder(string? name, int expected)
        => Assert.Equal(expected, LambdaNames.LambdaOrdinal(name));

    [Theory]
    [InlineData("_GotoPlayScene_b__12_0", "_GotoPlayScene_b__", true)]
    [InlineData("<GotoPlayScene>b__12_0", "_GotoPlayScene_b__", true)]   // Roslyn 원래 이름
    [InlineData("<LoadThumbnail>b__1", "_LoadThumbnail_b__1", true)]     // 접두사에 번호까지
    [InlineData("<Show>b__0", "_GotoPlayScene_b__", false)]
    [InlineData("<GotoPlayScene>b__0", "GotoPlayScene", false)]           // 앞 _ 없는 접두사는 그대로만 비교
    [InlineData("<Load>b__0", "_Load", false)]                            // _b__ 없는 접두사
    public void MatchesPrefix_AcceptsInteropAndRoslynNames(string name, string prefix, bool expected)
        => Assert.Equal(expected, LambdaNames.MatchesPrefix(name, prefix));

    [Theory]
    [InlineData("__c", true)]
    [InlineData("__c__DisplayClass54_0", true)]
    [InlineData("<>c__DisplayClass5_0", true)]
    [InlineData("_WaitUpdateCheck_d__6", false)]
    public void IsClosureTypeName(string name, bool expected)
        => Assert.Equal(expected, LambdaNames.IsClosureTypeName(name));

    [Theory]
    [InlineData("_WaitUpdateCheck_d__6", true)]
    [InlineData("<Load>d__12", true)]
    [InlineData("__c__DisplayClass_d__1", false)]   // 클로저가 먼저
    [InlineData("Nested", false)]
    public void IsStateMachineTypeName(string name, bool expected)
        => Assert.Equal(expected, LambdaNames.IsStateMachineTypeName(name));

    [Theory]
    [InlineData("_WaitUpdateCheck_d__", "WaitUpdateCheck")]
    [InlineData("<WaitUpdateCheck>d__", "WaitUpdateCheck")]
    [InlineData("WaitUpdateCheck_d__", "WaitUpdateCheck")]   // 전엔 "WaitUpdateCheck_d"
    [InlineData("WaitUpdateCheck", "WaitUpdateCheck")]
    [InlineData("_WaitUpdateCheck_", "WaitUpdateCheck")]
    public void CoroutineCore_AcceptsAllPrefixForms(string prefix, string expected)
        => Assert.Equal(expected, LambdaNames.CoroutineCore(prefix));

    [Theory]
    [InlineData("_WaitUpdateCheck_d__6", "_WaitUpdateCheck_d__", 6)]
    [InlineData("<WaitUpdateCheck>d__13", "_WaitUpdateCheck_d__", 13)]
    [InlineData("_WaitUpdateCheck_d__6", "WaitUpdateCheck_d__", 6)]
    [InlineData("_WaitUpdateCheckEx_d__6", "_WaitUpdateCheck_d__", null)]   // 다른 메서드
    [InlineData("_WaitUpdateCheck_d__6x", "_WaitUpdateCheck_d__", null)]
    [InlineData("_Wait_d__1", "", null)]
    public void StateMachineOrdinal_ExactNameOnly(string typeName, string prefix, int? expected)
        => Assert.Equal(expected, LambdaNames.StateMachineOrdinal(typeName, prefix));

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("a\"b\\c", "a\\\"b\\\\c")]
    [InlineData("line\nfeed\ttab", "line\\nfeed\\ttab")]
    [InlineData("\u0001", "\\u0001")]
    [InlineData("", "")]
    public void EscapeJson(string raw, string expected)
        => Assert.Equal(expected, LambdaNames.EscapeJson(raw));

    [Theory]
    [InlineData("plain")]
    [InlineData("Il2CppSixtarGate.TrackObject:_LoadThumbnail_b__(Sprite)#0:jacket")]
    [InlineData("q\"u\\o\nte\t\u0002")]
    public void EscapeThenUnescape_RoundTrips(string raw)
        => Assert.Equal(raw, LambdaNames.UnescapeJson(LambdaNames.EscapeJson(raw)));

    [Theory]
    [InlineData("\\u003Cc__DisplayClass5_0\\u003E", "<c__DisplayClass5_0>")]  // System.Text.Json 기본 이스케이프
    [InlineData("a\\/b", "a/b")]
    [InlineData("\\u00e9", "é")]
    [InlineData("bad\\q", "bad\\q")]          // 모르는 이스케이프는 그대로
    [InlineData("cut\\u00", "cut\\u00")]       // 잘린 \u는 그대로
    [InlineData("end\\", "end\\")]
    public void UnescapeJson_HandlesStandardEscapes(string escaped, string expected)
        => Assert.Equal(expected, LambdaNames.UnescapeJson(escaped));

    [Fact]
    public void NullOrEmptyInputs_DoNotThrow()
    {
        Assert.False(LambdaNames.MatchesPrefix(null, "_M_b__"));
        Assert.False(LambdaNames.MatchesPrefix("_M_b__0", null));
        Assert.False(LambdaNames.IsClosureTypeName(null));
        Assert.False(LambdaNames.IsStateMachineTypeName(null));
        Assert.Null(LambdaNames.StateMachineOrdinal(null, "_M_d__"));
        Assert.Null(LambdaNames.StateMachineOrdinal("_M_d__0", null));
        Assert.Equal("", LambdaNames.CoroutineCore(null));
        Assert.Equal("", LambdaNames.UnescapeJson(null));
    }
}
