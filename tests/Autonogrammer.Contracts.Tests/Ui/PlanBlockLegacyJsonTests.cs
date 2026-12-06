using System.Text.Json;
using Autonogrammer.Contracts.Serialization;
using Autonogrammer.Contracts.Ui;
using Shouldly;
using Xunit;

namespace Autonogrammer.Contracts.Tests.Ui;

/// <summary>
/// Phase 99-03: plan blocks persisted before structured steps (their steps were bare strings) still load, with
/// checkbox markers read as statuses, and structured steps round-trip with status and priority intact.
/// </summary>
public sealed class PlanBlockLegacyJsonTests
{
    /// <summary>A legacy plan block's string steps load as structured steps with parsed statuses and synthesized ids.</summary>
    [Fact]
    public void LegacyStringStepsLoadWithParsedStatuses()
    {
        const string json = """{"kind":"plan","id":"b5","steps":["- [x] Step one","- [~] Step two","Step three"]}""";

        var block = JsonSerializer.Deserialize(json, AutonogrammerJsonContext.Default.UiBlock).ShouldBeOfType<PlanBlock>();

        block.Steps.Select(static step => step.Text).ShouldBe(["Step one", "Step two", "Step three"]);
        block.Steps.Select(static step => step.Status).ShouldBe(
            [PlanStepStatus.Completed, PlanStepStatus.InProgress, PlanStepStatus.Pending]);
        block.Steps.Select(static step => step.Id).ShouldBe(["step-0", "step-1", "step-2"]);
        block.Steps.ShouldAllBe(static step => step.Priority == null);
    }

    /// <summary>Structured steps keep their status and priority through a serialize/deserialize round trip.</summary>
    [Fact]
    public void StructuredStepsRoundTripStatusAndPriority()
    {
        var block = new PlanBlock
        {
            Id = "b5",
            Steps =
            [
                new PlanStep { Id = "s1", Text = "Step one", Status = PlanStepStatus.Completed, Priority = PlanStepPriority.High },
                new PlanStep { Id = "s2", Text = "Step two" },
            ],
        };

        var json = JsonSerializer.Serialize(block, AutonogrammerJsonContext.Default.UiBlock);
        json.ShouldContain("\"status\":\"completed\"");
        json.ShouldContain("\"priority\":\"high\"");

        var back = JsonSerializer.Deserialize(json, AutonogrammerJsonContext.Default.UiBlock).ShouldBeOfType<PlanBlock>();
        back.Steps.ShouldBe(block.Steps);
    }
}
