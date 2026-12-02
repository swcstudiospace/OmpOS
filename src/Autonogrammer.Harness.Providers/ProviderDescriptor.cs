namespace Autonogrammer.Harness.Providers;

/// <summary>
/// One provider as the descriptor contract sees it: the legacy <see cref="ProviderCatalogue"/> id, the
/// <see cref="CatalogueRows"/> row and route that carry the same provider, the id omp knows it by, and the row's kind and
/// sign-in command. Descriptors are derived, never hand-kept: see <see cref="ProviderDescriptors"/>.
/// </summary>
/// <param name="LegacyId">The id of the <see cref="ProviderEntry"/> in <see cref="ProviderCatalogue"/>, or the row id itself for a row that has no legacy entry.</param>
/// <param name="RowId">The id of the <see cref="CatalogueRow"/> that carries the same provider.</param>
/// <param name="Route">The id of the route of that row that reaches the same endpoint, or null for a sign-in row, which has no route.</param>
/// <param name="OmpProviderId">The id omp's own provider list uses for the provider, or null when omp has no native provider for this host and key kind.</param>
/// <param name="Kind">What the row sells or runs, as the catalogue data names it (<c>api</c>, <c>aggregator</c>, <c>codingPlan</c> or <c>local</c>).</param>
/// <param name="LoginCommand">The omp command that signs in for the row, or null when the row does not sign in through omp.</param>
public sealed record ProviderDescriptor(
    string LegacyId,
    string RowId,
    string? Route,
    string? OmpProviderId,
    string Kind,
    string? LoginCommand);
