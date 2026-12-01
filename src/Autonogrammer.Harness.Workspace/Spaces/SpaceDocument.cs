
namespace Autonogrammer.Workspace.Spaces;

/// <summary>
/// The persisted spaces, in the order they were first stored. <see cref="Version"/> is bumped when the shape changes;
/// a file with another version is treated as empty.
/// </summary>
internal sealed class SpaceDocument
{
    public int Version { get; set; }

    public List<SpaceEntryDocument> Spaces { get; set; } = [];
}
