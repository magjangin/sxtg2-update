using System;
using System.Collections.Generic;

namespace SixtarGateMod.Features;

/// <summary>
/// <see cref="CustomMarathon"/>의 순수 씬 흐름 판정·셔플·배너 포맷 로직(Unity/IL2CPP 의존 없음 → 단위 테스트 대상).
/// </summary>
internal static class MarathonLogic
{
    public static bool IsPlayFlowScene(string? sceneName)
        => !string.IsNullOrEmpty(sceneName)
           && (string.Equals(sceneName, "Renewal_Play", StringComparison.OrdinalIgnoreCase)
               || string.Equals(sceneName, "Loading", StringComparison.OrdinalIgnoreCase)
               || sceneName.IndexOf("PlayLoading", StringComparison.OrdinalIgnoreCase) >= 0);

    public static void Shuffle<T>(IList<T> items, Random rng)
    {
        if (items == null || rng == null) return;
        for (int i = items.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }

    public static int CountdownSeconds(bool hasNext, float autoNextSetting, float now, float resultShownAt)
    {
        float autoNext = hasNext ? autoNextSetting : 0f;
        return autoNext > 0f ? (int)MathF.Ceiling(Math.Max(0f, autoNext - (now - resultShownAt))) : -1;
    }

    public static string FormatBanner(int played, int total, bool hasNext, string? nextTitle, int countdownSecond)
    {
        if (hasNext)
        {
            string next = string.IsNullOrEmpty(nextTitle) ? "?" : nextTitle;
            return $"MARATHON {played}/{total}  ·  NEXT: {next}  ·  [Enter] next  [Esc] stop{(countdownSecond >= 0 ? $"  ·  auto {countdownSecond}s" : "")}";
        }
        return $"MARATHON {played}/{total}  ·  COMPLETE  ·  [Enter] menu  [Esc] stop";
    }
}
