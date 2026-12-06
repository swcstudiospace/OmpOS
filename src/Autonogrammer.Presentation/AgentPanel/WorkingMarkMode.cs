namespace Autonogrammer.Presentation.AgentPanel;

/// <summary>
/// How the working mark of a session shows (Phase 99-02): hidden while the agent is idle, steady while the agent
/// waits on the user, and pulsing while the agent works. The mark is run-state only: panel loading never shows it
/// (PanelStateView's "static text, never a spinner" rule stands), and the status words beside the mark carry the
/// meaning, so the glow never carries meaning alone.
/// </summary>
public enum WorkingMarkMode
{
    /// <summary>The agent is idle: the mark is transparent in its reserved slot.</summary>
    Hidden = 0,

    /// <summary>The agent waits on the user (an approval or a confirmation): the mark is lit and still.</summary>
    Steady = 1,

    /// <summary>The agent is working: the mark glows and its halo breathes.</summary>
    Pulsing = 2,
}
