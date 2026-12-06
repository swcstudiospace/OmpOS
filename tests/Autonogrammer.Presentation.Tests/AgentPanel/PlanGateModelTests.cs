using Autonogrammer.Contracts.Ui;
using Autonogrammer.GenUi;
using Autonogrammer.Presentation.AgentPanel;
using Shouldly;
using Xunit;

namespace Autonogrammer.Presentation.Tests.AgentPanel;

/// <summary>
/// Phase 99-04: the plan-mode gate's state machine — a send is gated only while armed, the planning turn's
/// plan is held as a proposal, and only an explicit approve produces a submission, carrying the steps
/// exactly as edited. The no-silent-approval cases are pinned directly: editing never submits, disarming
/// or rejecting discards, tree churn and repeated observation never approve, and a fresh gate — a
/// reconnected or restored session — starts off with nothing held.
/// </summary>
public sealed class PlanGateModelTests
{
    private static PlanStep Step(string id, string text, PlanStepStatus status = PlanStepStatus.Pending) =>
        new() { Id = id, Text = text, Status = status };

    private static UiTree TreeWith(params UiBlock[] blocks) => UiTree.Empty with { Blocks = blocks };

    private static PlanBlock Plan(string id, params PlanStep[] steps) => new() { Id = id, Steps = steps };

    private static UserMessageBlock User(string id, string text) => new() { Id = id, Text = text };

    /// <summary>A gate driven to a held proposal of three steps for the request "build the thing".</summary>
    private static PlanGateModel ProposedGate()
    {
        var gate = new PlanGateModel();
        gate.SetArmed(true);
        var before = TreeWith(User("u0", "earlier"), Plan("plan-0", Step("x1", "old step")));
        gate.TryBeginPlanning("build the thing", before).ShouldBeTrue();
        gate.CompletePlanning(TreeWith(
            User("u0", "earlier"),
            Plan("plan-0", Step("x1", "old step")),
            User("u1", "build the thing"),
            Plan("plan-1", Step("s1", "read"), Step("s2", "write"), Step("s3", "test"))));
        gate.State.ShouldBe(PlanGateState.Proposed);
        return gate;
    }

    /// <summary>The gate starts off: nothing gates, nothing is held, nothing can be approved.</summary>
    [Fact]
    public void GateStartsOffAndNothingIsHeld()
    {
        var gate = new PlanGateModel();

        gate.State.ShouldBe(PlanGateState.Off);
        gate.IsArmed.ShouldBeFalse();
        gate.HasProposal.ShouldBeFalse();
        gate.TryBeginPlanning("anything", UiTree.Empty).ShouldBeFalse();
        gate.Approve().ShouldBeNull();
        gate.SubmittedSteps.ShouldBeNull();
    }

    /// <summary>Armed, a send begins planning; the turn's own plan block is captured as the proposal.</summary>
    [Fact]
    public void ArmedGateCapturesTheTurnsPlanAsAProposal()
    {
        var gate = ProposedGate();

        gate.Request.ShouldBe("build the thing");
        gate.ProposalBlockId.ShouldBe("plan-1");
        gate.ProposedSteps.Select(static step => step.Text).ShouldBe(["read", "write", "test"]);
        gate.CanApprove.ShouldBeTrue();
        gate.SubmittedSteps.ShouldBeNull("a held plan is not a submission");
    }

    /// <summary>A planning turn that ends without a new plan block returns to armed and remembers the miss.</summary>
    [Fact]
    public void PlanningTurnWithoutAPlanIsAMiss()
    {
        var gate = new PlanGateModel();
        gate.SetArmed(true);
        gate.TryBeginPlanning("chat", UiTree.Empty).ShouldBeTrue();

        gate.CompletePlanning(TreeWith(User("u1", "chat"), new MarkdownBlock { Id = "m1", Markdown = "just words" }));

        gate.State.ShouldBe(PlanGateState.Armed);
        gate.PlanningMissed.ShouldBeTrue();
        gate.HasProposal.ShouldBeFalse();
        gate.Approve().ShouldBeNull();
    }

