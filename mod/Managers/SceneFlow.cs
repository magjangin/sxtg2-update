using System;

namespace SixtarGateMod.Managers;

/// <summary>
/// 씬 이름에 따른 커스텀 곡 흐름·세션 경계 분류 (순수 모듈).
/// </summary>
public static class SceneFlow
{
    public readonly record struct Transition(
        bool IsRenewalPlay,
        bool IsMusicSelect,
        bool LeavingCustomFlow,
        bool ResetSessionPointer);

    private static readonly string[] CustomFlowExitTokens =
    {
        "ModeSelect",
        "Title",
        "MusicSelect",
        "OuterSpace",
        "Adventure",
        "LicenseTest",
        "UnitySession",
        "StaffRoll",
    };

    public static bool IsRenewalPlay(string? sceneName)
        => string.Equals(sceneName, "Renewal_Play", StringComparison.OrdinalIgnoreCase);

    public static bool IsMusicSelect(string? sceneName)
        => ContainsIgnoreCase(sceneName, "MusicSelect");

    public static bool IsLeavingCustomFlow(string? sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;
        foreach (string token in CustomFlowExitTokens)
        {
            if (sceneName.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }
        return false;
    }

    public static Transition Classify(string? sceneName)
    {
        string name = sceneName ?? "";
        bool isRenewalPlay = IsRenewalPlay(name);
        bool isMusicSelect = IsMusicSelect(name);
        if (isRenewalPlay)
        {
            // Retry/FastRestart(Renewal_Play -> Loading -> Renewal_Play)에서도 GC 주소 재사용 방지를 위해 세션 포인터를 초기화한다.
            return new Transition(
                IsRenewalPlay: true,
                IsMusicSelect: isMusicSelect,
                LeavingCustomFlow: false,
                ResetSessionPointer: true);
        }

        bool leavingCustomFlow = IsLeavingCustomFlow(name);
        bool definiteBoundary = leavingCustomFlow
            || string.Equals(name, "Result", StringComparison.OrdinalIgnoreCase)
            || ContainsIgnoreCase(name, "PlayLoading");
        return new Transition(
            IsRenewalPlay: false,
            IsMusicSelect: isMusicSelect,
            LeavingCustomFlow: leavingCustomFlow,
            ResetSessionPointer: definiteBoundary);
    }

    private static bool ContainsIgnoreCase(string? text, string token)
        => !string.IsNullOrEmpty(text) && text.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0;
}
