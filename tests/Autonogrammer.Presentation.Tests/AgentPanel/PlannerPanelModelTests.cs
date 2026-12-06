using Autonogrammer.Contracts.Ui;
using Autonogrammer.GenUi;
using Autonogrammer.Presentation.AgentPanel;
using Shouldly;
using Xunit;

namespace Autonogrammer.Presentation.Tests.AgentPanel;

/// <summary>
/// Phase 99-03: the Planner panel model projects the tree's latest plan with progress and step rows, stays
/// expanded while a plan is active, collapses when the plan completes, and remembers the user's toggle per plan.
/// </summary>
public sealed class PlannerPanelModelTests
{
    private static PlanStep Step(string id, string text, PlanStepStatus status = PlanStepStatus.Pending) =>
        new() { Id = id, Text = text, Status = status };

    private static UiTree TreeWith(params UiBlock[] blocks) => UiTree.Empty with { Blocks = blocks };

    private static PlanBlock ActivePlan(string id = "plan-1") => new()
    {
        Id = id,
        Steps =
        [
            Step("s1", "read", PlanStepStatus.Completed),
            Step("s2", "write", PlanStepStatus.Completed),
            Step("s3", "test", PlanStepStatus.InProgress),
            Step("s4", "ship"),
        ],
    };

    /// <summary>Without a plan block there is no panel.</summary>
    [Fact]
    public void NoPlanBlockMeansNoPanel()
    {
        var model = new PlannerPanelModel();

        model.Update(TreeWith(new UserMessageBlock { Id = "u1", Text = "hi" }));

        model.HasPlan.ShouldBeFalse();
        model.Snapshot.ShouldBeNull();
        model.IsExpanded.ShouldBeFalse();
    }

    /// <summary>An active plan is expanded, reports its progress, and rows carry glyph keys and status words.</summary>
    [Fact]
    public void ActivePlanIsExpandedWithProgressAndRows()
    {
        var model = new PlannerPanelModel();

        model.Update(TreeWith(new UserMessageBlock { Id = "u1", Text = "go" }, ActivePlan()));

        model.HasPlan.ShouldBeTrue();
        model.Snapshot.ShouldNotBeNull().IsActive.ShouldBeTrue();
        model.IsExpanded.ShouldBeTrue();
        model.PlanBlockIndex.ShouldBe(1);
        model.ProgressText.ShouldBe("2 of 4 steps done");
        model.Rows.Select(static row => row.StatusText).ShouldBe(["Done", "Done", "Running", "Waiting"]);
        model.Rows.Select(static row => row.IconKey).ShouldBe([StatusIcon.Check, StatusIcon.Check, StatusIcon.Running, StatusIcon.Clock]);
    }

    /// <summary>A completed plan is no longer active and the panel collapses on its own.</summary>
    [Fact]
    public void CompletedPlanCollapses()
    {
        var model = new PlannerPanelModel();
        var done = new PlanBlock
        {
            Id = "plan-1",
            Steps = [Step("s1", "read", PlanStepStatus.Completed), Step("s2", "write", PlanStepStatus.Completed)],
        };

        model.Update(TreeWith(done));

        model.HasPlan.ShouldBeTrue();
        model.Snapshot.ShouldNotBeNull().IsActive.ShouldBeFalse();
        model.IsExpanded.ShouldBeFalse();
        model.ProgressText.ShouldBe("2 of 2 steps done");
    }

    /// <summary>The user's collapse choice survives plan updates for the same plan and resets for a new plan.</summary>
    [Fact]
    public void UserToggleIsRememberedPerPlan()
    {
        var model = new PlannerPanelModel();
        model.Update(TreeWith(ActivePlan()));
        model.IsExpanded.ShouldBeTrue();

        model.ToggleExpanded();
        model.IsExpanded.ShouldBeFalse();

        model.Update(TreeWith(ActivePlan()));
        model.IsExpanded.ShouldBeFalse();

        model.Update(TreeWith(ActivePlan("plan-2")));
        model.IsExpanded.ShouldBeTrue();
    }

    /// <summary>With two plan blocks in the tree the panel projects the latest one.</summary>
    [Fact]
    public void LatestPlanBlockWins()
    {
        var model = new PlannerPanelModel();

        model.Update(TreeWith(ActivePlan("plan-1"), new UserMessageBlock { Id = "u2", Text = "again" }, ActivePlan("plan-2")));

        model.Snapshot.ShouldNotBeNull().Plan.Id.ShouldBe("plan-2");
        model.PlanBlockIndex.ShouldBe(2);
    }
}
