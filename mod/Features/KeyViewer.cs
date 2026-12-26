using System;
using System.Runtime.CompilerServices;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
using SixtarGateMod.Managers;

namespace SixtarGateMod.Features;

/// <summary>
/// sxtg2 key viewer, drawn on the uGUI Overlay (IMGUI is stripped in this build). Pressed state comes from JudgeProcessor.SetPressedState (PlayAssist.LanePressed),
/// key labels from the game's own InputSystem bindings (the renewal InputListenerForUnityNewInputSystem._sixtarInputAction, falling back to lane names).
/// Display order keeps sxtg2's layout with GATE in the middle.
/// </summary>
public static class KeyViewer
{
    // SixtarGate.Play.LaneIndex values: LL 0, L 1, R 2, RR 3, Gate 4, LT 5, RT 6.
    private static readonly int[] SolarOrder = { 5, 0, 1, 4, 2, 3, 6 };
    private static readonly int[] LunarOrder = { 0, 1, 4, 2, 3 };
    private const int GateLane = 4;

    private static readonly string[] Labels = new string[7];
    private static readonly KeyGlow[] Glow = new KeyGlow[7];
    private static bool _bound;

    public static void ResetBindings()
    {
        _bound = false;
        _bindAttempts = 0;
        _frame = 0;
        Array.Clear(Labels, 0, Labels.Length);
        for (int i = 0; i < Glow.Length; i++) Glow[i].Reset();
    }

    private static bool _bindingsLogged;

    private static readonly Color BorderUp = Overlay.Rgba(1f, 1f, 1f, 0.35f), BorderDown = Overlay.Rgba(1f, 1f, 1f, 0.95f);
    private static readonly Color TextUp = Overlay.Rgba(1f, 1f, 1f, 0.9f), TextDown = Overlay.Rgba(0.05f, 0.05f, 0.05f, 1f);

    public static void Draw()
    {
        if (!ModConfig.EnableKeyViewer || !PlayAssist.IsPlaying) return;
        // The input module may be wired a little after the judge starts: retry for ~2 s, every 10th frame.
        if (!_bound && _frame++ % 10 == 0) TryBindLabels();

        int[] order = Core.CurrentPlayStyleIsLunar ? LunarOrder : SolarOrder;
        const float size = 44f, gap = 6f;
        float total = order.Length * size + (order.Length - 1) * gap;
        float x0 = (Overlay.ScreenWidth - total) / 2f;
        float y = Overlay.ScreenHeight - 56f - size;
        double now = HudMotion.Now();

        for (int i = 0; i < order.Length; i++)
        {
            int lane = order[i];
            var box = new Box(x0 + i * (size + gap), y, size, size);
            bool pressed = PlayAssist.LanePressed[lane];
            Color down = lane == GateLane ? ModConfig.KeyViewerGatePressedColor : ModConfig.KeyViewerPressedColor;

            Overlay.Rect(box, KeyColor(ModConfig.KeyViewerNormalColor, down, Glow[lane].Step(pressed, now)));
            DrawBorder(box, pressed ? BorderDown : BorderUp);
            Overlay.Label(box, Labels[lane] ?? "-", pressed ? TextDown : TextUp, 15, TextAnchor.MiddleCenter, outline: false);
        }
    }

    /// <summary>누르는 동안은 눌린 색, 떼면 잠깐 남은 빛이 빠지며 평소 색으로.</summary>
    private static Color KeyColor(Color normal, Color pressed, int step) => Overlay.Rgba(
        HudMotion.KeyMix(normal.r, pressed.r, step), HudMotion.KeyMix(normal.g, pressed.g, step),
        HudMotion.KeyMix(normal.b, pressed.b, step), HudMotion.KeyMix(normal.a, pressed.a, step));

    private static readonly string[] LaneNames = { "LL", "L", "R", "RR", "GATE", "LT", "RT" };
    private static int _bindAttempts, _frame;

