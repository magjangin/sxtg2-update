using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using Il2CppInterop.Common;
using Il2CppInterop.Runtime.InteropTypes;
using MelonLoader;

namespace SixtarGateMod.Managers;

/// <summary>
/// Update-resilience layer for IL2CPP Harmony patching:
/// 1. Dynamic structural resolution of compiler-generated closures (__c__DisplayClass*) and coroutine state machines
///    (_*_d__*) by parent method prefix + parameter signature, eliminating compile-time references to numbered nested
///    types and lambda ordinals (_b__12, DisplayClass54_0, etc.) that shift whenever methods are added or removed.
/// 2. Typo-tolerant method/property resolution for game methods containing typos (GetNoteObejct, GetSelectableCategoty,
///    ReqeustSessionPlayingCount, UnlockReqeustAchievement, CurrectionVolume, GetNoteReferance).
/// 3. Runtime Identical Code Folding (ICF) native stub guard: inspects the first bytes of the IL2CPP native function
///    pointer before patching and refuses to detour 1-to-3 byte trivial stubs (ret / ret 0 / xor al,al;ret / mov al,1;ret)
///    that MSVC /OPT:ICF shares across thousands of unrelated methods, plus <see cref="IcfScanner"/>: counts every IL2CPP
///    method sharing each hook's native address at run time and skips a patch whose target got folded with other
///    functions by a game update (allowed sharing is declared per patch with [IcfShared]).
/// 4. Compiled Expression-tree property accessors bound once at patch time (zero reflection overhead per call).
/// </summary>
public static partial class PatchResilience
{
    private const BindingFlags AllFlags =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
    private const BindingFlags InstanceDeclared =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;

    private static readonly HashSet<string> BasePropertyNames = new(StringComparer.Ordinal)
    {
        nameof(Il2CppObjectBase.Pointer),
        nameof(Il2CppObjectBase.ObjectClass),
        nameof(Il2CppObjectBase.WasCollected),
    };

    private static readonly Dictionary<(Type TargetType, MemberInfo Member, Type ValueType), Delegate> GetterCache = new();
    private static readonly Dictionary<(Type TargetType, MemberInfo Member, Type ValueType), Delegate> SetterCache = new();
    private static readonly Dictionary<(Type TargetType, MethodInfo Method, Type ArgType), Delegate> ActionCache = new();

    /// <summary>
    /// [HarmonyPatch]가 없어 실행 중에 붙였다 떼는 패치 대상(NoteEffects 등). 시작할 때 ICF 검사에 함께 넣는다.
    /// </summary>
    public static readonly List<Func<MethodBase?>> DynamicPatchTargets = new();

    // 실제로 붙은 패치 클래스. 기능 묶음(예: 커스텀 곡 플레이 경로)이 반쪽만 붙었을 때 그 기능의 입구를 닫는 데 쓴다.
    private static readonly HashSet<Type> AppliedPatches = new();

    public static bool IsApplied(Type patchType) => patchType != null && AppliedPatches.Contains(patchType);

    /// <summary>
    /// 기능 하나에 필요한 패치 클래스 중 붙지 않은 것의 이름. 모두 붙었으면 빈 배열.
    /// 업데이트로 그중 하나만 빠져도 그 기능을 쓰면 게임이 멈출 수 있으므로(예: 커스텀 곡이 로딩 화면에서 멈춤) 입구를 닫는 데 쓴다.
    /// </summary>
    public static string[] MissingOf(params Type[] requiredPatches)
    {
        if (requiredPatches == null || requiredPatches.Length == 0) return Array.Empty<string>();
        var missing = new List<string>();
        foreach (var t in requiredPatches)
            if (t != null && !AppliedPatches.Contains(t)) missing.Add(t.Name);
        return missing.ToArray();
    }

