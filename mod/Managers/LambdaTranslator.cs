using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using Il2CppInterop.Common;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using MelonLoader;

namespace SixtarGateMod.Managers;

/// <summary>
/// Double-Wrapper Lambda Translator (이중래퍼 람다 번역가):
///
/// [1단계 래퍼 - Fast-Path Dictionary Cache (O(1) 직행)]
/// - GameAssembly.dll의 크기·수정 시각 및 Steam Build ID를 버전 지문(Fingerprint)으로 삼아,
///   논리적 람다 키 -> 실제 컴파일러 생성 중첩 타입명/메서드명/소유자 필드명/RVA/고른 방법을
///   UserData/SixtarGateMod.LambdaMap.json 에 캐싱.
/// - 평소 부팅 시에는 GetNestedTypes() 전체 탐색이나 바이트 분석 없이 캐시된 이름으로 직행하고, 현재 네이티브 주소가
///   저장된 RVA와 같은지만 확인(다르면 재번역).
///
/// [2단계 래퍼 - Smart Structural &amp; Native Offset Translator (업데이트 시 자동 재번역)]
/// 1) 후보 수집: 바깥 형식의 클로저(<c>&lt;&gt;c__DisplayClass</c>, <c>&lt;&gt;c</c>)와 바깥 형식 자신(Roslyn은 this만 잡는
///    람다를 바깥 형식의 인스턴스 메서드 <c>&lt;M&gt;b__N_M</c>로 만듦)에서 부모 메서드 접두사 + 파라미터가 맞는 람다.
/// 2) 걸러내기: 패치가 읽는 캡처 필드(예: track, args)가 있는 클로저만, 콜백이면 소유자(<c>&lt;&gt;4__this</c>)에 닿는 것만,
///    파라미터 형식이 정확히 같은 것 우선. 순서는 리플렉션 순서가 아니라 람다 번호(소스 순서) 기준.
/// 3) 같은 시그니처 후보가 여럿이면(PlayLoadingManager의 jacketFull vs trackThumbnail 등) 소유자의 대상 필드
///    오프셋(il2cpp_field_get_offset)과 각 후보의 x64 본문을 <see cref="NativeLambdaScan"/>으로 대조
///    (레지스터를 따라가는 엄격 모드 → 못 맞히면 느슨 모드). 후보가 하나여도 검증해, 대상 필드를 안 읽으면 경고.
/// 4) 결과와 "어떻게 골랐는지"(how)를 저장. 순서 추정(order)으로 고른 항목은 캐시 직행 때도 경고를 다시 낸다.
/// </summary>
public static partial class LambdaTranslator
{
    private const string LOG_PREFIX = "[LambdaTranslator]";
    private const string CacheFileName = "SixtarGateMod.LambdaMap.json";

    private const BindingFlags AllFlags =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    /// <summary>번역 방법. 캐시에 저장되며 "order"/"ambiguous"는 확인되지 않은 선택이라 매 부팅 경고.</summary>
    private static class How
    {
        public const string Native = "native";          // 엄격 기계어 대조로 하나만 맞음
        public const string NativeLoose = "native-loose"; // 느슨 대조로 하나만 맞음
        public const string Ambiguous = "ambiguous";    // 기계어로 여러 개가 맞아 순서로 고름
        public const string Single = "single";          // 후보 하나(필드 지정 없음)
        public const string UnverifiedSingle = "unverified"; // 후보 하나지만 필터/기계어 검증을 통과 못 해 매 부팅 경고
        public const string Order = "order";            // 후보 여럿을 순서로 고름(기계어 확인 실패/필드 지정 없음)
        public const string Coroutine = "coroutine";

        public static bool Unverified(string how) => how == Order || how == Ambiguous || how == UnverifiedSingle;
    }

    public sealed class LambdaEntry
    {
        public string ClosureTypeName { get; set; } = "";
        public string MethodName { get; set; } = "";
        public string OwnerFieldName { get; set; } = "";
        public int TargetFieldOffset { get; set; } = -1;
        public string RvaHex { get; set; } = "";
        public string How { get; set; } = "";
        public int Candidates { get; set; }
    }

    private sealed class ClosureGroupIndex
    {
        public readonly List<Type> ClosureTypes = new();
        public readonly List<Type> StateMachineTypes = new();
    }

    private sealed class Candidate
    {
        public MethodInfo Method = null!;
        public bool OnOuter;   // 바깥 형식 자신의 인스턴스 메서드(this만 캡처한 람다)
        public bool Exact;     // 파라미터 형식이 정확히 같음
        public int Ordinal;    // 람다 번호(b__N 또는 b__M_N의 N)
    }

