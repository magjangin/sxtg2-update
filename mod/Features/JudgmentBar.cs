using System;
using System.Collections.Generic;
using UnityEngine;
using SixtarGateMod.Managers;

namespace SixtarGateMod.Features;

/// <summary>
/// sxtg2 judgment bar, drawn on the uGUI Overlay (IMGUI is stripped in this build). Hits come from JudgeProcessor.OnNoteJudged via PlayAssist.
/// Renewal JudgeResult.deltaTime = inputTime - noteTime (negative = early), so the offset is negated to keep
/// sxtg2's convention: positive = FAST, drawn above / right of the center line.
/// </summary>
public static class JudgmentBar
{
    private readonly record struct HitTick(float OffsetMs, float TimeAdded, Color Color);

    private const float Duration = 1.5f;
    private static readonly List<HitTick> HitHistory = new();
    private static readonly string[] JudgeNames = { "BLUESTAR", "WHITESTAR", "YELLOWSTAR", "REDSTAR" };
    private static readonly Color[] JudgeColors =
    {
        Overlay.Rgba(0.3f, 0.65f, 1f, 1f), Overlay.Rgba(0.95f, 0.95f, 0.95f, 1f),
        Overlay.Rgba(1f, 0.85f, 0.2f, 1f), Overlay.Rgba(0.95f, 0.25f, 0.25f, 1f),
    };
    private static readonly Color Background = Overlay.Rgba(0.08f, 0.08f, 0.08f, 0.65f);
    private static readonly Color YellowRange = Overlay.Rgba(0.65f, 0.55f, 0.12f, 0.18f);
    private static readonly Color WhiteRange = Overlay.Rgba(0.75f, 0.75f, 0.75f, 0.2f);
    private static readonly Color BlueRange = Overlay.Rgba(0.2f, 0.5f, 0.85f, 0.32f);
    private static readonly Color CenterLine = Overlay.White;
    private static readonly Color UnknownJudge = Overlay.Rgba(0.7f, 0.7f, 0.7f, 1f);

    private static float _lastHitTime = -999f;
    private static Color _lastHitColor;
    private static string _lastHitText = "";
    // 라벨 문자열은 그릴 때 한 번만 만든다(전에는 판정마다 만들어, 프레임에 판정이 여럿이면 마지막 것만 쓰고 버렸다).
    private static float _lastHitOffsetMs;
    private static int _lastHitJudge;
    private static bool _labelDirty;
    private static OffsetTrend _trend;
    private static SteadyGlow _glow;

    private static readonly Dictionary<(int, int, int), Sprite> ShapeCache = new();
    private static readonly HashSet<(int, int, int)> ShapeFailed = new();

    private static int _firstActiveIndex;

    public static void RegisterHit(float deltaTimeSeconds, int judge)
    {
        if (!float.IsFinite(deltaTimeSeconds)) return;
        float offsetMs = -deltaTimeSeconds * 1000f;
        if (offsetMs == 0f) offsetMs = 0f; // IEEE-754 -0.0f 부호 비트 제거 (AutoPlay 0ms 시 "+-0.0 ms" 방지)
        float now = Time.time;
        var color = judge >= 0 && judge < JudgeColors.Length ? JudgeColors[judge] : UnknownJudge;
        _lastHitTime = now;
        _lastHitColor = color;
        _lastHitOffsetMs = offsetMs;
        _lastHitJudge = judge;
        _labelDirty = true;
        double hitAt = HudMotion.Now();
        _trend.Add(offsetMs, hitAt);
        _glow.Add(judge == 0, hitAt);
        HitHistory.Add(new HitTick(offsetMs, now, color));
    }

    public static void Reset()
    {
        HitHistory.Clear();
        _trend.Reset();
        _glow.Reset();
        _firstActiveIndex = 0;
        _lastHitTime = -999f;
        _lastHitText = "";
        _labelDirty = false;
        ShapeFailed.Clear(); // 다음 플레이에서 다시 시도
        if (ShapeCache.Count > 64)
        {
            Overlay.InvalidateSpriteCache();
            foreach (var s in ShapeCache.Values)
            {
                if (s == null) continue;
                var t = s.texture;
                UnityEngine.Object.Destroy(s);
                if (t != null) UnityEngine.Object.Destroy(t);
            }
            ShapeCache.Clear();
        }
    }

