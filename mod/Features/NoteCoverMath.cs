using System;

namespace SixtarGateMod.Features;

/// <summary>
/// 노트 레인 가림(Hidden / FadeIn / FadeOut) 알파 계산(순수 계산, Unity/IL2CPP 비의존 → 단위 테스트 대상).
/// </summary>
public static class NoteCoverMath
{
    private static float Clamp01(float v) => v > 0f ? (v < 1f ? v : 1f) : 0f;

    /// <summary>
    /// 노트 머리 위치(<paramref name="head"/>)와 전체 표시 범위(<paramref name="fullRange"/>)로부터
    /// 가시성 알파(0~1)를 계산한다. 길이가 0 이하이거나 비유한 값이면 NaN 없이 안전하게 처리한다.
    /// </summary>
    public static float ComputeAlpha(
        float head,
        float fullRange,
        float hiddenPct,
        float softness,
        bool fadeIn,
        float fadeInStart,
        float fadeInLength,
        bool fadeOut,
        float fadeOutStart,
        float fadeOutLength)
    {
        if (!float.IsFinite(head) || !float.IsFinite(fullRange) || fullRange <= 1f)
            return 1f;

        float pct = Math.Clamp(head / fullRange * 100f, 0f, 100f);
        float alpha = 1f;

        if (hiddenPct > 0f && float.IsFinite(hiddenPct))
        {
            float soft = float.IsFinite(softness) && softness > 0f ? softness / fullRange * 100f : 0f;
            float h = soft > 0.01f
                ? Clamp01((pct - hiddenPct) / soft + 0.5f)
                : (pct >= hiddenPct ? 1f : 0f);
            if (h < alpha) alpha = h;
        }

        if (fadeIn && float.IsFinite(fadeInStart) && float.IsFinite(fadeInLength) && fadeInLength > 0.001f)
        {
            float f = Clamp01((fadeInStart - pct) / fadeInLength);
            if (f < alpha) alpha = f;
        }

        if (fadeOut && float.IsFinite(fadeOutStart) && float.IsFinite(fadeOutLength) && fadeOutLength > 0.001f)
        {
            float f = Clamp01((pct - (fadeOutStart - fadeOutLength)) / fadeOutLength);
            if (f < alpha) alpha = f;
        }

        return alpha;
    }

    /// <summary>
    /// 머리가 판정선에 닿은 롱노트(누르는 중)의 알파. 게임은 이때부터 끝날 때까지 머리를 0에 붙잡아 두므로 머리 하나로 재면
    /// 히든·페이드 아웃에서 누르는 내내 안 보인다. 나타나는 효과(페이드 인)는 머리로, 사라지는 효과(히든·페이드 아웃)는
    /// 아직 내려오는 꼬리로 재고 더 옅은 쪽을 쓴다.
    /// </summary>
    public static float ComputeHeldAlpha(
        float head,
        float tail,
        float fullRange,
        float hiddenPct,
        float softness,
        bool fadeIn,
        float fadeInStart,
        float fadeInLength,
        bool fadeOut,
        float fadeOutStart,
        float fadeOutLength)
    {
        float entering = ComputeAlpha(head, fullRange, 0f, softness, fadeIn, fadeInStart, fadeInLength, false, 0f, 0f);
        float leaving = ComputeAlpha(tail, fullRange, hiddenPct, softness, false, 0f, 0f, fadeOut, fadeOutStart, fadeOutLength);
        return Math.Min(entering, leaving);
    }
}
