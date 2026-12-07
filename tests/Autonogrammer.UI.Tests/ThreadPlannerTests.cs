using Autonogrammer.Contracts.Agents;
using Autonogrammer.Contracts.Ui;
using Autonogrammer.GenUi;
using Autonogrammer.Presentation.AgentPanel;
using Autonogrammer.UI.Components.Thread;
using Autonogrammer.UI.Tests.Fakes;
using Bunit;
using Shouldly;
using Xunit;

namespace Autonogrammer.UI.Tests;

/// <summary>
/// The thread's Phase 99-05 wiring: the working mark sits in the status row beside the run summary words, and the
/// Planner panel is pinned above the composer dock when the host supplies the session's panel model.
/// </summary>
public sealed class ThreadPlannerTests : UiTestContext
{
    /// <summary>The status row carries the mark, and the panel shows the plan the host's model was fed, above the composer.</summary>
    [Fact]
    public async Task TheThreadHostsTheMarkInTheStatusRowAndThePanelAboveTheComposer()
    {
        var harness = PanelHarness.With(("a", SessionLifecycle.Running, "Alpha"));
        using var owned = harness;
        var session = await harness.SelectAsync("a").ConfigureAwait(true);
        session.Session.MarkHistoryLoaded();
        var planner = new PlannerPanelModel();
        planner.Update(new UiTree
        {
            Blocks =
            [
                new UserMessageBlock { Id = "u-1", Text = "Do the thing" },
                new PlanBlock
                {
                    Id = "plan-1",
                    Steps =
                    [
                        new PlanStep { Id = "s1", Text = "Read the spec", Status = PlanStepStatus.InProgress },
                        new PlanStep { Id = "s2", Text = "Write the code" },
                    ],
                },
            ],
        });
        var cut = Render<ThreadView>(parameters => parameters
            .Add(p => p.Session, session)
            .Add(p => p.Planner, planner));

        var mark = cut.Find(".autonogrammer-status-row .autonogrammer-working-mark");
        mark.GetAttribute("data-mode").ShouldBeOneOf("hidden", "steady", "pulsing");
        cut.Find(".autonogrammer-status-row .autonogrammer-run-summary").ShouldNotBeNull();

        cut.Find(".autonogrammer-planner-heading").TextContent.ShouldBe(PlannerCopy.Heading);
        cut.FindAll(".autonogrammer-planner-row").Count.ShouldBe(2);
        var markup = cut.Markup;
        markup.IndexOf("autonogrammer-planner\"", StringComparison.Ordinal).ShouldBeLessThan(
            markup.IndexOf("autonogrammer-composer-dock", StringComparison.Ordinal),
            "the Planner panel is pinned above the composer dock");
    }

    /// <summary>Without a panel model from the host the thread shows no panel, as before Phase 99-05.</summary>
    [Fact]
    public async Task WithoutAPanelModelTheThreadShowsNoPanel()
    {
        var harness = PanelHarness.With(("a", SessionLifecycle.Running, "Alpha"));
        using var owned = harness;
        var session = await harness.SelectAsync("a").ConfigureAwait(true);
        session.Session.MarkHistoryLoaded();
        var cut = Render<ThreadView>(parameters => parameters.Add(p => p.Session, session));

        cut.FindAll(".autonogrammer-planner").ShouldBeEmpty();
        cut.Find(".autonogrammer-working-mark").ShouldNotBeNull();
    }
}
