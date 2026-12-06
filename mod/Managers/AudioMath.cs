using System;

namespace SixtarGateMod.Managers;

/// <summary>
/// 커스텀 음원 스트림의 위치 계산(순수 계산, 게임·FMOD 의존 없음 → 단위 테스트 대상).
/// </summary>
public static class AudioMath
{
    /// <summary>
    /// <c>SoundModuleForFMOD.Play(audioName, channel, position)</c>의 시작 위치(ms). position은 곡 길이에 대한 비율이다
    /// (원본: <c>EventDescription.getLength × position</c> → <c>setTimelinePosition</c>, 2026-12-06 역어셈블 확인).
    /// 0 이하·NaN은 처음부터, 1 이상은 마지막 1ms 앞(스트림 끝 위치로 옮기면 바로 끝나거나 FMOD가 거부한다).
    /// </summary>
    public static uint StartMs(float fraction, uint lengthMs)
    {
        if (lengthMs == 0 || !(fraction > 0f)) return 0;
        double ms = Math.Floor((double)lengthMs * Math.Min(fraction, 1f));
        return (uint)Math.Min(ms, lengthMs - 1);
    }

    /// <summary>
    /// <c>Resume(time, channel)</c>의 이동 위치(ms). time은 초 단위. 유한하지 않으면 false(이동하지 않음),
    /// 음수는 0, 곡 길이를 넘으면 마지막 1ms 앞(길이를 모르면 uint 범위)으로 자른다.
    /// </summary>
    public static bool TrySeekMs(float seconds, uint lengthMs, out uint ms)
    {
        ms = 0;
        if (!float.IsFinite(seconds)) return false;
        double max = lengthMs > 0 ? lengthMs - 1 : uint.MaxValue;
        ms = (uint)Math.Clamp(Math.Floor(Math.Max(0.0, seconds) * 1000.0), 0.0, max);
        return true;
    }
}
