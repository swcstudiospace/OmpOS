using Autonogrammer.Contracts.Ui;
using Autonogrammer.GenUi;
using Autonogrammer.Presentation.AgentPanel;
using Autonogrammer.UI.Components.Thread;
using Bunit;
using Microsoft.AspNetCore.Components;
using Shouldly;
using Xunit;

namespace Autonogrammer.UI.Tests;

/// <summary>
/// The Planner panel (Phase 99-05): the web rendering of the desktop Planner panel over the same
/// <see cref="PlannerPanelModel"/> and <see cref="PlanGateModel"/> - the checklist with its progress count and
/// collapse, the plan-mode toggle in the always-shown header, and the gate as inline panel state: the held plan's
/// steps as editors, approval only on the approve click, rejection discarding without submitting.
/// </summary>
public sealed class PlannerPanelTests : UiTestContext
{
    private static PlanStep Step(string id, string text, PlanStepStatus status = PlanStepStatus.Pending, PlanStepPriority? priority = null) =>
        new() { Id = id, Text = text, Status = status, Priority = priority };

    private static UiTree TreeWithPlan(params PlanStep[] steps) => new()
    {
        Blocks =
        [
            new UserMessageBlock { Id = "u-1", Text = "Do the thing" },
            new PlanBlock { Id = "plan-1", Steps = steps },
        ],
    };

    private static PlannerPanelModel PanelWithPlan(params PlanStep[] steps)
    {
        var model = new PlannerPanelModel();
        model.Update(TreeWithPlan(steps));
        return model;
    }

    private static (PlannerPanelModel Model, PlanGateModel Gate) PanelWithProposal()
    {
        var gate = new PlanGateModel();
        var model = new PlannerPanelModel(gate);
        gate.SetArmed(true);
        gate.TryBeginPlanning("Do the thing", UiTree.Empty).ShouldBeTrue();
        var tree = TreeWithPlan(Step("s1", "Read the spec"), Step("s2", "Write the code"));
        gate.CompletePlanning(tree);
        model.Update(tree);
        model.HasProposal.ShouldBeTrue();
        return (model, gate);
    }

    /// <summary>The checklist shows the plan's steps with a glyph and a status word each, under the heading and the progress count.</summary>
    [Fact]
    public void TheChecklistShowsStepsStatusesAndProgress()
    {
        var model = PanelWithPlan(
            Step("s1", "Read the spec", PlanStepStatus.Completed, PlanStepPriority.High),
            Step("s2", "Write the code", PlanStepStatus.InProgress),
            Step("s3", "Ship it"));
        var cut = Render<PlannerPanel>(parameters => parameters.Add(p => p.Model, model));

        cut.Find(".autonogrammer-planner-heading").TextContent.ShouldBe(PlannerCopy.Heading);
        cut.Find(".autonogrammer-planner-progress").TextContent.ShouldBe("1 of 3 steps done");
        var rows = cut.FindAll(".autonogrammer-planner-row");
        rows.Count.ShouldBe(3);
        for (var i = 0; i < rows.Count; i++)
        {
            rows[i].GetAttribute("aria-label").ShouldBe(model.Rows[i].AccessibleName);
            rows[i].QuerySelector("svg")!.GetAttribute("data-icon").ShouldBe(model.Rows[i].IconKey);
        }

        rows[0].TextContent.ShouldContain(PlannerCopy.Done);
        rows[0].TextContent.ShouldContain("High priority");
        rows[1].TextContent.ShouldContain(PlannerCopy.Running);
        rows[2].TextContent.ShouldContain(PlannerCopy.Waiting);
    }

    /// <summary>Collapsing hides the rows but keeps the progress count; expanding brings the rows back.</summary>
    [Fact]
    public void CollapseHidesTheRowsButKeepsTheProgress()
    {
        var model = PanelWithPlan(Step("s1", "Read the spec", PlanStepStatus.InProgress), Step("s2", "Write the code"));
        var cut = Render<PlannerPanel>(parameters => parameters.Add(p => p.Model, model));
        cut.FindAll(".autonogrammer-planner-row").Count.ShouldBe(2);

        cut.Find("button[aria-label='" + PlannerCopy.CollapseName + "']").Click();
        cut.FindAll(".autonogrammer-planner-row").ShouldBeEmpty();
        cut.Find(".autonogrammer-planner-progress").TextContent.ShouldBe("0 of 2 steps done");

        cut.Find("button[aria-label='" + PlannerCopy.ExpandName + "']").Click();
        cut.FindAll(".autonogrammer-planner-row").Count.ShouldBe(2);
    }

    /// <summary>A step click raises the activation with the clicked row, so the shell can scroll the transcript to the plan block.</summary>
    [Fact]
    public void AStepClickRaisesTheActivationWithTheRow()
    {
        var model = PanelWithPlan(Step("s1", "Read the spec"), Step("s2", "Write the code"));
        PlannerStepRow? activated = null;
        var cut = Render<PlannerPanel>(parameters => parameters
            .Add(p => p.Model, model)
            .Add(p => p.OnStepActivated, EventCallback.Factory.Create<PlannerStepRow>(this, row => activated = row)));

        cut.FindAll(".autonogrammer-planner-row")[1].Click();

        activated.ShouldNotBeNull();
        activated!.StepId.ShouldBe("s2");
    }

