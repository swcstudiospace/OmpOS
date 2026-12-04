namespace Autonogrammer.Harness.Terminal;

/// <summary>
/// Resolves the shell executable to launch for terminal sessions.
/// </summary>
/// <remarks>
/// <para>
/// On Windows the first of <c>pwsh.exe</c>, <c>powershell.exe</c> and <c>cmd.exe</c> found on <c>PATH</c> wins.
/// On POSIX the <c>SHELL</c> environment variable wins when it is an absolute path to an existing file, then
/// <c>/bin/bash</c> when it exists. Either way there is always a last-resort fallback
/// (<c>/bin/sh</c>, or <c>%ComSpec%</c> / <c>%SystemRoot%\System32\cmd.exe</c>), returned even when missing.
/// </para>
/// <para>This method never throws: a bad environment or an unreadable filesystem still yields a path.</para>
/// </remarks>
public static class ShellResolver
{
    private static readonly string[] WindowsShellNames = ["pwsh.exe", "powershell.exe", "cmd.exe"];

    /// <summary>
    /// Resolves the shell path for the current platform.
    /// </summary>
    /// <returns>An absolute path to the preferred shell, or a best-effort fallback when none was found.</returns>
    public static string ResolveShellPath()
    {
        return OperatingSystem.IsWindows() ? ResolveWindows() : ResolvePosix();
    }

    private static string ResolveWindows()
    {
        return ResolveWindows(
            Environment.GetEnvironmentVariable("PATH"),
            Environment.GetEnvironmentVariable("ComSpec"),
            Environment.GetEnvironmentVariable("SystemRoot"));
    }

    /// <summary>
    /// The Windows resolution over explicit inputs, so tests can exercise it on any platform. The first of
    /// <c>pwsh.exe</c>, <c>powershell.exe</c> and <c>cmd.exe</c> found on the supplied PATH wins.
    /// </summary>
    internal static string ResolveWindows(string? pathEnv, string? comSpec, string? systemRoot)
    {
        string path = pathEnv ?? string.Empty;
        foreach (string name in WindowsShellNames)
        {
            foreach (string directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                string candidate;
                try
                {
                    candidate = Path.GetFullPath(Path.Combine(directory, name));
                }
                catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException or UnauthorizedAccessException)
                {
                    continue;
                }

                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return WindowsFallback(comSpec, systemRoot);
    }

    private static string WindowsFallback(string? comSpec, string? systemRoot)
    {
        if (!string.IsNullOrWhiteSpace(comSpec) && Path.IsPathRooted(comSpec))
        {
            return comSpec;
        }

        if (string.IsNullOrWhiteSpace(systemRoot) || !Path.IsPathRooted(systemRoot))
        {
            systemRoot = @"C:\Windows";
        }

        return Path.Combine(systemRoot, @"System32\cmd.exe");
    }

    private static string ResolvePosix()
    {
        string? shell = Environment.GetEnvironmentVariable("SHELL");
        if (!string.IsNullOrWhiteSpace(shell) && Path.IsPathRooted(shell) && File.Exists(shell))
        {
            return shell;
        }

        if (File.Exists("/bin/bash"))
        {
            return "/bin/bash";
        }

        return "/bin/sh";
    }
}
