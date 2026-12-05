using Shouldly;
using Xunit;

namespace Autonogrammer.Harness.OmpConfig.Tests;

public sealed class ProviderLoginRunnerTests
{
    private const string AuthorizeUrl = "https://claude.ai/oauth/authorize?code=true&client_id=x&code_challenge=y";

    [Fact]
    public async Task ReportsProgressAndFirstAuthorizeUrl()
    {
        using var fake = new FakeOmpEnvironment();
        await File.WriteAllTextAsync(Path.Combine(fake.FakeDirectory, "login.muse-code.out"),
            "Starting login...\nOpen this URL in your browser: " + AuthorizeUrl + "\nWaiting for you to finish...\n", TestContext.Current.CancellationToken);
        var login = new ProviderLoginRunner(new OmpCommandRunner(fake.Options()));
        var progress = new List<string>();
        Uri? found = null;

        var outcome = await login.RunAsync(
            "muse-code",
            line => progress.Add(line),
            url => found = url,
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        outcome.ExitCode.ShouldBe(0);
        found.ShouldBe(new Uri(AuthorizeUrl));
        progress.ShouldContain(line => line.Contains("Starting login", StringComparison.Ordinal));
        progress.ShouldContain(line => line.Contains("Waiting for you", StringComparison.Ordinal));
        outcome.OutputTail.ShouldContain(AuthorizeUrl);
    }

    [Fact]
    public async Task NoUrlInOutputLeavesAuthorizeUrlNull()
    {
        using var fake = new FakeOmpEnvironment();
        await File.WriteAllTextAsync(Path.Combine(fake.FakeDirectory, "login.muse-code.out"), "No browser available.\n", TestContext.Current.CancellationToken);
        var login = new ProviderLoginRunner(new OmpCommandRunner(fake.Options()));

        var outcome = await login.RunAsync(
            "muse-code",
            _ => { },
            _ => throw new InvalidOperationException("must not be called"),
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        outcome.ExitCode.ShouldBe(0);
        outcome.AuthorizeUrl.ShouldBeNull();
    }

    [Fact]
    public async Task NonZeroExitCarriesTailAndExitCode()
    {
        using var fake = new FakeOmpEnvironment();
        await File.WriteAllTextAsync(Path.Combine(fake.FakeDirectory, "login.muse-code.err"), "Login failed: provider unreachable\n", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(fake.FakeDirectory, "login.muse-code.exit"), "1", TestContext.Current.CancellationToken);
        var login = new ProviderLoginRunner(new OmpCommandRunner(fake.Options()));

        var outcome = await login.RunAsync(
            "muse-code",
            _ => { },
            _ => { },
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        outcome.ExitCode.ShouldBe(1);
        outcome.OutputTail.ShouldContain("provider unreachable");
    }

    [Fact]
    public async Task ThrowingProgressCallbackIsSwallowedIntoTail()
    {
        using var fake = new FakeOmpEnvironment();
        await File.WriteAllTextAsync(Path.Combine(fake.FakeDirectory, "login.muse-code.out"), "Open " + AuthorizeUrl + "\ndone\n", TestContext.Current.CancellationToken);
        var login = new ProviderLoginRunner(new OmpCommandRunner(fake.Options()));
        Uri? found = null;

        var outcome = await login.RunAsync(
            "muse-code",
            _ => throw new InvalidOperationException("progress boom"),
            url => found = url,
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        outcome.ExitCode.ShouldBe(0);
        outcome.OutputTail.ShouldContain("progress boom");
        found.ShouldBe(new Uri(AuthorizeUrl));
    }

    [Fact]
    public async Task RunsOmpLoginWithProviderAsSecondArgument()
    {
        using var fake = new FakeOmpEnvironment();
        var login = new ProviderLoginRunner(new OmpCommandRunner(fake.Options()));

        _ = await login.RunAsync(
            "claude-code",
            _ => { },
            _ => { },
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        fake.Calls().Single().Arguments.ShouldBe(["login", "claude-code"]);
    }
}
