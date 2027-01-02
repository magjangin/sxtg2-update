using System.Text.RegularExpressions;
using Xunit;

namespace SixtarGateMod.Tests;

public partial class SourceHygieneTests
{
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

    // v2.11.63: 로드 때 템플릿에 없는 키를 "알 수 없는 설정 키"로 경고한다. 모드가 읽는 키를 템플릿에 빠뜨리면 정상 키가
    // 오타 경고를 받고 마이그레이션 때 사용자의 값도 사라지므로, ModConfig.Apply가 읽는 키는 모두 DefaultTemplate에 있어야 한다.
    [Fact]
    public void EveryConfigKeyReadByModIsInTemplate()
    {
        string src = File.ReadAllText(Path.Combine(RepoRoot(), "mod", "Managers", "ModConfig.cs"));
        var tpl = Regex.Match(src, @"DefaultTemplate\s*=\s*@""(?<t>(?:[^""]|"""")*)""", RegexOptions.Singleline);
        Assert.True(tpl.Success, "ModConfig.DefaultTemplate을 찾지 못함(정규식이 낡음)");
        var templateKeys = new HashSet<string>(
            Regex.Matches(tpl.Groups["t"].Value, @"(?m)^(?<k>[A-Za-z]\w*)=").Select(m => m.Groups["k"].Value),
            StringComparer.OrdinalIgnoreCase);
        var readKeys = Regex.Matches(src, @"(?:\b(?:Bool|Int|Float|Double|ColorValue)\(m,\s*|\bm\.TryGetValue\()""(?<k>\w+)""")
            .Select(m => m.Groups["k"].Value).Distinct().ToList();
        Assert.True(readKeys.Count >= 20, $"Apply가 읽는 키를 {readKeys.Count}개만 찾음(정규식이 낡음)");
        var missing = readKeys.Where(k => !templateKeys.Contains(k)).ToList();
        Assert.True(missing.Count == 0, "DefaultTemplate에 없는 설정 키: " + string.Join(", ", missing));
    }

