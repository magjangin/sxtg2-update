using System;
using System.Collections.Generic;
using System.Threading;
using MelonLoader;

namespace SixtarGateMod.Managers;

/// <summary>
/// 작업 스레드에서도 쓸 수 있는 로그. <see cref="RunCaptured"/> 안에서 남긴 로그는 버퍼에 모아 두었다가
/// 메인 스레드에서 <see cref="Flush"/>로 출력하고, 그 밖에서는 바로 MelonLoader 로그로 보낸다.
/// 부팅 때 hwa 스캔을 Harmony 적용과 겹쳐 돌리면서(2026-11-15) 생김: 작업 스레드가 MelonLogger를 직접 부르면
/// 메인 스레드 로그 사이에 끼어 순서가 섞이고, 로거가 스레드 안전한지도 보장되지 않는다.
/// v2.9.2: <c>[ThreadStatic]</c> 대신 <see cref="AsyncLocal{T}"/> + 락 보호 버퍼를 써서, <see cref="RunCaptured"/> 안에서
/// <c>Parallel.For</c> 같은 워커 스레드가 남기는 로그도 누락·동시 호출 없이 함께 캡처한다.
/// </summary>
internal static class ModLog
{
    internal enum Level { Debug, Msg, Warning, Error }

    internal readonly record struct Entry(Level Level, string Message);

    private sealed class CaptureBuffer
    {
        private readonly object _gate = new();
        private readonly List<Entry> _items = new();

        public void Add(Entry entry)
        {
            lock (_gate) _items.Add(entry);
        }

        public List<Entry> Snapshot()
        {
            lock (_gate) return new List<Entry>(_items);
        }
    }

    private static readonly AsyncLocal<CaptureBuffer?> _capture = new();

    /// <summary>DebugLog=1일 때만 출력(출력 시점의 설정으로 판단).</summary>
    public static void Debug(string message) => Write(Level.Debug, message);

    /// <summary>
    /// 지금 DebugLog가 켜져 있는지. 곡·파일마다 긴 디버그 문자열을 보간해 만드는 곳은 이 값으로 먼저 걸러 할당을 없앤다
    /// (<see cref="Debug"/>는 출력 시점에 버리므로, 걸러도 켜진 경우의 출력은 같다).
    /// </summary>
    public static bool DebugEnabled => ModConfig.DebugLog;
    public static void Msg(string message) => Write(Level.Msg, message);
    public static void Warning(string message) => Write(Level.Warning, message);
    public static void Error(string message) => Write(Level.Error, message);

    /// <summary>현재 실행 컨텍스트(하위 Parallel/Task 워커 포함)에서 <paramref name="work"/>를 돌리며 그동안의 로그를 모아 돌려준다.</summary>
    public static List<Entry> RunCaptured(Action work)
    {
        if (work == null) return new List<Entry>();
        var previous = _capture.Value;
        var buffer = new CaptureBuffer();
        _capture.Value = buffer;
        try { work(); }
        catch (Exception ex)
        {
            buffer.Add(new Entry(Level.Error, $"작업 스레드 예외: {ex.GetBaseException()}"));
        }
        finally { _capture.Value = previous; }
        return buffer.Snapshot();
    }

    /// <summary>모아 둔 로그를 출력한다(메인 스레드에서).</summary>
    public static void Flush(List<Entry> entries)
    {
        if (entries == null) return;
        foreach (var e in entries) Emit(e.Level, e.Message);
    }

    private static void Write(Level level, string message)
    {
        var cap = _capture.Value;
        if (cap != null) { cap.Add(new Entry(level, message)); return; }
        Emit(level, message);
    }

    private static void Emit(Level level, string message)
    {
        if (level == Level.Debug && !ModConfig.DebugLog) return;
        var logger = Melon<Core>.Logger;
        if (logger == null) return;
        switch (level)
        {
            case Level.Debug: Core.DebugLog(message); break;
            case Level.Msg: logger.Msg(message); break;
            case Level.Warning: logger.Warning(message); break;
            default: logger.Error(message); break;
        }
    }
}
