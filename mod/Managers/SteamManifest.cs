using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace SixtarGateMod.Managers;

/// <summary>
/// Steam <c>appmanifest_&lt;AppID&gt;.acf</c> 읽기(순수 계산, Unity 의존 없음 → 단위 테스트 대상). 쓰는 쪽은 <see cref="UpdateGuard"/>.
/// v2.6.8 전에는 UpdateGuard 안의 정규식 한 줄로 <c>buildid</c>만 읽어서, Steam이 새 빌드를 받을 준비를 마쳤는데
/// (<c>TargetBuildID</c>가 <c>buildid</c>와 다르거나 <c>StateFlags</c>에 "업데이트 필요" 비트) 아직 적용 전인 상태를 알 수 없었다.
/// <c>AutoUpdateBehavior=0</c>은 자동 업데이트를 막지 못하므로(AGENTS.md 1절), 다음 실행 때 게임이 바뀔 수 있다고 미리 알린다.
/// </summary>
public static class SteamManifest
{
    /// <summary>StateFlags 비트: 업데이트 필요(Steam EAppState.UpdateRequired).</summary>
    public const int StateUpdateRequired = 2;

    /// <summary>
    /// 최상위 <c>"key"  "value"</c> 줄의 값(첫 번째, 키는 대소문자 무시·정확히 일치). 없으면 null.
    /// 키 앞에 따옴표를 요구하므로 <c>buildid</c>로 <c>"TargetBuildID"</c>를 잘못 집지 않는다.
    /// </summary>
    public static string? Field(string? acfText, string key)
    {
        if (string.IsNullOrEmpty(acfText) || string.IsNullOrEmpty(key)) return null;
        var m = Regex.Match(acfText, "\"" + Regex.Escape(key) + "\"[ \\t]+\"([^\"\\r\\n]*)\"",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return m.Success ? m.Groups[1].Value : null;
    }

    /// <summary>
    /// 매니페스트 파일 텍스트. 없으면 null. Steam은 게임을 켤 때(마지막 실행 시각·상태 등) 이 파일을 고쳐 쓰므로, 다른 프로세스가
    /// 쓰기로 열어 둬도 읽고(<see cref="FileShare.ReadWrite"/> | <see cref="FileShare.Delete"/>) 공유 위반이면 잠깐 뒤 다시 읽는다
    /// (v2.8.4). 전에는 <see cref="File.ReadAllText(string)"/>(쓰기 공유 안 함)이 실패하면 빌드 확인 전체가 끝나 검증된 빌드도
    /// "검증되지 않은 빌드 ?"로 찍혔다. 끝내 못 읽으면 마지막 <see cref="IOException"/>을 그대로 던진다(호출자가 바이너리로 판별).
    /// </summary>
    public static string? ReadText(string? path, int attempts = 3, int retryDelayMs = 50)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (attempts < 1) attempts = 1;
        if (retryDelayMs < 0) retryDelayMs = 0;
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                using var fs = new FileStream(path!, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                return reader.ReadToEnd();
            }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
            {
                return null;
            }
            catch (IOException) when (attempt < attempts)
            {
                Thread.Sleep(retryDelayMs);
            }
        }
    }

    /// <summary>설치된 빌드 ID(숫자만). 없거나 숫자가 아니면 null.</summary>
    public static string? BuildId(string? acfText) => Digits(Field(acfText, "buildid"));

    /// <summary>
    /// Steam이 내려받을(또는 내려받은 뒤 적용을 기다리는) 새 빌드 ID. 업데이트 대기가 아니면 null.
    /// <c>TargetBuildID</c>가 0이 아니고 <c>buildid</c>와 다르면 그 값, 아니면 <c>StateFlags</c>에 업데이트 필요 비트가 있을 때 "?".
    /// </summary>
    public static string? PendingBuild(string? acfText)
    {
        string? installed = BuildId(acfText);
        string? target = Digits(Field(acfText, "TargetBuildID"));
        if (target != null && target.TrimStart('0').Length > 0 && !string.Equals(target, installed, StringComparison.Ordinal))
            return target;
        return int.TryParse(Field(acfText, "StateFlags"), System.Globalization.NumberStyles.Integer,
                   System.Globalization.CultureInfo.InvariantCulture, out int flags)
               && (flags & StateUpdateRequired) != 0 ? "?" : null;
    }

    /// <summary>
    /// <c>{steamapps}\common\{게임}</c> → <c>{steamapps}</c>. 끝에 경로 구분자가 붙은 게임 폴더도 같은 결과
    /// (<see cref="Directory.GetParent(string)"/>는 "C:\a\b\"의 부모를 "C:\a\b"로 돌려줘 한 단계 어긋난다).
    /// </summary>
    public static string? SteamAppsDir(string? gameRoot)
    {
        if (string.IsNullOrWhiteSpace(gameRoot)) return null;
        string trimmed = Path.TrimEndingDirectorySeparator(gameRoot!.Trim());
        return Directory.GetParent(trimmed)?.Parent?.FullName;
    }

    private static string? Digits(string? s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        foreach (char c in s!) if (c < '0' || c > '9') return null;
        return s;
    }
}
