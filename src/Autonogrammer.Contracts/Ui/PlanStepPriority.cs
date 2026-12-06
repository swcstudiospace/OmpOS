namespace Autonogrammer.Contracts.Ui;

/// <summary>The priority of one plan step, as the engine reports it in its plan entries.</summary>
public enum PlanStepPriority
{
    /// <summary>The step matters most.</summary>
    High,

    /// <summary>The step matters ordinarily.</summary>
    Medium,

    /// <summary>The step matters least.</summary>
    Low,
}
