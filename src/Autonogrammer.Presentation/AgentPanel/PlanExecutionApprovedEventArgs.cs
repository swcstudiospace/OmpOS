namespace Autonogrammer.Presentation.AgentPanel;

/// <summary>Carries the submission of an approved plan: the prompt the gate built, for the host to send as the run.</summary>
public sealed class PlanExecutionApprovedEventArgs(string prompt) : EventArgs
{
    /// <summary>Gets the prompt that submits the approved plan: the original request and the steps as approved.</summary>
    public string Prompt { get; } = prompt;
}