    /// <summary>
    /// Applies all [HarmonyPatch] classes in the mod assembly one by one: preflight JIT check, runtime ICF guard
    /// (trivial stubs and shared native bodies), then Harmony.
    /// </summary>
    public static void ApplyAllPatches(HarmonyLib.Harmony harmony, MelonLogger.Instance logger, string gameRoot)
    {
        var criticalMissing = new List<string>();
        var total = Stopwatch.StartNew();
        var preflightTime = new Stopwatch();
        var patchTimes = new List<(string Name, double Ms)>();

        // 1) 패치 클래스별 대상과 네이티브 주소를 먼저 모두 구한다.
        var (plan, addresses, skippedPreflight) = CollectPatchPlan(logger, criticalMissing, preflightTime);
        CollectDynamicTargets(addresses, logger);

        // 2) 그 주소들을 다른 메서드가 같이 쓰는지 런타임에서 센다(같은 빌드면 캐시). 실패해도 빈 스텁 검사는 남으므로
        //    패치 적용은 계속한다(전에는 여기서 예외가 나면 패치가 하나도 붙지 않았다).
        try { IcfScanner.Prepare(addresses, gameRoot); }
        catch (Exception ex) { logger.Warning($"[Harmony/ICFGuard] 주소 공유 검사 준비 실패 — 빈 스텁 검사만 함: {ex.GetType().Name}: {ex.Message}"); }

        // 3) 대상별로 검사하고 패치
        var (applied, skippedIcf, failed) = ExecutePatchPlan(harmony, plan, logger, criticalMissing, patchTimes);

        total.Stop();
        LogPatchSummary(logger, applied, skippedIcf, skippedPreflight, failed, total.Elapsed.TotalSeconds, preflightTime.Elapsed.TotalMilliseconds, criticalMissing, patchTimes);

        LambdaTranslator.FlushSummary();
        UpdateGuard.ReportPatchSummary(applied, skippedIcf, skippedPreflight, failed, criticalMissing.Count, FallbackResolved, LambdaTranslator.UnverifiedCount);
        PatchPreflight.TrimStartupCaches();
    }

    private static void LogPatchSummary(
        MelonLogger.Instance logger,
        int applied,
        int skippedIcf,
        int skippedPreflight,
        int failed,
        double totalSeconds,
        double preflightMs,
        List<string> criticalMissing,
        List<(string Name, double Ms)> patchTimes)
    {
        string timing = $"{totalSeconds:F2}초, 사전 JIT 검사 메서드 {PatchPreflight.MethodsChecked}개 {preflightMs:F0}ms";
        if (failed == 0 && skippedIcf == 0 && skippedPreflight == 0)
            logger.Msg($"[Harmony] 패치 {applied}개 모두 적용 완료 ({timing})");
        else
            logger.Warning($"[Harmony] 패치 {applied}개 적용, ICF 보호로 {skippedIcf}개 건너뜀, 사전 검사(JIT·시그니처)로 {skippedPreflight}개 건너뜀, {failed}개 실패 ({timing})");
        foreach (var line in criticalMissing)
            logger.Error($"[Harmony] 필수 패치 빠짐: {line}");

        if (ModConfig.DebugLog && patchTimes.Count > 0)
            LogSlowestPatches(logger, patchTimes);
    }

    private static void LogSlowestPatches(MelonLogger.Instance logger, List<(string Name, double Ms)> patchTimes)
    {
        patchTimes.Sort((a, b) => b.Ms.CompareTo(a.Ms));
        int count = Math.Min(patchTimes.Count, 5);
        var top = new string[count];
        for (int i = 0; i < count; i++) top[i] = $"{patchTimes[i].Name} {patchTimes[i].Ms:F0}ms";
        double sum = 0;
        foreach (var p in patchTimes) sum += p.Ms;
        logger.Msg($"[Harmony] Harmony 적용 시간 합계 {sum:F0}ms (평균 {sum / patchTimes.Count:F1}ms), 느린 순: {string.Join(", ", top)}");
    }

    private static (List<(Type Type, List<(MethodBase Method, IntPtr Code)> Targets)> Plan, HashSet<IntPtr> Addresses, int SkippedPreflight)
        CollectPatchPlan(MelonLogger.Instance logger, List<string> criticalMissing, Stopwatch preflightTime)
    {
        int skippedPreflight = 0;
        var plan = new List<(Type Type, List<(MethodBase Method, IntPtr Code)> Targets)>();
        var addresses = new HashSet<IntPtr>();
        var signatureWarnings = new List<string>();
        foreach (var type in AccessTools.GetTypesFromAssembly(typeof(Core).Assembly))
        {
            // 패치 클래스 찾기는 IsDefined로(v2.8.3): GetCustomAttributes(typeof(HarmonyPatch))는 속성 인자 typeof(게임 형식)를
            // 해석하므로, 업데이트로 그 형식이 없어지거나 이름이 바뀌면 TypeLoadException을 던진다. 전에는 이 예외가 이 반복문
            // 밖으로 나가 패치가 하나도 붙지 않았다(오프라인 우회 포함). IsDefined는 속성 형식만 본다(실험으로 확인).
            if (!type.IsDefined(typeof(HarmonyPatch), false)) continue;

            if (PrepareSinglePatch(type, logger, criticalMissing, preflightTime, signatureWarnings, addresses, out var targets))
                plan.Add((type, targets));
            else
                skippedPreflight++;
        }
        return (plan, addresses, skippedPreflight);
    }

