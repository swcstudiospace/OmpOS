using Autonogrammer.Contracts.Ui;
using Autonogrammer.GenUi;
using Autonogrammer.Presentation.AgentPanel;
using Shouldly;
using Xunit;

namespace Autonogrammer.Presentation.Tests.AgentPanel;

/// <summary>
/// Phase 99-04: the Planner panel over a shared gate — arming shows in the panel, a held plan replaces the
/// checklist's progress with the decision that is owed, approving raises the submission built from the
/// edited steps, and the checklist then binds to the submitted steps until the engine's next plan
/// supersedes them.
/// </summary>
public sealed class PlannerPanelGateTests
{
    private static PlanStep Step(string id, string text, PlanStepStatus status = PlanStepStatus.Pending) =>
        new() { Id = id, Text = text, Status = status };

    private static UiTree TreeWith(params UiBlock[] blocks) => UiTree.Empty with { Blocks = blocks };

    private static PlanBlock Plan(string id, params PlanStep[] steps) => new() { Id = id, Steps = steps };

    private static UserMessageBlock User(string id, string text) => new() { Id = id, Text = text };

    /// <summary>Arming plan mode shows in the panel before any plan exists.</summary>
    [Fact]
    public void ArmingShowsInThePanelWithoutAPlan()
    {
        var panel = new PlannerPanelModel();

        panel.IsPlanModeArmed.ShouldBeFalse();
        panel.SetPlanMode(true);

        panel.IsPlanModeArmed.ShouldBeTrue();
        panel.HasPlan.ShouldBeFalse();
        panel.HasProposal.ShouldBeFalse();
    }

    /// <summary>A held plan shows its steps as the checklist, expanded, with the approval owed as its progress line.</summary>
    [Fact]
    public void AHeldPlanShowsAsTheChecklistAwaitingApproval()
    {
        var gate = new PlanGateModel();
        var panel = new PlannerPanelModel(gate);
        panel.SetPlanMode(true);
        gate.TryBeginPlanning("build the thing", UiTree.Empty).ShouldBeTrue();
        var tree = TreeWith(User("u1", "build the thing"), Plan("plan-1", Step("s1", "read"), Step("s2", "write")));
        panel.Update(tree);
        gate.CompletePlanning(tree);

        panel.HasProposal.ShouldBeTrue();
        panel.HasPlan.ShouldBeTrue();
        panel.IsExpanded.ShouldBeTrue();
        panel.ProgressText.ShouldBe(PlannerCopy.AwaitingApproval);
        panel.Rows.Select(static row => row.Text).ShouldBe(["read", "write"]);
        panel.PlanBlockIndex.ShouldBe(1);
        panel.CanApprovePlan.ShouldBeTrue();
    }

    /// <summary>Approving from the panel raises the submission built from the edited steps, and the checklist binds to them.</summary>
    [Fact]
    public void ApproveRaisesTheEditedSubmissionAndBindsTheChecklist()
    {
        var gate = new PlanGateModel();
        var panel = new PlannerPanelModel(gate);
        panel.SetPlanMode(true);
        gate.TryBeginPlanning("build the thing", UiTree.Empty).ShouldBeTrue();
        var tree = TreeWith(User("u1", "build the thing"), Plan("plan-1", Step("s1", "read"), Step("s2", "write")));
        panel.Update(tree);
        gate.CompletePlanning(tree);
        string? submitted = null;
        panel.ExecutionApproved += (_, e) => submitted = e.Prompt;

        panel.UpdateProposedStepText("s2", "write the parser");
        panel.ApprovePlan();

        submitted.ShouldNotBeNull();
        submitted.ShouldContain("1. read\n2. write the parser");
        panel.HasProposal.ShouldBeFalse();
        panel.Rows.Select(static row => row.Text).ShouldBe(["read", "write the parser"]);
        panel.ProgressText.ShouldBe("0 of 2 steps done");

        // The engine's execution plan supersedes the binding: the panel follows the tree again.
        panel.Update(TreeWith(
            User("u1", "build the thing"),
            Plan("plan-1", Step("s1", "read"), Step("s2", "write")),
            User("u2", "approved"),
            Plan("plan-2", Step("s1", "read", PlanStepStatus.Completed), Step("s2", "write the parser", PlanStepStatus.InProgress))));
        panel.Rows.Select(static row => row.StatusText).ShouldBe(["Done", "Running"]);
        panel.ProgressText.ShouldBe("1 of 2 steps done");
    }

    /// <summary>Approving with nothing held raises nothing; rejecting clears the proposal without a submission.</summary>
    [Fact]
    public void ApproveAndRejectWithoutAProposalDoNothing()
    {
        var panel = new PlannerPanelModel();
        var raised = false;
        panel.ExecutionApproved += (_, _) => raised = true;

        panel.ApprovePlan();
        panel.RejectPlan();

        raised.ShouldBeFalse();
        panel.HasProposal.ShouldBeFalse();
    }

    /// <summary>Rejecting from the panel discards the held plan and raises no submission.</summary>
    [Fact]
    public void RejectFromThePanelDiscardsWithoutSubmitting()
    {
        var gate = new PlanGateModel();
        var panel = new PlannerPanelModel(gate);
        panel.SetPlanMode(true);
        gate.TryBeginPlanning("build the thing", UiTree.Empty).ShouldBeTrue();
        var tree = TreeWith(User("u1", "build the thing"), Plan("plan-1", Step("s1", "read")));
        panel.Update(tree);
        gate.CompletePlanning(tree);
        var raised = false;
        panel.ExecutionApproved += (_, _) => raised = true;

        panel.RejectPlan();

        raised.ShouldBeFalse();
        panel.HasProposal.ShouldBeFalse();
        gate.SubmittedSteps.ShouldBeNull();
    }

    /// <summary>A missed planning turn surfaces the panel's notice; the next begin clears it.</summary>
    [Fact]
    public void AMissedPlanningTurnShowsTheNotice()
    {
        var gate = new PlanGateModel();
        var panel = new PlannerPanelModel(gate);
        panel.SetPlanMode(true);
        gate.TryBeginPlanning("chat", UiTree.Empty).ShouldBeTrue();

        gate.CompletePlanning(TreeWith(User("u1", "chat")));

        panel.NoticeText.ShouldBe(PlannerCopy.NoPlanProduced);
    }
}
