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

    /// <summary>The label of the plan-mode toggle while plan mode is on.</summary>
    public const string PlanModeOn = "Plan mode on";

    /// <summary>The label of the plan-mode toggle while plan mode is off.</summary>
    public const string PlanModeOff = "Plan mode off";

    /// <summary>
    /// Gets the accessible name of the plan-mode toggle: the label the toggle shows in this state first, so the
    /// name contains the visible words (WCAG 2.3, Label in Name: a speech-input user says what the button
    /// shows), then what approving a plan gates.
    /// </summary>
    /// <param name="armed">Whether plan mode is armed.</param>
    /// <returns>The accessible name, for example "Plan mode off: hold each plan for my approval before it runs".</returns>
    public static string PlanModeName(bool armed) =>
        (armed ? PlanModeOn : PlanModeOff) + ": hold each plan for my approval before it runs";

    /// <summary>The progress line while a plan is held at the gate: the count gives way to the decision that is owed.</summary>
    public const string AwaitingApproval = "Plan ready — awaiting your approval";

    /// <summary>The label of the control that approves the held plan and submits it as the run.</summary>
    public const string Approve = "Approve and run";

    /// <summary>The accessible name of the approve control: the visible label first, so the name contains the words the button shows (WCAG 2.3).</summary>
    public const string ApproveName = "Approve and run the plan";

    /// <summary>The label of the control that rejects the held plan.</summary>
    public const string Reject = "Reject";

    /// <summary>The accessible name of the reject control.</summary>
    public const string RejectName = "Reject plan";

    /// <summary>The label of the control that adds a step to the held plan.</summary>
    public const string AddStep = "Add step";

    /// <summary>The accessible name of the control that removes one step of the held plan.</summary>
    public const string RemoveStepName = "Remove step";

    /// <summary>The accessible name of the control that moves one step of the held plan up.</summary>
    public const string MoveStepUpName = "Move step up";

    /// <summary>The accessible name of the control that moves one step of the held plan down.</summary>
    public const string MoveStepDownName = "Move step down";

    /// <summary>The accessible name of the editor of one held step's text.</summary>
    public const string StepTextName = "Step text";

    /// <summary>The notice shown when a planning turn ended without a plan to hold.</summary>
    public const string NoPlanProduced = "The agent did not produce a plan. Plan mode is still on.";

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
