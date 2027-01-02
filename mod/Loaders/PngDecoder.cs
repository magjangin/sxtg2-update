using System;
using System.IO;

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
public static partial class PngDecoder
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

    private static bool IsSupportedDepth(int colorType, int bitDepth) => colorType switch
    {
        0 => bitDepth is 1 or 2 or 4 or 8 or 16,
        3 => bitDepth is 1 or 2 or 4 or 8,
        2 or 4 or 6 => bitDepth is 8 or 16,
        _ => false,
    };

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
