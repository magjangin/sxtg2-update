using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace SixtarGateMod.Managers;

/// <summary>
/// 컴파일러가 만든 람다·클로저·코루틴 상태머신 이름 규칙과 번역 사전(<c>SixtarGateMod.LambdaMap.json</c>) 문자열 처리.
/// 게임 업데이트 뒤 <see cref="LambdaTranslator"/>가 재번역할 때 기대는 규칙이라 IL2CPP 없이 단위 테스트로 고정한다(v2.7.1).
/// 이름은 Il2CppInterop 형태(<c>_GotoPlayScene_b__12_0</c>, <c>__c__DisplayClass5_0</c>, <c>_WaitUpdateCheck_d__6</c>)와
/// Roslyn 원래 형태(<c>&lt;GotoPlayScene&gt;b__12_0</c>, <c>&lt;&gt;c__DisplayClass5_0</c>, <c>&lt;WaitUpdateCheck&gt;d__6</c>)를 모두 받는다.
/// </summary>
public static class LambdaNames
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
    private static readonly Regex OrdinalRx = new(@"b__(?:\d+_)?(\d+)$", RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>람다 번호(<c>b__N</c> 또는 <c>b__M_N</c>의 N = 메서드 안 람다 순번 = 소스 순서). 없으면 <see cref="int.MaxValue"/>.</summary>
    public static int LambdaOrdinal(string? name)
    {
        if (string.IsNullOrEmpty(name)) return int.MaxValue;
        var om = OrdinalRx.Match(name);
        return om.Success && int.TryParse(om.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : int.MaxValue;
    }

    /// <summary>Il2CppInterop 이름(<c>_M_b__</c>)과 원래 이름(<c>&lt;M&gt;b__</c>) 둘 다 받는다.</summary>
    public static bool MatchesPrefix(string? name, string? methodPrefix)
    {
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(methodPrefix)) return false;
        if (name.StartsWith(methodPrefix, StringComparison.Ordinal)) return true;
        if (!methodPrefix.StartsWith("_", StringComparison.Ordinal)) return false;
        int b = methodPrefix.IndexOf("_b__", 1, StringComparison.Ordinal);
        if (b < 0) return false;
        // 메서드 이름 안의 다른 "_b__"까지 바꾸지 않도록 첫 "_b__" 하나만 ">b__"로(전에는 Replace로 전부 바꿈).
        int methodLen = b - 1;
        var tail = methodPrefix.AsSpan(b + 4);
        int altLen = 1 + methodLen + 4 + tail.Length;
        if (name.Length < altLen || name[0] != '<') return false;
        var nameSpan = name.AsSpan();
        return nameSpan.Slice(1, methodLen).Equals(methodPrefix.AsSpan(1, methodLen), StringComparison.Ordinal)
            && nameSpan.Slice(1 + methodLen, 4).Equals(">b__".AsSpan(), StringComparison.Ordinal)
            && nameSpan.Slice(1 + methodLen + 4, tail.Length).Equals(tail, StringComparison.Ordinal);
    }

    /// <summary>클로저 형식(<c>&lt;&gt;c</c>, <c>&lt;&gt;c__DisplayClass…</c>, Interop 이름은 <c>__c…</c>)인지.</summary>
    public static bool IsClosureTypeName(string? name)
        => !string.IsNullOrEmpty(name) &&
           (name.StartsWith("__c", StringComparison.Ordinal) || name.StartsWith("<>c", StringComparison.Ordinal));

    /// <summary>코루틴·비동기 상태머신 형식(<c>_M_d__N</c>, <c>&lt;M&gt;d__N</c>)인지.</summary>
    public static bool IsStateMachineTypeName(string? name)
        => !string.IsNullOrEmpty(name) && !IsClosureTypeName(name) &&
           (name.Contains("_d__", StringComparison.Ordinal) || name.Contains(">d__", StringComparison.Ordinal));

    /// <summary>
    /// 코루틴 접두사에서 메서드 이름만 뽑는다. <c>_M_d__</c>·<c>&lt;M&gt;d__</c>·<c>M_d__</c>·<c>M</c> 모두 <c>M</c>.
    /// 전에는 앞 <c>_</c> 없는 <c>M_d__</c>를 <c>M_d</c>로 잘라 상태머신을 하나도 못 찾았다.
    /// </summary>
    public static string CoroutineCore(string? coroutinePrefix)
    {
        if (string.IsNullOrEmpty(coroutinePrefix)) return "";
        string p = coroutinePrefix!;
        if (p.StartsWith("<", StringComparison.Ordinal))
        {
            int close = p.IndexOf(">d__", StringComparison.Ordinal);
            return close > 1 ? p.Substring(1, close - 1) : p.Trim('<', '>');
        }
        if (p.EndsWith("_d__", StringComparison.Ordinal)) p = p.Substring(0, p.Length - 4);
        if (p.StartsWith("_", StringComparison.Ordinal)) p = p.Substring(1);
        return p.TrimEnd('_');
    }

    private static readonly Dictionary<string, Regex> CoroutineRx = new(StringComparer.Ordinal);

    /// <summary>
    /// 이름이 정확히 "접두사 + 번호"인 상태머신의 번호(예: <c>_WaitUpdateCheck_d__6</c> → 6). 아니면 null.
    /// 정규식은 메서드 이름마다 한 번만 만든다.
    /// </summary>
    public static int? StateMachineOrdinal(string? typeName, string? coroutinePrefix)
    {
        if (string.IsNullOrEmpty(typeName) || string.IsNullOrEmpty(coroutinePrefix)) return null;
        string core = CoroutineCore(coroutinePrefix);
        if (core.Length == 0) return null;
        Regex rx;
        lock (CoroutineRx)
        {
            if (!CoroutineRx.TryGetValue(core, out rx!))
                CoroutineRx[core] = rx = new Regex(
                    "^(?:_" + Regex.Escape(core) + "_d__|<" + Regex.Escape(core) + ">d__)(\\d+)$",
                    RegexOptions.Compiled | RegexOptions.CultureInvariant, RegexTimeout);
        }
        var m = rx.Match(typeName);
        return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : null;
    }

    /// <summary>JSON 문자열 안에 넣을 수 있게 이스케이프(따옴표·역슬래시·제어 문자).</summary>
    public static string EscapeJson(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        StringBuilder? sb = null;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            string? rep = c switch
            {
                '"' => "\\\"",
                '\\' => "\\\\",
                '\n' => "\\n",
                '\r' => "\\r",
                '\t' => "\\t",
                _ when c < 0x20 => "\\u" + ((int)c).ToString("x4", CultureInfo.InvariantCulture),
                _ => null,
            };
            if (rep == null) { sb?.Append(c); continue; }
            sb ??= new StringBuilder(s.Length + 8).Append(s, 0, i);
            sb.Append(rep);
        }
        return sb?.ToString() ?? s;
    }

    /// <summary>
    /// JSON 문자열 이스케이프 해제. <c>\"</c>·<c>\\</c>뿐 아니라 <c>\/</c>·<c>\n</c>·<c>\uXXXX</c>도 푼다:
    /// 사전 파일을 다른 JSON 도구로 다시 저장하면 <c>&lt;</c>가 <c><</c>로 바뀌어(System.Text.Json 기본값)
    /// 전에는 항목 이름이 어긋나 매 부팅 재번역했다. 모르는 이스케이프는 그대로 둔다.
    /// </summary>
    public static string UnescapeJson(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        int bs = s.IndexOf('\\');
        if (bs < 0) return s;
        var sb = new StringBuilder(s.Length);
        sb.Append(s, 0, bs);
        for (int i = bs; i < s.Length; i++)
        {
            char c = s[i];
            if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
            char next = s[i + 1];
            switch (next)
            {
                case '"': case '\\': case '/': sb.Append(next); i++; continue;
                case 'n': sb.Append('\n'); i++; continue;
                case 'r': sb.Append('\r'); i++; continue;
                case 't': sb.Append('\t'); i++; continue;
                case 'b': sb.Append('\b'); i++; continue;
                case 'f': sb.Append('\f'); i++; continue;
                case 'u' when i + 5 < s.Length &&
                              int.TryParse(s.AsSpan(i + 2, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int code):
                    sb.Append((char)code); i += 5; continue;
                default: sb.Append(c); continue;
            }
        }
        return sb.ToString();
    }
}
