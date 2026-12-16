using System.IO.Compression;
using System.Text;
using SixtarGateMod.Loaders;
using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

/// <summary>
/// 파일에서 읽는 파서 전부에 고정 시드로 변형한 입력을 넣어, 예외가 밖으로 나가지 않는지 본다(105차, v2.11.56).
/// 사용자가 넣는 곡 폴더(BMS·info.txt·자켓 PNG)와 모드가 쓰는 캐시 파일은 깨질 수 있고, 여기서 새는 예외는 곡 스캔 전체를 멈춘다.
/// 시드가 고정이라 실패는 항상 재현된다. 2026-12-14 실행(BMS 6,000개·PNG 20,000개)에서는 예외 0건.
/// </summary>
public class ParserFuzzTests
{
    private static readonly string[] Seeds =
    {
        "#BPM 150\n#PLAYER 1\n#WAV01 a.wav\n#BPM01 200\n#00111:01010101\n#00112:0001\n#00151:0100000001\n#00102:0.75\n#00103:96\n#00208:01\n#00301:0101\n#00416:0100\n#00956:01\n",
        "#BPM 180\n#00111:010\n#00151:0100\n#00153:0200\n#00211:000100\n#WAV001 x.ogg\n#001001:001002\n",
        "*---\n#TITLE 곡\n#ARTIST a\n#00116:0300\n#00216:0200\n#00416:0300\n#00102:1000\n#00103:FF\n",
        "title=곡 # 주석\nartist = a\nbpm=180\nKeyLabel1 = A ; B\nfingerprint=x\n0x1234 2 a b\n",
    };

    private const string Alphabet = "#:=0123456789ABCDEFZz \t\r\n.-+/,;\u3000\uFFFF\0";

    private static string Mutate(Random r, string s)
    {
        var sb = new StringBuilder(s);
        int n = r.Next(1, 8);
        for (int k = 0; k < n && sb.Length > 0; k++)
        {
            int p = r.Next(sb.Length);
            switch (r.Next(5))
            {
                case 0: sb[p] = Alphabet[r.Next(Alphabet.Length)]; break;
                case 1: sb.Remove(p, Math.Min(r.Next(1, 6), sb.Length - p)); break;
                case 2: sb.Insert(p, Alphabet[r.Next(Alphabet.Length)]); break;
                case 3: { int q = r.Next(sb.Length); sb.Insert(p, sb.ToString(q, Math.Min(r.Next(1, 30), sb.Length - q))); break; }
                default: sb.Insert(p, new string('0', r.Next(1, 400))); break;
            }
        }
        return sb.ToString();
    }

    private static void NoThrow(List<string> failures, string name, string input, Action call)
    {
        try { call(); }
        catch (Exception ex)
        {
            if (failures.Count < 10)
                failures.Add($"{name}: {ex.GetType().Name} {ex.Message} | 입력={input.Replace("\n", "\\n").Replace("\r", "\\r").Replace("\0", "\\0")}");
        }
    }

