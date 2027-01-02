using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SixtarGateMod.Managers;

/// <summary>
/// <see cref="IcfScanner"/> 결과 캐시(<c>UserData\SixtarGateMod.IcfCounts.txt</c>) 형식. IL2CPP 없이 단위 테스트한다(v2.7.2).
/// 첫 줄 <c>fingerprint=…</c>, 이후 <c>0xRVA=개수|이름, 이름</c>. 사람이 열어 봐도 읽히게 단순 텍스트.
/// 개수는 대상 자신을 포함한 공유 메서드 수(1 이상)이거나 -1(런타임 클래스 목록에서 못 찾은 주소).
/// </summary>
public static class IcfCacheFile
{
    public readonly record struct Entry(int Count, string Sharers);

    public static string Format(string fingerprint, IReadOnlyDictionary<long, Entry> byRva)
    {
        var sb = new StringBuilder(64 + (byRva?.Count ?? 0) * 48);
        sb.Append("fingerprint=").Append(OneLine(fingerprint)).Append('\n');
        if (byRva == null || byRva.Count == 0) return sb.ToString();
        var keys = new List<long>(byRva.Keys);
        keys.Sort();
        foreach (long rva in keys)
        {
            if (rva < 0) continue; // GameAssembly.dll 베이스 밖(ASLR 의존) 주소는 캐시하지 않음
            var e = byRva[rva];
            sb.Append("0x").Append(rva.ToString("X", CultureInfo.InvariantCulture))
              .Append('=').Append(e.Count.ToString(CultureInfo.InvariantCulture));
            string sharers = OneLine(e.Sharers);
            if (sharers.Length > 0) sb.Append('|').Append(sharers);
            sb.Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>
    /// 지문이 같으면 항목들을, 다르거나 비었으면 null. 형식이 깨진 줄·말이 안 되는 개수(0, -2 이하)·음수 RVA는 버린다
    /// (그 주소는 캐시에 없는 것으로 보고 <see cref="Covers"/>가 false → 다시 훑음). 전에는 개수 0도 그대로 믿어
    /// 손상된 캐시가 "공유 없음"으로 읽힐 수 있었다.
    /// </summary>
    public static Dictionary<long, Entry>? Parse(string? text, string? fingerprint)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(fingerprint)) return null;
        ReadOnlySpan<char> span = text.AsSpan();
        int nl = span.IndexOf('\n');
        ReadOnlySpan<char> first = (nl < 0 ? span : span.Slice(0, nl)).TrimEnd('\r').TrimStart('\uFEFF');
        if (!first.StartsWith("fingerprint=".AsSpan(), StringComparison.Ordinal)
            || !first.Slice("fingerprint=".Length).Equals(fingerprint.AsSpan(), StringComparison.Ordinal))
            return null;

        var map = new Dictionary<long, Entry>();
        if (nl < 0) return map;
        int pos = nl + 1;
        while (pos <= span.Length)
        {
            int nextNl = span.Slice(pos).IndexOf('\n');
            ReadOnlySpan<char> line = (nextNl < 0 ? span.Slice(pos) : span.Slice(pos, nextNl)).TrimEnd('\r');
            int eq = line.IndexOf('=');
            if (eq > 2 && line.StartsWith("0x".AsSpan(), StringComparison.Ordinal)
                && long.TryParse(line.Slice(2, eq - 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out long rva)
                && rva >= 0)
            {
                int bar = line.Slice(eq + 1).IndexOf('|');
                ReadOnlySpan<char> countText = bar < 0 ? line.Slice(eq + 1) : line.Slice(eq + 1, bar);
                if (int.TryParse(countText, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int count)
                    && count != 0 && count >= -1)
                {
                    map[rva] = new Entry(count, bar < 0 ? "" : line.Slice(eq + 1 + bar + 1).ToString());
                }
            }
            if (nextNl < 0) break;
            pos += nextNl + 1;
        }
        return map;
    }

    /// <summary>훅 대상 주소가 모두 캐시에 있으면 true(새 훅 대상이 생기면 다시 훑어야 함).</summary>
    public static bool Covers(IReadOnlyDictionary<long, Entry> map, IEnumerable<long> rvas)
    {
        if (map == null || rvas == null) return false;
        foreach (long r in rvas)
            if (!map.ContainsKey(r)) return false;
        return true;
    }

    private static string OneLine(string? s)
        => string.IsNullOrEmpty(s) ? "" : s.Replace('\r', ' ').Replace('\n', ' ');
}
