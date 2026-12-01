using Autonogrammer.Api.Dispatch;
using Autonogrammer.Contracts.Dispatch;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;
using Xunit;

namespace Autonogrammer.Api.IntegrationTests.Dispatch;

/// <summary>Compositional refusals: without the actual durable store the device store cannot resolve, so enabled production stays unavailable instead of silently degrading.</summary>
public sealed class DispatchReadinessNegativeTests
{
    /// <summary>Outside Development with no Postgres store configured, resolving the device store fails closed.</summary>
    [Fact]
    public void Without_a_configured_store_outside_Development_the_device_store_is_unavailable()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production });
        builder.Services.AddSingleton(new DispatchStoreLimits(MaxQueuedPerDevice: 8, DevicesPerAccount: 8, FeedRetention: TimeSpan.FromHours(1), BodyRetention: TimeSpan.FromHours(1)));
        builder.Services.AddDispatchServices(builder.Environment);
        using var host = builder.Build();

        var failure = Should.Throw<InvalidOperationException>(() => host.Services.GetRequiredService<IDispatchStore>());
        failure.Message.ShouldContain("no device store");
    }

    /// <summary>Sessions:Store=Postgres without a registered durable data source fails at resolution, not at first use.</summary>
    [Fact]
    public void A_Postgres_store_without_a_data_source_is_unavailable()
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Production });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Sessions:Store"] = "Postgres",
        });
        builder.Services.AddSingleton(new DispatchStoreLimits(MaxQueuedPerDevice: 8, DevicesPerAccount: 8, FeedRetention: TimeSpan.FromHours(1), BodyRetention: TimeSpan.FromHours(1)));
        builder.Services.AddDispatchServices(builder.Environment);
        using var host = builder.Build();

        var failure = Should.Throw<InvalidOperationException>(() => host.Services.GetRequiredService<IDispatchStore>());
        failure.Message.ShouldContain("NpgsqlDataSource");
    }
}
