using System.Collections.Frozen;
using System.Text.Json;

namespace Autonogrammer.Harness.Providers;

/// <summary>
/// Every <see cref="ProviderDescriptor"/>, derived only from <see cref="ProviderIdMap.All"/> joined to
/// <see cref="CatalogueRows"/>: the map supplies the legacy id, row, route and omp id, the joined row supplies the kind and
/// login command. There is no third hand-kept list, so a provider added to the map or the catalogue is described without
/// editing this class. A catalogue row that has no legacy entry (a sign-in row such as <c>muse-code</c>) is not in
/// <see cref="All"/>; <see cref="ByLegacyId"/> still reaches it by its row id, which is then its legacy id.
/// </summary>
public static class ProviderDescriptors
{
    private static readonly IReadOnlyList<ProviderDescriptor> Loaded = BuildAll();

    private static readonly FrozenDictionary<string, ProviderDescriptor> MapByLegacyId =
        Loaded.ToFrozenDictionary(descriptor => descriptor.LegacyId, StringComparer.Ordinal);

    /// <summary>Gets every descriptor derived from <see cref="ProviderIdMap.All"/>, in map order.</summary>
    public static IReadOnlyList<ProviderDescriptor> All => Loaded;

    /// <summary>
    /// Returns the descriptor for a legacy id, or for a catalogue row id that has no legacy entry, or null when neither
    /// names the id.
    /// </summary>
    /// <param name="legacyId">A legacy catalogue id or a catalogue row id.</param>
    /// <returns>The descriptor, or null.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="legacyId"/> is null.</exception>
    public static ProviderDescriptor? ByLegacyId(string legacyId)
    {
        ArgumentNullException.ThrowIfNull(legacyId);
        if (MapByLegacyId.TryGetValue(legacyId, out var descriptor))
        {
            return descriptor;
        }

        var row = CatalogueRows.Find(legacyId);
        return row is null ? null : FromRow(row);
    }

    /// <summary>Returns the descriptor for a legacy id or catalogue row id, or null when neither names the id. Alias of <see cref="ByLegacyId"/>, following the <c>Find</c> naming of <see cref="ProviderIdMap"/> and <see cref="CatalogueRows"/>.</summary>
    /// <param name="legacyId">A legacy catalogue id or a catalogue row id.</param>
    /// <returns>The descriptor, or null.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="legacyId"/> is null.</exception>
    public static ProviderDescriptor? Find(string legacyId) => ByLegacyId(legacyId);

    private static ProviderDescriptor[] BuildAll()
    {
        var descriptors = new ProviderDescriptor[ProviderIdMap.All.Count];
        for (var index = 0; index < ProviderIdMap.All.Count; index++)
        {
            var mapping = ProviderIdMap.All[index];
            var row = CatalogueRows.Find(mapping.RowId)
                ?? throw new InvalidOperationException($"The provider id map names catalogue row '{mapping.RowId}', which does not exist.");
            descriptors[index] = new ProviderDescriptor(
                mapping.LegacyId,
                mapping.RowId,
                mapping.RouteId,
                mapping.OmpProviderId,
                KindName(row),
                row.LoginCommand);
        }

        return descriptors;
    }

    private static ProviderDescriptor FromRow(CatalogueRow row) => new(
        row.Id,
        row.Id,
        row.DefaultRoute?.Id,
        row.OmpProviderId,
        KindName(row),
        row.LoginCommand);

    private static string KindName(CatalogueRow row) => JsonNamingPolicy.CamelCase.ConvertName(row.Kind.ToString());
}
