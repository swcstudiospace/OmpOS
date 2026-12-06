using System.Text.Json;
using Autonogrammer.Contracts.Serialization;
using Autonogrammer.Contracts.Ui;
using Autonogrammer.GenUi;
using Autonogrammer.Harness.Abstractions;
using Autonogrammer.Sessions;
using Shouldly;
using Xunit;

namespace Autonogrammer.UI.Tests;

/// <summary>
/// Phase 99-03: one scripted plan session folded through both projectors — the Sessions live projection and the
/// GenUi folder — produces identical plan blocks. Plan updates fold into the turn's latest plan block in place
/// with stable step ids; a new user turn starts a new plan block.
/// </summary>
public sealed class PlanProjectorParityTests
{
    private static readonly DateTimeOffset Stamp = new(2026, 12, 6, 9, 0, 0, TimeSpan.Zero);

    private static PlanStepData Step(string text, string status, string? priority = null) => new(text, status, priority);

    private static readonly HarnessEvent[] Script =
    [
        new PlanEvent([Step("read", "in_progress", "high"), Step("write", "pending"), Step("test", "pending", "low")]),
        new TextDeltaEvent("working"),
        new PlanEvent([Step("read", "completed", "high"), Step("write", "in_progress"), Step("test", "pending", "low")]),
        new PlanEvent([Step("read", "completed", "high"), Step("write tests", "in_progress"), Step("test", "pending", "low"), Step("ship", "pending")]),
        new UiBlockEvent(new UserMessageBlock { Id = "user-2", Text = "next turn" }),
        PlanEvent.FromMarkdown("- [x] legacy one\n- [ ] legacy two"),
    ];

    private static List<PlanBlock> PlansViaSessions(IEnumerable<HarnessEvent> events) => events
        .Aggregate(ProjectionState.Empty, HarnessEventProjection.Fold)
        .Blocks.OfType<PlanBlock>().ToList();

    private static List<PlanBlock> PlansViaGenUi(IEnumerable<HarnessEvent> events) => events
        .SelectMany((evt, index) => HarnessEventProjection.ToStreamEvents(index + 1, "s-1", "s-1/turn-1", Stamp, evt))
        .Aggregate(UiTree.Empty, UiFolder.Fold)
        .Blocks.OfType<PlanBlock>().ToList();

    private static string Snapshot(IReadOnlyList<PlanBlock> plans) =>
        JsonSerializer.Serialize(plans.Cast<UiBlock>().ToArray(), AutonogrammerJsonContext.Default.UiBlockArray);

    /// <summary>The two projectors cannot drift: the same script yields byte-identical plan blocks from both.</summary>
    [Fact]
    public void BothProjectorsProduceIdenticalPlanBlocks()
    {
        Snapshot(PlansViaGenUi(Script)).ShouldBe(Snapshot(PlansViaSessions(Script)));
    }

    /// <summary>Successive updates in one turn fold into a single plan block; statuses and priorities land per step.</summary>
    [Fact]
    public void UpdatesFoldInPlaceCarryingStatusAndPriority()
    {
        var plans = PlansViaGenUi(Script);

        plans.Count.ShouldBe(2);
        var plan = plans[0];
        plan.Steps.Select(static step => step.Text).ShouldBe(["read", "write tests", "test", "ship"]);
        plan.Steps.Select(static step => step.Status).ShouldBe(
            [PlanStepStatus.Completed, PlanStepStatus.InProgress, PlanStepStatus.Pending, PlanStepStatus.Pending]);
        plan.Steps.Select(static step => step.Priority).ShouldBe(
            [PlanStepPriority.High, null, PlanStepPriority.Low, null]);
    }

    /// <summary>A step keeps its id across updates: an untouched step by text, an edited step by position.</summary>
    [Fact]
    public void StepIdsSurviveUpdates()
    {
        var first = PlansViaGenUi(Script.Take(1))[0];
        var last = PlansViaGenUi(Script.Take(4))[0];

        last.Id.ShouldBe(first.Id);
        last.Steps[0].Id.ShouldBe(first.Steps[0].Id);
        last.Steps[1].Id.ShouldBe(first.Steps[1].Id);
        last.Steps[2].Id.ShouldBe(first.Steps[2].Id);
        last.Steps[3].Id.ShouldBe(first.Id + "-step-3");
    }

    /// <summary>The plan update after a new user message opens a new block, and a markdown-only update still parses its checkboxes.</summary>
    [Fact]
    public void NewUserTurnStartsANewPlanBlock()
    {
        var plans = PlansViaGenUi(Script);

        string.Equals(plans[1].Id, plans[0].Id, StringComparison.Ordinal).ShouldBeFalse();
        plans[1].Steps.Select(static step => step.Text).ShouldBe(["legacy one", "legacy two"]);
        plans[1].Steps.Select(static step => step.Status).ShouldBe([PlanStepStatus.Completed, PlanStepStatus.Pending]);
        plans[1].Steps.Select(static step => step.Id).ShouldBe([plans[1].Id + "-step-0", plans[1].Id + "-step-1"]);
    }
}
