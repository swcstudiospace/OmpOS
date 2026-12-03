using System.Net;
using Shouldly;
using Xunit;

namespace Autonogrammer.Api.IntegrationTests;

/// <summary>
/// Cloud production guard: a Production host refuses to start when the session repository resolves to the in-memory
/// store or the harness adapter is <c>InMemory</c>, naming the offending setting, unless
/// <c>Cloud:AllowInMemoryInProduction=true</c> overrides the refusal with a warning. Development is unaffected.
/// </summary>
public sealed class CloudProductionGuardTests
{
    /// <summary>Verifies a Production host with <c>Sessions:Store=InMemory</c> fails startup naming <c>Sessions:Store</c>.</summary>
    [Fact]
    public void ProductionWithInMemorySessionStoreFailsStartupNamingSessionsStore()
    {
        var config = ProductionConfig();
        config["Sessions:Store"] = "InMemory";
        config["Harness:Adapter"] = "Rpc";
        config["Harness:Rpc:WorkspaceRoot"] = Path.Combine(Path.GetTempPath(), "autonogrammer-test-workspaces");
        using var factory = new ApiFactory(config, environment: "Production");

        var caught = Assert.ThrowsAny<Exception>(() =>
        {
            using var client = factory.CreateClient();
        });

        StartupFailureText.Of(caught).ShouldContain("Sessions:Store");
        StartupFailureText.Of(caught).ShouldContain("Cloud:AllowInMemoryInProduction");
    }

    /// <summary>Verifies a Production host with <c>Harness:Adapter=InMemory</c> fails startup naming <c>Harness:Adapter</c>.</summary>
    [Fact]
    public void ProductionWithInMemoryAdapterFailsStartupNamingHarnessAdapter()
    {
        var config = ProductionConfig();
        config["Sessions:Store"] = "Postgres";
        config["Sessions:Postgres:ConnectionString"] = "Host=localhost;Database=autonogrammer;Username=autonogrammer;Password=test-only";
        config["Harness:Adapter"] = "InMemory";
        using var factory = new ApiFactory(config, environment: "Production");

        var caught = Assert.ThrowsAny<Exception>(() =>
        {
            using var client = factory.CreateClient();
        });

        StartupFailureText.Of(caught).ShouldContain("Harness:Adapter");
        StartupFailureText.Of(caught).ShouldContain("Cloud:AllowInMemoryInProduction");
    }

    /// <summary>Verifies a Production host with both in-memory settings and the override starts, answers liveness, and logs one warning naming the override.</summary>
    [Fact]
    public async Task ProductionWithOverrideAndInMemorySettingsStartsAndLogsWarning()
    {
        var logs = new CapturingLoggerProvider();
        var config = ProductionConfig();
        config["Sessions:Store"] = "InMemory";
        config["Harness:Adapter"] = "InMemory";
        config["Cloud:AllowInMemoryInProduction"] = "true";
        using var factory = new ApiFactory(config, loggerProvider: logs, environment: "Production");
        using var client = factory.CreateClient();
        var testToken = TestContext.Current.CancellationToken;

        using var live = await client.GetAsync(new Uri("/health/live", UriKind.Relative), testToken).ConfigureAwait(true);

        live.StatusCode.ShouldBe(HttpStatusCode.OK);
        logs.Entries.Count(static entry =>
                entry.Level == Microsoft.Extensions.Logging.LogLevel.Warning
                && entry.Message.Contains("Cloud:AllowInMemoryInProduction", StringComparison.Ordinal))
            .ShouldBe(1);
        logs.Messages.Any(static message =>
                message.Contains("Sessions:Store", StringComparison.Ordinal)
                && message.Contains("Harness:Adapter", StringComparison.Ordinal))
            .ShouldBeTrue("the override warning names both in-memory settings");
    }

    /// <summary>Verifies a Development host with both in-memory settings starts and answers liveness without the override.</summary>
    [Fact]
    public async Task DevelopmentWithInMemorySettingsStartsAndIsLive()
    {
        var config = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Sessions:Store"] = "InMemory",
            ["Harness:Adapter"] = "InMemory",
        };
        using var factory = new ApiFactory(config);
        using var client = factory.CreateClient();
        var testToken = TestContext.Current.CancellationToken;

        using var live = await client.GetAsync(new Uri("/health/live", UriKind.Relative), testToken).ConfigureAwait(true);

        live.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static Dictionary<string, string?> ProductionConfig() => new(StringComparer.Ordinal)
    {
        ["Api:Auth:Authority"] = JwtTestHost.Issuer,
        ["Api:Auth:Audience"] = JwtTestHost.Audience,
        ["Api:Auth:ValidIssuer"] = JwtTestHost.Issuer,
    };
}
