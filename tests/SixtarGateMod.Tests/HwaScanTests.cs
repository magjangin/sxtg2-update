using System;
using System.IO;
using System.Linq;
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

    // v2.11.46: 플레이해 보기 전에는 알 수 없던 실수(노트 없음·음원 없음·지원하지 않는 형식·차트 없는 폴더)를 로그로 알린다.
    [Fact]
    public void Scan_ReportsCommonMistakesOnce()
    {
        string tag = Guid.NewGuid().ToString("N");
        void Song(string name, string chart, params string[] files)
        {
            string dir = Path.Combine(_root, $"{name}-{tag}");
            Directory.CreateDirectory(dir);
            if (chart.Length > 0) File.WriteAllText(Path.Combine(dir, "a.bms"), chart);
            foreach (var f in files) File.WriteAllText(Path.Combine(dir, f), "x");
        }
        Song("ok", "#BPM 150\n#00111:01\n", "music.ogg", "video.mp4");
        Song("empty", "#BPM 150\n#00131:01\n", "music.ogg");            // 지원하지 않는 채널만
        Song("flac", "#BPM 150\n#00111:01\n", "music.flac", "bg.webm"); // 쓸 수 없는 형식만
        Song("nochart", "", "music.ogg");
        string[] Mine() => ModLog.RecordedWarnings.Where(w => w.Contains(tag)).ToArray();

        var first = HwaScan.Scan(_root, null)!;

        Assert.Equal(new[] { $"nochart-{tag}" }, first.FoldersWithoutChart);
        var log = Mine();
        Assert.Equal(3, log.Length);
        Assert.DoesNotContain(log, w => w.Contains($"ok-{tag}"));
        Assert.Contains(log, w => w.Contains($"'empty-{tag}'") && w.Contains("노트를 찾지 못함") && !w.Contains("음원"));
        Assert.Contains(log, w => w.Contains($"'flac-{tag}'") && w.Contains("'music.flac'") && w.Contains("'bg.webm'") && !w.Contains("노트를"));
        Assert.Contains(log, w => w.Contains("건너뛴 폴더 1개") && w.Contains($"nochart-{tag}"));

        // 바뀌지 않아 재사용한 곡은 다시 알리지 않는다(차트 없는 폴더 안내만).
        HwaScan.Scan(_root, first.Cache);
        Assert.Equal(4, Mine().Length);
    }

    // v2.11.44: 압축을 풀면 자주 생기는 hwa\곡\곡\, 여러 곡을 묶은 hwa\모음\곡들\도 한 단계까지 읽는다.
    [Fact]
    public void Scan_LooksOneLevelInsideFoldersWithoutChart()
    {
        void Song(string relative, int bpm)
        {
            string dir = Path.Combine(_root, relative);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "chart.bms"), $"#BPM {bpm}\n#00111:01\n");
        }
        Song(Path.Combine("Twice", "Twice"), 101);
        Song(Path.Combine("Pack", "b"), 103);
        Song(Path.Combine("Pack", "a"), 102);
        Song("Plain", 104);
        Song(Path.Combine("Plain", "backup"), 999);              // 차트가 있는 폴더의 안쪽은 보지 않음
        Song(Path.Combine("Pack", "deep", "deeper"), 998);       // 두 단계 안쪽은 보지 않음
        Song(Path.Combine("__MACOSX", "Twice"), 997);            // 압축 부속 폴더
        File.WriteAllText(Path.Combine(_root, "Pack", "readme.txt"), "모음");

        var first = HwaScan.Scan(_root, null)!;

        Assert.Equal(new[] { 102f, 103f, 104f, 101f }, first.Albums.Select(a => a.Bpm));
        Assert.Equal(new[] { "CUSTOM_A", "CUSTOM_B", "CUSTOM_PLAIN", "CUSTOM_TWICE" }, first.Albums.Select(a => a.TrackId));
        Assert.Equal(HwaStamp.Compute(_root), first.Stamp);
        Assert.Equal(4, HwaScan.Scan(_root, first.Cache)!.Reused);

        // 안쪽 곡을 고치거나 더해도 변경으로 잡힌다.
        Song(Path.Combine("Pack", "c"), 105);
        Assert.NotEqual(first.Stamp, HwaStamp.Compute(_root));
        var second = HwaScan.Scan(_root, first.Cache)!;
        Assert.Equal(5, second.Albums.Count);
        Assert.Equal(4, second.Reused);
        Assert.Equal(HwaStamp.Compute(_root), second.Stamp);
    }

    // v2.11.43: macOS에서 USB로 옮긴 폴더의 "._" 파일은 확장자가 같고 이름 순으로 맨 앞이라 진짜 파일 대신 골라졌다.
    [Fact]
    public void Scan_IgnoresAppleDoubleFiles()
    {
        string dir = Path.Combine(_root, "Mac Song");
        Directory.CreateDirectory(dir);
        foreach (var name in new[] { "chart.bms", "song.ogg", "movie.mp4", "cover.png", "readme.txt" })
        {
            File.WriteAllBytes(Path.Combine(dir, "._" + name), new byte[] { 0, 5, 0x16, 7, 0, 2, 0, 0 });
            File.WriteAllText(Path.Combine(dir, name), name == "chart.bms" ? "#BPM 175\n#00111:01\n" : "title: Mac Title");
        }

        var result = HwaScan.Scan(_root, null)!;

        var album = Assert.Single(result.Albums);
        Assert.Equal(175f, album.Bpm);
        Assert.Equal("Mac Title", album.Title);
        Assert.Equal(new[] { "chart.bms", "song.ogg", "movie.mp4", "cover.png" },
            new[] { album.BmsPath, album.BgmPath, album.BgaPath, album.JacketPath }.Select(Path.GetFileName));
        Assert.Equal(HwaStamp.Compute(_root), result.Stamp); // 지문에는 그대로 들어가 변경 확인과 같은 값
    }

    // v2.11.42: 스캔 순간 잠겨 있던 파일은 기본값으로 캐시되면 안 된다. 파일을 다시 저장하지 않는 한 지문이 같아 계속 남았다.
    [Fact]
    public void Scan_LockedFiles_AreNotCached_AndKeepPreviousValues()
    {
        string dir = Path.Combine(_root, "Song");
        Directory.CreateDirectory(dir);
        string bms = Path.Combine(dir, "a.bms"), info = Path.Combine(dir, "info.txt");
        File.WriteAllText(bms, "#BPM 180\n#00111:01\n");
        File.WriteAllText(info, "title: Real\nartist: Someone\nlevel: 2,5,8,11");

        // 1) 처음부터 잠겨 있음: 기본값으로 보여 주되 재사용 기록에는 넣지 않는다.
        HwaScan.Result locked;
        using (new FileStream(bms, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        using (new FileStream(info, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            locked = HwaScan.Scan(_root, null)!;
        Assert.Equal(1, locked.ReadFailures);
        Assert.Single(locked.Albums);
        Assert.Empty(locked.Cache);

        // 2) 풀린 뒤 같은 지문으로 다시 스캔하면 제대로 읽힌다.
        var ok = HwaScan.Scan(_root, locked.Cache)!;
        Assert.Equal(locked.Stamp, ok.Stamp);
        Assert.Equal(0, ok.ReadFailures);
        Assert.Equal("Real", ok.Albums[0].Title);
        Assert.Equal(180f, ok.Albums[0].Bpm);

        // 3) 읽은 적이 있는 곡이 저장 중이면 지난 값을 유지한다.
        File.WriteAllText(bms, "#BPM 200\n#00111:01\n#00211:01\n");
        HwaScan.Result saving;
        using (new FileStream(bms, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            saving = HwaScan.Scan(_root, HwaScan.Scan(_root, ok.Cache)!.Cache)!; // 연달아 두 번 못 읽어도
        Assert.Equal(1, saving.ReadFailures);
        Assert.Equal("Real", saving.Albums[0].Title);
        Assert.Equal(180f, saving.Albums[0].Bpm);
        Assert.Equal(200f, HwaScan.Scan(_root, saving.Cache)!.Albums[0].Bpm);
    }

    [Fact]
    public void ScanAndFindHelpers_HandleNullOrEmptySafely()
    {
        var empty = HwaScan.Scan(null!, null);
        Assert.NotNull(empty);
        Assert.Empty(empty!.Albums);
        Assert.Null(HwaScan.FindNamedFile(null!, "music", HwaScan.AudioExtensions));
        Assert.Null(HwaScan.FindFirstByExtension(Array.Empty<string>(), HwaScan.BmsExtensions));
        Assert.Equal("dir/Music.OGG", HwaScan.FindNamedFile(new[] { null!, "dir/demo.ogg", "dir/Music.OGG" }, "music", HwaScan.AudioExtensions));
        Assert.Equal("dir/song.mp3", HwaScan.FindFirstByExtension(new[] { null!, "dir/demo.ogg", "dir/song.mp3" }, HwaScan.AudioExtensions, "demo"));
    }

    [Fact]
    public void BuildAlbumInfo_TrimsTrailingDirectorySeparator()
    {
        string dir = Path.Combine(_root, "Trailing Song");
        Directory.CreateDirectory(dir);
        string bms = Path.Combine(dir, "chart.bms");
        File.WriteAllText(bms, "#BPM 140\n#00111:01\n");

        var album = HwaScan.BuildAlbumInfo(dir + Path.DirectorySeparatorChar, bms, new[] { bms });
        Assert.Equal("CUSTOM_TRAILING_SONG", album.TrackId);
        Assert.Equal("Trailing Song", album.Title);
    }
}
