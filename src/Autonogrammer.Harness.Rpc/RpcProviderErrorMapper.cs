using Autonogrammer.Harness.Providers;

namespace Autonogrammer.Harness.Rpc;

/// <summary>
/// Routes RPC prompt failures through the provider error mapper so a failed turn renders an actionable
/// message instead of the raw engine string. Mapping needs an HTTP status and a provider the catalogue
/// knows; anything else returns null and the caller keeps the engine's own text.
/// </summary>
internal static class RpcProviderErrorMapper
{
    /// <summary>Maps a prompt error to an actionable message, or null when it cannot be mapped.</summary>
    /// <param name="error">The failure detail of the prompt result.</param>
    /// <param name="clock">The clock the mapper reads; defaults to the system clock.</param>
    /// <returns>The mapped message, or null when the failure carries no HTTP status, names no known provider, or has no detail.</returns>
    internal static string? Map(RpcPromptError? error, TimeProvider? clock = null)
    {
        if (error?.HttpStatus is not { } status)
        {
            return null;
        }

        if (error.Provider is not { } provider)
        {
            return null;
        }

        var row = CatalogueRows.FindByOmpProviderId(provider);
        if (row is null)
        {
            return null;
        }

        // The mapper only reads the entry id (for the plan lookup and the display name). Transport and
        // endpoint record the catalogue shape; on keyless OAuth rows there is no route, so they stay empty.
        // AuthType.None is honest here: Autonogrammer itself sends no credential on the OAuth path.
        var entry = new ProviderEntry(
            row.Id,
            MapKind(row.Kind),
            ProviderTransport.OpenAiCompatible,
            row.ApiKeyEnv is null ? ProviderAuthType.None : ProviderAuthType.ApiKey,
            null,
            ProviderCapabilities.None,
            row.SourceUrl,
            row.StatusDate);

        return new ProviderErrorMapper(clock ?? TimeProvider.System).Map(entry, new ProviderFailure(status, error.Message)).Message;
    }

    private static ProviderKind MapKind(CatalogueKind kind) => kind switch
    {
        CatalogueKind.CodingPlan => ProviderKind.CodingPlan,
        CatalogueKind.Local => ProviderKind.Local,
        CatalogueKind.Aggregator => ProviderKind.Custom,
        _ => ProviderKind.ApiKey,
    };
}
