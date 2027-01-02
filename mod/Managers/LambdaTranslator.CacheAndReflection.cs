using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;

namespace SixtarGateMod.Managers;

public static partial class LambdaTranslator
{
    /// <summary>
    /// [이중래퍼] 코루틴 상태머신(_*_d__*)의 MoveNext()와 상태(__1__state) 접근자를 번역합니다.
    /// </summary>
    public static MethodInfo? TranslateCoroutineMoveNext(
        string key,
        Type outerType,
        string coroutinePrefix,
        out Func<Il2CppObjectBase, int>? getState,
        out Action<Il2CppObjectBase, int>? setState)
    {
        getState = null;
        setState = null;
        if (outerType == null) return null;
        _requestedKeys.Add(key);
        _stopwatch.Start();
        try { return TranslateCoroutineMoveNextCore(key, outerType, coroutinePrefix, out getState, out setState); }
        finally { _stopwatch.Stop(); }
    }

    private static MethodInfo? TranslateCoroutineMoveNextCore(
        string key,
        Type outerType,
        string coroutinePrefix,
        out Func<Il2CppObjectBase, int>? getState,
        out Action<Il2CppObjectBase, int>? setState)
    {
        getState = null;
        setState = null;

        if (_resolvedMethods.TryGetValue(key, out var inMemory) && inMemory.DeclaringType is Type memNested)
        {
            BindState(memNested, out getState, out setState);
            return inMemory;
        }

        // 1단계 래퍼 (Fast-Path)
        if (!_retranslating && _entries.TryGetValue(key, out var cached))
        {
            var fast = TryBindCachedCoroutine(key, outerType, cached, out getState, out setState, out string? why);
            if (fast != null) return fast;
            LogWarning($"{LOG_PREFIX} '{key}' 캐시 항목({cached.ClosureTypeName})이 현재 바이너리와 달라 재번역합니다: {why}");
        }

        // 2단계 래퍼 (Smart Translator): 이름이 정확히 "접두사 + 번호"인 상태머신만(예: _WaitUpdateCheck_d__6).
        // 전에는 StartsWith라 "_WaitUpdateCheck_d__" 뒤에 다른 글자가 붙은 형식도 맞았음. 이름 규칙은 LambdaNames(단위 테스트).
        var group = GetOrBuildGroupIndex(outerType);
        var matches = new List<(Type Type, MethodInfo MoveNext, int Ordinal)>();
        foreach (var nested in group.StateMachineTypes)
        {
            if (LambdaNames.StateMachineOrdinal(nested.Name, coroutinePrefix) is not int ordinal) continue;
            var moveNext = AccessTools.Method(nested, "MoveNext");
            if (moveNext == null) continue;
            matches.Add((nested, moveNext, ordinal));
        }

        if (matches.Count == 0)
        {
            LogWarning($"{LOG_PREFIX} '{key}' 코루틴 번역 실패: {outerType.Name}에서 '{coroutinePrefix}' 상태머신을 찾지 못함");
            return null;
        }
        matches.Sort((a, b) => a.Ordinal.CompareTo(b.Ordinal));
        string how = How.Coroutine;
        if (matches.Count > 1)
        {
            how = How.Order;
            _unverifiedCount++;
            LogWarning(
                $"{LOG_PREFIX} '{key}' 이름이 맞는 상태머신 {matches.Count}개(오버로드된 코루틴?) → 번호가 가장 작은 {matches[0].Type.Name} 선택");
        }

        var chosen = matches[0];
        BindState(chosen.Type, out getState, out setState);
        if (getState == null || setState == null)
        {
            if (!How.Unverified(how)) _unverifiedCount++;
            how = How.UnverifiedSingle;
            LogWarning($"{LOG_PREFIX} '{key}' {chosen.Type.Name}에 상태 필드(<>1__state)가 없음 → 패치는 붙지만 아무것도 안 함");
        }
        _resolvedMethods[key] = chosen.MoveNext;
        RecordTranslation(key, outerType, outerType, chosen.MoveNext, -1, how, matches.Count);
        return chosen.MoveNext;
    }

