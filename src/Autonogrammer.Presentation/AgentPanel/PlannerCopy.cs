using System.Globalization;
using Autonogrammer.Contracts.Ui;

namespace Autonogrammer.Presentation.AgentPanel;

/// <summary>The words of the Planner panel: the heading, the progress count and the step statuses in words, so the glyphs never carry the meaning alone.</summary>
public static class PlannerCopy
{
    /// <summary>The heading of the Planner panel.</summary>
    public const string Heading = "Plan";

    /// <summary>The label of the control that collapses the checklist to its progress count.</summary>
    public const string Collapse = "Collapse";

    /// <summary>The label of the control that expands the checklist again.</summary>
    public const string Expand = "Expand";

    /// <summary>The accessible name of the collapse control.</summary>
    public const string CollapseName = "Collapse plan";

    /// <summary>The accessible name of the expand control.</summary>
    public const string ExpandName = "Expand plan";

    /// <summary>The status word of a step that has not started.</summary>
    public const string Waiting = "Waiting";

    /// <summary>The status word of a step being worked on.</summary>
    public const string Running = "Running";

    /// <summary>The status word of a finished step.</summary>
    public const string Done = "Done";

    /// <summary>Gets the progress sentence: how many of the plan's steps are done.</summary>
    /// <param name="completed">The number of completed steps.</param>
    /// <param name="total">The number of steps in the plan.</param>
    /// <returns>The sentence, for example <c>2 of 5 steps done</c>.</returns>
    public static string Progress(int completed, int total) =>
        string.Create(CultureInfo.InvariantCulture, $"{completed} of {total} steps done");

    /// <summary>Gets the priority words of a step, for example <c>High priority</c>.</summary>
    /// <param name="priority">The step priority.</param>
    /// <returns>The words.</returns>
    public static string Priority(PlanStepPriority priority) => priority switch
    {
        PlanStepPriority.High => "High priority",
        PlanStepPriority.Low => "Low priority",
        _ => "Medium priority",
    };
}
