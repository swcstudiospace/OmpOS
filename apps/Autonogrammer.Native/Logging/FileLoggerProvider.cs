using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Autonogrammer.Native.Logging;

/// <summary>
/// An <see cref="ILoggerProvider"/> that appends to a rolling, size-capped file set in the head state directory.
/// The current file rotates at <see cref="FileLoggerOptions.MaxFileBytes"/>; at most <see cref="FileLoggerOptions.MaxFiles"/>
/// files are kept and rotated files older than <see cref="FileLoggerOptions.RetentionDays"/> days are deleted on open.
/// Scopes render as <c>key=value</c> pairs, so session and checkpoint ids logged with <c>BeginScope</c> stay in every line.
/// </summary>
internal sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly FileLoggerOptions _options;
    private readonly Lock _gate = new();
    private StreamWriter? _writer;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="FileLoggerProvider"/> class. Opens nothing; the directory and file are created on first write.</summary>
    /// <param name="options">Where the files live and how they roll. The directory is created on first write.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentException"><see cref="FileLoggerOptions.DirectoryPath"/> is blank.</exception>
    public FileLoggerProvider(FileLoggerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.DirectoryPath, nameof(options));
        _options = options;
    }

    /// <inheritdoc />
    public ILogger CreateLogger(string categoryName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(categoryName);
        return new FileLogger(this, categoryName);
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
            _writer?.Dispose();
            _writer = null;
        }
    }

    private void Write(string category, LogLevel level, string message, Exception? exception, object? scope)
    {
        if (level < _options.MinLevel)
        {
            return;
        }

        string line = Format(category, level, message, exception, scope);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            EnsureWriterLocked();
            _writer!.WriteLine(line);
            _writer.Flush();
            RotateLocked();
        }
    }

    private static string Format(string category, LogLevel level, string message, Exception? exception, object? scope)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ss.fffZ} {level} {category}");
        string rendered = RenderScope(scope);
        if (rendered.Length > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $" [{rendered}]");
        }

        text.Append(CultureInfo.InvariantCulture, $" {message}");
        if (exception is not null)
        {
            text.Append(CultureInfo.InvariantCulture, $" | {exception.GetType().Name}: {exception.Message}");
        }

        return text.ToString();
    }

    private static string RenderScope(object? scope) =>
        scope switch
        {
            null => string.Empty,
            IEnumerable<KeyValuePair<string, object?>> pairs => string.Join(
                " ",
                pairs.Select(static pair => $"{pair.Key}={pair.Value}")),
            _ => scope.ToString() ?? string.Empty,
        };

    private void EnsureWriterLocked()
    {
        if (_writer is not null)
        {
            return;
        }

        Directory.CreateDirectory(_options.DirectoryPath);
        DeleteAgedFiles();
        string path = Path.Combine(_options.DirectoryPath, _options.FileName);
        _writer = new StreamWriter(path, append: true, Encoding.UTF8) { AutoFlush = false };
    }

    private void DeleteAgedFiles()
    {
        DateTime cutoff = DateTime.UtcNow.AddDays(-_options.RetentionDays);
        foreach (string file in Directory.EnumerateFiles(_options.DirectoryPath, _options.FileName + "*"))
        {
            try
            {
                if (File.GetLastWriteTimeUtc(file) < cutoff)
                {
                    File.Delete(file);
                }
            }
            catch (IOException)
            {
                // A locked or vanished file must not break logging; the entry is dropped.
            }
            catch (UnauthorizedAccessException)
            {
                // An unreadable file must not break logging; the entry is dropped.
            }
        }
    }

    private void RotateLocked()
    {
        if (_writer is null)
        {
            return;
        }

        _writer.Flush();
        string current = Path.Combine(_options.DirectoryPath, _options.FileName);
        if (new FileInfo(current).Length < _options.MaxFileBytes)
        {
            return;
        }

        _writer.Dispose();
        _writer = null;
        for (int index = _options.MaxFiles - 1; index >= 1; index--)
        {
            string source = index == 1 ? current : IndexedName(index - 1);
            string target = IndexedName(index);
            try
            {
                if (File.Exists(source))
                {
                    File.Move(source, target, overwrite: true);
                }
                else if (File.Exists(target) && index == _options.MaxFiles - 1)
                {
                    File.Delete(target);
                }
            }
            catch (IOException)
            {
                // A locked file must not break logging or rotation; the entry is dropped.
            }
            catch (UnauthorizedAccessException)
            {
                // An unreadable file must not break logging or rotation; the entry is dropped.
            }
        }

        try
        {
            string overflow = IndexedName(_options.MaxFiles);
            if (File.Exists(overflow))
            {
                File.Delete(overflow);
            }
        }
        catch (IOException)
        {
            // Best effort: age-based cleanup removes it later.
        }
        catch (UnauthorizedAccessException)
        {
            // Best effort: age-based cleanup removes it later.
        }
    }

    private string IndexedName(int index) =>
        Path.Combine(_options.DirectoryPath, _options.FileName + "." + index.ToString(CultureInfo.InvariantCulture));

    private sealed class FileLogger(FileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => new Scope(state);

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            object? scope = Scope.Current;
            provider.Write(category, logLevel, formatter(state, exception), exception, scope);
        }

        private sealed class Scope : IDisposable
        {
            private static readonly AsyncLocal<object?> CurrentScope = new();

            public Scope(object? state)
            {
                Previous = CurrentScope.Value;
                CurrentScope.Value = state;
            }

            public static object? Current => CurrentScope.Value;

            private object? Previous { get; }

            public void Dispose() => CurrentScope.Value = Previous;
        }
    }
}
