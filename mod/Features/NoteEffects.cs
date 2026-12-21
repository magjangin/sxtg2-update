using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppSixtarGate.Play;
using SixtarGateMod.Managers;

namespace SixtarGateMod.Features;

/// <summary>
/// sxtg2 [노트 속도 카오스] and [히든 / 페이드] on the renewal renderer. Visual only, judgement is untouched.
///
/// StartrailPatternRenderer.PositioningNote computes, per frame and note,
///   head = (headWeight - weight) * _scrollSpeed * _noteDistanceInterval   -> NoteObject.set_HeadPosition
///   tail = (tailWeight - weight) * _scrollSpeed * _noteDistanceInterval   -> NoteObject.set_NoteLength
/// and spawns a note once headWeight &lt;= weight + renderRange. Scaling head and tail by one factor changes a note's
/// fall speed while it still reaches 0 at its timing; renderRange is widened by 1/Min so slow notes don't pop in.
/// Hidden / Fade map head to a percentage of renderRange's height (judgement line 0, spawn edge 100) and fade the
/// note through a CanvasGroup. Long notes fade with their head while falling; PositioningNote then pins the head at 0
/// until the note ends, so from there on Hidden / FadeOut follow the tail (otherwise a held note is invisible).
/// </summary>
public static class NoteEffects
{
    private static StartrailPatternRenderer? _renderer;
    private static float _baseRenderRange;
    private static readonly Dictionary<IntPtr, float> NoteFactor = new();
    private static readonly Dictionary<int, float> LaneFactor = new();
    private static readonly Dictionary<IntPtr, int> NoteLane = new();
    private static readonly Dictionary<IntPtr, Cover> Covers = new();
    private static float _laneScale; // _scrollSpeed * _noteDistanceInterval, refreshed once per frame
    // 머리·길이 setter가 같은 노트에 연달아 불릴 때 사전 조회를 한 번으로 줄이는 직전 값. 레인별 모드는 풀 객체 포인터,
    // 노트별 모드는 노트 틱(풀 객체가 다른 노트로 재활용되면 달라짐)으로 비교한다(v2.6.5).
    private static IntPtr _lastNotePtr;
    private static float _lastNoteFactor = 1f;
    // 훅 예외는 게임 메서드로 새지 않게 가두고 첫 번만 경고(v2.7.5): 업데이트로 인터롭이 바뀌어도 판정·노트 그리기가 끊기지 않게.
    private static bool _hookErrorLogged;
    private static System.Random _random = new();

    [HarmonyPatch(typeof(StartrailPatternRenderer), nameof(StartrailPatternRenderer.Register))]
    public static class StartrailPatternRenderer_Register_Patch
    {
        public static void Postfix(StartrailPatternRenderer? __instance)
        {
            try
            {
                if (__instance == null) return;
                ModConfig.ReloadIfChanged();
                // 플레이 준비 시점(노트가 나오기 전)을 함께 쓴다: 커스텀 노트 스프라이트를 이때 올림
                CustomNoteSkin.PrepareForPlay();
                NoteFactor.Clear();
                LaneFactor.Clear();
                NoteLane.Clear();
                _lastNotePtr = IntPtr.Zero;
                _lastNoteFactor = 1f;
                RestoreAndClearCovers();
                _random = new System.Random();

                if (_renderer == null || _renderer.Pointer != __instance.Pointer)
                    _baseRenderRange = __instance.renderRange;
                _renderer = __instance;

                bool needHead = ModConfig.NoteSpeedChaos || ModConfig.AnyLaneCover;
                bool needLength = ModConfig.NoteSpeedChaos;
                if (needHead)
                    _laneScale = __instance._scrollSpeed * __instance._noteDistanceInterval;
                try { SetNotePatches(needHead, needLength); }
                catch (Exception ex) { Melon<Core>.Logger.Error($"[NoteEffects] NoteObject 위치 훅 부착/해제 실패: {ex.Message}"); }

                bool speedChaosActive = ModConfig.NoteSpeedChaos && _headPatchActive && _lengthPatchActive;
                float minSpeed = Math.Max(0.1f, ModConfig.NoteSpeedChaosMin);
                float range = speedChaosActive && minSpeed < 1f
                    ? _baseRenderRange / minSpeed
                    : _baseRenderRange;
                __instance.renderRange = range;

                if (_headPatchActive)
                    Melon<Core>.Logger.Msg(string.Create(CultureInfo.InvariantCulture,
                        $"[NoteEffects] SpeedChaos={speedChaosActive} ({ModConfig.NoteSpeedChaosMin}-{ModConfig.NoteSpeedChaosMax}, perLane={ModConfig.NoteSpeedChaosPerLane}), " +
                        $"Hidden={ModConfig.Hidden}%, FadeIn={ModConfig.FadeIn}, FadeOut={ModConfig.FadeOut}, 표시 범위 {_baseRenderRange:F2} -> {range:F2}"));
            }
            catch (Exception ex) { Core.WarnOnce(ref _hookErrorLogged, "[NoteEffects] 노트 효과 훅 실패(게임 노트 그리기대로)", ex); }
        }
    }