    private static readonly Dictionary<string, LambdaEntry> _entries = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, MethodInfo> _resolvedMethods = new(StringComparer.Ordinal);
    private static readonly Dictionary<Type, ClosureGroupIndex> _typeIndexCache = new();
    private static readonly HashSet<string> _requestedKeys = new(StringComparer.Ordinal);

    private static string _cacheFilePath = "";
    private static string _currentBuildFingerprint = "";
    private static string _cachedBuildFingerprint = "";
    private static IntPtr _gameAssemblyBase = IntPtr.Zero;

    private static bool _dirty;
    private static bool _retranslating;
    private static int _fastHits;
    private static int _translatedCount;
    private static int _unverifiedCount;
    private static readonly Stopwatch _stopwatch = new();

    /// <summary>"빌드ID|GameAssembly 크기|수정 시각" — 같은 바이너리인지 판단하는 지문(IcfScanner 캐시도 사용).</summary>
    public static string BuildFingerprint => _currentBuildFingerprint;

    /// <summary>GameAssembly.dll이 올라간 주소(RVA 계산용). 못 찾으면 IntPtr.Zero.</summary>
    public static IntPtr GameAssemblyBase => _gameAssemblyBase;

    /// <summary>기계어 대조/필터 검증을 통과하지 못해 주의가 필요한 람다/코루틴 번역 수.</summary>
    public static int UnverifiedCount => _unverifiedCount;

    internal static void LogWarning(string message)
    {
        if (Melon<Core>.Logger is { } logger)
            logger.Warning(message);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string moduleName);

    /// <summary>
    /// GameAssembly.dll의 올라간 주소 = 모듈 핸들(이미 로드돼 있으므로 GetModuleHandle 한 번). 전에는
    /// Process.GetCurrentProcess().Modules로 게임 프로세스의 모듈 수백 개를 모두 열거했다.
    /// </summary>
    private static IntPtr FindGameAssemblyBase()
    {
        try
        {
            IntPtr handle = GetModuleHandleW("GameAssembly.dll");
            if (handle != IntPtr.Zero) return handle;
        }
        catch (Exception ex) { Core.DebugLog($"[LambdaTranslator] GetModuleHandleW 실패: {ex.Message}"); }
        try
        {
            foreach (ProcessModule mod in Process.GetCurrentProcess().Modules)
                if (string.Equals(mod.ModuleName, "GameAssembly.dll", StringComparison.OrdinalIgnoreCase))
                    return mod.BaseAddress;
        }
        catch (Exception ex) { Core.DebugLog($"[LambdaTranslator] Process.Modules 열거 실패: {ex.Message}"); }
        return IntPtr.Zero;
    }

    public static void Initialize(string gameRoot)
    {
        // 번역에 쓴 시간만 잰다(전에는 Initialize부터 FlushSummary까지라 Harmony 패치 약 2초가 섞여 "3131ms"처럼 보였음).
        _stopwatch.Reset();
        _fastHits = 0;
        _translatedCount = 0;
        _unverifiedCount = 0;
        _dirty = false;
        _requestedKeys.Clear();

        try
        {
            string userDataDir = Path.Combine(gameRoot, "UserData");
            if (!Directory.Exists(userDataDir)) Directory.CreateDirectory(userDataDir);
            _cacheFilePath = Path.Combine(userDataDir, CacheFileName);
            _currentBuildFingerprint = ResolveCurrentBuildFingerprint(gameRoot);
            _gameAssemblyBase = FindGameAssemblyBase();
        }
        catch (Exception ex)
        {
            LogWarning($"{LOG_PREFIX} 초기화 경고 (실시간 번역 모드로 동작): {ex.Message}");
        }

        LoadCacheOrReset();
    }

    private static string ResolveCurrentBuildFingerprint(string gameRoot)
    {
        if (!string.IsNullOrEmpty(UpdateGuard.BinaryFingerprint) && UpdateGuard.HasReliableBinaryFingerprint)
            return UpdateGuard.BinaryFingerprint;

        var gaInfo = new FileInfo(Path.Combine(gameRoot, "GameAssembly.dll"));
        string buildId = UpdateGuard.CurrentBuildId ?? "unknown";
        return gaInfo.Exists
            ? $"{buildId}|{gaInfo.Length}|{gaInfo.LastWriteTimeUtc.Ticks}"
            : $"{buildId}|missing";
    }

