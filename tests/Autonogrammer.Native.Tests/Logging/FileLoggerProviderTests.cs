using Autonogrammer.Native.Logging;
using Microsoft.Extensions.Logging;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Logging;

/// <summary>The rolling file sink: line shape with scopes, level floor, size rotation and age retention.</summary>
public sealed class FileLoggerProviderTests
{
    [Fact]
    public void EntriesCarryLevelCategoryScopesAndException()
    {
        string directory = NewDirectory();
        using var provider = new FileLoggerProvider(new FileLoggerOptions { DirectoryPath = directory });
        var logger = provider.CreateLogger("Test.Category");

        using (logger.BeginScope(new Dictionary<string, object?>(StringComparer.Ordinal) { ["sessionId"] = "s-1", ["checkpointId"] = "c-9" }))
        {
            Emit(logger, LogLevel.Information, "turn started", exception: null);
            Emit(logger, LogLevel.Error, "turn failed", new InvalidOperationException("the cause"));
        }

        string[] lines = File.ReadAllLines(Path.Combine(directory, "autonogrammer.log"));
        lines.Length.ShouldBe(2);
        lines[0].ShouldContain("Information Test.Category [sessionId=s-1 checkpointId=c-9] turn started");
        lines[1].ShouldContain("Error Test.Category [sessionId=s-1 checkpointId=c-9] turn failed");
        lines[1].ShouldContain("InvalidOperationException: the cause");
    }

    [Fact]
    public void EntriesBelowTheFloorAreDropped()
    {
        string directory = NewDirectory();
        using var provider = new FileLoggerProvider(new FileLoggerOptions { DirectoryPath = directory, MinLevel = LogLevel.Warning });
        var logger = provider.CreateLogger("Test.Category");

        Emit(logger, LogLevel.Information, "noise", exception: null);
        Emit(logger, LogLevel.Warning, "kept", exception: null);

        string[] lines = File.ReadAllLines(Path.Combine(directory, "autonogrammer.log"));
        lines.Length.ShouldBe(1);
        lines[0].ShouldContain("kept");
    }

    [Fact]
    public void RotationCapsTheFileSet()
    {
        string directory = NewDirectory();
        using var provider = new FileLoggerProvider(new FileLoggerOptions
        {
            DirectoryPath = directory,
            MaxFileBytes = 200,
            MaxFiles = 3,
            MinLevel = LogLevel.Information,
        });
        var logger = provider.CreateLogger("Test.Category");
        string filler = new('x', 60);

        for (int index = 0; index < 40; index++)
        {
            Emit(logger, LogLevel.Information, filler, exception: null);
        }

        string[] files = Directory.GetFiles(directory, "autonogrammer.log*");
        files.Length.ShouldBeLessThanOrEqualTo(3);
        files.Sum(FileSize).ShouldBeLessThan(3 * 200 + 1024);
        files.Select(File.ReadAllText).ShouldContain(text => text.Contains("xxx", StringComparison.Ordinal));

    }

    [Fact]
    public void AgedFilesAreDeletedOnOpen()
    {
        string directory = NewDirectory();
        string aged = Path.Combine(directory, "autonogrammer.log.1");
        File.WriteAllText(aged, "old");
        File.SetLastWriteTimeUtc(aged, DateTime.UtcNow.AddDays(-30));

        using var provider = new FileLoggerProvider(new FileLoggerOptions { DirectoryPath = directory, RetentionDays = 14 });
        Emit(provider.CreateLogger("Test.Category"), LogLevel.Information, "tick", exception: null);

        File.Exists(aged).ShouldBeFalse();
    }

    private static void Emit(ILogger logger, LogLevel level, string text, Exception? exception) =>
        logger.Log(level, new EventId(1), text, exception, static (state, _) => state);

    private static string NewDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "ag-filelog-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static long FileSize(string path) => new FileInfo(path).Length;
}
