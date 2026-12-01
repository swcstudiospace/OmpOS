using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Autonogrammer.Native.Views;

/// <summary>
/// The single fire-and-forget boundary for view event handlers. A handler calls <see cref="Run"/> synchronously;
/// the work runs as a task and any failure is traced (and logged when a logger is given) instead of escaping an
/// <c>async void</c> handler and crashing the process. This type is deliberately the only fire-and-forget site in the
/// views: handlers stay synchronous <c>void</c>, so the async-void absence test holds without exemptions.
/// </summary>
internal sealed class UiAsyncGuard
{
    private readonly ILogger? _logger;
    private static readonly Action<ILogger, string, Exception?> UiActionFailedMessage =
        LoggerMessage.Define<string>(LogLevel.Error, new EventId(3081, "UiActionFailed"), "UI action failed at {Origin}.");
    /// <summary>Initializes a new instance of the <see cref="UiAsyncGuard"/> class.</summary>
    /// <param name="logger">Receives structured entries in addition to the trace line, or null for trace only.</param>
    public UiAsyncGuard(ILogger? logger = null)
    {
        _logger = logger;
    }

    /// <summary>Runs <paramref name="action"/> in the background. A failure is traced with <paramref name="origin"/> and logged when a logger was given.</summary>
    /// <param name="action">The handler work.</param>
    /// <param name="origin">Which handler started the work, for the log line.</param>
    public void Run(Func<Task> action, string origin)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(origin);
        _ = RunCoreAsync(action, origin);
    }

    private async Task RunCoreAsync(Func<Task> action, string origin)
    {
        try
        {
            await action().ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Trace.TraceError($"UI action failed at {origin}: {exception.GetType().FullName}: {exception.Message}");
            if (_logger is { } logger)
            {
                UiActionFailedMessage(logger, origin, exception);
            }
        }
    }
}
