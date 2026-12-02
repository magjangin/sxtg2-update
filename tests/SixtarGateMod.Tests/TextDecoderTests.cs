using System.Text;
using SixtarGateMod.Loaders;
using Xunit;

namespace SixtarGateMod.Tests;

public class TextDecoderTests
{
    static TextDecoderTests()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    [Fact]
    public void Decode_Utf8Bom_StripsBomAndDecodes()
    {
        byte[] payload = Encoding.UTF8.GetBytes("곡명: 테스트");
        byte[] withBom = new byte[3 + payload.Length];
        withBom[0] = 0xEF;
        withBom[1] = 0xBB;
        withBom[2] = 0xBF;
        payload.CopyTo(withBom, 3);

        string text = TextDecoder.Decode(withBom, TextDecoder.InfoFallback, out string enc);

        Assert.Equal("utf-8", enc);
        Assert.Equal("곡명: 테스트", text);
    }

    [Fact]
    public void Decode_ShiftJis_FallsBackToCp932()
    {
        byte[] sjis = Encoding.GetEncoding(932).GetBytes("#TITLE どりーむもーど");

        string text = TextDecoder.Decode(sjis, TextDecoder.BmsFallback, out string enc);

        Assert.Equal("#TITLE どりーむもーど", text);
        Assert.Equal("shift_jis", enc);
    }

    [Fact]
    public void Decode_Cp949_FallsBackWhenNotUtf8()
    {
        byte[] cp949 = Encoding.GetEncoding(949).GetBytes("Title: 하얀 그리움");

        string text = TextDecoder.Decode(cp949, new[] { 949 }, out _);

        Assert.Equal("Title: 하얀 그리움", text);
    }

    [Fact]
    public void Decode_CachedEncoding_ConsistentOnMultipleCalls()
    {
        byte[] sjis = Encoding.GetEncoding(932).GetBytes("#ARTIST テストアーティスト");

        string text1 = TextDecoder.Decode(sjis, TextDecoder.BmsFallback, out string enc1);
        string text2 = TextDecoder.Decode(sjis, TextDecoder.BmsFallback, out string enc2);

        Assert.Equal(text1, text2);
        Assert.Equal(enc1, enc2);
    }

    [Fact]
    public void Decode_Utf16AndUtf32Boms_AreDistinguishedCorrectly()
    {
        var utf32Le = Encoding.UTF32.GetPreamble().Concat(Encoding.UTF32.GetBytes("가나다")).ToArray();
        Assert.Equal("가나다", TextDecoder.Decode(utf32Le, TextDecoder.InfoFallback, out string enc32Le));
        Assert.Equal("utf-32", enc32Le);

        var utf32BeEnc = new UTF32Encoding(true, true);
        var utf32Be = utf32BeEnc.GetPreamble().Concat(utf32BeEnc.GetBytes("가나다")).ToArray();
        Assert.Equal("가나다", TextDecoder.Decode(utf32Be, TextDecoder.InfoFallback, out string enc32Be));
        Assert.Equal("utf-32be", enc32Be);

        var utf16Le = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("Hello")).ToArray();
        Assert.Equal("Hello", TextDecoder.Decode(utf16Le, TextDecoder.InfoFallback, out string enc16Le));
        Assert.Equal("utf-16le", enc16Le);

        var utf16Be = Encoding.BigEndianUnicode.GetPreamble().Concat(Encoding.BigEndianUnicode.GetBytes("World")).ToArray();
        Assert.Equal("World", TextDecoder.Decode(utf16Be, TextDecoder.InfoFallback, out string enc16Be));
        Assert.Equal("utf-16be", enc16Be);
    }

    [Fact]
    public void Decode_Utf8WithoutBomAndEmpty_ReturnsUtf8()
    {
        Assert.Equal("테스트", TextDecoder.Decode(Encoding.UTF8.GetBytes("테스트"), TextDecoder.InfoFallback, out string enc));
        Assert.Equal("utf-8", enc);

        Assert.Equal("", TextDecoder.Decode(System.Array.Empty<byte>(), TextDecoder.InfoFallback, out string encEmpty));
        Assert.Equal("utf-8", encEmpty);
    }

    [Fact]
    public void Decode_InvalidBytesAndUnsupportedCodePages_FallsBackToLossyUtf8()
    {
        byte[] invalid = { 0x80, 0xFF, 0xFE };
        TextDecoder.Decode(invalid, new[] { -1, 65001, 99999 }, out string enc);
        Assert.Equal("utf-8 (lossy)", enc);
    }

    [Fact]
    public void Decode_GbkBig5AndReadAllText_WorkCorrectly()
    {
        byte[] gbk = Encoding.GetEncoding(936).GetBytes("测试标题");
        Assert.Equal("测试标题", TextDecoder.Decode(gbk, new[] { 936 }, out string enc936));
        Assert.True(enc936.Equals("gb2312", StringComparison.OrdinalIgnoreCase) || enc936.Equals("gbk", StringComparison.OrdinalIgnoreCase), $"unexpected encoding: {enc936}");

        byte[] big5 = Encoding.GetEncoding(950).GetBytes("測試標題");
        Assert.Equal("測試標題", TextDecoder.Decode(big5, new[] { 950 }, out _));

        string temp = Path.Combine(Path.GetTempPath(), $"sxtg_txt_{Guid.NewGuid():N}.txt");
        try
        {
            File.WriteAllBytes(temp, gbk);
            Assert.Equal("测试标题", TextDecoder.ReadAllText(temp, new[] { 936 }));
        }
        finally { File.Delete(temp); }
    }
}
