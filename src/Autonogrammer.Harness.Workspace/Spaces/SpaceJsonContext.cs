using System.Text.Json.Serialization;

namespace Autonogrammer.Workspace.Spaces;

/// <summary>
/// Source-generated JSON metadata for the persisted spaces. Property names are camelCase. Unmapped members are
/// rejected, so a file written by another version or edited by hand is reported as corrupt instead of half-read.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    WriteIndented = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(SpaceDocument))]
internal sealed partial class SpaceJsonContext : JsonSerializerContext
{
}
