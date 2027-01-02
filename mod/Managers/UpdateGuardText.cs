using System;
using System.Collections.Generic;

namespace SixtarGateMod.Managers;

/// <summary>
/// <see cref="UpdateGuard"/>의 순수 판정·문자열 처리 로직(게임·Unity 의존 없음 → 단위 테스트 대상).
/// </summary>
internal static class UpdateGuardText
{
    public static string FormatBinaryFingerprint(string buildId, string gaSize, string gaStamp, string metaHead)
        => $"{buildId}|{gaSize}|{gaStamp}|{metaHead}";

    public static string? FindMatchingBuild(
        IReadOnlyDictionary<string, (long Size, string Stamp)> table, long size, string stamp)
    {
        if (table == null || string.IsNullOrEmpty(stamp) || stamp == "?") return null;
        foreach (var kv in table)
        {
            if (kv.Value.Size == size && string.Equals(kv.Value.Stamp, stamp, StringComparison.OrdinalIgnoreCase))
                return kv.Key;
        }
        return null;
    }

    public static string BuildPatchVerdict(
        bool allApplied,
        int skippedIcf,
        int skippedPreflight,
        int failed,
        int criticalMissing,
        int fallbackResolved,
        int unverifiedLambdas,
        bool reliableFp,
        bool listVerified,
        bool fingerprintChanged,
        string? locallyVerified,
        string? fingerprintChangeNote)
    {
        if (criticalMissing > 0)
            return $"문제 있음: 필수 패치 {criticalMissing}개가 빠졌습니다. 게임 업데이트로 모드가 깨졌을 가능성이 큽니다 (모드 수정 필요)";
        if (!allApplied)
            return $"일부 패치 빠짐 (ICF {skippedIcf}, 사전 검사(JIT·시그니처·준비) {skippedPreflight}, 실패 {failed}): 해당 기능만 동작하지 않습니다";
        if (fallbackResolved > 0)
            return $"패치는 전부 붙었지만 {fallbackResolved}개는 업데이트로 바뀐 대상을 대체 해석으로 찾았습니다([Harmony/Resolve] 경고): " +
                   "커스텀 곡 1곡을 결과 화면까지 플레이해 확인하고 해당 [HarmonyPatch]를 새 시그니처로 고치세요";
        if (unverifiedLambdas > 0)
            return $"패치는 전부 붙었지만 람다 {unverifiedLambdas}개는 기계어로 확인하지 못했습니다([LambdaTranslator] 경고): " +
                   "해당 화면/기능을 실기로 확인하고 필요하면 tools/version_diff/dis.py로 본문을 점검하세요";
        if (!reliableFp)
            return "패치는 전부 붙었지만 게임 바이너리 지문을 충분히 읽지 못했습니다: global-metadata.dat·GameAssembly.dll 접근 권한을 확인하세요";
        if (listVerified && !fingerprintChanged)
            return "정상 (검증된 빌드, 패치 전부 적용" + (locallyVerified != null ? $", 이 PC 실기 확인: {locallyVerified})" : ")");
        if (locallyVerified != null)
            return $"정상 (이 PC에서 실기 플레이로 확인된 빌드: {locallyVerified}, 패치 전부 적용)";
        return "패치는 전부 붙었지만 이 빌드의 동작은 검증되지 않았습니다: 커스텀 곡 1곡을 결과 화면까지 플레이해 확인하세요" +
               (fingerprintChanged ? $" (달라진 것: {fingerprintChangeNote})" : "");
    }

    public static string FirstLine(string? s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        int i = s.IndexOf('\n');
        return (i < 0 ? s : s.Substring(0, i)).Trim();
    }
}
