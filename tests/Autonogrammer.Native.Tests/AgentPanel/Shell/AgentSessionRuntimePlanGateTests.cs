using Autonogrammer.Harness.Abstractions;
using Autonogrammer.Native.Tests.Parity;
using Autonogrammer.Presentation.AgentPanel;
using Shouldly;
using Xunit;

namespace Autonogrammer.Native.Tests.AgentPanel.Shell;

/// <summary>
/// Phase 99-04 end to end through the runtime: with plan mode armed, a send goes to the engine as the
/// planning prompt, the turn's plan is held by the gate with nothing further sent — no run without
/// approval — and the approved, edited plan is what the gate execution sends.
/// </summary>
public sealed class AgentSessionRuntimePlanGateTests
{
    private static readonly ScriptedTurn PlanTurn = new(
    [
        new PlanEvent([new PlanStepData("read", "pending", "high"), new PlanStepData("write", "pending", null)]),
        new CompletedEvent("end_turn"),
    ]);

    private static readonly ScriptedTurn Reply = new([new TextDeltaEvent("done"), new CompletedEvent("end_turn")]);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>An armed send plans first; the held plan runs only when approved, with the user's edit in it.</summary>
    [Fact]
    public async Task ArmedSendPlansFirstAndNothingRunsUntilApproval()
    {
        await using var headless = TestAppBuilder.StartSession();
        await headless.RunAsync(async () =>
        {
            var channel = new ScriptedPromptChannel(PlanTurn, Reply);
            var fixture = ShellFixture.CreateWithSession(new SessionScript { Prompts = channel });
            await using var fixtureScope = fixture.ConfigureAwait(true);
            var runtime = fixture.Runtime("session-1");
            runtime.PlanGate.SetArmed(true);

            (await runtime.Composer.SendFromAsync("build the thing").ConfigureAwait(true)).ShouldBeTrue();
            await ShellWait.UntilAsync(
                () => runtime.PlanGate.State == PlanGateState.Proposed,
                "the plan to be held for approval",
                Token).ConfigureAwait(true);

            channel.Prompts.ShouldHaveSingleItem().ShouldBe(PlanGateModel.PlanningPrompt("build the thing"));
            runtime.PlanGate.SubmittedSteps.ShouldBeNull("no run leaves before approval");

            var first = runtime.PlanGate.ProposedSteps[0];
            runtime.PlanGate.UpdateStepText(first.Id, "read the code first");
            var approval = runtime.PlanGate.Approve().ShouldNotBeNull();
            await runtime.StartGateExecutionAsync(approval.Prompt).ConfigureAwait(true);
            await ShellWait.UntilAsync(() => channel.Prompts.Count == 2, "the approved run to be sent", Token).ConfigureAwait(true);

            channel.Prompts[1].ShouldBe(approval.Prompt);
            channel.Prompts[1].ShouldContain("1. read the code first\n2. write");
        }, Token).ConfigureAwait(true);
    }

    /// <summary>With plan mode off, a send reaches the engine exactly as typed and the gate stays out of the way.</summary>
    [Fact]
    public async Task UnarmedSendIsNotGated()
    {
        await using var headless = TestAppBuilder.StartSession();
        await headless.RunAsync(async () =>
        {
            var channel = new ScriptedPromptChannel(Reply);
            var fixture = ShellFixture.CreateWithSession(new SessionScript { Prompts = channel });
            await using var fixtureScope = fixture.ConfigureAwait(true);
            var runtime = fixture.Runtime("session-1");

            (await runtime.Composer.SendFromAsync("just do it").ConfigureAwait(true)).ShouldBeTrue();
            await ShellWait.UntilAsync(() => channel.Prompts.Count == 1, "the prompt to be sent", Token).ConfigureAwait(true);

            channel.Prompts[0].ShouldBe("just do it");
            runtime.PlanGate.State.ShouldBe(PlanGateState.Off);
        }, Token).ConfigureAwait(true);
    }
}
