using Shouldly;
using Xunit;

namespace Autonogrammer.Harness.Terminal.Tests;

/// <summary>
/// Verifies the provider sign-in browser handoff and shell resolution through consumer-visible outcomes:
/// invalid URLs never launch, and a shell path is always returned.
/// </summary>
[Collection(TerminalEnv.Name)]
public sealed class BrowserAndShellTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("ftp://example.invalid/file")]
    [InlineData("file:///etc/passwd")]
    public void RejectsNonBrowserUriStrings(string? value)
    {
        Uri? uri = value is null ? null : new Uri(value);
        BrowserLauncher.TryOpen(uri).ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    public void RejectsMalformedStringsWithoutParsing(string value)
    {
        Uri.TryCreate(value, UriKind.Absolute, out var uri).ShouldBeFalse();
        BrowserLauncher.TryOpen(uri).ShouldBeFalse();
    }

    [Fact]
    public void RejectsRelativeUri()
    {
        BrowserLauncher.TryOpen(new Uri("/relative/path", UriKind.Relative)).ShouldBeFalse();
    }


    [Fact]
    public void ResolveShellPathReturnsAbsolutePath()
    {
        var shell = ShellResolver.ResolveShellPath();

        shell.ShouldNotBeNullOrWhiteSpace();
        Path.IsPathRooted(shell).ShouldBeTrue();
    }

    [Fact]
    public void ResolveShellPathOnPosixIsExecutable()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        File.Exists(ShellResolver.ResolveShellPath()).ShouldBeTrue();
    }

    [Fact]

    public void TryOpenLaunchesViaXdgOpenWhenAvailable()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        using var dir = UniqueTempDirectory.Create();
        var log = Path.Combine(dir.Path, "invoked.txt");
        var opener = Path.Combine(dir.Path, "xdg-open");
        File.WriteAllText(opener, $"#!/bin/sh\necho \"$@\" > {log}\n");
        File.SetUnixFileMode(opener, UnixFileMode.UserExecute | UnixFileMode.UserRead | UnixFileMode.UserWrite);

        using var path = OnlyPath(dir.Path);
        BrowserLauncher.TryOpen(new Uri("https://example.invalid/login")).ShouldBeTrue();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while (!File.Exists(log) && DateTimeOffset.UtcNow < deadline)
        {
            Thread.Sleep(100);
        }

        File.ReadAllText(log).Trim().ShouldBe("https://example.invalid/login");
    }

    [Fact]
    public void TryOpenFallsBackToGioWhenNoXdgOpen()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        using var dir = UniqueTempDirectory.Create();
        var log = Path.Combine(dir.Path, "invoked.txt");
        var opener = Path.Combine(dir.Path, "gio");
        File.WriteAllText(opener, $"#!/bin/sh\necho \"$@\" > {log}\n");
        File.SetUnixFileMode(opener, UnixFileMode.UserExecute | UnixFileMode.UserRead | UnixFileMode.UserWrite);

        using var path = OnlyPath(dir.Path);
        BrowserLauncher.TryOpen(new Uri("https://example.invalid/login")).ShouldBeTrue();
        var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while (!File.Exists(log) && DateTimeOffset.UtcNow < deadline)
        {
            Thread.Sleep(100);
        }

        File.ReadAllText(log).Trim().ShouldBe("open https://example.invalid/login");
    }

    [Fact]
    public void TryOpenReturnsFalseWhenNoOpenerExists()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        using var dir = UniqueTempDirectory.Create();
        using var path = OnlyPath(dir.Path);
        BrowserLauncher.TryOpen(new Uri("https://example.invalid/login")).ShouldBeFalse();
    }

    [Fact]
    public void ResolveShellPathHonorsShellEnvironmentVariable()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var dir = UniqueTempDirectory.Create();
        var fakeShell = Path.Combine(dir.Path, "fake-shell");
        File.WriteAllText(fakeShell, "#!/bin/sh\n");
        File.SetUnixFileMode(fakeShell, UnixFileMode.UserExecute | UnixFileMode.UserRead | UnixFileMode.UserWrite);

        using var shell = SetEnvironment("SHELL", fakeShell);
        ShellResolver.ResolveShellPath().ShouldBe(fakeShell);
    }

    [Fact]
    public void ResolveWindowsPrefersPwshThenPowershellThenCmd()
    {
        using var dir = UniqueTempDirectory.Create();
        Directory.CreateDirectory(Path.Combine(dir.Path, "a"));
        Directory.CreateDirectory(Path.Combine(dir.Path, "b"));
        var cmd = Path.Combine(dir.Path, "a", "cmd.exe");
        File.WriteAllText(cmd, string.Empty);
        var pwsh = Path.Combine(dir.Path, "b", "pwsh.exe");
        File.WriteAllText(pwsh, string.Empty);

        var both = Path.Combine(dir.Path, "a") + Path.PathSeparator + Path.Combine(dir.Path, "b");
        ShellResolver.ResolveWindows(both, null, null).ShouldBe(pwsh);
        ShellResolver.ResolveWindows(Path.Combine(dir.Path, "a"), null, null).ShouldBe(cmd);
    }

    [Fact]
    public void ResolveWindowsFallsBackToComSpecThenSystemRoot()
    {
        ShellResolver.ResolveWindows(string.Empty, "/custom/cmd.exe", "/win").ShouldBe("/custom/cmd.exe");
        ShellResolver.ResolveWindows(string.Empty, null, "/win").ShouldBe(Path.Combine("/win", @"System32\cmd.exe"));
    }

    private static RestoreEnvironment OnlyPath(string directory)
    {
        var original = Environment.GetEnvironmentVariable("PATH");
        Environment.SetEnvironmentVariable("PATH", directory);
        return new RestoreEnvironment("PATH", original);
    }


    private static RestoreEnvironment SetEnvironment(string name, string value)
    {
        var original = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, value);
        return new RestoreEnvironment(name, original);
    }

    private sealed class RestoreEnvironment(string name, string? original) : IDisposable
    {
        public void Dispose() => Environment.SetEnvironmentVariable(name, original);
    }

    private sealed class UniqueTempDirectory : IDisposable
    {
        public static UniqueTempDirectory Create() => new();

        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "auto-" + Guid.NewGuid().ToString("N"));

        public UniqueTempDirectory()
        {
            Directory.CreateDirectory(Path);
        }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
