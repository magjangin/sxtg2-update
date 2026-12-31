using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace SixtarGateMod.Managers;

/// <summary>
/// 쓰기 도중 프로세스가 종료돼도 파일이 반쪽이 되지 않도록 임시 파일(.tmp)에 쓴 뒤 원자적으로 교체한다.
/// v2.6.8: 교체(File.Move)가 공유 위반으로 실패하면 짧게 다시 시도한다. Windows에서는 백신·검색 색인·클라우드 동기화가
/// 방금 쓴 파일을 잠깐 열어 두거나 사용자가 편집기로 config.txt를 열어 두면 교체가 IOException/UnauthorizedAccessException으로
/// 실패해, 오프라인 세이브 저장이나 설정 갱신이 그 한 번 통째로 사라졌다. <c>durable</c>이면 교체 전에
/// 디스크까지 플러시해 정전·강제 종료 뒤 0바이트 파일이 남지 않게 한다(세이브·설정처럼 다시 만들 수 없는 파일만).
/// </summary>
internal static class AtomicFile
{
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    /// <summary>교체·삭제 시도 횟수(첫 시도 포함). 대기는 25·50·75ms로 최악 150ms.</summary>
    internal const int MoveAttempts = 4;
    /// <summary>공유 읽기 기본 시도 횟수.</summary>
    internal const int DefaultReadAttempts = 3;
    /// <summary>공유 읽기 기본 재시도 대기(ms).</summary>
    internal const int DefaultReadRetryDelayMs = 50;
    /// <summary>재시도 간격 배수(ms). n번째 재시도 전 <c>RetryStepMs * n</c> 대기.</summary>
    internal const int RetryStepMs = 25;
    /// <summary>원자적 임시 파일 쓰기 버퍼 크기.</summary>
    private const int WriteBufferSize = 4096;

    public static void WriteAllText(string path, string content, bool durable = false)
    {
        ArgumentNullException.ThrowIfNull(content);
        WriteAtomic(path, Utf8NoBom.GetBytes(content), durable);
    }

    public static void WriteAllLines(string path, IEnumerable<string> lines, bool durable = false)
    {
        ArgumentNullException.ThrowIfNull(lines);
        // File.WriteAllLines와 같은 모양(줄마다 뒤에 줄바꿈)
        var sb = new StringBuilder();
        foreach (var line in lines) sb.Append(line).Append(Environment.NewLine);
        WriteAtomic(path, Utf8NoBom.GetBytes(sb.ToString()), durable);
    }

    public static void WriteAllBytes(string path, byte[] bytes, bool durable = false)
        => WriteAtomic(path, bytes, durable);

    /// <summary>
    /// 다른 프로세스가 쓰기로 열어 둔 파일도 읽고(<see cref="FileShare.ReadWrite"/> | <see cref="FileShare.Delete"/>), 공유 위반 같은
    /// 일시적 <see cref="IOException"/>이면 잠깐 뒤 다시 읽는다. 파일·폴더가 없으면 null, 끝내 못 읽으면 마지막 예외를 그대로 던진다.
    /// v2.10.4: <c>SteamManifest.ReadText</c>(v2.8.4)에 있던 것을 모드 캐시 파일(<c>UserData\SixtarGateMod.*</c>) 읽기에도
    /// 쓰도록 여기로 옮겼다. 전에는 람다 번역 사전·ICF 결과를 <c>File.ReadAllText</c>(쓰기 공유 없음, 재시도 없음)로 읽어,
    /// 백신·검색 색인이 방금 쓴 캐시를 잠깐 열어 두면 부팅 때 사전 전체 재번역·IL2CPP 메서드 전체 재스캔으로 넘어갔다.
    /// </summary>
    public static string? ReadAllTextShared(string? path, int attempts = DefaultReadAttempts, int retryDelayMs = DefaultReadRetryDelayMs)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (attempts < 1) attempts = 1;
        if (retryDelayMs < 0) retryDelayMs = 0;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                using var fs = new FileStream(path!, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (fs.Length > Loaders.TextDecoder.MaxTextBytes)
                    throw new InvalidDataException($"캐시/텍스트 파일이 너무 큽니다({fs.Length}바이트): '{Path.GetFileName(path)}'");
                using var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                return Loaders.TextDecoder.NormalizeLoneCarriageReturns(reader.ReadToEnd());
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return null;
            }
            catch (Exception ex) when (attempt < attempts && IsTransient(ex))
            {
                Thread.Sleep(retryDelayMs);
            }
        }
    }

    private static void WriteAtomic(string path, byte[] data, bool durable)
    {
        // v2.11.35: 인자 검사를 임시 파일 만들기 전에. 전에는 경로가 null·빈 문자열이면 임시 파일 이름이 ".{pid}.{guid}.tmp"가 되어
        // 현재 폴더(게임 폴더)에 쓰였다가 교체 단계 예외로 지워졌고, 바이트가 null이면 빈 임시 파일을 만든 뒤 NullReferenceException이 났다.
        ValidatePath(path);
        ArgumentNullException.ThrowIfNull(data);
        EnsureParent(path);
        string tmp = $"{path}.{Environment.ProcessId}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, WriteBufferSize, FileOptions.None))
            {
                fs.Write(data, 0, data.Length);
                if (durable) fs.Flush(flushToDisk: true);
            }
            MoveWithRetry(tmp, path);
        }
        catch
        {
            TryDeleteTemp(tmp);
            throw;
        }
    }

    /// <summary>
    /// 파일을 지운다. 없으면 false, 지웠으면 true. 공유 위반·잠금 같은 일시적 실패(<see cref="IsTransient"/>)는 교체와 같은
    /// 간격(25·50·75ms)으로 다시 시도하고, 끝내 실패하면 마지막 예외를 그대로 던진다(v2.10.6). 백신·색인이 세이브를 잠깐
    /// 열어 두면 Steam Cloud 대체 저장소의 삭제가 그 한 번 통째로 실패하던 것을 막는다.
    /// </summary>
    public static bool DeleteWithRetry(string path)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                if (!File.Exists(path)) return false;
                File.Delete(path);
                return true;
            }
            catch (Exception ex) when (attempt < MoveAttempts && IsTransient(ex))
            {
                Thread.Sleep(RetryStepMs * attempt);
            }
        }
    }

    private static void MoveWithRetry(string tmp, string path)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(tmp, path, overwrite: true);
                return;
            }
            catch (Exception ex) when (attempt < MoveAttempts && IsTransient(ex))
            {
                Thread.Sleep(RetryStepMs * attempt);
            }
        }
    }

    /// <summary>잠깐 기다리면 풀릴 수 있는 실패(공유 위반·잠금). 경로가 없거나 너무 긴 것은 다시 해도 같다.</summary>
    internal static bool IsTransient(Exception ex)
        => ex is UnauthorizedAccessException
           || (ex is IOException && ex is not FileNotFoundException && ex is not DirectoryNotFoundException
               && ex is not PathTooLongException && ex is not DriveNotFoundException && ex is not EndOfStreamException);

    private static void TryDeleteTemp(string tmp)
    {
        try { if (File.Exists(tmp)) File.Delete(tmp); }
        catch (Exception) { /* 정리 실패는 무시하고 원래 예외를 전파 */ }
    }

    /// <summary>쓰기 대상 경로 검사: null은 <see cref="ArgumentNullException"/>, 빈 문자열·공백만은 <see cref="ArgumentException"/>.</summary>
    internal static void ValidatePath(string? path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("파일 경로가 비어 있습니다.", nameof(path));
    }

    private static void EnsureParent(string path)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
    }
}
