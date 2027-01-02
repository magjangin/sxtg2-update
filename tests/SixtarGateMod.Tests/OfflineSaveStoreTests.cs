using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

/// <summary>2026-12-06 (v2.6.2): Steam 미실행 시 Steam Cloud → 로컬 저장소 경로 규칙·읽기/쓰기·언어 대체값.</summary>
public class OfflineSaveStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "sxtg-offline-" + Guid.NewGuid().ToString("N"));
    private string Primary => Path.Combine(_root, OfflineSaveStore.FolderName);
    private string Legacy => Path.Combine(_root, OfflineSaveStore.LegacyFolderName);

    public void Dispose()
    {
        try { if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true); }
        catch (IOException) { /* 임시 폴더 정리 실패는 테스트 결과와 무관 */ }
    }

    [Theory]
    [InlineData("PlayRecord.dat", "PlayRecord.dat")]
    [InlineData("dir/sub/file.bin", "dir_sub_file.bin")]
    [InlineData("\\a\\b.sav", "a_b.sav")]
    [InlineData("a..b.dat", "a..b.dat")]
    [InlineData("a:b*c?.dat", "a_b_c_.dat")]
    [InlineData("save.", "save_")]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("COM1.sav", "_COM1.sav")]
    [InlineData("CONSOLE.txt", "CONSOLE.txt")]
    [InlineData("COM0.sav", "_COM0.sav")]
    [InlineData("lpt0", "_lpt0")]
    [InlineData("COM¹.dat", "_COM¹.dat")]
    [InlineData("LPT³", "_LPT³")]
    [InlineData("e\u0301.dat", "é.dat")]
    [InlineData("\u110F\u1175\u11A8.dat", "킥.dat")]
    public void SanitizeName_FlattensAndNeutralizes(string input, string expected)
        => Assert.Equal(expected, OfflineSaveStore.SanitizeName(input));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("../evil.dat")]
    [InlineData("a/../b.dat")]
    [InlineData("a/./b.dat")]
    [InlineData("...")]
    public void SanitizeName_RejectsTraversalAndEmpty(string? input)
        => Assert.Null(OfflineSaveStore.SanitizeName(input));

    [Fact]
    public void SanitizeName_ShortensLongNamesWithoutCollision()
    {
        string a = new string('x', 300) + "A";
        string b = new string('x', 300) + "B";
        string? sa = OfflineSaveStore.SanitizeName(a);
        string? sb = OfflineSaveStore.SanitizeName(b);
        Assert.NotNull(sa);
        Assert.Equal(OfflineSaveStore.MaxNameLength, sa!.Length);
        Assert.NotEqual(sa, sb);
        Assert.Equal(sa, OfflineSaveStore.SanitizeName(a)); // 같은 이름은 늘 같은 파일
    }

    [Fact]
    public void ResolvePath_StaysInsideRoot()
    {
        foreach (var name in new[] { "x.dat", "dir/x.dat", "C:/Windows/x.dat", "//server/share/x" })
        {
            string? path = OfflineSaveStore.ResolvePath(Primary, name);
            Assert.NotNull(path);
            Assert.Equal(Path.GetFullPath(Primary), Path.GetDirectoryName(Path.GetFullPath(path!)));
        }
    }

    [Fact]
    public void WriteReadExistsDelete_RoundTrip()
    {
        Assert.False(OfflineSaveStore.Exists(Primary, Legacy, "rec.dat"));
        Assert.Null(OfflineSaveStore.Read(Primary, Legacy, "rec.dat"));

        Assert.True(OfflineSaveStore.Write(Primary, "rec.dat", new byte[] { 1, 2, 3 }));
        Assert.True(OfflineSaveStore.Exists(Primary, Legacy, "rec.dat"));
        Assert.Equal(new byte[] { 1, 2, 3 }, OfflineSaveStore.Read(Primary, Legacy, "rec.dat"));
        Assert.Empty(Directory.GetFiles(Primary, "*.tmp"));

        Assert.True(OfflineSaveStore.Write(Primary, "rec.dat", Array.Empty<byte>()));
        Assert.Equal(Array.Empty<byte>(), OfflineSaveStore.Read(Primary, Legacy, "rec.dat"));

        Assert.True(OfflineSaveStore.Delete(Primary, Legacy, "rec.dat"));
        Assert.False(OfflineSaveStore.Exists(Primary, Legacy, "rec.dat"));
        Assert.False(OfflineSaveStore.Delete(Primary, Legacy, "rec.dat"));
        Assert.False(OfflineSaveStore.Write(Primary, "../x", new byte[] { 9 }));
    }

    [Fact]
    public void LegacyFolder_IsReadAsFallback_PrimaryWins_DeleteClearsBoth()
    {
        Directory.CreateDirectory(Legacy);
        File.WriteAllBytes(Path.Combine(Legacy, "opt.json"), new byte[] { 7 });

        Assert.True(OfflineSaveStore.Exists(Primary, Legacy, "opt.json"));
        Assert.Equal(new byte[] { 7 }, OfflineSaveStore.Read(Primary, Legacy, "opt.json"));
        Assert.False(OfflineSaveStore.Exists(Primary, null, "opt.json"));

        OfflineSaveStore.Write(Primary, "opt.json", new byte[] { 8 });
        Assert.Equal(new byte[] { 8 }, OfflineSaveStore.Read(Primary, Legacy, "opt.json"));
        Assert.True(File.Exists(Path.Combine(Legacy, "opt.json"))); // 쓰기는 옛 위치를 건드리지 않음(비파괴)

        Assert.True(OfflineSaveStore.Delete(Primary, Legacy, "opt.json"));
        Assert.False(File.Exists(Path.Combine(Legacy, "opt.json")));
        Assert.False(OfflineSaveStore.Exists(Primary, Legacy, "opt.json"));
    }

    // v2.10.6: 새 위치 삭제가 잠김으로 실패해도 옛 위치는 마저 지운다(지난 세이브가 보조 읽기로 되살아나지 않게).
    [Fact]
    public void Delete_LockedPrimary_StillClearsLegacy_ThenReportsFailure()
    {
        Directory.CreateDirectory(Primary);
        Directory.CreateDirectory(Legacy);
        string primary = Path.Combine(Primary, "lock.dat"), legacy = Path.Combine(Legacy, "lock.dat");
        File.WriteAllBytes(primary, new byte[] { 1 });
        File.WriteAllBytes(legacy, new byte[] { 2 });

        Exception? ex;
        // 삭제 공유 없이 열어 둠 = Windows에서는 지울 수 없음(백신·색인이 붙잡은 상태). 리눅스는 열린 파일도 지워진다.
        using (new FileStream(primary, FileMode.Open, FileAccess.Read, FileShare.Read))
            ex = Record.Exception(() => OfflineSaveStore.Delete(Primary, Legacy, "lock.dat"));

        Assert.False(File.Exists(legacy));
        if (OperatingSystem.IsWindows())
        {
            Assert.IsAssignableFrom<IOException>(ex);
            Assert.True(File.Exists(primary));
            Assert.True(OfflineSaveStore.Delete(Primary, Legacy, "lock.dat")); // 잠금이 풀리면 지워짐
        }
        else
        {
            Assert.Null(ex);
        }
        Assert.False(OfflineSaveStore.Exists(Primary, Legacy, "lock.dat"));
    }

    // v2.8.2: 게임 FlagModule.Set은 같은 값도 매번 FileWrite → 같은 내용이면 임시 파일·플러시·교체를 건너뛴다.
    [Fact]
    public void Write_SkipsIdenticalContent_ButWritesChanges()
    {
        Assert.True(OfflineSaveStore.Write(Primary, "flag_guide", new byte[] { 1, 2, 3 }));
        string path = Path.Combine(Primary, "flag_guide");
        var old = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, old);

        Assert.True(OfflineSaveStore.Write(Primary, "flag_guide", new byte[] { 1, 2, 3 }));
        Assert.Equal(old, File.GetLastWriteTimeUtc(path)); // 다시 쓰지 않음

        Assert.True(OfflineSaveStore.Write(Primary, "flag_guide", new byte[] { 1, 2, 4 })); // 같은 길이, 다른 내용
        Assert.Equal(new byte[] { 1, 2, 4 }, File.ReadAllBytes(path));
        Assert.True(OfflineSaveStore.Write(Primary, "flag_guide", new byte[] { 1, 2 })); // 다른 길이
        Assert.Equal(new byte[] { 1, 2 }, File.ReadAllBytes(path));
        Assert.Empty(Directory.GetFiles(Primary, "*.tmp"));
    }

    [Fact]
    public void Write_KeepsFirstPreviousVersionPerDay_AndPrunesOldDays()
    {
        var day1 = new DateTime(2026, 12, 14, 9, 0, 0);
        string backupDay1 = Path.Combine(OfflineSaveStore.BackupRoot(Primary), "2026-12-14", "PlayRecord.dat");

        Assert.True(OfflineSaveStore.Write(Primary, "PlayRecord.dat", new byte[] { 1 }, day1));
        Assert.False(File.Exists(backupDay1)); // 처음 쓰는 파일은 남길 이전 내용이 없음

        Assert.True(OfflineSaveStore.Write(Primary, "PlayRecord.dat", new byte[] { 2 }, day1.AddHours(1)));
        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(backupDay1)); // 그날 첫 변경 직전 상태

        Assert.True(OfflineSaveStore.Write(Primary, "PlayRecord.dat", new byte[] { 3 }, day1.AddHours(2)));
        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(backupDay1)); // 같은 날 두 번째 변경은 백업을 덮지 않음
        Assert.Equal(new byte[] { 3 }, OfflineSaveStore.Read(Primary, null, "PlayRecord.dat"));

        Assert.True(OfflineSaveStore.Write(Primary, "PlayRecord.dat", new byte[] { 3 }, day1.AddDays(1)));
        Assert.False(Directory.Exists(Path.Combine(OfflineSaveStore.BackupRoot(Primary), "2026-12-15"))); // 같은 내용은 쓰지도 백업하지도 않음

        // 다른 이름 폴더·파일은 그대로 두고 날짜 폴더만 최신 7개
        string backupRoot = OfflineSaveStore.BackupRoot(Primary);
        Directory.CreateDirectory(Path.Combine(backupRoot, "keep-me"));
        for (int d = 1; d <= 9; d++)
            Assert.True(OfflineSaveStore.Write(Primary, "PlayRecord.dat", new byte[] { (byte)(10 + d) }, day1.AddDays(d)));
        var days = Directory.GetDirectories(backupRoot).Select(Path.GetFileName).Where(n => n != "keep-me").OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(OfflineSaveStore.BackupDays, days.Length);
        Assert.Equal("2026-12-17", days[0]);
        Assert.Equal("2026-12-23", days[^1]);
        Assert.True(Directory.Exists(Path.Combine(backupRoot, "keep-me")));
        Assert.Equal(new byte[] { 18 }, File.ReadAllBytes(Path.Combine(backupRoot, "2026-12-23", "PlayRecord.dat")));
    }

    [Fact]
    public void Delete_BacksUpBeforeDeleting_PrimaryOrLegacy_ThenRewriteKeepsThatBackup()
    {
        var day = new DateTime(2026, 12, 14, 9, 0, 0);
        string backupDir = Path.Combine(OfflineSaveStore.BackupRoot(Primary), "2026-12-14");

        Assert.True(OfflineSaveStore.Write(Primary, "Flag.dat", new byte[] { 7, 7 }, day));
        Assert.True(OfflineSaveStore.Delete(Primary, Legacy, "Flag.dat", day.AddMinutes(1)));
        Assert.False(File.Exists(Path.Combine(Primary, "Flag.dat")));
        Assert.Equal(new byte[] { 7, 7 }, File.ReadAllBytes(Path.Combine(backupDir, "Flag.dat")));

        // 지우고 새로 쓰기(초기화): 그날 백업은 지우기 전 내용 그대로
        Assert.True(OfflineSaveStore.Write(Primary, "Flag.dat", new byte[] { 0 }, day.AddMinutes(2)));
        Assert.True(OfflineSaveStore.Write(Primary, "Flag.dat", new byte[] { 1 }, day.AddMinutes(3)));
        Assert.Equal(new byte[] { 7, 7 }, File.ReadAllBytes(Path.Combine(backupDir, "Flag.dat")));

        // 옛 위치에만 있는 파일도 지우기 전에 남김(백업은 새 위치 옆 폴더로)
        Directory.CreateDirectory(Legacy);
        File.WriteAllBytes(Path.Combine(Legacy, "Old.dat"), new byte[] { 5 });
        Assert.True(OfflineSaveStore.Delete(Primary, Legacy, "Old.dat", day));
        Assert.Equal(new byte[] { 5 }, File.ReadAllBytes(Path.Combine(backupDir, "Old.dat")));

        Assert.False(OfflineSaveStore.Delete(Primary, Legacy, "Missing.dat", day)); // 없는 파일: 백업도 없음
        Assert.False(File.Exists(Path.Combine(backupDir, "Missing.dat")));
    }

    [Fact]
    public void BackupRoot_IsSiblingOfSaveFolder()
    {
        Assert.Equal(Path.Combine("C:", "UserData", "SixtarGateMod.OfflineSave") + ".backup",
            OfflineSaveStore.BackupRoot(Path.Combine("C:", "UserData", "SixtarGateMod.OfflineSave") + Path.DirectorySeparatorChar));
    }

    [Fact]
    public void Write_MovesIdenticalLegacyContentToPrimary()
    {
        Directory.CreateDirectory(Legacy);
        File.WriteAllBytes(Path.Combine(Legacy, "opt.json"), new byte[] { 5, 6 });
        Assert.True(OfflineSaveStore.Write(Primary, "opt.json", new byte[] { 5, 6 }));
        Assert.Equal(new byte[] { 5, 6 }, File.ReadAllBytes(Path.Combine(Primary, "opt.json"))); // 옛 위치와 같아도 새 위치에 씀
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(64 * 1024)]
    [InlineData(64 * 1024 + 1)]
    [InlineData(200_000)]
    public void HasSameContent_ComparesWholeFileAcrossBufferBoundaries(int length)
    {
        Directory.CreateDirectory(Primary);
        string path = Path.Combine(Primary, "big.bin");
        var data = new byte[length];
        new Random(length).NextBytes(data);
        Assert.False(OfflineSaveStore.HasSameContent(path, data)); // 없음
        File.WriteAllBytes(path, data);
        Assert.True(OfflineSaveStore.HasSameContent(path, data));
        if (length == 0) return;
        var changed = (byte[])data.Clone();
        changed[^1] ^= 0xFF; // 마지막 바이트(버퍼 경계 뒤)만 다름
        Assert.False(OfflineSaveStore.HasSameContent(path, changed));
    }

    [Theory]
    [InlineData("ko-KR", "koreana")]
    [InlineData("ko", "koreana")]
    [InlineData("KO_kr", "koreana")]
    [InlineData("ja-JP", "japanese")]
    [InlineData("zh-CN", "english")]
    [InlineData("en-US", "english")]
    [InlineData("", "english")]
    [InlineData(null, "english")]
    public void SteamLanguageFor_MapsToNamesTheGameCompares(string? culture, string expected)
        => Assert.Equal(expected, OfflineSaveStore.SteamLanguageFor(culture));

    // MelonLoader .NET은 System.Globalization.Invariant=true라 문화권 이름이 늘 "": OS LANGID가 먼저다(v2.7.7).
    [Theory]
    [InlineData("", 0x0412, "koreana")]   // ko-KR
    [InlineData("", 0x0411, "japanese")]  // ja-JP
    [InlineData("", 0x0409, "english")]   // en-US
    [InlineData("", 0x0804, "english")]   // zh-CN
    [InlineData("ko-KR", 0x0409, "english")] // OS가 영어면 문화권보다 OS
    [InlineData("ja-JP", 0, "japanese")]  // LANGID를 모르면 문화권
    [InlineData("", 0, "english")]
    [InlineData(null, 0x0012, "koreana")] // 주 언어만 있는 LANGID
    public void SteamLanguageFor_PrefersOsUiLanguage(string? culture, int langId, string expected)
        => Assert.Equal(expected, OfflineSaveStore.SteamLanguageFor(culture, langId));

    [Fact]
    public void Write_NullRootOrNullData_ReturnsFalse_AndEmptyFileReadsBackEmpty()
    {
        Assert.False(OfflineSaveStore.Write("", "save.bin", new byte[] { 1 }));
        Assert.False(OfflineSaveStore.Write(_root, "save.bin", null!));
        Assert.Null(OfflineSaveStore.ResolvePath(null!, "save.bin"));
        Assert.False(OfflineSaveStore.Exists(null!, null, "save.bin"));
        Assert.Null(OfflineSaveStore.Read(null!, null, "save.bin"));

        Assert.True(OfflineSaveStore.Write(_root, "empty.bin", Array.Empty<byte>()));
        var read = OfflineSaveStore.Read(_root, null, "empty.bin");
        Assert.NotNull(read);
        Assert.Empty(read!);
    }

    [Fact]
    public void SanitizeName_FastPathPreservesValidAndReplacesInvalid()
    {
        Assert.Equal("PlayRecordModule", OfflineSaveStore.SanitizeName("PlayRecordModule"));
        Assert.Equal("dir_sub_file_name.dat", OfflineSaveStore.SanitizeName("dir/sub/file:name.dat"));
        Assert.Equal("_CON.txt", OfflineSaveStore.SanitizeName("CON.txt"));
        OfflineSaveStore.PruneBackups(Path.Combine(_root, "missing-backup-dir"), 7);
    }

    [Fact]
    public void SanitizeName_LongNameDoesNotSplitSurrogatePair()
    {
        int cut = OfflineSaveStore.MaxNameLength - 9;
        string input = new string('a', cut - 1) + "\uD83D\uDE00" + new string('b', 20);
        string? sanitized = OfflineSaveStore.SanitizeName(input);
        Assert.NotNull(sanitized);
        Assert.True(sanitized!.Length <= OfflineSaveStore.MaxNameLength);
        Assert.DoesNotContain(sanitized, c => char.IsSurrogate(c));
    }
}