    /// <summary>Called once per frame: reads the renderer's scroll scale once instead of once per visible note.</summary>
    public static void OnFrame()
    {
        if (_headPatchActive && ModConfig.AnyLaneCover && _renderer != null)
            _laneScale = _renderer._scrollSpeed * _renderer._noteDistanceInterval;
    }

    public static void EndPlay()
    {
        try { SetNotePatches(false, false); }
        catch (Exception ex) { Core.DebugLog($"[NoteEffects] 동적 패치 해제 실패(무시): {ex.Message}"); }
        if (_renderer != null && _baseRenderRange > 0f)
        {
            try { _renderer.renderRange = _baseRenderRange; }
            catch (Exception) { } // 이미 파괴된 렌더러
        }
        NoteFactor.Clear();
        LaneFactor.Clear();
        NoteLane.Clear();
        _lastNotePtr = IntPtr.Zero;
        _lastNoteFactor = 1f;
        RestoreAndClearCovers();
        _renderer = null;
    }

    private static void RestoreAndClearCovers()
    {
        foreach (var c in Covers.Values)
        {
            if (c.Group != null && c.Alpha != 1f)
            {
                try { c.Group.alpha = 1f; }
                catch (Exception) { } // 씬 전환으로 이미 파괴된 CanvasGroup: 복원할 것이 없음
            }
        }
        Covers.Clear();
    }

    private static float Lerp(float min, float max) => min + (max - min) * (float)_random.NextDouble();

    // NoteObject._tickData의 네이티브 오프셋(처음 한 번 조회, 못 구하면 -1 → 인터롭 필드 읽기로 대체).
    // 인터롭 필드 읽기(note._tickData)는 호출마다 il2cpp_field_get_offset과 새 래퍼(GC 핸들 할당 + 종료자)를 만들어,
    // 노트별 속도 카오스에서는 보이는 노트마다 매 프레임 두 번(머리·길이 setter) 그 비용이 들었다.
    private static int _tickFieldOffset = int.MinValue;

    private static IntPtr TickPointer(NoteObject note, IntPtr notePtr)
    {
        if (_tickFieldOffset == int.MinValue)
        {
            int off = LambdaTranslator.GetIl2CppFieldOffset(typeof(NoteObject), "_tickData");
            // 객체 헤더(klass + monitor, 0x10) 뒤의 그럴듯한 범위만 믿는다. 아니면 인터롭 읽기로.
            _tickFieldOffset = off >= 0x10 && off < 0x1000 ? off : -1;
            if (_tickFieldOffset < 0)
                Melon<Core>.Logger.Warning("[NoteEffects] NoteObject._tickData 오프셋을 찾지 못해 느린 경로(인터롭 필드 읽기)로 동작");
        }
        if (_tickFieldOffset > 0)
            return notePtr != IntPtr.Zero ? System.Runtime.InteropServices.Marshal.ReadIntPtr(notePtr, _tickFieldOffset) : IntPtr.Zero;
        var tick = note._tickData;
        return tick is not null ? tick.Pointer : IntPtr.Zero;
    }

