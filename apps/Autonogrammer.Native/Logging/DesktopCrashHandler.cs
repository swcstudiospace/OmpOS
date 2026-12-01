using Microsoft.Extensions.Logging;

namespace Autonogrammer.Native.Logging;

/// <summary>
/// The process-wide crash net of the desktop head: unhandled managed exceptions, unobserved task exceptions and,
/// once <see cref="ObserveDispatcher"/> runs on the UI thread, Avalonia dispatcher exceptions are logged and persisted
/// as crash markers under the state directory. The next start reads the newest marker through
/// <see cref="CrashRecovery.ReadLast"/> and the head announces recovery.
/// </summary>
internal sealed class DesktopCrashHandler : IDisposable
{
    private readonly string _crashDirectory;
    private readonly ILogger _logger;
    private readonly Lock _gate = new();
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="DesktopCrashHandler"/> class. Subscribes nothing; call <see cref="Install"/>.</summary>
    /// <param name="stateRoot">The head state directory. A <c>crashes</c> child is created when a marker is written.</param>
    /// <param name="logger">Receives one Critical entry per crash.</param>
    public DesktopCrashHandler(string stateRoot, ILogger logger)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateRoot);
        ArgumentNullException.ThrowIfNull(logger);
        _crashDirectory = Path.Combine(stateRoot, "crashes");
        _logger = logger;
    }

    /// <summary>Subscribes the AppDomain and task-scheduler paths. The Avalonia dispatcher path needs the UI thread; see <see cref="ObserveDispatcher"/>.</summary>
    public void Install()
    {
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    /// <summary>Subscribes the Avalonia dispatcher path. Call once from the UI thread after the dispatcher exists.</summary>
    /// <param name="dispatcher">The UI dispatcher, normally <c>Dispatcher.UIThread</c>.</param>
    public void ObserveDispatcher(Avalonia.Threading.Dispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        dispatcher.UnhandledException += OnDispatcherException;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
    }

    private void OnUnhandledException(object? sender, UnhandledExceptionEventArgs args) =>
        Record("AppDomain", args.ExceptionObject as Exception);

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args)
    {
        Record("TaskScheduler", args.Exception);
        args.SetObserved();
    }

    private void OnDispatcherException(object? sender, Avalonia.Threading.DispatcherUnhandledExceptionEventArgs args)
    {
        Record("Dispatcher", args.Exception);
        args.Handled = true;
    }

    private void Record(string origin, Exception? exception)
    {
        bool alive;
        lock (_gate)
        {
            alive = !_disposed;
        }

        if (!alive)
        {
            return;
        }

        NativeLogMessages.HeadCrashed(_logger, origin, exception);
        WriteMarker(origin, exception);
    }

    private void WriteMarker(string origin, Exception? exception)
    {
        try
        {
            Directory.CreateDirectory(_crashDirectory);
            string name = "crash-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ", System.Globalization.CultureInfo.InvariantCulture) + ".log";
            string text = $"origin: {origin}{Environment.NewLine}type: {exception?.GetType().FullName}{Environment.NewLine}message: {exception?.Message}{Environment.NewLine}{exception}";
            File.WriteAllText(Path.Combine(_crashDirectory, name), text);
        }
        catch (IOException)
        {
            // The marker is best effort; the log entry above is the durable record.
        }
        catch (UnauthorizedAccessException)
        {
            // The marker is best effort; the log entry above is the durable record.
        }
    }
}
