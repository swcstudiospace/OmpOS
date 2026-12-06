namespace Autonogrammer.Presentation.AgentPanel;

/// <summary>
/// The states of a session's plan-mode gate (Phase 99-04). The gate is app-side: the engine's only
/// plan-approval hook on the ACP wire is an elicitation that carries an approve/refine choice and no
/// edited entries, so the gate holds the proposed plan itself and submits the approved plan as the
/// run's instruction over the ordinary prompt path.
/// </summary>
public enum PlanGateState
{
    /// <summary>Plan mode is off for the session: sends flow as they always have.</summary>
    Off,

    /// <summary>Plan mode is on and idle: the next send becomes a planning request whose plan is held.</summary>
    Armed,

    /// <summary>A planning turn is running: the engine was asked for a plan and nothing else.</summary>
    Planning,

    /// <summary>A plan is held before the run: nothing executes until the user approves it explicitly.</summary>
    Proposed,
}
