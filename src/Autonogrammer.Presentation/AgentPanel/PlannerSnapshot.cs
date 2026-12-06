using Autonogrammer.Contracts.Ui;

namespace Autonogrammer.Presentation.AgentPanel;

/// <summary>One reading of the session's latest plan: the block, its transcript index, its rows and its progress.</summary>
public sealed record PlannerSnapshot
{
    /// <summary>Gets the plan block the panel shows.</summary>
    public required PlanBlock Plan { get; init; }

    /// <summary>Gets the index of the plan block in the folded tree: where a step click scrolls the transcript.</summary>
    public required int BlockIndex { get; init; }

    /// <summary>Gets the checklist rows, in plan order.</summary>
    public required IReadOnlyList<PlannerStepRow> Rows { get; init; }

    /// <summary>Gets how many steps are completed.</summary>
    public required int CompletedCount { get; init; }

    /// <summary>Gets the total number of steps.</summary>
    public int TotalCount => Plan.Steps.Count;

    /// <summary>Gets whether the plan is still being worked: any step not yet completed.</summary>
    public bool IsActive => CompletedCount < TotalCount;

    /// <summary>Gets the progress sentence, for example <c>2 of 5 steps done</c>.</summary>
    public required string ProgressText { get; init; }
}
