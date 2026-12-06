using Autonogrammer.Contracts.Ui;

namespace Autonogrammer.Presentation.AgentPanel;

/// <summary>
/// A plan the user approved at the gate: the prompt that submits it as the run's instruction and the
/// steps as approved, which the checklist binds to until the engine's next plan update supersedes them.
/// An approval exists only because <see cref="PlanGateModel.Approve"/> ran on an explicit user action:
/// the gate has no timer, no reconnect path and no edit path that produces one.
/// </summary>
/// <param name="Prompt">The prompt that carries the original request and the approved steps to the engine.</param>
/// <param name="Steps">The approved steps, in order, each still pending.</param>
public sealed record PlanApproval(string Prompt, IReadOnlyList<PlanStep> Steps);
