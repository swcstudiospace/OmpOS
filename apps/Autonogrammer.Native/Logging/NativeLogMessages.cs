using Microsoft.Extensions.Logging;

namespace Autonogrammer.Native.Logging;

/// <summary>
/// The log lines of the desktop head itself, EventIds 3080 to 3089. No message carries a key, token, path or session content:
/// the only values are fixed reason words, origins and counts.
/// </summary>
internal static class NativeLogMessages
{
    private static readonly Action<ILogger, string, Exception?> CrashMessage =
        LoggerMessage.Define<string>(LogLevel.Critical, new EventId(3080, "HeadCrashed"), "The desktop head crashed on the {Origin} path.");

    /// <summary>Logs a crash of the desktop head on one of the crash-net paths.</summary>
    /// <param name="logger">Receives the entry.</param>
    /// <param name="origin">Which path caught the crash: AppDomain, TaskScheduler or Dispatcher.</param>
    /// <param name="exception">The crash, or null when unknown.</param>
    public static void HeadCrashed(ILogger logger, string origin, Exception? exception) => CrashMessage(logger, origin, exception);
}