    private static float Factor(NoteObject note, IntPtr notePtr)
    {
        if (!ModConfig.NoteSpeedChaos) return 1f;
        float min = ModConfig.NoteSpeedChaosMin, max = ModConfig.NoteSpeedChaosMax;
        float result;
        IntPtr cacheKey;

        if (ModConfig.NoteSpeedChaosPerLane)
        {
            cacheKey = notePtr;
            if (cacheKey == _lastNotePtr) return _lastNoteFactor;
            // Notes are pooled per lane (one parent anchor per lane), so a NoteObject never changes lane: resolve
            // its lane anchor once instead of walking transform.parent every frame.
            if (!NoteLane.TryGetValue(notePtr, out int key))
            {
                var parent = note.transform?.parent;
                NoteLane[notePtr] = key = parent is not null ? parent.GetInstanceID() : 0;
            }
            if (!LaneFactor.TryGetValue(key, out float f)) LaneFactor[key] = f = Lerp(min, max);
            result = f;
        }
        else
        {
            // Pooled NoteObjects are reused for other notes: key by the note's tick, not by the object.
            // 직전 값 비교도 틱으로 한다. v2.6.4까지는 객체 포인터로 비교해, 노트가 드문 구간에서 방금 판정된 노트의
            // 풀 객체가 다음 노트로 다시 나오면(그 사이 다른 노트가 없으면) 이전 노트의 속도를 그대로 썼다.
            IntPtr tick = TickPointer(note, notePtr);
            cacheKey = tick != IntPtr.Zero ? tick : notePtr;
            if (cacheKey == _lastNotePtr) return _lastNoteFactor;
            if (!NoteFactor.TryGetValue(cacheKey, out float g)) NoteFactor[cacheKey] = g = Lerp(min, max);
            result = g;
        }
        _lastNotePtr = cacheKey;
        _lastNoteFactor = result;
        return result;
    }

    // The two NoteObject setter hooks run for every visible note every frame. Each IL2CPP Harmony detour costs a
    // trampoline plus a managed wrapper allocation, so they are only attached while a play actually uses
    // speed chaos / hidden / fade (no [HarmonyPatch] attribute: applied from SetNotePatches).
    private static bool _headPatchActive;
    private static bool _lengthPatchActive;
    private static bool _unsafeWarned;

    private static MethodBase? HeadSetter() => AccessTools.PropertySetter(typeof(NoteObject), nameof(NoteObject.HeadPosition));
    private static MethodBase? LengthSetter() => AccessTools.PropertySetter(typeof(NoteObject), nameof(NoteObject.NoteLength));

    /// <summary>Lets the boot-time ICF scan cover these two dynamic targets too (Core registers them before patching).</summary>
    public static void RegisterDynamicTargets()
    {
        PatchResilience.DynamicPatchTargets.Add(HeadSetter);
        PatchResilience.DynamicPatchTargets.Add(LengthSetter);
    }

