using System.Text.Json;
using System.Text.Json.Serialization;
using Autonogrammer.Accounts.Desktop;

namespace Autonogrammer.Native.Settings;

/// <summary>
/// The JSON shape of <c>settings.json</c>. Every member is optional; an absent member keeps its default. The document holds no key
/// material of any kind: provider credentials belong to omp. Members this build does not know are kept in <see cref="Extra"/>, so a
/// rewrite by this build never drops what a newer build of the same major schema wrote.
/// </summary>
internal sealed class SettingsDocument
{
    /// <summary>Gets or sets the major version of the schema. Absent means the first version.</summary>
    public int? SchemaVersion { get; set; }

    /// <summary>Gets or sets the motion setting: <c>system</c>, <c>reduced</c> or <c>full</c>.</summary>
    public string? Motion { get; set; }

    /// <summary>Gets or sets the theme setting: <c>system</c>, <c>light</c> or <c>dark</c>. Absent means light.</summary>
    public string? Theme { get; set; }

    /// <summary>The terminal section is unread since the terminal auto-run switch was removed (Phase 81): an existing <c>terminal</c> member falls
    /// into <see cref="Extra"/> and is parsed-and-ignored, never acted on.</summary>

    /// <summary>Gets or sets the runtime settings.</summary>
    public SettingsRuntimeSection? Runtime { get; set; }

    /// <summary>Gets or sets the ignore settings: the global patterns and the two switches.</summary>
    public SettingsIgnoreSection? Ignore { get; set; }

    /// <summary>Gets or sets the browser-use settings. Absent means disabled with the documented defaults.</summary>
    public SettingsBrowserUseSection? BrowserUse { get; set; }


    /// <summary>Gets or sets whether a signed-in session is stored. The name is <see cref="AccountSettingsKeys.HasStoredSession"/>.</summary>
    [JsonPropertyName(AccountSettingsKeys.HasStoredSession)]
    public bool? HasStoredSession { get; set; }

    /// <summary>Gets or sets whether the person consented to the owner-only file store. The name is <see cref="AccountSettingsKeys.AllowFileSecretStore"/>.</summary>
    [JsonPropertyName(AccountSettingsKeys.AllowFileSecretStore)]
    public bool? AllowFileSecretStore { get; set; }

    /// <summary>Gets or sets whether provider keys are stored. The name is <see cref="Models.ProviderKeysSettingsKeys.HasStoredKeys"/>.</summary>
    [JsonPropertyName(Models.ProviderKeysSettingsKeys.HasStoredKeys)]
    public bool? HasStoredProviderKeys { get; set; }

    /// <summary>Gets or sets whether the person consented to the owner-only file store for provider keys. The name is <see cref="Models.ProviderKeysSettingsKeys.AllowFileSecretStore"/>.</summary>
    [JsonPropertyName(Models.ProviderKeysSettingsKeys.AllowFileSecretStore)]
    public bool? AllowProviderKeyFileStore { get; set; }

    /// <summary>Gets or sets the selected surface. The name is <see cref="SettingsShellSection.SurfaceMember"/>.</summary>
    [JsonPropertyName(SettingsShellSection.SurfaceMember)]
    public string? Surface { get; set; }
    /// <summary>Gets or sets the members of a newer schema that this build does not read.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}
