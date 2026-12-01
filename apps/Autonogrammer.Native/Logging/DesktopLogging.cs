using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging;

namespace Autonogrammer.Native.Logging;

/// <summary>
/// The logger factory of the desktop composition root. Its providers are <see cref="TraceLoggerProvider"/> and, once
/// <see cref="AddFileSink"/> runs at startup, the rolling file sink, so every service the desktop app composes logs to
/// <see cref="System.Diagnostics.Trace"/> and to the state directory.
/// </summary>
internal static class DesktopLogging
{
    /// <summary>The one provider every factory shares. It holds no resource, so sharing it across factories is safe.</summary>
    private static readonly TraceLoggerProvider Provider = new();
    private static readonly Lock FileGate = new();
    private static bool _fileSinkAdded;

    /// <summary>
    /// Gets the factory the desktop app composes its services with. It lives as long as the process and is created on first use, so
    /// launching the app creates no logger.
    /// </summary>
    internal static ILoggerFactory Factory { get; } = CreateFactory();

    /// <summary>Creates a factory whose entries of level Information and above go to <see cref="System.Diagnostics.Trace"/>.</summary>
    /// <returns>The factory. The caller owns it.</returns>
    internal static ILoggerFactory CreateFactory() =>
        new LoggerFactory([Provider], new LoggerFilterOptions { MinLevel = LogLevel.Information });

    /// <summary>
    /// Adds the rolling file sink below <paramref name="stateRoot"/> (<c>logs/autonogrammer.log</c>, 5 × 2 MiB, 14-day retention).
    /// The first call wins; later calls are no-ops. Call once from the composition root after the state root resolves.
    /// </summary>
    [SuppressMessage("Reliability", "CA2000", Justification = "Ownership of the file sink transfers to the shared factory, which disposes its providers.")]
    internal static void AddFileSink(string stateRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateRoot);
        lock (FileGate)
        {
            if (_fileSinkAdded)
            {
                return;
            }

            _fileSinkAdded = true;
        }

        var sink = new FileLoggerProvider(new FileLoggerOptions { DirectoryPath = Path.Combine(stateRoot, "logs") });
        Factory.AddProvider(sink);
    }


    /// <summary>Gets the installed crash handler, or null when <see cref="InstallCrashHandler"/> has not run.</summary>
    internal static DesktopCrashHandler? CrashHandler { get; private set; }

    /// <summary>
    /// Installs the process-wide crash net (AppDomain and task-scheduler paths). The first call wins; later calls return the installed handler.
    /// The Avalonia dispatcher path is observed separately once the UI thread exists.
    /// </summary>
    /// <param name="stateRoot">The head state directory. Crash markers land in a <c>crashes</c> child.</param>
    /// <returns>The installed handler.</returns>
    internal static DesktopCrashHandler InstallCrashHandler(string stateRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateRoot);
        lock (FileGate)
        {
            if (CrashHandler is { } installed)
            {
                return installed;
            }

            var handler = new DesktopCrashHandler(stateRoot, Factory.CreateLogger("Autonogrammer.Native.Logging"));
            handler.Install();
            CrashHandler = handler;
            return handler;
        }
    }
}
