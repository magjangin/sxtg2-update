using System;

namespace SixtarGateMod.Features;

/// <summary>
/// 판정바 모양 마스크(흰색 RGBA, 알파만 모양)를 만드는 순수 모듈. Unity 없이 단위 테스트한다(v2.7.6).
/// 1 = 캡슐(가운데 선분까지의 거리), 2 = 마름모. 경계는 0.5px 안티에일리어싱.
/// </summary>
public static class ShapeMask
{
    public const int Capsule = 1, Diamond = 2;
    internal const int MaxDimension = 4096;

    /// <summary>모양을 그릴 수 있는 크기·종류인가(사각형은 0, 2px 미만 또는 4096px 초과는 사각형으로 그린다).</summary>
    public static bool IsShape(int shape, int w, int h)
        => (shape == Capsule || shape == Diamond) && w >= 2 && h >= 2 && w <= MaxDimension && h <= MaxDimension;

    /// <summary>행 우선(위→아래) RGBA32 버퍼. 모양이 아니면 null.</summary>
    public static byte[]? Build(int shape, int w, int h)
    {
        if (!IsShape(shape, w, h)) return null;

        float radius = Math.Min(w, h) / 2f;
        float ax, ay, bx, by;
        if (w >= h) { ax = radius; ay = h / 2f; bx = w - radius; by = h / 2f; }
        else { ax = w / 2f; ay = radius; bx = w / 2f; by = h - radius; }
        float hw = w / 2f, hh = h / 2f, diag = MathF.Sqrt(hw * hw + hh * hh);

        var rgba = new byte[w * h * 4];
        for (int y = 0, i = 0; y < h; y++)
        {
            float py = y + 0.5f;
            for (int x = 0; x < w; x++, i += 4)
            {
                float px = x + 0.5f;
                float dist = shape == Capsule
                    ? DistanceToSegment(px, py, ax, ay, bx, by) - radius
                    : (hh * MathF.Abs(px - hw) + hw * MathF.Abs(py - hh) - hw * hh) / diag;
                rgba[i] = rgba[i + 1] = rgba[i + 2] = 255;
                rgba[i + 3] = (byte)(Clamp01(0.5f - dist) * 255f + 0.5f);
            }
        }
        return rgba;
    }

    private static float Clamp01(float v) => !(v > 0f) ? 0f : v > 1f ? 1f : v;

    private static float DistanceToSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay;
        float len2 = dx * dx + dy * dy;
        float t = len2 > 0.0001f ? Clamp01(((px - ax) * dx + (py - ay) * dy) / len2) : 0f;
        float ex = px - (ax + t * dx), ey = py - (ay + t * dy);
        return MathF.Sqrt(ex * ex + ey * ey);
    }
}
