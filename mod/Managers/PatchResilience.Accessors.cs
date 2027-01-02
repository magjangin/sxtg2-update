using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.InteropServices;
using HarmonyLib;
using Il2CppInterop.Common;
using Il2CppInterop.Runtime.InteropTypes;
using MelonLoader;

namespace SixtarGateMod.Managers;

public static partial class PatchResilience
{
    /// <summary>
    /// Reads the native function pointer (Il2CppMethodInfo::methodPointer) for an Il2CppInterop generated method.
    /// Returns IntPtr.Zero when the method has not been initialized yet or is not an IL2CPP method.
    /// </summary>
    public static IntPtr GetNativeCodePointer(MethodBase method)
    {
        try
        {
            var field = Il2CppInteropUtils.GetIl2CppMethodInfoPointerFieldForGeneratedMethod(method);
            if (field == null) return IntPtr.Zero;
            if (field.GetValue(null) is not IntPtr methodInfoPtr || methodInfoPtr == IntPtr.Zero)
                return IntPtr.Zero;
            return Marshal.ReadIntPtr(methodInfoPtr);
        }
        catch
        {
            return IntPtr.Zero;
        }
    }

    /// <summary>
    /// Detects 1-to-3 byte x64 trivial stubs that MSVC /OPT:ICF folds across thousands of unrelated IL2CPP methods:
    ///   C3          -> ret               (empty void method)
    ///   C2 00 00    -> ret 0             (empty void method, 0x450BA0 ICF=5192 in Build 26218612)
    ///   32 C0 C3    -> xor al, al; ret   (constant return false, 0x46CC00 ICF=2817 in Build 26218612)
    ///   33 C0 C3    -> xor eax, eax; ret (constant return 0 / null)
    ///   B0 01 C3    -> mov al, 1; ret    (constant return true, 0x457740 ICF=1037 in Build 26218612)
    /// </summary>
    public static unsafe bool IsTrivialNativeStub(IntPtr codePtr, out string description)
    {
        description = "";
        if (codePtr == IntPtr.Zero) return false;
        try
        {
            // 패턴 판정은 순수 함수(X64Decoder.IsTrivialStub, 단위 테스트)로. 여기서는 읽을 수 있는 바이트만 넘긴다.
            int readable = LambdaTranslator.SafeReadableBytes(codePtr, 8);
            if (readable <= 0) return false;
            return X64Decoder.IsTrivialStub(new ReadOnlySpan<byte>((void*)codePtr, Math.Min(readable, 8)), out description);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Resolves a method on <paramref name="type"/> trying each candidate name in order (for game methods with typos
    /// that may be fixed in a future update). Falls back to unambiguous name match if parameter types shifted.
    /// </summary>
    public static MethodInfo? ResolveMethod(Type type, Type[]? paramTypes, params string[] candidateNames)
    {
        if (type == null || candidateNames == null || candidateNames.Length == 0) return null;
        foreach (string name in candidateNames)
        {
            try
            {
                if (paramTypes != null)
                {
                    var exact = AccessTools.Method(type, name, paramTypes);
                    if (exact != null) return exact;
                }
                else
                {
                    var same = PatchSignatureCheck.SameNameMethods(type, name);
                    if (same.Count == 1) return same[0];
                }
            }
            catch (AmbiguousMatchException)
            {
                // 업데이트로 같은 이름의 오버로드가 생김(AccessTools.Method 경유). 아래 이름·개수 대조로 넘어가고,
                // 여러 개면 고르지 않는다(엉뚱한 오버로드를 패치하지 않도록).
            }
        }

        // Fallback if parameter types changed slightly in an update: match by name and parameter count.
        // 이 경로로 찾았다면 시그니처가 바뀐 것이므로 로그로 남긴다(PatchSignatureCheck가 인자 형식을 다시 대조함).
        foreach (string name in candidateNames)
        {
            MethodInfo? singleMatch = null;
            int matches = 0;
            foreach (var m in PatchSignatureCheck.SameNameMethods(type, name))
            {
                if (paramTypes != null && m.GetParameters().Length != paramTypes.Length) continue;
                singleMatch = m;
                matches++;
            }
            if (matches == 1)
            {
                LogResolveWarning(countsAsFallback: true, message: $"'{type.Name}.{name}': 정확한 시그니처로 못 찾아 이름·인자 개수로 대체함 " +
                                  $"({string.Join(", ", Array.ConvertAll(singleMatch!.GetParameters(), p => p.ParameterType.Name))}). 게임 업데이트로 시그니처가 바뀌었을 수 있음");
                return singleMatch;
            }
            if (matches > 1)
                LogResolveWarning($"'{type.Name}.{name}': 같은 이름 후보가 {matches}개라 고르지 않음(업데이트로 오버로드가 생김) — 인자 형식을 지정해야 함");
        }

        return null;
    }

    public static MethodInfo? ResolveMethod(Type type, params string[] candidateNames)
        => ResolveMethod(type, null, candidateNames);

    /// <summary>Harmony가 TargetMethod를 다시 불러도 같은 경고를 두 번 찍지 않는다.</summary>
    private static readonly HashSet<string> ResolveWarned = new(StringComparer.Ordinal);

    private static void LogResolveWarning(string message, bool countsAsFallback = false)
    {
        if (!ResolveWarned.Add(message)) return;
        if (countsAsFallback) FallbackResolved++;
        try
        {
            Melon<Core>.Logger.Warning($"[Harmony/Resolve] {message}");
        }
        catch (Exception)
        {
            // 오프라인 sigcheck 등 MelonLoader 런타임이 없는 환경에서는 경고 출력만 건너뛰고 대체 해석 결과는 유지한다.
        }
    }

    public static MethodInfo? ResolvePropertySetter(Type type, params string[] candidateNames)
    {
        if (type == null || candidateNames == null || candidateNames.Length == 0) return null;
        foreach (string name in candidateNames)
        {
            try
            {
                var setter = AccessTools.PropertySetter(type, name);
                if (setter != null) return setter;
            }
            catch (AmbiguousMatchException)
            {
                LogResolveWarning($"'{type.Name}.{name}': 같은 이름의 속성이 여럿이라 setter를 고르지 않음(게임 업데이트 확인 필요)");
            }
        }
        return null;
    }

    /// <summary>
    /// 패치가 읽는 캡처 필드(<paramref name="requiredClosureMembers"/>, 예: "track", "args")가 있는 클로저의 람다만 후보로 삼는다.
    /// 같은 시그니처 람다가 다른 클로저에 생겨도 헷갈리지 않음.
    /// </summary>
    public static MethodInfo? FindClosureMethodCapturing(
        Type outerType, string methodPrefix, string[] requiredClosureMembers, params Type[] paramTypes)
    {
        string paramSig = string.Join(",", Array.ConvertAll(paramTypes, p => p.Name));
        string key = $"{outerType.FullName ?? outerType.Name}:{methodPrefix}({paramSig})#0:*{CaptureSuffix(requiredClosureMembers)}";
        return LambdaTranslator.TranslateClosureMethod(
            key, outerType, methodPrefix, paramTypes, 0, null, requiredClosureMembers);
    }

    private static string CaptureSuffix(string[]? members)
        => members is { Length: > 0 } ? "|" + string.Join(",", members) : "";

    /// <summary>
    /// Finds a closure callback method and compiles a fast getter for its outer class reference (__4__this).
    /// When <paramref name="accessedOwnerFieldName"/> is supplied, the translator inspects the x64 native body of
    /// candidate lambdas against the IL2CPP field offset on <typeparamref name="TOwner"/> so lambda order changes
    /// across game updates never confuse same-signature callbacks (e.g. jacketFull vs trackThumbnail).
    /// Lambdas that cannot reach a <typeparamref name="TOwner"/> (static <c>&lt;&gt;c</c> lambdas) are not candidates.
    /// </summary>
    public static MethodInfo? FindClosureCallback<TOwner>(
        Type outerType,
        string methodPrefix,
        Type paramType,
        out Func<Il2CppObjectBase, TOwner?>? getOwner,
        int matchIndex = 0,
        string? accessedOwnerFieldName = null,
        string[]? requiredClosureMembers = null)
        where TOwner : class
    {
        string key = $"{outerType.FullName ?? outerType.Name}:{methodPrefix}({paramType.Name})#{matchIndex}:{accessedOwnerFieldName ?? "*"}{CaptureSuffix(requiredClosureMembers)}";
        return LambdaTranslator.TranslateClosureCallback(
            key, outerType, methodPrefix, paramType, out getOwner, matchIndex, accessedOwnerFieldName, requiredClosureMembers);
    }

    /// <summary>
    /// Finds a method inside a known closure type by prefix and parameter types, through <see cref="LambdaTranslator"/>
    /// (cached in the lambda map with its RVA like every other lambda). Exact parameter types win over assignable ones;
    /// if several still match, the lowest lambda number is used and a warning names them.
    /// </summary>
    public static MethodInfo? FindMethodInType(Type type, string methodPrefix, params Type[] paramTypes)
    {
        string paramSig = string.Join(",", Array.ConvertAll(paramTypes, p => p.Name));
        // 클로저 형식 이름(…DisplayClass54_0)은 업데이트로 바뀌므로 키에는 바깥 형식만 쓴다
        string outer = type.DeclaringType?.FullName ?? type.FullName ?? type.Name;
        string key = $"{outer}:in-closure:{methodPrefix}({paramSig})";
        return LambdaTranslator.TranslateMethodInType(key, type, methodPrefix, paramTypes);
    }

    /// <summary>
    /// Finds the MoveNext() method of a compiler-generated coroutine state machine nested in <paramref name="outerType"/>
    /// (e.g. "_WaitUpdateCheck_d__") via <see cref="LambdaTranslator"/> without hardcoding the state machine's ordinal number.
    /// </summary>
    public static MethodInfo? FindCoroutineMoveNext(
        Type outerType,
        string coroutinePrefix,
        out Func<Il2CppObjectBase, int>? getState,
        out Action<Il2CppObjectBase, int>? setState)
    {
        string key = $"{outerType.FullName ?? outerType.Name}:{coroutinePrefix}.MoveNext";
        return LambdaTranslator.TranslateCoroutineMoveNext(key, outerType, coroutinePrefix, out getState, out setState);
    }

    /// <summary>
    /// Finds a property on <paramref name="targetType"/> by preferred names first, falling back to a unique property
    /// assignable to <paramref name="propertyType"/> if a field was renamed in a game update.
    /// </summary>
    public static PropertyInfo? FindProperty(Type targetType, Type propertyType, params string[] preferredNames)
        => FindPropertyCore(targetType, propertyType, requireSetter: false, preferredNames);

    private static PropertyInfo? FindPropertyCore(Type targetType, Type valueType, bool requireSetter, params string[] preferredNames)
    {
        bool Matches(PropertyInfo p) => p.GetIndexParameters().Length == 0 && (requireSetter
            ? p.SetMethod != null && p.PropertyType.IsAssignableFrom(valueType)
            : p.GetMethod != null && valueType.IsAssignableFrom(p.PropertyType));

        for (Type? t = targetType; t != null && t != typeof(Il2CppObjectBase) && t != typeof(object); t = t.BaseType)
        {
            foreach (string name in preferredNames)
            {
                PropertyInfo? p;
                try
                {
                    p = t.GetProperty(name, InstanceDeclared)
                        ?? t.GetProperty($"_{name}_k__BackingField", InstanceDeclared);
                }
                catch (AmbiguousMatchException)
                {
                    LogResolveWarning($"'{targetType.Name}.{name}': 같은 이름의 속성이 여럿이라 형식 기반 탐색으로 건너뜀");
                    continue;
                }
                if (p != null && Matches(p))
                    return p;
            }
        }

        PropertyInfo? singleMatch = FindUniqueByType(targetType, valueType, requireSetter);
        if (singleMatch != null)
        {
            if (preferredNames is { Length: > 0 })
                LogResolveWarning($"'{targetType.Name}': 요청 속성({string.Join("/", preferredNames)})을 못 찾아 형식이 유일하게 맞는 '{singleMatch.Name}'으로 대체함", countsAsFallback: true);
        }
        return singleMatch;
    }

    /// <summary>형식이 맞는 속성이 상속 사슬 전체에 하나뿐이면 그것(없거나 여럿이면 null). 같은 이름은 가장 파생된 것만 센다.</summary>
    private static PropertyInfo? FindUniqueByType(Type targetType, Type valueType, bool requireSetter)
    {
        PropertyInfo? match = null;
        var seenPropNames = new HashSet<string>(StringComparer.Ordinal);
        for (Type? t = targetType; t != null && t != typeof(Il2CppObjectBase) && t != typeof(object); t = t.BaseType)
        {
            foreach (var p in t.GetProperties(InstanceDeclared))
            {
                if (p.GetIndexParameters().Length > 0 || BasePropertyNames.Contains(p.Name) || !seenPropNames.Add(p.Name)) continue;
                if ((requireSetter ? p.SetMethod : p.GetMethod) == null) continue;
                bool compatible = p.PropertyType == valueType || (valueType != typeof(Il2CppObjectBase) &&
                    (requireSetter ? p.PropertyType.IsAssignableFrom(valueType) : valueType.IsAssignableFrom(p.PropertyType)));
                if (!compatible) continue;
                if (match != null) return null;
                match = p;
            }
        }
        return match;
    }

    /// <summary>
    /// Compiles a zero-reflection reference-type getter: (Il2CppObjectBase inst) =&gt; (T)((TargetType)inst).Prop.
    /// </summary>
    public static Func<Il2CppObjectBase, T?>? CreateGetter<T>(Type targetType, params string[] preferredNames)
        where T : class
    {
        var prop = FindProperty(targetType, typeof(T), preferredNames);
        if (prop?.GetMethod == null) return null;
        return GetOrCompileGetter(targetType, prop, castResult: true, inst => prop.GetValue(inst) as T);
    }

    /// <summary>
    /// Compiles a zero-reflection value-type getter: (Il2CppObjectBase inst) =&gt; ((TargetType)inst).Prop.
    /// </summary>
    public static Func<Il2CppObjectBase, T>? CreateValueGetter<T>(Type targetType, params string[] preferredNames)
        where T : struct
    {
        var prop = FindProperty(targetType, typeof(T), preferredNames);
        if (prop?.GetMethod == null) return null;
        return GetOrCompileGetter(targetType, prop, castResult: false, inst => (T)prop.GetValue(inst)!);
    }

    private static Func<Il2CppObjectBase, T> GetOrCompileGetter<T>(
        Type targetType, PropertyInfo prop, bool castResult, Func<Il2CppObjectBase, T> fallback)
    {
        var key = (targetType, (MemberInfo)prop, typeof(T));
        if (GetterCache.TryGetValue(key, out var cached))
            return (Func<Il2CppObjectBase, T>)cached;

        Func<Il2CppObjectBase, T> compiled;
        try
        {
            var instParam = Expression.Parameter(typeof(Il2CppObjectBase), "inst");
            var castInst = Expression.Convert(instParam, targetType);
            Expression body = Expression.Property(castInst, prop);
            if (castResult) body = Expression.Convert(body, typeof(T));
            compiled = Expression.Lambda<Func<Il2CppObjectBase, T>>(body, instParam).Compile();
        }
        catch
        {
            compiled = fallback;
        }
        GetterCache[key] = compiled;
        return compiled;
    }

    /// <summary>
    /// Compiles a zero-reflection property setter: (Il2CppObjectBase inst, T val) =&gt; ((TargetType)inst).Prop = val.
    /// Checks both normal property names and Il2CppInterop auto-property backing fields (_Name_k__BackingField),
    /// falling back to a unique writable property of type <typeparamref name="T"/>.
    /// </summary>
    public static Action<Il2CppObjectBase, T>? CreateSetter<T>(Type targetType, params string[] preferredNames)
    {
        var prop = FindPropertyCore(targetType, typeof(T), requireSetter: true, preferredNames);
        if (prop?.SetMethod == null) return null;
        var key = (targetType, (MemberInfo)prop, typeof(T));
        if (SetterCache.TryGetValue(key, out var cached))
            return (Action<Il2CppObjectBase, T>)cached;

        var compiled = CompilePropertySetter<T>(targetType, prop);
        SetterCache[key] = compiled;
        return compiled;
    }

    private static Action<Il2CppObjectBase, T> CompilePropertySetter<T>(Type targetType, PropertyInfo prop)
    {
        try
        {
            var instParam = Expression.Parameter(typeof(Il2CppObjectBase), "inst");
            var valParam = Expression.Parameter(typeof(T), "val");
            var castInst = Expression.Convert(instParam, targetType);
            var propAccess = Expression.Property(castInst, prop);
            var assign = Expression.Assign(propAccess, Expression.Convert(valParam, prop.PropertyType));
            return Expression.Lambda<Action<Il2CppObjectBase, T>>(assign, instParam, valParam).Compile();
        }
        catch
        {
            return (inst, val) => prop.SetValue(inst, val);
        }
    }

    /// <summary>
    /// Compiles a zero-reflection single-argument instance method call: (Il2CppObjectBase inst, TArg arg) =&gt; ((TargetType)inst).Method(arg).
    /// </summary>
    public static Action<Il2CppObjectBase, TArg>? CreateAction<TArg>(Type targetType, MethodInfo method)
    {
        var key = (targetType, method, typeof(TArg));
        if (ActionCache.TryGetValue(key, out var cached))
            return (Action<Il2CppObjectBase, TArg>)cached;

        var compiled = CompileSingleArgAction<TArg>(targetType, method);
        ActionCache[key] = compiled;
        return compiled;
    }

    private static Action<Il2CppObjectBase, TArg> CompileSingleArgAction<TArg>(Type targetType, MethodInfo method)
    {
        try
        {
            var ps = method.GetParameters();
            var instParam = Expression.Parameter(typeof(Il2CppObjectBase), "inst");
            var argParam = Expression.Parameter(typeof(TArg), "arg");
            var castInst = Expression.Convert(instParam, targetType);
            Expression argExpr = ps.Length == 1 && ps[0].ParameterType != typeof(TArg)
                ? Expression.Convert(argParam, ps[0].ParameterType)
                : argParam;
            var call = Expression.Call(castInst, method, argExpr);
            return Expression.Lambda<Action<Il2CppObjectBase, TArg>>(call, instParam, argParam).Compile();
        }
        catch
        {
            return (inst, arg) => method.Invoke(inst, new object?[] { arg });
        }
    }

    /// <summary>
    /// Compiles a fast property-by-property cloner for an IL2CPP class type so any new fields added to a data model
    /// in future game updates are automatically copied from the template object.
    /// </summary>
    public static Action<T, T> CreatePropertyCloner<T>(params string[] excludeNames) where T : class
    {
        var excluded = excludeNames.Length > 0 ? new HashSet<string>(excludeNames, StringComparer.Ordinal) : null;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var entries = new List<(string Name, Action<T, T> Copy)>();
        for (Type? t = typeof(T); t != null && t != typeof(Il2CppObjectBase) && t != typeof(object); t = t.BaseType)
        {
            foreach (var prop in t.GetProperties(InstanceDeclared))
            {
                if (!seen.Add(prop.Name) || BasePropertyNames.Contains(prop.Name)) continue;
                if (excluded != null && excluded.Contains(prop.Name)) continue;
                if (prop.GetMethod == null || prop.SetMethod == null || prop.GetIndexParameters().Length > 0) continue;

                if (TryCompilePropertyCopy<T>(prop, out var copy))
                    entries.Add((prop.Name, copy!));
            }
        }

        var copyArray = entries.ToArray();
        return (src, dst) =>
        {
            if (src == null || dst == null) return;
            for (int i = 0; i < copyArray.Length; i++)
            {
                try { copyArray[i].Copy(src, dst); }
                catch (Exception ex) { Core.DebugLog($"[PropertyCloner] 속성 '{copyArray[i].Name}' 복제 실패(건너뜀): {ex.Message}"); }
            }
        };
    }

    private static bool TryCompilePropertyCopy<T>(PropertyInfo prop, out Action<T, T>? copy) where T : class
    {
        try
        {
            var srcParam = Expression.Parameter(typeof(T), "src");
            var dstParam = Expression.Parameter(typeof(T), "dst");
            var assign = Expression.Assign(Expression.Property(dstParam, prop), Expression.Property(srcParam, prop));
            copy = Expression.Lambda<Action<T, T>>(assign, srcParam, dstParam).Compile();
            return true;
        }
        catch
        {
            // Ignore properties that cannot be assigned directly.
            copy = null;
            return false;
        }
    }
}