    private static MethodInfo? TryBindCachedCoroutine(
        string key,
        Type outerType,
        LambdaEntry cached,
        out Func<Il2CppObjectBase, int>? getState,
        out Action<Il2CppObjectBase, int>? setState,
        out string? why)
    {
        getState = null;
        setState = null;
        var nested = outerType.GetNestedType(cached.ClosureTypeName, BindingFlags.Public | BindingFlags.NonPublic);
        var moveNext = nested != null ? AccessTools.Method(nested, cached.MethodName) : null;
        why = moveNext == null ? "상태머신/메서드 없음" : RvaMismatch(moveNext, cached);
        if (nested == null || moveNext == null || why != null) return null;

        BindState(nested, out getState, out setState);
        _resolvedMethods[key] = moveNext;
        _fastHits++;
        if (getState == null || setState == null)
        {
            if (!How.Unverified(cached.How)) _unverifiedCount++;
            LogWarning($"{LOG_PREFIX} '{key}' {nested.Name}에 상태 필드(<>1__state)가 없음 → 패치는 붙지만 아무것도 안 함");
        }
        else
        {
            WarnIfUnverified(key, cached);
        }
        return moveNext;
    }

    private static void BindState(Type stateMachine, out Func<Il2CppObjectBase, int>? getState, out Action<Il2CppObjectBase, int>? setState)
    {
        getState = PatchResilience.CreateValueGetter<int>(stateMachine, "__1__state", "<>1__state");
        setState = PatchResilience.CreateSetter<int>(stateMachine, "__1__state", "<>1__state");
    }

    private static MethodInfo? TryBindCachedMethod(Type outerType, LambdaEntry cached, Type[] paramTypes, out string? why)
    {
        if (string.IsNullOrEmpty(cached.ClosureTypeName))
        {
            why = "항목이 비어 있음";
            return null;
        }

        var nested = cached.ClosureTypeName == outerType.Name
            ? outerType // this만 잡은 람다(바깥 형식의 인스턴스 메서드)
            : outerType.GetNestedType(cached.ClosureTypeName, BindingFlags.Public | BindingFlags.NonPublic);
        if (nested == null)
        {
            why = $"형식 {cached.ClosureTypeName} 없음";
            return null;
        }

        return TryBindMethodOnType(nested, cached, paramTypes, out why);
    }

    private static MethodInfo? TryBindMethodOnType(Type targetType, LambdaEntry cached, Type[] paramTypes, out string? why)
    {
        why = null;
        if (string.IsNullOrEmpty(cached.MethodName))
        {
            why = "항목이 비어 있음";
            return null;
        }

        MethodInfo? method = targetType.GetMethod(cached.MethodName, AllFlags, null, paramTypes, null);
        if (method == null)
        {
            foreach (var m in targetType.GetMethods(AllFlags))
            {
                if (string.Equals(m.Name, cached.MethodName, StringComparison.Ordinal) &&
                    ParametersCompatible(m.GetParameters(), paramTypes, out _))
                {
                    method = m;
                    break;
                }
            }
        }
        if (method == null)
        {
            why = $"메서드 {cached.MethodName} 없음";
            return null;
        }

        why = RvaMismatch(method, cached);
        return why == null ? method : null;
    }

    /// <summary>
    /// 지문이 같아도 네이티브 주소가 저장된 RVA와 다르면(지문 충돌, 바이너리 교체) 캐시를 믿지 않는다. 같으면 null.
    /// GameAssembly 기준 주소를 못 구해 RVA 대신 절대 주소가 저장된 경우는 ASLR로 매번 달라지므로 비교하지 않음.
    /// </summary>
    private static string? RvaMismatch(MethodInfo method, LambdaEntry cached)
    {
        if (_gameAssemblyBase == IntPtr.Zero) return null;
        IntPtr code = PatchResilience.GetNativeCodePointer(method);
        if (code == IntPtr.Zero) return null;
        if (string.IsNullOrEmpty(cached.RvaHex)) return "저장된 RVA 없음";
        string now = $"0x{code.ToInt64() - _gameAssemblyBase.ToInt64():X}";
        return string.Equals(now, cached.RvaHex, StringComparison.OrdinalIgnoreCase) ? null : $"RVA {cached.RvaHex} → {now}";
    }

    private static int LambdaOrdinal(string name) => LambdaNames.LambdaOrdinal(name);

    private static bool MatchesPrefix(string name, string methodPrefix) => LambdaNames.MatchesPrefix(name, methodPrefix);

