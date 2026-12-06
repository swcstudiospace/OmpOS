using Autonogrammer.Contracts.Ui;
using Autonogrammer.GenUi;
using Autonogrammer.Native.Tests.Settings;
using Autonogrammer.Native.Tests.Workspace;
using Autonogrammer.Native.Views.AgentPanel;
using Autonogrammer.Presentation.AgentPanel;
using Avalonia.Controls;
using Avalonia.Headless;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.AgentPanel;

/// <summary>
/// Phase 99-04: the Planner panel's gate surface — the plan-mode toggle in the header bar, the held plan
/// rendered as step editors with approve and reject actions, and the rule that what gets submitted is
/// the text in the editors, not the text the engine proposed.
/// </summary>
public sealed class PlannerPanelGateViewTests
{
    private static PlanStep Step(string id, string text) => new() { Id = id, Text = text, Status = PlanStepStatus.Pending };

    private static UiTree TreeWith(params UiBlock[] blocks) => UiTree.Empty with { Blocks = blocks };

    /// <summary>A panel model whose gate holds a two-step proposal, with the panel already updated from the tree.</summary>
    private static PlannerPanelModel ModelWithProposal(out PlanGateModel gate)
    {
        gate = new PlanGateModel();
        var panel = new PlannerPanelModel(gate);
        panel.SetPlanMode(true);
        gate.TryBeginPlanning("build the thing", UiTree.Empty).ShouldBeTrue();
        var tree = TreeWith(
            new UserMessageBlock { Id = "u1", Text = "build the thing" },
            new PlanBlock { Id = "plan-1", Steps = [Step("s1", "read"), Step("s2", "write")] });
        panel.Update(tree);
        gate.CompletePlanning(tree);
        panel.HasProposal.ShouldBeTrue();
        return panel;
    }

    /// <summary>The header bar's plan-mode toggle arms and disarms the gate, its label following the state.</summary>
    [Fact]
    public async Task PlanModeToggleArmsAndDisarmsTheGate()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var model = new PlannerPanelModel();
            var view = new PlannerPanelView { DataContext = model };
            var window = ViewHost.Show(view);

            view.PlanModeToggle.Content.ShouldBe(PlannerCopy.PlanModeOff);
            model.IsPlanModeArmed.ShouldBeFalse();

            SettingsTree.Click(window, view.PlanModeToggle);

            model.IsPlanModeArmed.ShouldBeTrue();
            view.PlanModeToggle.Content.ShouldBe(PlannerCopy.PlanModeOn);

            SettingsTree.Click(window, view.PlanModeToggle);

            model.IsPlanModeArmed.ShouldBeFalse();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>A held plan renders as editors; editing a step and approving submits the edited text.</summary>
    [Fact]
    public async Task ApproveSubmitsTheEditedStepText()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var model = ModelWithProposal(out _);
            string? submitted = null;
            model.ExecutionApproved += (_, e) => submitted = e.Prompt;
            var view = new PlannerPanelView { DataContext = model };
            var window = ViewHost.Show(view);

            view.StepEditors.Select(static box => box.Text).ShouldBe(["read", "write"]);
            view.StepRows.ShouldBeEmpty("a held plan shows editors, not checklist rows");

            view.StepEditors[1].Text = "write the parser";
            SettingsTree.Click(window, view.ApproveGate);

            submitted.ShouldNotBeNull();
            submitted.ShouldContain("1. read\n2. write the parser");
            model.HasProposal.ShouldBeFalse();
            view.StepEditors.ShouldBeEmpty();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Rejecting from the view discards the held plan and raises no submission.</summary>
    [Fact]
    public async Task RejectFromTheViewDiscardsWithoutSubmitting()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var model = ModelWithProposal(out var gate);
            var raised = false;
            model.ExecutionApproved += (_, _) => raised = true;
            var view = new PlannerPanelView { DataContext = model };
            var window = ViewHost.Show(view);

            SettingsTree.Click(window, SettingsTree.Named<Button>(view, PlannerCopy.RejectName));

            raised.ShouldBeFalse();
            model.HasProposal.ShouldBeFalse();
            gate.SubmittedSteps.ShouldBeNull();
            view.StepEditors.ShouldBeEmpty();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Adding a step renders a blank editor and disables approve until the step is named.</summary>
    [Fact]
    public async Task AddedStepBlocksApproveUntilNamed()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var model = ModelWithProposal(out _);
            var view = new PlannerPanelView { DataContext = model };
            var window = ViewHost.Show(view);

            view.ApproveGate.IsEnabled.ShouldBeTrue();

            SettingsTree.Click(window, SettingsTree.Named<Button>(view, PlannerCopy.AddStep));

            view.StepEditors.Count.ShouldBe(3);
            view.ApproveGate.IsEnabled.ShouldBeFalse();

            // Named the way a user names it: focus the new editor and type into it.
            view.StepEditors[2].Focus();
            window.KeyTextInput("ship it");

            view.ApproveGate.IsEnabled.ShouldBeTrue();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }
}
