using System.Text.Json.Serialization;

namespace Autonogrammer.Contracts.Ui;

/// <summary>
/// A plan panel block (kind "plan"): the engine's current plan for the turn as structured steps.
/// </summary>
public sealed record PlanBlock : UiBlock
{
    /// <summary>Gets the ordered plan steps.</summary>
    [JsonConverter(typeof(PlanStepListConverter))]
    public required IReadOnlyList<PlanStep> Steps { get; init; }
}
