using System;

namespace SixtarGateMod.Features;

/// <summary>
/// 노트 스킨 프리팹 이름 분류(접미사·이펙터 판별, 순수 모듈).
/// </summary>
public static class NoteSkinNames
{
    private static readonly string[] Suffixes = { "_red", "_gate" };
    private static readonly string[] Effectors = { "barline", "startline", "gatealarm" };

    /// <summary>노트 스킨 프리팹의 종류 접미사(<c>_red</c>, <c>_gate</c>, 기본은 빈 문자열).</summary>
    public static string SuffixOf(string? name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        foreach (string s in Suffixes)
        {
            if (name.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                return s;
        }
        return "";
    }

    /// <summary>바라인·시작선·게이트 알람 등 노트 스킨에서 제외할 이펙터 프리팹 이름인가.</summary>
    public static bool IsEffector(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        foreach (string e in Effectors)
        {
            if (name.IndexOf(e, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        return false;
    }
}
