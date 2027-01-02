using System;
using System.IO;
using System.IO.Compression;

namespace SixtarGateMod.Loaders;

public static partial class PngDecoder
{
    /// <summary>
    /// 압축을 풀며 한 행씩 RGBA로 편다. 깨진 데이터면 null.
    /// 첫 2×2 축소를 해독과 합친다(v2.10.1): 축소될 그림은 전체 해상도 RGBA(w*h*4)를 통째로 잡지 않고, 행 2개(w*4 ×2)와
    /// 절반 크기 결과만 잡는다. 4K 자켓(3840×2160) 기준 최대 메모리 33MB → 8MB, 작업 스레드의 대형 객체 힙(LOH) 할당·GC 부담 감소.
    /// 출력은 예전(전체 해독 후 축소)과 바이트 단위로 같다: 아래→위 순서의 행 2j, 2j+1을 같은 식으로 평균한다.
    /// </summary>
    private static byte[]? DecodeRows(PngInfo png, int maxWidth, out int width, out int height)
    {
        int w = png.Width, h = png.Height;
        int channels = png.ColorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, _ => 4 };
        // 필터의 "왼쪽 픽셀" 간격(바이트). 8비트 미만은 1바이트, 16비트는 채널당 2바이트.
        int bpp = Math.Max(1, channels * png.BitDepth / 8);
        int stride = (int)(((long)w * channels * png.BitDepth + 7) / 8); // 크기 상한(MaxPixels) 안이라 int를 넘지 않는다
        var cur = new byte[stride];
        var prev = new byte[stride];

        bool fuseHalf = NeedsHalving(maxWidth, w, h);
        int halfW = w / 2, halfH = h / 2;
        width = fuseHalf ? halfW : w;
        height = fuseHalf ? halfH : h;
        var pixels = new byte[width * height * 4];
        byte[] rowOdd = fuseHalf ? new byte[w * 4] : pixels;
        byte[] rowEven = fuseHalf ? new byte[w * 4] : pixels;

        try
        {
            using var z = new ZLibStream(png.OpenIdat(), CompressionMode.Decompress);
            for (int y = 0; y < h; y++)
            {
                int filter = z.ReadByte();
                if ((uint)filter > 4u) return null;
                if (!ReadExact(z, cur)) return null;
                UnfilterRow(filter, cur, prev, bpp);

                // Expand to RGBA, writing rows bottom-up. 축소를 합칠 때는 행 버퍼에 펴고 짝(아래→위 2j+1, 2j)이 차면 평균한다.
                // 높이가 홀수면 맨 윗줄(r = h-1)은 예전처럼 버려지지만, 잘못된 팔레트 색인 판정은 같게 하려고 펴기는 한다.
                int r = h - 1 - y;
                bool inPair = r < halfH * 2;
                byte[] dst = (r & 1) == 1 && inPair ? rowOdd : rowEven;
                int o = fuseHalf ? 0 : r * w * 4;
                if (!ExpandRowRgba(cur, dst, o, w, png.ColorType, png.BitDepth, png.Palette, png.PaletteAlpha)) return null;
                if (fuseHalf && (r & 1) == 0 && inPair)
                    AverageRowPair(rowEven, rowOdd, pixels, (r >> 1) * halfW * 4, halfW);
                (prev, cur) = (cur, prev);
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            return null;
        }
        return pixels;
    }

    private static void UnfilterRow(int filter, byte[] cur, byte[] prev, int bpp)
    {
        switch (filter)
        {
            case 1:
                for (int x = bpp; x < cur.Length; x++)
                    cur[x] = (byte)(cur[x] + cur[x - bpp]);
                break;
            case 2:
                for (int x = 0; x < cur.Length; x++)
                    cur[x] = (byte)(cur[x] + prev[x]);
                break;
            case 3:
                for (int x = 0; x < cur.Length; x++)
                {
                    int a = x >= bpp ? cur[x - bpp] : 0;
                    cur[x] = (byte)(cur[x] + ((a + prev[x]) >> 1));
                }
                break;
            case 4:
                for (int x = 0; x < cur.Length; x++)
                {
                    int a = x >= bpp ? cur[x - bpp] : 0;
                    int b = prev[x];
                    int c = x >= bpp ? prev[x - bpp] : 0;
                    int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                    cur[x] = (byte)(cur[x] + (pa <= pb && pa <= pc ? a : pb <= pc ? b : c));
                }
                break;
        }
    }

    private static void AverageRowPair(byte[] row0, byte[] row1, byte[] dst, int d, int halfWidth)
        => AverageRowPair(row0, 0, row1, 0, dst, d, halfWidth);

    /// <summary>RGBA 두 행(s0, s1)을 2×2 상자 평균(반올림)으로 반 폭 한 행에 쓴다.</summary>
    private static void AverageRowPair(byte[] a, int s0, byte[] b, int s1, byte[] dst, int d, int halfWidth)
    {
        for (int x = 0; x < halfWidth; x++, s0 += 8, s1 += 8, d += 4)
        {
            dst[d]     = (byte)((a[s0]     + a[s0 + 4] + b[s1]     + b[s1 + 4] + 2) >> 2);
            dst[d + 1] = (byte)((a[s0 + 1] + a[s0 + 5] + b[s1 + 1] + b[s1 + 5] + 2) >> 2);
            dst[d + 2] = (byte)((a[s0 + 2] + a[s0 + 6] + b[s1 + 2] + b[s1 + 6] + 2) >> 2);
            dst[d + 3] = (byte)((a[s0 + 3] + a[s0 + 7] + b[s1 + 3] + b[s1 + 7] + 2) >> 2);
        }
    }

