namespace Autonogrammer.Workspace.Spaces;

/// <summary>
/// One persisted space.
/// </summary>
internal sealed class SpaceEntryDocument
{
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Instructions { get; set; } = string.Empty;

    public string? WorkspaceSetId { get; set; }

    public string? IconKey { get; set; }

    public string? ColorKey { get; set; }
}