    private static void TryBindLabels()
    {
        try
        {
            // Renewal play scene: SixtarGlobal.InputListener를 먼저 확인해 씬 전체 FindObjectOfType 비용을 줄인다.
            // 파괴된 MonoBehaviour 래퍼에 C# ?? 연산자를 쓰면 생존한 것으로 오판하므로 Unity == null로 확인한다.
            var listener = Il2CppSixtarGate.SixtarGlobal.InputListener?.TryCast<Il2CppSixtarGate.InputListenerForUnityNewInputSystem>();
            if (listener == null)
                listener = UnityEngine.Object.FindObjectOfType<Il2CppSixtarGate.InputListenerForUnityNewInputSystem>();
            var renewal = listener != null ? listener._sixtarInputAction : null;
            if (renewal != null)
            {
                InputAction?[] actions = ReadSixtarInputActions(renewal);
                int count = Math.Min(actions.Length, Labels.Length);
                for (int i = 0; i < count; i++) Labels[i] = Label(actions[i]);
                for (int i = count; i < Labels.Length; i++) Labels[i] = "-";
                _bound = true;
                Melon<Core>.Logger.Msg($"[KeyViewer] 키 이름: {string.Join(" ", Labels)} (SixtarInputAction)");
                LogBindingsOnce(actions);
                return;
            }

            if (++_bindAttempts < 12) return; // ~2 s, then fall back to lane names
            Array.Copy(LaneNames, Labels, Labels.Length);
            _bound = true;
            Melon<Core>.Logger.Warning("[KeyViewer] 키 바인딩을 찾지 못함 (SixtarInputAction), 레인 이름으로 표시");
        }
        catch (Exception ex)
        {
            Melon<Core>.Logger.Warning($"[KeyViewer] 키 바인딩 읽기 실패: {ex.Message}");
            for (int i = 0; i < Labels.Length; i++) Labels[i] ??= "-";
            _bound = true;
        }
    }

    // NoInlining: 게임 업데이트로 SixtarInputAction의 필드명이 바뀌더라도 TryBindLabels의 catch가 MissingFieldException을 잡도록 격리한다.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static InputAction?[] ReadSixtarInputActions(Il2Cpp.SixtarInputAction renewal) => new InputAction?[]
    {
        renewal.m_PlayAction_LaneLL,
        renewal.m_PlayAction_LaneL,
        renewal.m_PlayAction_LaneR,
        renewal.m_PlayAction_LaneRR,
        renewal.m_PlayAction_LaneGate,
        renewal.m_PlayAction_LaneLT,
        renewal.m_PlayAction_LaneRT,
    };

    // 키뷰어는 첫 바인딩만 보여 주므로, 레인마다 걸린 바인딩 전체(" | "로 구분)를 게임 실행당 한 번 남긴다.
    private static void LogBindingsOnce(InputAction?[] actions)
    {
        if (_bindingsLogged || actions == null) return;
        _bindingsLogged = true;
        var parts = new string[actions.Length];
        for (int i = 0; i < actions.Length; i++)
            parts[i] = $"{LaneNames[i]}='{FullBinding(actions[i])}'";
        Melon<Core>.Logger.Msg($"[KeyViewer] 레인 바인딩 전체: {string.Join(", ", parts)}");
    }

    private static string FullBinding(InputAction? action)
    {
        if (action == null) return "-";
        try { return InputActionRebindingExtensions.GetBindingDisplayString(action, (InputBinding.DisplayStringOptions)0, null) ?? ""; }
        catch (Exception) { return "?"; } // 바인딩 표시 문자열 조회 실패 시 물음표로 대체
    }

    // 축약 규칙은 순수 모듈 KeyLabel(단위 테스트)에: 긴/짧은 표시 이름 모두, 넘패드 "N4", 문자 요소 단위 자르기.
    private static string Label(InputAction? action)
        => action == null ? "-" : KeyLabel.Shorten(FullBinding(action));

    private static void DrawBorder(Box b, Color c)
    {
        Overlay.Rect(new Box(b.X, b.Y, b.W, 1.5f), c);
        Overlay.Rect(new Box(b.X, b.YMax - 1.5f, b.W, 1.5f), c);
        Overlay.Rect(new Box(b.X, b.Y, 1.5f, b.H), c);
        Overlay.Rect(new Box(b.XMax - 1.5f, b.Y, 1.5f, b.H), c);
    }
}
