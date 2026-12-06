using System.Text.Json;
using Autonogrammer.Contracts.Streaming;
using Autonogrammer.Presentation.AgentPanel;
using Autonogrammer.Presentation.Composer;
using Autonogrammer.Presentation.Cowork;
using Autonogrammer.Presentation.State;
using Shouldly;
using Xunit;

namespace Autonogrammer.Presentation.Tests.Cowork;

/// <summary>
/// Phase 99-04: the Cowork conversation's plan-mode gate — an armed send goes out on the gate channel as
/// the planning prompt (never the raw request), the session's completed turn settles the gate against its
/// tree, approval submits through the same channel, and without a channel the conversation sends plainly
/// and reports that gate prompts cannot be sent.
/// </summary>
public sealed class CoworkPlanGateTests
{
    private const string SessionId = "s-1";
    private const string CorrelationId = "s-1/turn-1";
    private static readonly DateTimeOffset Stamp = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    private static StreamEvent Stream(StreamEventPayload payload) => new()
    {
        Seq = 1,
        SessionId = SessionId,
        CorrelationId = CorrelationId,
        Timestamp = Stamp,
        Payload = payload,
    };

    // The stream carries a plan as an unknown payload whose steps ride as a JSON string (PlanBlockFold.TryReadDrafts).
    private static UnknownPayload PlanPayload() => new()
    {
        OriginalKind = "plan",
        Raw = JsonDocument.Parse("""{"steps":"[{\"text\":\"read\",\"status\":\"pending\",\"priority\":\"high\"},{\"text\":\"write\",\"status\":\"pending\",\"priority\":\"low\"}]"}""").RootElement.Clone(),
    };

    /// <summary>An armed send is intercepted: the channel receives the planning prompt, the composer never sends, the draft clears.</summary>
    [Fact]
    public async Task ArmedSendGoesOutAsThePlanningPrompt()
    {
        var gate = new PlanGateModel();
        var channelPrompts = new List<string>();
        var composerSends = 0;
        var model = new CoworkConversationModel(
            new SessionViewModel(),
            new ComposerViewModel(_ => { composerSends++; return Task.FromResult(true); }, static () => Task.CompletedTask),
            planGate: gate,
            onSendPrompt: prompt => { channelPrompts.Add(prompt); return Task.FromResult(true); });
        gate.SetArmed(true);
        model.Composer.Draft = "build the thing";

        await model.TrySendAsync();

        channelPrompts.ShouldBe([PlanGateModel.PlanningPrompt("build the thing")]);
        composerSends.ShouldBe(0);
        model.Composer.Draft.ShouldBeEmpty();
        gate.State.ShouldBe(PlanGateState.Planning);
        model.CanSendGatePrompts.ShouldBeTrue();
    }

    /// <summary>A refused planning send cancels the gate cleanly: armed again, no miss recorded, the draft kept.</summary>
    [Fact]
    public async Task RefusedPlanningSendCancelsTheGate()
    {
        var gate = new PlanGateModel();
        var model = new CoworkConversationModel(
            new SessionViewModel(),
            new ComposerViewModel(static _ => Task.FromResult(true), static () => Task.CompletedTask),
            planGate: gate,
            onSendPrompt: static _ => Task.FromResult(false));
        gate.SetArmed(true);
        model.Composer.Draft = "build the thing";

        await model.TrySendAsync();

        gate.State.ShouldBe(PlanGateState.Armed);
        gate.PlanningMissed.ShouldBeFalse();
        model.Composer.Draft.ShouldBe("build the thing");
    }

    /// <summary>Without a gate channel an armed gate cannot intercept: the send goes through the composer as typed.</summary>
    [Fact]
    public async Task WithoutAChannelTheSendGoesThroughTheComposer()
    {
        var gate = new PlanGateModel();
        var composerSends = 0;
        var model = new CoworkConversationModel(
            new SessionViewModel(),
            new ComposerViewModel(_ => { composerSends++; return Task.FromResult(true); }, static () => Task.CompletedTask),
            planGate: gate);
        gate.SetArmed(true);
        model.Composer.Draft = "build the thing";

        model.CanSendGatePrompts.ShouldBeFalse();
        await model.TrySendAsync();

        composerSends.ShouldBe(1);
        gate.State.ShouldBe(PlanGateState.Armed);
        (await model.SendGatePromptAsync("anything")).ShouldBeFalse();
    }

    /// <summary>The completed planning turn settles the gate from the session tree: the folded plan becomes the held proposal.</summary>
    [Fact]
    public async Task CompletedPlanningTurnHoldsTheSessionsPlan()
    {
        var session = new SessionViewModel();
        var gate = new PlanGateModel();
        var model = new CoworkConversationModel(
            session,
            new ComposerViewModel(static _ => Task.FromResult(true), static () => Task.CompletedTask),
            planGate: gate,
            onSendPrompt: static _ => Task.FromResult(true));
        gate.SetArmed(true);
        model.Composer.Draft = "build the thing";
        await model.TrySendAsync();
        gate.State.ShouldBe(PlanGateState.Planning);

        session.ApplyEvent(Stream(PlanPayload()));
        session.ApplyEvent(Stream(new CompletedPayload { Reason = "end_turn" }));

        gate.State.ShouldBe(PlanGateState.Proposed);
        gate.ProposedSteps.Select(static step => step.Text).ShouldBe(["read", "write"]);
    }

    /// <summary>A failed planning turn abandons the gate: armed again, nothing held, nothing submitted.</summary>
    [Fact]
    public async Task FailedPlanningTurnAbandonsTheGate()
    {
        var session = new SessionViewModel();
        var gate = new PlanGateModel();
        var model = new CoworkConversationModel(
            session,
            new ComposerViewModel(static _ => Task.FromResult(true), static () => Task.CompletedTask),
            planGate: gate,
            onSendPrompt: static _ => Task.FromResult(true));
        gate.SetArmed(true);
        model.Composer.Draft = "build the thing";
        await model.TrySendAsync();

        session.ApplyEvent(Stream(new ErrorPayload { Message = "boom", Retryable = true }));

        gate.State.ShouldBe(PlanGateState.Armed);
        gate.HasProposal.ShouldBeFalse();
        gate.SubmittedSteps.ShouldBeNull();
    }
}
