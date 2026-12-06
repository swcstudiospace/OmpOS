namespace Autonogrammer.Native.Views.AgentPanel;

/// <summary>Carries the step a Planner panel row activation names.</summary>
public sealed class PlannerStepActivatedEventArgs(string stepId) : EventArgs
{
    /// <summary>Gets the identifier of the activated step within its plan block.</summary>
    public string StepId { get; } = stepId;
}