    private static void SetNotePatches(bool needHead, bool needLength)
    {
        if (needHead == _headPatchActive && needLength == _lengthPatchActive) return;
        var harmony = Melon<Core>.Instance.HarmonyInstance;
        var head = HeadSetter();
        var length = LengthSetter();

        // 해제부터 먼저 처리해 한쪽 훅 부착이 실패하더라도 더 이상 필요 없는 훅이 남지 않게 한다.
        if (!needHead && _headPatchActive)
        {
            try { if (head != null) harmony.Unpatch(head, HarmonyPatchType.Prefix, harmony.Id); }
            catch (Exception ex) { Core.DebugLog($"[NoteEffects] HeadPosition 훅 해제 실패(무시): {ex.Message}"); }
            finally { _headPatchActive = false; }
        }
        if (!needLength && _lengthPatchActive)
        {
            try { if (length != null) harmony.Unpatch(length, HarmonyPatchType.Prefix, harmony.Id); }
            catch (Exception ex) { Core.DebugLog($"[NoteEffects] NoteLength 훅 해제 실패(무시): {ex.Message}"); }
            finally { _lengthPatchActive = false; }
        }

        bool attachHead = needHead && !_headPatchActive;
        bool attachLength = needLength && !_lengthPatchActive;
        if (attachHead)
            _headPatchActive = TryAttachNotePatch(harmony, head, typeof(NoteObject_SetHeadPosition_Patch), nameof(NoteObject_SetHeadPosition_Patch.Prefix), "HeadPosition");
        if (attachLength)
            _lengthPatchActive = TryAttachNotePatch(harmony, length, typeof(NoteObject_SetNoteLength_Patch), nameof(NoteObject_SetNoteLength_Patch.Prefix), "NoteLength");

        // 속도 카오스는 Head·Length 쌍방이 모두 붙어야 안전하다: 한쪽 부착이 실패하면 불필요한 나머지 훅도 즉시 해제한다.
        if (needLength && _lengthPatchActive && !_headPatchActive)
        {
            try { if (length != null) harmony.Unpatch(length, HarmonyPatchType.Prefix, harmony.Id); }
            catch (Exception ex) { Core.DebugLog($"[NoteEffects] 부분 부착 NoteLength 훅 해제 실패(무시): {ex.Message}"); }
            finally { _lengthPatchActive = false; }
        }
        else if (needHead && needLength && _headPatchActive && !_lengthPatchActive && !ModConfig.AnyLaneCover)
        {
            try { if (head != null) harmony.Unpatch(head, HarmonyPatchType.Prefix, harmony.Id); }
            catch (Exception ex) { Core.DebugLog($"[NoteEffects] 부분 부착 HeadPosition 훅 해제 실패(무시): {ex.Message}"); }
            finally { _headPatchActive = false; }
        }
        Core.DebugLog($"[NoteEffects] NoteObject 위치 훅 상태: Head={_headPatchActive}, Length={_lengthPatchActive}");
    }

    private static bool TryAttachNotePatch(HarmonyLib.Harmony harmony, MethodBase? target, Type patchType, string methodName, string label)
    {
        string reason = "대상 없음";
        if (target == null || !PatchResilience.IsSafeToPatchNow(target, out reason))
        {
            WarnUnsafeOnce($"[NoteEffects] {label} 훅을 붙일 수 없음: {reason}");
            return false;
        }

        string? broken = PatchPreflight.Check(patchType);
        if (broken == null)
        {
            var sigWarnings = new List<string>();
            broken = PatchSignatureCheck.Check(patchType, new MethodBase[] { target }, sigWarnings);
            foreach (var w in sigWarnings)
                Melon<Core>.Logger.Warning($"[NoteEffects] 시그니처 경고: {w}");
        }
        if (broken != null)
        {
            if (!_unsafeWarned)
            {
                _unsafeWarned = true;
                Melon<Core>.Logger.Error($"[NoteEffects] {label} 사전 검사(JIT·시그니처) 실패: {broken}");
            }
            return false;
        }

        harmony.Patch(target, prefix: new HarmonyMethod(patchType, methodName));
        return true;
    }

    private static void WarnUnsafeOnce(string msg)
    {
        if (_unsafeWarned) return;
        _unsafeWarned = true;
        Melon<Core>.Logger.Warning(msg);
    }

    public static class NoteObject_SetHeadPosition_Patch
    {
        public static void Prefix(NoteObject __instance, ref float value)
        {
            try
            {
                if (!PlayAssist.IsPlaying || __instance is null) return;
                // Pointer는 GC 핸들 조회(네이티브 호출)라 노트·프레임마다 한 번만 읽어 넘긴다(전에는 최대 4번).
                IntPtr ptr = __instance.Pointer;
                if (ModConfig.NoteSpeedChaos && _lengthPatchActive) value *= Factor(__instance, ptr);
                ApplyLaneCover(__instance, ptr, value);
            }
            catch (Exception ex) { Core.WarnOnce(ref _hookErrorLogged, "[NoteEffects] 노트 효과 훅 실패(게임 노트 그리기대로)", ex); }
        }
    }