    public static void Draw(float now)
    {
        if (!ModConfig.EnableJudgmentBar || !PlayAssist.IsPlaying) return;

        PruneExpiredTicks(now);

        float screenW = Overlay.ScreenWidth, screenH = Overlay.ScreenHeight;
        bool vertical = ModConfig.JudgmentBarVertical;
        int shape = ModConfig.JudgmentBarShape;
        int rangeShape = ModConfig.JudgmentBarRangeShape == -1 ? shape : ModConfig.JudgmentBarRangeShape;
        bool left = ModConfig.JudgmentBarLeft;
        bool right = ModConfig.JudgmentBarRight;

        float barW = vertical ? 24f : 300f;
        float barH = vertical ? 300f : 24f;
        float cx = left ? (vertical ? 60f : 60f + barW / 2f)
                 : right ? (vertical ? screenW - 60f : screenW - 60f - barW / 2f)
                 : (vertical ? 60f : screenW / 2f);
        float cy = screenH / 2f;

        var ranges = PlayAssist.RangeMs;
        float maxMs = ranges[3];
        if (!(maxMs > 0f) || !float.IsFinite(maxMs)) maxMs = 187f;
        float pxPerMs = (vertical ? barH / 2f : barW / 2f) / maxMs;

        DrawShape(shape, new Box(cx - barW / 2f, cy - barH / 2f, barW, barH), Background);
        DrawRangeBox(cx, cy, barW, barH, vertical, ranges[2] * 2f * pxPerMs, YellowRange, rangeShape);
        DrawRangeBox(cx, cy, barW, barH, vertical, ranges[1] * 2f * pxPerMs, WhiteRange, rangeShape);
        DrawRangeBox(cx, cy, barW, barH, vertical, ranges[0] * 2f * pxPerMs, BlueRange, rangeShape);

        // 정확한 판정이 이어지면 기준선 뒤가 은은하게 밝아진다
        float glowAlpha = _glow.Step(HudMotion.Now());
        if (glowAlpha > 0f)
            Overlay.Rect(vertical
                ? new Box(cx - barW / 2f, cy - SteadyGlow.Width / 2f, barW, SteadyGlow.Width)
                : new Box(cx - SteadyGlow.Width / 2f, cy - barH / 2f, SteadyGlow.Width, barH), Highlight(JudgeColors[0], glowAlpha, 0.5f));

        Overlay.Rect(vertical ? new Box(cx - barW / 2f - 2f, cy - 1f, barW + 4f, 2f) : new Box(cx - 1f, cy - barH / 2f - 2f, 2f, barH + 4f), CenterLine);

        for (int i = _firstActiveIndex; i < HitHistory.Count; i++)
        {
            var tick = HitHistory[i];
            float off = Math.Clamp(tick.OffsetMs, -maxMs, maxMs) * pxPerMs;
            // 방금 난 판정은 잠깐 밝고 길게 보인다. 위치(오차)는 그대로다.
            float age = now - tick.TimeAdded, pop = HudMotion.Pop(age), extend = 1f + HudMotion.PopLength * pop;
            var c = Highlight(tick.Color, Overlay.Clamp01(1f - age / Duration) * 0.9f, pop);
            Overlay.Rect(vertical
                ? new Box(cx - barW / 2f - extend, cy - off - 1f, barW + extend * 2f, 2f)
                : new Box(cx + off - 1f, cy - barH / 2f - extend, 2f, barH + extend * 2f), c);
        }

        DrawTrendMark(cx, cy, barW, barH, vertical, right, maxMs, pxPerMs);
        DrawLastHitLabel(now, cx, cy, barW, barH, vertical, right);
    }

    private static void PruneExpiredTicks(float now)
    {
        // Ticks are appended in time order, so the expired ones are always at the front.
        while (_firstActiveIndex < HitHistory.Count && now - HitHistory[_firstActiveIndex].TimeAdded > Duration)
            _firstActiveIndex++;

        // 매 프레임 RemoveRange로 Array.Copy(메모리 이동)가 일어나는 것을 방지:
        // 만료된 항목이 16개 이상 쌓였거나 전체의 절반 이상일 때만 한 번에 정리한다.
        if (_firstActiveIndex >= 16 || (_firstActiveIndex > 0 && _firstActiveIndex * 2 >= HitHistory.Count))
        {
            HitHistory.RemoveRange(0, _firstActiveIndex);
            _firstActiveIndex = 0;
        }
    }

    private static void DrawTrendMark(float cx, float cy, float barW, float barH, bool vertical, bool right, float maxMs, float pxPerMs)
    {
        // 최근 판정 평균: 라벨 반대쪽 가장자리에서 부드럽게 따라간다
        float trendAlpha = _trend.Step(HudMotion.Now(), out float trendMs);
        if (trendAlpha <= 0f) return;

        float along = Math.Clamp(trendMs, -maxMs, maxMs) * pxPerMs;
        float markX = vertical ? (right ? cx + barW / 2f + OffsetTrend.MarkGap : cx - barW / 2f - OffsetTrend.MarkGap - OffsetTrend.MarkLength) : cx + along - OffsetTrend.MarkWidth / 2f;
        float markY = vertical ? cy - along - OffsetTrend.MarkWidth / 2f : cy + barH / 2f + OffsetTrend.MarkGap;
        float width = vertical ? OffsetTrend.MarkLength : OffsetTrend.MarkWidth, height = vertical ? OffsetTrend.MarkWidth : OffsetTrend.MarkLength;
        const float edge = OffsetTrend.MarkEdge;
        float markAlpha = trendAlpha * (0.72f + 0.28f * _trend.Tightness);
        Overlay.Rect(new Box(markX - edge, markY - edge, width + 2f * edge, height + 2f * edge), Overlay.Rgba(0f, 0f, 0f, trendAlpha * 0.6f));
        Overlay.Rect(new Box(markX, markY, width, height), Overlay.WithAlpha(CenterLine, markAlpha));
    }

