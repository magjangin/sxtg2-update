using System.IO.Compression;
using SixtarGateMod.Loaders;
using Xunit;

namespace SixtarGateMod.Tests;

public class PngDecoderTests
{
    // PngDecoder는 CRC를 검사하지 않으므로 시험용 PNG는 CRC를 0으로 채운다.
    private static byte[] Chunk(string type, byte[] data)
    {
        var ms = new MemoryStream();
        void Be(int v) { ms.WriteByte((byte)(v >> 24)); ms.WriteByte((byte)(v >> 16)); ms.WriteByte((byte)(v >> 8)); ms.WriteByte((byte)v); }
        Be(data.Length);
        ms.Write(System.Text.Encoding.ASCII.GetBytes(type));
        ms.Write(data);
        Be(0);
        return ms.ToArray();
    }

    private static byte[] Png(int w, int h, int colorType, byte[] rawScanlines, int bitDepth = 8, int interlace = 0,
        byte[]? plte = null, byte[]? trns = null, bool truncate = false)
    {
        var ihdr = new byte[13];
        void Be(int o, int v) { ihdr[o] = (byte)(v >> 24); ihdr[o + 1] = (byte)(v >> 16); ihdr[o + 2] = (byte)(v >> 8); ihdr[o + 3] = (byte)v; }
        Be(0, w); Be(4, h);
        ihdr[8] = (byte)bitDepth; ihdr[9] = (byte)colorType; ihdr[12] = (byte)interlace;

        var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Fastest, leaveOpen: true)) zs.Write(rawScanlines);
        byte[] idat = z.ToArray();
        if (truncate) idat = idat[..(idat.Length / 2)];

        var png = new MemoryStream();
        png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        png.Write(Chunk("IHDR", ihdr));
        if (plte != null) png.Write(Chunk("PLTE", plte));
        if (trns != null) png.Write(Chunk("tRNS", trns));
        png.Write(Chunk("IDAT", idat));
        png.Write(Chunk("IEND", Array.Empty<byte>()));
        return png.ToArray();
    }

    [Fact]
    public void Rgb_NoFilter_OutputsRowsBottomUpWithOpaqueAlpha()
    {
        // 위 행: 빨강, 초록 / 아래 행: 파랑, 흰색 (각 행 앞에 필터 바이트 0)
        var raw = new byte[]
        {
            0, 255, 0, 0,   0, 255, 0,
            0, 0, 0, 255,   255, 255, 255,
        };
        Assert.True(PngDecoder.TryDecode(Png(2, 2, 2, raw), 0, out int w, out int h, out var rgba));
        Assert.Equal((2, 2), (w, h));
        // Unity 텍스처는 맨 아래 행부터: 먼저 파랑, 흰색, 그다음 빨강, 초록
        Assert.Equal(new byte[] { 0, 0, 255, 255, 255, 255, 255, 255, 255, 0, 0, 255, 0, 255, 0, 255 }, rgba);
    }

    [Fact]
    public void Rgba_SubFilter_AddsLeftPixel()
    {
        // 한 행, 필터 1(Sub): 두 번째 픽셀은 왼쪽 값에 더해진다
        var raw = new byte[] { 1, 10, 20, 30, 40, 1, 1, 1, 1 };
        Assert.True(PngDecoder.TryDecode(Png(2, 1, 6, raw), 0, out _, out _, out var rgba));
        Assert.Equal(new byte[] { 10, 20, 30, 40, 11, 21, 31, 41 }, rgba);
    }

    [Fact]
    public void Gray_UpFilter_AddsRowAbove()
    {
        var raw = new byte[] { 0, 100, 0, 2, 5, 5 }; // 2x2 회색조, 둘째 행은 Up 필터
        Assert.True(PngDecoder.TryDecode(Png(2, 2, 0, raw), 0, out _, out _, out var rgba));
        // 맨 아래(둘째) 행 먼저: 105, 5
        Assert.Equal(105, rgba[0]);
        Assert.Equal(5, rgba[4]);
    }

    [Fact]
    public void Palette_WithTrns_UsesPaletteAlpha()
    {
        var plte = new byte[] { 255, 0, 0, 0, 255, 0 };
        var trns = new byte[] { 128 }; // 0번만 반투명, 1번은 불투명(기본)
        var raw = new byte[] { 0, 0, 1 };
        Assert.True(PngDecoder.TryDecode(Png(2, 1, 3, raw, plte: plte, trns: trns), 0, out _, out _, out var rgba));
        Assert.Equal(new byte[] { 255, 0, 0, 128, 0, 255, 0, 255 }, rgba);
    }

    [Fact]
    public void Downscale_HalvesWithBoxFilterUntilItFits()
    {
        // 4x4 회색조: 왼쪽 두 열 0, 오른쪽 두 열 200 → 2x2는 0, 200
        var raw = new List<byte>();
        for (int y = 0; y < 4; y++) { raw.Add(0); raw.AddRange(new byte[] { 0, 0, 200, 200 }); }
        Assert.True(PngDecoder.TryDecode(Png(4, 4, 0, raw.ToArray()), 2, out int w, out int h, out var rgba));
        Assert.Equal((2, 2), (w, h));
        Assert.Equal(0, rgba[0]);
        Assert.Equal(200, rgba[4]);
    }

    [Fact]
    public void Interlaced_AndInvalidDepthCombos_AreRejectedForFallback()
    {
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 2, new byte[] { 0, 1, 2, 3 }, interlace: 1), 0, out _, out _, out _));
        // PNG 규격에 없는 조합: RGB 4비트, 팔레트 16비트, 회색조 3비트
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 2, new byte[] { 0, 0x12, 0x30 }, bitDepth: 4), 0, out _, out _, out _));
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 3, new byte[] { 0, 0, 0 }, bitDepth: 16, plte: new byte[] { 1, 2, 3 }), 0, out _, out _, out _));
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 0, new byte[] { 0, 0 }, bitDepth: 3), 0, out _, out _, out _));
    }

    // v2.6.3: 16비트·1/2/4비트는 예전엔 메인 스레드 LoadImage로 넘어가 자켓마다 끊김이 있었다.
    [Fact]
    public void Rgba16_KeepsHighByte_AndSubFilterStepsByEightBytes()
    {
        // 한 행 2픽셀, 필터 1(Sub): 둘째 픽셀 = 첫째 + (1,1,1,1,1,1,1,1) → 상위 바이트 각 +1
        var raw = new byte[] { 1, 0x10, 0xFF, 0x20, 0xFF, 0x30, 0xFF, 0x40, 0xFF, 1, 0, 1, 0, 1, 0, 1, 0 };
        Assert.True(PngDecoder.TryDecode(Png(2, 1, 6, raw, bitDepth: 16), 0, out int w, out int h, out var rgba));
        Assert.Equal((2, 1), (w, h));
        Assert.Equal(new byte[] { 0x10, 0x20, 0x30, 0x40, 0x11, 0x21, 0x31, 0x41 }, rgba);
    }

    [Fact]
    public void Rgb16_Gray16_GrayAlpha16_Decode()
    {
        Assert.True(PngDecoder.TryDecode(Png(1, 1, 2, new byte[] { 0, 0xAA, 0, 0xBB, 0, 0xCC, 0 }, bitDepth: 16), 0, out _, out _, out var rgb));
        Assert.Equal(new byte[] { 0xAA, 0xBB, 0xCC, 255 }, rgb);
        Assert.True(PngDecoder.TryDecode(Png(1, 1, 0, new byte[] { 0, 0x7F, 0xFF }, bitDepth: 16), 0, out _, out _, out var gray));
        Assert.Equal(new byte[] { 0x7F, 0x7F, 0x7F, 255 }, gray);
        Assert.True(PngDecoder.TryDecode(Png(1, 1, 4, new byte[] { 0, 0x40, 0, 0x80, 0 }, bitDepth: 16), 0, out _, out _, out var ga));
        Assert.Equal(new byte[] { 0x40, 0x40, 0x40, 0x80 }, ga);
    }

    [Fact]
    public void Gray1Bit_And2Bit_ScaleToFullRange()
    {
        // 1비트 10픽셀: 1010000011 → 바이트 0b10100000, 0b11000000 (행 끝 남는 비트는 무시)
        Assert.True(PngDecoder.TryDecode(Png(10, 1, 0, new byte[] { 0, 0b1010_0000, 0b1100_0000 }, bitDepth: 1), 0, out int w, out _, out var g1));
        Assert.Equal(10, w);
        var expected1 = new[] { 255, 0, 255, 0, 0, 0, 0, 0, 255, 255 };
        for (int x = 0; x < 10; x++) Assert.Equal(expected1[x], g1[x * 4]);

        // 2비트 4픽셀: 0,1,2,3 → 0,85,170,255
        Assert.True(PngDecoder.TryDecode(Png(4, 1, 0, new byte[] { 0, 0b00_01_10_11 }, bitDepth: 2), 0, out _, out _, out var g2));
        Assert.Equal(new byte[] { 0, 0, 0, 255, 85, 85, 85, 255, 170, 170, 170, 255, 255, 255, 255, 255 }, g2);
    }

    [Fact]
    public void Palette4Bit_WithTrns_AndOutOfRangeIndexFails()
    {
        var plte = new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 255 };
        var trns = new byte[] { 10 };
        // 4비트 3픽셀: 색인 0,2,1 → 바이트 0x02, 0x10 / 두 행, 둘째 행은 Up 필터(값 0 → 위 행과 같음)
        var raw = new byte[] { 0, 0x02, 0x10, 2, 0, 0 };
        Assert.True(PngDecoder.TryDecode(Png(3, 2, 3, raw, bitDepth: 4, plte: plte, trns: trns), 0, out _, out int h, out var rgba));
        Assert.Equal(2, h);
        Assert.Equal(new byte[] { 255, 0, 0, 10, 0, 0, 255, 255, 0, 255, 0, 255 }, rgba[..12]);
        Assert.Equal(rgba[..12], rgba[12..]);

        // 팔레트에 없는 색인 5는 실패(LoadImage 폴백)
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 3, new byte[] { 0, 0x50 }, bitDepth: 4, plte: plte), 0, out _, out _, out _));
    }

    [Fact]
    public void TruncatedImageData_ReturnsFalse()
    {
        var big = new List<byte>();
        for (int y = 0; y < 64; y++) { big.Add(0); big.AddRange(Enumerable.Range(0, 64 * 3).Select(i => (byte)(i * 7 + y))); }
        Assert.False(PngDecoder.TryDecode(Png(64, 64, 2, big.ToArray(), truncate: true), 0, out _, out _, out _));
    }

    [Fact]
    public void HugeDeclaredSize_IsRejectedWithoutAllocating()
    {
        // 헤더만 큰 PNG: 상한(MaxPixels) 때문에 해독 버퍼를 잡기 전에 false
        Assert.False(PngDecoder.TryDecode(Png(7000, 7000, 2, new byte[] { 0, 0, 0, 0 }), 0, out _, out _, out _));
        Assert.False(PngDecoder.TryDecode(Png(20000, 1, 2, new byte[] { 0, 0, 0, 0 }), 0, out _, out _, out _));
    }

    [Fact]
    public void NotAPng_ReturnsFalse()
        => Assert.False(PngDecoder.TryDecode(new byte[64], 0, out _, out _, out _));

    [Fact]
    public void CorruptedZlibStream_ReturnsFalseWithoutThrowing()
    {
        var ihdr = new byte[13];
        ihdr[3] = 2; ihdr[7] = 2; ihdr[8] = 8; ihdr[9] = 6;
        var png = new MemoryStream();
        png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        png.Write(Chunk("IHDR", ihdr));
        png.Write(Chunk("IDAT", new byte[] { 0xFF, 0x00, 0xDE, 0xAD, 0xBE, 0xEF }));
        png.Write(Chunk("IEND", Array.Empty<byte>()));
        Assert.False(PngDecoder.TryDecode(png.ToArray(), 0, out _, out _, out _));
    }

    [Fact]
    public void AverageAndPaethFilters_DecodeCorrectly()
    {
        // 2x2 회색조: 0행 [10, 20] (None), 1행 [30, 40]을 Average(3)로 인코딩:
        // x=0: avg(0,10)=5 → raw=25; x=1: avg(30,20)=25 → raw=15
        var rawAvg = new byte[] { 0, 10, 20, 3, 25, 15 };
        Assert.True(PngDecoder.TryDecode(Png(2, 2, 0, rawAvg), 0, out _, out _, out var rgbaAvg));
        Assert.Equal(30, rgbaAvg[0]);
        Assert.Equal(40, rgbaAvg[4]);

        // 2x2 회색조: 0행 [10, 20] (None), 1행 [30, 40]을 Paeth(4)로 인코딩:
        // x=0: a=0,b=10,c=0 -> p=10 -> b=10 -> raw=20
        // x=1: a=30,b=20,c=10 -> p=40 -> pa=10,pb=20,pc=30 -> a=30 -> raw=10
        var rawPaeth = new byte[] { 0, 10, 20, 4, 20, 10 };
        Assert.True(PngDecoder.TryDecode(Png(2, 2, 0, rawPaeth), 0, out _, out _, out var rgbaPaeth));
        Assert.Equal(30, rgbaPaeth[0]);
        Assert.Equal(40, rgbaPaeth[4]);
    }

    [Fact]
    public void GrayAlpha_AndMultiIdat_DecodeCorrectly()
    {
        var raw = new byte[] { 0, 80, 128, 200, 255 };
        var ihdr = new byte[13];
        ihdr[3] = 2; ihdr[7] = 1; ihdr[8] = 8; ihdr[9] = 4; // Gray+Alpha
        var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Fastest, leaveOpen: true)) zs.Write(raw);
        byte[] idat = z.ToArray();
        int mid = idat.Length / 2;

        var png = new MemoryStream();
        png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        png.Write(Chunk("IHDR", ihdr));
        png.Write(Chunk("IDAT", idat[..mid]));
        png.Write(Chunk("IDAT", idat[mid..]));
        png.Write(Chunk("IEND", Array.Empty<byte>()));

        Assert.True(PngDecoder.TryDecode(png.ToArray(), 0, out int w, out int h, out var rgba));
        Assert.Equal((2, 1), (w, h));
        Assert.Equal(new byte[] { 80, 80, 80, 128, 200, 200, 200, 255 }, rgba);
    }

    [Fact]
    public void UnsupportedTrnsOrBadFilter_ReturnsFalse()
    {
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 2, new byte[] { 0, 1, 2, 3 }, trns: new byte[] { 0, 0, 0, 0, 0, 0 }), 0, out _, out _, out _));
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 0, new byte[] { 5, 100 }), 0, out _, out _, out _));
    }

    [Fact]
    public void CorruptedZlibData_CatchesIOExceptionAndReturnsFalse()
    {
        // 유효하지 않은 zlib 바이트가 IDAT에 들어간 경우 예외 없이 false 반환
        var png = new MemoryStream();
        png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var ihdr = new byte[13];
        ihdr[3] = 1; ihdr[7] = 1; ihdr[8] = 8; ihdr[9] = 2; // RGB 1x1
        png.Write(Chunk("IHDR", ihdr));
        png.Write(Chunk("IDAT", new byte[] { 0x78, 0x9C, 0xFF, 0xFF, 0x00, 0x00, 0x01 })); // 손상된 zlib 스트림
        png.Write(Chunk("IEND", Array.Empty<byte>()));

        Assert.False(PngDecoder.TryDecode(png.ToArray(), 0, out _, out _, out _));
    }

    [Fact]
    public void PaletteMissingOrIndexOutOfRange_ReturnsFalse()
    {
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 3, new byte[] { 0, 0 }), 0, out _, out _, out _));
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 3, new byte[] { 0, 5 }, plte: new byte[] { 10, 20, 30 }), 0, out _, out _, out _));
    }

    [Fact]
    public void GrayscaleWithTrns_AndBadChunkLength_ReturnFalse()
    {
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 0, new byte[] { 0, 128 }, trns: new byte[] { 0, 0 }), 0, out _, out _, out _));

        var badChunk = Png(1, 1, 2, new byte[] { 0, 1, 2, 3 });
        badChunk[8] = 0xFF; // negative chunk length in IHDR
        Assert.False(PngDecoder.TryDecode(badChunk, 0, out _, out _, out _));
    }

    /// <summary>예전 방식(전체 해독 후 2×2 평균 반복)으로 기대값을 만든다.</summary>
    private static (int W, int H, byte[] Rgba) ReferenceDownscale(int w, int h, byte[] px, int maxWidth)
    {
        while (maxWidth > 0 && (w > maxWidth || h > maxWidth) && w >= 2 && h >= 2)
        {
            int nw = w / 2, nh = h / 2;
            var half = new byte[nw * nh * 4];
            for (int y = 0; y < nh; y++)
                for (int x = 0; x < nw; x++)
                    for (int c = 0; c < 4; c++)
                    {
                        int s0 = (y * 2) * w * 4 + x * 8 + c, s1 = s0 + w * 4;
                        half[(y * nw + x) * 4 + c] = (byte)((px[s0] + px[s0 + 4] + px[s1] + px[s1 + 4] + 2) >> 2);
                    }
            (w, h, px) = (nw, nh, half);
        }
        return (w, h, px);
    }

    [Theory]
    [InlineData(6, 37, 23, 8)]   // RGBA, 홀수 크기, 두 번 축소
    [InlineData(2, 16, 9, 8)]    // RGB, 홀수 높이
    [InlineData(0, 33, 40, 16)]  // 회색조, 홀수 너비
    [InlineData(4, 20, 20, 5)]   // 회색+알파, 두 번 축소
    [InlineData(6, 64, 3, 32)]   // 높이 3 → 한 번 축소 후 높이 1에서 멈춤
    public void FusedFirstHalving_MatchesFullDecodeThenDownscale(int colorType, int w, int h, int maxWidth)
    {
        int ch = colorType switch { 0 => 1, 2 => 3, 4 => 2, _ => 4 };
        var rng = new Random(w * 131 + h * 7 + colorType);
        var raw = new List<byte>();
        for (int y = 0; y < h; y++)
        {
            raw.Add((byte)rng.Next(5)); // 필터 0~4 섞기
            var row = new byte[w * ch];
            rng.NextBytes(row);
            raw.AddRange(row);
        }
        byte[] png = Png(w, h, colorType, raw.ToArray());

        Assert.True(PngDecoder.TryDecode(png, 0, out int fw, out int fh, out var full));
        Assert.Equal((w, h), (fw, fh));
        var expected = ReferenceDownscale(fw, fh, full, maxWidth);

        Assert.True(PngDecoder.TryDecode(png, maxWidth, out int dw, out int dh, out var got));
        Assert.Equal((expected.W, expected.H), (dw, dh));
        Assert.Equal(expected.Rgba, got);
    }

    [Fact]
    public void FusedFirstHalving_BadPaletteIndexInDroppedTopRow_StillFails()
    {
        // 높이 3: 맨 윗줄은 축소 때 버려지지만, 잘못된 팔레트 색인 판정은 예전처럼 false
        var plte = new byte[] { 1, 2, 3, 4, 5, 6 };
        var raw = new byte[] { 0, 5, 0, /* y0: 색인 5(범위 밖) */ 0, 1, 1, /* y1 */ 0, 0, 1 /* y2 */ };
        Assert.False(PngDecoder.TryDecode(Png(2, 3, 3, raw, plte: plte), 1, out _, out _, out _));
        Assert.False(PngDecoder.TryDecode(Png(2, 3, 3, raw, plte: plte), 0, out _, out _, out _));
    }

    [Fact]
    public void Downscale_OddDimensionsAndHeightOne_StopCleanly()
    {
        var raw5x5 = new List<byte>();
        for (int y = 0; y < 5; y++) { raw5x5.Add(0); raw5x5.AddRange(new byte[5]); }
        Assert.True(PngDecoder.TryDecode(Png(5, 5, 0, raw5x5.ToArray()), 2, out int w5, out int h5, out _));
        Assert.Equal((2, 2), (w5, h5));

        var raw8x1 = new byte[1 + 8];
        Assert.True(PngDecoder.TryDecode(Png(8, 1, 0, raw8x1), 4, out int w8, out int h8, out _));
        Assert.Equal((8, 1), (w8, h8)); // h < 2 이므로 0 높이로 축소되지 않고 그대로 유지
    }

    [Fact]
    public void HugeDeclaredSize_DoesNotNeedIdatToRejectEarly()
    {
        // IHDR 직후 MaxPixels 초과로 차단되므로 IDAT가 비정상이어도 즉시 false
        var ihdr = new byte[13];
        ihdr[2] = 0x20; ihdr[6] = 0x20; ihdr[8] = 8; ihdr[9] = 6; // 8192 x 8192 = 67M > MaxPixels
        var png = new MemoryStream();
        png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        png.Write(Chunk("IHDR", ihdr));
        png.Write(Chunk("IDAT", new byte[] { 1, 2, 3 }));
        png.Write(Chunk("IEND", Array.Empty<byte>()));
        Assert.False(PngDecoder.TryDecode(png.ToArray(), 0, out _, out _, out _));
    }

    [Fact]
    public void ChunkOrderingPlteValidationAndBitDepth_RejectMalformedPngs()
    {
        // IDAT before IHDR
        var ihdr = new byte[13];
        ihdr[3] = 1; ihdr[7] = 1; ihdr[8] = 8; ihdr[9] = 0;
        var outOfOrder = new MemoryStream();
        outOfOrder.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        outOfOrder.Write(Chunk("IDAT", new byte[] { 0x78, 0x9C }));
        outOfOrder.Write(Chunk("IHDR", ihdr));
        outOfOrder.Write(Chunk("IEND", Array.Empty<byte>()));
        Assert.False(PngDecoder.TryDecode(outOfOrder.ToArray(), 0, out _, out _, out _));

        // Duplicate IHDR
        var dupIhdr = new MemoryStream();
        dupIhdr.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        dupIhdr.Write(Chunk("IHDR", ihdr));
        dupIhdr.Write(Chunk("IHDR", ihdr));
        dupIhdr.Write(Chunk("IEND", Array.Empty<byte>()));
        Assert.False(PngDecoder.TryDecode(dupIhdr.ToArray(), 0, out _, out _, out _));

        // Invalid PLTE length (not divisible by 3) & RGB at 4 bits (not a PNG combination; 4-bit gray is valid since v2.6.3) & short buffer
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 3, new byte[] { 0, 0 }, plte: new byte[] { 1, 2 }), 0, out _, out _, out _));
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 2, new byte[] { 0, 0 }, bitDepth: 4), 0, out _, out _, out _));
        Assert.False(PngDecoder.TryDecode(new byte[16], 0, out _, out _, out _));
    }

    [Fact]
    public void PaethFilter_SelectsUpperLeftCBranch()
    {
        // 0행 [20, 30] (None), 1행 x=0은 Paeth(0,20,0)=20이므로 246 -> (246+20)&255 = 10, x=1은 a=10, b=30, c=20 -> p=20 -> pc=0으로 c(20) 선택, diff=5 -> 25
        var raw = new byte[] { 0, 20, 30, 4, 246, 5 };
        Assert.True(PngDecoder.TryDecode(Png(2, 2, 0, raw), 0, out _, out _, out var rgba));
        Assert.Equal(10, rgba[0]);
        Assert.Equal(25, rgba[4]);
    }

    [Fact]
    public void NullInputOversizedTrnsAndWidthDownscale_WorkAsExpected()
    {
        Assert.False(PngDecoder.TryDecode(null!, 0, out _, out _, out _));

        var plte = new byte[3 * 2];
        var bigTrns = new byte[257];
        Assert.False(PngDecoder.TryDecode(Png(1, 1, 3, new byte[] { 0, 0 }, plte: plte, trns: bigTrns), 0, out _, out _, out _));

        // 4x2 grayscale: width > maxWidth(2) alone triggers downscale to 2x1
        var raw = new byte[] { 0, 10, 10, 20, 20, 0, 10, 10, 20, 20 };
        Assert.True(PngDecoder.TryDecode(Png(4, 2, 0, raw), 2, out int w, out int h, out _));
        Assert.Equal((2, 1), (w, h));
    }

    [Fact]
    public void EmptyLeadingIdat_AndExactMaxWidth_DecodeWithoutDownscale()
    {
        var raw = new byte[] { 0, 10, 20, 0, 30, 40 };
        var ihdr = new byte[13];
        ihdr[3] = 2; ihdr[7] = 2; ihdr[8] = 8; ihdr[9] = 0;
        var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.Fastest, leaveOpen: true)) zs.Write(raw);

        var png = new MemoryStream();
        png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        png.Write(Chunk("IHDR", ihdr));
        png.Write(Chunk("IDAT", Array.Empty<byte>()));
        png.Write(Chunk("IDAT", z.ToArray()));
        png.Write(Chunk("IEND", Array.Empty<byte>()));

        Assert.True(PngDecoder.TryDecode(png.ToArray(), 2, out int w, out int h, out var rgba));
        Assert.Equal((2, 2), (w, h));
        Assert.Equal(30, rgba[0]);
    }
}
