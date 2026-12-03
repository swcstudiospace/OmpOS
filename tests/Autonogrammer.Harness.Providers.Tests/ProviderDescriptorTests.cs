using Shouldly;
using Xunit;

namespace Autonogrammer.Harness.Providers.Tests;

/// <summary>
/// The descriptor contract: descriptors are derived only from <see cref="ProviderIdMap"/> joined to <see cref="CatalogueRows"/>,
/// so the descriptor set is the map set, every catalogue row omp knows is reachable through a descriptor, and the muse-code
/// sign-in row describes itself with its omp id, login command and coding-plan kind.
/// </summary>
public sealed class ProviderDescriptorTests
{
    [Fact]
    public void DescriptorCountEqualsProviderIdMapCount()
    {
        ProviderDescriptors.All.Count.ShouldBe(ProviderIdMap.All.Count);
        ProviderDescriptors.All.Select(descriptor => descriptor.LegacyId)
            .ShouldBe(ProviderIdMap.All.Select(mapping => mapping.LegacyId));
        ProviderDescriptors.All.Select(descriptor => descriptor.LegacyId).Distinct(StringComparer.Ordinal).Count()
            .ShouldBe(ProviderDescriptors.All.Count);
    }

    [Fact]
    public void EveryDescriptorJoinsToItsCatalogueRow()
    {
        foreach (var descriptor in ProviderDescriptors.All)
        {
            var mapping = ProviderIdMap.Find(descriptor.LegacyId).ShouldNotBeNull(descriptor.LegacyId);
            descriptor.RowId.ShouldBe(mapping.RowId, descriptor.LegacyId);
            descriptor.Route.ShouldBe(mapping.RouteId, descriptor.LegacyId);
            descriptor.OmpProviderId.ShouldBe(mapping.OmpProviderId, descriptor.LegacyId);

            var row = CatalogueRows.Find(descriptor.RowId).ShouldNotBeNull(descriptor.LegacyId);
            row.Routes.Any(route => string.Equals(route.Id, descriptor.Route, StringComparison.Ordinal))
                .ShouldBeTrue($"{descriptor.LegacyId}: route {descriptor.Route}");
            descriptor.OmpProviderId.ShouldBe(row.OmpProviderId, descriptor.LegacyId);
            descriptor.Kind.ShouldBe(CamelCase(row.Kind.ToString()), descriptor.LegacyId);
            descriptor.LoginCommand.ShouldBe(row.LoginCommand, descriptor.LegacyId);
        }
    }

    [Fact]
    public void EveryCatalogueRowWithAnOmpProviderIdHasADescriptorReachingIt()
    {
        var rows = CatalogueRows.All.Where(row => row.OmpProviderId is not null).ToArray();
        rows.ShouldNotBeEmpty();

        foreach (var row in rows)
        {
            var descriptor = ProviderDescriptors.ByLegacyId(row.Id).ShouldNotBeNull(row.Id);
            descriptor.RowId.ShouldBe(row.Id, row.Id);
            descriptor.OmpProviderId.ShouldBe(row.OmpProviderId, row.Id);
        }
    }

    [Fact]
    public void MuseCodeDescriptorExists()
    {
        var descriptor = ProviderDescriptors.ByLegacyId("muse-code").ShouldNotBeNull();

        descriptor.RowId.ShouldBe("muse-code");
        descriptor.OmpProviderId.ShouldBe("muse-code");
        descriptor.LoginCommand.ShouldNotBeNull().ShouldContain("muse-code", Case.Sensitive);
        descriptor.Kind.ShouldBe("codingPlan");
        descriptor.Route.ShouldBeNull();
    }

    [Fact]
    public void UnknownLookupReturnsNull()
    {
        ProviderDescriptors.ByLegacyId("no-such-id").ShouldBeNull();
        ProviderDescriptors.Find("no-such-id").ShouldBeNull();
        ProviderDescriptors.ByLegacyId("ollama-local").ShouldNotBeNull().RowId.ShouldBe("ollama");
        Should.Throw<ArgumentNullException>(() => ProviderDescriptors.ByLegacyId(null!));
    }

    private static string CamelCase(string name) =>
        string.Concat(char.ToLowerInvariant(name[0]).ToString(), name.AsSpan(1));
}
