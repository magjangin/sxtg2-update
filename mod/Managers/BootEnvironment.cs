using System;
using System.Globalization;

namespace SixtarGateMod.Managers;

/// <summary>
/// 부팅 로그의 실행 환경 한 줄(순수 계산 → 단위 테스트 대상, v2.11.54).
/// <para>
/// 2026-12-12 "업데이트된 것 같다"는 문의 때 로그만으로는 무엇이 바뀌었는지 바로 알 수 없었다. 실제로는 게임 빌드는 그대로이고
/// .NET 11 설치로 MelonLoader 호스트(<c>hostfxr</c>)만 바뀌었으며(런타임은 <c>rollForward: LatestMinor</c>로 .NET 6 그대로),
/// <c>Mods\</c>에는 이틀 전 빌드(v2.11.1)가 들어 있었다. 실제 런타임·로더 버전과 로드된 모드 DLL의 파일 시각을 남겨 셋을 바로 가른다.
/// </para>
/// </summary>
public static class BootEnvironment
{
    /// <summary>MelonLoader 0.7.x의 <c>MelonLoader.runtimeconfig.json</c>이 고정하는 .NET 주 버전.</summary>
    public const int ExpectedRuntimeMajor = 6;

    /// <summary>
    /// 예: <c>[Boot] 실행 환경: .NET 6.0.36, MelonLoader 0.7.3, 모드 파일 SixtarGateMod.dll (2026-12-14 10:00, 374,784바이트)</c>.
    /// 모르는 값은 "?". 파일 시각은 로컬 시각.
    /// </summary>
    public static string Describe(string? runtimeVersion, string? loaderVersion, string? modFileName, DateTime? modWriteTimeLocal, long modLength)
    {
        string file = string.IsNullOrWhiteSpace(modFileName) ? "?" : modFileName!;
        string detail = modWriteTimeLocal is DateTime t
            ? $" ({t.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}, {modLength.ToString("N0", CultureInfo.InvariantCulture)}바이트)"
            : "";
        return $"[Boot] 실행 환경: .NET {Or(runtimeVersion)}, MelonLoader {Or(loaderVersion)}, 모드 파일 {file}{detail}";
    }

    /// <summary>
    /// 런타임 주 버전이 MelonLoader가 고정하는 6이 아니면 경고 문구, 맞으면 null. 0 이하(모름)도 null.
    /// MelonLoader 설정이 바뀌거나 다른 로더 버전으로 바뀌면 인터롭·Harmony 동작이 달라질 수 있다.
    /// </summary>
    public static string? RuntimeWarning(int runtimeMajor)
        => runtimeMajor > 0 && runtimeMajor != ExpectedRuntimeMajor
            ? $"[Boot] .NET 런타임 주 버전이 {runtimeMajor.ToString(CultureInfo.InvariantCulture)}입니다(검증은 .NET {ExpectedRuntimeMajor}에서만). MelonLoader 업데이트나 MelonLoader\\net6\\MelonLoader.runtimeconfig.json 변경을 확인하세요."
            : null;

    private static string Or(string? s) => string.IsNullOrWhiteSpace(s) ? "?" : s!.Trim();
}