    private static void DrawLastHitLabel(float now, float cx, float cy, float barW, float barH, bool vertical, bool right)
    {
        float sinceLast = now - _lastHitTime;
        if (sinceLast < 0f || sinceLast >= Duration) return;

        if (_labelDirty)
        {
            _labelDirty = false;
            float ms = MathF.Abs(_lastHitOffsetMs) < 0.05f ? 0f : _lastHitOffsetMs;
            string name = _lastHitJudge >= 0 && _lastHitJudge < JudgeNames.Length ? JudgeNames[_lastHitJudge] : "?";
            string sign = ms > 0f ? "+" : "";
            string side = ms > 0f ? " (FAST)" : ms < 0f ? " (SLOW)" : "";
            _lastHitText = $"{sign}{ms.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)} ms · {name}{side}";
        }

        bool labelOnLeft = vertical && right;
        var label = !vertical ? new Box(cx - 90f, cy - barH / 2f - 28f, 260f, 24f)
                  : labelOnLeft ? new Box(cx - barW / 2f - 270f, cy - 12f, 260f, 24f)
                  : new Box(cx + barW / 2f + 10f, cy - 12f, 260f, 24f);
        Overlay.Label(label, _lastHitText, Highlight(_lastHitColor, Overlay.Clamp01(1f - sinceLast / Duration), HudMotion.Pop(sinceLast)), 16,
            labelOnLeft ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, outline: true);
    }

    /// <summary>등급 색에 pop(1 → 0)만큼 흰빛을 섞는다.</summary>
    private static Color Highlight(Color c, float alpha, float pop)
        => pop <= 0f ? Overlay.WithAlpha(c, alpha)
            : Overlay.Rgba(HudMotion.Whiten(c.r, pop), HudMotion.Whiten(c.g, pop), HudMotion.Whiten(c.b, pop), alpha);

    private static void DrawRangeBox(float cx, float cy, float barW, float barH, bool vertical, float size, Color color, int shape)
        => DrawShape(shape, vertical ? new Box(cx - barW / 2f + 1f, cy - size / 2f, barW - 2f, size) : new Box(cx - size / 2f, cy - barH / 2f + 1f, size, barH - 2f), color);

    private static void DrawShape(int shape, Box b, Color color)
    {
        int w = (int)MathF.Round(b.W), h = (int)MathF.Round(b.H);
        // 원시 업로드를 못 쓰면 모양 스프라이트를 만들 수 없다: 전에는 실패한 결과를 기억하지 않아 프레임마다
        // 모양 4개 × (w*h*4)바이트 버퍼를 다시 계산·할당했다. 사각형으로 그린다.
        bool canShape = ShapeMask.IsShape(shape, w, h) && MediaOverrideManager.RawUploadAvailable;
        Overlay.Rect(b, color, canShape ? GetShapeSprite(shape, w, h) : null);
    }

    // 모양 마스크는 순수 모듈 ShapeMask(단위 테스트)에서 만든다. Texture2D.SetPixel은 픽셀마다 IL2CPP 호출이라 원시 RGBA로.
    private static Sprite? GetShapeSprite(int shape, int w, int h)
    {
        var key = (shape, w, h);
        // 이 스프라이트와 텍스처는 DontUnloadUnusedAsset이고 Reset()에서만 파괴·초기화되므로
        // 매 프레임 캐시 히트마다 op_Equality 2회 + Sprite.get_texture 래퍼 할당을 피한다.
        if (ShapeCache.TryGetValue(key, out var cached) && cached is not null) return cached;
        // 한 번 실패한 크기는 이번 플레이 동안 사각형으로 그린다(v2.7.6). 전에는 실패를 기억하지 않아 매 프레임
        // 모양마다 w*h*4바이트 버퍼를 다시 만들고 업로드를 재시도하며 경고를 남겼고, Sprite.Create가 예외를 던지면
        // 판정바 전체가 그려지지 않았다.
        if (ShapeFailed.Contains(key)) return null;

        Texture2D? tex = null;
        Sprite? sprite = null;
        try
        {
            var rgba = ShapeMask.Build(shape, w, h);
            tex = rgba == null ? null : MediaOverrideManager.TextureFromRgba(w, h, rgba);
            if (tex != null)
            {
                tex.wrapMode = TextureWrapMode.Clamp;
                sprite = Overlay.MakeSprite(tex);
            }
        }
        catch (Exception ex)
        {
            Core.DebugLog($"[JudgmentBar] 모양 스프라이트 생성 실패({shape}, {w}x{h}), 사각형으로: {ex.Message}");
        }
        finally
        {
            if (sprite == null && tex != null) UnityEngine.Object.Destroy(tex);
        }
        if (sprite == null)
        {
            ShapeFailed.Add(key);
            return null;
        }
        ShapeCache[key] = sprite;
        return sprite;
    }
}
