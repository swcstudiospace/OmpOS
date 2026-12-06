using Autonogrammer.Presentation.State;

namespace Autonogrammer.Presentation.AgentPanel;

/// <summary>
/// The busy-state predicate of the working mark (Phase 99-02). Working is every busy state of a run - streaming,
/// tool-running (which the session state reports as <see cref="SessionViewState.Streaming"/>), a run the scheduler
/// holds active, and messages queued behind the run - not only streaming. Waiting on the user outranks working:
/// while an approval or confirmation is outstanding the mark steadies, even if the run is still held active.
/// </summary>
public static class WorkingMarkClassifier
{
    /// <summary>Classifies the mark from the session signals.</summary>
    /// <param name="state">The lifecycle state of the session view.</param>
    /// <param name="waitingOnUser">Whether the agent waits on the user (an approval or a confirmation is outstanding).</param>
    /// <param name="working">Whether a run is held active or queued behind the run (the scheduler, or the row status).</param>
    /// <returns>The mode the mark shows.</returns>
    public static WorkingMarkMode Classify(SessionViewState state, bool waitingOnUser, bool working)
    {
        if (waitingOnUser || state == SessionViewState.AwaitingApproval)
        {
            return WorkingMarkMode.Steady;
        }

        if (working || state == SessionViewState.Streaming)
        {
            return WorkingMarkMode.Pulsing;
        }

        return WorkingMarkMode.Hidden;
    }
}