    public static class NoteObject_SetNoteLength_Patch
    {
        public static void Prefix(NoteObject __instance, ref float value)
        {
            try
            {
                if (PlayAssist.IsPlaying && __instance is not null && ModConfig.NoteSpeedChaos && _headPatchActive)
                    value *= Factor(__instance, __instance.Pointer);
            }
            catch (Exception ex) { Core.WarnOnce(ref _hookErrorLogged, "[NoteEffects] 노트 효과 훅 실패(게임 노트 그리기대로)", ex); }
        }
    }

    private sealed class Cover
    {
        public CanvasGroup Group = null!; // cleared with Covers on every Register (pooled notes live for one play)
        public float Alpha = -1f;
        public RectTransform? Tail; // resolved the first time the head reaches the judgement line
        public bool TailResolved;

        /// <summary>
        /// 머리가 판정선에 있을 때의 꼬리 위치. set_NoteLength가 tailImage.y = 꼬리 - 머리(머리 0이면 꼬리 그대로)로 쓴 값이라
        /// 한 프레임 전 것이다. 단타는 0. 레인 가림만 쓸 때 NoteLength 훅을 새로 붙이지 않으려고 여기서 읽는다(v2.4.5 원칙).
        /// </summary>
        public float ReadTail(NoteObject note)
        {
            if (!TailResolved)
            {
                TailResolved = true;
                Tail = note.tailImage;
            }
            return Tail is null ? 0f : Tail.anchoredPosition.y;
        }
    }

    private static void ApplyLaneCover(NoteObject note, IntPtr notePtr, float head)
    {
        bool active = ModConfig.AnyLaneCover;
        // 속도 카오스만 쓰는 플레이: 가린 노트가 하나도 없으면 노트·프레임마다 사전 조회도 하지 않음
        if (!active && Covers.Count == 0) return;

        Cover? cover = null;
        if (!Covers.TryGetValue(notePtr, out cover))
        {
            if (!active) return; // never touched, nothing to restore
            var go = note.gameObject;
            var group = go.GetComponent<CanvasGroup>();
            if (group == null) group = go.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            Covers[notePtr] = cover = new Cover { Group = group };
        }

        float alpha = 1f;
        if (active)
        {
            float fullRange = _baseRenderRange * _laneScale;
            // 머리가 판정선에 붙었고 사라지는 효과(Hidden/FadeOut)가 켜진 노트만 꼬리를 읽는다(FadeIn 전용·내려오는 노트는 추가 IL2CPP 호출 없음)
            float tail = head <= 0f && (ModConfig.Hidden > 0f || ModConfig.FadeOut) ? cover.ReadTail(note) : 0f;
            alpha = tail > 0f
                ? NoteCoverMath.ComputeHeldAlpha(
                    head,
                    tail,
                    fullRange,
                    ModConfig.Hidden,
                    ModConfig.LaneCoverSoftness,
                    ModConfig.FadeIn,
                    ModConfig.FadeInStart,
                    ModConfig.FadeInLength,
                    ModConfig.FadeOut,
                    ModConfig.FadeOutStart,
                    ModConfig.FadeOutLength)
                : NoteCoverMath.ComputeAlpha(
                    head,
                    fullRange,
                    ModConfig.Hidden,
                    ModConfig.LaneCoverSoftness,
                    ModConfig.FadeIn,
                    ModConfig.FadeInStart,
                    ModConfig.FadeInLength,
                    ModConfig.FadeOut,
                    ModConfig.FadeOutStart,
                    ModConfig.FadeOutLength);
        }

        if (cover.Alpha == alpha) return; // most notes sit fully visible or fully hidden: skip the IL2CPP call
        cover.Group.alpha = alpha;
        cover.Alpha = alpha;
    }
}
