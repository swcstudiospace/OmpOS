using Autonogrammer.Presentation.AgentPanel;
using Autonogrammer.Presentation.State;
using Shouldly;
using Xunit;

namespace Autonogrammer.Presentation.Tests;

/// <summary>
/// The busy-state predicate of the working mark (Phase 99-02): every busy state pulses, waiting on the user
/// steadies (and outranks working), and idle hides. Loading history is panel loading, never run-state, so it hides.
/// </summary>
public sealed class WorkingMarkClassifierTests
{
    /// <summary>Streaming is working, whatever the other signals say.</summary>
    [Fact]
    public void StreamingPulses()
    {
        WorkingMarkClassifier.Classify(SessionViewState.Streaming, waitingOnUser: false, working: false)
            .ShouldBe(WorkingMarkMode.Pulsing);
    }

    /// <summary>A held or queued run pulses even between turns, when the session state has settled.</summary>
    [Fact]
    public void AHeldOrQueuedRunPulsesBetweenTurns()
    {
        WorkingMarkClassifier.Classify(SessionViewState.Success, waitingOnUser: false, working: true)
            .ShouldBe(WorkingMarkMode.Pulsing);
    }

    /// <summary>The awaiting-approval state steadies, even while the run is still held active.</summary>
    [Fact]
    public void AwaitingApprovalSteadiesEvenWhileWorking()
    {
        WorkingMarkClassifier.Classify(SessionViewState.AwaitingApproval, waitingOnUser: false, working: true)
            .ShouldBe(WorkingMarkMode.Steady);
    }

    /// <summary>An outstanding approval or confirmation steadies, even mid-stream.</summary>
    [Fact]
    public void WaitingOnTheUserSteadiesEvenWhileStreaming()
    {
        WorkingMarkClassifier.Classify(SessionViewState.Streaming, waitingOnUser: true, working: true)
            .ShouldBe(WorkingMarkMode.Steady);
    }

    /// <summary>Every non-busy state hides the mark.</summary>
    [Theory]
    [InlineData(SessionViewState.LoadingHistory)]
    [InlineData(SessionViewState.Empty)]
    [InlineData(SessionViewState.Success)]
    [InlineData(SessionViewState.RecoverableError)]
    [InlineData(SessionViewState.FatalError)]
    [InlineData(SessionViewState.Reconnecting)]
    [InlineData(SessionViewState.Offline)]
    public void IdleStatesHide(SessionViewState state)
    {
        WorkingMarkClassifier.Classify(state, waitingOnUser: false, working: false)
            .ShouldBe(WorkingMarkMode.Hidden);
    }
}