    private static void LoadCacheOrReset()
    {
        // 캐시 파일이 깨졌거나 못 읽으면 빈 사전으로 시작(전에는 읽기 예외가 나면 지문 비교를 건너뛰어
        // 일부만 읽힌 사전을 지문 확인 없이 그대로 썼음).
        try { LoadCache(); }
        catch (Exception ex)
        {
            _entries.Clear();
            _cachedBuildFingerprint = "";
            LogWarning($"{LOG_PREFIX} 번역 사전({CacheFileName})을 읽지 못해 새로 만듭니다: {ex.Message}");
        }

        if (!string.Equals(_cachedBuildFingerprint, _currentBuildFingerprint, StringComparison.Ordinal))
        {
            _retranslating = true;
            if (!string.IsNullOrEmpty(_cachedBuildFingerprint))
                Melon<Core>.Logger.Msg($"{LOG_PREFIX} 게임 빌드 변경 감지 -> 람다/코루틴 번역 사전을 새 버전에 맞게 재번역합니다.");
            else
                Melon<Core>.Logger.Msg($"{LOG_PREFIX} 람다 번역 사전 초기화 중...");
            _entries.Clear();
            _resolvedMethods.Clear();
        }
        else
        {
            _retranslating = false;
        }
    }

    public static void FlushSummary()
    {
        try
        {
            // 이번 실행에서 아무 패치도 묻지 않은 항목(모드에서 지운 패치, 키 형식이 바뀐 옛 항목)은 사전에서 뺀다.
            if (_requestedKeys.Count > 0)
            {
                var stale = new List<string>();
                foreach (var k in _entries.Keys)
                    if (!_requestedKeys.Contains(k)) stale.Add(k);
                foreach (var k in stale) _entries.Remove(k);
                if (stale.Count > 0)
                {
                    _dirty = true;
                    Core.DebugLog($"{LOG_PREFIX} 쓰지 않는 사전 항목 {stale.Count}개 정리");
                }
            }

            if (_dirty) SaveCache();

            string unverified = _unverifiedCount > 0 ? $", 기계어로 확인 못 한 선택 {_unverifiedCount}개(위 경고 참조)" : "";
            if (_translatedCount > 0)
            {
                Melon<Core>.Logger.Msg(
                    $"{LOG_PREFIX} 번역 완료: 새로 번역 {_translatedCount}개, 캐시 직행 {_fastHits}개 " +
                    $"({_stopwatch.Elapsed.TotalMilliseconds:F1}ms, 사전 저장됨{unverified})");
            }
            else if (_fastHits > 0)
            {
                Melon<Core>.Logger.Msg(
                    $"{LOG_PREFIX} 1단계 캐시 직행 완료: 람다/코루틴 {_fastHits}개 즉시 연결 ({_stopwatch.Elapsed.TotalMilliseconds:F1}ms{unverified})");
            }
        }
        catch (Exception ex)
        {
            LogWarning($"{LOG_PREFIX} 사전 저장 실패: {ex.Message}");
        }
    }

    /// <summary>
    /// [이중래퍼] 클로저 람다 메서드를 찾습니다.
    /// 1단계: 번역 사전 캐시에서 O(1) 직행.
    /// 2단계: 캐시 미스 또는 게임 업데이트 시 구조 인덱싱 + 네이티브 필드 오프셋 지문 대조로 정확히 번역.
    /// </summary>
    /// <param name="requiredClosureMembers">패치가 읽는 캡처 필드 이름(예: "track", "args"). 이 필드가 있는 클로저의 람다만 후보.</param>
    /// <param name="ownerType">콜백이 소유자 객체를 꺼내 써야 하면 그 형식. 소유자에 닿지 못하는 람다(정적 <c>&lt;&gt;c</c> 등)는 후보에서 뺌.
    /// <paramref name="accessedOwnerFieldName"/>은 이 형식(없으면 <paramref name="outerType"/>)의 필드.</param>
    public static MethodInfo? TranslateClosureMethod(
        string key,
        Type outerType,
        string methodPrefix,
        Type[] paramTypes,
        int fallbackMatchIndex = 0,
        string? accessedOwnerFieldName = null,
        string[]? requiredClosureMembers = null,
        Type? ownerType = null)
    {
        if (outerType == null) return null;
        _requestedKeys.Add(key);
        // 같은 프로세스 내 반복 호출(ICF 검사 -> Harmony 패치)은 메모리 캐시로 즉시 반환
        if (_resolvedMethods.TryGetValue(key, out var inMemory))
            return inMemory;

        _stopwatch.Start();
        try
        {
            return TranslateClosureMethodCore(
                key, outerType, methodPrefix, paramTypes, fallbackMatchIndex, accessedOwnerFieldName, requiredClosureMembers, ownerType);
        }
        finally { _stopwatch.Stop(); }
    }

