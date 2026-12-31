using SixtarGateMod.Managers;
using Xunit;

namespace SixtarGateMod.Tests;

public class AtomicFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sxtg-atomic-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch (IOException) { /* 임시 폴더 정리 실패는 시험 결과와 무관 */ }
    }

    [Fact]
    public void ReadAllTextShared_ReadsCacheWhileAnotherHandleHoldsItForWriting_AndMissingIsNull()
    {
        string path = Path.Combine(_dir, "SixtarGateMod.LambdaMap.json");
        AtomicFile.WriteAllText(path, "{\"buildFingerprint\": \"x\"}");
        // 백신·색인처럼 쓰기 공유로 열어 둔 동안에도 읽힌다(전에는 File.ReadAllText 실패 → 부팅 때 전체 재번역).
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete))
            Assert.Equal("{\"buildFingerprint\": \"x\"}", AtomicFile.ReadAllTextShared(path));
        Assert.Null(AtomicFile.ReadAllTextShared(Path.Combine(_dir, "none.txt")));
        Assert.Null(AtomicFile.ReadAllTextShared(Path.Combine(_dir, "no_dir", "none.txt")));
        Assert.Null(AtomicFile.ReadAllTextShared(null));
    }

    [Fact]
    public void DeleteWithRetry_ReportsWhetherAFileWasRemoved()
    {
        string path = Path.Combine(_dir, "save.dat");
        AtomicFile.WriteAllBytes(path, new byte[] { 1 });
        Assert.True(AtomicFile.DeleteWithRetry(path));
        Assert.False(File.Exists(path));
        Assert.False(AtomicFile.DeleteWithRetry(path));
        Assert.False(AtomicFile.DeleteWithRetry(Path.Combine(_dir, "no_dir", "save.dat")));
    }

    [Fact]
    public void WriteAllText_CreatesParentFolderAndLeavesNoTempFile()
    {
        string path = Path.Combine(_dir, "sub", "state.txt");
        AtomicFile.WriteAllText(path, "a=1");
        Assert.Equal("a=1", File.ReadAllText(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void WriteAllText_OverwritesExistingFile_WithoutBom()
    {
        string path = Path.Combine(_dir, "x.txt");
        AtomicFile.WriteAllText(path, "old");
        AtomicFile.WriteAllText(path, "한글");
        var bytes = File.ReadAllBytes(path);
        Assert.NotEqual(0xEF, bytes[0]); // UTF-8 BOM 없음
        Assert.Equal("한글", File.ReadAllText(path));
    }

    [Fact]
    public void WriteAllLines_WritesEveryLine()
    {
        string path = Path.Combine(_dir, "lines.txt");
        AtomicFile.WriteAllLines(path, new[] { "k1=v1", "k2=v2" });
        Assert.Equal(new[] { "k1=v1", "k2=v2" }, File.ReadAllLines(path));
        // File.WriteAllLines와 같은 모양: 마지막 줄 뒤에도 줄바꿈
        Assert.EndsWith(Environment.NewLine, File.ReadAllText(path));
    }

    [Fact]
    public void WriteAllBytes_Durable_WritesSameBytes()
    {
        string path = Path.Combine(_dir, "save.bin");
        var data = new byte[] { 0, 1, 2, 0xFF };
        AtomicFile.WriteAllBytes(path, data, durable: true);
        Assert.Equal(data, File.ReadAllBytes(path));
        Assert.Single(Directory.GetFiles(_dir)); // 임시 파일이 남지 않음
    }

    [Fact]
    public async Task Write_RetriesWhileTargetIsBrieflyLocked()
    {
        // Windows에서는 공유 위반으로 첫 교체가 실패하고 잠금이 풀린 뒤 다시 시도해 성공한다(리눅스는 처음부터 성공).
        string path = Path.Combine(_dir, "locked.txt");
        AtomicFile.WriteAllText(path, "old");
        var holder = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        // 잠금 해제는 이 스레드에서 직접(스레드 풀 지연으로 재시도 예산 150ms를 넘겨 CI에서 흔들리지 않게)
        var writer = Task.Run(() => AtomicFile.WriteAllText(path, "new"));
        Thread.Sleep(30);
        holder.Dispose();
        await writer;
        Assert.Equal("new", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Write_InvalidArgumentsThrowBeforeAnyTempFile()
    {
        // 경로가 비면 임시 파일이 현재 폴더에 생기던 것(v2.11.34 이전)을 막고, 인자 예외를 먼저 낸다
        Directory.CreateDirectory(_dir);
        string cwd = Directory.GetCurrentDirectory();
        int before = Directory.GetFiles(cwd, "*.tmp").Length;
        Assert.Throws<ArgumentNullException>(() => AtomicFile.WriteAllText(null!, "x"));
        Assert.Throws<ArgumentException>(() => AtomicFile.WriteAllText("", "x"));
        Assert.Throws<ArgumentException>(() => AtomicFile.WriteAllBytes("  ", new byte[] { 1 }));
        Assert.Equal(before, Directory.GetFiles(cwd, "*.tmp").Length);

        string path = Path.Combine(_dir, "null-data.bin");
        Assert.Throws<ArgumentNullException>(() => AtomicFile.WriteAllBytes(path, null!));
        Assert.Throws<ArgumentNullException>(() => AtomicFile.WriteAllText(path, null!));
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Fact]
    public void Write_PermanentFailureThrowsAndLeavesNoTempFile()
    {
        // 대상 경로가 폴더면 몇 번을 다시 해도 실패한다: 예외를 그대로 내고 임시 파일은 지운다
        string path = Path.Combine(_dir, "dir-target");
        Directory.CreateDirectory(path);
        Assert.ThrowsAny<Exception>(() => AtomicFile.WriteAllText(path, "x"));
        Assert.Empty(Directory.GetFiles(_dir));
    }

    [Theory]
    [InlineData(typeof(IOException), true)]
    [InlineData(typeof(UnauthorizedAccessException), true)]
    [InlineData(typeof(FileNotFoundException), false)]
    [InlineData(typeof(DirectoryNotFoundException), false)]
    [InlineData(typeof(PathTooLongException), false)]
    [InlineData(typeof(EndOfStreamException), false)]
    [InlineData(typeof(InvalidOperationException), false)]
    public void IsTransient_OnlySharingStyleFailures(Type exceptionType, bool expected)
        => Assert.Equal(expected, AtomicFile.IsTransient((Exception)Activator.CreateInstance(exceptionType)!));

    [Fact]
    public void ReadAllTextShared_NormalizesLoneCarriageReturns()
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, "mac-cr.txt");
        File.WriteAllText(path, "line1\rline2\rline3", new System.Text.UTF8Encoding(false));
        Assert.Equal("line1\nline2\nline3", AtomicFile.ReadAllTextShared(path));
    }
}
