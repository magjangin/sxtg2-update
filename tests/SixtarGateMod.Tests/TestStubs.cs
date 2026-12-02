using System.Collections.Concurrent;

namespace SixtarGateMod.Managers;

// Minimal stub so Loaders/BmsParser.cs and Loaders/TrackInfoParser.cs compile without MelonLoader.
internal static class ModLog
{
    public static readonly ConcurrentQueue<string> RecordedErrors = new();

    public static void Error(string message) => RecordedErrors.Enqueue(message);
}
