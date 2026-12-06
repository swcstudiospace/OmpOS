using Autonogrammer.Contracts.Ui;

namespace Autonogrammer.Presentation.AgentPanel;

/// <summary>
/// One row of the Planner panel: a plan step as the checklist shows it. The status is always words as
/// well as a glyph key, and the accessible name carries both, so the row reads the same with or without
/// the glyph. Rows are built by <see cref="PlannerProjection"/> from the folded plan block, so the panel
/// and the transcript card can never disagree about a step.
/// </summary>
public sealed record PlannerStepRow
{
    /// <summary>Gets the step identifier within its plan block.</summary>
    public required string StepId { get; init; }

    /// <summary>Gets the step text.</summary>
    public required string Text { get; init; }

    /// <summary>Gets the step status.</summary>
    public required PlanStepStatus Status { get; init; }

    /// <summary>Gets the status in words: Waiting, Running or Done.</summary>
    public required string StatusText { get; init; }

    /// <summary>Gets the glyph key of the status, from <see cref="StatusIcon"/>.</summary>
    public required string IconKey { get; init; }

    /// <summary>Gets the priority in words, or null when the engine sent no priority.</summary>
    public string? PriorityText { get; init; }

    /// <summary>Gets the accessible name of the row: the step text, its status, and its priority when it has one.</summary>
    public required string AccessibleName { get; init; }
}