    /// <summary>The header bar shows before any plan exists, and its toggle arms and disarms the session's gate.</summary>
    [Fact]
    public void TheHeaderShowsBeforeAnyPlanAndTheToggleArmsTheGate()
    {
        var model = new PlannerPanelModel();
        var cut = Render<PlannerPanel>(parameters => parameters.Add(p => p.Model, model));

        var toggle = cut.Find("button[aria-label='" + PlannerCopy.PlanModeName(model.IsPlanModeArmed) + "']");
        toggle.TextContent.ShouldContain(PlannerCopy.PlanModeOff);
        toggle.GetAttribute("aria-pressed").ShouldBe("false");
        cut.FindAll(".autonogrammer-planner-row").ShouldBeEmpty();

        toggle.Click();

        model.Gate.IsArmed.ShouldBeTrue();
        var armed = cut.Find("button[aria-label='" + PlannerCopy.PlanModeName(model.IsPlanModeArmed) + "']");
        armed.TextContent.ShouldContain(PlannerCopy.PlanModeOn);
        armed.GetAttribute("aria-pressed").ShouldBe("true");
    }

    /// <summary>
    /// A held plan shows as editors. Rendering it and editing a step submit nothing; only the approve click
    /// raises the execution, carrying the steps exactly as the user left them.
    /// </summary>
    [Fact]
    public void AProposalSubmitsOnlyOnTheApproveClickWithTheEditedSteps()
    {
        var (model, _) = PanelWithProposal();
        string? submitted = null;
        model.ExecutionApproved += (_, e) => submitted = e.Prompt;
        var cut = Render<PlannerPanel>(parameters => parameters.Add(p => p.Model, model));

        var editors = cut.FindAll(".autonogrammer-planner-editor input");
        editors.Count.ShouldBe(2);
        editors[0].GetAttribute("value").ShouldBe("Read the spec");
        cut.Find(".autonogrammer-planner-progress").TextContent.ShouldBe(PlannerCopy.AwaitingApproval);
        submitted.ShouldBeNull("rendering a held plan never submits it");

        editors[0].Change("Read the spec carefully");
        submitted.ShouldBeNull("editing a held plan never submits it");
        model.Gate.ProposedSteps[0].Text.ShouldBe("Read the spec carefully");

        cut.Find("button[aria-label='" + PlannerCopy.ApproveName + "']").Click();

        submitted.ShouldNotBeNull();
        submitted!.ShouldContain("Read the spec carefully");
        submitted.ShouldContain("Write the code");
        model.HasProposal.ShouldBeFalse();
    }

    /// <summary>A blank step blocks approval instead of being dropped silently; the approve action disables until it has text.</summary>
    [Fact]
    public void ABlankStepBlocksApproval()
    {
        var (model, _) = PanelWithProposal();
        var cut = Render<PlannerPanel>(parameters => parameters.Add(p => p.Model, model));
        var approve = cut.Find("button[aria-label='" + PlannerCopy.ApproveName + "']");
        approve.HasAttribute("disabled").ShouldBeFalse();

        cut.FindAll(".autonogrammer-planner-editor input")[0].Change(string.Empty);

        model.CanApprovePlan.ShouldBeFalse();
        cut.Find("button[aria-label='" + PlannerCopy.ApproveName + "']").HasAttribute("disabled").ShouldBeTrue();
    }

    /// <summary>Rejecting a held plan discards it and submits nothing.</summary>
    [Fact]
    public void RejectingAProposalDiscardsItAndSubmitsNothing()
    {
        var (model, gate) = PanelWithProposal();
        string? submitted = null;
        model.ExecutionApproved += (_, e) => submitted = e.Prompt;
        var cut = Render<PlannerPanel>(parameters => parameters.Add(p => p.Model, model));

        cut.Find("button[aria-label='" + PlannerCopy.RejectName + "']").Click();

        submitted.ShouldBeNull();
        gate.HasProposal.ShouldBeFalse();
        gate.State.ShouldBe(PlanGateState.Armed);
        cut.FindAll(".autonogrammer-planner-editor").ShouldBeEmpty();
    }

    /// <summary>Steps of a held plan move and are removed through the panel, and a step can be added; approval follows the edited shape.</summary>
    [Fact]
    public void AProposalStepsMoveRemoveAndAdd()
    {
        var (model, gate) = PanelWithProposal();
        var cut = Render<PlannerPanel>(parameters => parameters.Add(p => p.Model, model));

        cut.FindAll("button[aria-label='" + PlannerCopy.MoveStepDownName + "']")[0].Click();
        gate.ProposedSteps.Select(step => step.Id).ShouldBe(["s2", "s1"]);

        cut.FindAll("button[aria-label='" + PlannerCopy.RemoveStepName + "']")[0].Click();
        gate.ProposedSteps.Select(step => step.Id).ShouldBe(["s1"]);

        cut.Find("button[aria-label='" + PlannerCopy.AddStep + "']").Click();
        gate.ProposedSteps.Count.ShouldBe(2);
        gate.ProposedSteps[1].Text.ShouldBe(string.Empty);
        model.CanApprovePlan.ShouldBeFalse("the added blank step blocks approval until it has text");
    }

    /// <summary>Without a host send channel the held plan still shows, with its approve action disabled rather than faked.</summary>
    [Fact]
    public void WithoutASendChannelApproveIsDisabled()
    {
        var (model, _) = PanelWithProposal();
        var cut = Render<PlannerPanel>(parameters => parameters
            .Add(p => p.Model, model)
            .Add(p => p.GateSubmissionEnabled, false));

        cut.FindAll(".autonogrammer-planner-editor input").Count.ShouldBe(2);
        cut.Find("button[aria-label='" + PlannerCopy.ApproveName + "']").HasAttribute("disabled").ShouldBeTrue();
    }
}
