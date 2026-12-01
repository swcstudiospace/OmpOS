using System.Text;

namespace Autonogrammer.Presentation.Avatars;

/// <summary>
/// The stable avatar colour palette and the deterministic mapping from a subject identifier to a colour key.
/// Colour keys are plain token names shared by every head; heads resolve each key to their own theme colour.
/// </summary>
public static class AvatarPalette
{
    /// <summary>The colour key used when a subject has no usable identifier.</summary>
    public const string FallbackColorKey = "slate";

    /// <summary>Gets the avatar colour keys in their stable palette order.</summary>
    public static IReadOnlyList<string> ColorKeys { get; } =
    [
        "purple",
        "teal",
        "amber",
        "rose",
        "green",
        "blue",
        "orange",
        "slate",
    ];

    /// <summary>
    /// Returns the deterministic colour key for <paramref name="subjectId"/>: the FNV-1a 32-bit hash of its
    /// UTF-8 bytes, modulo the palette size. The same identifier always maps to the same key on every head.
    /// A null or empty identifier maps to <see cref="FallbackColorKey"/>.
    /// </summary>
    /// <param name="subjectId">The subject identifier to hash, or null.</param>
    /// <returns>One of <see cref="ColorKeys"/>.</returns>
    public static string ColorKeyFor(string? subjectId)
    {
        if (string.IsNullOrEmpty(subjectId))
        {
            return FallbackColorKey;
        }

        var hash = 2166136261u;
        foreach (var value in Encoding.UTF8.GetBytes(subjectId))
        {
            unchecked
            {
                hash ^= value;
                hash *= 16777619u;
            }
        }

        return ColorKeys[(int)(hash % (uint)ColorKeys.Count)];
    }

    /// <summary>
    /// Maps a free-form presence string to a tone key shared by every head, or returns null when the presence
    /// is missing or unrecognised. Matching is case-insensitive and ignores surrounding whitespace.
    /// </summary>
    /// <param name="presence">The presence string, for example <c>running</c>, or null.</param>
    /// <returns>A tone key such as <c>success</c>, or null when no tone applies.</returns>
    public static string? PresenceToneKeyFor(string? presence)
    {
        if (string.IsNullOrWhiteSpace(presence))
        {
            return null;
        }

        var trimmed = presence.Trim();
        if (string.Equals(trimmed, "running", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "online", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "active", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "available", StringComparison.OrdinalIgnoreCase))
        {
            return "success";
        }

        if (string.Equals(trimmed, "idle", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "away", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "paused", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "waiting", StringComparison.OrdinalIgnoreCase))
        {
            return "warning";
        }

        if (string.Equals(trimmed, "failed", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "error", StringComparison.OrdinalIgnoreCase))
        {
            return "danger";
        }

        if (string.Equals(trimmed, "offline", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "stopped", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "completed", StringComparison.OrdinalIgnoreCase))
        {
            return "muted";
        }

        return null;
    }
}
