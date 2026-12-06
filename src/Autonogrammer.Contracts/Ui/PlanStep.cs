namespace Autonogrammer.Contracts.Ui;

/// <summary>
/// One step of a plan (kind <c>plan</c>): its identity within the plan block, its text, its status and,
/// when the engine sent one, its priority. The identifier is assigned by the projection that folds the
/// engine's plan updates (the wire entries carry none) and stays stable across updates of the same plan,
/// so a renderer can follow a step while its status changes.
/// </summary>
public sealed record PlanStep
{
    /// <summary>Gets the step identifier, unique within its plan block.</summary>
    public required string Id { get; init; }

    /// <summary>Gets the step text.</summary>
    public required string Text { get; init; }

    /// <summary>Gets the step status.</summary>
    public PlanStepStatus Status { get; init; } = PlanStepStatus.Pending;

    /// <summary>Gets the step priority, or null when the engine sent none.</summary>
    public PlanStepPriority? Priority { get; init; }
}
