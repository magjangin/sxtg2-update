using SixtarGateMod.Managers;
using SixtarGateMod.Models;
using Xunit;

namespace SixtarGateMod.Tests;

public class AudioMathTests
{
    [Theory]
    [InlineData("CUSTOM_song1", true, "CUSTOM_song1", false)]
    [InlineData("preview_CUSTOM_song1", true, "CUSTOM_song1", true)]
    [InlineData("PREVIEW_custom_Song1", true, "custom_Song1", true)]
    [InlineData("official_song1", false, "", false)]
    [InlineData("preview_official_song1", false, "", false)]
    [InlineData("", false, "", false)]
    [InlineData(null, false, "", false)]
    public void TryParseAudioName_SeparatesPreviewAndCustomPrefix(
        string? input, bool expectedOk, string expectedId, bool expectedPreview)
    {
        bool ok = AudioMath.TryParseAudioName(input, out string trackId, out bool isPreview);
        Assert.Equal(expectedOk, ok);
        Assert.Equal(expectedId, trackId);
        Assert.Equal(expectedPreview, isPreview);
    }

    [Fact]
    public void TryParseAudioName_NonPreviewCustomName_ReturnsSameInstance()
    {
        // 접두사 없는 커스텀 이름은 새 문자열을 만들지 않고 입력을 그대로 돌려준다(v2.11.37)
        string input = "CUSTOM_" + "same";
        Assert.True(AudioMath.TryParseAudioName(input, out string trackId, out bool isPreview));
        Assert.Same(input, trackId);
        Assert.False(isPreview);
        Assert.False(AudioMath.TryParseAudioName("preview_", out trackId, out _));
        Assert.Equal("", trackId);
    }

    // v2.10.7: VBR MP3 본곡은 FMOD ACCURATETIME으로 열어 곡 길이·재개 위치를 정확히(프리뷰·비MPEG는 열기 비용 없이).
    [Theory]
    [InlineData(@"C:\hwa\song\bgm.mp3", false, true)]
    [InlineData(@"C:\hwa\song\BGM.MP3", false, true)]
    [InlineData(@"C:\hwa\song\bgm.mp2", false, true)]
    [InlineData(@"C:\hwa\song\preview.mp3", true, false)]
    [InlineData(@"C:\hwa\song\bgm.ogg", false, false)]
    [InlineData(@"C:\hwa\song\bgm.wav", false, false)]
    [InlineData(@"C:\hwa\song.mp3\bgm.flac", false, false)]
    [InlineData("", false, false)]
    [InlineData(null, false, false)]
    public void NeedsAccurateTime_OnlyForNonLoopingMpegStreams(string? path, bool loop, bool expected)
    {
        Assert.Equal(expected, AudioMath.NeedsAccurateTime(path, loop));
    }

    [Fact]
    public void SelectAudioPath_PrefersPreviewThenFallsBackToBgm()
    {
        var withBoth = new CustomAlbumInfo { PreviewPath = "p.ogg", BgmPath = "b.ogg" };
        Assert.Equal("p.ogg", AudioMath.SelectAudioPath(withBoth, isPreview: true));
        Assert.Equal("b.ogg", AudioMath.SelectAudioPath(withBoth, isPreview: false));

        var bgmOnly = new CustomAlbumInfo { BgmPath = "b.ogg" };
        Assert.Equal("b.ogg", AudioMath.SelectAudioPath(bgmOnly, isPreview: true));
        Assert.Equal("b.ogg", AudioMath.SelectAudioPath(bgmOnly, isPreview: false));

        var previewOnly = new CustomAlbumInfo { PreviewPath = "p.ogg" };
        Assert.Equal("p.ogg", AudioMath.SelectAudioPath(previewOnly, isPreview: true));
        Assert.Null(AudioMath.SelectAudioPath(previewOnly, isPreview: false));

        Assert.Null(AudioMath.SelectAudioPath(null, isPreview: true));
    }

    [Theory]
    [InlineData(0f, 180_000u, 0u)]
    [InlineData(-0.5f, 180_000u, 0u)]
    [InlineData(float.NaN, 180_000u, 0u)]
    [InlineData(0.5f, 180_000u, 90_000u)]
    [InlineData(1f, 180_000u, 179_999u)]                    // 끝 위치로 옮기면 비반복 스트림은 바로 끝남
    [InlineData(float.PositiveInfinity, 180_000u, 179_999u)]
    [InlineData(0.5f, 0u, 0u)]                              // 길이를 모르면 처음부터
    public void StartMs_IsFractionOfLength(float fraction, uint lengthMs, uint expected)
        => Assert.Equal(expected, AudioMath.StartMs(fraction, lengthMs));

    [Fact]
    public void StartMs_LongStream_DoesNotOverflow()
        => Assert.Equal(2_147_483_647u, AudioMath.StartMs(0.5f, uint.MaxValue - 1));

    [Theory]
    [InlineData(12.3456f, 180_000u, 12_345u)]
    [InlineData(-3f, 180_000u, 0u)]
    [InlineData(500f, 180_000u, 179_999u)]
    [InlineData(500f, 0u, 500_000u)]                        // 길이를 모르면 자르지 않음
    [InlineData(1e12f, 0u, uint.MaxValue)]
    public void TrySeekMs_ClampsToStream(float seconds, uint lengthMs, uint expected)
    {
        Assert.True(AudioMath.TrySeekMs(seconds, lengthMs, out uint ms));
        Assert.Equal(expected, ms);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void TrySeekMs_RejectsNonFinite(float seconds)
        => Assert.False(AudioMath.TrySeekMs(seconds, 180_000u, out _));

    [Theory]
    [InlineData(0.75f, 0.75f)]
    [InlineData(-0.25f, 0f)]
    [InlineData(float.NaN, 1f)]
    [InlineData(float.PositiveInfinity, 1f)]
    [InlineData(float.NegativeInfinity, 1f)]
    public void ClampVolume_NormalizesNegativeAndNonFinite(float input, float expected)
        => Assert.Equal(expected, AudioMath.ClampVolume(input));
}
