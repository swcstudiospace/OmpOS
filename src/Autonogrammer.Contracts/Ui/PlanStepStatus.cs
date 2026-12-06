namespace Autonogrammer.Contracts.Ui;

/// <summary>The state of one plan step, as the engine reports it in its plan entries.</summary>
public enum PlanStepStatus
{
    /// <summary>The step has not started.</summary>
    Pending,

    /// <summary>The step is being worked on.</summary>
    InProgress,

    /// <summary>The step is done.</summary>
    Completed,
}
