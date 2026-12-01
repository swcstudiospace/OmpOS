namespace Autonogrammer.Workspace.Spaces;

/// <summary>
/// One Claude-style identity and context container wrapping a workspace set: a name shown to the user, free-form
/// instructions that steer work inside it, the workspace set it opens, and the avatar keys that draw it. A space is
/// immutable; every change returns a new space.
/// </summary>
public sealed class Space
{
    /// <summary>The longest name a space may carry, after trimming.</summary>
    public const int MaxNameLength = 80;

    /// <summary>The longest instructions a space may carry.</summary>
    public const int MaxInstructionsLength = 8000;

    /// <summary>
    /// Initializes a new instance of the <see cref="Space"/> class.
    /// </summary>
    /// <param name="id">The identifier of the space: a non-empty slug of lowercase letters, digits and hyphens.</param>
    /// <param name="name">The name shown to the user. It is trimmed and must then be 1 to <see cref="MaxNameLength"/> characters.</param>
    /// <param name="instructions">The instructions for work inside the space, or null for none. At most <see cref="MaxInstructionsLength"/> characters.</param>
    /// <param name="workspaceSetId">The identifier of the wrapped workspace set, or null when the space wraps none yet. It is trimmed; blank becomes null.</param>
    /// <param name="iconKey">The avatar icon key, or null for none. It is trimmed; blank becomes null.</param>
    /// <param name="colorKey">The avatar colour key, or null for none. It is trimmed; blank becomes null.</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="id"/> is not a slug, <paramref name="name"/> is empty or too long after trimming, or
    /// <paramref name="instructions"/> is too long.
    /// </exception>
    public Space(string id, string name, string? instructions, string? workspaceSetId, string? iconKey, string? colorKey)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (id.Length == 0 || !id.All(IsSlugCharacter))
        {
            throw new ArgumentException("A space identifier is a non-empty slug of lowercase letters, digits and hyphens.", nameof(id));
        }

        ArgumentNullException.ThrowIfNull(name);
        var trimmedName = name.Trim();
        if (trimmedName.Length == 0 || trimmedName.Length > MaxNameLength)
        {
            throw new ArgumentException($"A space name is 1 to {MaxNameLength} characters after trimming.", nameof(name));
        }

        var text = instructions ?? string.Empty;
        if (text.Length > MaxInstructionsLength)
        {
            throw new ArgumentException($"Space instructions are at most {MaxInstructionsLength} characters.", nameof(instructions));
        }

        Id = id;
        Name = trimmedName;
        Instructions = text;
        WorkspaceSetId = TrimOrNull(workspaceSetId);
        IconKey = TrimOrNull(iconKey);
        ColorKey = TrimOrNull(colorKey);
    }

    /// <summary>Gets the identifier of the space, used by the space store as its key.</summary>
    public string Id { get; }

    /// <summary>Gets the name shown to the user.</summary>
    public string Name { get; }

    /// <summary>Gets the instructions for work inside the space; empty when none were given.</summary>
    public string Instructions { get; }

    /// <summary>Gets the identifier of the wrapped workspace set, or null when the space wraps none yet.</summary>
    public string? WorkspaceSetId { get; }

    /// <summary>Gets the avatar icon key, or null for none.</summary>
    public string? IconKey { get; }

    /// <summary>Gets the avatar colour key, or null for none.</summary>
    public string? ColorKey { get; }

    /// <summary>Returns a space with another name. The identifier is unchanged.</summary>
    /// <param name="name">The new name.</param>
    /// <returns>The new space.</returns>
    public Space Rename(string name) => new(Id, name, Instructions, WorkspaceSetId, IconKey, ColorKey);

    /// <summary>Returns a space with other instructions.</summary>
    /// <param name="text">The new instructions, or null for none.</param>
    /// <returns>The new space.</returns>
    public Space WithInstructions(string? text) => new(Id, Name, text, WorkspaceSetId, IconKey, ColorKey);

    /// <summary>Returns a space wrapping another workspace set.</summary>
    /// <param name="workspaceSetId">The identifier of the wrapped workspace set, or null to wrap none.</param>
    /// <returns>The new space.</returns>
    public Space WithWorkspaceSet(string? workspaceSetId) => new(Id, Name, Instructions, workspaceSetId, IconKey, ColorKey);

    /// <summary>Returns a space with another avatar.</summary>
    /// <param name="iconKey">The new avatar icon key, or null for none.</param>
    /// <param name="colorKey">The new avatar colour key, or null for none.</param>
    /// <returns>The new space.</returns>
    public Space WithAvatar(string? iconKey, string? colorKey) => new(Id, Name, Instructions, WorkspaceSetId, iconKey, colorKey);

    private static bool IsSlugCharacter(char character) =>
        character is >= 'a' and <= 'z' or >= '0' and <= '9' or '-';

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
