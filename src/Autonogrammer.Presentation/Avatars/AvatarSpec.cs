namespace Autonogrammer.Presentation.Avatars;

/// <summary>
/// An immutable description of one avatar, shared by every head. Heads draw an emoji when
/// <see cref="Emoji"/> is present, otherwise an icon for <see cref="IconKey"/> when present, otherwise
/// <see cref="Initials"/> on a disc coloured by <see cref="ColorKey"/>.
/// </summary>
/// <param name="Kind">The kind of subject the avatar represents.</param>
/// <param name="SubjectId">The stable subject identifier; it determines <see cref="ColorKey"/>.</param>
/// <param name="DisplayName">The subject's display name; it determines <see cref="Initials"/>.</param>
/// <param name="Emoji">An emoji to draw instead of initials, or null.</param>
/// <param name="IconKey">The key of an icon to draw instead of initials, or null.</param>
public sealed record AvatarSpec(
    SubjectKind Kind,
    string SubjectId,
    string DisplayName,
    string? Emoji,
    string? IconKey)
{
    private string? _presence;

    /// <summary>
    /// Gets the subject's free-form presence, for example <c>running</c>. Surrounding whitespace is trimmed;
    /// a null, empty or whitespace-only value is stored as null.
    /// </summary>
    public string? Presence
    {
        get => _presence;
        init => _presence = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    /// Gets the initials derived from <see cref="DisplayName"/>: the upper-case first letters of its first two
    /// words, or the first two characters of a single word. A single-character name is padded with
    /// <c>?</c> and an empty or whitespace-only name reads <c>?</c>.
    /// </summary>
    public string Initials
    {
        get
        {
            if (string.IsNullOrWhiteSpace(DisplayName))
            {
                return "?";
            }

            var words = DisplayName.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length >= 2)
            {
                return new string(
                [
                    char.ToUpperInvariant(words[0][0]),
                    char.ToUpperInvariant(words[1][0]),
                ]);
            }

            var word = words[0];
            return word.Length == 1
                ? $"{char.ToUpperInvariant(word[0])}?"
                : word[..2].ToUpperInvariant();
        }
    }

    /// <summary>Gets the deterministic palette colour key for <see cref="SubjectId"/>.</summary>
    public string ColorKey => AvatarPalette.ColorKeyFor(SubjectId);

    /// <summary>Gets the tone key for <see cref="Presence"/>, or null when no tone applies.</summary>
    public string? PresenceToneKey => AvatarPalette.PresenceToneKeyFor(Presence);
}
