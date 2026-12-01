namespace Autonogrammer.Presentation.Spaces;

/// <summary>One Space in a space list: a presentation DTO joined to its workspace set by identifier.</summary>
/// <param name="Id">The stable Space identifier.</param>
/// <param name="Name">The display name of the Space.</param>
/// <param name="WorkspaceSetId">The identifier of the workspace set the Space wraps, or null when it wraps none.</param>
/// <param name="WorkspaceName">The display name of the wrapped workspace set, or null when it wraps none or the name is unknown.</param>
/// <param name="IconKey">The icon key for the Space, or null for the default mark.</param>
/// <param name="ColorKey">The stable colour key for the Space avatar, or null for the default colour.</param>
/// <param name="IsActive">Whether this Space is the active one in its list.</param>
public sealed record SpaceRow(
    string Id,
    string Name,
    string? WorkspaceSetId,
    string? WorkspaceName,
    string? IconKey,
    string? ColorKey,
    bool IsActive);
