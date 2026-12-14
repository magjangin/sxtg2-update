using System;
using System.Collections.Generic;
using System.Text;

namespace SixtarGateMod.Managers;

/// <summary>
/// 같은 게임 메서드를 다른 모드도 Harmony로 패치했는지 정리한다(순수 계산, Unity·Harmony 의존 없음 → 단위 테스트 대상, v2.11.53).
/// <para>
/// 2026-12-12 로그에서 같은 게임 폴더에 다른 모드(<c>SixtarGatePractice.dll</c>)를 번갈아 넣어 쓰는 것을 확인했다. 그 모드도
/// <c>SoundModuleForFMOD.Play</c>를 후킹하는데, 두 모드가 함께 들어가면 커스텀 음원 재생·곡 종료 시점이 서로 덮일 수 있지만
/// 로그에는 아무 표시가 없었다. 부팅 끝(<c>OnLateInitializeMelon</c>)에 이 모드가 패치한 메서드의 다른 소유자를 한 번 알린다.
/// </para>
/// </summary>
public static class PatchOwners
{
    public readonly record struct Shared(string Method, string[] OtherOwners);

    /// <summary>
    /// 메서드별 Harmony 소유자 ID 목록에서 <paramref name="selfId"/>가 아닌 소유자가 있는 메서드만, 메서드 이름 순으로.
    /// null·빈 소유자는 무시하고 같은 소유자는 한 번만 센다.
    /// </summary>
    public static List<Shared> Foreign(IEnumerable<(string? Method, IEnumerable<string?>? Owners)>? patched, string? selfId)
    {
        var result = new List<Shared>();
        if (patched == null) return result;
        foreach (var (method, owners) in patched)
        {
            if (string.IsNullOrEmpty(method) || owners == null) continue;
            var others = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var o in owners)
                if (!string.IsNullOrEmpty(o) && !string.Equals(o, selfId, StringComparison.Ordinal)) others.Add(o!);
            if (others.Count > 0) result.Add(new Shared(method!, new List<string>(others).ToArray()));
        }
        result.Sort((a, b) => string.CompareOrdinal(a.Method, b.Method));
        return result;
    }

    /// <summary>경고 한 줄. 겹친 게 없으면 null. 메서드는 <paramref name="maxMethods"/>개까지 적고 나머지는 개수만.</summary>
    public static string? Format(IReadOnlyList<Shared>? shared, int maxMethods = 8)
    {
        if (shared == null || shared.Count == 0) return null;
        if (maxMethods < 1) maxMethods = 1;
        var owners = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var s in shared) foreach (var o in s.OtherOwners) owners.Add(o);
        var sb = new StringBuilder();
        sb.Append("[Harmony/Owners] 다른 모드(").Append(string.Join(", ", owners)).Append(")도 이 모드가 패치한 게임 메서드 ")
          .Append(shared.Count).Append("개를 패치함 — 동작이 겹칠 수 있음: ");
        int n = Math.Min(shared.Count, maxMethods);
        for (int i = 0; i < n; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(shared[i].Method);
        }
        if (shared.Count > n) sb.Append(" 외 ").Append(shared.Count - n).Append("개");
        return sb.ToString();
    }
}
