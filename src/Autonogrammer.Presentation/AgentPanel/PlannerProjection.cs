using Autonogrammer.Contracts.Ui;
using Autonogrammer.GenUi;

namespace Autonogrammer.Presentation.AgentPanel;

/// <summary>
/// The Planner panel's reading of one folded tree: the session's latest plan — the last plan block in
/// the tree that has steps — with its rows, its progress and where it sits in the transcript (the index
/// a step click scrolls to). Pure: the same tree always yields the same snapshot.
/// </summary>
public static class PlannerProjection
{
    /// <summary>Reads the latest plan of the tree, or null when the session has no plan with steps.</summary>
    /// <param name="tree">The folded UI tree.</param>
    /// <returns>The snapshot, or null.</returns>
    public static PlannerSnapshot? FromTree(UiTree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        for (var i = tree.Blocks.Count - 1; i >= 0; i--)
        {
            if (tree.Blocks[i] is PlanBlock plan && plan.Steps.Count > 0)
            {
                return Snapshot(plan, i);
            }
        }

        return null;
    }

    /// <summary>
    /// Builds the checklist rows of one plan block: the rows the Planner panel and the transcript plan
    /// card both render, so the two surfaces show the same steps with the same statuses.
    /// </summary>
    /// <param name="plan">The plan block.</param>
    /// <returns>The rows, in plan order.</returns>
    public static IReadOnlyList<PlannerStepRow> RowsOf(PlanBlock plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var rows = new PlannerStepRow[plan.Steps.Count];
        for (var i = 0; i < plan.Steps.Count; i++)
        {
            rows[i] = RowOf(plan.Steps[i]);
        }

        return rows;
    }

    private static PlannerSnapshot Snapshot(PlanBlock plan, int blockIndex)
    {
        var completed = 0;
        foreach (var step in plan.Steps)
        {
            if (step.Status == PlanStepStatus.Completed)
            {
                completed++;
            }
        }

        return new PlannerSnapshot
        {
            Plan = plan,
            BlockIndex = blockIndex,
            Rows = RowsOf(plan),
            CompletedCount = completed,
            ProgressText = PlannerCopy.Progress(completed, plan.Steps.Count),
        };
    }

    private static PlannerStepRow RowOf(PlanStep step)
    {
        var statusText = step.Status switch
        {
            PlanStepStatus.Completed => PlannerCopy.Done,
            PlanStepStatus.InProgress => PlannerCopy.Running,
            _ => PlannerCopy.Waiting,
        };
        var iconKey = step.Status switch
        {
            PlanStepStatus.Completed => StatusIcon.Check,
            PlanStepStatus.InProgress => StatusIcon.Running,
            _ => StatusIcon.Clock,
        };
        var priorityText = step.Priority is { } priority ? PlannerCopy.Priority(priority) : null;
        return new PlannerStepRow
        {
            StepId = step.Id,
            Text = step.Text,
            Status = step.Status,
            StatusText = statusText,
            IconKey = iconKey,
            PriorityText = priorityText,
            AccessibleName = priorityText is null
                ? $"{step.Text}, {statusText}"
                : $"{step.Text}, {statusText}, {priorityText}",
        };
    }
}