    /// <summary>필터를 푼 한 행을 RGBA로 펴서 <paramref name="pixels"/>의 <paramref name="o"/>부터 쓴다. 잘못된 팔레트 색인이면 false.</summary>
    private static bool ExpandRowRgba(byte[] cur, byte[] pixels, int o, int w, int colorType, int bitDepth, byte[]? palette, byte[]? paletteAlpha)
    {
        if (bitDepth == 16)
        {
            ExpandRow16Bit(cur, pixels, o, w, colorType);
            return true;
        }
        if (bitDepth != 8)
            return ExpandRowSubByte(cur, pixels, o, w, colorType, bitDepth, palette, paletteAlpha);
        return ExpandRow8Bit(cur, pixels, o, w, colorType, palette, paletteAlpha);
    }

    private static bool ExpandRow8Bit(byte[] cur, byte[] pixels, int o, int w, int colorType, byte[]? palette, byte[]? paletteAlpha)
    {
        switch (colorType)
        {
            case 6:
                // 가장 흔한 RGBA(8-bit): 픽셀당 호출 대신 행 단위로 한 번 복사한다.
                Buffer.BlockCopy(cur, 0, pixels, o, w * 4);
                return true;
            case 2:
                for (int x = 0, s = 0; x < w; x++, o += 4, s += 3)
                {
                    pixels[o] = cur[s]; pixels[o + 1] = cur[s + 1]; pixels[o + 2] = cur[s + 2]; pixels[o + 3] = 255;
                }
                return true;
            case 0:
                for (int x = 0; x < w; x++, o += 4)
                {
                    pixels[o] = pixels[o + 1] = pixels[o + 2] = cur[x]; pixels[o + 3] = 255;
                }
                return true;
            case 3:
                int maxIdx = palette!.Length / 3;
                for (int x = 0; x < w; x++, o += 4)
                {
                    int idx = cur[x];
                    if (idx >= maxIdx) return false;
                    WritePalettePixel(pixels, o, palette, paletteAlpha, idx);
                }
                return true;
            default: // 4
                for (int x = 0, s = 0; x < w; x++, o += 4, s += 2)
                {
                    pixels[o] = pixels[o + 1] = pixels[o + 2] = cur[s]; pixels[o + 3] = cur[s + 1];
                }
                return true;
        }
    }

    /// <summary>16비트 행은 상위 바이트만 취해 RGBA로 편다.</summary>
    private static void ExpandRow16Bit(byte[] cur, byte[] pixels, int o, int w, int colorType)
    {
        switch (colorType)
        {
            case 6:
                for (int x = 0, s = 0; x < w; x++, o += 4, s += 8)
                {
                    pixels[o] = cur[s]; pixels[o + 1] = cur[s + 2]; pixels[o + 2] = cur[s + 4]; pixels[o + 3] = cur[s + 6];
                }
                break;
            case 2:
                for (int x = 0, s = 0; x < w; x++, o += 4, s += 6)
                {
                    pixels[o] = cur[s]; pixels[o + 1] = cur[s + 2]; pixels[o + 2] = cur[s + 4]; pixels[o + 3] = 255;
                }
                break;
            case 4:
                for (int x = 0, s = 0; x < w; x++, o += 4, s += 4)
                {
                    pixels[o] = pixels[o + 1] = pixels[o + 2] = cur[s]; pixels[o + 3] = cur[s + 2];
                }
                break;
            default: // 0
                for (int x = 0, s = 0; x < w; x++, o += 4, s += 2)
                {
                    pixels[o] = pixels[o + 1] = pixels[o + 2] = cur[s]; pixels[o + 3] = 255;
                }
                break;
        }
    }

    /// <summary>1/2/4비트 행: 한 바이트에 여러 픽셀(높은 비트가 왼쪽). 회색조는 0~255로 늘리고 팔레트는 색인으로 읽는다.</summary>
    private static bool ExpandRowSubByte(byte[] cur, byte[] pixels, int o, int w, int colorType, int bitDepth, byte[]? palette, byte[]? paletteAlpha)
    {
        int mask = (1 << bitDepth) - 1;
        int scale = 255 / mask; // 1비트 255, 2비트 85, 4비트 17
        for (int x = 0; x < w; x++, o += 4)
        {
            int bit = x * bitDepth;
            int v = (cur[bit >> 3] >> (8 - bitDepth - (bit & 7))) & mask;
            if (colorType == 0)
            {
                pixels[o] = pixels[o + 1] = pixels[o + 2] = (byte)(v * scale); pixels[o + 3] = 255;
            }
            else
            {
                if (palette == null || v * 3 + 2 >= palette.Length) return false;
                WritePalettePixel(pixels, o, palette, paletteAlpha, v);
            }
        }
        return true;
    }

    private static void WritePalettePixel(byte[] pixels, int o, byte[] palette, byte[]? paletteAlpha, int idx)
    {
        int p = idx * 3;
        pixels[o] = palette[p];
        pixels[o + 1] = palette[p + 1];
        pixels[o + 2] = palette[p + 2];
        pixels[o + 3] = paletteAlpha != null && idx < paletteAlpha.Length ? paletteAlpha[idx] : (byte)255;
    }
}
