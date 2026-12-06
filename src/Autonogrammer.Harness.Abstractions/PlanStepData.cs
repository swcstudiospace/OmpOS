namespace Autonogrammer.Harness.Abstractions;

/// <summary>
/// One entry of the engine's plan, as it crosses the harness boundary: the step text, the status in the
/// engine's wire vocabulary (<c>pending</c>, <c>in_progress</c>, <c>completed</c>), and the priority in
/// the same vocabulary (<c>high</c>, <c>medium</c>, <c>low</c>) when the engine sent one. The wire
/// entries carry no identifier; step identity is a projection concern (see the UI fold).
/// </summary>
/// <param name="Text">The step text.</param>
/// <param name="Status">The status in the engine's wire vocabulary.</param>
/// <param name="Priority">The priority in the engine's wire vocabulary, or null when the engine sent none.</param>
public sealed record PlanStepData(string Text, string Status, string? Priority);