    /// <summary>A planning turn whose tree still ends with the plan that predates it captured nothing: the old plan is not re-proposed.</summary>
    [Fact]
    public void PlanningTurnThatLeavesOnlyTheOldPlanIsAMiss()
    {
        var gate = new PlanGateModel();
        gate.SetArmed(true);
        var tree = TreeWith(User("u0", "earlier"), Plan("plan-0", Step("x1", "old step")));
        gate.TryBeginPlanning("again", tree).ShouldBeTrue();

        gate.CompletePlanning(tree);

        gate.State.ShouldBe(PlanGateState.Armed);
        gate.PlanningMissed.ShouldBeTrue();
        gate.HasProposal.ShouldBeFalse();
    }

    /// <summary>A stopped planning turn holds nothing, however much of a plan had streamed.</summary>
    [Fact]
    public void AbandonedPlanningHoldsNothing()
    {
        var gate = new PlanGateModel();
        gate.SetArmed(true);
        gate.TryBeginPlanning("build", UiTree.Empty).ShouldBeTrue();

        gate.AbandonPlanning();

        gate.State.ShouldBe(PlanGateState.Armed);
        gate.PlanningMissed.ShouldBeTrue();
        gate.HasProposal.ShouldBeFalse();
        gate.Approve().ShouldBeNull();
    }

    /// <summary>No run without approval: a held plan produces no submission and binds nothing until Approve runs.</summary>
    [Fact]
    public void NoSubmissionExistsBeforeAnExplicitApprove()
    {
        var gate = ProposedGate();

        gate.SubmittedSteps.ShouldBeNull();
        gate.SubmittedSourceBlockId.ShouldBeNull();

        var approval = gate.Approve();

        approval.ShouldNotBeNull();
        gate.SubmittedSteps.ShouldBe(approval.Steps);
        gate.State.ShouldBe(PlanGateState.Armed);
        gate.HasProposal.ShouldBeFalse();
    }

    /// <summary>The edited plan is what gets submitted: text edits, a removal, a reorder and an addition all reach the approval, in order.</summary>
    [Fact]
    public void EditedPlanIsWhatGetsSubmitted()
    {
        var gate = ProposedGate();

        gate.UpdateStepText("s2", "write the parser");
        gate.RemoveStep("s1");
        gate.MoveStep("s3", -1);
        var added = gate.AddStep().ShouldNotBeNull();
        gate.UpdateStepText(added.Id, "ship it");

        var approval = gate.Approve().ShouldNotBeNull();

        approval.Steps.Select(static step => step.Text).ShouldBe(["test", "write the parser", "ship it"]);
        approval.Prompt.ShouldBe(PlanGateModel.ExecutionPrompt("build the thing", approval.Steps));
        approval.Prompt.ShouldStartWith("build the thing");
        approval.Prompt.ShouldContain("1. test\n2. write the parser\n3. ship it");
    }

    /// <summary>Editing a held plan never approves it: the gate stays proposed and nothing is submitted.</summary>
    [Fact]
    public void EditingNeverApproves()
    {
        var gate = ProposedGate();

        gate.UpdateStepText("s1", "read harder");
        gate.MoveStep("s1", 1);
        gate.RemoveStep("s3");
        gate.AddStep();

        gate.State.ShouldBe(PlanGateState.Proposed);
        gate.SubmittedSteps.ShouldBeNull();
    }

    /// <summary>Rejecting discards the plan, submits nothing, and leaves the gate armed for ordinary chat.</summary>
    [Fact]
    public void RejectDiscardsTheProposalAndSubmitsNothing()
    {
        var gate = ProposedGate();

        gate.Reject();

        gate.State.ShouldBe(PlanGateState.Armed);
        gate.HasProposal.ShouldBeFalse();
        gate.ProposedSteps.ShouldBeEmpty();
        gate.SubmittedSteps.ShouldBeNull();
        gate.Approve().ShouldBeNull();
    }

