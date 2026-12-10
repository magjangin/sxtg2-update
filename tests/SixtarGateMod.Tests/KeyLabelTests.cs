using SixtarGateMod.Features;
using Xunit;

namespace SixtarGateMod.Tests;

public class KeyLabelTests
{
    [Theory]
    [InlineData("D", "D")]
    [InlineData("j", "J")]
    [InlineData("Space", "SPC")]
    [InlineData("Left Shift", "LSFT")]
    [InlineData("LShift", "LSFT")]              // 짧은 표시 이름(옵션 0)
    [InlineData("Right Ctrl", "RCTL")]
    [InlineData("RCtrl", "RCTL")]
    [InlineData("Left Control", "LCTL")]
    [InlineData("AltGr", "RALT")]
    [InlineData("Enter", "ENT")]                // 전엔 "ENTE"
    [InlineData("Page Down", "PGDN")]           // 전엔 "PAGE"
    [InlineData("PgUp", "PGUP")]
    [InlineData("Caps Lock", "CAPS")]
    [InlineData("Up Arrow", "↑")]
    [InlineData("Left Button", "LMB")]
    [InlineData("F12", "F12")]
    [InlineData(";", ";")]
    public void Shorten_NamedKeys(string display, string expected)
        => Assert.Equal(expected, KeyLabel.Shorten(display));

    [Theory]
    [InlineData("Numpad 4", "N4")]              // 전엔 넘패드 키가 모두 "NUMP"
    [InlineData("Num 4", "N4")]
    [InlineData("Numpad Enter", "NENT")]
    [InlineData("Num Enter", "NENT")]
    [InlineData("Numpad /", "N/")]
    [InlineData("Numpad +", "N+")]
    [InlineData("Num Lock", "NLCK")]            // 넘패드 키가 아님
    public void Shorten_NumpadKeysStayDistinct(string display, string expected)
        => Assert.Equal(expected, KeyLabel.Shorten(display));

    [Theory]
    [InlineData(null, "-")]
    [InlineData("", "-")]
    [InlineData("   ", "-")]
    [InlineData(" | ", "-")]
    public void Shorten_EmptyIsDash(string? display, string expected)
        => Assert.Equal(expected, KeyLabel.Shorten(display));

    [Fact]
    public void Shorten_TakesFirstBinding()
    {
        Assert.Equal("S", KeyLabel.Shorten("S | Left Arrow"));
        Assert.Equal("D", KeyLabel.Shorten(" | D"));
        Assert.Equal("SPC", KeyLabel.Shorten("  |  | Space"));
    }

    [Fact]
    public void Shorten_LongNamesCutToFourTextElements()
    {
        Assert.Equal("BUTT", KeyLabel.Shorten("Button South"));
        // 서로게이트 쌍을 반으로 자르지 않는다
        string emoji = "\U0001F3B5\U0001F3B6\U0001F3B7\U0001F3B8\U0001F3B9";
        Assert.Equal("\U0001F3B5\U0001F3B6\U0001F3B7\U0001F3B8", KeyLabel.Shorten(emoji));
    }
}
