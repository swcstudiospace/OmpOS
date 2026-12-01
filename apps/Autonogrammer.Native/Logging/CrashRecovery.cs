namespace Autonogrammer.Native.Logging;

/// <summary>A crash marker the previous run left behind. The head reads the newest one at startup and announces recovery.</summary>
/// <param name="WrittenUtc">When the marker was written.</param>
/// <param name="Origin">Which path caught the crash: AppDomain, TaskScheduler or Dispatcher.</param>
/// <param name="Type">The full name of the exception type, or null when unknown.</param>
/// <param name="Message">The exception message, or null when unknown.</param>
internal sealed record CrashRecovery(DateTime WrittenUtc, string Origin, string? Type, string? Message)
{
    /// <summary>Reads the newest crash marker below the state root, or null when the previous run ended cleanly.</summary>
    /// <param name="stateRoot">The head state directory.</param>
    /// <returns>The newest marker, or null when none exists.</returns>
    public static CrashRecovery? ReadLast(string stateRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stateRoot);
        string directory = Path.Combine(stateRoot, "crashes");
        string? newest = null;
        try
        {
            if (!Directory.Exists(directory))
            {
                return null;
            }

            foreach (string file in Directory.EnumerateFiles(directory, "crash-*.log"))
            {
                if (newest is null || string.Compare(file, newest, StringComparison.Ordinal) > 0)
                {
                    newest = file;
                }
            }
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        if (newest is null)
        {
            return null;
        }

        string[] lines;
        try
        {
            lines = File.ReadAllLines(newest);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        return new CrashRecovery(
            File.GetLastWriteTimeUtc(newest),
            ValueOf(lines, "origin: ") ?? "unknown",
            ValueOf(lines, "type: "),
            ValueOf(lines, "message: "));
    }

    private static string? ValueOf(string[] lines, string prefix)
    {
        foreach (string line in lines)
        {
            if (line.StartsWith(prefix, StringComparison.Ordinal))
            {
                return line[prefix.Length..];
            }
        }

        return null;
    }
}
