namespace Autonogrammer.Native.Logging;

/// <summary>Bounds for <see cref="FileLoggerProvider"/>.</summary>
internal sealed record FileLoggerOptions
{
    /// <summary>Gets the directory that holds the log files. Created on first write.</summary>
    public required string DirectoryPath { get; init; }

    /// <summary>Gets the current log file name. Rotated files append <c>.1</c>, <c>.2</c> and so on. Default <c>autonogrammer.log</c>.</summary>
    public string FileName { get; init; } = "autonogrammer.log";

    /// <summary>Gets the size in bytes at which the current file rotates. Default 2 MiB.</summary>
    public long MaxFileBytes { get; init; } = 2L * 1024 * 1024;

    /// <summary>Gets how many files are kept in total, including the current one. Default 5.</summary>
    public int MaxFiles { get; init; } = 5;

    /// <summary>Gets how many days of rotated files are kept. Default 14.</summary>
    public int RetentionDays { get; init; } = 14;

    /// <summary>Gets the minimum level written. Default Information.</summary>
    public Microsoft.Extensions.Logging.LogLevel MinLevel { get; init; } = Microsoft.Extensions.Logging.LogLevel.Information;
}
