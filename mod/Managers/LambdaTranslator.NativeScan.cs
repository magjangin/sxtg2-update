using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using Il2CppInterop.Runtime.InteropTypes;

namespace SixtarGateMod.Managers;

public static partial class LambdaTranslator
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RUNTIME_FUNCTION
    {
        public uint BeginAddress;
        public uint EndAddress;
        public uint UnwindData;
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr RtlLookupFunctionEntry(ulong controlPc, out ulong imageBase, IntPtr historyTable);

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORY_BASIC_INFORMATION
    {
        public IntPtr BaseAddress;
        public IntPtr AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public IntPtr RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    [DllImport("kernel32.dll")]
    private static extern UIntPtr VirtualQuery(IntPtr lpAddress, out MEMORY_BASIC_INFORMATION lpBuffer, UIntPtr dwLength);

    private static (MethodInfo Chosen, string How, bool Degraded) ChooseByNativeBody(
        string key, Type effectiveOwner, List<Candidate> candidates, int idx, string fieldName, int targetFieldOffset)
    {
        var results = new NativeLambdaScan.Result[candidates.Count];
        Array.Fill(results, NativeLambdaScan.Result.Inconclusive);
        if (targetFieldOffset > 0)
        {
            // 엄격 모드(레지스터 추적) → 아무것도 못 맞히면 느슨 모드
            var hits = ScanAll(effectiveOwner, candidates, targetFieldOffset, strict: true, results);
            string how = How.Native;
            if (hits.Count == 0)
            {
                hits = ScanAll(effectiveOwner, candidates, targetFieldOffset, strict: false, null);
                how = How.NativeLoose;
            }

            if (hits.Count == 1)
                return (candidates[hits[0]].Method, how, false);

            if (hits.Count > 1)
            {
                int pick = hits.Contains(idx) ? idx : hits[0];
                _unverifiedCount++;
                LogWarning(
                    $"{LOG_PREFIX} '{key}' 필드 '{fieldName}'(0x{targetFieldOffset:X})를 읽는 후보가 {hits.Count}개 → {candidates[pick].Method.Name}을(를) 순서로 선택.");
                return (candidates[pick].Method, How.Ambiguous, true);
            }
        }

        return ChooseSingleOrFallback(key, candidates, idx, fieldName, targetFieldOffset, results[0]);
    }

    private static (MethodInfo Chosen, string How, bool Degraded) ChooseSingleOrFallback(
        string key, List<Candidate> candidates, int idx, string fieldName, int targetFieldOffset, NativeLambdaScan.Result firstResult)
    {
        var chosen = candidates[idx].Method;
        if (candidates.Count > 1)
        {
            _unverifiedCount++;
            LogWarning(
                $"{LOG_PREFIX} '{key}' 기계어 대조 실패(필드 '{fieldName}' 오프셋 {targetFieldOffset}) → 후보 {candidates.Count}개({Names(candidates)}) 중 " +
                $"{idx}번째({chosen.Name})를 순서로 선택. 자켓이 엉뚱하면 tools/version_diff/dis.py로 본문을 확인하세요.");
            return (chosen, How.Order, true);
        }

        // 후보 하나라도 accessedOwnerFieldName이 지정되었는데 Hit가 아니면 미확인 처리(오프셋 조회 불가·Inconclusive·OwnerOnly 포함)
        bool unverified = firstResult != NativeLambdaScan.Result.Hit;
        if (firstResult == NativeLambdaScan.Result.OwnerOnly)
        {
            LogWarning(
                $"{LOG_PREFIX} '{key}' 유일한 후보 {chosen.Name}의 본문에서 소유자는 읽지만 필드 '{fieldName}'(0x{targetFieldOffset:X}) 접근이 보이지 않습니다. " +
                "게임 업데이트로 람다가 바뀌었을 수 있으니 dis.py로 확인하세요.");
        }
        else if (unverified)
        {
            LogWarning(
                $"{LOG_PREFIX} '{key}' 유일한 후보 {chosen.Name}의 필드 '{fieldName}'(오프셋 {targetFieldOffset}) 접근을 기계어로 확인하지 못했습니다 " +
                $"(결과={firstResult}).");
        }
        return (chosen, How.Single, unverified);
    }

    private static List<int> ScanAll(Type effectiveOwner, List<Candidate> candidates, int targetFieldOffset, bool strict, NativeLambdaScan.Result[]? results)
    {
        var hits = new List<int>();
        for (int i = 0; i < candidates.Count; i++)
        {
            var c = candidates[i];
            int ownerPtrOffset = c.OnOuter ? 0 : GetOwnerFieldOffsetOnClosure(c.Method.DeclaringType!, effectiveOwner);
            var r = ownerPtrOffset < 0
                ? NativeLambdaScan.Result.Inconclusive
                : ScanNative(c.Method, ownerPtrOffset, targetFieldOffset, strict);
            if (results != null) results[i] = r;
            if (r == NativeLambdaScan.Result.Hit) hits.Add(i);
        }
        return hits;
    }

    private static unsafe NativeLambdaScan.Result ScanNative(MethodInfo method, int ownerPtrOffset, int targetFieldOffset, bool strict)
    {
        IntPtr codePtr = PatchResilience.GetNativeCodePointer(method);
        if (codePtr == IntPtr.Zero) return NativeLambdaScan.Result.Inconclusive;
        try
        {
            int maxLen = LookupFunctionLimit(codePtr);
            int scanLen = SafeReadableBytes(codePtr, maxLen);
            if (scanLen <= 0) return NativeLambdaScan.Result.Inconclusive;
            var span = new ReadOnlySpan<byte>((void*)codePtr, scanLen);
            return NativeLambdaScan.Scan(span, ownerPtrOffset, targetFieldOffset, strict);
        }
        catch
        {
            return NativeLambdaScan.Result.Inconclusive;
        }
    }

    private static unsafe int LookupFunctionLimit(IntPtr codePtr)
    {
        try
        {
            ulong pc = (ulong)codePtr.ToInt64();
            IntPtr entry = RtlLookupFunctionEntry(pc, out ulong imageBase, IntPtr.Zero);
            if (entry != IntPtr.Zero && imageBase != 0)
            {
                var rf = *(RUNTIME_FUNCTION*)entry;
                ulong endAddr = imageBase + rf.EndAddress;
                if (endAddr > pc)
                {
                    ulong remaining = endAddr - pc;
                    if (remaining > 0)
                        return (int)Math.Min(512UL, remaining);
                }
            }
        }
        catch (Exception)
        {
            // .pdata 조회가 불가하면 기본 스캔 상한(DefaultScanBytes)으로 폴백한다.
        }
        return NativeLambdaScan.DefaultScanBytes;
    }

    internal static int SafeReadableBytes(IntPtr ptr, int maxBytes)
    {
        const uint MEM_COMMIT = 0x1000;
        const uint PAGE_GUARD = 0x100;
        const uint READABLE = 0x02 | 0x04 | 0x08 | 0x20 | 0x40 | 0x80; // R, RW, WC, XR, XRW, XWC
        try
        {
            if (VirtualQuery(ptr, out var mbi, (UIntPtr)Marshal.SizeOf<MEMORY_BASIC_INFORMATION>()) == UIntPtr.Zero)
                return 0;
            if (mbi.State != MEM_COMMIT || (mbi.Protect & PAGE_GUARD) != 0 || (mbi.Protect & READABLE) == 0)
                return 0;
            ulong ptrAddr = (ulong)ptr.ToInt64();
            ulong baseAddr = (ulong)mbi.BaseAddress.ToInt64();
            ulong regionSize = (ulong)mbi.RegionSize.ToInt64();
            if (ptrAddr < baseAddr || regionSize == 0) return 0;
            ulong offset = ptrAddr - baseAddr;
            if (offset >= regionSize) return 0;
            ulong avail = regionSize - offset;
            return (int)Math.Min((ulong)Math.Max(maxBytes, 0), avail);
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private static List<Candidate> Filter(List<Candidate> candidates, Predicate<Candidate> keep, string key, string what, out bool fellBack)
    {
        var kept = candidates.FindAll(keep);
        if (kept.Count > 0) { fellBack = false; return kept; }
        fellBack = true;
        LogWarning(
            $"{LOG_PREFIX} '{key}' 후보 {candidates.Count}개({Names(candidates)}) 중 {what}가 없음 → 거르지 않고 진행(패치가 필요한 값을 못 읽을 수 있음)");
        return candidates;
    }

    private static bool HasMembers(Type closureType, string[] names)
    {
        foreach (string n in names)
        {
            if (closureType.GetProperty(n, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) == null &&
                closureType.GetField(n, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance) == null)
                return false;
        }
        return true;
    }

    private static bool CanReachOwner(Candidate c, Type outerType, Type ownerType)
    {
        if (c.OnOuter) return !c.Method.IsStatic && ownerType.IsAssignableFrom(outerType);
        return PatchResilience.FindProperty(c.Method.DeclaringType!, ownerType, "__4__this", "<>4__this") != null;
    }

    private static string Names(List<Candidate> candidates)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < candidates.Count && i < 6; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(candidates[i].Method.DeclaringType?.Name).Append('.').Append(candidates[i].Method.Name);
        }
        if (candidates.Count > 6) sb.Append(", …");
        return sb.ToString();
    }

    /// <summary>
    /// [이중래퍼] 클로저 콜백 메서드와 외부 인스턴스(__4__this) 고속 접근자를 함께 번역합니다.
    /// <paramref name="accessedOwnerFieldName"/>을 지정하면 동일 시그니처 콜백이 여러 개일 때
    /// 네이티브 기계어에서 해당 필드의 오프셋을 실제로 건드리는 람다를 찾아내므로 순서 변경에 영향받지 않습니다.
    /// </summary>
    public static MethodInfo? TranslateClosureCallback<TOwner>(
        string key,
        Type outerType,
        string methodPrefix,
        Type paramType,
        out Func<Il2CppObjectBase, TOwner?>? getOwner,
        int fallbackMatchIndex = 0,
        string? accessedOwnerFieldName = null,
        string[]? requiredClosureMembers = null)
        where TOwner : class
    {
        getOwner = null;
        var method = TranslateClosureMethod(
            key, outerType, methodPrefix, new[] { paramType }, fallbackMatchIndex, accessedOwnerFieldName,
            requiredClosureMembers, typeof(TOwner));
        if (method?.DeclaringType is Type closureType)
            getOwner = ResolveOwnerGetter<TOwner>(key, outerType, closureType, method);
        return method;
    }

    private static Func<Il2CppObjectBase, TOwner?>? ResolveOwnerGetter<TOwner>(
        string key, Type outerType, Type closureType, MethodInfo method)
        where TOwner : class
    {
        Func<Il2CppObjectBase, TOwner?>? getOwner;
        if (closureType == outerType || closureType.IsAssignableFrom(outerType))
        {
            // this만 잡은 람다는 바깥 형식의 인스턴스 메서드라 __instance가 곧 소유자 (IL2CPP TryCast 폴백 지원)
            var tryCast = TryCastCache<TOwner>.Fn;
            getOwner = tryCast == null
                ? (inst => inst as TOwner)
                : (inst => inst as TOwner ?? tryCast(inst));
        }
        else
        {
            string? cachedOwnerField = _entries.TryGetValue(key, out var e) && !string.IsNullOrEmpty(e.OwnerFieldName)
                ? e.OwnerFieldName
                : null;
            getOwner = cachedOwnerField != null
                ? PatchResilience.CreateGetter<TOwner>(closureType, cachedOwnerField, "__4__this", "<>4__this")
                : PatchResilience.CreateGetter<TOwner>(closureType, "__4__this", "<>4__this");
        }
        if (getOwner == null)
        {
            MarkOwnerLookupUnverified(key);
            LogWarning(
                $"{LOG_PREFIX} '{key}' {closureType.Name}.{method.Name}에서 {typeof(TOwner).Name}(소유자)을 꺼낼 필드가 없음 → 패치는 붙지만 아무것도 안 함");
        }
        return getOwner;
    }

    private static void MarkOwnerLookupUnverified(string key)
    {
        if (_entries.TryGetValue(key, out var entry))
        {
            if (!How.Unverified(entry.How))
            {
                _unverifiedCount++;
                entry.How = How.UnverifiedSingle;
                _dirty = true;
            }
        }
        else
        {
            _unverifiedCount++;
        }
    }

    /// <summary>
    /// 이미 찾은 클로저 형식 안에서 다른 람다를 찾는다(예: GotoPlayScene 번들 콜백과 같은 클로저의 TextAsset 패턴 콜백).
    /// 2026-11-14 전에는 PatchResilience.FindMethodInType이 사전 밖에서 매번 찾고 이름 문자열을 PadLeft로 정렬했다.
    /// 이제 같은 사전(RVA 대조·how 기록·안 쓰는 항목 정리)에 들어가고, 정렬은 람다 번호 기준.
    /// </summary>
    public static MethodInfo? TranslateMethodInType(string key, Type closureType, string methodPrefix, Type[] paramTypes)
    {
        if (closureType == null) return null;
        _requestedKeys.Add(key);
        if (_resolvedMethods.TryGetValue(key, out var inMemory)) return inMemory;

        Type outerType = closureType.DeclaringType ?? closureType;
        _stopwatch.Start();
        try
        {
            if (!_retranslating && _entries.TryGetValue(key, out var cached))
            {
                var fast = TryBindMethodOnType(closureType, cached, paramTypes, out string? why);
                if (fast != null)
                {
                    _resolvedMethods[key] = fast;
                    _fastHits++;
                    WarnIfUnverified(key, cached);
                    return fast;
                }
                LogWarning($"{LOG_PREFIX} '{key}' 캐시 항목({cached.ClosureTypeName}.{cached.MethodName})이 현재 바이너리와 달라 재번역합니다: {why}");
            }

            return SelectMethodOnType(key, outerType, closureType, methodPrefix, paramTypes);
        }
        finally { _stopwatch.Stop(); }
    }

    private static MethodInfo? SelectMethodOnType(string key, Type outerType, Type closureType, string methodPrefix, Type[] paramTypes)
    {
        var candidates = new List<Candidate>();
        foreach (var m in closureType.GetMethods(AllFlags))
        {
            if (!MatchesPrefix(m.Name, methodPrefix) || !ParametersCompatible(m.GetParameters(), paramTypes, out bool exact)) continue;
            candidates.Add(new Candidate { Method = m, Exact = exact, Ordinal = LambdaOrdinal(m.Name) });
        }
        if (candidates.Count == 0)
        {
            LogWarning($"{LOG_PREFIX} '{key}' 번역 실패: {closureType.Name}에서 '{methodPrefix}' 시그니처 메서드를 찾지 못함");
            return null;
        }
        if (candidates.Exists(c => c.Exact)) candidates = candidates.FindAll(c => c.Exact);
        SortByOrdinal(candidates);

        var chosen = candidates[0].Method;
        string how = candidates.Count == 1 ? How.Single : How.Order;
        if (candidates.Count > 1)
        {
            _unverifiedCount++;
            LogWarning(
                $"{LOG_PREFIX} '{key}' {closureType.Name}에서 시그니처가 같은 메서드 {candidates.Count}개({Names(candidates)}) → 번호가 가장 작은 {chosen.Name} 선택");
        }
        _resolvedMethods[key] = chosen;
        RecordTranslation(key, outerType, outerType, chosen, -1, how, candidates.Count);
        return chosen;
    }

    private static void WarnIfUnverified(string key, LambdaEntry cached)
    {
        if (!How.Unverified(cached.How)) return;
        if (cached.How != How.UnverifiedSingle && cached.Candidates <= 1) return;
        _unverifiedCount++;
        LogWarning(
            $"{LOG_PREFIX} '{key}'는 후보 {cached.Candidates}개 중 {cached.MethodName}을(를) 기계어로 확인하지 못하고 고른 결과입니다" +
            $"(how={cached.How}). 화면이 이상하면 tools/version_diff/dis.py로 본문을 확인하세요.");
    }
}
