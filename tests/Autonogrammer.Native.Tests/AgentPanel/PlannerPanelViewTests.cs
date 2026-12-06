using Autonogrammer.Contracts.Ui;
using Autonogrammer.GenUi;
using Autonogrammer.Native.Tests.Settings;
using Autonogrammer.Native.Tests.Workspace;
using Autonogrammer.Native.Views.AgentPanel;
using Autonogrammer.Presentation.AgentPanel;
using Avalonia.Controls;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.AgentPanel;

/// <summary>
/// Phase 99-03: the pinned Planner panel renders the model's rows with progress, toggles collapse through the
/// model, and raises the activated step so the host can jump the transcript to the plan block.
/// </summary>
public sealed class PlannerPanelViewTests
{
    private static PlannerPanelModel ModelWithActivePlan()
    {
        var model = new PlannerPanelModel();
        model.Update(UiTree.Empty with
        {
            Blocks =
            [
                new UserMessageBlock { Id = "u1", Text = "go" },
                new PlanBlock
                {
                    Id = "plan-1",
                    Steps =
                    [
                        new PlanStep { Id = "s1", Text = "read", Status = PlanStepStatus.Completed },
                        new PlanStep { Id = "s2", Text = "write", Status = PlanStepStatus.InProgress },
                        new PlanStep { Id = "s3", Text = "ship" },
                    ],
                },
            ],
        });
        return model;
    }

    /// <summary>The panel shows the heading, the progress count and one named button per step with its status.</summary>
    [Fact]
    public async Task PanelShowsProgressAndStepRows()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var view = new PlannerPanelView { DataContext = ModelWithActivePlan() };
            var window = ViewHost.Show(view);

            SettingsTree.Named<Button>(view, "Collapse plan").ShouldNotBeNull();
            SettingsTree.Named<Button>(view, "read, Done").ShouldNotBeNull();
            SettingsTree.Named<Button>(view, "write, Running").ShouldNotBeNull();
            SettingsTree.Named<Button>(view, "ship, Waiting").ShouldNotBeNull();
            SettingsTree.Texts(view).Contains("1 of 3 steps done", StringComparer.Ordinal).ShouldBeTrue();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>Activating a step row raises StepActivated with the step's id.</summary>
    [Fact]
    public async Task ActivatingAStepRaisesStepActivated()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var view = new PlannerPanelView { DataContext = ModelWithActivePlan() };
            var window = ViewHost.Show(view);
            string? activated = null;
            view.StepActivated += (_, e) => activated = e.StepId;

            SettingsTree.Click(window, SettingsTree.Named<Button>(view, "write, Running"));

            activated.ShouldBe("s2");
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    /// <summary>The toggle collapses the step list through the model and renames itself for expanding again.</summary>
    [Fact]
    public async Task ToggleCollapsesTheStepList()
    {
        await using var session = TestAppBuilder.StartSession();
        await session.Dispatch(() =>
        {
            var model = ModelWithActivePlan();
            var view = new PlannerPanelView { DataContext = model };
            var window = ViewHost.Show(view);

            SettingsTree.Click(window, SettingsTree.Named<Button>(view, "Collapse plan"));

            model.IsExpanded.ShouldBeFalse();
            SettingsTree.Named<Button>(view, "Expand plan").ShouldNotBeNull();
            view.FindControl<StackPanel>("StepsPanel")!.IsVisible.ShouldBeFalse();
        }, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }
}