    private static MethodInfo? TranslateClosureMethodCore(
        string key,
        Type outerType,
        string methodPrefix,
        Type[] paramTypes,
        int fallbackMatchIndex,
        string? accessedOwnerFieldName,
        string[]? requiredClosureMembers,
        Type? ownerType)
    {
        // 1단계 래퍼 (Fast-Path): 버전 지문이 일치하고 사전에 등록된 경우 O(1) 직행
        if (TryUseCachedEntry(key, outerType, paramTypes) is { } cachedMethod)
            return cachedMethod;

        // 2단계 래퍼 (Smart Translator)
        var candidates = CollectClosureCandidates(outerType, methodPrefix, paramTypes);
        if (candidates.Count == 0)
        {
            LogWarning($"{LOG_PREFIX} '{key}' 번역 실패: {outerType.Name}에서 '{methodPrefix}' 시그니처 후보를 찾지 못함");
            return null;
        }

        candidates = NarrowCandidates(key, outerType, candidates, requiredClosureMembers, ownerType, out bool degraded);

        MethodInfo chosen;
        string how;
        int targetFieldOffset = -1;
        int idx = fallbackMatchIndex >= 0 && fallbackMatchIndex < candidates.Count ? fallbackMatchIndex : 0;

        if (!string.IsNullOrEmpty(accessedOwnerFieldName))
        {
            Type effectiveOwner = ownerType ?? outerType;
            targetFieldOffset = GetIl2CppFieldOffset(effectiveOwner, accessedOwnerFieldName!);
            (chosen, how, bool nativeDegraded) = ChooseByNativeBody(key, effectiveOwner, candidates, idx, accessedOwnerFieldName!, targetFieldOffset);
            degraded |= nativeDegraded;
        }
        else
        {
            chosen = candidates[idx].Method;
            how = candidates.Count == 1 ? How.Single : How.Order;
            if (candidates.Count > 1)
            {
                _unverifiedCount++;
                LogWarning(
                    $"{LOG_PREFIX} '{key}' 같은 시그니처 후보 {candidates.Count}개({Names(candidates)}) 중 {idx}번째({chosen.Name})를 순서로 선택. " +
                    "구별할 필드(accessedOwnerFieldName)나 캡처 필드(requiredClosureMembers)를 지정하세요.");
            }
        }
        if (degraded && !How.Unverified(how))
        {
            how = How.UnverifiedSingle;
            _unverifiedCount++;
        }

        _resolvedMethods[key] = chosen;
        RecordTranslation(key, outerType, ownerType ?? outerType, chosen, targetFieldOffset, how, candidates.Count);
        return chosen;
    }

    /// <summary>버전 지문이 맞고 사전에 등록된 항목이면 바로 쓴다. 지금 바이너리와 다르면 알리고 null(재번역).</summary>
    private static MethodInfo? TryUseCachedEntry(string key, Type outerType, Type[] paramTypes)
    {
        if (_retranslating || !_entries.TryGetValue(key, out var cached)) return null;
        var method = TryBindCachedMethod(outerType, cached, paramTypes, out string? why);
        if (method == null)
        {
            LogWarning($"{LOG_PREFIX} '{key}' 캐시 항목({cached.ClosureTypeName}.{cached.MethodName})이 현재 바이너리와 달라 재번역합니다: {why}");
            return null;
        }
        _resolvedMethods[key] = method;
        _fastHits++;
        WarnIfUnverified(key, cached);
        return method;
    }

    /// <summary>캡처 필드·소유자·정확한 시그니처로 후보를 줄인다. 조건에 맞는 후보가 없어 원래 목록으로 되돌아갔으면 <paramref name="degraded"/>.</summary>
    private static List<Candidate> NarrowCandidates(
        string key, Type outerType, List<Candidate> candidates, string[]? requiredClosureMembers, Type? ownerType, out bool degraded)
    {
        degraded = false;
        if (requiredClosureMembers is { Length: > 0 })
        {
            candidates = Filter(candidates, c => HasMembers(c.Method.DeclaringType!, requiredClosureMembers), key,
                $"캡처 필드({string.Join(", ", requiredClosureMembers)})가 있는 클로저", out bool fellBack);
            degraded |= fellBack;
        }
        if (ownerType != null)
        {
            candidates = Filter(candidates, c => CanReachOwner(c, outerType, ownerType), key,
                $"소유자({ownerType.Name})에 닿는 람다", out bool fellBack);
            degraded |= fellBack;
        }
        return candidates.Exists(c => c.Exact) ? candidates.FindAll(c => c.Exact) : candidates;
    }
}
