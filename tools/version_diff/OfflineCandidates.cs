using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// 게임 업데이트로 <b>새로 생긴</b> 서버·Steam 의존 형식·메서드를 찾는다(v2.8.2, 오프라인 보존 점검).
/// <para>
/// <c>check_update.ps1</c> [2]는 모드가 이미 훅하는 형식의 차이만 보여 준다. 업데이트가 BACKND 호출을 새 서비스 형식이나
/// 새 메서드로 옮기면(예: <c>BackEndEventService</c>, <c>RequestSomethingNew</c>) 그 호출은 <c>OfflineBypass</c>가 덮지 않아
/// 서버가 꺼진 뒤 부팅·결과 화면이 콜백을 기다리며 멈출 수 있는데, 지금까지는 사람이 전체 diff를 읽어야 알 수 있었다.
/// </para>
/// <para>
/// dumpdiff 출력(<c>T asm|형식 : 기반</c>, <c>M asm|형식::메서드 ... =&gt; 0xRVA</c>)을 비교해, RVA만 바뀐 줄은 빼고 새 빌드에만
/// 있는 형식·메서드 중 이름이 서버·Steam 계층에 속하는 것만 고른다. 컴파일러가 만든 람다·클로저(<c>&lt;</c>)는 빌드마다 번호가
/// 바뀌어 잡음이 되므로 뺀다(그 안의 새 호출은 감싸는 메서드 쪽에서 보임).
/// </para>
/// </summary>
static class OfflineCandidates
{
    // OfflineBypass가 덮는 계층: 리뉴얼 BACKND(SixtarGate.Web), 레거시 HTTP(RhythmGame.SixtarServer·ManagerWebRequest),
    // 랭킹·세션, Steamworks(SteamRemoteStorage·SteamApps 등), FSForSteam·ContentsCheckerForSteam.
    static readonly Regex ServerTypeName = new(
        @"(?:^|\|)(?:SixtarGate\.Web\.|RhythmGame\.SixtarServer\.|Steamworks\.)|BackEnd|WebRequest|Ranking|UnitySession|ForSteam\b|Maintenance",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    static readonly Regex RvaSuffix = new(@" => (?:0x[0-9A-Fa-f]+)?$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>줄의 비교 키: 메서드는 RVA를 뗀 시그니처, 형식은 줄 그대로. 필드·기타 줄은 null.</summary>
    internal static string? Key(string line)
    {
        if (line.StartsWith("M ", StringComparison.Ordinal)) return RvaSuffix.Replace(line, "");
        if (line.StartsWith("T ", StringComparison.Ordinal)) return line;
        return null;
    }

    /// <summary>줄이 가리키는 형식 이름("asm|네임스페이스.형식/중첩").</summary>
    internal static string TypeOf(string key)
    {
        string body = key.Substring(2);
        int sep = body.IndexOf("::", StringComparison.Ordinal);
        if (sep < 0) sep = body.IndexOf(" : ", StringComparison.Ordinal);
        return sep < 0 ? body : body.Substring(0, sep);
    }

    /// <summary>선언 형식·메서드 이름 부분에만 컴파일러 생성 기호(&lt;)가 있는지. 반환형·인자의 제네릭(&lt;T&gt;)은 제외한다.</summary>
    internal static bool IsCompilerGenerated(string key)
    {
        if (key.StartsWith("T ", StringComparison.Ordinal))
            return TypeOf(key).Contains('<');
        if (key.StartsWith("M ", StringComparison.Ordinal))
        {
            int sp = key.IndexOf(' ', 2);
            var member = sp < 0 ? key.AsSpan(2) : key.AsSpan(2, sp - 2);
            return member.IndexOf('<') >= 0;
        }
        return false;
    }

    internal static List<string> Find(IEnumerable<string> oldLines, IEnumerable<string> newLines)
    {
        var old = new HashSet<string>(StringComparer.Ordinal);
        foreach (string l in oldLines)
            if (Key(l) is { } k) old.Add(k);
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string l in newLines)
        {
            if (Key(l) is not { } k || old.Contains(k)) continue;
            if (IsCompilerGenerated(k)) continue; // 컴파일러 생성 람다·클로저·상태머신
            if (!ServerTypeName.IsMatch(TypeOf(k))) continue;
            found.Add(k);
        }
        return found.ToList();
    }

    /// <summary>종료 코드: 0 = 후보 없음, 1 = 후보 있음(점검 필요), 2 = 입력 오류.</summary>
    internal static int Run(string oldPath, string newPath)
    {
        foreach (string p in new[] { oldPath, newPath })
            if (!File.Exists(p)) { Console.Error.WriteLine($"파일 없음: {p}"); return 2; }
        var found = Find(File.ReadLines(oldPath, Encoding.UTF8), File.ReadLines(newPath, Encoding.UTF8));
        Console.WriteLine($"새 빌드에만 있는 서버·Steam 의존 형식·메서드: {found.Count}개");
        foreach (string k in found.Take(80)) Console.WriteLine("    " + k);
        if (found.Count > 80) Console.WriteLine($"    … 외 {found.Count - 80}개");
        return found.Count == 0 ? 0 : 1;
    }

    internal static int SelfTest()
    {
        string[] oldLines =
        {
            "M A|SixtarGate.Web.BackEndUserDataService::GetUnlockData inst (1) Void (X) => 0x57F450",
            "T A|SixtarGate.Web.BackEndUserDataService : System.Object",
            "M A|SixtarGate.Play.JudgeProcessor::Judge inst (0) Void () => 0x100",
            "F A|SixtarGate.Web.BackEndUserDataService::_web : X @0x10",
        };
        string[] newLines =
        {
            "M A|SixtarGate.Web.BackEndUserDataService::GetUnlockData inst (1) Void (X) => 0x57F999", // RVA만 바뀜 → 아님
            "T A|SixtarGate.Web.BackEndUserDataService : System.Object",
            "M A|SixtarGate.Web.BackEndUserDataService::GetEventData inst (1) Void (X) => 0x1",     // 새 메서드 → 후보
            "M A|SixtarGate.Web.BackEndUserDataService::<GetEventData>b__1_0 inst (0) Void () => 0x2", // 람다 → 아님
            "T A|SixtarGate.Web.BackEndEventService : System.Object",                                 // 새 형식 → 후보
            "M A|Steamworks.SteamRemoteStorage::FileWriteAsync static (2) Task (String, Byte[]) => 0x3", // 후보
            "M A|SixtarGate.Play.JudgeProcessor::JudgeAll inst (0) Void () => 0x4",                   // 서버 아님
            "M A|SixtarGate.Web.BackEndUserDataService::GetUnlockData inst (2) Void (X, Y) => 0x5",   // 시그니처 바뀜 → 후보
            "F A|SixtarGate.Web.BackEndUserDataService::_cache : X @0x18",                            // 필드는 안 봄
            "M A|Il2CppSteamworks.SteamFriends::GetName static (0) String () => 0x6",                 // 인터롭 접두사는 Steamworks. 아님 → 아님
            "M A|SixtarGate.Web.BackEndUserDataService::RequestSync inst (1) Task<Boolean> (System.Action<Boolean>) => 0x7", // 제네릭 콜백·반환형 → 후보
            "M A|SixtarGate.Web.BackEndUserDataService/<>c::<RequestSync>b__2_0 inst (0) Void () => 0x8",                    // 클로저 람다 → 아님
        };
        var found = Find(oldLines, newLines);
        string[] expected =
        {
            "M A|Steamworks.SteamRemoteStorage::FileWriteAsync static (2) Task (String, Byte[])",
            "M A|SixtarGate.Web.BackEndUserDataService::GetEventData inst (1) Void (X)",
            "M A|SixtarGate.Web.BackEndUserDataService::GetUnlockData inst (2) Void (X, Y)",
            "M A|SixtarGate.Web.BackEndUserDataService::RequestSync inst (1) Task<Boolean> (System.Action<Boolean>)",
            "T A|SixtarGate.Web.BackEndEventService : System.Object",
        };
        bool ok = found.SequenceEqual(expected.OrderBy(s => s, StringComparer.Ordinal));
        Console.WriteLine(ok ? "[dumpdiff self-test] 통과: 새 서버·Steam 의존 멤버 5개(제네릭 콜백 포함)를 고르고 RVA 이동·람다·필드·서버 밖 멤버는 거름"
                             : "[dumpdiff self-test] 실패: " + string.Join(" | ", found));
        return ok ? 0 : 1;
    }
}
