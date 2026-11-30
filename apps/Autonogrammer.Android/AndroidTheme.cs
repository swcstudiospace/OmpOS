using System.Text.Json;
using Autonogrammer.Presentation;
using Avalonia.Styling;

namespace Autonogrammer.Android;

/// <summary>
/// Reads the saved theme for the Android head. The head has no settings window of its own, so this reads the one member it
/// needs from the settings file the desktop head keeps — <c>config/settings.json</c> in the state directory, whose
/// <c>theme</c> member holds <c>system</c>, <c>light</c> or <c>dark</c> — and maps it to the theme variant the application
/// requests, exactly as the desktop head does. A file that is absent or cannot be used gives the default, Light (OQ-94):
/// the application markup asks for Light before any setting is read, and this reader never replaces that with a guess.
/// </summary>
internal static class AndroidTheme
{
    /// <summary>The largest settings file that is read, in bytes; the same bound the desktop store applies.</summary>
    private const int MaxFileBytes = 64 * 1024;

    private const string DirectoryName = "config";
    private const string FileName = "settings.json";
    private const string ThemeMember = "theme";

    /// <summary>Reads the saved theme preference from the settings file below the state directory.</summary>
    /// <param name="stateRoot">The state directory. The file is <c>config/settings.json</c> below it.</param>
    /// <returns>The saved preference, or <see cref="ThemePreference.Light"/> when no usable value is saved.</returns>
    public static ThemePreference Read(string stateRoot)
    {
        try
        {
            var path = Path.Combine(stateRoot, DirectoryName, FileName);
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > MaxFileBytes)
            {
                return ThemePreference.Light;
            }

            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !document.RootElement.TryGetProperty(ThemeMember, out var member)
                || member.ValueKind != JsonValueKind.String)
            {
                return ThemePreference.Light;
            }

            var text = member.GetString();
            if (string.Equals(text, "system", StringComparison.OrdinalIgnoreCase))
            {
                return ThemePreference.System;
            }

            return string.Equals(text, "dark", StringComparison.OrdinalIgnoreCase) ? ThemePreference.Dark : ThemePreference.Light;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return ThemePreference.Light;
        }
    }

    /// <summary>Maps a theme preference to the Avalonia theme variant the application requests. System is the platform's own variant.</summary>
    /// <param name="theme">The preference.</param>
    /// <returns>The variant.</returns>
    public static ThemeVariant VariantOf(ThemePreference theme) => theme switch
    {
        ThemePreference.System => ThemeVariant.Default,
        ThemePreference.Light => ThemeVariant.Light,
        _ => ThemeVariant.Dark,
    };
}
