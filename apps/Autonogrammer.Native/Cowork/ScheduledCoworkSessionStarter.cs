using Autonogrammer.Contracts.Agents;
using Autonogrammer.Harness.Automations.Scheduling;
using Autonogrammer.Presentation.AgentPanel;

namespace Autonogrammer.Native.Cowork;

/// <summary>
/// The Cowork session starter for scheduled runs: creates a project-aware session on the head's host, records the project link, trusted folders and memory mode, opens it and sends the scheduled prompt. Code sessions are never touched: this starter only drives <see cref="CoworkSessionHost"/>. Approval is gated by the scheduler runner before this starter runs (unattended Manual/Auto waits and is cancelled; Skip requires filesystem isolation); the engine default model applies. A failed start closes the partial session so no agent keeps working after its run ended.
/// </summary>
internal sealed class ScheduledCoworkSessionStarter(Func<CoworkSessionHost?> host) : IScheduledSessionStarter
{
    /// <inheritdoc />
    public ScheduledSessionSurface Surface => ScheduledSessionSurface.Cowork;

    /// <inheritdoc />
    public async Task<ScheduledSessionStart> StartAsync(
        ScheduledSessionSurface surface,
        string? projectId,
        IReadOnlyList<string> trustedFolders,
        SessionApprovalMode approvalMode,
        string? model,
        string prompt,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(trustedFolders);
        ArgumentException.ThrowIfNullOrWhiteSpace(prompt);
        if (surface != ScheduledSessionSurface.Cowork)
        {
            return new ScheduledSessionStart(false, null, $"This starter runs {nameof(ScheduledSessionSurface.Cowork)} sessions.");
        }

        if (host() is not { } sessions)
        {
            return new ScheduledSessionStart(false, null, "Cowork sessions are not ready.");
        }

        string sessionId;
        try
        {
            sessionId = await sessions.CreateScheduledSessionAsync(projectId, trustedFolders, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return new ScheduledSessionStart(false, null, exception.Message);
        }

        try
        {
            await sessions.OpenSessionAsync(Row(sessionId, prompt), cancellationToken).ConfigureAwait(false);
            await sessions.SendAsync(sessionId, prompt, null, cancellationToken).ConfigureAwait(false);
            return new ScheduledSessionStart(true, sessionId, null);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await CloseQuietlyAsync(sessions, sessionId).ConfigureAwait(true);
            return new ScheduledSessionStart(false, sessionId, exception.Message);
        }
    }

    /// <summary>Closes a partial session without masking the start failure that caused the close.</summary>
    private static async Task CloseQuietlyAsync(CoworkSessionHost sessions, string sessionId)
    {
        try
        {
            await sessions.CloseSessionAsync(sessionId, CancellationToken.None).ConfigureAwait(true);
        }
        catch (InvalidOperationException)
        {
            // Best effort: the session is already gone or the host is going away
            // (ObjectDisposedException derives from InvalidOperationException).
            // The start failure is the reported one.
        }
    }

    private static AgentRow Row(string id, string prompt) => new()
    {
        Id = id,
        Title = prompt.Length <= 60 ? prompt : string.Concat(prompt.AsSpan(0, 60), "…"),
        Summary = new SessionSummary { Id = id, Title = "Scheduled automation", Lifecycle = SessionLifecycle.Created, CreatedAt = DateTimeOffset.UtcNow, LastActivity = DateTimeOffset.UtcNow },
        Status = AgentRowStatus.Ready,
        Group = AgentRowGroup.Idle,
        StatusText = "Ready",
        IconKey = "ready",
        LastActivityText = "now",
        IsLongRunning = false,
        IsStale = false,
        IsLost = false,
        AccessibleName = "Scheduled automation",
    };
}