    private static bool PrepareSinglePatch(
        Type type,
        MelonLogger.Instance logger,
        List<string> criticalMissing,
        Stopwatch preflightTime,
        List<string> signatureWarnings,
        HashSet<IntPtr> addresses,
        out List<(MethodBase Method, IntPtr Code)> targets)
    {
        targets = new List<(MethodBase, IntPtr)>();
        // 준비 단계(사전 JIT·대상 해석·시그니처 대조)의 예상 밖 예외는 그 패치만 건너뛴다.
        try
        {
            preflightTime.Start();
            string? broken;
            try { broken = PatchPreflight.Check(type); }
            finally { preflightTime.Stop(); }
            if (broken != null)
            {
                logger.Error($"[Harmony/Preflight] '{type.Name}' 건너뜀: 게임 업데이트로 모드가 쓰는 멤버가 바뀜 — {broken}");
                NoteCritical(type, criticalMissing);
                return false;
            }

            var resolved = new List<MethodBase>();
            foreach (var target in ResolveDeclaredTargets(type, logger))
            {
                if (target != null) resolved.Add(target);
            }

            // 패치 인자 ↔ 대상 시그니처 대조(2026-11-19): Harmony는 인자를 이름으로만 묶어, 업데이트로 형식이 바뀌면
            // 그대로 붙은 뒤 첫 호출에서 잘못된 값을 읽거나 크래시한다.
            if (resolved.Count > 0 && HasSignatureMismatch(type, resolved, signatureWarnings, logger))
            {
                NoteCritical(type, criticalMissing);
                return false;
            }

            foreach (var target in resolved)
            {
                IntPtr code = GetNativeCodePointer(target);
                targets.Add((target, code));
                if (code != IntPtr.Zero) addresses.Add(code);
            }
            return true;
        }
        catch (Exception ex)
        {
            logger.Error($"[Harmony/Preflight] '{type.Name}' 건너뜀: 패치 준비 중 예외 — {ex.GetType().Name}: {ex.Message}{MissingTypeHint(ex)}");
            NoteCritical(type, criticalMissing);
            return false;
        }
    }

    private static bool HasSignatureMismatch(Type type, List<MethodBase> resolved, List<string> signatureWarnings, MelonLogger.Instance logger)
    {
        signatureWarnings.Clear();
        string? mismatch;
        try { mismatch = PatchSignatureCheck.Check(type, resolved, signatureWarnings); }
        catch (Exception ex) when (ex is TypeLoadException or MissingMemberException or System.IO.FileNotFoundException or System.IO.FileLoadException)
        {
            mismatch = $"시그니처 대조 중 형식·멤버 로드 실패: {ex.Message}";
        }
        catch (Exception ex)
        {
            mismatch = null;
            logger.Warning($"[Harmony/Signature] '{type.Name}' 대조 중 예외(건너뛰지 않음): {ex.Message}");
        }
        foreach (var w in signatureWarnings)
            logger.Warning($"[Harmony/Signature] '{type.Name}' {w} — 업데이트로 형식이 바뀌었을 수 있음");
        if (mismatch == null) return false;
        logger.Error($"[Harmony/Signature] '{type.Name}' 건너뜀: 게임 업데이트로 훅 대상 시그니처가 바뀜 — {mismatch}");
        return true;
    }

    private static void CollectDynamicTargets(HashSet<IntPtr> addresses, MelonLogger.Instance logger)
    {
        foreach (var resolve in DynamicPatchTargets)
        {
            try
            {
                if (resolve() is { } m && GetNativeCodePointer(m) is var code && code != IntPtr.Zero)
                    addresses.Add(code);
            }
            catch (Exception ex)
            {
                logger.Warning($"[Harmony/ICFGuard] 동적 패치 대상 수집 중 예외 (실행 시 재확인됨): {ex.Message}");
            }
        }
    }