    /// <summary>Disarming while a plan is held discards it: dismissing the gate is never an approval.</summary>
    [Fact]
    public void DisarmingWhileProposedDiscardsWithoutApproving()
    {
        var gate = ProposedGate();

        gate.SetArmed(false);

        gate.State.ShouldBe(PlanGateState.Off);
        gate.HasProposal.ShouldBeFalse();
        gate.SubmittedSteps.ShouldBeNull();
        gate.Approve().ShouldBeNull();
    }

    /// <summary>A blank step blocks approval rather than being dropped silently; giving it text unblocks.</summary>
    [Fact]
    public void ABlankStepBlocksApproval()
    {
        var gate = ProposedGate();
        var added = gate.AddStep().ShouldNotBeNull();

        gate.CanApprove.ShouldBeFalse();
        gate.Approve().ShouldBeNull();
        gate.State.ShouldBe(PlanGateState.Proposed);

        gate.UpdateStepText(added.Id, "document it");

        gate.CanApprove.ShouldBeTrue();
        gate.Approve().ShouldNotBeNull();
    }

    /// <summary>
    /// No approval with time or churn: a held plan observed against changing trees, edited and left alone
    /// stays held. (The gate holds no clock at all; this pins the observable half of that construction.)
    /// </summary>
    [Fact]
    public void ObservationAndChurnNeverApprove()
    {
        var gate = ProposedGate();
        var trees = new[]
        {
            UiTree.Empty,
            TreeWith(User("u9", "unrelated")),
            TreeWith(Plan("plan-1", Step("s1", "read"), Step("s2", "write"), Step("s3", "test"))),
        };

        foreach (var tree in trees)
        {
            gate.ObserveTree(tree);
            gate.CompletePlanning(tree);
        }

        gate.State.ShouldBe(PlanGateState.Proposed);
        gate.SubmittedSteps.ShouldBeNull();
    }

    /// <summary>
    /// No approval on restore: a fresh gate — what a reconnected or restored session gets — starts off over
    /// a tree that already contains a plan, holds nothing, and cannot approve.
    /// </summary>
    [Fact]
    public void AFreshGateOverAPlanTreeStartsOffWithNothingHeld()
    {
        var tree = TreeWith(User("u1", "build"), Plan("plan-1", Step("s1", "read")));
        var gate = new PlanGateModel();

        gate.CompletePlanning(tree);
        gate.ObserveTree(tree);

        gate.State.ShouldBe(PlanGateState.Off);
        gate.HasProposal.ShouldBeFalse();
        gate.TryBeginPlanning("build", tree).ShouldBeFalse();
        gate.Approve().ShouldBeNull();
    }

    /// <summary>The submitted binding holds while the tree's latest plan is the proposal's block and ends when a new plan supersedes it.</summary>
    [Fact]
    public void SubmittedBindingEndsWhenANewPlanSupersedes()
    {
        var gate = ProposedGate();
        gate.Approve().ShouldNotBeNull();

        gate.ObserveTree(TreeWith(User("u2", "approved"), Plan("plan-1", Step("s1", "read"))));
        gate.SubmittedSteps.ShouldNotBeNull();

        gate.ObserveTree(TreeWith(
            User("u2", "approved"),
            Plan("plan-1", Step("s1", "read")),
            Plan("plan-2", Step("s1", "read", PlanStepStatus.InProgress))));
        gate.SubmittedSteps.ShouldBeNull();
    }

    /// <summary>The planning prompt wraps the request in the plan-and-stop instruction; the request itself is carried whole.</summary>
    [Fact]
    public void PlanningPromptWrapsTheRequest()
    {
        var prompt = PlanGateModel.PlanningPrompt("build the thing");

        prompt.ShouldContain("build the thing");
        prompt.ShouldContain("do not execute any step");
        prompt.ShouldEndWith("build the thing");
    }
}
