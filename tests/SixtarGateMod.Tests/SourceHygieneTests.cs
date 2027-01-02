using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using Xunit;

namespace SixtarGateMod.Tests;

/// <summary>소스 규칙을 테스트로 고정한다(2026-11-22: 빈 catch 12곳을 정리한 뒤 다시 늘지 않게).</summary>
public partial class SourceHygieneTests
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

    private static readonly TimeSpan HygieneRegexTimeout = TimeSpan.FromSeconds(5);

    // 빈 catch는 (1) 예외 필터로 좁히거나 (2) 본문에 이유 주석을 넣거나 (3) 같은 줄 끝에 이유 주석을 달아야 한다.
    private static readonly Regex EmptyCatch = new(@"catch\s*(\(\s*Exception(?:\s+\w+)?\s*\))?\s*\{\s*\}(?!\s*//)", RegexOptions.Compiled, HygieneRegexTimeout);

    // 모든 void Prefix/Postfix는 본문 맨 앞이 try여야 한다(v2.12.16: mod/ 전체 자동 스캔 + 주석 제거 후 매칭).
    private static readonly Regex VoidHook = new(@"public static void (?:Postfix|Prefix)\([^)]*\)\s*(?<rest>=>[^;]*;|\{\s*(?<first>\w+))", RegexOptions.Compiled, HygieneRegexTimeout);

    // MelonLoader .NET은 세계화 고정 모드라 현재 문화권이 늘 고정 문화권("")이다(v2.7.7 언어 버그). OS 언어·지역은
    // Windows API(GetUserDefaultUILanguage·GetACP)로 읽고, 문화권은 그 API를 못 부를 때의 보조 값으로만 쓴다(v2.7.8).
    private static readonly string[] CurrentCultureAllowed = { "TextDecoder.cs", "OfflineBypass.Steam.cs" };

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
        int totalHooks = 0;
        string modRoot = Path.Combine(RepoRoot(), "mod");
        foreach (string path in ModSources())
        {
            string rel = Path.GetRelativePath(modRoot, path).Replace('\\', '/');
            // 주석·문자열을 먼저 벗겨 '{' 바로 뒤에 '//' 주석이 있어도 매칭을 건너뛰지 않게 한다(v2.12.16).
            string text = StripCommentsAndStrings(File.ReadAllText(path));
            foreach (Match m in VoidHook.Matches(text))
            {
                totalHooks++;
                bool ok = m.Groups["first"].Success
                    ? m.Groups["first"].Value == "try"
                    : m.Groups["rest"].Value.Contains("StopLocal(", StringComparison.Ordinal)
                      || m.Groups["rest"].Value.Contains("Capture(", StringComparison.Ordinal)
                      || m.Groups["rest"].Value.Contains("OnPauseCall(", StringComparison.Ordinal);
                if (!ok)
                    offenders.Add($"{rel}:{text.Take(m.Index).Count(c => c == '\n') + 1}");
            }
        }
        Assert.True(totalHooks >= 20, $"mod/ 전체에서 void 훅을 너무 적게 찾음({totalHooks}개, 정규식이 낡음)");
        Assert.True(offenders.Count == 0, "예외 격리 없는 void 훅: " + string.Join(", ", offenders));
    }

    // bool Prefix는 원본 실행 여부를 직접 정하므로 자체 try를 갖는다(rationale 7항). v2.8.1 전에는 곡 시작·결과 화면 복귀·
    // 음원 재생·BGA 재생 Prefix가 try 밖에서 게임 객체를 읽어(클로저 필드, bgaPlayer.url, 다음 마라톤 곡 이름 등) 예외가
    // 게임 메서드로 샜다. try 앞에는 관리 코드 플래그만 보는 가드(`if (...) return true;`, 결과를 정해 원본을 건너뛰는
    // `if (...) { __result = 값; return false; }`)만 둘 수 있고, 그 조건에서 게임 객체(__instance 멤버, __instance를 넘기는 도우미,
    // 클로저 접근자 델리게이트)를 읽지 않는다.
    private static readonly string[] GuardedBoolPrefixFiles =
    {
        "Core.cs", "Features/Core.PlayPatches.cs", "Features/CustomBga.cs", "Features/Unlock.cs", "Features/PlayAssist.cs", "Features/AttendancePopup.cs",
    };

    // try가 필요 없는 Prefix(관리 코드 플래그와 MelonLogger만 씀)와 그 이유. 예외 시 원본을 돌리면 안 되는 것도 여기에.
    private static readonly Dictionary<string, string> PureBoolPrefixes = new()
    {
        ["PlayRecordModule_RecordPlayData_Patch"] = "ShouldBlockRecord 플래그와 로그만 — 예외 시 원본(기록 저장)을 돌리면 안 됨",
    };

    private static readonly Regex BoolPrefix = new(@"public static class (?<cls>\w+)[^{]*\{(?:(?!public static class)[\s\S])*?public static bool Prefix\([^)]*\)\s*(?<body>=>|\{)", RegexOptions.Compiled, HygieneRegexTimeout);
    private static readonly Regex PureExpressionPrefix = new(@"^=>\s*(?:!?[\w.]+|\w+\(ref __result\))\s*;", RegexOptions.Compiled, HygieneRegexTimeout);
    private static readonly Regex GuardStatement = new(@"^if\s*\((?<cond>[^;{}]*)\)\s*(?:return true;|\{\s*__result\s*=\s*[\w.]+;\s*return false;\s*\})", RegexOptions.Compiled, HygieneRegexTimeout);
    private static readonly Regex GameAccessInGuard = new(@"__instance\s*[?!]?\.|\w\s*\(\s*__instance\b|\b_(?:get|set|invoke)\w*\s*[(?]|\.Invoke\(|\bnew\s", RegexOptions.Compiled, HygieneRegexTimeout);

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

    // AGENTS.md에 기록된 IL2CPP/MelonLoader 금지 패턴이 코드에 다시 들어오지 않게 고정한다.
    private static readonly (string Name, Regex Pattern)[] ForbiddenPatterns =
    {
        ("AccessTools.TypeByName (ReflectionTypeLoadException 경고 유발)", new Regex(@"\bAccessTools\.TypeByName\s*\(", RegexOptions.Compiled, HygieneRegexTimeout)),
        ("UnityEngine.Mathf (il2cpp_runtime_invoke + boxing 유발, MathF/Math 사용)", new Regex(@"\bMathf\.", RegexOptions.Compiled, HygieneRegexTimeout)),
        ("new Color(...) (il2cpp_runtime_invoke 유발, Overlay.Rgba 사용)", new Regex(@"\bnew\s+(UnityEngine\.)?Color\s*\(", RegexOptions.Compiled, HygieneRegexTimeout)),
        ("new Vector2(...) (il2cpp_runtime_invoke 유발)", new Regex(@"\bnew\s+(UnityEngine\.)?Vector2\s*\(", RegexOptions.Compiled, HygieneRegexTimeout)),
        ("new Vector3(...) (il2cpp_runtime_invoke 유발)", new Regex(@"\bnew\s+(UnityEngine\.)?Vector3\s*\(", RegexOptions.Compiled, HygieneRegexTimeout)),
        ("Color.<상수> 정적 프로퍼티 (Overlay.Rgba 사용)", new Regex(@"\b(?:UnityEngine\.)?Color\.(?:white|black|clear|red|green|blue|gray|grey|yellow|cyan|magenta)\b", RegexOptions.Compiled, HygieneRegexTimeout)),
        ("new Rect(...) (il2cpp_runtime_invoke 유발, Box 또는 객체 이니셜라이저 사용)", new Regex(@"\bnew\s+(UnityEngine\.)?Rect\s*\(", RegexOptions.Compiled, HygieneRegexTimeout)),
        ("OnGUI (이 빌드에서 IMGUI unstripping 실패)", new Regex(@"\bvoid\s+OnGUI\s*\(", RegexOptions.Compiled, HygieneRegexTimeout)),
        ("Harmony.PatchAll (ApplyAllPatches 우회·이중 패치 방지)", new Regex(@"\.PatchAll\s*\(", RegexOptions.Compiled, HygieneRegexTimeout)),
        ("PlayLocalSound (~3분 고정 타임라인 제한)", new Regex(@"\bPlayLocalSound\s*\(", RegexOptions.Compiled, HygieneRegexTimeout)),
        ("AllTracks 직접 주입 (공식 카테고리 오염)", new Regex(@"\bAllTracks\.Add\s*\(", RegexOptions.Compiled, HygieneRegexTimeout)),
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

    // v2.12.20: 이미지(자켓·노트 스킨)를 읽는 파일은 크기 상한이 있는 TextDecoder.ReadImageBytesShared만 쓴다.
    // 상한 없는 ReadAllBytesShared로 읽으면 확장자만 이미지인 큰 파일을 통째로 메모리에 올린다.
    [Fact]
    public void ImageReadersUseTheSizeCappedReader()
    {
        var offenders = new List<string>();
        foreach (string file in ModSources())
        {
            string text = StripCommentsAndStrings(File.ReadAllText(file));
            bool readsImages = text.Contains("PngDecoder.TryDecode", StringComparison.Ordinal)
                || text.Contains("ImageConversion.LoadImage", StringComparison.Ordinal);
            if (readsImages && text.Contains("ReadAllBytesShared(", StringComparison.Ordinal))
                offenders.Add(Path.GetRelativePath(RepoRoot(), file));
        }
        Assert.True(offenders.Count == 0, "이미지를 상한 없는 ReadAllBytesShared로 읽는 파일: " + string.Join(", ", offenders));
    }

    [Fact]
    public void CoreDeclaresHarmonyDontPatchAll()
    {
        string core = StripCommentsAndStrings(File.ReadAllText(Path.Combine(RepoRoot(), "mod", "Core.cs")));
        Assert.Contains("[assembly: HarmonyDontPatchAll]", core);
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
}
