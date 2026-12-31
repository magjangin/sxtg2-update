using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SixtarGateMod.Loaders;

/// <summary>
/// Reads user text files (info.txt, BMS headers) that may not be UTF-8.
/// UTF-8 (BOM or strict decode) first; if the bytes are not valid UTF-8, the given legacy code pages are tried in order
/// with strict decoding, and the first that decodes without error wins. 0 means the system ANSI code page
/// (what Notepad's "ANSI" saved on this PC: CP949 on Korean Windows, GBK on Chinese Windows).
/// <para>
/// CP949 한글 중 바이트가 모두 0xA1~0xDF인 짧은 글(예: "봄날")은 Shift-JIS로도 오류 없이 풀려 반각 가타카나("ｺｽｳｯ")가 된다.
/// 그래서 결과에 반각 가타카나만 있고 전각 가나·한자가 하나도 없으면 그 결과는 보류하고, 뒤 후보 중 한글이 대부분인 결과가
/// 나오면 그것을 쓴다(없으면 보류한 결과 그대로). v2.6.3.
/// v2.11.40: 한글의 둘째 바이트가 0xE0 이상이면 다음 글자와 묶여 드문 한자가 되어("사랑했지만" → "ｻ邯鉎ﾟﾁｸ") 위 규칙을 빠져나갔다.
/// Shift-JIS 결과는 바이트로도 확인해, 0x81~0x9F가 하나도 없으면(<see cref="HasShiftJisLeadByte"/>) 똑같이 보류한다.
/// </para>
/// </summary>
public static class TextDecoder
{
    /// <summary>
    /// System ANSI code page, then GBK, Big5, Shift-JIS, CP949. For info.txt.
    /// 이 순서만으로는 시스템 코드 페이지가 UTF-8(65001)인 PC에서 한국어 info.txt가 늘 GBK로 "오류 없이" 풀려 중국어 글자가 됐다.
    /// 그래서 순서대로 고르기 전에 <see cref="PickInfoCodePage"/>로 내용을 먼저 본다.
    /// </summary>
    public static readonly int[] InfoFallback = { 0, 936, 950, 932, 949 };
    /// <summary>Shift-JIS first (BMS convention), then the system ANSI code page. For BMS charts.</summary>
    public static readonly int[] BmsFallback = { 932, 0, 949, 936 };

    private static volatile bool _providerRegistered;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly UTF32Encoding Utf32Be = new(true, false);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Encoding> CachedEncodings = new();

    /// <summary>
    /// 텍스트 파일(BMS·info.txt·config.txt) 크기 상한(v2.11.57). 실제 차트는 수 MB를 넘지 않는다. 확장자만 .bms인 큰 파일(잘못 이름 붙인
    /// 음원·영상)을 통째로 읽어 문자열로 풀면 곡 스캔이 메모리를 수백 MB씩 쓰고 멈춘 듯 느려진다. 넘으면 읽지 않고
    /// <see cref="InvalidDataException"/>(일시적 실패가 아님 → 재시도·재스캔 대기 없음).
    /// </summary>
    public const long MaxTextBytes = 32L * 1024 * 1024;

    /// <summary>
    /// 이미지 파일(자켓·노트 스킨 PNG/JPG) 크기 상한(v2.12.20). <see cref="PngDecoder"/>는 해독 결과를 4천만 화소로 막지만 파일 바이트는
    /// 통째로 읽었다: 확장자만 .png/.jpg인 큰 파일(잘못 이름 붙인 영상·원본 이미지)이면 작업 스레드가 수백 MB~2GB를 한 번에 잡아
    /// 게임이 메모리 부족으로 멈출 수 있었다. 실제 자켓은 수 MB, 4096×4096 RGBA 무압축 PNG도 64MB다.
    /// </summary>
    public const long MaxImageBytes = 64L * 1024 * 1024;

    /// <summary>이미지 바이트(공유 읽기·일시 잠금 재시도). <see cref="MaxImageBytes"/>보다 크면 읽지 않고 <see cref="InvalidDataException"/>.</summary>
    public static byte[] ReadImageBytesShared(string path) => ReadAllBytesShared(path, MaxImageBytes);

