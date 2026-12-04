using Shouldly;
using Xunit;

namespace Autonogrammer.Harness.Terminal.Tests;

/// <summary>
/// Verifies the provider sign-in browser handoff and shell resolution through consumer-visible outcomes:
/// invalid URLs never launch, and a shell path is always returned.
/// </summary>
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
}
