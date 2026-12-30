using System;
using System.IO;
using System.IO.Compression;

namespace SixtarGateMod.Loaders;

/// <summary>
/// Minimal managed PNG decoder so jackets can be decoded off the main thread. The game build strips Unity's async
/// texture path (DownloadHandlerTexture's constructor: "Method not found"), and ImageConversion.LoadImage must run
/// on the main thread (~50-100 ms per 1080p PNG).
/// Supports non-interlaced PNGs of color type 0/2/3/4/6 (gray, RGB, palette (+tRNS), gray+alpha, RGBA) at 8 bits,
/// plus 16 bits for 0/2/4/6 (high byte kept) and 1/2/4 bits for gray and palette (v2.6.3: these used to fall back to
/// LoadImage on the main thread, a 50-100 ms hitch per jacket).
/// Output is RGBA32 with rows bottom-up (Unity texture origin), optionally box-downscaled to maxWidth
/// (the first halving is fused into decoding, so a downscaled image never holds a full-size RGBA buffer, v2.10.1).
/// Anything else (interlaced, gray/RGB tRNS color key) returns false and the caller falls back to LoadImage.
/// </summary>
public static class PngDecoder
{
    private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

    /// <summary>
    /// 이보다 큰 그림은 해독하지 않고 false(호출자가 Unity LoadImage로 폴백). 16384×16384 PNG는 해독 버퍼만 2GB 가까이
    /// 잡혀 작업 스레드에서 메모리 부족이 나므로, 자켓·노트 스킨으로 쓰는 크기(8K급까지)로 제한한다.
    /// </summary>
    internal const long MaxPixels = 40_000_000;

    public static bool TryDecode(byte[] file, int maxWidth, out int width, out int height, out byte[] rgba)
    {
        width = height = 0;
        rgba = Array.Empty<byte>();
        if (file == null || file.Length < 33) return false;
        for (int i = 0; i < 8; i++) if (file[i] != Signature[i]) return false;

        using var png = new PngInfo(file);
        if (!ReadChunks(file, png)) return false;
        byte[]? pixels = DecodeRows(png, maxWidth, out int w, out int h);
        if (pixels == null) return false;

        // Halve with a 2x2 box filter until it fits; the largest on-screen jacket is far smaller than 1080p sources.
        // 첫 단계는 DecodeRows가 해독과 함께 했고, 그래도 크면 여기서 마저 줄인다.
        while (NeedsHalving(maxWidth, w, h))
        {
            int nw = w / 2, nh = h / 2;
            var half = new byte[nw * nh * 4];
            int rowBytes = w * 4;
            for (int y = 0; y < nh; y++)
                AverageRowPair(pixels, (y * 2) * rowBytes, pixels, (y * 2 + 1) * rowBytes, half, y * nw * 4, nw);
            pixels = half;
            w = nw;
            h = nh;
        }

        width = w;
        height = h;
        rgba = pixels;
        return true;
    }

    private static bool NeedsHalving(int maxWidth, int w, int h) => maxWidth > 0 && (w > maxWidth || h > maxWidth) && w >= 2 && h >= 2;

    /// <summary>청크에서 모은 값과 압축 데이터 위치. IDAT가 하나면 원본 배열을 그대로 읽고, 둘 이상일 때만 이어 붙인다.</summary>
    private sealed class PngInfo : IDisposable
    {
        public int Width, Height, ColorType, BitDepth;
        public byte[]? Palette, PaletteAlpha;
        public bool HasIdat => _idatOffset >= 0;

        private readonly byte[] _file;
        private int _idatOffset = -1, _idatLength;
        private MemoryStream? _joinedIdat;

        public PngInfo(byte[] file) => _file = file;

        public void AddIdat(int offset, int length)
        {
            if (_idatOffset < 0)
            {
                _idatOffset = offset;
                _idatLength = length;
                return;
            }
            if (_joinedIdat == null)
            {
                _joinedIdat = new MemoryStream(_idatLength + length);
                _joinedIdat.Write(_file, _idatOffset, _idatLength);
            }
            _joinedIdat.Write(_file, offset, length);
        }

        public Stream OpenIdat()
        {
            if (_joinedIdat == null) return new MemoryStream(_file, _idatOffset, _idatLength, writable: false);
            _joinedIdat.Position = 0;
            return _joinedIdat;
        }

        public void Dispose() => _joinedIdat?.Dispose();
    }