    [Fact]
    public void TextParsers_NeverThrowOnMutatedInput()
    {
        var r = new Random(20261214);
        var failures = new List<string>();
        for (int i = 0; i < 1500; i++)
        {
            string s = Mutate(r, Seeds[i % Seeds.Length]);
            string[] lines = s.Split('\n');
            NoThrow(failures, "BmsParser.Parse(span)", s, () => BmsParser.Parse(s.AsSpan()));
            NoThrow(failures, "BmsParser.Parse(lines)", s, () => BmsParser.Parse(lines));
            NoThrow(failures, "SxtgBmsConverter.Convert", s, () => SxtgBmsConverter.Convert(s, out _, out _));
            NoThrow(failures, "SxtgBmsConverter.NormalizeValueWidth", s, () => SxtgBmsConverter.NormalizeValueWidth(s, out _));
            NoThrow(failures, "GameBmsNormalizer.Normalize", s, () => GameBmsNormalizer.Normalize(s, out _));
            NoThrow(failures, "TrackInfoParser.ParseLines", s, () => TrackInfoParser.ParseLines(lines));
            NoThrow(failures, "TrackInfoParser.NormalizeMetadataText", s, () => TrackInfoParser.NormalizeMetadataText(s));
            NoThrow(failures, "ModConfigParser.ParseLines", s, () => ModConfigParser.ParseLines(lines));
            NoThrow(failures, "BuildFingerprint.Parse", s, () => BuildFingerprint.Parse(lines));
            NoThrow(failures, "IcfCacheFile.Parse", s, () => IcfCacheFile.Parse(s, "x"));
            NoThrow(failures, "SteamManifest.Field", s, () => SteamManifest.Field(s, "buildid"));
            byte[] bytes = Encoding.UTF8.GetBytes(s);
            NoThrow(failures, "TextDecoder.Decode", s, () => TextDecoder.Decode(bytes, TextDecoder.BmsFallback, out _));
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact]
    public void TextDecoder_NeverThrowsOnArbitraryBytesAndBoms()
    {
        byte[][] boms =
        {
            Array.Empty<byte>(),
            new byte[] { 0xEF, 0xBB, 0xBF },
            new byte[] { 0xFF, 0xFE },
            new byte[] { 0xFE, 0xFF },
            new byte[] { 0xFF, 0xFE, 0x00, 0x00 },
            new byte[] { 0x00, 0x00, 0xFE, 0xFF },
        };
        var r = new Random(20261216);
        var failures = new List<string>();
        for (int i = 0; i < 1500; i++)
        {
            byte[] bom = boms[i % boms.Length];
            int len = r.Next(0, 64);
            byte[] bytes = new byte[bom.Length + len];
            bom.CopyTo(bytes, 0);
            for (int k = 0; k < len; k++)
                bytes[bom.Length + k] = r.Next(3) == 0 ? (byte)r.Next(0x80, 0x100) : (byte)r.Next(0x20, 0x100);
            NoThrow(failures, "TextDecoder.BmsFallback", Convert.ToHexString(bytes), () => TextDecoder.Decode(bytes, TextDecoder.BmsFallback, out _));
            NoThrow(failures, "TextDecoder.InfoFallback", Convert.ToHexString(bytes), () => TextDecoder.Decode(bytes, TextDecoder.InfoFallback, out _));
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    private static byte[] MakeMinimalPng(int w, int h, byte bitDepth, byte colorType, byte[] rawScanlines, byte[]? plte = null, byte[]? trns = null)
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        void Chunk(string type, byte[] data)
        {
            ms.Write(new[] { (byte)(data.Length >> 24), (byte)(data.Length >> 16), (byte)(data.Length >> 8), (byte)data.Length });
            ms.Write(Encoding.ASCII.GetBytes(type));
            ms.Write(data);
            ms.Write(new byte[4]); // PngDecoder는 CRC를 검증하지 않음
        }
        Chunk("IHDR", new byte[] { (byte)(w >> 24), (byte)(w >> 16), (byte)(w >> 8), (byte)w, (byte)(h >> 24), (byte)(h >> 16), (byte)(h >> 8), (byte)h, bitDepth, colorType, 0, 0, 0 });
        if (plte != null) Chunk("PLTE", plte);
        if (trns != null) Chunk("tRNS", trns);
        using (var zms = new MemoryStream())
        {
            using (var z = new ZLibStream(zms, CompressionLevel.Fastest, leaveOpen: true)) z.Write(rawScanlines);
            Chunk("IDAT", zms.ToArray());
        }
        Chunk("IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    [Fact]
    public void PngDecoder_NeverThrowsOnCorruptedFile()
    {
        // 8-bit RGBA, 1-bit grayscale, 4-bit palette+tRNS, 16-bit RGBA 4종 PNG의 바이트를 변형·절단해 전 경로를 퍼징한다.
        byte[][] pngSeeds =
        {
            Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAYAAABytg0kAAAAFklEQVR4AWP4z8DwHwqZGRgY/jMwMAAvWAX7x8dkpgAAAABJRU5ErkJggg=="),
            MakeMinimalPng(4, 2, 1, 0, new byte[] { 0, 0xA0, 0, 0x50 }),
            MakeMinimalPng(2, 2, 4, 3, new byte[] { 0, 0x01, 0, 0x10 }, plte: new byte[] { 255, 0, 0, 0, 255, 0 }, trns: new byte[] { 128, 255 }),
            MakeMinimalPng(2, 2, 16, 6, new byte[2 * (1 + 2 * 8)]),
        };
        var r = new Random(20261214);
        var failures = new List<string>();
        for (int i = 0; i < 5000; i++)
        {
            var b = (byte[])pngSeeds[i % pngSeeds.Length].Clone();
            int n = r.Next(1, 6);
            for (int k = 0; k < n; k++) b[r.Next(b.Length)] = (byte)r.Next(256);
            if (r.Next(10) == 0) Array.Resize(ref b, r.Next(b.Length));
            int maxWidth = r.Next(-1, 8);
            NoThrow(failures, "PngDecoder.TryDecode", Convert.ToBase64String(b), () => PngDecoder.TryDecode(b, maxWidth, out _, out _, out _));
        }
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}
