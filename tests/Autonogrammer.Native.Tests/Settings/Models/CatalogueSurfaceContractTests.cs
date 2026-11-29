using Autonogrammer.Harness.Providers;
using Autonogrammer.Native.Settings.Models;
using Autonogrammer.Presentation.Settings.Models;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.Settings.Models;

/// <summary>
/// The provider surface contract: the catalogue JSON, the legacy id map and the Settings listings must agree.
/// A row that gains, loses or renames a field without updating the mapper fails here instead of silently dropping UI.
/// </summary>
public sealed class CatalogueSurfaceContractTests
{
    [Fact]
    public void EveryCatalogueRowMapsToExactlyOneListing()
    {
        var listings = CatalogueListingMapper.FromCatalogue();

        listings.Count.ShouldBe(CatalogueRows.All.Count);
        listings.Select(static listing => listing.Id).ShouldBe(CatalogueRows.All.Select(static row => row.Id));
    }

    [Fact]
    public void EveryListingPreservesTheRowIdentityAndSignInSurface()
    {
        var listings = CatalogueListingMapper.FromCatalogue().ToDictionary(static listing => listing.Id, StringComparer.Ordinal);

        foreach (var row in CatalogueRows.All)
        {
            var listing = listings[row.Id];
            listing.DisplayName.ShouldBe(row.DisplayName, row.Id);
            listing.EngineProviderId.ShouldBe(row.OmpProviderId, row.Id);
            listing.ApiKeyEnv.ShouldBe(row.ApiKeyEnv, row.Id);
            listing.LoginCommand.ShouldBe(row.LoginCommand, row.Id);
            listing.SourceUrl.ShouldBe(row.SourceUrl, row.Id);
            listing.StatusDate.ShouldBe(row.StatusDate, row.Id);
            listing.Routes.Count.ShouldBe(row.Routes.Count, row.Id);
            (listing.Plan is null).ShouldBe(row.Plan is null, row.Id);
            listing.Kind.ShouldBe(ExpectedKind(row.Kind), row.Id);
        }
    }

    [Fact]
    public void EveryLegacyMappingResolvesToARowAndARouteThatExist()
    {
        foreach (var mapping in ProviderIdMap.All)
        {
            var row = CatalogueRows.Find(mapping.RowId).ShouldNotBeNull(mapping.LegacyId);
            row.Routes.ShouldContain(route => string.Equals(route.Id, mapping.RouteId, StringComparison.Ordinal), mapping.LegacyId);
        }
    }

    private static ProviderListingKind ExpectedKind(CatalogueKind kind) => kind switch
    {
        CatalogueKind.Aggregator => ProviderListingKind.Aggregator,
        CatalogueKind.CodingPlan => ProviderListingKind.CodingPlan,
        CatalogueKind.Local => ProviderListingKind.Local,
        _ => ProviderListingKind.Api,
    };
}
