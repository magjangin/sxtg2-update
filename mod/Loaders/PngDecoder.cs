using System;
using System.IO;
using System.IO.Compression;

namespace SixtarGateMod.Loaders;

/// <summary>
/// Minimal managed PNG decoder so jackets can be decoded off the main thread. The game build strips Unity's async
/// texture path (DownloadHandlerTexture's constructor: "Method not found"), and ImageConversion.LoadImage must run
/// on the main thread (~50-100 ms per 1080p PNG).
/// Supports 8-bit, non-interlaced PNGs of color type 0/2/3/4/6 (gray, RGB, palette (+tRNS), gray+alpha, RGBA).
/// Output is RGBA32 with rows bottom-up (Unity texture origin), optionally box-downscaled to maxWidth.
/// Anything else returns false and the caller falls back to LoadImage.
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

        int w = 0, h = 0, colorType = 0;
        bool sawIhdr = false;
        byte[]? palette = null, paletteAlpha = null;
        int firstIdatOff = -1, firstIdatLen = 0;
        MemoryStream? multiIdat = null;

        const int ChunkIhdr = 0x49484452; // "IHDR"
        const int ChunkPlte = 0x504C5445; // "PLTE"
        const int ChunkTrns = 0x74524E53; // "tRNS"
        const int ChunkIdat = 0x49444154; // "IDAT"
        const int ChunkIend = 0x49454E44; // "IEND"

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
                    if (sawIhdr || len != 13) return false;
                    sawIhdr = true;
                    w = ReadInt(file, data);
                    h = ReadInt(file, data + 4);
                    int bitDepth = file[data + 8];
                    colorType = file[data + 9];
                    int compression = file[data + 10];
                    int filterMethod = file[data + 11];
                    int interlace = file[data + 12];
                    if (bitDepth != 8 || compression != 0 || filterMethod != 0 || interlace != 0) return false;
                    if (colorType != 0 && colorType != 2 && colorType != 3 && colorType != 4 && colorType != 6) return false;
                    if (w <= 0 || h <= 0 || w > 16384 || h > 16384 || (long)w * h > MaxPixels) return false;
                    break;
                case ChunkPlte:
                    if (len == 0 || len > 768 || (len % 3) != 0) return false;
                    palette = new byte[len];
                    Buffer.BlockCopy(file, data, palette, 0, len);
                    break;
                case ChunkTrns:
                    if (len > 256) return false;
                    paletteAlpha = new byte[len];
                    Buffer.BlockCopy(file, data, paletteAlpha, 0, len);
                    break;
                case ChunkIdat:
                    if (firstIdatOff < 0)
                    {
                        firstIdatOff = data;
                        firstIdatLen = len;
                    }
                    else
                    {
                        if (multiIdat == null)
                        {
                            multiIdat = new MemoryStream(firstIdatLen + len);
                            multiIdat.Write(file, firstIdatOff, firstIdatLen);
                        }
                        multiIdat.Write(file, data, len);
                    }
                    break;
            }
            if (type == ChunkIend) break;
            pos = data + len + 4; // skip CRC
        }
        if (!sawIhdr || firstIdatOff < 0 || w <= 0 || h <= 0 || w > 16384 || h > 16384 || (long)w * h > MaxPixels) return false;
        if (colorType == 3 && palette == null) return false;
        // 컬러 타입 0(회색조)·2(RGB)의 tRNS 투명색 키는 미지원이므로 Unity 폴백으로 넘긴다.
        if (paletteAlpha != null && (colorType == 0 || colorType == 2)) return false;

        int channels = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, _ => 4 };
        long strideLong = (long)w * channels;
        long pixLenLong = (long)w * h * 4;
        if (strideLong + 1 > int.MaxValue || pixLenLong > int.MaxValue) return false;
        int stride = (int)strideLong;
        var rowBuf = new byte[stride + 1];
        var cur = new byte[stride];
        var prev = new byte[stride];
        var pixels = new byte[(int)pixLenLong];

        using Stream idatStream = multiIdat != null
            ? multiIdat
            : new MemoryStream(file, firstIdatOff, firstIdatLen, writable: false);
        idatStream.Position = 0;
        try
        {
            using var z = new ZLibStream(idatStream, CompressionMode.Decompress);
            for (int y = 0; y < h; y++)
            {
                if (!ReadExact(z, rowBuf)) return false;
                int filter = rowBuf[0];
                if ((uint)filter > 4u) return false;
                Buffer.BlockCopy(rowBuf, 1, cur, 0, stride);
                switch (filter)
                {
                    case 0:
                        break;
                    case 1:
                        for (int x = channels; x < stride; x++)
                            cur[x] = (byte)(cur[x] + cur[x - channels]);
                        break;
                    case 2:
                        for (int x = 0; x < stride; x++)
                            cur[x] = (byte)(cur[x] + prev[x]);
                        break;
                    case 3:
                        for (int x = 0; x < stride; x++)
                        {
                            int a = x >= channels ? cur[x - channels] : 0;
                            cur[x] = (byte)(cur[x] + ((a + prev[x]) >> 1));
                        }
                        break;
                    case 4:
                        for (int x = 0; x < stride; x++)
                        {
                            int a = x >= channels ? cur[x - channels] : 0;
                            int b = prev[x];
                            int c = x >= channels ? prev[x - channels] : 0;
                            int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
                            cur[x] = (byte)(cur[x] + (pa <= pb && pa <= pc ? a : pb <= pc ? b : c));
                        }
                        break;
                }

                // Expand to RGBA, writing rows bottom-up.
                int o = (h - 1 - y) * w * 4;
                switch (colorType)
                {
                    case 6:
                        // 가장 흔한 RGBA(8-bit): 픽셀당 호출 대신 행 단위로 한 번 복사한다.
                        Buffer.BlockCopy(cur, 0, pixels, o, w * 4);
                        break;
                    case 2:
                        for (int x = 0, s = 0; x < w; x++, o += 4, s += 3)
                        {
                            pixels[o] = cur[s]; pixels[o + 1] = cur[s + 1]; pixels[o + 2] = cur[s + 2]; pixels[o + 3] = 255;
                        }
                        break;
                    case 0:
                        for (int x = 0; x < w; x++, o += 4)
                        {
                            pixels[o] = pixels[o + 1] = pixels[o + 2] = cur[x]; pixels[o + 3] = 255;
                        }
                        break;
                    case 3:
                        for (int x = 0; x < w; x++, o += 4)
                        {
                            int idx = cur[x];
                            if (idx * 3 + 2 >= palette!.Length) return false;
                            pixels[o] = palette[idx * 3]; pixels[o + 1] = palette[idx * 3 + 1]; pixels[o + 2] = palette[idx * 3 + 2];
                            pixels[o + 3] = paletteAlpha != null && idx < paletteAlpha.Length ? paletteAlpha[idx] : (byte)255;
                        }
                        break;
                    case 4:
                        for (int x = 0, s = 0; x < w; x++, o += 4, s += 2)
                        {
                            pixels[o] = pixels[o + 1] = pixels[o + 2] = cur[s]; pixels[o + 3] = cur[s + 1];
                        }
                        break;
                }
                (prev, cur) = (cur, prev);
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException)
        {
            return false;
        }

        // Halve with a 2x2 box filter until it fits; the largest on-screen jacket is far smaller than 1080p sources.
        while (maxWidth > 0 && (w > maxWidth || h > maxWidth) && w >= 2 && h >= 2)
        {
            int nw = w / 2, nh = h / 2;
            var half = new byte[nw * nh * 4];
            for (int y = 0; y < nh; y++)
            for (int x = 0; x < nw; x++)
            {
                int s0 = ((y * 2) * w + x * 2) * 4, s1 = s0 + w * 4, d = (y * nw + x) * 4;
                for (int k = 0; k < 4; k++)
                    half[d + k] = (byte)((pixels[s0 + k] + pixels[s0 + 4 + k] + pixels[s1 + k] + pixels[s1 + 4 + k] + 2) >> 2);
            }
            pixels = half;
            w = nw;
            h = nh;
        }

        width = w;
        height = h;
        rgba = pixels;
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
