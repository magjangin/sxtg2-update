using System;
using System.IO;
using System.Text;
using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public sealed class HwaScanTests : IDisposable
{
    private readonly string _root;

    public HwaScanTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "sxtg_hwascan_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Theory]
    [InlineData("CUSTOM_MY_SONG", true)]
    [InlineData("custom_lower", true)]
    [InlineData("CUSTOM_", true)]
    [InlineData("CUSTOM", false)]
    [InlineData("preview_CUSTOM_A", false)]
    [InlineData("S001", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsCustomTrackId_SharedPrefixCheck(string? id, bool expected)
    {
        Assert.Equal(expected, HwaScan.IsCustomTrackId(id));
        Assert.Equal(expected, HwaScan.IsCustomTrackId(id.AsSpan())); // 스팬판도 같은 판정(v2.11.37)
    }

    [Theory]
    [InlineData("my song")]
    [InlineData("Ünïcode 곡")]
    [InlineData("x")]
    public void TrackIdFor_AlwaysRecognizedAsCustom_ByEveryConsumer(string folder)
    {
        // 곡 분류(GotoPlayScene)·곡 선택 복원·음원 이름 해석이 같은 접두어를 봐야 커스텀 곡이 공식 곡으로 새지 않는다.
        string id = HwaScan.TrackIdFor(folder);
        Assert.True(HwaScan.IsCustomTrackId(id));
        Assert.True(AudioMath.TryParseAudioName(id, out var parsed, out var preview));
        Assert.Equal(id, parsed);
        Assert.False(preview);
        Assert.True(AudioMath.TryParseAudioName("preview_" + id, out parsed, out preview));
        Assert.Equal(id, parsed);
        Assert.True(preview);
    }

    private string CreateSongFolder(string folderName, string bmsBody, params string[] extraFiles)
    {
        string dir = Path.Combine(_root, folderName);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "chart.bms"), bmsBody, Encoding.UTF8);
        foreach (string name in extraFiles)
            File.WriteAllBytes(Path.Combine(dir, name), new byte[] { 1, 2, 3 });
        return dir;
    }

    private const string SampleBms = """
        #TITLE Sample Song
        #ARTIST Sample Artist
        #BPM 145.5
        #00111:01010101
        """;

    [Fact]
    public void Scan_MissingFolder_ReturnsEmptyResult()
    {
        var result = HwaScan.Scan(Path.Combine(_root, "does_not_exist"), previous: null);
        Assert.NotNull(result);
        Assert.Empty(result!.Albums);
        Assert.Empty(result.ById);
        Assert.Equal(0, result.Reused);
    }

    [Fact]
    public void Scan_ResolvesMetadataAndMediaPriorityAndExcludesDemoFromBgm()
    {
        string dir = CreateSongFolder(
            "my song",
            SampleBms,
            "demo.ogg",
            "other.ogg",
            "music.mp3",
            "video.mp4",
            "bg.mp4",
            "jacket.png",
            "thumbnail.png");

        var result = HwaScan.Scan(_root, previous: null);
        Assert.NotNull(result);
        var album = Assert.Single(result!.Albums);

        Assert.Equal("CUSTOM_MY_SONG", album.TrackId);
        Assert.Equal("Sample Song", album.Title);
        Assert.Equal("Sample Artist", album.Artist);
        Assert.Equal(145.5f, album.Bpm, precision: 2);
        Assert.Equal(Path.Combine(dir, "music.mp3"), album.BgmPath);
        Assert.Equal(Path.Combine(dir, "demo.ogg"), album.PreviewPath);
        Assert.Equal(Path.Combine(dir, "bg.mp4"), album.BgaPath);
        Assert.Equal(Path.Combine(dir, "thumbnail.png"), album.JacketPath);
        Assert.NotEmpty(album.JacketStamp);
        Assert.Equal(HwaStamp.Compute(_root), result.Stamp);
    }

    [Fact]
    public void Scan_DemoOnlyAudio_LeavesBgmNullAndSetsPreview()
    {
        string dir = CreateSongFolder("demo_only", SampleBms, "demo.ogg");

        var result = HwaScan.Scan(_root, previous: null);
        Assert.NotNull(result);
        var album = Assert.Single(result!.Albums);

        Assert.Null(album.BgmPath);
        Assert.Equal(Path.Combine(dir, "demo.ogg"), album.PreviewPath);
    }

    [Fact]
    public void Scan_DuplicateTrackIds_AssignsSuffixAndLogsWarning()
    {
        CreateSongFolder("a b", SampleBms);
        CreateSongFolder("a_b", SampleBms);

        var result = HwaScan.Scan(_root, previous: null);
        Assert.NotNull(result);
        Assert.Equal(2, result!.Albums.Count);
        Assert.Equal("CUSTOM_A_B", result.Albums[0].TrackId);
        Assert.Equal("CUSTOM_A_B_2", result.Albums[1].TrackId);
        Assert.True(result.ById.ContainsKey("CUSTOM_A_B"));
        Assert.True(result.ById.ContainsKey("CUSTOM_A_B_2"));
        Assert.Contains(ModLog.RecordedWarnings, w => w.Contains("CUSTOM_A_B_2"));
    }

    [Fact]
    public void Scan_ReusesUnchangedFoldersAndReparsesModifiedOnes()
    {
        CreateSongFolder("song1", SampleBms, "music.ogg");
        string dir2 = CreateSongFolder("song2", SampleBms, "music.ogg");

        var first = HwaScan.Scan(_root, previous: null);
        Assert.NotNull(first);
        Assert.Equal(0, first!.Reused);

        var second = HwaScan.Scan(_root, first.Cache);
        Assert.NotNull(second);
        Assert.Equal(2, second!.Reused);
        Assert.Same(first.Albums[0], second.Albums[0]);
        Assert.Same(first.Albums[1], second.Albums[1]);

        // song2만 변경
        File.WriteAllText(
            Path.Combine(dir2, "chart.bms"),
            SampleBms.Replace("Sample Song", "Updated Song"),
            Encoding.UTF8);

        var third = HwaScan.Scan(_root, second.Cache);
        Assert.NotNull(third);
        Assert.Equal(1, third!.Reused);
        Assert.Same(first.Albums[0], third.Albums[0]);
        Assert.NotSame(first.Albums[1], third.Albums[1]);
        Assert.Equal("Updated Song", third.Albums[1].Title);
    }

    [Fact]
    public void Scan_ManyFoldersParallelPath_PreservesDeterministicOrderAndStamp()
    {
        for (int i = 0; i < 12; i++)
            CreateSongFolder($"track_{i:D2}", SampleBms.Replace("Sample Song", $"Song {i:D2}"), "music.ogg");

        var result = HwaScan.Scan(_root, previous: null);
        Assert.NotNull(result);
        Assert.Equal(12, result!.Albums.Count);
        for (int i = 0; i < 12; i++)
            Assert.Equal($"CUSTOM_TRACK_{i:D2}", result.Albums[i].TrackId);
        Assert.Equal(HwaStamp.Compute(_root), result.Stamp);
    }

    [Fact]
    public void ScanAndFindHelpers_HandleNullOrEmptySafely()
    {
        var empty = HwaScan.Scan(null!, null);
        Assert.NotNull(empty);
        Assert.Empty(empty!.Albums);
        Assert.Null(HwaScan.FindNamedFile(null!, "music", HwaScan.AudioExtensions));
        Assert.Null(HwaScan.FindFirstByExtension(Array.Empty<string>(), HwaScan.BmsExtensions));
    }
}
