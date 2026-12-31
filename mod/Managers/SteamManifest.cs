using System;
using System.IO;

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
    /// StateFlags 비트: 업데이트가 이미 진행 중(EAppState UpdateRunning 256, UpdatePaused 512, UpdateStarted 1024,
    /// Downloading 1048576, Staging 2097152, Committing 4194304). v2.10.3 전에는 <see cref="StateUpdateRequired"/>만 봐서,
    /// 내려받다 멈춘(일시 중지) 업데이트처럼 "업데이트 필요" 비트 없이 진행 비트만 남은 매니페스트를 "최신"으로 보았다.
    /// </summary>
    public const int StateUpdateInProgressMask = 256 | 512 | 1024 | 1048576 | 2097152 | 4194304;

    /// <summary>StateFlags 비트: 파일 누락(FilesMissing 32)·손상(FilesCorrupt 128). Steam이 다음 실행 때 파일을 다시 받으며 최신 빌드로 바꿀 수 있다.</summary>
    public const int StateFilesNeedRepairMask = 32 | 128;

    /// <summary>
    /// 최상위 <c>"key"  "value"</c> 줄의 값(첫 번째, 키는 대소문자 무시·정확히 일치). 없으면 null.
    /// 키를 따옴표 단위 토큰으로 비교하므로 <c>buildid</c>로 <c>"TargetBuildID"</c>를 잘못 집지 않는다.
    /// <para>
    /// v2.11.39: 정규식 대신 Valve KeyValues 토큰을 직접 훑어 <b>중첩 깊이</b>를 센다. 최상위(<c>"AppState" { … }</c> 바로 안,
    /// 또는 감싸는 블록 없는 조각)의 키만 받고 <c>InstalledDepots</c>·<c>UserConfig</c>·<c>MountedConfig</c> 같은 하위 블록 안의
    /// 같은 이름 키는 건너뛴다. 전에는 문서 첫 일치를 썼으므로, Steam이 매니페스트 키 순서를 바꿔 하위 블록이 앞에 오면
    /// 다른 값(예: 하위 블록의 <c>buildid</c>)을 설치 빌드로 읽을 수 있었다. 값 안의 <c>\"</c>·<c>\\</c> 이스케이프도 푼다.
    /// </para>
    /// </summary>
    public static string? Field(string? acfText, string key)
    {
        if (string.IsNullOrEmpty(acfText) || string.IsNullOrEmpty(key)) return null;
        ReadOnlySpan<char> text = acfText.AsSpan();
        int depth = 0, pos = 0;
        bool haveKey = false, keyMatches = false;
        while (pos < text.Length)
        {
            char c = text[pos];
            if (c == '"')
            {
                if (!TryReadToken(text, ref pos, out int tokStart, out int tokEnd, out bool escaped)) return null; // 닫히지 않은 따옴표: 깨진 파일
                if (!haveKey)
                {
                    haveKey = true;
                    keyMatches = depth <= 1 && !escaped
                        && text.Slice(tokStart, tokEnd - tokStart).Equals(key.AsSpan(), StringComparison.OrdinalIgnoreCase);
                }
                else
                {
                    if (keyMatches)
                        return escaped ? Unescape(text.Slice(tokStart, tokEnd - tokStart)) : text.Slice(tokStart, tokEnd - tokStart).ToString();
                    haveKey = false;
                }
                continue;
            }
            if (c == '{') { depth++; haveKey = false; }
            else if (c == '}') { if (depth > 0) depth--; haveKey = false; }
            else if (c == '/' && pos + 1 < text.Length && text[pos + 1] == '/')
            {
                // KeyValues 줄 주석
                int nl = text.Slice(pos).IndexOfAny('\r', '\n');
                pos = nl < 0 ? text.Length : pos + nl;
                continue;
            }
            pos++;
        }
        return null;
    }

    /// <summary>
    /// <paramref name="pos"/>의 여는 따옴표부터 닫는 따옴표까지 읽는다(백슬래시는 다음 글자를 건너뜀). 끝나면 pos는 닫는 따옴표 다음.
    /// 닫는 따옴표가 없으면 false.
    /// </summary>
    private static bool TryReadToken(ReadOnlySpan<char> text, ref int pos, out int start, out int end, out bool escaped)
    {
        start = pos + 1;
        escaped = false;
        for (int i = start; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\\' && i + 1 < text.Length) { escaped = true; i++; continue; }
            if (c == '"') { end = i; pos = i + 1; return true; }
        }
        end = text.Length;
        pos = text.Length;
        return false;
    }

    private static string Unescape(ReadOnlySpan<char> raw)
    {
        var sb = new System.Text.StringBuilder(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            if (c == '\\' && i + 1 < raw.Length && (raw[i + 1] == '"' || raw[i + 1] == '\\')) c = raw[++i];
            sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>
    /// 매니페스트 파일 텍스트. 없으면 null. Steam은 게임을 켤 때(마지막 실행 시각·상태 등) 이 파일을 고쳐 쓰므로, 다른 프로세스가
    /// 쓰기로 열어 둬도 읽고(<see cref="FileShare.ReadWrite"/> | <see cref="FileShare.Delete"/>) 공유 위반이면 잠깐 뒤 다시 읽는다
    /// (v2.8.4). 전에는 <see cref="File.ReadAllText(string)"/>(쓰기 공유 안 함)이 실패하면 빌드 확인 전체가 끝나 검증된 빌드도
    /// "검증되지 않은 빌드 ?"로 찍혔다. 끝내 못 읽으면 마지막 <see cref="IOException"/>을 그대로 던진다(호출자가 바이너리로 판별).
    /// </summary>
    public static string? ReadText(string? path, int attempts = AtomicFile.DefaultReadAttempts, int retryDelayMs = AtomicFile.DefaultReadRetryDelayMs)
        => AtomicFile.ReadAllTextShared(path, attempts, retryDelayMs); // v2.10.4: 모드 캐시 파일 읽기와 같은 구현을 공유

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
        return TryStateFlags(acfText, out int flags)
               && (flags & (StateUpdateRequired | StateUpdateInProgressMask)) != 0 ? "?" : null;
    }

    /// <summary>
    /// Steam이 게임 파일을 누락·손상으로 표시했는지(StateFlags 32·128). 그러면 다음 실행 때 Steam이 검증·재다운로드하며 고정해 둔
    /// 빌드가 최신 빌드로 바뀔 수 있다(<c>AutoUpdateBehavior=0</c>도 막지 못함). v2.10.3.
    /// </summary>
    public static bool FilesNeedRepair(string? acfText)
        => TryStateFlags(acfText, out int flags) && (flags & StateFilesNeedRepairMask) != 0;

    /// <summary>StateFlags 값(10진수, 음수·비숫자 거부).</summary>
    public static bool TryStateFlags(string? acfText, out int flags)
        => int.TryParse(Field(acfText, "StateFlags"), System.Globalization.NumberStyles.None,
               System.Globalization.CultureInfo.InvariantCulture, out flags);

    /// <summary>
    /// <c>{steamapps}\common\{게임}</c> → <c>{steamapps}</c>. 끝에 경로 구분자가 붙은 게임 폴더도 같은 결과
    /// (<see cref="Directory.GetParent(string)"/>는 "C:\a\b\"의 부모를 "C:\a\b"로 돌려줘 한 단계 어긋난다).
    /// </summary>
    public static string? SteamAppsDir(string? gameRoot)
    {
        if (string.IsNullOrWhiteSpace(gameRoot)) return null;
        string trimmed = gameRoot!.Trim().TrimEnd('/', '\\');
        // "C:"처럼 드라이브 이름만 남으면 부모를 찾을 때 그 드라이브의 '현재 폴더'가 끼어들어 엉뚱한 경로가 나온다(v2.13.3)
        if (trimmed.Length == 0 || trimmed[^1] == Path.VolumeSeparatorChar || trimmed[^1] == ':') return null;
        return Directory.GetParent(trimmed)?.Parent?.FullName;
    }

    private static string? Digits(string? s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        foreach (char c in s!) if (c < '0' || c > '9') return null;
        return s;
    }
}
