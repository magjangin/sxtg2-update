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

    // 시스템 코드 페이지가 UTF-8(65001)이면 후보에 ANSI가 없어, 한국어·일본어 info.txt가 늘 GBK로 "오류 없이" 풀렸다.
    [Theory]
    [InlineData(949, "곡 제목 : 봄날\n아티스트 : 화영왕", 0, 949)]
    [InlineData(949, "제목 : 하얀 그리움", 936, 949)]
    [InlineData(949, "title : 하얀 그리움", 0, 949)]
    [InlineData(932, "曲名 : どりーむもーど", 0, 932)]
    [InlineData(932, "title : どりーむもーど", 0, 932)]
    [InlineData(936, "歌名 : 樱花\n难度 : 1, 4", 0, 936)]
    [InlineData(950, "歌名 : 櫻花\n難度 : 1, 4", 0, 950)]
    [InlineData(936, "title : 樱花", 936, 0)] // 영문 키뿐이고 중국어 윈도우면 예전 순서 그대로
    public void PickInfoCodePage_ChoosesByContent(int written, string text, int ansi, int expected)
        => Assert.Equal(expected, TextDecoder.PickInfoCodePage(Encoding.GetEncoding(written).GetBytes(text), ansi));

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

    // v2.6.3: 바이트가 모두 0xA1~0xDF인 짧은 CP949 한글은 Shift-JIS로도 오류 없이 풀려 반각 가타카나가 됐다.
    [Theory]
    [InlineData("#TITLE 봄날\n#00111:01")]
    [InlineData("#TITLE 봄날 (Remix)\n#ARTIST DJ\n")]
    public void Decode_ShortCp949Bms_IsNotMisreadAsHalfWidthKatakana(string original)
    {
        byte[] cp949 = Encoding.GetEncoding(949).GetBytes(original);
        Assert.Equal(original.Replace("봄날", "ｺｽｳｯ"), Encoding.GetEncoding(932, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback).GetString(cp949)); // 전제: SJIS로도 풀림

        Assert.Equal(original, TextDecoder.Decode(cp949, TextDecoder.BmsFallback, out string enc));
        Assert.NotEqual("shift_jis", enc);
    }

    // v2.11.40: 둘째 바이트가 0xE0 이상인 음절이 있으면 Shift-JIS로 풀 때 드문 한자가 섞여("ｻ邯鉎ﾟﾁｸ") 반각 가타카나 규칙을 빠져나갔다.
    [Theory]
    [InlineData("#TITLE 사랑했지만\n#00111:01\n")]
    [InlineData("#TITLE 고래사냥\n#ARTIST 송창식\n")]
    [InlineData("#TITLE 낭만고양이\n")]
    [InlineData("#TITLE 깊은 밤을 날아서\n")]
    [InlineData("#TITLE 물고기자리\n")]
    public void Decode_Cp949BmsWithRareKanjiInShiftJis_IsReadAsHangul(string original)
    {
        byte[] cp949 = Encoding.GetEncoding(949).GetBytes(original);

        Assert.Equal(original, TextDecoder.Decode(cp949, TextDecoder.BmsFallback, out string enc));
        Assert.NotEqual("shift_jis", enc);
    }

    // 0x81~0x9F가 없어 보류되는 진짜 일본어(2수준 한자만, 반각 가타카나만)도 한글로 풀리지 않으면 Shift-JIS 그대로.
    [Theory]
    [InlineData("#TITLE 鵺\n")]
    [InlineData("#TITLE ｱｲﾄﾞﾙ\n")]
    [InlineData("#TITLE 冥\n")]
    [InlineData("#TITLE 卑弥呼\n#ARTIST 蒼穹\n")]
    public void Decode_JapaneseTitles_StayShiftJis(string original)
    {
        byte[] sjis = Encoding.GetEncoding(932).GetBytes(original);

        Assert.Equal(original, TextDecoder.Decode(sjis, TextDecoder.BmsFallback, out string enc));
        Assert.Equal("shift_jis", enc);
    }

    [Fact]
    public void Decode_GenuineHalfWidthKatakana_StaysShiftJis()
    {
        // 한글로 풀리지 않는 진짜 반각 가타카나 제목은 보류했던 Shift-JIS 결과를 그대로 쓴다.
        byte[] sjis = Encoding.GetEncoding(932).GetBytes("#TITLE ﾃｽﾄ\n#00111:01");
        Assert.Equal("#TITLE ﾃｽﾄ\n#00111:01", TextDecoder.Decode(sjis, TextDecoder.BmsFallback, out string enc));
        Assert.Equal("shift_jis", enc);

        // 전각 가나가 섞이면 처음부터 Shift-JIS로 확정
        byte[] mixed = Encoding.GetEncoding(932).GetBytes("#TITLE ﾃｽﾄ テスト");
        Assert.Equal("#TITLE ﾃｽﾄ テスト", TextDecoder.Decode(mixed, TextDecoder.BmsFallback, out string encMixed));
        Assert.Equal("shift_jis", encMixed);
    }

    [Theory]
    [InlineData("ｺｽｳｯ", true)]
    [InlineData("#TITLE ｺｽｳｯ", true)]
    [InlineData("ﾃｽﾄ テスト", false)]
    [InlineData("ﾃｽﾄ 漢字", false)]
    [InlineData("plain ascii", false)]
    [InlineData("봄날", false)]
    public void IsHalfWidthKanaOnly_Classifies(string text, bool expected)
        => Assert.Equal(expected, TextDecoder.IsHalfWidthKanaOnly(text));

    [Theory]
    [InlineData("#TITLE 봄날", true)]
    [InlineData("별빛 ★ 축제", true)]
    [InlineData("봄 測試標題", false)]
    [InlineData("ascii only", false)]
    public void IsMostlyHangul_Classifies(string text, bool expected)
        => Assert.Equal(expected, TextDecoder.IsMostlyHangul(text));

    [Fact]
    public void ReadAllBytesShared_WaitsForBriefExclusiveLock()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"sxtg_lock_{Guid.NewGuid():N}.bms");
        File.WriteAllBytes(temp, new byte[] { 7, 8, 9 });
        try
        {
            using (new FileStream(temp, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Assert.ThrowsAny<IOException>(() => TextDecoder.ReadAllBytesShared(temp)); // 계속 잠겨 있으면 예외 그대로
            Assert.Equal(new byte[] { 7, 8, 9 }, TextDecoder.ReadAllBytesShared(temp));
            Assert.Throws<FileNotFoundException>(() => TextDecoder.ReadAllBytesShared(temp + ".none"));
        }
        finally { File.Delete(temp); }
    }

    [Fact]
    public void ReadAllBytesShared_ReadsWhileAnotherHandleWrites()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"sxtg_bytes_{Guid.NewGuid():N}.bms");
        try
        {
            using (var writer = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
            {
                writer.Write(new byte[] { 1, 2, 3, 4 });
                writer.Flush();
                Assert.Equal(new byte[] { 1, 2, 3, 4 }, TextDecoder.ReadAllBytesShared(temp));
            }
            File.WriteAllBytes(temp, Array.Empty<byte>());
            Assert.Empty(TextDecoder.ReadAllBytesShared(temp));
        }
        finally { File.Delete(temp); }
    }

    [Fact]
    public void NormalizeLoneCarriageReturns_SplitsOldMacFiles_KeepsOthersAsIs()
    {
        Assert.Equal("#BPM 120\n#00111:01\n", TextDecoder.NormalizeLoneCarriageReturns("#BPM 120\r#00111:01\r"));
        Assert.Equal("a\n\nb", TextDecoder.NormalizeLoneCarriageReturns("a\r\r\nb"));
        foreach (string same in new[] { "", "a\r\nb\r\n", "a\nb\n", "ab" })
            Assert.Same(same, TextDecoder.NormalizeLoneCarriageReturns(same));
    }

    [Fact]
    public void ReadAllText_RefusesFilesOverTheCap_NotTransient()
    {
        string temp = Path.Combine(Path.GetTempPath(), $"sxtg_cap_{Guid.NewGuid():N}.bms");
        try
        {
            File.WriteAllText(temp, "#BPM 120\n#00111:01\n");
            Assert.Equal("#BPM 120\n#00111:01\n", TextDecoder.ReadAllText(temp, TextDecoder.BmsFallback, maxBytes: 19)); // 딱 상한
            var ex = Assert.Throws<InvalidDataException>(() => TextDecoder.ReadAllText(temp, TextDecoder.BmsFallback, maxBytes: 18));
            Assert.Contains("19바이트", ex.Message);
            Assert.False(SixtarGateMod.Managers.AtomicFile.IsTransient(ex)); // 재시도·재스캔 대기 대상 아님
            Assert.Equal(19, TextDecoder.ReadAllBytesShared(temp).Length); // 세이브 바이트 읽기는 상한 없음
            Assert.Equal(19, TextDecoder.ReadImageBytesShared(temp).Length); // 이미지는 64MB 상한(v2.12.20)
            Assert.Equal(32L * 1024 * 1024, TextDecoder.MaxTextBytes);
            Assert.Equal(64L * 1024 * 1024, TextDecoder.MaxImageBytes);
        }
        finally { File.Delete(temp); }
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

    [Theory]
    [InlineData(949, 1252, 949)]   // 표시 언어 영어 + 시스템 로캘 한국어: 메모장 ANSI는 CP949
    [InlineData(1252, 949, 949)]   // 시스템 값이 CJK가 아니면 문화권 값
    [InlineData(932, 949, 932)]    // 둘 다 CJK면 시스템 값
    [InlineData(1252, 1252, 0)]    // 1바이트 페이지는 후보에서 뺌
    [InlineData(0, 0, 0)]
    [InlineData(65001, 936, 936)]  // 시스템이 UTF-8 베타(65001)면 문화권 값
    public void PickAnsiCodePage_PrefersSystemLocale(int system, int culture, int expected)
        => Assert.Equal(expected, TextDecoder.PickAnsiCodePage(system, culture));

    [Fact]
    public void Decode_Cp949Hangul_NeedsCp949BeforeGbk()
    {
        // CP949 한글은 GBK로도 오류 없이 풀린다: 그래서 시스템 ANSI(CP949)가 후보 맨 앞에 와야 한다(v2.7.3).
        byte[] cp949 = Encoding.GetEncoding(949).GetBytes("안녕하세요");
        Assert.NotEqual("안녕하세요", TextDecoder.Decode(cp949, new[] { 936, 949 }, out _));
        Assert.Equal("안녕하세요", TextDecoder.Decode(cp949, new[] { 949, 936 }, out _));
    }

    [Fact]
    public void Decode_GbkBms_IsNotMisreadAsShiftJisMojibake()
    {
        // Shift-JIS(932)로도 오류 없이 풀려 heldText로 보류되는 GBK 바이트가 936에서 정상 CJK로 채택되는지 확인
        const string sample = "#TITLE 测试\n#00111:01";
        byte[] gbk = Encoding.GetEncoding(936).GetBytes(sample);
        Assert.Equal(sample, TextDecoder.Decode(gbk, TextDecoder.BmsFallback, out string enc));
        Assert.NotEqual("shift_jis", enc);

        const string sample2 = "#TITLE 中文标题\n#ARTIST 作曲\n";
        byte[] gbk2 = Encoding.GetEncoding(936).GetBytes(sample2);
        Assert.Equal(sample2, TextDecoder.Decode(gbk2, new[] { 932, 936 }, out string enc2));
        Assert.NotEqual("shift_jis", enc2);
    }

    [Theory]
    [InlineData("#TITLE 测试", true)]
    [InlineData("中文标题", true)]
    [InlineData("봄날", false)]
    [InlineData("ascii only", false)]
    public void IsMostlyCjk_Classifies(string text, bool expected)
        => Assert.Equal(expected, TextDecoder.IsMostlyCjk(text));

    [Fact]
    public void Decode_NullInputs_HandleGracefully()
    {
        Assert.Equal("", TextDecoder.Decode(null!, null!, out string enc));
        Assert.Equal("utf-8", enc);
        Assert.False(TextDecoder.IsHalfWidthKanaOnly(null!));
        Assert.False(TextDecoder.IsMostlyHangul(null!));
        Assert.False(TextDecoder.HasHalfWidthKana(null!));
        Assert.False(TextDecoder.IsMostlyCjk(null!));
    }

    [Fact]
    public void Decode_AllSupportedBoms_ReturnExpectedEncoding()
    {
        const string sample = "곡名♪";
        byte[] utf8 = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes(sample)).ToArray();
        Assert.Equal(sample, TextDecoder.Decode(utf8, Array.Empty<int>(), out string e8));
        Assert.Equal("utf-8", e8);

        byte[] utf16Le = new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes(sample)).ToArray();
        Assert.Equal(sample, TextDecoder.Decode(utf16Le, Array.Empty<int>(), out string e16le));
        Assert.Equal("utf-16le", e16le);

        byte[] utf16Be = new byte[] { 0xFE, 0xFF }.Concat(Encoding.BigEndianUnicode.GetBytes(sample)).ToArray();
        Assert.Equal(sample, TextDecoder.Decode(utf16Be, Array.Empty<int>(), out string e16be));
        Assert.Equal("utf-16be", e16be);

        byte[] utf32Le = new byte[] { 0xFF, 0xFE, 0x00, 0x00 }.Concat(Encoding.UTF32.GetBytes(sample)).ToArray();
        Assert.Equal(sample, TextDecoder.Decode(utf32Le, Array.Empty<int>(), out string e32le));
        Assert.Equal("utf-32", e32le);

        byte[] utf32Be = new byte[] { 0x00, 0x00, 0xFE, 0xFF }.Concat(new UTF32Encoding(true, false).GetBytes(sample)).ToArray();
        Assert.Equal(sample, TextDecoder.Decode(utf32Be, Array.Empty<int>(), out string e32be));
        Assert.Equal("utf-32be", e32be);
    }

    [Fact]
    public void DecodeNormalized_ComposesNfdAndNormalizesLoneCr()
    {
        // macOS NFD("가") + 단독 CR 줄바꿈 -> NFC("가") + LF
        byte[] bytes = Encoding.UTF8.GetBytes("ConfigVersion=6\r제목=\u1100\u1161");
        Assert.Equal("ConfigVersion=6\n제목=가", TextDecoder.DecodeNormalized(bytes, TextDecoder.InfoFallback));
    }
}