    private static (int Applied, int SkippedIcf, int Failed) ExecutePatchPlan(
        HarmonyLib.Harmony harmony,
        List<(Type Type, List<(MethodBase Method, IntPtr Code)> Targets)> plan,
        MelonLogger.Instance logger,
        List<string> criticalMissing,
        List<(string Name, double Ms)> patchTimes)
    {
        int applied = 0, skippedIcf = 0, failed = 0;
        foreach (var (type, targets) in plan)
        {
            try
            {
                if (targets.Count == 0)
                {
                    failed++;
                    logger.Error($"[Harmony] 패치 '{type.Name}'의 대상 메서드를 찾지 못해 건너뜁니다.");
                    NoteCritical(type, criticalMissing);
                    continue;
                }

                if (ShouldSkipForIcf(type, targets, logger))
                {
                    skippedIcf++;
                    NoteCritical(type, criticalMissing);
                    continue;
                }

                long t0 = Stopwatch.GetTimestamp();
                if (ManualTargets.Contains(type)) PatchManually(harmony, type, targets);
                else harmony.CreateClassProcessor(type).Patch();
                patchTimes.Add((type.Name, (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency));
                AppliedPatches.Add(type);
                applied++;
            }
            catch (Exception ex)
            {
                failed++;
                logger.Error($"[Harmony] 패치 '{type.Name}' 실패: {ex.Message}");
                NoteCritical(type, criticalMissing);
            }
        }
        return (applied, skippedIcf, failed);
    }

    /// <summary>형식 로드 실패면 업데이트로 게임 형식이 없어지거나 이름이 바뀐 것이라는 안내.</summary>
    private static string MissingTypeHint(Exception ex)
        => ex is TypeLoadException or FileNotFoundException or FileLoadException
            ? " (게임 업데이트로 [HarmonyPatch]·패치 코드가 가리키는 게임 형식이 없어지거나 이름이 바뀜)"
            : "";

    private static void NoteCritical(Type patchType, List<string> criticalMissing)
    {
        if (patchType.GetCustomAttribute<CriticalPatchAttribute>() is { } critical)
            criticalMissing.Add($"{patchType.Name} — {critical.Consequence}");
    }

    private static bool ShouldSkipForIcf(Type patchType, List<(MethodBase Method, IntPtr Code)> targets, MelonLogger.Instance logger)
    {
        int allowed = patchType.GetCustomAttribute<IcfSharedAttribute>()?.MaxShared ?? 1;
        foreach (var (target, code) in targets)
        {
            if (code == IntPtr.Zero)
            {
                if (target.DeclaringType is { } dt && typeof(Il2CppObjectBase).IsAssignableFrom(dt))
                    logger.Warning($"[Harmony/ICFGuard] '{patchType.Name}' ({dt.Name}.{target.Name})의 네이티브 주소를 읽지 못해 ICF 검사를 건너뜁니다.");
                continue;
            }
            if (!IsSafeNativeTarget(target, code, allowed, out string reason))
            {
                logger.Warning($"[Harmony/ICFGuard] '{patchType.Name}' ({target.DeclaringType?.Name}.{target.Name}) 건너뜀: {reason}");
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 패치해도 되는 네이티브 주소인지: 빈 스텁이 아니고, 런타임 검사로 센 공유 개수가 <paramref name="allowed"/> 이하.
    /// </summary>
    public static bool IsSafeNativeTarget(MethodBase target, IntPtr code, int allowed, out string reason)
    {
        reason = "";
        if (code == IntPtr.Zero) return true;
        if (IsTrivialNativeStub(code, out string stubDesc))
        {
            reason = $"네이티브 주소 {IcfScanner.Rva(code)}가 여러 함수가 공유하는 빈 스텁({stubDesc})임";
            return false;
        }
        int shared = IcfScanner.GetShareCount(code, out string sharers);
        if (shared < 0)
        {
            Melon<Core>.Logger.Warning(
                $"[Harmony/ICFGuard] '{target.DeclaringType?.Name}.{target.Name}' ({IcfScanner.Rva(code)})는 부팅 ICF 스캔 대상에 없던 주소입니다 — 빈 스텁 검사만 통과함");
            return true;
        }
        if (shared > allowed)
        {
            reason = $"네이티브 주소 {IcfScanner.Rva(code)}를 메서드 {shared}개가 공유함(허용 {allowed}개, 예: {sharers}). " +
                     "게임 업데이트로 코드가 접혔으므로 패치하면 다른 클래스의 this로도 실행됨 — 다른 대상으로 옮겨야 함";
            return false;
        }
        return true;
    }

    /// <summary>실행 중에 붙이는 패치(NoteEffects 등)용: 대상이 안전한지 확인.</summary>
    public static bool IsSafeToPatchNow(MethodBase target, out string reason)
        => IsSafeNativeTarget(target, GetNativeCodePointer(target), 1, out reason);

    private static List<MethodBase?> ResolveDeclaredTargets(Type patchType, MelonLogger.Instance logger)
    {
        var list = new List<MethodBase?>();
        try
        {
            if (TryCollectCustomTargetMethods(patchType, list))
                return list;

            object[] attrs = patchType.GetCustomAttributes(typeof(HarmonyPatch), false);
            ReadHarmonyPatchAttribute(attrs, out Type? declType, out string? methodName, out MethodType methodType, out Type[]? argTypes);

            if (declType != null && methodType == MethodType.Constructor)
            {
                if (AccessTools.Constructor(declType, argTypes) is MethodBase ctor)
                    list.Add(ctor);
            }
            else if (declType != null && !string.IsNullOrEmpty(methodName))
            {
                if (ResolveNamedMethodTarget(patchType, declType, methodName!, methodType, argTypes, logger) is MethodBase resolved)
                    list.Add(resolved);
            }
        }
        catch (Exception ex)
        {
            var inner = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
            string hint = inner is AmbiguousMatchException
                ? " (게임 업데이트로 같은 이름의 오버로드가 생김: [HarmonyPatch]에 인자 형식을 지정해야 함)"
                : MissingTypeHint(inner);
            logger.Warning($"[Harmony] '{patchType.Name}' 대상 메서드 탐색 중 예외: {inner.GetType().Name}: {inner.Message}{hint}");
        }
        return list;
    }

    private static bool TryCollectCustomTargetMethods(Type patchType, List<MethodBase?> list)
    {
        var tm = patchType.GetMethod("TargetMethod", AllFlags);
        if (tm != null && tm.IsStatic && tm.GetParameters().Length == 0)
        {
            list.Add(tm.Invoke(null, null) as MethodBase);
            return true;
        }

        var tms = patchType.GetMethod("TargetMethods", AllFlags);
        if (tms != null && tms.IsStatic && tms.GetParameters().Length == 0)
        {
            if (tms.Invoke(null, null) is System.Collections.IEnumerable seq)
            {
                foreach (var item in seq)
                    if (item is MethodBase mb) list.Add(mb);
            }
            return true;
        }
        return false;
    }

    private static void ReadHarmonyPatchAttribute(
        object[] attrs, out Type? declType, out string? methodName, out MethodType methodType, out Type[]? argTypes)
    {
        declType = null;
        methodName = null;
        methodType = MethodType.Normal;
        argTypes = null;

        foreach (var raw in attrs)
        {
            if (raw is not HarmonyPatch attr) continue;
            var info = attr.info;
            if (info == null) continue;
            if (info.declaringType != null) declType = info.declaringType;
            if (!string.IsNullOrEmpty(info.methodName)) methodName = info.methodName;
            if (info.methodType.HasValue) methodType = info.methodType.Value;
            if (info.argumentTypes != null) argTypes = info.argumentTypes;
        }
    }

    private static MethodBase? ResolveNamedMethodTarget(
        Type patchType, Type declType, string methodName, MethodType methodType, Type[]? argTypes, MelonLogger.Instance logger)
    {
        MethodBase? resolved = null;
        if (methodType == MethodType.Normal && argTypes == null)
        {
            // Harmony AccessTools.Method(type, name, null)은 0-인자 오버로드가 있으면 AmbiguousMatchException을 삼키고
            // 0-인자 메서드를 반환해 다른 오버로드 패치를 깨뜨린다. 먼저 같은 이름 후보를 직접 센다.
            var candidates = PatchSignatureCheck.SameNameMethods(declType, methodName);
            if (candidates.Count == 1)
            {
                resolved = candidates[0];
                if (HasGenericMethodNamed(declType, methodName))
                    ManualTargets.Add(patchType);
            }
            else if (candidates.Count > 1)
            {
                resolved = PickOverloadForPatch(patchType, declType, methodName, candidates, logger);
                if (resolved != null) ManualTargets.Add(patchType);
            }
        }
        else
        {
            resolved = methodType switch
            {
                MethodType.Getter => AccessTools.PropertyGetter(declType, methodName),
                MethodType.Setter => AccessTools.PropertySetter(declType, methodName),
                _ => AccessTools.Method(declType, methodName, argTypes),
            };
        }
        // 인자 형식을 지정했는데 정확히 맞는 메서드가 없음: 업데이트로 인자가 늘거나 형식이 바뀐 경우.
        // 같은 이름이 하나뿐이고 패치 인자와 맞으면 그것을 고른다(2026-11-23). 전에는 필수 패치가 그대로 빠졌다.
        if (resolved == null && methodType == MethodType.Normal && argTypes != null)
        {
            resolved = PickChangedSignatureForPatch(patchType, declType, methodName, argTypes, logger);
            if (resolved != null) ManualTargets.Add(patchType);
        }
        return resolved;
    }

    /// <summary>오버로드가 생겨 Harmony 속성만으로는 대상을 못 정한 패치 클래스(직접 붙임).</summary>
    private static readonly HashSet<Type> ManualTargets = new();

    private static MethodInfo? PickOverloadForPatch(Type patchType, Type declType, string methodName, List<MethodInfo> candidates, MelonLogger.Instance logger)
    {
        var pick = PatchSignatureCheck.PickOverload(patchType, candidates, out string note);
        logger.Warning($"[Harmony/Resolve] '{patchType.Name}': {declType.Name}.{methodName}에 업데이트로 오버로드가 생김 — {note}" +
                       (pick == null ? ". [HarmonyPatch]에 인자 형식을 지정해야 함" : ""));
        if (pick != null) FallbackResolved++;
        return pick;
    }

    private static MethodInfo? PickChangedSignatureForPatch(Type patchType, Type declType, string methodName, Type[] argTypes, MelonLogger.Instance logger)
    {
        var candidates = PatchSignatureCheck.SameNameMethods(declType, methodName);
        var pick = PatchSignatureCheck.PickChangedSignature(patchType, candidates, out string note);
        string declared = string.Join(", ", Array.ConvertAll(argTypes, t => t.Name));
        logger.Warning($"[Harmony/Resolve] '{patchType.Name}': {declType.Name}.{methodName}({declared})가 없음(업데이트로 시그니처가 바뀜) — {note}" +
                       (pick == null ? ". [HarmonyPatch]의 인자 형식을 고쳐야 함" : ". 실기로 동작을 확인하고 [HarmonyPatch] 인자 형식을 새 시그니처로 고칠 것"));
        if (pick != null) FallbackResolved++;
        return pick;
    }

    /// <summary>
    /// 이번 부팅에서 정확한 시그니처가 아닌 대체 경로(오버로드 고름, 바뀐 시그니처 고름, 이름·인자 개수 대체)로 대상을
    /// 정한 패치 수. 붙기는 했어도 뜻이 같은지는 실기로만 알 수 있으므로 <see cref="UpdateGuard"/> 요약이 "정상"으로 넘기지 않는다.
    /// </summary>
    public static int FallbackResolved { get; private set; }

    private static bool HasGenericMethodNamed(Type declType, string methodName)
    {
        for (Type? t = declType; t != null && t != typeof(object); t = t.BaseType)
        {
            foreach (var m in t.GetMethods(AllFlags))
                if (m.IsGenericMethodDefinition && string.Equals(m.Name, methodName, StringComparison.Ordinal))
                    return true;
        }
        return false;
    }

    /// <summary>Harmony 속성 해석 대신 이미 고른 대상에 패치 클래스의 Prefix/Postfix/Finalizer를 직접 붙인다.</summary>
    private static void PatchManually(HarmonyLib.Harmony harmony, Type patchType, List<(MethodBase Method, IntPtr Code)> targets)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
        HarmonyMethod? Hm(string name) => patchType.GetMethod(name, flags) is { } m ? new HarmonyMethod(m) : null;
        var prefix = Hm("Prefix");
        var postfix = Hm("Postfix");
        var finalizer = Hm("Finalizer");
        if (prefix == null && postfix == null && finalizer == null)
            throw new InvalidOperationException($"'{patchType.Name}'에 Prefix/Postfix/Finalizer 메서드가 없습니다.");
        foreach (var (target, _) in targets)
            harmony.Patch(target, prefix: prefix, postfix: postfix, finalizer: finalizer);
    }
}

/// <summary>
/// Marks a patch the game cannot run without in offline mode. If it fails or is skipped, the summary prints an error
/// naming what breaks, instead of the patch being one more line in the failure count.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class CriticalPatchAttribute : Attribute
{
    public string Consequence { get; }
    public CriticalPatchAttribute(string consequence) => Consequence = consequence;
}
