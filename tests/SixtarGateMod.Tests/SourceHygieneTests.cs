using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using Xunit;

namespace SixtarGateMod.Tests;

/// <summary>소스 규칙을 테스트로 고정한다(2026-11-22: 빈 catch 12곳을 정리한 뒤 다시 늘지 않게).</summary>
public class SourceHygieneTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(Directory.Exists(Path.Combine(dir.FullName, "mod")) && Directory.Exists(Path.Combine(dir.FullName, "tests"))))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("저장소 루트를 찾지 못함");
    }

    private static IEnumerable<string> ModSources()
    {
        string sep = Path.DirectorySeparatorChar.ToString();
        return Directory.EnumerateFiles(Path.Combine(RepoRoot(), "mod"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(sep + "obj" + sep) && !f.Contains(sep + "bin" + sep));
    }

    // 빈 catch는 (1) 예외 필터로 좁히거나 (2) 본문에 이유 주석을 넣거나 (3) 같은 줄 끝에 이유 주석을 달아야 한다.
    private static readonly Regex EmptyCatch = new(@"catch\s*(\(\s*Exception(?:\s+\w+)?\s*\))?\s*\{\s*\}(?!\s*//)", RegexOptions.Compiled);

    // 화면 꾸밈·음원 훅은 예외를 게임 메서드로 내보내면 곡 선택 목록·일시정지·재생 위치가 끊긴다(v2.7.4 격리).
    // 새 훅을 추가할 때 격리를 빠뜨리지 않게: 이 파일들의 void Prefix/Postfix는 본문 맨 앞이 try여야 한다
    // (bool Prefix는 원본 실행 여부를 직접 정하므로 자체 try를 갖고, 자체 정리 함수로 바로 넘기는 한 줄 위임은 예외).
    private static readonly string[] GuardedHookFiles =
    {
        "Features/CustomJackets.cs", "Features/CustomBga.cs", "Managers/CustomAudioManager.cs",
        // v2.7.5: 판정·노트 그리기·아이템 목록 훅도 같은 규칙.
        "Features/PlayAssist.cs", "Features/NoteEffects.cs", "Features/Unlock.cs",
    };

    private static readonly Regex VoidHook = new(@"public static void (?:Postfix|Prefix)\([^)]*\)\s*(?<rest>=>[^;]*;|\{\s*(?<first>\w+))", RegexOptions.Compiled);

    // MelonLoader .NET은 세계화 고정 모드라 현재 문화권이 늘 고정 문화권("")이다(v2.7.7 언어 버그). OS 언어·지역은
    // Windows API(GetUserDefaultUILanguage·GetACP)로 읽고, 문화권은 그 API를 못 부를 때의 보조 값으로만 쓴다(v2.7.8).
    private static readonly string[] CurrentCultureAllowed = { "TextDecoder.cs", "OfflineBypass.cs" };

    [Fact]
    public void CurrentCultureIsOnlyAFallback()
    {
        var offenders = new List<string>();
        foreach (string path in ModSources())
        {
            if (CurrentCultureAllowed.Contains(Path.GetFileName(path))) continue;
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
                if (Regex.IsMatch(lines[i], @"\bCultureInfo\.Current(?:UI)?Culture\b") && !lines[i].TrimStart().StartsWith("//", StringComparison.Ordinal))
                    offenders.Add($"{Path.GetFileName(path)}:{i + 1}");
        }
        Assert.True(offenders.Count == 0, "게임 안에서는 늘 고정 문화권(\"\")인 CultureInfo.Current*Culture를 쓰는 곳: " + string.Join(", ", offenders));
    }

    [Fact]
    public void MediaHooksAreGuarded()
    {
        var offenders = new List<string>();
        foreach (string rel in GuardedHookFiles)
        {
            string path = Path.Combine(RepoRoot(), "mod", rel.Replace('/', Path.DirectorySeparatorChar));
            string text = File.ReadAllText(path);
            int hooks = 0;
            foreach (Match m in VoidHook.Matches(text))
            {
                hooks++;
                bool ok = m.Groups["first"].Success
                    ? m.Groups["first"].Value == "try"
                    : m.Groups["rest"].Value.Contains("StopLocal(", StringComparison.Ordinal);
                if (!ok)
                    offenders.Add($"{rel}:{text.Take(m.Index).Count(c => c == '\n') + 1}");
            }
            Assert.True(hooks > 0, $"{rel}에서 훅을 찾지 못함(정규식이 낡음)");
        }
        Assert.True(offenders.Count == 0, "예외 격리 없는 훅: " + string.Join(", ", offenders));
    }

    // bool Prefix는 원본 실행 여부를 직접 정하므로 자체 try를 갖는다(rationale 7항). v2.8.1 전에는 곡 시작·결과 화면 복귀·
    // 음원 재생·BGA 재생 Prefix가 try 밖에서 게임 객체를 읽어(클로저 필드, bgaPlayer.url, 다음 마라톤 곡 이름 등) 예외가
    // 게임 메서드로 샜다. try 앞에는 관리 코드 플래그만 보는 가드(`if (...) return true;`, 결과를 정해 원본을 건너뛰는
    // `if (...) { __result = 값; return false; }`)만 둘 수 있고, 그 조건에서 게임 객체(__instance 멤버, __instance를 넘기는 도우미,
    // 클로저 접근자 델리게이트)를 읽지 않는다.
    private static readonly string[] GuardedBoolPrefixFiles =
    {
        "Core.cs", "Features/CustomBga.cs", "Features/Unlock.cs", "Features/PlayAssist.cs", "Features/AttendancePopup.cs",
    };

    // try가 필요 없는 Prefix(관리 코드 플래그와 MelonLogger만 씀)와 그 이유. 예외 시 원본을 돌리면 안 되는 것도 여기에.
    private static readonly Dictionary<string, string> PureBoolPrefixes = new()
    {
        ["PlayRecordModule_RecordPlayData_Patch"] = "ShouldBlockRecord 플래그와 로그만 — 예외 시 원본(기록 저장)을 돌리면 안 됨",
    };

    private static readonly Regex BoolPrefix = new(@"public static class (?<cls>\w+)[^{]*\{(?:(?!public static class)[\s\S])*?public static bool Prefix\([^)]*\)\s*(?<body>=>|\{)", RegexOptions.Compiled);
    private static readonly Regex PureExpressionPrefix = new(@"^=>\s*(?:!?[\w.]+|\w+\(ref __result\))\s*;", RegexOptions.Compiled);
    private static readonly Regex GuardStatement = new(@"^if\s*\((?<cond>[^;{}]*)\)\s*(?:return true;|\{\s*__result\s*=\s*[\w.]+;\s*return false;\s*\})", RegexOptions.Compiled);
    private static readonly Regex GameAccessInGuard = new(@"__instance\s*[?!]?\.|\w\s*\(\s*__instance\b|\b_(?:get|set|invoke)\w*\s*[(?]|\.Invoke\(|\bnew\s", RegexOptions.Compiled);

    [Fact]
    public void BoolPrefixesAreGuarded()
    {
        var offenders = new List<string>();
        foreach (string rel in GuardedBoolPrefixFiles)
        {
            string text = StripCommentsAndStrings(File.ReadAllText(Path.Combine(RepoRoot(), "mod", rel.Replace('/', Path.DirectorySeparatorChar))));
            int prefixes = 0;
            foreach (Match m in BoolPrefix.Matches(text))
            {
                prefixes++;
                string cls = m.Groups["cls"].Value;
                int start = m.Groups["body"].Index;
                if (m.Groups["body"].Value == "=>")
                {
                    int eol = text.IndexOf('\n', start);
                    if (!PureExpressionPrefix.IsMatch(text[start..(eol < 0 ? text.Length : eol)].Trim()))
                        offenders.Add($"{rel} {cls}: 식 본문 Prefix는 플래그 읽기나 순수 도우미 위임만(그 밖에는 블록 + try)");
                    continue;
                }
                if (PureBoolPrefixes.ContainsKey(cls)) continue;
                string body = BlockBody(text, start);
                var tryAt = Regex.Match(body, @"\btry\b");
                if (!tryAt.Success || !Regex.IsMatch(body, @"\bcatch\b"))
                {
                    offenders.Add($"{rel} {cls}: try/catch 없음");
                    continue;
                }
                string before = body[..tryAt.Index].Trim();
                while (before.Length > 0)
                {
                    var g = GuardStatement.Match(before);
                    if (!g.Success)
                    {
                        offenders.Add($"{rel} {cls}: try 앞에 가드가 아닌 문장: {before.Split('\n')[0].Trim()}");
                        break;
                    }
                    if (GameAccessInGuard.IsMatch(g.Groups["cond"].Value))
                        offenders.Add($"{rel} {cls}: try 앞 가드에서 게임 객체를 읽음: {g.Groups["cond"].Value.Trim()}");
                    before = before[g.Length..].Trim();
                }
            }
            Assert.True(prefixes > 0, $"{rel}에서 bool Prefix를 찾지 못함(정규식이 낡음)");
        }
        Assert.True(offenders.Count == 0, "예외 격리 없는 bool Prefix:\n" + string.Join("\n", offenders));
    }

    /// <summary><paramref name="open"/>의 '{'에 짝이 맞는 '}'까지의 안쪽(주석·문자열을 지운 텍스트 기준).</summary>
    private static string BlockBody(string text, int open)
    {
        int close = BlockEnd(text, open);
        return text.Substring(open + 1, close - open - 1);
    }

    /// <summary><paramref name="open"/>의 '{'에 짝이 맞는 '}'의 위치.</summary>
    private static int BlockEnd(string text, int open)
    {
        int depth = 0;
        for (int i = open; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}' && --depth == 0) return i;
        }
        throw new InvalidOperationException("짝이 맞지 않는 중괄호");
    }

    // [HarmonyPatch(typeof(게임 형식), …)]의 형식 인자는 GetCustomAttributes 때 해석된다. 업데이트로 그 형식이 없어지면
    // TypeLoadException이라, 패치 찾기는 IsDefined로 하고 속성 읽기는 패치별 try 안에서만 한다(v2.8.3: 전에는 형식 하나가
    // 없어지면 부팅 패치 적용이 통째로 끝나 패치 0개, tools/sigcheck도 죽음).
    [Fact]
    public void HarmonyPatchAttributesAreReadOnlyInsideTry()
    {
        var files = ModSources().Append(Path.Combine(RepoRoot(), "tools", "sigcheck", "Program.cs"));
        var offenders = new List<string>();
        int reads = 0;
        foreach (string file in files)
        {
            string text = StripCommentsAndStrings(File.ReadAllText(file));
            var tries = Regex.Matches(text, @"\btry\s*\{")
                .Select(m => (Open: m.Index + m.Length - 1, Close: BlockEnd(text, m.Index + m.Length - 1)))
                .ToList();
            foreach (Match m in Regex.Matches(text, @"GetCustomAttributes\s*\(\s*typeof\s*\(\s*HarmonyPatch\s*\)"))
            {
                reads++;
                if (!tries.Any(t => t.Open < m.Index && m.Index < t.Close))
                    offenders.Add($"{Path.GetRelativePath(RepoRoot(), file)}:{text.Take(m.Index).Count(c => c == '\n') + 1}");
            }
        }
        Assert.True(reads > 0, "HarmonyPatch 속성 읽기를 하나도 찾지 못함(정규식이 낡음)");
        Assert.True(offenders.Count == 0, "try 밖에서 HarmonyPatch 속성 인자를 해석함(IsDefined를 쓸 것): " + string.Join(", ", offenders));
    }

    [AttributeUsage(AttributeTargets.Class)]
    public sealed class TypeArgAttribute : Attribute
    {
        public TypeArgAttribute(Type type) => Type = type;
        public Type Type { get; }
    }

    /// <summary>위 규칙의 전제: 없는 형식을 가리키는 속성은 IsDefined로는 보이고, 인자를 해석할 때만 던진다.</summary>
    [Fact]
    public void AttributeNamingRemovedType_ThrowsOnlyWhenDecoded()
    {
        var tb = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("PatchAttrProbe"), AssemblyBuilderAccess.Run)
            .DefineDynamicModule("PatchAttrProbe")
            .DefineType("Probe", TypeAttributes.Public | TypeAttributes.Class);
        // ECMA-335 II.23.3 사용자 지정 특성 blob: 머리 0x0001, Type 인자 = SerString(어셈블리 한정 이름), 이름 붙은 인자 0개.
        // 인터롭 어셈블리는 그대로인데 업데이트로 형식만 없어진 경우와 같게, 있는 어셈블리의 없는 형식을 가리킨다.
        byte[] name = System.Text.Encoding.UTF8.GetBytes("Il2CppGame.RemovedByUpdate, " + typeof(SourceHygieneTests).Assembly.FullName);
        Assert.True(name.Length < 0x80, "SerString 길이를 1바이트로 쓰는 전제");
        byte[] blob = new byte[] { 0x01, 0x00, (byte)name.Length }.Concat(name).Concat(new byte[] { 0x00, 0x00 }).ToArray();
        tb.SetCustomAttribute(typeof(TypeArgAttribute).GetConstructor(new[] { typeof(Type) })!, blob);
        Type probe = tb.CreateType()!;

        Assert.True(probe.IsDefined(typeof(TypeArgAttribute), false));
        Assert.Throws<TypeLoadException>(() => probe.GetCustomAttributes(typeof(TypeArgAttribute), false));
    }

    [Fact]
    public void NoUndocumentedEmptyCatchBlocks()
    {
        var offenders = new List<string>();
        foreach (var file in ModSources())
        {
            string text = File.ReadAllText(file);
            foreach (Match m in EmptyCatch.Matches(text))
            {
                int line = text.Take(m.Index).Count(c => c == '\n') + 1;
                offenders.Add($"{Path.GetRelativePath(RepoRoot(), file)}:{line}");
            }
        }
        Assert.True(offenders.Count == 0, "이유 없는 빈 catch: " + string.Join(", ", offenders));
    }

    // AGENTS.md 1절의 현재 게임 빌드(tools/release.ps1이 같은 정규식으로 읽어 릴리즈 노트에 씀)가 UpdateGuard의 검증 목록과
    // GameAssembly 기록에 있어야 한다(v2.8.4). 새 빌드를 실기 확인하고 문서나 코드 한쪽만 고치면 부팅 판정("검증되지 않은
    // 게임 빌드")과 릴리즈 노트의 "검증 빌드"가 서로 다른 말을 한다.
    [Fact]
    public void DocumentedGameBuildIsVerifiedInUpdateGuard()
    {
        string root = RepoRoot();
        const string BuildPattern = @"Steam Build ID:\*\*\s*`(?<b>\d+)`";
        Assert.Contains(BuildPattern, File.ReadAllText(Path.Combine(root, "tools", "release.ps1")));
        var m = Regex.Match(File.ReadAllText(Path.Combine(root, "AGENTS.md")), BuildPattern);
        Assert.True(m.Success, "AGENTS.md 1절에서 Steam Build ID를 찾지 못함(tools/release.ps1 정규식과 함께 고칠 것)");
        string build = m.Groups["b"].Value;

        string guard = File.ReadAllText(Path.Combine(root, "mod", "Managers", "UpdateGuard.cs"));
        var list = Regex.Match(guard, @"VerifiedBuilds\s*=\s*new\([^)]*\)\s*\{(?<body>[^}]*)\}");
        Assert.True(list.Success, "UpdateGuard.VerifiedBuilds 초기화를 찾지 못함(정규식이 낡음)");
        Assert.Contains($"\"{build}\"", list.Groups["body"].Value);
        Assert.Matches($@"\[""{build}""\]\s*=\s*\(\s*[\d_]+\s*,\s*""[0-9A-F]{{8}}""\s*\)", guard);
    }

    // v2.11.45: CI 동시성 그룹이 브랜치 단위면 연달아 머지할 때 main의 중간 커밋 검사가 취소돼 어느 릴리즈에서 깨졌는지 알 수 없다.
    [Fact]
    public void CiDoesNotCancelMainCommits()
    {
        string ci = File.ReadAllText(Path.Combine(RepoRoot(), ".github", "workflows", "ci.yml"));
        var group = Regex.Match(ci, @"(?m)^\s+group:\s*(?<v>.+)$");
        var cancel = Regex.Match(ci, @"(?m)^\s+cancel-in-progress:\s*(?<v>.+)$");
        Assert.True(group.Success && cancel.Success, "ci.yml의 concurrency 설정을 찾지 못함");
        Assert.Contains("github.sha", group.Groups["v"].Value);
        Assert.Contains("pull_request", cancel.Groups["v"].Value);
    }

    [Fact]
    public void VersionIsTheSameInCsprojAndMelonInfo()
    {
        string root = RepoRoot();
        string csproj = File.ReadAllText(Path.Combine(root, "mod", "SixtarGateMod.csproj"));
        string core = File.ReadAllText(Path.Combine(root, "mod", "Core.cs"));
        string changelog = File.ReadAllText(Path.Combine(root, "CHANGELOG.md"));
        string v1 = Regex.Match(csproj, "<Version>([^<]+)</Version>").Groups[1].Value;
        string v2 = Regex.Match(core, "MelonInfo\\(typeof\\(SixtarGateMod\\.Core\\), \"SixtarGateMod\", \"([^\"]+)\"").Groups[1].Value;
        Assert.Matches(@"^\d+\.\d+\.\d+$", v1);
        Assert.Equal(v1, v2);
        Assert.Matches($@"(?m)^## \[{Regex.Escape(v1)}\]", changelog);
    }

    // AGENTS.md에 기록된 IL2CPP/MelonLoader 금지 패턴이 코드에 다시 들어오지 않게 고정한다.
    private static readonly (string Name, Regex Pattern)[] ForbiddenPatterns =
    {
        ("AccessTools.TypeByName (ReflectionTypeLoadException 경고 유발)", new Regex(@"\bAccessTools\.TypeByName\s*\(", RegexOptions.Compiled)),
        ("UnityEngine.Mathf (il2cpp_runtime_invoke + boxing 유발, MathF/Math 사용)", new Regex(@"\bMathf\.", RegexOptions.Compiled)),
        ("new Color(...) (il2cpp_runtime_invoke 유발, Overlay.Rgba 사용)", new Regex(@"\bnew\s+(UnityEngine\.)?Color\s*\(", RegexOptions.Compiled)),
        ("new Vector2(...) (il2cpp_runtime_invoke 유발)", new Regex(@"\bnew\s+(UnityEngine\.)?Vector2\s*\(", RegexOptions.Compiled)),
        ("new Vector3(...) (il2cpp_runtime_invoke 유발)", new Regex(@"\bnew\s+(UnityEngine\.)?Vector3\s*\(", RegexOptions.Compiled)),
        ("Color.<상수> 정적 프로퍼티 (Overlay.Rgba 사용)", new Regex(@"\b(?:UnityEngine\.)?Color\.(?:white|black|clear|red|green|blue|gray|grey|yellow|cyan|magenta)\b", RegexOptions.Compiled)),
        ("new Rect(...) (il2cpp_runtime_invoke 유발, Box 또는 객체 이니셜라이저 사용)", new Regex(@"\bnew\s+(UnityEngine\.)?Rect\s*\(", RegexOptions.Compiled)),
        ("OnGUI (이 빌드에서 IMGUI unstripping 실패)", new Regex(@"\bvoid\s+OnGUI\s*\(", RegexOptions.Compiled)),
        ("Harmony.PatchAll (ApplyAllPatches 우회·이중 패치 방지)", new Regex(@"\.PatchAll\s*\(", RegexOptions.Compiled)),
        ("PlayLocalSound (~3분 고정 타임라인 제한)", new Regex(@"\bPlayLocalSound\s*\(", RegexOptions.Compiled)),
        ("AllTracks 직접 주입 (공식 카테고리 오염)", new Regex(@"\bAllTracks\.Add\s*\(", RegexOptions.Compiled)),
    };

    private static string StripCommentsAndStrings(string source)
    {
        var sb = new System.Text.StringBuilder(source.Length);
        int i = 0;
        StripSegment(source, ref i, sb, stopOnCloseBrace: false);
        return sb.ToString();
    }

    private static void StripSegment(string source, ref int i, System.Text.StringBuilder sb, bool stopOnCloseBrace)
    {
        int braceDepth = 0;
        while (i < source.Length)
        {
            char c = source[i];
            if (c == '/' && i + 1 < source.Length && source[i + 1] == '/')
            {
                while (i < source.Length && source[i] != '\n') i++;
                continue;
            }
            if (c == '/' && i + 1 < source.Length && source[i + 1] == '*')
            {
                i += 2;
                while (i + 1 < source.Length && !(source[i] == '*' && source[i + 1] == '/'))
                {
                    if (source[i] == '\n') sb.Append('\n');
                    i++;
                }
                i += 2;
                continue;
            }
            // 문자 리터럴 ('\"', '\\', 'a' 등)
            if (c == '\'')
            {
                i++;
                sb.Append(' ');
                while (i < source.Length)
                {
                    if (source[i] == '\\') { i += 2; continue; }
                    if (source[i] == '\'') { i++; break; }
                    if (source[i] == '\n') sb.Append('\n');
                    i++;
                }
                continue;
            }
            // Raw string literal (""" ... """)
            if (c == '"' && i + 2 < source.Length && source[i + 1] == '"' && source[i + 2] == '"')
            {
                int quotes = 0;
                while (i < source.Length && source[i] == '"') { quotes++; i++; }
                sb.Append(' ');
                int closeRun = 0;
                while (i < source.Length)
                {
                    if (source[i] == '\n') sb.Append('\n');
                    if (source[i] == '"')
                    {
                        closeRun++;
                        i++;
                        if (closeRun >= quotes) break;
                        continue;
                    }
                    closeRun = 0;
                    i++;
                }
                continue;
            }
            // Verbatim interpolated (@$"...", $@"...")
            if (i + 2 < source.Length &&
                ((c == '@' && source[i + 1] == '$' && source[i + 2] == '"') ||
                 (c == '$' && source[i + 1] == '@' && source[i + 2] == '"')))
            {
                i += 3;
                sb.Append(' ');
                StripInterpolated(source, ref i, sb, verbatim: true);
                continue;
            }
            // Verbatim (@"...")
            if (c == '@' && i + 1 < source.Length && source[i + 1] == '"')
            {
                i += 2;
                sb.Append(' ');
                while (i < source.Length)
                {
                    if (source[i] == '"')
                    {
                        if (i + 1 < source.Length && source[i + 1] == '"') { i += 2; continue; }
                        i++;
                        break;
                    }
                    if (source[i] == '\n') sb.Append('\n');
                    i++;
                }
                continue;
            }
            // Interpolated ($"...")
            if (c == '$' && i + 1 < source.Length && source[i + 1] == '"')
            {
                i += 2;
                sb.Append(' ');
                StripInterpolated(source, ref i, sb, verbatim: false);
                continue;
            }
            // Normal string ("...")
            if (c == '"')
            {
                i++;
                sb.Append(' ');
                while (i < source.Length)
                {
                    if (source[i] == '\\') { i += 2; continue; }
                    if (source[i] == '"') { i++; break; }
                    if (source[i] == '\n') sb.Append('\n');
                    i++;
                }
                continue;
            }
            if (c == '{')
            {
                braceDepth++;
                sb.Append(c);
                i++;
                continue;
            }
            if (c == '}')
            {
                if (stopOnCloseBrace && braceDepth == 0)
                {
                    i++;
                    return;
                }
                if (braceDepth > 0) braceDepth--;
                sb.Append(c);
                i++;
                continue;
            }
            sb.Append(c);
            i++;
        }
    }

    private static void StripInterpolated(string source, ref int i, System.Text.StringBuilder sb, bool verbatim)
    {
        while (i < source.Length)
        {
            char c = source[i];
            if (verbatim && c == '"')
            {
                if (i + 1 < source.Length && source[i + 1] == '"') { i += 2; continue; }
                i++;
                break;
            }
            if (!verbatim && c == '\\') { i += 2; continue; }
            if (!verbatim && c == '"') { i++; break; }
            if (c == '{')
            {
                if (i + 1 < source.Length && source[i + 1] == '{') { i += 2; continue; }
                i++;
                sb.Append('{');
                StripSegment(source, ref i, sb, stopOnCloseBrace: true);
                sb.Append('}');
                continue;
            }
            if (c == '}')
            {
                if (i + 1 < source.Length && source[i + 1] == '}') { i += 2; continue; }
                i++;
                continue;
            }
            if (c == '\n') sb.Append('\n');
            i++;
        }
    }

    [Fact]
    public void NoForbiddenIl2CppOrMelonPatterns()
    {
        var offenders = new List<string>();
        foreach (var file in ModSources())
        {
            string cleaned = StripCommentsAndStrings(File.ReadAllText(file));
            string[] lines = cleaned.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string code = lines[i];
                foreach (var (name, rx) in ForbiddenPatterns)
                {
                    if (rx.IsMatch(code))
                        offenders.Add($"{Path.GetRelativePath(RepoRoot(), file)}:{i + 1} ({name})");
                }
            }
        }
        Assert.True(offenders.Count == 0, "금지 패턴 발견:\n" + string.Join("\n", offenders));
    }

    // 2026-11-25: CUSTOM 탭은 커스텀 곡 플레이 경로의 패치가 모두 붙었을 때만 만든다(Core.CustomPlayReady).
    // 그 목록의 패치가 [CriticalPatch]가 아니면 빠져도 "필수 패치 빠짐" 오류 없이 탭만 조용히 사라지므로 함께 고정한다.
    [Fact]
    public void CustomPlayGatePatchesAreCritical()
    {
        var sources = ModSources().ToDictionary(f => f, f => StripCommentsAndStrings(File.ReadAllText(f)));
        var gates = new List<Match>();
        foreach (var src in sources.Values)
            foreach (Match m in Regex.Matches(src, @"MissingOf\(([^;]*)\);", RegexOptions.Singleline))
                gates.Add(m);
        Assert.NotEmpty(gates);

        var names = new List<string>();
        foreach (var g in gates)
            foreach (Match m in Regex.Matches(g.Groups[1].Value, @"typeof\((?:\w+\.)*(\w+)\)"))
                names.Add(m.Groups[1].Value);
        Assert.True(names.Count >= 4, "게이트 목록이 너무 짧음: " + string.Join(", ", names));

        var notCritical = new List<string>();
        var rawSources = ModSources().ToDictionary(f => f, File.ReadAllText);
        foreach (var name in names)
        {
            var decl = new Regex(@"\[CriticalPatch\([^\]]*\)\](?:\s*\[[^\]]*\])*\s*public static class " + Regex.Escape(name) + @"\b");
            if (!rawSources.Values.Any(text => decl.IsMatch(text))) notCritical.Add(name);
        }
        Assert.True(notCritical.Count == 0, "[CriticalPatch]가 없는 게이트 패치: " + string.Join(", ", notCritical));
    }

    [Fact]
    public void CoreDeclaresHarmonyDontPatchAll()
    {
        string core = StripCommentsAndStrings(File.ReadAllText(Path.Combine(RepoRoot(), "mod", "Core.cs")));
        Assert.Contains("[assembly: HarmonyDontPatchAll]", core);
    }

    [Fact]
    public void AllRelativeMarkdownLinksResolve()
    {
        string root = RepoRoot();
        string[] skipDirs = { ".git", "il2cpp_dump", "cpp2il_out", "src_dummy", "slices", "logs", "input", "dist", "bin", "obj", ".reatool" };
        var linkRx = new Regex(@"(?<!\\)\[[^\]]*\]\(([^)\r\n]+)\)", RegexOptions.Compiled);
        var inlineCodeRx = new Regex(@"`[^`\r\n]*`", RegexOptions.Compiled);
        var broken = new List<string>();

        foreach (string mdPath in Directory.EnumerateFiles(root, "*.md", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(root, mdPath).Replace('\\', '/');
            var segs = rel.Split('/');
            if (segs.Any(s => skipDirs.Contains(s, StringComparer.OrdinalIgnoreCase))) continue;

            string dir = Path.GetDirectoryName(mdPath)!;
            string? fence = null;
            int lineNo = 0;
            foreach (string rawLine in File.ReadLines(mdPath))
            {
                lineNo++;
                string trimmed = rawLine.TrimStart();
                if (fence == null)
                {
                    if (trimmed.StartsWith("```")) { fence = "```"; continue; }
                    if (trimmed.StartsWith("~~~")) { fence = "~~~"; continue; }
                }
                else
                {
                    if (trimmed.StartsWith(fence)) fence = null;
                    continue;
                }

                string line = inlineCodeRx.Replace(rawLine, "");
                foreach (Match m in linkRx.Matches(line))
                {
                    string target = m.Groups[1].Value.Trim();
                    if (target.Length == 0 || target.StartsWith('#')) continue;
                    if (target.StartsWith('<') && target.EndsWith('>')) target = target[1..^1].Trim();
                    else
                    {
                        // "path \"optional title\"" 형태 분리
                        int sp = target.IndexOf(" \"", StringComparison.Ordinal);
                        if (sp > 0) target = target[..sp].Trim();
                    }
                    if (target.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                        || target.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                        || target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)
                        || target.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
                        continue;

                    int hash = target.IndexOf('#');
                    if (hash >= 0) target = target[..hash];
                    int q = target.IndexOf('?');
                    if (q >= 0) target = target[..q];
                    target = Uri.UnescapeDataString(target).Trim();
                    if (target.Length == 0) continue;

                    string resolved = Path.GetFullPath(Path.Combine(dir, target.Replace('/', Path.DirectorySeparatorChar)));
                    if (!File.Exists(resolved) && !Directory.Exists(resolved))
                        broken.Add($"{rel}:{lineNo} -> {m.Groups[1].Value}");
                }
            }
        }

        Assert.True(broken.Count == 0, "깨진 상대 마크다운 링크:\n" + string.Join("\n", broken));
    }

    [Fact]
    public void ProjectOverviewVersionMatchesCsproj()
    {
        string root = RepoRoot();
        string csproj = File.ReadAllText(Path.Combine(root, "mod", "SixtarGateMod.csproj"));
        var csprojMatch = Regex.Match(csproj, @"<Version>([^<]+)</Version>");
        Assert.True(csprojMatch.Success, "csproj에서 <Version>을 찾지 못함");
        string ver = csprojMatch.Groups[1].Value.Trim();

        string overview = File.ReadAllText(Path.Combine(root, "docs", "00-overview", "PROJECT_OVERVIEW.md"));
        var overviewMatch = Regex.Match(overview, @"\|\s*모드 버전\s*\|\s*([0-9]+\.[0-9]+\.[0-9]+)\b");
        Assert.True(overviewMatch.Success, "PROJECT_OVERVIEW.md에서 모드 버전을 찾지 못함");
        Assert.Equal(ver, overviewMatch.Groups[1].Value);
    }

    // 2026-12-06 (v2.6.1): 릴리즈마다 문서 머리의 버전 표기가 csproj와 어긋나지 않게 고정한다.
    [Fact]
    public void DocsVersionHeadersMatchCsproj()
    {
        string root = RepoRoot();
        string ver = Regex.Match(File.ReadAllText(Path.Combine(root, "mod", "SixtarGateMod.csproj")), @"<Version>([^<]+)</Version>").Groups[1].Value.Trim();
        Assert.Matches(@"^\d+\.\d+\.\d+$", ver);

        string readme = File.ReadAllText(Path.Combine(root, "docs", "README.md"));
        var readmeMatch = Regex.Match(readme, @"기준 시점:[^\r\n]*\(v(\d+\.\d+\.\d+)\)");
        Assert.True(readmeMatch.Success, "docs/README.md에서 '기준 시점: … (vX.Y.Z)'를 찾지 못함");
        Assert.Equal(ver, readmeMatch.Groups[1].Value);

        string status = File.ReadLines(Path.Combine(root, "docs", "CURRENT_STATUS.md")).First();
        var statusMatch = Regex.Match(status, @"^# 현재 상태 \(\d{4}-\d{2}-\d{2}, v(\d+\.\d+\.\d+)\)");
        Assert.True(statusMatch.Success, "docs/CURRENT_STATUS.md 첫 줄이 '# 현재 상태 (YYYY-MM-DD, vX.Y.Z)' 형식이 아님: " + status);
        Assert.Equal(ver, statusMatch.Groups[1].Value);
    }

    // 2026-12-06 (v2.6.1): CODE_STRUCTURE.md 파일별 줄 수·합계가 소스와 어긋나면 실패한다(갱신: tools/docs_sync.py).
    [Fact]
    public void CodeStructureLineCountsMatchSources()
    {
        string root = RepoRoot();
        string modDir = Path.Combine(root, "mod");
        string doc = File.ReadAllText(Path.Combine(root, "docs", "03-development", "CODE_STRUCTURE.md"));

        var actual = ModSources().ToDictionary(
            f => Path.GetRelativePath(modDir, f).Replace('\\', '/'),
            f => File.ReadAllText(f).Count(c => c == '\n'),
            StringComparer.Ordinal);

        var rows = Regex.Matches(doc, @"(?m)^\|\s*`([^`]+\.cs)`\s*\|\s*(\d+)\s*\|");
        var listed = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Match m in rows)
        {
            string path = m.Groups[1].Value;
            if (!path.Contains('/') && !path.Equals("Core.cs", StringComparison.Ordinal)) continue; // 테스트 표(파일명만) 제외
            listed[path] = int.Parse(m.Groups[2].Value);
        }

        var problems = new List<string>();
        foreach (var (path, lines) in actual)
        {
            if (!listed.TryGetValue(path, out int documented)) problems.Add($"표에 없음: {path} ({lines}줄)");
            else if (documented != lines) problems.Add($"{path}: 문서 {documented}줄 / 실제 {lines}줄");
        }
        foreach (var path in listed.Keys.Where(p => !actual.ContainsKey(p)))
            problems.Add($"소스에 없는 행: {path}");

        var header = Regex.Match(doc, @"`mod/` (\d+)개 파일, ([\d,]+)줄");
        Assert.True(header.Success, "CODE_STRUCTURE.md 머리에서 '`mod/` N개 파일, X줄'을 찾지 못함");
        int files = int.Parse(header.Groups[1].Value);
        int total = int.Parse(header.Groups[2].Value.Replace(",", ""));
        if (files != actual.Count) problems.Add($"파일 수: 문서 {files} / 실제 {actual.Count}");
        if (total != actual.Values.Sum()) problems.Add($"총 줄 수: 문서 {total:N0} / 실제 {actual.Values.Sum():N0}");

        Assert.True(problems.Count == 0, "CODE_STRUCTURE.md가 소스와 다름 (python -I tools/docs_sync.py 로 갱신):\n" + string.Join("\n", problems));
    }

    /// <summary>
    /// 테스트 건수 문서(CODE_STRUCTURE.md 테스트 표·머리·절 제목, AGENTS.md)가 실제와 같은지(v2.6.9).
    /// 파일별 건수 = [Fact] + [InlineData] 줄 수(MemberData를 쓰지 않으므로 xUnit이 세는 값과 같음).
    /// </summary>
    [Fact]
    public void TestCountsInDocsMatchSources()
    {
        string root = RepoRoot();
        string testDir = Path.Combine(root, "tests", "SixtarGateMod.Tests");
        var csFiles = Directory.GetFiles(testDir, "*.cs", SearchOption.TopDirectoryOnly);
        var caseLine = new Regex(@"(?m)^[ \t]*\[(?:Fact|InlineData)\b");
        var counts = csFiles.Where(f => f.EndsWith("Tests.cs", StringComparison.Ordinal))
            .ToDictionary(f => Path.GetFileName(f), f => caseLine.Matches(File.ReadAllText(f)).Count, StringComparer.Ordinal);
        Assert.DoesNotContain(csFiles, f => Regex.IsMatch(File.ReadAllText(f), @"\[(?:MemberData|ClassData)\b")); // 정적 집계 전제
        int total = counts.Values.Sum();

        string doc = File.ReadAllText(Path.Combine(root, "docs", "03-development", "CODE_STRUCTURE.md"));
        string agents = File.ReadAllText(Path.Combine(root, "AGENTS.md"));
        var problems = new List<string>();
        var listed = Regex.Matches(doc, @"(?m)^\|\s*`([A-Za-z0-9_]+Tests\.cs)`\s*\|\s*(\d+)\s*\|")
            .ToDictionary(m => m.Groups[1].Value, m => int.Parse(m.Groups[2].Value), StringComparer.Ordinal);
        foreach (var (name, n) in counts)
        {
            if (!listed.TryGetValue(name, out int documented)) problems.Add($"테스트 표에 없음: {name} ({n}건)");
            else if (documented != n) problems.Add($"{name}: 문서 {documented}건 / 실제 {n}건");
        }
        foreach (var name in listed.Keys.Where(k => !counts.ContainsKey(k))) problems.Add($"테스트 폴더에 없는 행: {name}");

        string head = $"({counts.Count}개 테스트 파일, {total}건; 테스트 스텁 `TestStubs.cs` 포함 `.cs` {csFiles.Length}개)";
        if (!doc.Contains(head, StringComparison.Ordinal)) problems.Add($"CODE_STRUCTURE 머리가 '{head}'가 아님");
        string section = $"## 순수 모듈 테스트 (`tests/SixtarGateMod.Tests/`, {total}건)";
        if (!doc.Contains(section, StringComparison.Ordinal)) problems.Add($"CODE_STRUCTURE 절 제목이 '{section}'가 아님");
        string agentsText = $"{counts.Count}개 테스트 파일 {total}건";
        if (!agents.Contains(agentsText, StringComparison.Ordinal)) problems.Add($"AGENTS.md에 '{agentsText}'가 없음");

        Assert.True(problems.Count == 0, "테스트 건수 문서가 실제와 다름 (python -I tools/docs_sync.py 로 갱신):\n" + string.Join("\n", problems));
    }

    [Fact]
    public void ModConfig_DefaultTemplate_MatchesVersionAndParsesCleanly()
    {
        string src = File.ReadAllText(Path.Combine(RepoRoot(), "mod", "Managers", "ModConfig.cs"));
        var verMatch = Regex.Match(src, @"internal\s+const\s+int\s+TEMPLATE_VERSION\s*=\s*(\d+)\s*;");
        Assert.True(verMatch.Success, "TEMPLATE_VERSION 상수를 찾지 못함");
        string templateVer = verMatch.Groups[1].Value;

        var tmplMatch = Regex.Match(src, "internal\\s+const\\s+string\\s+DefaultTemplate\\s*=\\s*@\"((?:[^\"]|\"\")*)\";", RegexOptions.Singleline);
        Assert.True(tmplMatch.Success, "DefaultTemplate 문자열을 찾지 못함");
        string template = tmplMatch.Groups[1].Value.Replace("\"\"", "\"");

        var parsed = SixtarGateMod.Managers.ModConfigParser.ParseLines(template.Split('\n'));
        Assert.True(parsed.TryGetValue("ConfigVersion", out var cfgVer));
        Assert.Equal(templateVer, cfgVer);
        Assert.Contains("AutoPlay", parsed.Keys);
        Assert.Contains("MaxScore", parsed.Keys);

        var migrated = SixtarGateMod.Managers.ModConfigParser.BuildMigratedLines(template, parsed, out int kept);
        Assert.True(kept >= 10);
        Assert.Contains($"ConfigVersion={templateVer}", migrated);
    }

    [Fact]
    public void StripCommentsAndStrings_HandlesCharLiteralsAndInterpolatedExpressions()
    {
        string sample = string.Join('\n',
            "char q = '\"';",
            "string s = $\"prefix {string.Join(\", \", items)} new Color(1,1,1)\";",
            "string bad = $\"expr {new Color(1, 1, 1)}\";",
            "string ok = \"new Vector2(0,0)\";");
        string stripped = StripCommentsAndStrings(sample);
        Assert.DoesNotContain("new Vector2", stripped);
        // s 의 리터럴 부분(" new Color(1,1,1)")은 제거되고 string.Join 호출만 남음
        Assert.Contains("string.Join(", stripped);
        // bad 의 보간 표현식({new Color(1, 1, 1)}) 안 코드는 보존됨
        Assert.Contains("new Color(1, 1, 1)", stripped);
        // 리터럴이었던 new Color가 하나만 남아야 함
        Assert.Single(Regex.Matches(stripped, @"new Color\(1,\s*1,\s*1\)"));
    }

    [Fact]
    public void CriticalPatchesHaveNonEmptyImpactAndHarmonyPatch()
    {
        var offenders = new List<string>();
        var rx = new Regex(@"\[CriticalPatch\((?<arg>[^)]*)\)\]\s*(?:\[[^\]]+\]\s*)*public static class\s+(?<cls>\w+)", RegexOptions.Compiled);
        foreach (string path in ModSources())
        {
            string text = File.ReadAllText(path);
            foreach (Match m in rx.Matches(text))
            {
                string arg = m.Groups["arg"].Value.Trim();
                string cls = m.Groups["cls"].Value;
                if (arg.Length < 3 || arg == "\"\"")
                    offenders.Add($"{Path.GetFileName(path)} {cls}: [CriticalPatch] 사유가 비어 있음");
                // 같은 클래스 바로 앞/뒤 어트리뷰트 묶음에 HarmonyPatch가 있어야 함
                int start = Math.Max(0, m.Index - 200);
                string around = text.Substring(start, m.Index + m.Length - start);
                if (!around.Contains("[HarmonyPatch", StringComparison.Ordinal))
                    offenders.Add($"{Path.GetFileName(path)} {cls}: [CriticalPatch]가 [HarmonyPatch] 클래스에 없음");
            }
        }
        Assert.True(offenders.Count == 0, "[CriticalPatch] 규칙 위반:\n" + string.Join("\n", offenders));
    }

    // SteamClient.IsValid는 Steamworks 인터롭 호출이라 Steam DLL 누락·초기화 실패·업데이트 변경 시 예외를 던질 수 있다(v2.9.6).
    // 모든 호출은 try 블록 안에서(또는 OfflineBypass.IsSteamValid처럼 격리된 도우미 안에서)만 수행해야 한다.
    [Fact]
    public void SteamClientIsValidIsReadOnlyInsideTry()
    {
        var offenders = new List<string>();
        int reads = 0;
        foreach (string file in ModSources())
        {
            string text = StripCommentsAndStrings(File.ReadAllText(file));
            var tries = Regex.Matches(text, @"\btry\s*\{")
                .Select(m => (Open: m.Index + m.Length - 1, Close: BlockEnd(text, m.Index + m.Length - 1)))
                .ToList();
            foreach (Match m in Regex.Matches(text, @"\bSteamClient\.IsValid\b"))
            {
                reads++;
                if (!tries.Any(t => t.Open < m.Index && m.Index < t.Close))
                    offenders.Add($"{Path.GetRelativePath(RepoRoot(), file)}:{text.Take(m.Index).Count(c => c == '\n') + 1}");
            }
        }
        Assert.True(reads > 0, "SteamClient.IsValid 읽기를 하나도 찾지 못함(정규식이 낡음)");
        Assert.True(offenders.Count == 0, "try 밖에서 SteamClient.IsValid를 직접 읽음(격리 도우미/try를 쓸 것): " + string.Join(", ", offenders));
    }
}