    public static string ReadAllText(string path, int[] fallbackCodePages)
        => ReadAllText(path, fallbackCodePages, MaxTextBytes);

    internal static string ReadAllText(string path, int[] fallbackCodePages, long maxBytes)
        => DecodeNormalized(ReadAllBytesShared(path, maxBytes), fallbackCodePages);

    /// <summary>바이트 배열을 디코딩하고 단독 CR 및 NFD 자모 분리를 함께 정규화한다(맥 파일 일관 처리).</summary>
    internal static string DecodeNormalized(byte[] bytes, int[] fallbackCodePages)
        => TextNormalizer.Compose(NormalizeLoneCarriageReturns(Decode(bytes, fallbackCodePages, out _)));

    /// <summary>
    /// CR 하나로 줄을 나눈 옛 맥 형식 파일의 줄바꿈을 LF로 바꾼다. 읽는 쪽은 모두 LF로 줄을 나눠, 전에는 파일 전체가 한 줄이 되어
    /// 노트 없는 곡으로 읽혔다. CRLF·LF 파일은 받은 문자열을 그대로 돌려준다.
    /// </summary>
    internal static string NormalizeLoneCarriageReturns(string text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? "";
        for (int i = text.IndexOf('\r'); i >= 0; i = text.IndexOf('\r', i + 1))
        {
            if (i + 1 < text.Length && text[i + 1] == '\n') continue;
            return text.Replace("\r\n", "\n").Replace('\r', '\n');
        }
        return text;
    }

    /// <summary>
    /// 다른 프로그램(차트 편집기·메모장)이 열어 둔 파일도 읽는다. 크기만큼 한 번에 잡아 읽어 MemoryStream 경유 이중 복사를 없앴다(v2.6.3).
    /// </summary>
    public static byte[] ReadAllBytesShared(string path) => ReadAllBytesShared(path, long.MaxValue);

    /// <summary><paramref name="maxBytes"/>보다 큰 파일은 읽지 않고 <see cref="InvalidDataException"/>.</summary>
    internal static byte[] ReadAllBytesShared(string path, long maxBytes)
    {
        // 편집기가 저장하는 순간이나 백신 검사처럼 잠깐 독점으로 열린 파일은 조금 기다렸다 다시 읽는다(v2.11.42).
        for (int attempt = 1; ; attempt++)
        {
            try { return ReadAllBytesOnce(path, maxBytes); }
            catch (Exception ex) when (attempt < ReadAttempts && Managers.AtomicFile.IsTransient(ex))
            {
                System.Threading.Thread.Sleep(20 * attempt);
            }
        }
    }

    private const int ReadAttempts = 3;

