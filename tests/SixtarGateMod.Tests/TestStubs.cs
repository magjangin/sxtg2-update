using System.Collections.Concurrent;

namespace SixtarGateMod.Managers;

// Minimal stub so Loaders/BmsParser.cs and Loaders/TrackInfoParser.cs compile without MelonLoader.
internal static class ModLog
{
    public static readonly ConcurrentQueue<string> RecordedErrors = new();
    public static readonly ConcurrentQueue<string> RecordedWarnings = new();

    public static void Error(string message) => RecordedErrors.Enqueue(message);
    public static void Warning(string message) => RecordedWarnings.Enqueue(message);
    public static void Debug(string message) { }
    public static bool DebugEnabled => false;
}
