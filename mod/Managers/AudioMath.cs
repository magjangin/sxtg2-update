using System;
using System.IO;
using SixtarGateMod.Models;

namespace SixtarGateMod.Managers;

/// <summary>
/// 커스텀 음원 스트림의 위치 계산·대상 해석(순수 계산, 게임·FMOD 의존 없음 → 단위 테스트 대상).
/// </summary>
public static class AudioMath
{
    private const string PreviewPrefix = "preview_";

    /// <summary>
    /// <c>ISoundModule</c> 음원 이름(<c>preview_{trackID}</c> 또는 <c>{trackID}</c>)에서
    /// 커스텀 곡 ID와 프리뷰 여부를 분리한다. <c>CUSTOM_</c> 접두사가 아니면 false.
    /// </summary>
    public static bool TryParseAudioName(string? audioName, out string trackId, out bool isPreview)
    {
        trackId = string.Empty;
        isPreview = false;
        if (string.IsNullOrEmpty(audioName))
            return false;

        // v2.11.37: 판정은 스팬으로 하고, 커스텀 곡일 때만 문자열을 만든다. 이 함수는 SoundModuleForFMOD.Play 훅에서 공식 곡
        // 본곡·프리뷰 재생마다 불리는데, 전에는 "preview_..." 이름마다 Substring으로 새 문자열을 만든 뒤 버렸다.
        ReadOnlySpan<char> name = audioName.AsSpan();
        bool hasPreview = name.StartsWith(PreviewPrefix.AsSpan(), StringComparison.OrdinalIgnoreCase);
        if (hasPreview)
            name = name.Slice(PreviewPrefix.Length);

        if (!HwaScan.IsCustomTrackId(name))
            return false;

        trackId = hasPreview ? name.ToString() : audioName;
        isPreview = hasPreview;
        return true;
    }

    /// <summary>
    /// 스트림을 FMOD <c>ACCURATETIME</c>으로 열어야 하는가(v2.10.7). MPEG 음원(<c>.mp3</c>/<c>.mp2</c>)은 이 모드 없이 열면
    /// 길이(<c>Sound.getLength</c>)와 위치 이동(<c>Channel.setPosition</c>)이 첫 프레임 비트레이트로 추정한 값이라, 가변
    /// 비트레이트(VBR) 파일은 곡 끝 판정(<c>max(노트 끝 + 3초, 스트림 길이)</c>)이 늦거나 빨라지고, 일시정지 뒤
    /// <c>Resume(time)</c>·시작 위치 이동이 채보와 어긋난다. 이 모드는 열 때 파일을 한 번 훑어 비용이 들므로 본곡(반복하지
    /// 않는 스트림)에만 켜고, 곡 선택에서 자주 바뀌는 반복 프리뷰에는 켜지 않는다. WAV·OGG·FLAC은 길이가 정확해 필요 없다.
    /// </summary>
    public static bool NeedsAccurateTime(string? filePath, bool loop)
    {
        if (loop || string.IsNullOrEmpty(filePath)) return false;
        string ext = Path.GetExtension(filePath);
        return ext.Equals(".mp3", StringComparison.OrdinalIgnoreCase) || ext.Equals(".mp2", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>프리뷰 여부와 앨범 보유 파일에 따라 재생할 음원 경로를 고른다(프리뷰 없으면 본곡 BGM 폴백).</summary>
    public static string? SelectAudioPath(CustomAlbumInfo? album, bool isPreview)
    {
        if (album == null) return null;
        return isPreview && album.HasCustomPreview
            ? album.PreviewPath
            : (album.HasCustomBgm ? album.BgmPath : null);
    }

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

    /// <summary>FMOD 채널 볼륨 정규화: 비유한 값은 1, 음수는 0(위상 반전 방지)으로 보정한다.</summary>
    public static float ClampVolume(float volume)
        => float.IsFinite(volume) ? Math.Max(0f, volume) : 1f;
}
