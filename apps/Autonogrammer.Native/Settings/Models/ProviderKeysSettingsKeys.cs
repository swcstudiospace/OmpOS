namespace Autonogrammer.Native.Settings.Models;

/// <summary>Setting names for provider key storage. Mirrors <see cref="Accounts.Desktop.AccountSettingsKeys"/> for the account session.</summary>
internal static class ProviderKeysSettingsKeys
{
    /// <summary>The setting that is true once provider keys were stored. The head reads the system key store on startup only when this is true.</summary>
    public const string HasStoredKeys = "provider.hasStoredKeys";

    /// <summary>The setting that is true once the person consented to the owner-only file fallback for provider keys.</summary>
    public const string AllowFileSecretStore = "provider.allowFileSecretStore";
}