    // v2.11.64: 문서가 인용하는 로그 접두어가 코드와 어긋났다(DEBUGGING_GUIDE의 [OfflineGuard]는 실제로 [OfflineBypass],
    // v2.11.63 CONFIG_REFERENCE의 [ModConfig]는 실제로 [Config]). 사용자가 Latest.log에서 그 글자로 찾으면 아무것도 안 나온다.
    // 양방향: 사용자·시스템 문서에 백틱으로 인용한 [접두어]는 모드 코드에 있어야 하고, 코드의 접두어는 모두 DEBUGGING_GUIDE에 있어야 한다.
    [Fact]
    public void LogPrefixesInDocsAndCodeAgree()
    {
        string root = RepoRoot();
        var code = new System.Text.StringBuilder();
        foreach (string f in Directory.EnumerateFiles(Path.Combine(root, "mod"), "*.cs", SearchOption.AllDirectories))
        {
            string rel = f.Replace('\\', '/');
            if (rel.Contains("/obj/") || rel.Contains("/bin/")) continue;
            code.Append(File.ReadAllText(f));
        }
        string codeText = code.ToString();
        // 모드가 아닌 곳의 접두어: MelonLoader·Il2CppInterop 로그, 게임 Player.log, xUnit·Harmony 속성
        var external = new HashSet<string>(StringComparer.Ordinal) { "[SixtarGateMod]", "[Il2CppInterop]", "[WARNING]", "[ERROR]", "[BACKND]", "[Fact]", "[Theory]", "[InlineData]", "[" + "MemberData]", "[" + "ClassData]", "[HarmonyPatch]" }; // 둘은 tools/docs_sync.py가 테스트 속성으로 오인하지 않게 쪼갬

        var docs = Directory.EnumerateFiles(Path.Combine(root, "docs", "01-user-guide"), "*.md")
            .Concat(Directory.EnumerateFiles(Path.Combine(root, "docs", "02-systems"), "*.md"))
            .Concat(new[] { Path.Combine(root, "docs", "03-development", "DEBUGGING_GUIDE.md"), Path.Combine(root, "docs", "03-development", "BUILD_AND_DEPLOY.md") });
        var unknown = new List<string>();
        foreach (string doc in docs)
            foreach (Match m in Regex.Matches(File.ReadAllText(doc), @"`\[(?<p>[A-Za-z][\w/]*)\]"))
            {
                string prefix = "[" + m.Groups["p"].Value + "]";
                if (!external.Contains(prefix) && !codeText.Contains("\"" + prefix, StringComparison.Ordinal))
                    unknown.Add($"{Path.GetFileName(doc)}: {prefix}");
            }
        Assert.True(unknown.Count == 0, "문서가 인용했지만 모드 코드에 없는 로그 접두어: " + string.Join(", ", unknown.Distinct()));

        string guide = File.ReadAllText(Path.Combine(root, "docs", "03-development", "DEBUGGING_GUIDE.md"));
        var undocumented = Regex.Matches(codeText, @"""(?<p>\[[A-Za-z][A-Za-z/]*\])")
            .Select(m => m.Groups["p"].Value).Distinct()
            .Where(p => !guide.Contains("`" + p + "`", StringComparison.Ordinal))
            .OrderBy(p => p, StringComparer.Ordinal).ToList();
        Assert.True(undocumented.Count == 0, "DEBUGGING_GUIDE.md 접두사 표에 없는 로그 접두어: " + string.Join(", ", undocumented));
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

    // v2.11.62: 어느 문서에서도 링크되지 않은 문서는 다음 세션이 찾지 못한다(PROGRESS.md가 그랬음). 진입점(AGENTS.md·CLAUDE.md·
    // README.md·CHANGELOG.md)을 뺀 모든 .md는 다른 .md 하나 이상에서 상대 링크로 가리켜야 한다.
    [Fact]
    public void EveryMarkdownDocIsLinkedFromAnotherDoc()
    {
        string root = RepoRoot();
        string[] skipDirs = { ".git", "il2cpp_dump", "cpp2il_out", "src_dummy", "slices", "logs", "input", "dist", "bin", "obj", ".reatool", ".github", ".claude" };
        string[] entryPoints = { "AGENTS.md", "CLAUDE.md", "README.md", "CHANGELOG.md" };
        var linkRx = new Regex(@"\]\(([^)\s#]+)(?:#[^)]*)?\)", RegexOptions.Compiled, HygieneRegexTimeout);
        var docs = Directory.EnumerateFiles(root, "*.md", SearchOption.AllDirectories)
            .Where(p => !Path.GetRelativePath(root, p).Replace('\\', '/').Split('/').Any(s => skipDirs.Contains(s, StringComparer.OrdinalIgnoreCase)))
            .Select(Path.GetFullPath)
            .ToList();
        var linked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string doc in docs)
            foreach (Match m in linkRx.Matches(File.ReadAllText(doc)))
            {
                string target = Uri.UnescapeDataString(m.Groups[1].Value);
                if (target.Contains("://") || target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) continue;
                string full = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(doc)!, target));
                if (!string.Equals(full, doc, StringComparison.OrdinalIgnoreCase)) linked.Add(full);
            }
        var orphans = docs
            .Where(d => !entryPoints.Contains(Path.GetFileName(d), StringComparer.OrdinalIgnoreCase) && !linked.Contains(d))
            .Select(d => Path.GetRelativePath(root, d).Replace('\\', '/'))
            .OrderBy(d => d, StringComparer.Ordinal)
            .ToList();
        Assert.True(orphans.Count == 0, "어느 문서에서도 링크되지 않은 문서(docs/README.md 색인에 추가할 것): " + string.Join(", ", orphans));
    }

    [Fact]
    public void AllRelativeMarkdownLinksResolve()
    {
        string root = RepoRoot();
        string[] skipDirs = { ".git", "il2cpp_dump", "cpp2il_out", "src_dummy", "slices", "logs", "input", "dist", "bin", "obj", ".reatool" };
        var linkRx = new Regex(@"(?<!\\)\[[^\]]*\]\(([^)\r\n]+)\)", RegexOptions.Compiled, HygieneRegexTimeout);
        var inlineCodeRx = new Regex(@"`[^`\r\n]*`", RegexOptions.Compiled, HygieneRegexTimeout);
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

        string status = File.ReadLines(Path.Combine(root, "docs", "CURRENT_STATUS.md"))
            .FirstOrDefault(l => l.StartsWith("# ")) ?? "";
        var statusMatch = Regex.Match(status, @"^# 현재 상태 \(\d{4}-\d{2}-\d{2}, v(\d+\.\d+\.\d+)\)");
        Assert.True(statusMatch.Success, "docs/CURRENT_STATUS.md 제목 줄이 '# 현재 상태 (YYYY-MM-DD, vX.Y.Z)' 형식이 아님: " + status);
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
        var caseLine = new Regex(@"(?m)^[ \t]*\[(?:Fact|InlineData)\b", RegexOptions.None, HygieneRegexTimeout);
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
    public void CriticalPatchesHaveNonEmptyImpactAndHarmonyPatch()
    {
        var offenders = new List<string>();
        var rx = new Regex(@"\[CriticalPatch\((?<arg>[^)]*)\)\]\s*(?:\[[^\]]+\]\s*)*public static class\s+(?<cls>\w+)", RegexOptions.Compiled, HygieneRegexTimeout);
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
