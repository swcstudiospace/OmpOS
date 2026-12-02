#pragma warning disable CA2007
#pragma warning disable MA0004
#pragma warning disable xUnit1051
using Autonogrammer.Harness.BrowserUse.Chromium;
using Autonogrammer.Harness.BrowserUse.Egress;
using Autonogrammer.Harness.BrowserUse.Options;
using Autonogrammer.Harness.BrowserUse.Tests.Support;
using Autonogrammer.Harness.BrowserUse.Tools;
using Shouldly;
using Xunit;

namespace Autonogrammer.Harness.BrowserUse.Tests.Chromium;

/// <summary>Session-owned egress guard ordering and profile lifecycle, proved offline with fake launchers.</summary>
public sealed class BrowserProfileLifecycleTests
{
    private static readonly Dictionary<string, string?> Parent = new(StringComparer.Ordinal)
    {
        ["PATH"] = "/usr/bin",
    };

    [Fact]
    public async Task TempProfile_IsOwnerOnly_GuardedAndDeletedAfterClose()
    {
        var launcher = new FakeChromiumLauncher();
        var host = new BrowserSessionHost(launcher, new BrowserUseOptions());
        try
        {
            var session = await host.OpenAsync("/usr/bin/google-chrome", 9, Parent, TestContext.Current.CancellationToken).ConfigureAwait(true);
            session.IsPersistentProfile.ShouldBeFalse();
            session.EgressPort.ShouldBeGreaterThan(0);
            Directory.Exists(session.ProfileDirectory).ShouldBeTrue();
            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            {
                session.ProfileMode.ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            launcher.RequestCount.ShouldBe(1);
            launcher.RequestAt(0).Arguments.Contains(
                "--proxy-server=http://127.0.0.1:" + session.EgressPort.ToString(System.Globalization.CultureInfo.InvariantCulture),
                StringComparer.Ordinal).ShouldBeTrue();
            launcher.RequestAt(0).Arguments.Contains("--proxy-server=http://127.0.0.1:9", StringComparer.Ordinal).ShouldBeFalse();

            var profile = session.ProfileDirectory;
            await session.DisposeAsync().ConfigureAwait(true);
            Directory.Exists(profile).ShouldBeFalse();
            host.OpenCount.ShouldBe(0);
        }
        finally
        {
            await host.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task TempProfile_IsDeletedAfterFailedOpen()
    {
        var launcher = new FailingLauncher();
        var host = new BrowserSessionHost(launcher, new BrowserUseOptions());
        try
        {
            await Should.ThrowAsync<InvalidOperationException>(
                () => host.OpenAsync("/usr/bin/google-chrome", 9, Parent, TestContext.Current.CancellationToken)).ConfigureAwait(true);
            launcher.ProfileDirectory.ShouldNotBeNull();
            Directory.Exists(launcher.ProfileDirectory).ShouldBeFalse();
            host.OpenCount.ShouldBe(0);
        }
        finally
        {
            await host.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task GuardStartFailure_PreventsChromiumLaunch()
    {
        var launcher = new FakeChromiumLauncher();
        var host = new BrowserSessionHost(
            launcher,
            new BrowserUseOptions(),
            utcNow: null,
            resolver: new FakeHostResolver(),
            connector: null,
            profilesRoot: null,
            guardFactory: (_, _, _, _) => throw new EgressGuardUnavailableException(EgressGuardUnavailableException.Token));
        try
        {
            var exception = await Should.ThrowAsync<EgressGuardUnavailableException>(
                () => host.OpenAsync("/usr/bin/google-chrome", 9, Parent, TestContext.Current.CancellationToken)).ConfigureAwait(true);
            exception.Message.ShouldContain(EgressGuardUnavailableException.Token);
            launcher.RequestCount.ShouldBe(0);
            host.OpenCount.ShouldBe(0);
        }
        finally
        {
            await host.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task PersistentProfile_IsKeptForNamedSession_AndReused()
    {
        var root = Directory.CreateTempSubdirectory("ag-profiles-").FullName;
        var launcher = new FakeChromiumLauncher();
        var options = new BrowserUseOptions { PersistentProfile = true };
        var host = new BrowserSessionHost(launcher, options, utcNow: null, resolver: null, connector: null, profilesRoot: root, guardFactory: null);
        try
        {
            var first = await host.OpenAsync("/usr/bin/google-chrome", "alice-session_1", Parent, TestContext.Current.CancellationToken).ConfigureAwait(true);
            first.IsPersistentProfile.ShouldBeTrue();
            first.SessionId.ShouldBe("alice-session_1");
            var profile = first.ProfileDirectory;
            profile.ShouldBe(Path.Combine(root, "alice-session_1"));
            await first.DisposeAsync().ConfigureAwait(true);
            Directory.Exists(profile).ShouldBeTrue();

            var second = await host.OpenAsync("/usr/bin/google-chrome", "alice-session_1", Parent, TestContext.Current.CancellationToken).ConfigureAwait(true);
            second.ProfileDirectory.ShouldBe(profile);
            await second.DisposeAsync().ConfigureAwait(true);
            Directory.Exists(profile).ShouldBeTrue();
        }
        finally
        {
            await host.DisposeAsync().ConfigureAwait(true);
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task NamedSession_WithoutPersistentOption_DeletesProfileOnClose()
    {
        var launcher = new FakeChromiumLauncher();
        var host = new BrowserSessionHost(launcher, new BrowserUseOptions { PersistentProfile = false });
        try
        {
            var session = await host.OpenAsync("/usr/bin/google-chrome", "alice-session_1", Parent, TestContext.Current.CancellationToken).ConfigureAwait(true);
            session.IsPersistentProfile.ShouldBeFalse();
            var profile = session.ProfileDirectory;
            await session.DisposeAsync().ConfigureAwait(true);
            Directory.Exists(profile).ShouldBeFalse();
        }
        finally
        {
            await host.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData("../escape")]
    [InlineData("..")]
    [InlineData(".")]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("a b")]
    [InlineData("a:b")]
    [InlineData("a..b")]
    public async Task UnsafeSessionIds_AreRejectedBeforeLaunch(string sessionId)
    {
        var launcher = new FakeChromiumLauncher();
        var host = new BrowserSessionHost(launcher, new BrowserUseOptions { PersistentProfile = true });
        try
        {
            var exception = await Should.ThrowAsync<BrowserSessionLimitException>(
                () => host.OpenAsync("/usr/bin/google-chrome", sessionId, Parent, TestContext.Current.CancellationToken)).ConfigureAwait(true);
            exception.Limit.ShouldBe(BrowserSessionLimit.ProfilePathUnsafe);
            launcher.RequestCount.ShouldBe(0);
        }
        finally
        {
            await host.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task PageSource_OpensPagesOnlyForItsOpenSession()
    {
        var launcher = new FakeChromiumLauncher();
        var host = new BrowserSessionHost(launcher, new BrowserUseOptions());
        try
        {
            var session = await host.OpenAsync("/usr/bin/google-chrome", "cowork-1", Parent, TestContext.Current.CancellationToken).ConfigureAwait(true);
            var source = new BrowserSessionPageSource(session);
            var page = await source.OpenAsync("cowork-1", TestContext.Current.CancellationToken).ConfigureAwait(true);
            page.ShouldNotBeNull();
            source.Opens.ShouldBe(1);
            launcher.SessionAt(0).PageSessionsOpened.ShouldBe(1);
            await Should.ThrowAsync<InvalidOperationException>(() => source.OpenAsync("other-session", TestContext.Current.CancellationToken).AsTask()).ConfigureAwait(true);
            source.Opens.ShouldBe(1);

            await session.DisposeAsync().ConfigureAwait(true);
            await Should.ThrowAsync<InvalidOperationException>(() => source.OpenAsync("cowork-1", TestContext.Current.CancellationToken).AsTask()).ConfigureAwait(true);
            source.Opens.ShouldBe(1);
        }
        finally
        {
            await host.DisposeAsync().ConfigureAwait(true);
        }
    }

    private sealed class FailingLauncher : IChromiumLauncher
    {
        public string? ProfileDirectory { get; private set; }

        public Task<IChromiumSession> LaunchAsync(ChromiumLaunchRequest request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            cancellationToken.ThrowIfCancellationRequested();
            ProfileDirectory = request.ProfileDirectory;
            throw new InvalidOperationException("launch failed");
        }
    }
}