    /// <summary>리플렉션 순서(메타데이터 순서)는 보장되지 않으므로 람다 번호(Roslyn의 메서드 안 람다 순번 = 소스 순서)로 정렬.</summary>
    private static void SortByOrdinal(List<Candidate> list)
        => list.Sort((a, b) =>
        {
            int c = a.Ordinal.CompareTo(b.Ordinal);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.Method.DeclaringType?.Name, b.Method.DeclaringType?.Name);
            return c != 0 ? c : string.CompareOrdinal(a.Method.Name, b.Method.Name);
        });

    private static List<Candidate> CollectClosureCandidates(Type outerType, string methodPrefix, Type[] paramTypes)
    {
        var list = new List<Candidate>();
        var group = GetOrBuildGroupIndex(outerType);

        void Consider(MethodInfo m, bool onOuter)
        {
            if (!MatchesPrefix(m.Name, methodPrefix)) return;
            if (onOuter && m.IsStatic) return; // 바깥 형식의 정적 메서드는 람다 본문이 아님
            if (!ParametersCompatible(m.GetParameters(), paramTypes, out bool exact)) return;
            list.Add(new Candidate { Method = m, OnOuter = onOuter, Exact = exact, Ordinal = LambdaOrdinal(m.Name) });
        }

        foreach (var nested in group.ClosureTypes)
            foreach (var m in nested.GetMethods(AllFlags))
                Consider(m, false);
        // Roslyn은 this만 캡처한 람다를 바깥 형식의 인스턴스 메서드(<M>b__N_M)로 만든다. 업데이트로 람다가
        // 지역 변수를 더 이상 캡처하지 않게 되면 클로저에서 바깥 형식으로 옮겨 가므로 여기도 본다.
        foreach (var m in outerType.GetMethods(AllFlags))
            Consider(m, true);

        SortByOrdinal(list);
        return list;
    }

    private static ClosureGroupIndex GetOrBuildGroupIndex(Type outerType)
    {
        if (_typeIndexCache.TryGetValue(outerType, out var existing))
            return existing;

        var group = new ClosureGroupIndex();
        foreach (var nested in outerType.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (LambdaNames.IsClosureTypeName(nested.Name))
                group.ClosureTypes.Add(nested);
            else if (LambdaNames.IsStateMachineTypeName(nested.Name))
                group.StateMachineTypes.Add(nested);
        }
        _typeIndexCache[outerType] = group;
        return group;
    }

    private static bool ParametersCompatible(ParameterInfo[] actual, Type[] expected, out bool exact)
    {
        exact = false;
        if (actual.Length != expected.Length) return false;
        exact = true;
        for (int i = 0; i < actual.Length; i++)
        {
            var a = actual[i].ParameterType;
            if (a == expected[i]) continue;
            exact = false;
            if (!expected[i].IsAssignableFrom(a) && !a.IsAssignableFrom(expected[i]))
                return false;
        }
        return true;
    }

    /// <summary>
    /// IL2CPP 런타임에서 <paramref name="type"/>의 <paramref name="fieldName"/> 네이티브 필드 오프셋(바이트)을 조회합니다.
    /// </summary>
    public static int GetIl2CppFieldOffset(Type type, string fieldName)
    {
        try
        {
            var genericStore = typeof(Il2CppClassPointerStore<>).MakeGenericType(type);
            var ptrField = genericStore.GetField("NativeClassPtr", BindingFlags.Public | BindingFlags.Static);
            if (ptrField?.GetValue(null) is not IntPtr classPtr || classPtr == IntPtr.Zero)
                return -1;

            IntPtr fieldPtr = IL2CPP.il2cpp_class_get_field_from_name(classPtr, fieldName);
            if (fieldPtr == IntPtr.Zero)
                fieldPtr = IL2CPP.il2cpp_class_get_field_from_name(classPtr, $"<{fieldName}>k__BackingField");
            if (fieldPtr == IntPtr.Zero && fieldName.StartsWith("_", StringComparison.Ordinal) && fieldName.EndsWith("_k__BackingField", StringComparison.Ordinal) && fieldName.Length > 17)
                fieldPtr = IL2CPP.il2cpp_class_get_field_from_name(classPtr, $"<{fieldName.Substring(1, fieldName.Length - 17)}>k__BackingField");
            if (fieldPtr == IntPtr.Zero) return -1;
            return (int)IL2CPP.il2cpp_field_get_offset(fieldPtr);
        }
        catch
        {
            return -1;
        }
    }

    private static class TryCastCache<TOwner> where TOwner : class
    {
        public static readonly Func<Il2CppObjectBase, TOwner?>? Fn = BuildTryCast<TOwner>();
    }

    private static Func<Il2CppObjectBase, TOwner?>? BuildTryCast<TOwner>() where TOwner : class
    {
        if (!typeof(Il2CppObjectBase).IsAssignableFrom(typeof(TOwner))) return null;
        try
        {
            var mi = typeof(Il2CppObjectBase).GetMethod("TryCast", BindingFlags.Public | BindingFlags.Instance)?.MakeGenericMethod(typeof(TOwner));
            if (mi == null) return null;
            var p = System.Linq.Expressions.Expression.Parameter(typeof(Il2CppObjectBase), "inst");
            var call = System.Linq.Expressions.Expression.Call(p, mi);
            return System.Linq.Expressions.Expression.Lambda<Func<Il2CppObjectBase, TOwner?>>(call, p).Compile();
        }
        catch
        {
            return null;
        }
    }

    private static int GetOwnerFieldOffsetOnClosure(Type closureType, Type outerType)
    {
        int offset = GetIl2CppFieldOffset(closureType, "<>4__this");
        if (offset > 0) return offset;
        offset = GetIl2CppFieldOffset(closureType, "__4__this");
        if (offset > 0) return offset;

        var prop = PatchResilience.FindProperty(closureType, outerType, "__4__this", "<>4__this");
        if (prop != null)
        {
            offset = GetIl2CppFieldOffset(closureType, prop.Name);
            if (offset > 0) return offset;
        }
        return -1; // 소유자 필드 오프셋을 못 구하면 임의 추측(0x18 등) 대신 미확인(Inconclusive) 처리
    }

    private static void RecordTranslation(string key, Type outerType, Type effectiveOwner, MethodInfo chosen, int targetFieldOffset, string how, int candidateCount)
    {
        string closureName = chosen.DeclaringType?.Name ?? "";
        string ownerFieldName = "";
        if (chosen.DeclaringType != null && chosen.DeclaringType != outerType)
        {
            var ownerProp = PatchResilience.FindProperty(chosen.DeclaringType, effectiveOwner, "__4__this", "<>4__this");
            if (ownerProp != null) ownerFieldName = ownerProp.Name;
        }

        IntPtr codePtr = PatchResilience.GetNativeCodePointer(chosen);
        string rvaHex = "";
        if (codePtr != IntPtr.Zero && _gameAssemblyBase != IntPtr.Zero)
            rvaHex = $"0x{codePtr.ToInt64() - _gameAssemblyBase.ToInt64():X}";

        _entries[key] = new LambdaEntry
        {
            ClosureTypeName = closureName,
            MethodName = chosen.Name,
            OwnerFieldName = ownerFieldName,
            TargetFieldOffset = targetFieldOffset,
            RvaHex = rvaHex,
            How = how,
            Candidates = candidateCount,
        };
        _dirty = true;
        _translatedCount++;

        string targetPath = string.IsNullOrEmpty(closureName) || closureName == outerType.Name
            ? $"{outerType.Name}.{chosen.Name}"
            : $"{outerType.Name}.{closureName}.{chosen.Name}";
        Core.DebugLog(
            $"{LOG_PREFIX} 번역됨 [{key}] -> {targetPath} " +
            $"(RVA={rvaHex}, how={how}, 후보 {candidateCount}개{(targetFieldOffset > 0 ? $", FieldOffset=0x{targetFieldOffset:X}" : "")})");
    }

    // v2.11.36: 사전 파일 정규식에도 1초 제한(필드 정규식 FieldRegex와 같음). 전에는 제한이 없어, 깨진·거대한 사전 파일에서
    // 매칭이 오래 걸리면 부팅이 그만큼 멈출 수 있었다. 제한을 넘으면 RegexMatchTimeoutException → 호출부가 빈 사전으로 재번역한다.
    private static readonly TimeSpan CacheRegexTimeout = TimeSpan.FromSeconds(1);
    private static readonly Regex EntryRx = new("\"(?<key>(?:[^\"\\\\]|\\\\.)+)\"\\s*:\\s*\\{(?<body>[^{}]*)\\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, CacheRegexTimeout);
    // 지문 정규식은 부팅마다 한 번이지만 정적 Regex.Match 캐시(15개)에 기대지 않고 한 번만 만든다.
    private static readonly Regex FingerprintRx = new("\"buildFingerprint\"\\s*:\\s*\"(?<v>(?:[^\"\\\\]|\\\\.)*)\"",
        RegexOptions.CultureInvariant, CacheRegexTimeout);

    private static void LoadCache()
    {
        _entries.Clear();
        _cachedBuildFingerprint = "";
        if (string.IsNullOrEmpty(_cacheFilePath) || !File.Exists(_cacheFilePath)) return;

        // 공유 읽기·재시도(v2.10.4): 백신·색인이 잠깐 열어 둔 사전 때문에 전체 재번역으로 넘어가지 않게
        string? json = AtomicFile.ReadAllTextShared(_cacheFilePath);
        if (json == null) return;
        var fpMatch = FingerprintRx.Match(json);
        if (fpMatch.Success)
            _cachedBuildFingerprint = Unescape(fpMatch.Groups["v"].Value);

        // 항목마다 필드를 따로 읽어 순서·추가 필드(how, candidates)에 영향받지 않게 함(옛 형식도 그대로 읽힘)
        foreach (Match m in EntryRx.Matches(json))
        {
            string body = m.Groups["body"].Value;
            string closure = Str(body, "closure"), method = Str(body, "method");
            if (closure.Length == 0 || method.Length == 0) continue;
            _entries[Unescape(m.Groups["key"].Value)] = new LambdaEntry
            {
                ClosureTypeName = closure,
                MethodName = method,
                OwnerFieldName = Str(body, "ownerField"),
                TargetFieldOffset = Int(body, "fieldOffset", -1),
                RvaHex = Str(body, "rva"),
                How = Str(body, "how"),
                Candidates = Int(body, "candidates", 0),
            };
        }
    }

    // 필드별 정규식은 이름마다 한 번만 만든다(v2.6.7). 전에는 항목 × 필드 7개마다 패턴 문자열을 이어 붙여
    // 정적 Regex.Match(캐시 15개)를 불러, 사전 항목마다 패턴 해석이 다시 일어날 수 있었다.
    private static readonly Dictionary<string, Regex> StrRx = new(StringComparer.Ordinal), IntRx = new(StringComparer.Ordinal);

    private static Regex FieldRegex(Dictionary<string, Regex> cache, string name, string valuePattern)
    {
        lock (cache)
        {
            if (!cache.TryGetValue(name, out var rx))
                cache[name] = rx = new Regex(
                    "\"" + Regex.Escape(name) + "\"\\s*:\\s*" + valuePattern,
                    RegexOptions.Compiled | RegexOptions.CultureInvariant,
                    CacheRegexTimeout);
            return rx;
        }
    }

    private static string Str(string body, string name)
    {
        var m = FieldRegex(StrRx, name, "\"(?<v>(?:[^\"\\\\]|\\\\.)*)\"").Match(body);
        return m.Success ? Unescape(m.Groups["v"].Value) : "";
    }

    private static int Int(string body, string name, int fallback)
    {
        var m = FieldRegex(IntRx, name, "(?<v>-?\\d+)").Match(body);
        return m.Success && int.TryParse(m.Groups["v"].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;
    }

    private static void SaveCache()
    {
        if (string.IsNullOrEmpty(_cacheFilePath)) return;

        var sb = new StringBuilder(Math.Max(256, _entries.Count * 180));
        sb.AppendLine("{");
        sb.AppendLine($"  \"buildFingerprint\": \"{EscapeJson(_currentBuildFingerprint)}\",");
        sb.AppendLine($"  \"updatedAt\": \"{DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)}\",");
        sb.AppendLine("  \"entries\": {");

        var keys = new List<string>(_entries.Keys);
        keys.Sort(StringComparer.Ordinal);
        for (int i = 0; i < keys.Count; i++)
        {
            var e = _entries[keys[i]];
            string comma = i < keys.Count - 1 ? "," : "";
            sb.AppendLine(
                $"    \"{EscapeJson(keys[i])}\": {{ " +
                $"\"closure\": \"{EscapeJson(e.ClosureTypeName)}\", " +
                $"\"method\": \"{EscapeJson(e.MethodName)}\", " +
                $"\"ownerField\": \"{EscapeJson(e.OwnerFieldName)}\", " +
                $"\"fieldOffset\": {e.TargetFieldOffset.ToString(CultureInfo.InvariantCulture)}, " +
                $"\"rva\": \"{EscapeJson(e.RvaHex)}\", " +
                $"\"how\": \"{EscapeJson(e.How)}\", " +
                $"\"candidates\": {e.Candidates.ToString(CultureInfo.InvariantCulture)} }}{comma}");
        }

        sb.AppendLine("  }");
        sb.AppendLine("}");
        // 쓰는 도중 게임이 꺼져도 사전이 반쪽이 되지 않게 임시 파일에 쓰고 바꿔치기
        AtomicFile.WriteAllText(_cacheFilePath, sb.ToString());
        _cachedBuildFingerprint = _currentBuildFingerprint;
        _retranslating = false;
        _dirty = false;
    }

    private static string EscapeJson(string s) => LambdaNames.EscapeJson(s);

    private static string Unescape(string s) => LambdaNames.UnescapeJson(s);
}