    private static byte[] ReadAllBytesOnce(string path, long maxBytes)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        long length = fs.Length;
        if (length > maxBytes) throw TooLarge(path, length, maxBytes);
        if (length <= 0 || length > int.MaxValue)
        {
            // 길이를 모르는 특수 파일·비정상 크기: 예전처럼 끝까지 복사(상한까지만)
            using var ms = new MemoryStream();
            var chunk = new byte[81920];
            int n;
            while ((n = fs.Read(chunk, 0, chunk.Length)) > 0)
            {
                if (ms.Length + n > maxBytes) throw TooLarge(path, ms.Length + n, maxBytes);
                ms.Write(chunk, 0, n);
            }
            return ms.ToArray();
        }
        var buffer = new byte[length];
        int read = 0;
        while (read < buffer.Length)
        {
            int n = fs.Read(buffer, read, buffer.Length - read);
            if (n <= 0) break;
            read += n;
        }
        if (read < buffer.Length) Array.Resize(ref buffer, read); // 읽는 사이 줄어든 파일
        return buffer;
    }

    private static InvalidDataException TooLarge(string path, long length, long maxBytes)
    {
        bool image = maxBytes == MaxImageBytes;
        return new($"파일이 너무 큽니다({length.ToString("N0", CultureInfo.InvariantCulture)}바이트, {(image ? "이미지" : "텍스트")} 상한 {maxBytes.ToString("N0", CultureInfo.InvariantCulture)}바이트) — {(image ? "자켓·노트 스킨 이미지" : "차트·설정 파일")}가 아닌 것 같습니다: '{Path.GetFileName(path)}'");
    }

    public static string Decode(byte[] bytes, int[] fallbackCodePages, out string encodingName)
    {
        if (bytes == null || bytes.Length == 0)
        {
            encodingName = "utf-8";
            return "";
        }
        fallbackCodePages ??= Array.Empty<int>();
        if (TryDecodeBom(bytes, out string bomText, out encodingName))
            return bomText;

        try
        {
            encodingName = "utf-8";
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException) { }

        EnsureProvider();
        int ansi = AnsiCodePage();
        if (ReferenceEquals(fallbackCodePages, InfoFallback))
        {
            int picked = PickInfoCodePage(bytes, ansi);
            if (picked != 0 && TryDecodeStrict(picked, bytes, out string? pickedText, out encodingName)) return pickedText!;
        }
        if (TryDecodeFallbackCodePages(bytes, fallbackCodePages, ansi, out string fallbackText, out encodingName))
            return fallbackText;

        encodingName = "utf-8 (lossy)";
        return Encoding.UTF8.GetString(bytes);
    }

    private static bool TryDecodeFallbackCodePages(
        byte[] bytes, int[] fallbackCodePages, int ansi, out string decodedText, out string encodingName)
    {
        bool ansiTried = false;
        string? heldText = null;
        string heldName = "";
        foreach (int cp in fallbackCodePages)
        {
            int codePage = cp == 0 ? ansi : cp;
            if (codePage <= 0 || codePage == 65001) continue;
            if (codePage == ansi)
            {
                if (ansiTried) continue;
                ansiTried = true;
            }
            if (!TryDecodeStrict(codePage, bytes, out string? text, out string webName))
                continue;
            if (heldText == null && (IsHalfWidthKanaOnly(text!) || (codePage == 932 && !HasShiftJisLeadByte(bytes))))
            {
                heldText = text; // CP949 한글을 Shift-JIS로 잘못 푼 것일 수 있음: 뒤 후보를 더 본다
                heldName = webName;
                continue;
            }
            if (heldText != null && !ShouldOverrideHeldDecode(codePage, heldText, text!))
                continue;
            encodingName = webName;
            decodedText = text!;
            return true;
        }

        if (heldText != null)
        {
            encodingName = heldName;
            decodedText = heldText;
            return true;
        }

        decodedText = "";
        encodingName = "";
        return false;
    }

    private static bool ShouldOverrideHeldDecode(int codePage, string heldText, string candidate)
        => IsMostlyHangul(candidate) ||
            (codePage is 936 or 950 && HasHalfWidthKana(heldText) && !HasHalfWidthKana(candidate) && IsMostlyCjk(candidate));

    private static bool TryDecodeBom(byte[] bytes, out string text, out string encodingName)
    {
        if (bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xFE && bytes[2] == 0x00 && bytes[3] == 0x00)
        {
            encodingName = "utf-32";
            text = Encoding.UTF32.GetString(bytes, 4, bytes.Length - 4);
            return true;
        }
        if (bytes.Length >= 4 && bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0xFE && bytes[3] == 0xFF)
        {
            encodingName = "utf-32be";
            text = Utf32Be.GetString(bytes, 4, bytes.Length - 4);
            return true;
        }
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            encodingName = "utf-8";
            text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            return true;
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            encodingName = "utf-16le";
            text = Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            return true;
        }
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            encodingName = "utf-16be";
            text = Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
            return true;
        }
        text = "";
        encodingName = "";
        return false;
    }

    /// <summary>
    /// info.txt의 코드 페이지를 내용으로 고른다. 모르겠으면 0(= <see cref="InfoFallback"/> 순서대로).
    /// <list type="number">
    /// <item>풀었을 때 아는 키("곡 제목", "歌名", "曲名" …)가 가장 많이 나오는 쪽. 같으면 <see cref="InfoFallback"/>의 앞쪽.</item>
    /// <item>키가 영문뿐이고 시스템이 중국어·일본어가 아니면: 한글이 대부분이고 드문 음절이 없으면 CP949, 가나가 있고 Shift-JIS 쪽이 더 자연스러우면 Shift-JIS.</item>
    /// </list>
    /// </summary>
    internal static int PickInfoCodePage(byte[] bytes, int ansi)
    {
        EnsureProvider();
        int best = 0, bestKeys = 0;
        foreach (int cp in InfoFallback)
        {
            int codePage = cp == 0 ? ansi : cp;
            if (codePage <= 0 || !TryDecodeStrict(codePage, bytes, out string? text, out _)) continue;
            int keys = TrackInfoParser.CountKnownNativeKeys(NormalizeLoneCarriageReturns(text!));
            if (keys > bestKeys) { best = codePage; bestKeys = keys; }
        }
        if (best != 0 || ansi is 936 or 950 or 932) return best;

        double oddKorean = OddRatioAsCp949(bytes);
        if (oddKorean == 0.0 && TryDecodeStrict(949, bytes, out string? korean, out _) && IsMostlyHangul(korean!)) return 949;
        if (OddRatioAsShiftJis(bytes) < oddKorean && TryDecodeStrict(932, bytes, out string? japanese, out _) && HasFullWidthKana(japanese!)) return 932;
        return 0;
    }

    private static bool TryDecodeStrict(int codePage, byte[] bytes, out string? text, out string encodingName)
    {
        try
        {
            if (!CachedEncodings.TryGetValue(codePage, out var enc))
            {
                enc = Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
                CachedEncodings[codePage] = enc;
            }
            text = enc.GetString(bytes);
            encodingName = enc.WebName;
            return true;
        }
        catch (Exception ex) when (ex is DecoderFallbackException or ArgumentException or NotSupportedException)
        {
            text = null;
            encodingName = "";
            return false;
        }
    }

    /// <summary>Shift-JIS로 읽을 때 반각 가타카나가 되는 글자의 비율. 한국어 완성형은 한 음절이 반각 가타카나 두 글자로 바뀐다.</summary>
    internal static double OddRatioAsShiftJis(ReadOnlySpan<byte> bytes)
    {
        int total = 0, odd = 0;
        for (int i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] < 0x80) continue;
            total++;
            if (bytes[i] >= 0xA1 && bytes[i] <= 0xDF) odd++;
            else i++; // 2바이트 글자
        }
        return total == 0 ? 0.0 : (double)odd / total;
    }

    /// <summary>CP949로 읽을 때 확장 완성형(똠·뷁·궠…)이 되는 글자의 비율. Shift-JIS 가나·한자는 대부분 여기에 떨어진다.</summary>
    internal static double OddRatioAsCp949(ReadOnlySpan<byte> bytes)
    {
        int total = 0, odd = 0;
        for (int i = 0; i < bytes.Length; i++)
        {
            if (bytes[i] < 0x80) continue;
            total++;
            if (bytes[i] < 0xA1 || (i + 1 < bytes.Length && bytes[i + 1] < 0xA1)) odd++;
            i++; // CP949의 비ASCII는 모두 2바이트
        }
        return total == 0 ? 0.0 : (double)odd / total;
    }

    private static bool HasFullWidthKana(string text)
    {
        foreach (char c in text)
            if (c >= 0x3041 && c <= 0x30FE) return true;
        return false;
    }

    /// <summary>
    /// 0x81~0x9F 바이트가 하나라도 있는지. Shift-JIS의 히라가나·가타카나·문장 부호·1수준 한자는 모두 이 범위의 첫 바이트를 쓰므로
    /// 진짜 일본어 글에는 거의 항상 있고, KS X 1001 한글(두 바이트 모두 0xA1~0xFE)에는 없다.
    /// </summary>
    internal static bool HasShiftJisLeadByte(ReadOnlySpan<byte> bytes)
    {
        foreach (byte b in bytes)
            if (b >= 0x81 && b <= 0x9F) return true;
        return false;
    }

    /// <summary>반각 가타카나(U+FF61~FF9F)가 있고 전각 가나·한자는 하나도 없음 = 짧은 CP949 한글을 Shift-JIS로 푼 모양.</summary>
    internal static bool IsHalfWidthKanaOnly(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        bool halfWidth = false;
        foreach (char c in text)
        {
            if (c < 0x3040) continue;
            if (c >= 0xFF61 && c <= 0xFF9F) halfWidth = true;
            else if (c <= 0x30FF || (c >= 0x3400 && c <= 0x4DBF) || (c >= 0x4E00 && c <= 0x9FFF)) return false;
        }
        return halfWidth;
    }

    /// <summary>한글 음절·자모가 하나 이상이고 ASCII·공백이 아닌 글자의 2/3 이상이 한글.</summary>
    internal static bool IsMostlyHangul(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        int hangul = 0, other = 0;
        foreach (char c in text)
        {
            if (c < 0x80 || char.IsWhiteSpace(c)) continue;
            if ((c >= 0xAC00 && c <= 0xD7A3) || (c >= 0x3130 && c <= 0x318F) || (c >= 0x1100 && c <= 0x11FF)) hangul++;
            else other++;
        }
        return hangul > 0 && hangul * 3 >= (hangul + other) * 2;
    }

    /// <summary>반각 가타카나(U+FF61~FF9F)가 하나라도 포함되어 있는지.</summary>
    internal static bool HasHalfWidthKana(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (char c in text)
            if (c >= 0xFF61 && c <= 0xFF9F) return true;
        return false;
    }

    /// <summary>CJK 한자가 하나 이상이고 ASCII·공백이 아닌 글자의 2/3 이상이 CJK 한자.</summary>
    internal static bool IsMostlyCjk(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        int cjk = 0, other = 0;
        foreach (char c in text)
        {
            if (c < 0x80 || char.IsWhiteSpace(c)) continue;
            if ((c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF)) cjk++;
            else other++;
        }
        return cjk > 0 && cjk * 3 >= (cjk + other) * 2;
    }

    private static int _ansiCodePage = -1;

    private static int AnsiCodePage()
    {
        if (_ansiCodePage >= 0) return _ansiCodePage;
        int system = 0, culture = 0;
        try { if (OperatingSystem.IsWindows()) system = (int)GetACP(); }
        catch (Exception) { } // kernel32가 없는 환경(테스트 러너 등): 문화권 값으로
        try { culture = CultureInfo.CurrentCulture.TextInfo.ANSICodePage; }
        catch (Exception) { } // 문화권 정보를 못 읽으면 시스템 값만
        return _ansiCodePage = PickAnsiCodePage(system, culture);
    }

    /// <summary>
    /// 메모장의 "ANSI"는 Windows 시스템 로캘(비유니코드 프로그램용 언어, <c>GetACP</c>)이다. 전에는 .NET 문화권(표시 언어)의
    /// ANSI 코드 페이지를 써서, 표시 언어는 영어·시스템 로캘은 한국어인 PC에서 CP949 info.txt가 ANSI 후보 없이
    /// GBK(936)로 먼저 "오류 없이" 풀려 중국어 글자로 깨졌다. 시스템 값이 CJK면 그것, 아니면 문화권 값, 둘 다 아니면 0.
    /// CJK 2바이트 페이지만: 1252 같은 1바이트 페이지는 무엇이든 "풀어" 버린다. v2.7.3.
    /// </summary>
    internal static int PickAnsiCodePage(int systemAcp, int cultureAcp)
        => IsCjkCodePage(systemAcp) ? systemAcp : IsCjkCodePage(cultureAcp) ? cultureAcp : 0;

    private static bool IsCjkCodePage(int cp) => cp is 932 or 936 or 949 or 950;

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern uint GetACP();

    private static void EnsureProvider()
    {
        if (_providerRegistered) return;
        try { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); }
        catch (Exception) { } // 이미 등록됐거나 등록 불가: 이후 GetEncoding이 실패하면 위에서 다음 후보로 넘어감
        _providerRegistered = true;
    }
}