    /// <summary>IEND(또는 파일 끝)까지 청크를 읽는다. 지원하지 않거나 깨진 파일이면 false.</summary>
    private static bool ReadChunks(byte[] file, PngInfo png)
    {
        const int ChunkIhdr = 0x49484452; // "IHDR"
        const int ChunkPlte = 0x504C5445; // "PLTE"
        const int ChunkTrns = 0x74524E53; // "tRNS"
        const int ChunkIdat = 0x49444154; // "IDAT"
        const int ChunkIend = 0x49454E44; // "IEND"

        bool sawIhdr = false;
        int pos = 8;
        while (pos + 8 <= file.Length)
        {
            int len = ReadInt(file, pos);
            int type = ReadInt(file, pos + 4);
            int data = pos + 8;
            if (len < 0 || len > file.Length - data - 4) return false;
            if (pos == 8 && type != ChunkIhdr) return false;

            switch (type)
            {
                case ChunkIhdr:
                    if (sawIhdr || len != 13 || !ReadHeader(file, data, png)) return false;
                    sawIhdr = true;
                    break;
                case ChunkPlte:
                    if (len == 0 || len > 768 || (len % 3) != 0) return false;
                    png.Palette = file.AsSpan(data, len).ToArray();
                    break;
                case ChunkTrns:
                    if (len > 256) return false;
                    png.PaletteAlpha = file.AsSpan(data, len).ToArray();
                    break;
                case ChunkIdat:
                    png.AddIdat(data, len);
                    break;
            }
            if (type == ChunkIend) break;
            pos = data + len + 4; // skip CRC
        }
        if (!sawIhdr || !png.HasIdat) return false;
        if (png.ColorType == 3 && png.Palette == null) return false;
        // 컬러 타입 0(회색조)·2(RGB)의 tRNS 투명색 키는 미지원이므로 Unity 폴백으로 넘긴다.
        return png.PaletteAlpha == null || (png.ColorType != 0 && png.ColorType != 2);
    }

    private static bool ReadHeader(byte[] file, int data, PngInfo png)
    {
        png.Width = ReadInt(file, data);
        png.Height = ReadInt(file, data + 4);
        png.BitDepth = file[data + 8];
        png.ColorType = file[data + 9];
        if (file[data + 10] != 0 || file[data + 11] != 0 || file[data + 12] != 0) return false; // 압축·필터 방식, 인터레이스
        return IsSupportedDepth(png.ColorType, png.BitDepth)
            && png.Width > 0 && png.Height > 0 && png.Width <= 16384 && png.Height <= 16384
            && (long)png.Width * png.Height <= MaxPixels;
    }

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
        if (bitDepth != 8)
            return ExpandRow(cur, pixels, o, w, colorType, bitDepth, palette, paletteAlpha);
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
                    int p = idx * 3;
                    pixels[o] = palette[p]; pixels[o + 1] = palette[p + 1]; pixels[o + 2] = palette[p + 2];
                    pixels[o + 3] = paletteAlpha != null && idx < paletteAlpha.Length ? paletteAlpha[idx] : (byte)255;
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

    private static bool IsSupportedDepth(int colorType, int bitDepth) => colorType switch
    {
        0 => bitDepth is 1 or 2 or 4 or 8 or 16,
        3 => bitDepth is 1 or 2 or 4 or 8,
        2 or 4 or 6 => bitDepth is 8 or 16,
        _ => false,
    };

    /// <summary>8비트가 아닌 한 행을 RGBA로 편다: 16비트는 상위 바이트, 1/2/4비트 회색조는 0~255로 늘리고 팔레트는 색인으로 읽는다.</summary>
    private static bool ExpandRow(byte[] cur, byte[] pixels, int o, int w, int colorType, int bitDepth, byte[]? palette, byte[]? paletteAlpha)
    {
        if (bitDepth == 16)
        {
            switch (colorType)
            {
                case 6:
                    for (int x = 0, s = 0; x < w; x++, o += 4, s += 8)
                    {
                        pixels[o] = cur[s]; pixels[o + 1] = cur[s + 2]; pixels[o + 2] = cur[s + 4]; pixels[o + 3] = cur[s + 6];
                    }
                    return true;
                case 2:
                    for (int x = 0, s = 0; x < w; x++, o += 4, s += 6)
                    {
                        pixels[o] = cur[s]; pixels[o + 1] = cur[s + 2]; pixels[o + 2] = cur[s + 4]; pixels[o + 3] = 255;
                    }
                    return true;
                case 4:
                    for (int x = 0, s = 0; x < w; x++, o += 4, s += 4)
                    {
                        pixels[o] = pixels[o + 1] = pixels[o + 2] = cur[s]; pixels[o + 3] = cur[s + 2];
                    }
                    return true;
                default: // 0
                    for (int x = 0, s = 0; x < w; x++, o += 4, s += 2)
                    {
                        pixels[o] = pixels[o + 1] = pixels[o + 2] = cur[s]; pixels[o + 3] = 255;
                    }
                    return true;
            }
        }

        // 1/2/4비트: 한 바이트에 여러 픽셀, 높은 비트가 왼쪽 픽셀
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
                pixels[o] = palette[v * 3]; pixels[o + 1] = palette[v * 3 + 1]; pixels[o + 2] = palette[v * 3 + 2];
                pixels[o + 3] = paletteAlpha != null && v < paletteAlpha.Length ? paletteAlpha[v] : (byte)255;
            }
        }
        return true;
    }

    private static bool ReadExact(Stream s, byte[] buf)
    {
        int read = 0;
        while (read < buf.Length)
        {
            int n = s.Read(buf, read, buf.Length - read);
            if (n <= 0) return false;
            read += n;
        }
        return true;
    }

    private static int ReadInt(byte[] b, int i) => (b[i] << 24) | (b[i + 1] << 16) | (b[i + 2] << 8) | b[i + 3];
}
