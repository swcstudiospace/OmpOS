using Autonogrammer.Contracts.Ui;

namespace Autonogrammer.Presentation.AgentPanel;

/// <summary>
/// One step of a plan the gate holds: the editable copy of an engine plan step. The text changes only
/// through <see cref="PlanGateModel"/> while the plan is proposed; approving submits exactly these
/// texts, in this order, as the run's instruction.
/// </summary>
public sealed class PlanGateStep
{
    internal PlanGateStep(string id, string text, PlanStepPriority? priority)
    {
        Id = id;
        Text = text;
        Priority = priority;
    }

    /// <summary>Gets the step identifier, unique within the held plan.</summary>
    public string Id { get; }

    /// <summary>Gets the step text as the user last edited it.</summary>
    public string Text { get; internal set; }

    /// <summary>Gets the priority the engine sent for the step, or null when it sent none or the user added the step.</summary>
    public PlanStepPriority? Priority { get; }
}
